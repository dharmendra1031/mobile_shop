using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Garage_spare_parts.Migrations;

public partial class NumericIdentity : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            -- Execute in the EF migration transaction with application writers stopped.
            -- Existing databases require verified backup and isolated rehearsal.
            IF OBJECT_ID(N'dbo.Users', N'U') IS NOT NULL OR OBJECT_ID(N'dbo.Roles', N'U') IS NOT NULL
                THROW 51000, 'Numeric target tables already exist; review migration history.', 1;
            SELECT Id AS OldId, CONVERT(int, ROW_NUMBER() OVER (ORDER BY Id)) AS NewId INTO #UserMap FROM dbo.AspNetUsers;
            SELECT Id AS OldId, CONVERT(int, ROW_NUMBER() OVER (ORDER BY CASE WHEN NormalizedName=N'ADMIN' THEN 0 ELSE 1 END, Id)) AS NewId INTO #RoleMap FROM dbo.AspNetRoles;
            CREATE UNIQUE INDEX IX_UserMap_Old ON #UserMap(OldId);
            CREATE UNIQUE INDEX IX_RoleMap_Old ON #RoleMap(OldId);
            CREATE TABLE dbo.[Roles] (
                    [RoleId] int NOT NULL IDENTITY,
                    [Name] nvarchar(256) NULL,
                    [NormalizedName] nvarchar(256) NULL,
                    [ConcurrencyStamp] nvarchar(max) NULL,
                    CONSTRAINT [PK_Roles] PRIMARY KEY ([RoleId])
                );
            CREATE TABLE dbo.[Users] (
                    [UserId] int NOT NULL IDENTITY,
                    [UserName] nvarchar(256) NULL,
                    [NormalizedUserName] nvarchar(256) NULL,
                    [Email] nvarchar(256) NULL,
                    [NormalizedEmail] nvarchar(256) NULL,
                    [EmailConfirmed] bit NOT NULL,
                    [PasswordHash] nvarchar(max) NULL,
                    [SecurityStamp] nvarchar(max) NULL,
                    [ConcurrencyStamp] nvarchar(max) NULL,
                    [PhoneNumber] nvarchar(max) NULL,
                    [PhoneNumberConfirmed] bit NOT NULL,
                    [TwoFactorEnabled] bit NOT NULL,
                    [LockoutEnd] datetimeoffset NULL,
                    [LockoutEnabled] bit NOT NULL,
                    [AccessFailedCount] int NOT NULL,
                    CONSTRAINT [PK_Users] PRIMARY KEY ([UserId])
                );
            CREATE TABLE dbo.[RolePermissions] (
                    [Id] int NOT NULL IDENTITY,
                    [RoleId] int NOT NULL,
                    [ClaimType] nvarchar(max) NULL,
                    [ClaimValue] nvarchar(max) NULL,
                    CONSTRAINT [PK_RolePermissions] PRIMARY KEY ([Id]),
                    CONSTRAINT [FK_RolePermissions_Roles_RoleId] FOREIGN KEY ([RoleId]) REFERENCES dbo.[Roles] ([RoleId]) ON DELETE CASCADE
                );
            CREATE TABLE dbo.[UserClaims] (
                    [Id] int NOT NULL IDENTITY,
                    [UserId] int NOT NULL,
                    [ClaimType] nvarchar(max) NULL,
                    [ClaimValue] nvarchar(max) NULL,
                    CONSTRAINT [PK_UserClaims] PRIMARY KEY ([Id]),
                    CONSTRAINT [FK_UserClaims_Users_UserId] FOREIGN KEY ([UserId]) REFERENCES dbo.[Users] ([UserId]) ON DELETE CASCADE
                );
            CREATE TABLE dbo.[UserLogins] (
                    [LoginProvider] nvarchar(450) NOT NULL,
                    [ProviderKey] nvarchar(450) NOT NULL,
                    [ProviderDisplayName] nvarchar(max) NULL,
                    [UserId] int NOT NULL,
                    CONSTRAINT [PK_UserLogins] PRIMARY KEY ([LoginProvider], [ProviderKey]),
                    CONSTRAINT [FK_UserLogins_Users_UserId] FOREIGN KEY ([UserId]) REFERENCES dbo.[Users] ([UserId]) ON DELETE CASCADE
                );
            CREATE TABLE dbo.[UserRoles] (
                    [UserId] int NOT NULL,
                    [RoleId] int NOT NULL,
                    CONSTRAINT [PK_UserRoles] PRIMARY KEY ([UserId], [RoleId]),
                    CONSTRAINT [FK_UserRoles_Roles_RoleId] FOREIGN KEY ([RoleId]) REFERENCES dbo.[Roles] ([RoleId]) ON DELETE CASCADE,
                    CONSTRAINT [FK_UserRoles_Users_UserId] FOREIGN KEY ([UserId]) REFERENCES dbo.[Users] ([UserId]) ON DELETE CASCADE
                );
            CREATE TABLE dbo.[UserTokens] (
                    [UserId] int NOT NULL,
                    [LoginProvider] nvarchar(450) NOT NULL,
                    [Name] nvarchar(450) NOT NULL,
                    [Value] nvarchar(max) NULL,
                    CONSTRAINT [PK_UserTokens] PRIMARY KEY ([UserId], [LoginProvider], [Name]),
                    CONSTRAINT [FK_UserTokens_Users_UserId] FOREIGN KEY ([UserId]) REFERENCES dbo.[Users] ([UserId]) ON DELETE CASCADE
                );
            SET IDENTITY_INSERT dbo.[Roles] ON;
            INSERT dbo.[Roles] ([RoleId], [Name], [NormalizedName], [ConcurrencyStamp]) SELECT r.NewId, s.[Name], s.[NormalizedName], s.[ConcurrencyStamp] FROM dbo.[AspNetRoles] s JOIN #RoleMap r ON r.OldId=s.[Id];
            SET IDENTITY_INSERT dbo.[Roles] OFF;
            IF (SELECT COUNT_BIG(*) FROM dbo.[Roles]) <> (SELECT COUNT_BIG(*) FROM dbo.[AspNetRoles]) THROW 51001, 'Row count mismatch in Roles.', 1;
            SET IDENTITY_INSERT dbo.[Users] ON;
            INSERT dbo.[Users] ([UserId], [UserName], [NormalizedUserName], [Email], [NormalizedEmail], [EmailConfirmed], [PasswordHash], [SecurityStamp], [ConcurrencyStamp], [PhoneNumber], [PhoneNumberConfirmed], [TwoFactorEnabled], [LockoutEnd], [LockoutEnabled], [AccessFailedCount]) SELECT u.NewId, s.[UserName], s.[NormalizedUserName], s.[Email], s.[NormalizedEmail], s.[EmailConfirmed], s.[PasswordHash], s.[SecurityStamp], s.[ConcurrencyStamp], s.[PhoneNumber], s.[PhoneNumberConfirmed], s.[TwoFactorEnabled], s.[LockoutEnd], s.[LockoutEnabled], s.[AccessFailedCount] FROM dbo.[AspNetUsers] s JOIN #UserMap u ON u.OldId=s.[Id];
            SET IDENTITY_INSERT dbo.[Users] OFF;
            IF (SELECT COUNT_BIG(*) FROM dbo.[Users]) <> (SELECT COUNT_BIG(*) FROM dbo.[AspNetUsers]) THROW 51001, 'Row count mismatch in Users.', 1;
            SET IDENTITY_INSERT dbo.[RolePermissions] ON;
            INSERT dbo.[RolePermissions] ([Id], [RoleId], [ClaimType], [ClaimValue]) SELECT s.[Id], r.NewId, s.[ClaimType], s.[ClaimValue] FROM dbo.[AspNetRoleClaims] s JOIN #RoleMap r ON r.OldId=s.[RoleId];
            SET IDENTITY_INSERT dbo.[RolePermissions] OFF;
            IF (SELECT COUNT_BIG(*) FROM dbo.[RolePermissions]) <> (SELECT COUNT_BIG(*) FROM dbo.[AspNetRoleClaims]) THROW 51001, 'Row count mismatch in RolePermissions.', 1;
            SET IDENTITY_INSERT dbo.[UserClaims] ON;
            INSERT dbo.[UserClaims] ([Id], [UserId], [ClaimType], [ClaimValue]) SELECT s.[Id], u.NewId, s.[ClaimType], s.[ClaimValue] FROM dbo.[AspNetUserClaims] s JOIN #UserMap u ON u.OldId=s.[UserId];
            SET IDENTITY_INSERT dbo.[UserClaims] OFF;
            IF (SELECT COUNT_BIG(*) FROM dbo.[UserClaims]) <> (SELECT COUNT_BIG(*) FROM dbo.[AspNetUserClaims]) THROW 51001, 'Row count mismatch in UserClaims.', 1;
            INSERT dbo.[UserLogins] ([LoginProvider], [ProviderKey], [ProviderDisplayName], [UserId]) SELECT s.[LoginProvider], s.[ProviderKey], s.[ProviderDisplayName], u.NewId FROM dbo.[AspNetUserLogins] s JOIN #UserMap u ON u.OldId=s.[UserId];
            IF (SELECT COUNT_BIG(*) FROM dbo.[UserLogins]) <> (SELECT COUNT_BIG(*) FROM dbo.[AspNetUserLogins]) THROW 51001, 'Row count mismatch in UserLogins.', 1;
            INSERT dbo.[UserRoles] ([UserId], [RoleId]) SELECT u.NewId, r.NewId FROM dbo.[AspNetUserRoles] s JOIN #UserMap u ON u.OldId=s.[UserId] JOIN #RoleMap r ON r.OldId=s.[RoleId];
            IF (SELECT COUNT_BIG(*) FROM dbo.[UserRoles]) <> (SELECT COUNT_BIG(*) FROM dbo.[AspNetUserRoles]) THROW 51001, 'Row count mismatch in UserRoles.', 1;
            INSERT dbo.[UserTokens] ([UserId], [LoginProvider], [Name], [Value]) SELECT u.NewId, s.[LoginProvider], s.[Name], s.[Value] FROM dbo.[AspNetUserTokens] s JOIN #UserMap u ON u.OldId=s.[UserId];
            IF (SELECT COUNT_BIG(*) FROM dbo.[UserTokens]) <> (SELECT COUNT_BIG(*) FROM dbo.[AspNetUserTokens]) THROW 51001, 'Row count mismatch in UserTokens.', 1;
            IF EXISTS (SELECT 1 FROM dbo.AspNetUsers s JOIN #UserMap m ON m.OldId=s.Id JOIN dbo.Users u ON u.UserId=m.NewId
             WHERE ISNULL(s.PasswordHash,N'') <> ISNULL(u.PasswordHash,N'') OR ISNULL(s.NormalizedUserName,N'') <> ISNULL(u.NormalizedUserName,N''))
             THROW 51002, 'Identity account reconciliation failed.', 1;
            
            ALTER TABLE dbo.UserBranches DROP CONSTRAINT FK_UserBranches_AspNetUsers_UserId;
            DROP INDEX IX_UserBranches_UserId_BranchId ON dbo.UserBranches;
            EXEC sp_rename N'dbo.UserBranches.UserId', N'LegacyUserId', N'COLUMN';
            EXEC(N'ALTER TABLE dbo.UserBranches ADD UserId int NULL');
            EXEC(N'UPDATE b SET UserId=m.NewId FROM dbo.UserBranches b JOIN #UserMap m ON m.OldId=b.LegacyUserId');
            EXEC(N'IF EXISTS(SELECT 1 FROM dbo.UserBranches WHERE UserId IS NULL) THROW 51003, ''Unmapped branch assignment.'', 1;');
            EXEC(N'ALTER TABLE dbo.UserBranches ALTER COLUMN UserId int NOT NULL');
            EXEC(N'ALTER TABLE dbo.UserBranches DROP COLUMN LegacyUserId');
            EXEC(N'ALTER TABLE dbo.UserBranches WITH CHECK ADD CONSTRAINT FK_UserBranches_Users_UserId FOREIGN KEY(UserId) REFERENCES dbo.Users(UserId) ON DELETE CASCADE');
            EXEC(N'CREATE UNIQUE INDEX IX_UserBranches_UserId_BranchId ON dbo.UserBranches(UserId,BranchId)');
            
            -- Preserve historic string references separately; unknown/deleted accounts are not fabricated.
            EXEC sp_rename N'dbo.AccessAudits.ActorId', N'LegacyActorId', N'COLUMN';
            EXEC sp_rename N'dbo.AccessAudits.TargetId', N'LegacyTargetId', N'COLUMN';
            EXEC(N'ALTER TABLE dbo.AccessAudits ALTER COLUMN LegacyActorId nvarchar(450) NULL');
            EXEC(N'ALTER TABLE dbo.AccessAudits ALTER COLUMN LegacyTargetId nvarchar(450) NULL');
            EXEC(N'ALTER TABLE dbo.AccessAudits ADD ActorId int NULL, TargetId int NULL, TargetType nvarchar(20) NULL');
            EXEC(N'UPDATE a SET ActorId=m.NewId FROM dbo.AccessAudits a LEFT JOIN #UserMap m ON m.OldId=a.LegacyActorId');
            EXEC(N'UPDATE a SET TargetId=m.NewId, TargetType=N''User'' FROM dbo.AccessAudits a LEFT JOIN #UserMap m ON m.OldId=a.LegacyTargetId WHERE a.Action IN(N''User created'',N''User updated'',N''ChangePassword'')');
            EXEC(N'UPDATE a SET TargetId=m.NewId, TargetType=N''Role'' FROM dbo.AccessAudits a LEFT JOIN #RoleMap m ON m.OldId=a.LegacyTargetId WHERE a.Action IN(N''Role created'',N''Role updated'')');
            EXEC(N'UPDATE a SET TargetId=b.Id, TargetType=N''Branch'' FROM dbo.AccessAudits a LEFT JOIN dbo.Branches b ON b.Id=TRY_CONVERT(int,a.LegacyTargetId) WHERE a.Action IN(N''General settings saved'',N''Document numbering saved'',N''POS terminal saved'',N''Print profile saved'')');
            
            EXEC sp_rename N'dbo.ModuleChanges.UserId', N'LegacyUserId', N'COLUMN';
            EXEC(N'ALTER TABLE dbo.ModuleChanges ALTER COLUMN LegacyUserId nvarchar(450) NULL');
            EXEC(N'ALTER TABLE dbo.ModuleChanges ADD UserId int NULL');
            EXEC(N'UPDATE a SET UserId=m.NewId FROM dbo.ModuleChanges a LEFT JOIN #UserMap m ON m.OldId=a.LegacyUserId');
            EXEC sp_rename N'dbo.LoginAudits.UserId', N'LegacyUserId', N'COLUMN';
            EXEC(N'ALTER TABLE dbo.LoginAudits ADD UserId int NULL');
            EXEC(N'UPDATE a SET UserId=m.NewId FROM dbo.LoginAudits a LEFT JOIN #UserMap m ON m.OldId=a.LegacyUserId');
            
            EXEC sp_rename N'dbo.AccessAudits', N'AccessLog';
            EXEC sp_rename N'dbo.LoginAudits', N'LoginLog';
            EXEC sp_rename N'dbo.ModuleChanges', N'SettingsLog';
            EXEC sp_rename N'dbo.BusinessSettings', N'ModuleSettings';
            EXEC sp_rename N'dbo.PK_AccessAudits', N'PK_AccessLog', N'OBJECT';
            EXEC sp_rename N'dbo.PK_LoginAudits', N'PK_LoginLog', N'OBJECT';
            EXEC sp_rename N'dbo.PK_ModuleChanges', N'PK_SettingsLog', N'OBJECT';
            EXEC sp_rename N'dbo.PK_BusinessSettings', N'PK_ModuleSettings', N'OBJECT';
            
            CREATE INDEX IX_RolePermissions_RoleId ON dbo.RolePermissions(RoleId);
            CREATE INDEX IX_UserClaims_UserId ON dbo.UserClaims(UserId);
            CREATE INDEX IX_UserLogins_UserId ON dbo.UserLogins(UserId);
            CREATE INDEX IX_UserRoles_RoleId ON dbo.UserRoles(RoleId);
            CREATE INDEX EmailIndex ON dbo.Users(NormalizedEmail);
            CREATE UNIQUE INDEX UserNameIndex ON dbo.Users(NormalizedUserName) WHERE NormalizedUserName IS NOT NULL;
            CREATE UNIQUE INDEX RoleNameIndex ON dbo.Roles(NormalizedName) WHERE NormalizedName IS NOT NULL;
            
            -- Reconciled copies and new foreign keys are in place. Any unexpected dependency
            -- blocks the drop and rolls back the migration rather than losing data.
            DROP TABLE dbo.AspNetUserRoles, dbo.AspNetUserClaims, dbo.AspNetUserLogins, dbo.AspNetUserTokens, dbo.AspNetRoleClaims;
            DROP TABLE dbo.AspNetUsers, dbo.AspNetRoles;
            DROP TABLE #UserMap, #RoleMap;
            
            """);
    }

    protected override void Down(MigrationBuilder migrationBuilder) =>
        throw new System.NotSupportedException("Restore the verified pre-migration backup with the matching application version.");
}
