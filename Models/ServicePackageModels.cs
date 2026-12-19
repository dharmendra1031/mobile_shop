using System.ComponentModel.DataAnnotations;
namespace Garage_spare_parts.Models;
public class ServicePackageInput
{
    [Range(0,int.MaxValue)] public int Id {get;set;}
    [Required,StringLength(30)] public string Code {get;set;}="";
    [Required,StringLength(150)] public string Name {get;set;}="";
    [StringLength(150)] public string? ArabicName {get;set;}
    [Range(typeof(decimal),"0","999999999.999"),MasterDecimal] public decimal? FixedPrice {get;set;}
    public bool Active {get;set;}=true;
    public byte[]? RowVersion {get;set;}
}
public class ServicePackageLine
{
    public int Id {get;set;}
    public int? ServiceId {get;set;}
    public int? ProductId {get;set;}
    public string Name {get;set;}="";
    public decimal Quantity {get;set;}
    public decimal Rate {get;set;}
    public bool Enabled {get;set;}
}
public class ServicePackageLineInput
{
    [Range(1,int.MaxValue)] public int Id {get;set;}
    public byte[]? Version {get;set;}
    public int? ServiceId {get;set;}
    public int? ProductId {get;set;}
    [Range(typeof(decimal),"0.001","999999"),MasterDecimal] public decimal Quantity {get;set;}=1;
    public int? LineId {get;set;}
}
public record ServicePackageList(string Search,int Page,bool HasNext,IReadOnlyList<ServicePackageInput> Rows);
public record ServicePackageEdit(ServicePackageInput Header,IReadOnlyList<ServicePackageLine> Lines);
public class JobPackageInput
{
    [Range(1,int.MaxValue)] public int Id {get;set;}
    [Range(1,int.MaxValue)] public int PackageId {get;set;}
    public byte[]? Version {get;set;}
    public int? PackageTaxId {get;set;}
}
