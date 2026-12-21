# Run actual production helper in an isolated in-memory console; no database connection.
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$temp = Join-Path ([IO.Path]::GetTempPath()) ('PosCodeTest_' + [Guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $temp | Out-Null
$project = [System.Security.SecurityElement]::Escape((Join-Path $root 'Garage_spare_parts.csproj'))
@"
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup><OutputType>Exe</OutputType><TargetFramework>net8.0</TargetFramework><ImplicitUsings>enable</ImplicitUsings><Nullable>enable</Nullable></PropertyGroup>
  <ItemGroup><ProjectReference Include="$project" /></ItemGroup>
</Project>
"@ | Set-Content (Join-Path $temp 'PosCodeTest.csproj') -Encoding UTF8
@'
using Garage_spare_parts.Data;
void Check(string branch,string[] existing,string? expected)
{
    var actual=MasterCodes.NextPosCode(branch,existing);
    if(actual!=expected) throw new Exception($"Branch {branch}: expected {expected}, got {actual}");
    Console.WriteLine($"PASS {branch}: {actual ?? "limit reached"}");
}
Check("1",[],"101");
Check("2",[],"201");
Check("2",["201"],"202");
Check("2",["201","202"],"203");
Check("12",["1201"],"1202");
Check("2",["1"],"202");
Check("2",["1","202","KNET"],"203");
Check("2",["201","205"],"206");
Check("2",["299"],null);
Check("DEV",["DEV01"],"DEV02");
Check("2",["101"],"201");
'@ | Set-Content (Join-Path $temp 'Program.cs') -Encoding UTF8
try {
    & dotnet run --project (Join-Path $temp 'PosCodeTest.csproj') -c Release
    if($LASTEXITCODE -ne 0) { throw "POS code generation test failed." }
} finally {
    Remove-Item -LiteralPath $temp -Recurse -Force -ErrorAction SilentlyContinue
}
