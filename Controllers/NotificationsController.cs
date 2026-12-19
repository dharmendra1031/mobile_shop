using Garage_spare_parts.Data;
using Garage_spare_parts.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
namespace Garage_spare_parts.Controllers;
[Authorize]
public sealed class NotificationsController(AppDbContext db,AccessControl access,IConfiguration config):Controller
{
 private int BranchId=>HttpContext.Session.GetInt32("BranchId")!.Value;
 private async Task<bool> Allowed()=>await access.IsAdminAsync()&&(await access.SettingsAsync())?.Notifications==true;
 [HttpGet]
 public async Task<IActionResult> Index(int page=1,CancellationToken ct=default)
 {
  if(!await Allowed())return Forbid();
  var channels=await db.Database.SqlQuery<NotificationChannelRow>($"SELECT Channel,Enabled,Automatic,StaffRecipient,StaffArabic FROM dbo.NotificationChannels WHERE BranchId={BranchId}").ToListAsync(ct);
  var candidates=await db.Database.SqlQuery<NotificationCandidate>($"""
   SELECT e.Channel,e.Kind,e.SourceId,e.CustomerId,e.EventUtc,e.Reference FROM dbo.NotificationRecipients e
   WHERE e.BranchId={BranchId} AND (e.Kind IN(8,9,10,11) OR e.EventUtc>=DATEADD(day,-7,SYSUTCDATETIME()))
   AND NOT EXISTS(SELECT 1 FROM dbo.NotificationQueue q WHERE q.BranchId=e.BranchId AND q.Channel=e.Channel AND q.Kind=e.Kind AND q.SourceId=e.SourceId AND q.EventUtc=e.EventUtc)
   """).OrderByDescending(x=>x.EventUtc).Take(100).ToListAsync(ct);
  page=Math.Clamp(page,1,100000);
  var listQuery=db.Database.SqlQuery<NotificationHistoryRow>($"""
   SELECT Id,Channel,Kind,Reference,CreatedUtc,Status,Attempts,ProviderReference,ErrorCode,AcceptedUtc,DeliveryStatus,DeliveryCheckedUtc,DeliveryError FROM dbo.NotificationQueue WHERE BranchId={BranchId}
   """).OrderByDescending(x=>x.Id);
        page=await Garage_spare_parts.Data.ListPaging.PrepareAsync(this,listQuery,page,ct);
        var history=await listQuery.Skip((page-1)*10).Take(11).ToListAsync(ct);
  return View(new NotificationsPage(channels,candidates,history.Take(10).ToList(),new[]{1,2,3}.Select(x=>NotificationGatewayOptions.Read(config,x)!=null).ToArray(),new[]{1,2,3}.Select(x=>NotificationGatewayOptions.Read(config,x)?.StatusEndpoint!=null).ToArray(),page,history.Count>10));
 }
 [HttpPost,ValidateAntiForgeryToken]
 public async Task<IActionResult> Configure(int channel,bool enabled,bool automatic,string? staffRecipient,bool staffArabic,bool confirmed,CancellationToken ct)
 {
  if(!await Allowed())return Forbid();
  staffRecipient=string.IsNullOrWhiteSpace(staffRecipient)?null:staffRecipient.Trim();
  if(!ModelState.IsValid||channel is <1 or >3||!confirmed||staffRecipient!=null&&NotificationGateway.Recipient(channel,staffRecipient)==null||
   enabled&&NotificationGatewayOptions.Read(config,channel)==null)return BadRequest();
  await using var tx=await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable,ct);
  await db.Database.ExecuteSqlInterpolatedAsync($"""
   UPDATE dbo.NotificationChannels WITH(UPDLOCK,HOLDLOCK) SET Enabled={enabled},Automatic={automatic},StaffRecipient={staffRecipient},StaffArabic={staffArabic},
    EnabledUtc=CASE WHEN Enabled=0 OR Automatic<>{automatic} OR ISNULL(StaffRecipient,N'')<>ISNULL({staffRecipient},N'') OR StaffArabic<>{staffArabic} THEN SYSUTCDATETIME() ELSE EnabledUtc END
   WHERE BranchId={BranchId} AND Channel={channel};
   IF @@ROWCOUNT=0 INSERT dbo.NotificationChannels(BranchId,Channel,Enabled,Automatic,EnabledUtc,StaffRecipient,StaffArabic)
   VALUES({BranchId},{channel},{enabled},{automatic},SYSUTCDATETIME(),{staffRecipient},{staffArabic});
   """,ct);
  db.AccessAudits.Add(new AccessAudit{ActorId=access.UserId,TargetId=BranchId,TargetType="Branch",Action="Notification channel configured",
   Details=System.Text.Json.JsonSerializer.Serialize(new{channel,enabled,automatic,StaffConfigured=staffRecipient!=null,staffArabic}),ChangedUtc=DateTime.UtcNow});
  await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);
  return RedirectToAction(nameof(Index));
 }
 [HttpGet]
 public async Task<IActionResult> Consent(int id,CancellationToken ct)
 {
  if(!await Allowed()||!await access.CanAsync("Customers","Edit"))return Forbid();
  var c=await db.Customers.AsNoTracking().SingleOrDefaultAsync(x=>x.Id==id,ct);
  if(c==null)return NotFound();
  var rows=await db.Database.SqlQuery<NotificationConsentRow>($"SELECT Channel,Recipient,Arabic,Allowed FROM dbo.NotificationConsents WHERE CustomerId={id}").ToListAsync(ct);
  return View(new ConsentPage(id,c.Name,c.WhatsApp,c.Mobile,c.Email,rows));
 }
 [HttpPost,ValidateAntiForgeryToken]
 public async Task<IActionResult> Consent(int id,int channel,bool allowed,bool arabic,bool confirmed,CancellationToken ct)
 {
  if(!await Allowed()||!await access.CanAsync("Customers","Edit"))return Forbid();
  if(!ModelState.IsValid||id<=0||channel is <1 or >3||!confirmed)return BadRequest();
  await using var tx=await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable,ct);
  var c=await db.Customers.AsNoTracking().SingleOrDefaultAsync(x=>x.Id==id,ct);
  if(c==null)return NotFound();
  var recipient=channel switch{1=>c.WhatsApp,2=>c.Mobile,_=>c.Email};
  if(allowed&&(!c.Active||NotificationGateway.Recipient(channel,recipient)==null))return BadRequest(UiText.Pick("Enter a valid customer contact before recording consent.","أدخل جهة اتصال صالحة قبل تسجيل الموافقة."));
  if(allowed)
  {
   await db.Database.ExecuteSqlInterpolatedAsync($"""
    UPDATE dbo.NotificationConsents WITH(UPDLOCK,HOLDLOCK) SET Recipient={recipient},Arabic={arabic},Allowed=1,UpdatedBy={access.UserId!.Value},UpdatedUtc=SYSUTCDATETIME()
    WHERE CustomerId={id} AND Channel={channel};
    IF @@ROWCOUNT=0 INSERT dbo.NotificationConsents(CustomerId,Channel,Recipient,Arabic,Allowed,UpdatedBy,UpdatedUtc)
    VALUES({id},{channel},{recipient},{arabic},1,{access.UserId!.Value},SYSUTCDATETIME());
    """,ct);
  }
  else await db.Database.ExecuteSqlInterpolatedAsync($"UPDATE dbo.NotificationConsents SET Allowed=0,UpdatedBy={access.UserId!.Value},UpdatedUtc=SYSUTCDATETIME() WHERE CustomerId={id} AND Channel={channel}",ct);
  db.AccessAudits.Add(new AccessAudit{ActorId=access.UserId,TargetId=id,TargetType="Customer",Action=allowed?"Notification consent confirmed":"Notification consent revoked",
   Details=System.Text.Json.JsonSerializer.Serialize(new{channel,allowed,arabic}),ChangedUtc=DateTime.UtcNow});
  await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);
  return RedirectToAction(nameof(Consent),new{id});
 }
 [HttpPost,ValidateAntiForgeryToken]
 public async Task<IActionResult> Enqueue(int channel,int kind,int sourceId,DateTime eventUtc,bool confirmed,CancellationToken ct)
 {
  if(!await Allowed())return Forbid();
  if(!ModelState.IsValid||channel is <1 or >3||kind is <1 or >12||sourceId<=0||!confirmed||NotificationGatewayOptions.Read(config,channel)==null)return BadRequest();
  try{await db.Database.ExecuteSqlInterpolatedAsync($"EXEC dbo.EnqueueNotifications @Channel={channel},@BranchId={BranchId},@Kind={kind},@SourceId={sourceId},@EventUtc={eventUtc},@UserId={access.UserId!.Value}",ct);}
  catch(SqlException ex) when(ex.Number is >=52200 and <=52204 or 1205 or 2601 or 2627){TempData["NotificationError"]=UiText.Pick("Queue not changed. Reload current event and consent.","لم تتغير قائمة الإرسال. أعد تحميل الحدث والموافقة.");}
  return RedirectToAction(nameof(Index));
 }
 [HttpPost,ValidateAntiForgeryToken]
 public async Task<IActionResult> Retry(int id,bool confirmed,CancellationToken ct)
 {
  if(!await Allowed())return Forbid();
  if(id<=0||!confirmed)return BadRequest();
  await using var tx=await db.Database.BeginTransactionAsync(ct);
  var changed=await db.Database.ExecuteSqlInterpolatedAsync($"""
   UPDATE q SET Status=0,Attempts=0,NextUtc=SYSUTCDATETIME(),ErrorCode=NULL
   FROM dbo.NotificationQueue q WHERE q.Id={id} AND q.BranchId={BranchId} AND q.Status=3
   AND EXISTS(SELECT 1 FROM dbo.NotificationRecipients e WHERE e.BranchId=q.BranchId AND e.Channel=q.Channel AND e.Kind=q.Kind
   AND e.SourceId=q.SourceId AND e.EventUtc=q.EventUtc AND e.Recipient=q.Recipient AND e.Arabic=q.Arabic AND q.CreatedUtc>=e.EnabledUtc)
   AND (q.CustomerId IS NULL OR EXISTS(SELECT 1 FROM dbo.NotificationConsents c WHERE c.CustomerId=q.CustomerId AND c.Channel=q.Channel AND c.Allowed=1 AND c.UpdatedUtc<=q.CreatedUtc AND (q.QueuedBy IS NOT NULL OR c.UpdatedUtc<=q.EventUtc)))
   """,ct);
  if(changed!=1)return BadRequest();
  db.AccessAudits.Add(new AccessAudit{ActorId=access.UserId,TargetId=id,TargetType="Notification",Action="Notification retry authorized",ChangedUtc=DateTime.UtcNow});
  await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);
  return RedirectToAction(nameof(Index));
 }
}
