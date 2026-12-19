using System.ComponentModel.DataAnnotations;
namespace Garage_spare_parts.Models;

public sealed class PermissionModule
{
    public int ModuleId { get; set; }
    [Required, StringLength(80)] public string ModuleCode { get; set; } = "";
}
public sealed class RolePermissionRow
{
    public int RoleId { get; set; }
    public int ModuleId { get; set; }
    public bool CanView { get; set; }
    public bool CanAdd { get; set; }
    public bool CanEdit { get; set; }
    public bool CanDelete { get; set; }
    public bool CanApprove { get; set; }
    public bool CanPost { get; set; }
    public bool CanReverse { get; set; }
    public bool CanPrint { get; set; }
    public bool CanReceive { get; set; }
    public bool CanExport { get; set; }
    public bool CanConsolidated { get; set; }
    public bool CanSettings { get; set; }
    public bool Granted(string action) => action switch
    {
        "View" => CanView,
        "Add" => CanAdd,
        "Edit" => CanEdit,
        "Delete" => CanDelete,
        "Approve" => CanApprove,
        "Post" => CanPost,
        "Reverse" => CanReverse,
        "Print" => CanPrint,
        "Receive" => CanReceive,
        "Export" => CanExport,
        "Consolidated" => CanConsolidated,
        "Settings" => CanSettings,
        _ => false
    };
}
public static class PermissionMatrix
{
    // Permanent numeric IDs: future additions must use new IDs, not reorder these.
    public static IReadOnlyDictionary<string,int> ModuleIds { get; } =
        new System.Collections.ObjectModel.ReadOnlyDictionary<string,int>(
            new Dictionary<string,int>(StringComparer.Ordinal)
            {
                ["Company"] = 1,
                ["Branches"] = 2,
                ["Customers"] = 3,
                ["Suppliers"] = 4,
                ["Lookup.PaymentType"] = 5,
                ["Lookup.Tax"] = 6,
                ["Lookup.Discount"] = 7,
                ["Lookup.ExpenseCategory"] = 8,
                ["Lookup.Unit"] = 9,
                ["Lookup.ProductCategory"] = 10,
                ["Lookup.ProductSubcategory"] = 11,
                ["Lookup.Brand"] = 12,
                ["Products"] = 13,
                ["Sales"] = 14,
                ["SalesQuotations"] = 15,
                ["CustomerAccounts"] = 16,
                ["Inventory"] = 17,
                ["Purchase"] = 18,
                ["SupplierAccounts"] = 19,
                ["Expenses"] = 20,
                ["CashBook"] = 21,
                ["Reports"] = 22,
                ["Lookup.VehicleMake"] = 23,
                ["Lookup.VehicleModel"] = 24,
                ["Vehicles"] = 25,
                ["Technicians"] = 26,
                ["GarageServices"] = 27,
                ["JobCards"] = 28,
                ["Settings"] = 29,
            });
    public const string NonEmptyConstraint = "CanView=1 OR CanAdd=1 OR CanEdit=1 OR CanDelete=1 OR CanApprove=1 OR CanPost=1 OR CanReverse=1 OR CanPrint=1 OR CanReceive=1 OR CanExport=1 OR CanConsolidated=1 OR CanSettings=1";
    public const string AllowedActionConstraint = "(CanView=0 OR ModuleId IN(2,3,4,5,6,7,8,9,10,11,12,13,14,15,16,17,18,19,20,21,22,23,24,25,26,27,28)) AND (CanAdd=0 OR ModuleId IN(2,3,4,5,6,7,8,9,10,11,12,13,14,15,17,18,20,21,23,24,25,26,27,28)) AND (CanEdit=0 OR ModuleId IN(2,3,4,5,6,7,8,9,10,11,12,13,15,18,23,24,25,26,27,28)) AND (CanDelete=0 OR ModuleId IN(2,3,4,5,6,7,8,9,10,11,12,13,23,24,25,26,27)) AND (CanApprove=0 OR ModuleId IN(14,15,16,17,18,19,21,28)) AND (CanPost=0 OR ModuleId IN(14,16,17,18,19,20,21)) AND (CanReverse=0 OR ModuleId IN(14,16,17,18,19,20)) AND (CanPrint=0 OR ModuleId IN(13,14,15,16,17,18,19,20,21,22)) AND (CanReceive=0 OR ModuleId IN(18)) AND (CanExport=0 OR ModuleId IN(22)) AND (CanConsolidated=0 OR ModuleId IN(22)) AND (CanSettings=0 OR ModuleId IN(1,29))";
    public const string ModuleCodeConstraint = "(ModuleId=1 AND ModuleCode=N'Company' AND DATALENGTH(ModuleCode)=14) OR (ModuleId=2 AND ModuleCode=N'Branches' AND DATALENGTH(ModuleCode)=16) OR (ModuleId=3 AND ModuleCode=N'Customers' AND DATALENGTH(ModuleCode)=18) OR (ModuleId=4 AND ModuleCode=N'Suppliers' AND DATALENGTH(ModuleCode)=18) OR (ModuleId=5 AND ModuleCode=N'Lookup.PaymentType' AND DATALENGTH(ModuleCode)=36) OR (ModuleId=6 AND ModuleCode=N'Lookup.Tax' AND DATALENGTH(ModuleCode)=20) OR (ModuleId=7 AND ModuleCode=N'Lookup.Discount' AND DATALENGTH(ModuleCode)=30) OR (ModuleId=8 AND ModuleCode=N'Lookup.ExpenseCategory' AND DATALENGTH(ModuleCode)=44) OR (ModuleId=9 AND ModuleCode=N'Lookup.Unit' AND DATALENGTH(ModuleCode)=22) OR (ModuleId=10 AND ModuleCode=N'Lookup.ProductCategory' AND DATALENGTH(ModuleCode)=44) OR (ModuleId=11 AND ModuleCode=N'Lookup.ProductSubcategory' AND DATALENGTH(ModuleCode)=50) OR (ModuleId=12 AND ModuleCode=N'Lookup.Brand' AND DATALENGTH(ModuleCode)=24) OR (ModuleId=13 AND ModuleCode=N'Products' AND DATALENGTH(ModuleCode)=16) OR (ModuleId=14 AND ModuleCode=N'Sales' AND DATALENGTH(ModuleCode)=10) OR (ModuleId=15 AND ModuleCode=N'SalesQuotations' AND DATALENGTH(ModuleCode)=30) OR (ModuleId=16 AND ModuleCode=N'CustomerAccounts' AND DATALENGTH(ModuleCode)=32) OR (ModuleId=17 AND ModuleCode=N'Inventory' AND DATALENGTH(ModuleCode)=18) OR (ModuleId=18 AND ModuleCode=N'Purchase' AND DATALENGTH(ModuleCode)=16) OR (ModuleId=19 AND ModuleCode=N'SupplierAccounts' AND DATALENGTH(ModuleCode)=32) OR (ModuleId=20 AND ModuleCode=N'Expenses' AND DATALENGTH(ModuleCode)=16) OR (ModuleId=21 AND ModuleCode=N'CashBook' AND DATALENGTH(ModuleCode)=16) OR (ModuleId=22 AND ModuleCode=N'Reports' AND DATALENGTH(ModuleCode)=14) OR (ModuleId=23 AND ModuleCode=N'Lookup.VehicleMake' AND DATALENGTH(ModuleCode)=36) OR (ModuleId=24 AND ModuleCode=N'Lookup.VehicleModel' AND DATALENGTH(ModuleCode)=38) OR (ModuleId=25 AND ModuleCode=N'Vehicles' AND DATALENGTH(ModuleCode)=16) OR (ModuleId=26 AND ModuleCode=N'Technicians' AND DATALENGTH(ModuleCode)=22) OR (ModuleId=27 AND ModuleCode=N'GarageServices' AND DATALENGTH(ModuleCode)=28) OR (ModuleId=28 AND ModuleCode=N'JobCards' AND DATALENGTH(ModuleCode)=16) OR (ModuleId=29 AND ModuleCode=N'Settings' AND DATALENGTH(ModuleCode)=16)";
    public static RolePermissionRow[] Build(int roleId,IEnumerable<string> permissions)
    {
        var grants=permissions.ToHashSet(StringComparer.Ordinal);
        if(grants.Any(p=>!PermissionCatalog.Valid(p))) throw new ArgumentException("Unknown permission.");
        // Missing rows are denied by default; store only modules with at least one grant.
        return PermissionCatalog.Rows.Where(m=>m.Actions.Any(action=>grants.Contains(m.Module+"."+action)))
            .Select(m=>new RolePermissionRow
        {
            RoleId=roleId, ModuleId=ModuleIds[m.Module],
            CanView=grants.Contains(m.Module+".View"),
            CanAdd=grants.Contains(m.Module+".Add"),
            CanEdit=grants.Contains(m.Module+".Edit"),
            CanDelete=grants.Contains(m.Module+".Delete"),
            CanApprove=grants.Contains(m.Module+".Approve"),
            CanPost=grants.Contains(m.Module+".Post"),
            CanReverse=grants.Contains(m.Module+".Reverse"),
            CanPrint=grants.Contains(m.Module+".Print"),
            CanReceive=grants.Contains(m.Module+".Receive"),
            CanExport=grants.Contains(m.Module+".Export"),
            CanConsolidated=grants.Contains(m.Module+".Consolidated"),
            CanSettings=grants.Contains(m.Module+".Settings"),
        }).ToArray();
    }
    public static IEnumerable<string> Expand(string module,RolePermissionRow row)
    {
        var definition=PermissionCatalog.Rows.SingleOrDefault(m=>m.Module==module);
        if(definition==null || !ModuleIds.TryGetValue(module,out var id) || id!=row.ModuleId) yield break;
        foreach(var action in definition.Actions)
            if(row.Granted(action)) yield return module+"."+action;
    }
}
