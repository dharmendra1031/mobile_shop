using Garage_spare_parts.Data;
using Garage_spare_parts.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;

namespace Garage_spare_parts.Controllers;

[Authorize(Roles = "Admin")]
public class UsersController(AppDbContext db, UserManager<AppUser> users, RoleManager<IdentityRole<int>> roles, AccessControl access) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index(string? q, int page = 1, CancellationToken ct = default)
    {
        q = q?.Trim();
        if (q?.Length > 150) return BadRequest();
        page = Math.Clamp(page, 1, 100000);
        var query = db.Users.AsNoTracking();
        if (!string.IsNullOrEmpty(q)) query = query.Where(x => (x.UserName != null && x.UserName.StartsWith(q)) || (x.Name != null && x.Name.StartsWith(q)) || (x.ArabicName != null && x.ArabicName.StartsWith(q)) || (x.Mobile != null && x.Mobile.StartsWith(q)));
        var listQuery=query.OrderBy(x => x.UserName).ThenBy(x => x.Id);
        page=await Garage_spare_parts.Data.ListPaging.PrepareAsync(this,listQuery,page,ct);
        var rows=await listQuery.Skip((page-1)*10).Take(11)
            .Select(x => new UserListRow(x.Id, x.UserName!, x.LockoutEnd == DateTimeOffset.MaxValue,
                db.Roles.Any(r => r.Id == x.RoleId && r.Name == "Admin"), x.Name, x.ArabicName, x.Mobile,
                x.CivilId == null ? null : x.CivilId.Substring(8),
                db.Roles.Where(r => r.Id == x.RoleId).Select(r => r.Name).FirstOrDefault() ?? ""))
            .ToListAsync(ct);
        return View(new UserList(q, page, rows.Count>10, rows.Take(10).ToList()));
    }

    [HttpGet]
    public async Task<IActionResult> Edit(int id, CancellationToken ct)
    {
        if (id == 0) return await EditView(new UserInput(), ct);
        var user = await users.FindByIdAsync(id.ToString(System.Globalization.CultureInfo.InvariantCulture));
        if (user == null || await users.IsInRoleAsync(user, "Admin")) return NotFound();
        var assigned = await db.UserBranches.Where(x => x.UserId == id)
            .Select(x => x.BranchId).Take(2).ToArrayAsync(ct);
        if (assigned.Length > 1)
            ModelState.AddModelError(nameof(UserInput.BranchId), UiText.Pick(
                "This user has multiple branches. Select the one to keep.",
                "هذا المستخدم مرتبط بعدة فروع. اختر الفرع الذي تريد الاحتفاظ به."));
        return await EditView(new UserInput
        {
            Id = user.Id, UserName = user.UserName!, RoleId = user.RoleId,
            Name = user.Name ?? "", ArabicName = user.ArabicName, Mobile = user.Mobile, CivilId = user.CivilId,
            Active = user.LockoutEnd != DateTimeOffset.MaxValue, Version = user.ConcurrencyStamp,
            BranchId = assigned.Length == 1 ? assigned[0] : null
        }, ct);
    }

    [HttpPost]
    public async Task<IActionResult> Edit(UserInput input, CancellationToken ct)
    {
        var creating = input.Id == 0;
        var role = input.RoleId <= 0 ? null : await roles.FindByIdAsync(input.RoleId.ToString(System.Globalization.CultureInfo.InvariantCulture));
        if (role == null || role.Name == "Admin")
            ModelState.AddModelError(nameof(input.RoleId), UiText.Get("Select a non-administrator role."));
        if (creating && string.IsNullOrWhiteSpace(input.Password))
            ModelState.AddModelError(nameof(input.Password), UiText.Get("Enter a password for the new account."));
        var branchId = input.BranchId.GetValueOrDefault();
        var form = await Request.ReadFormAsync(ct);
        if (form[nameof(input.BranchId)].Count != 1 || branchId <= 0 ||
            !await db.Branches.AnyAsync(x => x.Id == branchId && x.Active, ct))
            ModelState.AddModelError(nameof(input.BranchId),
                UiText.Pick("Select one active branch.", "اختر فرعًا نشطًا واحدًا."));
        if (!ModelState.IsValid) return await EditView(input, ct);

        var mobile = string.IsNullOrWhiteSpace(input.Mobile) ? null : input.Mobile.Trim();
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        // Serialize profile saves across all branches; keep the lock until the user transaction commits.
        if (mobile != null && !await UserMobileRules.LockAsync(db, ct))
        {
            ModelState.AddModelError(nameof(input.Mobile), UiText.Pick("User save is busy. Please try again.", "حفظ المستخدم مشغول. حاول مرة أخرى."));
            return await EditView(input, ct);
        }
        var user = creating ? new AppUser { UserName = input.UserName.Trim(), LockoutEnabled = true } :
            await users.FindByIdAsync(input.Id.ToString(System.Globalization.CultureInfo.InvariantCulture));
        if (user == null || (!creating && await users.IsInRoleAsync(user, "Admin"))) return NotFound();
        if (!creating && user.ConcurrencyStamp != input.Version)
        {
            ModelState.AddModelError("", UiText.Get("Account changed. Reopen it before saving."));
            return await EditView(input, ct);
        }
        if (mobile != null && await UserMobileRules.Conflicts(db.Users.AsNoTracking(), input.Id, mobile).AnyAsync(ct))
        {
            ModelState.AddModelError(nameof(input.Mobile), UiText.Pick("Mobile number already exists.", "رقم الهاتف مستخدم بالفعل."));
            return await EditView(input, ct);
        }
        var oldName = creating ? null : user.UserName;
        var oldActive = creating ? (bool?)null : user.LockoutEnd != DateTimeOffset.MaxValue;
        var priorBranches = creating ? Array.Empty<UserBranch>() :
            await db.UserBranches.Where(x => x.UserId == user.Id).ToArrayAsync(ct);
        var priorRoles = creating ? Array.Empty<string>() : (await users.GetRolesAsync(user)).ToArray();

        var name = input.Name.Trim();
        var arabic = MasterCodes.Arabic(name, input.ArabicName);
        var profileChanged = user.Name != name || user.ArabicName != arabic || user.Mobile != mobile || user.CivilId != input.CivilId;
        user.Name = name;
        user.ArabicName = arabic;
        user.Mobile = mobile;
        user.CivilId = input.CivilId;
        user.UserName = input.UserName.Trim();
        user.RoleId = role!.Id;
        user.LockoutEnabled = true;
        if (!input.Active) user.LockoutEnd = DateTimeOffset.MaxValue;
        else if (user.LockoutEnd == DateTimeOffset.MaxValue) user.LockoutEnd = null;
        var result = creating ? await users.CreateAsync(user, input.Password!) : await users.UpdateAsync(user);
        if (!Check(result)) return await EditView(input, ct);
        if (!creating && !string.IsNullOrWhiteSpace(input.Password))
        {
            var token = await users.GeneratePasswordResetTokenAsync(user);
            if (!Check(await users.ResetPasswordAsync(user, token, input.Password))) return await EditView(input, ct);
        }
        db.UserBranches.RemoveRange(priorBranches.Where(x => x.BranchId != branchId));
        if (!priorBranches.Any(x => x.BranchId == branchId))
            db.UserBranches.Add(new UserBranch { UserId = user.Id, BranchId = branchId });
        if (!Check(await users.UpdateSecurityStampAsync(user))) return await EditView(input, ct);
        db.AccessAudits.Add(new AccessAudit
        {
            ActorId = access.UserId, TargetId = user.Id, TargetType = "User", Action = creating ? "User created" : "User updated",
            Details = System.Text.Json.JsonSerializer.Serialize(new { oldName, input.UserName, oldActive, input.Active,
                OldRoles = priorRoles, Role = role.Name, OldBranches = priorBranches.Select(x => x.BranchId),
                Branches = new[] { branchId }, ProfileChanged = profileChanged, PasswordReset = !creating && !string.IsNullOrWhiteSpace(input.Password) }),
            ChangedUtc = DateTime.UtcNow
        });
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        TempData["Message"] = "User saved.";
        return RedirectToAction(nameof(Index));
    }

    private async Task<IActionResult> EditView(UserInput input, CancellationToken ct)
    {
        ViewData["Roles"] = new SelectList(await db.Roles.AsNoTracking().Where(x => x.Name != "Admin")
            .OrderBy(x => x.Name).ToListAsync(ct), "Id", "Name");
        ViewData["Branches"] = await db.Branches.AsNoTracking().Where(x => x.Active).OrderBy(x => x.Code).ToListAsync(ct);
        return View("Edit", input);
    }

    private bool Check(IdentityResult result)
    {
        foreach (var error in result.Errors) ModelState.AddModelError("", error.Description);
        return result.Succeeded;
    }
}
