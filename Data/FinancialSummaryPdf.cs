using Garage_spare_parts.Models;
namespace Garage_spare_parts.Data;

public static class FinancialSummaryPdf
{
    public static byte[] Render(string kind,DateOnly from,DateOnly to,string company,decimal net,IReadOnlyList<ReportSummaryRow> rows,
        CompanyProfile? profile=null,Branch? branch=null,string printedBy="")
    {
        string[] headers=[ReportText.Code(kind),ReportText.Party(kind),ReportText.Count(kind),ReportText.Gross(kind),
            ReportText.IsVat(kind)?ReportText.Reversals(kind):UiText.Pick("Reversals (KD)","العكس (د.ك)"),ReportText.Net(kind)];
        return SeparatedReportPdf.Render(ReportText.Title(kind),ReportPeriod.Range(from,to),
            ReportText.NetTotal(kind)+" "+net.ToString("N3"),"",headers,
            [.9,1.95,.85,1.1,1.15,1.15],
            rows.Select(r=>new object?[]{r.Code,r.Name,r.DocumentCount,r.GrossAmount,r.ReversalAmount,r.NetAmount}),
            profile,branch,printedBy,2,portrait:true,companyLabel:company,
            branchLabel:ReportText.Consolidated(kind)?UiText.Pick("Authorized branches","الفروع المصرح بها"):null);
    }
}
