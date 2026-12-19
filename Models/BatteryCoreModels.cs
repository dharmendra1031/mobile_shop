using System.ComponentModel.DataAnnotations;
namespace Garage_spare_parts.Models;
public sealed class BatteryCoreInput
{
    [Range(1,4)] public int Action {get;set;}
    public int? Id {get;set;}
    public byte[]? Version {get;set;}
    [StringLength(32)] public string? JobNumber {get;set;}
    public int? ClaimId {get;set;}
    [StringLength(150)] public string? Identity {get;set;}
    [Range(1,100)] public int? Quantity {get;set;}
    [StringLength(250)] public string? Location {get;set;}
    [Required,StringLength(500)] public string Note {get;set;}="";
    public Guid Token {get;set;}
    public bool Confirmed {get;set;}
}
public sealed class BatteryCoreRow
{
    public int Id {get;set;}
    public int? JobCardId {get;set;}
    public string? JobNumber {get;set;}
    public int? ClaimId {get;set;}
    public string Identity {get;set;}="";
    public int Quantity {get;set;}
    public string Location {get;set;}="";
    public int Status {get;set;}
    public DateTime ReceivedUtc {get;set;}
    public string? DispositionNote {get;set;}
    public DateTime? DisposedUtc {get;set;}
    public byte[] RowVersion {get;set;}=[];
    public static string Label(int status)=>status switch {1=>UiText.Pick("Held","محفوظ"),2=>UiText.Pick("Recycled / disposed","تم التدوير / التخلص"),3=>UiText.Pick("Returned to supplier","أعيد للمورد"),4=>UiText.Pick("Released to customer","سلم للعميل"),_=>"—"};
}
public sealed record BatteryCorePage(string Search,int State,int Page,bool HasNext,IReadOnlyList<BatteryCoreRow> Rows,long HeldQuantity,int? ClaimId,string? JobNumber);

public sealed class RetailCoreSource
{
 public int LineId {get;set;}
 public string Product {get;set;}="";
 public decimal Sold {get;set;}
 public decimal Returned {get;set;}
 public decimal Received {get;set;}
 public decimal Remaining=>Math.Max(0,Sold-Returned-Received);
}
public sealed class RetailCoreRow
{
 public int Id {get;set;}
 public int InvoiceId {get;set;}
 public string Invoice {get;set;}="";
 public string Product {get;set;}="";
 public string Identity {get;set;}="";
 public int Quantity {get;set;}
 public string Location {get;set;}="";
 public int Status {get;set;}
 public DateTime ReceivedUtc {get;set;}
 public DateTime? DisposedUtc {get;set;}
 public string? DispositionNote {get;set;}
 public byte[] RowVersion {get;set;}=[];
}
public sealed record RetailCorePage(int? InvoiceId,string Search,int State,int Page,bool HasNext,IReadOnlyList<RetailCoreSource> Sources,IReadOnlyList<RetailCoreRow> Rows);
public sealed class RetailCoreInput
{
 [Range(1,4)] public int Action {get;set;}
 public int? Id {get;set;}
 public int? InvoiceId {get;set;}
 public int? LineId {get;set;}
 public byte[]? Version {get;set;}
 [StringLength(150)] public string? Identity {get;set;}
 [Range(1,100)] public int? Quantity {get;set;}
 [StringLength(250)] public string? Location {get;set;}
 [Required,StringLength(500)] public string Note {get;set;}="";
 public Guid Token {get;set;}
 public bool Confirmed {get;set;}
}
public sealed record RetailCoreProduct(int Id,string Name,bool Eligible,byte[]? Version);

public sealed record RetailBatteryReceiptForm(int InvoiceId,IReadOnlyList<RetailCoreSource> Sources,bool ReturnToPos);
