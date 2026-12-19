namespace Garage_spare_parts.Models;
public sealed class SalesDeliveryInvoice
{
 public int Id {get;set;} public string Number {get;set;}="";public string? CustomerName {get;set;}public DateTime PostedUtc {get;set;}
 public int? JobCardId {get;set;} public string? JobNumber {get;set;} public int? JobStatus {get;set;} public string? Vehicle {get;set;}
 public bool HasItems {get;set;} public bool Delivered {get;set;}
}
public sealed class SalesDeliveryRow
{
 public int Id {get;set;} public string ReceivedBy {get;set;}="";public string Note {get;set;}="";public DateTime PostedUtc {get;set;}public string UserName {get;set;}="";
 public DateTime? ReversedUtc {get;set;} public string? ReverseUser {get;set;}public string? ReverseNote {get;set;}
}
public sealed record SalesDeliveryList(string? Query,string Status,int Page,bool HasNext,IReadOnlyList<SalesDeliveryInvoice> Rows,bool Workshop=false);
public sealed record SalesDeliveryPage(SalesDeliveryInvoice Invoice,IReadOnlyList<SalesDeliveryRow> Rows,bool CanPost,bool CanReverse,int Page,bool HasNext,bool CanPrint=false);
