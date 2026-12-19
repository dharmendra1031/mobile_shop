using System.ComponentModel.DataAnnotations;
namespace Garage_spare_parts.Models;
public class WarrantyRow
{
    public int LineId {get;set;}
    public int JobId {get;set;}
    public int InvoiceId {get;set;}
    public string JobNumber {get;set;}="";
    public string InvoiceNumber {get;set;}="";
    public string Customer {get;set;}="";
    public string Vehicle {get;set;}="";
    public string Service {get;set;}="";
    public int WarrantyDays {get;set;}
    public DateTime CapturedUtc {get;set;}
    public DateTime? DeliveredUtc {get;set;}
    public DateTime? ExpiresUtc {get;set;}
    public bool Returned {get;set;}
    public int? ClaimStatus {get;set;}
    public bool CanClaim=>!Returned && ClaimStatus is null && DeliveredUtc.HasValue && ExpiresUtc>DateTime.UtcNow;
    public string Coverage=>Returned?UiText.Pick("Returned","مرتجع"):!DeliveredUtc.HasValue?UiText.Pick("Awaiting delivery","بانتظار التسليم"):
        ExpiresUtc<=DateTime.UtcNow?UiText.Pick("Expired","منتهي"):UiText.Pick("Active","ساري");
}
public class WarrantyClaimRow
{
    public int Id {get;set;}
    public int Status {get;set;}
    public string Complaint {get;set;}="";
    public DateTime ReportedUtc {get;set;}
    public string ReportedBy {get;set;}="";
    public int? RepeatJobId {get;set;}
    public string? RepeatJob {get;set;}
    public bool FreeService {get;set;}
    public DateTime? FreeDeliveredUtc {get;set;}
    public string? DecisionNote {get;set;}
    public DateTime? DecidedUtc {get;set;}
    public string? DecidedBy {get;set;}
    public string? ClosureNote {get;set;}
    public DateTime? ClosedUtc {get;set;}
    public string? ClosedBy {get;set;}
    public byte[] RowVersion {get;set;}=[];
    public static string Label(int status)=>status switch {
        1=>UiText.Pick("Pending","قيد الانتظار"),2=>UiText.Pick("Approved","معتمد"),
        3=>UiText.Pick("Rejected","مرفوض"),4=>UiText.Pick("Closed","مغلق"),5=>UiText.Pick("Cancelled","ملغى"),_=>"—"};
}
public record WarrantyList(string Search,string State,int? JobId,int Page,bool HasNext,IReadOnlyList<WarrantyRow> Rows);
public record WarrantyDetails(WarrantyRow Warranty,IReadOnlyList<WarrantyClaimRow> Claims);
public class WarrantyClaimInput
{
    [Range(1,int.MaxValue)] public int LineId {get;set;}
    [Range(1,5)] public int Action {get;set;}
    [Required,StringLength(1000)] public string Note {get;set;}="";
    public int? ClaimId {get;set;}
    public byte[]? Version {get;set;}
    public int? RepeatJobId {get;set;}
    public bool FreeService {get;set;}
}

public sealed class FreeWarrantyJobRow
{
    public int JobCardId {get;set;}
    public int ClaimId {get;set;}
    public int LineId {get;set;}
    public string JobNumber {get;set;}="";
    public string OriginalInvoice {get;set;}="";
    public string Customer {get;set;}="";
    public string Vehicle {get;set;}="";
    public string Service {get;set;}="";
    public DateTime? DeliveredUtc {get;set;}
    public string? ReceivedBy {get;set;}
    public string? DeliveryNote {get;set;}
}
public sealed class FreeWarrantyDeliveryInput
{
    [Range(1,int.MaxValue)] public int Id {get;set;}
    public byte[]? Version {get;set;}
    public Guid Token {get;set;}
    [Required,StringLength(150)] public string ReceivedBy {get;set;}="";
    [Required,StringLength(250)] public string Note {get;set;}="";
    public bool Confirmed {get;set;}
}
