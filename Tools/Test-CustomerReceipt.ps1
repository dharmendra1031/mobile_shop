# In-memory renderer test. Does not connect to SQL Server or create a database.
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$project = Join-Path $root 'Garage_spare_parts.csproj'
$temp = Join-Path ([System.IO.Path]::GetTempPath()) ('GarageReceiptRender_' + [Guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $temp | Out-Null
$escaped = [System.Security.SecurityElement]::Escape($project)
@"
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup><OutputType>Exe</OutputType><TargetFramework>net8.0</TargetFramework><ImplicitUsings>enable</ImplicitUsings><Nullable>enable</Nullable></PropertyGroup>
  <ItemGroup><ProjectReference Include="$escaped" /></ItemGroup>
</Project>
"@ | Set-Content -Path (Join-Path $temp 'ReceiptRenderTest.csproj') -Encoding UTF8
@'
using System.Globalization;
using Garage_spare_parts.Data;
using Garage_spare_parts.Models;

var output=args[0];
var company=new CompanyProfile{Name="Sample only",ArabicName="شركة اختبار",Phone="12345678"};
var branch=new Branch{Name="Branch",ArabicName="فرع",Code="TEST"};
int count=0;
foreach(var language in new[]{"en-KW","ar-KW"})
{
    CultureInfo.CurrentCulture=CultureInfo.GetCultureInfo("en-KW");
    CultureInfo.CurrentUICulture=CultureInfo.GetCultureInfo(language);
    foreach(var scenario in new[]{"receipt","reversed","reversal","returned"})
    {
        var row=new CustomerReceiptPrintRow{Id=1,Number="RECEIPT-TEST",InvoiceNumber="INVOICE-TEST",Amount=2.123m,
            CustomerName=language=="ar-KW"?"عميل اختبار":"Sample customer",CustomerMobile="12345678",
            PaymentCode="KNET",Reference="Sample reference",PostedBy="Test",PostedUtc=new DateTime(2026,12,7,8,0,0,DateTimeKind.Utc),
            IsReversal=scenario=="reversal",OriginalNumber=scenario=="reversal"?"ORIGINAL-TEST":null,
            ReversalNumber=scenario=="reversed"?"REVERSAL-TEST":null,ReturnNumber=scenario=="returned"?"RETURN-TEST":null};
        var bytes=CustomerReceiptPdf.Render(row,company,branch,"Tester");
        if(bytes.Length<100 || System.Text.Encoding.ASCII.GetString(bytes,0,4)!="%PDF") throw new Exception("Invalid PDF signature.");
        File.WriteAllBytes(Path.Combine(output,$"{language}-{scenario}-customer-receipt.pdf"),bytes);
        Console.WriteLine($"PASS {language} {scenario} ({bytes.Length} bytes)");
        count++;
    }
}
foreach(var invalid in new[]{new CustomerReceiptPrintRow{Number="P",InvoiceNumber="I",Amount=0},
    new CustomerReceiptPrintRow{Number="P",InvoiceNumber="I",Amount=1,IsReversal=true}})
{
    try { CustomerReceiptPdf.Render(invalid,company,branch,"Test"); throw new Exception("Invalid receipt accepted."); }
    catch(ArgumentException){count++;Console.WriteLine("PASS invalid receipt rejected");}
}
Console.WriteLine($"PASS {count}/10 receipt renderer cases.");
'@ | Set-Content -Path (Join-Path $temp 'Program.cs') -Encoding UTF8
& dotnet run --project (Join-Path $temp 'ReceiptRenderTest.csproj') -c Release -- $temp
if ($LASTEXITCODE -ne 0) { throw "Receipt render failed; inspect $temp" }
Write-Host "Synthetic receipt PDFs: $temp"
