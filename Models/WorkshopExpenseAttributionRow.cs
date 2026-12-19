namespace Garage_spare_parts.Models;
public sealed class WorkshopExpenseAttributionRow
{
 public int Id {get;set;}
 public int Scope {get;set;}
 public string? InvoiceNumber {get;set;}
 public decimal GarageAmount {get;set;}
 public string Note {get;set;}="";
 public static string Label(int scope)=>scope switch
 {
  1=>UiText.Pick("Specific job expense","مصروف عمل محدد"),
  2=>UiText.Pick("Garage general overhead","مصروف عام للورشة"),
  3=>UiText.Pick("Non-garage expense","مصروف خارج الورشة"),
  4=>UiText.Pick("Already included in labour or other recorded cost","محتسب في العمل أو تكلفة مسجلة أخرى"),_=>"—"
 };
}
public sealed class WorkshopOverheadTotals
{
 public decimal Overhead {get;set;}
 public long UnclassifiedCount {get;set;}
 public decimal UnclassifiedAmount {get;set;}
}
