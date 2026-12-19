using System.ComponentModel.DataAnnotations;
namespace Garage_spare_parts.Models;
public class JobCardInput
{
    public Guid Token { get; set; }
    public int? BookingId {get;set;}
    public byte[]? BookingVersion {get;set;}
    public int? OriginalJobId {get;set;}
    public int? ReturnId {get;set;}
    public int? ReturnLineId {get;set;}
    [StringLength(250)] public string? SupplementReason {get;set;}
    [Range(1,int.MaxValue)] public int CustomerId { get; set; }
    [Range(1,int.MaxValue)] public int? VehicleId { get; set; }
    [Range(0,int.MaxValue)] public int? Km { get; set; }
    [Range(0,4)] public int? FuelLevel { get; set; }
    [StringLength(1000)] public string? Complaint { get; set; }
    public List<int> SelectedServiceIds {get;set;}=[];
    public DateTime? ExpectedCompletion {get;set;}
}
public class JobCardRow
{
    public int Id { get; set; }
    public string Number { get; set; } = "";
    public string Customer { get; set; } = "";
    public string Vehicle { get; set; } = "";
    public bool HasVehicle=>Km.HasValue;
    public int? Km { get; set; }
    public int? FuelLevel { get; set; }
    public string Complaint { get; set; } = "";
    public string? Inspection { get; set; }
    public int Status { get; set; }
    public string? Technician { get; set; }
    public string? Notes { get; set; }
    public DateTime CreatedUtc { get; set; }
    public DateTime? ExpectedCompletionUtc {get;set;}
    public byte[] RowVersion { get; set; } = [];
    public int? PartsIssueVoucherId { get; set; }
    public int? InvoiceId {get;set;}
}
public record JobCardList(int Page,bool HasNext,IReadOnlyList<JobCardRow> Rows,string Search="",int? Status=null,DateOnly? From=null,DateOnly? To=null,string Group="all");
public class JobPartAvailability
{
    public int ProductId {get;set;}
    public string Code {get;set;}="";
    public string Name {get;set;}="";
    public decimal Required {get;set;}
    public decimal Available {get;set;}
    public bool Active {get;set;}
    public decimal Issued {get;set;}
    public decimal Returned {get;set;}
    public decimal NetIssued=>Issued-Returned;
    public decimal Outstanding=>Required-NetIssued;
    public bool Sufficient=>Active && Available>=Outstanding;
}

public class JobEstimateLine
{
    public int Id {get;set;}
    public int? ServiceId {get;set;}
    public int? ProductId {get;set;}
    public string Description {get;set;}="";
    public decimal Quantity {get;set;}
    public decimal ServiceRate {get;set;}
    public decimal LabourRate {get;set;}
    public decimal Discount {get;set;}
    public decimal NetAmount {get;set;}
    public decimal TaxAmount {get;set;}
}
public class JobWorkflowInput
{
    [Range(1,int.MaxValue)] public int Id {get;set;}
    [Range(1,14)] public int Action {get;set;}
    public byte[]? Version {get;set;}
    public int? ServiceId {get;set;}
    public int? ProductId {get;set;}
    public int? TaxId {get;set;}
    public int? LineId {get;set;}
    public int? TechnicianId {get;set;}
    public decimal Quantity {get;set;}=1;
    public decimal Discount {get;set;}
    [StringLength(1000)] public string? Note {get;set;}
}
public static class JobStatusText
{
    public static string Name(int status)=>status switch
    {
        1=>UiText.Pick("Received","تم الاستلام"),2=>UiText.Pick("Inspection","الفحص"),
        3=>UiText.Pick("Estimate prepared","تم إعداد التقدير"),4=>UiText.Pick("Approval pending","بانتظار الموافقة"),
        5=>UiText.Pick("Approved","تمت الموافقة"),6=>UiText.Pick("Under service","قيد الصيانة"),
        7=>UiText.Pick("Waiting for parts","بانتظار القطع"),8=>UiText.Pick("Completed","مكتمل"),
        9=>UiText.Pick("Quality check","فحص الجودة"),10=>UiText.Pick("Ready for delivery","جاهز للتسليم"),
        11=>UiText.Pick("Delivered","تم التسليم"),12=>UiText.Pick("Cancelled","ملغى"),_=>"-"
    };
}

