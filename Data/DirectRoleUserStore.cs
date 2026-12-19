using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace Garage_spare_parts.Data;

// The user editor assigns exactly one required role directly on the user.
public sealed class DirectRoleUserStore(AppDbContext db, IdentityErrorDescriber errors)
    : UserStore<AppUser, IdentityRole<int>, AppDbContext, int>(db, errors)
{
    public override async Task<IList<string>> GetRolesAsync(AppUser user, CancellationToken cancellationToken = default) =>
        await Context.Roles.Where(r => r.Id == user.RoleId && r.Name != null).Select(r => r.Name!).ToListAsync(cancellationToken);

    public override Task<bool> IsInRoleAsync(AppUser user, string normalizedRoleName, CancellationToken cancellationToken = default) =>
        Context.Roles.AnyAsync(r => r.Id == user.RoleId && r.NormalizedName == normalizedRoleName, cancellationToken);

    public override async Task<IList<AppUser>> GetUsersInRoleAsync(string normalizedRoleName, CancellationToken cancellationToken = default) =>
        await Context.Users.Where(u => Context.Roles.Any(r => r.Id == u.RoleId && r.NormalizedName == normalizedRoleName)).ToListAsync(cancellationToken);

    public override Task AddToRoleAsync(AppUser user, string normalizedRoleName, CancellationToken cancellationToken = default) =>
        throw new NotSupportedException("Assign the required RoleId before saving the user.");

    public override Task RemoveFromRoleAsync(AppUser user, string normalizedRoleName, CancellationToken cancellationToken = default) =>
        throw new NotSupportedException("Replace the required RoleId in the user editor.");
}
