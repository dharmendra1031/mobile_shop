using Microsoft.EntityFrameworkCore.Migrations;

namespace Garage_spare_parts.Migrations;

public partial class RemoveUnusedUserClaims : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            IF EXISTS(SELECT 1 FROM dbo.UserClaims WITH (TABLOCKX,HOLDLOCK))
             THROW 52007,N'Per-user claims exist. Review before removing this unused table.',1;
            """);
        migrationBuilder.DropTable(name: "UserClaims");
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            CREATE TABLE dbo.[UserClaims] (
                    [Id] int NOT NULL IDENTITY,
                    [UserId] int NOT NULL,
                    [ClaimType] nvarchar(max) NULL,
                    [ClaimValue] nvarchar(max) NULL,
                    CONSTRAINT [PK_UserClaims] PRIMARY KEY ([Id]),
                    CONSTRAINT [FK_UserClaims_Users_UserId] FOREIGN KEY ([UserId]) REFERENCES dbo.[Users] ([UserId]) ON DELETE CASCADE
                );
            CREATE INDEX IX_UserClaims_UserId ON dbo.UserClaims(UserId);
            """);
    }
}
