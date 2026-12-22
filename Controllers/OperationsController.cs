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
        if((input.Kind is DocumentKind.Stock or DocumentKind.StockTransfer) && await db.DocumentSeries.AnyAsync(x=>x.BranchId==BranchId && x.Kind!=input.Kind && (x.Kind==DocumentKind.Stock || x.Kind==DocumentKind.StockTransfer) && x.Prefix==input.Prefix,ct))
            return BadRequest(UiText.Pick("Stock and transfer prefixes must be different.","يجب أن تختلف بادئات المخزون والتحويل."));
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
        ModelState.Remove(nameof(input.Code)); // The server owns terminal codes.
        if (!ModelState.IsValid) return BadRequest(ModelState);
        await using var tx=await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable,ct);
        if(!await MasterDuplicateRules.LockAsync(db,"PosTerminals",ct))
            return Conflict(UiText.Pick("Counters are busy. Please retry.","أجهزة نقاط البيع مشغولة. حاول مرة أخرى."));
        var row = await db.PosTerminals.SingleOrDefaultAsync(x => x.BranchId == BranchId && x.Id == input.Id, ct);
        if (input.Id != 0)
        {
            if (row is null) return NotFound();
            if (!MatchVersion(row, input.RowVersion)) return Conflict();
        }
        else
        {
            var branchCode=await db.Branches.AsNoTracking().Where(b=>b.Id==BranchId).Select(b=>b.Code).SingleAsync(ct);
            var existingCodes=await db.PosTerminals.AsNoTracking().Where(t=>t.BranchId==BranchId).Select(t=>t.Code).ToListAsync(ct);
            var code=MasterCodes.NextPosCode(branchCode,existingCodes);
            if(code==null) return BadRequest(UiText.Pick("No further POS counter code is available for this branch.","لا يوجد رمز جديد متاح لنقطة البيع لهذا الفرع."));
            row = new PosTerminal { BranchId = BranchId, Code=code };
            db.PosTerminals.Add(row);
        }
        row.Name = input.Name.Trim();
        var old=new {row.Active};
        row.Active = input.Active;
        var result=await SaveAsync("POS terminal saved",ct,System.Text.Json.JsonSerializer.Serialize(new {row.Code,Previous=old,Current=new {row.Active}}));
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
        return new(branch, general, series, terminals);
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
