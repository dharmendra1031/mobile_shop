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
CompanyLogoFiles.Configure(output);
using var logo = new SkiaSharp.SKBitmap(84, 42);
logo.Erase(SkiaSharp.SKColors.Teal);
using var png = logo.Encode(SkiaSharp.SKEncodedImageFormat.Png, 100);
var pathToLogo = await CompanyLogoFiles.SaveAsync(png.ToArray(), default);
var branch = new Branch { Name="Test branch",ArabicName="فرع اختبار",Code="TEST",Phone="87654321",Address="Kuwait" };
var cases = new[]{("paid",9.450m,false,0m),("credit",0m,false,0m),("returned",0m,true,9.450m),("partial",4.725m,false,4.725m)};
var layouts = new[]{(PrintKind.A4,false,"A4"),(PrintKind.A4,true,"Landscape"),(PrintKind.Thermal58,false,"58mm"),(PrintKind.Thermal80,false,"80mm")};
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
            UnitCode="PCS",Quantity=2m,Rate=5m,Discount=1m,TaxRate=5m,NetAmount=9m,TaxAmount=.450m}};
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
        foreach(var (kind,landscape,label) in layouts)
        {
            var bytes=SalesInvoicePdf.Render(model,branch,kind,landscape,"Test",scenario=="credit"?new GeneralPreferences{CurrencyLabel="KWD",GroupDigits=false,ShowCustomerMobile=false,ShowArabicName=false,ShowVatDetails=false,InvoiceMessageEn="Thank you",InvoiceMessageAr="شكرا"}:null);
            if(bytes.Length<100 || System.Text.Encoding.ASCII.GetString(bytes,0,4)!="%PDF")
                throw new Exception("Invalid PDF signature.");
            if(scenario=="credit")
            {
                var copies=InvoicePdfCopies.Repeat(bytes,2);
                using var original=PdfSharp.Pdf.IO.PdfReader.Open(new MemoryStream(bytes),PdfSharp.Pdf.IO.PdfDocumentOpenMode.Import);
                using var doubled=PdfSharp.Pdf.IO.PdfReader.Open(new MemoryStream(copies),PdfSharp.Pdf.IO.PdfDocumentOpenMode.Import);
                if(doubled.PageCount!=original.PageCount*2)throw new Exception("Invoice copy count failed.");
                for(int n=0;n<doubled.PageCount;n++)
                    if(doubled.Pages[n].Width.Point!=original.Pages[n%original.PageCount].Width.Point || doubled.Pages[n].Height.Point!=original.Pages[n%original.PageCount].Height.Point)
                        throw new Exception("Invoice copy changed paper size.");
                File.WriteAllBytes(Path.Combine(output,$"{language}-{scenario}-{label}-2copies.pdf"),copies);
            }
            var path=Path.Combine(output,$"{language}-{scenario}-{label}.pdf");
            File.WriteAllBytes(path,bytes);
            Console.WriteLine($"PASS PDF render: {Path.GetFileName(path)} ({bytes.Length} bytes)");
            count++;
        }
    }
}
Console.WriteLine($"PASS {count}/32 PDF signature and data-contract cases. Visual layout, font and physical printing still require inspection.");
'@ | Set-Content -Path (Join-Path $temp 'Program.cs') -Encoding UTF8
& dotnet run --project (Join-Path $temp 'InvoiceRenderTest.csproj') -c Release -- $temp
if ($LASTEXITCODE -ne 0) { throw "Invoice render test failed; inspect $temp" }
Write-Host "Synthetic PDF files for visual inspection: $temp"
