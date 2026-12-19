namespace Garage_spare_parts.Models;
public sealed class NotificationChannelRow
{
 public int Channel {get;set;}
 public bool Enabled {get;set;}
 public bool Automatic {get;set;}
 public string? StaffRecipient {get;set;}
 public bool StaffArabic {get;set;}
}
public sealed class NotificationConsentRow
{
 public int Channel {get;set;}
 public string Recipient {get;set;}="";
 public bool Arabic {get;set;}
 public bool Allowed {get;set;}
}
public sealed class NotificationCandidate
{
 public int Channel {get;set;}
 public int Kind {get;set;}
 public int SourceId {get;set;}
 public int? CustomerId {get;set;}
 public DateTime EventUtc {get;set;}
 public string Reference {get;set;}="";
}
public sealed class NotificationHistoryRow
{
 public int Id {get;set;}
 public int Channel {get;set;}
 public int Kind {get;set;}
 public string Reference {get;set;}="";
 public DateTime CreatedUtc {get;set;}
 public int Status {get;set;}
 public int Attempts {get;set;}
 public string? ProviderReference {get;set;}
 public string? ErrorCode {get;set;}
 public DateTime? AcceptedUtc {get;set;}
 public int? DeliveryStatus {get;set;}
 public DateTime? DeliveryCheckedUtc {get;set;}
 public string? DeliveryError {get;set;}
}
public sealed class NotificationDelivery
{
 public int Id {get;set;}
 public int BranchId {get;set;}
 public int Channel {get;set;}
 public int Kind {get;set;}
 public string Recipient {get;set;}="";
 public bool Arabic {get;set;}
 public string Reference {get;set;}="";
 public Guid RequestKey {get;set;}
 public int Attempts {get;set;}
}
public sealed record NotificationsPage(IReadOnlyList<NotificationChannelRow> Channels,IReadOnlyList<NotificationCandidate> Candidates,IReadOnlyList<NotificationHistoryRow> History,bool[] ProviderReady,bool[] StatusReady,int Page,bool HasNext);
public sealed record ConsentPage(int CustomerId,string Name,string? WhatsApp,string? Mobile,string? Email,IReadOnlyList<NotificationConsentRow> Consents);
public static class NotificationText
{
 public static string Channel(int channel)=>channel switch {1=>"WhatsApp",2=>"SMS",3=>UiText.Pick("Email","البريد الإلكتروني"),_=>"—"};
 public static string State(int status)=>status switch {0=>UiText.Pick("Queued","في الانتظار"),1=>UiText.Pick("Processing","قيد الإرسال"),2=>UiText.Pick("Gateway accepted","قبله المزود"),3=>UiText.Pick("Failed / review","فشل / مراجعة"),4=>UiText.Pick("Suppressed","موقوف"),_=>"—"};
 public static string Event(int kind)=>Event(kind,UiText.Arabic);
 public static string Event(int kind,bool ar)=>kind switch
 {
  1=>ar?"تأكيد الحجز":"Booking confirmation",2=>ar?"التقدير بانتظار الموافقة":"Estimate approval requested",
  3=>ar?"تم اعتماد التقدير":"Estimate approved",4=>ar?"العمل جاهز للتسليم":"Job ready",
  5=>ar?"تم التسليم":"Delivery completed",6=>ar?"تم إصدار الفاتورة":"Invoice posted",
  7=>ar?"تم تسجيل إيصال الدفع":"Payment receipt posted",8=>ar?"حان موعد الصيانة":"Maintenance due",
  9=>ar?"تذكير بالمبلغ المستحق":"Outstanding payment reminder",10=>ar?"الضمان سينتهي قريباً":"Warranty expiring",
  11=>ar?"تنبيه انخفاض المخزون":"Low stock alert",12=>ar?"تم تسليم خدمة الضمان المجانية":"Free warranty handover",_=>"—"
 };
}

public sealed class NotificationReceiptPoll
{
 public int Id {get;set;}
 public Guid RequestKey {get;set;}
 public string ProviderReference {get;set;}="";
}
public sealed record NotificationReceiptResult(int? Status,string? Error);
