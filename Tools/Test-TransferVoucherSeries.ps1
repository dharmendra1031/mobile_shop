# Disposable SQL Server CI fixture; never connect to a customer database.
$ErrorActionPreference='Stop'
$root=Split-Path $PSScriptRoot -Parent
$project=[System.Security.SecurityElement]::Escape((Join-Path $root 'Garage_spare_parts.csproj'))
$temp=Join-Path ([IO.Path]::GetTempPath()) ('TransferSeries_'+[Guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $temp | Out-Null
@"
<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><OutputType>Exe</OutputType><TargetFramework>net8.0</TargetFramework><ImplicitUsings>enable</ImplicitUsings><Nullable>enable</Nullable></PropertyGroup><ItemGroup><ProjectReference Include="$project" /></ItemGroup></Project>
"@ | Set-Content (Join-Path $temp 'Contract.csproj')
@'
using Garage_spare_parts.Migrations;
using Garage_spare_parts.Data;
using Garage_spare_parts.Models;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore.Migrations.Operations;
var builder=new SqlConnectionStringBuilder(Environment.GetEnvironmentVariable("TRANSFER_TEST_SQL")??throw new Exception("Test SQL is required."));
if(builder.DataSource!="localhost,1433"||builder.InitialCatalog!="master")throw new Exception("Only CI-local SQL is permitted.");
if(!AccessControl.IsManagerCostRole("MANAGER") || !AccessControl.IsManagerCostRole("BRANCH MANAGER") || AccessControl.IsManagerCostRole("CASHIER") || AccessControl.IsManagerCostRole("STOREKEEPER") || AccessControl.IsManagerCostRole(null))throw new Exception("Cost role allow-list contract.");
if((int)DocumentKind.StockTransfer!=12 || MasterCodes.NewSeries(2,"2",DocumentKind.StockTransfer).Prefix!="TRF-2-")throw new Exception("New branch number series contract.");
using var db=new SqlConnection(builder.ConnectionString);
for(int i=0;;i++){try{db.Open();break;}catch(SqlException)when(i<30){Thread.Sleep(2000);}}
void Execute(string sql){using var cmd=new SqlCommand(sql,db);cmd.ExecuteNonQuery();}
object Scalar(string sql){using var cmd=new SqlCommand(sql,db);return cmd.ExecuteScalar()!;}
void Equal(string sql,string expected){var actual=Convert.ToString(Scalar(sql),System.Globalization.CultureInfo.InvariantCulture);if(actual!=expected)throw new Exception($"Expected {expected}; got {actual}: {sql}");}
void Reject(string sql,int code){try{Execute(sql);throw new Exception("Unexpected posting acceptance.");}catch(SqlException x)when(x.Number==code){}}
var database="TransferFixture_"+Guid.NewGuid().ToString("N");
Execute("CREATE DATABASE ["+database+"]");
try{
 db.ChangeDatabase(database);
 Execute("""
CREATE TABLE dbo.Branches(Id int PRIMARY KEY,Code nvarchar(24),Active bit);
CREATE TABLE dbo.UserBranches(UserId int,BranchId int,PRIMARY KEY(UserId,BranchId));
CREATE TABLE dbo.DocumentSeries(BranchId int,Kind int,Prefix nvarchar(16),NextNumber int,Digits int,RowVersion rowversion,PRIMARY KEY(BranchId,Kind));
CREATE TABLE dbo.StockVouchers(Id int IDENTITY PRIMARY KEY,BranchId int,DestinationId int NULL,Kind int,Number nvarchar(32),UNIQUE(BranchId,Number));
CREATE TABLE dbo.StockBalances(BranchId int,ProductId int,Quantity decimal(18,3),PRIMARY KEY(BranchId,ProductId));
INSERT dbo.Branches VALUES(1,N'1',1),(2,N'2',1),(3,N'3',0);
INSERT dbo.UserBranches VALUES(7,1);
INSERT dbo.DocumentSeries(BranchId,Kind,Prefix,NextNumber,Digits) VALUES(1,0,N'STK',15,6),(2,0,N'STK',1,6);
INSERT dbo.StockBalances VALUES(1,10,5),(2,10,1),(3,10,0);
INSERT dbo.StockVouchers(BranchId,DestinationId,Kind,Number) VALUES(1,2,7,N'STK000014');
""");
 // A deliberately small procedure fixture with the identical production anchors.
 // No fake claim that the entire ERP accounting database was exercised.
 Execute("""
CREATE PROCEDURE dbo.PostStockVoucherCore @BranchId int,@DestinationId int=NULL,@Kind int,@UserId int,@Qty decimal(18,3),@negative bit=0,@ReturnId int=NULL
AS
BEGIN
 -- GarageERP:StockPosting dbo.RolePermissionClaims dbo.CanReopenStock
 SET NOCOUNT ON;
 DECLARE @admin bit=0;
 IF @UserId<>7 THROW 51004,'Stock permission denied.',1;
 IF @Kind=7 AND (@DestinationId IS NULL OR @DestinationId=@BranchId) THROW 51001,'Invalid stock voucher.',1;
 DECLARE @delta TABLE(BranchId int,ProductId int,Quantity decimal(18,3));
 INSERT @delta VALUES(@BranchId,10,-@Qty);
 IF @Kind IN(7,8) INSERT @delta VALUES(@DestinationId,10,@Qty);
 IF EXISTS(SELECT 1 FROM @delta d LEFT JOIN dbo.Branches b ON b.Id=d.BranchId AND b.Active=1 WHERE b.Id IS NULL OR (@admin=0 AND NOT EXISTS(SELECT 1 FROM dbo.UserBranches ub WHERE ub.UserId=@UserId AND ub.BranchId=d.BranchId)))
    THROW 51004,'Branch access denied.',1;
 IF (@negative=0 OR @ReturnId IS NOT NULL) AND EXISTS(SELECT 1 FROM @delta d LEFT JOIN dbo.StockBalances b ON b.BranchId=d.BranchId AND b.ProductId=d.ProductId WHERE COALESCE(b.Quantity,0)+d.Quantity<0)
    THROW 51010,'Insufficient available stock.',1;
 DECLARE @prefix nvarchar(16),@next int,@digits int,@number nvarchar(32),@text nvarchar(10);
 SELECT @prefix=Prefix,@next=NextNumber,@digits=Digits FROM dbo.DocumentSeries WITH(UPDLOCK) WHERE BranchId=@BranchId AND Kind=0;
 IF @next IS NULL OR @next>=999999999 THROW 51011,'Configure available stock document numbering.',1;
 SET @text=CONVERT(nvarchar(10),@next);
 SET @number=@prefix+REPLICATE(N'0',CASE WHEN @digits>LEN(@text) THEN @digits-LEN(@text) ELSE 0 END)+@text;
 UPDATE dbo.DocumentSeries SET NextNumber=NextNumber+1 WHERE BranchId=@BranchId AND Kind=0;
 INSERT dbo.StockVouchers(BranchId,DestinationId,Kind,Number) VALUES(@BranchId,@DestinationId,@Kind,@number);
 UPDATE b SET Quantity=b.Quantity+d.Quantity FROM dbo.StockBalances b JOIN @delta d ON d.BranchId=b.BranchId AND d.ProductId=b.ProductId;
END
""");
 Reject("EXEC dbo.PostStockVoucherCore 1,2,7,7,2",51004);
 var migration=new TransferVoucherSeries();
 Execute(migration.UpOperations.OfType<SqlOperation>().Single().Sql);
 Equal("SELECT COUNT(*) FROM dbo.DocumentSeries WHERE Kind=12","3");
 Equal("SELECT Prefix FROM dbo.DocumentSeries WHERE Kind=12 AND BranchId=1","TRF-1-");
 Equal("SELECT NextNumber FROM dbo.DocumentSeries WHERE Kind=0 AND BranchId=1","15");
 Execute("EXEC dbo.PostStockVoucherCore 1,2,7,7,2");
 Equal("SELECT Number FROM dbo.StockVouchers WHERE Id=2","TRF-1-000001");
 Equal("SELECT CONVERT(int,Quantity) FROM dbo.StockBalances WHERE BranchId=1","3");
 Equal("SELECT CONVERT(int,Quantity) FROM dbo.StockBalances WHERE BranchId=2","3");
 Reject("EXEC dbo.PostStockVoucherCore 2,1,7,7,1",51004);
 Reject("EXEC dbo.PostStockVoucherCore 1,3,7,7,1",51004);
 Reject("EXEC dbo.PostStockVoucherCore 1,2,7,8,1",51004);
 Reject("EXEC dbo.PostStockVoucherCore 1,1,7,7,1",51001);
 Reject("EXEC dbo.PostStockVoucherCore 1,2,7,7,4,1",51010);
 Reject("EXEC dbo.PostStockVoucherCore 1,2,8,7,1",51004);
 Equal("SELECT NextNumber FROM dbo.DocumentSeries WHERE Kind=12 AND BranchId=1","2");
 Equal("SELECT NextNumber FROM dbo.DocumentSeries WHERE Kind=0 AND BranchId=1","15");
 Execute("EXEC dbo.PostStockVoucherCore 1,NULL,3,7,4,1");
 Equal("SELECT Number FROM dbo.StockVouchers WHERE Id=3","STK000015");
 Equal("SELECT Number FROM dbo.StockVouchers WHERE Id=1","STK000014");
 Equal("SELECT NextNumber FROM dbo.DocumentSeries WHERE Kind=12 AND BranchId=1","2");
 Equal("SELECT NextNumber FROM dbo.DocumentSeries WHERE Kind=0 AND BranchId=1","16");
 Console.WriteLine("PASS SQL migration fixture: historical number preserved, separate branch series, authorized source only, active destination transfer, insufficient stock block, no generic authorization bypass.");
}finally{db.ChangeDatabase("master");Execute("DROP DATABASE ["+database+"]");}
'@ | Set-Content (Join-Path $temp 'Program.cs')
try{
    dotnet run --project (Join-Path $temp 'Contract.csproj') -c Release
    if($LASTEXITCODE -ne 0){throw 'Transfer numbering SQL fixture failed.'}
}finally{Remove-Item -LiteralPath $temp -Recurse -Force}
