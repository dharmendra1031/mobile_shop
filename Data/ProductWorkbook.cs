using System.Globalization;
using System.IO.Compression;
using ClosedXML.Excel;
using Garage_spare_parts.Models;
namespace Garage_spare_parts.Data;

public static class ProductWorkbook
{
 public static readonly string[] Headers=["Code","Name","ArabicName","Barcode","BarcodeFormat","OemNumber","AlternateNumber","CategoryCode","SubcategoryCode","BrandCode","UnitCode","SupplierCode","PurchasePrice","SellingPrice","MinimumStock","MaximumStock","VehicleCompatibility","OriginCountry","Description"];
 public static byte[] Template()
 {
  using var book=new XLWorkbook();var sheet=book.AddWorksheet("Products");
  for(int i=0;i<Headers.Length;i++){
   sheet.Cell(1,i+1).Value=Headers[i];sheet.Column(i+1).Width=22;
   sheet.Column(i+1).Style.NumberFormat.Format=i is >=12 and <=15?"0.000":"@";
  }
  sheet.Row(1).Style.Font.Bold=true;sheet.SheetView.FreezeRows(1);
  using var ms=new MemoryStream();book.SaveAs(ms);return ms.ToArray();
 }
 public static List<ImportProduct> Read(Stream source,BarcodeFormat defaultFormat,List<string> errors)
 {
  // Bound compressed and expanded content before parsing. Do not evaluate formulas.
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
  // Older templates have 17 columns or 18 with OriginCountry.
  var expected=Math.Max(17,columns);
  var hasOrigin=expected>=18;
  var hasDescription=expected>=19;
  for(int i=0;i<expected;i++)if(sheet.Cell(1,i+1).HasFormula || sheet.Cell(1,i+1).GetString()!=Headers[i])throw new InvalidDataException("Template headings do not match.");
  var result=new List<ImportProduct>();
  for(int row=2;row<=(sheet.LastRowUsed()?.RowNumber()??1);row++){
   var cells=Enumerable.Range(1,expected).Select(col=>sheet.Cell(row,col)).ToArray();
   if(cells.All(x=>x.IsEmpty()))continue;
   try {
    string? T(int col){var c=cells[col-1];if(c.HasFormula)throw new FormatException("Formulas are not allowed.");if(c.IsEmpty())return null;
      if(c.DataType!=XLDataType.Text)throw new FormatException(Headers[col-1]+" must be text (preserve leading zeros).");return string.IsNullOrWhiteSpace(c.GetString())?null:c.GetString().Trim();}
    decimal? N(int col,bool optional=false){var c=cells[col-1];if(c.HasFormula)throw new FormatException("Formulas are not allowed.");
      if(c.IsEmpty())return optional?null:throw new FormatException(Headers[col-1]+" is required.");
      if(!decimal.TryParse(c.GetString(),NumberStyles.AllowDecimalPoint|NumberStyles.AllowLeadingSign,CultureInfo.InvariantCulture,out var n) || n<0 || n>999999999999999.999m)throw new FormatException("Invalid "+Headers[col-1]);
      return col==14?decimal.Truncate(n*1000m)/1000m:n;}
    var fmt=T(5)?.ToUpperInvariant() switch {null=>defaultFormat,"CODE128"=>BarcodeFormat.Code128,"EAN13"=>BarcodeFormat.Ean13,_=>throw new FormatException("BarcodeFormat must be CODE128 or EAN13.")};
    var p=new Product{Code=T(1)?.ToUpperInvariant()??"",Name=T(2)??"",ArabicName=T(3)??T(2),Barcode=T(4)??BarcodeNumbers.Generate(fmt),BarcodeFormat=fmt,OemNumber=T(6),AlternateNumber=T(7),PurchasePrice=N(13)!.Value,SellingPrice=N(14)!.Value,MinimumStock=N(15,true)??0,MaximumStock=N(16,true),VehicleCompatibility=T(17),OriginCountry=hasOrigin?T(18):null,Description=hasDescription?T(19):null,Active=true};
    if(p.Description?.Length>500)throw new FormatException("Description must be at most 500 characters.");
    if(!BarcodeNumbers.Valid(p.Barcode!,fmt))throw new FormatException("Invalid barcode.");
    var category=T(8)??throw new FormatException("CategoryCode is required.");
    var subcategory=T(9);
    result.Add(new(row,p,category,T(11)??"",subcategory,T(10),T(12)));
   }catch(FormatException e){errors.Add($"Row {row}: {e.Message}");}
  }
  if(result.Count==0 && errors.Count==0)errors.Add("No product rows.");
  return result;
 }
}
