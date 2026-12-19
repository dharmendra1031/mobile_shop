using System.Globalization;
using System.Security.Claims;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;

namespace Garage_spare_parts.Data;

// The ERP authorizes business actions using current database role permissions,
// not per-user claims or permission claims cached in cookies.
public sealed class RolePrincipalFactory(UserManager<AppUser> users, IOptions<IdentityOptions> options)
    : IUserClaimsPrincipalFactory<AppUser>
{
    public async Task<ClaimsPrincipal> CreateAsync(AppUser user)
    {
        ArgumentNullException.ThrowIfNull(user);
        var types = options.Value.ClaimsIdentity;
        var identity = new ClaimsIdentity(IdentityConstants.ApplicationScheme, types.UserNameClaimType, types.RoleClaimType);
        identity.AddClaim(new Claim(types.UserIdClaimType, user.Id.ToString(CultureInfo.InvariantCulture)));
        identity.AddClaim(new Claim(types.UserNameClaimType, user.UserName ?? throw new InvalidOperationException("User name is missing.")));
        identity.AddClaim(new Claim(types.SecurityStampClaimType, user.SecurityStamp ?? throw new InvalidOperationException("Security stamp is missing.")));
        foreach (var role in await users.GetRolesAsync(user))
            identity.AddClaim(new Claim(types.RoleClaimType, role));
        return new ClaimsPrincipal(identity);
    }
}
