# Search contract and SQL translation only; no database connection.
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$project = [System.Security.SecurityElement]::Escape((Join-Path $root 'Garage_spare_parts.csproj'))
$source = [System.Security.SecurityElement]::Escape((Join-Path $root 'Data/PosProductSearch.cs'))
$temp = Join-Path ([IO.Path]::GetTempPath()) ('GarageProductSearch_' + [Guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $temp | Out-Null
@"
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup><OutputType>Exe</OutputType><TargetFramework>net8.0</TargetFramework><ImplicitUsings>enable</ImplicitUsings><Nullable>enable</Nullable></PropertyGroup>
  <ItemGroup><ProjectReference Include="$project" /><Compile Include="$source" Link="PosProductSearch.cs" /></ItemGroup>
</Project>
"@ | Set-Content (Join-Path $temp 'SearchTest.csproj') -Encoding UTF8
@'
using Garage_spare_parts.Data;
using Microsoft.EntityFrameworkCore;

var checks=0;
void Check(bool ok,string name)
{
    if(!ok) throw new Exception(name);
    checks++;
}
var query="Amaron 60 Ah 55D23L";
var terms=PosProductSearch.Terms(query);
Check(terms.SequenceEqual(new[]{"Amaron","60ah","55D23L"}),"Brand, capacity and model terms");
Check(PosProductSearch.Terms("  VARTA   varta\t60Ah ").SequenceEqual(new[]{"VARTA","60Ah"}),"Collapse spaces and duplicates");
Check(PosProductSearch.Terms("   ").Length==0,"Empty browse");
using var db=new AppDbContext(new DbContextOptionsBuilder<AppDbContext>()
    .UseSqlServer("Server=not-connected.invalid;Database=Garage_spare_parts;Integrated Security=true;").Options);
var results=PosProductSearch.Items(db,query,terms,false);
var sql=PosProductSearch.Order(results,query,terms).Take(30).ToQueryString();
Check(sql.Contains("LEFT JOIN") && sql.Contains("ArabicName") && sql.Contains("OEM",StringComparison.OrdinalIgnoreCase),"Real brand join and product part fields");
Check(sql.Contains("%[^0-9.,]60ah%") && sql.Contains("REPLACE") && sql.Contains("60ah%"),"Capacity is a bounded token, not an arbitrary substring");
Check(sql.Contains("Amaron") && sql.Contains("55D23L") && sql.Contains(" AND "),"All search terms translated");
Check(sql.Contains("ORDER BY CASE") && sql.Contains("THEN 0") && sql.Contains("THEN 1"),"Exact barcode and exact part have the highest priority");
Check(PosProductSearch.Order(PosProductSearch.Items(db,"",[],true),"",[]).Take(30).ToQueryString().Contains("ORDER BY"),"Empty browse retains deterministic ordering");
var filtered=PosProductSearch.Items(db,query,terms,false,17,29).ToQueryString();
Check(filtered.Contains("[BrandId] =") && filtered.Contains("[CategoryId] ="),"Brand and category filter the SQL query together");
var categoryOnly=PosProductSearch.Items(db,"",[],false,categoryId:29).ToQueryString();
Check(categoryOnly.Contains("[CategoryId] =") && !categoryOnly.Contains("[BrandId] = @"),"Category filter is independently optional");

Console.WriteLine($"PASS {checks} POS query checks (SQL translation, no database connection).");
'@ | Set-Content (Join-Path $temp 'Program.cs') -Encoding UTF8
try {
    dotnet run --project (Join-Path $temp 'SearchTest.csproj') -c Release
    if ($LASTEXITCODE -ne 0) { throw "POS product search checks failed." }
} finally {
    Remove-Item -LiteralPath $temp -Recurse -Force
}
