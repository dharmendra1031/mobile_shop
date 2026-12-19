using System.ComponentModel.DataAnnotations;
namespace Garage_spare_parts.Models;
public sealed class TechnicianCostRateInput
{
    [Range(1,int.MaxValue)] public int Id {get;set;}
    public string? Name {get;set;}
    public byte[]? Version {get;set;}
    [Range(typeof(decimal),"0","999999.999"),MasterDecimal] public decimal? HourlyCost {get;set;}
    [Range(1,2)] public int? CommissionBasis {get;set;}
}
public sealed class TechnicianCostRow
{
    public int TechnicianId {get;set;}
    public string Code {get;set;}="";
    public string Name {get;set;}="";
    public long WorkSeconds {get;set;}
    public decimal KnownCost {get;set;}
    public long UnknownSessions {get;set;}
    public decimal Hours=>WorkSeconds/3600m;
    public decimal? Cost=>UnknownSessions==0?KnownCost:null;
}
public sealed record TechnicianCostPage(DateOnly From,DateOnly To,int Page,bool HasNext,IReadOnlyList<TechnicianCostRow> Rows,decimal KnownCost,long UnknownSessions)
{
    public string Scope=>UiText.Pick("Current branch. Full closed sessions on their closure date. Each session uses its saved hourly cost, rounded to three KD decimals. Unknown historical rates are excluded from known subtotal. Operational direct labour cost, not payroll, commission or net profit.","الفرع الحالي. الجلسات المغلقة بالكامل حسب تاريخ الإغلاق. تستخدم كل جلسة تكلفة الساعة المحفوظة مقربة إلى ثلاثة أرقام عشرية. تستبعد الأسعار التاريخية المجهولة من المجموع المعروف. تكلفة عمل مباشرة وليست رواتب أو عمولات أو صافي ربح.");
}
