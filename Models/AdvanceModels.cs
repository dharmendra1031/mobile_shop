namespace Garage_spare_parts.Models;
public sealed class AdvanceChoice { public int Id {get;set;} public string Number {get;set;}=""; public decimal Balance {get;set;} }
public sealed class AdvanceAllocationRow { public int Id {get;set;} public int AdvanceId {get;set;} public string InvoiceNumber {get;set;}=""; public decimal Amount {get;set;} public DateTime PostedUtc {get;set;} public string Note {get;set;}=""; public int? OriginalId {get;set;} public bool Reversed {get;set;} }
public sealed record AdvancePage(bool Supplier,int PartyId,string PartyName,IReadOnlyList<AdvanceChoice> Advances,IReadOnlyList<AdvanceChoice> Invoices,IReadOnlyList<AdvanceAllocationRow> History,bool CanPost,bool CanReverse,int Page,bool HasNext);
