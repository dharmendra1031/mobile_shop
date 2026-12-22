using Garage_spare_parts.Models;

namespace Garage_spare_parts.Data;

// Combine existing branch summaries without multiplying shared customer/supplier counts.
public static class DashboardConsolidation
{
    private static decimal? Sum(IReadOnlyList<DashboardSummary> rows,Func<DashboardSummary,decimal?> value)
        =>rows.Any(r=>value(r).HasValue)?rows.Sum(r=>value(r)??0):null;
    public static DashboardSummary Combine(IReadOnlyList<DashboardSummary> rows,long? customers,long? suppliers)
    {
        var stocks=rows.Where(r=>r.Stock!=null).Select(r=>r.Stock!).ToArray();
        var sales=rows.Where(r=>r.Sales!=null).Select(r=>r.Sales!).ToArray();
        var garages=rows.Where(r=>r.Garage!=null).Select(r=>r.Garage!).ToArray();
        var revenue=rows.Where(r=>r.WorkshopRevenue!=null).Select(r=>r.WorkshopRevenue!).ToArray();
        // A missing cash day is not a zero balance.
        decimal? cash=rows.Count>0 && rows.All(r=>r.ExpectedCash.HasValue)?rows.Sum(r=>r.ExpectedCash!.Value):null;
        return new DashboardSummary(customers,suppliers,
            stocks.Length==0?null:new StockDashboardRow{LowCount=stocks.Sum(x=>x.LowCount),OutCount=stocks.Sum(x=>x.OutCount),KnownCost=stocks.Sum(x=>x.KnownCost),UnknownCostCount=stocks.Sum(x=>x.UnknownCostCount)},
            Sum(rows,r=>r.TodayPurchase),Sum(rows,r=>r.TodayExpense),Sum(rows,r=>r.SupplierOutstanding),
            sales.Length==0?null:new SalesDashboardRow{TodaySales=sales.Sum(x=>x.TodaySales),TodayPartsSales=sales.Sum(x=>x.TodayPartsSales),TodayCollection=sales.Sum(x=>x.TodayCollection)},
            Sum(rows,r=>r.CustomerOutstanding),Sum(rows,r=>r.SupplierOverdue),cash,
            garages.Length==0?null:new GarageDashboardRow{OpenJobs=garages.Sum(x=>x.OpenJobs),Pending=garages.Sum(x=>x.Pending),UnderService=garages.Sum(x=>x.UnderService),Waiting=garages.Sum(x=>x.Waiting),Completed=garages.Sum(x=>x.Completed),Ready=garages.Sum(x=>x.Ready),Delivered=garages.Sum(x=>x.Delivered),Cancelled=garages.Sum(x=>x.Cancelled)},
            revenue.Length==0?null:new WorkshopRevenueDashboard(revenue.Sum(x=>x.Parts),revenue.Sum(x=>x.Service),revenue.Sum(x=>x.Labour)),
            Sum(rows,r=>r.TodayTechnicianHours),rows.Any(r=>r.DueMaintenance.HasValue)?rows.Sum(r=>r.DueMaintenance??0):null);
    }
}
