using Garage_spare_parts.Data;
using Garage_spare_parts.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace Garage_spare_parts.Controllers;

[Authorize]
public class LookupsController(AppDbContext db, AccessControl access) : Controller
{
    private async Task<bool> Allowed(LookupKind kind, CancellationToken ct)
    {
        if (!Enum.IsDefined(kind)) return false;
        if (kind is LookupKind.Unit or LookupKind.ProductCategory or LookupKind.ProductSubcategory or LookupKind.Brand)
            return await db.BusinessSettings.AnyAsync(x => x.Id == 1 && x.SpareParts, ct);
        if (kind is LookupKind.VehicleMake or LookupKind.VehicleModel)
            return await db.BusinessSettings.AnyAsync(x => x.Id == 1 && x.Vehicle, ct);
        return true;
    }

    private static string Title(LookupKind kind) => kind switch
    {
        LookupKind.PaymentType => "Payment types",
        LookupKind.Tax => "Tax / VAT",
        LookupKind.Discount => "Discounts",
        LookupKind.ExpenseCategory => "Expense categories",
        LookupKind.Unit => "Units",
        LookupKind.ProductCategory => "Product categories",
        LookupKind.Brand => "Brands",
        LookupKind.ProductSubcategory => "Product subcategories",
        LookupKind.VehicleMake => "Vehicle makes",
        LookupKind.VehicleModel => "Vehicle models",
        _ => "Lookup"
    };

    public async Task<IActionResult> Index(LookupKind kind, string? q, int page = 1, CancellationToken ct = default)
    {
        if (!ModelState.IsValid || !await Allowed(kind, ct)) return NotFound();
        q = q?.Trim();
        if (q?.Length > 150) return BadRequest();
        page = Math.Clamp(page, 1, 100000);
        var arabic = UiText.Arabic;
        var query = db.Lookups.AsNoTracking().Where(x => x.Kind == kind);
        if (!string.IsNullOrEmpty(q)) query = query.Where(x => x.Code.StartsWith(q) || x.Name.StartsWith(q) || (x.ArabicName != null && x.ArabicName.StartsWith(q)));
        var listQuery=query.OrderBy(x => x.Code).ThenBy(x => x.Id);
        page=await Garage_spare_parts.Data.ListPaging.PrepareAsync(this,listQuery,page,ct);
        var rows=await listQuery.Skip((page-1)*10).Take(11)
            .Select(x => new MasterRow(x.Id, x.Code, arabic && x.ArabicName != null && x.ArabicName != "" ? x.ArabicName : x.Name, arabic ? (x.ArabicName != null && x.ArabicName != "" ? x.Name : null) : x.ArabicName, x.Active)).ToListAsync(ct);
        if (kind is LookupKind.Tax or LookupKind.Discount)
        {
            var ids = rows.Take(10).Select(x => x.Id).ToArray();
            ViewData["LookupRates"] = await query.Where(x => ids.Contains(x.Id))
                .ToDictionaryAsync(x => x.Id, x => (decimal?)x.Rate, ct);
        }
        return View("MasterIndex", new MasterList(Title(kind), q, page, rows.Count > 10, rows.Take(50).ToList(), kind.ToString()));
    }

    [HttpGet]
    public async Task<IActionResult> Edit(LookupKind kind, int id = 0, CancellationToken ct = default)
    {
        if (!ModelState.IsValid || !await Allowed(kind, ct)) return NotFound();
        var item = id == 0 ? new LookupItem { Kind = kind } : await db.Lookups.AsNoTracking().SingleOrDefaultAsync(x => x.Id == id && x.Kind == kind, ct);
        if (item == null) return NotFound();
        ViewData["Title"] = Title(kind);
        return View(item);
    }

