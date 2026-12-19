using Garage_spare_parts.Data;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
namespace Garage_spare_parts.Migrations;
[DbContext(typeof(AppDbContext))]
[Migration("20261212013000_UserProfileDetails")]
public sealed class UserProfileDetails : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(name:"Name",table:"Users",type:"nvarchar(150)",maxLength:150,nullable:true);
        migrationBuilder.AddColumn<string>(name:"ArabicName",table:"Users",type:"nvarchar(150)",maxLength:150,nullable:true);
        migrationBuilder.AddColumn<string>(name:"Mobile",table:"Users",type:"nvarchar(8)",maxLength:8,nullable:true);
        migrationBuilder.AddColumn<string>(name:"Address",table:"Users",type:"nvarchar(250)",maxLength:250,nullable:true);
    }
    protected override void Down(MigrationBuilder migrationBuilder)=>throw new NotSupportedException("Preserve saved user profile details.");
}
