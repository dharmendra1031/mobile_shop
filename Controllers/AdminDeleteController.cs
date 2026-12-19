using System.Data;
using Garage_spare_parts.Data;
using Garage_spare_parts.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace Garage_spare_parts.Controllers;

[Authorize(Roles="Admin")]
public sealed class AdminDeleteController(AppDbContext db,AccessControl access,UserManager<AppUser> users,RoleManager<IdentityRole<int>> roles):Controller
{
    private static bool ProtectedRole(string? name) =>
        string.IsNullOrWhiteSpace(name) || name.Equals("Admin",StringComparison.OrdinalIgnoreCase) ||
        name.Equals("Super Admin",StringComparison.OrdinalIgnoreCase) ||
        PermissionCatalog.StandardRoles.Contains(name,StringComparer.OrdinalIgnoreCase);

    private async Task<AdminDeletePage?> Load(string module,int id,CancellationToken ct)
    {
        if(module=="Users")
        {
            var user=await db.Users.AsNoTracking().SingleOrDefaultAsync(x=>x.Id==id,ct);
            if(user==null || id==access.UserId || await db.Roles.AnyAsync(x=>x.Id==user.RoleId && x.Name=="Admin",ct)) return null;
            return new(module,id,user.UserName??"",user.ConcurrencyStamp??"");
        }
        var role=await db.Roles.AsNoTracking().SingleOrDefaultAsync(x=>x.Id==id,ct);
        return role==null || ProtectedRole(role.Name)?null:new(module,id,role.Name!,role.ConcurrencyStamp??"");
    }
    private IActionResult Back(string module,string? error=null)
    {
        if(error!=null) TempData["AdminDeleteError"]=error;
        return RedirectToAction("Index",module);
    }
    [HttpGet]
    public async Task<IActionResult> Confirm(string module,int id,CancellationToken ct)
    {
        if(!ModelState.IsValid || module is not ("Users" or "Roles") || id<=0) return BadRequest();
        if(!await access.IsAdminAsync()) return Forbid();
        var page=await Load(module,id,ct);
        return page==null?NotFound():View(page);
    }
    [HttpPost,ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(string module,int id,string version,bool confirmed,CancellationToken ct)
    {
        if(!ModelState.IsValid || module is not ("Users" or "Roles") || id<=0 || !confirmed || string.IsNullOrWhiteSpace(version) || version.Length>256) return BadRequest();
        if(!await access.IsAdminAsync()) return Forbid();
        await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct);
        var blocked=UiText.Pick("Record is linked to existing history or assignments. Keep it instead.","السجل مرتبط بتاريخ أو تعيينات قائمة. احتفظ به.");
        try
        {
            var page=await Load(module,id,ct);
            if(page==null) return NotFound();
            if(page.Version!=version) return Back(module,UiText.Pick("Record changed; reopen it.","تم تغيير السجل؛ افتحه مجدداً."));
            // Only authorization metadata is allowed to cascade. Operational history must never be removed.
            var expected=module=="Users"?"UserBranches":"RolePermissions";
            var unsafeKeys=await db.Database.SqlQuery<int>($"""
                SELECT COUNT(*) AS Value FROM sys.foreign_keys
                WHERE referenced_object_id=OBJECT_ID({"dbo."+module})
                AND (is_disabled=1 OR (delete_referential_action<>0 AND
                    (delete_referential_action<>1 OR OBJECT_NAME(parent_object_id)<>{expected})))
                """).SingleAsync(ct);
            if(unsafeKeys!=0) return Back(module,blocked);
            IdentityResult result;
            if(module=="Users")
            {
                if(await db.LoginAudits.AnyAsync(x=>x.UserId==id,ct) || await db.AccessAudits.AnyAsync(x=>x.ActorId==id,ct))
                    return Back(module,blocked);
                var user=await users.FindByIdAsync(id.ToString(System.Globalization.CultureInfo.InvariantCulture));
                if(user==null || user.ConcurrencyStamp!=version || await users.IsInRoleAsync(user,"Admin")) return NotFound();
                result=await users.DeleteAsync(user);
            }
            else
            {
                if(await db.Users.AnyAsync(x=>x.RoleId==id,ct)) return Back(module,blocked);
                var role=await roles.FindByIdAsync(id.ToString(System.Globalization.CultureInfo.InvariantCulture));
                if(role==null || role.ConcurrencyStamp!=version || ProtectedRole(role.Name)) return NotFound();
                result=await roles.DeleteAsync(role);
            }
            if(!result.Succeeded) return Back(module,blocked);
            db.AccessAudits.Add(new AccessAudit {ActorId=access.UserId,TargetId=id,TargetType=module=="Users"?"User":"Role",
                Action="Master permanently deleted",Details=System.Text.Json.JsonSerializer.Serialize(new {page.Name}),ChangedUtc=DateTime.UtcNow});
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
            TempData["Message"]=UiText.Pick("Record permanently deleted.","تم حذف السجل نهائياً.");
        }
        catch(DbUpdateException e) when(e.InnerException is SqlException {Number:547 or 1205 or 1222}) {return Back(module,blocked);}
        catch(SqlException e) when(e.Number is 547 or 1205 or 1222) {return Back(module,blocked);}
        return Back(module);
    }
}
