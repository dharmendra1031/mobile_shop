namespace Garage_spare_parts.Models;
public sealed class RetailMarginRow
{
 public int InvoiceId {get;set;}
 public decimal Revenue {get;set;}
 public decimal Returned {get;set;}
 public decimal? PartsCost {get;set;}
 public decimal? WarrantyCost {get;set;}
}
public sealed class CombinedExpenseRow
{
 public decimal GarageOverhead {get;set;}
 public decimal OtherExpense {get;set;}
 public decimal Unclassified {get;set;}
 public long UnclassifiedCount {get;set;}
}
public sealed record ProfitMetric(string Label,decimal? Value);
public sealed record CombinedProfitPage(DateOnly From,DateOnly To,int BranchId,string Mode,IReadOnlyList<Branch> Branches,bool SpareParts,bool Garage,IReadOnlyList<ProfitMetric> Metrics,long UnknownCosts,long UnclassifiedExpenses)
{
 public string Scope=>UiText.Pick("Invoice-date cohort; all linked returns, costs and reversals to date. Job overhead follows the original invoice; branch overhead and other expenses follow original expense dates, net of reversals. Commission is recognized once when approved. Unclassified expenses or missing historical costs suppress the operating net. This is not a statutory period P&L.","حسب تاريخ الفاتورة مع جميع المرتجعات والتكاليف والعكوس المرتبطة حتى الآن. تتبع مصروفات العمل الفاتورة الأصلية والمصروفات العامة تاريخ المصروف الأصلي بعد العكس. تحتسب العمولة المعتمدة مرة واحدة. لا يظهر صافي التشغيل عند وجود تكلفة مجهولة أو مصروف غير مصنف. ليست قائمة أرباح وخسائر قانونية.");
}
