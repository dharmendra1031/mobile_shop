using System.Security.Claims;
using Garage_spare_parts.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace Garage_spare_parts.Data;
public static class RolePermissionStore
{
    public static async Task<string[]> ReadAsync(AppDbContext db,int roleId,CancellationToken ct=default)
    {
        var rows=await (from p in db.RolePermissionRows.AsNoTracking()
                        join m in db.PermissionModules.AsNoTracking() on p.ModuleId equals m.ModuleId
                        where p.RoleId==roleId
                        select new { Row=p,m.ModuleCode }).ToListAsync(ct);
        return rows.SelectMany(x=>PermissionMatrix.Expand(x.ModuleCode,x.Row)).Distinct(StringComparer.Ordinal).ToArray();
    }
    // Caller owns the audited role edit transaction and optimistic concurrency check.
    public static async Task ReplaceAsync(AppDbContext db,int roleId,string[] permissions,CancellationToken ct)
    {
        var desired=PermissionMatrix.Build(roleId,permissions).ToDictionary(x=>x.ModuleId);
        var current=await db.RolePermissionRows.Where(x=>x.RoleId==roleId).ToListAsync(ct);
        foreach(var row in current)
        {
            if(desired.Remove(row.ModuleId,out var updated))
                db.Entry(row).CurrentValues.SetValues(updated);
            else
                db.RolePermissionRows.Remove(row);
        }
        db.RolePermissionRows.AddRange(desired.Values);
    }
}
public sealed class DirectPermissionRoleStore(AppDbContext db,IdentityErrorDescriber errors)
    : RoleStore<IdentityRole<int>,AppDbContext,int>(db,errors)
{
    public override async Task<IList<Claim>> GetClaimsAsync(IdentityRole<int> role,CancellationToken cancellationToken=default)
        => (await RolePermissionStore.ReadAsync(db,role.Id,cancellationToken))
            .Select(p=>new Claim(PermissionCatalog.ClaimType,p)).ToList();
    public override Task AddClaimAsync(IdentityRole<int> role,Claim claim,CancellationToken cancellationToken=default)
        => throw new NotSupportedException("Use the audited role permission editor.");
    public override Task RemoveClaimAsync(IdentityRole<int> role,Claim claim,CancellationToken cancellationToken=default)
        => throw new NotSupportedException("Use the audited role permission editor.");
}
