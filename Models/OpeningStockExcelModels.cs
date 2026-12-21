namespace Garage_spare_parts.Models;

public sealed record OpeningStockCatalogRow(string Brand, string PartNumber);
public sealed record OpeningStockExcelRow(int Number, string Code, decimal Quantity, decimal? UnitCost,
    string Brand = "", string PartNumber = "", decimal? SellingPrice = null);
public sealed record OpeningStockPreviewRow(int ProductId, string Code, string Product, string Unit, decimal Quantity, decimal? UnitCost,
    string Brand = "", decimal? SellingPrice = null, decimal? ExpectedSellingPrice = null)
{
    public decimal? CostAmount => UnitCost.HasValue ? decimal.Round(Quantity*UnitCost.Value,3,MidpointRounding.AwayFromZero) : null;
}
public sealed record OpeningStockExcelPage(int BranchId, Guid Token,
    IReadOnlyList<OpeningStockPreviewRow> Rows, IReadOnlyList<string> Errors);

public sealed class OpeningStockValueRow
{
    public int VoucherId { get; set; }
    public string Number { get; set; } = "";
    public DateTime PostedUtc { get; set; }
    public string Brand { get; set; } = "";
    public string PartNumber { get; set; } = "";
    public string Unit { get; set; } = "";
    public decimal Quantity { get; set; }
    public decimal? OpeningValue { get; set; }
    [System.ComponentModel.DataAnnotations.Schema.NotMapped]
    public decimal? PostedUnitCost => OpeningValue.HasValue && Quantity>0 ? decimal.Round(OpeningValue.Value/Quantity,3,MidpointRounding.AwayFromZero) : null;
    public decimal ReversedQuantity { get; set; }
    public decimal? ReversedValue { get; set; }
    [System.ComponentModel.DataAnnotations.Schema.NotMapped]
    public decimal EffectiveQuantity => Quantity-ReversedQuantity;
    [System.ComponentModel.DataAnnotations.Schema.NotMapped]
    public decimal? EffectiveValue => EffectiveQuantity==0 ? 0m :
        OpeningValue.HasValue && ReversedValue.HasValue ? OpeningValue.Value-ReversedValue.Value : null;
}
