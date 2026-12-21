# Render the actual typed RDLC with synthetic records only. No database or credentials.
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$project = Join-Path $root 'Garage_spare_parts.csproj'
$temp = Join-Path ([System.IO.Path]::GetTempPath()) ('PurchaseOrderRender_' + [Guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $temp | Out-Null
$escaped = [System.Security.SecurityElement]::Escape($project)
@"
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup><OutputType>Exe</OutputType><TargetFramework>net8.0</TargetFramework><ImplicitUsings>enable</ImplicitUsings><Nullable>enable</Nullable></PropertyGroup>
  <ItemGroup><ProjectReference Include="$escaped" /></ItemGroup>
</Project>
"@ | Set-Content -Path (Join-Path $temp 'PurchaseOrderTest.csproj') -Encoding UTF8
@'
using System.Globalization;
using Garage_spare_parts.Data;
using Garage_spare_parts.Models;
using PdfSharp.Pdf.IO;

var outDir=args[0];
var company=new CompanyProfile{Name="Sample Battery Company",ArabicName="شركة بطاريات اختبار",Phone="87654321"};
var branch=new Branch{Code="S01",Name="Test store",ArabicName="مخزن اختبار",Address="Kuwait"};
var source=new PurchaseOrderPrintSource{SupplierCode="SUP-01",SupplierMobile="12345678",SupplierAddress="Sample supplier address",CreatedBy="Sample operator",ApprovedBy="Sample manager",CreatedUtc=new DateTime(2026,12,21,0,0,0,DateTimeKind.Utc)};
void Render(string name,IReadOnlyList<DirectPurchasePrintLine> rows,decimal total,bool multiple=false,decimal discount=0m)
{
    if(rows.Sum(x=>x.NetCost+x.TaxAmount)!=total)throw new Exception("Test fixture invoice mismatch.");
    var order=new PurchaseRow{Kind=PurchaseKind.Order,Status=1,Number="PO-SAMPLE",SupplierName="Sample supplier",SupplierReference="SUPREF-123",PaymentTerms="Credit",DocumentDate=new DateOnly(2026,12,21),Total=total};
    var bytes=PurchaseOrderPdf.Render(order,source,rows,discount,company,branch,"Test printer");
    if(bytes.Length<100||System.Text.Encoding.ASCII.GetString(bytes,0,4)!="%PDF")throw new Exception("Invalid PDF.");
    using var document=PdfReader.Open(new MemoryStream(bytes),PdfDocumentOpenMode.Import);
    if((multiple?document.PageCount<2:document.PageCount!=1)||document.Pages.Cast<PdfSharp.Pdf.PdfPage>().Any(p=>Math.Abs(p.Width.Millimeter-210)>0.5||Math.Abs(p.Height.Millimeter-297)>0.5))
        throw new Exception("Unexpected portrait A4 pagination: "+name+" pages="+document.PageCount);
    File.WriteAllBytes(Path.Combine(outDir,name+".pdf"),bytes);
    Console.WriteLine($"PASS {name} ({document.PageCount} A4 pages)");
}
foreach(var lang in new[]{"en-KW","ar-KW"})
{
    CultureInfo.CurrentUICulture=CultureInfo.GetCultureInfo(lang);
    CultureInfo.CurrentCulture=CultureInfo.GetCultureInfo("en-KW");
    var a=new DirectPurchasePrintLine{OrderLineId=1,Barcode="6271101070153",Brand="VARTA",BrandArabic="فارتا",PartNumber="55D23L",ArabicPartNumber="بطارية 55D23L",Unit="PCS",Quantity=50m,CostPrice=.335m,SalePrice=.400m,NetCost=16.750m};
    var b=new DirectPurchasePrintLine{OrderLineId=2,Barcode="01200012204",Brand="ACDELCO",BrandArabic="ايه سي ديلكو",PartNumber="N50L",ArabicPartNumber="بطارية N50L",Unit="PCS",Quantity=100m,CostPrice=.350m,SalePrice=.450m,NetCost=35m};
    Render(lang+"-order-standard",new[]{a,b},51.750m);
    var vat=new DirectPurchasePrintLine{Barcode="TEST-BARCODE",Brand="Test brand",PartNumber="TEST-DISCOUNT",Unit="PCS",Quantity=2m,CostPrice=17.5m,SalePrice=20m,NetCost=33m,TaxAmount=1.650m};
    Render(lang+"-order-vat",new[]{vat},34.650m,discount:2m);
    var missing=new DirectPurchasePrintLine{PartNumber="OLD-PART",Unit="PCS",Quantity=1m,CostPrice=2m,NetCost=2m};
    Render(lang+"-order-missing-master",new[]{missing},2m);
    var longRows=Enumerable.Range(1,40).Select(i=>new DirectPurchasePrintLine{OrderLineId=i,Barcode=$"B{i:000}",Brand="Sample Brand",PartNumber=$"PART-{i:000}",Unit="PCS",Quantity=2,CostPrice=1,SalePrice=2,NetCost=2}).ToArray();
    Render(lang+"-order-multipage",longRows,80m,true);
}
'@ | Set-Content -Path (Join-Path $temp 'Program.cs') -Encoding UTF8
& dotnet run --project (Join-Path $temp 'PurchaseOrderTest.csproj') -c Release -- $temp
if ($LASTEXITCODE -ne 0) { throw "Purchase order render test failed; inspect $temp" }
Write-Host "Synthetic order PDFs: $temp"
