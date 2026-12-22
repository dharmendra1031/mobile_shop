# Real SQL fixture, only a disposable GitHub Actions database; no merchant data.
$ErrorActionPreference='Stop'
$root=Split-Path $PSScriptRoot -Parent
$temp=Join-Path ([IO.Path]::GetTempPath()) ('MobileWhole_'+[Guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $temp | Out-Null
$project=[System.Security.SecurityElement]::Escape((Join-Path $root 'Garage_spare_parts.csproj'))
@"
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup><OutputType>Exe</OutputType><TargetFramework>net8.0</TargetFramework><ImplicitUsings>enable</ImplicitUsings><Nullable>enable</Nullable></PropertyGroup>
  <ItemGroup><ProjectReference Include="$project" /></ItemGroup>
</Project>
"@ | Set-Content (Join-Path $temp 'MobileWholeTest.csproj') -Encoding UTF8
@'
using Garage_spare_parts.Data;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using System.Text.RegularExpressions;
void Check(bool ok,string label){if(!ok)throw new Exception(label);Console.WriteLine("PASS "+label);}
var connection=Environment.GetEnvironmentVariable("MOBILE_STOCK_FIXTURE_SQL");
if(Environment.GetEnvironmentVariable("GITHUB_ACTIONS")!="true"||string.IsNullOrWhiteSpace(connection))throw new Exception("Only disposable GitHub SQL fixture authorized.");
var builder=new SqlConnectionStringBuilder(connection);
if(builder.DataSource!="localhost,1433"||builder.InitialCatalog!="master")throw new Exception("Unexpected fixture server.");
var dbName="mobile_stock_fixture_"+Guid.NewGuid().ToString("N");
await using var master=new SqlConnection(builder.ConnectionString);
for(var attempt=0;;attempt++){try{await master.OpenAsync();break;}catch(SqlException) when(attempt<29){await Task.Delay(2000);}}
async Task Exec(SqlConnection db,string sql){await using var cmd=db.CreateCommand();cmd.CommandText=sql;await cmd.ExecuteNonQueryAsync();}
async Task<decimal> Scalar(SqlConnection db,string sql){await using var cmd=db.CreateCommand();cmd.CommandText=sql;return Convert.ToDecimal(await cmd.ExecuteScalarAsync());}
await Exec(master,"CREATE DATABASE ["+dbName+"]");
try
{
 builder.InitialCatalog=dbName;
 await using var db=new SqlConnection(builder.ConnectionString);await db.OpenAsync();
 await Exec(db,"""
    CREATE TABLE dbo.Products(Id int PRIMARY KEY,UnitId int NOT NULL,ProductType int NOT NULL);
    CREATE TABLE dbo.Lookups(Id int PRIMARY KEY,Code nvarchar(30),Name nvarchar(150));
    CREATE TABLE dbo.StockBalances(BranchId int NOT NULL,ProductId int NOT NULL,Quantity decimal(18,3) NOT NULL,PRIMARY KEY(BranchId,ProductId));
    CREATE TABLE dbo.__EFMigrationsHistory(MigrationId nvarchar(150) NOT NULL PRIMARY KEY,ProductVersion nvarchar(32) NOT NULL);
    INSERT dbo.Lookups VALUES(1,N'1',N'Piece'),(2,N'M',N'Metre');
    INSERT dbo.Products VALUES(1,1,1),(2,1,0),(3,2,0);
    INSERT dbo.StockBalances VALUES(1,1,5),(1,2,5),(1,3,5);
    """);
 await Exec(db,"""
    CREATE PROCEDURE dbo.PostStockVoucherCore @ProductId int,@Quantity decimal(18,3),@Kind int=3,@negative bit=1,@ReturnId int=NULL
    AS
    BEGIN
      SET NOCOUNT ON;
      -- GarageERP:StockPosting dbo.RolePermissionClaims
      DECLARE @delta TABLE(BranchId int,ProductId int,Quantity decimal(18,3));
      INSERT @delta VALUES(1,@ProductId,@Quantity);
      IF (@Kind=7 OR @negative=0 OR @ReturnId IS NOT NULL) AND EXISTS(SELECT 1 FROM @delta d LEFT JOIN dbo.StockBalances b ON b.BranchId=d.BranchId AND b.ProductId=d.ProductId WHERE COALESCE(b.Quantity,0)+d.Quantity<0)
         THROW 51010,'Insufficient available stock.',1;
      UPDATE b SET Quantity=b.Quantity+d.Quantity FROM dbo.StockBalances b JOIN @delta d ON d.BranchId=b.BranchId AND d.ProductId=b.ProductId;
      SELECT 1;
    END
    """);
 using var context=new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseSqlServer(builder.ConnectionString).Options);
 var sql=context.GetService<IMigrator>().GenerateScript("20261222120000_MobileProductMaster","20261222130000_MobileWholeStock");
 foreach(var batch in Regex.Split(sql,@"^\s*GO\s*$",RegexOptions.Multiline|RegexOptions.IgnoreCase))if(!string.IsNullOrWhiteSpace(batch))await Exec(db,batch);
 async Task Reject(string query,int number,string label){
    try{await Exec(db,query);throw new Exception("Accepted "+label);}
    catch(SqlException e) when(e.Number==number){Console.WriteLine("PASS "+label);}
 }
 await Reject("EXEC dbo.PostStockVoucherCore 1,1.5",51007,"Mobile fractional receipt blocked");
 await Reject("EXEC dbo.PostStockVoucherCore 1,-1.5",51007,"Mobile fractional issue blocked");
 await Reject("EXEC dbo.PostStockVoucherCore 2,1.5",51007,"Numeric PCS code accessory fractional movement blocked");
 await Reject("EXEC dbo.PostStockVoucherCore 1,-6",51010,"Mobile negative stock blocked even when enabled globally");
 Check(await Scalar(db,"SELECT Quantity FROM dbo.StockBalances WHERE ProductId=1")==5,"Rejected movements leave stock unchanged");
 await Exec(db,"EXEC dbo.PostStockVoucherCore 1,-2; EXEC dbo.PostStockVoucherCore 3,1.5;");
 Check(await Scalar(db,"SELECT Quantity FROM dbo.StockBalances WHERE ProductId=1")==3,"Whole mobile sale accepted");
 Check(await Scalar(db,"SELECT Quantity FROM dbo.StockBalances WHERE ProductId=3")==6.5m,"Accessory metre fractional quantity preserved");
 Check(await MobileQuantityRules.HasFractionalPieceAsync(context,new[]{(1,1.5m),(3,2m)},default),"Controller helper blocks fractional mobile");
 Check(await MobileQuantityRules.HasFractionalPieceAsync(context,new[]{(2,1.5m)},default),"Controller helper detects numeric Piece master");
 Check(!await MobileQuantityRules.HasFractionalPieceAsync(context,new[]{(3,1.5m),(1,2m)},default),"Controller helper allows valid whole phone and fractional metre");
 await db.CloseAsync();
}
finally{SqlConnection.ClearAllPools();await Exec(master,"ALTER DATABASE ["+dbName+"] SET SINGLE_USER WITH ROLLBACK IMMEDIATE; DROP DATABASE ["+dbName+"];");}
'@ | Set-Content (Join-Path $temp 'Program.cs') -Encoding UTF8
try{
 & dotnet run --project (Join-Path $temp 'MobileWholeTest.csproj') -c Release
 if($LASTEXITCODE -ne 0){throw "Mobile whole-stock fixture failed."}
}finally{Remove-Item -LiteralPath $temp -Recurse -Force -ErrorAction SilentlyContinue}
