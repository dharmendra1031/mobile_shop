# In-memory static RDLC label renderer check. No application startup, print spooler, or SQL Server.
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$project = [System.Security.SecurityElement]::Escape((Join-Path $root 'Garage_spare_parts.csproj'))
$temp = Join-Path ([System.IO.Path]::GetTempPath()) ('GarageBarcodeRender_' + [Guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $temp | Out-Null
@"
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup><OutputType>Exe</OutputType><TargetFramework>net8.0</TargetFramework><ImplicitUsings>enable</ImplicitUsings><Nullable>enable</Nullable></PropertyGroup>
  <ItemGroup><ProjectReference Include="$project" /></ItemGroup>
</Project>
"@ | Set-Content (Join-Path $temp 'BarcodeRenderTest.csproj') -Encoding UTF8
@'
using Garage_spare_parts.Data;
using Garage_spare_parts.Models;
using PdfSharp.Pdf.IO;
using System.Text;
using System.Text.RegularExpressions;

void Check(bool condition,string name)
{
    if(!condition)throw new Exception(name);
}
string Pattern(params string[] widths) =>
    string.Concat(widths.SelectMany(w=>w.Select((c,i)=>new string(i%2==0?'1':'0',c-'0'))));
Check(BarcodeLabelPdf.Modules("4006381333931",BarcodeFormat.Ean13)==new string('0',11)+"101"+
    "00011010100111010111101111010001001011001101010100001010000101000010111010010000101100110101"+new string('0',11),"EAN-13 fixture");
Check(BarcodeLabelPdf.Modules("A",BarcodeFormat.Code128)==new string('0',10)+Pattern("211214","111323","131123","2331112")+new string('0',10),"Code128 B fixture");
Check(BarcodeLabelPdf.Modules("12",BarcodeFormat.Code128)==new string('0',10)+Pattern("211232","112232","122231","2331112")+new string('0',10),"Code128 C fixture");
// AUTO_LABEL_SIZING_BEGIN
var example=new Product{Barcode="4006381333931",BarcodeFormat=BarcodeFormat.Ean13,ArabicName="بطارية"};
var input=new BarcodeLabelInput{WidthMm=120,HeightMm=100,MarginMm=5,ShowCompany=true,ShowArabic=true};
var size=BarcodeLabelPdf.ApplyFixedSize(example,input);
Check(input.WidthMm==60 && input.HeightMm==45 && input.MarginMm==1,"Server replaces all submitted dimensions with fixed label size");
Check(size.MinimumWidthMm==38 && size.MinimumHeightMm==43,"EAN-13 exact geometry for the static template");
Check(size.Fits,"Fixed size accommodates the EAN-13 fixture with both optional names");
var ordinary=new Product{Barcode="BAT-001",BarcodeFormat=BarcodeFormat.Code128};
Check(BarcodeLabelPdf.ApplyFixedSize(ordinary,input).Fits,"Ordinary Code128 fits fixed roll");
Check(new[]{"WidthMm","HeightMm","MarginMm"}.All(name => typeof(BarcodeLabelInput).GetProperty(name)!
    .IsDefined(typeof(Microsoft.AspNetCore.Mvc.ModelBinding.BindNeverAttribute),false)),"Dimensions cannot bind from browser");
Check(typeof(BarcodeLabelInput).GetProperty("ProfileId")==null,"Printer profile is not a barcode input");
var sample=new Product{Id=4,Code="4",Name="Sample battery",Barcode="02001234567890",BarcodeFormat=BarcodeFormat.Code128};
var one=new BarcodeLabelInput{ProductId=4};
Check(BarcodeLabelPdf.ApplyFixedSize(sample,one).Fits && one.Quantity==1,"Direct numeric barcode fits fixed 60 x 45 mm without a profile");
Check(!new BarcodeLabelSize(37,45,1,38,43).Fits && !new BarcodeLabelSize(60,42,1,38,43).Fits,"Undersized labels remain rejected");
// AUTO_LABEL_SIZING_END
foreach(var (barcode,format,width,height,margin,copies) in new[]{
    ("4006381333931",BarcodeFormat.Ean13,60,45,1,2),
    ("BAT-001",BarcodeFormat.Code128,57,30,2,3),
    ("12345678",BarcodeFormat.Code128,42,25,1,1),
    ("02001234567890",BarcodeFormat.Code128,50,30,1,1)})
{
    Check(BarcodeLabelPdf.Modules(barcode,format).Length==BarcodeNumbers.ModuleCount(barcode,format),"Width validation parity");
    var pdf=BarcodeLabelPdf.Render(new Product{Code="BAT-1",Name="Battery 60Ah",ArabicName="بطارية",Barcode=barcode,
        BarcodeFormat=format,SellingPrice=35.250m},new BarcodeLabelInput{WidthMm=width,HeightMm=height,MarginMm=margin,
        Quantity=copies,ShowArabic=true,ShowCompany=true,ShowPrice=true},"Sample branch","KD");
    Check(pdf.AsSpan(0,5).SequenceEqual("%PDF-"u8),"PDF header");
    using var stream=new MemoryStream(pdf,false);
    using var document=PdfReader.Open(stream,PdfDocumentOpenMode.Import);
    Check(document.PageCount==copies,"One page per requested label");
    Check(document.Pages.Cast<PdfSharp.Pdf.PdfPage>().All(p=>Math.Abs(p.Width.Millimeter-width)<0.05 && Math.Abs(p.Height.Millimeter-height)<0.05),"Physical label roll dimensions");
    Check(Regex.IsMatch(Encoding.Latin1.GetString(pdf),@"/Subtype\s*/Image\b"),"Rendered barcode contains a raster symbol");
}
Console.WriteLine("PASS: EAN-13 and Code128 reference bits; rendered PDF images, label dimensions and page copies.");
'@ | Set-Content (Join-Path $temp 'Program.cs') -Encoding UTF8
try {
    dotnet run --project (Join-Path $temp 'BarcodeRenderTest.csproj') -c Release
    if ($LASTEXITCODE -ne 0) { throw "Barcode label reports failed." }
} finally {
    Remove-Item -LiteralPath $temp -Recurse -Force
}
