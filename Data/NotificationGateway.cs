using System.Net.Http.Headers;
using System.Net.Mail;
using System.Net.Http.Json;
using Garage_spare_parts.Models;
namespace Garage_spare_parts.Data;

public sealed record NotificationGatewayOptions(Uri Endpoint,string Token,Uri? StatusEndpoint=null)
{
 public static NotificationGatewayOptions? Read(IConfiguration config,int channel)
 {
  var section=config.GetSection("Notifications:Channels:"+channel);
  if(!section.GetValue<bool>("Enabled")||!section.GetValue<bool>("IdempotencySupported")||
      !Uri.TryCreate(section["Endpoint"],UriKind.Absolute,out var uri)||uri.Scheme!="https"||!string.IsNullOrEmpty(uri.UserInfo)||
      !string.IsNullOrEmpty(uri.Query)||string.IsNullOrWhiteSpace(section["Token"])||section["Token"]!.Any(c=>char.IsWhiteSpace(c)||char.IsControl(c)))return null;
  Uri? status=null;
  if(Uri.TryCreate(section["StatusEndpoint"],UriKind.Absolute,out var candidate)&&candidate.Scheme=="https"&&candidate.Host==uri.Host&&candidate.Port==uri.Port&&
      string.IsNullOrEmpty(candidate.UserInfo)&&string.IsNullOrEmpty(candidate.Query)&&string.IsNullOrEmpty(candidate.Fragment))status=candidate;
  return new(uri,section["Token"]!,status);
 }
}
public sealed record NotificationGatewayResult(int Status,string? ProviderReference,string? ErrorCode);
public static class NotificationGateway
{
 public static string? Recipient(int channel,string? raw)
 {
  if(string.IsNullOrWhiteSpace(raw))return null;
  raw=raw.Trim();
  if(channel is 1 or 2)
  {
   if(raw.Length==8&&raw.All(char.IsAsciiDigit))return "+965"+raw;
   if(raw.Length is >=9 and <=16&&raw[0]=='+'&&raw.Skip(1).All(char.IsAsciiDigit)&&raw[1]!='0')return raw;
   return null;
  }
  if(channel!=3||raw.Length>150||!MailAddress.TryCreate(raw,out var address)||address.Address!=raw)return null;
  return address.Address;
 }
 public static int? ParseDeliveryStatus(string? value)=>value switch {"pending"=>0,"delivered"=>1,"undeliverable"=>2,_=>null};
 public static async Task<NotificationReceiptResult> CheckAsync(HttpClient client,NotificationGatewayOptions options,NotificationReceiptPoll row,CancellationToken ct)
 {
  if(options.StatusEndpoint==null)return new(null,"Status endpoint not configured");
  using var request=new HttpRequestMessage(HttpMethod.Post,options.StatusEndpoint);
  request.Headers.Authorization=new AuthenticationHeaderValue("Bearer",options.Token);
  request.Content=JsonContent.Create(new{requestKey=row.RequestKey,providerReference=row.ProviderReference});
  try
  {
   using var response=await client.SendAsync(request,HttpCompletionOption.ResponseHeadersRead,ct);
   if(!response.IsSuccessStatusCode)return new(null,"HTTP "+(int)response.StatusCode);
   if(!response.Headers.TryGetValues("X-Message-Id",out var ids)||ids.SingleOrDefault()!=row.ProviderReference||
      !response.Headers.TryGetValues("X-Request-Key",out var keys)||!Guid.TryParse(keys.SingleOrDefault(),out var key)||key!=row.RequestKey||
      !response.Headers.TryGetValues("X-Delivery-Status",out var states)||ParseDeliveryStatus(states.SingleOrDefault()) is not int status)
      return new(null,"Unverified gateway status response");
   return new(status,null);
  }
  catch(HttpRequestException){return new(null,"Status connection failed");}
  catch(OperationCanceledException) when(!ct.IsCancellationRequested){return new(null,"Status timeout");}
  catch(InvalidOperationException){return new(null,"Invalid gateway status headers");}
 }
 public static async Task<NotificationGatewayResult> SendAsync(HttpClient client,NotificationGatewayOptions options,NotificationDelivery row,CancellationToken ct)
 {
  var recipient=Recipient(row.Channel,row.Recipient);
  if(recipient==null)return new(4,null,"Invalid recipient");
  using var req=new HttpRequestMessage(HttpMethod.Post,options.Endpoint);
  req.Headers.Authorization=new AuthenticationHeaderValue("Bearer",options.Token);
  req.Headers.Add("Idempotency-Key",row.RequestKey.ToString("D"));
  req.Content=JsonContent.Create(new{channel=row.Channel,recipient,templateKey="garage-event-"+row.Kind,language=row.Arabic?"ar":"en",
    reference=row.Reference,message=NotificationText.Event(row.Kind,row.Arabic)+" — "+row.Reference});
  try
  {
   using var response=await client.SendAsync(req,HttpCompletionOption.ResponseHeadersRead,ct);
   if(response.IsSuccessStatusCode)
   {
    var providerId=response.Headers.TryGetValues("X-Message-Id",out var values)?values.FirstOrDefault():null;
    return !string.IsNullOrWhiteSpace(providerId)&&providerId.Length<=150?new(2,providerId,null):new(3,null,"Gateway reference missing; verify acceptance");
   }
   var code=(int)response.StatusCode;
   return new(code==429||code>=500?0:3,null,"HTTP "+code);
  }
  catch(HttpRequestException){return new(0,null,"Gateway connection failed");}
  catch(OperationCanceledException) when(!ct.IsCancellationRequested){return new(0,null,"Gateway timeout");}
 }
}
