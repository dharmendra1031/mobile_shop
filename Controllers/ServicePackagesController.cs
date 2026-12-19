using Garage_spare_parts.Data;
using Garage_spare_parts.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
namespace Garage_spare_parts.Controllers;

[Authorize]
public class ServicePackagesController(AppDbContext db,AccessControl access) : Controller
{
    private IQueryable<ServicePackageInput> Headers()=>db.Database.SqlQueryRaw<ServicePackageInput>("SELECT Id,Code,Name,ArabicName,FixedPrice,Active,RowVersion FROM dbo.ServicePackages");
    [HttpGet]
    public async Task<IActionResult> Index(string? q,int page=1,CancellationToken ct=default)
    {
        q=q?.Trim()??"";
        if(!ModelState.IsValid || q.Length>150) return BadRequest();
        page=Math.Clamp(page,1,100000);
        var listQuery=Headers().Where(x=>x.Code.StartsWith(q)||x.Name.StartsWith(q)||(x.ArabicName!=null&&x.ArabicName.StartsWith(q)))
            .OrderBy(x=>x.Code);
        page=await Garage_spare_parts.Data.ListPaging.PrepareAsync(this,listQuery,page,ct);
        var rows=await listQuery.Skip((page-1)*10).Take(11).ToListAsync(ct);
        return View(new ServicePackageList(q,page,rows.Count>10,rows.Take(10).ToList()));
    }
    [HttpGet]
    public async Task<IActionResult> Edit(int id=0,CancellationToken ct=default)
    {
        var header=id==0?new ServicePackageInput():await Headers().SingleOrDefaultAsync(x=>x.Id==id,ct);
        if(header is null) return NotFound();
        return View(await Page(header,ct));
    }
    private async Task<ServicePackageEdit> Page(ServicePackageInput header,CancellationToken ct)
    {
        if(header.Id==0)return new(header,[]);
        var lines=await db.Database.SqlQuery<ServicePackageLine>($"""
            SELECT l.Id,l.ServiceId,l.ProductId,COALESCE(s.Name,p.Name) Name,l.Quantity,
             CONVERT(decimal(28,3),COALESCE(s.ServicePrice+s.LabourCharge,p.SellingPrice)) Rate,
             CONVERT(bit,CASE WHEN s.Id IS NOT NULL AND s.Active=1 AND
               CASE s.Module WHEN 1 THEN m.GeneralService WHEN 2 THEN m.Mechanical WHEN 3 THEN m.Electrical WHEN 4 THEN m.ComputerDiagnosis WHEN 5 THEN m.AirConditioning WHEN 6 THEN m.TyreWheel WHEN 7 THEN m.Battery WHEN 8 THEN m.BodyPaint WHEN 9 THEN m.WashDetailing WHEN 10 THEN m.MobileGarage ELSE 0 END=1
               OR p.Id IS NOT NULL AND p.Active=1 AND m.SpareParts=1 AND m.Inventory=1 THEN 1 ELSE 0 END) Enabled
            FROM dbo.ServicePackageLines l LEFT JOIN dbo.GarageServices s ON s.Id=l.ServiceId
            LEFT JOIN dbo.Products p ON p.Id=l.ProductId CROSS JOIN dbo.ModuleSettings m WHERE l.PackageId={header.Id} AND m.Id=1
            """).OrderBy(x=>x.Id).ToListAsync(ct);
        return new(header,lines);
    }
    private void Audit(int id,string action,string? details=null)=>db.AccessAudits.Add(new AccessAudit{ActorId=access.UserId,TargetId=id,TargetType="ServicePackage",Action=action,Details=details,ChangedUtc=DateTime.UtcNow});
    [HttpPost]
    public async Task<IActionResult> Edit(ServicePackageInput input,CancellationToken ct)
    {
        if(input.Id<0 || (input.Id>0 && input.RowVersion is not {Length:8})) return BadRequest();
        ModelState.Remove(nameof(input.Code));
        if(string.IsNullOrWhiteSpace(input.Name)) ModelState.AddModelError(nameof(input.Name),UiText.Pick("Enter name.","أدخل الاسم."));
        if(!ModelState.IsValid)return View(await Page(input,ct));
        input.Name=input.Name.Trim();input.ArabicName=MasterCodes.Arabic(input.Name,input.ArabicName);
        try
        {
            await using var tx=await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable,ct);
            if(!await MasterDuplicateRules.LockAsync(db,"ServicePackages",ct))
                return Conflict(UiText.Pick("Package save is busy. Retry.","حفظ الباقة مشغول. حاول مرة أخرى."));
            if(await Headers().AnyAsync(x=>x.Id!=input.Id && x.Name==input.Name,ct))
            {
                ModelState.AddModelError(nameof(input.Name),UiText.Pick("Service package name already exists.","اسم باقة الخدمة موجود بالفعل."));
                return View(await Page(input,ct));
            }
            if(input.Id>0)
            {
                var previous=await Headers().SingleOrDefaultAsync(x=>x.Id==input.Id,ct);
                if(previous==null)return NotFound();
                if(previous.Active!=input.Active)
                {
                    if(!await access.CanAsync("GarageServices","Delete"))return Forbid();
                    Audit(input.Id,input.Active?"Master reactivated":"Master deactivated",
                        System.Text.Json.JsonSerializer.Serialize(new{Previous=previous.Active,Current=input.Active}));
                }
            }
            if(input.Id==0)
            {
                input.Code=await MasterCodes.NextAsync(db,"ServicePackages",ct);
                await db.Database.ExecuteSqlInterpolatedAsync($"INSERT dbo.ServicePackages(Code,Name,ArabicName,FixedPrice,Active) VALUES({input.Code},{input.Name},{input.ArabicName},{input.FixedPrice},{input.Active})",ct);
                input.Id=await Headers().Where(x=>x.Code==input.Code).Select(x=>x.Id).SingleAsync(ct);
            }
            else if(await db.Database.ExecuteSqlInterpolatedAsync($"UPDATE dbo.ServicePackages SET Name={input.Name},ArabicName={input.ArabicName},FixedPrice={input.FixedPrice},Active={input.Active} WHERE Id={input.Id} AND RowVersion={input.RowVersion}",ct)!=1)
                return Conflict(UiText.Pick("Package changed. Reload.","تغيرت الباقة. أعد التحميل."));
            Audit(input.Id,"Service package saved");
            await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);
        }
        catch(SqlException e) when(e.Number is 2601 or 2627 or 1205 or 547)
        {
            return Conflict(UiText.Pick("Package could not be saved. Check code and price, then reload.","تعذر حفظ الباقة. تحقق من الرمز والسعر ثم أعد التحميل."));
        }
        return RedirectToAction(nameof(Edit),new{id=input.Id});
    }
    [HttpPost]
    public async Task<IActionResult> Line(ServicePackageLineInput input,CancellationToken ct)
    {
        if(!ModelState.IsValid || input.Version is not {Length:8})return BadRequest();
        try
        {
            await using var tx=await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable,ct);
            if(await db.Database.ExecuteSqlInterpolatedAsync($"UPDATE dbo.ServicePackages SET Active=Active WHERE Id={input.Id} AND RowVersion={input.Version}",ct)!=1)
                return Conflict(UiText.Pick("Package changed. Reload.","تغيرت الباقة. أعد التحميل."));
            if(input.LineId.HasValue)
            {
                if(await db.Database.ExecuteSqlInterpolatedAsync($"DELETE dbo.ServicePackageLines WHERE Id={input.LineId} AND PackageId={input.Id}",ct)!=1)return NotFound();
            }
            else
            {
                if(input.ServiceId.HasValue==input.ProductId.HasValue)return BadRequest();
                var settings=await db.BusinessSettings.AsNoTracking().SingleAsync(x=>x.Id==1,ct);
                var modules=settings.EnabledServices();
                if(input.ServiceId.HasValue && !await db.GarageServices.AnyAsync(x=>x.Id==input.ServiceId&&x.Active&&modules.Contains(x.Module),ct))return BadRequest();
                if(input.ProductId.HasValue && (!settings.SpareParts||!settings.Inventory||!await db.Products.AnyAsync(x=>x.Id==input.ProductId&&x.Active,ct)))return BadRequest();
                if(await db.Database.SqlQuery<int>($"SELECT COUNT(*) [Value] FROM dbo.ServicePackageLines WHERE PackageId={input.Id}").SingleAsync(ct)>=100)return BadRequest();
                await db.Database.ExecuteSqlInterpolatedAsync($"INSERT dbo.ServicePackageLines(PackageId,ServiceId,ProductId,Quantity) VALUES({input.Id},{input.ServiceId},{input.ProductId},{input.Quantity})",ct);
            }
            Audit(input.Id,input.LineId.HasValue?"Service package line removed":"Service package line added");
            await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);
        }
        catch(SqlException e) when(e.Number is 2601 or 2627 or 1205 or 547)
        {
            return Conflict(UiText.Pick("Check for duplicate or invalid package lines; reload.","تحقق من البنود المكررة أو غير الصالحة وأعد التحميل."));
        }
        return RedirectToAction(nameof(Edit),new{id=input.Id});
    }
}
