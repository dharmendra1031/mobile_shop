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
    public async Task<IActionResult> OpeningStockTemplate(CancellationToken ct)
    {
        var products=await (from p in Db.Products.AsNoTracking()
            join b in Db.Lookups.AsNoTracking().Where(x=>x.Kind==LookupKind.Brand) on p.BrandId equals (int?)b.Id into brands
            from brand in brands.DefaultIfEmpty()
            where p.Active
            orderby brand.Name,p.Name,p.Id
            select new OpeningStockCatalogRow(brand==null?"":brand.Name,p.Name))
            .Take(OpeningStockWorkbook.MaxRows+1).ToListAsync(ct);
        if(products.Count>OpeningStockWorkbook.MaxRows)
            return BadRequest(UiText.Pick("Catalog exceeds the workbook safety size. Use smaller workbooks.","يتجاوز الكتالوج حجم الملف المسموح. استخدم ملفات أصغر."));
        return File(OpeningStockWorkbook.Template(products),"application/vnd.openxmlformats-officedocument.spreadsheetml.sheet","Opening_Stock_Products.xlsx");
    }

    [HttpPost, RequestSizeLimit(OpeningStockWorkbook.MaxBytes + 65536)]
    public async Task<IActionResult> OpeningStockExcel(IFormFile? workbook, CancellationToken ct)
    {
        if (!ModelState.IsValid || workbook is null || workbook.Length is <= 0 or > OpeningStockWorkbook.MaxBytes ||
            !Path.GetExtension(workbook.FileName).Equals(".xlsx", StringComparison.OrdinalIgnoreCase))
            return OpeningStockPage([], [UiText.Pick("Select an .xlsx workbook up to 5 MB.", "اختر ملف إكسل بصيغة xlsx لا يتجاوز 5 ميغابايت.")]);

        var errors = new List<string>();
        List<OpeningStockExcelRow> rows;
        try
        {
            using var stream = workbook.OpenReadStream();
            rows = OpeningStockWorkbook.Read(stream, errors, ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException and not OutOfMemoryException)
        {
            return OpeningStockPage([], [UiText.Pick("Use the downloaded template with one sheet and up to 5,000 rows.",
                "استخدم القالب المحمّل بورقة واحدة وبحد أقصى 5000 صف.")]);
        }

        if (errors.Count > 0) return OpeningStockPage([], errors);
        if(rows.Any(x=>x.SellingPrice.HasValue) && !await access.CanAsync("Products","Edit"))
            return OpeningStockPage([], [UiText.Pick("You do not have permission to change selling prices. Leave the column blank.","لا تملك صلاحية تغيير أسعار البيع. اترك العمود فارغاً.")]);
        var codes = rows.Where(x=>x.Code.Length>0).Select(x=>x.Code).Distinct().ToArray();
        var parts = rows.Where(x=>x.Code.Length==0).Select(x=>x.PartNumber).Distinct().ToArray();
        var products = await (from p in Db.Products.AsNoTracking()
            join u in Db.Lookups.AsNoTracking() on p.UnitId equals u.Id
            join b in Db.Lookups.AsNoTracking().Where(x=>x.Kind==LookupKind.Brand) on p.BrandId equals (int?)b.Id into brands
            from brand in brands.DefaultIfEmpty()
            where p.Active && (codes.Contains(p.Code)||parts.Contains(p.Name))
            select new { p.Id, p.Code, PartNumber=p.Name, Brand=brand==null?"":brand.Name, Unit=u.Name, UnitCode=u.Code,p.ProductType,p.SellingPrice })
            .ToListAsync(ct);
        var byCode=products.ToLookup(x=>x.Code,StringComparer.OrdinalIgnoreCase);
        var byPart=products.ToLookup(x=>OpeningStockWorkbook.MatchKey(x.Brand,x.PartNumber),StringComparer.OrdinalIgnoreCase);
        var ids=products.Select(x=>x.Id).Distinct().ToArray();
        var blocked=(await Db.Database.SqlQuery<int>($"""
            SELECT Id AS [Value] FROM dbo.Products WHERE dbo.CanReopenStock({BranchId}, Id)=0
            """).Where(id=>ids.Contains(id)).ToListAsync(ct)).ToHashSet();

        var preview=new List<OpeningStockPreviewRow>();
        var seen=new HashSet<int>();
        foreach(var row in rows)
        {
            var matches=row.Code.Length>0?byCode[row.Code]:byPart[OpeningStockWorkbook.MatchKey(row.Brand,row.PartNumber)];
            if(matches.Count()!=1)
            {
                errors.Add(OpeningStockWorkbook.RowError(row.Number,"Active Brand + Model Number (or legacy code) not found or ambiguous.","العلامة التجارية ورقم الموديل (أو الرمز) غير موجودين أو غير محددين."));
                continue;
            }
            var product=matches.Single();
            if((product.ProductType==RetailProductType.Mobile || MobileProductRules.IsPiece(product.UnitCode,product.Unit)) && row.Quantity!=decimal.Truncate(row.Quantity))
            {
                errors.Add(OpeningStockWorkbook.RowError(row.Number,"Enter whole quantities for mobiles and PCS/Piece items.","أدخل كميات صحيحة للهواتف والأصناف بالقطعة."));
                continue;
            }
            if(!seen.Add(product.Id))
            {
                errors.Add(OpeningStockWorkbook.RowError(row.Number,"Product is duplicated.","الصنف مكرر."));
                continue;
            }
            if(blocked.Contains(product.Id))
            {
                errors.Add(OpeningStockWorkbook.RowError(row.Number,"Opening stock is not allowed for this product in this branch.","الرصيد الافتتاحي غير مسموح لهذا الصنف في هذا الفرع."));
                continue;
            }
            preview.Add(new(product.Id,product.Code,product.PartNumber,product.Unit,row.Quantity,row.UnitCost,product.Brand,
                row.SellingPrice,row.SellingPrice.HasValue?product.SellingPrice:null));
        }
        return OpeningStockPage(errors.Count==0?preview:[],errors);
    }

    private IActionResult OpeningStockPage(IReadOnlyList<OpeningStockPreviewRow> rows, IReadOnlyList<string> errors)
    {
        Response.Headers.CacheControl="no-store";
        return View("OpeningStockExcel",new OpeningStockExcelPage(BranchId,Guid.NewGuid(),rows,errors));
    }
}
