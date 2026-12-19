using System.Data;
using Garage_spare_parts.Data;
using Garage_spare_parts.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
namespace Garage_spare_parts.Controllers;
[Authorize]
public sealed class AdvanceController(AppDbContext db,AccessControl access):Controller
{
 private int BranchId=>HttpContext.Session.GetInt32("BranchId")!.Value;
 private static string Module(bool supplier)=>supplier?"SupplierAccounts":"CustomerAccounts";
 [HttpGet]
 public async Task<IActionResult> Index(bool supplier,int partyId,int page=1,CancellationToken ct=default)
 {
  if(!ModelState.IsValid || partyId<=0) return BadRequest();
  if(!await access.CanAsync(Module(supplier),"View")) return Forbid();
  var name=supplier?await db.Suppliers.Where(x=>x.Id==partyId).Select(x=>x.Name).SingleOrDefaultAsync(ct):await db.Customers.Where(x=>x.Id==partyId).Select(x=>x.Name).SingleOrDefaultAsync(ct);
  if(name==null) return NotFound();
  page=Math.Clamp(page,1,100000);
  var advances=await db.Database.SqlQuery<AdvanceChoice>($"""
 SELECT e.Id,CONCAT(N'AE-',e.Id) Number,CONVERT(decimal(28,3),-e.Amount-CONVERT(decimal(28,3),COALESCE(a.Amount,0))) Balance
 FROM dbo.PartyAccountEntries e OUTER APPLY(SELECT SUM(Amount) Amount FROM dbo.AdvanceAllocations WHERE AdvanceId=e.Id) a
 WHERE e.BranchId={BranchId} AND e.Kind=3 AND e.OriginalId IS NULL AND (({supplier}=1 AND e.SupplierId={partyId}) OR ({supplier}=0 AND e.CustomerId={partyId}))
 AND NOT EXISTS(SELECT 1 FROM dbo.PartyAccountEntries r WHERE r.OriginalId=e.Id)
 """).Where(x=>x.Balance>0).OrderBy(x=>x.Id).Take(200).ToListAsync(ct);
  var invoices=await db.Database.SqlQuery<AdvanceChoice>($"SELECT Id,Number,Balance FROM dbo.AdvanceInvoiceBalances WHERE Supplier={supplier} AND BranchId={BranchId} AND PartyId={partyId} AND Balance>0").OrderBy(x=>x.Id).Take(200).ToListAsync(ct);
  var listQuery=db.Database.SqlQuery<AdvanceAllocationRow>($"""
 SELECT a.Id,a.AdvanceId,COALESCE(s.Number,p.Number) InvoiceNumber,a.Amount,a.PostedUtc,a.Note,a.OriginalId,CONVERT(bit,CASE WHEN EXISTS(SELECT 1 FROM dbo.AdvanceAllocations r WHERE r.OriginalId=a.Id) THEN 1 ELSE 0 END) Reversed
 FROM dbo.AdvanceAllocations a JOIN dbo.PartyAccountEntries e ON e.Id=a.AdvanceId LEFT JOIN dbo.SalesInvoices s ON s.Id=a.SalesInvoiceId LEFT JOIN dbo.PurchaseInvoices p ON p.Id=a.PurchaseInvoiceId
 WHERE e.BranchId={BranchId} AND (({supplier}=1 AND e.SupplierId={partyId}) OR ({supplier}=0 AND e.CustomerId={partyId}))
 """).OrderByDescending(x=>x.Id);
        page=await Garage_spare_parts.Data.ListPaging.PrepareAsync(this,listQuery,page,ct);
        var history=await listQuery.Skip((page-1)*10).Take(11).ToListAsync(ct);
  return View(new AdvancePage(supplier,partyId,name,advances,invoices,history.Take(10).ToList(),await access.CanAsync(Module(supplier),"Post"),await access.CanAsync(Module(supplier),"Reverse"),page,history.Count>10));
 }
 [HttpPost]
 public Task<IActionResult> Post(bool supplier,int partyId,int advanceId,int invoiceId,decimal amount,string note,Guid token,bool confirmed,CancellationToken ct)=>Save(supplier,partyId,advanceId,invoiceId,amount,note,token,confirmed,null,ct);
 [HttpPost]
 public Task<IActionResult> Reverse(bool supplier,int partyId,int id,string note,Guid token,bool confirmed,CancellationToken ct)=>Save(supplier,partyId,0,0,0,note,token,confirmed,id,ct);
 private async Task<IActionResult> Save(bool supplier,int partyId,int advanceId,int invoiceId,decimal amount,string note,Guid token,bool confirmed,int? original,CancellationToken ct)
 {
  if(!ModelState.IsValid || !confirmed || partyId<=0 || token==Guid.Empty || string.IsNullOrWhiteSpace(note) || note.Length>250 || (original.HasValue?original.Value<=0:advanceId<=0 || invoiceId<=0 || amount<=0 || amount>999999999999999.999m || amount!=decimal.Round(amount,3))) return BadRequest();
  var module=Module(supplier);
  if(!await access.CanAsync(module,"View") || !await access.CanAsync(module,"Post") || (original.HasValue && !await access.CanAsync(module,"Reverse"))) return Forbid();
  await db.Database.OpenConnectionAsync(ct);
  try
  {
   await using var cmd=db.Database.GetDbConnection().CreateCommand();cmd.CommandType=CommandType.StoredProcedure;cmd.CommandText="dbo.PostAdvanceAllocation";
   cmd.Parameters.Add(new SqlParameter("@BranchId",BranchId));cmd.Parameters.Add(new SqlParameter("@UserId",access.UserId!.Value));
   cmd.Parameters.Add(new SqlParameter("@Supplier",supplier));cmd.Parameters.Add(new SqlParameter("@PartyId",partyId));
   cmd.Parameters.Add(new SqlParameter("@AdvanceId",advanceId));cmd.Parameters.Add(new SqlParameter("@InvoiceId",invoiceId));
   cmd.Parameters.Add(new SqlParameter("@Amount",SqlDbType.Decimal){Precision=28,Scale=9,Value=amount});
   cmd.Parameters.Add(new SqlParameter("@Note",SqlDbType.NVarChar,250){Value=note.Trim()});cmd.Parameters.Add(new SqlParameter("@Token",token));cmd.Parameters.Add(new SqlParameter("@OriginalId",SqlDbType.Int){Value=(object?)original??DBNull.Value});
   await cmd.ExecuteScalarAsync(ct);
   TempData["Message"]=UiText.Pick("Allocation saved.","تم حفظ التخصيص.");
  }
  catch(SqlException e) when(e.Number is >=52810 and <=52815 or 1205 or 1222 or 2601 or 2627 or 8115){TempData["AllocationError"]=UiText.Pick("Allocation rejected. Check balance and permissions.","تم رفض التخصيص. تحقق من الرصيد والصلاحيات.");}
  finally{await db.Database.CloseConnectionAsync();}
  return RedirectToAction(nameof(Index),new{supplier,partyId});
 }
}
