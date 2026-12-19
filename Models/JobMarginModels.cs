namespace Garage_spare_parts.Models;
public sealed class JobMarginRow
{
    public int JobId {get;set;}
    public int InvoiceId {get;set;}
    public string JobNumber {get;set;}="";
    public string InvoiceNumber {get;set;}="";
    public decimal Revenue {get;set;}
    public decimal OriginalRevenue {get;set;}
    public decimal ReturnedRevenue {get;set;}
    public decimal PartsRevenue {get;set;}
    public decimal ServiceRevenue {get;set;}
    public decimal LabourRevenue {get;set;}
    public decimal? PartsCost {get;set;}
    public decimal? LabourCost {get;set;}
    public string? CommissionTechnician {get;set;}
    public decimal? CommissionRate {get;set;}
    public decimal? CalculatedCommission {get;set;}
    public decimal? ApprovedCommission {get;set;}
    public decimal? WarrantyPartsCost {get;set;}
    public decimal? WarrantyLabourCost {get;set;}
    public decimal AttributedExpense {get;set;}
    public decimal? NetAfterAttribution=>Contribution-AttributedExpense;
    public decimal? Contribution=>DirectMargin-ApprovedCommission-WarrantyPartsCost-WarrantyLabourCost;
    public decimal? DirectMargin=>PartsCost.HasValue&&LabourCost.HasValue?Revenue-PartsCost.Value-LabourCost.Value:null;
}
public sealed record JobMarginPage(DateOnly From,DateOnly To,int Page,bool HasNext,IReadOnlyList<JobMarginRow> Rows,decimal KnownMargin,long UnknownJobs,decimal KnownContribution,long IncompleteJobs,decimal AttributedExpenses,WorkshopOverheadTotals Overhead)
{
    public decimal? CohortNet=>IncompleteJobs==0&&Overhead.UnclassifiedCount==0?KnownContribution-AttributedExpenses-Overhead.Overhead:null;
    public string Scope=>UiText.Pick("Current branch, invoice date cohort; all posted returns to date. Direct margin is net invoice revenue excluding VAT less actual net issued-parts cost and recorded closed-session labour cost. Unknown or missing cost stays unknown. Contribution deducts approved commission once, recorded warranty replacements net of reversals and delivered free-service labour. Unapproved positive or unsnapshotted commission stays unknown. Additional classified job expenses and classified branch overhead are deducted once. Overhead is selected by original expense date and net of all reversals to date. A net figure is shown only with no unknown job costs or unclassified active expenses in the period. This is an invoice-cohort operating result, not a statutory period P&L.","الفرع الحالي، حسب تاريخ الفاتورة؛ جميع المرتجعات المرحلة حتى الآن. الهامش المباشر هو صافي الإيراد دون الضريبة ناقص تكلفة القطع المصروفة الصافية وتكلفة ساعات العمل المغلقة. تبقى التكلفة المجهولة مجهولة. تخصم المساهمة العمولة المعتمدة مرة واحدة وقطع الضمان بعد العكس وعمل الضمان المجاني المسلم. العمولة غير المعتمدة أو غير المسجلة مجهولة. تخصم مصروفات العمل والمصروفات العامة المصنفة مرة واحدة حسب تاريخ المصروف الأصلي وبعد جميع العكوس. يظهر الصافي فقط عند اكتمال التكاليف وتصنيف المصروفات. هذه نتيجة تشغيلية حسب الفواتير وليست قائمة أرباح وخسائر قانونية.");
}
