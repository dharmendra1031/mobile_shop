using Garage_spare_parts.Data;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Garage_spare_parts.Migrations;
[DbContext(typeof(AppDbContext))]
[Migration("20261222130000_MobileWholeStock")]
public sealed class MobileWholeStock : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)=>migrationBuilder.Sql("""
        -- Do not silently repair existing balances or rewrite transaction history.
        IF EXISTS(SELECT 1 FROM dbo.StockBalances b JOIN dbo.Products p ON p.Id=b.ProductId
                  WHERE p.ProductType=1 AND (b.Quantity<0 OR b.Quantity<>ROUND(b.Quantity,0,1)))
            THROW 51906,'Review non-whole or negative mobile balances before upgrade.',1;

        DECLARE @core nvarchar(max)=OBJECT_DEFINITION(OBJECT_ID(N'dbo.PostStockVoucherCore',N'P'));
        IF @core IS NULL THROW 51906,'Stock core procedure missing.',1;
        SET @core=REPLACE(@core,NCHAR(13)+NCHAR(10),NCHAR(10));
        WHILE LEFT(@core,1) IN(N' ',NCHAR(9),NCHAR(10),NCHAR(13),NCHAR(65279)) SET @core=STUFF(@core,1,1,N'');
        IF UPPER(LEFT(@core,15))=N'CREATE OR ALTER' SET @core=STUFF(@core,1,15,N'ALTER');
        ELSE IF UPPER(LEFT(@core,7))=N'CREATE ' SET @core=STUFF(@core,1,6,N'ALTER');
        IF (CHARINDEX(N'ALTER PROCEDURE DBO.POSTSTOCKVOUCHERCORE',UPPER(@core))<>1
            AND CHARINDEX(N'ALTER PROCEDURE [DBO].[POSTSTOCKVOUCHERCORE]',UPPER(@core))<>1
            AND CHARINDEX(N'ALTER PROC DBO.POSTSTOCKVOUCHERCORE',UPPER(@core))<>1
            AND CHARINDEX(N'ALTER PROC [DBO].[POSTSTOCKVOUCHERCORE]',UPPER(@core))<>1)
            OR CHARINDEX(N'GarageERP:StockPosting',@core)=0
            OR CHARINDEX(N'dbo.RolePermissionClaims',@core)=0
            THROW 51906,'Unexpected stock core definition.',1;
        DECLARE @anchor nvarchar(200)=N'IF (@Kind=7 OR @negative=0 OR @ReturnId IS NOT NULL) AND EXISTS(SELECT 1 FROM @delta';
        IF DATALENGTH(@core)-DATALENGTH(REPLACE(@core,@anchor,N''))<>DATALENGTH(@anchor)
            THROW 51906,'Stock core validation anchor missing or ambiguous.',1;
        DECLARE @guard nvarchar(max)=N'IF EXISTS(SELECT 1 FROM @delta d JOIN dbo.Products p ON p.Id=d.ProductId
            JOIN dbo.Lookups u ON u.Id=p.UnitId
            WHERE (p.ProductType=1 OR u.Code=N''PCS'' OR UPPER(LTRIM(RTRIM(u.Name))) IN (N''PCS'',N''PIECE'',N''PIECES''))
              AND d.Quantity<>ROUND(d.Quantity,0,1))
            THROW 51007,''Whole mobile/PCS quantities required.'',1;
        IF EXISTS(SELECT 1 FROM @delta d JOIN dbo.Products p ON p.Id=d.ProductId
            LEFT JOIN dbo.StockBalances b ON b.BranchId=d.BranchId AND b.ProductId=d.ProductId
            WHERE p.ProductType=1 AND COALESCE(b.Quantity,0)+d.Quantity<0)
            THROW 51010,''Insufficient available mobile stock.'',1;
        ';
        SET @core=REPLACE(@core,@anchor,@guard+@anchor);
        EXEC sys.sp_executesql @core;
        """);
    protected override void Down(MigrationBuilder migrationBuilder)=>
        throw new NotSupportedException("Do not remove mobile stock integrity safeguards.");
}
