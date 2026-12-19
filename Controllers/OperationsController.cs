using Garage_spare_parts.Data;
using Garage_spare_parts.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace Garage_spare_parts.Controllers;

[Authorize]
public class OperationsController(AppDbContext db, AccessControl access) : Controller
{
    private int BranchId => HttpContext.Session.GetInt32("BranchId")!.Value;

    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken ct) => View(await LoadAsync(ct));

    [HttpPost]
    public async Task<IActionResult> General(GeneralPreferences input, CancellationToken ct)
    {
        if (!ModelState.IsValid) return View("Index", await LoadAsync(ct));
        var row = await db.GeneralPreferences.FindAsync([BranchId], ct);
        if (row is null)
        {
            if (input.RowVersion is not null) return Conflict();
            row = new GeneralPreferences { BranchId = BranchId };
            db.GeneralPreferences.Add(row);
        }
        else if (!MatchVersion(row, input.RowVersion)) return Conflict();
        row.Language = input.Language;
        row.BarcodeFormat = input.BarcodeFormat;
        row.LabelWidthMm = input.LabelWidthMm;
        row.LabelHeightMm = input.LabelHeightMm;
        row.QuotationValidityDays = input.QuotationValidityDays;
        row.RequireCustomer = input.RequireCustomer;
        row.RequireCustomerMobile = input.RequireCustomerMobile;
        var previous=new {row.CurrencyLabel,row.GroupDigits,row.ShowCustomerMobile,row.ShowArabicName,row.ShowVatDetails,row.InvoiceMessageEn,row.InvoiceMessageAr,row.AllowPaidInvoiceEditCancel};
        row.AllowPaidInvoiceEditCancel=input.AllowPaidInvoiceEditCancel;
        row.CurrencyLabel=input.CurrencyLabel;
        row.GroupDigits=input.GroupDigits;
        row.ShowCustomerMobile=input.ShowCustomerMobile;
        row.ShowArabicName=input.ShowArabicName;
        row.ShowVatDetails=input.ShowVatDetails;
        row.InvoiceMessageEn=input.InvoiceMessageEn?.Trim();
        row.InvoiceMessageAr=input.InvoiceMessageAr?.Trim();
        return await SaveAsync("General settings saved", ct,System.Text.Json.JsonSerializer.Serialize(new {Previous=previous,Current=new {row.CurrencyLabel,row.GroupDigits,row.ShowCustomerMobile,row.ShowArabicName,row.ShowVatDetails,row.InvoiceMessageEn,row.InvoiceMessageAr,row.AllowPaidInvoiceEditCancel}}));
    }

    [HttpPost]
    public async Task<IActionResult> Series(DocumentSeries input, CancellationToken ct)
    {
        if (!ModelState.IsValid || !Enum.IsDefined(input.Kind)) return BadRequest(ModelState);
        var row = await db.DocumentSeries.FindAsync([BranchId, input.Kind], ct);
        if (row is null)
        {
            if (input.RowVersion is not null) return Conflict();
            row = new DocumentSeries { BranchId = BranchId, Kind = input.Kind };
            db.DocumentSeries.Add(row);
        }
        else
        {
            if (!MatchVersion(row, input.RowVersion)) return Conflict();
            if (input.NextNumber < row.NextNumber) return BadRequest(UiText.Get("The next number cannot be decreased."));
        }
        row.Prefix = input.Prefix;
        row.Digits = input.Digits;
        row.NextNumber = input.NextNumber;
        return await SaveAsync("Document numbering saved", ct);
    }

    [HttpPost]
    public async Task<IActionResult> Terminal(PosTerminal input, CancellationToken ct)
    {
        if (!ModelState.IsValid) return BadRequest(ModelState);
        await using var tx=await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable,ct);
        var ids=new[]{input.A4ProfileId,input.ReceiptProfileId,input.BarcodeProfileId}.OfType<int>().ToArray();
        var profiles=await db.PrintProfiles.AsNoTracking().Where(x=>x.BranchId==BranchId && x.Active && ids.Contains(x.Id)).ToListAsync(ct);
        if(input.A4ProfileId.HasValue && !profiles.Any(x=>x.Id==input.A4ProfileId && x.Kind==PrintKind.A4) ||
           input.ReceiptProfileId.HasValue && !profiles.Any(x=>x.Id==input.ReceiptProfileId && (x.Kind==PrintKind.Thermal58 || x.Kind==PrintKind.Thermal80)) ||
           input.BarcodeProfileId.HasValue && !profiles.Any(x=>x.Id==input.BarcodeProfileId && x.Kind==PrintKind.Barcode) ||
           input.AutoPrint && !input.InvoiceProfileId.HasValue)
            return BadRequest(UiText.Pick("Select valid active profiles for this branch and a default invoice profile for auto print.","اختر ملفات نشطة للفرع وملف فاتورة افتراضياً للطباعة التلقائية."));
        var row = await db.PosTerminals.SingleOrDefaultAsync(x => x.BranchId == BranchId && x.Id == input.Id, ct);
        if (input.Id != 0)
        {
            if (row is null) return NotFound();
            if (!MatchVersion(row, input.RowVersion)) return Conflict();
        }
        else
        {
            row = new PosTerminal { BranchId = BranchId };
            db.PosTerminals.Add(row);
        }
        row!.Code = input.Code;
        row.Name = input.Name.Trim();
        var old=new {row.Active,row.A4ProfileId,row.ReceiptProfileId,row.BarcodeProfileId,row.PreferReceipt,row.A4Landscape,row.AutoPrint,row.AskBeforePrint};
        row.Active = input.Active;
        row.A4ProfileId=input.A4ProfileId;
        row.ReceiptProfileId=input.ReceiptProfileId;
        row.BarcodeProfileId=input.BarcodeProfileId;
        row.PreferReceipt=input.PreferReceipt;
        row.A4Landscape=input.A4Landscape;
        row.AutoPrint=input.AutoPrint;
        row.AskBeforePrint=input.AskBeforePrint;
        var result=await SaveAsync("POS terminal saved",ct,System.Text.Json.JsonSerializer.Serialize(new {row.Code,Previous=old,Current=new {row.Active,row.A4ProfileId,row.ReceiptProfileId,row.BarcodeProfileId,row.PreferReceipt,row.A4Landscape,row.AutoPrint,row.AskBeforePrint}}));
        if(result is RedirectToActionResult) await tx.CommitAsync(ct);
        return result;
    }

    [HttpPost]
    public async Task<IActionResult> Printer(PrintProfile input, CancellationToken ct)
    {
        if (!ModelState.IsValid || !Enum.IsDefined(input.Kind)) return BadRequest(ModelState);
        await using var tx=await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable,ct);
        var row = await db.PrintProfiles.SingleOrDefaultAsync(x => x.BranchId == BranchId && x.Id == input.Id, ct);
        if (input.Id != 0)
        {
            if (row is null) return NotFound();
            if (!MatchVersion(row, input.RowVersion)) return Conflict();
        }
        else
        {
            row = new PrintProfile { BranchId = BranchId };
            db.PrintProfiles.Add(row);
        }
        if(input.Id!=0 && (!input.Active || row!.Kind!=input.Kind) &&
           await db.PosTerminals.AnyAsync(x=>x.BranchId==BranchId && (x.A4ProfileId==input.Id || x.ReceiptProfileId==input.Id || x.BarcodeProfileId==input.Id),ct))
            return Conflict(UiText.Pick("Remove this profile from workstation settings before changing its kind or disabling it.","أزل الملف من إعدادات الأجهزة قبل تغيير نوعه أو تعطيله."));
        var old=new {row!.Code,row.Kind,row.Copies,row.Active,row.DeviceName};
        row.Code = input.Code;
        row.Name = input.Name.Trim();
        row.Kind = input.Kind;
        row.Copies = input.Copies;
        row.Active = input.Active;
        row.DeviceName=input.DeviceName?.Trim();
        var result=await SaveAsync("Print profile saved",ct,System.Text.Json.JsonSerializer.Serialize(new {Previous=old,Current=new {row.Code,row.Kind,row.Copies,row.Active,row.DeviceName}}));
        if(result is RedirectToActionResult) await tx.CommitAsync(ct);
        return result;
    }

    private bool MatchVersion(object row, byte[]? version)
    {
        if (version is not { Length: 8 }) return false;
        var property = db.Entry(row).Property("RowVersion");
        if (property.CurrentValue is not byte[] current || !version.AsSpan().SequenceEqual(current)) return false;
        property.OriginalValue = version;
        return true;
    }

    private async Task<OperationalSettingsPage> LoadAsync(CancellationToken ct)
    {
        var branch = BranchId;
        var general = await db.GeneralPreferences.AsNoTracking().SingleOrDefaultAsync(x => x.BranchId == branch, ct)
            ?? new GeneralPreferences();
        var series = await db.DocumentSeries.AsNoTracking().Where(x => x.BranchId == branch).OrderBy(x => x.Kind).ToListAsync(ct);
        var terminals = await db.PosTerminals.AsNoTracking().Where(x => x.BranchId == branch).OrderBy(x => x.Code).Take(100).ToListAsync(ct);
        var printers = await db.PrintProfiles.AsNoTracking().Where(x => x.BranchId == branch).OrderBy(x => x.Code).Take(100).ToListAsync(ct);
        return new(branch, general, series, terminals, printers);
    }

    private async Task<IActionResult> SaveAsync(string message, CancellationToken ct,string? details=null)
    {
        db.AccessAudits.Add(new AccessAudit
        {
            ActorId = access.UserId, TargetId = BranchId, TargetType = "Branch", Action = message, Details=details, ChangedUtc = DateTime.UtcNow
        });
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateConcurrencyException) { return Conflict(UiText.Get("Settings changed. Reload and retry.")); }
        catch (DbUpdateException e) when (e.InnerException is SqlException { Number: 2601 or 2627 })
        {
            return Conflict(UiText.Get("A setting with this code already exists."));
        }
        TempData["Message"] = message;
        return RedirectToAction(nameof(Index));
    }
}
