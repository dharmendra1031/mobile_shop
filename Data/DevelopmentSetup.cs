using Garage_spare_parts.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace Garage_spare_parts.Data;

internal static class DevelopmentSetup
{
    public static async Task InitializeAsync(IServiceProvider services, IConfiguration configuration)
    {
        var name = configuration["DevelopmentAdmin:UserName"] ?? "2830";
        var password = configuration["DevelopmentAdmin:Password"];
        if (string.IsNullOrWhiteSpace(name) || password is null || password.Length != 8 || !password.All(char.IsAsciiDigit))
            throw new InvalidOperationException("Supply the development username and eight-digit test password privately.");

        using var scope = services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();
        var roles = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole<int>>>();
        await using var transaction = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable);

        var user = await users.FindByNameAsync(name);
        if (user is not null)
        {
            if (!await users.IsInRoleAsync(user, "Admin") || !await users.CheckPasswordAsync(user, password))
                throw new InvalidOperationException("An existing account has this username. No account was changed.");
        }
        else
        {
            if (!await roles.RoleExistsAsync("Admin"))
                RequireSuccess(await roles.CreateAsync(new IdentityRole<int>("Admin")));
            var adminRole = await roles.FindByNameAsync("Admin") ?? throw new InvalidOperationException("Admin role is missing.");
            user = new AppUser { UserName = name, RoleId = adminRole.Id, LockoutEnabled = true };
            // This explicit Development command alone accepts the numeric fixture.
            user.PasswordHash = users.PasswordHasher.HashPassword(user, password);
            RequireSuccess(await users.CreateAsync(user));
        }

        foreach (var role in PermissionCatalog.StandardRoles)
            if (!await roles.RoleExistsAsync(role))
                RequireSuccess(await roles.CreateAsync(new IdentityRole<int>(role)));

        if (!await db.Companies.AnyAsync())
            db.Companies.Add(new CompanyProfile { Name = "Automotive ERP Development", ArabicName = "نظام إدارة أعمال السيارات - التطوير" });
        var branch = await db.Branches.Where(b => b.Code == "DEV" || b.Name == "Development Branch").OrderByDescending(b=>b.Code=="DEV").ThenBy(b=>b.Id).FirstOrDefaultAsync();
        if (branch is null)
        {
            branch = new Branch { Code = await MasterCodes.NextAsync(db,"Branches",CancellationToken.None), Name = "Development Branch", ArabicName = "فرع التطوير" };
            db.Branches.Add(branch);
            await db.SaveChangesAsync();
        }
        if (!branch.Active)
            throw new InvalidOperationException("The existing development branch is inactive.");
        if (!await db.UserBranches.AnyAsync(x => x.UserId == user.Id))
            db.UserBranches.Add(new UserBranch { BranchId = branch.Id, UserId = user.Id });
        // SRS defaults are neutral. An explicit local fixture mode may enable modules.
        if (!await db.BusinessSettings.AnyAsync())
        {
            var mode = configuration["DatabaseSetup:InitialBusinessMode"] ?? "Unconfigured";
            if (mode is not ("Unconfigured" or "GarageOnly" or "SparePartsOnly" or "Combined"))
                throw new InvalidOperationException("Invalid InitialBusinessMode.");
            var garage = mode is "GarageOnly" or "Combined";
            var parts = mode is "SparePartsOnly" or "Combined";
            db.BusinessSettings.Add(new BusinessSettings
            {
                Garage = garage, SpareParts = parts, Vehicle = garage,
                GeneralService = garage, Mechanical = garage, Electrical = garage,
                ComputerDiagnosis = garage, AirConditioning = garage, TyreWheel = garage,
                Battery = garage, BodyPaint = garage, WashDetailing = garage, MobileGarage = garage
            });
        }

        if (!await db.GeneralPreferences.AnyAsync(x => x.BranchId == branch.Id))
            db.GeneralPreferences.Add(new GeneralPreferences { BranchId = branch.Id });
        var kinds = await db.DocumentSeries.Where(x => x.BranchId == branch.Id).Select(x => x.Kind).ToListAsync();
        foreach (var kind in Enum.GetValues<DocumentKind>().Except(kinds))
            db.DocumentSeries.Add(MasterCodes.NewSeries(branch.Id,branch.Code.All(char.IsAsciiDigit)&&branch.Code.Length<=10?branch.Code:branch.Id.ToString(System.Globalization.CultureInfo.InvariantCulture),kind));
        if (!await db.PosTerminals.AnyAsync(x => x.BranchId == branch.Id))
            db.PosTerminals.Add(new PosTerminal { BranchId = branch.Id, Code = "1", Name = "Development POS" });
        var profiles = await db.PrintProfiles.Where(x => x.BranchId == branch.Id).Select(x => new { x.Kind, x.Code }).ToListAsync();
        foreach (var kind in Enum.GetValues<PrintKind>().Except(profiles.Select(x => x.Kind)))
        {
            var code = ((int)kind+1).ToString(System.Globalization.CultureInfo.InvariantCulture);
            if (profiles.All(x => x.Code != code))
                db.PrintProfiles.Add(new PrintProfile { BranchId = branch.Id, Code = code, Name = kind.ToString(), Kind = kind });
        }

        var defaults = new (LookupKind Kind, string Code, string Name, string ArabicName)[]
        {
            (LookupKind.Unit, "PCS", "Piece", "قطعة"), (LookupKind.Unit, "SET", "Set", "طقم"),
            (LookupKind.Unit, "BOX", "Box", "صندوق"), (LookupKind.PaymentType, "CASH", "Cash", "نقداً"),
            (LookupKind.PaymentType, "KNET", "KNET", "كي نت"), (LookupKind.PaymentType, "CARD", "Card", "بطاقة"),
            (LookupKind.PaymentType, "BANK", "Bank Transfer", "تحويل بنكي"), (LookupKind.PaymentType, "CREDIT", "Credit", "آجل")
        };
        foreach (var (kind, code, label, ar) in defaults)
            if (!await db.Lookups.AnyAsync(x => x.Kind == kind && x.Code == code))
                db.Lookups.Add(new LookupItem { Kind = kind, Code = code, Name = label, ArabicName = ar });

        await db.SaveChangesAsync();
        await transaction.CommitAsync();
        Console.WriteLine("Development company, branch, master data and administrator are initialized.");
    }

    private static void RequireSuccess(IdentityResult result)
    {
        if (!result.Succeeded)
            throw new InvalidOperationException(string.Join(", ", result.Errors.Select(error => error.Code)));
    }
}
