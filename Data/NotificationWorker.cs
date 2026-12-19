using Garage_spare_parts.Models;
using Microsoft.EntityFrameworkCore;
namespace Garage_spare_parts.Data;

// Disabled unless an explicitly enabled, idempotent HTTPS gateway is configured.
// Acceptance and verified provider delivery receipts remain separate.
public sealed class NotificationWorker(IServiceScopeFactory scopes,IConfiguration config,IHttpClientFactory clients,ILogger<NotificationWorker> logger):BackgroundService
{
 protected override async Task ExecuteAsync(CancellationToken stoppingToken)
 {
  while(!stoppingToken.IsCancellationRequested)
  {
   try
   {
    foreach(var channel in new[]{1,2,3})
    {
     var options=NotificationGatewayOptions.Read(config,channel);
     if(options==null)continue;
     await using var scope=scopes.CreateAsyncScope();
     var db=scope.ServiceProvider.GetRequiredService<AppDbContext>();
     if(!await db.BusinessSettings.AsNoTracking().AnyAsync(x=>x.Id==1&&x.Notifications,stoppingToken))continue;
     await db.Database.ExecuteSqlInterpolatedAsync($"EXEC dbo.EnqueueNotifications @Channel={channel}",stoppingToken);
     for(var count=0;count<10;count++)
     {
      var lease=Guid.NewGuid();
      var pending=await db.Database.SqlQuery<NotificationDelivery>($"EXEC dbo.ClaimNotification @Channel={channel},@LeaseToken={lease}").ToListAsync(stoppingToken);
      var row=pending.SingleOrDefault();
      if(row==null)break;
      var eligible=await db.Database.SqlQuery<int>($"""
       SELECT q.Id AS Value FROM dbo.NotificationQueue q JOIN dbo.NotificationRecipients e ON e.BranchId=q.BranchId AND e.Channel=q.Channel
       AND e.Kind=q.Kind AND e.SourceId=q.SourceId AND e.EventUtc=q.EventUtc AND e.Recipient=q.Recipient AND e.Arabic=q.Arabic
       WHERE q.Id={row.Id} AND q.Status=1 AND q.LeaseToken={lease} AND q.CreatedUtc>=e.EnabledUtc
       AND (q.CustomerId IS NULL OR EXISTS(SELECT 1 FROM dbo.NotificationConsents c WHERE c.CustomerId=q.CustomerId AND c.Channel=q.Channel AND c.Allowed=1 AND c.UpdatedUtc<=q.CreatedUtc AND (q.QueuedBy IS NOT NULL OR c.UpdatedUtc<=q.EventUtc)))
       """).AnyAsync(stoppingToken);
      NotificationGatewayResult result;
      if(!eligible)result=new(4,null,"Source, channel or consent no longer eligible");
      else
      {
       using var client=clients.CreateClient("NotificationGateway");
       result=await NotificationGateway.SendAsync(client,options,row,stoppingToken);
      }
      await db.Database.ExecuteSqlInterpolatedAsync($"""
       EXEC dbo.FinishNotification @Id={row.Id},@LeaseToken={lease},@Result={result.Status},@ProviderReference={result.ProviderReference},@ErrorCode={result.ErrorCode}
       """,stoppingToken);
     }
     if(options.StatusEndpoint!=null)
     {
      var receipts=await db.Database.SqlQuery<NotificationReceiptPoll>($"""
       SELECT Id,RequestKey,ProviderReference FROM dbo.NotificationQueue
       WHERE Channel={channel} AND Status=2 AND (DeliveryStatus IS NULL OR DeliveryStatus=0)
       AND (DeliveryCheckedUtc IS NULL OR DeliveryCheckedUtc<DATEADD(minute,-10,SYSUTCDATETIME()))
       """).OrderBy(x=>x.Id).Take(10).ToListAsync(stoppingToken);
      foreach(var receipt in receipts)
      {
       using var client=clients.CreateClient("NotificationGateway");
       var result=await NotificationGateway.CheckAsync(client,options,receipt,stoppingToken);
       await db.Database.ExecuteSqlInterpolatedAsync($"""
        UPDATE dbo.NotificationQueue SET DeliveryStatus=COALESCE({result.Status},DeliveryStatus),DeliveryCheckedUtc=SYSUTCDATETIME(),DeliveryError={result.Error}
        WHERE Id={receipt.Id} AND Status=2 AND RequestKey={receipt.RequestKey} AND ProviderReference={receipt.ProviderReference}
        AND (DeliveryStatus IS NULL OR DeliveryStatus=0)
        """,stoppingToken);
      }
     }
    }
   }
   catch(OperationCanceledException) when(stoppingToken.IsCancellationRequested){break;}
   catch(Exception ex){logger.LogWarning("Notification cycle failed: {Type}",ex.GetType().Name);}
   try{await Task.Delay(TimeSpan.FromSeconds(30),stoppingToken);}
   catch(OperationCanceledException) when(stoppingToken.IsCancellationRequested){break;}
  }
 }
}
