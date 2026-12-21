# SQL migration contract only. Does not open a database connection.
$ErrorActionPreference='Stop'
$root=Split-Path $PSScriptRoot -Parent
$project=[System.Security.SecurityElement]::Escape((Join-Path $root 'Garage_spare_parts.csproj'))
$temp=Join-Path ([IO.Path]::GetTempPath()) ('OptionalExchange_'+[Guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $temp | Out-Null
@"
<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><OutputType>Exe</OutputType><TargetFramework>net8.0</TargetFramework><ImplicitUsings>enable</ImplicitUsings></PropertyGroup><ItemGroup><ProjectReference Include="$project" /></ItemGroup></Project>
"@ | Set-Content (Join-Path $temp 'Contract.csproj')
@'
using Garage_spare_parts.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using var db=new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseSqlServer("Server=localhost;Database=Test;Integrated Security=True;TrustServerCertificate=True").Options);
var sql=db.GetService<IMigrator>().GenerateScript("20261221110000_BulkOpeningStock","20261221120000_OptionalExchangeBrand",MigrationsSqlGenerationOptions.Idempotent);
foreach(var marker in new[]{"@ExchangeBrandName IS NULL AND @ExchangeBrandId IS NOT NULL","CONCAT_WS","Old battery","@CoreCount=1","CREATE OR ALTER","UPPER(LEFT(@sql,15))","DATALENGTH"})
    if(!sql.Contains(marker))throw new Exception("Missing exchange contract: "+marker);
if(sql.Contains("ALTER TABLE")||sql.Contains("DELETE FROM dbo.Sales")||sql.Contains("UPDATE dbo.SalesLines"))throw new Exception("Migration must preserve existing invoices.");
Console.WriteLine("PASS optional old-brand identity with one-battery, historical-data and SQL header guards (no SQL connection).");
'@ | Set-Content (Join-Path $temp 'Program.cs')
try {
    dotnet run --project (Join-Path $temp 'Contract.csproj') -c Release
    if($LASTEXITCODE -ne 0){throw "Optional exchange migration contract failed."}
} finally {Remove-Item -LiteralPath $temp -Recurse -Force}
