using System.ComponentModel.DataAnnotations;
namespace Garage_spare_parts.Models;
public sealed class MaintenancePlanInput
{
    [Range(1,int.MaxValue)] public int Id {get;set;}
    [Range(1,3)] public int Action {get;set;}
    public byte[]? Version {get;set;}
    public DateOnly? DueDate {get;set;}
    [Range(0,int.MaxValue)] public int? DueKm {get;set;}
    [StringLength(500)] public string? Note {get;set;}
    [StringLength(32)] public string? FollowupNumber {get;set;}
    [StringLength(250)] public string? Reason {get;set;}
}
public sealed class MaintenancePlanRow
{
    public int JobCardId {get;set;}
    public int CustomerId {get;set;}
    public int VehicleId {get;set;}
    public string Number {get;set;}="";
    public string Customer {get;set;}="";
    public string Vehicle {get;set;}="";
    public int CurrentKm {get;set;}
    public DateOnly? DueDate {get;set;}
    public int? DueKm {get;set;}
    public string Note {get;set;}="";
    public int? CompletedJobId {get;set;}
    public DateTime? CancelledUtc {get;set;}
    public string? CancellationReason {get;set;}
    public byte[] RowVersion {get;set;}=[];
    public bool IsDue {get;set;}
    public bool Open=>CompletedJobId==null && CancelledUtc==null;
}
public sealed record MaintenancePage(string Filter,int Page,bool HasNext,IReadOnlyList<MaintenancePlanRow> Rows);
