(() => {
    const input = document.getElementById("logo"), preview = document.getElementById("company-logo-preview");
    const status = document.getElementById("logo-status"), form = input.form;
    const remove = form.elements.namedItem("removeLogo");
    const savedSrc = preview.getAttribute("src");
    let generation = 0, busy = false, previewUrl;
    const show = blob => {
        if (previewUrl) URL.revokeObjectURL(previewUrl);
        previewUrl = blob ? URL.createObjectURL(blob) : null;
        const source = previewUrl || (!remove?.checked && savedSrc);
        preview.parentElement.hidden = !source;
        if (source) preview.src = source;
        else preview.removeAttribute("src");
    };
    const setBusy = value => {
        busy = value;
        form.querySelectorAll("button[type=submit]").forEach(button => button.disabled = value);
    };
    const fail = () => { status.textContent = input.dataset.invalid; show(null); input.setCustomValidity(input.dataset.invalid); input.reportValidity(); };
    input.addEventListener("change", async () => {
        const token = ++generation;
        input.setCustomValidity("");
        status.textContent = "";
        const original = input.files[0];
        if (!original) { setBusy(false); show(null); return; }
        if (remove) remove.checked = false;
        if (original.size > 15 * 1024 * 1024 || !["image/png","image/jpeg","image/webp"].includes(original.type)) { setBusy(false); fail(); return; }
        setBusy(true);
        status.textContent = input.dataset.processing;
        let bitmap;
        try {
            bitmap = await createImageBitmap(original);
            let factor = Math.min(1, 1024 / Math.max(bitmap.width, bitmap.height));
            const canvas = document.createElement("canvas");
            const ctx = canvas.getContext("2d");
            let blob;
            for (let i = 0; i < 12; i++) {
                canvas.width = Math.max(1, Math.round(bitmap.width * factor));
                canvas.height = Math.max(1, Math.round(bitmap.height * factor));
                ctx.drawImage(bitmap, 0, 0, canvas.width, canvas.height);
                blob = await new Promise(resolve => canvas.toBlob(resolve, "image/png"));
                if (blob && blob.size <= 262144) break;
                factor *= .75;
            }
            if (token !== generation) return;
            if (!blob || blob.size > 262144) throw Error("Logo too large");
            const files = new DataTransfer();
            files.items.add(new File([blob], "logo.png", {type:"image/png"}));
            input.files = files.files;
            show(blob);
            status.textContent = canvas.width + " × " + canvas.height + " px";
        } catch { if (token === generation) fail(); }
        finally { bitmap?.close(); if (token === generation) setBusy(false); }
    });
    remove?.addEventListener("change", () => {
        if (!remove.checked) { show(null); return; }
        ++generation; input.value = ""; input.setCustomValidity(""); status.textContent = ""; setBusy(false); show(null);
    });
    form.addEventListener("submit", event => { if (busy || !input.checkValidity()) { event.preventDefault(); event.stopImmediatePropagation(); } }, true);
})();
