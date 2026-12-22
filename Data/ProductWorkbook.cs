using System.Globalization;
using System.IO.Compression;
using ClosedXML.Excel;
using Garage_spare_parts.Models;
namespace Garage_spare_parts.Data;

public static class ProductWorkbook
{
 public static readonly string[] Headers=["Code","ProductType","ItemName","ArabicName","ModelNumber","RamGb","StorageGb","Color","BrandCode","CategoryCode","SubcategoryCode","UnitCode","Barcode","BarcodeFormat","PurchasePrice","SellingPrice","WarrantyDays","MinimumStock","MaximumStock","SupplierCode","OriginCountry","Description"];
 private static readonly string[] LegacyHeaders=["Code","Name","ArabicName","Barcode","BarcodeFormat","OemNumber","AlternateNumber","CategoryCode","SubcategoryCode","BrandCode","UnitCode","SupplierCode","PurchasePrice","SellingPrice","MinimumStock","MaximumStock","VehicleCompatibility","OriginCountry","Description"];
 public static byte[] Template()
 {
  using var book=new XLWorkbook();var sheet=book.AddWorksheet("Products");
  for(int i=0;i<Headers.Length;i++){
   sheet.Cell(1,i+1).Value=Headers[i];sheet.Column(i+1).Width=22;
   sheet.Column(i+1).Style.NumberFormat.Format=Headers[i] is "PurchasePrice" or "SellingPrice" or "MinimumStock" or "MaximumStock"?"0.000":
    Headers[i] is "RamGb" or "StorageGb" or "WarrantyDays"?"0":"@";
  }
  sheet.Row(1).Style.Font.Bold=true;sheet.SheetView.FreezeRows(1);
  using var ms=new MemoryStream();book.SaveAs(ms);return ms.ToArray();
 }
 public static List<ImportProduct> Read(Stream source,BarcodeFormat defaultFormat,List<string> errors)
 {
  using var buffer=new MemoryStream();source.CopyTo(buffer);
  if(buffer.Length>4*1024*1024)throw new InvalidDataException("File too large.");
  buffer.Position=0;
  using(var zip=new ZipArchive(buffer,ZipArchiveMode.Read,true)){
   if(zip.Entries.Count>200 || zip.Entries.Sum(x=>x.Length)>24*1024*1024)throw new InvalidDataException("Workbook too large.");
  }
  buffer.Position=0;using var book=new XLWorkbook(buffer);
  if(book.Worksheets.Count!=1)throw new InvalidDataException("Use the single-sheet template.");
  var sheet=book.Worksheet(1);
  var columns=sheet.LastColumnUsed()?.ColumnNumber()??0;
  if((sheet.LastRowUsed()?.RowNumber()??0)>1001 || columns>Headers.Length)throw new InvalidDataException("Maximum 1000 products; keep template columns.");
  var legacy=columns is >=17 and <=19 && sheet.Cell(1,2).GetString()=="Name";
  var header=legacy?LegacyHeaders.Take(columns).ToArray():Headers;
  if(columns!=header.Length)throw new InvalidDataException("Template headings do not match.");
  for(int i=0;i<header.Length;i++)if(sheet.Cell(1,i+1).HasFormula || sheet.Cell(1,i+1).GetString()!=header[i])throw new InvalidDataException("Template headings do not match.");
  var mapping=header.Select((name,index)=>(name,index:index+1)).ToDictionary(x=>x.name,x=>x.index,StringComparer.Ordinal);
  var result=new List<ImportProduct>();
  for(int row=2;row<=(sheet.LastRowUsed()?.RowNumber()??1);row++){
   if(Enumerable.Range(1,header.Length).All(col=>sheet.Cell(row,col).IsEmpty()))continue;
   try {
    string? T(string name){
        if(!mapping.TryGetValue(name,out var col))return null;
        var c=sheet.Cell(row,col);if(c.HasFormula)throw new FormatException("Formulas are not allowed.");if(c.IsEmpty())return null;
        if(c.DataType!=XLDataType.Text)throw new FormatException(name+" must be text (preserve leading zeros).");
        return string.IsNullOrWhiteSpace(c.GetString())?null:c.GetString().Trim();
    }
    decimal? N(string name,bool optional=false){
        if(!mapping.TryGetValue(name,out var col))return optional?null:throw new FormatException(name+" is required.");
        var c=sheet.Cell(row,col);if(c.HasFormula)throw new FormatException("Formulas are not allowed.");
        if(c.IsEmpty())return optional?null:throw new FormatException(name+" is required.");
        if(!decimal.TryParse(c.GetString(),NumberStyles.AllowDecimalPoint|NumberStyles.AllowLeadingSign,CultureInfo.InvariantCulture,out var n)||n<0||n>999999999999999.999m)throw new FormatException("Invalid "+name);
        return name=="SellingPrice"?decimal.Truncate(n*1000m)/1000m:n;
    }
    int? I(string name){var n=N(name,true);if(!n.HasValue)return null;if(n.Value!=decimal.Truncate(n.Value)||n.Value>int.MaxValue)throw new FormatException(name+" must be a whole number.");return (int)n.Value;}
    var type=legacy?RetailProductType.Accessory:T("ProductType")?.ToUpperInvariant() switch {
        "MOBILE"=>RetailProductType.Mobile,"ACCESSORY" or "ACCESSORIES"=>RetailProductType.Accessory,_=>throw new FormatException("ProductType must be Mobile or Accessories.")};
    var fmt=T("BarcodeFormat")?.ToUpperInvariant() switch {null=>defaultFormat,"CODE128"=>BarcodeFormat.Code128,"EAN13"=>BarcodeFormat.Ean13,_=>throw new FormatException("BarcodeFormat must be CODE128 or EAN13.")};
    var p=new Product{Code=T("Code")?.ToUpperInvariant()??"",ProductType=type,Name=T(legacy?"Name":"ItemName")??"",
        ArabicName=T("ArabicName"),ModelName=T("ModelNumber"),RamGb=I("RamGb"),StorageGb=I("StorageGb"),Color=T("Color"),
        Barcode=T("Barcode")??BarcodeNumbers.Generate(fmt),BarcodeFormat=fmt,
        PurchasePrice=N("PurchasePrice")!.Value,SellingPrice=N("SellingPrice")!.Value,MinimumStock=N("MinimumStock",true)??0,MaximumStock=N("MaximumStock",true),
        WarrantyDays=I("WarrantyDays"),OriginCountry=T("OriginCountry"),Description=T("Description"),Active=true};
    if(type==RetailProductType.Accessory && (p.ModelName!=null||p.RamGb.HasValue||p.StorageGb.HasValue||p.Color!=null))
        throw new FormatException("Leave mobile-only columns blank for accessories.");
    if(p.Description?.Length>500)throw new FormatException("Description must be at most 500 characters.");
    if(!BarcodeNumbers.Valid(p.Barcode!,fmt))throw new FormatException("Invalid barcode.");
    var category=T("CategoryCode")??throw new FormatException("CategoryCode is required.");
    result.Add(new(row,p,category,T("UnitCode")??"",T("SubcategoryCode"),T("BrandCode"),T("SupplierCode")));
   }catch(FormatException e){errors.Add($"Row {row}: {e.Message}");}
  }
  if(result.Count==0 && errors.Count==0)errors.Add("No product rows.");
  return result;
 }
}
