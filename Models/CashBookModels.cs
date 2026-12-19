using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.ModelBinding;
namespace Garage_spare_parts.Models;
public sealed class CashActivity
{
    public decimal InAmount {get;set;}
    public decimal OutAmount {get;set;}
    public long ActivityCount {get;set;}
}
public sealed class CashDayRow
{
    public int Id {get;set;}
    public DateOnly BusinessDate {get;set;}
    public decimal OpeningAmount {get;set;}
    public DateTime OpenedUtc {get;set;}
    public string Note {get;set;}="";
    public string OpenedByName {get;set;}="";
}
public sealed class CashClosureRow
{
    public int Id {get;set;}
    public int CashDayId {get;set;}
    public decimal InAmount {get;set;}
    public decimal OutAmount {get;set;}
    public long ActivityCount {get;set;}
    public decimal ExpectedAmount {get;set;}
    public decimal CountedAmount {get;set;}
    public string Note {get;set;}="";
    public DateTime ClosedUtc {get;set;}
    public string ClosedByName {get;set;}="";
    public decimal Difference=>CountedAmount-ExpectedAmount;
}
public sealed record CashBookPage(DateOnly Date,DateOnly Today,CashDayRow? Day,CashActivity Activity,IReadOnlyList<CashClosureRow> Closures)
{
    public CashClosureRow? Latest=>Closures.FirstOrDefault();
    public decimal? Expected=>Day is null?null:Day.OpeningAmount+Activity.InAmount-Activity.OutAmount;
    public bool Changed=>Latest is { } c && (c.ActivityCount!=Activity.ActivityCount || c.InAmount!=Activity.InAmount || c.OutAmount!=Activity.OutAmount);
}
public sealed class CashBookInput
{
    [BindRequired] public DateOnly Date {get;set;}
    [Range(1,2)] public int Action {get;set;}
    [BindRequired,Range(typeof(decimal),"0","999999999999999.999")] public decimal Amount {get;set;}
    [Required,StringLength(250)] public string Note {get;set;}="";
    public int? PriorCloseId {get;set;}
    public decimal? ConfirmedExpected {get;set;}
    public long? ConfirmedCount {get;set;}
    public bool Confirmed {get;set;}
}
