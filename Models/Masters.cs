using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;

namespace Garage_spare_parts.Models;

public class CompanyProfile
{
    public int Id { get; set; } = 1;
    [Required(ErrorMessage = "{0} is required."), StringLength(150, ErrorMessage = "{0} must be at most {1} characters.")] public string Name { get; set; } = "";
    [StringLength(150, ErrorMessage = "{0} must be at most {1} characters.")] public string? ArabicName { get; set; }
    [StringLength(30, ErrorMessage = "{0} must be at most {1} characters.")]
    [RegularExpression("[0-9]{8}", ErrorMessage = "Enter exactly 8 digits.")] public string? Phone { get; set; }
    [EmailAddress(ErrorMessage = "{0} is not a valid email address."), StringLength(150, ErrorMessage = "{0} must be at most {1} characters.")] public string? Email { get; set; }
    [StringLength(250, ErrorMessage = "{0} must be at most {1} characters.")] public string? Address { get; set; }
    [StringLength(50, ErrorMessage = "{0} must be at most {1} characters.")] public string? TaxNumber { get; set; }
    [Microsoft.AspNetCore.Mvc.ModelBinding.BindNever, MaxLength(262144)] public byte[]? LogoPng { get; set; } // Legacy image, cleared after successful file migration.
    [Microsoft.AspNetCore.Mvc.ModelBinding.BindNever, StringLength(120)] public string? LogoPath { get; set; }
    [Timestamp] public byte[]? RowVersion { get; set; }
}

[Index(nameof(Code), IsUnique = true)]
[Index(nameof(Name))]
[Index(nameof(Phone))]
public class Branch
{
    public int Id { get; set; }
    [Microsoft.AspNetCore.Mvc.ModelBinding.BindNever, StringLength(120)] public string? LogoPath { get; set; }
    [Required(ErrorMessage = "{0} is required."), StringLength(30, ErrorMessage = "{0} must be at most {1} characters.")] public string Code { get; set; } = "";
    [Required(ErrorMessage = "{0} is required."), StringLength(150, ErrorMessage = "{0} must be at most {1} characters.")] public string Name { get; set; } = "";
    [StringLength(150, ErrorMessage = "{0} must be at most {1} characters.")] public string? ArabicName { get; set; }
    [StringLength(30, ErrorMessage = "{0} must be at most {1} characters.")]
    [RegularExpression("[0-9]{8}", ErrorMessage = "Enter exactly 8 digits.")] public string? Phone { get; set; }
    [StringLength(250, ErrorMessage = "{0} must be at most {1} characters.")] public string? Address { get; set; }
    public bool Active { get; set; } = true;
    [Timestamp] public byte[]? RowVersion { get; set; }
}

[Index(nameof(Code), IsUnique = true)]
[Index(nameof(Name))]
[Index(nameof(Mobile))]
public class Customer
{
    public int Id { get; set; }
    [Required(ErrorMessage = "{0} is required."), StringLength(30, ErrorMessage = "{0} must be at most {1} characters.")] public string Code { get; set; } = "";
    [Required(ErrorMessage = "{0} is required."), StringLength(150, ErrorMessage = "{0} must be at most {1} characters.")] public string Name { get; set; } = "";
    [StringLength(150, ErrorMessage = "{0} must be at most {1} characters.")] public string? ArabicName { get; set; }
    [StringLength(30, ErrorMessage = "{0} must be at most {1} characters.")]
    [RegularExpression("[0-9]{8}", ErrorMessage = "Enter exactly 8 digits.")] public string? Mobile { get; set; }
    [StringLength(30, ErrorMessage = "{0} must be at most {1} characters.")]
    [RegularExpression("[0-9]{8}", ErrorMessage = "Enter exactly 8 digits.")] public string? WhatsApp { get; set; }
    [EmailAddress(ErrorMessage = "{0} is not a valid email address."), StringLength(150, ErrorMessage = "{0} must be at most {1} characters.")] public string? Email { get; set; }
    [StringLength(250, ErrorMessage = "{0} must be at most {1} characters.")] public string? Address { get; set; }
    [StringLength(500, ErrorMessage = "{0} must be at most {1} characters.")] public string? Notes { get; set; }
    public bool Active { get; set; } = true;
    [Timestamp] public byte[]? RowVersion { get; set; }
}

