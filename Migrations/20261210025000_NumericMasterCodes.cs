using Garage_spare_parts.Data;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
namespace Garage_spare_parts.Migrations;
[DbContext(typeof(AppDbContext))]
[Migration("20261210025000_NumericMasterCodes")]
public sealed class NumericMasterCodes : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
IF OBJECT_ID(N'dbo.SeqCode_Branches',N'SO') IS NULL
BEGIN
 DECLARE @maxBranches bigint=(SELECT ISNULL(MAX(TRY_CONVERT(bigint,Code)),0) FROM dbo.Branches);
 SET @maxBranches=CASE WHEN @maxBranches<(SELECT ISNULL(MAX(Id),0) FROM dbo.Branches) THEN (SELECT ISNULL(MAX(Id),0) FROM dbo.Branches) ELSE @maxBranches END;
 IF @maxBranches<0 SET @maxBranches=0;
 IF @maxBranches>=2147483647 THROW 52204,'Numeric master code range exhausted.',1;
 DECLARE @createBranches nvarchar(400)=N'CREATE SEQUENCE dbo.SeqCode_Branches AS bigint START WITH '+CONVERT(nvarchar(20),@maxBranches+1)+N' INCREMENT BY 1 MAXVALUE 2147483647 NO CYCLE NO CACHE;';
 EXEC sys.sp_executesql @createBranches;
END;
IF OBJECT_ID(N'dbo.SeqCode_Customers',N'SO') IS NULL
BEGIN
 DECLARE @maxCustomers bigint=(SELECT ISNULL(MAX(TRY_CONVERT(bigint,Code)),0) FROM dbo.Customers);
 
 IF @maxCustomers<0 SET @maxCustomers=0;
 IF @maxCustomers>=9223372036854775806 THROW 52204,'Numeric master code range exhausted.',1;
 DECLARE @createCustomers nvarchar(400)=N'CREATE SEQUENCE dbo.SeqCode_Customers AS bigint START WITH '+CONVERT(nvarchar(20),@maxCustomers+1)+N' INCREMENT BY 1 NO CYCLE NO CACHE;';
 EXEC sys.sp_executesql @createCustomers;
END;
IF OBJECT_ID(N'dbo.SeqCode_Suppliers',N'SO') IS NULL
BEGIN
 DECLARE @maxSuppliers bigint=(SELECT ISNULL(MAX(TRY_CONVERT(bigint,Code)),0) FROM dbo.Suppliers);
 
 IF @maxSuppliers<0 SET @maxSuppliers=0;
 IF @maxSuppliers>=9223372036854775806 THROW 52204,'Numeric master code range exhausted.',1;
 DECLARE @createSuppliers nvarchar(400)=N'CREATE SEQUENCE dbo.SeqCode_Suppliers AS bigint START WITH '+CONVERT(nvarchar(20),@maxSuppliers+1)+N' INCREMENT BY 1 NO CYCLE NO CACHE;';
 EXEC sys.sp_executesql @createSuppliers;
END;
IF OBJECT_ID(N'dbo.SeqCode_Products',N'SO') IS NULL
BEGIN
 DECLARE @maxProducts bigint=(SELECT ISNULL(MAX(TRY_CONVERT(bigint,Code)),0) FROM dbo.Products);
 
 IF @maxProducts<0 SET @maxProducts=0;
 IF @maxProducts>=9223372036854775806 THROW 52204,'Numeric master code range exhausted.',1;
 DECLARE @createProducts nvarchar(400)=N'CREATE SEQUENCE dbo.SeqCode_Products AS bigint START WITH '+CONVERT(nvarchar(20),@maxProducts+1)+N' INCREMENT BY 1 NO CYCLE NO CACHE;';
 EXEC sys.sp_executesql @createProducts;
END;
IF OBJECT_ID(N'dbo.SeqCode_Technicians',N'SO') IS NULL
BEGIN
 DECLARE @maxTechnicians bigint=(SELECT ISNULL(MAX(TRY_CONVERT(bigint,Code)),0) FROM dbo.Technicians);
 
 IF @maxTechnicians<0 SET @maxTechnicians=0;
 IF @maxTechnicians>=9223372036854775806 THROW 52204,'Numeric master code range exhausted.',1;
 DECLARE @createTechnicians nvarchar(400)=N'CREATE SEQUENCE dbo.SeqCode_Technicians AS bigint START WITH '+CONVERT(nvarchar(20),@maxTechnicians+1)+N' INCREMENT BY 1 NO CYCLE NO CACHE;';
 EXEC sys.sp_executesql @createTechnicians;
