using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;

namespace Garage_spare_parts.Models;

public enum DocumentKind { Stock, PurchaseQuote, PurchaseOrder, Receipt, PurchaseInvoice, PurchaseReturn, SalesQuote, Invoice, SalesReturn, JobCard, Payment, Expense }
public enum PrintKind { A4, Thermal58, Thermal80, Barcode }

public class GeneralPreferences
{
    public int BranchId { get; set; }
    [Required(ErrorMessage = "{0} is required."), RegularExpression("en-KW|ar-KW")] public string Language { get; set; } = "en-KW";
    [Required(ErrorMessage = "{0} is required."), RegularExpression("Code128|EAN13")] public string BarcodeFormat { get; set; } = "Code128";
    [Range(15, 120, ErrorMessage = "{0} must be between {1} and {2}.")] public int LabelWidthMm { get; set; } = 50;
    [Range(10, 100, ErrorMessage = "{0} must be between {1} and {2}.")] public int LabelHeightMm { get; set; } = 30;
    [Range(1,365)] public int QuotationValidityDays { get; set; } = 7;
    public bool RequireCustomer { get; set; }
    public bool RequireCustomerMobile { get; set; }
    public bool AllowPaidInvoiceEditCancel { get; set; }
    [Required, RegularExpression("KD|KWD"), StringLength(3)] public string CurrencyLabel { get; set; } = "KD";
    public bool GroupDigits { get; set; } = true;
    public bool ShowCustomerMobile { get; set; } = true;
    public bool ShowArabicName { get; set; } = true;
    public bool ShowVatDetails { get; set; } = true;
    [StringLength(250)] public string? InvoiceMessageEn { get; set; }
    [StringLength(250)] public string? InvoiceMessageAr { get; set; }
    [System.ComponentModel.DataAnnotations.Schema.NotMapped] public string AmountFormat => GroupDigits ? "N3" : "F3";
    [Timestamp] public byte[]? RowVersion { get; set; }
}

[PrimaryKey(nameof(BranchId), nameof(Kind))]
public class DocumentSeries
{
    public int BranchId { get; set; }
    public DocumentKind Kind { get; set; }
    [Required(ErrorMessage = "{0} is required."), StringLength(16, ErrorMessage = "{0} must be at most {1} characters."), RegularExpression("[A-Z0-9-]+")] public string Prefix { get; set; } = "";
    [Range(1, 999999999, ErrorMessage = "{0} must be between {1} and {2}.")] public int NextNumber { get; set; } = 1;
    [Range(3, 9, ErrorMessage = "{0} must be between {1} and {2}.")] public int Digits { get; set; } = 6;
    [Timestamp] public byte[]? RowVersion { get; set; }
}

[Index(nameof(BranchId), nameof(Code), IsUnique = true)]
public class PosTerminal
{
    public int Id { get; set; }
    public int BranchId { get; set; }
    [Required(ErrorMessage = "{0} is required."), StringLength(24, ErrorMessage = "{0} must be at most {1} characters."), RegularExpression("[A-Z0-9-]+")] public string Code { get; set; } = "";
    [Required(ErrorMessage = "{0} is required."), StringLength(80, ErrorMessage = "{0} must be at most {1} characters.")] public string Name { get; set; } = "";
    public bool Active { get; set; } = true;
    public int? A4ProfileId { get; set; }
    public int? ReceiptProfileId { get; set; }
    public int? BarcodeProfileId { get; set; }
    public bool PreferReceipt { get; set; }
    public bool A4Landscape { get; set; }
    public bool AutoPrint { get; set; }
    public bool AskBeforePrint { get; set; } = true;
    [Timestamp] public byte[]? RowVersion { get; set; }
    [System.ComponentModel.DataAnnotations.Schema.NotMapped] public int? InvoiceProfileId => PreferReceipt ? ReceiptProfileId : A4ProfileId;
}

[Index(nameof(BranchId), nameof(Code), IsUnique = true)]
public class PrintProfile
{
    public int Id { get; set; }
    public int BranchId { get; set; }
    [Required(ErrorMessage = "{0} is required."), StringLength(24, ErrorMessage = "{0} must be at most {1} characters."), RegularExpression("[A-Z0-9-]+")] public string Code { get; set; } = "";
    [Required(ErrorMessage = "{0} is required."), StringLength(80, ErrorMessage = "{0} must be at most {1} characters.")] public string Name { get; set; } = "";
    public PrintKind Kind { get; set; }
    [StringLength(100)] public string? DeviceName { get; set; }
    [Range(1, 10, ErrorMessage = "{0} must be between {1} and {2}.")] public int Copies { get; set; } = 1;
    public bool Active { get; set; } = true;
    [Timestamp] public byte[]? RowVersion { get; set; }
}

public record OperationalSettingsPage(int BranchId, GeneralPreferences General, IReadOnlyList<DocumentSeries> Series,
    IReadOnlyList<PosTerminal> Terminals, IReadOnlyList<PrintProfile> Printers);
