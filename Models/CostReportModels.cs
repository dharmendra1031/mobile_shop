using System.ComponentModel.DataAnnotations;
namespace Garage_spare_parts.Models;
public sealed class StockValueRow
{
    public int ProductId {get;set;}
    public string Code {get;set;}="";
    public string Name {get;set;}="";
    public string Unit {get;set;}="";
    public decimal Quantity {get;set;}
    public decimal? CostValue {get;set;}
    public long LastMovementId {get;set;}
    public decimal? AverageCost=>CostValue.HasValue && Quantity>0?decimal.Round(CostValue.Value/Quantity,3,MidpointRounding.AwayFromZero):null;
}
public sealed record StockValuePage(string Search,bool UnknownOnly,int Page,bool HasNext,IReadOnlyList<StockValueRow> Rows,decimal KnownValue,long UnknownCount)
{
    public string ValueLabel=>UnknownCount>0 ? UiText.Pick("Known subtotal (KD)","المجموع المعروف (د.ك)")
        : UnknownOnly || !string.IsNullOrWhiteSpace(Search) ? UiText.Pick("Filtered stock value (KD)","قيمة المخزون المصفاة (د.ك)")
        : UiText.Pick("Total stock value (KD)","إجمالي قيمة المخزون (د.ك)");
    public string Scope=>UiText.Pick("Current branch carrying value. Moving average excludes recoverable VAT. Unknown historical or manual cost is not estimated. Known subtotal is not total stock valuation when unknown items remain.","القيمة الدفترية للفرع الحالي. متوسط متحرك دون الضريبة القابلة للاسترداد. لا تقدر التكلفة التاريخية أو اليدوية غير المعروفة. الإجمالي المعروف ليس إجمالي المخزون عند وجود تكاليف مجهولة.");
}
public sealed class CostBaselineInput
{
    [Range(1,int.MaxValue)] public int ProductId {get;set;}
    public decimal ExpectedQuantity {get;set;}
    public long LastMovementId {get;set;}
    [Range(typeof(decimal),"0","999999999999999.999")] public decimal CostValue {get;set;}
    [Required,StringLength(250)] public string Note {get;set;}="";
}
public sealed class ProductProfitRow
{
    public int ProductId {get;set;}
    public string Code {get;set;}="";
    public string Name {get;set;}="";
    public string Unit {get;set;}="";
    public decimal Revenue {get;set;}
    public decimal? Cost {get;set;}
    public long UnknownLines {get;set;}
    public decimal? Profit=>Cost.HasValue?Revenue-Cost:null;
}
public sealed record ProductProfitPage(DateOnly From,DateOnly To,int Page,bool HasNext,IReadOnlyList<ProductProfitRow> Rows,decimal KnownProfit,long UnknownCount)
{
    public string Scope=>UiText.Pick("Current branch. Net sales excluding VAT minus saved movement COGS. Retail returns use original sale cost on return date. Workshop parts use actual net job issues; financial-only workshop refunds do not restore inventory cost. Unknown or non-stock sales cost is not estimated; groups with unknown costs have no profit figure.","الفرع الحالي. صافي المبيعات دون الضريبة ناقص تكلفة الحركة المحفوظة. مرتجعات التجزئة بتكلفة البيع الأصلية في تاريخ المرتجع. قطع الورشة بصافي التكلفة المصروفة فعلياً، والرد المالي للورشة لا يعيد تكلفة المخزون. لا تقدر تكلفة المبيعات المجهولة أو غير المخزنية؛ لا يعرض ربح للمجموعات ذات تكلفة مجهولة.");
}
