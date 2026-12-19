using Garage_spare_parts.Data;
using Garage_spare_parts.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace Garage_spare_parts.Controllers;

[Authorize]
public class VehiclesController(AppDbContext db, AccessControl access) : Controller
{
    public async Task<IActionResult> Index(string? q, int page = 1, CancellationToken ct = default)
    {
        var settings = await db.BusinessSettings.AsNoTracking().SingleOrDefaultAsync(x => x.Id == 1 && x.Vehicle, ct);
        if (settings == null) return NotFound();
        q = q?.Trim();
        if (q?.Length > 150) return BadRequest();
        page = Math.Clamp(page, 1, 100000);
        var arabic = UiText.Arabic;
        var query = db.Vehicles.AsNoTracking();
        if (!string.IsNullOrEmpty(q)) query = query.Where(x => x.Number.StartsWith(q) || (x.Vin != null && x.Vin.StartsWith(q)) || (x.EngineNumber != null && x.EngineNumber.StartsWith(q)));
        var listQuery=(from vehicle in query
                          join make in db.Lookups.AsNoTracking() on vehicle.MakeId equals make.Id
                          join model in db.Lookups.AsNoTracking() on vehicle.ModelId equals model.Id
                          orderby vehicle.Number, vehicle.Id
                          select new MasterRow(vehicle.Id, vehicle.Number, (arabic && make.ArabicName != null && make.ArabicName != "" ? make.ArabicName : make.Name) + " " + (arabic && model.ArabicName != null && model.ArabicName != "" ? model.ArabicName : model.Name), vehicle.Vin, vehicle.Active))
            ;
        page=await Garage_spare_parts.Data.ListPaging.PrepareAsync(this,listQuery,page,ct);
        var rows=await listQuery.Skip((page-1)*10).Take(11).ToListAsync(ct);
        return View("MasterIndex", new MasterList("Vehicles", q, page, rows.Count > 10, rows.Take(10).ToList()));
    }

    [HttpGet]
    public async Task<IActionResult> Edit(int id = 0, CancellationToken ct = default)
    {
        var settings = await db.BusinessSettings.AsNoTracking().SingleOrDefaultAsync(x => x.Id == 1 && x.Vehicle, ct);
        if (settings == null) return NotFound();
        ViewData["CustomerEnabled"] = settings.Customer;
        var item = id == 0 ? new Vehicle() : await db.Vehicles.AsNoTracking().SingleOrDefaultAsync(x => x.Id == id, ct);
        return item == null ? NotFound() : View(item);
    }

    [HttpPost]
    public async Task<IActionResult> Edit(Vehicle input, CancellationToken ct)
    {
        var settings = await db.BusinessSettings.AsNoTracking().SingleOrDefaultAsync(x => x.Id == 1 && x.Vehicle, ct);
        if (settings == null) return NotFound();
        ViewData["CustomerEnabled"] = settings.Customer;
        if (!ModelState.IsValid) return View(input);
        input.Number = input.Number.Trim().ToUpperInvariant();
        if (!await db.Lookups.AnyAsync(x => x.Id == input.MakeId && x.Kind == LookupKind.VehicleMake && x.Active, ct))
            ModelState.AddModelError(nameof(input.MakeId), "Select a valid active vehicle make.");
        if (!await db.Lookups.AnyAsync(x => x.Id == input.ModelId && x.Kind == LookupKind.VehicleModel && x.Active && x.ParentId == input.MakeId, ct))
            ModelState.AddModelError(nameof(input.ModelId), "Select a valid active vehicle model.");
        if (settings.Customer && input.CustomerId.HasValue && !await db.Customers.AnyAsync(x => x.Id == input.CustomerId && x.Active, ct))
            ModelState.AddModelError(nameof(input.CustomerId), "Select a valid active customer, or leave blank.");
        input.Vin = string.IsNullOrWhiteSpace(input.Vin) ? null : input.Vin.Trim().ToUpperInvariant();
        if (!ModelState.IsValid) return View(input);
        if(await db.Vehicles.AsNoTracking().AnyAsync(x=>x.Id!=input.Id && x.Number==input.Number,ct))
            ModelState.AddModelError(nameof(input.Number),UiText.Pick("Vehicle registration already exists.","رقم تسجيل المركبة موجود بالفعل."));
        if(input.Vin!=null && await db.Vehicles.AsNoTracking().AnyAsync(x=>x.Id!=input.Id && x.Vin==input.Vin,ct))
            ModelState.AddModelError(nameof(input.Vin),UiText.Pick("VIN already exists.","رقم الهيكل موجود بالفعل."));
        if(!ModelState.IsValid)return View(input);
        if (input.Id == 0)
        {
            input.RowVersion = null;
            if (!settings.Customer) input.CustomerId = null;
            db.Vehicles.Add(input);
        }
        else
        {
            var item = await db.Vehicles.SingleOrDefaultAsync(x => x.Id == input.Id, ct);
            if (item == null) return NotFound();
            if (input.RowVersion is not { Length: 8 }) return BadRequest();
            db.Entry(item).Property(x => x.RowVersion).OriginalValue = input.RowVersion;
            item.Number = input.Number;
            if (settings.Customer) item.CustomerId = input.CustomerId;
            item.MakeId = input.MakeId;
            item.ModelId = input.ModelId;
            item.Year = input.Year;
            item.Variant = input.Variant;
            item.Vin = input.Vin;
            item.EngineNumber = input.EngineNumber;
            item.Colour = input.Colour;
            item.CurrentKm = input.CurrentKm;
            item.RegistrationExpiry = input.RegistrationExpiry;
            item.InsuranceExpiry = input.InsuranceExpiry;
            if(item.Active!=input.Active)
            {
                if(!await access.CanAsync("Vehicles","Delete"))return Forbid();
                db.AccessAudits.Add(new AccessAudit{ActorId=access.UserId,TargetId=item.Id,TargetType="Vehicle",Action=input.Active?"Master reactivated":"Master deactivated",Details=System.Text.Json.JsonSerializer.Serialize(new{Previous=item.Active,Current=input.Active}),ChangedUtc=DateTime.UtcNow});
            }
            item.Active = input.Active;
        }
        try { await db.SaveChangesAsync(ct); }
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
        TempData["Message"] = "Record saved.";
        return RedirectToAction(nameof(Index));
    }
}
