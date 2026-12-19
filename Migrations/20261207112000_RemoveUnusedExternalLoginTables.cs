using Microsoft.EntityFrameworkCore.Migrations;

namespace Garage_spare_parts.Migrations;

public partial class RemoveUnusedExternalLoginTables : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            IF EXISTS(SELECT 1 FROM dbo.UserLogins WITH (TABLOCKX,HOLDLOCK))
             OR EXISTS(SELECT 1 FROM dbo.UserTokens WITH (TABLOCKX,HOLDLOCK))
             THROW 52005,N'External login or provider token data exists. Review before removing unused tables.',1;
            """);
        migrationBuilder.DropTable(name: "UserLogins");
        migrationBuilder.DropTable(name: "UserTokens");
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            CREATE TABLE dbo.[UserLogins] (
                    [LoginProvider] nvarchar(450) NOT NULL,
                    [ProviderKey] nvarchar(450) NOT NULL,
                    [ProviderDisplayName] nvarchar(max) NULL,
                    [UserId] int NOT NULL,
                    CONSTRAINT [PK_UserLogins] PRIMARY KEY ([LoginProvider], [ProviderKey]),
                    CONSTRAINT [FK_UserLogins_Users_UserId] FOREIGN KEY ([UserId]) REFERENCES dbo.[Users] ([UserId]) ON DELETE CASCADE
                );
            CREATE TABLE dbo.[UserTokens] (
                    [UserId] int NOT NULL,
                    [LoginProvider] nvarchar(450) NOT NULL,
                    [Name] nvarchar(450) NOT NULL,
                    [Value] nvarchar(max) NULL,
                    CONSTRAINT [PK_UserTokens] PRIMARY KEY ([UserId], [LoginProvider], [Name]),
                    CONSTRAINT [FK_UserTokens_Users_UserId] FOREIGN KEY ([UserId]) REFERENCES dbo.[Users] ([UserId]) ON DELETE CASCADE
                );
            CREATE INDEX IX_UserLogins_UserId ON dbo.UserLogins(UserId);
            """);
    }
}
