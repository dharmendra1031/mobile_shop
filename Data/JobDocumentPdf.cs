using Garage_spare_parts.Models;

namespace Garage_spare_parts.Data;

// Saved job/inspection snapshots only; never a financial document.
public static class JobDocumentPdf
{
    public static byte[] Render(JobCardRow job,IReadOnlyList<JobInspectionItem> items,IReadOnlyList<JobEstimateLine> lines,
        bool inspection,CompanyProfile? company,Branch branch,string printedBy)
    {
        if(lines.Count>1000 || (inspection && !JobInspectionItem.Valid(items))) throw new ArgumentException("A complete bounded document is required.");
        var rows=new List<object[]>();
        void Add(string label,string value,string note="") => rows.Add(new object[]{label,value,note,0m,DBNull.Value,DBNull.Value});
        Add(UiText.Pick("Job number","رقم بطاقة العمل"),job.Number);
        Add(UiText.Get("Date"),job.CreatedUtc.AddHours(3).ToString("dd-MM-yyyy HH:mm"));
        Add(UiText.Get("Customer"),job.Customer);
        if(job.HasVehicle)
        {
            Add(UiText.Get("Vehicle"),job.Vehicle);
            Add(UiText.Pick("KM reading","قراءة العداد"),job.Km?.ToString()??"");
            Add(UiText.Pick("Fuel level","مستوى الوقود"),(job.FuelLevel*25)+"%");
        }
        Add(UiText.Get("Status"),JobStatusText.Name(job.Status));
        Add(UiText.Pick("Assigned technician","الفني المكلف"),job.Technician??"—");
        Add(UiText.Pick("Customer complaint","شكوى العميل"),"",job.Complaint);
        Add(UiText.Pick("Inspection findings","نتائج الفحص"),"",job.Inspection??"—");
        if(inspection)
        {
            foreach(var item in items.OrderBy(x=>x.Item))
                Add(JobInspectionItem.Label(item.Item),JobInspectionItem.ResultLabel(item.Result),item.Note??"");
        }
        else
        {
            foreach(var line in lines)
                Add(line.ProductId.HasValue?UiText.Pick("Required part","قطعة مطلوبة"):UiText.Pick("Required service","خدمة مطلوبة"),
                    UiText.Pick("Qty","الكمية")+": "+line.Quantity.ToString("N3"),line.Description);
            Add(UiText.Pick("Job notes","ملاحظات العمل"),"",job.Notes??"—");
        }
        return SupplierStatementPdf.RenderTable(
            inspection?UiText.Pick("Vehicle inspection — current saved results","فحص المركبة — النتائج المحفوظة الحالية"):UiText.Pick("Job card — not an invoice","بطاقة العمل — ليست فاتورة"),
            job.Number+" | "+job.CreatedUtc.AddHours(3).ToString("dd-MM-yyyy HH:mm"),
            UiText.Pick("Status","الحالة")+": "+JobStatusText.Name(job.Status),
            UiText.Pick("Saved job data only. No financial or stock posting.","بيانات العمل المحفوظة فقط. لا ترحيل مالي أو مخزني."),
            [UiText.Pick("Field / item","الحقل / البند"),UiText.Pick("Value / result","القيمة / النتيجة"),UiText.Pick("Description / notes","الوصف / الملاحظات"),"—","—","—"],
            rows,company,branch,printedBy,textOnly:true);
    }

    public static byte[] RenderChecks(JobCardRow job,IReadOnlyList<JobServiceCheckRow> checks,CompanyProfile? company,Branch branch,string printedBy)
    {
        if(checks.Count is <1 or >1000 || checks.Any(r=>!JobServiceCheckRow.Supported(r.Module)))throw new ArgumentException("A complete bounded service check selection is required.");
        return SupplierStatementPdf.RenderTable(UiText.Pick("Specialized service checks","فحوص الخدمة المتخصصة"),
            job.Number+" | "+job.Customer+(job.HasVehicle?" | "+job.Vehicle:""),
            JobStatusText.Name(job.Status)+" | "+UiText.Pick("Checks","الفحوص")+": "+checks.Count,
            UiText.Pick("Saved measurements and findings","القياسات والنتائج المحفوظة"),
            [UiText.Pick("Service / component","الخدمة والمكون"),UiText.Pick("Stage / recorder","المرحلة والمسجل"),UiText.Pick("Findings / readings","النتائج والقراءات"),"—","—","—"],
            checks.Select(r=>new object[]{
                WorkshopReportPage.ModuleLabel((GarageServiceModule)r.Module)+" | "+r.Service+" | "+(ServiceCheckCatalog.Components(r.Module).FirstOrDefault(c=>c.Code==r.Component)?.Label??r.Component),
                (r.Stage==1?UiText.Pick("Initial","أولي"):r.Passed?UiText.Pick("Passed","ناجح"):UiText.Pick("Failed","فشل"))+" | "+MobileDispatchRow.LocalTime(r.RecordedUtc)+" | "+r.Recorder,
                string.Join(" | ",new[]{r.Findings,r.Measurements,ServiceCheckCatalog.Display(r.Module,r.ReadingsJson)}.Where(x=>!string.IsNullOrWhiteSpace(x))),0m,DBNull.Value,DBNull.Value}),company,branch,printedBy,textOnly:true);
    }
}
