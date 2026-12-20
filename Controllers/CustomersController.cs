using Garage_spare_parts.Data;
using Garage_spare_parts.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace Garage_spare_parts.Controllers;

[Authorize]
public class CustomersController(AppDbContext db, AccessControl access) : Controller
{
    public async Task<IActionResult> Index(string? q, int page = 1, CancellationToken ct = default)
    {
        if (!await db.BusinessSettings.AnyAsync(x => x.Id == 1 && x.Customer, ct)) return NotFound();
        q = q?.Trim();
        if (q?.Length > 150) return BadRequest();
        page = Math.Clamp(page, 1, 100000);
        var query = db.Customers.AsNoTracking();
        if (!string.IsNullOrEmpty(q))
            query = query.Where(x => x.Code.StartsWith(q) || x.Name.StartsWith(q) || (x.ArabicName != null && x.ArabicName.StartsWith(q)) || (x.Mobile != null && x.Mobile.StartsWith(q)));
        var listQuery=query.OrderBy(x => x.Code).ThenBy(x => x.Id);
        page=await Garage_spare_parts.Data.ListPaging.PrepareAsync(this,listQuery,page,ct);
        var rows=await listQuery.Skip((page-1)*10).Take(11)
            .Select(x => new MasterRow(x.Id, x.Code, x.Name, x.Mobile, x.Active) { ArabicName = x.ArabicName }).ToListAsync(ct);
        return View("MasterIndex", new MasterList("Customers", q, page, rows.Count > 10, rows.Take(10).ToList()));
    }

    [HttpGet]
    public async Task<IActionResult> Edit(int id = 0, CancellationToken ct = default)
    {
        if (!await db.BusinessSettings.AnyAsync(x => x.Id == 1 && x.Customer, ct)) return NotFound();
        var item = id == 0 ? new Customer() : await db.Customers.AsNoTracking().SingleOrDefaultAsync(x => x.Id == id, ct);
        return item == null ? NotFound() : View(item);
    }

    [HttpPost]
    public async Task<IActionResult> Edit(Customer input, CancellationToken ct)
    {
        if (!await db.BusinessSettings.AnyAsync(x => x.Id == 1 && x.Customer, ct)) return NotFound();
        ModelState.Remove(nameof(input.Code)); // The server allocates codes.
        if (!ModelState.IsValid) return View(input);
        input.Name = input.Name.Trim();
        input.ArabicName = MasterCodes.Arabic(input.Name,input.ArabicName);
        input.Mobile = string.IsNullOrWhiteSpace(input.Mobile)?null:input.Mobile.Trim();
        await using var tx=await db.Database.BeginTransactionAsync(ct);
        if(!await MasterDuplicateRules.LockAsync(db,"Customers",ct))
        {
            ModelState.AddModelError("",UiText.Pick("Records are busy. Please retry.","السجلات مشغولة. حاول مرة أخرى."));
            return View(input);
        }
        if(input.Mobile!=null && await MasterDuplicateRules.Customers(db.Customers.AsNoTracking(),input.Id,input.Mobile).AnyAsync(ct))
        {
            ModelState.AddModelError(nameof(input.Mobile),UiText.Pick("Mobile number already exists in this master.","رقم الهاتف مستخدم بالفعل في هذه القائمة."));
            return View(input);
        }
        if (input.Id == 0)
        {
            await AddCustomer(input,ct);
        }
        else
        {
            var item = await db.Customers.SingleOrDefaultAsync(x => x.Id == input.Id, ct);
            if (item == null) return NotFound();
            if (input.RowVersion is not { Length: 8 }) return BadRequest();
            db.Entry(item).Property(x => x.RowVersion).OriginalValue = input.RowVersion;
            input.Code = item.Code; // Existing codes are immutable.
            item.Name = input.Name;
            item.ArabicName = input.ArabicName;
            item.Mobile = input.Mobile;
            item.WhatsApp = input.WhatsApp;
            item.Email = input.Email;
            item.Address = input.Address;
            item.Notes = input.Notes;
            var statusModule = "Customers";
            if (item.Active != input.Active && PermissionCatalog.Valid(statusModule + ".Delete"))
            {
                if (!await access.CanAsync(statusModule,"Delete")) return Forbid();
                db.AccessAudits.Add(new AccessAudit { ActorId=access.UserId, TargetId=item.Id, TargetType="Customer",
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

    [HttpPost, ValidateAntiForgeryToken, RequestSizeLimit(16384)]
    public async Task<IActionResult> QuickCreate([FromForm] string? name,[FromForm] string? mobile,CancellationToken ct)
    {
        // PermissionFilter requires both the POS and customer-add permissions for this action.
        if((await access.SettingsAsync()) is not { SpareParts:true, Sales:true, Customer:true }) return Forbid();
        Response.Headers.CacheControl="no-store";
        name=name?.Trim();
        mobile=mobile?.Trim();
        if (!ModelState.IsValid || string.IsNullOrEmpty(name) || name.Length>150 ||
            mobile?.Length!=8 || mobile.Any(c=>c is < '0' or > '9'))
            return BadRequest(new { message=UiText.Pick("Enter a name and an 8-digit mobile number.", "أدخل الاسم ورقم جوال من ٨ أرقام.") });

        try
        {
            await using var tx=await db.Database.BeginTransactionAsync(ct);
            if(!await MasterDuplicateRules.LockAsync(db,"Customers",ct)) return MasterBusy();
            var existing=await MasterDuplicateRules.Customers(db.Customers.AsNoTracking(),0,mobile).Take(2).ToListAsync(ct);
            if(existing.Count>0)
            {
                if(existing.Count==1 && existing[0].Active)
                    return Conflict(new
                    {
                        message=UiText.Pick("This mobile number already exists. Use the existing customer?", "رقم الجوال موجود بالفعل. هل تريد استخدام العميل الحالي؟"),
                        customer=QuickOption(existing[0])
                    });
                return Conflict(new { message=UiText.Pick("This mobile is linked to inactive or multiple records. Check Customer Master.", "هذا الرقم مرتبط بسجل غير نشط أو بعدة سجلات. راجع بيانات العملاء.") });
            }
            var customer=new Customer { Name=name, ArabicName=MasterCodes.Arabic(name,null), Mobile=mobile, Active=true };
            await AddCustomer(customer,ct);
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
            return Json(new { customer=QuickOption(customer) });
        }
        catch(DbUpdateException ex) when(ex.InnerException is SqlException { Number:2601 or 2627 or 1205 or 1222 })
        { return MasterBusy(); }
        catch(SqlException ex) when(ex.Number is 1205 or 1222)
        { return MasterBusy(); }
    }

    private async Task AddCustomer(Customer customer,CancellationToken ct)
    {
        customer.Code=await MasterCodes.NextCustomerAsync(db,ct);
        customer.RowVersion=null;
        db.Customers.Add(customer);
    }

    private static object QuickOption(Customer c) => new
    {
        id=c.Id, text=c.Code+" - "+(UiText.Arabic && !string.IsNullOrEmpty(c.ArabicName)?c.ArabicName:c.Name)+" · "+c.Mobile,
        customerName=UiText.Arabic && !string.IsNullOrEmpty(c.ArabicName)?c.ArabicName:c.Name, customerMobile=c.Mobile
    };

    private ObjectResult MasterBusy() => StatusCode(StatusCodes.Status503ServiceUnavailable,
        new { message=UiText.Pick("Customer records are busy. Try again.", "سجلات العملاء مشغولة. حاول مرة أخرى.") });
}
