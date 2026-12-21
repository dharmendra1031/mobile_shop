# No MVC startup, database connection or posting.
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$project = [System.Security.SecurityElement]::Escape((Join-Path $root 'Garage_spare_parts.csproj'))
$temp = Join-Path ([IO.Path]::GetTempPath()) ('GarageOpeningStock_' + [Guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $temp | Out-Null
@"
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup><OutputType>Exe</OutputType><TargetFramework>net8.0</TargetFramework><ImplicitUsings>enable</ImplicitUsings><Nullable>enable</Nullable></PropertyGroup>
  <ItemGroup><ProjectReference Include="$project" /></ItemGroup>
</Project>
"@ | Set-Content (Join-Path $temp 'WorkbookTest.csproj') -Encoding UTF8
@'
using System.Globalization;
using ClosedXML.Excel;
using Garage_spare_parts.Data;
using Garage_spare_parts.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

var checks = 0;
void Check(bool condition, string name)
{
    if (!condition) throw new Exception(name);
    checks++;
}
byte[] Edit(Action<IXLWorksheet> edit)
{
    using var book = new XLWorkbook();
    var legacy=book.AddWorksheet("Opening Stock");
    legacy.Cell(1,1).Value="ProductCode";legacy.Cell(1,2).Value="Quantity";legacy.Cell(1,3).Value="UnitCost";
    edit(legacy);
    using var result = new MemoryStream();
    book.SaveAs(result);
    return result.ToArray();
}
void ExpectInvalid(byte[] bytes, string name)
{
    try { OpeningStockWorkbook.Read(new MemoryStream(bytes), [], default); }
    catch (InvalidDataException) { checks++; return; }
    throw new Exception(name);
}

CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("fr-FR");
var valid = Edit(sheet =>
{
    sheet.Cell("A2").Value = "0001"; sheet.Cell("B2").Value = 2.125; sheet.Cell("C2").Value = 1.5;
    sheet.Cell("A4").Value = "PR-2"; sheet.Cell("B4").Value = "1.001";
    sheet.Cell("A5").Value = "PR-3"; sheet.Cell("B5").Value = 1; sheet.Cell("C5").Value = 0;
});
var errors = new List<string>();
var rows = OpeningStockWorkbook.Read(new MemoryStream(valid), errors, default);
Check(errors.Count == 0 && rows.Count == 3, "Valid template");
Check(rows[0] is { Code: "0001", Quantity: 2.125m, UnitCost: 1.5m }, "Leading zeros and invariant decimals");
Check(rows[1] is { Number: 4, UnitCost: null } && rows[2].UnitCost == 0, "Blank rows; blank cost vs zero");

var invalid = Edit(sheet =>
{
    for (var i = 2; i <= 7; i++)
    {
        sheet.Cell(i, 1).Value = $"P{i}"; sheet.Cell(i, 2).Value = 1;
    }
    sheet.Cell("A3").Value = "p2";
    sheet.Cell("B4").FormulaA1 = "1+1";
    sheet.Cell("B5").Value = 1.0001;
    sheet.Cell("C6").Value = -1;
    sheet.Cell("B7").Value = 2; sheet.Cell("C7").Value = "999999999999999.999";
});
errors.Clear();
rows = OpeningStockWorkbook.Read(new MemoryStream(invalid), errors, default);
Check(rows.Count == 1 && errors.Count == 5, "Duplicate, formula, scale, negative cost and overflow");
Check(Enumerable.Range(3, 5).All(i => errors.Any(x => x.Contains($"Row {i}:"))), "Row-specific errors");
errors.Clear();
rows = OpeningStockWorkbook.Read(new MemoryStream(OpeningStockWorkbook.Template()), errors, default);
Check(rows.Count == 0 && errors.Count == 1, "Blank template cannot be posted");
ExpectInvalid(Edit(sheet => sheet.Cell("A1").Value = "Wrong"), "Wrong header");
ExpectInvalid(Edit(sheet => sheet.Cell(OpeningStockWorkbook.MaxRows+2,1).Value = "OVER-LIMIT"), "Row limit");
ExpectInvalid(new byte[] { 1, 2, 3 }, "Non-XLSX payload");
var catalog=Enumerable.Range(1,425).Select(i=>new OpeningStockCatalogRow(i%2==0?"VARTA":"AcDelco",$"{i:0000}")).ToList();
using(var book=new XLWorkbook(new MemoryStream(OpeningStockWorkbook.Template(catalog))))
{
    var sheet=book.Worksheet(1);
    Check(sheet.Cell("B2").GetString()=="0001" && sheet.Cell("B2").DataType==XLDataType.Text,"Prefilled part number preserves zeros");
    for(var i=2;i<=421;i++)sheet.Cell(i,3).Value=1;
    sheet.Cell("D2").Value=0;
    sheet.Cell("E2").Value=12.345;
    sheet.Cell("D4").Value=2.5;
    using var buffer=new MemoryStream();book.SaveAs(buffer);buffer.Position=0;errors.Clear();
    var batch=OpeningStockWorkbook.Read(buffer,errors,default);
    Check(errors.Count==0 && batch.Count==420,"Single 420-item file, blank prefilled rows skipped");
    Check(batch[0] is {Brand:"AcDelco",PartNumber:"0001",UnitCost:0m,SellingPrice:12.345m},"Explicit zero cost and optional selling price");
    Check(batch[1].UnitCost==null && batch[1].SellingPrice==null,"Blank cost and selling price kept null");
    Check(batch[2].UnitCost==2.5m && batch[2].SellingPrice==null,"Cost-only input");
    sheet.Cell("E3").Value=1.0001;
    using var invalidSelling=new MemoryStream();book.SaveAs(invalidSelling);invalidSelling.Position=0;errors.Clear();
    OpeningStockWorkbook.Read(invalidSelling,errors,default);
    Check(errors.Any(x=>x.Contains("Row 3:")),"Reject invalid selling precision");
    sheet.Cell("E3").Clear();sheet.Cell("A3").Value=sheet.Cell("A2").Value;sheet.Cell("B3").Value=sheet.Cell("B2").Value;
    using var duplicate=new MemoryStream();book.SaveAs(duplicate);duplicate.Position=0;errors.Clear();
    OpeningStockWorkbook.Read(duplicate,errors,default);
    Check(errors.Any(x=>x.Contains("Row 3:")),"Reject duplicate brand plus part");
}
var known=new OpeningStockValueRow{Quantity=4,OpeningValue=12,ReversedQuantity=1,ReversedValue=3};
Check(known.EffectiveValue==9 && known.PostedUnitCost==3,"Historical effective value from stored movements");
var unknown=new OpeningStockValueRow{Quantity=4,OpeningValue=null,ReversedQuantity=1,ReversedValue=null};
Check(unknown.EffectiveValue==null && unknown.PostedUnitCost==null,"Unknown opening cost not zero");
unknown.ReversedQuantity=4;Check(unknown.EffectiveValue==0,"Fully reversed opening has zero effective value");
using var db=new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseSqlServer("Server=localhost;Database=DBGSP_AnwaarBabjee;Integrated Security=True;TrustServerCertificate=True").Options);
var migration=db.GetService<IMigrator>().GenerateScript("20261221100000_InvoiceProductDescription","20261221110000_BulkOpeningStock",MigrationsSqlGenerationOptions.Idempotent);
foreach(var marker in new[]{"CASE WHEN @Kind=1 THEN 5000 ELSE 100 END","CASE WHEN EXISTS(SELECT 1 FROM dbo.StockVouchers","@ownsTransaction","ISNULL(@Kind,0)<>1","OBJECT_DEFINITION", "DATALENGTH","CREATE OR ALTER","UPPER(LEFT(@core,15))","UPPER(LEFT(@wrapper,15))","WHILE LEFT(@core,1)","dbo.CanReopenStock"})
    Check(migration.Contains(marker),"Migration contract: "+marker);
Check(!migration.Contains("DROP TABLE")&&!migration.Contains("DELETE FROM dbo.StockMovements"),"Migration does not touch existing stock data");
Console.WriteLine($"PASS {checks} Opening Stock workbook, historical valuation and migration contract checks (no database).");
'@ | Set-Content (Join-Path $temp 'Program.cs') -Encoding UTF8
try {
    dotnet run --project (Join-Path $temp 'WorkbookTest.csproj') -c Release
    if ($LASTEXITCODE -ne 0) { throw "Opening Stock workbook checks failed." }
} finally {
    Remove-Item -LiteralPath $temp -Recurse -Force
}
