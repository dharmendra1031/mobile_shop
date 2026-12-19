using Garage_spare_parts.Models;
namespace Garage_spare_parts.Data;
public static class CostReportsPdf
{
    private static object Value(decimal? amount)=>(object?)amount??DBNull.Value;
    private static string Mark(string name,bool unknown)=>unknown?name+" — "+UiText.Pick("Unknown cost","تكلفة غير معروفة"):name;
    public static byte[] Valuation(StockValuePage p,CompanyProfile? company,Branch branch,string user)=>
        SupplierStatementPdf.RenderTable(UiText.Pick("Current stock valuation","تقييم المخزون الحالي"),DateTime.UtcNow.AddHours(3).ToString("dd-MM-yyyy HH:mm"),
            p.ValueLabel+": "+p.KnownValue.ToString("N3")+" | "+UiText.Pick("Unknown items","أصناف مجهولة")+": "+p.UnknownCount,string.Empty,
            [UiText.Get("Code"),UiText.Get("Product"),UiText.Get("Unit"),UiText.Pick("Quantity","الكمية"),UiText.Pick("Average (KD)","المتوسط (د.ك)"),UiText.Pick("Value (KD)","القيمة (د.ك)")],
            p.Rows.Select(r=>new object[]{r.Code,Mark(r.Name,r.CostValue==null),r.Unit,r.Quantity,Value(r.AverageCost),Value(r.CostValue)}),company,branch,user);
    public static byte[] Profit(ProductProfitPage p,CompanyProfile? company,Branch branch,string user)=>
        SupplierStatementPdf.RenderTable(UiText.Pick("Product gross profit","إجمالي ربح الصنف"),ReportPeriod.Range(p.From,p.To),
            UiText.Pick("Known profit subtotal (KD)","مجموع الربح المعروف (د.ك)")+": "+p.KnownProfit.ToString("N3")+" | "+UiText.Pick("Unknown groups","مجموعات مجهولة")+": "+p.UnknownCount,p.Scope,
            [UiText.Get("Code"),UiText.Get("Product"),UiText.Get("Unit"),UiText.Pick("Net sales (KD)","صافي المبيعات (د.ك)"),UiText.Pick("COGS (KD)","تكلفة المبيعات (د.ك)"),UiText.Pick("Gross profit (KD)","إجمالي الربح (د.ك)")],
            p.Rows.Select(r=>new object[]{r.Code,Mark(r.Name,r.Cost==null),r.Unit,r.Revenue,Value(r.Cost),Value(r.Profit)}),company,branch,user);
}