public class JobInspectionItem
{
    public int Item { get; set; }
    public int Result { get; set; }
    [StringLength(250)] public string? Note { get; set; }
    public static bool Valid(IReadOnlyList<JobInspectionItem> items) =>
        items.Count==13 && items.Select(x=>x.Item).Distinct().Count()==13 &&
        items.All(x=>x.Item is >=1 and <=13 && x.Result is >=1 and <=3 && (x.Note?.Length??0)<=250);
    public static string Label(int item) => item switch
    {
        1=>UiText.Pick("Engine","المحرك"),2=>UiText.Pick("Gearbox / transmission","ناقل الحركة"),
        3=>UiText.Pick("Brake","الفرامل"),4=>UiText.Pick("Suspension","التعليق"),
        5=>UiText.Pick("Steering","التوجيه"),6=>UiText.Pick("Tyres","الإطارات"),
        7=>UiText.Pick("Battery","البطارية"),8=>UiText.Pick("AC","التكييف"),
        9=>UiText.Pick("Lights","الأضواء"),10=>UiText.Pick("Body","هيكل السيارة"),
        11=>UiText.Pick("Oil level","مستوى الزيت"),12=>UiText.Pick("Coolant","سائل التبريد"),
        13=>UiText.Pick("Existing damage","الأضرار الموجودة"),_=>"-"
    };
    public static string ResultLabel(int result)=>result switch
    {
        1=>UiText.Pick("Good","جيد"),2=>UiText.Pick("Needs attention","يحتاج إلى عناية"),
        3=>UiText.Pick("Not checked","لم يتم الفحص"),_=>"-"
    };
}
public class JobPhotoRow
{
    public int Id {get;set;}
    public int Stage {get;set;}
    public DateTime CreatedUtc {get;set;}
    public static string StageLabel(int stage)=>stage==1?UiText.Pick("Before","قبل"):UiText.Pick("After","بعد");
}

public class JobQualityInput
{
    [Range(1,int.MaxValue)] public int Id {get;set;}
    public byte[]? Version {get;set;}
    [Required] public bool? WorkVerified {get;set;}
    [Required] public bool? SafetyVerified {get;set;}
    [Required] public bool? ConditionVerified {get;set;}
    [Required] public bool? FinalInspection {get;set;}
    [Required,StringLength(1000)] public string Note {get;set;}="";
}
public class JobQualityRow
{
    public int Id {get;set;}
    public bool WorkVerified {get;set;}
    public bool SafetyVerified {get;set;}
    public bool ConditionVerified {get;set;}
    public bool FinalInspection {get;set;}
    public string Note {get;set;}="";
    public DateTime CheckedUtc {get;set;}
    public string Inspector {get;set;}="";
    public bool Passed=>WorkVerified && SafetyVerified && ConditionVerified && FinalInspection;
    public static (string Name,string Label)[] Fields() =>
    [
        (nameof(WorkVerified),UiText.Pick("Approved work verified","تم التحقق من العمل المعتمد")),
        (nameof(SafetyVerified),UiText.Pick("Applicable safety checks passed","اجتاز فحوص السلامة اللازمة")),
        (nameof(ConditionVerified),UiText.Pick("Vehicle condition checked","تم فحص حالة المركبة")),
        (nameof(FinalInspection),UiText.Pick("Final inspection passed","اجتاز الفحص النهائي"))
    ];
    public (string Label,bool Passed)[] Results()
    {
        var fields=Fields();
        return [(fields[0].Label,WorkVerified),(fields[1].Label,SafetyVerified),(fields[2].Label,ConditionVerified),(fields[3].Label,FinalInspection)];
    }
    public static string Result(bool passed)=>passed?UiText.Pick("Passed","ناجح"):UiText.Pick("Failed","راسب");
}
public class JobHistoryRow
{
    public long Id {get;set;}
    public string Action {get;set;}="";
    public string? Details {get;set;}
    public DateTime ChangedUtc {get;set;}
    public string Actor {get;set;}="";
    public string Label=>Action switch
    {
        "Job workflow 1"=>UiText.Pick("Estimate line added","تمت إضافة بند التقدير"),
        "Job workflow 2"=>UiText.Pick("Estimate line removed","تم حذف بند التقدير"),
        "Job workflow 3"=>UiText.Pick("Work plan submitted","تم تقديم خطة العمل"),
        "Job workflow 4"=>UiText.Pick("Customer approved","وافق العميل"),
        "Job workflow 5"=>UiText.Pick("Customer rejected","رفض العميل"),
        "Job workflow 6"=>UiText.Pick("Technician assigned","تم تعيين الفني"),
        "Job workflow 7"=>UiText.Pick("Service started","بدأت الصيانة"),
        "Job workflow 8"=>UiText.Pick("Waiting for parts","بانتظار القطع"),
        "Job workflow 9"=>UiText.Pick("Service resumed","استؤنفت الصيانة"),
        "Job workflow 10"=>UiText.Pick("Service completed","اكتملت الصيانة"),
        "Job workflow 11"=>UiText.Pick("Legacy quality note","ملاحظة الجودة السابقة"),
        "Job workflow 12"=>UiText.Pick("Job cancelled","ألغيت بطاقة العمل"),
        "Job workflow 13"=>UiText.Pick("Ready for delivery","جاهز للتسليم"),
        "Job workflow 14" or "Job parts issued"=>UiText.Pick("Parts issued","تم صرف القطع"),
        "Quality passed"=>UiText.Pick("Quality passed","اجتاز فحص الجودة"),
        "Quality failed - rework"=>UiText.Pick("Quality failed — rework","فشل الفحص — إعادة العمل"),
        "Quality print prepared"=>UiText.Pick("Quality document prepared","تم إعداد تقرير الجودة"),
        "Job card print prepared"=>UiText.Pick("Job card document prepared","تم إعداد بطاقة العمل"),
        "Inspection print prepared"=>UiText.Pick("Inspection document prepared","تم إعداد تقرير الفحص"),
        "Job photo added"=>UiText.Pick("Photo added","تمت إضافة صورة"),
        "Mobile request saved"=>UiText.Pick("Mobile request saved","تم حفظ طلب الورشة المتنقلة"),
        "Mobile team dispatched"=>UiText.Pick("Mobile team dispatched","تم إرسال الفريق"),
        "Mobile team arrived"=>UiText.Pick("Mobile team arrived","وصل الفريق"),
        "Diagnostic record added"=>UiText.Pick("Diagnostic record added","تمت إضافة سجل التشخيص"),
        "Service record print prepared"=>UiText.Pick("Service record print prepared","تم إعداد تقرير الخدمة"),
        _=>Action
    };
}

