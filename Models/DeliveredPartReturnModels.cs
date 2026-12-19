using System.ComponentModel.DataAnnotations;
namespace Garage_spare_parts.Models;
public sealed class DeliveredPartReturnOption
{
 public int LineId {get;set;}
 public int IssueVoucherId {get;set;}
 public string IssueNumber {get;set;}="";
 public string ProductCode {get;set;}="";
 public string ProductName {get;set;}="";
 public decimal Remaining {get;set;}
}
public sealed class DeliveredPartReturnHistory
{
 public string VoucherNumber {get;set;}="";
 public string IssueNumber {get;set;}="";
 public string ProductName {get;set;}="";
 public decimal Quantity {get;set;}
 public DateTime PostedUtc {get;set;}
 public string Note {get;set;}="";
}
public sealed record DeliveredPartReturnPage(int ReturnId,string ReturnNumber,IReadOnlyList<DeliveredPartReturnOption> Options,IReadOnlyList<DeliveredPartReturnHistory> History);
public sealed class DeliveredPartReturnInput
{
 [Range(1,int.MaxValue)] public int ReturnId {get;set;}
 [Range(1,int.MaxValue)] public int LineId {get;set;}
 [Range(1,int.MaxValue)] public int IssueVoucherId {get;set;}
 public decimal Quantity {get;set;}
 public Guid Token {get;set;}
 [Required,StringLength(250)] public string Note {get;set;}="";
 public bool Confirmed {get;set;}
}
