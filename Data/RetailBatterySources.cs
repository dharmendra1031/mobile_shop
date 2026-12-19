using Garage_spare_parts.Models;
using Microsoft.EntityFrameworkCore;

namespace Garage_spare_parts.Data;

internal static class RetailBatterySources
{
    public static IQueryable<RetailCoreSource> ForInvoice(AppDbContext db, int branchId, int invoiceId) =>
        db.Database.SqlQuery<RetailCoreSource>($"""
                SELECT l.Id LineId,l.ProductCode+N' — '+l.ProductName Product,l.Quantity Sold,
                 CONVERT(decimal(28,3),COALESCE(r.Qty,0)) Returned,CONVERT(decimal(28,3),COALESCE(c.Qty,0)) Received
                FROM dbo.SalesLines l JOIN dbo.SalesInvoices i ON i.Id=l.InvoiceId JOIN dbo.Products p ON p.Id=l.ProductId
                JOIN dbo.Lookups u ON u.Id=l.UnitId
                OUTER APPLY(SELECT SUM(Quantity) Qty FROM dbo.SalesReturnLines WHERE LineId=l.Id) r
                OUTER APPLY(SELECT SUM(CONVERT(decimal(28,3),Quantity)) Qty FROM dbo.BatteryCores WHERE RetailLineId=l.Id) c
                WHERE i.Id={invoiceId} AND i.BranchId={branchId} AND i.JobCardId IS NULL AND p.BatteryCoreEligible=1 AND u.Code=N'PCS'
                """);
}
