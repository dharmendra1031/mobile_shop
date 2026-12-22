using System.Security.Claims;
using Garage_spare_parts.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;

namespace Garage_spare_parts.Data;

// Scoped to one HTTP request. Never cache permissions across requests.
public class AccessControl(AppDbContext db, IHttpContextAccessor http, IOptions<IdentityOptions> identity)
{
    private Task<(bool Admin, bool Active, HashSet<string> Grants)>? _access;
    private Task<BusinessSettings?>? _settings;
    private Task<string?>? _branch;
    private bool _technicianRole;
    private bool _managerRole;
    public bool GroupDigits { get; private set; } = true;

    public int? UserId => int.TryParse(http.HttpContext?.User.FindFirstValue(ClaimTypes.NameIdentifier), out var id) && id > 0 ? id : null;
    private CancellationToken Ct => http.HttpContext?.RequestAborted ?? default;

    private Task<(bool Admin, bool Active, HashSet<string> Grants)> AccessAsync() => _access ??= LoadAsync();

    private async Task<(bool Admin, bool Active, HashSet<string> Grants)> LoadAsync()
    {
        var userId = UserId;
        if (userId == null) return (false, false, []);
        var stamp = http.HttpContext?.User.FindFirstValue(identity.Value.ClaimsIdentity.SecurityStampClaimType);
        if (stamp == null) return (false, false, []);
        var now = DateTimeOffset.UtcNow;
        var role = await (from user in db.Users.AsNoTracking()
                          join r in db.Roles.AsNoTracking() on user.RoleId equals r.Id
                          where user.Id == userId && user.SecurityStamp == stamp &&
                              (user.LockoutEnd == null || user.LockoutEnd <= now)
                          select new { r.Id, r.Name, r.NormalizedName }).SingleOrDefaultAsync(Ct);
        if (role == null) return (false, false, []);
        _technicianRole=role.NormalizedName=="TECHNICIAN";
        _managerRole=IsManagerCostRole(role.NormalizedName);
        if (role.Name == "Admin") return (true, true, []);
        var claims = await RolePermissionStore.ReadAsync(db,role.Id,Ct);
        return (false, true, claims.Where(PermissionCatalog.Valid).ToHashSet(StringComparer.Ordinal));
    }

    public Task<BusinessSettings?> SettingsAsync()=>_settings??=LoadSettingsAsync();
    private async Task<BusinessSettings?> LoadSettingsAsync()
    {
        var settings=await db.BusinessSettings.AsNoTracking().SingleOrDefaultAsync(x=>x.Id==1,Ct);
        if(settings!=null)MobileShopMode.Apply(settings);
        return settings;
    }

    public async Task<bool> IsAdminAsync() => (await AccessAsync()).Admin;
    public static bool IsManagerCostRole(string? normalizedRole) => normalizedRole is "MANAGER" or "BRANCH MANAGER";
    public async Task<bool> CanViewCostAsync()
    {
        var access=await AccessAsync();
        return access.Active && (access.Admin || _managerRole);
    }
    public async Task<bool> IsTechnicianAsync()
    {
        await AccessAsync();
        return _technicianRole;
    }

    public Task<string?> CurrentBranchAsync() => _branch ??= LoadBranchAsync();

    private async Task<string?> LoadBranchAsync()
    {
        var session = http.HttpContext?.Session;
        if (UserId is not { } userId || session?.GetInt32("BranchUser") != userId ||
            session.GetInt32("BranchId") is not int branchId)
            return null;
        var access = await AccessAsync();
        if (!access.Active) return null;
        if(branchId==BranchContext.AllBranches)
            return access.Admin?UiText.Pick("All active branches","جميع الفروع النشطة"):null;
        var arabic = UiText.Arabic;
        var branch=await db.Branches.AsNoTracking()
            .Where(b => b.Id == branchId && b.Active &&
                (access.Admin || db.UserBranches.Any(x => x.UserId == userId && x.BranchId == b.Id)))
            .Select(b => new {Name=arabic && b.ArabicName != null && b.ArabicName != "" ? b.ArabicName : b.Name,
                GroupDigits=db.GeneralPreferences.Where(p=>p.BranchId==b.Id).Select(p=>(bool?)p.GroupDigits).FirstOrDefault()??true}).SingleOrDefaultAsync(Ct);
        GroupDigits=branch?.GroupDigits??true;
        return branch?.Name;
    }

    public async Task<bool> CanAsync(string module, string action)
    {
        if (MobileShopMode.AutomotiveModule(module) || !PermissionCatalog.Valid(module + "." + action)) return false;
        var access = await AccessAsync();
        if (!access.Active) return false;
        var settings = await SettingsAsync();
        if (settings == null || !PermissionCatalog.Enabled(module, settings)) return false;
        if (access.Admin) return true;
        // A technician role cannot gain branch-wide operational or financial access through extra grants.
        if (_technicianRole && (module!="JobCards" || action is not ("View" or "Edit"))) return false;
        return access.Grants.Contains(module + "." + action)
            && (action is not ("Add" or "Edit" or "Delete" or "Post" or "Reverse" or "Approve" or "Print" or "Receive" or "Export" or "Consolidated") || access.Grants.Contains(module + ".View"));
    }

    public async Task<bool> CanSeeMastersAsync()
    {
        foreach (var row in PermissionCatalog.Rows.Where(x => x.Module is not ("Sales" or "SalesQuotations" or "CustomerAccounts" or "Inventory" or "Purchase" or "SupplierAccounts" or "Expenses" or "CashBook" or "Reports" or "JobCards")))
            if (await CanAsync(row.Module, row.Actions.Contains("View") ? "View" : "Settings")) return true;
        return false;
    }

    // Use on every future branch-specific transaction and report. Admin still requires an active branch.
    public async Task<bool> CanUseBranchAsync(int branchId)
    {
        var access = await AccessAsync();
        if (!access.Active) return false;
        return await db.Branches.AsNoTracking().AnyAsync(b => b.Id == branchId && b.Active &&
            (access.Admin || db.UserBranches.Any(x => x.UserId == UserId && x.BranchId == b.Id)), Ct);
    }
}
