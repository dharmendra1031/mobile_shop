using Garage_spare_parts.Data;
using Garage_spare_parts.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Garage_spare_parts.Controllers;

[Authorize(Roles = "Admin")]
public class RolesController(AppDbContext db, RoleManager<IdentityRole<int>> roles, AccessControl access) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken ct,int page=1)
    {
        var query=db.Roles.AsNoTracking().OrderBy(x=>x.Name).ThenBy(x=>x.Id);
        page=await Garage_spare_parts.Data.ListPaging.PrepareAsync(this,query,page,ct);
        return View(await query.Skip((page-1)*10).Take(10).ToListAsync(ct));
    }

    [HttpGet]
    public async Task<IActionResult> Edit(int id)
    {
        if (id == 0) return View(new RoleInput());
        var role = await roles.FindByIdAsync(id.ToString(System.Globalization.CultureInfo.InvariantCulture));
        if (role == null || role.Name == "Admin") return NotFound();
        return View(new RoleInput { Id = role.Id, Name = role.Name!, Version = role.ConcurrencyStamp,
            Permissions = await RolePermissionStore.ReadAsync(db,role.Id,HttpContext.RequestAborted) });
    }

    [HttpPost]
    public async Task<IActionResult> Edit(RoleInput input, CancellationToken ct)
    {
        input.Name = input.Name?.Trim() ?? "";
        if (input.Name.Length == 0) ModelState.AddModelError(nameof(input.Name), UiText.Get("Enter a role name."));
        if (string.Equals(input.Name, "Admin", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(input.Name, "Super Admin", StringComparison.OrdinalIgnoreCase))
            ModelState.AddModelError(nameof(input.Name), UiText.Get("This name is reserved for the system administrator."));
        var permissions = input.Permissions.Distinct(StringComparer.Ordinal).Where(p=>!PermissionCatalog.Rows.Any(row=>MobileShopMode.AutomotiveModule(row.Module) && row.Actions.Any(action=>p==row.Module+"."+action))).ToArray();
        if (permissions.Any(x => !PermissionCatalog.Valid(x)))
            ModelState.AddModelError("", UiText.Get("An unknown permission was submitted."));
        foreach (var row in PermissionCatalog.Rows)
            if ((permissions.Contains(row.Module + ".Add") || permissions.Contains(row.Module + ".Edit") || permissions.Contains(row.Module + ".Delete") || permissions.Contains(row.Module + ".Post") || permissions.Contains(row.Module + ".Reverse") || permissions.Contains(row.Module + ".Print") || permissions.Contains(row.Module + ".Approve") || permissions.Contains(row.Module + ".Receive") || permissions.Contains(row.Module + ".Export") || permissions.Contains(row.Module + ".Consolidated")) &&
                !permissions.Contains(row.Module + ".View"))
                ModelState.AddModelError("", UiText.Get(row.Label) + " — " + UiText.Pick("View permission is required for transaction actions.", "صلاحية العرض مطلوبة لإجراءات المعاملات."));
        if (!ModelState.IsValid) return View(input);

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var creating = input.Id == 0;
        var role = creating ? new IdentityRole<int>(input.Name) : await roles.FindByIdAsync(input.Id.ToString(System.Globalization.CultureInfo.InvariantCulture));
        if (role == null || role.Name == "Admin") return NotFound();
        if (!creating && role.ConcurrencyStamp != input.Version)
        {
            ModelState.AddModelError("", UiText.Get("Role changed. Reopen it before saving."));
            return View(input);
        }
        var priorName = creating ? "" : role.Name;
        var oldPermissions = creating ? Array.Empty<string>() : await RolePermissionStore.ReadAsync(db,role.Id,ct);
        role.Name = input.Name;
        // Force optimistic concurrency even when the name has not changed.
        var result = creating ? await roles.CreateAsync(role) : await roles.UpdateAsync(role);
        if (!Check(result)) return View(input);
        await RolePermissionStore.ReplaceAsync(db,role.Id,permissions,ct);
        db.AccessAudits.Add(new AccessAudit
        {
            ActorId = access.UserId, TargetId = role.Id, TargetType = "Role", Action = creating ? "Role created" : "Role updated",
            Details = System.Text.Json.JsonSerializer.Serialize(new { priorName, Name = input.Name, Old = oldPermissions, New = permissions }),
            ChangedUtc = DateTime.UtcNow
        });
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        TempData["Message"] = "Role saved.";
        return RedirectToAction(nameof(Index));
    }

    private bool Check(IdentityResult result)
    {
        foreach (var error in result.Errors) ModelState.AddModelError("", error.Description);
        return result.Succeeded;
    }
}
