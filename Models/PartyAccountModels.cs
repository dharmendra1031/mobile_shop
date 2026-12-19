namespace Garage_spare_parts.Models;
public sealed class PartyAccountRow
{
 public int Id {get;set;} public int Kind {get;set;} public decimal Amount {get;set;} public string? PaymentCode {get;set;}
 public string Note {get;set;}=""; public int? OpeningId {get;set;} public int? OriginalId {get;set;} public bool Reversed {get;set;} public DateTime PostedUtc {get;set;}
 public string Title=>Kind switch {1=>UiText.Pick("Opening balance","رصيد افتتاحي"),2=>UiText.Pick("Adjustment","تسوية"),4=>UiText.Pick("Opening settlement","تسوية الرصيد الافتتاحي"),_=>UiText.Pick("Advance","دفعة مقدمة")};
}
public sealed record PartyAccountPage(bool Supplier,int? PartyId,string? PartyName,IReadOnlyList<PartyAccountRow> Rows,IReadOnlyList<LookupItem> PaymentTypes,OpeningBalanceChoice? Opening,bool CanPost,bool CanApprove,bool CanReverse,bool CanPrint,int Page,bool HasNext);

public sealed class OpeningBalanceChoice {public int Id {get;set;} public decimal Balance {get;set;}}
