using Garage_spare_parts.Data;
using Garage_spare_parts.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Garage_spare_parts.Controllers;

[Authorize(Roles = "Admin")]
public sealed class AuditController(AppDbContext db,AccessControl access):Controller
{
    [HttpGet]
    public async Task<IActionResult> Index(DateOnly? from,DateOnly? to,string? target,int? actorId,int? targetId,long? before,CancellationToken ct,int page=1)
    {
        // Legacy audit entries do not all have a branch identifier. Only the system administrator may see global history.
        if(!await access.IsAdminAsync()) return Forbid();
        var today=DateOnly.FromDateTime(DateTime.UtcNow.AddHours(3));
        var first=from??today.AddDays(-6);
        var last=to??today;
        target=string.IsNullOrWhiteSpace(target)?null:target.Trim();
        if(!ModelState.IsValid || first.Year<1900 || first>last || last>today ||
            last.DayNumber-first.DayNumber>366 || target?.Length>20 || actorId is <=0 || targetId is <=0 || before is <=0)
            return BadRequest();
        var start=first.ToDateTime(TimeOnly.MinValue).AddHours(-3);
        var end=last.AddDays(1).ToDateTime(TimeOnly.MinValue).AddHours(-3);
        var query=db.AccessAudits.AsNoTracking().Where(x=>x.ChangedUtc>=start && x.ChangedUtc<end);
        var targetTypes=await query.Where(x=>x.TargetType!=null && x.TargetType!="").Select(x=>x.TargetType!).Distinct().OrderBy(x=>x).ToListAsync(ct);
        if(target!=null && !targetTypes.Contains(target))targetTypes.Add(target);
        var actorIds=query.Where(x=>x.ActorId.HasValue).Select(x=>x.ActorId!.Value).Distinct();
        var actors=await (from id in actorIds
                          join u in db.Users.AsNoTracking() on id equals u.Id into matches
                          from u in matches.DefaultIfEmpty()
                          orderby u.UserName,id
                          select new AuditActorOption(id,u.UserName,u.Name,u.ArabicName)).ToListAsync(ct);
        if(actorId.HasValue && !actors.Any(x=>x.Id==actorId.Value))
            actors.Add(new AuditActorOption(actorId.Value,null,null,null));
        if(target!=null) query=query.Where(x=>x.TargetType==target);
        if(actorId.HasValue) query=query.Where(x=>x.ActorId==actorId);
        if(targetId.HasValue) query=query.Where(x=>x.TargetId==targetId);
        if(before.HasValue) query=query.Where(x=>x.Id<before);
        var listQuery=(from audit in query
                        join user in db.Users.AsNoTracking() on audit.ActorId equals (int?)user.Id into users
                        from user in users.DefaultIfEmpty()
                        orderby audit.Id descending
                        select new AuditHistoryRow(audit.Id,audit.ChangedUtc,audit.ActorId,user.UserName,audit.TargetType,audit.TargetId,audit.Action,audit.Details,user.Name,user.ArabicName))
                       ;
        page=await Garage_spare_parts.Data.ListPaging.PrepareAsync(this,listQuery,page,ct);
        var rows=await listQuery.Skip((page-1)*10).Take(10).ToListAsync(ct);
        Response.Headers.CacheControl="no-store";
        return View(new AuditHistoryPage(first,last,target,actorId,targetId,rows,null,targetTypes,actors));
    }
}
