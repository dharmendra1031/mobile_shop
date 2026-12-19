using Garage_spare_parts.Models;
using Microsoft.EntityFrameworkCore;
namespace Garage_spare_parts.Data;
public static class ReportBranchScope
{
 public static async Task<IReadOnlyList<Branch>> Branches(AppDbContext db,AccessControl access,int current,CancellationToken ct)
 {
  if(!await access.CanAsync("Reports","Consolidated"))return await db.Branches.AsNoTracking().Where(b=>b.Id==current&&b.Active).ToListAsync(ct);
  var admin=await access.IsAdminAsync();var user=access.UserId;
  return await db.Branches.AsNoTracking().Where(b=>b.Active&&(admin||db.UserBranches.Any(u=>u.UserId==user&&u.BranchId==b.Id))).OrderBy(b=>b.Code).ToListAsync(ct);
 }
}