public class WorkshopReportRow
{
    public int Id {get;set;}
    public string Number {get;set;}="";
    public int CustomerId {get;set;}
    public int? VehicleId {get;set;}
    public int? TechnicianId {get;set;}
    public string Customer {get;set;}="";
    public string Vehicle {get;set;}="";
    public int? Km {get;set;}
    public int Status {get;set;}
    public DateTime CreatedUtc {get;set;}
    public string? Technician {get;set;}
}
public record WorkshopReportPage(string Group,string Search,int? CustomerId,int? VehicleId,int? TechnicianId,int? ServiceId,int? Module,
    DateOnly From,DateOnly To,int Page,bool HasNext,bool History,IReadOnlyList<WorkshopReportRow> Rows,
    GarageServiceModule[] Modules,bool TechnicianEnabled)
{
    public static string[] Groups=>["all","open","pending","service","waiting","completed","ready","delivered","cancelled"];
    public static (int Min,int Max) StatusRange(string group)=>group switch
    {
        "open"=>(1,10),"pending"=>(1,7),"service"=>(6,6),"waiting"=>(7,7),"completed"=>(8,11),
        "ready"=>(10,10),"delivered"=>(11,11),"cancelled"=>(12,12),_=>(1,12)
    };
    public static string GroupLabel(string group)=>group switch
    {
        "open"=>UiText.Pick("Open jobs","الأعمال المفتوحة"),
        "pending"=>UiText.Pick("Pending jobs","الأعمال المعلقة"),
        "service"=>JobStatusText.Name(6),"waiting"=>JobStatusText.Name(7),
        "completed"=>UiText.Pick("Completed jobs (including delivered)","الأعمال المكتملة (بما فيها المسلمة)"),
        "ready"=>JobStatusText.Name(10),"delivered"=>JobStatusText.Name(11),"cancelled"=>JobStatusText.Name(12),
        _=>UiText.Get("All")
    };
    public static string ModuleLabel(GarageServiceModule module)=>module switch
    {
        GarageServiceModule.GeneralService=>UiText.Pick("General car service","الصيانة العامة"),
        GarageServiceModule.Mechanical=>UiText.Pick("Mechanical","الميكانيكا"),
        GarageServiceModule.Electrical=>UiText.Pick("Electrical","الكهرباء"),
        GarageServiceModule.ComputerDiagnosis=>UiText.Pick("Computer diagnosis","تشخيص الكمبيوتر"),
        GarageServiceModule.AirConditioning=>UiText.Pick("AC / Air conditioning","التكييف"),
        GarageServiceModule.TyreWheel=>UiText.Pick("Tyre / Wheel","الإطارات والعجلات"),
        GarageServiceModule.Battery=>UiText.Pick("Battery","البطارية"),
        GarageServiceModule.BodyPaint=>UiText.Pick("Body & paint","الهيكل والطلاء"),
        GarageServiceModule.WashDetailing=>UiText.Pick("Car wash & detailing","الغسيل والتنظيف"),
        GarageServiceModule.MobileGarage=>UiText.Pick("Emergency / Mobile garage","الطوارئ والورشة المتنقلة"),
        _=>"-"
    };
}

