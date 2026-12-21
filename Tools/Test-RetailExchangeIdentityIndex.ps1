# Actual SQL Server fixture, not the customer's database.
$ErrorActionPreference='Stop'
$root=Split-Path $PSScriptRoot -Parent
$project=[System.Security.SecurityElement]::Escape((Join-Path $root 'Garage_spare_parts.csproj'))
$temp=Join-Path ([IO.Path]::GetTempPath()) ('RetailExchangeIndex_'+[Guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $temp | Out-Null
@"
<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><OutputType>Exe</OutputType><TargetFramework>net8.0</TargetFramework><ImplicitUsings>enable</ImplicitUsings></PropertyGroup><ItemGroup><ProjectReference Include="$project" /></ItemGroup></Project>
"@ | Set-Content (Join-Path $temp 'Contract.csproj')
@'
using Garage_spare_parts.Migrations;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore.Migrations.Operations;
var connection=Environment.GetEnvironmentVariable("RETAIL_EXCHANGE_TEST_SQL")??throw new Exception("Test SQL is required.");
var builder=new SqlConnectionStringBuilder(connection);
if(builder.DataSource!="localhost,1433"||builder.InitialCatalog!="master")throw new Exception("Only the CI-local SQL fixture may be used.");
using var db=new SqlConnection(builder.ConnectionString);
for(int i=0;;i++){try{db.Open();break;}catch(SqlException)when(i<30){Thread.Sleep(2000);}}
void Execute(string sql){using var cmd=new SqlCommand(sql,db);cmd.ExecuteNonQuery();}
object Scalar(string sql){using var cmd=new SqlCommand(sql,db);return cmd.ExecuteScalar()!;}
void Reject(string sql){try{Execute(sql);throw new Exception("Unexpected duplicate acceptance.");}catch(SqlException x)when(x.Number is 2601 or 2627){}}
var database="RetailExchangeFixture_"+Guid.NewGuid().ToString("N");
Execute("CREATE DATABASE ["+database+"]");
try{
    db.ChangeDatabase(database);
    Execute("""
SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
SET ANSI_PADDING ON;
SET ANSI_WARNINGS ON;
SET CONCAT_NULL_YIELDS_NULL ON;
SET ARITHABORT ON;
SET NUMERIC_ROUNDABORT OFF;
CREATE TABLE dbo.BatteryCores(
 Id int IDENTITY PRIMARY KEY,
 BranchId int NOT NULL,[Identity] nvarchar(150) NOT NULL,Status int NOT NULL,
 RetailLineId int NULL,RequestToken uniqueidentifier NOT NULL UNIQUE);
CREATE UNIQUE INDEX UX_BatteryCores_HeldIdentity ON dbo.BatteryCores(BranchId,[Identity]) WHERE Status=1;
INSERT dbo.BatteryCores(BranchId,[Identity],Status,RetailLineId,RequestToken)
 VALUES (1,N'Old battery',1,101,NEWID()),(1,N'Workshop-serial',1,NULL,NEWID());
""");
    var insert="INSERT dbo.BatteryCores(BranchId,[Identity],Status,RetailLineId,RequestToken) VALUES ";
    Reject(insert+"(1,N'Old battery',1,102,NEWID())");
    var migration=new RetailExchangeIdentityIndex();
    var sql=migration.UpOperations.OfType<SqlOperation>().Single().Sql;
    Execute(sql);
    // Same optional blank-label fallback, different retail invoices.
    Execute(insert+"(1,N'Old battery',1,102,NEWID()),(1,N'Bosch',1,103,NEWID()),(1,N'Bosch',1,104,NEWID())");
    Reject(insert+"(1,N'Workshop-serial',1,NULL,NEWID())");
    Execute(insert+"(2,N'Workshop-serial',1,NULL,NEWID()),(1,N'Workshop-serial',2,NULL,NEWID())");
    Reject("INSERT dbo.BatteryCores(BranchId,[Identity],Status,RetailLineId,RequestToken) SELECT 1,N'Duplicate token',1,105,RequestToken FROM dbo.BatteryCores WHERE RetailLineId=101");
    Execute(sql); // The manual hotfix/migration sequence is idempotent.
    if(Convert.ToInt32(Scalar("SELECT COUNT(*) FROM dbo.BatteryCores"))!=7)throw new Exception("Unexpected custody row count.");
    Console.WriteLine("PASS actual SQL: repeated unnamed/named retail labels, preserved workshop uniqueness, branch scope, disposed custody, token uniqueness, repeat migration and historical rows.");
}
finally{db.ChangeDatabase("master");Execute("DROP DATABASE ["+database+"]");}
'@ | Set-Content (Join-Path $temp 'Program.cs')
try{
    dotnet run --project (Join-Path $temp 'Contract.csproj') -c Release
    if($LASTEXITCODE -ne 0){throw 'Retail exchange SQL fixture failed.'}
}finally{Remove-Item -LiteralPath $temp -Recurse -Force}
