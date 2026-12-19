using Garage_spare_parts.Data;
using Garage_spare_parts.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Garage_spare_parts.Controllers;

public partial class InventoryController
{
    [HttpGet, ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public IActionResult OpeningStockExcel() => OpeningStockPage([], []);

    [HttpGet, ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public IActionResult OpeningStockTemplate() => File(OpeningStockWorkbook.Template(),
        "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", "Opening_Stock_Template.xlsx");

    [HttpPost, RequestSizeLimit(OpeningStockWorkbook.MaxBytes + 65536)]
    public async Task<IActionResult> OpeningStockExcel(IFormFile? workbook, CancellationToken ct)
    {
        if (!ModelState.IsValid || workbook is null || workbook.Length is <= 0 or > OpeningStockWorkbook.MaxBytes ||
            !Path.GetExtension(workbook.FileName).Equals(".xlsx", StringComparison.OrdinalIgnoreCase))
            return OpeningStockPage([], [UiText.Pick("Select an .xlsx workbook up to 2 MB.", "اختر ملف إكسل بصيغة xlsx لا يتجاوز 2 ميغابايت.")]);

        var errors = new List<string>();
        List<OpeningStockExcelRow> rows;
        try
        {
            using var stream = workbook.OpenReadStream();
            rows = OpeningStockWorkbook.Read(stream, errors, ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException and not OutOfMemoryException)
        {
            return OpeningStockPage([], [UiText.Pick("Use the downloaded template with one sheet and at most 100 product rows.",
                "استخدم القالب المحمّل بورقة واحدة وبحد أقصى 100 صف أصناف.")]);
        }

        if (errors.Count > 0) return OpeningStockPage([], errors);
        var codes = rows.Select(x => x.Code).ToArray();
        var arabic = UiText.Arabic;
        var products = await (from p in Db.Products.AsNoTracking()
            join u in Db.Lookups.AsNoTracking() on p.UnitId equals u.Id
            where p.Active && codes.Contains(p.Code)
            select new { p.Id, p.Code, Name = arabic && p.ArabicName != null && p.ArabicName != "" ? p.ArabicName : p.Name, Unit = u.Code })
            .ToListAsync(ct);
        var byCode = products.ToLookup(x => x.Code, StringComparer.OrdinalIgnoreCase);
        var ids = products.Select(x => x.Id).ToArray();
        var blocked = (await Db.Database.SqlQuery<int>($"""
            SELECT Id AS [Value] FROM dbo.Products WHERE dbo.CanReopenStock({BranchId}, Id)=0
            """).Where(id => ids.Contains(id)).ToListAsync(ct)).ToHashSet();

        var preview = new List<OpeningStockPreviewRow>();
        foreach (var row in rows)
        {
            var matches = byCode[row.Code];
            if (matches.Count() != 1)
            {
                errors.Add(OpeningStockWorkbook.RowError(row.Number, "Active product code not found or ambiguous.", "رمز الصنف النشط غير موجود أو غير محدد."));
                continue;
            }

            var product = matches.Single();
            if (blocked.Contains(product.Id))
            {
                errors.Add(OpeningStockWorkbook.RowError(row.Number, "Opening stock is not allowed for this product in this branch.", "الرصيد الافتتاحي غير مسموح لهذا الصنف في هذا الفرع."));
                continue;
            }
            preview.Add(new(product.Id, product.Code, product.Name, product.Unit, row.Quantity, row.UnitCost));
        }

        return OpeningStockPage(errors.Count == 0 ? preview : [], errors);
    }

    private IActionResult OpeningStockPage(IReadOnlyList<OpeningStockPreviewRow> rows, IReadOnlyList<string> errors)
    {
        Response.Headers.CacheControl = "no-store";
        return View("OpeningStockExcel", new OpeningStockExcelPage(BranchId, Guid.NewGuid(), rows, errors));
    }
}
