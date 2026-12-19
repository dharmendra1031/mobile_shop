using Garage_spare_parts.Data;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Garage_spare_parts.Migrations;
[DbContext(typeof(AppDbContext))]
[Migration("20261212015000_SparseRolePermissions")]
public sealed class SparseRolePermissions : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        // All-zero rows grant nothing. Preserve every actual grant and all master/transaction data.
        migrationBuilder.Sql("""
        DELETE FROM dbo.RolePermissions
        WHERE CanView=0 AND CanAdd=0 AND CanEdit=0 AND CanDelete=0 AND CanApprove=0 AND CanPost=0 AND CanReverse=0 AND CanPrint=0 AND CanReceive=0 AND CanExport=0 AND CanConsolidated=0 AND CanSettings=0;
        """);
        migrationBuilder.AddCheckConstraint(
            name:"CK_RPM_NonEmpty",table:"RolePermissions",
            sql:"CanView=1 OR CanAdd=1 OR CanEdit=1 OR CanDelete=1 OR CanApprove=1 OR CanPost=1 OR CanReverse=1 OR CanPrint=1 OR CanReceive=1 OR CanExport=1 OR CanConsolidated=1 OR CanSettings=1");
    }

    // Restoring the former empty-row representation does not restore or revoke any grants.
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropCheckConstraint(name:"CK_RPM_NonEmpty",table:"RolePermissions");
    }
}
