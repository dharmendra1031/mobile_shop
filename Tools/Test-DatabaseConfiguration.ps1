# Configuration only. Never opens a connection or creates a database.
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$project = [System.Security.SecurityElement]::Escape((Join-Path $root 'Garage_spare_parts.csproj'))
$temp = Join-Path ([IO.Path]::GetTempPath()) ('DatabaseConfig_' + [Guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $temp | Out-Null
@"
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup><OutputType>Exe</OutputType><TargetFramework>net8.0</TargetFramework><ImplicitUsings>enable</ImplicitUsings><Nullable>enable</Nullable></PropertyGroup>
  <ItemGroup><ProjectReference Include="$project" /></ItemGroup>
</Project>
"@ | Set-Content (Join-Path $temp 'ConfigTest.csproj') -Encoding UTF8
@'
using Garage_spare_parts.Data;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using System.Reflection;
using System.Text.Json;
using System.Xml.Linq;

var type=typeof(AppDbContext).Assembly.GetType("Garage_spare_parts.Data.DatabaseInitialization",true)!;
var read=type.GetMethod("ConnectionSettings",BindingFlags.NonPublic|BindingFlags.Static)!;
var quote=type.GetMethod("DatabaseIdentifier",BindingFlags.NonPublic|BindingFlags.Static)!;
SqlConnectionStringBuilder Settings(string name,string server="localhost",string attach="")
{
    var supplied=new SqlConnectionStringBuilder { DataSource=server, InitialCatalog=name,IntegratedSecurity=true,TrustServerCertificate=true,AttachDBFilename=attach };
    using var db=new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseSqlServer(supplied.ConnectionString).Options);
    return (SqlConnectionStringBuilder)read.Invoke(null,new object[]{db})!;
}
void Check(bool valid,string description){if(!valid)throw new Exception(description);Console.WriteLine("PASS "+description);}
void Reject(string name,string server="localhost",string attach="")
{
    try {Settings(name,server,attach);throw new Exception("Unsafe database accepted: "+name);}
    catch(TargetInvocationException e) when(e.InnerException is InvalidOperationException) {Console.WriteLine("PASS unsafe database rejected");}
}
foreach(var name in new[]{"mobile_shop","DBGSP_AnwaarBabjee","Test","Custom-Store 2026","Store]A"})
{
    var cfg=Settings(name);
    Check(cfg.InitialCatalog==name && cfg.DataSource=="localhost","Configured name retained: "+name);
}
Reject("");Reject("master");Reject("MODEL");Reject("msdb");Reject("tempdb");Reject("distribution");
Reject("Test","(localdb)\\MSSQLLocalDB");Reject("Test",attach:"test.mdf");
Check((string)quote.Invoke(null,new object[]{"A]B"})! == "[A]]B]","SQL identifier escaping");
var source=File.ReadAllText(args[0]);
Check(!source.Contains("ExistingDatabaseName") && !source.Contains("DBGSP_AnwaarBabjee"),"No hardcoded application database");
Check(source.Contains("DB_ID(@databaseName)") && source.Contains("CREATE DATABASE {DatabaseIdentifier(databaseName)}") &&
      source.Contains("BACKUP DATABASE {DatabaseIdentifier(databaseName)}") && source.Contains("RESTORE VERIFYONLY"),
      "Creation, backup and migration protection use selected database");
using var configured=JsonDocument.Parse(File.ReadAllText(args[1]));
var defaultConnection=new SqlConnectionStringBuilder(configured.RootElement.GetProperty("ConnectionStrings").GetProperty("DefaultConnection").GetString());
Check(defaultConnection.InitialCatalog=="mobile_shop","Mobile Shop default database isolated");
var project=XDocument.Load(args[2]);
Check(project.Descendants("UserSecretsId").Single().Value=="mobile_shop-development","Mobile Shop user secrets isolated");
var publish=XDocument.Load(args[3]);
Check(publish.Descendants("PublishUrl").Single().Value.EndsWith("mobile_shop",StringComparison.OrdinalIgnoreCase),"Mobile Shop publish destination isolated");
Console.WriteLine("Database configuration contract verified without a SQL connection.");
'@ | Set-Content (Join-Path $temp 'Program.cs') -Encoding UTF8
try {
    dotnet run --project (Join-Path $temp 'ConfigTest.csproj') -c Release -- (Join-Path $root 'Data/DatabaseInitialization.cs') (Join-Path $root 'appsettings.json') (Join-Path $root 'Garage_spare_parts.csproj') (Join-Path $root 'Properties/PublishProfiles/FolderProfile.pubxml')
    if ($LASTEXITCODE -ne 0) { throw "Database configuration check failed." }
} finally {
    Remove-Item -LiteralPath $temp -Recurse -Force
}
