using Microsoft.EntityFrameworkCore;

namespace Garage_spare_parts.Data;

public static class UserMobileRules
{
    // No active/branch filter: a number belongs to at most one user throughout the company.
    public static IQueryable<AppUser> Conflicts(IQueryable<AppUser> users, int userId, string? mobile) =>
        users.Where(x => mobile != null && x.Id != userId && x.Mobile == mobile);

    public static async Task<bool> LockAsync(AppDbContext db, CancellationToken ct)
    {
        if (db.Database.CurrentTransaction == null)
            throw new InvalidOperationException("User mobile validation requires a transaction.");
        // All User Master saves use the same transaction-owned application lock.
        var result = await db.Database.SqlQueryRaw<int>("""
            DECLARE @result int;
            EXEC @result = sys.sp_getapplock
                @Resource=N'GarageERP:UserMobile', @LockMode='Exclusive',
                @LockOwner='Transaction', @LockTimeout=10000;
            SELECT @result AS [Value];
            """).ToListAsync(ct);
        return result.Single() >= 0;
    }
}
