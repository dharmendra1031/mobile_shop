using Garage_spare_parts.Models;
namespace Garage_spare_parts.Data;

public static class PartOneReportsPdf
{
    public static byte[] Comparison(PriceComparisonPage p,CompanyProfile? company,Branch branch,string user)
    {
        if(p.HasNext || p.Rows.Count>1000 || !p.ProductId.HasValue) throw new ArgumentException("Complete product quotation comparison required.");
        return SeparatedReportPdf.Render(p.Title,ReportPeriod.Range(p.From,p.To),
            UiText.Pick("Quotations","العروض")+": "+p.Rows.Count,"",
            [UiText.Pick("Quotation","عرض السعر"),UiText.Get("Supplier"),UiText.Get("Date"),UiText.Pick("Valid until","صالح حتى"),UiText.Get("Status"),UiText.Pick("SKU","رمز الصنف"),UiText.Get("Product"),UiText.Get("Unit"),UiText.Pick("Qty","الكمية"),UiText.Pick("Rate (KD)","السعر (د.ك)"),UiText.Pick("Discount (KD)","الخصم (د.ك)"),UiText.Pick("Net rate (KD)","السعر الصافي (د.ك)"),UiText.Pick("VAT (KD)","الضريبة (د.ك)"),UiText.Pick("Total (KD)","الإجمالي (د.ك)")],
            [1.1,1.0,.75,.75,.75,.6,1.05,.45,.55,.7,.7,.7,.65,.75],
            p.Rows.Select(r=>new object?[]{r.Number,r.SupplierName,r.DocumentDate.ToString("dd-MM-yyyy"),r.ValidUntil?.ToString("dd-MM-yyyy"),r.StatusAt(p.Today),r.ProductCode,r.ProductName,r.UnitCode,r.Quantity,r.Rate,r.Discount,r.NetRate,r.TaxAmount,r.Total}),company,branch,user,8);
    }
    public static byte[] Movement(ProductMovementReportPage p,CompanyProfile? company,Branch branch,string user)
    {
        if(p.HasNext || p.Rows.Count>1000) throw new ArgumentException("Complete movement report required.");
        return SupplierStatementPdf.RenderTable(p.Title,ReportPeriod.Range(p.From,p.To)+" | "+(p.Unit.Length==0?UiText.Get("All"):p.Unit),
            UiText.Pick("Product / unit groups","مجموعات الصنف / الوحدة")+": "+p.Rows.Count,p.Scope,
            [UiText.Pick("SKU","رمز الصنف"),UiText.Pick("Model Number","رقم الموديل"),UiText.Get("Unit"),UiText.Pick("Sold qty","الكمية المباعة"),UiText.Pick("Returned qty","الكمية المرتجعة"),UiText.Pick("Net qty","صافي الكمية")],
            p.Rows.Select(r=>new object[]{r.Code,r.Name,r.UnitCode,r.Sold,r.Returned,r.Net}),company,branch,user);
    }
}
