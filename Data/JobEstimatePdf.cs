using Garage_spare_parts.Models;

namespace Garage_spare_parts.Data;

// Estimate amounts are saved snapshots, not an invoice or financial posting.
public static class JobEstimatePdf
{
    public static byte[] Render(JobCardRow job,IReadOnlyList<JobEstimateLine> lines,CompanyProfile? company,Branch branch,string printedBy)
    {
        if(lines.Count>1000) throw new ArgumentException("A bounded complete estimate is required.");
        string Amount(string en,string ar,decimal amount)=>UiText.Pick(en,ar)+": "+amount.ToString("N3")+" KD";
        string[] headers=[UiText.Get("Type"),UiText.Pick("Description","الوصف"),UiText.Pick("Quantity","الكمية"),UiText.Pick("Rate (KD)","السعر (د.ك)"),UiText.Pick("Labour (KD)","الأجور (د.ك)"),UiText.Pick("Discount (KD)","الخصم (د.ك)"),
            UiText.Pick("Net (KD)","الصافي (د.ك)"),UiText.Pick("VAT (KD)","الضريبة (د.ك)"),UiText.Pick("Total (KD)","الإجمالي (د.ك)")];
        var period=job.Number+" | "+job.CreatedUtc.AddHours(3).ToString("dd-MM-yyyy HH:mm")+" | "+JobStatusText.Name(job.Status)
            +" | "+UiText.Get("Customer")+": "+job.Customer+" | "+UiText.Get("Vehicle")+": "+job.Vehicle;
        var totals=string.Join("  |  ",Amount("Net","الصافي",lines.Sum(x=>x.NetAmount)),Amount("VAT","الضريبة",lines.Sum(x=>x.TaxAmount)),Amount("Estimated total","إجمالي التقدير",lines.Sum(x=>x.NetAmount+x.TaxAmount)));
        return SeparatedReportPdf.Render(UiText.Pick("Job estimate — not an invoice","تقدير العمل — ليس فاتورة"),period,totals,
            UiText.Pick("Estimate only. No stock, payment or receivable posted by this document.","تقدير فقط. لا يرحل هذا المستند مخزوناً أو دفعة أو مديونية."),
            headers,[.9,2.3,.8,1.05,1.05,1.05,1.05,1.05,1.25],lines.Select(x=>new object?[]{x.ProductId.HasValue?UiText.Pick("Part","قطعة"):UiText.Pick("Service","خدمة"),x.Description,
                x.Quantity,x.ServiceRate,x.LabourRate,x.Discount,x.NetAmount,x.TaxAmount,x.NetAmount+x.TaxAmount}),company,branch,printedBy,2);
    }
}
