using Garage_spare_parts.Data;
using Garage_spare_parts.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace Garage_spare_parts.Controllers;

[Authorize]
public class SuppliersController(AppDbContext db, AccessControl access) : Controller
{
    public async Task<IActionResult> Index(string? q, int page = 1, CancellationToken ct = default)
    {
        q = q?.Trim();
        if (q?.Length > 150) return BadRequest();
        page = Math.Clamp(page, 1, 100000);
        var query = db.Suppliers.AsNoTracking();
        if (!string.IsNullOrEmpty(q))
            query = query.Where(x => x.Code.StartsWith(q) || x.Name.StartsWith(q) || (x.ArabicName != null && x.ArabicName.StartsWith(q)) || (x.Mobile != null && x.Mobile.StartsWith(q)));
        var listQuery=query.OrderBy(x => x.Code).ThenBy(x => x.Id);
        page=await Garage_spare_parts.Data.ListPaging.PrepareAsync(this,listQuery,page,ct);
        var rows=await listQuery.Skip((page-1)*10).Take(11)
            .Select(x => new MasterRow(x.Id, x.Code, x.Name, x.Mobile, x.Active) { ArabicName = x.ArabicName }).ToListAsync(ct);
        return View("MasterIndex", new MasterList("Suppliers", q, page, rows.Count > 10, rows.Take(10).ToList()));
    }

    [HttpGet]
    public async Task<IActionResult> Edit(int id = 0, CancellationToken ct = default)
    {
        var item = id == 0 ? new Supplier() : await db.Suppliers.AsNoTracking().SingleOrDefaultAsync(x => x.Id == id, ct);
        return item == null ? NotFound() : View(item);
    }

    [HttpPost]
    public async Task<IActionResult> Edit(Supplier input, CancellationToken ct)
    {
        ModelState.Remove(nameof(input.Code)); // The server allocates codes.
        if (!ModelState.IsValid) return View(input);
        input.Name = input.Name.Trim();
        input.ArabicName = MasterCodes.Arabic(input.Name,input.ArabicName);
        input.Mobile = string.IsNullOrWhiteSpace(input.Mobile)?null:input.Mobile.Trim();
        await using var tx=await db.Database.BeginTransactionAsync(ct);
        if(!await MasterDuplicateRules.LockAsync(db,"Suppliers",ct))
        {
            ModelState.AddModelError("",UiText.Pick("Records are busy. Please retry.","السجلات مشغولة. حاول مرة أخرى."));
            return View(input);
        }
        if(input.Mobile!=null && await MasterDuplicateRules.Suppliers(db.Suppliers.AsNoTracking(),input.Id,input.Mobile).AnyAsync(ct))
        {
            ModelState.AddModelError(nameof(input.Mobile),UiText.Pick("Mobile number already exists in this master.","رقم الهاتف مستخدم بالفعل في هذه القائمة."));
            return View(input);
        }
        if (input.Id == 0)
        {
            input.Code = await MasterCodes.NextAsync(db,"Suppliers",ct);
            input.RowVersion = null;
            db.Suppliers.Add(input);
        }
        else
        {
            var item = await db.Suppliers.SingleOrDefaultAsync(x => x.Id == input.Id, ct);
            if (item == null) return NotFound();
            if (input.RowVersion is not { Length: 8 }) return BadRequest();
            db.Entry(item).Property(x => x.RowVersion).OriginalValue = input.RowVersion;
            input.Code = item.Code; // Existing codes are immutable.
            item.Name = input.Name;
            item.ArabicName = input.ArabicName;
            item.ContactPerson = input.ContactPerson;
            item.Mobile = input.Mobile;
            item.WhatsApp = input.WhatsApp;
            item.Email = input.Email;
            item.Address = input.Address;
            item.TaxNumber = input.TaxNumber;
            item.PaymentTerms = input.PaymentTerms;
            if (item.CreditDays != input.CreditDays || item.CreditLimit != input.CreditLimit)
                db.AccessAudits.Add(new AccessAudit { ActorId=access.UserId, TargetId=item.Id, TargetType="Supplier", Action="Supplier credit terms changed", Details=System.Text.Json.JsonSerializer.Serialize(new { OldCreditDays=item.CreditDays, NewCreditDays=input.CreditDays, OldCreditLimit=item.CreditLimit, NewCreditLimit=input.CreditLimit }), ChangedUtc=DateTime.UtcNow });
            item.CreditDays = input.CreditDays;
            item.CreditLimit = input.CreditLimit;
            item.Notes = input.Notes;
            var statusModule = "Suppliers";
            if (item.Active != input.Active && PermissionCatalog.Valid(statusModule + ".Delete"))
            {
                if (!await access.CanAsync(statusModule,"Delete")) return Forbid();
                db.AccessAudits.Add(new AccessAudit { ActorId=access.UserId, TargetId=item.Id, TargetType="Supplier",
                    Action=input.Active?"Master reactivated":"Master deactivated", Details=System.Text.Json.JsonSerializer.Serialize(new { Module=statusModule, Previous=item.Active, Current=input.Active }), ChangedUtc=DateTime.UtcNow });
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
            ModelState.AddModelError("", UiText.Pick("This code already exists. Retry saving.","هذا الرمز موجود بالفعل. أعد الحفظ."));
            return View(input);
        }
        TempData["Message"] = "Record saved.";
        return RedirectToAction(nameof(Index));
    }
}
