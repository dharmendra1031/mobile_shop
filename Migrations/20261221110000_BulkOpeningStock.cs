using Garage_spare_parts.Data;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Garage_spare_parts.Migrations;

[DbContext(typeof(AppDbContext))]
[Migration("20261221110000_BulkOpeningStock")]
public sealed class BulkOpeningStock : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
DECLARE @core nvarchar(max)=OBJECT_DEFINITION(OBJECT_ID(N'dbo.PostStockVoucherCore',N'P'));
IF @core IS NULL THROW 51906,'Stock core procedure missing or definition unavailable.',1;
-- SQL Server can retain CREATE, CREATE OR ALTER, or leading whitespace in stored definitions.
SET @core=REPLACE(@core,NCHAR(13)+NCHAR(10),NCHAR(10));
WHILE LEFT(@core,1) IN(N' ',NCHAR(9),NCHAR(10),NCHAR(13),NCHAR(65279)) SET @core=STUFF(@core,1,1,N'');
IF UPPER(LEFT(@core,15))=N'CREATE OR ALTER' SET @core=STUFF(@core,1,15,N'ALTER');
ELSE IF UPPER(LEFT(@core,7))=N'CREATE ' SET @core=STUFF(@core,1,6,N'ALTER');
IF (CHARINDEX(N'ALTER PROCEDURE DBO.POSTSTOCKVOUCHERCORE',UPPER(@core))<>1
    AND CHARINDEX(N'ALTER PROCEDURE [DBO].[POSTSTOCKVOUCHERCORE]',UPPER(@core))<>1
    AND CHARINDEX(N'ALTER PROC DBO.POSTSTOCKVOUCHERCORE',UPPER(@core))<>1
    AND CHARINDEX(N'ALTER PROC [DBO].[POSTSTOCKVOUCHERCORE]',UPPER(@core))<>1)
    OR CHARINDEX(N'GarageERP:StockPosting',@core)=0
    OR CHARINDEX(N'dbo.CanReopenStock',@core)=0
    OR CHARINDEX(N'dbo.RolePermissionClaims',@core)=0
    THROW 51906,'Unexpected stock core definition after header normalization. Review the installed procedure.',1;
DECLARE @old nvarchar(200)=N'IF (SELECT COUNT(*) FROM @items) NOT BETWEEN 1 AND 100';
DECLARE @new nvarchar(500)=N'IF (SELECT COUNT(*) FROM @items) NOT BETWEEN 1 AND (CASE WHEN @Kind=1 THEN 5000 ELSE 100 END)';
IF DATALENGTH(@core)-DATALENGTH(REPLACE(@core,@old,N''))<>DATALENGTH(@old)
    THROW 51906,'Opening stock line limit anchor missing or repeated.',1;
SET @core=REPLACE(@core,@old,@new);
SET @old=N'IF (SELECT COUNT(*) FROM @requested) NOT BETWEEN 1 AND 100';
SET @new=N'IF (SELECT COUNT(*) FROM @requested) NOT BETWEEN 1 AND (CASE WHEN EXISTS(SELECT 1 FROM dbo.StockVouchers WHERE Id=@OriginalId AND Kind=1) THEN 5000 ELSE 100 END)';
IF DATALENGTH(@core)-DATALENGTH(REPLACE(@core,@old,N''))<>DATALENGTH(@old)
    THROW 51906,'Opening stock reversal limit anchor missing or repeated.',1;
SET @core=REPLACE(@core,@old,@new);
EXEC sys.sp_executesql @core;

-- Opening stock and optional selling price changes must commit or roll back together.
-- Keep the normal wrapper transaction behavior for all other stock movements.
DECLARE @wrapper nvarchar(max)=OBJECT_DEFINITION(OBJECT_ID(N'dbo.PostStockVoucher',N'P'));
IF @wrapper IS NULL THROW 51906,'Stock wrapper procedure missing or definition unavailable.',1;
SET @wrapper=REPLACE(@wrapper,NCHAR(13)+NCHAR(10),NCHAR(10));
WHILE LEFT(@wrapper,1) IN(N' ',NCHAR(9),NCHAR(10),NCHAR(13),NCHAR(65279)) SET @wrapper=STUFF(@wrapper,1,1,N'');
IF UPPER(LEFT(@wrapper,15))=N'CREATE OR ALTER' SET @wrapper=STUFF(@wrapper,1,15,N'ALTER');
ELSE IF UPPER(LEFT(@wrapper,7))=N'CREATE ' SET @wrapper=STUFF(@wrapper,1,6,N'ALTER');
IF (CHARINDEX(N'ALTER PROCEDURE DBO.POSTSTOCKVOUCHER',UPPER(@wrapper))<>1
    AND CHARINDEX(N'ALTER PROCEDURE [DBO].[POSTSTOCKVOUCHER]',UPPER(@wrapper))<>1
    AND CHARINDEX(N'ALTER PROC DBO.POSTSTOCKVOUCHER',UPPER(@wrapper))<>1
    AND CHARINDEX(N'ALTER PROC [DBO].[POSTSTOCKVOUCHER]',UPPER(@wrapper))<>1)
    OR CHARINDEX(N'dbo.PostStockVoucherCore',@wrapper)=0
    THROW 51906,'Unexpected stock wrapper definition after header normalization.',1;
DECLARE @changes TABLE(Id int PRIMARY KEY,OldText nvarchar(200),NewText nvarchar(800));
INSERT @changes VALUES
(1,N'IF @@TRANCOUNT<>0 THROW 51000,''Stock posting requires its own transaction.'',1;',
    N'DECLARE @ownsTransaction bit=CASE WHEN @@TRANCOUNT=0 THEN 1 ELSE 0 END;
      IF @ownsTransaction=0 AND (ISNULL(@Kind,0)<>1 OR @@TRANCOUNT<>1 OR XACT_STATE()<>1)
          THROW 51000,''Unexpected stock transaction.'',1;'),
(2,N'SET TRANSACTION ISOLATION LEVEL SERIALIZABLE;',N'IF @ownsTransaction=1 SET TRANSACTION ISOLATION LEVEL SERIALIZABLE;'),
(3,N'BEGIN TRANSACTION;',N'IF @ownsTransaction=1 BEGIN TRANSACTION;'),
(4,N'COMMIT;',N'IF @ownsTransaction=1 COMMIT;'),
(5,N'IF XACT_STATE()<>0 ROLLBACK;',N'IF @ownsTransaction=1 AND XACT_STATE()<>0 ROLLBACK;');
DECLARE @i int=1,@a nvarchar(200),@b nvarchar(800);
WHILE @i<=5
BEGIN
    SELECT @a=OldText,@b=NewText FROM @changes WHERE Id=@i;
    IF DATALENGTH(@wrapper)-DATALENGTH(REPLACE(@wrapper,@a,N''))<>DATALENGTH(@a)
        THROW 51906,'Unexpected stock wrapper transaction anchor.',1;
    SET @wrapper=REPLACE(@wrapper,@a,@b);
    SET @i+=1;
END;
EXEC sys.sp_executesql @wrapper;
""");
    }

    protected override void Down(MigrationBuilder migrationBuilder) =>
        throw new NotSupportedException("Bulk opening vouchers must retain their reversal and atomic posting support.");
}
