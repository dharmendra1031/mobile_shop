using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace Garage_spare_parts.Models;

public enum StockKind { Opening=1, In=2, Out=3, AdjustmentIn=4, AdjustmentOut=5, Damage=6, Transfer=7, Reversal=8 }

public static class StockText
{
    public static IReadOnlyList<StockKind> OutgoingKinds { get; } = Array.AsReadOnly(new[] { StockKind.Out, StockKind.AdjustmentOut, StockKind.Damage, StockKind.Transfer, StockKind.Reversal });

    public static string Name(StockKind kind) => kind switch
    {
        StockKind.Opening => UiText.Pick("Opening stock", "رصيد افتتاحي"),
        StockKind.In => UiText.Pick("Stock in", "إدخال مخزون"),
        StockKind.Out => UiText.Pick("Stock out", "إخراج مخزون"),
        StockKind.AdjustmentIn => UiText.Pick("Adjustment increase", "تسوية زيادة"),
        StockKind.AdjustmentOut => UiText.Pick("Adjustment decrease", "تسوية نقص"),
        StockKind.Damage => UiText.Pick("Damaged stock", "مخزون تالف"),
        StockKind.Transfer => UiText.Pick("Stock transfer", "تحويل مخزون"),
        StockKind.Reversal => UiText.Pick("Reversal", "عكس حركة"),
        _ => ""
    };
}

public class StockInput
{
    public StockKind Kind { get; set; } = StockKind.Opening;
    public int? DestinationId { get; set; }
    [BindRequired] public Guid Token { get; set; }
    [Required(ErrorMessage="{0} is required."), StringLength(250, ErrorMessage="{0} must be at most {1} characters.")] public string Note { get; set; } = "";
    public List<StockLineInput> Lines { get; set; } = [];
}
public class StockLineInput
{
    [Range(1,int.MaxValue,ErrorMessage="{0} must be between {1} and {2}.")] public int ProductId { get; set; }
    [Range(typeof(decimal),"0.001","999999999999999.999",ErrorMessage="{0} must be between {1} and {2}.")] public decimal Quantity { get; set; }
    [Range(typeof(decimal),"0","999999999999999.999")] public decimal? CostAmount {get;set;}
    [System.Text.Json.Serialization.JsonIgnore, Range(typeof(decimal),"0","999999999999999.999")]
    public decimal? UnitCost {get;set;}
    [System.Text.Json.Serialization.JsonIgnore] public decimal? NewSellingPrice {get;set;}
    [System.Text.Json.Serialization.JsonIgnore] public decimal? ExpectedSellingPrice {get;set;}

