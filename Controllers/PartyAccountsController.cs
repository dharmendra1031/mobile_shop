using Garage_spare_parts.Data;
using Garage_spare_parts.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Data.SqlClient;
using System.Data;
namespace Garage_spare_parts.Controllers;
[Authorize]
public sealed class PartyAccountsController(AppDbContext db,AccessControl access):Controller
{
 private int BranchId=>HttpContext.Session.GetInt32("BranchId")!.Value;
 private static string Module(bool supplier)=>supplier?"SupplierAccounts":"CustomerAccounts";
 private Task<string?> Name(bool supplier,int partyId,CancellationToken ct)=>supplier
   ?db.Suppliers.AsNoTracking().Where(x=>x.Id==partyId).Select(x=>x.Code+" — "+x.Name).SingleOrDefaultAsync(ct)
   :db.Customers.AsNoTracking().Where(x=>x.Id==partyId).Select(x=>x.Code+" — "+x.Name).SingleOrDefaultAsync(ct);
 private IQueryable<PartyAccountRow> Entries(bool supplier,int partyId)=>db.Database.SqlQuery<PartyAccountRow>($"""
 SELECT e.Id,e.Kind,e.Amount,e.OpeningId,e.PaymentCode,e.Note,e.OriginalId,e.PostedUtc,CONVERT(bit,CASE WHEN EXISTS(SELECT 1 FROM dbo.PartyAccountEntries r WHERE r.OriginalId=e.Id) THEN 1 ELSE 0 END) Reversed
 FROM dbo.PartyAccountEntries e WHERE e.BranchId={BranchId} AND (({supplier}=1 AND e.SupplierId={partyId}) OR ({supplier}=0 AND e.CustomerId={partyId}))
 """);
 [HttpGet]
 public async Task<IActionResult> Index(bool supplier,int? partyId,int page=1,CancellationToken ct=default)
 {
  var m=Module(supplier);
  if(!await access.CanAsync(m,"View")) return Forbid();
  if(!ModelState.IsValid || partyId is <=0) return BadRequest();
  page=Math.Clamp(page,1,100000);
  var name=partyId is int id?await Name(supplier,id,ct):null;
  if(partyId.HasValue && name is null) return NotFound();
  var rows=new List<PartyAccountRow>();
  if(partyId is int p){
    var listQuery=Entries(supplier,p).OrderByDescending(x=>x.Id);
    page=await Garage_spare_parts.Data.ListPaging.PrepareAsync(this,listQuery,page,ct);
    rows=await listQuery.Skip((page-1)*10).Take(11).ToListAsync(ct);
  }
  var types=await db.Lookups.AsNoTracking().Where(x=>x.Kind==LookupKind.PaymentType && x.Active && x.Code!="CREDIT").OrderBy(x=>x.Code).Take(100).ToListAsync(ct);
  var opening=partyId.HasValue?await db.Database.SqlQuery<OpeningBalanceChoice>($"""
   SELECT e.Id,CONVERT(decimal(28,3),e.Amount+CONVERT(decimal(28,3),COALESCE((SELECT SUM(s.Amount) FROM dbo.PartyAccountEntries s WHERE s.OpeningId=e.Id),0))) Balance
   FROM dbo.PartyAccountEntries e WHERE e.BranchId={BranchId} AND e.Kind=1 AND e.OriginalId IS NULL AND (({supplier}=1 AND e.SupplierId={partyId}) OR ({supplier}=0 AND e.CustomerId={partyId})) AND NOT EXISTS(SELECT 1 FROM dbo.PartyAccountEntries r WHERE r.OriginalId=e.Id)
   """).SingleOrDefaultAsync(ct):null;
  return View(new PartyAccountPage(supplier,partyId,name,rows.Take(10).ToList(),types,opening,await access.CanAsync(m,"Post"),await access.CanAsync(m,"Approve"),await access.CanAsync(m,"Reverse"),await access.CanAsync(m,"Print"),page,rows.Count>10));
 }
 [HttpPost]
 public async Task<IActionResult> Post(bool supplier,int partyId,int kind,decimal amount,int? paymentTypeId,string note,Guid token,bool confirmed,CancellationToken ct,int? openingId=null)
 {
  if(!ModelState.IsValid || !confirmed || partyId<=0 || kind is <1 or >4 || token==Guid.Empty || amount==0 || amount!=decimal.Round(amount,3) || Math.Abs(amount)>999999999999999.999m || string.IsNullOrWhiteSpace(note) || note.Length>250) return BadRequest();
  if(!await access.CanAsync(Module(supplier),"Post") || (kind!=3 && !await access.CanAsync(Module(supplier),"Approve"))) return Forbid();
  return await Save(supplier,partyId,kind,kind==3?-Math.Abs(amount):amount,kind is 3 or 4?paymentTypeId:null,note,token,null,ct,kind==4?openingId:null);
 }
 [HttpPost]
 public async Task<IActionResult> Reverse(bool supplier,int partyId,int id,string note,Guid token,bool confirmed,CancellationToken ct)
 {
  if(!ModelState.IsValid || !confirmed || partyId<=0 || id<=0 || token==Guid.Empty || string.IsNullOrWhiteSpace(note) || note.Length>250) return BadRequest();
  if(!await access.CanAsync(Module(supplier),"Post") || !await access.CanAsync(Module(supplier),"Reverse")) return Forbid();
  return await Save(supplier,partyId,0,0,null,note,token,id,ct);
 }
 private async Task<IActionResult> Save(bool supplier,int partyId,int kind,decimal amount,int? method,string note,Guid token,int? original,CancellationToken ct,int? openingId=null)
 {
  await db.Database.OpenConnectionAsync(ct);
  try
  {
   await using var cmd=db.Database.GetDbConnection().CreateCommand();cmd.CommandType=CommandType.StoredProcedure;cmd.CommandText="dbo.PostPartyAccountEntry";
   cmd.Parameters.Add(new SqlParameter("@BranchId",BranchId));cmd.Parameters.Add(new SqlParameter("@UserId",access.UserId!.Value));
   cmd.Parameters.Add(new SqlParameter("@Supplier",supplier));cmd.Parameters.Add(new SqlParameter("@PartyId",partyId));cmd.Parameters.Add(new SqlParameter("@Kind",kind));
   cmd.Parameters.Add(new SqlParameter("@Amount",SqlDbType.Decimal){Precision=28,Scale=9,Value=amount});
   cmd.Parameters.Add(new SqlParameter("@PaymentTypeId",SqlDbType.Int){Value=(object?)method??DBNull.Value});
   cmd.Parameters.Add(new SqlParameter("@Note",SqlDbType.NVarChar,250){Value=note.Trim()});cmd.Parameters.Add(new SqlParameter("@Token",token));
   cmd.Parameters.Add(new SqlParameter("@OriginalId",SqlDbType.Int){Value=(object?)original??DBNull.Value});
   cmd.Parameters.Add(new SqlParameter("@OpeningId",SqlDbType.Int){Value=(object?)openingId??DBNull.Value});
   await cmd.ExecuteScalarAsync(ct);
   TempData["Message"]=UiText.Pick("Account entry posted.","تم ترحيل القيد.");
  }
  catch(SqlException e) when(e.Number is >=52800 and <=52804 or 1205 or 1222 or 2601 or 2627 or 8115)
  {TempData["PartyError"]=UiText.Pick("Entry not posted. Check permissions, amount, opening or reversal history; refresh and retry.","لم يرحل القيد. تحقق من الصلاحيات والمبلغ والسجل ثم أعد المحاولة.");}
  finally{await db.Database.CloseConnectionAsync();}
  return RedirectToAction(nameof(Index),new{supplier,partyId});
 }
 [HttpGet]
 public async Task<IActionResult> Print(bool supplier,int partyId,int id,CancellationToken ct)
 {
  if(!await access.CanAsync(Module(supplier),"Print")) return Forbid();
  if(!ModelState.IsValid || partyId<=0 || id<=0) return BadRequest();
  var row=await Entries(supplier,partyId).SingleOrDefaultAsync(x=>x.Id==id,ct);var name=await Name(supplier,partyId,ct);
  if(row is null || name is null) return NotFound();
  Response.Headers.CacheControl="no-store";
  return await OperationalDocumentPdf.ExportAsync(db,BranchId,access.UserId,User.Identity?.Name??"","PartyAccountEntry",id,(company,branch,user)=>SupplierStatementPdf.RenderTable(row.Title+" — AE-"+row.Id,name+" | "+row.PostedUtc.AddHours(3).ToString("dd-MM-yyyy HH:mm"),row.Amount.ToString("N3")+" KD",row.OriginalId.HasValue?"Reversal of AE-"+row.OriginalId:row.Reversed?"Reversed":"",
  [UiText.Pick("Entry","القيد"),UiText.Pick("Note","ملاحظة"),UiText.Pick("Method","طريقة الدفع"),UiText.Pick("Increase","زيادة"),UiText.Pick("Decrease","نقص"),UiText.Pick("Net","الصافي")],
  [new object[]{"AE-"+row.Id,row.Note,row.PaymentCode??"",Math.Max(0,row.Amount),Math.Max(0,-row.Amount),row.Amount}],company,branch,user),ct);
 }
}
