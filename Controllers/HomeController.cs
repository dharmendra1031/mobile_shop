using Garage_spare_parts.Data;
using Garage_spare_parts.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Garage_spare_parts.Controllers;

public class HomeController(AppDbContext db,AccessControl access) : Controller
{
    [Authorize,HttpGet,ResponseCache(NoStore=true,Location=ResponseCacheLocation.None)]
    public async Task<IActionResult> Index(CancellationToken ct)
    {
        if(await access.IsTechnicianAsync())
            return RedirectToAction("MyJobs","JobCards");
        var branch=HttpContext.Session.GetInt32("BranchId")!.Value;
        var all=branch==BranchContext.AllBranches;
        IReadOnlyList<DashboardBranchChoice> choices=[];
        if(await access.IsAdminAsync())
        {
            var arabic=UiText.Arabic;
            choices=await db.Branches.AsNoTracking().Where(b=>b.Active)
                .OrderBy(b=>b.Code).ThenBy(b=>b.Id)
                .Select(b=>new DashboardBranchChoice(b.Id,b.Code,arabic && b.ArabicName!=null && b.ArabicName!=""?b.ArabicName:b.Name)).ToListAsync(ct);
            ViewData["AdminBranchChoices"]=choices;
            ViewData["ActiveBranchId"]=branch;
            ViewData["AllBranches"]=all;
        }
        if (!await access.CanAsync("Reports","View")) return View(new DashboardSummary(null,null,null,null,null,null));
        var localToday=DateTime.UtcNow.AddHours(3).Date;
        var start=localToday.AddHours(-3);
        var end=start.AddDays(1);
        long? customers=null,suppliers=null;
        if (await access.CanAsync("Customers","View")) customers=await db.Customers.AsNoTracking().LongCountAsync(x=>x.Active,ct);
        if (await access.CanAsync("Suppliers","View")) suppliers=await db.Suppliers.AsNoTracking().LongCountAsync(x=>x.Active,ct);
        if(!all)
        {
            var row=await BranchSummary(branch,localToday,start,end,ct);
            return View(row with {CustomerCount=customers,SupplierCount=suppliers});
        }
        var rows=new List<DashboardSummary>(choices.Count);
        foreach(var choice in choices)
            rows.Add(await BranchSummary(choice.Id,localToday,start,end,ct));
        if(await access.CanAsync("CashBook","View"))
            ViewData["MissingCashBranches"]=rows.Count(r=>!r.ExpectedCash.HasValue);
        return View(DashboardConsolidation.Combine(rows,customers,suppliers));
    }

