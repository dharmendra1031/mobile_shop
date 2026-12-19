using System.ComponentModel.DataAnnotations;

namespace Garage_spare_parts.Models;

public sealed class TechnicianAccountInput
{
    [Range(1,int.MaxValue)] public int Id {get;set;}
    public string? Name {get;set;}
    public int? UserId {get;set;}
    public byte[]? Version {get;set;}
}

public sealed class TechnicianJobRow
{
    public int Id {get;set;}
    public int TechnicianId {get;set;}
    public string Number {get;set;}="";
    public string Vehicle {get;set;}="";
    public string Complaint {get;set;}="";
    public string? Inspection {get;set;}
    public string? Notes {get;set;}
    public int Status {get;set;}
    public DateTime CreatedUtc {get;set;}
    public byte[] RowVersion {get;set;}=[];
    public static bool AllowsAction(int action)=>action is >=7 and <=10;
}

public sealed record TechnicianJobsPage(string Search,int Page,bool HasNext,bool Linked,IReadOnlyList<TechnicianJobRow> Rows);
public sealed class TechnicianTaskLine
{
    public string Description {get;set;}="";
    public decimal Quantity {get;set;}
    public bool IsPart {get;set;}
}
public sealed record TechnicianJobPage(TechnicianJobRow Job,IReadOnlyList<TechnicianTaskLine> Tasks,long WorkSeconds,bool Running);
