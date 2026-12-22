using Garage_spare_parts.Models;
using Microsoft.EntityFrameworkCore;

namespace Garage_spare_parts.Data;

public static class MobileSaleDetails
{
    public const int MaxUnits=100;
    public static readonly string Invalid= "Enter a unique 15-digit IMEI 1, optional IMEI 2 and warranty days for every phone (up to 100 phones per invoice).";
    public static string Message => UiText.Pick(Invalid,"أدخل IMEI 1 فريداً من ١٥ رقماً وIMEI 2 اختيارياً وأيام الضمان لكل هاتف (حتى ١٠٠ هاتف للفاتورة).");
    public static async Task<bool> ValidateAsync(AppDbContext db,IReadOnlyList<SaleLineInput> lines,CancellationToken ct)
    {
        var ids=lines.Select(l=>l.ProductId).Distinct().ToArray();
        var mobiles=await db.Products.AsNoTracking().Where(p=>ids.Contains(p.Id)&&p.ProductType==RetailProductType.Mobile).Select(p=>p.Id).ToListAsync(ct);
        var seen=new HashSet<string>(StringComparer.Ordinal);
        var count=0;
        foreach(var line in lines)
        {
            if(!mobiles.Contains(line.ProductId))
            {
                if(line.MobileUnits.Count!=0)return false;
                continue;
            }
            if(line.Quantity<1 || line.Quantity>MaxUnits || line.Quantity!=line.MobileUnits.Count || (count+=line.MobileUnits.Count)>MaxUnits)return false;
            foreach(var unit in line.MobileUnits)
            {
                unit.Imei1=unit.Imei1?.Trim();
                unit.Imei2=string.IsNullOrWhiteSpace(unit.Imei2)?null:unit.Imei2.Trim();
                if(!Valid(unit.Imei1) || !seen.Add(unit.Imei1!) ||
                    (unit.Imei2!=null && (!Valid(unit.Imei2)||!seen.Add(unit.Imei2))) ||
                    unit.WarrantyDays is not (>=0 and <=36500))return false;
            }
        }
        return true;
    }
    private static bool Valid(string? value)=>value is {Length:15} && value.All(char.IsAsciiDigit);
}
