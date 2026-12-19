using System.ComponentModel.DataAnnotations;

namespace Garage_spare_parts.Models;

public class BarcodeLabelInput
{
    [Range(1,int.MaxValue)] public int ProductId { get; set; }
    [Range(1,int.MaxValue)] public int ProfileId { get; set; }
    [Range(1,100)] public int Quantity { get; set; }=1;
    [Range(15,120)] public int WidthMm { get; set; }=50;
    [Range(10,100)] public int HeightMm { get; set; }=30;
    [Range(0,5)] public int MarginMm { get; set; }=1;
    public bool ShowCompany { get; set; }
    public bool ShowArabic { get; set; }
    public bool ShowPrice { get; set; }=true;
}

public record BarcodeLabelPage(Product Product,BarcodeLabelInput Input,IReadOnlyList<PrintProfile> Profiles);
