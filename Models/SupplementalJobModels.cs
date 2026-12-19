namespace Garage_spare_parts.Models;
public sealed class SupplementalSourceRow
{
 public int JobId {get;set;}
 public string JobNumber {get;set;}="";
 public int InvoiceId {get;set;}
 public string InvoiceNumber {get;set;}="";
 public int CustomerId {get;set;}
 public int? VehicleId {get;set;}
 public int? Km {get;set;}
}
public sealed class SupplementalJobLinkRow
{
 public int JobId {get;set;}
 public string JobNumber {get;set;}="";
 public int? InvoiceId {get;set;}
 public string? InvoiceNumber {get;set;}
 public int? ReturnId {get;set;}
 public int Status {get;set;}
 public string Reason {get;set;}="";
}
public sealed class SupplementReplacementOption
{
 public int OriginalJobId {get;set;}
 public int LineId {get;set;}
 public string ProductName {get;set;}="";
 public decimal Quantity {get;set;}
}
