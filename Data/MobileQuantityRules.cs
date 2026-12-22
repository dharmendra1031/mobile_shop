using Garage_spare_parts.Models;
using Microsoft.EntityFrameworkCore;

namespace Garage_spare_parts.Data;

public static class MobileQuantityRules
{
    public static string WholePieceMessage => UiText.Pick("Enter whole quantities for mobiles and PCS/Piece items.","أدخل كميات صحيحة للهواتف والأصناف بالقطعة.");
    public static async Task<bool> HasFractionalPieceAsync(AppDbContext db,IEnumerable<(int ProductId,decimal Quantity)> lines,CancellationToken ct)
    {
        var ids=lines.Where(x=>x.Quantity!=decimal.Truncate(x.Quantity)).Select(x=>x.ProductId).Distinct().ToArray();
        if(ids.Length==0)return false;
        return await (from p in db.Products.AsNoTracking()
                      join u in db.Lookups.AsNoTracking() on p.UnitId equals u.Id
                      where ids.Contains(p.Id) && (p.ProductType==RetailProductType.Mobile ||
                          u.Code.ToUpper()=="PCS" || u.Name.Trim().ToUpper()=="PCS" || u.Name.Trim().ToUpper()=="PIECE" || u.Name.Trim().ToUpper()=="PIECES")
                      select p.Id).AnyAsync(ct);
    }
    public static async Task<bool> FractionalSalesReturnAsync(AppDbContext db,int invoiceId,IEnumerable<ReturnQuantity> lines,CancellationToken ct)
    {
        var ids=lines.Where(x=>x.Quantity!=decimal.Truncate(x.Quantity)).Select(x=>x.LineId).Distinct().ToArray();
        if(ids.Length==0)return false;
        return await db.Database.SqlQuery<int>($"""
            SELECT l.Id AS [Value] FROM dbo.SalesLines l
            JOIN dbo.Products p ON p.Id=l.ProductId JOIN dbo.Lookups u ON u.Id=l.UnitId
            WHERE l.InvoiceId={invoiceId} AND (p.ProductType=1 OR u.Code=N'PCS' OR UPPER(LTRIM(RTRIM(u.Name))) IN(N'PCS',N'PIECE',N'PIECES'))
            """).Where(x=>ids.Contains(x)).AnyAsync(ct);
    }

    public static async Task<bool> FractionalPurchaseReturnAsync(AppDbContext db,int invoiceId,IEnumerable<ReceiptLineInput> lines,CancellationToken ct)
    {
        var ids=lines.Where(x=>x.Quantity!=decimal.Truncate(x.Quantity)).Select(x=>x.OrderLineId).Distinct().ToArray();
        if(ids.Length==0)return false;
        return await db.Database.SqlQuery<int>($"""
            SELECT l.OrderLineId AS [Value] FROM dbo.PurchaseInvoiceLines l
            JOIN dbo.PurchaseLines pl ON pl.Id=l.OrderLineId JOIN dbo.Products p ON p.Id=pl.ProductId
            JOIN dbo.Lookups u ON u.Id=p.UnitId
            WHERE l.InvoiceId={invoiceId} AND (p.ProductType=1 OR u.Code=N'PCS' OR UPPER(LTRIM(RTRIM(u.Name))) IN(N'PCS',N'PIECE',N'PIECES'))
            """).Where(x=>ids.Contains(x)).AnyAsync(ct);
    }
}
