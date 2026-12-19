using System.Data;
using Garage_spare_parts.Data;
using Garage_spare_parts.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace Garage_spare_parts.Controllers;

[Authorize]
public sealed class MasterDeleteController(AppDbContext db,AccessControl access):Controller
{
    private async Task<bool> Allowed(MasterDeleteTarget target) =>
        target.Operational ? await access.IsAdminAsync() && await access.CanAsync("Settings","Settings") :
        await access.CanAsync(target.Module,"View") && await access.CanAsync(target.Module,"Delete");

    private int BranchId => HttpContext.Session.GetInt32("BranchId")!.Value;

    private Task<MasterDeleteRow?> Find(MasterDeleteTarget target,int id,CancellationToken ct)
    {
        // Table and column names are exclusively from the fixed catalogue; all request values are parameters.
        var code=target.Table=="Vehicles"?"[Number]":"[Code]";
        var name=target.Table=="Vehicles"?"[Number]":"[Name]";
        var kind=target.Kind.HasValue?" AND [Kind]=@kind":target.Operational?" AND BranchId=@branch":"";
        var sql=$"SELECT Id,{code} AS Code,{name} AS Name,RowVersion FROM dbo.[{target.Table}] WHERE Id=@id{kind}";
        return db.Database.SqlQueryRaw<MasterDeleteRow>(sql,new SqlParameter("@id",id),new SqlParameter("@kind",(int?)target.Kind??0),new SqlParameter("@branch",BranchId)).SingleOrDefaultAsync(ct);
    }

    private async Task<bool> EnabledRecord(MasterDeleteTarget target,int id,CancellationToken ct)
    {
        if(target.Module!="GarageServices") return true;
        var settings=await access.SettingsAsync();
        var enabled=settings?.EnabledServices()??[];
        return await db.GarageServices.AnyAsync(x=>x.Id==id && enabled.Contains(x.Module),ct);
    }

    private IActionResult Back(MasterDeleteTarget target) =>
        RedirectToAction("Index",target.Controller,new {kind=target.Kind});

    [HttpGet]
    public async Task<IActionResult> Confirm(string module,int id,CancellationToken ct)
    {
        var target=MasterDeleteTarget.Find(module);
        if(!ModelState.IsValid || target==null || id<=0) return BadRequest();
        if(!await Allowed(target)) return Forbid();
        if(!await EnabledRecord(target,id,ct)) return NotFound();
        var row=await Find(target,id,ct);
        return row==null?NotFound():View(new MasterDeletePage(target,row));
    }

