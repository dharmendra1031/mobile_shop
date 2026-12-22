using Garage_spare_parts.Data;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Garage_spare_parts.Migrations;

[DbContext(typeof(AppDbContext))]
[Migration("20261222120000_MobileProductMaster")]
public sealed class MobileProductMasterMigration:Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        // All existing quantity-only products remain accessories. No handset/IMEI rows are created.
        migrationBuilder.AddColumn<int>("ProductType","Products","int",nullable:false,defaultValue:0);
        migrationBuilder.AddColumn<string>("ModelName","Products","nvarchar(80)",maxLength:80,nullable:true);
        migrationBuilder.AddColumn<int>("RamGb","Products","int",nullable:true);
        migrationBuilder.AddColumn<int>("StorageGb","Products","int",nullable:true);
        migrationBuilder.AddColumn<string>("Color","Products","nvarchar(40)",maxLength:40,nullable:true);
        // WarrantyDays already exists (20261210010000_PartWarrantyCommission).
        migrationBuilder.Sql("""
            ALTER TABLE dbo.Products ADD CONSTRAINT CK_Products_RetailProductType CHECK (
                (ProductType=0 AND ModelName IS NULL AND RamGb IS NULL AND StorageGb IS NULL AND Color IS NULL)
                OR (ProductType=1 AND BrandId IS NOT NULL AND ModelName IS NOT NULL AND LEN(LTRIM(RTRIM(ModelName)))>0
                    AND (RamGb IS NULL OR RamGb BETWEEN 1 AND 128)
                    AND (StorageGb IS NULL OR StorageGb BETWEEN 1 AND 16384)));
            CREATE UNIQUE INDEX UX_Products_MobileVariant ON dbo.Products(BrandId,ModelName,RamGb,StorageGb,Color) WHERE ProductType=1;
            """);
    }

    protected override void Down(MigrationBuilder migrationBuilder)=>
        throw new NotSupportedException("Preserve product variant identities; restore the prior verified backup if required.");
}
