namespace Garage_spare_parts.Models;

public sealed record MasterDeleteTarget(string Module,string Controller,string Table,LookupKind? Kind=null)
{
    public bool Operational => Module is "PosTerminals" or "PrintProfiles";
    public static MasterDeleteTarget? Find(string? module)
    {
        if (module is "PosTerminals" or "PrintProfiles") return new(module,"Operations",module);
        if (module is "Branches" or "Customers" or "Suppliers" or "Products" or "Vehicles" or "Technicians" or "GarageServices")
            return new(module,module,module);
        if (module?.StartsWith("Lookup.",StringComparison.Ordinal)==true &&
            Enum.TryParse<LookupKind>(module[7..],out var kind) && Enum.IsDefined(kind) &&
            module==PermissionCatalog.Lookup(kind))
            return new(module,"Lookups","Lookups",kind);
        return null;
    }
    public bool ProtectedCode(string code) => Kind==LookupKind.PaymentType &&
        new[]{"CASH","KNET","CREDIT","ONLINE","CARD","BANK"}.Contains(code,StringComparer.OrdinalIgnoreCase);
}
public sealed class MasterDeleteRow
{
    public int Id {get;set;}
    public string Code {get;set;}="";
    public string Name {get;set;}="";
    public byte[] RowVersion {get;set;}=[];
}
public sealed record MasterDeletePage(MasterDeleteTarget Target,MasterDeleteRow Row);
