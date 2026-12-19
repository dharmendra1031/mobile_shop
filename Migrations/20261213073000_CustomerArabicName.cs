using Garage_spare_parts.Data;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Garage_spare_parts.Migrations;

[DbContext(typeof(AppDbContext))]
[Migration("20261213073000_CustomerArabicName")]
public sealed class CustomerArabicName : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(name:"ArabicName",table:"Customers",type:"nvarchar(150)",maxLength:150,nullable:true);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
        => throw new NotSupportedException("Preserve saved customer Arabic names.");
}
