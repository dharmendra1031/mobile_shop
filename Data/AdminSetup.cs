using Garage_spare_parts.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace Garage_spare_parts.Data;

public static class AdminSetup
{
    public static async Task CreateAsync(IServiceProvider services, IConfiguration config)
    {
        var name = config["Admin:UserName"];
        var password = config["Admin:Password"];
        if (string.IsNullOrWhiteSpace(name) || string.IsNullOrWhiteSpace(password))
            throw new InvalidOperationException("Configure Admin:UserName and Admin:Password privately first.");
        using var scope = services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();
        var roles = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole<int>>>();
        await using var transaction = await db.Database.BeginTransactionAsync();
        if (await users.FindByNameAsync(name) != null)
            throw new InvalidOperationException("This user already exists. No account was changed.");
        var branchCode = config["Admin:BranchCode"]?.Trim();
        var branches = await db.Branches.Where(b => b.Active && (branchCode == null || b.Code == branchCode))
            .Select(b => b.Id).Take(2).ToArrayAsync();
        if (branches.Length != 1)
            throw new InvalidOperationException("Configure Admin:BranchCode to identify one active branch.");
        if (!await roles.RoleExistsAsync("Admin"))
            Check(await roles.CreateAsync(new IdentityRole<int>("Admin")));
        var role = await roles.FindByNameAsync("Admin") ?? throw new InvalidOperationException("Admin role is missing.");
        var user = new AppUser { UserName = name, RoleId = role.Id, LockoutEnabled = true };
        Check(await users.CreateAsync(user, password));
        db.UserBranches.Add(new UserBranch { UserId = user.Id, BranchId = branches[0] });
        if (!await db.BusinessSettings.AnyAsync())
            db.BusinessSettings.Add(new BusinessSettings());
        await db.SaveChangesAsync();
        await transaction.CommitAsync();
        Console.WriteLine("Administrator created. Remove the bootstrap password from configuration.");
    }

    private static void Check(IdentityResult result)
    {
        if (!result.Succeeded)
            throw new InvalidOperationException(string.Join("; ", result.Errors.Select(x => x.Description)));
    }
}
