using Garage_spare_parts.Data;
using Garage_spare_parts.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Garage_spare_parts.Controllers;

[Authorize]
public class SettingsController(AppDbContext db, AccessControl access) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Modules(CancellationToken ct)
    {
        var settings=await db.BusinessSettings.AsNoTracking().SingleAsync(x=>x.Id==1,ct);
        MobileShopMode.Apply(settings);
        return View(settings);
    }

    [HttpPost]
    public async Task<IActionResult> Modules(BusinessSettings input, CancellationToken ct)
    {
        MobileShopMode.Apply(input);
        if (!ModelState.IsValid) return View(input);
        if (input.RowVersion is not { Length: 8 }) return BadRequest();
        await using var tx=await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable,ct);
        var item = await db.BusinessSettings.SingleAsync(x => x.Id == 1, ct);
        // A fully disabled workshop is suspended without deleting records. When operational,
        // do not strand a live workflow by turning off an indispensable child feature.
        if(input.Garage && input.JobCard && input.Customer)
        {
            var enabled=input.EnabledServices().Select(x=>(int)x).ToArray();
            var activeCategories=await db.Database.SqlQuery<int>($"""
                SELECT DISTINCT s.Module AS Value FROM dbo.JobCards j JOIN dbo.JobEstimateLines l ON l.JobCardId=j.Id
                JOIN dbo.GarageServices s ON s.Id=l.ServiceId WHERE j.Status BETWEEN 1 AND 10
                UNION SELECT r.Module FROM dbo.JobRequestedServices r JOIN dbo.JobCards j ON j.Id=r.JobCardId WHERE j.Status BETWEEN 1 AND 10
                """).ToListAsync(ct);
            var blocked=activeCategories.Where(x=>!enabled.Contains(x)).Distinct().ToArray();
            if(blocked.Length>0)
                ModelState.AddModelError("",UiText.Pick("Open jobs use disabled service categories: ","تستخدم الأعمال المفتوحة فئات خدمة معطلة: ")+
                    string.Join(", ",blocked.Select(x=>WorkshopReportPage.ModuleLabel((GarageServiceModule)x)))+
                    UiText.Pick(". Complete/cancel those jobs or keep the categories enabled.",". أكمل أو ألغ الأعمال أو أبق الفئات مفعلة."));
            if(!input.CustomerApproval && await db.Database.SqlQuery<int>($"SELECT Id AS Value FROM dbo.JobCards WHERE Status=4").AnyAsync(ct))
                ModelState.AddModelError("",UiText.Pick("Resolve jobs awaiting customer approval before disabling approval.","عالج الأعمال التي تنتظر موافقة العميل قبل إيقاف الموافقة."));
            if(!input.TechnicianAssignment && await db.Database.SqlQuery<int>($"SELECT JobCardId AS Value FROM dbo.TechnicianWorkSessions WHERE EndedUtc IS NULL").AnyAsync(ct))
                ModelState.AddModelError("",UiText.Pick("Close open technician work sessions before disabling assignment.","أغلق جلسات العمل المفتوحة قبل إيقاف تعيين الفنيين."));
            if((!input.SpareParts || !input.Inventory) && await db.Database.SqlQuery<int>($"""
                SELECT j.Id AS Value FROM dbo.JobCards j JOIN dbo.JobEstimateLines l ON l.JobCardId=j.Id AND l.ProductId IS NOT NULL
                WHERE j.Status BETWEEN 1 AND 7
                """).AnyAsync(ct))
                ModelState.AddModelError("",UiText.Pick("Resolve open jobs containing spare parts before disabling parts or inventory.","عالج الأعمال المفتوحة التي تحتوي على قطع قبل إيقاف القطع أو المخزون."));
            if(input.Vehicle)
            {
                var bookingCategories=await db.Database.SqlQuery<int>($"""
                    SELECT DISTINCT s.Module AS Value FROM dbo.ServiceBookings b JOIN dbo.GarageServices s ON s.Id=b.ServiceId
                    WHERE b.CancelledUtc IS NULL AND b.JobCardId IS NULL
                    """).ToListAsync(ct);
                if(bookingCategories.Any(x=>!enabled.Contains(x)))
                    ModelState.AddModelError("",UiText.Pick("Resolve open bookings before disabling their service categories.","عالج الحجوزات المفتوحة قبل إيقاف فئات خدماتها."));
            }
        }
        if(!ModelState.IsValid)return View(input);
        db.Entry(item).Property(x => x.RowVersion).OriginalValue = input.RowVersion;
        var changes = new (string Module, bool Old, bool New)[]
        {
            (nameof(item.SpareParts), item.SpareParts, input.SpareParts),
            (nameof(item.Garage), item.Garage, input.Garage),
            (nameof(item.Inventory), item.Inventory, input.Inventory),
            (nameof(item.NegativeStock), item.NegativeStock, input.NegativeStock),
            (nameof(item.JobCard), item.JobCard, input.JobCard),
            (nameof(item.ComplaintRequired),item.ComplaintRequired,input.ComplaintRequired),
            (nameof(item.CompletionTimeEnabled),item.CompletionTimeEnabled,input.CompletionTimeEnabled),
            (nameof(item.VehicleInspection), item.VehicleInspection, input.VehicleInspection),
            (nameof(item.EstimateQuotation), item.EstimateQuotation, input.EstimateQuotation),
            (nameof(item.CustomerApproval), item.CustomerApproval, input.CustomerApproval),
            (nameof(item.TechnicianAssignment), item.TechnicianAssignment, input.TechnicianAssignment),
            (nameof(item.ServiceHistory), item.ServiceHistory, input.ServiceHistory),
            (nameof(item.PhotoUpload), item.PhotoUpload, input.PhotoUpload),
            (nameof(item.Warranty), item.Warranty, input.Warranty),
            (nameof(item.AutoCreateProductSubcategory), item.AutoCreateProductSubcategory, input.AutoCreateProductSubcategory),
            (nameof(item.BarcodeScanning), item.BarcodeScanning, input.BarcodeScanning),
            (nameof(item.AutoDeductParts), item.AutoDeductParts, input.AutoDeductParts),
            (nameof(item.CreditSales), item.CreditSales, input.CreditSales),
            (nameof(item.SplitPayment), item.SplitPayment, input.SplitPayment),
            (nameof(item.Vat), item.Vat, input.Vat),
            (nameof(item.Purchase), item.Purchase, input.Purchase),
            (nameof(item.Sales), item.Sales, input.Sales),
            (nameof(item.Customer), item.Customer, input.Customer),
            (nameof(item.Vehicle), item.Vehicle, input.Vehicle),
            (nameof(item.Accounting), item.Accounting, input.Accounting),
            (nameof(item.Reports), item.Reports, input.Reports),
            (nameof(item.Notifications), item.Notifications, input.Notifications),
            (nameof(item.GeneralService), item.GeneralService, input.GeneralService),
            (nameof(item.Mechanical), item.Mechanical, input.Mechanical),
            (nameof(item.Electrical), item.Electrical, input.Electrical),
            (nameof(item.ComputerDiagnosis), item.ComputerDiagnosis, input.ComputerDiagnosis),
            (nameof(item.AirConditioning), item.AirConditioning, input.AirConditioning),
            (nameof(item.TyreWheel), item.TyreWheel, input.TyreWheel),
            (nameof(item.Battery), item.Battery, input.Battery),
            (nameof(item.BodyPaint), item.BodyPaint, input.BodyPaint),
            (nameof(item.WashDetailing), item.WashDetailing, input.WashDetailing),
            (nameof(item.MobileGarage), item.MobileGarage, input.MobileGarage),
        };
        var now = DateTime.UtcNow;
        var userId = access.UserId;
        foreach (var change in changes.Where(x => x.Old != x.New))
            db.ModuleChanges.Add(new ModuleChange { Module = change.Module, OldValue = change.Old, NewValue = change.New, UserId = userId, ChangedUtc = now });
        item.SpareParts = input.SpareParts;
        item.Garage = input.Garage;
        item.Inventory = input.Inventory;
        item.NegativeStock = input.NegativeStock;
        item.JobCard = input.JobCard;
        item.ComplaintRequired=input.ComplaintRequired;
        item.CompletionTimeEnabled=input.CompletionTimeEnabled;
        item.VehicleInspection = input.VehicleInspection;
        item.EstimateQuotation = input.EstimateQuotation;
        item.CustomerApproval = input.CustomerApproval;
        item.TechnicianAssignment = input.TechnicianAssignment;
        item.ServiceHistory = input.ServiceHistory;
        item.PhotoUpload = input.PhotoUpload;
        item.Warranty = input.Warranty;
        item.AutoCreateProductSubcategory = input.AutoCreateProductSubcategory;
        item.BarcodeScanning = input.BarcodeScanning;
        item.AutoDeductParts = input.AutoDeductParts;
        item.CreditSales = input.CreditSales;
        item.SplitPayment = input.SplitPayment;
        item.Vat = input.Vat;
        item.Purchase = input.Purchase;
        item.Sales = input.Sales;
        item.Customer = input.Customer;
        item.Vehicle = input.Vehicle;
        item.Accounting = input.Accounting;
        item.Reports = input.Reports;
        item.Notifications = input.Notifications;
        item.GeneralService = input.GeneralService;
        item.Mechanical = input.Mechanical;
        item.Electrical = input.Electrical;
        item.ComputerDiagnosis = input.ComputerDiagnosis;
        item.AirConditioning = input.AirConditioning;
        item.TyreWheel = input.TyreWheel;
        item.Battery = input.Battery;
        item.BodyPaint = input.BodyPaint;
        item.WashDetailing = input.WashDetailing;
        item.MobileGarage = input.MobileGarage;
        try { await db.SaveChangesAsync(ct); await tx.CommitAsync(ct); }
        catch (DbUpdateConcurrencyException)
        {
            ModelState.AddModelError("", "This record has changed. Reopen it before saving.");
            return View(input);
        }
        catch (Microsoft.Data.SqlClient.SqlException ex) when(ex.Number is 1205 or 1222)
        {
            ModelState.AddModelError("",UiText.Pick("Settings are busy. Reload and try again.","الإعدادات مشغولة. أعد التحميل وحاول مرة أخرى."));
            return View(input);
        }
        TempData["Message"] = "Module settings saved.";
        return RedirectToAction(nameof(Modules));
    }
}
