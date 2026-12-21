using Garage_spare_parts.Data;
using Garage_spare_parts.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Garage_spare_parts.Controllers;

[Authorize, ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class ItemPrintingController(AppDbContext db, AccessControl access) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index(int? brandId = null, int? categoryId = null, int? supplierId = null,
        int page = 1, bool pdf = false, string? mode = null, int? filterId = null, CancellationToken ct = default)
    {
        if ((await access.SettingsAsync())?.SpareParts != true ||
            !await access.CanAsync("Products", "View") ||
            !await access.CanAsync("Reports", "View")) return Forbid();

        // Preserve existing bookmarked report URLs, without exposing the old nested filter UI.
        if (filterId.HasValue)
        {
            if (brandId.HasValue || categoryId.HasValue || supplierId.HasValue ||
                filterId is <= 0 || mode is not ("brand" or "category" or "supplier"))
                return BadRequest(UiText.Pick("Invalid report filter.", "مرشح التقرير غير صالح."));
            if (mode == "brand") brandId = filterId;
            else if (mode == "category") categoryId = filterId;
            else supplierId = filterId;
        }

        if (!ModelState.IsValid || brandId is <= 0 || categoryId is <= 0 || supplierId is <= 0)
            return BadRequest(UiText.Pick("Invalid report filter.", "مرشح التقرير غير صالح."));

        if ((brandId.HasValue && !await access.CanAsync("Lookup.Brand", "View")) ||
            (categoryId.HasValue && !await access.CanAsync("Lookup.ProductCategory", "View")) ||
            (supplierId.HasValue && !await access.CanAsync("Purchase", "View")) ||
            (pdf && !await access.CanAsync("Reports", "Print"))) return Forbid();

        if (HttpContext.Session.GetInt32("BranchId") is not int branchId ||
            !await access.CanUseBranchAsync(branchId)) return Forbid();

        var arabic = UiText.Arabic;
        var filters = new List<string>();
        async Task<string?> LookupName(int id, LookupKind kind) =>
            await db.Lookups.AsNoTracking().Where(l => l.Id == id && l.Kind == kind && l.Active)
                .Select(l => arabic && l.ArabicName != null && l.ArabicName != "" ? l.ArabicName : l.Name)
                .SingleOrDefaultAsync(ct);
        IActionResult InvalidFilter() => BadRequest(UiText.Pick("Invalid or inactive filter.", "المرشح غير صالح أو غير نشط."));

        if (brandId is int brand)
        {
            var name = await LookupName(brand, LookupKind.Brand);
            if (name is null) return InvalidFilter();
            filters.Add(UiText.Pick("Brand", "العلامة التجارية") + ": " + name);
        }
        if (categoryId is int category)
        {
            var name = await LookupName(category, LookupKind.ProductCategory);
            if (name is null) return InvalidFilter();
            filters.Add(UiText.Pick("Category", "الفئة") + ": " + name);
        }
        if (supplierId is int supplier)
        {
            var name = await db.Suppliers.AsNoTracking().Where(s => s.Id == supplier && s.Active)
                .Select(s => arabic && s.ArabicName != null && s.ArabicName != "" ? s.ArabicName : s.Name)
                .SingleOrDefaultAsync(ct);
            if (name is null) return InvalidFilter();
            filters.Add(UiText.Pick("Supplier", "المورد") + ": " + name);
        }
        var filterName = filters.Count == 0 ? UiText.Pick("All items", "جميع الأصناف") : string.Join(" | ", filters);
        var brandFilter = brandId.GetValueOrDefault();
        var categoryFilter = categoryId.GetValueOrDefault();
        var supplierFilter = supplierId.GetValueOrDefault();

        // Product master prices; supplier membership comes from actual purchase receipts,
        // not the obsolete Product.SupplierId, and is scoped to the current branch.
        var query = db.Database.SqlQuery<ItemPrintingRow>($"""
            SELECT p.Id,
                   COALESCE(CASE WHEN {arabic}=1 THEN COALESCE(NULLIF(b.ArabicName,N''),b.Name)
                                 ELSE b.Name END,N'') AS BrandName,
                   CASE WHEN {arabic}=1 THEN COALESCE(NULLIF(p.ArabicName,N''),p.Name)
                        ELSE p.Name END AS PartNumber,
                   p.SellingPrice, p.PurchasePrice AS CostPrice
            FROM dbo.Products p
            LEFT JOIN dbo.Lookups b ON b.Id=p.BrandId AND b.Kind={(int)LookupKind.Brand}
            WHERE p.Active=1
                AND ({brandFilter}=0 OR p.BrandId={brandFilter})
                AND ({categoryFilter}=0 OR p.CategoryId={categoryFilter})
                AND ({supplierFilter}=0 OR EXISTS (
                    SELECT 1
                    FROM dbo.PurchaseReceipts gr
                    JOIN dbo.PurchaseDocuments d ON d.Id=gr.OrderId
                    JOIN dbo.PurchaseReceiptLines rl ON rl.ReceiptId=gr.Id
                    JOIN dbo.PurchaseLines l ON l.Id=rl.OrderLineId AND l.DocumentId=d.Id
                    WHERE gr.BranchId={branchId} AND d.BranchId={branchId}
                      AND d.SupplierId={supplierFilter} AND l.ProductId=p.Id
                ))
            """);
        var ordered = query.OrderBy(r => r.BrandName).ThenBy(r => r.PartNumber).ThenBy(r => r.Id);

        if (pdf)
        {
            // Use the same bounded PDF policy as the existing movement/stock reports.
            var rows = await ordered.Take(1001).ToListAsync(ct);
            if (rows.Count > 1000)
                return BadRequest(UiText.Pick("More than 1,000 items. Narrow the report filter before printing.",
                    "أكثر من 1000 صنف. ضيق نطاق المرشح قبل الطباعة."));
            var branch = await db.Branches.AsNoTracking().SingleAsync(x => x.Id == branchId, ct);
            return File(ItemPrintingPdf.Render(rows, filterName, branch), "application/pdf");
        }

        // Sum the entire current filter, not just the 10 visible rows.
        var totals = await query.GroupBy(r => 1).Select(g => new
        {
            Sale = g.Sum(r => r.SellingPrice),
            Cost = g.Sum(r => r.CostPrice)
        }).SingleOrDefaultAsync(ct);
        page = await ListPaging.PrepareAsync(this, ordered, page, ct);
        var items = await ordered.Skip((page - 1) * ListPaging.PageSize)
            .Take(ListPaging.PageSize + 1).ToListAsync(ct);
        var total = (int)(ViewData["ListCount"] ?? 0);
        return View(new ItemPrintingPage(brandId, categoryId, supplierId, filterName, page,
            items.Count > ListPaging.PageSize, total, items.Take(ListPaging.PageSize).ToList())
        {
            TotalSalePrice = totals?.Sale ?? 0m,
            TotalCostPrice = totals?.Cost ?? 0m
        });
    }
}
