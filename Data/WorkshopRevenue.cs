using Garage_spare_parts.Models;
using Microsoft.EntityFrameworkCore;

namespace Garage_spare_parts.Data;

// Posted invoice net revenue before VAT. Split discounts proportionally by the saved rates.
// Allocate refunds cumulatively against original net labour, keeping the rounding remainder in service.
public static class WorkshopRevenue
{
    public static IQueryable<ReportSummaryRow> Query(AppDbContext db,int branch,DateTime start,DateTime end,bool byModule=false)
    {
        var parts=UiText.Pick("Parts","قطع الغيار");
        var services=UiText.Pick("Service","الخدمات");
        var labour=UiText.Pick("Labour","الأجور");
        var labels=Enumerable.Range(1,10).Select(i=>WorkshopReportPage.ModuleLabel((GarageServiceModule)i)).ToArray();
        var unknown=UiText.Pick("Unclassified","غير مصنف");
        return db.Database.SqlQuery<ReportSummaryRow>($"""
            SELECT x.ModuleId*10+x.Kind Id,
                CASE WHEN {byModule}=1 THEN CONCAT(RIGHT(N'0'+CONVERT(nvarchar(2),x.ModuleId),2),N'-',k.Code) ELSE k.Code END Code,
                CASE WHEN {byModule}=1 THEN CONCAT(CASE x.ModuleId
                    WHEN 1 THEN {labels[0]} WHEN 2 THEN {labels[1]} WHEN 3 THEN {labels[2]} WHEN 4 THEN {labels[3]}
                    WHEN 5 THEN {labels[4]} WHEN 6 THEN {labels[5]} WHEN 7 THEN {labels[6]} WHEN 8 THEN {labels[7]}
                    WHEN 9 THEN {labels[8]} WHEN 10 THEN {labels[9]} ELSE {unknown} END,N' / ',k.Name)
                    ELSE k.Name END Name,
                COUNT_BIG(*) DocumentCount,
                CONVERT(decimal(28,3),SUM(x.Posted)) GrossAmount,
                CONVERT(decimal(28,3),SUM(x.Returned)) ReversalAmount,
                CONVERT(decimal(28,3),SUM(x.Posted-x.Returned)) NetAmount
            FROM (
                SELECT m.ModuleId,v.Kind,SUM(CONVERT(decimal(28,3),v.Amount)) Posted,CONVERT(decimal(28,3),0) Returned
                FROM dbo.SalesInvoices i JOIN dbo.SalesLines l ON l.InvoiceId=i.Id
                LEFT JOIN dbo.GarageServices s ON s.Id=l.ServiceId AND {byModule}=1
                CROSS APPLY(SELECT COALESCE(s.Module,0) ModuleId) m
                CROSS APPLY(SELECT CASE WHEN l.ProductId IS NULL AND l.Rate>0
                    THEN dbo.SalesReturnAllocation(l.NetAmount,l.Rate,l.LabourRate)
                    ELSE CONVERT(decimal(18,3),0) END LabourNet) a
                CROSS APPLY(VALUES (1,CASE WHEN l.ProductId IS NOT NULL THEN l.NetAmount ELSE 0 END),
                    (2,CASE WHEN l.ProductId IS NULL THEN l.NetAmount-a.LabourNet ELSE 0 END),
                    (3,a.LabourNet)) v(Kind,Amount)
                WHERE i.BranchId={branch} AND i.JobCardId IS NOT NULL AND i.PostedUtc>={start} AND i.PostedUtc<{end}
                    AND v.Amount<>0 AND ({byModule}=0 OR l.ProductId IS NULL)
                GROUP BY i.Id,m.ModuleId,v.Kind
                UNION ALL
                SELECT m.ModuleId,v.Kind,CONVERT(decimal(28,3),0),SUM(CONVERT(decimal(28,3),v.Amount))
                FROM dbo.SalesReturns r JOIN dbo.SalesInvoices i ON i.Id=r.InvoiceId
                JOIN dbo.SalesReturnLines rl ON rl.ReturnId=r.Id
                JOIN dbo.SalesLines l ON l.InvoiceId=i.Id AND l.Id=rl.LineId
                LEFT JOIN dbo.GarageServices s ON s.Id=l.ServiceId AND {byModule}=1
                CROSS APPLY(SELECT COALESCE(s.Module,0) ModuleId) m
                CROSS APPLY(SELECT CASE WHEN l.ProductId IS NULL AND l.Rate>0
                    THEN dbo.SalesReturnAllocation(l.NetAmount,l.Rate,l.LabourRate)
                    ELSE CONVERT(decimal(18,3),0) END LabourNet) a
                CROSS APPLY(SELECT SUM(CONVERT(decimal(28,3),p.NetAmount)) Cumulative
                    FROM dbo.SalesReturnLines p
                    JOIN dbo.SalesReturns pr ON pr.Id=p.ReturnId AND pr.InvoiceId=i.Id
                    WHERE p.LineId=l.Id AND pr.Id<=r.Id) q
                CROSS APPLY(SELECT CASE WHEN l.ProductId IS NULL AND l.NetAmount>0
                    THEN dbo.SalesReturnAllocation(a.LabourNet,l.NetAmount,CONVERT(decimal(18,3),q.Cumulative))
                       - dbo.SalesReturnAllocation(a.LabourNet,l.NetAmount,CONVERT(decimal(18,3),q.Cumulative-rl.NetAmount))
                    ELSE CONVERT(decimal(18,3),0) END LabourReturn) b
                CROSS APPLY(VALUES (1,CASE WHEN l.ProductId IS NOT NULL THEN rl.NetAmount ELSE 0 END),
                    (2,CASE WHEN l.ProductId IS NULL THEN rl.NetAmount-b.LabourReturn ELSE 0 END),
                    (3,b.LabourReturn)) v(Kind,Amount)
                WHERE i.BranchId={branch} AND r.BranchId={branch} AND i.JobCardId IS NOT NULL
                    AND r.PostedUtc>={start} AND r.PostedUtc<{end} AND v.Amount<>0 AND ({byModule}=0 OR l.ProductId IS NULL)
                GROUP BY r.Id,m.ModuleId,v.Kind
            ) x
            CROSS APPLY(SELECT CASE x.Kind WHEN 1 THEN N'PART' WHEN 2 THEN N'SVC' ELSE N'LAB' END Code,
                CASE x.Kind WHEN 1 THEN {parts} WHEN 2 THEN {services} ELSE {labour} END Name) k
            GROUP BY x.ModuleId,x.Kind,k.Code,k.Name
            """);
    }
}