END;
IF OBJECT_ID(N'dbo.SeqCode_GarageServices',N'SO') IS NULL
BEGIN
 DECLARE @maxGarageServices bigint=(SELECT ISNULL(MAX(TRY_CONVERT(bigint,Code)),0) FROM dbo.GarageServices);
 
 IF @maxGarageServices<0 SET @maxGarageServices=0;
 IF @maxGarageServices>=9223372036854775806 THROW 52204,'Numeric master code range exhausted.',1;
 DECLARE @createGarageServices nvarchar(400)=N'CREATE SEQUENCE dbo.SeqCode_GarageServices AS bigint START WITH '+CONVERT(nvarchar(20),@maxGarageServices+1)+N' INCREMENT BY 1 NO CYCLE NO CACHE;';
 EXEC sys.sp_executesql @createGarageServices;
END;
IF OBJECT_ID(N'dbo.SeqCode_ServicePackages',N'SO') IS NULL
BEGIN
 DECLARE @maxServicePackages bigint=(SELECT ISNULL(MAX(TRY_CONVERT(bigint,Code)),0) FROM dbo.ServicePackages);
 
 IF @maxServicePackages<0 SET @maxServicePackages=0;
 IF @maxServicePackages>=9223372036854775806 THROW 52204,'Numeric master code range exhausted.',1;
 DECLARE @createServicePackages nvarchar(400)=N'CREATE SEQUENCE dbo.SeqCode_ServicePackages AS bigint START WITH '+CONVERT(nvarchar(20),@maxServicePackages+1)+N' INCREMENT BY 1 NO CYCLE NO CACHE;';
 EXEC sys.sp_executesql @createServicePackages;
END;
IF OBJECT_ID(N'dbo.SeqCode_Lookup2',N'SO') IS NULL
BEGIN
 DECLARE @maxLookup2 bigint=(SELECT ISNULL(MAX(TRY_CONVERT(bigint,Code)),0) FROM dbo.Lookups WHERE Kind=2);
 
 IF @maxLookup2<0 SET @maxLookup2=0;
 IF @maxLookup2>=9223372036854775806 THROW 52204,'Numeric master code range exhausted.',1;
 DECLARE @createLookup2 nvarchar(400)=N'CREATE SEQUENCE dbo.SeqCode_Lookup2 AS bigint START WITH '+CONVERT(nvarchar(20),@maxLookup2+1)+N' INCREMENT BY 1 NO CYCLE NO CACHE;';
 EXEC sys.sp_executesql @createLookup2;
END;
IF OBJECT_ID(N'dbo.SeqCode_Lookup3',N'SO') IS NULL
BEGIN
 DECLARE @maxLookup3 bigint=(SELECT ISNULL(MAX(TRY_CONVERT(bigint,Code)),0) FROM dbo.Lookups WHERE Kind=3);
 
 IF @maxLookup3<0 SET @maxLookup3=0;
 IF @maxLookup3>=9223372036854775806 THROW 52204,'Numeric master code range exhausted.',1;
 DECLARE @createLookup3 nvarchar(400)=N'CREATE SEQUENCE dbo.SeqCode_Lookup3 AS bigint START WITH '+CONVERT(nvarchar(20),@maxLookup3+1)+N' INCREMENT BY 1 NO CYCLE NO CACHE;';
 EXEC sys.sp_executesql @createLookup3;
END;
IF OBJECT_ID(N'dbo.SeqCode_Lookup4',N'SO') IS NULL
BEGIN
 DECLARE @maxLookup4 bigint=(SELECT ISNULL(MAX(TRY_CONVERT(bigint,Code)),0) FROM dbo.Lookups WHERE Kind=4);
 
 IF @maxLookup4<0 SET @maxLookup4=0;
 IF @maxLookup4>=9223372036854775806 THROW 52204,'Numeric master code range exhausted.',1;
 DECLARE @createLookup4 nvarchar(400)=N'CREATE SEQUENCE dbo.SeqCode_Lookup4 AS bigint START WITH '+CONVERT(nvarchar(20),@maxLookup4+1)+N' INCREMENT BY 1 NO CYCLE NO CACHE;';
 EXEC sys.sp_executesql @createLookup4;
