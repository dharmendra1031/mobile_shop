using Garage_spare_parts.Models;
using Microsoft.EntityFrameworkCore;
namespace Garage_spare_parts.Data;
public static class MobileChargeRevenue
{
 public static IQueryable<ReportSummaryRow> Query(AppDbContext db,int branch,DateTime start,DateTime end)
 {
  var labels=Enumerable.Range(0,7).Select(MobileChargeText.Label).ToArray();
  return db.Database.SqlQuery<ReportSummaryRow>($"""
    SELECT x.Kind Id,CONVERT(nvarchar(10),x.Kind) Code,
      CASE x.Kind WHEN 1 THEN {labels[1]} WHEN 2 THEN {labels[2]} WHEN 3 THEN {labels[3]} WHEN 4 THEN {labels[4]}
       WHEN 5 THEN {labels[5]} WHEN 6 THEN {labels[6]} ELSE {labels[0]} END Name,
      COUNT_BIG(*) DocumentCount,CONVERT(decimal(28,3),SUM(x.Posted)) GrossAmount,
      CONVERT(decimal(28,3),SUM(x.Returned)) ReversalAmount,CONVERT(decimal(28,3),SUM(x.Posted-x.Returned)) NetAmount
    FROM(
      SELECT v.Kind,SUM(CONVERT(decimal(28,3),v.Amount)) Posted,CONVERT(decimal(28,3),0) Returned
      FROM dbo.SalesInvoices i JOIN dbo.MobileDispatches d ON d.JobCardId=i.JobCardId
      JOIN dbo.SalesLines l ON l.InvoiceId=i.Id LEFT JOIN dbo.GarageServices s ON s.Id=l.ServiceId
      LEFT JOIN dbo.JobMobileChargeTypes m ON m.EstimateLineId=l.JobEstimateLineId
      CROSS APPLY(SELECT CASE WHEN l.ProductId IS NULL AND l.Rate>0 THEN dbo.SalesReturnAllocation(l.NetAmount,l.Rate,l.LabourRate) ELSE CONVERT(decimal(18,3),0) END LabourNet) a
      CROSS APPLY(VALUES
        (CASE WHEN l.ProductId IS NOT NULL THEN 6 WHEN m.EstimateLineId IS NOT NULL THEN m.ChargeType WHEN s.Module=10 THEN 0 ELSE 4 END,l.NetAmount-a.LabourNet),
        (5,a.LabourNet)) v(Kind,Amount)
      WHERE i.BranchId={branch} AND i.PostedUtc>={start} AND i.PostedUtc<{end} AND v.Amount<>0
      GROUP BY i.Id,v.Kind
      UNION ALL
      SELECT v.Kind,CONVERT(decimal(28,3),0),SUM(CONVERT(decimal(28,3),v.Amount))
      FROM dbo.SalesReturns r JOIN dbo.SalesInvoices i ON i.Id=r.InvoiceId
      JOIN dbo.MobileDispatches d ON d.JobCardId=i.JobCardId
      JOIN dbo.SalesReturnLines rl ON rl.ReturnId=r.Id JOIN dbo.SalesLines l ON l.Id=rl.LineId AND l.InvoiceId=i.Id
      LEFT JOIN dbo.GarageServices s ON s.Id=l.ServiceId LEFT JOIN dbo.JobMobileChargeTypes m ON m.EstimateLineId=l.JobEstimateLineId
      CROSS APPLY(SELECT CASE WHEN l.ProductId IS NULL AND l.Rate>0 THEN dbo.SalesReturnAllocation(l.NetAmount,l.Rate,l.LabourRate) ELSE CONVERT(decimal(18,3),0) END LabourNet) a
      CROSS APPLY(SELECT SUM(CONVERT(decimal(28,3),p.NetAmount)) Cumulative FROM dbo.SalesReturnLines p JOIN dbo.SalesReturns pr ON pr.Id=p.ReturnId AND pr.InvoiceId=i.Id WHERE p.LineId=l.Id AND pr.Id<=r.Id) q
      CROSS APPLY(SELECT CASE WHEN l.ProductId IS NULL AND l.NetAmount>0 THEN
          dbo.SalesReturnAllocation(a.LabourNet,l.NetAmount,CONVERT(decimal(18,3),q.Cumulative))
          -dbo.SalesReturnAllocation(a.LabourNet,l.NetAmount,CONVERT(decimal(18,3),q.Cumulative-rl.NetAmount))
          ELSE CONVERT(decimal(18,3),0) END LabourReturn) b
      CROSS APPLY(VALUES
        (CASE WHEN l.ProductId IS NOT NULL THEN 6 WHEN m.EstimateLineId IS NOT NULL THEN m.ChargeType WHEN s.Module=10 THEN 0 ELSE 4 END,rl.NetAmount-b.LabourReturn),
        (5,b.LabourReturn)) v(Kind,Amount)
      WHERE i.BranchId={branch} AND r.BranchId={branch} AND r.PostedUtc>={start} AND r.PostedUtc<{end} AND v.Amount<>0
      GROUP BY r.Id,v.Kind
    ) x GROUP BY x.Kind
    """);
 }
}
