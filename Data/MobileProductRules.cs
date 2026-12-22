using Garage_spare_parts.Models;
using System.Globalization;

namespace Garage_spare_parts.Data;

public static class MobileProductRules
{
    public static bool IsPiece(string? code,string? name)=>
        string.Equals(code?.Trim(),"PCS",StringComparison.OrdinalIgnoreCase) ||
        (name?.Trim().ToUpperInvariant() is "PCS" or "PIECE" or "PIECES");

    public static IReadOnlyList<(string Field,string Error)> Prepare(Product p)
    {
        var errors=new List<(string,string)>();
        string? Trim(string? value)=>string.IsNullOrWhiteSpace(value)?null:value.Trim();
        if(!Enum.IsDefined(p.ProductType))
        {
            errors.Add((nameof(p.ProductType),"Select Mobile or Accessories."));
            return errors;
        }
        if(p.ProductType==RetailProductType.Accessory)
        {
            p.ModelName=p.Color=null;p.RamGb=p.StorageGb=null;
            p.Name=p.Name?.Trim()??"";
            if(p.Name.Length==0)errors.Add((nameof(p.Name),"Enter the item name."));
            return errors;
        }
        p.ModelName=Trim(p.ModelName);p.Color=Trim(p.Color);
        if(p.ModelName==null || p.ModelName.Length>80)errors.Add((nameof(p.ModelName),"Enter a model of up to 80 characters."));
        if(p.BrandId is null or <=0)errors.Add((nameof(p.BrandId),"Select the mobile brand."));
        if(p.RamGb is <1 or >128)errors.Add((nameof(p.RamGb),"RAM must be 1–128 GB."));
        if(p.StorageGb is <1 or >16384)errors.Add((nameof(p.StorageGb),"Storage must be 1–16384 GB."));
        if(p.Color?.Length>40)errors.Add((nameof(p.Color),"Color must be at most 40 characters."));
        var parts=new List<string>{p.ModelName??""};
        if(p.RamGb.HasValue)parts.Add(p.RamGb.Value.ToString(CultureInfo.InvariantCulture)+"GB RAM");
        if(p.StorageGb.HasValue)parts.Add(p.StorageGb.Value.ToString(CultureInfo.InvariantCulture)+"GB");
        if(p.Color!=null)parts.Add(p.Color);
        p.Name=string.Join(" · ",parts);
        // Device model/variant names are identifiers, not translated automotive part descriptions.
        p.ArabicName=p.Name;
        if(p.Name.Length>150)errors.Add((nameof(p.ModelName),"Shorten the model or color."));
        return errors;
    }
    public static bool SameIdentity(Product a,Product b)=>
        a.ProductType==b.ProductType && (a.ProductType!=RetailProductType.Mobile ||
        a.BrandId==b.BrandId && string.Equals(a.ModelName,b.ModelName,StringComparison.OrdinalIgnoreCase) &&
        a.RamGb==b.RamGb && a.StorageGb==b.StorageGb && string.Equals(a.Color,b.Color,StringComparison.OrdinalIgnoreCase));
}
