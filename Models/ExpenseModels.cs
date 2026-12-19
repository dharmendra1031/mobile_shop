using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.ModelBinding;
namespace Garage_spare_parts.Models;

public class ExpenseInput
{
    [BindRequired] public Guid Token { get; set; }
    [BindRequired] public DateOnly ExpenseDate { get; set; }
    [Range(1,int.MaxValue)] public int CategoryId { get; set; }
    [Range(1,int.MaxValue)] public int PaymentTypeId { get; set; }
    [Range(typeof(decimal),"0.001","999999999999999.999")] public decimal Amount { get; set; }
    [Required,StringLength(250)] public string Note { get; set; }="";
}
public class ExpenseRow
{
    public int Id { get; set; }
    public string Number { get; set; }="";
    public int CategoryId { get; set; }
    public string Category { get; set; }="";
    public string PaymentType { get; set; }="";
    public DateOnly ExpenseDate { get; set; }
    public decimal Amount { get; set; }
    public string Note { get; set; }="";
    public string? UserName { get; set; }
    public string? OriginalNumber { get; set; }
    public bool Reversed { get; set; }
}
public record ExpenseList(DateOnly From,DateOnly To,int? CategoryId,int Page,bool HasNext,decimal NetTotal,bool CanReverse,IReadOnlyList<ExpenseRow> Rows);
