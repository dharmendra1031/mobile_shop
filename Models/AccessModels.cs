using System.ComponentModel.DataAnnotations;

namespace Garage_spare_parts.Models;

public class UserBranch
{
    public int Id { get; set; }
    public int UserId { get; set; }
    public int BranchId { get; set; }
}

public class AccessAudit
{
    public long Id { get; set; }
    public int? ActorId { get; set; }
    public int? TargetId { get; set; }
    [StringLength(20, ErrorMessage = "{0} must be at most {1} characters.")] public string? TargetType { get; set; }
    [Required(ErrorMessage = "{0} is required."), StringLength(60, ErrorMessage = "{0} must be at most {1} characters.")] public string Action { get; set; } = "";
    public string? Details { get; set; }
    public DateTime ChangedUtc { get; set; }
}

public record PermissionRow(string Module, string Label, string[] Actions);

public static class PermissionCatalog
{
    public const string ClaimType = "garage.permission";
    private static readonly string[] MasterCrud = ["View", "Add", "Edit", "Delete"];
    public static readonly PermissionRow[] Rows =
    [
        new("Company", "Company settings", ["Settings"]),
        new("Branches", "Branch master", MasterCrud),
        new("Customers", "Customer master", MasterCrud),
        new("Suppliers", "Supplier master", MasterCrud),
        new("Lookup.PaymentType", "Payment types", MasterCrud),
        new("Lookup.Tax", "Tax / VAT", MasterCrud),
        new("Lookup.Discount", "Discounts", MasterCrud),
        new("Lookup.ExpenseCategory", "Expense categories", MasterCrud),
        new("Lookup.Unit", "Units", MasterCrud),
        new("Lookup.ProductCategory", "Product categories", MasterCrud),
        new("Lookup.ProductSubcategory", "Product subcategories", MasterCrud),
        new("Lookup.Brand", "Brands", MasterCrud),
        new("Products", "Product master", ["View", "Add", "Edit", "Delete", "Print"]),
        new("Sales", "Sales / POS", ["View", "Add", "Post", "Approve", "Reverse", "Print"]),
        new("SalesQuotations", "Spare parts quotations", ["View", "Add", "Edit", "Approve", "Print"]),
        new("CustomerAccounts", "Customer accounts", ["View", "Post", "Reverse", "Print", "Approve"]),
        new("Inventory", "Inventory", ["View", "Add", "Post", "Reverse", "Print", "Approve"]),
        new("Purchase", "Purchase", ["View", "Add", "Edit", "Approve", "Receive", "Post", "Reverse", "Print"]),
        new("SupplierAccounts", "Supplier accounts", ["View", "Post", "Reverse", "Print", "Approve"]),
        new("Expenses", "Expenses", ["View", "Add", "Post", "Reverse", "Print"]),
        new("CashBook", "Daily cash book", ["View","Add","Post","Approve","Print"]),
        new("Reports", "Reports", ["View", "Print", "Export", "Consolidated"]),
        new("Lookup.VehicleMake", "Vehicle makes", MasterCrud),
        new("Lookup.VehicleModel", "Vehicle models", MasterCrud),
        new("Vehicles", "Vehicle master", MasterCrud),
        new("Technicians", "Technicians", MasterCrud),
        new("GarageServices", "Garage service master", MasterCrud),
        new("JobCards", "Job cards", ["View", "Add", "Edit", "Approve"]),
        new("Settings", "Business module settings", ["Settings"])
    ];

    public static readonly string[] StandardRoles =
        ["Branch Manager", "Service Advisor", "Technician", "Spare Parts Sales", "Storekeeper", "Cashier", "Accountant"];

    public static bool Valid(string permission) =>
        Rows.Any(row => row.Actions.Any(action => permission == row.Module + "." + action));

    public static string Lookup(LookupKind kind) => "Lookup." + kind;

    public static bool Enabled(string module, BusinessSettings s) => module switch
    {
        "Customers" => s.Customer,
        "Sales" => (s.SpareParts || s.Garage) && s.Sales,
        "SalesQuotations" => s.SpareParts && s.Sales && s.Customer && s.EstimateQuotation,
        "CustomerAccounts" => (s.SpareParts || s.Garage) && s.Sales && s.Customer && s.Accounting,
        "Inventory" => s.SpareParts && s.Inventory,
        "Purchase" => s.SpareParts && s.Purchase,
        "SupplierAccounts" => s.SpareParts && s.Purchase && s.Accounting,
        "Expenses" => s.Accounting && (s.Garage || s.SpareParts),
        "CashBook" => s.Accounting && (s.SpareParts || s.Garage),
        "Reports" => s.Reports,
        "Products" or "Lookup.Unit" or "Lookup.ProductCategory" or "Lookup.ProductSubcategory" or "Lookup.Brand" => s.SpareParts,
        "Vehicles" or "Lookup.VehicleMake" or "Lookup.VehicleModel" => s.Vehicle,
        "Technicians" => s.Garage,
        "GarageServices" => s.EnabledServices().Length > 0,
        "JobCards" => s.Garage && s.JobCard && s.Customer,
        _ => true
    };
}

public class RoleInput
{
    public int Id { get; set; }
    [Required(ErrorMessage = "{0} is required."), StringLength(80, ErrorMessage = "{0} must be at most {1} characters.")] public string Name { get; set; } = "";
    public string? Version { get; set; }
    public string[] Permissions { get; set; } = [];
}

public class UserInput
{
    public int Id { get; set; }
    [Required(ErrorMessage = "{0} is required."), StringLength(150)] public string Name { get; set; } = "";
    [StringLength(150)] public string? ArabicName { get; set; }
    [StringLength(8), RegularExpression("[0-9]{8}", ErrorMessage = "Enter exactly 8 digits.")] public string? Mobile { get; set; }
    [RegularExpression("[0-9]{12}", ErrorMessage = "Civil ID must contain exactly 12 digits.")]
    public string? CivilId { get; set; }
    [Required(ErrorMessage = "{0} is required."), StringLength(100, ErrorMessage = "{0} must be at most {1} characters.")] public string UserName { get; set; } = "";
    [Range(1, int.MaxValue, ErrorMessage = "{0} must be between {1} and {2}.")] public int RoleId { get; set; }
    [DataType(DataType.Password), StringLength(128, MinimumLength = 8, ErrorMessage = "{0} must be between {2} and {1} characters.")] public string? Password { get; set; }
    public bool Active { get; set; } = true;
    public string? Version { get; set; }
    public int? BranchId { get; set; }
}

public record UserListRow(int Id, string UserName, bool Disabled, bool IsAdmin, string? Name, string? ArabicName, string? Mobile, string? CivilIdSuffix, string Role);
public record UserList(string? Search, int Page, bool HasNext, IReadOnlyList<UserListRow> Rows);
