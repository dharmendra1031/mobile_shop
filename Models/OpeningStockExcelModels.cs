namespace Garage_spare_parts.Models;

public sealed record OpeningStockExcelRow(int Number, string Code, decimal Quantity, decimal? UnitCost);
public sealed record OpeningStockPreviewRow(int ProductId, string Code, string Product, string Unit, decimal Quantity, decimal? UnitCost);
public sealed record OpeningStockExcelPage(int BranchId, Guid Token,
    IReadOnlyList<OpeningStockPreviewRow> Rows, IReadOnlyList<string> Errors);
