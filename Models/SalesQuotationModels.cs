using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace Garage_spare_parts.Models;

public sealed class SalesQuotationInput
{
    public int Id { get; set; }
    public int? RevisionOfId { get; set; }
    [BindRequired] public Guid Token { get; set; }
    public string? Version { get; set; }
    [Range(1,int.MaxValue)] public int CustomerId { get; set; }
    public int? VehicleId { get; set; }
    [BindRequired] public DateOnly DocumentDate { get; set; }
    [BindRequired] public DateOnly ValidUntil { get; set; }
    [StringLength(500)] public string? Note { get; set; }
    [StringLength(500)] public string? Terms { get; set; }
    [Range(typeof(decimal),"0","999999999999")] public decimal QuoteDiscount { get; set; }
    public List<SalesQuotationLineInput> Lines { get; set; } = [];
}
public sealed class SalesQuotationLineInput
{
    [Range(1,int.MaxValue)] public int ProductId { get; set; }
    [Range(typeof(decimal),"0.001","999999999")] public decimal Quantity { get; set; } = 1;
    [Range(typeof(decimal),"0","999999999")] public decimal Rate { get; set; }
    [Range(typeof(decimal),"0","999999999999")] public decimal Discount { get; set; }
    public int? TaxId { get; set; }
}
public sealed class SalesQuotationRow
{
    public int Id { get; set; }
    public int CustomerId { get; set; }
    public int? RevisionOfId { get; set; }
    public string? RevisionOfNumber { get; set; }
    public int? SuccessorId { get; set; }
    public int? VehicleId { get; set; }
    public string Number { get; set; } = "";
    public int Status { get; set; }
    public DateOnly DocumentDate { get; set; }
    public DateOnly ValidUntil { get; set; }
    public string CustomerCode { get; set; } = "";
    public string CustomerName { get; set; } = "";
    public string? Mobile { get; set; }
    public string? Email { get; set; }
    public string? Address { get; set; }
    public string? VehicleNumber { get; set; }
    public string? Note { get; set; }
    public string? Terms { get; set; }
    public string? ApprovalNote { get; set; }
    public byte[] RowVersion { get; set; } = [];
    public bool CustomerApproved { get; set; }
    public int? InvoiceId { get; set; }
    public string? InvoiceNumber { get; set; }
    public DateTime? ConvertedUtc { get; set; }
    [NotMapped] public QuotationStatus EffectiveStatus => InvoiceId.HasValue ? QuotationStatus.Converted :
        (Status is 0 or 1 or 2) && ValidUntil < DateOnly.FromDateTime(DateTime.UtcNow.AddHours(3)) ? QuotationStatus.Expired : (QuotationStatus)Status;
}
public sealed class SalesQuotationLineRow
{
    public int ProductId { get; set; }
    public string ProductCode { get; set; } = "";
    public string? Barcode { get; set; }
    public string ProductName { get; set; } = "";
    public string? ArabicName { get; set; }
    public string UnitCode { get; set; } = "";
    public decimal Quantity { get; set; }
    public decimal Rate { get; set; }
    public decimal Discount { get; set; }
    public decimal QuoteDiscount { get; set; }
    public int? TaxId { get; set; }
    public decimal NetAmount { get; set; }
    public decimal TaxAmount { get; set; }
    [NotMapped] public decimal Total => NetAmount+TaxAmount;
    [NotMapped] public decimal Gross => decimal.Round(Quantity*Rate,3,MidpointRounding.AwayFromZero);
}
public sealed record SalesQuotationList(string Search,int Page,bool HasNext,IReadOnlyList<SalesQuotationRow> Rows,int? CustomerId=null);
public sealed record SalesQuotationDetail(SalesQuotationRow Header,IReadOnlyList<SalesQuotationLineRow> Lines);
public sealed record SalesQuotationLineEditor(string Index,SalesQuotationLineInput Line,IReadOnlyList<LookupItem> Taxes,bool CanDiscount);
public static class SalesQuotationText
{
    public static string Status(QuotationStatus status)=>status switch
    {
        QuotationStatus.Draft=>UiText.Pick("Draft","مسودة"), QuotationStatus.Sent=>UiText.Pick("Sent","مرسل"),
        QuotationStatus.Approved=>UiText.Pick("Approved","معتمد"), QuotationStatus.Rejected=>UiText.Pick("Rejected","مرفوض"),
        QuotationStatus.Expired=>UiText.Pick("Expired","منتهي الصلاحية"), QuotationStatus.Converted=>UiText.Pick("Converted","محول"), QuotationStatus.Cancelled=>UiText.Pick("Cancelled","ملغى"), _=>"-"
    };
}

public sealed class QuotationConversionInput
{
    public List<SaleLineInput> MobileLines { get; set; }=[];
    [Range(1,int.MaxValue)] public int Id { get; set; }
    [BindRequired] public Guid Token { get; set; }
    [Range(1,int.MaxValue)] public int TerminalId { get; set; }
    [Range(typeof(decimal),"0.001","999999999999999.999")] public decimal ConfirmedTotal { get; set; }
    public List<SalePaymentInput> Payments { get; set; } = [];
}
public sealed record QuotationConversionEditor(SalesQuotationDetail Quotation,QuotationConversionInput Input,
    IReadOnlyList<PosTerminal> Terminals,IReadOnlyList<LookupItem> PaymentTypes,BusinessSettings Settings);
