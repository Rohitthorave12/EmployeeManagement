(() => {
    const container = document.getElementById("experienceContainer");
    const template = document.getElementById("experienceTemplate");
    const addButton = document.getElementById("addExperience");

    if (!container || !template || !addButton) {
        return;
    }

    function reindexExperiences() {
        const items = container.querySelectorAll(".experience-item");
        items.forEach((item, index) => {
            const heading = item.querySelector(".experience-heading");
            if (heading) {
                heading.textContent = `Experience ${index + 1}`;
            }

            item.querySelectorAll("[name]").forEach(input => {
                input.name = input.name.replace(/Experiences\[\d+\]/, `Experiences[${index}]`);
            });
        });
    }

    addButton.addEventListener("click", () => {
        const index = container.querySelectorAll(".experience-item").length;
        const markup = template.innerHTML
            .replaceAll("__index__", String(index))
            .replaceAll("__number__", String(index + 1));
        container.insertAdjacentHTML("beforeend", markup);
        reindexExperiences();
    });

    container.addEventListener("click", event => {
        const removeButton = event.target.closest(".remove-experience");
        if (!removeButton) {
            return;
        }

        removeButton.closest(".experience-item").remove();
        reindexExperiences();
    });

    reindexExperiences();
})();