END;
IF OBJECT_ID(N'dbo.SeqCode_Lookup6',N'SO') IS NULL
BEGIN
 DECLARE @maxLookup6 bigint=(SELECT ISNULL(MAX(TRY_CONVERT(bigint,Code)),0) FROM dbo.Lookups WHERE Kind=6);
 
 IF @maxLookup6<0 SET @maxLookup6=0;
 IF @maxLookup6>=9223372036854775806 THROW 52204,'Numeric master code range exhausted.',1;
 DECLARE @createLookup6 nvarchar(400)=N'CREATE SEQUENCE dbo.SeqCode_Lookup6 AS bigint START WITH '+CONVERT(nvarchar(20),@maxLookup6+1)+N' INCREMENT BY 1 NO CYCLE NO CACHE;';
 EXEC sys.sp_executesql @createLookup6;
END;
IF OBJECT_ID(N'dbo.SeqCode_Lookup7',N'SO') IS NULL
BEGIN
 DECLARE @maxLookup7 bigint=(SELECT ISNULL(MAX(TRY_CONVERT(bigint,Code)),0) FROM dbo.Lookups WHERE Kind=7);
 
 IF @maxLookup7<0 SET @maxLookup7=0;
 IF @maxLookup7>=9223372036854775806 THROW 52204,'Numeric master code range exhausted.',1;
 DECLARE @createLookup7 nvarchar(400)=N'CREATE SEQUENCE dbo.SeqCode_Lookup7 AS bigint START WITH '+CONVERT(nvarchar(20),@maxLookup7+1)+N' INCREMENT BY 1 NO CYCLE NO CACHE;';
 EXEC sys.sp_executesql @createLookup7;
END;
IF OBJECT_ID(N'dbo.SeqCode_Lookup8',N'SO') IS NULL
BEGIN
 DECLARE @maxLookup8 bigint=(SELECT ISNULL(MAX(TRY_CONVERT(bigint,Code)),0) FROM dbo.Lookups WHERE Kind=8);
 
 IF @maxLookup8<0 SET @maxLookup8=0;
 IF @maxLookup8>=9223372036854775806 THROW 52204,'Numeric master code range exhausted.',1;
 DECLARE @createLookup8 nvarchar(400)=N'CREATE SEQUENCE dbo.SeqCode_Lookup8 AS bigint START WITH '+CONVERT(nvarchar(20),@maxLookup8+1)+N' INCREMENT BY 1 NO CYCLE NO CACHE;';
 EXEC sys.sp_executesql @createLookup8;
END;
IF OBJECT_ID(N'dbo.SeqCode_Lookup9',N'SO') IS NULL
BEGIN
 DECLARE @maxLookup9 bigint=(SELECT ISNULL(MAX(TRY_CONVERT(bigint,Code)),0) FROM dbo.Lookups WHERE Kind=9);
 
 IF @maxLookup9<0 SET @maxLookup9=0;
 IF @maxLookup9>=9223372036854775806 THROW 52204,'Numeric master code range exhausted.',1;
 DECLARE @createLookup9 nvarchar(400)=N'CREATE SEQUENCE dbo.SeqCode_Lookup9 AS bigint START WITH '+CONVERT(nvarchar(20),@maxLookup9+1)+N' INCREMENT BY 1 NO CYCLE NO CACHE;';
 EXEC sys.sp_executesql @createLookup9;
END;
IF OBJECT_ID(N'dbo.SeqCode_Lookup10',N'SO') IS NULL
BEGIN
 DECLARE @maxLookup10 bigint=(SELECT ISNULL(MAX(TRY_CONVERT(bigint,Code)),0) FROM dbo.Lookups WHERE Kind=10);
 
 IF @maxLookup10<0 SET @maxLookup10=0;
 IF @maxLookup10>=9223372036854775806 THROW 52204,'Numeric master code range exhausted.',1;
 DECLARE @createLookup10 nvarchar(400)=N'CREATE SEQUENCE dbo.SeqCode_Lookup10 AS bigint START WITH '+CONVERT(nvarchar(20),@maxLookup10+1)+N' INCREMENT BY 1 NO CYCLE NO CACHE;';
 EXEC sys.sp_executesql @createLookup10;
END;
""");
    }
    protected override void Down(MigrationBuilder migrationBuilder) => throw new NotSupportedException("Preserve issued master codes.");
}
