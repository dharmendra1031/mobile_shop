using Garage_spare_parts.Data;
using Garage_spare_parts.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace Garage_spare_parts.Controllers;

[Authorize]
public class GarageServicesController(AppDbContext db, AccessControl access) : Controller
{
    public async Task<IActionResult> Index(string? q, int page = 1, CancellationToken ct = default, GarageServiceModule? serviceModule=null)
    {
        var settings = await db.BusinessSettings.AsNoTracking().SingleOrDefaultAsync(x => x.Id == 1 && x.Garage, ct);
        if (settings == null) return NotFound();
        q = q?.Trim();
        if (q?.Length > 150) return BadRequest();
        page = Math.Clamp(page, 1, 100000);
        var enabled = settings.EnabledServices();
        if (enabled.Length == 0 || serviceModule.HasValue && !enabled.Contains(serviceModule.Value)) return NotFound();
        if(!ModelState.IsValid) return BadRequest();
        ViewData["ServiceModuleFilter"]=serviceModule;
        var arabic = UiText.Arabic;
        var query = db.GarageServices.AsNoTracking().Where(x => enabled.Contains(x.Module));
        if(serviceModule.HasValue) query=query.Where(x=>x.Module==serviceModule.Value);
        if (!string.IsNullOrEmpty(q)) query = query.Where(x => x.Code.StartsWith(q) || x.Name.StartsWith(q) || (x.ArabicName != null && x.ArabicName.StartsWith(q)));
        var listQuery=query.OrderBy(x => x.Code).ThenBy(x => x.Id);
        page=await Garage_spare_parts.Data.ListPaging.PrepareAsync(this,listQuery,page,ct);
        var rows=await listQuery.Skip((page-1)*10).Take(11)
            .Select(x => new MasterRow(x.Id, x.Code, arabic && x.ArabicName != null && x.ArabicName != "" ? x.ArabicName : x.Name, arabic ? (x.ArabicName != null && x.ArabicName != "" ? x.Name : null) : x.ArabicName, x.Active)).ToListAsync(ct);
        return View("MasterIndex", new MasterList("Garage services", q, page, rows.Count > 10, rows.Take(10).ToList()));
    }

    [HttpGet]
    public async Task<IActionResult> Edit(int id = 0, CancellationToken ct = default, GarageServiceModule? serviceModule=null)
    {
        var settings = await db.BusinessSettings.AsNoTracking().SingleOrDefaultAsync(x => x.Id == 1 && x.Garage, ct);
        if (settings == null) return NotFound();
        var enabled = settings.EnabledServices();
        if (enabled.Length == 0) return NotFound();
        ViewData["EnabledServices"] = enabled;
        if(!ModelState.IsValid || serviceModule.HasValue && !enabled.Contains(serviceModule.Value)) return BadRequest();
        var item = id == 0 ? new GarageService {Module=serviceModule??default} : await db.GarageServices.AsNoTracking().SingleOrDefaultAsync(x => x.Id == id, ct);
        if (item != null && id != 0 && !enabled.Contains(item.Module)) return NotFound();
        if(item!=null && id>0 && item.Module==GarageServiceModule.MobileGarage)
            item.MobileChargeType=await db.Database.SqlQuery<int>($"SELECT ChargeType AS Value FROM dbo.MobileServiceChargeTypes WHERE ServiceId={id}").SingleOrDefaultAsync(ct);
        return item == null ? NotFound() : View(item);
    }

