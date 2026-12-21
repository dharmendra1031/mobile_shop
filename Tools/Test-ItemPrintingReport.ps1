# Render the supplied RDLC with synthetic data; no SQL connection or application writes.
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$project = [System.Security.SecurityElement]::Escape((Join-Path $root 'Garage_spare_parts.csproj'))
$temp = Join-Path ([System.IO.Path]::GetTempPath()) ('ItemPrintingRender_' + [Guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $temp | Out-Null
@"
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup><OutputType>Exe</OutputType><TargetFramework>net8.0</TargetFramework><ImplicitUsings>enable</ImplicitUsings><Nullable>enable</Nullable></PropertyGroup>
  <ItemGroup><ProjectReference Include="$project" /></ItemGroup>
</Project>
"@ | Set-Content (Join-Path $temp 'ItemTest.csproj') -Encoding UTF8
@'
using System.Globalization;
using System.Reflection;
using Garage_spare_parts.Models;
using PdfSharp.Pdf.IO;
var assembly=typeof(ItemPrintingRow).Assembly;
foreach(var name in new[]{"ItemPrinting.rdlc","ItemPrintingDataSet.xsd"})
    if(!assembly.GetManifestResourceNames().Contains("Garage_spare_parts.Reports."+name))
        throw new Exception("Missing embedded report "+name);
var render=assembly.GetType("Garage_spare_parts.Data.ItemPrintingPdf")!
    .GetMethod("Render",BindingFlags.Static|BindingFlags.NonPublic)!;
var branch = new Branch {Code="TEST",Name="Synthetic branch",ArabicName="فرع اختبار",Address="Kuwait",Phone="12345678"};
foreach(var lang in new[]{"en-KW","ar-KW"})
{
    CultureInfo.CurrentCulture=CultureInfo.GetCultureInfo("en-KW");
    CultureInfo.CurrentUICulture=CultureInfo.GetCultureInfo(lang);
    foreach(var count in new[]{0,1,425})
    {
        var rows=Enumerable.Range(1,count).Select(i=>new ItemPrintingRow
        {
            Id=i,BrandName=lang=="ar-KW"?"علامة اختبار":"Sample brand",
            PartNumber=$"PART-{i:000}",SellingPrice=35.123m,CostPrice=2.500m
        }).ToArray();
        var bytes=(byte[])render.Invoke(null,new object[]{rows,"Sample filter",branch})!;
        if(bytes.Length<100 || System.Text.Encoding.ASCII.GetString(bytes,0,4)!="%PDF")
            throw new Exception("Invalid PDF");
        using var document=PdfReader.Open(new MemoryStream(bytes),PdfDocumentOpenMode.Import);
        if((count==425?document.PageCount<2:document.PageCount!=1) ||
            document.Pages.Cast<PdfSharp.Pdf.PdfPage>().Any(p=>Math.Abs(p.Width.Millimeter-210)>0.5 || Math.Abs(p.Height.Millimeter-297)>0.5))
            throw new Exception("Unexpected A4 pagination: "+lang+" rows="+count+" pages="+document.PageCount);
        File.WriteAllBytes(Path.Combine(args[0],$"{lang}-items-{count}.pdf"),bytes);
        Console.WriteLine($"PASS {lang} {count} rows {document.PageCount} A4 pages");
    }
}
'@ | Set-Content (Join-Path $temp 'Program.cs') -Encoding UTF8
& dotnet run --project (Join-Path $temp 'ItemTest.csproj') -c Release -- $temp
if ($LASTEXITCODE -ne 0) { throw "Item Printing RDLC render failed; inspect $temp" }
Write-Host "Synthetic PDF evidence: $temp"
