using Garage_spare_parts.Models;
using Microsoft.EntityFrameworkCore;
namespace Garage_spare_parts.Data;
public static class FreeWarrantyJobs
{
    public static IQueryable<FreeWarrantyJobRow> Query(AppDbContext db,int branch)=>db.Database.SqlQuery<FreeWarrantyJobRow>($"""
        SELECT f.JobCardId,f.ClaimId,c.LineId,j.Number JobNumber,i.Number OriginalInvoice,COALESCE(i.CustomerName,N'') Customer,COALESCE(v.Number,N'') Vehicle,l.ProductName Service,
            f.DeliveredUtc,f.ReceivedBy,f.DeliveryNote
        FROM dbo.FreeWarrantyJobs f JOIN dbo.JobCards j ON j.Id=f.JobCardId JOIN dbo.JobWarrantyClaims c ON c.Id=f.ClaimId
        JOIN dbo.SalesLines l ON l.Id=c.LineId JOIN dbo.SalesInvoices i ON i.Id=l.InvoiceId LEFT JOIN dbo.Vehicles v ON v.Id=j.VehicleId
        WHERE j.BranchId={branch} AND i.BranchId={branch}
        """);
}
