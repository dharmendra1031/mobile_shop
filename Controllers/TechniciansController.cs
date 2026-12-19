using Garage_spare_parts.Data;
using Garage_spare_parts.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace Garage_spare_parts.Controllers;

[Authorize]
public class TechniciansController(AppDbContext db,AccessControl access) : Controller
{
    public async Task<IActionResult> Index(string? q, int page = 1, CancellationToken ct = default)
    {
        if (!await db.BusinessSettings.AnyAsync(x => x.Id == 1 && x.Garage, ct)) return NotFound();
        q = q?.Trim();
        if (q?.Length > 150) return BadRequest();
        page = Math.Clamp(page, 1, 100000);
        var query = db.Technicians.AsNoTracking();
        if (!string.IsNullOrEmpty(q)) query = query.Where(x => x.Code.StartsWith(q) || x.Name.StartsWith(q) || (x.ArabicName != null && x.ArabicName.StartsWith(q)) || (x.Mobile != null && x.Mobile.StartsWith(q)));
        var listQuery=query.OrderBy(x => x.Code).ThenBy(x => x.Id);
        page=await Garage_spare_parts.Data.ListPaging.PrepareAsync(this,listQuery,page,ct);
        var rows=await listQuery.Skip((page-1)*10).Take(11)
            .Select(x => new MasterRow(x.Id, x.Code, x.Name, x.Mobile, x.Active) { ArabicName = x.ArabicName }).ToListAsync(ct);
        return View("MasterIndex", new MasterList("Technicians", q, page, rows.Count > 10, rows.Take(10).ToList()));
    }

    [HttpGet]
    public async Task<IActionResult> CostRate(int id,CancellationToken ct)
    {
        if(!await access.IsAdminAsync()||!await access.CanAsync("Technicians","Edit"))return Forbid();
        var item=await db.Technicians.AsNoTracking().SingleOrDefaultAsync(t=>t.Id==id,ct);
        if(item is null)return NotFound();
        var rate=await db.Database.SqlQuery<decimal?>($"SELECT HourlyCost AS Value FROM dbo.Technicians WHERE Id={id}").SingleAsync(ct);
        var basis=await db.Database.SqlQuery<int?>($"SELECT CommissionBasis AS Value FROM dbo.Technicians WHERE Id={id}").SingleAsync(ct);
        return View(new TechnicianCostRateInput{Id=id,Name=item.Code+" - "+item.Name,Version=item.RowVersion,HourlyCost=rate,CommissionBasis=basis});
    }

