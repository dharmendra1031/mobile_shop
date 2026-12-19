using System.ComponentModel.DataAnnotations;
namespace Garage_spare_parts.Models;
public sealed class CommissionCandidate
{
    public int InvoiceId {get;set;}
    public string InvoiceNumber {get;set;}="";
    public DateTime PostedUtc {get;set;}
    public string Technician {get;set;}="";
    public int Basis {get;set;}
    public decimal Rate {get;set;}
    public decimal Amount {get;set;}
    public int? ApprovalId {get;set;}
    public int? Status {get;set;}
    public decimal? ApprovedAmount {get;set;}
}
public sealed class CommissionApprovalRow
{
    public int Id {get;set;}
    public decimal Amount {get;set;}
    public int Status {get;set;}
    public DateTime ApprovedUtc {get;set;}
    public string Note {get;set;}="";
    public string? ExpenseNumber {get;set;}
    public string? ReverseNumber {get;set;}
    public string? CancelReason {get;set;}
    public byte[] RowVersion {get;set;}=[];
    public static string Label(int? status)=>status switch {1=>UiText.Pick("Approved / payable","معتمد / مستحق"),2=>UiText.Pick("Paid","مدفوع"),3=>UiText.Pick("Cancelled","ملغى"),4=>UiText.Pick("Reversed","معكوس"),_=>UiText.Pick("Not approved","غير معتمد")};
}
public sealed class CommissionInput
{
    [Range(1,int.MaxValue)] public int InvoiceId {get;set;}
    [Range(1,4)] public int Action {get;set;}
    public int? Id {get;set;}
    public byte[]? Version {get;set;}
    public Guid Token {get;set;}
    public int? CategoryId {get;set;}
    public int? PaymentTypeId {get;set;}
    [Required,StringLength(250)] public string Note {get;set;}="";
    public bool Confirmed {get;set;}
}
public sealed record CommissionPage(DateOnly From,DateOnly To,int Page,bool HasNext,IReadOnlyList<CommissionCandidate> Rows,decimal Payable);
public sealed record CommissionDetail(CommissionCandidate Candidate,IReadOnlyList<CommissionApprovalRow> Approvals);
