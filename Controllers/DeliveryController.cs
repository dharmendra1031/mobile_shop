using System.Data;
using Garage_spare_parts.Data;
using Garage_spare_parts.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
namespace Garage_spare_parts.Controllers;
[Authorize]
public sealed class DeliveryController(AppDbContext db,AccessControl access):Controller
{
 private int BranchId=>HttpContext.Session.GetInt32("BranchId")!.Value;
 private IQueryable<SalesDeliveryInvoice> Invoices()=>db.Database.SqlQuery<SalesDeliveryInvoice>($"""
 SELECT i.Id,i.Number,i.CustomerName,i.PostedUtc,i.JobCardId,j.Number JobNumber,j.Status JobStatus,v.Number Vehicle,
 CONVERT(bit,CASE WHEN EXISTS(SELECT 1 FROM dbo.SalesLines l WHERE l.InvoiceId=i.Id AND l.Quantity>COALESCE((SELECT SUM(r.Quantity) FROM dbo.SalesReturnLines r WHERE r.InvoiceId=l.InvoiceId AND r.LineId=l.Id),0)) THEN 1 ELSE 0 END) HasItems,
 CONVERT(bit,CASE WHEN EXISTS(SELECT 1 FROM dbo.SalesDeliveries d WHERE d.InvoiceId=i.Id AND d.ReversedUtc IS NULL) THEN 1 ELSE 0 END) Delivered
 FROM dbo.SalesInvoices i LEFT JOIN dbo.JobCards j ON j.Id=i.JobCardId LEFT JOIN dbo.Vehicles v ON v.Id=j.VehicleId WHERE i.BranchId={BranchId}
 """);
 private async Task<bool> ModeAllowed(bool workshop)
 {
    var settings=await access.SettingsAsync();
    return settings!=null && (workshop ? settings.Garage && await access.CanAsync("JobCards","View") : settings.SpareParts);
 }
 [HttpGet]
 public async Task<IActionResult> Index(string? q,string status="pending",int page=1,CancellationToken ct=default,bool workshop=false)
 {
  if(!await access.CanAsync("Sales","View") || !await ModeAllowed(workshop))return Forbid();
  q=q?.Trim();if(!ModelState.IsValid||q?.Length>150||status is not ("pending" or "delivered" or "all"))return BadRequest();
  page=Math.Clamp(page,1,100000);var query=Invoices().Where(i=>workshop?i.JobCardId!=null:i.JobCardId==null);
  if(!string.IsNullOrEmpty(q))query=query.Where(x=>x.Number.StartsWith(q)||(x.CustomerName!=null&&x.CustomerName.StartsWith(q))||(x.JobNumber!=null&&x.JobNumber.StartsWith(q))||(x.Vehicle!=null&&x.Vehicle.StartsWith(q)));
  if(status=="pending")query=query.Where(x=>x.HasItems&&!x.Delivered&&(!workshop||x.JobStatus==10));else if(status=="delivered")query=query.Where(x=>x.Delivered);
  var listQuery=query.OrderByDescending(x=>x.Id);
        page=await Garage_spare_parts.Data.ListPaging.PrepareAsync(this,listQuery,page,ct);
        var rows=await listQuery.Skip((page-1)*10).Take(11).ToListAsync(ct);
  return View(new SalesDeliveryList(q,status,page,rows.Count>10,rows.Take(10).ToList(),workshop));
 }
 [HttpGet]
 public async Task<IActionResult> Details(int id,int page=1,CancellationToken ct=default)
 {
  if(!await access.CanAsync("Sales","View"))return Forbid();
  var invoice=await Invoices().SingleOrDefaultAsync(x=>x.Id==id,ct);if(invoice==null)return NotFound();
  if(!await ModeAllowed(invoice.JobCardId.HasValue))return Forbid();
  page=Math.Clamp(page,1,100000);
  var listQuery=db.Database.SqlQuery<SalesDeliveryRow>($"""
   SELECT d.Id,d.ReceivedBy,d.Note,d.PostedUtc,u.UserName,d.ReversedUtc,r.UserName ReverseUser,d.ReverseNote
   FROM dbo.SalesDeliveries d JOIN dbo.SalesInvoices i ON i.Id=d.InvoiceId JOIN dbo.Users u ON u.UserId=d.UserId LEFT JOIN dbo.Users r ON r.UserId=d.ReversedBy WHERE i.Id={id} AND i.BranchId={BranchId}
   """).OrderByDescending(x=>x.Id);
        page=await Garage_spare_parts.Data.ListPaging.PrepareAsync(this,listQuery,page,ct);
        var rows=await listQuery.Skip((page-1)*10).Take(11).ToListAsync(ct);
  return View(new SalesDeliveryPage(invoice,rows.Take(10).ToList(),await access.CanAsync("Sales","Post") && (!invoice.JobCardId.HasValue || invoice.JobStatus==10 && await access.CanAsync("JobCards","Approve")),!invoice.JobCardId.HasValue && await access.CanAsync("Sales","Reverse"),page,rows.Count>10,await access.CanAsync("Reports","Print")));
 }
 [HttpGet]
 public async Task<IActionResult> Print(int id,int deliveryId,CancellationToken ct)
 {
  if(!ModelState.IsValid||id<=0||deliveryId<=0)return BadRequest();
  if(!await access.CanAsync("Sales","View")||!await access.CanAsync("Reports","Print"))return Forbid();
  var invoice=await Invoices().SingleOrDefaultAsync(x=>x.Id==id,ct);
  if(invoice==null)return NotFound();
  if(!await ModeAllowed(invoice.JobCardId.HasValue))return Forbid();
  var d=await db.Database.SqlQuery<SalesDeliveryRow>($"""
   SELECT d.Id,d.ReceivedBy,d.Note,d.PostedUtc,u.UserName,d.ReversedUtc,r.UserName ReverseUser,d.ReverseNote
   FROM dbo.SalesDeliveries d JOIN dbo.SalesInvoices i ON i.Id=d.InvoiceId JOIN dbo.Users u ON u.UserId=d.UserId
   LEFT JOIN dbo.Users r ON r.UserId=d.ReversedBy WHERE i.Id={id} AND i.BranchId={BranchId} AND d.Id={deliveryId}
   """).SingleOrDefaultAsync(ct);
  if(d==null)return NotFound();
  var company=await db.Companies.AsNoTracking().SingleOrDefaultAsync(x=>x.Id==1,ct);
  var branch=await db.Branches.AsNoTracking().SingleAsync(x=>x.Id==BranchId,ct);
  var rows=new List<object[]>();
  void Add(string label,string value,string note="")=>rows.Add(new object[]{label,value,note,0m,DBNull.Value,DBNull.Value});
  Add(UiText.Pick("Invoice","الفاتورة"),invoice.Number);
  Add(UiText.Get("Customer"),invoice.CustomerName??"—");
  if(invoice.JobCardId.HasValue){Add(UiText.Pick("Job card","بطاقة العمل"),invoice.JobNumber??"—");Add(UiText.Pick("Vehicle","المركبة"),invoice.Vehicle??"—");}
  Add(UiText.Pick("Received by","استلم بواسطة"),d.ReceivedBy,d.Note);
  Add(UiText.Pick("Delivered at","وقت التسليم"),d.PostedUtc.AddHours(3).ToString("dd-MM-yyyy HH:mm"),d.UserName);
  if(d.ReversedUtc.HasValue)Add(UiText.Pick("Reversed","معكوس"),d.ReversedUtc.Value.AddHours(3).ToString("dd-MM-yyyy HH:mm"),(d.ReverseUser??"")+" "+d.ReverseNote);
  var title=invoice.JobCardId.HasValue?UiText.Pick("Vehicle delivery record","سجل تسليم المركبة"):UiText.Pick("Parts delivery record","سجل تسليم القطع");
  var pdf=SupplierStatementPdf.RenderTable(title,invoice.Number,d.ReversedUtc.HasValue?UiText.Pick("Reversed","معكوس"):UiText.Pick("Delivered","تم التسليم"),
   UiText.Pick("Handover evidence; not a payment receipt","إثبات التسليم؛ ليس إيصال دفع"),
   [UiText.Pick("Field","الحقل"),UiText.Pick("Value","القيمة"),UiText.Pick("Notes","الملاحظات"),"—","—","—"],rows,company,branch,User.Identity?.Name??"",textOnly:true);
  db.AccessAudits.Add(new AccessAudit{ActorId=access.UserId,TargetId=deliveryId,TargetType="SalesDelivery",Action="Delivery print prepared",Details=invoice.Number,ChangedUtc=DateTime.UtcNow});
  await db.SaveChangesAsync(ct);
  Response.Headers.CacheControl="no-store";
  return File(pdf,"application/pdf");
 }
 [HttpPost,ValidateAntiForgeryToken]
 public Task<IActionResult> Confirm(int id,string receivedBy,string note,Guid token,bool confirmed,CancellationToken ct)=>Save(id,receivedBy,note,token,confirmed,null,ct);
 [HttpPost,ValidateAntiForgeryToken]
 public Task<IActionResult> Reverse(int id,int originalId,string note,Guid token,bool confirmed,CancellationToken ct)=>Save(id,null,note,token,confirmed,originalId,ct);
 private async Task<IActionResult> Save(int id,string? receivedBy,string note,Guid token,bool confirmed,int? original,CancellationToken ct)
 {
  if(!ModelState.IsValid||!confirmed||id<=0||token==Guid.Empty||string.IsNullOrWhiteSpace(note)||note.Length>250||(original.HasValue?original.Value<=0:string.IsNullOrWhiteSpace(receivedBy)||receivedBy.Length>150))return BadRequest();
  if(!await access.CanAsync("Sales","Post")||!await access.CanAsync("Sales","View")||original.HasValue&&!await access.CanAsync("Sales","Reverse"))return Forbid();
  var invoice=await Invoices().SingleOrDefaultAsync(x=>x.Id==id,ct);
  if(invoice==null)return NotFound();
  if(!await ModeAllowed(invoice.JobCardId.HasValue)||invoice.JobCardId.HasValue&&(original.HasValue||!await access.CanAsync("JobCards","Approve")))return Forbid();
  try{
   await db.Database.OpenConnectionAsync(ct);
   await using var cmd=db.Database.GetDbConnection().CreateCommand();cmd.CommandText="dbo.PostSalesDelivery";cmd.CommandType=CommandType.StoredProcedure;
   cmd.Parameters.Add(new SqlParameter("@BranchId",BranchId));cmd.Parameters.Add(new SqlParameter("@UserId",access.UserId!.Value));cmd.Parameters.Add(new SqlParameter("@InvoiceId",id));cmd.Parameters.Add(new SqlParameter("@ReceivedBy",SqlDbType.NVarChar,150){Value=(object?)receivedBy?.Trim()??DBNull.Value});cmd.Parameters.Add(new SqlParameter("@Note",SqlDbType.NVarChar,250){Value=note.Trim()});cmd.Parameters.Add(new SqlParameter("@Token",token));cmd.Parameters.Add(new SqlParameter("@OriginalId",SqlDbType.Int){Value=(object?)original??DBNull.Value});
   await cmd.ExecuteScalarAsync(ct);TempData["Message"]=UiText.Pick("Delivery record saved.","حفظ سجل التسليم.");
  }catch(SqlException e) when(e.Number is >=52820 and <=52824 or 2601 or 2627 or 1205 or 1222){TempData["DeliveryError"]=UiText.Pick("Delivery rejected. Check invoice, quality, payment or credit policy, and permissions.","رفض التسليم. تحقق من الفاتورة والجودة والدفع أو سياسة الآجل والصلاحيات.");}
  finally{await db.Database.CloseConnectionAsync();}
  return RedirectToAction(nameof(Details),new{id});
 }
}