    // Form-only unit cost; SQL posting continues to receive the existing total CostAmount.
    public bool CalculateCostAmount()
    {
        if(!UnitCost.HasValue) return true; // Preserve unknown and existing total-only callers.
        const decimal max=999999999999999.999m;
        var unit=UnitCost.Value;
        if(unit<0 || unit>max || unit!=decimal.Round(unit,3) || Quantity<=0 || Quantity>max || Quantity!=decimal.Round(Quantity,3)) return false;
        try
        {
            var total=decimal.Round(Quantity*unit,3,MidpointRounding.AwayFromZero);
            if(total>max) return false;
            CostAmount=total;
            return true;
        }
        catch(OverflowException){return false;}
    }
}
public class StockProductOption
{
    public int Id { get; set; }
    public string Code { get; set; } = "";
    public string Barcode { get; set; } = "";
    public string Name { get; set; } = "";
    public string Unit { get; set; } = "";
    public decimal PurchasePrice { get; set; }
    public decimal SellingPrice { get; set; }
    public decimal CurrentQuantity { get; set; }
}
public class StockBalanceRow
{
    public string Barcode { get; set; } = "";
    public int ProductId { get; set; }
    public string Code { get; set; } = "";
    public string Name { get; set; } = "";
    public string Unit { get; set; } = "";
    public decimal Quantity { get; set; }
    public decimal MinimumStock { get; set; }
    public decimal? MaximumStock { get; set; }
}
public class StockVoucherRow
{
    public int Id { get; set; }
    public int BranchId { get; set; }
    public string BranchName { get; set; } = "";
    public string? DestinationName { get; set; }
    public StockKind Kind { get; set; }
    public string Number { get; set; } = "";
    public DateTime PostedUtc { get; set; }
    public string Note { get; set; } = "";
    public int? OriginalId { get; set; }
    public bool Reversed { get; set; }
    public bool HasReversals { get; set; }
    [System.ComponentModel.DataAnnotations.Schema.NotMapped]
    public string StatusLabel => Reversed ? UiText.Pick("Fully reversed","معكوس بالكامل") :
        HasReversals ? UiText.Pick("Partially reversed","معكوس جزئياً") : UiText.Pick("Posted","مرحل");
    public bool ReceiptLinked { get; set; }
    public string? UserName { get; set; }
    public bool HasOutgoing { get; set; }
    public StockKind? OriginalKind { get; set; }
    public string? OriginalNumber { get; set; }
    public int SourceCode { get; set; }
    public string? SourceReference { get; set; }
    [System.ComponentModel.DataAnnotations.Schema.NotMapped]
    public string SourceLabel => SourceCode switch
    {
        1 => UiText.Pick("Sales invoice", "فاتورة بيع"),
        2 => UiText.Pick("Goods receipt", "استلام بضاعة"),
        3 => UiText.Pick("Sales return", "مرتجع بيع"),
        4 => UiText.Pick("Purchase return", "مرتجع شراء"),
        5 => UiText.Pick("Job card parts issue", "صرف قطع لأمر عمل"),
        6 => UiText.Pick("Job card parts return / reversal", "إرجاع أو عكس قطع أمر عمل"),
        7 => UiText.Pick("Warranty replacement", "استبدال ضمان"),
        8 => UiText.Pick("Warranty reversal", "عكس الضمان"),
        9 => OriginalKind.HasValue ? StockText.Name(OriginalKind.Value)+" — "+StockText.Name(StockKind.Reversal) : StockText.Name(StockKind.Reversal),
        _ => UiText.Pick("Unlinked", "غير مرتبط")+" — "+StockText.Name(Kind)
    };
}
public class StockMovementRow
{
    public long Id { get; set; }
    public int VoucherId { get; set; }
    public string Number { get; set; } = "";
    public StockKind Kind { get; set; }
    public DateTime PostedUtc { get; set; }
    public string Code { get; set; } = "";
    public string Name { get; set; } = "";
    public string Unit { get; set; } = "";
    public decimal Quantity { get; set; }
    public decimal? RunningQuantity { get; set; }
}
public record StockFilter(int? Branch = null, int? Product = null, DateOnly? From = null, DateOnly? To = null, string? Status = null, StockKind? Kind = null, StockKind? OutgoingKind = null);
public record StockPager(int Page, bool HasNext, string Search, StockFilter? Filter = null);
public record StockPage<T>(IReadOnlyList<T> Rows, string Search, int Page, bool HasNext, StockFilter? Filter = null)
{
    public StockPager Pager => new(Page,HasNext,Search,Filter);
    public StockLedgerSummary? LedgerSummary { get; init; }
}
public sealed class StockLedgerAmounts
{
    public decimal Opening {get;set;}
    public decimal QuantityIn {get;set;}
    public decimal QuantityOut {get;set;}
}
public sealed record StockLedgerSummary(string Product,string Unit,decimal Opening,decimal QuantityIn,decimal QuantityOut)
{
    public decimal Closing => Opening+QuantityIn-QuantityOut;
}
public class StockReverseLineInput
{
    public int ProductId { get; set; }
    public decimal Quantity { get; set; }
}
public class StockReverseLine
{
    public int ProductId { get; set; }
    public string Code { get; set; } = "";
    public string Name { get; set; } = "";
    public string Unit { get; set; } = "";
    public decimal OriginalQuantity { get; set; }
    public decimal ReversedQuantity { get; set; }
    public decimal RemainingQuantity { get; set; }
}
public class StockReverseReference
{
    public int Id { get; set; }
    public string Number { get; set; } = "";
}
public record StockDetail(StockVoucherRow Voucher, IReadOnlyList<StockMovementRow> Movements, bool CanReverse, bool CanPrint = false, int? Branch = null,
    IReadOnlyList<StockReverseLine>? ReverseLines = null, IReadOnlyList<StockReverseReference>? ReversalHistory = null);
