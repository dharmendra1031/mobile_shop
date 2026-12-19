(() => {
    const get = id => document.getElementById(id);
    const on = id => !!get(id)?.checked;
    const fields = Array.from(document.querySelectorAll("#garage-service-settings input[type=checkbox]"));
    if (!get("Garage")) return;
    const explain = f => {
        const label = f.closest?.("label[data-disabled-reason]");
        if (!label) return;
        if (f.disabled) label.title = label.dataset.disabledReason;
        else label.removeAttribute("title");
    };
    const set = (id, allowed) => {
        const f = get(id);
        if (!f) return;
        if (!allowed) f.checked = false;
        f.disabled = !allowed;
        explain(f);
    };
    const form = get("module-config");
    const modeButtons = Array.from(form?.querySelectorAll("[data-business-mode]") ?? []);
    const refreshSummary = () => {
        const mode = on("SpareParts") ? (on("Garage") ? "both" : "parts") : (on("Garage") ? "garage" : "none");
        modeButtons.forEach(b => b.setAttribute("aria-pressed", String(b.dataset.businessMode === mode)));
        let total = 0;
        ["common","parts","garage"].forEach(group => {
            const panel = form?.querySelector('[data-module-group="' + group + '"]');
            const count = panel?.querySelectorAll("input[type=checkbox]:checked").length ?? 0;
            const output = get("module-" + group + "-count");
            if (output) output.textContent = String(count);
            total += count;
        });
        if (get("module-total")) get("module-total").textContent = String(total);
    };
    const sync = () => {
        const garage = on("Garage"), parts = on("SpareParts"), sales = on("Sales"), customer = on("Customer");
        const job = garage && on("JobCard") && customer, inventory = parts && on("Inventory");
        fields.forEach(f => { if (!garage) f.checked = false; f.disabled = !garage; explain(f); });
        set("VehicleInspection",job && on("Vehicle"));
        set("ServiceHistory",job && on("Vehicle"));
        set("TechnicianAssignment",job);
        set("PhotoUpload",job);
        set("NegativeStock",inventory);
        set("AutoDeductParts",inventory && job);
        set("AutoCreateProductSubcategory",parts);
        set("BarcodeScanning",parts && sales);
        set("CreditSales",sales && (parts || garage) && customer);
        set("SplitPayment",sales && (parts || garage));
        set("Warranty",sales && (parts || garage));
        refreshSummary();
    };
    form?.addEventListener("change", sync);
    modeButtons.forEach(button => button.addEventListener("click", () => {
        const mode = button.dataset.businessMode;
        get("SpareParts").checked = mode === "both" || mode === "parts";
        get("Garage").checked = mode === "both" || mode === "garage";
        sync();
    }));
    get("module-reset")?.addEventListener("click", () => { form.reset(); sync(); });
    sync();
})();
