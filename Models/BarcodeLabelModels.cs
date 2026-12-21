using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace Garage_spare_parts.Models;

public class BarcodeLabelInput
{
    [Range(1,int.MaxValue)] public int ProductId { get; set; }
    [Range(1,100)] public int Quantity { get; set; }=1;
    [BindNever, Range(15,120)] public int WidthMm { get; set; }=60;
    [BindNever, Range(10,100)] public int HeightMm { get; set; }=45;
    [BindNever, Range(0,5)] public int MarginMm { get; set; }=1;
    [BindNever] public bool ShowCompany { get; set; }
    [BindNever] public bool ShowArabic { get; set; }
    [BindNever] public bool ShowPrice { get; set; }=true;
}

public sealed record BarcodeLabelSize(int WidthMm,int HeightMm,int MarginMm,int MinimumWidthMm,int MinimumHeightMm)
{
    public bool Fits => WidthMm is >=15 and <=120 && HeightMm is >=10 and <=100 &&
        WidthMm>=MinimumWidthMm && HeightMm>=MinimumHeightMm;
}

public record BarcodeLabelPage(Product Product,BarcodeLabelInput Input,BarcodeLabelSize Size);
