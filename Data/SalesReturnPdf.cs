using Garage_spare_parts.Models;
namespace Garage_spare_parts.Data;
public static class SalesReturnPdf
{
    public static byte[] Render(PostedReturnDetail model,CompanyProfile? company,Branch branch,string printedBy)
    {
        string[] headers=[UiText.Get("Code"),UiText.Get("Product"),UiText.Pick("Quantity","الكمية"),UiText.Pick("Discount (KD)","الخصم (د.ك)"),UiText.Pick("Net (KD)","الصافي (د.ك)"),UiText.Pick("VAT (KD)","الضريبة (د.ك)"),UiText.Pick("Total (KD)","الإجمالي (د.ك)")];
        return SeparatedReportPdf.Render(UiText.Pick("Sales return / refund","مرتجع مبيعات / رد مبلغ"),
            model.Header.Number+" | "+model.Header.InvoiceNumber+" | "+model.Header.PostedUtc.AddHours(3).ToString("dd-MM-yyyy HH:mm")+" | "+model.Header.CustomerName,
            UiText.Get("Total")+": "+model.Lines.Sum(x=>x.NetAmount+x.TaxAmount).ToString("N3")+" KD | "+UiText.Pick("Refund","المسترد")+": "+model.Refunds.Sum(x=>x.Amount).ToString("N3")+" KD",
            model.Header.Note+" | "+string.Join(" | ",model.Refunds.Select(x=>x.PaymentCode+" "+x.Amount.ToString("N3")+" KD")),headers,
            [1,3,1.1,1.3,1.3,1.3,1.5],
            model.Lines.Select(x=>new object?[]{x.ProductCode,x.ProductName,x.Quantity,x.Discount,x.NetAmount,x.TaxAmount,x.NetAmount+x.TaxAmount}),company,branch,printedBy,2);
    }
}
