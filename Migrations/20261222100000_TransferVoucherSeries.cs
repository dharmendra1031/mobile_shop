using Garage_spare_parts.Data;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Garage_spare_parts.Migrations;

[DbContext(typeof(AppDbContext))]
[Migration("20261222100000_TransferVoucherSeries")]
public sealed class TransferVoucherSeries : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        // Preserve existing voucher numbers, branch scope, cost allocation and all other numbering series.
        migrationBuilder.Sql("""
DECLARE @core nvarchar(max)=OBJECT_DEFINITION(OBJECT_ID(N'dbo.PostStockVoucherCore',N'P'));
IF @core IS NULL THROW 51906,'Stock core procedure missing or definition unavailable.',1;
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
    OR CHARINDEX(N'dbo.CanReopenStock',@core)=0
    THROW 51906,'Unexpected stock core definition. Review the installed procedure before transfer upgrade.',1;
-- Only inter-store transfer (kind 7) gets a distinct number. Source branch owns its sequence.
DECLARE @old nvarchar(500)=N'WHERE BranchId=@BranchId AND Kind=0;';
DECLARE @new nvarchar(700)=N'WHERE BranchId=@BranchId AND Kind=CASE WHEN @Kind=7 THEN 12 ELSE 0 END;';
IF DATALENGTH(@core)-DATALENGTH(REPLACE(@core,@old,N''))<>2*DATALENGTH(@old)
    THROW 51906,'Stock numbering anchors missing or repeated.',1;
SET @core=REPLACE(@core,@old,@new);
-- Posting still validates permission and source assignment; only receipt into the chosen active destination is allowed.
-- All other operations, including reversals, continue using the existing branch authorization rule.
SET @old=N'(@admin=0 AND NOT EXISTS(SELECT 1 FROM dbo.UserBranches ub WHERE ub.UserId=@UserId AND ub.BranchId=d.BranchId))';
SET @new=N'(@admin=0 AND NOT (@Kind=7 AND d.BranchId=@DestinationId) AND NOT EXISTS(SELECT 1 FROM dbo.UserBranches ub WHERE ub.UserId=@UserId AND ub.BranchId=d.BranchId))';
IF DATALENGTH(@core)-DATALENGTH(REPLACE(@core,@old,N''))<>DATALENGTH(@old)
    THROW 51906,'Stock branch authorization anchor missing or repeated.',1;
SET @core=REPLACE(@core,@old,@new);
-- Physical inventory cannot be transferred when it is unavailable, even if negative stock permits other operations.
SET @old=N'IF (@negative=0 OR @ReturnId IS NOT NULL) AND EXISTS(SELECT 1 FROM @delta';
SET @new=N'IF (@Kind=7 OR @negative=0 OR @ReturnId IS NOT NULL) AND EXISTS(SELECT 1 FROM @delta';
IF DATALENGTH(@core)-DATALENGTH(REPLACE(@core,@old,N''))<>DATALENGTH(@old)
    THROW 51906,'Stock quantity validation anchor missing or repeated.',1;
SET @core=REPLACE(@core,@old,@new);

DECLARE @series TABLE(BranchId int PRIMARY KEY,Prefix nvarchar(16),NextNumber bigint);
INSERT @series(BranchId,Prefix,NextNumber)
SELECT b.Id,p.Prefix,COALESCE(n.MaxUsed,0)+1
FROM dbo.Branches b
CROSS APPLY(SELECT CONCAT(N'TRF-',CASE WHEN LEN(b.Code) BETWEEN 1 AND 10 AND b.Code NOT LIKE N'%[^0-9]%' THEN b.Code ELSE CONVERT(nvarchar(10),b.Id) END,N'-') Prefix) p
OUTER APPLY(SELECT TOP(1) TRY_CONVERT(bigint,SUBSTRING(v.Number,LEN(p.Prefix)+1,32)) MaxUsed
 FROM dbo.StockVouchers v WHERE v.BranchId=b.Id AND LEFT(v.Number,LEN(p.Prefix))=p.Prefix
 ORDER BY MaxUsed DESC) n
WHERE NOT EXISTS(SELECT 1 FROM dbo.DocumentSeries d WHERE d.BranchId=b.Id AND d.Kind=12);
IF EXISTS(SELECT 1 FROM @series s JOIN dbo.DocumentSeries d ON d.BranchId=s.BranchId AND d.Kind=0 AND d.Prefix=s.Prefix)
    THROW 51906,'Transfer prefix conflicts with an existing stock series. Review numbering.',1;
IF EXISTS(SELECT 1 FROM @series WHERE NextNumber NOT BETWEEN 1 AND 999999998)
    THROW 51906,'Transfer number range exhausted.',1;
INSERT dbo.DocumentSeries(BranchId,Kind,Prefix,NextNumber,Digits)
SELECT BranchId,12,Prefix,CONVERT(int,NextNumber),6 FROM @series;
EXEC sys.sp_executesql @core;
""");
    }

    protected override void Down(MigrationBuilder migrationBuilder) =>
        throw new NotSupportedException("Preserve issued transfer numbers and posted inter-store vouchers.");
}
