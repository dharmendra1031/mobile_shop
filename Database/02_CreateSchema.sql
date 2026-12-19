SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
GO

IF OBJECT_ID(N'[__EFMigrationsHistory]') IS NULL
BEGIN
    CREATE TABLE [__EFMigrationsHistory] (
        [MigrationId] nvarchar(150) NOT NULL,
        [ProductVersion] nvarchar(32) NOT NULL,
        CONSTRAINT [PK___EFMigrationsHistory] PRIMARY KEY ([MigrationId])
    );
END;
GO

BEGIN TRANSACTION;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261205100232_InitialSchema'
)
BEGIN
    CREATE TABLE [AccessAudits] (
        [Id] bigint NOT NULL IDENTITY,
        [ActorId] nvarchar(450) NOT NULL,
        [TargetId] nvarchar(450) NOT NULL,
        [Action] nvarchar(60) NOT NULL,
        [Details] nvarchar(max) NULL,
        [ChangedUtc] datetime2 NOT NULL,
        CONSTRAINT [PK_AccessAudits] PRIMARY KEY ([Id])
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261205100232_InitialSchema'
)
BEGIN
    CREATE TABLE [AspNetRoles] (
        [Id] nvarchar(450) NOT NULL,
        [Name] nvarchar(256) NULL,
        [NormalizedName] nvarchar(256) NULL,
        [ConcurrencyStamp] nvarchar(max) NULL,
        CONSTRAINT [PK_AspNetRoles] PRIMARY KEY ([Id])
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261205100232_InitialSchema'
)
BEGIN
    CREATE TABLE [AspNetUsers] (
        [Id] nvarchar(450) NOT NULL,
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
        CONSTRAINT [PK_AspNetUsers] PRIMARY KEY ([Id])
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261205100232_InitialSchema'
)
BEGIN
    CREATE TABLE [Branches] (
        [Id] int NOT NULL IDENTITY,
        [Code] nvarchar(30) NOT NULL,
        [Name] nvarchar(150) NOT NULL,
        [ArabicName] nvarchar(150) NULL,
        [Phone] nvarchar(30) NULL,
        [Address] nvarchar(250) NULL,
        [Active] bit NOT NULL,
        [RowVersion] rowversion NULL,
        CONSTRAINT [PK_Branches] PRIMARY KEY ([Id])
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261205100232_InitialSchema'
)
BEGIN
    CREATE TABLE [BusinessSettings] (
        [Id] int NOT NULL,
        [SpareParts] bit NOT NULL,
        [Garage] bit NOT NULL,
        [Inventory] bit NOT NULL,
        [Purchase] bit NOT NULL,
        [Sales] bit NOT NULL,
        [Customer] bit NOT NULL,
        [Vehicle] bit NOT NULL,
        [Accounting] bit NOT NULL,
        [Reports] bit NOT NULL,
        [Notifications] bit NOT NULL,
        [GeneralService] bit NOT NULL,
        [Mechanical] bit NOT NULL,
        [Electrical] bit NOT NULL,
        [ComputerDiagnosis] bit NOT NULL,
        [AirConditioning] bit NOT NULL,
        [TyreWheel] bit NOT NULL,
        [Battery] bit NOT NULL,
        [BodyPaint] bit NOT NULL,
        [WashDetailing] bit NOT NULL,
        [MobileGarage] bit NOT NULL,
        [RowVersion] rowversion NULL,
        CONSTRAINT [PK_BusinessSettings] PRIMARY KEY ([Id])
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261205100232_InitialSchema'
)
BEGIN
    CREATE TABLE [Companies] (
        [Id] int NOT NULL,
        [Name] nvarchar(150) NOT NULL,
        [ArabicName] nvarchar(150) NULL,
        [Phone] nvarchar(30) NULL,
        [Email] nvarchar(150) NULL,
        [Address] nvarchar(250) NULL,
        [TaxNumber] nvarchar(50) NULL,
        [RowVersion] rowversion NULL,
        CONSTRAINT [PK_Companies] PRIMARY KEY ([Id])
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261205100232_InitialSchema'
)
BEGIN
    CREATE TABLE [Customers] (
        [Id] int NOT NULL IDENTITY,
        [Code] nvarchar(30) NOT NULL,
        [Name] nvarchar(150) NOT NULL,
        [Mobile] nvarchar(30) NULL,
        [WhatsApp] nvarchar(30) NULL,
        [Email] nvarchar(150) NULL,
        [Address] nvarchar(250) NULL,
        [Notes] nvarchar(500) NULL,
        [Active] bit NOT NULL,
        [RowVersion] rowversion NULL,
        CONSTRAINT [PK_Customers] PRIMARY KEY ([Id])
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261205100232_InitialSchema'
)
BEGIN
    CREATE TABLE [GarageServices] (
        [Id] int NOT NULL IDENTITY,
        [Code] nvarchar(30) NOT NULL,
        [Name] nvarchar(150) NOT NULL,
        [ArabicName] nvarchar(150) NULL,
        [Module] int NOT NULL,
        [LabourCharge] decimal(18,3) NOT NULL,
        [ServicePrice] decimal(18,3) NOT NULL,
        [EstimatedMinutes] int NOT NULL,
        [WarrantyDays] int NOT NULL,
        [Active] bit NOT NULL,
        [RowVersion] rowversion NULL,
        CONSTRAINT [PK_GarageServices] PRIMARY KEY ([Id])
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261205100232_InitialSchema'
)
BEGIN
    CREATE TABLE [Lookups] (
        [Id] int NOT NULL IDENTITY,
        [Kind] int NOT NULL,
        [ParentId] int NULL,
        [Code] nvarchar(30) NOT NULL,
        [Name] nvarchar(150) NOT NULL,
        [ArabicName] nvarchar(150) NULL,
        [Active] bit NOT NULL,
        [Rate] decimal(7,3) NULL,
        [RowVersion] rowversion NULL,
        CONSTRAINT [PK_Lookups] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_Lookups_Lookups_ParentId] FOREIGN KEY ([ParentId]) REFERENCES [Lookups] ([Id]) ON DELETE NO ACTION
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261205100232_InitialSchema'
)
BEGIN
    CREATE TABLE [ModuleChanges] (
        [Id] bigint NOT NULL IDENTITY,
        [Module] nvarchar(40) NOT NULL,
        [OldValue] bit NOT NULL,
        [NewValue] bit NOT NULL,
        [UserId] nvarchar(450) NOT NULL,
        [ChangedUtc] datetime2 NOT NULL,
        CONSTRAINT [PK_ModuleChanges] PRIMARY KEY ([Id])
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261205100232_InitialSchema'
)
BEGIN
    CREATE TABLE [Suppliers] (
        [Id] int NOT NULL IDENTITY,
        [Code] nvarchar(30) NOT NULL,
        [Name] nvarchar(150) NOT NULL,
        [ContactPerson] nvarchar(100) NULL,
        [Mobile] nvarchar(30) NULL,
        [WhatsApp] nvarchar(30) NULL,
        [Email] nvarchar(150) NULL,
        [Address] nvarchar(250) NULL,
        [TaxNumber] nvarchar(50) NULL,
        [PaymentTerms] nvarchar(100) NULL,
        [CreditLimit] decimal(18,3) NOT NULL,
        [Notes] nvarchar(500) NULL,
        [Active] bit NOT NULL,
        [RowVersion] rowversion NULL,
        CONSTRAINT [PK_Suppliers] PRIMARY KEY ([Id])
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261205100232_InitialSchema'
)
BEGIN
    CREATE TABLE [Technicians] (
        [Id] int NOT NULL IDENTITY,
        [Code] nvarchar(30) NOT NULL,
        [Name] nvarchar(150) NOT NULL,
        [Mobile] nvarchar(30) NULL,
        [Specialization] nvarchar(150) NULL,
        [CommissionRate] decimal(7,3) NULL,
        [Active] bit NOT NULL,
        [RowVersion] rowversion NULL,
        CONSTRAINT [PK_Technicians] PRIMARY KEY ([Id])
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261205100232_InitialSchema'
)
BEGIN
    CREATE TABLE [AspNetRoleClaims] (
        [Id] int NOT NULL IDENTITY,
        [RoleId] nvarchar(450) NOT NULL,
        [ClaimType] nvarchar(max) NULL,
        [ClaimValue] nvarchar(max) NULL,
        CONSTRAINT [PK_AspNetRoleClaims] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_AspNetRoleClaims_AspNetRoles_RoleId] FOREIGN KEY ([RoleId]) REFERENCES [AspNetRoles] ([Id]) ON DELETE CASCADE
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261205100232_InitialSchema'
)
BEGIN
    CREATE TABLE [AspNetUserClaims] (
        [Id] int NOT NULL IDENTITY,
        [UserId] nvarchar(450) NOT NULL,
        [ClaimType] nvarchar(max) NULL,
        [ClaimValue] nvarchar(max) NULL,
        CONSTRAINT [PK_AspNetUserClaims] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_AspNetUserClaims_AspNetUsers_UserId] FOREIGN KEY ([UserId]) REFERENCES [AspNetUsers] ([Id]) ON DELETE CASCADE
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261205100232_InitialSchema'
)
BEGIN
    CREATE TABLE [AspNetUserLogins] (
        [LoginProvider] nvarchar(450) NOT NULL,
        [ProviderKey] nvarchar(450) NOT NULL,
        [ProviderDisplayName] nvarchar(max) NULL,
        [UserId] nvarchar(450) NOT NULL,
        CONSTRAINT [PK_AspNetUserLogins] PRIMARY KEY ([LoginProvider], [ProviderKey]),
        CONSTRAINT [FK_AspNetUserLogins_AspNetUsers_UserId] FOREIGN KEY ([UserId]) REFERENCES [AspNetUsers] ([Id]) ON DELETE CASCADE
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261205100232_InitialSchema'
)
BEGIN
    CREATE TABLE [AspNetUserRoles] (
        [UserId] nvarchar(450) NOT NULL,
        [RoleId] nvarchar(450) NOT NULL,
        CONSTRAINT [PK_AspNetUserRoles] PRIMARY KEY ([UserId], [RoleId]),
        CONSTRAINT [FK_AspNetUserRoles_AspNetRoles_RoleId] FOREIGN KEY ([RoleId]) REFERENCES [AspNetRoles] ([Id]) ON DELETE CASCADE,
        CONSTRAINT [FK_AspNetUserRoles_AspNetUsers_UserId] FOREIGN KEY ([UserId]) REFERENCES [AspNetUsers] ([Id]) ON DELETE CASCADE
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261205100232_InitialSchema'
)
BEGIN
    CREATE TABLE [AspNetUserTokens] (
        [UserId] nvarchar(450) NOT NULL,
        [LoginProvider] nvarchar(450) NOT NULL,
        [Name] nvarchar(450) NOT NULL,
        [Value] nvarchar(max) NULL,
        CONSTRAINT [PK_AspNetUserTokens] PRIMARY KEY ([UserId], [LoginProvider], [Name]),
        CONSTRAINT [FK_AspNetUserTokens_AspNetUsers_UserId] FOREIGN KEY ([UserId]) REFERENCES [AspNetUsers] ([Id]) ON DELETE CASCADE
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261205100232_InitialSchema'
)
BEGIN
    CREATE TABLE [UserBranches] (
        [Id] int NOT NULL IDENTITY,
        [UserId] nvarchar(450) NOT NULL,
        [BranchId] int NOT NULL,
        CONSTRAINT [PK_UserBranches] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_UserBranches_AspNetUsers_UserId] FOREIGN KEY ([UserId]) REFERENCES [AspNetUsers] ([Id]) ON DELETE CASCADE,
        CONSTRAINT [FK_UserBranches_Branches_BranchId] FOREIGN KEY ([BranchId]) REFERENCES [Branches] ([Id]) ON DELETE NO ACTION
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261205100232_InitialSchema'
)
BEGIN
    CREATE TABLE [Vehicles] (
        [Id] int NOT NULL IDENTITY,
        [Number] nvarchar(30) NOT NULL,
        [CustomerId] int NULL,
        [MakeId] int NOT NULL,
        [ModelId] int NOT NULL,
        [Year] int NULL,
        [Variant] nvarchar(100) NULL,
        [Vin] nvarchar(50) NULL,
        [EngineNumber] nvarchar(50) NULL,
        [Colour] nvarchar(50) NULL,
        [CurrentKm] int NOT NULL,
        [RegistrationExpiry] datetime2 NULL,
        [InsuranceExpiry] datetime2 NULL,
        [Active] bit NOT NULL,
        [RowVersion] rowversion NULL,
        CONSTRAINT [PK_Vehicles] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_Vehicles_Customers_CustomerId] FOREIGN KEY ([CustomerId]) REFERENCES [Customers] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_Vehicles_Lookups_MakeId] FOREIGN KEY ([MakeId]) REFERENCES [Lookups] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_Vehicles_Lookups_ModelId] FOREIGN KEY ([ModelId]) REFERENCES [Lookups] ([Id]) ON DELETE NO ACTION
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261205100232_InitialSchema'
)
BEGIN
    CREATE TABLE [Products] (
        [Id] int NOT NULL IDENTITY,
        [Code] nvarchar(30) NOT NULL,
        [Name] nvarchar(150) NOT NULL,
        [ArabicName] nvarchar(150) NULL,
        [Barcode] nvarchar(64) NOT NULL,
        [BarcodeFormat] int NOT NULL,
        [OemNumber] nvarchar(64) NULL,
        [AlternateNumber] nvarchar(64) NULL,
        [CategoryId] int NOT NULL,
        [SubcategoryId] int NULL,
        [BrandId] int NULL,
        [UnitId] int NOT NULL,
        [SupplierId] int NULL,
        [PurchasePrice] decimal(18,3) NOT NULL,
        [SellingPrice] decimal(18,3) NOT NULL,
        [MinimumStock] decimal(18,3) NOT NULL,
        [MaximumStock] decimal(18,3) NULL,
        [VehicleCompatibility] nvarchar(500) NULL,
        [Active] bit NOT NULL,
        [RowVersion] rowversion NULL,
        CONSTRAINT [PK_Products] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_Products_Lookups_BrandId] FOREIGN KEY ([BrandId]) REFERENCES [Lookups] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_Products_Lookups_CategoryId] FOREIGN KEY ([CategoryId]) REFERENCES [Lookups] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_Products_Lookups_SubcategoryId] FOREIGN KEY ([SubcategoryId]) REFERENCES [Lookups] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_Products_Lookups_UnitId] FOREIGN KEY ([UnitId]) REFERENCES [Lookups] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_Products_Suppliers_SupplierId] FOREIGN KEY ([SupplierId]) REFERENCES [Suppliers] ([Id]) ON DELETE NO ACTION
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261205100232_InitialSchema'
)
BEGIN
    CREATE INDEX [IX_AspNetRoleClaims_RoleId] ON [AspNetRoleClaims] ([RoleId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261205100232_InitialSchema'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [RoleNameIndex] ON [AspNetRoles] ([NormalizedName]) WHERE [NormalizedName] IS NOT NULL');
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261205100232_InitialSchema'
)
BEGIN
    CREATE INDEX [IX_AspNetUserClaims_UserId] ON [AspNetUserClaims] ([UserId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261205100232_InitialSchema'
)
BEGIN
    CREATE INDEX [IX_AspNetUserLogins_UserId] ON [AspNetUserLogins] ([UserId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261205100232_InitialSchema'
)
BEGIN
    CREATE INDEX [IX_AspNetUserRoles_RoleId] ON [AspNetUserRoles] ([RoleId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261205100232_InitialSchema'
)
BEGIN
    CREATE INDEX [EmailIndex] ON [AspNetUsers] ([NormalizedEmail]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261205100232_InitialSchema'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [UserNameIndex] ON [AspNetUsers] ([NormalizedUserName]) WHERE [NormalizedUserName] IS NOT NULL');
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261205100232_InitialSchema'
)
BEGIN
    CREATE UNIQUE INDEX [IX_Branches_Code] ON [Branches] ([Code]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261205100232_InitialSchema'
)
BEGIN
    CREATE INDEX [IX_Branches_Name] ON [Branches] ([Name]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261205100232_InitialSchema'
)
BEGIN
    CREATE INDEX [IX_Branches_Phone] ON [Branches] ([Phone]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261205100232_InitialSchema'
)
BEGIN
    CREATE UNIQUE INDEX [IX_Customers_Code] ON [Customers] ([Code]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261205100232_InitialSchema'
)
BEGIN
    CREATE INDEX [IX_Customers_Mobile] ON [Customers] ([Mobile]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261205100232_InitialSchema'
)
BEGIN
    CREATE INDEX [IX_Customers_Name] ON [Customers] ([Name]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261205100232_InitialSchema'
)
BEGIN
    CREATE UNIQUE INDEX [IX_GarageServices_Code] ON [GarageServices] ([Code]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261205100232_InitialSchema'
)
BEGIN
    CREATE INDEX [IX_GarageServices_Module_Name] ON [GarageServices] ([Module], [Name]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261205100232_InitialSchema'
)
BEGIN
    CREATE UNIQUE INDEX [IX_Lookups_Kind_Code] ON [Lookups] ([Kind], [Code]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261205100232_InitialSchema'
)
BEGIN
    CREATE INDEX [IX_Lookups_Kind_Name] ON [Lookups] ([Kind], [Name]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261205100232_InitialSchema'
)
BEGIN
    CREATE INDEX [IX_Lookups_Kind_ParentId_Name] ON [Lookups] ([Kind], [ParentId], [Name]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261205100232_InitialSchema'
)
BEGIN
    CREATE INDEX [IX_Lookups_ParentId] ON [Lookups] ([ParentId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261205100232_InitialSchema'
)
BEGIN
    CREATE INDEX [IX_Products_AlternateNumber] ON [Products] ([AlternateNumber]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261205100232_InitialSchema'
)
BEGIN
    CREATE UNIQUE INDEX [IX_Products_Barcode] ON [Products] ([Barcode]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261205100232_InitialSchema'
)
BEGIN
    CREATE INDEX [IX_Products_BrandId] ON [Products] ([BrandId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261205100232_InitialSchema'
)
BEGIN
    CREATE INDEX [IX_Products_CategoryId] ON [Products] ([CategoryId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261205100232_InitialSchema'
)
BEGIN
    CREATE UNIQUE INDEX [IX_Products_Code] ON [Products] ([Code]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261205100232_InitialSchema'
)
BEGIN
    CREATE INDEX [IX_Products_Name] ON [Products] ([Name]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261205100232_InitialSchema'
)
BEGIN
    CREATE INDEX [IX_Products_OemNumber] ON [Products] ([OemNumber]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261205100232_InitialSchema'
)
BEGIN
    CREATE INDEX [IX_Products_SubcategoryId] ON [Products] ([SubcategoryId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261205100232_InitialSchema'
)
BEGIN
    CREATE INDEX [IX_Products_SupplierId] ON [Products] ([SupplierId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261205100232_InitialSchema'
)
BEGIN
    CREATE INDEX [IX_Products_UnitId] ON [Products] ([UnitId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261205100232_InitialSchema'
)
BEGIN
    CREATE UNIQUE INDEX [IX_Suppliers_Code] ON [Suppliers] ([Code]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261205100232_InitialSchema'
)
BEGIN
    CREATE INDEX [IX_Suppliers_Mobile] ON [Suppliers] ([Mobile]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261205100232_InitialSchema'
)
BEGIN
    CREATE INDEX [IX_Suppliers_Name] ON [Suppliers] ([Name]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261205100232_InitialSchema'
)
BEGIN
    CREATE UNIQUE INDEX [IX_Technicians_Code] ON [Technicians] ([Code]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261205100232_InitialSchema'
)
BEGIN
    CREATE INDEX [IX_Technicians_Mobile] ON [Technicians] ([Mobile]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261205100232_InitialSchema'
)
BEGIN
    CREATE INDEX [IX_Technicians_Name] ON [Technicians] ([Name]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261205100232_InitialSchema'
)
BEGIN
    CREATE INDEX [IX_UserBranches_BranchId] ON [UserBranches] ([BranchId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261205100232_InitialSchema'
)
BEGIN
    CREATE UNIQUE INDEX [IX_UserBranches_UserId_BranchId] ON [UserBranches] ([UserId], [BranchId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261205100232_InitialSchema'
)
BEGIN
    CREATE INDEX [IX_Vehicles_CustomerId] ON [Vehicles] ([CustomerId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261205100232_InitialSchema'
)
BEGIN
    CREATE INDEX [IX_Vehicles_MakeId] ON [Vehicles] ([MakeId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261205100232_InitialSchema'
)
BEGIN
    CREATE INDEX [IX_Vehicles_ModelId] ON [Vehicles] ([ModelId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261205100232_InitialSchema'
)
BEGIN
    CREATE UNIQUE INDEX [IX_Vehicles_Number] ON [Vehicles] ([Number]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261205100232_InitialSchema'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [IX_Vehicles_Vin] ON [Vehicles] ([Vin]) WHERE [Vin] IS NOT NULL');
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261205100232_InitialSchema'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261205100232_InitialSchema', N'8.0.34');
END;
GO

COMMIT;
GO

BEGIN TRANSACTION;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261205103348_LoginAuditHistory'
)
BEGIN
    CREATE TABLE [LoginAudits] (
        [Id] bigint NOT NULL IDENTITY,
        [UserId] nvarchar(450) NULL,
        [BranchId] int NULL,
        [OccurredUtc] datetime2 NOT NULL,
        [Succeeded] bit NOT NULL,
        CONSTRAINT [PK_LoginAudits] PRIMARY KEY ([Id])
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261205103348_LoginAuditHistory'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261205103348_LoginAuditHistory', N'8.0.34');
END;
GO

COMMIT;
GO

BEGIN TRANSACTION;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261205104029_OperationalBranchSettings'
)
BEGIN
    CREATE TABLE [DocumentSeries] (
        [BranchId] int NOT NULL,
        [Kind] int NOT NULL,
        [Prefix] nvarchar(16) NOT NULL,
        [NextNumber] int NOT NULL,
        [Digits] int NOT NULL,
        [RowVersion] rowversion NULL,
        CONSTRAINT [PK_DocumentSeries] PRIMARY KEY ([BranchId], [Kind]),
        CONSTRAINT [CK_DocumentSeries_Numbering] CHECK ([NextNumber] BETWEEN 1 AND 999999999 AND [Digits] BETWEEN 3 AND 9),
        CONSTRAINT [FK_DocumentSeries_Branches_BranchId] FOREIGN KEY ([BranchId]) REFERENCES [Branches] ([Id]) ON DELETE NO ACTION
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261205104029_OperationalBranchSettings'
)
BEGIN
    CREATE TABLE [GeneralPreferences] (
        [BranchId] int NOT NULL,
        [Language] nvarchar(max) NOT NULL,
        [BarcodeFormat] nvarchar(max) NOT NULL,
        [LabelWidthMm] int NOT NULL,
        [LabelHeightMm] int NOT NULL,
        [RowVersion] rowversion NULL,
        CONSTRAINT [PK_GeneralPreferences] PRIMARY KEY ([BranchId]),
        CONSTRAINT [FK_GeneralPreferences_Branches_BranchId] FOREIGN KEY ([BranchId]) REFERENCES [Branches] ([Id]) ON DELETE NO ACTION
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261205104029_OperationalBranchSettings'
)
BEGIN
    CREATE TABLE [PosTerminals] (
        [Id] int NOT NULL IDENTITY,
        [BranchId] int NOT NULL,
        [Code] nvarchar(24) NOT NULL,
        [Name] nvarchar(80) NOT NULL,
        [Active] bit NOT NULL,
        [RowVersion] rowversion NULL,
        CONSTRAINT [PK_PosTerminals] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_PosTerminals_Branches_BranchId] FOREIGN KEY ([BranchId]) REFERENCES [Branches] ([Id]) ON DELETE NO ACTION
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261205104029_OperationalBranchSettings'
)
BEGIN
    CREATE TABLE [PrintProfiles] (
        [Id] int NOT NULL IDENTITY,
        [BranchId] int NOT NULL,
        [Code] nvarchar(24) NOT NULL,
        [Name] nvarchar(80) NOT NULL,
        [Kind] int NOT NULL,
        [Copies] int NOT NULL,
        [Active] bit NOT NULL,
        [RowVersion] rowversion NULL,
        CONSTRAINT [PK_PrintProfiles] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_PrintProfiles_Copies] CHECK ([Copies] BETWEEN 1 AND 10),
        CONSTRAINT [FK_PrintProfiles_Branches_BranchId] FOREIGN KEY ([BranchId]) REFERENCES [Branches] ([Id]) ON DELETE NO ACTION
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261205104029_OperationalBranchSettings'
)
BEGIN
    CREATE UNIQUE INDEX [IX_PosTerminals_BranchId_Code] ON [PosTerminals] ([BranchId], [Code]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261205104029_OperationalBranchSettings'
)
BEGIN
    CREATE UNIQUE INDEX [IX_PrintProfiles_BranchId_Code] ON [PrintProfiles] ([BranchId], [Code]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261205104029_OperationalBranchSettings'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261205104029_OperationalBranchSettings', N'8.0.34');
END;
GO

COMMIT;
GO

-- Numeric Identity candidate: existing databases require verified backup and offline review.
SET XACT_ABORT ON;
IF NOT EXISTS (SELECT 1 FROM dbo.__EFMigrationsHistory WHERE MigrationId=N'20261205110000_NumericIdentity')
BEGIN
BEGIN TRY
BEGIN TRANSACTION;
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

INSERT dbo.__EFMigrationsHistory(MigrationId,ProductVersion) VALUES(N'20261205110000_NumericIdentity',N'8.0.34');
COMMIT;
END TRY
BEGIN CATCH
IF @@TRANCOUNT > 0 ROLLBACK;
THROW;
END CATCH;
END;
GO

-- Company logo (additive migration).
SET XACT_ABORT ON;
IF NOT EXISTS (SELECT 1 FROM dbo.__EFMigrationsHistory WHERE MigrationId=N'20261205113000_CompanyLogo')
BEGIN
    BEGIN TRY
        BEGIN TRANSACTION;
        ALTER TABLE dbo.Companies ADD LogoPng varbinary(max) NULL;
        INSERT dbo.__EFMigrationsHistory(MigrationId,ProductVersion) VALUES(N'20261205113000_CompanyLogo',N'8.0.34');
        COMMIT;
    END TRY
    BEGIN CATCH
        IF @@TRANCOUNT > 0 ROLLBACK;
        THROW;
    END CATCH;
END;
GO

-- Stock foundation (additive, SQL-managed transaction tables).
IF NOT EXISTS (SELECT 1 FROM dbo.__EFMigrationsHistory WHERE MigrationId=N'20261205130000_StockFoundation')
BEGIN
BEGIN TRY
BEGIN TRANSACTION;
ALTER TABLE dbo.ModuleSettings ADD NegativeStock bit NOT NULL CONSTRAINT DF_ModuleSettings_NegativeStock DEFAULT(0);
CREATE TABLE dbo.StockVouchers(
 Id int IDENTITY PRIMARY KEY, BranchId int NOT NULL REFERENCES dbo.Branches(Id),
 DestinationId int NULL REFERENCES dbo.Branches(Id), Kind int NOT NULL,
 Number nvarchar(32) NOT NULL, RequestToken uniqueidentifier NOT NULL,
 OriginalId int NULL REFERENCES dbo.StockVouchers(Id), Note nvarchar(250) NOT NULL,
 UserId int NOT NULL REFERENCES dbo.Users(UserId), PostedUtc datetime2 NOT NULL,
 CONSTRAINT CK_StockVouchers_Kind CHECK(Kind BETWEEN 1 AND 8),
 CONSTRAINT CK_StockVouchers_Transfer CHECK((Kind=7 AND DestinationId IS NOT NULL AND DestinationId<>BranchId) OR (Kind=8 AND (DestinationId IS NULL OR DestinationId<>BranchId)) OR (Kind NOT IN(7,8) AND DestinationId IS NULL)),
 CONSTRAINT CK_StockVouchers_Reversal CHECK((Kind=8 AND OriginalId IS NOT NULL) OR (Kind<>8 AND OriginalId IS NULL))
);
CREATE UNIQUE INDEX IX_StockVouchers_Number ON dbo.StockVouchers(BranchId,Number);
CREATE UNIQUE INDEX IX_StockVouchers_Request ON dbo.StockVouchers(RequestToken);
CREATE UNIQUE INDEX IX_StockVouchers_Original ON dbo.StockVouchers(OriginalId) WHERE OriginalId IS NOT NULL;
CREATE INDEX IX_StockVouchers_Destination ON dbo.StockVouchers(DestinationId,Id);
CREATE TABLE dbo.StockBalances(
 BranchId int NOT NULL REFERENCES dbo.Branches(Id), ProductId int NOT NULL REFERENCES dbo.Products(Id),
 UnitId int NOT NULL REFERENCES dbo.Lookups(Id), Quantity decimal(18,3) NOT NULL,
 CONSTRAINT PK_StockBalances PRIMARY KEY(BranchId,ProductId)
);
CREATE INDEX IX_StockBalances_Product ON dbo.StockBalances(ProductId);
CREATE TABLE dbo.StockMovements(
 Id bigint IDENTITY PRIMARY KEY, VoucherId int NOT NULL REFERENCES dbo.StockVouchers(Id),
 BranchId int NOT NULL REFERENCES dbo.Branches(Id), ProductId int NOT NULL REFERENCES dbo.Products(Id),
 UnitId int NOT NULL REFERENCES dbo.Lookups(Id), Quantity decimal(18,3) NOT NULL,
 CONSTRAINT CK_StockMovements_Quantity CHECK(Quantity<>0),
 CONSTRAINT UQ_StockMovements_Source UNIQUE(VoucherId,BranchId,ProductId)
);
CREATE INDEX IX_StockMovements_BranchProduct ON dbo.StockMovements(BranchId,ProductId,Id) INCLUDE(Quantity,UnitId,VoucherId);
EXEC(N'CREATE PROCEDURE dbo.PostStockVoucher
 @BranchId int, @DestinationId int=NULL, @Kind int, @UserId int,
 @Token uniqueidentifier, @Note nvarchar(250), @Lines nvarchar(max), @OriginalId int=NULL
AS
BEGIN
 SET NOCOUNT ON; SET XACT_ABORT ON;
 IF @@TRANCOUNT<>0 THROW 51000, ''Stock posting requires its own transaction.'',1;
 IF @Kind IS NULL OR @Kind NOT BETWEEN 1 AND 8 OR @Token IS NULL OR @Token=''00000000-0000-0000-0000-000000000000''
    OR NULLIF(LTRIM(RTRIM(@Note)),N'''') IS NULL THROW 51001,''Invalid stock voucher.'',1;
 SET TRANSACTION ISOLATION LEVEL SERIALIZABLE;
 BEGIN TRY
 BEGIN TRANSACTION;
 DECLARE @lock int;
 EXEC @lock=sys.sp_getapplock @Resource=N''GarageERP:StockPosting'', @LockMode=''Exclusive'', @LockOwner=''Transaction'', @LockTimeout=10000;
 IF @lock<0 THROW 51002,''Stock is busy. Retry.'',1;
 DECLARE @negative bit;
 SELECT @negative=NegativeStock FROM dbo.ModuleSettings WHERE Id=1 AND Inventory=1 AND SpareParts=1;
 IF @negative IS NULL THROW 51003,''Inventory is disabled.'',1;
 IF NOT EXISTS(SELECT 1 FROM dbo.Users WHERE UserId=@UserId AND (LockoutEnd IS NULL OR LockoutEnd<=SYSUTCDATETIME()))
    THROW 51004,''User is not active.'',1;
 DECLARE @admin bit=0;
 IF EXISTS(SELECT 1 FROM dbo.UserRoles ur JOIN dbo.Roles r ON r.RoleId=ur.RoleId WHERE ur.UserId=@UserId AND r.NormalizedName=N''ADMIN'') SET @admin=1;
 IF @admin=0 AND EXISTS(SELECT required.Permission FROM (VALUES(N''Inventory.View''),(N''Inventory.Post''),(CASE WHEN @Kind=8 THEN N''Inventory.Reverse'' ELSE N''Inventory.Add'' END)) required(Permission)
 WHERE NOT EXISTS(SELECT 1 FROM dbo.UserRoles ur JOIN dbo.RolePermissions rp ON rp.RoleId=ur.RoleId WHERE ur.UserId=@UserId AND rp.ClaimType=N''garage.permission'' AND rp.ClaimValue=required.Permission))
    THROW 51004,''Stock permission denied.'',1;
 IF EXISTS(SELECT 1 FROM dbo.StockVouchers WHERE RequestToken=@Token) THROW 51005,''This request was already posted. Check history.'',1;
 DECLARE @delta TABLE(BranchId int NOT NULL, ProductId int NOT NULL, UnitId int NOT NULL, Quantity decimal(18,3) NOT NULL, PRIMARY KEY(BranchId,ProductId));
 IF @Kind=8
 BEGIN
   SET @DestinationId=NULL;
   IF NOT EXISTS(SELECT 1 FROM dbo.StockVouchers WHERE Id=@OriginalId AND BranchId=@BranchId AND Kind<>8) OR EXISTS(SELECT 1 FROM dbo.StockVouchers WHERE OriginalId=@OriginalId)
      THROW 51006,''Voucher cannot be reversed.'',1;
   SELECT @DestinationId=DestinationId FROM dbo.StockVouchers WHERE Id=@OriginalId;
   INSERT @delta SELECT BranchId,ProductId,UnitId,-Quantity FROM dbo.StockMovements WHERE VoucherId=@OriginalId;
 END
 ELSE
 BEGIN
   IF @OriginalId IS NOT NULL OR (@Kind=7 AND (@DestinationId IS NULL OR @DestinationId=@BranchId)) OR (@Kind<>7 AND @DestinationId IS NOT NULL)
      THROW 51001,''Invalid stock voucher.'',1;
   IF COALESCE(ISJSON(@Lines),0)<>1 THROW 51001,''Invalid stock voucher.'',1;
   DECLARE @items TABLE(ProductId int NULL, Quantity decimal(38,10) NULL);
   INSERT @items SELECT ProductId,Quantity FROM OPENJSON(@Lines) WITH(ProductId int ''$.ProductId'', Quantity decimal(38,10) ''$.Quantity'');
   IF (SELECT COUNT(*) FROM @items) NOT BETWEEN 1 AND 100 OR EXISTS(SELECT 1 FROM @items WHERE ProductId IS NULL OR Quantity IS NULL OR Quantity<=0 OR Quantity>999999999999999.999 OR Quantity<>ROUND(Quantity,3)) OR EXISTS(SELECT ProductId FROM @items GROUP BY ProductId HAVING COUNT(*)>1)
      THROW 51007,''Enter unique active products and positive quantities with up to three decimals.'',1;
   IF EXISTS(SELECT 1 FROM @items i LEFT JOIN dbo.Products p ON p.Id=i.ProductId AND p.Active=1 WHERE p.Id IS NULL)
      THROW 51007,''Enter unique active products and positive quantities with up to three decimals.'',1;
   IF @Kind=1 AND EXISTS(SELECT 1 FROM @items i JOIN dbo.StockBalances b ON b.ProductId=i.ProductId AND b.BranchId=@BranchId)
      THROW 51008,''Opening stock is allowed before the first stock movement only.'',1;
   INSERT @delta SELECT @BranchId,p.Id,p.UnitId,CONVERT(decimal(18,3),CASE WHEN @Kind IN(3,5,6,7) THEN -i.Quantity ELSE i.Quantity END)
      FROM @items i JOIN dbo.Products p ON p.Id=i.ProductId;
   IF @Kind=7 INSERT @delta SELECT @DestinationId,ProductId,UnitId,-Quantity FROM @delta WHERE BranchId=@BranchId;
 END;
 IF NOT EXISTS(SELECT 1 FROM @delta) THROW 51001,''Invalid stock voucher.'',1;
 IF EXISTS(SELECT 1 FROM @delta d LEFT JOIN dbo.Branches b ON b.Id=d.BranchId AND b.Active=1 WHERE b.Id IS NULL OR (@admin=0 AND NOT EXISTS(SELECT 1 FROM dbo.UserBranches ub WHERE ub.UserId=@UserId AND ub.BranchId=d.BranchId)))
    THROW 51004,''Branch access denied.'',1;
 IF EXISTS(SELECT 1 FROM @delta d JOIN dbo.StockBalances b ON b.ProductId=d.ProductId WHERE b.UnitId<>d.UnitId)
    THROW 51009,''Product unit does not match existing stock.'',1;
 IF @negative=0 AND EXISTS(SELECT 1 FROM @delta d LEFT JOIN dbo.StockBalances b ON b.BranchId=d.BranchId AND b.ProductId=d.ProductId WHERE COALESCE(b.Quantity,0)+d.Quantity<0)
    THROW 51010,''Insufficient available stock.'',1;
 DECLARE @prefix nvarchar(16),@next int,@digits int,@number nvarchar(32),@text nvarchar(10);
 SELECT @prefix=Prefix,@next=NextNumber,@digits=Digits FROM dbo.DocumentSeries WITH(UPDLOCK) WHERE BranchId=@BranchId AND Kind=0;
 IF @next IS NULL OR @next>=999999999 THROW 51011,''Configure available stock document numbering.'',1;
 SET @text=CONVERT(nvarchar(10),@next);
 SET @number=@prefix+REPLICATE(N''0'',CASE WHEN @digits>LEN(@text) THEN @digits-LEN(@text) ELSE 0 END)+@text;
 UPDATE dbo.DocumentSeries SET NextNumber=NextNumber+1 WHERE BranchId=@BranchId AND Kind=0;
 INSERT dbo.StockVouchers(BranchId,DestinationId,Kind,Number,RequestToken,OriginalId,Note,UserId,PostedUtc)
 VALUES(@BranchId,@DestinationId,@Kind,@number,@Token,@OriginalId,@Note,@UserId,SYSUTCDATETIME());
 DECLARE @id int=CONVERT(int,SCOPE_IDENTITY());
 UPDATE b SET Quantity=b.Quantity+d.Quantity FROM dbo.StockBalances b JOIN @delta d ON d.BranchId=b.BranchId AND d.ProductId=b.ProductId;
 INSERT dbo.StockBalances(BranchId,ProductId,UnitId,Quantity)
 SELECT d.BranchId,d.ProductId,d.UnitId,d.Quantity FROM @delta d WHERE NOT EXISTS(SELECT 1 FROM dbo.StockBalances b WHERE b.BranchId=d.BranchId AND b.ProductId=d.ProductId);
 INSERT dbo.StockMovements(VoucherId,BranchId,ProductId,UnitId,Quantity) SELECT @id,BranchId,ProductId,UnitId,Quantity FROM @delta;
 COMMIT;
 SELECT @id;
 END TRY
 BEGIN CATCH
 IF XACT_STATE()<>0 ROLLBACK;
 THROW;
 END CATCH;
END');
INSERT dbo.__EFMigrationsHistory(MigrationId,ProductVersion) VALUES(N'20261205130000_StockFoundation',N'8.0.34');
COMMIT;
END TRY
BEGIN CATCH
IF @@TRANCOUNT>0 ROLLBACK;
THROW;
END CATCH;
END;
GO

-- Optional feature settings (new flags opt in; existing module data preserved).
IF NOT EXISTS (SELECT 1 FROM dbo.__EFMigrationsHistory WHERE MigrationId=N'20261206062409_FeatureSettings')
BEGIN
 BEGIN TRY
 BEGIN TRANSACTION;
ALTER TABLE dbo.ModuleSettings ADD
    [JobCard] bit NOT NULL CONSTRAINT DF_ModuleSettings_JobCard DEFAULT(0),
    [VehicleInspection] bit NOT NULL CONSTRAINT DF_ModuleSettings_VehicleInspection DEFAULT(0),
    [EstimateQuotation] bit NOT NULL CONSTRAINT DF_ModuleSettings_EstimateQuotation DEFAULT(0),
    [CustomerApproval] bit NOT NULL CONSTRAINT DF_ModuleSettings_CustomerApproval DEFAULT(0),
    [TechnicianAssignment] bit NOT NULL CONSTRAINT DF_ModuleSettings_TechnicianAssignment DEFAULT(0),
    [ServiceHistory] bit NOT NULL CONSTRAINT DF_ModuleSettings_ServiceHistory DEFAULT(0),
    [PhotoUpload] bit NOT NULL CONSTRAINT DF_ModuleSettings_PhotoUpload DEFAULT(0),
    [Warranty] bit NOT NULL CONSTRAINT DF_ModuleSettings_Warranty DEFAULT(0),
    [BarcodeScanning] bit NOT NULL CONSTRAINT DF_ModuleSettings_BarcodeScanning DEFAULT(0),
    [AutoDeductParts] bit NOT NULL CONSTRAINT DF_ModuleSettings_AutoDeductParts DEFAULT(0),
    [CreditSales] bit NOT NULL CONSTRAINT DF_ModuleSettings_CreditSales DEFAULT(0),
    [SplitPayment] bit NOT NULL CONSTRAINT DF_ModuleSettings_SplitPayment DEFAULT(0),
    [Vat] bit NOT NULL CONSTRAINT DF_ModuleSettings_Vat DEFAULT(0);
 INSERT dbo.__EFMigrationsHistory(MigrationId,ProductVersion) VALUES(N'20261206062409_FeatureSettings',N'8.0.34');
 COMMIT;
 END TRY
 BEGIN CATCH
 IF @@TRANCOUNT>0 ROLLBACK;
 THROW;
 END CATCH;
END;
GO

-- A previously applied FeatureSettings migration must have the required non-null BIT flags.
IF EXISTS (
    SELECT expected.Name FROM (VALUES (N'NegativeStock'), (N'JobCard'), (N'VehicleInspection'), (N'EstimateQuotation'), (N'CustomerApproval'), (N'TechnicianAssignment'), (N'ServiceHistory'), (N'PhotoUpload'), (N'Warranty'), (N'BarcodeScanning'), (N'AutoDeductParts'), (N'CreditSales'), (N'SplitPayment'), (N'Vat')) expected(Name)
    WHERE NOT EXISTS (
        SELECT 1 FROM sys.columns c
        WHERE c.object_id=OBJECT_ID(N'dbo.ModuleSettings',N'U') AND c.name=expected.Name
          AND c.system_type_id=104 AND c.is_nullable=0 AND c.is_computed=0
    )
)
    THROW 51116,'Existing FeatureSettings columns are incompatible; review the actual schema.',1;
GO

-- Purchase quotations and orders, no stock or financial posting.
IF NOT EXISTS (SELECT 1 FROM dbo.__EFMigrationsHistory WHERE MigrationId=N'20261206121500_PurchaseDocuments')
BEGIN
 BEGIN TRY
 BEGIN TRANSACTION;
CREATE TABLE dbo.PurchaseDocuments(
 Id int IDENTITY CONSTRAINT PK_PurchaseDocuments PRIMARY KEY,
 BranchId int NOT NULL REFERENCES dbo.Branches(Id), SupplierId int NOT NULL REFERENCES dbo.Suppliers(Id),
 Kind int NOT NULL, Number nvarchar(32) NOT NULL, Status int NOT NULL,
 QuoteId int NULL REFERENCES dbo.PurchaseDocuments(Id), RequestToken uniqueidentifier NOT NULL,
 DocumentDate date NOT NULL, ValidUntil date NULL, SupplierReference nvarchar(100) NULL,
 PaymentTerms nvarchar(100) NULL, Note nvarchar(500) NULL,
 CreatedBy int NOT NULL REFERENCES dbo.Users(UserId), CreatedUtc datetime2 NOT NULL,
 ModifiedBy int NULL REFERENCES dbo.Users(UserId), ModifiedUtc datetime2 NULL,
 ApprovedBy int NULL REFERENCES dbo.Users(UserId), ApprovedUtc datetime2 NULL,
 RowVersion rowversion NOT NULL,
 CONSTRAINT CK_PurchaseDocuments_Kind CHECK(Kind IN(1,2)),
 CONSTRAINT CK_PurchaseDocuments_Status CHECK(Status IN(0,1)),
 CONSTRAINT CK_PurchaseDocuments_Quote CHECK(QuoteId IS NULL OR Kind=2),
 CONSTRAINT CK_PurchaseDocuments_Validity CHECK(ValidUntil IS NULL OR (Kind=1 AND ValidUntil>=DocumentDate)),
 CONSTRAINT CK_PurchaseDocuments_Approval CHECK((Status=0 AND ApprovedBy IS NULL AND ApprovedUtc IS NULL) OR (Status=1 AND ApprovedBy IS NOT NULL AND ApprovedUtc IS NOT NULL))
);
CREATE UNIQUE INDEX UX_PurchaseDocuments_Number ON dbo.PurchaseDocuments(BranchId,Kind,Number);
CREATE UNIQUE INDEX UX_PurchaseDocuments_Token ON dbo.PurchaseDocuments(RequestToken);
CREATE UNIQUE INDEX UX_PurchaseDocuments_Quote ON dbo.PurchaseDocuments(QuoteId) WHERE QuoteId IS NOT NULL;
CREATE INDEX IX_PurchaseDocuments_BranchKind ON dbo.PurchaseDocuments(BranchId,Kind,Id DESC);
CREATE INDEX IX_PurchaseDocuments_Supplier ON dbo.PurchaseDocuments(SupplierId,Id DESC);
CREATE TABLE dbo.PurchaseLines(
 Id int IDENTITY CONSTRAINT PK_PurchaseLines PRIMARY KEY,
 DocumentId int NOT NULL REFERENCES dbo.PurchaseDocuments(Id),
 ProductId int NOT NULL REFERENCES dbo.Products(Id), UnitId int NOT NULL REFERENCES dbo.Lookups(Id),
 ProductCode nvarchar(30) NOT NULL, ProductName nvarchar(150) NOT NULL, ArabicName nvarchar(150) NULL, UnitCode nvarchar(30) NOT NULL,
 Quantity decimal(18,3) NOT NULL, Rate decimal(18,3) NOT NULL, Discount decimal(18,3) NOT NULL,
 TaxId int NULL REFERENCES dbo.Lookups(Id), TaxRate decimal(7,3) NOT NULL,
 NetAmount decimal(18,3) NOT NULL, TaxAmount decimal(18,3) NOT NULL, Total decimal(18,3) NOT NULL,
 CONSTRAINT CK_PurchaseLines_Amounts CHECK(Quantity>0 AND Rate>=0 AND Discount>=0 AND TaxRate BETWEEN 0 AND 100 AND NetAmount>=0 AND TaxAmount>=0 AND Total=NetAmount+TaxAmount)
);
CREATE UNIQUE INDEX UX_PurchaseLines_Product ON dbo.PurchaseLines(DocumentId,ProductId);
CREATE INDEX IX_PurchaseLines_Product ON dbo.PurchaseLines(ProductId,DocumentId);
 EXEC(N'CREATE PROCEDURE dbo.SavePurchaseDocument
 @Operation int,@BranchId int,@UserId int,@Id int=0,@Kind int=1,@Token uniqueidentifier=NULL,
 @Version binary(8)=NULL,@SupplierId int=NULL,@DocumentDate date=NULL,@ValidUntil date=NULL,
 @SupplierReference nvarchar(100)=NULL,@PaymentTerms nvarchar(100)=NULL,@Note nvarchar(500)=NULL,@Lines nvarchar(max)=NULL
AS
BEGIN
 SET NOCOUNT ON; SET XACT_ABORT ON;
 IF @@TRANCOUNT<>0 THROW 51200,''Purchase operation requires its own transaction.'',1;
 IF @Operation IS NULL OR @Operation NOT IN(1,2,3) OR @Id IS NULL OR @Id<0
    THROW 51201,''Invalid purchase operation.'',1;
 SET TRANSACTION ISOLATION LEVEL SERIALIZABLE;
 BEGIN TRY
 BEGIN TRANSACTION;
 DECLARE @lock int;
 EXEC @lock=sys.sp_getapplock @Resource=N''GarageERP:PurchaseDocuments'',@LockMode=''Exclusive'',@LockOwner=''Transaction'',@LockTimeout=10000;
 IF @lock<0 THROW 51202,''Purchase is busy. Retry.'',1;
 DECLARE @vat bit;
 SELECT @vat=Vat FROM dbo.ModuleSettings WHERE Id=1 AND SpareParts=1 AND Purchase=1;
 IF @vat IS NULL THROW 51203,''Purchase is disabled.'',1;
 IF NOT EXISTS(SELECT 1 FROM dbo.Users WHERE UserId=@UserId AND (LockoutEnd IS NULL OR LockoutEnd<=SYSUTCDATETIME()))
    THROW 51204,''User or branch access denied.'',1;
 DECLARE @admin bit=0,@permission nvarchar(40);
 IF EXISTS(SELECT 1 FROM dbo.UserRoles ur JOIN dbo.Roles r ON r.RoleId=ur.RoleId WHERE ur.UserId=@UserId AND r.NormalizedName=N''ADMIN'') SET @admin=1;
 SET @permission=CASE WHEN @Operation=2 THEN N''Purchase.Approve'' WHEN @Operation=3 OR @Id=0 THEN N''Purchase.Add'' ELSE N''Purchase.Edit'' END;
 IF @admin=0 AND EXISTS(SELECT p.Permission FROM (VALUES(N''Purchase.View''),(@permission)) p(Permission)
    WHERE NOT EXISTS(SELECT 1 FROM dbo.UserRoles ur JOIN dbo.RolePermissions rp ON rp.RoleId=ur.RoleId WHERE ur.UserId=@UserId AND rp.ClaimType=N''garage.permission'' AND rp.ClaimValue=p.Permission))
    THROW 51204,''User or branch access denied.'',1;
 IF NOT EXISTS(SELECT 1 FROM dbo.Branches b WHERE b.Id=@BranchId AND b.Active=1 AND (@admin=1 OR EXISTS(SELECT 1 FROM dbo.UserBranches ub WHERE ub.UserId=@UserId AND ub.BranchId=b.Id)))
    THROW 51204,''User or branch access denied.'',1;
 DECLARE @oldKind int,@oldStatus int,@quoteId int=NULL,@oldVersion binary(8);
 IF @Id<>0
 BEGIN
    SELECT @oldKind=Kind,@oldStatus=Status,@oldVersion=RowVersion,@quoteId=QuoteId FROM dbo.PurchaseDocuments WHERE Id=@Id AND BranchId=@BranchId;
    IF @oldKind IS NULL THROW 51205,''Document not found.'',1;
    IF @Version IS NULL OR @oldVersion<>@Version THROW 51206,''Document changed. Reopen it.'',1;
 END;
 IF @Operation=2
 BEGIN
    IF @Id=0 OR @oldStatus<>0 THROW 51207,''Only drafts can be approved.'',1;
    IF EXISTS(SELECT 1 FROM dbo.PurchaseDocuments d JOIN dbo.Suppliers s ON s.Id=d.SupplierId WHERE d.Id=@Id AND s.Active=0)
       OR EXISTS(SELECT 1 FROM dbo.PurchaseLines l JOIN dbo.Products p ON p.Id=l.ProductId WHERE l.DocumentId=@Id AND (p.Active=0 OR p.UnitId<>l.UnitId OR (@vat=0 AND l.TaxId IS NOT NULL)))
       THROW 51208,''Inactive supplier, invalid product unit or disabled VAT. Review draft.'',1;
    IF EXISTS(SELECT 1 FROM dbo.PurchaseDocuments WHERE Id=@Id AND Kind=1 AND ValidUntil<CONVERT(date,DATEADD(hour,3,SYSUTCDATETIME())))
       THROW 51209,''Quotation expired.'',1;
    UPDATE dbo.PurchaseDocuments SET Status=1,ApprovedBy=@UserId,ApprovedUtc=SYSUTCDATETIME() WHERE Id=@Id;
    COMMIT; SELECT @Id; RETURN;
 END;
 IF @Operation=3
 BEGIN
    IF @Id=0 OR @oldKind<>1 OR @oldStatus<>1 OR EXISTS(SELECT 1 FROM dbo.PurchaseDocuments WHERE QuoteId=@Id)
       THROW 51210,''Only an approved unused quotation can convert.'',1;
    IF EXISTS(SELECT 1 FROM dbo.PurchaseDocuments WHERE Id=@Id AND ValidUntil<CONVERT(date,DATEADD(hour,3,SYSUTCDATETIME())))
       THROW 51209,''Quotation expired.'',1;
    IF EXISTS(SELECT 1 FROM dbo.PurchaseDocuments d JOIN dbo.Suppliers s ON s.Id=d.SupplierId WHERE d.Id=@Id AND s.Active=0)
       OR EXISTS(SELECT 1 FROM dbo.PurchaseLines l JOIN dbo.Products p ON p.Id=l.ProductId WHERE l.DocumentId=@Id AND (p.Active=0 OR p.UnitId<>l.UnitId OR (@vat=0 AND l.TaxId IS NOT NULL)))
       THROW 51208,''Inactive supplier, invalid product unit or disabled VAT.'',1;
    SET @quoteId=@Id; SET @Id=0; SET @Kind=2;
    SELECT @SupplierId=SupplierId,@SupplierReference=SupplierReference,@PaymentTerms=PaymentTerms,@Note=Note FROM dbo.PurchaseDocuments WHERE Id=@quoteId;
    SET @DocumentDate=CONVERT(date,DATEADD(hour,3,SYSUTCDATETIME())); SET @ValidUntil=NULL;
 END
 ELSE
 BEGIN
    IF @Kind IS NULL OR @Kind NOT IN(1,2) OR (@Id<>0 AND (@oldKind<>@Kind OR @oldStatus<>0))
       THROW 51207,''Only drafts can be edited.'',1;
    IF @DocumentDate IS NULL OR @DocumentDate<''19000101'' OR (@ValidUntil IS NOT NULL AND (@Kind<>1 OR @ValidUntil<@DocumentDate))
       THROW 51201,''Invalid document dates.'',1;
    IF NOT EXISTS(SELECT 1 FROM dbo.Suppliers WHERE Id=@SupplierId AND Active=1)
       THROW 51208,''Select an active supplier.'',1;
    IF @quoteId IS NOT NULL AND NOT EXISTS(SELECT 1 FROM dbo.PurchaseDocuments WHERE Id=@quoteId AND SupplierId=@SupplierId)
       THROW 51208,''Converted order must retain its quotation supplier.'',1;
 END;
 IF @Id=0
 BEGIN
    IF @Token IS NULL OR @Token=''00000000-0000-0000-0000-000000000000'' OR EXISTS(SELECT 1 FROM dbo.PurchaseDocuments WHERE RequestToken=@Token)
       THROW 51211,''Duplicate or invalid purchase request.'',1;
 END;
 DECLARE @items TABLE(ProductId int NULL,Quantity decimal(28,9) NULL,Rate decimal(28,9) NULL,Discount decimal(28,9) NULL,TaxId int NULL);
 DECLARE @calculated TABLE(ProductId int NOT NULL PRIMARY KEY,UnitId int NOT NULL,ProductCode nvarchar(30),ProductName nvarchar(150),ArabicName nvarchar(150),UnitCode nvarchar(30),Quantity decimal(18,3),Rate decimal(18,3),Discount decimal(18,3),TaxId int NULL,TaxRate decimal(7,3),NetAmount decimal(18,3),TaxAmount decimal(18,3),Total decimal(18,3));
 IF @Operation=3
    INSERT @calculated SELECT ProductId,UnitId,ProductCode,ProductName,ArabicName,UnitCode,Quantity,Rate,Discount,TaxId,TaxRate,NetAmount,TaxAmount,Total FROM dbo.PurchaseLines WHERE DocumentId=@quoteId;
 ELSE
 BEGIN
    IF COALESCE(ISJSON(@Lines),0)<>1 THROW 51212,''Invalid purchase lines.'',1;
    INSERT @items SELECT ProductId,Quantity,Rate,Discount,TaxId FROM OPENJSON(@Lines)
       WITH(ProductId int ''$.ProductId'',Quantity decimal(28,9) ''$.Quantity'',Rate decimal(28,9) ''$.Rate'',Discount decimal(28,9) ''$.Discount'',TaxId int ''$.TaxId'');
    IF (SELECT COUNT(*) FROM @items) NOT BETWEEN 1 AND 100 OR EXISTS(SELECT ProductId FROM @items GROUP BY ProductId HAVING COUNT(*)>1)
       OR EXISTS(SELECT 1 FROM @items WHERE ProductId IS NULL OR Quantity IS NULL OR Rate IS NULL OR Discount IS NULL OR Quantity<=0 OR Rate<0 OR Discount<0 OR Quantity>999999999 OR Rate>999999999 OR Discount>999999999999 OR Quantity<>ROUND(Quantity,3) OR Rate<>ROUND(Rate,3) OR Discount<>ROUND(Discount,3))
       THROW 51212,''Enter unique products and valid three-decimal quantities and amounts.'',1;
    IF EXISTS(SELECT 1 FROM @items i LEFT JOIN dbo.Products p ON p.Id=i.ProductId AND p.Active=1 LEFT JOIN dbo.Lookups u ON u.Id=p.UnitId AND u.Kind=5 AND u.Active=1
       LEFT JOIN dbo.Lookups t ON t.Id=i.TaxId AND t.Kind=2 AND t.Active=1 AND t.Rate BETWEEN 0 AND 100
       WHERE p.Id IS NULL OR u.Id IS NULL OR (i.TaxId IS NOT NULL AND (@vat=0 OR t.Id IS NULL)))
       THROW 51208,''Invalid product, unit or tax selection.'',1;
    IF EXISTS(SELECT 1 FROM @items WHERE Discount>ROUND(CONVERT(decimal(18,3),Quantity)*CONVERT(decimal(18,3),Rate),3))
       THROW 51212,''Discount exceeds line amount.'',1;
    INSERT @calculated
    SELECT p.Id,p.UnitId,p.Code,p.Name,p.ArabicName,u.Code,i.Quantity,i.Rate,i.Discount,i.TaxId,COALESCE(t.Rate,0),n.Amount,v.Amount,n.Amount+v.Amount
    FROM @items i JOIN dbo.Products p ON p.Id=i.ProductId JOIN dbo.Lookups u ON u.Id=p.UnitId LEFT JOIN dbo.Lookups t ON t.Id=i.TaxId
    CROSS APPLY (SELECT CONVERT(decimal(18,3),ROUND(CONVERT(decimal(18,3),i.Quantity)*CONVERT(decimal(18,3),i.Rate),3)-i.Discount) Amount) n
    CROSS APPLY (SELECT CONVERT(decimal(18,3),ROUND(n.Amount*COALESCE(t.Rate,0)/100,3)) Amount) v;
 END;
 IF NOT EXISTS(SELECT 1 FROM @calculated) THROW 51212,''Purchase lines missing.'',1;
 IF (SELECT SUM(CONVERT(decimal(38,3),Total)) FROM @calculated)>999999999999999.999 THROW 51212,''Document total exceeds supported range.'',1;
 IF @Id=0
 BEGIN
    DECLARE @prefix nvarchar(16),@next int,@digits int,@number nvarchar(32),@text nvarchar(10);
    SELECT @prefix=Prefix,@next=NextNumber,@digits=Digits FROM dbo.DocumentSeries WITH(UPDLOCK) WHERE BranchId=@BranchId AND Kind=@Kind;
    IF @next IS NULL OR @next>=999999999 THROW 51213,''Configure purchase document numbering.'',1;
    SET @text=CONVERT(nvarchar(10),@next);
    SET @number=@prefix+REPLICATE(N''0'',CASE WHEN @digits>LEN(@text) THEN @digits-LEN(@text) ELSE 0 END)+@text;
    UPDATE dbo.DocumentSeries SET NextNumber=NextNumber+1 WHERE BranchId=@BranchId AND Kind=@Kind;
    INSERT dbo.PurchaseDocuments(BranchId,SupplierId,Kind,Number,Status,QuoteId,RequestToken,DocumentDate,ValidUntil,SupplierReference,PaymentTerms,Note,CreatedBy,CreatedUtc)
    VALUES(@BranchId,@SupplierId,@Kind,@number,0,@quoteId,@Token,@DocumentDate,@ValidUntil,@SupplierReference,@PaymentTerms,@Note,@UserId,SYSUTCDATETIME());
    SET @Id=CONVERT(int,SCOPE_IDENTITY());
 END
 ELSE
 BEGIN
    UPDATE dbo.PurchaseDocuments SET SupplierId=@SupplierId,DocumentDate=@DocumentDate,ValidUntil=@ValidUntil,SupplierReference=@SupplierReference,PaymentTerms=@PaymentTerms,Note=@Note,ModifiedBy=@UserId,ModifiedUtc=SYSUTCDATETIME() WHERE Id=@Id;
    DELETE dbo.PurchaseLines WHERE DocumentId=@Id;
 END;
 INSERT dbo.PurchaseLines(DocumentId,ProductId,UnitId,ProductCode,ProductName,ArabicName,UnitCode,Quantity,Rate,Discount,TaxId,TaxRate,NetAmount,TaxAmount,Total)
 SELECT @Id,ProductId,UnitId,ProductCode,ProductName,ArabicName,UnitCode,Quantity,Rate,Discount,TaxId,TaxRate,NetAmount,TaxAmount,Total FROM @calculated;
 COMMIT; SELECT @Id;
 END TRY
 BEGIN CATCH
 IF XACT_STATE()<>0 ROLLBACK;
 THROW;
 END CATCH;
END');
 INSERT dbo.__EFMigrationsHistory(MigrationId,ProductVersion) VALUES(N'20261206121500_PurchaseDocuments',N'8.0.34');
 COMMIT;
 END TRY
 BEGIN CATCH
 IF @@TRANCOUNT>0 ROLLBACK;
 THROW;
 END CATCH;
END;
GO

-- GRN and shared stock transaction boundary.
IF NOT EXISTS (SELECT 1 FROM dbo.__EFMigrationsHistory WHERE MigrationId=N'20261206123000_PurchaseReceipts')
BEGIN
 BEGIN TRY
 BEGIN TRANSACTION;
CREATE TABLE dbo.PurchaseReceipts(
 Id int IDENTITY CONSTRAINT PK_PurchaseReceipts PRIMARY KEY,
 BranchId int NOT NULL REFERENCES dbo.Branches(Id),
 OrderId int NOT NULL REFERENCES dbo.PurchaseDocuments(Id),
 Number nvarchar(32) NOT NULL, RequestToken uniqueidentifier NOT NULL,
 SupplierReference nvarchar(100) NULL, Note nvarchar(250) NULL,
 InventoryEnabled bit NOT NULL, StockVoucherId int NULL REFERENCES dbo.StockVouchers(Id),
 UserId int NOT NULL REFERENCES dbo.Users(UserId), PostedUtc datetime2 NOT NULL,
 CONSTRAINT CK_PurchaseReceipts_Stock CHECK(InventoryEnabled=1 OR StockVoucherId IS NULL)
);
CREATE UNIQUE INDEX UX_PurchaseReceipts_Number ON dbo.PurchaseReceipts(BranchId,Number);
CREATE UNIQUE INDEX UX_PurchaseReceipts_Token ON dbo.PurchaseReceipts(RequestToken);
CREATE UNIQUE INDEX UX_PurchaseReceipts_Stock ON dbo.PurchaseReceipts(StockVoucherId) WHERE StockVoucherId IS NOT NULL;
CREATE INDEX IX_PurchaseReceipts_Order ON dbo.PurchaseReceipts(OrderId,Id);
CREATE INDEX IX_PurchaseReceipts_Branch ON dbo.PurchaseReceipts(BranchId,Id DESC);
CREATE TABLE dbo.PurchaseReceiptLines(
 ReceiptId int NOT NULL REFERENCES dbo.PurchaseReceipts(Id),
 OrderLineId int NOT NULL REFERENCES dbo.PurchaseLines(Id),
 Quantity decimal(18,3) NOT NULL,
 CONSTRAINT PK_PurchaseReceiptLines PRIMARY KEY(ReceiptId,OrderLineId),
 CONSTRAINT CK_PurchaseReceiptLines_Quantity CHECK(Quantity>0)
);
CREATE INDEX IX_PurchaseReceiptLines_OrderLine ON dbo.PurchaseReceiptLines(OrderLineId) INCLUDE(Quantity);
EXEC(N'CREATE PROCEDURE dbo.PostStockVoucherCore
 @BranchId int, @DestinationId int=NULL, @Kind int, @UserId int,
 @Token uniqueidentifier, @Note nvarchar(250), @Lines nvarchar(max), @OriginalId int=NULL, @ReceiptId int=NULL, @VoucherId int OUTPUT
AS
BEGIN
 SET NOCOUNT ON; SET XACT_ABORT ON;
 IF @@TRANCOUNT=0 THROW 51000,''Stock core requires a caller transaction.'',1;
 IF @Kind IS NULL OR @Kind NOT BETWEEN 1 AND 8 OR @Token IS NULL OR @Token=''00000000-0000-0000-0000-000000000000''
    OR NULLIF(LTRIM(RTRIM(@Note)),N'''') IS NULL THROW 51001,''Invalid stock voucher.'',1;

 DECLARE @lock int;
 EXEC @lock=sys.sp_getapplock @Resource=N''GarageERP:StockPosting'', @LockMode=''Exclusive'', @LockOwner=''Transaction'', @LockTimeout=10000;
 IF @lock<0 THROW 51002,''Stock is busy. Retry.'',1;
 DECLARE @negative bit;
 SELECT @negative=NegativeStock FROM dbo.ModuleSettings WHERE Id=1 AND Inventory=1 AND SpareParts=1;
 IF @negative IS NULL THROW 51003,''Inventory is disabled.'',1;
 IF NOT EXISTS(SELECT 1 FROM dbo.Users WHERE UserId=@UserId AND (LockoutEnd IS NULL OR LockoutEnd<=SYSUTCDATETIME()))
    THROW 51004,''User is not active.'',1;
 DECLARE @admin bit=0;
 IF EXISTS(SELECT 1 FROM dbo.UserRoles ur JOIN dbo.Roles r ON r.RoleId=ur.RoleId WHERE ur.UserId=@UserId AND r.NormalizedName=N''ADMIN'') SET @admin=1;
 IF @ReceiptId IS NOT NULL
 BEGIN
    IF @Kind<>2 OR @OriginalId IS NOT NULL OR @DestinationId IS NOT NULL OR NOT EXISTS(
       SELECT 1 FROM dbo.PurchaseReceipts WHERE Id=@ReceiptId AND BranchId=@BranchId AND UserId=@UserId AND RequestToken=@Token AND InventoryEnabled=1 AND StockVoucherId IS NULL)
       THROW 51001,''Invalid receipt source.'',1;
    IF NOT EXISTS(SELECT 1 FROM dbo.ModuleSettings WHERE Id=1 AND Purchase=1) THROW 51003,''Purchase is disabled.'',1;
    IF @admin=0 AND EXISTS(SELECT required.Permission FROM (VALUES(N''Purchase.View''),(N''Purchase.Receive'')) required(Permission)
       WHERE NOT EXISTS(SELECT 1 FROM dbo.UserRoles ur JOIN dbo.RolePermissions rp ON rp.RoleId=ur.RoleId WHERE ur.UserId=@UserId AND rp.ClaimType=N''garage.permission'' AND rp.ClaimValue=required.Permission))
       THROW 51004,''Purchase receipt permission denied.'',1;
    SET @Lines=(SELECT l.ProductId,rl.Quantity FROM dbo.PurchaseReceiptLines rl JOIN dbo.PurchaseLines l ON l.Id=rl.OrderLineId WHERE rl.ReceiptId=@ReceiptId FOR JSON PATH);
 END
 ELSE IF @admin=0 AND EXISTS(SELECT required.Permission FROM (VALUES(N''Inventory.View''),(N''Inventory.Post''),(CASE WHEN @Kind=8 THEN N''Inventory.Reverse'' ELSE N''Inventory.Add'' END)) required(Permission)
 WHERE NOT EXISTS(SELECT 1 FROM dbo.UserRoles ur JOIN dbo.RolePermissions rp ON rp.RoleId=ur.RoleId WHERE ur.UserId=@UserId AND rp.ClaimType=N''garage.permission'' AND rp.ClaimValue=required.Permission))
    THROW 51004,''Stock permission denied.'',1;
 IF EXISTS(SELECT 1 FROM dbo.StockVouchers WHERE RequestToken=@Token) THROW 51005,''This request was already posted. Check history.'',1;
 DECLARE @delta TABLE(BranchId int NOT NULL, ProductId int NOT NULL, UnitId int NOT NULL, Quantity decimal(18,3) NOT NULL, PRIMARY KEY(BranchId,ProductId));
 IF @Kind=8
 BEGIN
   SET @DestinationId=NULL;
   IF NOT EXISTS(SELECT 1 FROM dbo.StockVouchers WHERE Id=@OriginalId AND BranchId=@BranchId AND Kind<>8) OR EXISTS(SELECT 1 FROM dbo.StockVouchers WHERE OriginalId=@OriginalId) OR EXISTS(SELECT 1 FROM dbo.PurchaseReceipts WHERE StockVoucherId=@OriginalId)
      THROW 51006,''Voucher cannot be reversed.'',1;
   SELECT @DestinationId=DestinationId FROM dbo.StockVouchers WHERE Id=@OriginalId;
   INSERT @delta SELECT BranchId,ProductId,UnitId,-Quantity FROM dbo.StockMovements WHERE VoucherId=@OriginalId;
 END
 ELSE
 BEGIN
   IF @OriginalId IS NOT NULL OR (@Kind=7 AND (@DestinationId IS NULL OR @DestinationId=@BranchId)) OR (@Kind<>7 AND @DestinationId IS NOT NULL)
      THROW 51001,''Invalid stock voucher.'',1;
   IF COALESCE(ISJSON(@Lines),0)<>1 THROW 51001,''Invalid stock voucher.'',1;
   DECLARE @items TABLE(ProductId int NULL, Quantity decimal(38,10) NULL);
   INSERT @items SELECT ProductId,Quantity FROM OPENJSON(@Lines) WITH(ProductId int ''$.ProductId'', Quantity decimal(38,10) ''$.Quantity'');
   IF (SELECT COUNT(*) FROM @items) NOT BETWEEN 1 AND 100 OR EXISTS(SELECT 1 FROM @items WHERE ProductId IS NULL OR Quantity IS NULL OR Quantity<=0 OR Quantity>999999999999999.999 OR Quantity<>ROUND(Quantity,3)) OR EXISTS(SELECT ProductId FROM @items GROUP BY ProductId HAVING COUNT(*)>1)
      THROW 51007,''Enter unique active products and positive quantities with up to three decimals.'',1;
   IF EXISTS(SELECT 1 FROM @items i LEFT JOIN dbo.Products p ON p.Id=i.ProductId AND p.Active=1 WHERE p.Id IS NULL)
      THROW 51007,''Enter unique active products and positive quantities with up to three decimals.'',1;
   IF @Kind=1 AND EXISTS(SELECT 1 FROM @items i JOIN dbo.StockBalances b ON b.ProductId=i.ProductId AND b.BranchId=@BranchId)
      THROW 51008,''Opening stock is allowed before the first stock movement only.'',1;
   INSERT @delta SELECT @BranchId,p.Id,p.UnitId,CONVERT(decimal(18,3),CASE WHEN @Kind IN(3,5,6,7) THEN -i.Quantity ELSE i.Quantity END)
      FROM @items i JOIN dbo.Products p ON p.Id=i.ProductId;
   IF @Kind=7 INSERT @delta SELECT @DestinationId,ProductId,UnitId,-Quantity FROM @delta WHERE BranchId=@BranchId;
 END;
 IF NOT EXISTS(SELECT 1 FROM @delta) THROW 51001,''Invalid stock voucher.'',1;
 IF EXISTS(SELECT 1 FROM @delta d LEFT JOIN dbo.Branches b ON b.Id=d.BranchId AND b.Active=1 WHERE b.Id IS NULL OR (@admin=0 AND NOT EXISTS(SELECT 1 FROM dbo.UserBranches ub WHERE ub.UserId=@UserId AND ub.BranchId=d.BranchId)))
    THROW 51004,''Branch access denied.'',1;
 IF EXISTS(SELECT 1 FROM @delta d JOIN dbo.StockBalances b ON b.ProductId=d.ProductId WHERE b.UnitId<>d.UnitId)
    THROW 51009,''Product unit does not match existing stock.'',1;
 IF @negative=0 AND EXISTS(SELECT 1 FROM @delta d LEFT JOIN dbo.StockBalances b ON b.BranchId=d.BranchId AND b.ProductId=d.ProductId WHERE COALESCE(b.Quantity,0)+d.Quantity<0)
    THROW 51010,''Insufficient available stock.'',1;
 DECLARE @prefix nvarchar(16),@next int,@digits int,@number nvarchar(32),@text nvarchar(10);
 SELECT @prefix=Prefix,@next=NextNumber,@digits=Digits FROM dbo.DocumentSeries WITH(UPDLOCK) WHERE BranchId=@BranchId AND Kind=0;
 IF @next IS NULL OR @next>=999999999 THROW 51011,''Configure available stock document numbering.'',1;
 SET @text=CONVERT(nvarchar(10),@next);
 SET @number=@prefix+REPLICATE(N''0'',CASE WHEN @digits>LEN(@text) THEN @digits-LEN(@text) ELSE 0 END)+@text;
 UPDATE dbo.DocumentSeries SET NextNumber=NextNumber+1 WHERE BranchId=@BranchId AND Kind=0;
 INSERT dbo.StockVouchers(BranchId,DestinationId,Kind,Number,RequestToken,OriginalId,Note,UserId,PostedUtc)
 VALUES(@BranchId,@DestinationId,@Kind,@number,@Token,@OriginalId,@Note,@UserId,SYSUTCDATETIME());
 DECLARE @id int=CONVERT(int,SCOPE_IDENTITY());
 UPDATE b SET Quantity=b.Quantity+d.Quantity FROM dbo.StockBalances b JOIN @delta d ON d.BranchId=b.BranchId AND d.ProductId=b.ProductId;
 INSERT dbo.StockBalances(BranchId,ProductId,UnitId,Quantity)
 SELECT d.BranchId,d.ProductId,d.UnitId,d.Quantity FROM @delta d WHERE NOT EXISTS(SELECT 1 FROM dbo.StockBalances b WHERE b.BranchId=d.BranchId AND b.ProductId=d.ProductId);
 INSERT dbo.StockMovements(VoucherId,BranchId,ProductId,UnitId,Quantity) SELECT @id,BranchId,ProductId,UnitId,Quantity FROM @delta;
 SET @VoucherId=@id;
END');
EXEC(N'ALTER PROCEDURE dbo.PostStockVoucher
 @BranchId int, @DestinationId int=NULL, @Kind int, @UserId int,
 @Token uniqueidentifier, @Note nvarchar(250), @Lines nvarchar(max), @OriginalId int=NULL
AS
BEGIN
 SET NOCOUNT ON; SET XACT_ABORT ON;
 IF @@TRANCOUNT<>0 THROW 51000,''Stock posting requires its own transaction.'',1;
 SET TRANSACTION ISOLATION LEVEL SERIALIZABLE;
 BEGIN TRY
 BEGIN TRANSACTION;
 DECLARE @id int;
 EXEC dbo.PostStockVoucherCore @BranchId=@BranchId,@DestinationId=@DestinationId,@Kind=@Kind,@UserId=@UserId,@Token=@Token,@Note=@Note,@Lines=@Lines,@OriginalId=@OriginalId,@ReceiptId=NULL,@VoucherId=@id OUTPUT;
 COMMIT;
 SELECT @id;
 END TRY
 BEGIN CATCH
 IF XACT_STATE()<>0 ROLLBACK;
 THROW;
 END CATCH;
END');
EXEC(N'CREATE PROCEDURE dbo.PostPurchaseReceipt
 @BranchId int,@UserId int,@OrderId int,@Token uniqueidentifier,@SupplierReference nvarchar(100)=NULL,@Note nvarchar(250)=NULL,@Lines nvarchar(max)
AS
BEGIN
 SET NOCOUNT ON; SET XACT_ABORT ON;
 IF @@TRANCOUNT<>0 THROW 51300,''Receipt requires its own transaction.'',1;
 IF @Token IS NULL OR @Token=''00000000-0000-0000-0000-000000000000'' OR COALESCE(ISJSON(@Lines),0)<>1 THROW 51301,''Invalid receipt request.'',1;
 SET TRANSACTION ISOLATION LEVEL SERIALIZABLE;
 BEGIN TRY
 BEGIN TRANSACTION;
 -- Global order for integrated receipt: stock lock before purchasing lock.
 DECLARE @lock int;
 EXEC @lock=sys.sp_getapplock @Resource=N''GarageERP:StockPosting'',@LockMode=''Exclusive'',@LockOwner=''Transaction'',@LockTimeout=10000;
 IF @lock<0 THROW 51302,''Stock is busy. Retry.'',1;
 EXEC @lock=sys.sp_getapplock @Resource=N''GarageERP:PurchaseDocuments'',@LockMode=''Exclusive'',@LockOwner=''Transaction'',@LockTimeout=10000;
 IF @lock<0 THROW 51302,''Purchase is busy. Retry.'',1;
 DECLARE @inventory bit;
 SELECT @inventory=Inventory FROM dbo.ModuleSettings WHERE Id=1 AND SpareParts=1 AND Purchase=1;
 IF @inventory IS NULL THROW 51303,''Purchase is disabled.'',1;
 IF NOT EXISTS(SELECT 1 FROM dbo.Users WHERE UserId=@UserId AND (LockoutEnd IS NULL OR LockoutEnd<=SYSUTCDATETIME()))
    THROW 51304,''User or branch access denied.'',1;
 DECLARE @admin bit=0;
 IF EXISTS(SELECT 1 FROM dbo.UserRoles ur JOIN dbo.Roles r ON r.RoleId=ur.RoleId WHERE ur.UserId=@UserId AND r.NormalizedName=N''ADMIN'') SET @admin=1;
 IF @admin=0 AND EXISTS(SELECT p.Permission FROM (VALUES(N''Purchase.View''),(N''Purchase.Receive'')) p(Permission)
    WHERE NOT EXISTS(SELECT 1 FROM dbo.UserRoles ur JOIN dbo.RolePermissions rp ON rp.RoleId=ur.RoleId WHERE ur.UserId=@UserId AND rp.ClaimType=N''garage.permission'' AND rp.ClaimValue=p.Permission))
    THROW 51304,''Receipt permission denied.'',1;
 IF NOT EXISTS(SELECT 1 FROM dbo.Branches b WHERE b.Id=@BranchId AND b.Active=1 AND (@admin=1 OR EXISTS(SELECT 1 FROM dbo.UserBranches ub WHERE ub.UserId=@UserId AND ub.BranchId=b.Id)))
    THROW 51304,''Branch access denied.'',1;
 IF EXISTS(SELECT 1 FROM dbo.PurchaseReceipts WHERE RequestToken=@Token) THROW 51305,''Already received. Check receipt history.'',1;
 IF NOT EXISTS(SELECT 1 FROM dbo.PurchaseDocuments d JOIN dbo.Suppliers s ON s.Id=d.SupplierId WHERE d.Id=@OrderId AND d.BranchId=@BranchId AND d.Kind=2 AND d.Status=1 AND s.Active=1)
    THROW 51306,''Select an approved purchase order with active supplier in this branch.'',1;
 DECLARE @items TABLE(OrderLineId int NULL,Quantity decimal(28,9) NULL);
 INSERT @items SELECT OrderLineId,Quantity FROM OPENJSON(@Lines) WITH(OrderLineId int ''$.OrderLineId'',Quantity decimal(28,9) ''$.Quantity'');
 IF (SELECT COUNT(*) FROM @items) NOT BETWEEN 1 AND 100 OR EXISTS(SELECT OrderLineId FROM @items GROUP BY OrderLineId HAVING COUNT(*)>1)
    OR EXISTS(SELECT 1 FROM @items WHERE OrderLineId IS NULL OR Quantity IS NULL OR Quantity<=0 OR Quantity>999999999 OR Quantity<>ROUND(Quantity,3))
    THROW 51307,''Enter unique order lines and positive quantities with three decimals.'',1;
 IF EXISTS(SELECT 1 FROM @items i LEFT JOIN dbo.PurchaseLines l ON l.Id=i.OrderLineId AND l.DocumentId=@OrderId
    LEFT JOIN dbo.Products p ON p.Id=l.ProductId AND p.Active=1 AND p.UnitId=l.UnitId
    LEFT JOIN dbo.Lookups u ON u.Id=l.UnitId AND u.Kind=5 AND u.Active=1
    WHERE l.Id IS NULL OR p.Id IS NULL OR u.Id IS NULL)
    THROW 51307,''Invalid order product or changed unit.'',1;
 IF EXISTS(SELECT 1 FROM @items i JOIN dbo.PurchaseLines l ON l.Id=i.OrderLineId
    WHERE i.Quantity>l.Quantity-COALESCE((SELECT CONVERT(decimal(18,3),SUM(r.Quantity)) FROM dbo.PurchaseReceiptLines r WHERE r.OrderLineId=l.Id),0))
    THROW 51308,''Receipt exceeds outstanding order quantity.'',1;
 DECLARE @prefix nvarchar(16),@next int,@digits int,@number nvarchar(32),@text nvarchar(10);
 SELECT @prefix=Prefix,@next=NextNumber,@digits=Digits FROM dbo.DocumentSeries WITH(UPDLOCK) WHERE BranchId=@BranchId AND Kind=3;
 IF @next IS NULL OR @next>=999999999 THROW 51309,''Configure receipt numbering.'',1;
 SET @text=CONVERT(nvarchar(10),@next);
 SET @number=@prefix+REPLICATE(N''0'',CASE WHEN @digits>LEN(@text) THEN @digits-LEN(@text) ELSE 0 END)+@text;
 UPDATE dbo.DocumentSeries SET NextNumber=NextNumber+1 WHERE BranchId=@BranchId AND Kind=3;
 INSERT dbo.PurchaseReceipts(BranchId,OrderId,Number,RequestToken,SupplierReference,Note,InventoryEnabled,UserId,PostedUtc)
 VALUES(@BranchId,@OrderId,@number,@Token,@SupplierReference,@Note,@inventory,@UserId,SYSUTCDATETIME());
 DECLARE @id int=CONVERT(int,SCOPE_IDENTITY()),@stock int,@stockNote nvarchar(250)=N''GRN ''+@number;
 INSERT dbo.PurchaseReceiptLines(ReceiptId,OrderLineId,Quantity)
 SELECT @id,OrderLineId,Quantity FROM @items;
 IF @inventory=1
 BEGIN
    EXEC dbo.PostStockVoucherCore @BranchId=@BranchId,@Kind=2,@UserId=@UserId,@Token=@Token,@Note=@stockNote,@Lines=NULL,@ReceiptId=@id,@VoucherId=@stock OUTPUT;
    IF @stock IS NULL THROW 51310,''Stock receipt did not post.'',1;
    UPDATE dbo.PurchaseReceipts SET StockVoucherId=@stock WHERE Id=@id;
 END;
 COMMIT;
 SELECT @id;
 END TRY
 BEGIN CATCH
 IF XACT_STATE()<>0 ROLLBACK;
 THROW;
 END CATCH;
END');
 INSERT dbo.__EFMigrationsHistory(MigrationId,ProductVersion) VALUES(N'20261206123000_PurchaseReceipts',N'8.0.34');
 COMMIT;
 END TRY
 BEGIN CATCH
 IF @@TRANCOUNT>0 ROLLBACK;
 THROW;
 END CATCH;
END;
GO

-- Purchase invoice and supplier payment.
IF NOT EXISTS (SELECT 1 FROM dbo.__EFMigrationsHistory WHERE MigrationId=N'20261206124500_PurchaseBilling')
BEGIN
 BEGIN TRY
 BEGIN TRANSACTION;
CREATE TABLE dbo.PurchaseInvoices(
 Id int IDENTITY CONSTRAINT PK_PurchaseInvoices PRIMARY KEY,
 ReceiptId int NOT NULL REFERENCES dbo.PurchaseReceipts(Id),
 BranchId int NOT NULL REFERENCES dbo.Branches(Id),
 SupplierId int NOT NULL REFERENCES dbo.Suppliers(Id),
 Number nvarchar(32) NOT NULL, SupplierReference nvarchar(100) NOT NULL,
 InvoiceDate date NOT NULL, DueDate date NULL, RequestToken uniqueidentifier NOT NULL,
 UserId int NOT NULL REFERENCES dbo.Users(UserId), PostedUtc datetime2 NOT NULL,
 CONSTRAINT CK_PurchaseInvoices_DueDate CHECK(DueDate IS NULL OR DueDate>=InvoiceDate)
);
CREATE UNIQUE INDEX UX_PurchaseInvoices_Receipt ON dbo.PurchaseInvoices(ReceiptId);
CREATE UNIQUE INDEX UX_PurchaseInvoices_Number ON dbo.PurchaseInvoices(BranchId,Number);
CREATE UNIQUE INDEX UX_PurchaseInvoices_Reference ON dbo.PurchaseInvoices(SupplierId,SupplierReference);
CREATE UNIQUE INDEX UX_PurchaseInvoices_Token ON dbo.PurchaseInvoices(RequestToken);
CREATE INDEX IX_PurchaseInvoices_BranchSupplier ON dbo.PurchaseInvoices(BranchId,SupplierId,Id);
CREATE TABLE dbo.PurchaseInvoiceLines(
 InvoiceId int NOT NULL REFERENCES dbo.PurchaseInvoices(Id),
 OrderLineId int NOT NULL REFERENCES dbo.PurchaseLines(Id),
 NetAmount decimal(18,3) NOT NULL, TaxAmount decimal(18,3) NOT NULL,
 CONSTRAINT PK_PurchaseInvoiceLines PRIMARY KEY(InvoiceId,OrderLineId),
 CONSTRAINT CK_PurchaseInvoiceLines_Amounts CHECK(NetAmount>=0 AND TaxAmount>=0)
);
CREATE TABLE dbo.SupplierPayments(
 Id int IDENTITY CONSTRAINT PK_SupplierPayments PRIMARY KEY,
 InvoiceId int NOT NULL REFERENCES dbo.PurchaseInvoices(Id),
 BranchId int NOT NULL REFERENCES dbo.Branches(Id),
 Number nvarchar(32) NOT NULL, PaymentTypeId int NOT NULL REFERENCES dbo.Lookups(Id),
 Amount decimal(18,3) NOT NULL, Reference nvarchar(100) NULL,
 RequestToken uniqueidentifier NOT NULL, UserId int NOT NULL REFERENCES dbo.Users(UserId), PostedUtc datetime2 NOT NULL,
 CONSTRAINT CK_SupplierPayments_Amount CHECK(Amount>0)
);
CREATE UNIQUE INDEX UX_SupplierPayments_Number ON dbo.SupplierPayments(BranchId,Number);
CREATE UNIQUE INDEX UX_SupplierPayments_Token ON dbo.SupplierPayments(RequestToken);
CREATE INDEX IX_SupplierPayments_Invoice ON dbo.SupplierPayments(InvoiceId,Id) INCLUDE(Amount);
EXEC(N'CREATE FUNCTION dbo.PurchaseInvoiceAmounts(@ReceiptId int)
RETURNS TABLE AS RETURN
(
 SELECT rl.OrderLineId,rl.Quantity,
 CONVERT(decimal(18,3),ROUND(l.NetAmount*qty.AfterQty/CONVERT(decimal(12,3),l.Quantity),3)-ROUND(l.NetAmount*qty.BeforeQty/CONVERT(decimal(12,3),l.Quantity),3)) NetAmount,
 CONVERT(decimal(18,3),ROUND(l.TaxAmount*qty.AfterQty/CONVERT(decimal(12,3),l.Quantity),3)-ROUND(l.TaxAmount*qty.BeforeQty/CONVERT(decimal(12,3),l.Quantity),3)) TaxAmount
 FROM dbo.PurchaseReceiptLines rl JOIN dbo.PurchaseLines l ON l.Id=rl.OrderLineId
 OUTER APPLY(SELECT CONVERT(decimal(12,3),COALESCE(SUM(r.Quantity),0)) BeforeQty FROM dbo.PurchaseReceiptLines r
             WHERE r.OrderLineId=rl.OrderLineId AND r.ReceiptId<rl.ReceiptId) prev
 CROSS APPLY(SELECT prev.BeforeQty,CONVERT(decimal(12,3),prev.BeforeQty+rl.Quantity) AfterQty) qty
 WHERE rl.ReceiptId=@ReceiptId
);');
EXEC(N'CREATE PROCEDURE dbo.PostPurchaseInvoice
 @BranchId int,@UserId int,@ReceiptId int,@Token uniqueidentifier,@SupplierReference nvarchar(100),
 @InvoiceDate date,@DueDate date=NULL,@ConfirmedTotal decimal(28,9)
AS
BEGIN
 SET NOCOUNT ON; SET XACT_ABORT ON;
 IF @@TRANCOUNT<>0 THROW 51400,''Invoice requires its own transaction.'',1;
 SET @SupplierReference=LTRIM(RTRIM(@SupplierReference));
 IF @Token IS NULL OR @Token=''00000000-0000-0000-0000-000000000000'' OR NULLIF(@SupplierReference,N'''') IS NULL OR @InvoiceDate IS NULL
 OR @InvoiceDate<''19000101'' OR @InvoiceDate>CONVERT(date,DATEADD(hour,3,SYSUTCDATETIME())) OR (@DueDate IS NOT NULL AND @DueDate<@InvoiceDate)
 OR @ConfirmedTotal IS NULL OR @ConfirmedTotal<0 OR @ConfirmedTotal>999999999999999.999 OR @ConfirmedTotal<>ROUND(@ConfirmedTotal,3)
 THROW 51401,''Check supplier invoice reference, date and total.'',1;
 SET TRANSACTION ISOLATION LEVEL SERIALIZABLE;
 BEGIN TRY
 BEGIN TRANSACTION;
 DECLARE @lock int;
 EXEC @lock=sys.sp_getapplock @Resource=N''GarageERP:PurchaseDocuments'',@LockMode=''Exclusive'',@LockOwner=''Transaction'',@LockTimeout=10000;
 IF @lock<0 THROW 51402,''Purchase is busy. Retry.'',1;
 DECLARE @vat bit;
 SELECT @vat=Vat FROM dbo.ModuleSettings WHERE Id=1 AND SpareParts=1 AND Purchase=1;
 IF @vat IS NULL THROW 51403,''Purchase is disabled.'',1;
 DECLARE @admin bit=0;
 IF EXISTS(SELECT 1 FROM dbo.UserRoles ur JOIN dbo.Roles r ON r.RoleId=ur.RoleId WHERE ur.UserId=@UserId AND r.NormalizedName=N''ADMIN'') SET @admin=1;
 IF NOT EXISTS(SELECT 1 FROM dbo.Users WHERE UserId=@UserId AND (LockoutEnd IS NULL OR LockoutEnd<=SYSUTCDATETIME()))
 OR NOT EXISTS(SELECT 1 FROM dbo.Branches b WHERE b.Id=@BranchId AND b.Active=1 AND (@admin=1 OR EXISTS(SELECT 1 FROM dbo.UserBranches ub WHERE ub.UserId=@UserId AND ub.BranchId=b.Id)))
 OR (@admin=0 AND EXISTS(SELECT p.Permission FROM (VALUES(N''Purchase.View''),(N''Purchase.Post'')) p(Permission)
 WHERE NOT EXISTS(SELECT 1 FROM dbo.UserRoles ur JOIN dbo.RolePermissions rp ON rp.RoleId=ur.RoleId WHERE ur.UserId=@UserId AND rp.ClaimType=N''garage.permission'' AND rp.ClaimValue=p.Permission)))
 THROW 51404,''User, branch or invoice permission denied.'',1;
 DECLARE @supplier int;
 SELECT @supplier=d.SupplierId FROM dbo.PurchaseReceipts r JOIN dbo.PurchaseDocuments d ON d.Id=r.OrderId
 JOIN dbo.Suppliers s ON s.Id=d.SupplierId AND s.Active=1 WHERE r.Id=@ReceiptId AND r.BranchId=@BranchId AND d.BranchId=@BranchId AND d.Kind=2 AND d.Status=1;
 IF @supplier IS NULL THROW 51405,''Select a posted receipt for an active supplier in this branch.'',1;
 IF EXISTS(SELECT 1 FROM dbo.PurchaseInvoices WHERE ReceiptId=@ReceiptId OR RequestToken=@Token OR (SupplierId=@supplier AND SupplierReference=@SupplierReference))
 THROW 51406,''Receipt or supplier invoice already posted.'',1;
 IF @vat=0 AND EXISTS(SELECT 1 FROM dbo.PurchaseReceiptLines r JOIN dbo.PurchaseLines l ON l.Id=r.OrderLineId WHERE r.ReceiptId=@ReceiptId AND l.TaxId IS NOT NULL)
 THROW 51407,''VAT is disabled. Review the approved purchase.'',1;
 DECLARE @amounts TABLE(OrderLineId int PRIMARY KEY,NetAmount decimal(18,3),TaxAmount decimal(18,3));
 INSERT @amounts SELECT OrderLineId,NetAmount,TaxAmount FROM dbo.PurchaseInvoiceAmounts(@ReceiptId);
 DECLARE @total decimal(18,3)=(SELECT SUM(NetAmount+TaxAmount) FROM @amounts);
 IF @total IS NULL OR @total<>@ConfirmedTotal THROW 51408,''Supplier invoice total does not match approved receipt allocation.'',1;
 DECLARE @prefix nvarchar(16),@next int,@digits int,@number nvarchar(32),@text nvarchar(10);
 SELECT @prefix=Prefix,@next=NextNumber,@digits=Digits FROM dbo.DocumentSeries WITH(UPDLOCK) WHERE BranchId=@BranchId AND Kind=4;
 IF @next IS NULL OR @next>=999999999 THROW 51409,''Configure invoice numbering.'',1;
 SET @text=CONVERT(nvarchar(10),@next);
 SET @number=@prefix+REPLICATE(N''0'',CASE WHEN @digits>LEN(@text) THEN @digits-LEN(@text) ELSE 0 END)+@text;
 UPDATE dbo.DocumentSeries SET NextNumber=NextNumber+1 WHERE BranchId=@BranchId AND Kind=4;
 INSERT dbo.PurchaseInvoices(ReceiptId,BranchId,SupplierId,Number,SupplierReference,InvoiceDate,DueDate,RequestToken,UserId,PostedUtc)
 VALUES(@ReceiptId,@BranchId,@supplier,@number,@SupplierReference,@InvoiceDate,@DueDate,@Token,@UserId,SYSUTCDATETIME());
 DECLARE @id int=CONVERT(int,SCOPE_IDENTITY());
 INSERT dbo.PurchaseInvoiceLines(InvoiceId,OrderLineId,NetAmount,TaxAmount) SELECT @id,OrderLineId,NetAmount,TaxAmount FROM @amounts;
 COMMIT; SELECT @id;
 END TRY
 BEGIN CATCH
 IF XACT_STATE()<>0 ROLLBACK;
 THROW;
 END CATCH;
END');
EXEC(N'CREATE PROCEDURE dbo.PostSupplierPayment
 @BranchId int,@UserId int,@InvoiceId int,@Token uniqueidentifier,@PaymentTypeId int,@Amount decimal(28,9),@Reference nvarchar(100)=NULL
AS
BEGIN
 SET NOCOUNT ON; SET XACT_ABORT ON;
 IF @@TRANCOUNT<>0 THROW 51400,''Payment requires its own transaction.'',1;
 IF @Token IS NULL OR @Token=''00000000-0000-0000-0000-000000000000'' OR @Amount IS NULL OR @Amount<=0 OR @Amount>999999999999999.999 OR @Amount<>ROUND(@Amount,3)
 THROW 51401,''Enter a positive three-decimal payment.'',1;
 SET TRANSACTION ISOLATION LEVEL SERIALIZABLE;
 BEGIN TRY
 BEGIN TRANSACTION;
 DECLARE @lock int;
 EXEC @lock=sys.sp_getapplock @Resource=N''GarageERP:PurchaseDocuments'',@LockMode=''Exclusive'',@LockOwner=''Transaction'',@LockTimeout=10000;
 IF @lock<0 THROW 51402,''Purchase is busy. Retry.'',1;
 IF NOT EXISTS(SELECT 1 FROM dbo.ModuleSettings WHERE Id=1 AND SpareParts=1 AND Purchase=1 AND Accounting=1)
 THROW 51403,''Supplier accounting is disabled.'',1;
 DECLARE @admin bit=0;
 IF EXISTS(SELECT 1 FROM dbo.UserRoles ur JOIN dbo.Roles r ON r.RoleId=ur.RoleId WHERE ur.UserId=@UserId AND r.NormalizedName=N''ADMIN'') SET @admin=1;
 IF NOT EXISTS(SELECT 1 FROM dbo.Users WHERE UserId=@UserId AND (LockoutEnd IS NULL OR LockoutEnd<=SYSUTCDATETIME()))
 OR NOT EXISTS(SELECT 1 FROM dbo.Branches b WHERE b.Id=@BranchId AND b.Active=1 AND (@admin=1 OR EXISTS(SELECT 1 FROM dbo.UserBranches ub WHERE ub.UserId=@UserId AND ub.BranchId=b.Id)))
 OR (@admin=0 AND EXISTS(SELECT p.Permission FROM (VALUES(N''SupplierAccounts.View''),(N''SupplierAccounts.Post'')) p(Permission)
 WHERE NOT EXISTS(SELECT 1 FROM dbo.UserRoles ur JOIN dbo.RolePermissions rp ON rp.RoleId=ur.RoleId WHERE ur.UserId=@UserId AND rp.ClaimType=N''garage.permission'' AND rp.ClaimValue=p.Permission)))
 THROW 51404,''User, branch or payment permission denied.'',1;
 IF NOT EXISTS(SELECT 1 FROM dbo.PurchaseInvoices WHERE Id=@InvoiceId AND BranchId=@BranchId)
 THROW 51405,''Invoice not found in this branch.'',1;
 IF EXISTS(SELECT 1 FROM dbo.SupplierPayments WHERE RequestToken=@Token) THROW 51406,''Payment already posted.'',1;
 IF NOT EXISTS(SELECT 1 FROM dbo.Lookups WHERE Id=@PaymentTypeId AND Kind=1 AND Active=1 AND Code<>N''CREDIT'')
 THROW 51407,''Select an active non-credit payment type.'',1;
 DECLARE @total decimal(18,3)=(SELECT SUM(NetAmount+TaxAmount) FROM dbo.PurchaseInvoiceLines WHERE InvoiceId=@InvoiceId),
 @paid decimal(18,3)=(SELECT COALESCE(SUM(Amount),0) FROM dbo.SupplierPayments WHERE InvoiceId=@InvoiceId);
 IF @total IS NULL OR @Amount>@total-@paid THROW 51408,''Payment exceeds outstanding invoice amount.'',1;
 DECLARE @prefix nvarchar(16),@next int,@digits int,@number nvarchar(32),@text nvarchar(10);
 SELECT @prefix=Prefix,@next=NextNumber,@digits=Digits FROM dbo.DocumentSeries WITH(UPDLOCK) WHERE BranchId=@BranchId AND Kind=10;
 IF @next IS NULL OR @next>=999999999 THROW 51409,''Configure payment numbering.'',1;
 SET @text=CONVERT(nvarchar(10),@next);
 SET @number=@prefix+REPLICATE(N''0'',CASE WHEN @digits>LEN(@text) THEN @digits-LEN(@text) ELSE 0 END)+@text;
 UPDATE dbo.DocumentSeries SET NextNumber=NextNumber+1 WHERE BranchId=@BranchId AND Kind=10;
 INSERT dbo.SupplierPayments(InvoiceId,BranchId,Number,PaymentTypeId,Amount,Reference,RequestToken,UserId,PostedUtc)
 VALUES(@InvoiceId,@BranchId,@number,@PaymentTypeId,@Amount,NULLIF(LTRIM(RTRIM(@Reference)),N''''),@Token,@UserId,SYSUTCDATETIME());
 DECLARE @id int=CONVERT(int,SCOPE_IDENTITY());
 COMMIT; SELECT @id;
 END TRY
 BEGIN CATCH
 IF XACT_STATE()<>0 ROLLBACK;
 THROW;
 END CATCH;
END');
 INSERT dbo.__EFMigrationsHistory(MigrationId,ProductVersion) VALUES(N'20261206124500_PurchaseBilling',N'8.0.34');
 COMMIT;
 END TRY
 BEGIN CATCH
 IF @@TRANCOUNT>0 ROLLBACK;
 THROW;
 END CATCH;
END;
GO

-- Source-linked purchase corrections.
IF NOT EXISTS (SELECT 1 FROM dbo.__EFMigrationsHistory WHERE MigrationId=N'20261206130000_PurchaseCorrections')
BEGIN
 BEGIN TRY
 BEGIN TRANSACTION;
ALTER TABLE dbo.SupplierPayments ADD OriginalId int NULL CONSTRAINT FK_SupplierPayments_Original REFERENCES dbo.SupplierPayments(Id);
EXEC(N'CREATE UNIQUE INDEX UX_SupplierPayments_Original ON dbo.SupplierPayments(OriginalId) WHERE OriginalId IS NOT NULL;');
CREATE TABLE dbo.PurchaseReturns(
 Id int IDENTITY CONSTRAINT PK_PurchaseReturns PRIMARY KEY,
 InvoiceId int NOT NULL REFERENCES dbo.PurchaseInvoices(Id),
 BranchId int NOT NULL REFERENCES dbo.Branches(Id),
 Number nvarchar(32) NOT NULL, RequestToken uniqueidentifier NOT NULL,
 Note nvarchar(250) NOT NULL, StockVoucherId int NULL REFERENCES dbo.StockVouchers(Id),
 UserId int NOT NULL REFERENCES dbo.Users(UserId), PostedUtc datetime2 NOT NULL
);
CREATE UNIQUE INDEX UX_PurchaseReturns_Invoice ON dbo.PurchaseReturns(InvoiceId);
CREATE UNIQUE INDEX UX_PurchaseReturns_Number ON dbo.PurchaseReturns(BranchId,Number);
CREATE UNIQUE INDEX UX_PurchaseReturns_Token ON dbo.PurchaseReturns(RequestToken);
CREATE UNIQUE INDEX UX_PurchaseReturns_Stock ON dbo.PurchaseReturns(StockVoucherId) WHERE StockVoucherId IS NOT NULL;
EXEC(N'ALTER PROCEDURE dbo.PostStockVoucherCore
 @BranchId int, @DestinationId int=NULL, @Kind int, @UserId int,
 @Token uniqueidentifier, @Note nvarchar(250), @Lines nvarchar(max), @OriginalId int=NULL, @ReceiptId int=NULL, @VoucherId int OUTPUT, @ReturnId int=NULL
AS
BEGIN
 SET NOCOUNT ON; SET XACT_ABORT ON;
 IF @@TRANCOUNT=0 THROW 51000,''Stock core requires a caller transaction.'',1;
 IF @Kind IS NULL OR @Kind NOT BETWEEN 1 AND 8 OR @Token IS NULL OR @Token=''00000000-0000-0000-0000-000000000000''
    OR NULLIF(LTRIM(RTRIM(@Note)),N'''') IS NULL THROW 51001,''Invalid stock voucher.'',1;

 DECLARE @lock int;
 EXEC @lock=sys.sp_getapplock @Resource=N''GarageERP:StockPosting'', @LockMode=''Exclusive'', @LockOwner=''Transaction'', @LockTimeout=10000;
 IF @lock<0 THROW 51002,''Stock is busy. Retry.'',1;
 DECLARE @negative bit;
 SELECT @negative=NegativeStock FROM dbo.ModuleSettings WHERE Id=1 AND Inventory=1 AND SpareParts=1;
 IF @negative IS NULL THROW 51003,''Inventory is disabled.'',1;
 IF NOT EXISTS(SELECT 1 FROM dbo.Users WHERE UserId=@UserId AND (LockoutEnd IS NULL OR LockoutEnd<=SYSUTCDATETIME()))
    THROW 51004,''User is not active.'',1;
 DECLARE @admin bit=0;
 IF EXISTS(SELECT 1 FROM dbo.UserRoles ur JOIN dbo.Roles r ON r.RoleId=ur.RoleId WHERE ur.UserId=@UserId AND r.NormalizedName=N''ADMIN'') SET @admin=1;
 IF @ReturnId IS NOT NULL
 BEGIN
    IF @Kind<>8 OR @ReceiptId IS NOT NULL OR @DestinationId IS NOT NULL OR NOT EXISTS(
       SELECT 1 FROM dbo.PurchaseReturns r JOIN dbo.PurchaseInvoices i ON i.Id=r.InvoiceId
       JOIN dbo.PurchaseReceipts gr ON gr.Id=i.ReceiptId
       WHERE r.Id=@ReturnId AND r.BranchId=@BranchId AND r.UserId=@UserId AND r.RequestToken=@Token
       AND r.StockVoucherId IS NULL AND gr.InventoryEnabled=1 AND gr.StockVoucherId=@OriginalId)
       THROW 51001,''Invalid purchase return source.'',1;
    IF NOT EXISTS(SELECT 1 FROM dbo.ModuleSettings WHERE Id=1 AND Purchase=1) THROW 51003,''Purchase is disabled.'',1;
    IF @admin=0 AND EXISTS(SELECT required.Permission FROM (VALUES(N''Purchase.View''),(N''Purchase.Post''),(N''Purchase.Reverse'')) required(Permission)
       WHERE NOT EXISTS(SELECT 1 FROM dbo.UserRoles ur JOIN dbo.RolePermissions rp ON rp.RoleId=ur.RoleId WHERE ur.UserId=@UserId AND rp.ClaimType=N''garage.permission'' AND rp.ClaimValue=required.Permission))
       THROW 51004,''Purchase return permission denied.'',1;
 END
 ELSE IF @ReceiptId IS NOT NULL
 BEGIN
    IF @Kind<>2 OR @OriginalId IS NOT NULL OR @DestinationId IS NOT NULL OR NOT EXISTS(
       SELECT 1 FROM dbo.PurchaseReceipts WHERE Id=@ReceiptId AND BranchId=@BranchId AND UserId=@UserId AND RequestToken=@Token AND InventoryEnabled=1 AND StockVoucherId IS NULL)
       THROW 51001,''Invalid receipt source.'',1;
    IF NOT EXISTS(SELECT 1 FROM dbo.ModuleSettings WHERE Id=1 AND Purchase=1) THROW 51003,''Purchase is disabled.'',1;
    IF @admin=0 AND EXISTS(SELECT required.Permission FROM (VALUES(N''Purchase.View''),(N''Purchase.Receive'')) required(Permission)
       WHERE NOT EXISTS(SELECT 1 FROM dbo.UserRoles ur JOIN dbo.RolePermissions rp ON rp.RoleId=ur.RoleId WHERE ur.UserId=@UserId AND rp.ClaimType=N''garage.permission'' AND rp.ClaimValue=required.Permission))
       THROW 51004,''Purchase receipt permission denied.'',1;
    SET @Lines=(SELECT l.ProductId,rl.Quantity FROM dbo.PurchaseReceiptLines rl JOIN dbo.PurchaseLines l ON l.Id=rl.OrderLineId WHERE rl.ReceiptId=@ReceiptId FOR JSON PATH);
 END
 ELSE IF @admin=0 AND EXISTS(SELECT required.Permission FROM (VALUES(N''Inventory.View''),(N''Inventory.Post''),(CASE WHEN @Kind=8 THEN N''Inventory.Reverse'' ELSE N''Inventory.Add'' END)) required(Permission)
 WHERE NOT EXISTS(SELECT 1 FROM dbo.UserRoles ur JOIN dbo.RolePermissions rp ON rp.RoleId=ur.RoleId WHERE ur.UserId=@UserId AND rp.ClaimType=N''garage.permission'' AND rp.ClaimValue=required.Permission))
    THROW 51004,''Stock permission denied.'',1;
 IF EXISTS(SELECT 1 FROM dbo.StockVouchers WHERE RequestToken=@Token) THROW 51005,''This request was already posted. Check history.'',1;
 DECLARE @delta TABLE(BranchId int NOT NULL, ProductId int NOT NULL, UnitId int NOT NULL, Quantity decimal(18,3) NOT NULL, PRIMARY KEY(BranchId,ProductId));
 IF @Kind=8
 BEGIN
   SET @DestinationId=NULL;
   IF NOT EXISTS(SELECT 1 FROM dbo.StockVouchers WHERE Id=@OriginalId AND BranchId=@BranchId AND Kind<>8) OR EXISTS(SELECT 1 FROM dbo.StockVouchers WHERE OriginalId=@OriginalId) OR (@ReturnId IS NULL AND EXISTS(SELECT 1 FROM dbo.PurchaseReceipts WHERE StockVoucherId=@OriginalId))
      THROW 51006,''Voucher cannot be reversed.'',1;
   SELECT @DestinationId=DestinationId FROM dbo.StockVouchers WHERE Id=@OriginalId;
   INSERT @delta SELECT BranchId,ProductId,UnitId,-Quantity FROM dbo.StockMovements WHERE VoucherId=@OriginalId;
 END
 ELSE
 BEGIN
   IF @OriginalId IS NOT NULL OR (@Kind=7 AND (@DestinationId IS NULL OR @DestinationId=@BranchId)) OR (@Kind<>7 AND @DestinationId IS NOT NULL)
      THROW 51001,''Invalid stock voucher.'',1;
   IF COALESCE(ISJSON(@Lines),0)<>1 THROW 51001,''Invalid stock voucher.'',1;
   DECLARE @items TABLE(ProductId int NULL, Quantity decimal(38,10) NULL);
   INSERT @items SELECT ProductId,Quantity FROM OPENJSON(@Lines) WITH(ProductId int ''$.ProductId'', Quantity decimal(38,10) ''$.Quantity'');
   IF (SELECT COUNT(*) FROM @items) NOT BETWEEN 1 AND 100 OR EXISTS(SELECT 1 FROM @items WHERE ProductId IS NULL OR Quantity IS NULL OR Quantity<=0 OR Quantity>999999999999999.999 OR Quantity<>ROUND(Quantity,3)) OR EXISTS(SELECT ProductId FROM @items GROUP BY ProductId HAVING COUNT(*)>1)
      THROW 51007,''Enter unique active products and positive quantities with up to three decimals.'',1;
   IF EXISTS(SELECT 1 FROM @items i LEFT JOIN dbo.Products p ON p.Id=i.ProductId AND p.Active=1 WHERE p.Id IS NULL)
      THROW 51007,''Enter unique active products and positive quantities with up to three decimals.'',1;
   IF @Kind=1 AND EXISTS(SELECT 1 FROM @items i JOIN dbo.StockBalances b ON b.ProductId=i.ProductId AND b.BranchId=@BranchId)
      THROW 51008,''Opening stock is allowed before the first stock movement only.'',1;
   INSERT @delta SELECT @BranchId,p.Id,p.UnitId,CONVERT(decimal(18,3),CASE WHEN @Kind IN(3,5,6,7) THEN -i.Quantity ELSE i.Quantity END)
      FROM @items i JOIN dbo.Products p ON p.Id=i.ProductId;
   IF @Kind=7 INSERT @delta SELECT @DestinationId,ProductId,UnitId,-Quantity FROM @delta WHERE BranchId=@BranchId;
 END;
 IF NOT EXISTS(SELECT 1 FROM @delta) THROW 51001,''Invalid stock voucher.'',1;
 IF EXISTS(SELECT 1 FROM @delta d LEFT JOIN dbo.Branches b ON b.Id=d.BranchId AND b.Active=1 WHERE b.Id IS NULL OR (@admin=0 AND NOT EXISTS(SELECT 1 FROM dbo.UserBranches ub WHERE ub.UserId=@UserId AND ub.BranchId=d.BranchId)))
    THROW 51004,''Branch access denied.'',1;
 IF EXISTS(SELECT 1 FROM @delta d JOIN dbo.StockBalances b ON b.ProductId=d.ProductId WHERE b.UnitId<>d.UnitId)
    THROW 51009,''Product unit does not match existing stock.'',1;
 IF @negative=0 AND EXISTS(SELECT 1 FROM @delta d LEFT JOIN dbo.StockBalances b ON b.BranchId=d.BranchId AND b.ProductId=d.ProductId WHERE COALESCE(b.Quantity,0)+d.Quantity<0)
    THROW 51010,''Insufficient available stock.'',1;
 DECLARE @prefix nvarchar(16),@next int,@digits int,@number nvarchar(32),@text nvarchar(10);
 SELECT @prefix=Prefix,@next=NextNumber,@digits=Digits FROM dbo.DocumentSeries WITH(UPDLOCK) WHERE BranchId=@BranchId AND Kind=0;
 IF @next IS NULL OR @next>=999999999 THROW 51011,''Configure available stock document numbering.'',1;
 SET @text=CONVERT(nvarchar(10),@next);
 SET @number=@prefix+REPLICATE(N''0'',CASE WHEN @digits>LEN(@text) THEN @digits-LEN(@text) ELSE 0 END)+@text;
 UPDATE dbo.DocumentSeries SET NextNumber=NextNumber+1 WHERE BranchId=@BranchId AND Kind=0;
 INSERT dbo.StockVouchers(BranchId,DestinationId,Kind,Number,RequestToken,OriginalId,Note,UserId,PostedUtc)
 VALUES(@BranchId,@DestinationId,@Kind,@number,@Token,@OriginalId,@Note,@UserId,SYSUTCDATETIME());
 DECLARE @id int=CONVERT(int,SCOPE_IDENTITY());
 UPDATE b SET Quantity=b.Quantity+d.Quantity FROM dbo.StockBalances b JOIN @delta d ON d.BranchId=b.BranchId AND d.ProductId=b.ProductId;
 INSERT dbo.StockBalances(BranchId,ProductId,UnitId,Quantity)
 SELECT d.BranchId,d.ProductId,d.UnitId,d.Quantity FROM @delta d WHERE NOT EXISTS(SELECT 1 FROM dbo.StockBalances b WHERE b.BranchId=d.BranchId AND b.ProductId=d.ProductId);
 INSERT dbo.StockMovements(VoucherId,BranchId,ProductId,UnitId,Quantity) SELECT @id,BranchId,ProductId,UnitId,Quantity FROM @delta;
 SET @VoucherId=@id;
END');
EXEC(N'ALTER PROCEDURE dbo.PostSupplierPayment
 @BranchId int,@UserId int,@InvoiceId int,@Token uniqueidentifier,@PaymentTypeId int,@Amount decimal(28,9),@Reference nvarchar(100)=NULL,@OriginalId int=NULL
AS
BEGIN
 SET NOCOUNT ON; SET XACT_ABORT ON;
 IF @@TRANCOUNT<>0 THROW 51400,''Payment requires its own transaction.'',1;
 IF @Token IS NULL OR @Token=''00000000-0000-0000-0000-000000000000'' OR (@OriginalId IS NULL AND (@Amount IS NULL OR @Amount<=0 OR @Amount>999999999999999.999 OR @Amount<>ROUND(@Amount,3)))
 OR (@OriginalId IS NOT NULL AND (@OriginalId<=0 OR NULLIF(LTRIM(RTRIM(@Reference)),N'''') IS NULL))
 THROW 51401,''Enter a positive three-decimal payment.'',1;
 SET TRANSACTION ISOLATION LEVEL SERIALIZABLE;
 BEGIN TRY
 BEGIN TRANSACTION;
 DECLARE @lock int;
 EXEC @lock=sys.sp_getapplock @Resource=N''GarageERP:PurchaseDocuments'',@LockMode=''Exclusive'',@LockOwner=''Transaction'',@LockTimeout=10000;
 IF @lock<0 THROW 51402,''Purchase is busy. Retry.'',1;
 IF NOT EXISTS(SELECT 1 FROM dbo.ModuleSettings WHERE Id=1 AND SpareParts=1 AND Purchase=1 AND Accounting=1)
 THROW 51403,''Supplier accounting is disabled.'',1;
 DECLARE @admin bit=0;
 IF EXISTS(SELECT 1 FROM dbo.UserRoles ur JOIN dbo.Roles r ON r.RoleId=ur.RoleId WHERE ur.UserId=@UserId AND r.NormalizedName=N''ADMIN'') SET @admin=1;
 IF NOT EXISTS(SELECT 1 FROM dbo.Users WHERE UserId=@UserId AND (LockoutEnd IS NULL OR LockoutEnd<=SYSUTCDATETIME()))
 OR NOT EXISTS(SELECT 1 FROM dbo.Branches b WHERE b.Id=@BranchId AND b.Active=1 AND (@admin=1 OR EXISTS(SELECT 1 FROM dbo.UserBranches ub WHERE ub.UserId=@UserId AND ub.BranchId=b.Id)))
 OR (@admin=0 AND EXISTS(SELECT p.Permission FROM (VALUES(N''SupplierAccounts.View''),(N''SupplierAccounts.Post''),(CASE WHEN @OriginalId IS NULL THEN N''SupplierAccounts.Post'' ELSE N''SupplierAccounts.Reverse'' END)) p(Permission)
 WHERE NOT EXISTS(SELECT 1 FROM dbo.UserRoles ur JOIN dbo.RolePermissions rp ON rp.RoleId=ur.RoleId WHERE ur.UserId=@UserId AND rp.ClaimType=N''garage.permission'' AND rp.ClaimValue=p.Permission)))
 THROW 51404,''User, branch or payment permission denied.'',1;
 IF @OriginalId IS NOT NULL
 BEGIN
    SET @InvoiceId=NULL;
    SELECT @InvoiceId=InvoiceId,@PaymentTypeId=PaymentTypeId,@Amount=Amount
    FROM dbo.SupplierPayments WHERE Id=@OriginalId AND BranchId=@BranchId AND OriginalId IS NULL;
    IF @InvoiceId IS NULL OR EXISTS(SELECT 1 FROM dbo.SupplierPayments WHERE OriginalId=@OriginalId)
       THROW 51411,''Payment cannot be reversed.'',1;
 END;
 IF NOT EXISTS(SELECT 1 FROM dbo.PurchaseInvoices WHERE Id=@InvoiceId AND BranchId=@BranchId)
 THROW 51405,''Invoice not found in this branch.'',1;
 IF EXISTS(SELECT 1 FROM dbo.PurchaseReturns WHERE InvoiceId=@InvoiceId) THROW 51412,''Returned invoice cannot be paid.'',1;
 IF EXISTS(SELECT 1 FROM dbo.SupplierPayments WHERE RequestToken=@Token) THROW 51406,''Payment already posted.'',1;
 IF @OriginalId IS NULL AND NOT EXISTS(SELECT 1 FROM dbo.Lookups WHERE Id=@PaymentTypeId AND Kind=1 AND Active=1 AND Code<>N''CREDIT'')
 THROW 51407,''Select an active non-credit payment type.'',1;
 DECLARE @total decimal(18,3)=(SELECT SUM(NetAmount+TaxAmount) FROM dbo.PurchaseInvoiceLines WHERE InvoiceId=@InvoiceId),
 @paid decimal(18,3)=(SELECT COALESCE(SUM(CASE WHEN OriginalId IS NULL THEN Amount ELSE -Amount END),0) FROM dbo.SupplierPayments WHERE InvoiceId=@InvoiceId);
 IF @total IS NULL OR (@OriginalId IS NULL AND @Amount>@total-@paid) OR (@OriginalId IS NOT NULL AND @Amount>@paid) THROW 51408,''Payment exceeds outstanding invoice amount.'',1;
 DECLARE @prefix nvarchar(16),@next int,@digits int,@number nvarchar(32),@text nvarchar(10);
 SELECT @prefix=Prefix,@next=NextNumber,@digits=Digits FROM dbo.DocumentSeries WITH(UPDLOCK) WHERE BranchId=@BranchId AND Kind=10;
 IF @next IS NULL OR @next>=999999999 THROW 51409,''Configure payment numbering.'',1;
 SET @text=CONVERT(nvarchar(10),@next);
 SET @number=@prefix+REPLICATE(N''0'',CASE WHEN @digits>LEN(@text) THEN @digits-LEN(@text) ELSE 0 END)+@text;
 UPDATE dbo.DocumentSeries SET NextNumber=NextNumber+1 WHERE BranchId=@BranchId AND Kind=10;
 INSERT dbo.SupplierPayments(InvoiceId,BranchId,Number,PaymentTypeId,Amount,Reference,RequestToken,UserId,PostedUtc,OriginalId)
 VALUES(@InvoiceId,@BranchId,@number,@PaymentTypeId,@Amount,NULLIF(LTRIM(RTRIM(@Reference)),N''''),@Token,@UserId,SYSUTCDATETIME(),@OriginalId);
 DECLARE @id int=CONVERT(int,SCOPE_IDENTITY());
 COMMIT; SELECT @id;
 END TRY
 BEGIN CATCH
 IF XACT_STATE()<>0 ROLLBACK;
 THROW;
 END CATCH;
END');
EXEC(N'CREATE PROCEDURE dbo.PostPurchaseReturn
 @BranchId int,@UserId int,@InvoiceId int,@Token uniqueidentifier,@Note nvarchar(250)
AS
BEGIN
 SET NOCOUNT ON; SET XACT_ABORT ON;
 IF @@TRANCOUNT<>0 THROW 51500,''Return requires its own transaction.'',1;
 IF @Token IS NULL OR @Token=''00000000-0000-0000-0000-000000000000'' OR NULLIF(LTRIM(RTRIM(@Note)),N'''') IS NULL
 THROW 51501,''Return reason required.'',1;
 SET TRANSACTION ISOLATION LEVEL SERIALIZABLE;
 BEGIN TRY
 BEGIN TRANSACTION;
 DECLARE @lock int;
 EXEC @lock=sys.sp_getapplock @Resource=N''GarageERP:StockPosting'',@LockMode=''Exclusive'',@LockOwner=''Transaction'',@LockTimeout=10000;
 IF @lock<0 THROW 51502,''Stock is busy. Retry.'',1;
 EXEC @lock=sys.sp_getapplock @Resource=N''GarageERP:PurchaseDocuments'',@LockMode=''Exclusive'',@LockOwner=''Transaction'',@LockTimeout=10000;
 IF @lock<0 THROW 51502,''Purchase is busy. Retry.'',1;
 DECLARE @inventory bit;
 SELECT @inventory=Inventory FROM dbo.ModuleSettings WHERE Id=1 AND SpareParts=1 AND Purchase=1;
 IF @inventory IS NULL THROW 51503,''Purchase is disabled.'',1;
 DECLARE @admin bit=0;
 IF EXISTS(SELECT 1 FROM dbo.UserRoles ur JOIN dbo.Roles r ON r.RoleId=ur.RoleId WHERE ur.UserId=@UserId AND r.NormalizedName=N''ADMIN'') SET @admin=1;
 IF NOT EXISTS(SELECT 1 FROM dbo.Users WHERE UserId=@UserId AND (LockoutEnd IS NULL OR LockoutEnd<=SYSUTCDATETIME()))
 OR NOT EXISTS(SELECT 1 FROM dbo.Branches b WHERE b.Id=@BranchId AND b.Active=1 AND (@admin=1 OR EXISTS(SELECT 1 FROM dbo.UserBranches ub WHERE ub.UserId=@UserId AND ub.BranchId=b.Id)))
 OR (@admin=0 AND EXISTS(SELECT p.Permission FROM (VALUES(N''Purchase.View''),(N''Purchase.Post''),(N''Purchase.Reverse'')) p(Permission)
 WHERE NOT EXISTS(SELECT 1 FROM dbo.UserRoles ur JOIN dbo.RolePermissions rp ON rp.RoleId=ur.RoleId WHERE ur.UserId=@UserId AND rp.ClaimType=N''garage.permission'' AND rp.ClaimValue=p.Permission)))
 THROW 51504,''User, branch or return permission denied.'',1;
 DECLARE @originalStock int,@hadInventory bit;
 SELECT @originalStock=r.StockVoucherId,@hadInventory=r.InventoryEnabled
 FROM dbo.PurchaseInvoices i JOIN dbo.PurchaseReceipts r ON r.Id=i.ReceiptId
 WHERE i.Id=@InvoiceId AND i.BranchId=@BranchId AND r.BranchId=@BranchId;
 IF @hadInventory IS NULL THROW 51505,''Invoice not found in this branch.'',1;
 IF EXISTS(SELECT 1 FROM dbo.PurchaseReturns WHERE InvoiceId=@InvoiceId OR RequestToken=@Token)
 THROW 51506,''Purchase return already posted.'',1;
 IF (SELECT COALESCE(SUM(CASE WHEN OriginalId IS NULL THEN Amount ELSE -Amount END),0) FROM dbo.SupplierPayments WHERE InvoiceId=@InvoiceId)<>0
 THROW 51507,''Invoice has payments. Correct actual payments before a full return.'',1;
 IF @hadInventory=1 AND (@inventory=0 OR @originalStock IS NULL)
 THROW 51508,''Original receipt stock must be available for linked return.'',1;
 DECLARE @prefix nvarchar(16),@next int,@digits int,@number nvarchar(32),@text nvarchar(10);
 SELECT @prefix=Prefix,@next=NextNumber,@digits=Digits FROM dbo.DocumentSeries WITH(UPDLOCK) WHERE BranchId=@BranchId AND Kind=5;
 IF @next IS NULL OR @next>=999999999 THROW 51509,''Configure purchase return numbering.'',1;
 SET @text=CONVERT(nvarchar(10),@next);
 SET @number=@prefix+REPLICATE(N''0'',CASE WHEN @digits>LEN(@text) THEN @digits-LEN(@text) ELSE 0 END)+@text;
 UPDATE dbo.DocumentSeries SET NextNumber=NextNumber+1 WHERE BranchId=@BranchId AND Kind=5;
 INSERT dbo.PurchaseReturns(InvoiceId,BranchId,Number,RequestToken,Note,UserId,PostedUtc)
 VALUES(@InvoiceId,@BranchId,@number,@Token,LTRIM(RTRIM(@Note)),@UserId,SYSUTCDATETIME());
 DECLARE @id int=CONVERT(int,SCOPE_IDENTITY()),@stock int,@stockNote nvarchar(250)=N''Purchase return ''+@number;
 IF @hadInventory=1
 BEGIN
    EXEC dbo.PostStockVoucherCore @BranchId=@BranchId,@Kind=8,@UserId=@UserId,@Token=@Token,@Note=@stockNote,@Lines=NULL,@OriginalId=@originalStock,@ReturnId=@id,@VoucherId=@stock OUTPUT;
    IF @stock IS NULL THROW 51510,''Return stock did not post.'',1;
    UPDATE dbo.PurchaseReturns SET StockVoucherId=@stock WHERE Id=@id;
 END;
 COMMIT; SELECT @id;
 END TRY
 BEGIN CATCH
 IF XACT_STATE()<>0 ROLLBACK;
 THROW;
 END CATCH;
END');
 INSERT dbo.__EFMigrationsHistory(MigrationId,ProductVersion) VALUES(N'20261206130000_PurchaseCorrections',N'8.0.34');
 COMMIT;
 END TRY
 BEGIN CATCH
 IF @@TRANCOUNT>0 ROLLBACK;
 THROW;
 END CATCH;
END;
GO

IF NOT EXISTS (SELECT 1 FROM dbo.__EFMigrationsHistory WHERE MigrationId=N'20261206133000_ExpenseEntries')
BEGIN
 BEGIN TRY
 BEGIN TRANSACTION;
CREATE TABLE dbo.Expenses(
 Id int IDENTITY CONSTRAINT PK_Expenses PRIMARY KEY,
 BranchId int NOT NULL REFERENCES dbo.Branches(Id),
 Number nvarchar(32) NOT NULL,
 CategoryId int NOT NULL REFERENCES dbo.Lookups(Id),
 PaymentTypeId int NOT NULL REFERENCES dbo.Lookups(Id),
 ExpenseDate date NOT NULL,
 Amount decimal(18,3) NOT NULL CONSTRAINT CK_Expenses_Amount CHECK(Amount>0),
 Note nvarchar(250) NOT NULL,
 UserId int NOT NULL REFERENCES dbo.Users(UserId),
 PostedUtc datetime2 NOT NULL,
 RequestToken uniqueidentifier NOT NULL,
 OriginalId int NULL REFERENCES dbo.Expenses(Id)
);
CREATE UNIQUE INDEX UX_Expenses_Number ON dbo.Expenses(BranchId,Number);
CREATE UNIQUE INDEX UX_Expenses_Token ON dbo.Expenses(RequestToken);
CREATE UNIQUE INDEX UX_Expenses_Original ON dbo.Expenses(OriginalId) WHERE OriginalId IS NOT NULL;
CREATE INDEX IX_Expenses_BranchDate ON dbo.Expenses(BranchId,ExpenseDate DESC,Id DESC);
EXEC(N'CREATE PROCEDURE dbo.PostExpense
 @BranchId int,@UserId int,@Token uniqueidentifier,@ExpenseDate date,
 @CategoryId int=NULL,@PaymentTypeId int=NULL,@Amount decimal(28,9)=NULL,
 @Note nvarchar(250),@OriginalId int=NULL
AS
BEGIN
 SET NOCOUNT ON; SET XACT_ABORT ON;
 IF @@TRANCOUNT<>0 THROW 51600,''Expense requires its own transaction.'',1;
 IF @Token IS NULL OR @Token=''00000000-0000-0000-0000-000000000000''
 OR @ExpenseDate IS NULL OR @ExpenseDate<''19000101'' OR @ExpenseDate>CONVERT(date,DATEADD(hour,3,SYSUTCDATETIME()))
 OR NULLIF(LTRIM(RTRIM(@Note)),N'''') IS NULL
 THROW 51601,''Check expense date and description.'',1;
 SET TRANSACTION ISOLATION LEVEL SERIALIZABLE;
 BEGIN TRY
 BEGIN TRANSACTION;
 DECLARE @lock int;
 EXEC @lock=sys.sp_getapplock @Resource=N''GarageERP:Expenses'',@LockMode=''Exclusive'',@LockOwner=''Transaction'',@LockTimeout=10000;
 IF @lock<0 THROW 51602,''Expenses busy. Retry.'',1;
 IF NOT EXISTS(SELECT 1 FROM dbo.ModuleSettings WHERE Id=1 AND Accounting=1 AND (Garage=1 OR SpareParts=1))
 THROW 51603,''Expense accounting disabled.'',1;
 DECLARE @admin bit=0;
 IF EXISTS(SELECT 1 FROM dbo.UserRoles ur JOIN dbo.Roles r ON r.RoleId=ur.RoleId WHERE ur.UserId=@UserId AND r.NormalizedName=N''ADMIN'') SET @admin=1;
 IF NOT EXISTS(SELECT 1 FROM dbo.Users WHERE UserId=@UserId AND (LockoutEnd IS NULL OR LockoutEnd<=SYSUTCDATETIME()))
 OR NOT EXISTS(SELECT 1 FROM dbo.Branches b WHERE b.Id=@BranchId AND b.Active=1 AND (@admin=1 OR EXISTS(SELECT 1 FROM dbo.UserBranches ub WHERE ub.UserId=@UserId AND ub.BranchId=b.Id)))
 OR (@admin=0 AND EXISTS(SELECT p.Permission FROM (VALUES(N''Expenses.View''),(N''Expenses.Post''),(CASE WHEN @OriginalId IS NULL THEN N''Expenses.Add'' ELSE N''Expenses.Reverse'' END)) p(Permission)
 WHERE NOT EXISTS(SELECT 1 FROM dbo.UserRoles ur JOIN dbo.RolePermissions rp ON rp.RoleId=ur.RoleId WHERE ur.UserId=@UserId AND rp.ClaimType=N''garage.permission'' AND rp.ClaimValue=p.Permission)))
 THROW 51604,''User or branch access denied.'',1;
 IF EXISTS(SELECT 1 FROM dbo.Expenses WHERE RequestToken=@Token) THROW 51605,''Expense already posted.'',1;
 IF @OriginalId IS NULL
 BEGIN
   IF @Amount IS NULL OR @Amount<=0 OR @Amount>999999999999999.999 OR @Amount<>ROUND(@Amount,3)
   OR NOT EXISTS(SELECT 1 FROM dbo.Lookups WHERE Id=@CategoryId AND Kind=4 AND Active=1)
   OR NOT EXISTS(SELECT 1 FROM dbo.Lookups WHERE Id=@PaymentTypeId AND Kind=1 AND Active=1 AND Code<>N''CREDIT'')
     THROW 51606,''Check category, payment type and amount.'',1;
 END
 ELSE
 BEGIN
   SET @Amount=NULL;
   DECLARE @originalDate date;
   SELECT @CategoryId=CategoryId,@PaymentTypeId=PaymentTypeId,@Amount=Amount,@originalDate=ExpenseDate
   FROM dbo.Expenses WHERE Id=@OriginalId AND BranchId=@BranchId AND OriginalId IS NULL;
   IF @Amount IS NULL OR @ExpenseDate<@originalDate OR EXISTS(SELECT 1 FROM dbo.Expenses WHERE OriginalId=@OriginalId)
     THROW 51607,''Expense cannot be reversed.'',1;
 END;
 DECLARE @prefix nvarchar(16),@next int,@digits int,@number nvarchar(32),@value nvarchar(10);
 SELECT @prefix=Prefix,@next=NextNumber,@digits=Digits FROM dbo.DocumentSeries WITH(UPDLOCK) WHERE BranchId=@BranchId AND Kind=11;
 IF @next IS NULL OR @next>=999999999 THROW 51608,''Configure expense numbering.'',1;
 SET @value=CONVERT(nvarchar(10),@next);
 SET @number=@prefix+REPLICATE(N''0'',CASE WHEN @digits>LEN(@value) THEN @digits-LEN(@value) ELSE 0 END)+@value;
 UPDATE dbo.DocumentSeries SET NextNumber=NextNumber+1 WHERE BranchId=@BranchId AND Kind=11;
 INSERT dbo.Expenses(BranchId,Number,CategoryId,PaymentTypeId,ExpenseDate,Amount,Note,UserId,PostedUtc,RequestToken,OriginalId)
 VALUES(@BranchId,@number,@CategoryId,@PaymentTypeId,@ExpenseDate,@Amount,LTRIM(RTRIM(@Note)),@UserId,SYSUTCDATETIME(),@Token,@OriginalId);
 COMMIT;
 END TRY
 BEGIN CATCH
 IF XACT_STATE()<>0 ROLLBACK;
 THROW;
 END CATCH;
END');
 INSERT dbo.__EFMigrationsHistory(MigrationId,ProductVersion) VALUES(N'20261206133000_ExpenseEntries',N'8.0.34');
 COMMIT;
 END TRY
 BEGIN CATCH
 IF @@TRANCOUNT>0 ROLLBACK;
 THROW;
 END CATCH;
END;
GO

-- Sales invoice posting (EF migration 20261206163000_SalesInvoices)
IF NOT EXISTS(SELECT 1 FROM dbo.__EFMigrationsHistory WHERE MigrationId=N'20261206163000_SalesInvoices')
BEGIN
 BEGIN TRY
 BEGIN TRANSACTION;
CREATE TABLE dbo.SalesInvoices(
 Id int IDENTITY PRIMARY KEY, BranchId int NOT NULL REFERENCES dbo.Branches(Id),
 Number nvarchar(32) NOT NULL, CustomerId int NULL REFERENCES dbo.Customers(Id),
 CustomerName nvarchar(150) NULL, CustomerMobile nvarchar(30) NULL,
 TerminalId int NOT NULL REFERENCES dbo.PosTerminals(Id),
 InventoryEnabled bit NOT NULL, StockVoucherId int NULL REFERENCES dbo.StockVouchers(Id),
 RequestToken uniqueidentifier NOT NULL, UserId int NOT NULL REFERENCES dbo.Users(UserId), PostedUtc datetime2 NOT NULL,
 CONSTRAINT CK_SalesInvoices_Stock CHECK(InventoryEnabled=1 OR StockVoucherId IS NULL)
);
CREATE UNIQUE INDEX UX_SalesInvoices_Number ON dbo.SalesInvoices(BranchId,Number);
CREATE UNIQUE INDEX UX_SalesInvoices_Token ON dbo.SalesInvoices(RequestToken);
CREATE UNIQUE INDEX UX_SalesInvoices_Stock ON dbo.SalesInvoices(StockVoucherId) WHERE StockVoucherId IS NOT NULL;
CREATE INDEX IX_SalesInvoices_Branch ON dbo.SalesInvoices(BranchId,Id DESC);
CREATE INDEX IX_SalesInvoices_Customer ON dbo.SalesInvoices(CustomerId,BranchId,Id);
CREATE TABLE dbo.SalesLines(
 InvoiceId int NOT NULL REFERENCES dbo.SalesInvoices(Id), ProductId int NOT NULL REFERENCES dbo.Products(Id),
 UnitId int NOT NULL REFERENCES dbo.Lookups(Id), ProductCode nvarchar(30) NOT NULL, ProductName nvarchar(150) NOT NULL,
 ArabicName nvarchar(150) NULL, UnitCode nvarchar(30) NOT NULL,
 Quantity decimal(18,3) NOT NULL CHECK(Quantity>0), Rate decimal(18,3) NOT NULL CHECK(Rate>=0),
 Discount decimal(18,3) NOT NULL CHECK(Discount>=0), TaxId int NULL REFERENCES dbo.Lookups(Id),
 TaxRate decimal(7,3) NOT NULL CHECK(TaxRate BETWEEN 0 AND 100),
 NetAmount decimal(18,3) NOT NULL CHECK(NetAmount>=0), TaxAmount decimal(18,3) NOT NULL CHECK(TaxAmount>=0),
 CONSTRAINT PK_SalesLines PRIMARY KEY(InvoiceId,ProductId)
);
CREATE TABLE dbo.SalesPayments(
 Id int IDENTITY PRIMARY KEY, InvoiceId int NOT NULL REFERENCES dbo.SalesInvoices(Id),
 PaymentTypeId int NOT NULL REFERENCES dbo.Lookups(Id), PaymentCode nvarchar(30) NOT NULL,
 Amount decimal(18,3) NOT NULL CHECK(Amount>0), UserId int NOT NULL REFERENCES dbo.Users(UserId), PostedUtc datetime2 NOT NULL
);
CREATE INDEX IX_SalesPayments_Invoice ON dbo.SalesPayments(InvoiceId) INCLUDE(Amount);
EXEC(N'ALTER PROCEDURE dbo.PostStockVoucherCore
 @BranchId int, @DestinationId int=NULL, @Kind int, @UserId int,
 @Token uniqueidentifier, @Note nvarchar(250), @Lines nvarchar(max), @OriginalId int=NULL, @ReceiptId int=NULL, @VoucherId int OUTPUT, @ReturnId int=NULL, @SaleId int=NULL
AS
BEGIN
 SET NOCOUNT ON; SET XACT_ABORT ON;
 IF @@TRANCOUNT=0 THROW 51000,''Stock core requires a caller transaction.'',1;
 IF @Kind IS NULL OR @Kind NOT BETWEEN 1 AND 8 OR @Token IS NULL OR @Token=''00000000-0000-0000-0000-000000000000''
    OR NULLIF(LTRIM(RTRIM(@Note)),N'''') IS NULL THROW 51001,''Invalid stock voucher.'',1;

 DECLARE @lock int;
 EXEC @lock=sys.sp_getapplock @Resource=N''GarageERP:StockPosting'', @LockMode=''Exclusive'', @LockOwner=''Transaction'', @LockTimeout=10000;
 IF @lock<0 THROW 51002,''Stock is busy. Retry.'',1;
 DECLARE @negative bit;
 SELECT @negative=NegativeStock FROM dbo.ModuleSettings WHERE Id=1 AND Inventory=1 AND SpareParts=1;
 IF @negative IS NULL THROW 51003,''Inventory is disabled.'',1;
 IF NOT EXISTS(SELECT 1 FROM dbo.Users WHERE UserId=@UserId AND (LockoutEnd IS NULL OR LockoutEnd<=SYSUTCDATETIME()))
    THROW 51004,''User is not active.'',1;
 DECLARE @admin bit=0;
 IF EXISTS(SELECT 1 FROM dbo.UserRoles ur JOIN dbo.Roles r ON r.RoleId=ur.RoleId WHERE ur.UserId=@UserId AND r.NormalizedName=N''ADMIN'') SET @admin=1;
 IF @SaleId IS NOT NULL
 BEGIN
    IF @Kind<>3 OR @OriginalId IS NOT NULL OR @ReceiptId IS NOT NULL OR @ReturnId IS NOT NULL OR @DestinationId IS NOT NULL
       OR NOT EXISTS(SELECT 1 FROM dbo.SalesInvoices WHERE Id=@SaleId AND BranchId=@BranchId AND UserId=@UserId
       AND RequestToken=@Token AND StockVoucherId IS NULL AND InventoryEnabled=1)
       THROW 51001,''Invalid sales source.'',1;
    IF NOT EXISTS(SELECT 1 FROM dbo.ModuleSettings WHERE Id=1 AND Sales=1 AND SpareParts=1)
       THROW 51003,''Sales is disabled.'',1;
    IF @admin=0 AND EXISTS(SELECT p.Permission FROM (VALUES(N''Sales.View''),(N''Sales.Add''),(N''Sales.Post'')) p(Permission)
       WHERE NOT EXISTS(SELECT 1 FROM dbo.UserRoles ur JOIN dbo.RolePermissions rp ON rp.RoleId=ur.RoleId
       WHERE ur.UserId=@UserId AND rp.ClaimType=N''garage.permission'' AND rp.ClaimValue=p.Permission))
       THROW 51004,''Sales permission denied.'',1;
    SET @Lines=(SELECT ProductId,Quantity FROM dbo.SalesLines WHERE InvoiceId=@SaleId FOR JSON PATH);
 END
 ELSE IF @ReturnId IS NOT NULL
 BEGIN
    IF @Kind<>8 OR @ReceiptId IS NOT NULL OR @DestinationId IS NOT NULL OR NOT EXISTS(
       SELECT 1 FROM dbo.PurchaseReturns r JOIN dbo.PurchaseInvoices i ON i.Id=r.InvoiceId
       JOIN dbo.PurchaseReceipts gr ON gr.Id=i.ReceiptId
       WHERE r.Id=@ReturnId AND r.BranchId=@BranchId AND r.UserId=@UserId AND r.RequestToken=@Token
       AND r.StockVoucherId IS NULL AND gr.InventoryEnabled=1 AND gr.StockVoucherId=@OriginalId)
       THROW 51001,''Invalid purchase return source.'',1;
    IF NOT EXISTS(SELECT 1 FROM dbo.ModuleSettings WHERE Id=1 AND Purchase=1) THROW 51003,''Purchase is disabled.'',1;
    IF @admin=0 AND EXISTS(SELECT required.Permission FROM (VALUES(N''Purchase.View''),(N''Purchase.Post''),(N''Purchase.Reverse'')) required(Permission)
       WHERE NOT EXISTS(SELECT 1 FROM dbo.UserRoles ur JOIN dbo.RolePermissions rp ON rp.RoleId=ur.RoleId WHERE ur.UserId=@UserId AND rp.ClaimType=N''garage.permission'' AND rp.ClaimValue=required.Permission))
       THROW 51004,''Purchase return permission denied.'',1;
 END
 ELSE IF @ReceiptId IS NOT NULL
 BEGIN
    IF @Kind<>2 OR @OriginalId IS NOT NULL OR @DestinationId IS NOT NULL OR NOT EXISTS(
       SELECT 1 FROM dbo.PurchaseReceipts WHERE Id=@ReceiptId AND BranchId=@BranchId AND UserId=@UserId AND RequestToken=@Token AND InventoryEnabled=1 AND StockVoucherId IS NULL)
       THROW 51001,''Invalid receipt source.'',1;
    IF NOT EXISTS(SELECT 1 FROM dbo.ModuleSettings WHERE Id=1 AND Purchase=1) THROW 51003,''Purchase is disabled.'',1;
    IF @admin=0 AND EXISTS(SELECT required.Permission FROM (VALUES(N''Purchase.View''),(N''Purchase.Receive'')) required(Permission)
       WHERE NOT EXISTS(SELECT 1 FROM dbo.UserRoles ur JOIN dbo.RolePermissions rp ON rp.RoleId=ur.RoleId WHERE ur.UserId=@UserId AND rp.ClaimType=N''garage.permission'' AND rp.ClaimValue=required.Permission))
       THROW 51004,''Purchase receipt permission denied.'',1;
    SET @Lines=(SELECT l.ProductId,rl.Quantity FROM dbo.PurchaseReceiptLines rl JOIN dbo.PurchaseLines l ON l.Id=rl.OrderLineId WHERE rl.ReceiptId=@ReceiptId FOR JSON PATH);
 END
 ELSE IF @admin=0 AND EXISTS(SELECT required.Permission FROM (VALUES(N''Inventory.View''),(N''Inventory.Post''),(CASE WHEN @Kind=8 THEN N''Inventory.Reverse'' ELSE N''Inventory.Add'' END)) required(Permission)
 WHERE NOT EXISTS(SELECT 1 FROM dbo.UserRoles ur JOIN dbo.RolePermissions rp ON rp.RoleId=ur.RoleId WHERE ur.UserId=@UserId AND rp.ClaimType=N''garage.permission'' AND rp.ClaimValue=required.Permission))
    THROW 51004,''Stock permission denied.'',1;
 IF EXISTS(SELECT 1 FROM dbo.StockVouchers WHERE RequestToken=@Token) THROW 51005,''This request was already posted. Check history.'',1;
 DECLARE @delta TABLE(BranchId int NOT NULL, ProductId int NOT NULL, UnitId int NOT NULL, Quantity decimal(18,3) NOT NULL, PRIMARY KEY(BranchId,ProductId));
 IF @Kind=8
 BEGIN
   SET @DestinationId=NULL;
   IF NOT EXISTS(SELECT 1 FROM dbo.StockVouchers WHERE Id=@OriginalId AND BranchId=@BranchId AND Kind<>8) OR EXISTS(SELECT 1 FROM dbo.StockVouchers WHERE OriginalId=@OriginalId) OR (@ReturnId IS NULL AND EXISTS(SELECT 1 FROM dbo.PurchaseReceipts WHERE StockVoucherId=@OriginalId)) OR EXISTS(SELECT 1 FROM dbo.SalesInvoices WHERE StockVoucherId=@OriginalId)
      THROW 51006,''Voucher cannot be reversed.'',1;
   SELECT @DestinationId=DestinationId FROM dbo.StockVouchers WHERE Id=@OriginalId;
   INSERT @delta SELECT BranchId,ProductId,UnitId,-Quantity FROM dbo.StockMovements WHERE VoucherId=@OriginalId;
 END
 ELSE
 BEGIN
   IF @OriginalId IS NOT NULL OR (@Kind=7 AND (@DestinationId IS NULL OR @DestinationId=@BranchId)) OR (@Kind<>7 AND @DestinationId IS NOT NULL)
      THROW 51001,''Invalid stock voucher.'',1;
   IF COALESCE(ISJSON(@Lines),0)<>1 THROW 51001,''Invalid stock voucher.'',1;
   DECLARE @items TABLE(ProductId int NULL, Quantity decimal(38,10) NULL);
   INSERT @items SELECT ProductId,Quantity FROM OPENJSON(@Lines) WITH(ProductId int ''$.ProductId'', Quantity decimal(38,10) ''$.Quantity'');
   IF (SELECT COUNT(*) FROM @items) NOT BETWEEN 1 AND 100 OR EXISTS(SELECT 1 FROM @items WHERE ProductId IS NULL OR Quantity IS NULL OR Quantity<=0 OR Quantity>999999999999999.999 OR Quantity<>ROUND(Quantity,3)) OR EXISTS(SELECT ProductId FROM @items GROUP BY ProductId HAVING COUNT(*)>1)
      THROW 51007,''Enter unique active products and positive quantities with up to three decimals.'',1;
   IF EXISTS(SELECT 1 FROM @items i LEFT JOIN dbo.Products p ON p.Id=i.ProductId AND p.Active=1 WHERE p.Id IS NULL)
      THROW 51007,''Enter unique active products and positive quantities with up to three decimals.'',1;
   IF @Kind=1 AND EXISTS(SELECT 1 FROM @items i JOIN dbo.StockBalances b ON b.ProductId=i.ProductId AND b.BranchId=@BranchId)
      THROW 51008,''Opening stock is allowed before the first stock movement only.'',1;
   INSERT @delta SELECT @BranchId,p.Id,p.UnitId,CONVERT(decimal(18,3),CASE WHEN @Kind IN(3,5,6,7) THEN -i.Quantity ELSE i.Quantity END)
      FROM @items i JOIN dbo.Products p ON p.Id=i.ProductId;
   IF @Kind=7 INSERT @delta SELECT @DestinationId,ProductId,UnitId,-Quantity FROM @delta WHERE BranchId=@BranchId;
 END;
 IF NOT EXISTS(SELECT 1 FROM @delta) THROW 51001,''Invalid stock voucher.'',1;
 IF EXISTS(SELECT 1 FROM @delta d LEFT JOIN dbo.Branches b ON b.Id=d.BranchId AND b.Active=1 WHERE b.Id IS NULL OR (@admin=0 AND NOT EXISTS(SELECT 1 FROM dbo.UserBranches ub WHERE ub.UserId=@UserId AND ub.BranchId=d.BranchId)))
    THROW 51004,''Branch access denied.'',1;
 IF EXISTS(SELECT 1 FROM @delta d JOIN dbo.StockBalances b ON b.ProductId=d.ProductId WHERE b.UnitId<>d.UnitId)
    THROW 51009,''Product unit does not match existing stock.'',1;
 IF @negative=0 AND EXISTS(SELECT 1 FROM @delta d LEFT JOIN dbo.StockBalances b ON b.BranchId=d.BranchId AND b.ProductId=d.ProductId WHERE COALESCE(b.Quantity,0)+d.Quantity<0)
    THROW 51010,''Insufficient available stock.'',1;
 DECLARE @prefix nvarchar(16),@next int,@digits int,@number nvarchar(32),@text nvarchar(10);
 SELECT @prefix=Prefix,@next=NextNumber,@digits=Digits FROM dbo.DocumentSeries WITH(UPDLOCK) WHERE BranchId=@BranchId AND Kind=0;
 IF @next IS NULL OR @next>=999999999 THROW 51011,''Configure available stock document numbering.'',1;
 SET @text=CONVERT(nvarchar(10),@next);
 SET @number=@prefix+REPLICATE(N''0'',CASE WHEN @digits>LEN(@text) THEN @digits-LEN(@text) ELSE 0 END)+@text;
 UPDATE dbo.DocumentSeries SET NextNumber=NextNumber+1 WHERE BranchId=@BranchId AND Kind=0;
 INSERT dbo.StockVouchers(BranchId,DestinationId,Kind,Number,RequestToken,OriginalId,Note,UserId,PostedUtc)
 VALUES(@BranchId,@DestinationId,@Kind,@number,@Token,@OriginalId,@Note,@UserId,SYSUTCDATETIME());
 DECLARE @id int=CONVERT(int,SCOPE_IDENTITY());
 UPDATE b SET Quantity=b.Quantity+d.Quantity FROM dbo.StockBalances b JOIN @delta d ON d.BranchId=b.BranchId AND d.ProductId=b.ProductId;
 INSERT dbo.StockBalances(BranchId,ProductId,UnitId,Quantity)
 SELECT d.BranchId,d.ProductId,d.UnitId,d.Quantity FROM @delta d WHERE NOT EXISTS(SELECT 1 FROM dbo.StockBalances b WHERE b.BranchId=d.BranchId AND b.ProductId=d.ProductId);
 INSERT dbo.StockMovements(VoucherId,BranchId,ProductId,UnitId,Quantity) SELECT @id,BranchId,ProductId,UnitId,Quantity FROM @delta;
 SET @VoucherId=@id;
END');
EXEC(N'CREATE PROCEDURE dbo.PostSalesInvoice
 @BranchId int,@UserId int,@TerminalId int,@CustomerId int=NULL,@Token uniqueidentifier,
 @Lines nvarchar(max),@Payments nvarchar(max),@ConfirmedTotal decimal(28,9)
AS
BEGIN
 SET NOCOUNT ON; SET XACT_ABORT ON;
 IF @@TRANCOUNT<>0 THROW 51700,''Sales requires its own transaction.'',1;
 IF @Token IS NULL OR @Token=''00000000-0000-0000-0000-000000000000''
    OR COALESCE(ISJSON(@Lines),0)<>1 OR COALESCE(ISJSON(@Payments),0)<>1
    OR @ConfirmedTotal IS NULL OR @ConfirmedTotal<=0 OR @ConfirmedTotal<>ROUND(@ConfirmedTotal,3)
    THROW 51701,''Check invoice lines, payments and total.'',1;
 SET TRANSACTION ISOLATION LEVEL SERIALIZABLE;
 BEGIN TRY
 BEGIN TRANSACTION;
 DECLARE @lock int;
 EXEC @lock=sys.sp_getapplock @Resource=N''GarageERP:StockPosting'',@LockMode=''Exclusive'',@LockOwner=''Transaction'',@LockTimeout=10000;
 IF @lock<0 THROW 51702,''Stock is busy. Retry.'',1;
 DECLARE @inventory bit,@vat bit,@credit bit,@split bit,@customer bit;
 SELECT @inventory=Inventory,@vat=Vat,@credit=CreditSales,@split=SplitPayment,@customer=Customer
 FROM dbo.ModuleSettings WHERE Id=1 AND Sales=1 AND SpareParts=1;
 IF @inventory IS NULL THROW 51703,''Sales is disabled.'',1;
 DECLARE @admin bit=0;
 IF EXISTS(SELECT 1 FROM dbo.UserRoles ur JOIN dbo.Roles r ON r.RoleId=ur.RoleId WHERE ur.UserId=@UserId AND r.NormalizedName=N''ADMIN'') SET @admin=1;
 IF NOT EXISTS(SELECT 1 FROM dbo.Users WHERE UserId=@UserId AND (LockoutEnd IS NULL OR LockoutEnd<=SYSUTCDATETIME()))
 OR NOT EXISTS(SELECT 1 FROM dbo.Branches b WHERE b.Id=@BranchId AND b.Active=1 AND (@admin=1 OR EXISTS(SELECT 1 FROM dbo.UserBranches ub WHERE ub.UserId=@UserId AND ub.BranchId=b.Id)))
 OR (@admin=0 AND EXISTS(SELECT p.Permission FROM (VALUES(N''Sales.View''),(N''Sales.Add''),(N''Sales.Post'')) p(Permission)
 WHERE NOT EXISTS(SELECT 1 FROM dbo.UserRoles ur JOIN dbo.RolePermissions rp ON rp.RoleId=ur.RoleId WHERE ur.UserId=@UserId AND rp.ClaimType=N''garage.permission'' AND rp.ClaimValue=p.Permission)))
 THROW 51704,''User, branch or sales permission denied.'',1;
 IF NOT EXISTS(SELECT 1 FROM dbo.PosTerminals WHERE Id=@TerminalId AND BranchId=@BranchId AND Active=1)
 THROW 51704,''Select an active terminal for this branch.'',1;
 IF EXISTS(SELECT 1 FROM dbo.SalesInvoices WHERE RequestToken=@Token) THROW 51705,''Invoice already posted. Check history.'',1;
 DECLARE @name nvarchar(150),@mobile nvarchar(30);
 IF @CustomerId IS NOT NULL
 BEGIN
   SELECT @name=Name,@mobile=Mobile FROM dbo.Customers WHERE Id=@CustomerId AND Active=1 AND @customer=1;
   IF @name IS NULL THROW 51706,''Select an active customer.'',1;
 END;
 DECLARE @input TABLE(ProductId int NULL,Quantity decimal(28,9) NULL,Rate decimal(28,9) NULL,Discount decimal(28,9) NULL,TaxId int NULL);
 INSERT @input SELECT ProductId,Quantity,Rate,Discount,TaxId FROM OPENJSON(@Lines)
 WITH(ProductId int ''$.ProductId'',Quantity decimal(28,9) ''$.Quantity'',Rate decimal(28,9) ''$.Rate'',Discount decimal(28,9) ''$.Discount'',TaxId int ''$.TaxId'');
 IF (SELECT COUNT(*) FROM @input) NOT BETWEEN 1 AND 100
 OR EXISTS(SELECT 1 FROM @input WHERE ProductId IS NULL OR Quantity IS NULL OR Rate IS NULL OR Discount IS NULL
 OR Quantity<=0 OR Quantity>999999999 OR Rate<0 OR Rate>999999999 OR Discount<0 OR Discount>999999999999
 OR Quantity<>ROUND(Quantity,3) OR Rate<>ROUND(Rate,3) OR Discount<>ROUND(Discount,3))
 OR EXISTS(SELECT ProductId FROM @input GROUP BY ProductId HAVING COUNT(*)>1)
 THROW 51701,''Enter unique products and valid three-decimal amounts.'',1;
 IF EXISTS(SELECT 1 FROM @input i LEFT JOIN dbo.Products p ON p.Id=i.ProductId AND p.Active=1
 LEFT JOIN dbo.Lookups u ON u.Id=p.UnitId AND u.Active=1 AND u.Kind=5
 WHERE p.Id IS NULL OR u.Id IS NULL OR p.SellingPrice<>i.Rate)
 THROW 51707,''Product or selling price changed. Refresh the line.'',1;
 IF EXISTS(SELECT 1 FROM @input WHERE Discount>0) AND @admin=0 AND NOT EXISTS(
 SELECT 1 FROM dbo.UserRoles ur JOIN dbo.RolePermissions rp ON rp.RoleId=ur.RoleId
 WHERE ur.UserId=@UserId AND rp.ClaimType=N''garage.permission'' AND rp.ClaimValue=N''Sales.Approve'')
 THROW 51704,''Discount approval permission required.'',1;
 IF EXISTS(SELECT 1 FROM @input i LEFT JOIN dbo.Lookups t ON t.Id=i.TaxId AND t.Kind=2 AND t.Active=1 AND t.Rate BETWEEN 0 AND 100
 WHERE i.TaxId IS NOT NULL AND (@vat=0 OR t.Id IS NULL)) THROW 51708,''Select a valid enabled tax.'',1;
 DECLARE @calculated TABLE(ProductId int PRIMARY KEY,UnitId int,ProductCode nvarchar(30),ProductName nvarchar(150),
 ArabicName nvarchar(150),UnitCode nvarchar(30),Quantity decimal(18,3),Rate decimal(18,3),Discount decimal(18,3),
 TaxId int,TaxRate decimal(7,3),NetAmount decimal(18,3),TaxAmount decimal(18,3));
 INSERT @calculated
 SELECT p.Id,p.UnitId,p.Code,p.Name,p.ArabicName,u.Code,CONVERT(decimal(18,3),i.Quantity),p.SellingPrice,
 CONVERT(decimal(18,3),i.Discount),i.TaxId,COALESCE(t.Rate,0),n.Net,
 CONVERT(decimal(18,3),ROUND(n.Net*COALESCE(t.Rate,0)/100,3))
 FROM @input i JOIN dbo.Products p ON p.Id=i.ProductId JOIN dbo.Lookups u ON u.Id=p.UnitId
 LEFT JOIN dbo.Lookups t ON t.Id=i.TaxId
 CROSS APPLY(SELECT CONVERT(decimal(18,3),ROUND(CONVERT(decimal(18,3),i.Quantity)*p.SellingPrice,3))-CONVERT(decimal(18,3),i.Discount) AS Net) n;
 IF EXISTS(SELECT 1 FROM @calculated WHERE NetAmount<0) THROW 51701,''Discount exceeds line amount.'',1;
 DECLARE @total decimal(18,3);
 SELECT @total=SUM(CONVERT(decimal(28,3),NetAmount+TaxAmount)) FROM @calculated;
 IF @total<=0 OR @ConfirmedTotal<>@total THROW 51709,''Confirmed total differs from current calculated total.'',1;
 DECLARE @tenders TABLE(PaymentTypeId int NULL,Amount decimal(28,9) NULL);
 INSERT @tenders SELECT PaymentTypeId,Amount FROM OPENJSON(@Payments) WITH(PaymentTypeId int ''$.PaymentTypeId'',Amount decimal(28,9) ''$.Amount'');
 IF (SELECT COUNT(*) FROM @tenders)>10 OR EXISTS(SELECT 1 FROM @tenders a LEFT JOIN dbo.Lookups p
 ON p.Id=a.PaymentTypeId AND p.Kind=1 AND p.Active=1 AND p.Code<>N''CREDIT''
 WHERE p.Id IS NULL OR a.Amount IS NULL OR a.Amount<=0 OR a.Amount>999999999999999.999 OR a.Amount<>ROUND(a.Amount,3))
 OR EXISTS(SELECT PaymentTypeId FROM @tenders GROUP BY PaymentTypeId HAVING COUNT(*)>1)
 OR (@split=0 AND (SELECT COUNT(*) FROM @tenders)>1)
 THROW 51710,''Invalid or disabled payment combination.'',1;
 DECLARE @paid decimal(18,3);
 SELECT @paid=COALESCE(SUM(CONVERT(decimal(28,3),Amount)),0) FROM @tenders;
 IF @paid>@total OR (@paid<@total AND (@credit=0 OR @CustomerId IS NULL))
 THROW 51710,''Payment must equal total unless credit sales and a customer are available.'',1;
 DECLARE @prefix nvarchar(16),@next int,@digits int,@number nvarchar(32),@value nvarchar(10),@posted datetime2=SYSUTCDATETIME();
 SELECT @prefix=Prefix,@next=NextNumber,@digits=Digits FROM dbo.DocumentSeries WITH(UPDLOCK) WHERE BranchId=@BranchId AND Kind=7;
 IF @next IS NULL OR @next>=999999999 THROW 51711,''Configure invoice numbering.'',1;
 SET @value=CONVERT(nvarchar(10),@next);
 SET @number=@prefix+REPLICATE(N''0'',CASE WHEN @digits>LEN(@value) THEN @digits-LEN(@value) ELSE 0 END)+@value;
 UPDATE dbo.DocumentSeries SET NextNumber=NextNumber+1 WHERE BranchId=@BranchId AND Kind=7;
 INSERT dbo.SalesInvoices(BranchId,Number,CustomerId,CustomerName,CustomerMobile,TerminalId,InventoryEnabled,RequestToken,UserId,PostedUtc)
 VALUES(@BranchId,@number,@CustomerId,@name,@mobile,@TerminalId,@inventory,@Token,@UserId,@posted);
 DECLARE @id int=CONVERT(int,SCOPE_IDENTITY()),@voucher int;
 INSERT dbo.SalesLines(InvoiceId,ProductId,UnitId,ProductCode,ProductName,ArabicName,UnitCode,Quantity,Rate,Discount,TaxId,TaxRate,NetAmount,TaxAmount)
 SELECT @id,ProductId,UnitId,ProductCode,ProductName,ArabicName,UnitCode,Quantity,Rate,Discount,TaxId,TaxRate,NetAmount,TaxAmount FROM @calculated;
 INSERT dbo.SalesPayments(InvoiceId,PaymentTypeId,PaymentCode,Amount,UserId,PostedUtc)
 SELECT @id,t.PaymentTypeId,l.Code,t.Amount,@UserId,@posted FROM @tenders t JOIN dbo.Lookups l ON l.Id=t.PaymentTypeId;
 IF @inventory=1
 BEGIN
   DECLARE @note nvarchar(250)=N''Sales invoice ''+@number;
   EXEC dbo.PostStockVoucherCore @BranchId=@BranchId,@Kind=3,@UserId=@UserId,@Token=@Token,
    @Note=@note,@Lines=NULL,@VoucherId=@voucher OUTPUT,@SaleId=@id;
   UPDATE dbo.SalesInvoices SET StockVoucherId=@voucher WHERE Id=@id;
 END;
 COMMIT;
 SELECT @id;
 END TRY
 BEGIN CATCH
 IF XACT_STATE()<>0 ROLLBACK;
 THROW;
 END CATCH;
END');
 INSERT dbo.__EFMigrationsHistory(MigrationId,ProductVersion) VALUES(N'20261206163000_SalesInvoices',N'8.0.34');
 COMMIT;
 END TRY
 BEGIN CATCH
 IF @@TRANCOUNT>0 ROLLBACK;
 THROW;
 END CATCH;
END;
GO

-- Existing invoice receipts, full returns and actual refunds; no second stock ledger.
IF NOT EXISTS(SELECT 1 FROM dbo.__EFMigrationsHistory WHERE MigrationId=N'20261206164500_SalesCorrections')
BEGIN
 BEGIN TRY
 BEGIN TRANSACTION;
CREATE TABLE dbo.SalesReturns(
 Id int IDENTITY PRIMARY KEY,InvoiceId int NOT NULL REFERENCES dbo.SalesInvoices(Id),
 BranchId int NOT NULL REFERENCES dbo.Branches(Id),Number nvarchar(32) NOT NULL,
 RequestToken uniqueidentifier NOT NULL,Note nvarchar(250) NOT NULL,
 StockVoucherId int NULL REFERENCES dbo.StockVouchers(Id),UserId int NOT NULL REFERENCES dbo.Users(UserId),
 PostedUtc datetime2 NOT NULL
);
CREATE UNIQUE INDEX UX_SalesReturns_Invoice ON dbo.SalesReturns(InvoiceId);
CREATE UNIQUE INDEX UX_SalesReturns_Number ON dbo.SalesReturns(BranchId,Number);
CREATE UNIQUE INDEX UX_SalesReturns_Token ON dbo.SalesReturns(RequestToken);
CREATE UNIQUE INDEX UX_SalesReturns_Stock ON dbo.SalesReturns(StockVoucherId) WHERE StockVoucherId IS NOT NULL;
ALTER TABLE dbo.SalesPayments ADD ReceiptNumber nvarchar(32) NULL,RequestToken uniqueidentifier NULL,
 Reference nvarchar(100) NULL,OriginalId int NULL CONSTRAINT FK_SalesPayments_Original REFERENCES dbo.SalesPayments(Id),
 ReturnId int NULL CONSTRAINT FK_SalesPayments_Return REFERENCES dbo.SalesReturns(Id);
EXEC(N'CREATE UNIQUE INDEX UX_SalesPayments_Original ON dbo.SalesPayments(OriginalId) WHERE OriginalId IS NOT NULL;
CREATE UNIQUE INDEX UX_SalesPayments_Token ON dbo.SalesPayments(RequestToken) WHERE RequestToken IS NOT NULL;
ALTER TABLE dbo.SalesPayments ADD CONSTRAINT CK_SalesPayments_Correction CHECK(
 (ReturnId IS NULL OR (OriginalId IS NULL AND RequestToken IS NULL AND ReceiptNumber IS NULL))
 AND (OriginalId IS NULL OR (ReceiptNumber IS NOT NULL AND RequestToken IS NOT NULL))
 AND ((ReceiptNumber IS NULL AND RequestToken IS NULL) OR (ReceiptNumber IS NOT NULL AND RequestToken IS NOT NULL))
);');
EXEC(N'ALTER PROCEDURE dbo.PostStockVoucherCore
 @BranchId int, @DestinationId int=NULL, @Kind int, @UserId int,
 @Token uniqueidentifier, @Note nvarchar(250), @Lines nvarchar(max), @OriginalId int=NULL, @ReceiptId int=NULL, @VoucherId int OUTPUT, @ReturnId int=NULL, @SaleId int=NULL, @SalesReturnId int=NULL
AS
BEGIN
 SET NOCOUNT ON; SET XACT_ABORT ON;
 IF @@TRANCOUNT=0 THROW 51000,''Stock core requires a caller transaction.'',1;
 IF @Kind IS NULL OR @Kind NOT BETWEEN 1 AND 8 OR @Token IS NULL OR @Token=''00000000-0000-0000-0000-000000000000''
    OR NULLIF(LTRIM(RTRIM(@Note)),N'''') IS NULL THROW 51001,''Invalid stock voucher.'',1;

 DECLARE @lock int;
 EXEC @lock=sys.sp_getapplock @Resource=N''GarageERP:StockPosting'', @LockMode=''Exclusive'', @LockOwner=''Transaction'', @LockTimeout=10000;
 IF @lock<0 THROW 51002,''Stock is busy. Retry.'',1;
 DECLARE @negative bit;
 SELECT @negative=NegativeStock FROM dbo.ModuleSettings WHERE Id=1 AND Inventory=1 AND SpareParts=1;
 IF @negative IS NULL THROW 51003,''Inventory is disabled.'',1;
 IF NOT EXISTS(SELECT 1 FROM dbo.Users WHERE UserId=@UserId AND (LockoutEnd IS NULL OR LockoutEnd<=SYSUTCDATETIME()))
    THROW 51004,''User is not active.'',1;
 DECLARE @admin bit=0;
 IF EXISTS(SELECT 1 FROM dbo.UserRoles ur JOIN dbo.Roles r ON r.RoleId=ur.RoleId WHERE ur.UserId=@UserId AND r.NormalizedName=N''ADMIN'') SET @admin=1;
 IF @SalesReturnId IS NOT NULL
 BEGIN
    IF @Kind<>2 OR @OriginalId IS NOT NULL OR @ReceiptId IS NOT NULL OR @ReturnId IS NOT NULL OR @SaleId IS NOT NULL OR @DestinationId IS NOT NULL
       OR NOT EXISTS(SELECT 1 FROM dbo.SalesReturns r JOIN dbo.SalesInvoices i ON i.Id=r.InvoiceId
       WHERE r.Id=@SalesReturnId AND r.BranchId=@BranchId AND r.UserId=@UserId AND r.RequestToken=@Token
       AND r.StockVoucherId IS NULL AND i.InventoryEnabled=1 AND i.StockVoucherId IS NOT NULL)
       THROW 51001,''Invalid sales return source.'',1;
    IF NOT EXISTS(SELECT 1 FROM dbo.ModuleSettings WHERE Id=1 AND Sales=1 AND SpareParts=1)
       THROW 51003,''Sales is disabled.'',1;
    IF @admin=0 AND EXISTS(SELECT p.Permission FROM (VALUES(N''Sales.View''),(N''Sales.Post''),(N''Sales.Reverse'')) p(Permission)
       WHERE NOT EXISTS(SELECT 1 FROM dbo.UserRoles ur JOIN dbo.RolePermissions rp ON rp.RoleId=ur.RoleId
       WHERE ur.UserId=@UserId AND rp.ClaimType=N''garage.permission'' AND rp.ClaimValue=p.Permission))
       THROW 51004,''Sales return permission denied.'',1;
    IF EXISTS(SELECT 1 FROM dbo.SalesReturns r JOIN dbo.SalesLines l ON l.InvoiceId=r.InvoiceId
       JOIN dbo.Products p ON p.Id=l.ProductId WHERE r.Id=@SalesReturnId AND l.UnitId<>p.UnitId)
       THROW 51009,''Return unit differs from original stock unit.'',1;
    SET @Lines=(SELECT l.ProductId,l.Quantity FROM dbo.SalesReturns r JOIN dbo.SalesLines l ON l.InvoiceId=r.InvoiceId
       WHERE r.Id=@SalesReturnId FOR JSON PATH);
 END
 ELSE IF @SaleId IS NOT NULL
 BEGIN
    IF @Kind<>3 OR @OriginalId IS NOT NULL OR @ReceiptId IS NOT NULL OR @ReturnId IS NOT NULL OR @DestinationId IS NOT NULL
       OR NOT EXISTS(SELECT 1 FROM dbo.SalesInvoices WHERE Id=@SaleId AND BranchId=@BranchId AND UserId=@UserId
       AND RequestToken=@Token AND StockVoucherId IS NULL AND InventoryEnabled=1)
       THROW 51001,''Invalid sales source.'',1;
    IF NOT EXISTS(SELECT 1 FROM dbo.ModuleSettings WHERE Id=1 AND Sales=1 AND SpareParts=1)
       THROW 51003,''Sales is disabled.'',1;
    IF @admin=0 AND EXISTS(SELECT p.Permission FROM (VALUES(N''Sales.View''),(N''Sales.Add''),(N''Sales.Post'')) p(Permission)
       WHERE NOT EXISTS(SELECT 1 FROM dbo.UserRoles ur JOIN dbo.RolePermissions rp ON rp.RoleId=ur.RoleId
       WHERE ur.UserId=@UserId AND rp.ClaimType=N''garage.permission'' AND rp.ClaimValue=p.Permission))
       THROW 51004,''Sales permission denied.'',1;
    SET @Lines=(SELECT ProductId,Quantity FROM dbo.SalesLines WHERE InvoiceId=@SaleId FOR JSON PATH);
 END
 ELSE IF @ReturnId IS NOT NULL
 BEGIN
    IF @Kind<>8 OR @ReceiptId IS NOT NULL OR @DestinationId IS NOT NULL OR NOT EXISTS(
       SELECT 1 FROM dbo.PurchaseReturns r JOIN dbo.PurchaseInvoices i ON i.Id=r.InvoiceId
       JOIN dbo.PurchaseReceipts gr ON gr.Id=i.ReceiptId
       WHERE r.Id=@ReturnId AND r.BranchId=@BranchId AND r.UserId=@UserId AND r.RequestToken=@Token
       AND r.StockVoucherId IS NULL AND gr.InventoryEnabled=1 AND gr.StockVoucherId=@OriginalId)
       THROW 51001,''Invalid purchase return source.'',1;
    IF NOT EXISTS(SELECT 1 FROM dbo.ModuleSettings WHERE Id=1 AND Purchase=1) THROW 51003,''Purchase is disabled.'',1;
    IF @admin=0 AND EXISTS(SELECT required.Permission FROM (VALUES(N''Purchase.View''),(N''Purchase.Post''),(N''Purchase.Reverse'')) required(Permission)
       WHERE NOT EXISTS(SELECT 1 FROM dbo.UserRoles ur JOIN dbo.RolePermissions rp ON rp.RoleId=ur.RoleId WHERE ur.UserId=@UserId AND rp.ClaimType=N''garage.permission'' AND rp.ClaimValue=required.Permission))
       THROW 51004,''Purchase return permission denied.'',1;
 END
 ELSE IF @ReceiptId IS NOT NULL
 BEGIN
    IF @Kind<>2 OR @OriginalId IS NOT NULL OR @DestinationId IS NOT NULL OR NOT EXISTS(
       SELECT 1 FROM dbo.PurchaseReceipts WHERE Id=@ReceiptId AND BranchId=@BranchId AND UserId=@UserId AND RequestToken=@Token AND InventoryEnabled=1 AND StockVoucherId IS NULL)
       THROW 51001,''Invalid receipt source.'',1;
    IF NOT EXISTS(SELECT 1 FROM dbo.ModuleSettings WHERE Id=1 AND Purchase=1) THROW 51003,''Purchase is disabled.'',1;
    IF @admin=0 AND EXISTS(SELECT required.Permission FROM (VALUES(N''Purchase.View''),(N''Purchase.Receive'')) required(Permission)
       WHERE NOT EXISTS(SELECT 1 FROM dbo.UserRoles ur JOIN dbo.RolePermissions rp ON rp.RoleId=ur.RoleId WHERE ur.UserId=@UserId AND rp.ClaimType=N''garage.permission'' AND rp.ClaimValue=required.Permission))
       THROW 51004,''Purchase receipt permission denied.'',1;
    SET @Lines=(SELECT l.ProductId,rl.Quantity FROM dbo.PurchaseReceiptLines rl JOIN dbo.PurchaseLines l ON l.Id=rl.OrderLineId WHERE rl.ReceiptId=@ReceiptId FOR JSON PATH);
 END
 ELSE IF @admin=0 AND EXISTS(SELECT required.Permission FROM (VALUES(N''Inventory.View''),(N''Inventory.Post''),(CASE WHEN @Kind=8 THEN N''Inventory.Reverse'' ELSE N''Inventory.Add'' END)) required(Permission)
 WHERE NOT EXISTS(SELECT 1 FROM dbo.UserRoles ur JOIN dbo.RolePermissions rp ON rp.RoleId=ur.RoleId WHERE ur.UserId=@UserId AND rp.ClaimType=N''garage.permission'' AND rp.ClaimValue=required.Permission))
    THROW 51004,''Stock permission denied.'',1;
 IF EXISTS(SELECT 1 FROM dbo.StockVouchers WHERE RequestToken=@Token) THROW 51005,''This request was already posted. Check history.'',1;
 DECLARE @delta TABLE(BranchId int NOT NULL, ProductId int NOT NULL, UnitId int NOT NULL, Quantity decimal(18,3) NOT NULL, PRIMARY KEY(BranchId,ProductId));
 IF @Kind=8
 BEGIN
   SET @DestinationId=NULL;
   IF NOT EXISTS(SELECT 1 FROM dbo.StockVouchers WHERE Id=@OriginalId AND BranchId=@BranchId AND Kind<>8) OR EXISTS(SELECT 1 FROM dbo.StockVouchers WHERE OriginalId=@OriginalId) OR (@ReturnId IS NULL AND EXISTS(SELECT 1 FROM dbo.PurchaseReceipts WHERE StockVoucherId=@OriginalId)) OR EXISTS(SELECT 1 FROM dbo.SalesInvoices WHERE StockVoucherId=@OriginalId) OR EXISTS(SELECT 1 FROM dbo.SalesReturns WHERE StockVoucherId=@OriginalId)
      THROW 51006,''Voucher cannot be reversed.'',1;
   SELECT @DestinationId=DestinationId FROM dbo.StockVouchers WHERE Id=@OriginalId;
   INSERT @delta SELECT BranchId,ProductId,UnitId,-Quantity FROM dbo.StockMovements WHERE VoucherId=@OriginalId;
 END
 ELSE
 BEGIN
   IF @OriginalId IS NOT NULL OR (@Kind=7 AND (@DestinationId IS NULL OR @DestinationId=@BranchId)) OR (@Kind<>7 AND @DestinationId IS NOT NULL)
      THROW 51001,''Invalid stock voucher.'',1;
   IF COALESCE(ISJSON(@Lines),0)<>1 THROW 51001,''Invalid stock voucher.'',1;
   DECLARE @items TABLE(ProductId int NULL, Quantity decimal(38,10) NULL);
   INSERT @items SELECT ProductId,Quantity FROM OPENJSON(@Lines) WITH(ProductId int ''$.ProductId'', Quantity decimal(38,10) ''$.Quantity'');
   IF (SELECT COUNT(*) FROM @items) NOT BETWEEN 1 AND 100 OR EXISTS(SELECT 1 FROM @items WHERE ProductId IS NULL OR Quantity IS NULL OR Quantity<=0 OR Quantity>999999999999999.999 OR Quantity<>ROUND(Quantity,3)) OR EXISTS(SELECT ProductId FROM @items GROUP BY ProductId HAVING COUNT(*)>1)
      THROW 51007,''Enter unique active products and positive quantities with up to three decimals.'',1;
   IF EXISTS(SELECT 1 FROM @items i LEFT JOIN dbo.Products p ON p.Id=i.ProductId AND (p.Active=1 OR @SalesReturnId IS NOT NULL) WHERE p.Id IS NULL)
      THROW 51007,''Enter unique active products and positive quantities with up to three decimals.'',1;
   IF @Kind=1 AND EXISTS(SELECT 1 FROM @items i JOIN dbo.StockBalances b ON b.ProductId=i.ProductId AND b.BranchId=@BranchId)
      THROW 51008,''Opening stock is allowed before the first stock movement only.'',1;
   INSERT @delta SELECT @BranchId,p.Id,p.UnitId,CONVERT(decimal(18,3),CASE WHEN @Kind IN(3,5,6,7) THEN -i.Quantity ELSE i.Quantity END)
      FROM @items i JOIN dbo.Products p ON p.Id=i.ProductId;
   IF @Kind=7 INSERT @delta SELECT @DestinationId,ProductId,UnitId,-Quantity FROM @delta WHERE BranchId=@BranchId;
 END;
 IF NOT EXISTS(SELECT 1 FROM @delta) THROW 51001,''Invalid stock voucher.'',1;
 IF EXISTS(SELECT 1 FROM @delta d LEFT JOIN dbo.Branches b ON b.Id=d.BranchId AND b.Active=1 WHERE b.Id IS NULL OR (@admin=0 AND NOT EXISTS(SELECT 1 FROM dbo.UserBranches ub WHERE ub.UserId=@UserId AND ub.BranchId=d.BranchId)))
    THROW 51004,''Branch access denied.'',1;
 IF EXISTS(SELECT 1 FROM @delta d JOIN dbo.StockBalances b ON b.ProductId=d.ProductId WHERE b.UnitId<>d.UnitId)
    THROW 51009,''Product unit does not match existing stock.'',1;
 IF @negative=0 AND EXISTS(SELECT 1 FROM @delta d LEFT JOIN dbo.StockBalances b ON b.BranchId=d.BranchId AND b.ProductId=d.ProductId WHERE COALESCE(b.Quantity,0)+d.Quantity<0)
    THROW 51010,''Insufficient available stock.'',1;
 DECLARE @prefix nvarchar(16),@next int,@digits int,@number nvarchar(32),@text nvarchar(10);
 SELECT @prefix=Prefix,@next=NextNumber,@digits=Digits FROM dbo.DocumentSeries WITH(UPDLOCK) WHERE BranchId=@BranchId AND Kind=0;
 IF @next IS NULL OR @next>=999999999 THROW 51011,''Configure available stock document numbering.'',1;
 SET @text=CONVERT(nvarchar(10),@next);
 SET @number=@prefix+REPLICATE(N''0'',CASE WHEN @digits>LEN(@text) THEN @digits-LEN(@text) ELSE 0 END)+@text;
 UPDATE dbo.DocumentSeries SET NextNumber=NextNumber+1 WHERE BranchId=@BranchId AND Kind=0;
 INSERT dbo.StockVouchers(BranchId,DestinationId,Kind,Number,RequestToken,OriginalId,Note,UserId,PostedUtc)
 VALUES(@BranchId,@DestinationId,@Kind,@number,@Token,@OriginalId,@Note,@UserId,SYSUTCDATETIME());
 DECLARE @id int=CONVERT(int,SCOPE_IDENTITY());
 UPDATE b SET Quantity=b.Quantity+d.Quantity FROM dbo.StockBalances b JOIN @delta d ON d.BranchId=b.BranchId AND d.ProductId=b.ProductId;
 INSERT dbo.StockBalances(BranchId,ProductId,UnitId,Quantity)
 SELECT d.BranchId,d.ProductId,d.UnitId,d.Quantity FROM @delta d WHERE NOT EXISTS(SELECT 1 FROM dbo.StockBalances b WHERE b.BranchId=d.BranchId AND b.ProductId=d.ProductId);
 INSERT dbo.StockMovements(VoucherId,BranchId,ProductId,UnitId,Quantity) SELECT @id,BranchId,ProductId,UnitId,Quantity FROM @delta;
 SET @VoucherId=@id;
END');
EXEC(N'CREATE PROCEDURE dbo.PostCustomerReceipt
 @BranchId int,@UserId int,@InvoiceId int,@Token uniqueidentifier,@PaymentTypeId int,
 @Amount decimal(28,9),@Reference nvarchar(100)=NULL,@OriginalId int=NULL
AS
BEGIN
 SET NOCOUNT ON; SET XACT_ABORT ON;
 IF @@TRANCOUNT<>0 THROW 51800,''Receipt requires its own transaction.'',1;
 IF @Token IS NULL OR @Token=''00000000-0000-0000-0000-000000000000''
 OR (@OriginalId IS NULL AND (@Amount IS NULL OR @Amount<=0 OR @Amount>999999999999999.999 OR @Amount<>ROUND(@Amount,3)))
 OR (@OriginalId IS NOT NULL AND (@OriginalId<=0 OR NULLIF(LTRIM(RTRIM(@Reference)),N'''') IS NULL))
 THROW 51801,''Check receipt amount or correction reason.'',1;
 SET TRANSACTION ISOLATION LEVEL SERIALIZABLE;
 BEGIN TRY
 BEGIN TRANSACTION;
 DECLARE @lock int;
 EXEC @lock=sys.sp_getapplock @Resource=N''GarageERP:SalesDocuments'',@LockMode=''Exclusive'',@LockOwner=''Transaction'',@LockTimeout=10000;
 IF @lock<0 THROW 51802,''Sales accounts are busy.'',1;
 IF NOT EXISTS(SELECT 1 FROM dbo.ModuleSettings WHERE Id=1 AND Sales=1 AND SpareParts=1 AND Customer=1 AND Accounting=1)
 THROW 51803,''Customer accounts are disabled.'',1;
 DECLARE @admin bit=0;
 IF EXISTS(SELECT 1 FROM dbo.UserRoles ur JOIN dbo.Roles r ON r.RoleId=ur.RoleId WHERE ur.UserId=@UserId AND r.NormalizedName=N''ADMIN'') SET @admin=1;
 IF NOT EXISTS(SELECT 1 FROM dbo.Users WHERE UserId=@UserId AND (LockoutEnd IS NULL OR LockoutEnd<=SYSUTCDATETIME()))
 OR NOT EXISTS(SELECT 1 FROM dbo.Branches b WHERE b.Id=@BranchId AND b.Active=1 AND (@admin=1 OR EXISTS(SELECT 1 FROM dbo.UserBranches ub WHERE ub.UserId=@UserId AND ub.BranchId=b.Id)))
 OR (@admin=0 AND EXISTS(SELECT p.Permission FROM (VALUES(N''CustomerAccounts.View''),(N''CustomerAccounts.Post''),(CASE WHEN @OriginalId IS NULL THEN N''CustomerAccounts.Post'' ELSE N''CustomerAccounts.Reverse'' END)) p(Permission)
 WHERE NOT EXISTS(SELECT 1 FROM dbo.UserRoles ur JOIN dbo.RolePermissions rp ON rp.RoleId=ur.RoleId WHERE ur.UserId=@UserId AND rp.ClaimType=N''garage.permission'' AND rp.ClaimValue=p.Permission)))
 THROW 51804,''Customer account permission denied.'',1;
 IF EXISTS(SELECT 1 FROM dbo.SalesPayments WHERE RequestToken=@Token) THROW 51805,''Receipt already posted.'',1;
 DECLARE @paymentCode nvarchar(30);
 IF @OriginalId IS NOT NULL
 BEGIN
    SET @InvoiceId=NULL;
    SELECT @InvoiceId=p.InvoiceId,@PaymentTypeId=p.PaymentTypeId,@paymentCode=p.PaymentCode,@Amount=p.Amount
    FROM dbo.SalesPayments p JOIN dbo.SalesInvoices i ON i.Id=p.InvoiceId
    WHERE p.Id=@OriginalId AND i.BranchId=@BranchId AND p.OriginalId IS NULL AND p.ReturnId IS NULL;
    IF @InvoiceId IS NULL OR EXISTS(SELECT 1 FROM dbo.SalesPayments WHERE OriginalId=@OriginalId)
    THROW 51806,''Receipt cannot be reversed.'',1;
 END
 ELSE
 BEGIN
    SELECT @paymentCode=Code FROM dbo.Lookups WHERE Id=@PaymentTypeId AND Kind=1 AND Active=1 AND Code<>N''CREDIT'';
    IF @paymentCode IS NULL THROW 51801,''Select an active payment type.'',1;
 END;
 IF NOT EXISTS(SELECT 1 FROM dbo.SalesInvoices WHERE Id=@InvoiceId AND BranchId=@BranchId AND CustomerId IS NOT NULL)
 OR EXISTS(SELECT 1 FROM dbo.SalesReturns WHERE InvoiceId=@InvoiceId)
 THROW 51806,''Invoice unavailable or returned.'',1;
 DECLARE @total decimal(18,3),@paid decimal(18,3);
 SELECT @total=SUM(CONVERT(decimal(28,3),NetAmount+TaxAmount)) FROM dbo.SalesLines WHERE InvoiceId=@InvoiceId;
 SELECT @paid=COALESCE(SUM(CONVERT(decimal(28,3),CASE WHEN OriginalId IS NULL AND ReturnId IS NULL THEN Amount ELSE -Amount END)),0)
 FROM dbo.SalesPayments WHERE InvoiceId=@InvoiceId;
 IF @total IS NULL OR @paid<0 OR (@OriginalId IS NULL AND @Amount>@total-@paid) OR (@OriginalId IS NOT NULL AND @Amount>@paid)
 THROW 51807,''Receipt exceeds available balance.'',1;
 DECLARE @prefix nvarchar(16),@next int,@digits int,@number nvarchar(32),@value nvarchar(10);
 SELECT @prefix=Prefix,@next=NextNumber,@digits=Digits FROM dbo.DocumentSeries WITH(UPDLOCK) WHERE BranchId=@BranchId AND Kind=10;
 IF @next IS NULL OR @next>=999999999 THROW 51808,''Configure payment document numbering.'',1;
 SET @value=CONVERT(nvarchar(10),@next);
 SET @number=@prefix+REPLICATE(N''0'',CASE WHEN @digits>LEN(@value) THEN @digits-LEN(@value) ELSE 0 END)+@value;
 IF EXISTS(SELECT 1 FROM dbo.SalesPayments p JOIN dbo.SalesInvoices i ON i.Id=p.InvoiceId WHERE i.BranchId=@BranchId AND p.ReceiptNumber=@number)
 OR EXISTS(SELECT 1 FROM dbo.SupplierPayments WHERE BranchId=@BranchId AND Number=@number)
 THROW 51808,''Payment number already used.'',1;
 UPDATE dbo.DocumentSeries SET NextNumber=NextNumber+1 WHERE BranchId=@BranchId AND Kind=10;
 INSERT dbo.SalesPayments(InvoiceId,PaymentTypeId,PaymentCode,Amount,UserId,PostedUtc,ReceiptNumber,RequestToken,Reference,OriginalId)
 VALUES(@InvoiceId,@PaymentTypeId,@paymentCode,@Amount,@UserId,SYSUTCDATETIME(),@number,@Token,NULLIF(LTRIM(RTRIM(@Reference)),N''''),@OriginalId);
 COMMIT;
 SELECT @InvoiceId;
 END TRY
 BEGIN CATCH
 IF XACT_STATE()<>0 ROLLBACK;
 THROW;
 END CATCH;
END');
EXEC(N'CREATE PROCEDURE dbo.PostSalesReturn
 @BranchId int,@UserId int,@InvoiceId int,@Token uniqueidentifier,@Note nvarchar(250),
 @ConfirmedRefund decimal(28,9),@Confirmed bit
AS
BEGIN
 SET NOCOUNT ON; SET XACT_ABORT ON;
 IF @@TRANCOUNT<>0 THROW 51900,''Return requires its own transaction.'',1;
 IF @Token IS NULL OR @Token=''00000000-0000-0000-0000-000000000000'' OR NULLIF(LTRIM(RTRIM(@Note)),N'''') IS NULL
 OR @ConfirmedRefund IS NULL OR @ConfirmedRefund<0 OR @ConfirmedRefund<>ROUND(@ConfirmedRefund,3)
 THROW 51901,''Enter return reason and confirmed refund.'',1;
 SET TRANSACTION ISOLATION LEVEL SERIALIZABLE;
 BEGIN TRY
 BEGIN TRANSACTION;
 DECLARE @lock int;
 EXEC @lock=sys.sp_getapplock @Resource=N''GarageERP:StockPosting'',@LockMode=''Exclusive'',@LockOwner=''Transaction'',@LockTimeout=10000;
 IF @lock<0 THROW 51902,''Stock is busy.'',1;
 EXEC @lock=sys.sp_getapplock @Resource=N''GarageERP:SalesDocuments'',@LockMode=''Exclusive'',@LockOwner=''Transaction'',@LockTimeout=10000;
 IF @lock<0 THROW 51902,''Sales accounts are busy.'',1;
 DECLARE @inventory bit;
 SELECT @inventory=Inventory FROM dbo.ModuleSettings WHERE Id=1 AND Sales=1 AND SpareParts=1;
 IF @inventory IS NULL THROW 51903,''Sales disabled.'',1;
 DECLARE @admin bit=0;
 IF EXISTS(SELECT 1 FROM dbo.UserRoles ur JOIN dbo.Roles r ON r.RoleId=ur.RoleId WHERE ur.UserId=@UserId AND r.NormalizedName=N''ADMIN'') SET @admin=1;
 IF NOT EXISTS(SELECT 1 FROM dbo.Users WHERE UserId=@UserId AND (LockoutEnd IS NULL OR LockoutEnd<=SYSUTCDATETIME()))
 OR NOT EXISTS(SELECT 1 FROM dbo.Branches b WHERE b.Id=@BranchId AND b.Active=1 AND (@admin=1 OR EXISTS(SELECT 1 FROM dbo.UserBranches ub WHERE ub.UserId=@UserId AND ub.BranchId=b.Id)))
 OR (@admin=0 AND EXISTS(SELECT p.Permission FROM (VALUES(N''Sales.View''),(N''Sales.Post''),(N''Sales.Reverse'')) p(Permission)
 WHERE NOT EXISTS(SELECT 1 FROM dbo.UserRoles ur JOIN dbo.RolePermissions rp ON rp.RoleId=ur.RoleId WHERE ur.UserId=@UserId AND rp.ClaimType=N''garage.permission'' AND rp.ClaimValue=p.Permission)))
 THROW 51904,''Sales return permission denied.'',1;
 IF EXISTS(SELECT 1 FROM dbo.SalesReturns WHERE RequestToken=@Token OR InvoiceId=@InvoiceId)
 THROW 51905,''Invoice already returned.'',1;
 DECLARE @originalStock bit,@originalVoucher int;
 SELECT @originalStock=InventoryEnabled,@originalVoucher=StockVoucherId FROM dbo.SalesInvoices WHERE Id=@InvoiceId AND BranchId=@BranchId;
 IF @originalStock IS NULL OR (@originalStock=1 AND (@inventory=0 OR @originalVoucher IS NULL))
 THROW 51906,''Invoice unavailable or original inventory posting requires enabled inventory.'',1;
 DECLARE @refunds TABLE(PaymentTypeId int,PaymentCode nvarchar(30),Amount decimal(18,3));
 INSERT @refunds SELECT PaymentTypeId,PaymentCode,CONVERT(decimal(18,3),SUM(CONVERT(decimal(28,3),CASE WHEN OriginalId IS NULL THEN Amount ELSE -Amount END)))
 FROM dbo.SalesPayments WHERE InvoiceId=@InvoiceId AND ReturnId IS NULL GROUP BY PaymentTypeId,PaymentCode;
 DECLARE @refund decimal(18,3),@total decimal(18,3);
 SELECT @refund=COALESCE(SUM(CONVERT(decimal(28,3),Amount)),0) FROM @refunds;
 SELECT @total=SUM(CONVERT(decimal(28,3),NetAmount+TaxAmount)) FROM dbo.SalesLines WHERE InvoiceId=@InvoiceId;
 IF @total IS NULL OR @refund>@total OR EXISTS(SELECT 1 FROM @refunds WHERE Amount<0)
 OR @refund<>@ConfirmedRefund OR ISNULL(@Confirmed,0)<>1
 THROW 51907,''Actual refund must equal the collected amount and be confirmed.'',1;
 DECLARE @prefix nvarchar(16),@next int,@digits int,@number nvarchar(32),@value nvarchar(10),@posted datetime2=SYSUTCDATETIME();
 SELECT @prefix=Prefix,@next=NextNumber,@digits=Digits FROM dbo.DocumentSeries WITH(UPDLOCK) WHERE BranchId=@BranchId AND Kind=8;
 IF @next IS NULL OR @next>=999999999 THROW 51908,''Configure sales return numbering.'',1;
 SET @value=CONVERT(nvarchar(10),@next);
 SET @number=@prefix+REPLICATE(N''0'',CASE WHEN @digits>LEN(@value) THEN @digits-LEN(@value) ELSE 0 END)+@value;
 UPDATE dbo.DocumentSeries SET NextNumber=NextNumber+1 WHERE BranchId=@BranchId AND Kind=8;
 INSERT dbo.SalesReturns(InvoiceId,BranchId,Number,RequestToken,Note,UserId,PostedUtc)
 VALUES(@InvoiceId,@BranchId,@number,@Token,LTRIM(RTRIM(@Note)),@UserId,@posted);
 DECLARE @returnId int=CONVERT(int,SCOPE_IDENTITY()),@voucher int;
 INSERT dbo.SalesPayments(InvoiceId,PaymentTypeId,PaymentCode,Amount,UserId,PostedUtc,ReturnId)
 SELECT @InvoiceId,PaymentTypeId,PaymentCode,Amount,@UserId,@posted,@returnId FROM @refunds WHERE Amount>0;
 IF @originalStock=1
 BEGIN
   DECLARE @stockNote nvarchar(250)=N''Sales return ''+@number;
   EXEC dbo.PostStockVoucherCore @BranchId=@BranchId,@Kind=2,@UserId=@UserId,@Token=@Token,
    @Note=@stockNote,@Lines=NULL,@VoucherId=@voucher OUTPUT,@SalesReturnId=@returnId;
   UPDATE dbo.SalesReturns SET StockVoucherId=@voucher WHERE Id=@returnId;
 END;
 COMMIT;
 END TRY
 BEGIN CATCH
 IF XACT_STATE()<>0 ROLLBACK;
 THROW;
 END CATCH;
END');
 INSERT dbo.__EFMigrationsHistory(MigrationId,ProductVersion) VALUES(N'20261206164500_SalesCorrections',N'8.0.34');
 COMMIT;
 END TRY
 BEGIN CATCH
 IF @@TRANCOUNT>0 ROLLBACK;
 THROW;
 END CATCH;
END;
GO

-- 20261207103000_RemoveUnusedLegacyAuditIds: fail closed if any historical legacy IDs remain.
IF NOT EXISTS(SELECT 1 FROM dbo.__EFMigrationsHistory WHERE MigrationId=N'20261207103000_RemoveUnusedLegacyAuditIds')
BEGIN
 SET XACT_ABORT ON;
 BEGIN TRY
 BEGIN TRAN;
 EXEC(N'IF EXISTS(SELECT 1 FROM dbo.AccessLog WITH (TABLOCKX,HOLDLOCK) WHERE LegacyActorId IS NOT NULL OR LegacyTargetId IS NOT NULL)
 OR EXISTS(SELECT 1 FROM dbo.LoginLog WITH (TABLOCKX,HOLDLOCK) WHERE LegacyUserId IS NOT NULL)
 OR EXISTS(SELECT 1 FROM dbo.SettingsLog WITH (TABLOCKX,HOLDLOCK) WHERE LegacyUserId IS NOT NULL)
 THROW 52001, N''Legacy audit IDs contain historical values. Review and preserve history before simplification.'', 1;
ALTER TABLE dbo.[AccessLog] DROP COLUMN [LegacyActorId];
ALTER TABLE dbo.[AccessLog] DROP COLUMN [LegacyTargetId];
ALTER TABLE dbo.[LoginLog] DROP COLUMN [LegacyUserId];
ALTER TABLE dbo.[SettingsLog] DROP COLUMN [LegacyUserId];');
 INSERT dbo.__EFMigrationsHistory(MigrationId,ProductVersion) VALUES(N'20261207103000_RemoveUnusedLegacyAuditIds',N'8.0.34');
 COMMIT;
 END TRY
 BEGIN CATCH
 IF @@TRANCOUNT>0 ROLLBACK;
 THROW;
 END CATCH;
END;
GO

-- 20261207110500_SimplifyUserContactFields
IF NOT EXISTS(SELECT 1 FROM dbo.__EFMigrationsHistory WHERE MigrationId=N'20261207110500_SimplifyUserContactFields')
BEGIN
 SET XACT_ABORT ON;
 BEGIN TRY
 BEGIN TRAN;
 EXEC(N'IF EXISTS(SELECT 1 FROM dbo.Users WITH (TABLOCKX,HOLDLOCK)
 WHERE Email IS NOT NULL OR NormalizedEmail IS NOT NULL OR PhoneNumber IS NOT NULL
 OR EmailConfirmed=1 OR PhoneNumberConfirmed=1 OR TwoFactorEnabled=1)
 THROW 52003,N''User contact or two-factor data exists. Review before removing unused fields.'',1;
DROP INDEX EmailIndex ON dbo.Users;
ALTER TABLE dbo.Users DROP COLUMN [Email],[NormalizedEmail],[EmailConfirmed],[PhoneNumber],[PhoneNumberConfirmed],[TwoFactorEnabled];');
 INSERT dbo.__EFMigrationsHistory(MigrationId,ProductVersion) VALUES(N'20261207110500_SimplifyUserContactFields',N'8.0.34');
 COMMIT;
 END TRY
 BEGIN CATCH
 IF @@TRANCOUNT>0 ROLLBACK;
 THROW;
 END CATCH;
END;
GO

-- 20261207112000_RemoveUnusedExternalLoginTables
IF NOT EXISTS(SELECT 1 FROM dbo.__EFMigrationsHistory WHERE MigrationId=N'20261207112000_RemoveUnusedExternalLoginTables')
BEGIN
 SET XACT_ABORT ON;
 BEGIN TRY
 BEGIN TRAN;
 EXEC(N'IF EXISTS(SELECT 1 FROM dbo.UserLogins WITH (TABLOCKX,HOLDLOCK))
 OR EXISTS(SELECT 1 FROM dbo.UserTokens WITH (TABLOCKX,HOLDLOCK))
 THROW 52005,N''External login or provider token data exists. Review before removing unused tables.'',1;
DROP TABLE dbo.UserLogins;
DROP TABLE dbo.UserTokens;');
 INSERT dbo.__EFMigrationsHistory(MigrationId,ProductVersion) VALUES(N'20261207112000_RemoveUnusedExternalLoginTables',N'8.0.34');
 COMMIT;
 END TRY
 BEGIN CATCH
 IF @@TRANCOUNT>0 ROLLBACK;
 THROW;
 END CATCH;
END;
GO

-- 20261207113000_RemoveUnusedUserClaims
IF NOT EXISTS(SELECT 1 FROM dbo.__EFMigrationsHistory WHERE MigrationId=N'20261207113000_RemoveUnusedUserClaims')
BEGIN
 SET XACT_ABORT ON;
 BEGIN TRY
 BEGIN TRAN;
 EXEC(N'IF EXISTS(SELECT 1 FROM dbo.UserClaims WITH (TABLOCKX,HOLDLOCK))
 THROW 52007,N''Per-user claims exist. Review before removing this unused table.'',1;
DROP TABLE dbo.UserClaims;');
 INSERT dbo.__EFMigrationsHistory(MigrationId,ProductVersion) VALUES(N'20261207113000_RemoveUnusedUserClaims',N'8.0.34');
 COMMIT;
 END TRY
 BEGIN CATCH
 IF @@TRANCOUNT>0 ROLLBACK;
 THROW;
 END CATCH;
END;
GO

-- 20261207114500_DirectUserRole
IF NOT EXISTS(SELECT 1 FROM dbo.__EFMigrationsHistory WHERE MigrationId=N'20261207114500_DirectUserRole')
BEGIN
 SET XACT_ABORT ON;
 BEGIN TRY
 BEGIN TRAN;
 EXEC(N'IF EXISTS(SELECT u.UserId FROM dbo.Users u WITH (TABLOCKX,HOLDLOCK)
 LEFT JOIN dbo.UserRoles ur WITH (TABLOCKX,HOLDLOCK) ON ur.UserId=u.UserId
 GROUP BY u.UserId HAVING COUNT(ur.RoleId)<>1)
 THROW 52009,N''Each user must have exactly one role. Review assignments before simplification.'',1;
ALTER TABLE dbo.Users ADD RoleId int NULL;
EXEC(N''UPDATE u SET RoleId=ur.RoleId FROM dbo.Users u JOIN dbo.UserRoles ur ON ur.UserId=u.UserId;
ALTER TABLE dbo.Users ALTER COLUMN RoleId int NOT NULL;
ALTER TABLE dbo.Users ADD CONSTRAINT FK_Users_Roles_RoleId FOREIGN KEY(RoleId) REFERENCES dbo.Roles(RoleId);
CREATE INDEX IX_Users_RoleId ON dbo.Users(RoleId);'');
EXEC(N''ALTER PROCEDURE dbo.SavePurchaseDocument
 @Operation int,@BranchId int,@UserId int,@Id int=0,@Kind int=1,@Token uniqueidentifier=NULL,
 @Version binary(8)=NULL,@SupplierId int=NULL,@DocumentDate date=NULL,@ValidUntil date=NULL,
 @SupplierReference nvarchar(100)=NULL,@PaymentTerms nvarchar(100)=NULL,@Note nvarchar(500)=NULL,@Lines nvarchar(max)=NULL
AS
BEGIN
 SET NOCOUNT ON; SET XACT_ABORT ON;
 IF @@TRANCOUNT<>0 THROW 51200,''''Purchase operation requires its own transaction.'''',1;
 IF @Operation IS NULL OR @Operation NOT IN(1,2,3) OR @Id IS NULL OR @Id<0
    THROW 51201,''''Invalid purchase operation.'''',1;
 SET TRANSACTION ISOLATION LEVEL SERIALIZABLE;
 BEGIN TRY
 BEGIN TRANSACTION;
 DECLARE @lock int;
 EXEC @lock=sys.sp_getapplock @Resource=N''''GarageERP:PurchaseDocuments'''',@LockMode=''''Exclusive'''',@LockOwner=''''Transaction'''',@LockTimeout=10000;
 IF @lock<0 THROW 51202,''''Purchase is busy. Retry.'''',1;
 DECLARE @vat bit;
 SELECT @vat=Vat FROM dbo.ModuleSettings WHERE Id=1 AND SpareParts=1 AND Purchase=1;
 IF @vat IS NULL THROW 51203,''''Purchase is disabled.'''',1;
 IF NOT EXISTS(SELECT 1 FROM dbo.Users WHERE UserId=@UserId AND (LockoutEnd IS NULL OR LockoutEnd<=SYSUTCDATETIME()))
    THROW 51204,''''User or branch access denied.'''',1;
 DECLARE @admin bit=0,@permission nvarchar(40);
 IF EXISTS(SELECT 1 FROM dbo.Users ur JOIN dbo.Roles r ON r.RoleId=ur.RoleId WHERE ur.UserId=@UserId AND r.NormalizedName=N''''ADMIN'''') SET @admin=1;
 SET @permission=CASE WHEN @Operation=2 THEN N''''Purchase.Approve'''' WHEN @Operation=3 OR @Id=0 THEN N''''Purchase.Add'''' ELSE N''''Purchase.Edit'''' END;
 IF @admin=0 AND EXISTS(SELECT p.Permission FROM (VALUES(N''''Purchase.View''''),(@permission)) p(Permission)
    WHERE NOT EXISTS(SELECT 1 FROM dbo.Users ur JOIN dbo.RolePermissions rp ON rp.RoleId=ur.RoleId WHERE ur.UserId=@UserId AND rp.ClaimType=N''''garage.permission'''' AND rp.ClaimValue=p.Permission))
    THROW 51204,''''User or branch access denied.'''',1;
 IF NOT EXISTS(SELECT 1 FROM dbo.Branches b WHERE b.Id=@BranchId AND b.Active=1 AND (@admin=1 OR EXISTS(SELECT 1 FROM dbo.UserBranches ub WHERE ub.UserId=@UserId AND ub.BranchId=b.Id)))
    THROW 51204,''''User or branch access denied.'''',1;
 DECLARE @oldKind int,@oldStatus int,@quoteId int=NULL,@oldVersion binary(8);
 IF @Id<>0
 BEGIN
    SELECT @oldKind=Kind,@oldStatus=Status,@oldVersion=RowVersion,@quoteId=QuoteId FROM dbo.PurchaseDocuments WHERE Id=@Id AND BranchId=@BranchId;
    IF @oldKind IS NULL THROW 51205,''''Document not found.'''',1;
    IF @Version IS NULL OR @oldVersion<>@Version THROW 51206,''''Document changed. Reopen it.'''',1;
 END;
 IF @Operation=2
 BEGIN
    IF @Id=0 OR @oldStatus<>0 THROW 51207,''''Only drafts can be approved.'''',1;
    IF EXISTS(SELECT 1 FROM dbo.PurchaseDocuments d JOIN dbo.Suppliers s ON s.Id=d.SupplierId WHERE d.Id=@Id AND s.Active=0)
       OR EXISTS(SELECT 1 FROM dbo.PurchaseLines l JOIN dbo.Products p ON p.Id=l.ProductId WHERE l.DocumentId=@Id AND (p.Active=0 OR p.UnitId<>l.UnitId OR (@vat=0 AND l.TaxId IS NOT NULL)))
       THROW 51208,''''Inactive supplier, invalid product unit or disabled VAT. Review draft.'''',1;
    IF EXISTS(SELECT 1 FROM dbo.PurchaseDocuments WHERE Id=@Id AND Kind=1 AND ValidUntil<CONVERT(date,DATEADD(hour,3,SYSUTCDATETIME())))
       THROW 51209,''''Quotation expired.'''',1;
    UPDATE dbo.PurchaseDocuments SET Status=1,ApprovedBy=@UserId,ApprovedUtc=SYSUTCDATETIME() WHERE Id=@Id;
    COMMIT; SELECT @Id; RETURN;
 END;
 IF @Operation=3
 BEGIN
    IF @Id=0 OR @oldKind<>1 OR @oldStatus<>1 OR EXISTS(SELECT 1 FROM dbo.PurchaseDocuments WHERE QuoteId=@Id)
       THROW 51210,''''Only an approved unused quotation can convert.'''',1;
    IF EXISTS(SELECT 1 FROM dbo.PurchaseDocuments WHERE Id=@Id AND ValidUntil<CONVERT(date,DATEADD(hour,3,SYSUTCDATETIME())))
       THROW 51209,''''Quotation expired.'''',1;
    IF EXISTS(SELECT 1 FROM dbo.PurchaseDocuments d JOIN dbo.Suppliers s ON s.Id=d.SupplierId WHERE d.Id=@Id AND s.Active=0)
       OR EXISTS(SELECT 1 FROM dbo.PurchaseLines l JOIN dbo.Products p ON p.Id=l.ProductId WHERE l.DocumentId=@Id AND (p.Active=0 OR p.UnitId<>l.UnitId OR (@vat=0 AND l.TaxId IS NOT NULL)))
       THROW 51208,''''Inactive supplier, invalid product unit or disabled VAT.'''',1;
    SET @quoteId=@Id; SET @Id=0; SET @Kind=2;
    SELECT @SupplierId=SupplierId,@SupplierReference=SupplierReference,@PaymentTerms=PaymentTerms,@Note=Note FROM dbo.PurchaseDocuments WHERE Id=@quoteId;
    SET @DocumentDate=CONVERT(date,DATEADD(hour,3,SYSUTCDATETIME())); SET @ValidUntil=NULL;
 END
 ELSE
 BEGIN
    IF @Kind IS NULL OR @Kind NOT IN(1,2) OR (@Id<>0 AND (@oldKind<>@Kind OR @oldStatus<>0))
       THROW 51207,''''Only drafts can be edited.'''',1;
    IF @DocumentDate IS NULL OR @DocumentDate<''''19000101'''' OR (@ValidUntil IS NOT NULL AND (@Kind<>1 OR @ValidUntil<@DocumentDate))
       THROW 51201,''''Invalid document dates.'''',1;
    IF NOT EXISTS(SELECT 1 FROM dbo.Suppliers WHERE Id=@SupplierId AND Active=1)
       THROW 51208,''''Select an active supplier.'''',1;
    IF @quoteId IS NOT NULL AND NOT EXISTS(SELECT 1 FROM dbo.PurchaseDocuments WHERE Id=@quoteId AND SupplierId=@SupplierId)
       THROW 51208,''''Converted order must retain its quotation supplier.'''',1;
 END;
 IF @Id=0
 BEGIN
    IF @Token IS NULL OR @Token=''''00000000-0000-0000-0000-000000000000'''' OR EXISTS(SELECT 1 FROM dbo.PurchaseDocuments WHERE RequestToken=@Token)
       THROW 51211,''''Duplicate or invalid purchase request.'''',1;
 END;
 DECLARE @items TABLE(ProductId int NULL,Quantity decimal(28,9) NULL,Rate decimal(28,9) NULL,Discount decimal(28,9) NULL,TaxId int NULL);
 DECLARE @calculated TABLE(ProductId int NOT NULL PRIMARY KEY,UnitId int NOT NULL,ProductCode nvarchar(30),ProductName nvarchar(150),ArabicName nvarchar(150),UnitCode nvarchar(30),Quantity decimal(18,3),Rate decimal(18,3),Discount decimal(18,3),TaxId int NULL,TaxRate decimal(7,3),NetAmount decimal(18,3),TaxAmount decimal(18,3),Total decimal(18,3));
 IF @Operation=3
    INSERT @calculated SELECT ProductId,UnitId,ProductCode,ProductName,ArabicName,UnitCode,Quantity,Rate,Discount,TaxId,TaxRate,NetAmount,TaxAmount,Total FROM dbo.PurchaseLines WHERE DocumentId=@quoteId;
 ELSE
 BEGIN
    IF COALESCE(ISJSON(@Lines),0)<>1 THROW 51212,''''Invalid purchase lines.'''',1;
    INSERT @items SELECT ProductId,Quantity,Rate,Discount,TaxId FROM OPENJSON(@Lines)
       WITH(ProductId int ''''$.ProductId'''',Quantity decimal(28,9) ''''$.Quantity'''',Rate decimal(28,9) ''''$.Rate'''',Discount decimal(28,9) ''''$.Discount'''',TaxId int ''''$.TaxId'''');
    IF (SELECT COUNT(*) FROM @items) NOT BETWEEN 1 AND 100 OR EXISTS(SELECT ProductId FROM @items GROUP BY ProductId HAVING COUNT(*)>1)
       OR EXISTS(SELECT 1 FROM @items WHERE ProductId IS NULL OR Quantity IS NULL OR Rate IS NULL OR Discount IS NULL OR Quantity<=0 OR Rate<0 OR Discount<0 OR Quantity>999999999 OR Rate>999999999 OR Discount>999999999999 OR Quantity<>ROUND(Quantity,3) OR Rate<>ROUND(Rate,3) OR Discount<>ROUND(Discount,3))
       THROW 51212,''''Enter unique products and valid three-decimal quantities and amounts.'''',1;
    IF EXISTS(SELECT 1 FROM @items i LEFT JOIN dbo.Products p ON p.Id=i.ProductId AND p.Active=1 LEFT JOIN dbo.Lookups u ON u.Id=p.UnitId AND u.Kind=5 AND u.Active=1
       LEFT JOIN dbo.Lookups t ON t.Id=i.TaxId AND t.Kind=2 AND t.Active=1 AND t.Rate BETWEEN 0 AND 100
       WHERE p.Id IS NULL OR u.Id IS NULL OR (i.TaxId IS NOT NULL AND (@vat=0 OR t.Id IS NULL)))
       THROW 51208,''''Invalid product, unit or tax selection.'''',1;
    IF EXISTS(SELECT 1 FROM @items WHERE Discount>ROUND(CONVERT(decimal(18,3),Quantity)*CONVERT(decimal(18,3),Rate),3))
       THROW 51212,''''Discount exceeds line amount.'''',1;
    INSERT @calculated
    SELECT p.Id,p.UnitId,p.Code,p.Name,p.ArabicName,u.Code,i.Quantity,i.Rate,i.Discount,i.TaxId,COALESCE(t.Rate,0),n.Amount,v.Amount,n.Amount+v.Amount
    FROM @items i JOIN dbo.Products p ON p.Id=i.ProductId JOIN dbo.Lookups u ON u.Id=p.UnitId LEFT JOIN dbo.Lookups t ON t.Id=i.TaxId
    CROSS APPLY (SELECT CONVERT(decimal(18,3),ROUND(CONVERT(decimal(18,3),i.Quantity)*CONVERT(decimal(18,3),i.Rate),3)-i.Discount) Amount) n
    CROSS APPLY (SELECT CONVERT(decimal(18,3),ROUND(n.Amount*COALESCE(t.Rate,0)/100,3)) Amount) v;
 END;
 IF NOT EXISTS(SELECT 1 FROM @calculated) THROW 51212,''''Purchase lines missing.'''',1;
 IF (SELECT SUM(CONVERT(decimal(38,3),Total)) FROM @calculated)>999999999999999.999 THROW 51212,''''Document total exceeds supported range.'''',1;
 IF @Id=0
 BEGIN
    DECLARE @prefix nvarchar(16),@next int,@digits int,@number nvarchar(32),@text nvarchar(10);
    SELECT @prefix=Prefix,@next=NextNumber,@digits=Digits FROM dbo.DocumentSeries WITH(UPDLOCK) WHERE BranchId=@BranchId AND Kind=@Kind;
    IF @next IS NULL OR @next>=999999999 THROW 51213,''''Configure purchase document numbering.'''',1;
    SET @text=CONVERT(nvarchar(10),@next);
    SET @number=@prefix+REPLICATE(N''''0'''',CASE WHEN @digits>LEN(@text) THEN @digits-LEN(@text) ELSE 0 END)+@text;
    UPDATE dbo.DocumentSeries SET NextNumber=NextNumber+1 WHERE BranchId=@BranchId AND Kind=@Kind;
    INSERT dbo.PurchaseDocuments(BranchId,SupplierId,Kind,Number,Status,QuoteId,RequestToken,DocumentDate,ValidUntil,SupplierReference,PaymentTerms,Note,CreatedBy,CreatedUtc)
    VALUES(@BranchId,@SupplierId,@Kind,@number,0,@quoteId,@Token,@DocumentDate,@ValidUntil,@SupplierReference,@PaymentTerms,@Note,@UserId,SYSUTCDATETIME());
    SET @Id=CONVERT(int,SCOPE_IDENTITY());
 END
 ELSE
 BEGIN
    UPDATE dbo.PurchaseDocuments SET SupplierId=@SupplierId,DocumentDate=@DocumentDate,ValidUntil=@ValidUntil,SupplierReference=@SupplierReference,PaymentTerms=@PaymentTerms,Note=@Note,ModifiedBy=@UserId,ModifiedUtc=SYSUTCDATETIME() WHERE Id=@Id;
    DELETE dbo.PurchaseLines WHERE DocumentId=@Id;
 END;
 INSERT dbo.PurchaseLines(DocumentId,ProductId,UnitId,ProductCode,ProductName,ArabicName,UnitCode,Quantity,Rate,Discount,TaxId,TaxRate,NetAmount,TaxAmount,Total)
 SELECT @Id,ProductId,UnitId,ProductCode,ProductName,ArabicName,UnitCode,Quantity,Rate,Discount,TaxId,TaxRate,NetAmount,TaxAmount,Total FROM @calculated;
 COMMIT; SELECT @Id;
 END TRY
 BEGIN CATCH
 IF XACT_STATE()<>0 ROLLBACK;
 THROW;
 END CATCH;
END'');
EXEC(N''ALTER PROCEDURE dbo.PostStockVoucherCore
 @BranchId int, @DestinationId int=NULL, @Kind int, @UserId int,
 @Token uniqueidentifier, @Note nvarchar(250), @Lines nvarchar(max), @OriginalId int=NULL, @ReceiptId int=NULL, @VoucherId int OUTPUT, @ReturnId int=NULL, @SaleId int=NULL, @SalesReturnId int=NULL
AS
BEGIN
 SET NOCOUNT ON; SET XACT_ABORT ON;
 IF @@TRANCOUNT=0 THROW 51000,''''Stock core requires a caller transaction.'''',1;
 IF @Kind IS NULL OR @Kind NOT BETWEEN 1 AND 8 OR @Token IS NULL OR @Token=''''00000000-0000-0000-0000-000000000000''''
    OR NULLIF(LTRIM(RTRIM(@Note)),N'''''''') IS NULL THROW 51001,''''Invalid stock voucher.'''',1;

 DECLARE @lock int;
 EXEC @lock=sys.sp_getapplock @Resource=N''''GarageERP:StockPosting'''', @LockMode=''''Exclusive'''', @LockOwner=''''Transaction'''', @LockTimeout=10000;
 IF @lock<0 THROW 51002,''''Stock is busy. Retry.'''',1;
 DECLARE @negative bit;
 SELECT @negative=NegativeStock FROM dbo.ModuleSettings WHERE Id=1 AND Inventory=1 AND SpareParts=1;
 IF @negative IS NULL THROW 51003,''''Inventory is disabled.'''',1;
 IF NOT EXISTS(SELECT 1 FROM dbo.Users WHERE UserId=@UserId AND (LockoutEnd IS NULL OR LockoutEnd<=SYSUTCDATETIME()))
    THROW 51004,''''User is not active.'''',1;
 DECLARE @admin bit=0;
 IF EXISTS(SELECT 1 FROM dbo.Users ur JOIN dbo.Roles r ON r.RoleId=ur.RoleId WHERE ur.UserId=@UserId AND r.NormalizedName=N''''ADMIN'''') SET @admin=1;
 IF @SalesReturnId IS NOT NULL
 BEGIN
    IF @Kind<>2 OR @OriginalId IS NOT NULL OR @ReceiptId IS NOT NULL OR @ReturnId IS NOT NULL OR @SaleId IS NOT NULL OR @DestinationId IS NOT NULL
       OR NOT EXISTS(SELECT 1 FROM dbo.SalesReturns r JOIN dbo.SalesInvoices i ON i.Id=r.InvoiceId
       WHERE r.Id=@SalesReturnId AND r.BranchId=@BranchId AND r.UserId=@UserId AND r.RequestToken=@Token
       AND r.StockVoucherId IS NULL AND i.InventoryEnabled=1 AND i.StockVoucherId IS NOT NULL)
       THROW 51001,''''Invalid sales return source.'''',1;
    IF NOT EXISTS(SELECT 1 FROM dbo.ModuleSettings WHERE Id=1 AND Sales=1 AND SpareParts=1)
       THROW 51003,''''Sales is disabled.'''',1;
    IF @admin=0 AND EXISTS(SELECT p.Permission FROM (VALUES(N''''Sales.View''''),(N''''Sales.Post''''),(N''''Sales.Reverse'''')) p(Permission)
       WHERE NOT EXISTS(SELECT 1 FROM dbo.Users ur JOIN dbo.RolePermissions rp ON rp.RoleId=ur.RoleId
       WHERE ur.UserId=@UserId AND rp.ClaimType=N''''garage.permission'''' AND rp.ClaimValue=p.Permission))
       THROW 51004,''''Sales return permission denied.'''',1;
    IF EXISTS(SELECT 1 FROM dbo.SalesReturns r JOIN dbo.SalesLines l ON l.InvoiceId=r.InvoiceId
       JOIN dbo.Products p ON p.Id=l.ProductId WHERE r.Id=@SalesReturnId AND l.UnitId<>p.UnitId)
       THROW 51009,''''Return unit differs from original stock unit.'''',1;
    SET @Lines=(SELECT l.ProductId,l.Quantity FROM dbo.SalesReturns r JOIN dbo.SalesLines l ON l.InvoiceId=r.InvoiceId
       WHERE r.Id=@SalesReturnId FOR JSON PATH);
 END
 ELSE IF @SaleId IS NOT NULL
 BEGIN
    IF @Kind<>3 OR @OriginalId IS NOT NULL OR @ReceiptId IS NOT NULL OR @ReturnId IS NOT NULL OR @DestinationId IS NOT NULL
       OR NOT EXISTS(SELECT 1 FROM dbo.SalesInvoices WHERE Id=@SaleId AND BranchId=@BranchId AND UserId=@UserId
       AND RequestToken=@Token AND StockVoucherId IS NULL AND InventoryEnabled=1)
       THROW 51001,''''Invalid sales source.'''',1;
    IF NOT EXISTS(SELECT 1 FROM dbo.ModuleSettings WHERE Id=1 AND Sales=1 AND SpareParts=1)
       THROW 51003,''''Sales is disabled.'''',1;
    IF @admin=0 AND EXISTS(SELECT p.Permission FROM (VALUES(N''''Sales.View''''),(N''''Sales.Add''''),(N''''Sales.Post'''')) p(Permission)
       WHERE NOT EXISTS(SELECT 1 FROM dbo.Users ur JOIN dbo.RolePermissions rp ON rp.RoleId=ur.RoleId
       WHERE ur.UserId=@UserId AND rp.ClaimType=N''''garage.permission'''' AND rp.ClaimValue=p.Permission))
       THROW 51004,''''Sales permission denied.'''',1;
    SET @Lines=(SELECT ProductId,Quantity FROM dbo.SalesLines WHERE InvoiceId=@SaleId FOR JSON PATH);
 END
 ELSE IF @ReturnId IS NOT NULL
 BEGIN
    IF @Kind<>8 OR @ReceiptId IS NOT NULL OR @DestinationId IS NOT NULL OR NOT EXISTS(
       SELECT 1 FROM dbo.PurchaseReturns r JOIN dbo.PurchaseInvoices i ON i.Id=r.InvoiceId
       JOIN dbo.PurchaseReceipts gr ON gr.Id=i.ReceiptId
       WHERE r.Id=@ReturnId AND r.BranchId=@BranchId AND r.UserId=@UserId AND r.RequestToken=@Token
       AND r.StockVoucherId IS NULL AND gr.InventoryEnabled=1 AND gr.StockVoucherId=@OriginalId)
       THROW 51001,''''Invalid purchase return source.'''',1;
    IF NOT EXISTS(SELECT 1 FROM dbo.ModuleSettings WHERE Id=1 AND Purchase=1) THROW 51003,''''Purchase is disabled.'''',1;
    IF @admin=0 AND EXISTS(SELECT required.Permission FROM (VALUES(N''''Purchase.View''''),(N''''Purchase.Post''''),(N''''Purchase.Reverse'''')) required(Permission)
       WHERE NOT EXISTS(SELECT 1 FROM dbo.Users ur JOIN dbo.RolePermissions rp ON rp.RoleId=ur.RoleId WHERE ur.UserId=@UserId AND rp.ClaimType=N''''garage.permission'''' AND rp.ClaimValue=required.Permission))
       THROW 51004,''''Purchase return permission denied.'''',1;
 END
 ELSE IF @ReceiptId IS NOT NULL
 BEGIN
    IF @Kind<>2 OR @OriginalId IS NOT NULL OR @DestinationId IS NOT NULL OR NOT EXISTS(
       SELECT 1 FROM dbo.PurchaseReceipts WHERE Id=@ReceiptId AND BranchId=@BranchId AND UserId=@UserId AND RequestToken=@Token AND InventoryEnabled=1 AND StockVoucherId IS NULL)
       THROW 51001,''''Invalid receipt source.'''',1;
    IF NOT EXISTS(SELECT 1 FROM dbo.ModuleSettings WHERE Id=1 AND Purchase=1) THROW 51003,''''Purchase is disabled.'''',1;
    IF @admin=0 AND EXISTS(SELECT required.Permission FROM (VALUES(N''''Purchase.View''''),(N''''Purchase.Receive'''')) required(Permission)
       WHERE NOT EXISTS(SELECT 1 FROM dbo.Users ur JOIN dbo.RolePermissions rp ON rp.RoleId=ur.RoleId WHERE ur.UserId=@UserId AND rp.ClaimType=N''''garage.permission'''' AND rp.ClaimValue=required.Permission))
       THROW 51004,''''Purchase receipt permission denied.'''',1;
    SET @Lines=(SELECT l.ProductId,rl.Quantity FROM dbo.PurchaseReceiptLines rl JOIN dbo.PurchaseLines l ON l.Id=rl.OrderLineId WHERE rl.ReceiptId=@ReceiptId FOR JSON PATH);
 END
 ELSE IF @admin=0 AND EXISTS(SELECT required.Permission FROM (VALUES(N''''Inventory.View''''),(N''''Inventory.Post''''),(CASE WHEN @Kind=8 THEN N''''Inventory.Reverse'''' ELSE N''''Inventory.Add'''' END)) required(Permission)
 WHERE NOT EXISTS(SELECT 1 FROM dbo.Users ur JOIN dbo.RolePermissions rp ON rp.RoleId=ur.RoleId WHERE ur.UserId=@UserId AND rp.ClaimType=N''''garage.permission'''' AND rp.ClaimValue=required.Permission))
    THROW 51004,''''Stock permission denied.'''',1;
 IF EXISTS(SELECT 1 FROM dbo.StockVouchers WHERE RequestToken=@Token) THROW 51005,''''This request was already posted. Check history.'''',1;
 DECLARE @delta TABLE(BranchId int NOT NULL, ProductId int NOT NULL, UnitId int NOT NULL, Quantity decimal(18,3) NOT NULL, PRIMARY KEY(BranchId,ProductId));
 IF @Kind=8
 BEGIN
   SET @DestinationId=NULL;
   IF NOT EXISTS(SELECT 1 FROM dbo.StockVouchers WHERE Id=@OriginalId AND BranchId=@BranchId AND Kind<>8) OR EXISTS(SELECT 1 FROM dbo.StockVouchers WHERE OriginalId=@OriginalId) OR (@ReturnId IS NULL AND EXISTS(SELECT 1 FROM dbo.PurchaseReceipts WHERE StockVoucherId=@OriginalId)) OR EXISTS(SELECT 1 FROM dbo.SalesInvoices WHERE StockVoucherId=@OriginalId) OR EXISTS(SELECT 1 FROM dbo.SalesReturns WHERE StockVoucherId=@OriginalId)
      THROW 51006,''''Voucher cannot be reversed.'''',1;
   SELECT @DestinationId=DestinationId FROM dbo.StockVouchers WHERE Id=@OriginalId;
   INSERT @delta SELECT BranchId,ProductId,UnitId,-Quantity FROM dbo.StockMovements WHERE VoucherId=@OriginalId;
 END
 ELSE
 BEGIN
   IF @OriginalId IS NOT NULL OR (@Kind=7 AND (@DestinationId IS NULL OR @DestinationId=@BranchId)) OR (@Kind<>7 AND @DestinationId IS NOT NULL)
      THROW 51001,''''Invalid stock voucher.'''',1;
   IF COALESCE(ISJSON(@Lines),0)<>1 THROW 51001,''''Invalid stock voucher.'''',1;
   DECLARE @items TABLE(ProductId int NULL, Quantity decimal(38,10) NULL);
   INSERT @items SELECT ProductId,Quantity FROM OPENJSON(@Lines) WITH(ProductId int ''''$.ProductId'''', Quantity decimal(38,10) ''''$.Quantity'''');
   IF (SELECT COUNT(*) FROM @items) NOT BETWEEN 1 AND 100 OR EXISTS(SELECT 1 FROM @items WHERE ProductId IS NULL OR Quantity IS NULL OR Quantity<=0 OR Quantity>999999999999999.999 OR Quantity<>ROUND(Quantity,3)) OR EXISTS(SELECT ProductId FROM @items GROUP BY ProductId HAVING COUNT(*)>1)
      THROW 51007,''''Enter unique active products and positive quantities with up to three decimals.'''',1;
   IF EXISTS(SELECT 1 FROM @items i LEFT JOIN dbo.Products p ON p.Id=i.ProductId AND (p.Active=1 OR @SalesReturnId IS NOT NULL) WHERE p.Id IS NULL)
      THROW 51007,''''Enter unique active products and positive quantities with up to three decimals.'''',1;
   IF @Kind=1 AND EXISTS(SELECT 1 FROM @items i JOIN dbo.StockBalances b ON b.ProductId=i.ProductId AND b.BranchId=@BranchId)
      THROW 51008,''''Opening stock is allowed before the first stock movement only.'''',1;
   INSERT @delta SELECT @BranchId,p.Id,p.UnitId,CONVERT(decimal(18,3),CASE WHEN @Kind IN(3,5,6,7) THEN -i.Quantity ELSE i.Quantity END)
      FROM @items i JOIN dbo.Products p ON p.Id=i.ProductId;
   IF @Kind=7 INSERT @delta SELECT @DestinationId,ProductId,UnitId,-Quantity FROM @delta WHERE BranchId=@BranchId;
 END;
 IF NOT EXISTS(SELECT 1 FROM @delta) THROW 51001,''''Invalid stock voucher.'''',1;
 IF EXISTS(SELECT 1 FROM @delta d LEFT JOIN dbo.Branches b ON b.Id=d.BranchId AND b.Active=1 WHERE b.Id IS NULL OR (@admin=0 AND NOT EXISTS(SELECT 1 FROM dbo.UserBranches ub WHERE ub.UserId=@UserId AND ub.BranchId=d.BranchId)))
    THROW 51004,''''Branch access denied.'''',1;
 IF EXISTS(SELECT 1 FROM @delta d JOIN dbo.StockBalances b ON b.ProductId=d.ProductId WHERE b.UnitId<>d.UnitId)
    THROW 51009,''''Product unit does not match existing stock.'''',1;
 IF @negative=0 AND EXISTS(SELECT 1 FROM @delta d LEFT JOIN dbo.StockBalances b ON b.BranchId=d.BranchId AND b.ProductId=d.ProductId WHERE COALESCE(b.Quantity,0)+d.Quantity<0)
    THROW 51010,''''Insufficient available stock.'''',1;
 DECLARE @prefix nvarchar(16),@next int,@digits int,@number nvarchar(32),@text nvarchar(10);
 SELECT @prefix=Prefix,@next=NextNumber,@digits=Digits FROM dbo.DocumentSeries WITH(UPDLOCK) WHERE BranchId=@BranchId AND Kind=0;
 IF @next IS NULL OR @next>=999999999 THROW 51011,''''Configure available stock document numbering.'''',1;
 SET @text=CONVERT(nvarchar(10),@next);
 SET @number=@prefix+REPLICATE(N''''0'''',CASE WHEN @digits>LEN(@text) THEN @digits-LEN(@text) ELSE 0 END)+@text;
 UPDATE dbo.DocumentSeries SET NextNumber=NextNumber+1 WHERE BranchId=@BranchId AND Kind=0;
 INSERT dbo.StockVouchers(BranchId,DestinationId,Kind,Number,RequestToken,OriginalId,Note,UserId,PostedUtc)
 VALUES(@BranchId,@DestinationId,@Kind,@number,@Token,@OriginalId,@Note,@UserId,SYSUTCDATETIME());
 DECLARE @id int=CONVERT(int,SCOPE_IDENTITY());
 UPDATE b SET Quantity=b.Quantity+d.Quantity FROM dbo.StockBalances b JOIN @delta d ON d.BranchId=b.BranchId AND d.ProductId=b.ProductId;
 INSERT dbo.StockBalances(BranchId,ProductId,UnitId,Quantity)
 SELECT d.BranchId,d.ProductId,d.UnitId,d.Quantity FROM @delta d WHERE NOT EXISTS(SELECT 1 FROM dbo.StockBalances b WHERE b.BranchId=d.BranchId AND b.ProductId=d.ProductId);
 INSERT dbo.StockMovements(VoucherId,BranchId,ProductId,UnitId,Quantity) SELECT @id,BranchId,ProductId,UnitId,Quantity FROM @delta;
 SET @VoucherId=@id;
END'');
EXEC(N''ALTER PROCEDURE dbo.PostPurchaseReceipt
 @BranchId int,@UserId int,@OrderId int,@Token uniqueidentifier,@SupplierReference nvarchar(100)=NULL,@Note nvarchar(250)=NULL,@Lines nvarchar(max)
AS
BEGIN
 SET NOCOUNT ON; SET XACT_ABORT ON;
 IF @@TRANCOUNT<>0 THROW 51300,''''Receipt requires its own transaction.'''',1;
 IF @Token IS NULL OR @Token=''''00000000-0000-0000-0000-000000000000'''' OR COALESCE(ISJSON(@Lines),0)<>1 THROW 51301,''''Invalid receipt request.'''',1;
 SET TRANSACTION ISOLATION LEVEL SERIALIZABLE;
 BEGIN TRY
 BEGIN TRANSACTION;
 -- Global order for integrated receipt: stock lock before purchasing lock.
 DECLARE @lock int;
 EXEC @lock=sys.sp_getapplock @Resource=N''''GarageERP:StockPosting'''',@LockMode=''''Exclusive'''',@LockOwner=''''Transaction'''',@LockTimeout=10000;
 IF @lock<0 THROW 51302,''''Stock is busy. Retry.'''',1;
 EXEC @lock=sys.sp_getapplock @Resource=N''''GarageERP:PurchaseDocuments'''',@LockMode=''''Exclusive'''',@LockOwner=''''Transaction'''',@LockTimeout=10000;
 IF @lock<0 THROW 51302,''''Purchase is busy. Retry.'''',1;
 DECLARE @inventory bit;
 SELECT @inventory=Inventory FROM dbo.ModuleSettings WHERE Id=1 AND SpareParts=1 AND Purchase=1;
 IF @inventory IS NULL THROW 51303,''''Purchase is disabled.'''',1;
 IF NOT EXISTS(SELECT 1 FROM dbo.Users WHERE UserId=@UserId AND (LockoutEnd IS NULL OR LockoutEnd<=SYSUTCDATETIME()))
    THROW 51304,''''User or branch access denied.'''',1;
 DECLARE @admin bit=0;
 IF EXISTS(SELECT 1 FROM dbo.Users ur JOIN dbo.Roles r ON r.RoleId=ur.RoleId WHERE ur.UserId=@UserId AND r.NormalizedName=N''''ADMIN'''') SET @admin=1;
 IF @admin=0 AND EXISTS(SELECT p.Permission FROM (VALUES(N''''Purchase.View''''),(N''''Purchase.Receive'''')) p(Permission)
    WHERE NOT EXISTS(SELECT 1 FROM dbo.Users ur JOIN dbo.RolePermissions rp ON rp.RoleId=ur.RoleId WHERE ur.UserId=@UserId AND rp.ClaimType=N''''garage.permission'''' AND rp.ClaimValue=p.Permission))
    THROW 51304,''''Receipt permission denied.'''',1;
 IF NOT EXISTS(SELECT 1 FROM dbo.Branches b WHERE b.Id=@BranchId AND b.Active=1 AND (@admin=1 OR EXISTS(SELECT 1 FROM dbo.UserBranches ub WHERE ub.UserId=@UserId AND ub.BranchId=b.Id)))
    THROW 51304,''''Branch access denied.'''',1;
 IF EXISTS(SELECT 1 FROM dbo.PurchaseReceipts WHERE RequestToken=@Token) THROW 51305,''''Already received. Check receipt history.'''',1;
 IF NOT EXISTS(SELECT 1 FROM dbo.PurchaseDocuments d JOIN dbo.Suppliers s ON s.Id=d.SupplierId WHERE d.Id=@OrderId AND d.BranchId=@BranchId AND d.Kind=2 AND d.Status=1 AND s.Active=1)
    THROW 51306,''''Select an approved purchase order with active supplier in this branch.'''',1;
 DECLARE @items TABLE(OrderLineId int NULL,Quantity decimal(28,9) NULL);
 INSERT @items SELECT OrderLineId,Quantity FROM OPENJSON(@Lines) WITH(OrderLineId int ''''$.OrderLineId'''',Quantity decimal(28,9) ''''$.Quantity'''');
 IF (SELECT COUNT(*) FROM @items) NOT BETWEEN 1 AND 100 OR EXISTS(SELECT OrderLineId FROM @items GROUP BY OrderLineId HAVING COUNT(*)>1)
    OR EXISTS(SELECT 1 FROM @items WHERE OrderLineId IS NULL OR Quantity IS NULL OR Quantity<=0 OR Quantity>999999999 OR Quantity<>ROUND(Quantity,3))
    THROW 51307,''''Enter unique order lines and positive quantities with three decimals.'''',1;
 IF EXISTS(SELECT 1 FROM @items i LEFT JOIN dbo.PurchaseLines l ON l.Id=i.OrderLineId AND l.DocumentId=@OrderId
    LEFT JOIN dbo.Products p ON p.Id=l.ProductId AND p.Active=1 AND p.UnitId=l.UnitId
    LEFT JOIN dbo.Lookups u ON u.Id=l.UnitId AND u.Kind=5 AND u.Active=1
    WHERE l.Id IS NULL OR p.Id IS NULL OR u.Id IS NULL)
    THROW 51307,''''Invalid order product or changed unit.'''',1;
 IF EXISTS(SELECT 1 FROM @items i JOIN dbo.PurchaseLines l ON l.Id=i.OrderLineId
    WHERE i.Quantity>l.Quantity-COALESCE((SELECT CONVERT(decimal(18,3),SUM(r.Quantity)) FROM dbo.PurchaseReceiptLines r WHERE r.OrderLineId=l.Id),0))
    THROW 51308,''''Receipt exceeds outstanding order quantity.'''',1;
 DECLARE @prefix nvarchar(16),@next int,@digits int,@number nvarchar(32),@text nvarchar(10);
 SELECT @prefix=Prefix,@next=NextNumber,@digits=Digits FROM dbo.DocumentSeries WITH(UPDLOCK) WHERE BranchId=@BranchId AND Kind=3;
 IF @next IS NULL OR @next>=999999999 THROW 51309,''''Configure receipt numbering.'''',1;
 SET @text=CONVERT(nvarchar(10),@next);
 SET @number=@prefix+REPLICATE(N''''0'''',CASE WHEN @digits>LEN(@text) THEN @digits-LEN(@text) ELSE 0 END)+@text;
 UPDATE dbo.DocumentSeries SET NextNumber=NextNumber+1 WHERE BranchId=@BranchId AND Kind=3;
 INSERT dbo.PurchaseReceipts(BranchId,OrderId,Number,RequestToken,SupplierReference,Note,InventoryEnabled,UserId,PostedUtc)
 VALUES(@BranchId,@OrderId,@number,@Token,@SupplierReference,@Note,@inventory,@UserId,SYSUTCDATETIME());
 DECLARE @id int=CONVERT(int,SCOPE_IDENTITY()),@stock int,@stockNote nvarchar(250)=N''''GRN ''''+@number;
 INSERT dbo.PurchaseReceiptLines(ReceiptId,OrderLineId,Quantity)
 SELECT @id,OrderLineId,Quantity FROM @items;
 IF @inventory=1
 BEGIN
    EXEC dbo.PostStockVoucherCore @BranchId=@BranchId,@Kind=2,@UserId=@UserId,@Token=@Token,@Note=@stockNote,@Lines=NULL,@ReceiptId=@id,@VoucherId=@stock OUTPUT;
    IF @stock IS NULL THROW 51310,''''Stock receipt did not post.'''',1;
    UPDATE dbo.PurchaseReceipts SET StockVoucherId=@stock WHERE Id=@id;
 END;
 COMMIT;
 SELECT @id;
 END TRY
 BEGIN CATCH
 IF XACT_STATE()<>0 ROLLBACK;
 THROW;
 END CATCH;
END'');
EXEC(N''ALTER PROCEDURE dbo.PostPurchaseInvoice
 @BranchId int,@UserId int,@ReceiptId int,@Token uniqueidentifier,@SupplierReference nvarchar(100),
 @InvoiceDate date,@DueDate date=NULL,@ConfirmedTotal decimal(28,9)
AS
BEGIN
 SET NOCOUNT ON; SET XACT_ABORT ON;
 IF @@TRANCOUNT<>0 THROW 51400,''''Invoice requires its own transaction.'''',1;
 SET @SupplierReference=LTRIM(RTRIM(@SupplierReference));
 IF @Token IS NULL OR @Token=''''00000000-0000-0000-0000-000000000000'''' OR NULLIF(@SupplierReference,N'''''''') IS NULL OR @InvoiceDate IS NULL
 OR @InvoiceDate<''''19000101'''' OR @InvoiceDate>CONVERT(date,DATEADD(hour,3,SYSUTCDATETIME())) OR (@DueDate IS NOT NULL AND @DueDate<@InvoiceDate)
 OR @ConfirmedTotal IS NULL OR @ConfirmedTotal<0 OR @ConfirmedTotal>999999999999999.999 OR @ConfirmedTotal<>ROUND(@ConfirmedTotal,3)
 THROW 51401,''''Check supplier invoice reference, date and total.'''',1;
 SET TRANSACTION ISOLATION LEVEL SERIALIZABLE;
 BEGIN TRY
 BEGIN TRANSACTION;
 DECLARE @lock int;
 EXEC @lock=sys.sp_getapplock @Resource=N''''GarageERP:PurchaseDocuments'''',@LockMode=''''Exclusive'''',@LockOwner=''''Transaction'''',@LockTimeout=10000;
 IF @lock<0 THROW 51402,''''Purchase is busy. Retry.'''',1;
 DECLARE @vat bit;
 SELECT @vat=Vat FROM dbo.ModuleSettings WHERE Id=1 AND SpareParts=1 AND Purchase=1;
 IF @vat IS NULL THROW 51403,''''Purchase is disabled.'''',1;
 DECLARE @admin bit=0;
 IF EXISTS(SELECT 1 FROM dbo.Users ur JOIN dbo.Roles r ON r.RoleId=ur.RoleId WHERE ur.UserId=@UserId AND r.NormalizedName=N''''ADMIN'''') SET @admin=1;
 IF NOT EXISTS(SELECT 1 FROM dbo.Users WHERE UserId=@UserId AND (LockoutEnd IS NULL OR LockoutEnd<=SYSUTCDATETIME()))
 OR NOT EXISTS(SELECT 1 FROM dbo.Branches b WHERE b.Id=@BranchId AND b.Active=1 AND (@admin=1 OR EXISTS(SELECT 1 FROM dbo.UserBranches ub WHERE ub.UserId=@UserId AND ub.BranchId=b.Id)))
 OR (@admin=0 AND EXISTS(SELECT p.Permission FROM (VALUES(N''''Purchase.View''''),(N''''Purchase.Post'''')) p(Permission)
 WHERE NOT EXISTS(SELECT 1 FROM dbo.Users ur JOIN dbo.RolePermissions rp ON rp.RoleId=ur.RoleId WHERE ur.UserId=@UserId AND rp.ClaimType=N''''garage.permission'''' AND rp.ClaimValue=p.Permission)))
 THROW 51404,''''User, branch or invoice permission denied.'''',1;
 DECLARE @supplier int;
 SELECT @supplier=d.SupplierId FROM dbo.PurchaseReceipts r JOIN dbo.PurchaseDocuments d ON d.Id=r.OrderId
 JOIN dbo.Suppliers s ON s.Id=d.SupplierId AND s.Active=1 WHERE r.Id=@ReceiptId AND r.BranchId=@BranchId AND d.BranchId=@BranchId AND d.Kind=2 AND d.Status=1;
 IF @supplier IS NULL THROW 51405,''''Select a posted receipt for an active supplier in this branch.'''',1;
 IF EXISTS(SELECT 1 FROM dbo.PurchaseInvoices WHERE ReceiptId=@ReceiptId OR RequestToken=@Token OR (SupplierId=@supplier AND SupplierReference=@SupplierReference))
 THROW 51406,''''Receipt or supplier invoice already posted.'''',1;
 IF @vat=0 AND EXISTS(SELECT 1 FROM dbo.PurchaseReceiptLines r JOIN dbo.PurchaseLines l ON l.Id=r.OrderLineId WHERE r.ReceiptId=@ReceiptId AND l.TaxId IS NOT NULL)
 THROW 51407,''''VAT is disabled. Review the approved purchase.'''',1;
 DECLARE @amounts TABLE(OrderLineId int PRIMARY KEY,NetAmount decimal(18,3),TaxAmount decimal(18,3));
 INSERT @amounts SELECT OrderLineId,NetAmount,TaxAmount FROM dbo.PurchaseInvoiceAmounts(@ReceiptId);
 DECLARE @total decimal(18,3)=(SELECT SUM(NetAmount+TaxAmount) FROM @amounts);
 IF @total IS NULL OR @total<>@ConfirmedTotal THROW 51408,''''Supplier invoice total does not match approved receipt allocation.'''',1;
 DECLARE @prefix nvarchar(16),@next int,@digits int,@number nvarchar(32),@text nvarchar(10);
 SELECT @prefix=Prefix,@next=NextNumber,@digits=Digits FROM dbo.DocumentSeries WITH(UPDLOCK) WHERE BranchId=@BranchId AND Kind=4;
 IF @next IS NULL OR @next>=999999999 THROW 51409,''''Configure invoice numbering.'''',1;
 SET @text=CONVERT(nvarchar(10),@next);
 SET @number=@prefix+REPLICATE(N''''0'''',CASE WHEN @digits>LEN(@text) THEN @digits-LEN(@text) ELSE 0 END)+@text;
 UPDATE dbo.DocumentSeries SET NextNumber=NextNumber+1 WHERE BranchId=@BranchId AND Kind=4;
 INSERT dbo.PurchaseInvoices(ReceiptId,BranchId,SupplierId,Number,SupplierReference,InvoiceDate,DueDate,RequestToken,UserId,PostedUtc)
 VALUES(@ReceiptId,@BranchId,@supplier,@number,@SupplierReference,@InvoiceDate,@DueDate,@Token,@UserId,SYSUTCDATETIME());
 DECLARE @id int=CONVERT(int,SCOPE_IDENTITY());
 INSERT dbo.PurchaseInvoiceLines(InvoiceId,OrderLineId,NetAmount,TaxAmount) SELECT @id,OrderLineId,NetAmount,TaxAmount FROM @amounts;
 COMMIT; SELECT @id;
 END TRY
 BEGIN CATCH
 IF XACT_STATE()<>0 ROLLBACK;
 THROW;
 END CATCH;
END'');
EXEC(N''ALTER PROCEDURE dbo.PostSupplierPayment
 @BranchId int,@UserId int,@InvoiceId int,@Token uniqueidentifier,@PaymentTypeId int,@Amount decimal(28,9),@Reference nvarchar(100)=NULL,@OriginalId int=NULL
AS
BEGIN
 SET NOCOUNT ON; SET XACT_ABORT ON;
 IF @@TRANCOUNT<>0 THROW 51400,''''Payment requires its own transaction.'''',1;
 IF @Token IS NULL OR @Token=''''00000000-0000-0000-0000-000000000000'''' OR (@OriginalId IS NULL AND (@Amount IS NULL OR @Amount<=0 OR @Amount>999999999999999.999 OR @Amount<>ROUND(@Amount,3)))
 OR (@OriginalId IS NOT NULL AND (@OriginalId<=0 OR NULLIF(LTRIM(RTRIM(@Reference)),N'''''''') IS NULL))
 THROW 51401,''''Enter a positive three-decimal payment.'''',1;
 SET TRANSACTION ISOLATION LEVEL SERIALIZABLE;
 BEGIN TRY
 BEGIN TRANSACTION;
 DECLARE @lock int;
 EXEC @lock=sys.sp_getapplock @Resource=N''''GarageERP:PurchaseDocuments'''',@LockMode=''''Exclusive'''',@LockOwner=''''Transaction'''',@LockTimeout=10000;
 IF @lock<0 THROW 51402,''''Purchase is busy. Retry.'''',1;
 IF NOT EXISTS(SELECT 1 FROM dbo.ModuleSettings WHERE Id=1 AND SpareParts=1 AND Purchase=1 AND Accounting=1)
 THROW 51403,''''Supplier accounting is disabled.'''',1;
 DECLARE @admin bit=0;
 IF EXISTS(SELECT 1 FROM dbo.Users ur JOIN dbo.Roles r ON r.RoleId=ur.RoleId WHERE ur.UserId=@UserId AND r.NormalizedName=N''''ADMIN'''') SET @admin=1;
 IF NOT EXISTS(SELECT 1 FROM dbo.Users WHERE UserId=@UserId AND (LockoutEnd IS NULL OR LockoutEnd<=SYSUTCDATETIME()))
 OR NOT EXISTS(SELECT 1 FROM dbo.Branches b WHERE b.Id=@BranchId AND b.Active=1 AND (@admin=1 OR EXISTS(SELECT 1 FROM dbo.UserBranches ub WHERE ub.UserId=@UserId AND ub.BranchId=b.Id)))
 OR (@admin=0 AND EXISTS(SELECT p.Permission FROM (VALUES(N''''SupplierAccounts.View''''),(N''''SupplierAccounts.Post''''),(CASE WHEN @OriginalId IS NULL THEN N''''SupplierAccounts.Post'''' ELSE N''''SupplierAccounts.Reverse'''' END)) p(Permission)
 WHERE NOT EXISTS(SELECT 1 FROM dbo.Users ur JOIN dbo.RolePermissions rp ON rp.RoleId=ur.RoleId WHERE ur.UserId=@UserId AND rp.ClaimType=N''''garage.permission'''' AND rp.ClaimValue=p.Permission)))
 THROW 51404,''''User, branch or payment permission denied.'''',1;
 IF @OriginalId IS NOT NULL
 BEGIN
    SET @InvoiceId=NULL;
    SELECT @InvoiceId=InvoiceId,@PaymentTypeId=PaymentTypeId,@Amount=Amount
    FROM dbo.SupplierPayments WHERE Id=@OriginalId AND BranchId=@BranchId AND OriginalId IS NULL;
    IF @InvoiceId IS NULL OR EXISTS(SELECT 1 FROM dbo.SupplierPayments WHERE OriginalId=@OriginalId)
       THROW 51411,''''Payment cannot be reversed.'''',1;
 END;
 IF NOT EXISTS(SELECT 1 FROM dbo.PurchaseInvoices WHERE Id=@InvoiceId AND BranchId=@BranchId)
 THROW 51405,''''Invoice not found in this branch.'''',1;
 IF EXISTS(SELECT 1 FROM dbo.PurchaseReturns WHERE InvoiceId=@InvoiceId) THROW 51412,''''Returned invoice cannot be paid.'''',1;
 IF EXISTS(SELECT 1 FROM dbo.SupplierPayments WHERE RequestToken=@Token) THROW 51406,''''Payment already posted.'''',1;
 IF @OriginalId IS NULL AND NOT EXISTS(SELECT 1 FROM dbo.Lookups WHERE Id=@PaymentTypeId AND Kind=1 AND Active=1 AND Code<>N''''CREDIT'''')
 THROW 51407,''''Select an active non-credit payment type.'''',1;
 DECLARE @total decimal(18,3)=(SELECT SUM(NetAmount+TaxAmount) FROM dbo.PurchaseInvoiceLines WHERE InvoiceId=@InvoiceId),
 @paid decimal(18,3)=(SELECT COALESCE(SUM(CASE WHEN OriginalId IS NULL THEN Amount ELSE -Amount END),0) FROM dbo.SupplierPayments WHERE InvoiceId=@InvoiceId);
 IF @total IS NULL OR (@OriginalId IS NULL AND @Amount>@total-@paid) OR (@OriginalId IS NOT NULL AND @Amount>@paid) THROW 51408,''''Payment exceeds outstanding invoice amount.'''',1;
 DECLARE @prefix nvarchar(16),@next int,@digits int,@number nvarchar(32),@text nvarchar(10);
 SELECT @prefix=Prefix,@next=NextNumber,@digits=Digits FROM dbo.DocumentSeries WITH(UPDLOCK) WHERE BranchId=@BranchId AND Kind=10;
 IF @next IS NULL OR @next>=999999999 THROW 51409,''''Configure payment numbering.'''',1;
 SET @text=CONVERT(nvarchar(10),@next);
 SET @number=@prefix+REPLICATE(N''''0'''',CASE WHEN @digits>LEN(@text) THEN @digits-LEN(@text) ELSE 0 END)+@text;
 UPDATE dbo.DocumentSeries SET NextNumber=NextNumber+1 WHERE BranchId=@BranchId AND Kind=10;
 INSERT dbo.SupplierPayments(InvoiceId,BranchId,Number,PaymentTypeId,Amount,Reference,RequestToken,UserId,PostedUtc,OriginalId)
 VALUES(@InvoiceId,@BranchId,@number,@PaymentTypeId,@Amount,NULLIF(LTRIM(RTRIM(@Reference)),N''''''''),@Token,@UserId,SYSUTCDATETIME(),@OriginalId);
 DECLARE @id int=CONVERT(int,SCOPE_IDENTITY());
 COMMIT; SELECT @id;
 END TRY
 BEGIN CATCH
 IF XACT_STATE()<>0 ROLLBACK;
 THROW;
 END CATCH;
END'');
EXEC(N''ALTER PROCEDURE dbo.PostPurchaseReturn
 @BranchId int,@UserId int,@InvoiceId int,@Token uniqueidentifier,@Note nvarchar(250)
AS
BEGIN
 SET NOCOUNT ON; SET XACT_ABORT ON;
 IF @@TRANCOUNT<>0 THROW 51500,''''Return requires its own transaction.'''',1;
 IF @Token IS NULL OR @Token=''''00000000-0000-0000-0000-000000000000'''' OR NULLIF(LTRIM(RTRIM(@Note)),N'''''''') IS NULL
 THROW 51501,''''Return reason required.'''',1;
 SET TRANSACTION ISOLATION LEVEL SERIALIZABLE;
 BEGIN TRY
 BEGIN TRANSACTION;
 DECLARE @lock int;
 EXEC @lock=sys.sp_getapplock @Resource=N''''GarageERP:StockPosting'''',@LockMode=''''Exclusive'''',@LockOwner=''''Transaction'''',@LockTimeout=10000;
 IF @lock<0 THROW 51502,''''Stock is busy. Retry.'''',1;
 EXEC @lock=sys.sp_getapplock @Resource=N''''GarageERP:PurchaseDocuments'''',@LockMode=''''Exclusive'''',@LockOwner=''''Transaction'''',@LockTimeout=10000;
 IF @lock<0 THROW 51502,''''Purchase is busy. Retry.'''',1;
 DECLARE @inventory bit;
 SELECT @inventory=Inventory FROM dbo.ModuleSettings WHERE Id=1 AND SpareParts=1 AND Purchase=1;
 IF @inventory IS NULL THROW 51503,''''Purchase is disabled.'''',1;
 DECLARE @admin bit=0;
 IF EXISTS(SELECT 1 FROM dbo.Users ur JOIN dbo.Roles r ON r.RoleId=ur.RoleId WHERE ur.UserId=@UserId AND r.NormalizedName=N''''ADMIN'''') SET @admin=1;
 IF NOT EXISTS(SELECT 1 FROM dbo.Users WHERE UserId=@UserId AND (LockoutEnd IS NULL OR LockoutEnd<=SYSUTCDATETIME()))
 OR NOT EXISTS(SELECT 1 FROM dbo.Branches b WHERE b.Id=@BranchId AND b.Active=1 AND (@admin=1 OR EXISTS(SELECT 1 FROM dbo.UserBranches ub WHERE ub.UserId=@UserId AND ub.BranchId=b.Id)))
 OR (@admin=0 AND EXISTS(SELECT p.Permission FROM (VALUES(N''''Purchase.View''''),(N''''Purchase.Post''''),(N''''Purchase.Reverse'''')) p(Permission)
 WHERE NOT EXISTS(SELECT 1 FROM dbo.Users ur JOIN dbo.RolePermissions rp ON rp.RoleId=ur.RoleId WHERE ur.UserId=@UserId AND rp.ClaimType=N''''garage.permission'''' AND rp.ClaimValue=p.Permission)))
 THROW 51504,''''User, branch or return permission denied.'''',1;
 DECLARE @originalStock int,@hadInventory bit;
 SELECT @originalStock=r.StockVoucherId,@hadInventory=r.InventoryEnabled
 FROM dbo.PurchaseInvoices i JOIN dbo.PurchaseReceipts r ON r.Id=i.ReceiptId
 WHERE i.Id=@InvoiceId AND i.BranchId=@BranchId AND r.BranchId=@BranchId;
 IF @hadInventory IS NULL THROW 51505,''''Invoice not found in this branch.'''',1;
 IF EXISTS(SELECT 1 FROM dbo.PurchaseReturns WHERE InvoiceId=@InvoiceId OR RequestToken=@Token)
 THROW 51506,''''Purchase return already posted.'''',1;
 IF (SELECT COALESCE(SUM(CASE WHEN OriginalId IS NULL THEN Amount ELSE -Amount END),0) FROM dbo.SupplierPayments WHERE InvoiceId=@InvoiceId)<>0
 THROW 51507,''''Invoice has payments. Correct actual payments before a full return.'''',1;
 IF @hadInventory=1 AND (@inventory=0 OR @originalStock IS NULL)
 THROW 51508,''''Original receipt stock must be available for linked return.'''',1;
 DECLARE @prefix nvarchar(16),@next int,@digits int,@number nvarchar(32),@text nvarchar(10);
 SELECT @prefix=Prefix,@next=NextNumber,@digits=Digits FROM dbo.DocumentSeries WITH(UPDLOCK) WHERE BranchId=@BranchId AND Kind=5;
 IF @next IS NULL OR @next>=999999999 THROW 51509,''''Configure purchase return numbering.'''',1;
 SET @text=CONVERT(nvarchar(10),@next);
 SET @number=@prefix+REPLICATE(N''''0'''',CASE WHEN @digits>LEN(@text) THEN @digits-LEN(@text) ELSE 0 END)+@text;
 UPDATE dbo.DocumentSeries SET NextNumber=NextNumber+1 WHERE BranchId=@BranchId AND Kind=5;
 INSERT dbo.PurchaseReturns(InvoiceId,BranchId,Number,RequestToken,Note,UserId,PostedUtc)
 VALUES(@InvoiceId,@BranchId,@number,@Token,LTRIM(RTRIM(@Note)),@UserId,SYSUTCDATETIME());
 DECLARE @id int=CONVERT(int,SCOPE_IDENTITY()),@stock int,@stockNote nvarchar(250)=N''''Purchase return ''''+@number;
 IF @hadInventory=1
 BEGIN
    EXEC dbo.PostStockVoucherCore @BranchId=@BranchId,@Kind=8,@UserId=@UserId,@Token=@Token,@Note=@stockNote,@Lines=NULL,@OriginalId=@originalStock,@ReturnId=@id,@VoucherId=@stock OUTPUT;
    IF @stock IS NULL THROW 51510,''''Return stock did not post.'''',1;
    UPDATE dbo.PurchaseReturns SET StockVoucherId=@stock WHERE Id=@id;
 END;
 COMMIT; SELECT @id;
 END TRY
 BEGIN CATCH
 IF XACT_STATE()<>0 ROLLBACK;
 THROW;
 END CATCH;
END'');
EXEC(N''ALTER PROCEDURE dbo.PostExpense
 @BranchId int,@UserId int,@Token uniqueidentifier,@ExpenseDate date,
 @CategoryId int=NULL,@PaymentTypeId int=NULL,@Amount decimal(28,9)=NULL,
 @Note nvarchar(250),@OriginalId int=NULL
AS
BEGIN
 SET NOCOUNT ON; SET XACT_ABORT ON;
 IF @@TRANCOUNT<>0 THROW 51600,''''Expense requires its own transaction.'''',1;
 IF @Token IS NULL OR @Token=''''00000000-0000-0000-0000-000000000000''''
 OR @ExpenseDate IS NULL OR @ExpenseDate<''''19000101'''' OR @ExpenseDate>CONVERT(date,DATEADD(hour,3,SYSUTCDATETIME()))
 OR NULLIF(LTRIM(RTRIM(@Note)),N'''''''') IS NULL
 THROW 51601,''''Check expense date and description.'''',1;
 SET TRANSACTION ISOLATION LEVEL SERIALIZABLE;
 BEGIN TRY
 BEGIN TRANSACTION;
 DECLARE @lock int;
 EXEC @lock=sys.sp_getapplock @Resource=N''''GarageERP:Expenses'''',@LockMode=''''Exclusive'''',@LockOwner=''''Transaction'''',@LockTimeout=10000;
 IF @lock<0 THROW 51602,''''Expenses busy. Retry.'''',1;
 IF NOT EXISTS(SELECT 1 FROM dbo.ModuleSettings WHERE Id=1 AND Accounting=1 AND (Garage=1 OR SpareParts=1))
 THROW 51603,''''Expense accounting disabled.'''',1;
 DECLARE @admin bit=0;
 IF EXISTS(SELECT 1 FROM dbo.Users ur JOIN dbo.Roles r ON r.RoleId=ur.RoleId WHERE ur.UserId=@UserId AND r.NormalizedName=N''''ADMIN'''') SET @admin=1;
 IF NOT EXISTS(SELECT 1 FROM dbo.Users WHERE UserId=@UserId AND (LockoutEnd IS NULL OR LockoutEnd<=SYSUTCDATETIME()))
 OR NOT EXISTS(SELECT 1 FROM dbo.Branches b WHERE b.Id=@BranchId AND b.Active=1 AND (@admin=1 OR EXISTS(SELECT 1 FROM dbo.UserBranches ub WHERE ub.UserId=@UserId AND ub.BranchId=b.Id)))
 OR (@admin=0 AND EXISTS(SELECT p.Permission FROM (VALUES(N''''Expenses.View''''),(N''''Expenses.Post''''),(CASE WHEN @OriginalId IS NULL THEN N''''Expenses.Add'''' ELSE N''''Expenses.Reverse'''' END)) p(Permission)
 WHERE NOT EXISTS(SELECT 1 FROM dbo.Users ur JOIN dbo.RolePermissions rp ON rp.RoleId=ur.RoleId WHERE ur.UserId=@UserId AND rp.ClaimType=N''''garage.permission'''' AND rp.ClaimValue=p.Permission)))
 THROW 51604,''''User or branch access denied.'''',1;
 IF EXISTS(SELECT 1 FROM dbo.Expenses WHERE RequestToken=@Token) THROW 51605,''''Expense already posted.'''',1;
 IF @OriginalId IS NULL
 BEGIN
   IF @Amount IS NULL OR @Amount<=0 OR @Amount>999999999999999.999 OR @Amount<>ROUND(@Amount,3)
   OR NOT EXISTS(SELECT 1 FROM dbo.Lookups WHERE Id=@CategoryId AND Kind=4 AND Active=1)
   OR NOT EXISTS(SELECT 1 FROM dbo.Lookups WHERE Id=@PaymentTypeId AND Kind=1 AND Active=1 AND Code<>N''''CREDIT'''')
     THROW 51606,''''Check category, payment type and amount.'''',1;
 END
 ELSE
 BEGIN
   SET @Amount=NULL;
   DECLARE @originalDate date;
   SELECT @CategoryId=CategoryId,@PaymentTypeId=PaymentTypeId,@Amount=Amount,@originalDate=ExpenseDate
   FROM dbo.Expenses WHERE Id=@OriginalId AND BranchId=@BranchId AND OriginalId IS NULL;
   IF @Amount IS NULL OR @ExpenseDate<@originalDate OR EXISTS(SELECT 1 FROM dbo.Expenses WHERE OriginalId=@OriginalId)
     THROW 51607,''''Expense cannot be reversed.'''',1;
 END;
 DECLARE @prefix nvarchar(16),@next int,@digits int,@number nvarchar(32),@value nvarchar(10);
 SELECT @prefix=Prefix,@next=NextNumber,@digits=Digits FROM dbo.DocumentSeries WITH(UPDLOCK) WHERE BranchId=@BranchId AND Kind=11;
 IF @next IS NULL OR @next>=999999999 THROW 51608,''''Configure expense numbering.'''',1;
 SET @value=CONVERT(nvarchar(10),@next);
 SET @number=@prefix+REPLICATE(N''''0'''',CASE WHEN @digits>LEN(@value) THEN @digits-LEN(@value) ELSE 0 END)+@value;
 UPDATE dbo.DocumentSeries SET NextNumber=NextNumber+1 WHERE BranchId=@BranchId AND Kind=11;
 INSERT dbo.Expenses(BranchId,Number,CategoryId,PaymentTypeId,ExpenseDate,Amount,Note,UserId,PostedUtc,RequestToken,OriginalId)
 VALUES(@BranchId,@number,@CategoryId,@PaymentTypeId,@ExpenseDate,@Amount,LTRIM(RTRIM(@Note)),@UserId,SYSUTCDATETIME(),@Token,@OriginalId);
 COMMIT;
 END TRY
 BEGIN CATCH
 IF XACT_STATE()<>0 ROLLBACK;
 THROW;
 END CATCH;
END'');
EXEC(N''ALTER PROCEDURE dbo.PostSalesInvoice
 @BranchId int,@UserId int,@TerminalId int,@CustomerId int=NULL,@Token uniqueidentifier,
 @Lines nvarchar(max),@Payments nvarchar(max),@ConfirmedTotal decimal(28,9)
AS
BEGIN
 SET NOCOUNT ON; SET XACT_ABORT ON;
 IF @@TRANCOUNT<>0 THROW 51700,''''Sales requires its own transaction.'''',1;
 IF @Token IS NULL OR @Token=''''00000000-0000-0000-0000-000000000000''''
    OR COALESCE(ISJSON(@Lines),0)<>1 OR COALESCE(ISJSON(@Payments),0)<>1
    OR @ConfirmedTotal IS NULL OR @ConfirmedTotal<=0 OR @ConfirmedTotal<>ROUND(@ConfirmedTotal,3)
    THROW 51701,''''Check invoice lines, payments and total.'''',1;
 SET TRANSACTION ISOLATION LEVEL SERIALIZABLE;
 BEGIN TRY
 BEGIN TRANSACTION;
 DECLARE @lock int;
 EXEC @lock=sys.sp_getapplock @Resource=N''''GarageERP:StockPosting'''',@LockMode=''''Exclusive'''',@LockOwner=''''Transaction'''',@LockTimeout=10000;
 IF @lock<0 THROW 51702,''''Stock is busy. Retry.'''',1;
 DECLARE @inventory bit,@vat bit,@credit bit,@split bit,@customer bit;
 SELECT @inventory=Inventory,@vat=Vat,@credit=CreditSales,@split=SplitPayment,@customer=Customer
 FROM dbo.ModuleSettings WHERE Id=1 AND Sales=1 AND SpareParts=1;
 IF @inventory IS NULL THROW 51703,''''Sales is disabled.'''',1;
 DECLARE @admin bit=0;
 IF EXISTS(SELECT 1 FROM dbo.Users ur JOIN dbo.Roles r ON r.RoleId=ur.RoleId WHERE ur.UserId=@UserId AND r.NormalizedName=N''''ADMIN'''') SET @admin=1;
 IF NOT EXISTS(SELECT 1 FROM dbo.Users WHERE UserId=@UserId AND (LockoutEnd IS NULL OR LockoutEnd<=SYSUTCDATETIME()))
 OR NOT EXISTS(SELECT 1 FROM dbo.Branches b WHERE b.Id=@BranchId AND b.Active=1 AND (@admin=1 OR EXISTS(SELECT 1 FROM dbo.UserBranches ub WHERE ub.UserId=@UserId AND ub.BranchId=b.Id)))
 OR (@admin=0 AND EXISTS(SELECT p.Permission FROM (VALUES(N''''Sales.View''''),(N''''Sales.Add''''),(N''''Sales.Post'''')) p(Permission)
 WHERE NOT EXISTS(SELECT 1 FROM dbo.Users ur JOIN dbo.RolePermissions rp ON rp.RoleId=ur.RoleId WHERE ur.UserId=@UserId AND rp.ClaimType=N''''garage.permission'''' AND rp.ClaimValue=p.Permission)))
 THROW 51704,''''User, branch or sales permission denied.'''',1;
 IF NOT EXISTS(SELECT 1 FROM dbo.PosTerminals WHERE Id=@TerminalId AND BranchId=@BranchId AND Active=1)
 THROW 51704,''''Select an active terminal for this branch.'''',1;
 IF EXISTS(SELECT 1 FROM dbo.SalesInvoices WHERE RequestToken=@Token) THROW 51705,''''Invoice already posted. Check history.'''',1;
 DECLARE @name nvarchar(150),@mobile nvarchar(30);
 IF @CustomerId IS NOT NULL
 BEGIN
   SELECT @name=Name,@mobile=Mobile FROM dbo.Customers WHERE Id=@CustomerId AND Active=1 AND @customer=1;
   IF @name IS NULL THROW 51706,''''Select an active customer.'''',1;
 END;
 DECLARE @input TABLE(ProductId int NULL,Quantity decimal(28,9) NULL,Rate decimal(28,9) NULL,Discount decimal(28,9) NULL,TaxId int NULL);
 INSERT @input SELECT ProductId,Quantity,Rate,Discount,TaxId FROM OPENJSON(@Lines)
 WITH(ProductId int ''''$.ProductId'''',Quantity decimal(28,9) ''''$.Quantity'''',Rate decimal(28,9) ''''$.Rate'''',Discount decimal(28,9) ''''$.Discount'''',TaxId int ''''$.TaxId'''');
 IF (SELECT COUNT(*) FROM @input) NOT BETWEEN 1 AND 100
 OR EXISTS(SELECT 1 FROM @input WHERE ProductId IS NULL OR Quantity IS NULL OR Rate IS NULL OR Discount IS NULL
 OR Quantity<=0 OR Quantity>999999999 OR Rate<0 OR Rate>999999999 OR Discount<0 OR Discount>999999999999
 OR Quantity<>ROUND(Quantity,3) OR Rate<>ROUND(Rate,3) OR Discount<>ROUND(Discount,3))
 OR EXISTS(SELECT ProductId FROM @input GROUP BY ProductId HAVING COUNT(*)>1)
 THROW 51701,''''Enter unique products and valid three-decimal amounts.'''',1;
 IF EXISTS(SELECT 1 FROM @input i LEFT JOIN dbo.Products p ON p.Id=i.ProductId AND p.Active=1
 LEFT JOIN dbo.Lookups u ON u.Id=p.UnitId AND u.Active=1 AND u.Kind=5
 WHERE p.Id IS NULL OR u.Id IS NULL OR p.SellingPrice<>i.Rate)
 THROW 51707,''''Product or selling price changed. Refresh the line.'''',1;
 IF EXISTS(SELECT 1 FROM @input WHERE Discount>0) AND @admin=0 AND NOT EXISTS(
 SELECT 1 FROM dbo.Users ur JOIN dbo.RolePermissions rp ON rp.RoleId=ur.RoleId
 WHERE ur.UserId=@UserId AND rp.ClaimType=N''''garage.permission'''' AND rp.ClaimValue=N''''Sales.Approve'''')
 THROW 51704,''''Discount approval permission required.'''',1;
 IF EXISTS(SELECT 1 FROM @input i LEFT JOIN dbo.Lookups t ON t.Id=i.TaxId AND t.Kind=2 AND t.Active=1 AND t.Rate BETWEEN 0 AND 100
 WHERE i.TaxId IS NOT NULL AND (@vat=0 OR t.Id IS NULL)) THROW 51708,''''Select a valid enabled tax.'''',1;
 DECLARE @calculated TABLE(ProductId int PRIMARY KEY,UnitId int,ProductCode nvarchar(30),ProductName nvarchar(150),
 ArabicName nvarchar(150),UnitCode nvarchar(30),Quantity decimal(18,3),Rate decimal(18,3),Discount decimal(18,3),
 TaxId int,TaxRate decimal(7,3),NetAmount decimal(18,3),TaxAmount decimal(18,3));
 INSERT @calculated
 SELECT p.Id,p.UnitId,p.Code,p.Name,p.ArabicName,u.Code,CONVERT(decimal(18,3),i.Quantity),p.SellingPrice,
 CONVERT(decimal(18,3),i.Discount),i.TaxId,COALESCE(t.Rate,0),n.Net,
 CONVERT(decimal(18,3),ROUND(n.Net*COALESCE(t.Rate,0)/100,3))
 FROM @input i JOIN dbo.Products p ON p.Id=i.ProductId JOIN dbo.Lookups u ON u.Id=p.UnitId
 LEFT JOIN dbo.Lookups t ON t.Id=i.TaxId
 CROSS APPLY(SELECT CONVERT(decimal(18,3),ROUND(CONVERT(decimal(18,3),i.Quantity)*p.SellingPrice,3))-CONVERT(decimal(18,3),i.Discount) AS Net) n;
 IF EXISTS(SELECT 1 FROM @calculated WHERE NetAmount<0) THROW 51701,''''Discount exceeds line amount.'''',1;
 DECLARE @total decimal(18,3);
 SELECT @total=SUM(CONVERT(decimal(28,3),NetAmount+TaxAmount)) FROM @calculated;
 IF @total<=0 OR @ConfirmedTotal<>@total THROW 51709,''''Confirmed total differs from current calculated total.'''',1;
 DECLARE @tenders TABLE(PaymentTypeId int NULL,Amount decimal(28,9) NULL);
 INSERT @tenders SELECT PaymentTypeId,Amount FROM OPENJSON(@Payments) WITH(PaymentTypeId int ''''$.PaymentTypeId'''',Amount decimal(28,9) ''''$.Amount'''');
 IF (SELECT COUNT(*) FROM @tenders)>10 OR EXISTS(SELECT 1 FROM @tenders a LEFT JOIN dbo.Lookups p
 ON p.Id=a.PaymentTypeId AND p.Kind=1 AND p.Active=1 AND p.Code<>N''''CREDIT''''
 WHERE p.Id IS NULL OR a.Amount IS NULL OR a.Amount<=0 OR a.Amount>999999999999999.999 OR a.Amount<>ROUND(a.Amount,3))
 OR EXISTS(SELECT PaymentTypeId FROM @tenders GROUP BY PaymentTypeId HAVING COUNT(*)>1)
 OR (@split=0 AND (SELECT COUNT(*) FROM @tenders)>1)
 THROW 51710,''''Invalid or disabled payment combination.'''',1;
 DECLARE @paid decimal(18,3);
 SELECT @paid=COALESCE(SUM(CONVERT(decimal(28,3),Amount)),0) FROM @tenders;
 IF @paid>@total OR (@paid<@total AND (@credit=0 OR @CustomerId IS NULL))
 THROW 51710,''''Payment must equal total unless credit sales and a customer are available.'''',1;
 DECLARE @prefix nvarchar(16),@next int,@digits int,@number nvarchar(32),@value nvarchar(10),@posted datetime2=SYSUTCDATETIME();
 SELECT @prefix=Prefix,@next=NextNumber,@digits=Digits FROM dbo.DocumentSeries WITH(UPDLOCK) WHERE BranchId=@BranchId AND Kind=7;
 IF @next IS NULL OR @next>=999999999 THROW 51711,''''Configure invoice numbering.'''',1;
 SET @value=CONVERT(nvarchar(10),@next);
 SET @number=@prefix+REPLICATE(N''''0'''',CASE WHEN @digits>LEN(@value) THEN @digits-LEN(@value) ELSE 0 END)+@value;
 UPDATE dbo.DocumentSeries SET NextNumber=NextNumber+1 WHERE BranchId=@BranchId AND Kind=7;
 INSERT dbo.SalesInvoices(BranchId,Number,CustomerId,CustomerName,CustomerMobile,TerminalId,InventoryEnabled,RequestToken,UserId,PostedUtc)
 VALUES(@BranchId,@number,@CustomerId,@name,@mobile,@TerminalId,@inventory,@Token,@UserId,@posted);
 DECLARE @id int=CONVERT(int,SCOPE_IDENTITY()),@voucher int;
 INSERT dbo.SalesLines(InvoiceId,ProductId,UnitId,ProductCode,ProductName,ArabicName,UnitCode,Quantity,Rate,Discount,TaxId,TaxRate,NetAmount,TaxAmount)
 SELECT @id,ProductId,UnitId,ProductCode,ProductName,ArabicName,UnitCode,Quantity,Rate,Discount,TaxId,TaxRate,NetAmount,TaxAmount FROM @calculated;
 INSERT dbo.SalesPayments(InvoiceId,PaymentTypeId,PaymentCode,Amount,UserId,PostedUtc)
 SELECT @id,t.PaymentTypeId,l.Code,t.Amount,@UserId,@posted FROM @tenders t JOIN dbo.Lookups l ON l.Id=t.PaymentTypeId;
 IF @inventory=1
 BEGIN
   DECLARE @note nvarchar(250)=N''''Sales invoice ''''+@number;
   EXEC dbo.PostStockVoucherCore @BranchId=@BranchId,@Kind=3,@UserId=@UserId,@Token=@Token,
    @Note=@note,@Lines=NULL,@VoucherId=@voucher OUTPUT,@SaleId=@id;
   UPDATE dbo.SalesInvoices SET StockVoucherId=@voucher WHERE Id=@id;
 END;
 COMMIT;
 SELECT @id;
 END TRY
 BEGIN CATCH
 IF XACT_STATE()<>0 ROLLBACK;
 THROW;
 END CATCH;
END'');
EXEC(N''ALTER PROCEDURE dbo.PostCustomerReceipt
 @BranchId int,@UserId int,@InvoiceId int,@Token uniqueidentifier,@PaymentTypeId int,
 @Amount decimal(28,9),@Reference nvarchar(100)=NULL,@OriginalId int=NULL
AS
BEGIN
 SET NOCOUNT ON; SET XACT_ABORT ON;
 IF @@TRANCOUNT<>0 THROW 51800,''''Receipt requires its own transaction.'''',1;
 IF @Token IS NULL OR @Token=''''00000000-0000-0000-0000-000000000000''''
 OR (@OriginalId IS NULL AND (@Amount IS NULL OR @Amount<=0 OR @Amount>999999999999999.999 OR @Amount<>ROUND(@Amount,3)))
 OR (@OriginalId IS NOT NULL AND (@OriginalId<=0 OR NULLIF(LTRIM(RTRIM(@Reference)),N'''''''') IS NULL))
 THROW 51801,''''Check receipt amount or correction reason.'''',1;
 SET TRANSACTION ISOLATION LEVEL SERIALIZABLE;
 BEGIN TRY
 BEGIN TRANSACTION;
 DECLARE @lock int;
 EXEC @lock=sys.sp_getapplock @Resource=N''''GarageERP:SalesDocuments'''',@LockMode=''''Exclusive'''',@LockOwner=''''Transaction'''',@LockTimeout=10000;
 IF @lock<0 THROW 51802,''''Sales accounts are busy.'''',1;
 IF NOT EXISTS(SELECT 1 FROM dbo.ModuleSettings WHERE Id=1 AND Sales=1 AND SpareParts=1 AND Customer=1 AND Accounting=1)
 THROW 51803,''''Customer accounts are disabled.'''',1;
 DECLARE @admin bit=0;
 IF EXISTS(SELECT 1 FROM dbo.Users ur JOIN dbo.Roles r ON r.RoleId=ur.RoleId WHERE ur.UserId=@UserId AND r.NormalizedName=N''''ADMIN'''') SET @admin=1;
 IF NOT EXISTS(SELECT 1 FROM dbo.Users WHERE UserId=@UserId AND (LockoutEnd IS NULL OR LockoutEnd<=SYSUTCDATETIME()))
 OR NOT EXISTS(SELECT 1 FROM dbo.Branches b WHERE b.Id=@BranchId AND b.Active=1 AND (@admin=1 OR EXISTS(SELECT 1 FROM dbo.UserBranches ub WHERE ub.UserId=@UserId AND ub.BranchId=b.Id)))
 OR (@admin=0 AND EXISTS(SELECT p.Permission FROM (VALUES(N''''CustomerAccounts.View''''),(N''''CustomerAccounts.Post''''),(CASE WHEN @OriginalId IS NULL THEN N''''CustomerAccounts.Post'''' ELSE N''''CustomerAccounts.Reverse'''' END)) p(Permission)
 WHERE NOT EXISTS(SELECT 1 FROM dbo.Users ur JOIN dbo.RolePermissions rp ON rp.RoleId=ur.RoleId WHERE ur.UserId=@UserId AND rp.ClaimType=N''''garage.permission'''' AND rp.ClaimValue=p.Permission)))
 THROW 51804,''''Customer account permission denied.'''',1;
 IF EXISTS(SELECT 1 FROM dbo.SalesPayments WHERE RequestToken=@Token) THROW 51805,''''Receipt already posted.'''',1;
 DECLARE @paymentCode nvarchar(30);
 IF @OriginalId IS NOT NULL
 BEGIN
    SET @InvoiceId=NULL;
    SELECT @InvoiceId=p.InvoiceId,@PaymentTypeId=p.PaymentTypeId,@paymentCode=p.PaymentCode,@Amount=p.Amount
    FROM dbo.SalesPayments p JOIN dbo.SalesInvoices i ON i.Id=p.InvoiceId
    WHERE p.Id=@OriginalId AND i.BranchId=@BranchId AND p.OriginalId IS NULL AND p.ReturnId IS NULL;
    IF @InvoiceId IS NULL OR EXISTS(SELECT 1 FROM dbo.SalesPayments WHERE OriginalId=@OriginalId)
    THROW 51806,''''Receipt cannot be reversed.'''',1;
 END
 ELSE
 BEGIN
    SELECT @paymentCode=Code FROM dbo.Lookups WHERE Id=@PaymentTypeId AND Kind=1 AND Active=1 AND Code<>N''''CREDIT'''';
    IF @paymentCode IS NULL THROW 51801,''''Select an active payment type.'''',1;
 END;
 IF NOT EXISTS(SELECT 1 FROM dbo.SalesInvoices WHERE Id=@InvoiceId AND BranchId=@BranchId AND CustomerId IS NOT NULL)
 OR EXISTS(SELECT 1 FROM dbo.SalesReturns WHERE InvoiceId=@InvoiceId)
 THROW 51806,''''Invoice unavailable or returned.'''',1;
 DECLARE @total decimal(18,3),@paid decimal(18,3);
 SELECT @total=SUM(CONVERT(decimal(28,3),NetAmount+TaxAmount)) FROM dbo.SalesLines WHERE InvoiceId=@InvoiceId;
 SELECT @paid=COALESCE(SUM(CONVERT(decimal(28,3),CASE WHEN OriginalId IS NULL AND ReturnId IS NULL THEN Amount ELSE -Amount END)),0)
 FROM dbo.SalesPayments WHERE InvoiceId=@InvoiceId;
 IF @total IS NULL OR @paid<0 OR (@OriginalId IS NULL AND @Amount>@total-@paid) OR (@OriginalId IS NOT NULL AND @Amount>@paid)
 THROW 51807,''''Receipt exceeds available balance.'''',1;
 DECLARE @prefix nvarchar(16),@next int,@digits int,@number nvarchar(32),@value nvarchar(10);
 SELECT @prefix=Prefix,@next=NextNumber,@digits=Digits FROM dbo.DocumentSeries WITH(UPDLOCK) WHERE BranchId=@BranchId AND Kind=10;
 IF @next IS NULL OR @next>=999999999 THROW 51808,''''Configure payment document numbering.'''',1;
 SET @value=CONVERT(nvarchar(10),@next);
 SET @number=@prefix+REPLICATE(N''''0'''',CASE WHEN @digits>LEN(@value) THEN @digits-LEN(@value) ELSE 0 END)+@value;
 IF EXISTS(SELECT 1 FROM dbo.SalesPayments p JOIN dbo.SalesInvoices i ON i.Id=p.InvoiceId WHERE i.BranchId=@BranchId AND p.ReceiptNumber=@number)
 OR EXISTS(SELECT 1 FROM dbo.SupplierPayments WHERE BranchId=@BranchId AND Number=@number)
 THROW 51808,''''Payment number already used.'''',1;
 UPDATE dbo.DocumentSeries SET NextNumber=NextNumber+1 WHERE BranchId=@BranchId AND Kind=10;
 INSERT dbo.SalesPayments(InvoiceId,PaymentTypeId,PaymentCode,Amount,UserId,PostedUtc,ReceiptNumber,RequestToken,Reference,OriginalId)
 VALUES(@InvoiceId,@PaymentTypeId,@paymentCode,@Amount,@UserId,SYSUTCDATETIME(),@number,@Token,NULLIF(LTRIM(RTRIM(@Reference)),N''''''''),@OriginalId);
 COMMIT;
 SELECT @InvoiceId;
 END TRY
 BEGIN CATCH
 IF XACT_STATE()<>0 ROLLBACK;
 THROW;
 END CATCH;
END'');
EXEC(N''ALTER PROCEDURE dbo.PostSalesReturn
 @BranchId int,@UserId int,@InvoiceId int,@Token uniqueidentifier,@Note nvarchar(250),
 @ConfirmedRefund decimal(28,9),@Confirmed bit
AS
BEGIN
 SET NOCOUNT ON; SET XACT_ABORT ON;
 IF @@TRANCOUNT<>0 THROW 51900,''''Return requires its own transaction.'''',1;
 IF @Token IS NULL OR @Token=''''00000000-0000-0000-0000-000000000000'''' OR NULLIF(LTRIM(RTRIM(@Note)),N'''''''') IS NULL
 OR @ConfirmedRefund IS NULL OR @ConfirmedRefund<0 OR @ConfirmedRefund<>ROUND(@ConfirmedRefund,3)
 THROW 51901,''''Enter return reason and confirmed refund.'''',1;
 SET TRANSACTION ISOLATION LEVEL SERIALIZABLE;
 BEGIN TRY
 BEGIN TRANSACTION;
 DECLARE @lock int;
 EXEC @lock=sys.sp_getapplock @Resource=N''''GarageERP:StockPosting'''',@LockMode=''''Exclusive'''',@LockOwner=''''Transaction'''',@LockTimeout=10000;
 IF @lock<0 THROW 51902,''''Stock is busy.'''',1;
 EXEC @lock=sys.sp_getapplock @Resource=N''''GarageERP:SalesDocuments'''',@LockMode=''''Exclusive'''',@LockOwner=''''Transaction'''',@LockTimeout=10000;
 IF @lock<0 THROW 51902,''''Sales accounts are busy.'''',1;
 DECLARE @inventory bit;
 SELECT @inventory=Inventory FROM dbo.ModuleSettings WHERE Id=1 AND Sales=1 AND SpareParts=1;
 IF @inventory IS NULL THROW 51903,''''Sales disabled.'''',1;
 DECLARE @admin bit=0;
 IF EXISTS(SELECT 1 FROM dbo.Users ur JOIN dbo.Roles r ON r.RoleId=ur.RoleId WHERE ur.UserId=@UserId AND r.NormalizedName=N''''ADMIN'''') SET @admin=1;
 IF NOT EXISTS(SELECT 1 FROM dbo.Users WHERE UserId=@UserId AND (LockoutEnd IS NULL OR LockoutEnd<=SYSUTCDATETIME()))
 OR NOT EXISTS(SELECT 1 FROM dbo.Branches b WHERE b.Id=@BranchId AND b.Active=1 AND (@admin=1 OR EXISTS(SELECT 1 FROM dbo.UserBranches ub WHERE ub.UserId=@UserId AND ub.BranchId=b.Id)))
 OR (@admin=0 AND EXISTS(SELECT p.Permission FROM (VALUES(N''''Sales.View''''),(N''''Sales.Post''''),(N''''Sales.Reverse'''')) p(Permission)
 WHERE NOT EXISTS(SELECT 1 FROM dbo.Users ur JOIN dbo.RolePermissions rp ON rp.RoleId=ur.RoleId WHERE ur.UserId=@UserId AND rp.ClaimType=N''''garage.permission'''' AND rp.ClaimValue=p.Permission)))
 THROW 51904,''''Sales return permission denied.'''',1;
 IF EXISTS(SELECT 1 FROM dbo.SalesReturns WHERE RequestToken=@Token OR InvoiceId=@InvoiceId)
 THROW 51905,''''Invoice already returned.'''',1;
 DECLARE @originalStock bit,@originalVoucher int;
 SELECT @originalStock=InventoryEnabled,@originalVoucher=StockVoucherId FROM dbo.SalesInvoices WHERE Id=@InvoiceId AND BranchId=@BranchId;
 IF @originalStock IS NULL OR (@originalStock=1 AND (@inventory=0 OR @originalVoucher IS NULL))
 THROW 51906,''''Invoice unavailable or original inventory posting requires enabled inventory.'''',1;
 DECLARE @refunds TABLE(PaymentTypeId int,PaymentCode nvarchar(30),Amount decimal(18,3));
 INSERT @refunds SELECT PaymentTypeId,PaymentCode,CONVERT(decimal(18,3),SUM(CONVERT(decimal(28,3),CASE WHEN OriginalId IS NULL THEN Amount ELSE -Amount END)))
 FROM dbo.SalesPayments WHERE InvoiceId=@InvoiceId AND ReturnId IS NULL GROUP BY PaymentTypeId,PaymentCode;
 DECLARE @refund decimal(18,3),@total decimal(18,3);
 SELECT @refund=COALESCE(SUM(CONVERT(decimal(28,3),Amount)),0) FROM @refunds;
 SELECT @total=SUM(CONVERT(decimal(28,3),NetAmount+TaxAmount)) FROM dbo.SalesLines WHERE InvoiceId=@InvoiceId;
 IF @total IS NULL OR @refund>@total OR EXISTS(SELECT 1 FROM @refunds WHERE Amount<0)
 OR @refund<>@ConfirmedRefund OR ISNULL(@Confirmed,0)<>1
 THROW 51907,''''Actual refund must equal the collected amount and be confirmed.'''',1;
 DECLARE @prefix nvarchar(16),@next int,@digits int,@number nvarchar(32),@value nvarchar(10),@posted datetime2=SYSUTCDATETIME();
 SELECT @prefix=Prefix,@next=NextNumber,@digits=Digits FROM dbo.DocumentSeries WITH(UPDLOCK) WHERE BranchId=@BranchId AND Kind=8;
 IF @next IS NULL OR @next>=999999999 THROW 51908,''''Configure sales return numbering.'''',1;
 SET @value=CONVERT(nvarchar(10),@next);
 SET @number=@prefix+REPLICATE(N''''0'''',CASE WHEN @digits>LEN(@value) THEN @digits-LEN(@value) ELSE 0 END)+@value;
 UPDATE dbo.DocumentSeries SET NextNumber=NextNumber+1 WHERE BranchId=@BranchId AND Kind=8;
 INSERT dbo.SalesReturns(InvoiceId,BranchId,Number,RequestToken,Note,UserId,PostedUtc)
 VALUES(@InvoiceId,@BranchId,@number,@Token,LTRIM(RTRIM(@Note)),@UserId,@posted);
 DECLARE @returnId int=CONVERT(int,SCOPE_IDENTITY()),@voucher int;
 INSERT dbo.SalesPayments(InvoiceId,PaymentTypeId,PaymentCode,Amount,UserId,PostedUtc,ReturnId)
 SELECT @InvoiceId,PaymentTypeId,PaymentCode,Amount,@UserId,@posted,@returnId FROM @refunds WHERE Amount>0;
 IF @originalStock=1
 BEGIN
   DECLARE @stockNote nvarchar(250)=N''''Sales return ''''+@number;
   EXEC dbo.PostStockVoucherCore @BranchId=@BranchId,@Kind=2,@UserId=@UserId,@Token=@Token,
    @Note=@stockNote,@Lines=NULL,@VoucherId=@voucher OUTPUT,@SalesReturnId=@returnId;
   UPDATE dbo.SalesReturns SET StockVoucherId=@voucher WHERE Id=@returnId;
 END;
 COMMIT;
 END TRY
 BEGIN CATCH
 IF XACT_STATE()<>0 ROLLBACK;
 THROW;
 END CATCH;
END'');
IF EXISTS(SELECT 1 FROM sys.sql_expression_dependencies d
 JOIN sys.objects o ON o.object_id=d.referencing_id
 WHERE d.referenced_id=OBJECT_ID(N''dbo.UserRoles'') AND o.type IN(N''P'',N''V'',N''FN'',N''IF'',N''TF'',N''TR''))
 THROW 52010,N''Unexpected UserRoles SQL dependency. Review before removing the table.'',1;
DROP TABLE dbo.UserRoles;');
 INSERT dbo.__EFMigrationsHistory(MigrationId,ProductVersion) VALUES(N'20261207114500_DirectUserRole',N'8.0.34');
 COMMIT;
 END TRY
 BEGIN CATCH
 IF @@TRANCOUNT>0 ROLLBACK;
 THROW;
 END CATCH;
END;
GO

IF NOT EXISTS(SELECT 1 FROM dbo.__EFMigrationsHistory WHERE MigrationId=N'20261207123000_JobCardIntake')
BEGIN
 BEGIN TRY
 BEGIN TRANSACTION;
 EXEC(N'CREATE TABLE dbo.JobCards(
 Id int IDENTITY CONSTRAINT PK_JobCards PRIMARY KEY,
 BranchId int NOT NULL REFERENCES dbo.Branches(Id),
 Number nvarchar(32) NOT NULL,
 CustomerId int NOT NULL REFERENCES dbo.Customers(Id),
 VehicleId int NOT NULL REFERENCES dbo.Vehicles(Id),
 Km int NOT NULL CONSTRAINT CK_JobCards_Km CHECK(Km>=0),
 FuelLevel int NOT NULL CONSTRAINT CK_JobCards_Fuel CHECK(FuelLevel BETWEEN 0 AND 4),
 Complaint nvarchar(1000) NOT NULL,
 Inspection nvarchar(2000) NULL,
 Status int NOT NULL CONSTRAINT CK_JobCards_Status CHECK(Status IN(1,2)),
 CreatedUtc datetime2 NOT NULL,
 UserId int NOT NULL REFERENCES dbo.Users(UserId),
 RequestToken uniqueidentifier NOT NULL,
 RowVersion rowversion NOT NULL
);
CREATE UNIQUE INDEX UX_JobCards_Number ON dbo.JobCards(BranchId,Number);
CREATE UNIQUE INDEX UX_JobCards_Token ON dbo.JobCards(RequestToken);
CREATE INDEX IX_JobCards_BranchId ON dbo.JobCards(BranchId,Id DESC);
CREATE INDEX IX_JobCards_VehicleId ON dbo.JobCards(VehicleId,Id DESC);
EXEC(N''CREATE PROCEDURE dbo.SaveJobCard
 @BranchId int,@UserId int,@Token uniqueidentifier,@CustomerId int,@VehicleId int,@Km int,@FuelLevel int,@Complaint nvarchar(1000)
AS
BEGIN
 SET NOCOUNT ON; SET XACT_ABORT ON;
 BEGIN TRY
 BEGIN TRANSACTION;
 IF NOT EXISTS(SELECT 1 FROM dbo.ModuleSettings WITH(HOLDLOCK) WHERE Id=1 AND Garage=1 AND JobCard=1 AND Customer=1 AND Vehicle=1)
 THROW 52100,''''Job cards disabled.'''',1;
 IF NOT EXISTS(SELECT 1 FROM dbo.Users u JOIN dbo.Roles r ON r.RoleId=u.RoleId JOIN dbo.Branches b ON b.Id=@BranchId AND b.Active=1
 WHERE u.UserId=@UserId AND (u.LockoutEnd IS NULL OR u.LockoutEnd<=SYSUTCDATETIME()) AND
 (r.NormalizedName=N''''ADMIN'''' OR (EXISTS(SELECT 1 FROM dbo.UserBranches ub WHERE ub.UserId=u.UserId AND ub.BranchId=b.Id)
 AND EXISTS(SELECT 1 FROM dbo.RolePermissions p WHERE p.RoleId=r.RoleId AND p.ClaimType=N''''garage.permission'''' AND p.ClaimValue=N''''JobCards.View'''')
 AND EXISTS(SELECT 1 FROM dbo.RolePermissions p WHERE p.RoleId=r.RoleId AND p.ClaimType=N''''garage.permission'''' AND p.ClaimValue=N''''JobCards.Add''''))))
 THROW 52101,''''Job card access denied.'''',1;
 IF @Token IS NULL OR @Token=''''00000000-0000-0000-0000-000000000000'''' OR @Km IS NULL OR @Km<0 OR @FuelLevel IS NULL OR @FuelLevel NOT BETWEEN 0 AND 4 OR NULLIF(LTRIM(RTRIM(@Complaint)),N'''''''') IS NULL
 THROW 52102,''''Invalid job card.'''',1;
 IF NOT EXISTS(SELECT 1 FROM dbo.Vehicles v WITH(UPDLOCK,HOLDLOCK) JOIN dbo.Customers c ON c.Id=v.CustomerId AND c.Active=1 WHERE v.Id=@VehicleId AND v.CustomerId=@CustomerId AND v.Active=1 AND @Km>=v.CurrentKm)
 THROW 52103,''''Check customer, vehicle and KM reading.'''',1;
 IF EXISTS(SELECT 1 FROM dbo.JobCards WHERE RequestToken=@Token) THROW 52104,''''Job card already saved.'''',1;
 DECLARE @prefix nvarchar(16),@next int,@digits int,@number nvarchar(32),@value nvarchar(10);
 SELECT @prefix=Prefix,@next=NextNumber,@digits=Digits FROM dbo.DocumentSeries WITH(UPDLOCK,HOLDLOCK) WHERE BranchId=@BranchId AND Kind=9;
 IF @next IS NULL OR @next>=999999999 THROW 52105,''''Configure job card numbering.'''',1;
 SET @value=CONVERT(nvarchar(10),@next);
 SET @number=@prefix+REPLICATE(N''''0'''',CASE WHEN @digits>LEN(@value) THEN @digits-LEN(@value) ELSE 0 END)+@value;
 UPDATE dbo.DocumentSeries SET NextNumber=NextNumber+1 WHERE BranchId=@BranchId AND Kind=9;
 INSERT dbo.JobCards(BranchId,Number,CustomerId,VehicleId,Km,FuelLevel,Complaint,Status,CreatedUtc,UserId,RequestToken)
 VALUES(@BranchId,@number,@CustomerId,@VehicleId,@Km,@FuelLevel,LTRIM(RTRIM(@Complaint)),1,SYSUTCDATETIME(),@UserId,@Token);
 UPDATE dbo.Vehicles SET CurrentKm=@Km WHERE Id=@VehicleId;
 COMMIT;
 END TRY
 BEGIN CATCH
 IF XACT_STATE()<>0 ROLLBACK;
 THROW;
 END CATCH
END'');');
 INSERT dbo.__EFMigrationsHistory(MigrationId,ProductVersion) VALUES(N'20261207123000_JobCardIntake',N'8.0.34');
 COMMIT;
 END TRY
 BEGIN CATCH
 IF @@TRANCOUNT>0 ROLLBACK;
 THROW;
 END CATCH;
END;
GO

IF NOT EXISTS(SELECT 1 FROM dbo.__EFMigrationsHistory WHERE MigrationId=N'20261207131000_JobCardEstimate')
BEGIN
 BEGIN TRY
 BEGIN TRANSACTION;
 EXEC(N'ALTER TABLE dbo.JobCards DROP CONSTRAINT CK_JobCards_Status;
ALTER TABLE dbo.JobCards ADD CONSTRAINT CK_JobCards_Status CHECK(Status BETWEEN 1 AND 12);
ALTER TABLE dbo.JobCards ADD TechnicianId int NULL REFERENCES dbo.Technicians(Id), Notes nvarchar(1000) NULL;
CREATE TABLE dbo.JobEstimateLines(
 Id int IDENTITY CONSTRAINT PK_JobEstimateLines PRIMARY KEY,
 JobCardId int NOT NULL REFERENCES dbo.JobCards(Id),
 ServiceId int NULL REFERENCES dbo.GarageServices(Id),
 ProductId int NULL REFERENCES dbo.Products(Id),
 Description nvarchar(150) NOT NULL,
 Quantity decimal(18,3) NOT NULL CHECK(Quantity>0),
 ServiceRate decimal(18,3) NOT NULL CHECK(ServiceRate>=0),
 LabourRate decimal(18,3) NOT NULL CHECK(LabourRate>=0),
 Discount decimal(18,3) NOT NULL CHECK(Discount>=0),
 TaxId int NULL REFERENCES dbo.Lookups(Id),
 TaxRate decimal(7,3) NOT NULL CHECK(TaxRate BETWEEN 0 AND 100),
 NetAmount decimal(18,3) NOT NULL CHECK(NetAmount>=0),
 TaxAmount decimal(18,3) NOT NULL CHECK(TaxAmount>=0),
 CONSTRAINT CK_JobEstimateLines_Source CHECK((ServiceId IS NULL AND ProductId IS NOT NULL) OR (ServiceId IS NOT NULL AND ProductId IS NULL))
);
CREATE UNIQUE INDEX UX_JobEstimateLines_Service ON dbo.JobEstimateLines(JobCardId,ServiceId) WHERE ServiceId IS NOT NULL;
CREATE UNIQUE INDEX UX_JobEstimateLines_Product ON dbo.JobEstimateLines(JobCardId,ProductId) WHERE ProductId IS NOT NULL;
EXEC(N''CREATE PROCEDURE dbo.UpdateJobEstimate
 @BranchId int,@UserId int,@JobId int,@Version binary(8),@Action int,
 @ServiceId int=NULL,@ProductId int=NULL,@Quantity decimal(28,9)=NULL,@Discount decimal(28,9)=NULL,@TaxId int=NULL,
 @LineId int=NULL,@TechnicianId int=NULL,@Note nvarchar(1000)=NULL
AS
BEGIN
 SET NOCOUNT ON; SET XACT_ABORT ON;
 BEGIN TRY
 BEGIN TRANSACTION;
 DECLARE @status int,@approval bit,@estimate bit,@assign bit,@inspect bit,@parts bit,@vat bit,@tech int,@newStatus int;
 SELECT @approval=CustomerApproval,@estimate=EstimateQuotation,@assign=TechnicianAssignment,@inspect=VehicleInspection,@parts=CASE WHEN SpareParts=1 AND Inventory=1 THEN 1 ELSE 0 END,@vat=Vat
 FROM dbo.ModuleSettings WITH(HOLDLOCK) WHERE Id=1 AND Garage=1 AND JobCard=1 AND Vehicle=1 AND Customer=1;
 IF @estimate IS NULL THROW 52200,''''Job cards disabled.'''',1;
 IF NOT EXISTS(SELECT 1 FROM dbo.Users u JOIN dbo.Roles r ON r.RoleId=u.RoleId JOIN dbo.Branches b ON b.Id=@BranchId AND b.Active=1
 WHERE u.UserId=@UserId AND (u.LockoutEnd IS NULL OR u.LockoutEnd<=SYSUTCDATETIME()) AND
 (r.NormalizedName=N''''ADMIN'''' OR (EXISTS(SELECT 1 FROM dbo.UserBranches ub WHERE ub.UserId=u.UserId AND ub.BranchId=b.Id)
 AND EXISTS(SELECT 1 FROM dbo.RolePermissions p WHERE p.RoleId=r.RoleId AND p.ClaimType=N''''garage.permission'''' AND p.ClaimValue=N''''JobCards.View'''')
 AND EXISTS(SELECT 1 FROM dbo.RolePermissions p WHERE p.RoleId=r.RoleId AND p.ClaimType=N''''garage.permission'''' AND p.ClaimValue=CASE WHEN @Action IN(4,5,12) THEN N''''JobCards.Approve'''' ELSE N''''JobCards.Edit'''' END))))
 THROW 52201,''''Job access denied.'''',1;
 SELECT @status=Status,@tech=TechnicianId FROM dbo.JobCards WITH(UPDLOCK,HOLDLOCK)
 WHERE Id=@JobId AND BranchId=@BranchId AND RowVersion=@Version;
 IF @status IS NULL THROW 52202,''''Job changed. Reload.'''',1;
 SET @newStatus=@status;
 IF @Action=1
 BEGIN
   IF @status NOT IN(1,2,3) OR (@inspect=1 AND @status=1) THROW 52203,''''Complete required inspection first.'''',1;
   IF (@ServiceId IS NULL AND @ProductId IS NULL) OR (@ServiceId IS NOT NULL AND @ProductId IS NOT NULL)
   OR @Quantity IS NULL OR @Quantity<=0 OR @Quantity>999999 OR @Quantity<>ROUND(@Quantity,3)
   OR @Discount IS NULL OR @Discount<0 OR @Discount<>ROUND(@Discount,3) THROW 52204,''''Invalid estimate line.'''',1;
   DECLARE @name nvarchar(150),@rate decimal(18,3),@labour decimal(18,3)=0,@tax decimal(7,3)=0,@net decimal(18,3),@taxAmount decimal(18,3);
   IF @ServiceId IS NOT NULL
     SELECT @name=s.Name,@rate=s.ServicePrice,@labour=s.LabourCharge FROM dbo.GarageServices s CROSS JOIN dbo.ModuleSettings m WHERE s.Id=@ServiceId AND s.Active=1 AND m.Id=1 AND CASE s.Module WHEN 1 THEN m.GeneralService WHEN 2 THEN m.Mechanical WHEN 3 THEN m.Electrical WHEN 4 THEN m.ComputerDiagnosis WHEN 5 THEN m.AirConditioning WHEN 6 THEN m.TyreWheel WHEN 7 THEN m.Battery WHEN 8 THEN m.BodyPaint WHEN 9 THEN m.WashDetailing WHEN 10 THEN m.MobileGarage ELSE 0 END=1;
   ELSE IF @parts=1 SELECT @name=Name,@rate=SellingPrice FROM dbo.Products WHERE Id=@ProductId AND Active=1;
   IF @name IS NULL THROW 52204,''''Select an active enabled service or part.'''',1;
   IF @TaxId IS NOT NULL
   BEGIN
     SET @tax=NULL;
     IF @vat=1 SELECT @tax=Rate FROM dbo.Lookups WHERE Id=@TaxId AND Active=1 AND Kind=2 AND Rate BETWEEN 0 AND 100;
     IF @tax IS NULL THROW 52204,''''Invalid tax.'''',1;
   END;
   SET @net=CONVERT(decimal(18,3),ROUND(@Quantity*(@rate+@labour),3)-@Discount);
   IF @net<0 THROW 52204,''''Discount exceeds amount.'''',1;
   SET @taxAmount=CONVERT(decimal(18,3),ROUND(@net*@tax/100,3));
   INSERT dbo.JobEstimateLines(JobCardId,ServiceId,ProductId,Description,Quantity,ServiceRate,LabourRate,Discount,TaxId,TaxRate,NetAmount,TaxAmount)
   VALUES(@JobId,@ServiceId,@ProductId,@name,@Quantity,@rate,@labour,@Discount,@TaxId,@tax,@net,@taxAmount);
   SET @newStatus=3;
 END
 ELSE IF @Action=2 AND @status=3
 BEGIN
   DELETE dbo.JobEstimateLines WHERE Id=@LineId AND JobCardId=@JobId;
   IF @@ROWCOUNT<>1 THROW 52204,''''Line missing.'''',1;
 END
 ELSE IF @Action=3 AND @status=3
 BEGIN
   IF NOT EXISTS(SELECT 1 FROM dbo.JobEstimateLines WHERE JobCardId=@JobId AND ServiceId IS NOT NULL) THROW 52204,''''Add a service first.'''',1;
   IF EXISTS(SELECT 1 FROM dbo.JobEstimateLines l JOIN dbo.GarageServices s ON s.Id=l.ServiceId CROSS JOIN dbo.ModuleSettings m
    WHERE l.JobCardId=@JobId AND m.Id=1 AND (s.Active=0 OR NOT(CASE s.Module WHEN 1 THEN m.GeneralService WHEN 2 THEN m.Mechanical WHEN 3 THEN m.Electrical WHEN 4 THEN m.ComputerDiagnosis WHEN 5 THEN m.AirConditioning WHEN 6 THEN m.TyreWheel WHEN 7 THEN m.Battery WHEN 8 THEN m.BodyPaint WHEN 9 THEN m.WashDetailing WHEN 10 THEN m.MobileGarage ELSE 0 END=1)))
    OR (@parts=0 AND EXISTS(SELECT 1 FROM dbo.JobEstimateLines WHERE JobCardId=@JobId AND ProductId IS NOT NULL))
    OR (@vat=0 AND EXISTS(SELECT 1 FROM dbo.JobEstimateLines WHERE JobCardId=@JobId AND TaxId IS NOT NULL))
    THROW 52204,''''Estimate contains disabled items or tax.'''',1;
   SET @newStatus=CASE WHEN @approval=1 THEN 4 ELSE 5 END;
 END
 ELSE IF @Action=4 AND @status=4 AND @approval=1 AND NULLIF(LTRIM(RTRIM(@Note)),N'''''''') IS NOT NULL SET @newStatus=5;
 ELSE IF @Action=5 AND @status=4 AND @approval=1 AND NULLIF(LTRIM(RTRIM(@Note)),N'''''''') IS NOT NULL SET @newStatus=3;
 ELSE IF @Action=6 AND @status=5 AND @assign=1
 BEGIN
   IF NOT EXISTS(SELECT 1 FROM dbo.Technicians WHERE Id=@TechnicianId AND Active=1) THROW 52204,''''Select active technician.'''',1;
   SET @tech=@TechnicianId;
 END
 ELSE IF @Action=7 AND @status=5
 BEGIN
   IF @assign=1 AND NOT EXISTS(SELECT 1 FROM dbo.Technicians WHERE Id=@tech AND Active=1) THROW 52204,''''Assign technician.'''',1;
   SET @newStatus=6;
 END
 ELSE IF @Action=8 AND @status=6 SET @newStatus=7;
 ELSE IF @Action=9 AND @status=7 SET @newStatus=6;
 ELSE IF @Action=10 AND @status=6
 BEGIN
   IF EXISTS(SELECT 1 FROM dbo.JobEstimateLines WHERE JobCardId=@JobId AND ProductId IS NOT NULL) THROW 52205,''''Parts issue integration is required before completion.'''',1;
   SET @newStatus=8;
 END
 ELSE IF @Action=11 AND @status=8 AND NULLIF(LTRIM(RTRIM(@Note)),N'''''''') IS NOT NULL SET @newStatus=9;
 ELSE IF @Action=12 AND @status IN(1,2,3,4,5) AND NULLIF(LTRIM(RTRIM(@Note)),N'''''''') IS NOT NULL SET @newStatus=12;
 ELSE IF @Action=13 AND @status=9 SET @newStatus=10;
 ELSE THROW 52203,''''Invalid status transition.'''',1;
 UPDATE dbo.JobCards SET Status=@newStatus,TechnicianId=@tech,Notes=COALESCE(NULLIF(LTRIM(RTRIM(@Note)),N''''''''),Notes) WHERE Id=@JobId;
 INSERT dbo.AccessLog(ActorId,TargetId,TargetType,Action,Details,ChangedUtc)
 VALUES(@UserId,@JobId,N''''JobCard'''',N''''Job workflow ''''+CONVERT(nvarchar(10),@Action),@Note,SYSUTCDATETIME());
 COMMIT;
 END TRY
 BEGIN CATCH
 IF XACT_STATE()<>0 ROLLBACK;
 THROW;
 END CATCH
END'');');
 INSERT dbo.__EFMigrationsHistory(MigrationId,ProductVersion) VALUES(N'20261207131000_JobCardEstimate',N'8.0.34');
 COMMIT;
 END TRY
 BEGIN CATCH
 IF @@TRANCOUNT>0 ROLLBACK;
 THROW;
 END CATCH;
END;
GO

IF NOT EXISTS(SELECT 1 FROM dbo.__EFMigrationsHistory WHERE MigrationId=N'20261207135000_JobInspection')
BEGIN
 BEGIN TRY
 BEGIN TRANSACTION;
 EXEC(N'CREATE TABLE dbo.JobInspections(
 JobCardId int NOT NULL REFERENCES dbo.JobCards(Id),
 Item int NOT NULL CHECK(Item BETWEEN 1 AND 13),
 Result int NOT NULL CHECK(Result BETWEEN 1 AND 3),
 Note nvarchar(250) NULL,
 CONSTRAINT PK_JobInspections PRIMARY KEY(JobCardId,Item)
);
CREATE TABLE dbo.JobPhotos(
 Id int IDENTITY CONSTRAINT PK_JobPhotos PRIMARY KEY,
 JobCardId int NOT NULL REFERENCES dbo.JobCards(Id),
 Stage int NOT NULL CHECK(Stage IN(1,2)),
 Content varbinary(max) NOT NULL CHECK(DATALENGTH(Content) BETWEEN 45 AND 2097152),
 UserId int NOT NULL REFERENCES dbo.Users(UserId),
 CreatedUtc datetime2 NOT NULL
);
CREATE INDEX IX_JobPhotos_Job ON dbo.JobPhotos(JobCardId,Stage,Id);
EXEC(N''CREATE PROCEDURE dbo.SaveJobInspection
 @BranchId int,@UserId int,@JobId int,@Version binary(8),@Findings nvarchar(2000),@Items nvarchar(max)
AS
BEGIN
 SET NOCOUNT ON; SET XACT_ABORT ON;
 BEGIN TRY
 BEGIN TRANSACTION;
 IF NOT EXISTS(SELECT 1 FROM dbo.ModuleSettings WITH(HOLDLOCK) WHERE Id=1 AND Garage=1 AND JobCard=1 AND Customer=1 AND Vehicle=1 AND VehicleInspection=1)
 THROW 52300,''''Inspection disabled.'''',1;
 IF NOT EXISTS(SELECT 1 FROM dbo.Users u JOIN dbo.Roles r ON r.RoleId=u.RoleId JOIN dbo.Branches b ON b.Id=@BranchId AND b.Active=1
 WHERE u.UserId=@UserId AND (u.LockoutEnd IS NULL OR u.LockoutEnd<=SYSUTCDATETIME()) AND
 (r.NormalizedName=N''''ADMIN'''' OR (EXISTS(SELECT 1 FROM dbo.UserBranches ub WHERE ub.UserId=u.UserId AND ub.BranchId=b.Id)
 AND EXISTS(SELECT 1 FROM dbo.RolePermissions p WHERE p.RoleId=r.RoleId AND p.ClaimType=N''''garage.permission'''' AND p.ClaimValue=N''''JobCards.View'''')
 AND EXISTS(SELECT 1 FROM dbo.RolePermissions p WHERE p.RoleId=r.RoleId AND p.ClaimType=N''''garage.permission'''' AND p.ClaimValue=N''''JobCards.Edit''''))))
 THROW 52301,''''Inspection access denied.'''',1;
 IF NULLIF(LTRIM(RTRIM(@Findings)),N'''''''') IS NULL OR ISJSON(@Items)<>1 OR @Items IS NULL THROW 52302,''''Invalid inspection.'''',1;
 DECLARE @rows TABLE(Item int,Result int,Note nvarchar(max));
 INSERT @rows SELECT Item,Result,Note FROM OPENJSON(@Items) WITH(Item int,Result int,Note nvarchar(max));
 IF (SELECT COUNT(*) FROM @rows)<>13 OR (SELECT COUNT(DISTINCT Item) FROM @rows)<>13
 OR EXISTS(SELECT 1 FROM @rows WHERE Item IS NULL OR Item NOT BETWEEN 1 AND 13 OR Result IS NULL OR Result NOT BETWEEN 1 AND 3 OR DATALENGTH(Note)>500)
 THROW 52302,''''Complete the thirteen inspection items.'''',1;
 UPDATE dbo.JobCards SET Inspection=LTRIM(RTRIM(@Findings)),Status=2 WHERE Id=@JobId AND BranchId=@BranchId AND RowVersion=@Version AND Status IN(1,2);
 IF @@ROWCOUNT<>1 THROW 52303,''''Job changed or inspection locked.'''',1;
 DELETE dbo.JobInspections WHERE JobCardId=@JobId;
 INSERT dbo.JobInspections(JobCardId,Item,Result,Note) SELECT @JobId,Item,Result,NULLIF(LTRIM(RTRIM(Note)),N'''''''') FROM @rows;
 INSERT dbo.AccessLog(ActorId,TargetId,TargetType,Action,Details,ChangedUtc)
 VALUES(@UserId,@JobId,N''''JobCard'''',N''''Inspection saved'''',@Findings,SYSUTCDATETIME());
 COMMIT;
 END TRY
 BEGIN CATCH
 IF XACT_STATE()<>0 ROLLBACK;
 THROW;
 END CATCH
END'');');
 INSERT dbo.__EFMigrationsHistory(MigrationId,ProductVersion) VALUES(N'20261207135000_JobInspection',N'8.0.34');
 COMMIT;
 END TRY
 BEGIN CATCH
 IF @@TRANCOUNT>0 ROLLBACK;
 THROW;
 END CATCH;
END;
GO