    [HttpPost]
    public async Task<IActionResult> Edit(GarageService input, CancellationToken ct)
    {
        var settings = await db.BusinessSettings.AsNoTracking().SingleOrDefaultAsync(x => x.Id == 1 && x.Garage, ct);
        if (settings == null) return NotFound();
        var enabled = settings.EnabledServices();
        if (enabled.Length == 0) return NotFound();
        ViewData["EnabledServices"] = enabled;
        ModelState.Remove(nameof(input.Code)); // The server allocates codes.
        if (!ModelState.IsValid) return View(input);
        input.Name = input.Name.Trim();
        input.ArabicName = MasterCodes.Arabic(input.Name,input.ArabicName);
        if (!enabled.Contains(input.Module))
            ModelState.AddModelError(nameof(input.Module), "Select an enabled garage service module.");
        if(input.Module==GarageServiceModule.MobileGarage && input.MobileChargeType is <1 or >3)
            ModelState.AddModelError(nameof(input.MobileChargeType),UiText.Pick("Select the mobile charge type.","اختر نوع رسوم الورشة المتنقلة."));
        if(input.Module!=GarageServiceModule.MobileGarage)input.MobileChargeType=0;
        if (!ModelState.IsValid) return View(input);
        await using var tx=await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable,ct);
        if(!await MasterDuplicateRules.LockAsync(db,"GarageServices",ct))
        {
            ModelState.AddModelError("",UiText.Pick("Records are busy. Please retry.","السجلات مشغولة. حاول مرة أخرى."));
            return View(input);
        }
        if(await db.GarageServices.AsNoTracking().AnyAsync(x=>x.Id!=input.Id && x.Module==input.Module && x.Name==input.Name,ct))
        {
            ModelState.AddModelError(nameof(input.Name),UiText.Pick("Service name already exists in this category.","اسم الخدمة موجود بالفعل في هذه الفئة."));
            return View(input);
        }
        GarageService saved;
        if (input.Id == 0)
        {
            input.Code = await MasterCodes.NextAsync(db,"GarageServices",ct);
            input.RowVersion = null;
            db.GarageServices.Add(input);
            saved=input;
        }
        else
        {
            var item = await db.GarageServices.SingleOrDefaultAsync(x => x.Id == input.Id, ct);
            if (item == null) return NotFound();
            if (!enabled.Contains(item.Module)) return NotFound();
            if (input.RowVersion is not { Length: 8 }) return BadRequest();
            db.Entry(item).Property(x => x.RowVersion).OriginalValue = input.RowVersion;
            if(item.Module!=input.Module && await db.Database.SqlQuery<int>($"""
                SELECT Id AS Value FROM dbo.JobEstimateLines WHERE ServiceId={input.Id}
                UNION ALL SELECT Id FROM dbo.ServicePackageLines WHERE ServiceId={input.Id}
                UNION ALL SELECT Id FROM dbo.ServiceBookings WHERE ServiceId={input.Id}
                """).AnyAsync(ct))
            {
                ModelState.AddModelError(nameof(input.Module),UiText.Pick("A used service cannot move to another category. Create a new service instead.","لا يمكن نقل خدمة مستخدمة إلى فئة أخرى. أنشئ خدمة جديدة."));
                return View(input);
            }
            saved=item;
            input.Code = item.Code; // Existing codes are immutable.
            item.Name = input.Name;
            item.ArabicName = input.ArabicName;
            item.Module = input.Module;
            item.LabourCharge = input.LabourCharge;
            item.ServicePrice = input.ServicePrice;
            item.EstimatedMinutes = input.EstimatedMinutes;
            item.WarrantyDays = input.WarrantyDays;
            if(item.Active!=input.Active)
            {
                if(!await access.CanAsync("GarageServices","Delete"))return Forbid();
                db.AccessAudits.Add(new AccessAudit{ActorId=access.UserId,TargetId=item.Id,TargetType="GarageService",Action=input.Active?"Master reactivated":"Master deactivated",Details=System.Text.Json.JsonSerializer.Serialize(new{Previous=item.Active,Current=input.Active}),ChangedUtc=DateTime.UtcNow});
            }
            item.Active = input.Active;
        }
        try
        {
            await db.SaveChangesAsync(ct);
            if(input.MobileChargeType>0)
            {
                await db.Database.ExecuteSqlInterpolatedAsync($"""
                    UPDATE dbo.MobileServiceChargeTypes SET ChargeType={input.MobileChargeType} WHERE ServiceId={saved.Id};
                    IF @@ROWCOUNT=0 INSERT dbo.MobileServiceChargeTypes(ServiceId,ChargeType) VALUES({saved.Id},{input.MobileChargeType});
                    """,ct);
            }
            else await db.Database.ExecuteSqlInterpolatedAsync($"DELETE dbo.MobileServiceChargeTypes WHERE ServiceId={saved.Id}",ct);
            await tx.CommitAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            ModelState.AddModelError("", UiText.Get("This record has changed. Reopen it before saving."));
            return View(input);
        }
        catch (DbUpdateException ex) when (ex.InnerException is SqlException { Number: 2601 or 2627 })
        {
            ModelState.AddModelError("", UiText.Get("A record with this unique code or identifier already exists."));
            return View(input);
        }
        catch(SqlException ex) when(ex.Number is 1205 or 1222 or 2601 or 2627)
        {
            ModelState.AddModelError("",UiText.Pick("Service changed or is busy. Reload and retry.","تغيرت الخدمة أو هي مشغولة. أعد التحميل."));
            return View(input);
        }
        TempData["Message"] = "Record saved.";
        return RedirectToAction(nameof(Index));
    }
}
