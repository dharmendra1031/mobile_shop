using Garage_spare_parts.Models;
using Microsoft.EntityFrameworkCore;

namespace Garage_spare_parts.Data;

internal static class RetailBatterySources
{
    public static IQueryable<RetailCoreSource> ForInvoice(AppDbContext db, int branchId, int invoiceId) =>
        db.Database.SqlQuery<RetailCoreSource>($"""
                SELECT l.Id LineId,l.ProductCode+N' — '+l.ProductName Product,l.Quantity Sold,
                 CONVERT(decimal(28,3),COALESCE(r.Qty,0)) Returned,CONVERT(decimal(28,3),0) Received
                FROM dbo.SalesLines l JOIN dbo.SalesInvoices i ON i.Id=l.InvoiceId
                JOIN dbo.Lookups u ON u.Id=l.UnitId
                OUTER APPLY(SELECT SUM(Quantity) Qty FROM dbo.SalesReturnLines WHERE LineId=l.Id) r
                WHERE i.Id={invoiceId} AND i.BranchId={branchId} AND i.JobCardId IS NULL AND (u.Code=N'PCS' OR UPPER(LTRIM(RTRIM(u.Name))) IN (N'PCS',N'PIECE',N'PIECES'))
                  AND l.Quantity-COALESCE(r.Qty,0)>=1
                  AND NOT EXISTS(SELECT 1 FROM dbo.SalesLines otherLine
                      JOIN dbo.BatteryCores core ON core.RetailLineId=otherLine.Id
                      WHERE otherLine.InvoiceId=i.Id)
                """);
}
