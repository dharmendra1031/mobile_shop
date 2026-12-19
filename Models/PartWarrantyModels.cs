using System.ComponentModel.DataAnnotations;
namespace Garage_spare_parts.Models;
public sealed class ProductWarrantyInput
{
    [Range(1,int.MaxValue)] public int Id {get;set;}
    public string? Name {get;set;}
    public byte[]? Version {get;set;}
    [Range(0,36500)] public int? Days {get;set;}
}
public sealed class PartWarrantyRow
{
    public int LineId {get;set;}
    public int InvoiceId {get;set;}
    public string InvoiceNumber {get;set;}="";
    public string Customer {get;set;}="";
    public string ProductCode {get;set;}="";
    public string ProductName {get;set;}="";
    public decimal Quantity {get;set;}
    public int WarrantyDays {get;set;}
    public DateTime? StartUtc {get;set;}
    public DateTime? ExpiresUtc {get;set;}
    public bool Returned {get;set;}
    public int? ClaimStatus {get;set;}
    public decimal ClaimedQuantity {get;set;}
    public decimal RemainingClaimQuantity=>Math.Max(0,Quantity-ClaimedQuantity);
    public bool CanClaim=>!Returned && StartUtc<=DateTime.UtcNow && ExpiresUtc>DateTime.UtcNow && ClaimStatus is not (1 or 2) && RemainingClaimQuantity>0;
    public string Coverage=>Returned?UiText.Pick("Returned line — review required","بند مرتجع — يتطلب مراجعة"):StartUtc==null?UiText.Pick("Awaiting delivery","بانتظار التسليم"):ExpiresUtc<=DateTime.UtcNow?UiText.Pick("Expired","منتهي"):UiText.Pick("Active","ساري");
}
public sealed record PartWarrantyPage(string Search,string State,int? InvoiceId,int Page,bool HasNext,IReadOnlyList<PartWarrantyRow> Rows);

public sealed class PartWarrantyClaimInput
{
    [Range(1,int.MaxValue)] public int LineId {get;set;}
    [Range(1,6)] public int Action {get;set;}
    public int? Id {get;set;}
    public byte[]? Version {get;set;}
    public Guid Token {get;set;}
    public decimal? Quantity {get;set;}
    [Required,StringLength(1000)] public string Note {get;set;}="";
    [StringLength(150)] public string? DefectiveIdentity {get;set;}
    [StringLength(150)] public string? ReplacementIdentity {get;set;}
    public bool Confirmed {get;set;}
}
public sealed class PartWarrantyClaimRow
{
    public int Id {get;set;}
    public int Status {get;set;}
    public decimal Quantity {get;set;}
    public string Complaint {get;set;}="";
    public DateTime ReportedUtc {get;set;}
    public string? DecisionNote {get;set;}
    public string? DefectiveIdentity {get;set;}
    public string? ReplacementIdentity {get;set;}
    public string? ReplacementNote {get;set;}
    public DateTime? ReplacedUtc {get;set;}
    public int? StockVoucherId {get;set;}
    public string? StockNumber {get;set;}
    public decimal? ReplacementCost {get;set;}
    public int? ReverseVoucherId {get;set;}
    public string? ReverseNumber {get;set;}
    public string? ReversalNote {get;set;}
    public string? CancellationNote {get;set;}
    public byte[] RowVersion {get;set;}=[];
    public static string Label(int status)=>status switch
    {
        1=>UiText.Pick("Pending","قيد الانتظار"),2=>UiText.Pick("Approved","معتمد"),
        3=>UiText.Pick("Rejected","مرفوض"),4=>UiText.Pick("Replaced","تم الاستبدال"),
        5=>UiText.Pick("Reversed","معكوس"),6=>UiText.Pick("Cancelled","ملغى"),_=>"—"
    };
}
public sealed record PartWarrantyDetail(PartWarrantyRow Warranty,IReadOnlyList<PartWarrantyClaimRow> Claims,bool ShowCost);