[Index(nameof(Code), IsUnique = true)]
[Index(nameof(Name))]
[Index(nameof(Mobile))]
public class Supplier
{
    public int Id { get; set; }
    [Required(ErrorMessage = "{0} is required."), StringLength(30, ErrorMessage = "{0} must be at most {1} characters.")] public string Code { get; set; } = "";
    [Required(ErrorMessage = "{0} is required."), StringLength(150, ErrorMessage = "{0} must be at most {1} characters.")] public string Name { get; set; } = "";
    [StringLength(150, ErrorMessage = "{0} must be at most {1} characters.")] public string? ArabicName { get; set; }
    [StringLength(100, ErrorMessage = "{0} must be at most {1} characters.")] public string? ContactPerson { get; set; }
    [StringLength(30, ErrorMessage = "{0} must be at most {1} characters.")]
    [RegularExpression("[0-9]{8}", ErrorMessage = "Enter exactly 8 digits.")] public string? Mobile { get; set; }
    [StringLength(30, ErrorMessage = "{0} must be at most {1} characters.")]
    [RegularExpression("[0-9]{8}", ErrorMessage = "Enter exactly 8 digits.")] public string? WhatsApp { get; set; }
    [EmailAddress(ErrorMessage = "{0} is not a valid email address."), StringLength(150, ErrorMessage = "{0} must be at most {1} characters.")] public string? Email { get; set; }
    [StringLength(250, ErrorMessage = "{0} must be at most {1} characters.")] public string? Address { get; set; }
    [StringLength(50, ErrorMessage = "{0} must be at most {1} characters.")] public string? TaxNumber { get; set; }
    [StringLength(100, ErrorMessage = "{0} must be at most {1} characters.")] public string? PaymentTerms { get; set; }
    [Range(0,365)] public int? CreditDays { get; set; }
    [Precision(18, 3), Range(typeof(decimal), "0", "999999999999999.999")]
    [MasterDecimal] public decimal CreditLimit { get; set; }
    [StringLength(500, ErrorMessage = "{0} must be at most {1} characters.")] public string? Notes { get; set; }
    public bool Active { get; set; } = true;
    [Timestamp] public byte[]? RowVersion { get; set; }
}

public enum LookupKind { PaymentType = 1, Tax, Discount, ExpenseCategory, Unit, ProductCategory, Brand, ProductSubcategory, VehicleMake, VehicleModel }

[Index(nameof(Kind), nameof(Code), IsUnique = true)]
[Index(nameof(Kind), nameof(Name))]
[Index(nameof(Kind), nameof(ParentId), nameof(Name))]
public class LookupItem
{
    public int Id { get; set; }
    public LookupKind Kind { get; set; }
    public int? ParentId { get; set; }
    [Required(ErrorMessage = "{0} is required."), StringLength(30, ErrorMessage = "{0} must be at most {1} characters.")] public string Code { get; set; } = "";
    [Required(ErrorMessage = "{0} is required."), StringLength(150, ErrorMessage = "{0} must be at most {1} characters.")] public string Name { get; set; } = "";
    [StringLength(150, ErrorMessage = "{0} must be at most {1} characters.")] public string? ArabicName { get; set; }
    public bool Active { get; set; } = true;
    [Precision(7, 3), Range(typeof(decimal), "0", "100")]
    [MasterDecimal] public decimal? Rate { get; set; }
    [Timestamp] public byte[]? RowVersion { get; set; }
}

public record MasterRow(int Id, string Code, string Name, string? Detail, bool Active)
{
    public RetailProductType? ProductType { get; init; }
    public string? ArabicName { get; init; }
    public string? ImageUrl { get; init; }
}
public record MasterList(string Title, string? Search, int Page, bool HasNext, IReadOnlyList<MasterRow> Rows, string? Kind = null);
