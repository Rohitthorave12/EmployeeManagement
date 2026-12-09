(() => {
    const input = document.querySelector(".photo-upload");
    const preview = document.getElementById("photoPreview");

    if (!input || !preview) {
        return;
    }

    let previewUrl = null;
    const maxSize = 2 * 1024 * 1024;
    const allowedTypes = new Set(["image/jpeg", "image/png"]);

    input.addEventListener("change", () => {
        if (previewUrl) {
            URL.revokeObjectURL(previewUrl);
            previewUrl = null;
        }

        preview.replaceChildren();
        const file = input.files[0];
        if (!file) {
            return;
        }

        if (file.size > maxSize) {
            preview.textContent = "Photo size cannot exceed 2 MB.";
            return;
        }

        if (!allowedTypes.has(file.type)) {
            preview.textContent = "Choose a JPG, JPEG or PNG image.";
            return;
        }

        previewUrl = URL.createObjectURL(file);
        const image = document.createElement("img");
        image.src = previewUrl;
        image.alt = "Selected employee photo preview";
        image.width = 100;
        image.height = 100;
        image.style.objectFit = "cover";
        preview.append(image);
    });
})();
