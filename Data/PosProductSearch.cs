using System.Text.RegularExpressions;
using Garage_spare_parts.Models;
using Microsoft.EntityFrameworkCore;

namespace Garage_spare_parts.Data;

internal static class PosProductSearch
{
    public const int MaxTerms=8;
    private static readonly Regex SeparateAh=new(@"([0-9])\s+ah\b",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
    private static readonly Regex Ah=new(@"^[0-9]+(?:[.,][0-9]+)?ah$",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);

    public static string[] Terms(string text) => SeparateAh.Replace(text,"$1ah")
        .Split((char[]?)null,StringSplitOptions.RemoveEmptyEntries)
        .Distinct(StringComparer.OrdinalIgnoreCase).ToArray();

    public static IQueryable<PosCatalogItem> Items(AppDbContext db,string query,string[] terms,bool arabic,int? brandId=null,int? categoryId=null,RetailProductType? productType=null)
    {
        var items=from product in db.Products.AsNoTracking()
                  join unit in db.Lookups.AsNoTracking() on product.UnitId equals unit.Id
                  join brand in db.Lookups.AsNoTracking().Where(x=>x.Kind==LookupKind.Brand) on product.BrandId equals (int?)brand.Id into brands
                  from brand in brands.DefaultIfEmpty()
                  where product.Active && unit.Active && unit.Kind==LookupKind.Unit
                     && (!brandId.HasValue || product.BrandId==brandId)
                     && (!categoryId.HasValue || product.CategoryId==categoryId)
                     && (!productType.HasValue || product.ProductType==productType)
                  select new PosCatalogItem
                  {
                      Id=product.Id,Code=product.Code,Barcode=product.Barcode,ImageUrl=product.ImageUrl,
                      EnglishName=product.Name,ArabicName=product.ArabicName,
                      OemNumber=product.OemNumber,AlternateNumber=product.AlternateNumber,
                      BrandName=brand==null?null:brand.Name,BrandArabic=brand==null?null:brand.ArabicName,
                      Name=arabic && product.ArabicName!=null && product.ArabicName!=""?product.ArabicName:product.Name,
                      Brand=brand==null?null:arabic && brand.ArabicName!=null && brand.ArabicName!=""?brand.ArabicName:brand.Name,
                      Unit=unit.Code,Rate=product.SellingPrice
                  };

        foreach(var input in terms)
        {
            var term=input;
            if(Ah.IsMatch(term))
            {
                var capacity=term.ToLowerInvariant();
                var start=capacity+"%";
                var afterSeparator="%[^0-9.,]"+capacity+"%";
                items=items.Where(x=>x.Barcode==query || x.Code==query || x.OemNumber==query || x.AlternateNumber==query ||
                    EF.Functions.Like(x.EnglishName.ToLower().Replace("  "," ").Replace("  "," ").Replace(" ah","ah"),start) ||
                    EF.Functions.Like(x.EnglishName.ToLower().Replace("  "," ").Replace("  "," ").Replace(" ah","ah"),afterSeparator) ||
                    (x.ArabicName!=null && (EF.Functions.Like(x.ArabicName.ToLower().Replace("  "," ").Replace("  "," ").Replace(" ah","ah"),start) ||
                    EF.Functions.Like(x.ArabicName.ToLower().Replace("  "," ").Replace("  "," ").Replace(" ah","ah"),afterSeparator))));
            }
            else
            {
                items=items.Where(x=>x.Barcode==query || x.Code==query || x.OemNumber==query || x.AlternateNumber==query ||
                    x.Code.StartsWith(term) || (x.Barcode!=null && x.Barcode.StartsWith(term)) ||
                    (x.OemNumber!=null && x.OemNumber.StartsWith(term)) || (x.AlternateNumber!=null && x.AlternateNumber.StartsWith(term)) ||
                    x.EnglishName.Contains(term) || (x.ArabicName!=null && x.ArabicName.Contains(term)) ||
                    (x.BrandName!=null && x.BrandName.Contains(term)) || (x.BrandArabic!=null && x.BrandArabic.Contains(term)));
            }
        }
        return items;
    }

    public static IOrderedQueryable<PosCatalogItem> Order(IQueryable<PosCatalogItem> items,string query,string[] terms)
    {
        if(terms.Length==0) return items.OrderBy(x=>x.Name).ThenBy(x=>x.Id);
        var model=terms.FirstOrDefault(x=>!Ah.IsMatch(x) && x.Any(char.IsAsciiDigit) && x.Any(char.IsAsciiLetter)) ?? query;
        var literal=model.Replace("~","~~").Replace("%","~%").Replace("_","~_").Replace("[","~[");
        const string boundary="[^0-9A-Za-z]";
        var start=literal+boundary+"%";
        var middle="%"+boundary+literal+boundary+"%";
        var end="%"+boundary+literal;
        return items.OrderBy(x=>x.Barcode==query?0:
            x.Code==query || x.OemNumber==query || x.AlternateNumber==query?1:
            (x.Code==model || x.OemNumber==model || x.AlternateNumber==model)?2:
            (x.EnglishName==model || x.ArabicName==model || EF.Functions.Like(x.EnglishName,start,"~") ||
            EF.Functions.Like(x.EnglishName,middle,"~") || EF.Functions.Like(x.EnglishName,end,"~") ||
            (x.ArabicName!=null && (EF.Functions.Like(x.ArabicName,start,"~") || EF.Functions.Like(x.ArabicName,middle,"~") ||
            EF.Functions.Like(x.ArabicName,end,"~"))))?3:4).ThenBy(x=>x.Name).ThenBy(x=>x.Id);
    }
}

internal sealed class PosCatalogItem
{
    public int Id { get; init; }
    public string Code { get; init; }="";
    public string? Barcode { get; init; }
    public string? ImageUrl { get; init; }
    public string EnglishName { get; init; }="";
    public string? ArabicName { get; init; }
    public string Name { get; init; }="";
    public string? OemNumber { get; init; }
    public string? AlternateNumber { get; init; }
    public string? BrandName { get; init; }
    public string? BrandArabic { get; init; }
    public string? Brand { get; init; }
    public string Unit { get; init; }="";
    public decimal Rate { get; init; }
}
