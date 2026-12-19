# Synthetic quotation PDF acceptance. No SQL connection or database writes.
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$project = Join-Path $root 'Garage_spare_parts.csproj'
$temp = Join-Path ([System.IO.Path]::GetTempPath()) ('GarageQuoteRender_' + [Guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $temp | Out-Null
$escaped = [System.Security.SecurityElement]::Escape($project)
@"
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup><OutputType>Exe</OutputType><TargetFramework>net8.0</TargetFramework><ImplicitUsings>enable</ImplicitUsings><Nullable>enable</Nullable></PropertyGroup>
  <ItemGroup><ProjectReference Include="$escaped" /></ItemGroup>
</Project>
"@ | Set-Content -Path (Join-Path $temp 'QuotationRenderTest.csproj') -Encoding UTF8
@'
using System.Globalization;
using Garage_spare_parts.Data;
using Garage_spare_parts.Models;

var output=args[0];
var company=new CompanyProfile{Name="Sample company",ArabicName="شركة اختبار",Phone="12345678"};
var branch=new Branch{Name="Sample branch",ArabicName="فرع اختبار",Code="TEST"};
var quote=new QuotationPrintSnapshot("SAMPLE-ONLY",new(2026,12,6),new(2026,12,31),
    "C001","Sample customer","12345678","sample@example.test","Sample address",null,
    QuotationStatus.Approved,"Customer approval recorded","Sample only","Valid until expiry",
    10m,1m,.500m,8.500m,.425m,8.925m,
    [new("P001","001234567890","Brake pad","PCS",2m,5m,1m,.425m,8.925m)]);
int rendered=0,validated=0;
foreach(var language in new[]{"en-KW","ar-KW"})
{
    CultureInfo.CurrentCulture=CultureInfo.GetCultureInfo("en-KW");
    CultureInfo.CurrentUICulture=CultureInfo.GetCultureInfo(language);
    foreach(var status in Enum.GetValues<QuotationStatus>())
    {
        var sample=quote with {Status=status,
            CustomerName=language=="ar-KW"?"عميل اختبار":"Sample customer",
            Approval=status is QuotationStatus.Approved or QuotationStatus.Converted?
                (language=="ar-KW"?"تم تسجيل موافقة العميل":"Customer approval recorded"):null,
            Lines=[quote.Lines[0] with {Description=language=="ar-KW"?"وسادة فرامل":"Brake pad"}]};
        var bytes=QuotationPdf.Render(sample,company,branch,"Test");
        if(bytes.Length<100 || System.Text.Encoding.ASCII.GetString(bytes,0,4)!="%PDF")
            throw new Exception("Invalid PDF signature.");
        File.WriteAllBytes(Path.Combine(output,$"{language}-{status}-quotation.pdf"),bytes);
        Console.WriteLine($"PASS {language} {status} PDF");
        rendered++;
    }
}
var valid=new (string Name,QuotationPrintSnapshot Quote)[]{
    ("mixed line snapshots",quote with {Subtotal=15m,LineDiscount=1m,QuotationDiscount=1m,Taxable=13m,TaxAmount=.425m,GrandTotal=13.425m,
        Lines=[quote.Lines[0],new("P002","","Second item","PCS",1m,5m,0m,0m,4.500m)]}),
    ("fractional gross midpoint",quote with {Subtotal=.001m,LineDiscount=0m,QuotationDiscount=0m,Taxable=.001m,TaxAmount=0m,GrandTotal=.001m,
        Lines=[new("P001","","Fractional part","PCS",.005m,.100m,0m,0m,.001m)]}),
    ("zero quotation discount",quote with {QuotationDiscount=0m,Taxable=9m,GrandTotal=9.425m,Lines=[quote.Lines[0] with {Total=9.425m}]}),
    ("zero price",quote with {Subtotal=0m,LineDiscount=0m,QuotationDiscount=0m,Taxable=0m,TaxAmount=0m,GrandTotal=0m,
        Lines=[new("P001","","Free part","PCS",1m,0m,0m,0m,0m)]})
};
foreach(var item in valid){QuotationPdf.Validate(item.Quote);validated++;Console.WriteLine("PASS "+item.Name);}
var invalid=new (string Name,QuotationPrintSnapshot Quote)[]{
    ("missing quotation number",quote with {Number=""}),
    ("missing customer",quote with {CustomerName=""}),
    ("invalid date range",quote with {ValidUntil=quote.Date.AddDays(-1)}),
    ("invalid status",quote with {Status=(QuotationStatus)99}),
    ("no lines",quote with {Lines=[]}),
    ("more than 100 lines",quote with {Lines=Enumerable.Repeat(quote.Lines[0],101).ToArray()}),
    ("negative quantity",quote with {Lines=[quote.Lines[0] with {Quantity=-1m}]}),
    ("excess precision",quote with {QuotationDiscount=.5001m}),
    ("discount above line gross",quote with {Lines=[quote.Lines[0] with {Discount=11m}]}),
    ("incorrect subtotal",quote with {Subtotal=11m}),
    ("incorrect line discount",quote with {LineDiscount=2m}),
    ("incorrect taxable",quote with {Taxable=8.501m}),
    ("incorrect VAT",quote with {TaxAmount=.426m}),
    ("incorrect total",quote with {GrandTotal=8.926m}),
    ("incorrect line total",quote with {Lines=[quote.Lines[0] with {Total=8.926m}]}),
    ("line total below tax",quote with {Lines=[quote.Lines[0] with {Total=.1m}]})
};
foreach(var item in invalid)
{
    try {QuotationPdf.Validate(item.Quote);throw new Exception("Invalid snapshot accepted: "+item.Name);}
    catch(ArgumentException){validated++;Console.WriteLine("PASS rejected "+item.Name);}
}
Console.WriteLine($"PASS {rendered}/14 production PDF renders and {validated}/20 snapshot checks.");
'@ | Set-Content -Path (Join-Path $temp 'Program.cs') -Encoding UTF8
& dotnet run --project (Join-Path $temp 'QuotationRenderTest.csproj') -c Release -- $temp
if ($LASTEXITCODE -ne 0) { throw "Quotation PDF render failed; inspect $temp" }
Write-Host "Synthetic production quotation PDFs: $temp"
