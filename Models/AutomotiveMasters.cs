using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;

namespace Garage_spare_parts.Models;

public enum BarcodeFormat { Code128 = 1, Ean13 = 2 }

public enum GarageServiceModule
{
    [Display(Name = "General Car Service")] GeneralService = 1,
    [Display(Name = "Mechanical")] Mechanical = 2,
    [Display(Name = "Electrical")] Electrical = 3,
    [Display(Name = "Computer Diagnosis")] ComputerDiagnosis = 4,
    [Display(Name = "AC / Air Conditioning")] AirConditioning = 5,
    [Display(Name = "Tyre / Wheel")] TyreWheel = 6,
    [Display(Name = "Battery")] Battery = 7,
    [Display(Name = "Body & Paint")] BodyPaint = 8,
    [Display(Name = "Car Wash & Detailing")] WashDetailing = 9,
    [Display(Name = "Emergency / Mobile Garage")] MobileGarage = 10,
}

public enum RetailProductType { Accessory=0, Mobile=1 }

[Index(nameof(Code), IsUnique = true)]
[Index(nameof(Barcode), IsUnique = true)]
[Index(nameof(Name))]
[Index(nameof(OemNumber))]
[Index(nameof(AlternateNumber))]
public class Product
{
    public int Id { get; set; }
    public RetailProductType ProductType { get; set; }
    [StringLength(80)] public string? ModelName { get; set; }
    [Range(1,128)] public int? RamGb { get; set; }
    [Range(1,16384)] public int? StorageGb { get; set; }
    [StringLength(40)] public string? Color { get; set; }
    // The WarrantyDays column already exists in the inherited warranty migration.
    [Range(0,36500)] public int? WarrantyDays { get; set; }
    [Required(ErrorMessage = "{0} is required."), StringLength(30, ErrorMessage = "{0} must be at most {1} characters.")] public string Code { get; set; } = "";
    [Required(ErrorMessage = "{0} is required."), StringLength(150, ErrorMessage = "{0} must be at most {1} characters.")] public string Name { get; set; } = "";
    [StringLength(150, ErrorMessage = "{0} must be at most {1} characters.")] public string? ArabicName { get; set; }
    [Microsoft.AspNetCore.Mvc.ModelBinding.BindNever, StringLength(120)]
    public string? ImageUrl { get; set; }
    [StringLength(80, ErrorMessage = "{0} must be at most {1} characters.")] public string? OriginCountry { get; set; }
    [StringLength(500, ErrorMessage = "{0} must be at most {1} characters.")] public string? Description { get; set; }
    [StringLength(64, ErrorMessage = "{0} must be at most {1} characters.")] public string? Barcode { get; set; }
    public BarcodeFormat BarcodeFormat { get; set; } = BarcodeFormat.Code128;
    [StringLength(64, ErrorMessage = "{0} must be at most {1} characters.")] public string? OemNumber { get; set; }
    [StringLength(64, ErrorMessage = "{0} must be at most {1} characters.")] public string? AlternateNumber { get; set; }
    [Range(1, int.MaxValue, ErrorMessage = "{0} must be between {1} and {2}.")] public int CategoryId { get; set; }
    public int? SubcategoryId { get; set; }
    public int? BrandId { get; set; }
    [Range(1, int.MaxValue, ErrorMessage = "{0} must be between {1} and {2}.")] public int UnitId { get; set; }
    public int? SupplierId { get; set; }
    [Precision(18, 3), Range(typeof(decimal), "0", "999999999999999.999")]
    [MasterDecimal] public decimal PurchasePrice { get; set; }
    [Precision(18, 3), Range(typeof(decimal), "0", "999999999999999.999")]
    [MasterDecimal] public decimal SellingPrice { get; set; }
    [Precision(18, 3), Range(typeof(decimal), "0", "999999999999999.999")]
    [MasterDecimal] public decimal MinimumStock { get; set; }
    [Precision(18, 3), Range(typeof(decimal), "0", "999999999999999.999")]
    [MasterDecimal] public decimal? MaximumStock { get; set; }
    [StringLength(500, ErrorMessage = "{0} must be at most {1} characters.")] public string? VehicleCompatibility { get; set; }
    public bool Active { get; set; } = true;
    [Timestamp] public byte[]? RowVersion { get; set; }
}

