namespace Garage_spare_parts.Models;

// Immutable input for printing a persisted quotation snapshot, not a posting or pricing model.
public enum QuotationStatus { Draft, Sent, Approved, Rejected, Expired, Converted, Cancelled }

public sealed record QuotationPrintLine(string Code,string Barcode,string Description,string Unit,
    decimal Quantity,decimal Rate,decimal Discount,decimal Tax,decimal Total);

public sealed record QuotationPrintSnapshot(string Number,DateOnly Date,DateOnly ValidUntil,
    string CustomerCode,string CustomerName,string? Mobile,string? Email,string? Address,string? Vehicle,
    QuotationStatus Status,string? Approval,string? Notes,string? Terms,
    decimal Subtotal,decimal LineDiscount,decimal QuotationDiscount,decimal Taxable,decimal TaxAmount,decimal GrandTotal,
    IReadOnlyList<QuotationPrintLine> Lines);
