namespace Garage_spare_parts.Models;
public sealed record PriceCheckerPage(string? Query,int Page,bool HasNext,IReadOnlyList<Product> Rows);
public sealed record ImportProduct(int Row,Product Item,string Category,string Unit,string? Subcategory,string? Brand,string? Supplier);
public sealed record BulkProductPage(IReadOnlyList<string> Errors,int Created=0);