    [HttpPost,ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(string module,int id,byte[]? version,bool confirmed,CancellationToken ct)
    {
        var target=MasterDeleteTarget.Find(module);
        if(!ModelState.IsValid || target==null || id<=0 || version is not {Length:8} || !confirmed) return BadRequest();
        if(!await Allowed(target)) return Forbid();
        await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct);
        try
        {
            if(!await EnabledRecord(target,id,ct)) return NotFound();
            var row=await Find(target,id,ct);
            if(row==null) return NotFound();
            if(!row.RowVersion.SequenceEqual(version))
            {
                TempData["MasterDeleteError"]=UiText.Pick("Record changed. Reopen it before deleting.","تم تعديل السجل. افتحه مجدداً قبل الحذف.");
                return Back(target);
            }
            if(target.ProtectedCode(row.Code) || (target.Module=="Branches" && HttpContext.Session.GetInt32("BranchId")==id))
            {
                TempData["MasterDeleteError"]=UiText.Pick("This system record cannot be deleted.","لا يمكن حذف سجل النظام هذا.");
                return Back(target);
            }
            if(target.Operational)
            {
                // Preserve at least one terminal and one profile per configured paper kind.
                var canRemove=target.Module=="PosTerminals"
                    ? await db.PosTerminals.AnyAsync(x=>x.BranchId==BranchId && x.Id!=id && x.Active,ct)
                    : await db.PrintProfiles.AnyAsync(x=>x.BranchId==BranchId && x.Id!=id && x.Active &&
                        db.PrintProfiles.Any(y=>y.Id==id && y.BranchId==BranchId && y.Kind==x.Kind),ct);
                if(!canRemove)
                {
                    TempData["MasterDeleteError"]=UiText.Pick("Configure another active terminal or print profile of this type before deleting.","اضبط جهازاً أو ملف طباعة نشطاً آخر من النوع نفسه قبل الحذف.");
                    return Back(target);
                }
            }
            // Fail closed if a deployment has altered referential integrity to allow cascades or disabled constraints.
            var unsafeKeys=await db.Database.SqlQuery<int>($"""
                SELECT COUNT(*) AS Value FROM sys.foreign_keys
                WHERE referenced_object_id=OBJECT_ID({"dbo."+target.Table})
                AND (delete_referential_action<>0 OR is_disabled=1 OR is_not_trusted=1)
                """).SingleAsync(ct);
            if(unsafeKeys!=0)
            {
                TempData["MasterDeleteError"]=UiText.Pick("Database references must be protected before deleting.","يجب حماية مراجع قاعدة البيانات قبل الحذف.");
                return Back(target);
            }
            // Explicit constant SQL for each allowed table. Request values remain parameters.
            var deleteSql=target.Table switch
            {
                "Branches"=>"DELETE FROM dbo.Branches WHERE Id=@id AND RowVersion=@version",
                "Customers"=>"DELETE FROM dbo.Customers WHERE Id=@id AND RowVersion=@version",
                "Suppliers"=>"DELETE FROM dbo.Suppliers WHERE Id=@id AND RowVersion=@version",
                "Products"=>"DELETE FROM dbo.Products WHERE Id=@id AND RowVersion=@version",
                "Vehicles"=>"DELETE FROM dbo.Vehicles WHERE Id=@id AND RowVersion=@version",
                "Technicians"=>"DELETE FROM dbo.Technicians WHERE Id=@id AND RowVersion=@version",
                "GarageServices"=>"DELETE FROM dbo.GarageServices WHERE Id=@id AND RowVersion=@version",
                "Lookups"=>"DELETE FROM dbo.Lookups WHERE Id=@id AND RowVersion=@version AND Kind=@kind",
                "PosTerminals"=>"DELETE FROM dbo.PosTerminals WHERE Id=@id AND RowVersion=@version AND BranchId=@branch",
                "PrintProfiles"=>"DELETE FROM dbo.PrintProfiles WHERE Id=@id AND RowVersion=@version AND BranchId=@branch",
                _=>throw new InvalidOperationException("Unsupported master table.")
            };
            var count=await db.Database.ExecuteSqlRawAsync(
                deleteSql,
                new object[]{new SqlParameter("@id",id),new SqlParameter("@version",SqlDbType.Binary,8){Value=version},new SqlParameter("@kind",(int?)target.Kind??0),new SqlParameter("@branch",BranchId)},ct);
            if(count!=1)
            {
                TempData["MasterDeleteError"]=UiText.Pick("Record changed. Reopen it before deleting.","تم تعديل السجل. افتحه مجدداً قبل الحذف.");
                return Back(target);
            }
            db.AccessAudits.Add(new AccessAudit {ActorId=access.UserId,TargetId=id,TargetType=target.Controller,
                Action="Master permanently deleted",Details=System.Text.Json.JsonSerializer.Serialize(new {target.Module,row.Code,row.Name,BranchId=HttpContext.Session.GetInt32("BranchId")}),ChangedUtc=DateTime.UtcNow});
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
            TempData["Message"]=UiText.Pick("Record permanently deleted.","تم حذف السجل نهائياً.");
        }
        catch(SqlException e) when(e.Number is 547 or 1205 or 1222)
        {
            TempData["MasterDeleteError"]=UiText.Pick("Cannot delete a linked or busy record. Keep its history and deactivate it instead, or retry if busy.","لا يمكن حذف سجل مرتبط أو مشغول. احتفظ بسجله وعطله أو أعد المحاولة.");
        }
        return Back(target);
    }
}
