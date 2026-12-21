using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace Garage_spare_parts.Models;

public enum PurchaseKind { Quotation = 1, Order = 2 }
public static class PurchaseText
{
    public static string Kind(PurchaseKind kind) => kind == PurchaseKind.Quotation
        ? UiText.Pick("Purchase quotation","عرض سعر شراء") : UiText.Pick("Purchase order","أمر شراء");
    public static string Status(int status, bool converted = false) => converted
        ? UiText.Pick("Converted","تم التحويل") : status == 1 ? UiText.Pick("Approved","معتمد") : UiText.Pick("Draft","مسودة");
}

public class PurchaseInput
{
    public int Id { get; set; }
    [BindRequired] public PurchaseKind Kind { get; set; }
    [BindRequired] public Guid Token { get; set; }
    public string? Version { get; set; }
    [Range(1,int.MaxValue)] public int SupplierId { get; set; }
    [BindRequired] public DateOnly DocumentDate { get; set; }
    [Range(1,int.MaxValue)] public int? DirectStoreId { get; set; }
    public DateOnly? DirectDueDate { get; set; }
    [Range(typeof(decimal),"0.001","999999999999999.999")] public decimal? DirectTotal { get; set; }
    public DateOnly? ValidUntil { get; set; }
    [StringLength(100)] public string? SupplierReference { get; set; }
    [StringLength(100)] public string? PaymentTerms { get; set; }
    [StringLength(500)] public string? Note { get; set; }
    public List<PurchaseLineInput> Lines { get; set; } = [];
}
public class PurchaseLineInput
{
    [Range(1,int.MaxValue)] public int ProductId { get; set; }
    [Range(typeof(decimal),"0.001","999999999")] public decimal Quantity { get; set; }
    [Range(typeof(decimal),"0","999999999")] public decimal Rate { get; set; }
    [Range(typeof(decimal),"0","999999999999")] public decimal Discount { get; set; }
    public int? TaxId { get; set; }
}
public class PurchaseRow
{
    public int Id { get; set; }
    public PurchaseKind Kind { get; set; }
    public string Number { get; set; } = "";
    public int Status { get; set; }
    public int SupplierId { get; set; }
    public string SupplierName { get; set; } = "";
    public DateOnly DocumentDate { get; set; }
    public DateOnly? ValidUntil { get; set; }
    public int? QuoteId { get; set; }
    public bool Converted { get; set; }
    public int? ConvertedOrderId { get; set; }
    public int ReceiptState { get; set; }
    public string DisplayStatus() => Kind==PurchaseKind.Order && Status==1 && ReceiptState>0
        ? ReceiptState==2 ? UiText.Pick("Fully received","تم الاستلام بالكامل") : UiText.Pick("Partially received","تم الاستلام جزئياً")
        : PurchaseText.Status(Status,Converted);
    public string? SupplierReference { get; set; }
    public string? PaymentTerms { get; set; }
    public string? Note { get; set; }
    public decimal Total { get; set; }
    public byte[] RowVersion { get; set; } = [];
}
public class PurchaseLineRow
{
    public int ProductId { get; set; }
    public string? Barcode { get; set; }
    public decimal Received { get; set; }
    public string ProductCode { get; set; } = "";
    public string ProductName { get; set; } = "";
    public string UnitCode { get; set; } = "";
    public decimal Quantity { get; set; }
    public decimal Rate { get; set; }
    public decimal Discount { get; set; }
    public int? TaxId { get; set; }
    public decimal TaxRate { get; set; }
    public decimal NetAmount { get; set; }
    public decimal TaxAmount { get; set; }
    public decimal Total { get; set; }
}
public record PurchaseList(PurchaseKind Kind, string Search, int? SupplierId, int? ProductId, int Page, bool HasNext, IReadOnlyList<PurchaseRow> Rows);
public record PurchaseDetail(PurchaseRow Document, IReadOnlyList<PurchaseLineRow> Lines, bool CanEdit, bool CanApprove, bool CanConvert);

public record PurchaseLineEditor(string Index, PurchaseLineInput Line, bool Vat, bool Direct=false, IReadOnlyList<LookupItem>? Taxes=null);

public class ReceiptInput
{
    [Range(1,int.MaxValue)] public int OrderId { get; set; }
    [BindRequired] public Guid Token { get; set; }
    [StringLength(100)] public string? SupplierReference { get; set; }
    [StringLength(250)] public string? Note { get; set; }
    public List<ReceiptLineInput> Lines { get; set; } = [];
}
public class ReceiptLineInput
{
    [Range(1,int.MaxValue)] public int OrderLineId { get; set; }
    [Range(typeof(decimal),"0","999999999")] public decimal Quantity { get; set; }
    [System.Text.Json.Serialization.JsonIgnore] public decimal? NewSellingPrice {get;set;}
    [System.Text.Json.Serialization.JsonIgnore] public decimal? ExpectedSellingPrice {get;set;}
}
public class ReceiptOrderLine
{
    public int OrderLineId { get; set; }
    public int ProductId { get; set; }
    public decimal SellingPrice { get; set; }
    public decimal PurchaseRate { get; set; }
    public string ProductCode { get; set; } = "";
    public string ProductName { get; set; } = "";
    public string UnitCode { get; set; } = "";
    public decimal Ordered { get; set; }
    public decimal Received { get; set; }
    public decimal Remaining { get; set; }
}
public record ReceiptEditor(PurchaseRow Order, ReceiptInput Input, IReadOnlyList<ReceiptOrderLine> Rows);
public class ReceiptRow
{
    public int Id { get; set; }
    public int OrderId { get; set; }
    public int? InvoiceId { get; set; }
    public string? InvoiceNumber { get; set; }
    public string Number { get; set; } = "";
    public string OrderNumber { get; set; } = "";
    public string SupplierName { get; set; } = "";
    public string? SupplierReference { get; set; }
    public string? Note { get; set; }
    public bool InventoryEnabled { get; set; }
    public int? StockVoucherId { get; set; }
    public string? StockNumber { get; set; }
    public string? UserName { get; set; }
    public DateTime PostedUtc { get; set; }
}
public class ReceiptLineRow
{
    public string ProductCode { get; set; } = "";
    public string ProductName { get; set; } = "";
    public string UnitCode { get; set; } = "";
    public decimal Quantity { get; set; }
}
public record ReceiptList(string Search,int? OrderId,int Page,bool HasNext,IReadOnlyList<ReceiptRow> Rows)
{
    public bool UninvoicedOnly { get; init; }
}
public record ReceiptDetail(ReceiptRow Receipt,IReadOnlyList<ReceiptLineRow> Lines);
