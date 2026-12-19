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

var checks = 0;
void Check(bool condition, string name)
{
    if (!condition) throw new Exception(name);
    checks++;
}
byte[] Edit(Action<IXLWorksheet> edit)
{
    using var book = new XLWorkbook(new MemoryStream(OpeningStockWorkbook.Template()));
    edit(book.Worksheet(1));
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
ExpectInvalid(Edit(sheet => sheet.Cell("A102").Value = "OVER-LIMIT"), "Row limit");
ExpectInvalid(new byte[] { 1, 2, 3 }, "Non-XLSX payload");
Console.WriteLine($"PASS {checks} Opening Stock workbook checks (no database).");
'@ | Set-Content (Join-Path $temp 'Program.cs') -Encoding UTF8
try {
    dotnet run --project (Join-Path $temp 'WorkbookTest.csproj') -c Release
    if ($LASTEXITCODE -ne 0) { throw "Opening Stock workbook checks failed." }
} finally {
    Remove-Item -LiteralPath $temp -Recurse -Force
}