    [HttpPost]
    public async Task<IActionResult> Edit(LookupItem input, CancellationToken ct)
    {
        if (!await Allowed(input.Kind, ct)) return NotFound();
        ViewData["Title"] = Title(input.Kind);
        if (input.Kind is LookupKind.Tax or LookupKind.Discount)
        {
            if (input.Rate == null) ModelState.AddModelError(nameof(input.Rate), "Enter a percentage.");
        }
        else input.Rate = null;
        var parentKind = input.Kind switch
        {
            LookupKind.ProductSubcategory => (LookupKind?)LookupKind.ProductCategory,
            LookupKind.VehicleModel => LookupKind.VehicleMake,
            _ => null
        };
        if (parentKind == null) input.ParentId = null;
        else if (!await db.Lookups.AnyAsync(x => x.Id == input.ParentId && x.Kind == parentKind && x.Active, ct))
            ModelState.AddModelError(nameof(input.ParentId), "Select an active parent.");
        var automatic=MasterCodes.Automatic(input.Kind);
        if(automatic)ModelState.Remove(nameof(input.Code));
        if (!ModelState.IsValid) return View(input);
        if(!automatic)input.Code = input.Code.Trim().ToUpperInvariant();
        input.Name = input.Name.Trim();
        input.ArabicName=MasterCodes.Arabic(input.Name,input.ArabicName);
        await using var tx=await db.Database.BeginTransactionAsync(ct);
        if(!await MasterDuplicateRules.LockAsync(db,"Lookups",ct))
        {
            ModelState.AddModelError("",UiText.Pick("Records are busy. Please retry.","السجلات مشغولة. حاول مرة أخرى."));
            return View(input);
        }
        if(parentKind.HasValue && !await db.Lookups.AnyAsync(x => x.Id == input.ParentId && x.Kind == parentKind && x.Active, ct))
        {
            ModelState.AddModelError(nameof(input.ParentId), UiText.Pick("Select an active parent.","اختر فئة رئيسية نشطة."));
            return View(input);
        }
        var creating = input.Id == 0;
        var autoSubcategory = creating && input.Kind == LookupKind.ProductCategory &&
            await db.BusinessSettings.AnyAsync(x => x.Id == 1 && x.SpareParts && x.AutoCreateProductSubcategory, ct);
        if(autoSubcategory && !await access.CanAsync(PermissionCatalog.Lookup(LookupKind.ProductSubcategory),"Add"))
        {
            ModelState.AddModelError("",UiText.Pick("Permission to add product subcategories is required.","صلاحية إضافة الفئات الفرعية مطلوبة."));
            return View(input);
        }
        if(await MasterDuplicateRules.Lookups(db.Lookups.AsNoTracking(),input.Id,input.Kind,input.ParentId,input.Name).AnyAsync(ct))
        {
            ModelState.AddModelError(nameof(input.Name),UiText.Pick("This name already exists in the selected list.","هذا الاسم موجود بالفعل في القائمة المحددة."));
            return View(input);
        }
        if (input.Id == 0)
        {
            if(automatic)input.Code=await MasterCodes.NextAsync(db,"Lookups",ct,input.Kind);
            input.RowVersion = null;
            db.Lookups.Add(input);
        }
        else
        {
            var item = await db.Lookups.SingleOrDefaultAsync(x => x.Id == input.Id && x.Kind == input.Kind, ct);
            if (item == null) return NotFound();
            if (item.ParentId != input.ParentId)
            {
                ModelState.AddModelError(nameof(input.ParentId), "The parent of an existing record cannot be changed. Create a new record instead.");
                return View(input);
            }
            if (input.RowVersion is not { Length: 8 }) return BadRequest();
            db.Entry(item).Property(x => x.RowVersion).OriginalValue = input.RowVersion;
            if(!automatic)item.Code = input.Code; else input.Code=item.Code;
            item.Name = input.Name;
            item.ArabicName = input.ArabicName;
            var statusModule = PermissionCatalog.Lookup(item.Kind);
            if (item.Active != input.Active && PermissionCatalog.Valid(statusModule + ".Delete"))
            {
                if (!await access.CanAsync(statusModule,"Delete")) return Forbid();
                db.AccessAudits.Add(new AccessAudit { ActorId=access.UserId, TargetId=item.Id, TargetType="Lookup",
                    Action=input.Active?"Master reactivated":"Master deactivated", Details=System.Text.Json.JsonSerializer.Serialize(new { Module=statusModule, Previous=item.Active, Current=input.Active }), ChangedUtc=DateTime.UtcNow });
            }
            item.Active = input.Active;
            if (item.Rate != input.Rate)
                db.AccessAudits.Add(new AccessAudit { ActorId=access.UserId, TargetId=item.Id, TargetType="Lookup", Action="Tax or discount rate changed", Details=System.Text.Json.JsonSerializer.Serialize(new { Kind=item.Kind, Previous=item.Rate, Current=input.Rate }), ChangedUtc=DateTime.UtcNow });
            item.Rate = input.Rate;
        }
        try
        {
            await db.SaveChangesAsync(ct);
            if(autoSubcategory)
            {
                var child = new LookupItem
                {
                    Kind = LookupKind.ProductSubcategory, ParentId = input.Id,
                    Name = input.Name, ArabicName = input.ArabicName, Active = input.Active,
                    Code = await MasterCodes.NextAsync(db,"Lookups",ct,LookupKind.ProductSubcategory)
                };
                db.Lookups.Add(child);
                await db.SaveChangesAsync(ct);
            }
            await tx.CommitAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            if(creating){input.Id=0;input.RowVersion=null;ModelState.Remove(nameof(input.Id));ModelState.Remove(nameof(input.RowVersion));}
            ModelState.AddModelError("", UiText.Get("This record has changed. Reopen it before saving."));
            return View(input);
        }
        catch (DbUpdateException ex) when (ex.InnerException is SqlException { Number: 2601 or 2627 })
        {
            if(creating){input.Id=0;input.RowVersion=null;ModelState.Remove(nameof(input.Id));ModelState.Remove(nameof(input.RowVersion));}
            ModelState.AddModelError(nameof(input.Code), UiText.Get("This code already exists."));
            return View(input);
        }
        TempData["Message"] = "Record saved.";
        return RedirectToAction(nameof(Index), new { kind = input.Kind });
    }
}
