# In-memory renderer test. Does not connect to SQL Server or create a database.
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$project = Join-Path $root 'Garage_spare_parts.csproj'
$temp = Join-Path ([System.IO.Path]::GetTempPath()) ('GarageInvoiceRender_' + [Guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $temp | Out-Null
$escaped = [System.Security.SecurityElement]::Escape($project)
@"
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup><OutputType>Exe</OutputType><TargetFramework>net8.0</TargetFramework><ImplicitUsings>enable</ImplicitUsings><Nullable>enable</Nullable></PropertyGroup>
  <ItemGroup><ProjectReference Include="$escaped" /></ItemGroup>
</Project>
"@ | Set-Content -Path (Join-Path $temp 'InvoiceRenderTest.csproj') -Encoding UTF8
@'
using System.Globalization;
using Garage_spare_parts.Data;
using Garage_spare_parts.Models;

var output = args[0];
var templates=typeof(SalesInvoicePdf).Assembly.GetManifestResourceNames()
    .Where(x=>x.EndsWith(".rdlc") && x.Contains(".Reports.Invoice")).ToArray();
if(templates.Length!=1 || !templates[0].EndsWith(".InvoiceA4.rdlc"))
    throw new Exception("Only the approved A4 invoice RDLC may be embedded.");
using var layout=typeof(SalesInvoicePdf).Assembly.GetManifestResourceStream(templates[0])!;
var report=System.Xml.Linq.XDocument.Load(layout);
var ns=report.Root!.Name.Namespace;
var items=report.Descendants(ns+"Tablix").Single(x=>x.Attribute("Name")?.Value=="Items");
if(items.Descendants(ns+"TablixColumn").Count()!=7 ||
   !items.Descendants(ns+"Value").Any(x=>x.Value.Contains("Model Number")) ||
   !items.Descendants(ns+"Value").Any(x=>x.Value.Contains("Fields!Description.Value")))
    throw new Exception("Reference Model Number/Description columns missing.");
CompanyLogoFiles.Configure(output);
using var logo = new SkiaSharp.SKBitmap(84, 42);
logo.Erase(SkiaSharp.SKColors.Teal);
using var png = logo.Encode(SkiaSharp.SKEncodedImageFormat.Png, 100);
var pathToLogo = await CompanyLogoFiles.SaveAsync(png.ToArray(), default);
var branch = new Branch { Name="Test branch",ArabicName="فرع اختبار",Code="TEST",Phone="87654321",Address="Kuwait" };
var cases = new[]{("paid",9.450m,false,0m),("credit",0m,false,0m),("returned",0m,true,9.450m),("partial",4.725m,false,4.725m)};
int count=0;
foreach(var language in new[]{"en-KW","ar-KW"})
{
    CultureInfo.CurrentCulture=CultureInfo.GetCultureInfo("en-KW");
    CultureInfo.CurrentUICulture=CultureInfo.GetCultureInfo(language);
    foreach(var (scenario,paid,returned,returnedAmount) in cases)
    {
        var invoice = new SaleInvoiceRow { Id=1,Number="SAMPLE-ONLY",CustomerName="Sample customer",
            CustomerMobile="12345678",Terminal="TEST",Cashier="Test",PostedUtc=new DateTime(2026,12,6,12,0,0,DateTimeKind.Utc),
            Total=9.450m,Paid=paid,ReturnNumber=returnedAmount>0?"RETURN-ONLY":null,Returned=returned,ReturnedAmount=returnedAmount };
        var lines = new List<SaleLineRow>{new(){ProductCode="P001",ProductName=language=="ar-KW"?"قطعة غيار — وصف عربي طويل للاختبار":"Spare part — long test description",
            EnglishName="55D23L",ArabicName="55D23L بطارية",BrandEnglish="AcDelco",BrandArabic="ايه سي ديلكو",ProductDescription="Battery 12V 55Ah",UnitCode="1",UnitName="PCS",Quantity=2m,Rate=5m,Discount=1m,TaxRate=5m,NetAmount=9m,TaxAmount=.450m}};
        var payments = new List<SalePaymentRow>();
        if(scenario=="paid" || returned || scenario=="partial")
        {
            payments.Add(new(){PaymentCode="CASH",Amount=2.123m,EntryKind=2,CashReceived=3m,ChangeAmount=.877m});
            payments.Add(new(){PaymentCode="KNET",Amount=7.327m,EntryKind=2});
        }
        if(returned)
        {
            payments.Add(new(){PaymentCode="CASH",Amount=-2.123m,EntryKind=5});
            payments.Add(new(){PaymentCode="KNET",Amount=-7.327m,EntryKind=5});
        }
        if(scenario=="partial") payments.Add(new(){PaymentCode="KNET",Amount=-4.725m,EntryKind=5});
        var model=new SaleDetail(invoice,lines,payments);
        if(model.Lines.Sum(x=>x.Total)!=invoice.Total || model.Payments.Sum(x=>x.Amount)!=invoice.Paid ||
            invoice.Due!=(scenario=="credit"?9.450m:0m))
            throw new Exception("Sample data contract inconsistent.");
        branch.LogoPath = scenario == "credit" ? null : pathToLogo;
        var bytes=SalesInvoicePdf.Render(model,branch,"Test",scenario=="credit"?new GeneralPreferences{CurrencyLabel="KWD",GroupDigits=false,ShowCustomerMobile=false,ShowArabicName=false,ShowVatDetails=false,InvoiceMessageEn="Thank you",InvoiceMessageAr="شكرا"}:null,"Kuwait","C001");
        if(bytes.Length<100 || System.Text.Encoding.ASCII.GetString(bytes,0,4)!="%PDF")
            throw new Exception("Invalid PDF signature.");
        using var document=PdfSharp.Pdf.IO.PdfReader.Open(new MemoryStream(bytes),PdfSharp.Pdf.IO.PdfDocumentOpenMode.Import);
        if(document.PageCount<1 || document.Pages.Cast<PdfSharp.Pdf.PdfPage>().Any(p=>Math.Abs(p.Width.Millimeter-210)>0.5 || Math.Abs(p.Height.Millimeter-297)>0.5))
            throw new Exception("Invoice must always be portrait A4.");
        var path=Path.Combine(output,$"{language}-{scenario}-A4.pdf");
        File.WriteAllBytes(path,bytes);
        Console.WriteLine($"PASS fixed portrait PDF: {Path.GetFileName(path)} ({bytes.Length} bytes)");
        count++;
    }
}
foreach(var language in new[]{"en-KW","ar-KW"})
{
    CultureInfo.CurrentUICulture=CultureInfo.GetCultureInfo(language);
    var line=new SaleLineRow{
        ProductCode="BAT001",EnglishName="55D23L",ProductName="55D23L",ArabicName="55D23L بطارية",
        ProductDescription="Battery 12V",BrandEnglish="Varta",UnitCode="1",UnitName="PCS",
        BatterySerial="NEW-SERIAL-001",InstallationDate=new DateOnly(2026,12,21),WarrantyMonths=24,
        ExtraBatteryUnits=System.Text.Json.JsonSerializer.Serialize(new[]{new BatteryUnitInput{
            BatterySerial="NEW-SERIAL-002",InstallationDate=new DateOnly(2026,12,22),WarrantyMonths=12}}),
        OldBatteryIdentity="Other Brand / OLD-MODEL-77",OldBatteryQuantity=1,ExchangeCredit=5m,
        Quantity=2m,Rate=17.5m,Discount=7m,NetAmount=28m,TaxAmount=1.4m,TaxRate=5m
    };
    var invoice=new SaleInvoiceRow{Id=3,Number="SAMPLE-EXCHANGE",PostedUtc=new DateTime(2026,12,21,0,0,0,DateTimeKind.Utc),Total=29.4m,Paid=29.4m};
    if(line.Quantity*line.Rate-(line.Discount-line.ExchangeCredit)-line.ExchangeCredit+line.TaxAmount!=invoice.Total)
        throw new Exception("Exchange discount must be subtracted exactly once.");
    var pdf=SalesInvoicePdf.Render(new SaleDetail(invoice,new[]{line},new[]{new SalePaymentRow{PaymentCode="CASH",Amount=29.4m}}),branch,"Test");
    using var document=PdfSharp.Pdf.IO.PdfReader.Open(new MemoryStream(pdf),PdfSharp.Pdf.IO.PdfDocumentOpenMode.Import);
    if(document.PageCount!=1 || document.Pages.Cast<PdfSharp.Pdf.PdfPage>().Any(p=>Math.Abs(p.Width.Millimeter-210)>0.5 || Math.Abs(p.Height.Millimeter-297)>0.5))
        throw new Exception("New/old battery invoice must fit portrait A4.");
    File.WriteAllBytes(Path.Combine(output,$"{language}-exchange-A4.pdf"),pdf);
    // Physical old battery accepted at zero price must still be visible when its identity exists.
    line.ExchangeCredit=0m;line.Discount=2m;line.NetAmount=33m;line.TaxAmount=1.65m;
    invoice.Total=34.65m;invoice.Paid=34.65m;
    var zeroPdf=SalesInvoicePdf.Render(new SaleDetail(invoice,new[]{line},new[]{new SalePaymentRow{PaymentCode="CASH",Amount=34.65m}}),branch,"Test");
    File.WriteAllBytes(Path.Combine(output,$"{language}-zero-exchange-A4.pdf"),zeroPdf);
    Console.WriteLine($"PASS {language} battery serial/warranty & exchange PDF scenarios");
}
foreach(var language in new[]{"en-KW","ar-KW"})
{
    CultureInfo.CurrentUICulture=CultureInfo.GetCultureInfo(language);
    var phone=new SaleLineRow{
        ProductCode="MOBILE1",ProductName="Fixture Phone",EnglishName="Fixture Phone",
        BrandEnglish="Fixture Brand",UnitCode="PCS",Quantity=2,Rate=100,NetAmount=200,
        MobileUnits=System.Text.Json.JsonSerializer.Serialize(new[]{
            new MobileUnitInput{Imei1="012345678901234",Imei2="112345678901234",WarrantyDays=180},
            new MobileUnitInput{Imei1="212345678901234",WarrantyDays=365}})
    };
    var accessory=new SaleLineRow{ProductCode="ACC1",ProductName="Cable",EnglishName="Cable",UnitCode="PCS",Quantity=1,Rate=5,NetAmount=5};
    var invoice=new SaleInvoiceRow{Id=4,Number="SAMPLE-MOBILE",PostedUtc=DateTime.UtcNow,Total=205,Paid=205};
    var pdf=SalesInvoicePdf.Render(new SaleDetail(invoice,new[]{phone,accessory},Array.Empty<SalePaymentRow>()),branch,"Test");
    using var document=PdfSharp.Pdf.IO.PdfReader.Open(new MemoryStream(pdf),PdfSharp.Pdf.IO.PdfDocumentOpenMode.Import);
    if(document.PageCount!=1 || document.Pages.Cast<PdfSharp.Pdf.PdfPage>().Any(p=>Math.Abs(p.Width.Millimeter-210)>0.5 || Math.Abs(p.Height.Millimeter-297)>0.5))
        throw new Exception("Handset details should fit A4.");
    File.WriteAllBytes(Path.Combine(output,$"{language}-mobile-A4.pdf"),pdf);
    Console.WriteLine($"PASS {language} two-phone IMEI/warranty invoice");
}
foreach(var language in new[]{"en-KW","ar-KW"})
{
    CultureInfo.CurrentUICulture=CultureInfo.GetCultureInfo(language);
    var lines=Enumerable.Range(1,32).Select(i=>new SaleLineRow {
        ProductCode=$"S{i:000}",ProductName=$"PART-{i:000}",EnglishName=$"PART-{i:000}",ArabicName=$"PART-{i:000}",
        BrandEnglish="Sample brand",BrandArabic="علامة تجريبية",ProductDescription="Battery test description with a long part specification — بطارية تجريبية",
        UnitCode="1",UnitName="PCS",Quantity=1m,Rate=1m,NetAmount=1m
    }).ToArray();
    var sample=new SaleInvoiceRow{Id=2,Number="SAMPLE-MULTIPAGE",PostedUtc=new DateTime(2026,12,21,0,0,0,DateTimeKind.Utc),Total=32m,Paid=32m};
    var pdf=SalesInvoicePdf.Render(new SaleDetail(sample,lines,Array.Empty<SalePaymentRow>()),branch,"Test");
    using var multipage=PdfSharp.Pdf.IO.PdfReader.Open(new MemoryStream(pdf),PdfSharp.Pdf.IO.PdfDocumentOpenMode.Import);
    if(multipage.PageCount<2 || multipage.Pages.Cast<PdfSharp.Pdf.PdfPage>().Any(p=>Math.Abs(p.Width.Millimeter-210)>0.5 || Math.Abs(p.Height.Millimeter-297)>0.5))
        throw new Exception("Long invoice must paginate on portrait A4.");
    File.WriteAllBytes(Path.Combine(output,$"{language}-multipage-A4.pdf"),pdf);
    Console.WriteLine($"PASS {language} multipage fixed A4 ({multipage.PageCount} pages)");
}
Console.WriteLine($"PASS {count}/8 fixed A4 PDF geometry, signature and data-contract cases. Visual layout, font and physical printing still require inspection.");
'@ | Set-Content -Path (Join-Path $temp 'Program.cs') -Encoding UTF8
& dotnet run --project (Join-Path $temp 'InvoiceRenderTest.csproj') -c Release -- $temp
if ($LASTEXITCODE -ne 0) { throw "Invoice render test failed; inspect $temp" }
Write-Host "Synthetic PDF files for visual inspection: $temp"
