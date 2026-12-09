(() => {
    const form = document.getElementById("employeeCreateForm");
    const pincodeInput = document.getElementById("Pincode");
    const citySelect = document.getElementById("LocationId");
    const stateInput = document.getElementById("LocationState");
    const countryInput = document.getElementById("LocationCountry");
    const message = document.getElementById("locationLookupMessage");

    if (!form || !pincodeInput || !citySelect || !stateInput || !countryInput || !message) {
        return;
    }

    let requestVersion = 0;

    function setPlaceholder() {
        const option = document.createElement("option");
        option.value = "";
        option.textContent = "-- Select a city / locality --";
        citySelect.replaceChildren(option);
    }

    function clearLocation() {
        requestVersion++;
        setPlaceholder();
        citySelect.disabled = true;
        stateInput.value = "";
        countryInput.value = "";
    }

    function updateLocationDetails() {
        const selectedOption = citySelect.selectedOptions[0];
        stateInput.value = selectedOption?.dataset.state ?? "";
        countryInput.value = selectedOption?.dataset.country ?? "";
        message.textContent = citySelect.value
            ? "Location selected."
            : "Select a city or locality.";
    }

    async function loadLocations(selectedLocationId = "") {
        const request = ++requestVersion;
        const pincode = pincodeInput.value.trim();
        setPlaceholder();
        citySelect.disabled = true;
        stateInput.value = "";
        countryInput.value = "";

        if (!/^[0-9]{6}$/.test(pincode)) {
            message.textContent = pincode
                ? "Enter a valid 6-digit pincode."
                : "";
            return;
        }

        message.textContent = "Looking up locations...";

        try {
            const lookupUrl = form.dataset.locationLookupUrl;
            const response = await fetch(
                `${lookupUrl}?pincode=${encodeURIComponent(pincode)}`,
                { headers: { Accept: "application/json" } }
            );
            const result = await response.json();

            if (request !== requestVersion) {
                return;
            }

            if (!response.ok) {
                message.textContent = result.message || "Unable to find locations for this pincode.";
                return;
            }

            const locations = result.locations || [];
            if (locations.length === 0) {
                message.textContent = "No cities or localities were found for this pincode.";
                return;
            }

            for (const location of locations) {
                const option = document.createElement("option");
                option.value = String(location.locationId);
                option.textContent = location.city;
                option.dataset.state = location.state;
                option.dataset.country = location.country;
                citySelect.append(option);
            }

            citySelect.disabled = false;
            if (locations.some(location => String(location.locationId) === selectedLocationId)) {
                citySelect.value = selectedLocationId;
                updateLocationDetails();
            } else {
                message.textContent = "Select a city or locality.";
            }
        } catch (error) {
            if (request !== requestVersion) {
                return;
            }

            console.error("Location lookup failed.", error);
            message.textContent = "Unable to load locations. Please try again.";
        }
    }

    pincodeInput.addEventListener("input", () => {
        clearLocation();
        const pincode = pincodeInput.value.trim();
        if (/^[0-9]{6}$/.test(pincode)) {
            loadLocations();
        } else {
            message.textContent = pincode
                ? "Enter a valid 6-digit pincode."
                : "";
        }
    });

    citySelect.addEventListener("change", updateLocationDetails);

    form.addEventListener("submit", event => {
        if (!/^[0-9]{6}$/.test(pincodeInput.value.trim()) ||
            citySelect.disabled ||
            !citySelect.value) {
            event.preventDefault();
            message.textContent = "Enter a valid pincode and select a city or locality.";
            (citySelect.disabled ? pincodeInput : citySelect).focus();
        }
    });

    if (/^[0-9]{6}$/.test(pincodeInput.value.trim())) {
        loadLocations(citySelect.value);
    }
})();
