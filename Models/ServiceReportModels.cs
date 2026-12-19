using System.Text.Json;
namespace Garage_spare_parts.Models;
public sealed class ServiceReportRow
{
 public int JobId {get;set;}
 public string Number {get;set;}="";
 public DateTime CreatedUtc {get;set;}
 public string Customer {get;set;}="";
 public string Vehicle {get;set;}="";
 public string? Technician {get;set;}
 public int Status {get;set;}
 public string? InvoiceNumber {get;set;}
 public decimal? ServiceRevenue {get;set;}
 public decimal? LabourRevenue {get;set;}
 public decimal? JobPartsRevenue {get;set;}
 public decimal? JobInvoiceTotal {get;set;}
 public decimal? JobPaid {get;set;}
 public decimal? JobOutstanding {get;set;}
 public decimal? CallOut {get;set;}
 public decimal? Travel {get;set;}
 public decimal? OnSite {get;set;}
 public string ServicesJson {get;set;}="[]";
 public string ChecksJson {get;set;}="[]";
 public string DiagnosisJson {get;set;}="[]";
 public string PartsJson {get;set;}="[]";
 public string ExtraJson {get;set;}="[]";
 public string PhotosJson {get;set;}="[]";
 public string CoreJson {get;set;}="[]";
 public string WarrantyJson {get;set;}="[]";
 public string PackageJson {get;set;}="[]";
 public string[] Details(int module)
 {
  var rows=new List<string>();
  string Get(JsonElement e,string key)=>e.TryGetProperty(key,out var v)?v.ToString():"";
  string Join(params string[] values)=>string.Join(" · ",values.Where(x=>!string.IsNullOrWhiteSpace(x)));
  void Read(string json,Func<JsonElement,string> format)
  {
   using var doc=JsonDocument.Parse(string.IsNullOrWhiteSpace(json)?"[]":json);
   foreach(var x in doc.RootElement.EnumerateArray()) rows.Add(format(x));
  }
  Read(ServicesJson,e=>Join(UiText.Get("Service"),Get(e,"Name"),UiText.Get("Quantity")+": "+Get(e,"Quantity"),UiText.Pick("Estimate excluding VAT","التقدير دون الضريبة")+": "+Get(e,"NetAmount"),Get(e,"Requested")));
  Read(ChecksJson,e=>Join(Get(e,"Service"),JobDiagnosticRow.StageLabel(int.Parse(Get(e,"Stage"))),
    ServiceCheckCatalog.Components(module).FirstOrDefault(c=>c.Code==Get(e,"Component"))?.Label??Get(e,"Component"),
    Get(e,"Findings"),Get(e,"Measurements"),ServiceCheckCatalog.Display(module,Get(e,"ReadingsJson")),
    Get(e,"Stage")=="2"?JobQualityRow.Result(Get(e,"Passed").Equals("True",StringComparison.OrdinalIgnoreCase)):"",Get(e,"Recorder")));
  Read(DiagnosisJson,e=>Join(JobDiagnosticRow.StageLabel(int.Parse(Get(e,"Stage"))),JobDiagnosticRow.SystemLabel(int.Parse(Get(e,"SystemType"))),Get(e,"TroubleCodes"),Get(e,"Findings"),Get(e,"LiveData"),Get(e,"ProgrammingNotes"),UiText.Pick("Cleared","تم المسح")+": "+Get(e,"Cleared"),Get(e,"Recorder")));
  Read(PartsJson,e=>Join(UiText.Pick("Job part (shared)","قطعة عمل مشتركة"),Get(e,"Description"),UiText.Pick("Estimated qty","الكمية المقدرة")+": "+Get(e,"Quantity"),UiText.Pick("Net issued qty","الكمية المصروفة الصافية")+": "+Get(e,"Issued")));
  Read(ExtraJson,e=>module==1?Join(UiText.Pick("Next maintenance","الصيانة التالية"),Get(e,"DueDate"),Get(e,"DueKm"),Get(e,"Note")):
    Join(UiText.Pick("Mobile dispatch","الإرسال المتنقل"),Get(e,"RequestType"),Get(e,"CustomerLocation"),Get(e,"VehicleLocation"),Get(e,"MobileTeam"),
    UiText.Pick("Dispatch / arrival / start / completion (UTC)","الإرسال / الوصول / البدء / الإنجاز (UTC)"),Get(e,"DispatchedUtc"),Get(e,"ArrivedUtc"),Get(e,"StartedUtc"),Get(e,"CompletedUtc")));
  Read(PhotosJson,e=>Join(UiText.Pick("Photo reference","مرجع الصورة"),"#"+Get(e,"Id"),JobPhotoRow.StageLabel(int.Parse(Get(e,"Stage")))));
  Read(CoreJson,e=>Join(UiText.Pick("Battery core","البطارية القديمة"),"#"+Get(e,"Id"),Get(e,"Identity"),Get(e,"Quantity"),UiText.Get("Status")+": "+Get(e,"Status")));
  Read(WarrantyJson,e=>Join(UiText.Pick("Warranty reference","مرجع الضمان"),"#"+Get(e,"LineId"),Get(e,"ProductName"),UiText.Pick("Days","الأيام")+": "+Get(e,"WarrantyDays"),Get(e,"ClaimId")));
  Read(PackageJson,e=>Join(UiText.Pick("Recorded package code","رمز الباقة المسجل"),Get(e,"Details")));
  return rows.ToArray();
 }
}
public sealed record ServiceReportPage(int Module,int BranchId,DateOnly From,DateOnly To,string Search,int? CustomerId,int? VehicleId,int? TechnicianId,int? ServiceId,int? Status,int Page,bool HasNext,IReadOnlyList<Branch> Branches,IReadOnlyList<ServiceReportRow> Rows,decimal? TotalService,decimal? TotalLabour)
{
 public string Title=>WorkshopReportPage.ModuleLabel((GarageServiceModule)Module)+" — "+UiText.Pick("service report","تقرير الخدمة");
 public string Scope=>UiText.Pick("Job creation date cohort. Module service and labour revenue use only matching posted invoice lines, net of all returns to date. Parts, invoice and payment values are shared whole-job references, not module totals. Unbilled amounts are not revenue. Each job shows up to 100 latest service checks, diagnosis, core, warranty, photo and package references. Historical package price allocation is not inferred.","حسب تاريخ إنشاء العمل. إيراد الخدمة والأجور من بنود الفاتورة المطابقة فقط بعد جميع المرتجعات حتى الآن. القطع والفاتورة والدفع مراجع للعمل كاملاً وليست مجاميع للوحدة. غير المفوتر ليس إيراداً. تعرض حتى ١٠٠ سجل حديث من الفحوص والتشخيص والبطاريات والضمان والصور والباقات. لا يستنتج تخصيص سعر الباقات التاريخية.");
}