public class MobileDispatchInput
{
    [Range(1,int.MaxValue)] public int Id {get;set;}
    public byte[]? Version {get;set;}
    [Range(1,3)] public int Action {get;set;}
    [StringLength(100)] public string? RequestType {get;set;}
    [StringLength(250)] public string? CustomerLocation {get;set;}
    [StringLength(250)] public string? VehicleLocation {get;set;}
    [StringLength(30)] public string? EmergencyContact {get;set;}
    [StringLength(100)] public string? MobileTeam {get;set;}
}
public class MobileDispatchRow
{
    public int JobCardId {get;set;}
    public string RequestType {get;set;}="";
    public string CustomerLocation {get;set;}="";
    public string VehicleLocation {get;set;}="";
    public string EmergencyContact {get;set;}="";
    public string? MobileTeam {get;set;}
    public DateTime CreatedUtc {get;set;}
    public DateTime? DispatchedUtc {get;set;}
    public DateTime? ArrivedUtc {get;set;}
    public DateTime? StartedUtc {get;set;}
    public DateTime? CompletedUtc {get;set;}
    public static string LocalTime(DateTime? time)=>time?.AddHours(3).ToString("dd-MM-yyyy HH:mm")??"—";
    public (string Label,DateTime? Time)[] Times()=>
    [
        (UiText.Pick("Request recorded","تم تسجيل الطلب"),CreatedUtc),
        (UiText.Pick("Dispatched","تم الإرسال"),DispatchedUtc),
        (UiText.Pick("Arrived","تم الوصول"),ArrivedUtc),
        (UiText.Pick("Service started","بدأت الصيانة"),StartedUtc),
        (UiText.Pick("Last service completion","آخر إكمال للصيانة"),CompletedUtc)
    ];
}
public class JobDiagnosticInput
{
    [Range(1,int.MaxValue)] public int Id {get;set;}
    public byte[]? Version {get;set;}
    [Range(1,2)] public int Stage {get;set;}
    [Range(1,6)] public int SystemType {get;set;}
    [StringLength(250)] public string? TroubleCodes {get;set;}
    [Required,StringLength(1000)] public string Findings {get;set;}="";
    [StringLength(1000)] public string? LiveData {get;set;}
    public bool Cleared {get;set;}
    [StringLength(500)] public string? ProgrammingNotes {get;set;}
}
public class JobDiagnosticRow
{
    public int Id {get;set;}
    public int Stage {get;set;}
    public int SystemType {get;set;}
    public string? TroubleCodes {get;set;}
    public string Findings {get;set;}="";
    public string? LiveData {get;set;}
    public bool Cleared {get;set;}
    public string? ProgrammingNotes {get;set;}
    public DateTime RecordedUtc {get;set;}
    public string Recorder {get;set;}="";
    public static string StageLabel(int stage)=>stage==1?UiText.Pick("Before repair","قبل الإصلاح"):UiText.Pick("After repair","بعد الإصلاح");
    public static string SystemLabel(int system)=>system switch
    {
        1=>UiText.Pick("ECU / engine","وحدة التحكم / المحرك"),2=>"ABS",3=>UiText.Pick("Airbag","الوسادة الهوائية"),
        4=>UiText.Pick("Transmission","ناقل الحركة"),5=>UiText.Pick("Sensors","الحساسات"),_=>UiText.Pick("Other","أخرى")
    };
}

