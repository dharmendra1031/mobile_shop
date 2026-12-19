using Garage_spare_parts.Models;
using Microsoft.EntityFrameworkCore;
namespace Garage_spare_parts.Data;
public static class RetailMarginQuery
{
 public static IQueryable<RetailMarginRow> Query(AppDbContext db,int branch,DateTime start,DateTime end)=>db.Database.SqlQuery<RetailMarginRow>($"""
 SELECT i.Id InvoiceId,CONVERT(decimal(28,3),a.Revenue) Revenue,CONVERT(decimal(28,3),COALESCE(r.Amount,0)) Returned,
 CASE WHEN p.Expected<>p.Known OR x.Expected<>x.Known THEN NULL ELSE CONVERT(decimal(28,3),COALESCE(p.Cost,0)-COALESCE(x.Cost,0)) END PartsCost,
 CASE WHEN w.Expected<>w.Known THEN NULL ELSE CONVERT(decimal(28,3),COALESCE(w.Cost,0)) END WarrantyCost
 FROM dbo.SalesInvoices i
 CROSS APPLY(SELECT SUM(CONVERT(decimal(28,3),l.NetAmount)) Revenue FROM dbo.SalesLines l WHERE l.InvoiceId=i.Id) a
 OUTER APPLY(SELECT SUM(CONVERT(decimal(28,3),l.NetAmount)) Amount FROM dbo.SalesReturnLines l WHERE l.InvoiceId=i.Id) r
 OUTER APPLY(SELECT COUNT_BIG(*) Expected,COUNT_BIG(CASE WHEN m.CostAmount IS NOT NULL AND m.Quantity=-l.Quantity THEN 1 END) Known,
       -SUM(CONVERT(decimal(28,3),m.CostAmount)) Cost FROM (SELECT ProductId,SUM(Quantity) Quantity FROM dbo.SalesLines WHERE InvoiceId=i.Id AND ProductId IS NOT NULL GROUP BY ProductId) l
       LEFT JOIN dbo.StockMovements m ON m.VoucherId=i.StockVoucherId AND m.BranchId=i.BranchId AND m.ProductId=l.ProductId) p
 OUTER APPLY(SELECT COUNT_BIG(*) Expected,COUNT_BIG(CASE WHEN m.CostAmount IS NOT NULL AND m.Quantity=l.Quantity THEN 1 END) Known,
       SUM(CONVERT(decimal(28,3),m.CostAmount)) Cost
       FROM dbo.SalesReturns rr JOIN (SELECT ReturnId,ProductId,SUM(Quantity) Quantity FROM dbo.SalesReturnLines WHERE ProductId IS NOT NULL GROUP BY ReturnId,ProductId) l ON l.ReturnId=rr.Id
       LEFT JOIN dbo.StockMovements m ON m.VoucherId=rr.StockVoucherId AND m.BranchId=rr.BranchId AND m.ProductId=l.ProductId WHERE rr.InvoiceId=i.Id AND rr.BranchId=i.BranchId) x
 OUTER APPLY(SELECT COUNT_BIG(*) Expected,COUNT_BIG(m.CostAmount) Known,-SUM(CONVERT(decimal(28,3),m.CostAmount)) Cost
       FROM dbo.SalesLines l JOIN dbo.PartWarrantyClaims p ON p.LineId=l.Id
       CROSS APPLY(SELECT p.StockVoucherId VoucherId UNION ALL SELECT p.ReverseVoucherId WHERE p.ReverseVoucherId IS NOT NULL) v
       LEFT JOIN dbo.StockMovements m ON m.VoucherId=v.VoucherId AND m.BranchId=i.BranchId AND m.ProductId=l.ProductId
       WHERE l.InvoiceId=i.Id AND p.StockVoucherId IS NOT NULL) w
 WHERE i.BranchId={branch} AND i.JobCardId IS NULL AND i.PostedUtc>={start} AND i.PostedUtc<{end}
 """);
}
