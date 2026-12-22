namespace Garage_spare_parts.Models;

public sealed class TransferProductOption
{
    public int Id {get;set;}
    public string Code {get;set;}="";
    public string Barcode {get;set;}="";
    public int? BrandId {get;set;}
    public string Brand {get;set;}="";
    public string PartNumber {get;set;}="";
    public string Unit {get;set;}="";
    public decimal Balance {get;set;}
    public decimal? CostValue {get;set;}
    public decimal SellingPrice {get;set;}
}
public sealed record TransferStore(int Id,string Code,string Name);
public sealed record TransferBrand(int Id,string Name);
public sealed record TransferEditorPage(StockInput Input,TransferStore From,
    IReadOnlyList<TransferStore> Destinations,IReadOnlyList<TransferProductOption> Items,
    string ExpectedNumber,DateTime PostingDate,bool BarcodeEnabled,bool CanViewCost,IReadOnlyList<TransferBrand> Brands);
public sealed class TransferPrintLine
{
    public string ItemCode {get;set;}="";
    public string Brand {get;set;}="";
    public string? BrandArabic {get;set;}
    public string PartNumber {get;set;}="";
    public string? ArabicPartNumber {get;set;}
    public string Unit {get;set;}="";
    public decimal Quantity {get;set;}
    public decimal? LineCost {get;set;}
    public decimal SellingPrice {get;set;}
}