    [HttpPost,ValidateAntiForgeryToken]
    public async Task<IActionResult> CostRate(TechnicianCostRateInput input,CancellationToken ct)
    {
        if(!await access.IsAdminAsync()||!await access.CanAsync("Technicians","Edit"))return Forbid();
        if(!ModelState.IsValid||input.Version is not {Length:8}||input.HourlyCost is decimal cost && (cost<0||cost>999999.999m||decimal.Round(cost,3)!=cost))return BadRequest();
        await using var tx=await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable,ct);
        try
        {
            var old=await db.Database.SqlQuery<decimal?>($"SELECT HourlyCost AS Value FROM dbo.Technicians WITH(UPDLOCK,HOLDLOCK) WHERE Id={input.Id}").SingleOrDefaultAsync(ct);
            var oldBasis=await db.Database.SqlQuery<int?>($"SELECT CommissionBasis AS Value FROM dbo.Technicians WHERE Id={input.Id}").SingleOrDefaultAsync(ct);
            if(input.CommissionBasis.HasValue && !await db.Technicians.AnyAsync(t=>t.Id==input.Id && t.CommissionRate!=null,ct))
            {TempData["RateError"]=UiText.Pick("Set the commission percentage on the technician master first.","حدد نسبة العمولة في بيانات الفني أولاً.");return RedirectToAction(nameof(CostRate),new{id=input.Id});}
            var changed=await db.Database.ExecuteSqlInterpolatedAsync($"UPDATE dbo.Technicians SET HourlyCost={input.HourlyCost},CommissionBasis={input.CommissionBasis} WHERE Id={input.Id} AND RowVersion={input.Version}",ct);
            if(changed!=1){TempData["RateError"]=UiText.Pick("Record changed. Reload.","تغير السجل. أعد التحميل.");return RedirectToAction(nameof(CostRate),new{id=input.Id});}
            db.AccessAudits.Add(new AccessAudit{ActorId=access.UserId,TargetId=input.Id,TargetType="Technician",Action="Technician hourly cost changed",
                Details=System.Text.Json.JsonSerializer.Serialize(new{Old=old,New=input.HourlyCost,OldBasis=oldBasis,NewBasis=input.CommissionBasis}),ChangedUtc=DateTime.UtcNow});
            await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);
        }
        catch(SqlException e) when(e.Number is 1205 or 1222)
        {
            TempData["RateError"]=UiText.Pick("Record is busy. Reload.","السجل مشغول. أعد التحميل.");
            return RedirectToAction(nameof(CostRate),new{id=input.Id});
        }
        TempData["Message"]=UiText.Pick("Hourly cost saved.","تم حفظ تكلفة الساعة.");
        return RedirectToAction(nameof(CostRate),new{id=input.Id});
    }

    [HttpGet]
    public async Task<IActionResult> AccountLink(int id,CancellationToken ct)
    {
        if(!await access.IsAdminAsync() || !await access.CanAsync("Technicians","Edit"))return Forbid();
        var item=await db.Technicians.AsNoTracking().SingleOrDefaultAsync(x=>x.Id==id,ct);
        if(item is null)return NotFound();
        var userId=await db.Database.SqlQuery<int?>($"SELECT UserId AS Value FROM dbo.Technicians WHERE Id={id}").SingleAsync(ct);
        return View(new TechnicianAccountInput{Id=item.Id,Name=item.Code+" - "+item.Name,Version=item.RowVersion,UserId=userId});
    }

    [HttpPost,ValidateAntiForgeryToken]
    public async Task<IActionResult> AccountLink(TechnicianAccountInput input,CancellationToken ct)
    {
        if(!await access.IsAdminAsync() || !await access.CanAsync("Technicians","Edit"))return Forbid();
        if(!ModelState.IsValid || input.Version is not {Length:8} || input.UserId is <=0)return BadRequest();
        await using var tx=await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable,ct);
        var item=await db.Technicians.AsNoTracking().SingleOrDefaultAsync(x=>x.Id==input.Id,ct);
        if(item is null)return NotFound();
        var oldId=await db.Database.SqlQuery<int?>($"SELECT UserId AS Value FROM dbo.Technicians WHERE Id={input.Id}").SingleAsync(ct);
        var now=DateTimeOffset.UtcNow;
        if(input.UserId.HasValue && (!item.Active || !await (from u in db.Users.AsNoTracking()
            join r in db.Roles.AsNoTracking() on u.RoleId equals r.Id
            where u.Id==input.UserId && r.NormalizedName=="TECHNICIAN" && (u.LockoutEnd==null || u.LockoutEnd<=now)
            select u.Id).AnyAsync(ct)))
        {
            TempData["LinkError"]=UiText.Pick("Select an active technician and active Technician-role account.","اختر فنياً نشطاً وحساباً نشطاً بدور الفني.");
            return RedirectToAction(nameof(AccountLink),new{id=input.Id});
        }
        try
        {
            var changed=await db.Database.ExecuteSqlInterpolatedAsync($"""
                UPDATE dbo.Technicians SET UserId={input.UserId}
                WHERE Id={input.Id} AND RowVersion={input.Version} AND ({input.UserId} IS NULL OR Active=1)
                  AND NOT EXISTS(SELECT 1 FROM dbo.TechnicianWorkSessions WHERE TechnicianId={input.Id} AND EndedUtc IS NULL)
                """,ct);
            if(changed!=1)
            {
                TempData["LinkError"]=UiText.Pick("Record changed or work is running. Stop active work and reload.","تغير السجل أو يوجد عمل جارٍ. أوقف العمل النشط وأعد التحميل.");
                return RedirectToAction(nameof(AccountLink),new{id=input.Id});
            }
            db.AccessAudits.Add(new AccessAudit{ActorId=access.UserId,TargetId=input.Id,TargetType="Technician",
                Action="Technician account linked or unlinked",Details=System.Text.Json.JsonSerializer.Serialize(new{OldUserId=oldId,NewUserId=input.UserId}),ChangedUtc=DateTime.UtcNow});
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
        }
        catch(SqlException e) when(e.Number is 2601 or 2627 or 547 or 1205 or 1222)
        {
            TempData["LinkError"]=UiText.Pick("Account is already linked or changed. Reload.","الحساب مرتبط بالفعل أو تغير. أعد التحميل.");
            return RedirectToAction(nameof(AccountLink),new{id=input.Id});
        }
        TempData["Message"]=UiText.Pick("Technician account saved.","تم حفظ حساب الفني.");
        return RedirectToAction(nameof(AccountLink),new{id=input.Id});
    }

    [HttpGet]
    public async Task<IActionResult> Edit(int id = 0, CancellationToken ct = default)
    {
        if (!await db.BusinessSettings.AnyAsync(x => x.Id == 1 && x.Garage, ct)) return NotFound();
        var item = id == 0 ? new Technician() : await db.Technicians.AsNoTracking().SingleOrDefaultAsync(x => x.Id == id, ct);
        return item == null ? NotFound() : View(item);
    }

    [HttpPost]
    public async Task<IActionResult> Edit(Technician input, CancellationToken ct)
    {
        if (!await db.BusinessSettings.AnyAsync(x => x.Id == 1 && x.Garage, ct)) return NotFound();
        ModelState.Remove(nameof(input.Code)); // The server allocates codes.
        if (!ModelState.IsValid) return View(input);
        input.Name = input.Name.Trim();
        input.ArabicName = MasterCodes.Arabic(input.Name,input.ArabicName);
        input.Mobile = string.IsNullOrWhiteSpace(input.Mobile)?null:input.Mobile.Trim();
        await using var tx=await db.Database.BeginTransactionAsync(ct);
        if(!await MasterDuplicateRules.LockAsync(db,"Technicians",ct))
        {
            ModelState.AddModelError("",UiText.Pick("Records are busy. Please retry.","السجلات مشغولة. حاول مرة أخرى."));
            return View(input);
        }
        if(input.Mobile!=null && await MasterDuplicateRules.Technicians(db.Technicians.AsNoTracking(),input.Id,input.Mobile).AnyAsync(ct))
        {
            ModelState.AddModelError(nameof(input.Mobile),UiText.Pick("Mobile number already exists in this master.","رقم الهاتف مستخدم بالفعل في هذه القائمة."));
            return View(input);
        }
        if (input.Id == 0)
        {
            input.Code = await MasterCodes.NextAsync(db,"Technicians",ct);
            input.RowVersion = null;
            db.Technicians.Add(input);
        }
        else
        {
            var item = await db.Technicians.SingleOrDefaultAsync(x => x.Id == input.Id, ct);
            if (item == null) return NotFound();
            if (input.RowVersion is not { Length: 8 }) return BadRequest();
            db.Entry(item).Property(x => x.RowVersion).OriginalValue = input.RowVersion;
            input.Code = item.Code; // Existing codes are immutable.
            item.Name = input.Name;
            item.ArabicName = input.ArabicName;
            item.Mobile = input.Mobile;
            item.Specialization = input.Specialization;
            item.CommissionRate = input.CommissionRate;
            if(item.Active!=input.Active)
            {
                if(!await access.CanAsync("Technicians","Delete"))return Forbid();
                db.AccessAudits.Add(new AccessAudit{ActorId=access.UserId,TargetId=item.Id,TargetType="Technician",Action=input.Active?"Master reactivated":"Master deactivated",Details=System.Text.Json.JsonSerializer.Serialize(new{Previous=item.Active,Current=input.Active}),ChangedUtc=DateTime.UtcNow});
            }
            item.Active = input.Active;
        }
        try { await db.SaveChangesAsync(ct); await tx.CommitAsync(ct); }
        catch (DbUpdateConcurrencyException)
        {
            ModelState.AddModelError("", "This record has changed. Reopen it before saving.");
            return View(input);
        }
        catch (DbUpdateException ex) when (ex.InnerException is SqlException { Number: 2601 or 2627 })
        {
            ModelState.AddModelError("", "A record with this unique code or identifier already exists.");
            return View(input);
        }
        TempData["Message"] = "Record saved.";
        return RedirectToAction(nameof(Index));
    }
}
