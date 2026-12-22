using Garage_spare_parts.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace Garage_spare_parts.Data;

public class AppDbContext(DbContextOptions<AppDbContext> options) : IdentityDbContext<AppUser, IdentityRole<int>, int>(options)
{
    public DbSet<CompanyProfile> Companies => Set<CompanyProfile>();
    public DbSet<Branch> Branches => Set<Branch>();
    public DbSet<Customer> Customers => Set<Customer>();
    public DbSet<Supplier> Suppliers => Set<Supplier>();
    public DbSet<LookupItem> Lookups => Set<LookupItem>();
    public DbSet<BusinessSettings> BusinessSettings => Set<BusinessSettings>();
    public DbSet<ModuleChange> ModuleChanges => Set<ModuleChange>();

    public DbSet<Product> Products => Set<Product>();
    public DbSet<Vehicle> Vehicles => Set<Vehicle>();
    public DbSet<Technician> Technicians => Set<Technician>();
    public DbSet<GarageService> GarageServices => Set<GarageService>();

    public DbSet<PermissionModule> PermissionModules => Set<PermissionModule>();
    public DbSet<RolePermissionRow> RolePermissionRows => Set<RolePermissionRow>();
    public DbSet<UserBranch> UserBranches => Set<UserBranch>();
    public DbSet<AccessAudit> AccessAudits => Set<AccessAudit>();
    public DbSet<LoginAudit> LoginAudits => Set<LoginAudit>();
    public DbSet<GeneralPreferences> GeneralPreferences => Set<GeneralPreferences>();
    public DbSet<DocumentSeries> DocumentSeries => Set<DocumentSeries>();
    public DbSet<PosTerminal> PosTerminals => Set<PosTerminal>();
    public DbSet<PrintProfile> PrintProfiles => Set<PrintProfile>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);
        var user = builder.Entity<AppUser>();
        user.ToTable("Users").Property(x => x.Id).HasColumnName("UserId");
        // Username/password login only: profile contact fields are separate from Identity verification fields.
        user.Ignore(x => x.Email);
        user.Ignore(x => x.NormalizedEmail);
        user.Ignore(x => x.EmailConfirmed);
        user.Ignore(x => x.PhoneNumber);
        user.Ignore(x => x.PhoneNumberConfirmed);
        user.Ignore(x => x.TwoFactorEnabled);
        builder.Entity<IdentityRole<int>>().ToTable("Roles").Property(x => x.Id).HasColumnName("RoleId");
        builder.Ignore<IdentityUserRole<int>>();
        user.HasOne<IdentityRole<int>>().WithMany().HasForeignKey(x => x.RoleId).OnDelete(DeleteBehavior.Restrict);
        builder.Ignore<IdentityRoleClaim<int>>();
        var module=builder.Entity<PermissionModule>();
        module.ToTable("PermissionModules",t=>t.HasCheckConstraint("CK_PermissionModules_FixedCode",PermissionMatrix.ModuleCodeConstraint));
        module.HasKey(x=>x.ModuleId).HasName("PK_PermissionModules");
        module.Property(x=>x.ModuleId).ValueGeneratedNever();
        module.Property(x=>x.ModuleCode).UseCollation("Latin1_General_100_BIN2");
        module.HasAlternateKey(x=>x.ModuleCode).HasName("UQ_PermissionModules_Code");
        var permission=builder.Entity<RolePermissionRow>();
        permission.ToTable("RolePermissions",t=>
        {
            t.HasCheckConstraint("CK_RPM_AllowedActions",PermissionMatrix.AllowedActionConstraint);
            t.HasCheckConstraint("CK_RPM_NonEmpty",PermissionMatrix.NonEmptyConstraint);
        });
        permission.HasKey(x=>new {x.RoleId,x.ModuleId}).HasName("PK_RolePermissions_Matrix");
        permission.HasIndex(x=>x.ModuleId).HasDatabaseName("IX_RPM_ModuleId");
        permission.HasOne<IdentityRole<int>>().WithMany().HasForeignKey(x=>x.RoleId).OnDelete(DeleteBehavior.Cascade).HasConstraintName("FK_RPM_Roles");
        permission.HasOne<PermissionModule>().WithMany().HasForeignKey(x=>x.ModuleId).OnDelete(DeleteBehavior.Restrict).HasConstraintName("FK_RPM_Modules");
        permission.Property(x=>x.CanView).HasDefaultValue(false);
        permission.Property(x=>x.CanAdd).HasDefaultValue(false);
        permission.Property(x=>x.CanEdit).HasDefaultValue(false);
        permission.Property(x=>x.CanDelete).HasDefaultValue(false);
        permission.Property(x=>x.CanApprove).HasDefaultValue(false);
        permission.Property(x=>x.CanPost).HasDefaultValue(false);
        permission.Property(x=>x.CanReverse).HasDefaultValue(false);
        permission.Property(x=>x.CanPrint).HasDefaultValue(false);
        permission.Property(x=>x.CanReceive).HasDefaultValue(false);
        permission.Property(x=>x.CanExport).HasDefaultValue(false);
        permission.Property(x=>x.CanConsolidated).HasDefaultValue(false);
        permission.Property(x=>x.CanSettings).HasDefaultValue(false);
        // Only role permissions are supported; the cookie principal is built from assigned roles.
        builder.Ignore<IdentityUserClaim<int>>();
        // No external login, authenticator or persisted provider-token features in this ERP.
        builder.Ignore<IdentityUserLogin<int>>();
        builder.Ignore<IdentityUserToken<int>>();
        builder.Entity<AccessAudit>().ToTable("AccessLog");
        builder.Entity<LoginAudit>().ToTable("LoginLog");
        builder.Entity<BusinessSettings>().ToTable("ModuleSettings");
        builder.Entity<ModuleChange>().ToTable("SettingsLog");
        builder.Entity<GeneralPreferences>().HasKey(x => x.BranchId);
        builder.Entity<GeneralPreferences>().Property(x => x.BranchId).ValueGeneratedNever();
        builder.Entity<GeneralPreferences>().HasOne<Branch>().WithMany().HasForeignKey(x => x.BranchId).OnDelete(DeleteBehavior.Restrict);
        builder.Entity<DocumentSeries>().HasOne<Branch>().WithMany().HasForeignKey(x => x.BranchId).OnDelete(DeleteBehavior.Restrict);
        builder.Entity<PosTerminal>().HasOne<Branch>().WithMany().HasForeignKey(x => x.BranchId).OnDelete(DeleteBehavior.Restrict);
        builder.Entity<PrintProfile>().HasOne<Branch>().WithMany().HasForeignKey(x => x.BranchId).OnDelete(DeleteBehavior.Restrict);
        builder.Entity<DocumentSeries>().ToTable(t => t.HasCheckConstraint("CK_DocumentSeries_Numbering", "[NextNumber] BETWEEN 1 AND 999999999 AND [Digits] BETWEEN 3 AND 9"));
        builder.Entity<PrintProfile>().ToTable(t => t.HasCheckConstraint("CK_PrintProfiles_Copies", "[Copies] BETWEEN 1 AND 10"));
        builder.Entity<UserBranch>().HasIndex(x => new { x.UserId, x.BranchId }).IsUnique();
        builder.Entity<UserBranch>().HasOne<AppUser>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
        builder.Entity<UserBranch>().HasOne<Branch>().WithMany().HasForeignKey(x => x.BranchId).OnDelete(DeleteBehavior.Restrict);
        builder.Entity<CompanyProfile>().Property(x => x.Id).ValueGeneratedNever();
        builder.Entity<BusinessSettings>().Property(x => x.Id).ValueGeneratedNever();
        builder.Entity<LookupItem>().HasOne<LookupItem>().WithMany().HasForeignKey(x => x.ParentId).OnDelete(DeleteBehavior.Restrict);
        builder.Entity<Product>().Property(x => x.Barcode).IsRequired();
        builder.Entity<Product>().HasIndex(x=>new{x.BrandId,x.ModelName,x.RamGb,x.StorageGb,x.Color})
            .IsUnique().HasFilter("[ProductType] = 1").HasDatabaseName("UX_Products_MobileVariant");
        builder.Entity<Product>().HasOne<LookupItem>().WithMany().HasForeignKey(x => x.CategoryId).OnDelete(DeleteBehavior.Restrict);
        builder.Entity<Product>().HasOne<LookupItem>().WithMany().HasForeignKey(x => x.SubcategoryId).OnDelete(DeleteBehavior.Restrict);
        builder.Entity<Product>().HasOne<LookupItem>().WithMany().HasForeignKey(x => x.BrandId).OnDelete(DeleteBehavior.Restrict);
        builder.Entity<Product>().HasOne<LookupItem>().WithMany().HasForeignKey(x => x.UnitId).OnDelete(DeleteBehavior.Restrict);
        builder.Entity<Product>().HasOne<Supplier>().WithMany().HasForeignKey(x => x.SupplierId).OnDelete(DeleteBehavior.Restrict);
        builder.Entity<Vehicle>().HasOne<Customer>().WithMany().HasForeignKey(x => x.CustomerId).OnDelete(DeleteBehavior.Restrict);
        builder.Entity<Vehicle>().HasOne<LookupItem>().WithMany().HasForeignKey(x => x.MakeId).OnDelete(DeleteBehavior.Restrict);
        builder.Entity<Vehicle>().HasOne<LookupItem>().WithMany().HasForeignKey(x => x.ModelId).OnDelete(DeleteBehavior.Restrict);
    }
}
