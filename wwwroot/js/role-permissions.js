const allPermissions = document.getElementById("all-permissions");
if (allPermissions) {
    const permissions = [...allPermissions.form.querySelectorAll('input[type="checkbox"][name="Permissions"]:not(:disabled)')];
    function syncAllPermissions() {
        const count = permissions.filter(box => box.checked).length;
        allPermissions.checked = permissions.length > 0 && count === permissions.length;
        allPermissions.indeterminate = count > 0 && count < permissions.length;
        allPermissions.disabled = permissions.length === 0;
    }
    allPermissions.addEventListener("change", () => {
        permissions.forEach(box => { box.checked = allPermissions.checked; });
        syncAllPermissions();
    });
    permissions.forEach(box => box.addEventListener("change", syncAllPermissions));
    syncAllPermissions();
    window.addEventListener("pageshow", syncAllPermissions);
}
