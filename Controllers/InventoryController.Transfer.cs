using Garage_spare_parts.Data;
using Garage_spare_parts.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Globalization;

namespace Garage_spare_parts.Controllers;

public partial class InventoryController
{
    private IQueryable<TransferProductOption> TransferProductsQuery()
    {
        var arabic=UiText.Arabic;
        return Db.Database.SqlQuery<TransferProductOption>($"""
            SELECT p.Id,p.Code,COALESCE(p.Barcode,N'') Barcode,
                COALESCE(CASE WHEN {arabic}=1 THEN COALESCE(NULLIF(br.ArabicName,N''),br.Name) ELSE br.Name END,N'') Brand,
                CASE WHEN {arabic}=1 THEN COALESCE(NULLIF(p.ArabicName,N''),p.Name) ELSE p.Name END PartNumber,
                u.Name Unit,COALESCE(b.Quantity,CONVERT(decimal(18,3),0)) Balance,
                b.CostValue,p.SellingPrice
            FROM dbo.Products p JOIN dbo.Lookups u ON u.Id=p.UnitId
            LEFT JOIN dbo.Lookups br ON br.Id=p.BrandId
            LEFT JOIN dbo.StockBalances b ON b.BranchId={BranchId} AND b.ProductId=p.Id
            WHERE p.Active=1
            """);
    }

    private async Task<IActionResult> TransferEditor(StockInput input,CancellationToken ct)
    {
        var arabic=UiText.Arabic;
        var admin=await access.IsAdminAsync();
        var user=access.UserId!.Value;
        var stores=await Db.Branches.AsNoTracking()
            .Where(b=>b.Active && (b.Id==BranchId || admin || Db.UserBranches.Any(x=>x.UserId==user && x.BranchId==b.Id)))
            .OrderBy(b=>b.Code).Select(b=>new TransferStore(b.Id,b.Code,arabic && b.ArabicName!=null && b.ArabicName!=""?b.ArabicName:b.Name)).ToListAsync(ct);
        var source=stores.Single(x=>x.Id==BranchId);
        var ids=input.Lines.Select(x=>x.ProductId).Distinct().ToArray();
        var items=await TransferProductsQuery().Where(p=>ids.Contains(p.Id)).ToListAsync(ct);
        var series=await Db.DocumentSeries.AsNoTracking().SingleOrDefaultAsync(x=>x.BranchId==BranchId && x.Kind==DocumentKind.Stock,ct);
        var number=series==null?UiText.Pick("Not configured","غير مهيأ"):series.Prefix+series.NextNumber.ToString(CultureInfo.InvariantCulture).PadLeft(series.Digits,'0');
        Response.Headers.CacheControl="no-store";
        return View("Transfer",new TransferEditorPage(input,source,stores.Where(x=>x.Id!=BranchId).ToList(),items,
            number,DateTime.UtcNow.AddHours(3),(await access.SettingsAsync())!.BarcodeScanning));
    }

    [HttpGet,ResponseCache(NoStore=true,Location=ResponseCacheLocation.None)]
    public async Task<IActionResult> TransferProducts(string? q,int page=1,string? barcode=null,CancellationToken ct=default)
    {
        q=q?.Trim()??"";
        barcode=barcode?.Trim();
        if(!ModelState.IsValid || q.Length>150 || page<1 || page>100000 || barcode?.Length>64) return BadRequest();
        var query=TransferProductsQuery();
        if(!string.IsNullOrEmpty(barcode))
        {
            if(!(await access.SettingsAsync())!.BarcodeScanning)return Forbid();
            query=query.Where(x=>x.Barcode==barcode);
        }
        else if(q.Length>0)
            query=query.Where(x=>x.Code.StartsWith(q)||x.Barcode.StartsWith(q)||x.Brand.Contains(q)||x.PartNumber.Contains(q));
        const int size=40;
        var rows=await query.OrderBy(x=>x.Code).ThenBy(x=>x.Id).Skip((page-1)*size).Take(size+1).ToListAsync(ct);
        var c=CultureInfo.InvariantCulture;
        return Json(new {hasMore=rows.Count>size,items=rows.Take(size).Select(x=>new{
            x.Id,x.Code,x.Barcode,x.Brand,x.PartNumber,x.Unit,
            balance=x.Balance.ToString("0.000",c),costValue=x.CostValue?.ToString("0.000",c),sellingPrice=x.SellingPrice.ToString("0.000",c)
        })});
    }

    private async Task<byte[]> TransferPdf(StockVoucherRow voucher,CompanyProfile? company,string printedBy,CancellationToken ct)
    {
        // Source movement is the posted accounting value, not a recalculated master cost.
        var source=await Db.Branches.AsNoTracking().SingleAsync(b=>b.Id==voucher.BranchId,ct);
        var destination=await Db.Database.SqlQuery<int>($"SELECT DestinationId AS [Value] FROM dbo.StockVouchers WHERE Id={voucher.Id} AND Kind=7").SingleAsync(ct);
        var target=await Db.Branches.AsNoTracking().SingleAsync(b=>b.Id==destination,ct);
        var lines=await Db.Database.SqlQuery<TransferPrintLine>($"""
            SELECT p.Code ItemCode,COALESCE(br.Name,N'') Brand,br.ArabicName BrandArabic,
                p.Name PartNumber,p.ArabicName ArabicPartNumber,u.Name Unit,
                ABS(m.Quantity) Quantity,ABS(m.CostAmount) LineCost,p.SellingPrice
            FROM dbo.StockMovements m JOIN dbo.Products p ON p.Id=m.ProductId
            JOIN dbo.Lookups u ON u.Id=m.UnitId LEFT JOIN dbo.Lookups br ON br.Id=p.BrandId
            WHERE m.VoucherId={voucher.Id} AND m.BranchId={voucher.BranchId} AND m.Quantity<0
            """).OrderBy(x=>x.ItemCode).ToListAsync(ct);
        return StockTransferPdf.Render(voucher,lines,company,source,target,printedBy);
    }
}
