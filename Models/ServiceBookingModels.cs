using System.ComponentModel.DataAnnotations;
namespace Garage_spare_parts.Models;
public sealed class ServiceBookingInput
{
    public Guid Token {get;set;}
    public int Id {get;set;}
    public byte[]? Version {get;set;}
    [Range(1,int.MaxValue)] public int CustomerId {get;set;}
    [Range(1,int.MaxValue)] public int VehicleId {get;set;}
    [Range(1,int.MaxValue)] public int ServiceId {get;set;}
    public DateTime Scheduled {get;set;}
    [Required,StringLength(1000)] public string Note {get;set;}="";
}
public sealed class ServiceBookingRow
{
    public int Id {get;set;}
    public int CustomerId {get;set;}
    public int VehicleId {get;set;}
    public int ServiceId {get;set;}
    public int Module {get;set;}
    public string Customer {get;set;}="";
    public string Vehicle {get;set;}="";
    public string Service {get;set;}="";
    public DateTime ScheduledUtc {get;set;}
    public string Note {get;set;}="";
    public int? JobCardId {get;set;}
    public DateTime? CancelledUtc {get;set;}
    public string? CancellationReason {get;set;}
    public byte[] RowVersion {get;set;}=[];
    public int Km {get;set;}
    public bool Open=>JobCardId==null && CancelledUtc==null;
}
public sealed record ServiceBookingsPage(DateOnly From,DateOnly To,int Page,bool HasNext,IReadOnlyList<ServiceBookingRow> Rows);