[Index(nameof(Number), IsUnique = true)]
[Index(nameof(Vin), IsUnique = true)]
[Index(nameof(CustomerId))]
public class Vehicle
{
    public int Id { get; set; }
    [Required(ErrorMessage = "{0} is required."), StringLength(30, ErrorMessage = "{0} must be at most {1} characters.")] public string Number { get; set; } = "";
    public int? CustomerId { get; set; }
    [Range(1, int.MaxValue, ErrorMessage = "{0} must be between {1} and {2}.")] public int MakeId { get; set; }
    [Range(1, int.MaxValue, ErrorMessage = "{0} must be between {1} and {2}.")] public int ModelId { get; set; }
    [Range(1900, 2100, ErrorMessage = "{0} must be between {1} and {2}.")] public int? Year { get; set; }
    [StringLength(100, ErrorMessage = "{0} must be at most {1} characters.")] public string? Variant { get; set; }
    [StringLength(50, ErrorMessage = "{0} must be at most {1} characters.")] public string? Vin { get; set; }
    [StringLength(50, ErrorMessage = "{0} must be at most {1} characters.")] public string? EngineNumber { get; set; }
    [StringLength(50, ErrorMessage = "{0} must be at most {1} characters.")] public string? Colour { get; set; }
    [Range(0, int.MaxValue, ErrorMessage = "{0} must be between {1} and {2}.")] public int CurrentKm { get; set; }
    [DataType(DataType.Date)] public DateTime? RegistrationExpiry { get; set; }
    [DataType(DataType.Date)] public DateTime? InsuranceExpiry { get; set; }
    public bool Active { get; set; } = true;
    [Timestamp] public byte[]? RowVersion { get; set; }
}

[Index(nameof(Code), IsUnique = true)]
[Index(nameof(Name))]
[Index(nameof(Mobile))]
public class Technician
{
    public int Id { get; set; }
    [Required(ErrorMessage = "{0} is required."), StringLength(30, ErrorMessage = "{0} must be at most {1} characters.")] public string Code { get; set; } = "";
    [Required(ErrorMessage = "{0} is required."), StringLength(150, ErrorMessage = "{0} must be at most {1} characters.")] public string Name { get; set; } = "";
    [StringLength(150, ErrorMessage = "{0} must be at most {1} characters.")] public string? ArabicName { get; set; }
    [StringLength(30, ErrorMessage = "{0} must be at most {1} characters.")]
    [RegularExpression("[0-9]{8}", ErrorMessage = "Enter exactly 8 digits.")] public string? Mobile { get; set; }
    [StringLength(150, ErrorMessage = "{0} must be at most {1} characters.")] public string? Specialization { get; set; }
    [Precision(7, 3), Range(typeof(decimal), "0", "100")]
    [MasterDecimal] public decimal? CommissionRate { get; set; }
    public bool Active { get; set; } = true;
    [Timestamp] public byte[]? RowVersion { get; set; }
}

[Index(nameof(Code), IsUnique = true)]
[Index(nameof(Module), nameof(Name))]
public class GarageService
{
    public int Id { get; set; }
    [Required(ErrorMessage = "{0} is required."), StringLength(30, ErrorMessage = "{0} must be at most {1} characters.")] public string Code { get; set; } = "";
    [Required(ErrorMessage = "{0} is required."), StringLength(150, ErrorMessage = "{0} must be at most {1} characters.")] public string Name { get; set; } = "";
    [StringLength(150, ErrorMessage = "{0} must be at most {1} characters.")] public string? ArabicName { get; set; }
    public GarageServiceModule Module { get; set; }
    [System.ComponentModel.DataAnnotations.Schema.NotMapped,Range(0,3)] public int MobileChargeType {get;set;}
    [Precision(18, 3), Range(typeof(decimal), "0", "999999999999999.999")]
    [MasterDecimal] public decimal LabourCharge { get; set; }
    [Precision(18, 3), Range(typeof(decimal), "0", "999999999999999.999")]
    [MasterDecimal] public decimal ServicePrice { get; set; }
    [Range(0, 100000, ErrorMessage = "{0} must be between {1} and {2}.")] public int EstimatedMinutes { get; set; }
    [Range(0, 36500, ErrorMessage = "{0} must be between {1} and {2}.")] public int WarrantyDays { get; set; }
    public bool Active { get; set; } = true;
    [Timestamp] public byte[]? RowVersion { get; set; }
}

public record ReferenceField(string Name, string Label, string Source, int? Value, bool Required = false, string? ParentField = null);
public class ReferenceOption
{
    public int Id { get; set; }
    public string Text { get; set; } = "";
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public string? CustomerName { get; set; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public string? CustomerMobile { get; set; }
}
