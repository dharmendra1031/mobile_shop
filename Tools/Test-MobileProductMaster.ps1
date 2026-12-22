# Product rule, Excel, and optional disposable SQL migration fixture.
$ErrorActionPreference='Stop'
$root=Split-Path $PSScriptRoot -Parent
$temp=Join-Path ([IO.Path]::GetTempPath()) ('MobileProduct_'+[Guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $temp | Out-Null
$project=[System.Security.SecurityElement]::Escape((Join-Path $root 'Garage_spare_parts.csproj'))
@"
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup><OutputType>Exe</OutputType><TargetFramework>net8.0</TargetFramework><ImplicitUsings>enable</ImplicitUsings><Nullable>enable</Nullable></PropertyGroup>
  <ItemGroup><ProjectReference Include="$project" /></ItemGroup>
</Project>
"@ | Set-Content (Join-Path $temp 'MobileProductTest.csproj') -Encoding UTF8
@'
using Garage_spare_parts.Data;
using Garage_spare_parts.Models;
using ClosedXML.Excel;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using System.Text.RegularExpressions;
void Check(bool ok,string label){if(!ok)throw new Exception(label);Console.WriteLine("PASS "+label);}
var mobile=new Product{ProductType=RetailProductType.Mobile,BrandId=1,ModelName="Galaxy S26",RamGb=8,StorageGb=256,Color="Black",WarrantyDays=365};
Check(MobileProductRules.Prepare(mobile).Count==0 && mobile.Name=="Galaxy S26 · 8GB RAM · 256GB · Black" && mobile.ArabicName==mobile.Name,"Mobile variant display works in existing quantity-based lists");
var other=new Product{ProductType=RetailProductType.Mobile,BrandId=1,ModelName="Galaxy S26",RamGb=8,StorageGb=512,Color="Black"};
Check(MobileProductRules.Prepare(other).Count==0 && !MobileProductRules.SameIdentity(mobile,other),"Storage variants are distinct items");
var accessory=new Product{ProductType=RetailProductType.Accessory,Name="USB Cable",ModelName="Unneeded",RamGb=8,StorageGb=128,Color="Black"};
Check(MobileProductRules.Prepare(accessory).Count==0 && accessory.ModelName==null && !accessory.RamGb.HasValue && !accessory.StorageGb.HasValue && accessory.Color==null,"Accessory has no mobile specs");
Check(MobileProductRules.Prepare(new Product{ProductType=RetailProductType.Mobile}).Count>=2,"Mobile model and brand required");
Check(MobileProductRules.IsPiece("1","Piece") && MobileProductRules.IsPiece("PCS","Other") && !MobileProductRules.IsPiece("KG","Kilogram"),"Numeric PCS master code supported");
using(var wb=new XLWorkbook(new MemoryStream(ProductWorkbook.Template())))
{
    var ws=wb.Worksheet(1);
    var headers=ProductWorkbook.Headers;
    void Set(int row,string field,string value)=>ws.Cell(row,Array.IndexOf(headers,field)+1).Value=value;
    void Num(int row,string field,double value)=>ws.Cell(row,Array.IndexOf(headers,field)+1).Value=value;
    Set(2,"Code","0001");Set(2,"ProductType","Mobile");Set(2,"ModelNumber","Galaxy S26");Num(2,"RamGb",8);Num(2,"StorageGb",256);Set(2,"Color","Black");
    Set(2,"BrandCode","1");Set(2,"CategoryCode","1");Set(2,"UnitCode","PCS");Set(2,"Barcode","000123");Num(2,"PurchasePrice",100);Num(2,"SellingPrice",125.1239);Num(2,"WarrantyDays",365);
    Set(3,"ProductType","Accessories");Set(3,"ItemName","USB Cable");Set(3,"CategoryCode","2");Set(3,"UnitCode","PCS");Num(3,"PurchasePrice",1);Num(3,"SellingPrice",3);
    using var file=new MemoryStream();wb.SaveAs(file);file.Position=0;var errors=new List<string>();var rows=ProductWorkbook.Read(file,BarcodeFormat.Code128,errors);
    Check(errors.Count==0&&rows.Count==2&&rows[0].Item.ProductType==RetailProductType.Mobile&&rows[0].Item.ModelName=="Galaxy S26"&&rows[0].Item.Barcode=="000123"&&rows[0].Item.SellingPrice==125.123m&&rows[0].Item.WarrantyDays==365&&rows[1].Item.ProductType==RetailProductType.Accessory,"Excel template round-trips both types, leading zeros, prices and warranty");
}
var connection=Environment.GetEnvironmentVariable("MOBILE_PRODUCT_FIXTURE_SQL");
using var context=new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseSqlServer("Server=localhost;Database=fixture;Integrated Security=True;TrustServerCertificate=True").Options);
var sql=context.GetService<IMigrator>().GenerateScript("20261222110000_MobileShopMode","20261222120000_MobileProductMaster");
Check(sql.Contains("UX_Products_MobileVariant")&&!sql.Contains("IMEI",StringComparison.OrdinalIgnoreCase)&&!sql.Contains("ADD [WarrantyDays]"),"Migration has unique variant guard, no IMEI table and does not recreate warranty column");
if(string.IsNullOrEmpty(connection))return;
if(Environment.GetEnvironmentVariable("GITHUB_ACTIONS")!="true")throw new Exception("SQL fixture only runs on disposable GitHub Actions container.");
var builder=new SqlConnectionStringBuilder(connection);
if(builder.DataSource!="localhost,1433"||builder.InitialCatalog!="master")throw new Exception("Unexpected fixture server.");
var dbName="mobile_product_fixture_"+Guid.NewGuid().ToString("N");
await using var master=new SqlConnection(builder.ConnectionString);
for(var attempt=0;;attempt++){try{await master.OpenAsync();break;}catch(SqlException) when(attempt<29){await Task.Delay(2000);}}
async Task Exec(SqlConnection conn,string command){await using var cmd=conn.CreateCommand();cmd.CommandText=command;await cmd.ExecuteNonQueryAsync();}
async Task<int> Scalar(SqlConnection conn,string command){await using var cmd=conn.CreateCommand();cmd.CommandText=command;return Convert.ToInt32(await cmd.ExecuteScalarAsync());}
await Exec(master,"CREATE DATABASE ["+dbName+"]");
try
{
 builder.InitialCatalog=dbName;await using var db=new SqlConnection(builder.ConnectionString);await db.OpenAsync();
 await Exec(db,"CREATE TABLE dbo.Products(Id int IDENTITY PRIMARY KEY, BrandId int NULL, WarrantyDays int NULL); CREATE TABLE dbo.__EFMigrationsHistory(MigrationId nvarchar(150) NOT NULL PRIMARY KEY, ProductVersion nvarchar(32) NOT NULL); INSERT dbo.Products(BrandId,WarrantyDays) VALUES(1,365);");
 foreach(var batch in Regex.Split(sql,@"^\s*GO\s*$",RegexOptions.Multiline|RegexOptions.IgnoreCase))if(!string.IsNullOrWhiteSpace(batch))await Exec(db,batch);
 Check(await Scalar(db,"SELECT COUNT(*) FROM dbo.Products WHERE ProductType=0 AND WarrantyDays=365")==1,"Existing product and historical warranty preserved");
 await Exec(db,"INSERT dbo.Products(BrandId,ProductType,ModelName,RamGb,StorageGb,Color) VALUES(1,1,N'Galaxy S26',8,256,N'Black'),(1,1,N'Galaxy S26',8,512,N'Black');");
 Check(await Scalar(db,"SELECT COUNT(*) FROM dbo.Products WHERE ProductType=1")==2,"Different variants persist");
 async Task Rejected(string command,int number,string label)
 {
    try{await Exec(db,command);throw new Exception("Incorrectly accepted: "+label);}
    catch(SqlException e) when(e.Number==number||number==2601&&e.Number==2627){Console.WriteLine("PASS "+label);}
 }
 await Rejected("INSERT dbo.Products(BrandId,ProductType,ModelName,RamGb,StorageGb,Color) VALUES(1,1,N'Galaxy S26',8,256,N'Black');",2601,"Duplicate mobile variant rejected by SQL");
 await Rejected("INSERT dbo.Products(BrandId,ProductType,ModelName) VALUES(NULL,1,N'No Brand');",547,"Mobile brand SQL guard");
 await Rejected("INSERT dbo.Products(ProductType,RamGb) VALUES(0,8);",547,"Accessory spec SQL guard");
 Check(await Scalar(db,"SELECT COUNT(*) FROM sys.columns WHERE object_id=OBJECT_ID(N'dbo.Products') AND name LIKE '%IMEI%'")==0,"No IMEI storage");
 await db.CloseAsync();
}
finally{SqlConnection.ClearAllPools();await Exec(master,"ALTER DATABASE ["+dbName+"] SET SINGLE_USER WITH ROLLBACK IMMEDIATE; DROP DATABASE ["+dbName+"];");}
'@ | Set-Content (Join-Path $temp 'Program.cs') -Encoding UTF8
try {
 & dotnet run --project (Join-Path $temp 'MobileProductTest.csproj') -c Release
 if($LASTEXITCODE -ne 0){throw "Mobile product tests failed."}
} finally {Remove-Item -LiteralPath $temp -Recurse -Force -ErrorAction SilentlyContinue}
