(() => {
    const barcode = document.getElementById("Barcode");
    const fields = ["CategoryId", "SubcategoryId", "BrandId"].map(id => document.getElementById(id));
    let generated = "";

    function preview() {
        if (barcode.value && barcode.value !== generated) return;
        generated = "";
        if (fields.every(field => field.value)) {
            const prefix = fields.map(field => field.value.padStart(2, "0").slice(-2)).join("");
            const random = crypto.getRandomValues(new Uint32Array(1))[0];
            if (barcode.dataset.format === "Ean13") {
                const digits = "20" + prefix + String(random % 10000).padStart(4, "0");
                const sum = [...digits].reduce((total, digit, i) => total + Number(digit) * (i % 2 ? 3 : 1), 0);
                generated = digits + (10 - sum % 10) % 10;
            } else {
                generated = prefix + String(random % 100000000).padStart(8, "0");
            }
        }
        barcode.value = generated;
    }

    window.jQuery(fields).on("change", preview);
    preview();
})();