public class DispatchReportRow : MobileDispatchRow
{
    public string Number {get;set;}="";
    public string Customer {get;set;}="";
    public string Vehicle {get;set;}="";
    public int Status {get;set;}
    public int Stage {get;set;}
    public int? TechnicianId {get;set;}
    public string? Technician {get;set;}
    public string[] Cells() =>
    [Number,Customer,Vehicle,RequestType,CustomerLocation,VehicleLocation,EmergencyContact,MobileTeam??"",Technician??"",
        DispatchReportPage.StageLabel(Stage),JobStatusText.Name(Status),LocalTime(CreatedUtc),LocalTime(DispatchedUtc),LocalTime(ArrivedUtc),LocalTime(StartedUtc),LocalTime(CompletedUtc)];
}
public record DispatchReportPage(string Stage,string Search,DateOnly From,DateOnly To,int? TechnicianId,int Page,bool HasNext,IReadOnlyList<DispatchReportRow> Rows)
{
    public static string[] Stages => ["all","1","2","3","4","5","6","7"];
    public static string FilterLabel(string stage)=>stage=="all"?UiText.Get("All"):StageLabel(int.Parse(stage,System.Globalization.CultureInfo.InvariantCulture));
    public static string StageLabel(int stage)=>stage switch
    {
        1=>UiText.Pick("Awaiting dispatch","بانتظار الإرسال"),2=>UiText.Pick("Dispatched","تم الإرسال"),
        3=>UiText.Pick("Arrived","تم الوصول"),4=>UiText.Pick("Service / rework","الصيانة / إعادة العمل"),
        5=>UiText.Pick("Service completed","اكتملت الصيانة"),6=>JobStatusText.Name(12),7=>JobStatusText.Name(11),_=>"—"
    };
    public static string[] Headers =>
    [UiText.Pick("Job number","رقم البطاقة"),UiText.Get("Customer"),UiText.Get("Vehicle"),UiText.Pick("Request type","نوع الطلب"),
        UiText.Pick("Customer location","موقع العميل"),UiText.Pick("Vehicle location","موقع المركبة"),UiText.Pick("Emergency contact","هاتف الطوارئ"),
        UiText.Pick("Mobile team","الفريق المتنقل"),UiText.Pick("Technician","الفني"),UiText.Pick("Dispatch stage","مرحلة الإرسال"),UiText.Get("Status"),
        UiText.Pick("Request recorded","تم تسجيل الطلب"),UiText.Pick("Dispatched","تم الإرسال"),UiText.Pick("Arrived","تم الوصول"),
        UiText.Pick("Service started","بدأت الصيانة"),UiText.Pick("Last service completion","آخر إكمال للصيانة")];
}

public class TechnicianWorkInput
{
    [Range(1,int.MaxValue)] public int Id {get;set;}
    public byte[]? Version {get;set;}
    public bool Start {get;set;}
    [StringLength(250)] public string? Note {get;set;}
}
public class TechnicianWorkRow
{
    public int Id {get;set;}
    public int TechnicianId {get;set;}
    public string Technician {get;set;}="";
    public DateTime StartedUtc {get;set;}
    public DateTime? EndedUtc {get;set;}
    public string? EndReason {get;set;}
    public string StartedBy {get;set;}="";
    public string? EndedBy {get;set;}
    public decimal? Hours=>EndedUtc.HasValue?(decimal)(EndedUtc.Value-StartedUtc).TotalHours:null;
}

public class JobPartInput
{
    [Range(1,int.MaxValue)] public int Id {get;set;}
    [Range(1,3)] public int Action {get;set;}
    [Range(1,int.MaxValue)] public int ProductId {get;set;}
    [Range(typeof(decimal),"0.001","999999"),MasterDecimal] public decimal Quantity {get;set;}
    public int? IssueVoucherId {get;set;}
    public byte[]? Version {get;set;}
    public Guid Token {get;set;}
    public bool Confirmed {get;set;}
    [Required,StringLength(250)] public string Note {get;set;}="";
}
public class JobPartMovementRow
{
    public int VoucherId {get;set;}
    public int IssueVoucherId {get;set;}
    public string Number {get;set;}="";
    public int MovementType {get;set;}
    public int ProductId {get;set;}
    public string Code {get;set;}="";
    public string Name {get;set;}="";
    public decimal Quantity {get;set;}
    public decimal? CostAmount {get;set;}
    public decimal Returnable {get;set;}
    public DateTime PostedUtc {get;set;}
    public static string Label(int type)=>type switch{
        1=>UiText.Pick("Issue","صرف"),2=>UiText.Pick("Unused return / amendment","إرجاع غير مستخدم / تعديل"),
        3=>UiText.Pick("Issue correction","تصحيح الصرف"),_=>"—"};
}

public sealed class RequestedServiceRow
{
 public int ServiceId {get;set;}
 public int Module {get;set;}
 public string ServiceName {get;set;}="";
 public int EstimatedMinutes {get;set;}
}
public sealed class JobBalanceRow
{
 public decimal CustomerAdvanceAvailable {get;set;}
 public decimal InvoiceTotal {get;set;}
 public decimal Returned {get;set;}
 public decimal PaidNet {get;set;}
 public decimal AdvanceAllocated {get;set;}
 public decimal Outstanding=>InvoiceTotal-Returned-PaidNet-AdvanceAllocated;
}
