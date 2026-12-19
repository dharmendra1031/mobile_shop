using Garage_spare_parts.Models;

namespace Garage_spare_parts.Data;

public static class CustomerStatementPdf
{
    public static byte[] Render(CustomerStatementPage model,CompanyProfile? company,Branch branch,string printedBy)
    {
        if(model.TooMany || model.Customer is null || model.Rows.Count>1000) throw new ArgumentException("A complete filtered statement is required.");
        string[] headers=[UiText.Get("Date"),UiText.Pick("Document","المستند"),UiText.Get("Type"),UiText.Pick("Invoice","الفاتورة"),UiText.Pick("Reference","المرجع"),
            UiText.Pick("Debit (KD)","مدين (د.ك)"),UiText.Pick("Credit (KD)","دائن (د.ك)"),UiText.Pick("Running balance (KD)","الرصيد الجاري (د.ك)")];
        return SeparatedReportPdf.Render(model.Title,model.Customer+" | "+ReportPeriod.Range(model.From,model.To),
            model.Summary(),model.Scope,headers,[1.3,1.5,1.8,1.4,1.1,1.05,1.05,1.3],model.Rows.Select(r=>new object?[]{r.PostedUtc.AddHours(3).ToString("dd-MM-yyyy HH:mm"),
                r.Number,SaleText.Entry(r.EntryKind)+" "+r.PaymentCode,r.InvoiceNumber,r.Reference,r.Debit,r.Credit,r.Balance}),company,branch,printedBy,5);
    }
}