    private async Task<DashboardSummary> BranchSummary(int branch,DateTime localToday,DateTime start,DateTime end,CancellationToken ct)
    {
        StockDashboardRow? stock=null;
        decimal? purchase=null,expense=null,customerOutstanding=null;
        SupplierDashboardRow? supplierAccounts=null;
        SalesDashboardRow? sales=null;
        if (await access.CanAsync("Inventory","View"))
            stock=await db.Database.SqlQuery<StockDashboardRow>($"""
                SELECT COUNT_BIG(CASE WHEN p.Active=1 AND b.Quantity>0 AND b.Quantity<=p.MinimumStock THEN 1 END) LowCount,
                COUNT_BIG(CASE WHEN p.Active=1 AND COALESCE(b.Quantity,0)<=0 THEN 1 END) OutCount,
                CONVERT(decimal(28,3),COALESCE(SUM(CONVERT(decimal(28,3),COALESCE(b.CostValue,0))),0)) KnownCost,
                COUNT_BIG(CASE WHEN b.ProductId IS NOT NULL AND b.CostValue IS NULL THEN 1 END) UnknownCostCount
                FROM dbo.Products p LEFT JOIN dbo.StockBalances b ON b.ProductId=p.Id AND b.BranchId={branch}
                WHERE p.Active=1 OR b.ProductId IS NOT NULL
                """).SingleAsync(ct);
        if (await access.CanAsync("Purchase","View"))
            purchase=await db.Database.SqlQuery<decimal>($"""
                SELECT CONVERT(decimal(28,3),COALESCE(SUM(x.Amount),0)) [Value] FROM (
                    SELECT l.NetAmount+l.TaxAmount Amount FROM dbo.PurchaseInvoices i
                    JOIN dbo.PurchaseInvoiceLines l ON l.InvoiceId=i.Id
                    WHERE i.BranchId={branch} AND i.PostedUtc>={start} AND i.PostedUtc<{end}
                    UNION ALL
                    SELECT -(l.NetAmount+l.TaxAmount) FROM dbo.PurchaseReturns r
                    JOIN dbo.PurchaseReturnLines l ON l.ReturnId=r.Id
                    WHERE r.BranchId={branch} AND r.PostedUtc>={start} AND r.PostedUtc<{end}
                ) x
                """).SingleAsync(ct);
        if (await access.CanAsync("Expenses","View"))
            expense=await db.Database.SqlQuery<decimal>($"""
                SELECT CONVERT(decimal(28,3),COALESCE(SUM(CASE WHEN OriginalId IS NULL THEN Amount ELSE -Amount END),0)) [Value]
                FROM dbo.Expenses WHERE BranchId={branch} AND ExpenseDate={localToday}
                """).SingleAsync(ct);
        if (await access.CanAsync("SupplierAccounts","View"))
            supplierAccounts=await db.Database.SqlQuery<SupplierDashboardRow>($"""
                SELECT CONVERT(decimal(28,3),COALESCE(SUM(CONVERT(decimal(28,3),a.Total)-CONVERT(decimal(28,3),COALESCE(c.Amount,0))-CONVERT(decimal(28,3),(CONVERT(decimal(28,3),COALESCE(p.Paid,0))+CONVERT(decimal(28,3),COALESCE(aa.Amount,0))))+CONVERT(decimal(28,3),COALESCE(r.Amount,0))),0)) Outstanding,
                CONVERT(decimal(28,3),COALESCE(SUM(CASE WHEN i.DueDate<{DateOnly.FromDateTime(localToday)} THEN CONVERT(decimal(28,3),a.Total)-CONVERT(decimal(28,3),COALESCE(c.Amount,0))-CONVERT(decimal(28,3),(CONVERT(decimal(28,3),COALESCE(p.Paid,0))+CONVERT(decimal(28,3),COALESCE(aa.Amount,0))))+CONVERT(decimal(28,3),COALESCE(r.Amount,0)) ELSE 0 END),0)) Overdue
                FROM dbo.PurchaseInvoices i
                CROSS APPLY(SELECT SUM(CONVERT(decimal(28,3),l.NetAmount+l.TaxAmount)) Total FROM dbo.PurchaseInvoiceLines l WHERE l.InvoiceId=i.Id) a
                OUTER APPLY(SELECT SUM(CONVERT(decimal(28,3),CASE WHEN x.OriginalId IS NULL THEN x.Amount ELSE -x.Amount END)) Paid FROM dbo.SupplierPayments x WHERE x.InvoiceId=i.Id) p
                OUTER APPLY(SELECT SUM(Amount) Amount FROM dbo.AdvanceAllocations WHERE PurchaseInvoiceId=i.Id) aa
                OUTER APPLY(SELECT SUM(CONVERT(decimal(28,3),NetAmount+TaxAmount)) Amount FROM dbo.PurchaseReturnLines WHERE InvoiceId=i.Id) c
                OUTER APPLY(SELECT SUM(CONVERT(decimal(28,3),RefundAmount)) Amount FROM dbo.PurchaseReturns WHERE InvoiceId=i.Id) r
                WHERE i.BranchId={branch} AND CONVERT(decimal(28,3),a.Total)-CONVERT(decimal(28,3),COALESCE(c.Amount,0))>(CONVERT(decimal(28,3),COALESCE(p.Paid,0))+CONVERT(decimal(28,3),COALESCE(aa.Amount,0)))-CONVERT(decimal(28,3),COALESCE(r.Amount,0))
                """).SingleAsync(ct);
        var includeAccountCash=await access.CanAsync("CustomerAccounts","View");
        if(await access.CanAsync("Sales","View"))
            sales=await db.Database.SqlQuery<SalesDashboardRow>($"""
                SELECT CONVERT(decimal(28,3),COALESCE((
                    SELECT SUM(x.Amount) FROM (
                        SELECT CONVERT(decimal(28,3),l.NetAmount+l.TaxAmount) Amount
                        FROM dbo.SalesInvoices i JOIN dbo.SalesLines l ON l.InvoiceId=i.Id
                        WHERE i.BranchId={branch} AND i.PostedUtc>={start} AND i.PostedUtc<{end}
                        UNION ALL
                        SELECT -CONVERT(decimal(28,3),l.NetAmount+l.TaxAmount)
                        FROM dbo.SalesReturns r JOIN dbo.SalesReturnLines l ON l.ReturnId=r.Id
                        WHERE r.BranchId={branch} AND r.PostedUtc>={start} AND r.PostedUtc<{end}
                    ) x
                ),0)) TodaySales,
                CONVERT(decimal(28,3),COALESCE((
                    SELECT SUM(x.Amount) FROM (
                        SELECT CONVERT(decimal(28,3),l.NetAmount+l.TaxAmount) Amount
                        FROM dbo.SalesInvoices i JOIN dbo.SalesLines l ON l.InvoiceId=i.Id
                        WHERE i.BranchId={branch} AND i.PostedUtc>={start} AND i.PostedUtc<{end} AND l.ProductId IS NOT NULL
                        UNION ALL
                        SELECT -CONVERT(decimal(28,3),l.NetAmount+l.TaxAmount)
                        FROM dbo.SalesReturns r JOIN dbo.SalesReturnLines l ON l.ReturnId=r.Id
                        WHERE r.BranchId={branch} AND r.PostedUtc>={start} AND r.PostedUtc<{end} AND l.ProductId IS NOT NULL
                    ) x
                ),0)) TodayPartsSales,
                CONVERT(decimal(28,3),COALESCE((
                    SELECT SUM(CONVERT(decimal(28,3),p.Amount))
                    FROM dbo.CustomerCashMovements p
                    WHERE p.BranchId={branch} AND (p.AccountEntry=0 OR {includeAccountCash}=1) AND p.PostedUtc>={start} AND p.PostedUtc<{end}
                ),0)) TodayCollection
                """).SingleAsync(ct);
        if(await access.CanAsync("CustomerAccounts","View"))
            customerOutstanding=await db.Database.SqlQuery<decimal>($"""
                SELECT CONVERT(decimal(28,3),COALESCE(SUM(CONVERT(decimal(28,3),a.Total)-CONVERT(decimal(28,3),COALESCE(r.Returned,0))-CONVERT(decimal(28,3),(CONVERT(decimal(28,3),COALESCE(p.Paid,0))+CONVERT(decimal(28,3),COALESCE(aa.Amount,0))))),0)) [Value]
                FROM dbo.SalesInvoices i
                CROSS APPLY(SELECT SUM(CONVERT(decimal(28,3),l.NetAmount+l.TaxAmount)) Total FROM dbo.SalesLines l WHERE l.InvoiceId=i.Id) a
                OUTER APPLY(SELECT SUM(CONVERT(decimal(28,3),CASE WHEN x.OriginalId IS NULL AND x.ReturnId IS NULL THEN x.Amount ELSE -x.Amount END)) Paid FROM dbo.SalesPayments x WHERE x.InvoiceId=i.Id) p
                OUTER APPLY(SELECT SUM(Amount) Amount FROM dbo.AdvanceAllocations WHERE SalesInvoiceId=i.Id) aa
                OUTER APPLY(SELECT SUM(CONVERT(decimal(28,3),NetAmount+TaxAmount)) Returned FROM dbo.SalesReturnLines WHERE InvoiceId=i.Id) r
                WHERE i.BranchId={branch} AND i.CustomerId IS NOT NULL
                """).SingleAsync(ct);
        decimal? expectedCash=null;
        if(await access.CanAsync("CashBook","View"))
            expectedCash=await db.Database.SqlQuery<decimal>($"""
                SELECT CONVERT(decimal(28,3),d.OpeningAmount+a.InAmount-a.OutAmount) [Value] FROM dbo.CashDays d
                CROSS APPLY dbo.CashDayTotals(d.BranchId,d.BusinessDate) a WHERE d.BranchId={branch} AND d.BusinessDate={DateOnly.FromDateTime(localToday)}
                """).Select(x=>(decimal?)x).SingleOrDefaultAsync(ct);
        GarageDashboardRow? garage=null;
        if(await access.CanAsync("JobCards","View"))
            garage=await db.Database.SqlQuery<GarageDashboardRow>($"""
                SELECT COUNT_BIG(CASE WHEN Status BETWEEN 1 AND 10 THEN 1 END) OpenJobs,
                COUNT_BIG(CASE WHEN Status BETWEEN 1 AND 7 THEN 1 END) Pending,
                COUNT_BIG(CASE WHEN Status=6 THEN 1 END) UnderService,
                COUNT_BIG(CASE WHEN Status=7 THEN 1 END) Waiting,
                COUNT_BIG(CASE WHEN Status BETWEEN 8 AND 11 THEN 1 END) Completed,
                COUNT_BIG(CASE WHEN Status=10 THEN 1 END) Ready,
                COUNT_BIG(CASE WHEN Status=11 THEN 1 END) Delivered,
                COUNT_BIG(CASE WHEN Status=12 THEN 1 END) Cancelled
                FROM dbo.JobCards WHERE BranchId={branch}
                """).SingleAsync(ct);
        WorkshopRevenueDashboard? workshopRevenue=null;
        if(garage!=null && await access.CanAsync("Sales","View"))
        {
            var rows=await WorkshopRevenue.Query(db,branch,start,end).ToListAsync(ct);
            workshopRevenue=new WorkshopRevenueDashboard(rows.Where(x=>x.Id==1).Sum(x=>x.NetAmount),rows.Where(x=>x.Id==2).Sum(x=>x.NetAmount),rows.Where(x=>x.Id==3).Sum(x=>x.NetAmount));
        }
        decimal? todayTechnicianHours=null;
        if(garage!=null && (await access.SettingsAsync())!.TechnicianAssignment)
        {
            var seconds=await TechnicianPerformance.Query(db,branch,start,end).SumAsync(r=>(long?)r.WorkSeconds,ct);
            todayTechnicianHours=(seconds??0)/3600m;
        }
        long? dueMaintenance=null;
        if(garage!=null && (await access.SettingsAsync()) is {Vehicle:true,GeneralService:true})
            dueMaintenance=await MaintenanceReminders.Query(db,branch).LongCountAsync(x=>x.IsDue,ct);
        return new DashboardSummary(null,null,stock,purchase,expense,supplierAccounts?.Outstanding,sales,customerOutstanding,supplierAccounts?.Overdue,expectedCash,garage,workshopRevenue,todayTechnicianHours,dueMaintenance);
    }

    public IActionResult Error() => Problem(statusCode: 500);
}
