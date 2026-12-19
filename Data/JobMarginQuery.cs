using Garage_spare_parts.Models;
using Microsoft.EntityFrameworkCore;
namespace Garage_spare_parts.Data;
public static class JobMarginQuery
{
 public static IQueryable<JobMarginRow> Query(AppDbContext db,int branch,DateTime start,DateTime end)
 {
 return db.Database.SqlQuery<JobMarginRow>($"""
            SELECT j.Id JobId,i.Id InvoiceId,j.Number JobNumber,i.Number InvoiceNumber,
                CONVERT(decimal(28,3),a.Revenue) Revenue,
                CONVERT(decimal(28,3),a.OriginalRevenue) OriginalRevenue,
                CONVERT(decimal(28,3),a.ReturnedRevenue) ReturnedRevenue,
                CONVERT(decimal(28,3),a.Revenue-a.Services) PartsRevenue,
                CONVERT(decimal(28,3),a.Services-a.Labour) ServiceRevenue,
                CONVERT(decimal(28,3),a.Labour) LabourRevenue,
                CASE WHEN EXISTS(SELECT 1 FROM dbo.SalesLines l WHERE l.InvoiceId=i.Id AND l.ProductId IS NOT NULL AND
                    l.Quantity<>COALESCE((SELECT -SUM(CONVERT(decimal(28,3),m.Quantity)) FROM dbo.JobPartMovements m WHERE m.JobCardId=j.Id AND m.BranchId=i.BranchId AND m.ProductId=l.ProductId),0)
                        +COALESCE((SELECT SUM(CONVERT(decimal(28,3),m.Quantity)) FROM dbo.DeliveredPartReturns c JOIN dbo.StockMovements m ON m.VoucherId=c.StockVoucherId WHERE c.LineId=l.Id AND m.BranchId=i.BranchId AND m.ProductId=l.ProductId),0))
                    OR EXISTS(SELECT 1 FROM dbo.JobPartMovements m WHERE m.JobCardId=j.Id AND m.BranchId=i.BranchId AND m.CostAmount IS NULL)
                    THEN NULL ELSE CONVERT(decimal(28,3),COALESCE(p.Cost,0)) END PartsCost,
                CASE WHEN w.Sessions>0 AND w.Sessions=w.Known THEN CONVERT(decimal(28,3),w.Cost) ELSE NULL END LabourCost,
                t.Name CommissionTechnician,c.Rate CommissionRate,
                CASE WHEN c.Basis IN(1,2) THEN CONVERT(decimal(28,3),ROUND((CASE c.Basis WHEN 1 THEN a.Labour ELSE a.Services END)*c.Rate/100,3)) ELSE NULL END CalculatedCommission,
                CASE WHEN ca.Amount IS NOT NULL THEN ca.Amount WHEN cc.Amount=0 THEN CONVERT(decimal(18,3),0) ELSE NULL END ApprovedCommission,
                CASE WHEN wp.Expected<>wp.Known THEN NULL ELSE CONVERT(decimal(28,3),COALESCE(wp.Cost,0)) END WarrantyPartsCost,
                CASE WHEN wf.UnknownJobs>0 THEN NULL ELSE CONVERT(decimal(28,3),COALESCE(wf.Cost,0)) END WarrantyLabourCost,
                CONVERT(decimal(28,3),COALESCE(oh.Cost,0)) AttributedExpense
            FROM dbo.SalesInvoices i JOIN dbo.JobCards j ON j.Id=i.JobCardId AND j.BranchId=i.BranchId
            LEFT JOIN dbo.JobCommissionTerms c ON c.InvoiceId=i.Id LEFT JOIN dbo.Technicians t ON t.Id=c.TechnicianId
            CROSS APPLY(SELECT SUM(CONVERT(decimal(28,3),l.NetAmount-COALESCE(r.Returned,0))) Revenue,
                SUM(CONVERT(decimal(28,3),l.NetAmount)) OriginalRevenue,
                SUM(CONVERT(decimal(28,3),COALESCE(r.Returned,0))) ReturnedRevenue,
                SUM(CONVERT(decimal(28,3),CASE WHEN l.ProductId IS NULL THEN l.NetAmount-COALESCE(r.Returned,0) ELSE 0 END)) Services,
                SUM(CONVERT(decimal(28,3),CASE WHEN l.ProductId IS NULL AND l.Rate>0 AND l.NetAmount>0
                    THEN z.LabourNet-dbo.SalesReturnAllocation(z.LabourNet,l.NetAmount,CONVERT(decimal(18,3),COALESCE(r.Returned,0))) ELSE 0 END)) Labour
                FROM dbo.SalesLines l
                OUTER APPLY(SELECT SUM(CONVERT(decimal(28,3),rl.NetAmount)) Returned FROM dbo.SalesReturnLines rl JOIN dbo.SalesReturns rr ON rr.Id=rl.ReturnId WHERE rl.LineId=l.Id AND rr.InvoiceId=i.Id AND rr.BranchId=i.BranchId) r
                CROSS APPLY(SELECT CASE WHEN l.Rate>0 THEN dbo.SalesReturnAllocation(l.NetAmount,l.Rate,l.LabourRate) ELSE CONVERT(decimal(18,3),0) END LabourNet) z
                WHERE l.InvoiceId=i.Id) a
            OUTER APPLY(SELECT -SUM(CONVERT(decimal(28,3),m.CostAmount)) Cost FROM dbo.JobPartMovements m WHERE m.JobCardId=j.Id AND m.BranchId=i.BranchId) p
            OUTER APPLY(SELECT COUNT_BIG(*) Sessions,COUNT_BIG(CASE WHEN w.EndedUtc IS NOT NULL AND w.HourlyCost IS NOT NULL THEN 1 END) Known,
                SUM(CONVERT(decimal(28,3),ROUND(CONVERT(decimal(19,0),DATEDIFF_BIG(second,w.StartedUtc,w.EndedUtc))*w.HourlyCost/3600,3))) Cost
                FROM dbo.TechnicianWorkSessions w WHERE w.JobCardId=j.Id) w
            LEFT JOIN dbo.CommissionCandidates cc ON cc.InvoiceId=i.Id
            OUTER APPLY(SELECT SUM(CONVERT(decimal(28,3),a.Amount)) Amount FROM dbo.CommissionApprovals a WHERE a.InvoiceId=i.Id AND a.Status IN(1,2)) ca
            OUTER APPLY(SELECT COUNT_BIG(*) Expected,COUNT_BIG(m.CostAmount) Known,-SUM(CONVERT(decimal(28,3),m.CostAmount)) Cost
              FROM dbo.SalesLines l JOIN dbo.PartWarrantyClaims p ON p.LineId=l.Id
              CROSS APPLY(SELECT p.StockVoucherId VoucherId UNION ALL SELECT p.ReverseVoucherId WHERE p.ReverseVoucherId IS NOT NULL) v
              LEFT JOIN dbo.StockMovements m ON m.VoucherId=v.VoucherId AND m.BranchId=i.BranchId AND m.ProductId=l.ProductId
              WHERE l.InvoiceId=i.Id AND p.StockVoucherId IS NOT NULL) wp
            OUTER APPLY(SELECT SUM(CASE WHEN sessions.Total=0 OR sessions.Total<>sessions.Known THEN 1 ELSE 0 END) UnknownJobs,
              SUM(sessions.Cost) Cost
              FROM dbo.SalesLines l JOIN dbo.JobWarrantyClaims cl ON cl.LineId=l.Id
              JOIN dbo.FreeWarrantyJobs f ON f.ClaimId=cl.Id JOIN dbo.JobCards fj ON fj.Id=f.JobCardId AND fj.BranchId=i.BranchId
              OUTER APPLY(SELECT COUNT_BIG(*) Total,COUNT_BIG(CASE WHEN w.EndedUtc IS NOT NULL AND w.HourlyCost IS NOT NULL THEN 1 END) Known,
               SUM(CONVERT(decimal(28,3),ROUND(CONVERT(decimal(19,0),DATEDIFF_BIG(second,w.StartedUtc,w.EndedUtc))*w.HourlyCost/3600,3))) Cost
               FROM dbo.TechnicianWorkSessions w WHERE w.JobCardId=f.JobCardId) sessions
              WHERE l.InvoiceId=i.Id AND f.DeliveredUtc IS NOT NULL) wf
            OUTER APPLY(SELECT SUM(CONVERT(decimal(28,3),a.GarageAmount)) Cost
                FROM dbo.WorkshopExpenseAttributions a JOIN dbo.Expenses e ON e.Id=a.ExpenseId AND e.BranchId=i.BranchId
                WHERE a.InvoiceId=i.Id AND a.Scope=1 AND a.RevokedUtc IS NULL
                AND NOT EXISTS(SELECT 1 FROM dbo.Expenses x WHERE x.OriginalId=e.Id)) oh
            WHERE i.BranchId={branch} AND i.PostedUtc>={start} AND i.PostedUtc<{end}
            """);
 }
}
