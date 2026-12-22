# Render actual static typed RDLC with synthetic data; no database or credentials.
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$publicLayout = Get-Content (Join-Path $root 'Reports/StockTransferNoCostA4.rdlc') -Raw
if($publicLayout -match 'Fields!(UnitCost|LineCost|TotalCost)|Name="(TotalCost|UnitCost|LineCost)"|Total Cost|Unit Cost|تكلفة'){throw 'Public transfer RDLC contains cost data or captions.'}
$project = Join-Path $root 'Garage_spare_parts.csproj'
$temp = Join-Path ([System.IO.Path]::GetTempPath()) ('TransferRender_' + [Guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $temp | Out-Null
$escaped = [System.Security.SecurityElement]::Escape($project)
@"
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup><OutputType>Exe</OutputType><TargetFramework>net8.0</TargetFramework><ImplicitUsings>enable</ImplicitUsings><Nullable>enable</Nullable></PropertyGroup>
  <ItemGroup><ProjectReference Include="$escaped" /></ItemGroup>
</Project>
"@ | Set-Content -Path (Join-Path $temp 'TransferRenderTest.csproj') -Encoding UTF8
@'
using System.Globalization;
using Garage_spare_parts.Data;
using Garage_spare_parts.Models;
using PdfSharp.Pdf.IO;
var outDir=args[0];
var company=new CompanyProfile{Name="Sample Battery Company",ArabicName="شركة بطاريات اختبار",Phone="87654321"};
var source=new Branch{Code="S01",Name="First store",ArabicName="مخزن أول",Address="Kuwait"};
var target=new Branch{Code="S02",Name="Second store",ArabicName="مخزن ثان"};
var voucher=new StockVoucherRow{Kind=StockKind.Transfer,Number="STK000001",PostedUtc=new DateTime(2026,12,21,0,0,0,DateTimeKind.Utc),Note="Stock moved to second store",UserName="Manager"};
void Render(string name,IReadOnlyList<TransferPrintLine> rows,bool multiple=false,bool canViewCost=true)
{
    var bytes=StockTransferPdf.Render(voucher,rows,company,source,target,"Test printer",canViewCost);
    if(bytes.Length<100||System.Text.Encoding.ASCII.GetString(bytes,0,4)!="%PDF")throw new Exception("Invalid PDF.");
    using var document=PdfReader.Open(new MemoryStream(bytes),PdfDocumentOpenMode.Import);
    if((multiple?document.PageCount<2:document.PageCount!=1)||document.Pages.Cast<PdfSharp.Pdf.PdfPage>().Any(p=>Math.Abs(p.Width.Millimeter-210)>0.5||Math.Abs(p.Height.Millimeter-297)>0.5))
        throw new Exception("Unexpected A4 pagination: "+name+" pages="+document.PageCount);
    File.WriteAllBytes(Path.Combine(outDir,name+".pdf"),bytes);
    Console.WriteLine($"PASS {name} ({document.PageCount} A4 pages)");
}
foreach(var lang in new[]{"en-KW","ar-KW"})
{
    CultureInfo.CurrentUICulture=CultureInfo.GetCultureInfo(lang);
    CultureInfo.CurrentCulture=CultureInfo.GetCultureInfo("en-KW");
    var a=new TransferPrintLine{ItemCode="001",Brand="VARTA",BrandArabic="فارتا",PartNumber="55D23L",ArabicPartNumber="بطارية 55D23L",Unit="PCS",Quantity=2m,LineCost=16.750m,SellingPrice=12m};
    var b=new TransferPrintLine{ItemCode="002",Brand="ACDELCO",BrandArabic="ايه سي ديلكو",PartNumber="N50L",Unit="PCS",Quantity=3m,LineCost=35m,SellingPrice=15m};
    Render(lang+"-transfer-standard",new[]{a,b});
    Render(lang+"-transfer-no-cost",new[]{a,b},false,false);
    Render(lang+"-transfer-no-cost-multi",Enumerable.Range(1,60).Select(i=>new TransferPrintLine{ItemCode=$"I{i:000}",Brand="Sample Brand",PartNumber=$"PART-{i:000}",Unit="PCS",Quantity=2,LineCost=2,SellingPrice=2}).ToArray(),true,false);
    Render(lang+"-transfer-unknown",new[]{a,new TransferPrintLine{ItemCode="003",PartNumber="UNKNOWN-COST",Unit="PCS",Quantity=1,LineCost=null,SellingPrice=2}});
    Render(lang+"-transfer-multi",Enumerable.Range(1,60).Select(i=>new TransferPrintLine{ItemCode=$"I{i:000}",Brand="Sample Brand",PartNumber=$"PART-{i:000}",Unit="PCS",Quantity=2,LineCost=2,SellingPrice=2}).ToArray(),true);
}
'@ | Set-Content -Path (Join-Path $temp 'Program.cs') -Encoding UTF8
& dotnet run --project (Join-Path $temp 'TransferRenderTest.csproj') -c Release -- $temp
if ($LASTEXITCODE -ne 0) { throw "Transfer voucher render test failed; inspect $temp" }
Write-Host "Synthetic transfer PDFs: $temp"
