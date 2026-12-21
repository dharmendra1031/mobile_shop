using Garage_spare_parts.Data;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Garage_spare_parts.Migrations;

[DbContext(typeof(AppDbContext))]
[Migration("20261221130000_RetailExchangeIdentityIndex")]
public sealed class RetailExchangeIdentityIndex : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        // A retail core's identity is a descriptive label, not a unique serial number.
        // Keep the existing held-identity constraint for workshop/warranty custody.
        // Do not change historical records, token uniqueness, or invoice receipt guards.
        migrationBuilder.Sql("""
SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
SET ANSI_PADDING ON;
SET ANSI_WARNINGS ON;
SET CONCAT_NULL_YIELDS_NULL ON;
SET ARITHABORT ON;
SET NUMERIC_ROUNDABORT OFF;
DECLARE @table int=OBJECT_ID(N'dbo.BatteryCores',N'U'),@index int,@filter nvarchar(max);
IF @table IS NULL OR COL_LENGTH(N'dbo.BatteryCores',N'RetailLineId') IS NULL
    THROW 51906,'Retail battery custody schema missing.',1;
SELECT @index=i.index_id,@filter=UPPER(REPLACE(REPLACE(REPLACE(REPLACE(REPLACE(i.filter_definition,N'[',N''),N']',N''),N'(',N''),N')',N''),N' ',N''))
FROM sys.indexes i
WHERE i.object_id=@table AND i.name=N'UX_BatteryCores_HeldIdentity' AND i.is_unique=1 AND i.has_filter=1 AND i.is_disabled=0;
IF @index IS NULL OR @filter IS NULL OR @filter NOT IN(N'STATUS=1',N'STATUS=1ANDRETAILLINEIDISNULL')
    THROW 51906,'Unexpected battery custody index; inspect before upgrading.',1;
IF (SELECT COUNT(*) FROM sys.index_columns WHERE object_id=@table AND index_id=@index AND key_ordinal>0)<>2
    OR NOT EXISTS(SELECT 1 FROM sys.index_columns ic JOIN sys.columns c ON c.object_id=ic.object_id AND c.column_id=ic.column_id
                  WHERE ic.object_id=@table AND ic.index_id=@index AND ic.key_ordinal=1 AND c.name=N'BranchId')
    OR NOT EXISTS(SELECT 1 FROM sys.index_columns ic JOIN sys.columns c ON c.object_id=ic.object_id AND c.column_id=ic.column_id
                  WHERE ic.object_id=@table AND ic.index_id=@index AND ic.key_ordinal=2 AND c.name=N'Identity')
    THROW 51906,'Unexpected battery custody index keys; inspect before upgrading.',1;
IF @filter=N'STATUS=1'
BEGIN
    DROP INDEX UX_BatteryCores_HeldIdentity ON dbo.BatteryCores;
    CREATE UNIQUE INDEX UX_BatteryCores_HeldIdentity ON dbo.BatteryCores(BranchId,[Identity])
        WHERE Status=1 AND RetailLineId IS NULL;
END;
""");
    }

    protected override void Down(MigrationBuilder migrationBuilder) =>
        throw new NotSupportedException("Retail exchanges may now share labels; preserve posted custody records.");
}
