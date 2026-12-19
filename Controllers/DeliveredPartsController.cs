using Garage_spare_parts.Data;
using Garage_spare_parts.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
namespace Garage_spare_parts.Controllers;
[Authorize]
public sealed class DeliveredPartsController(AppDbContext db,AccessControl access):Controller
{
 private int BranchId=>HttpContext.Session.GetInt32("BranchId")!.Value;
 [HttpGet]
 public async Task<IActionResult> Index(int id,CancellationToken ct)
 {
  if(id<=0)return BadRequest();
  var number=await db.Database.SqlQuery<string>($"""
    SELECT r.Number AS Value FROM dbo.SalesReturns r JOIN dbo.SalesInvoices i ON i.Id=r.InvoiceId
    JOIN dbo.JobCards j ON j.Id=i.JobCardId AND j.BranchId=i.BranchId JOIN dbo.SalesDeliveries d ON d.InvoiceId=i.Id AND d.ReversedUtc IS NULL
    WHERE r.Id={id} AND r.BranchId={BranchId} AND i.BranchId={BranchId} AND j.Status=11 AND r.StockVoucherId IS NULL
    """).SingleOrDefaultAsync(ct);
  if(number is null)return NotFound();
  var rows=await db.Database.SqlQuery<DeliveredPartReturnOption>($"""
    SELECT l.Id LineId,m.VoucherId IssueVoucherId,v.Number IssueNumber,l.ProductCode,l.ProductName,
       CONVERT(decimal(18,3),CASE WHEN x.CreditRemaining<y.IssueRemaining THEN x.CreditRemaining ELSE y.IssueRemaining END) Remaining
    FROM dbo.SalesReturnLines rl JOIN dbo.SalesLines l ON l.Id=rl.LineId AND l.InvoiceId=rl.InvoiceId
    JOIN dbo.SalesInvoices i ON i.Id=rl.InvoiceId JOIN dbo.SalesReturns r ON r.Id=rl.ReturnId AND r.BranchId=i.BranchId
    JOIN dbo.JobPartMovements m ON m.JobCardId=i.JobCardId AND m.ProductId=l.ProductId AND m.UnitId=l.UnitId AND m.BranchId=i.BranchId AND m.MovementType=1
    JOIN dbo.StockVouchers v ON v.Id=m.VoucherId
    CROSS APPLY(SELECT rl.Quantity-COALESCE(SUM(CONVERT(decimal(28,3),s.Quantity)),0) CreditRemaining
      FROM dbo.DeliveredPartReturns c JOIN dbo.StockMovements s ON s.VoucherId=c.StockVoucherId AND s.BranchId=i.BranchId WHERE c.ReturnId=rl.ReturnId AND c.LineId=rl.LineId) x
    CROSS APPLY(SELECT -m.Quantity-COALESCE(SUM(CONVERT(decimal(28,3),s.Quantity)),0) IssueRemaining
      FROM dbo.JobPartReturns p JOIN dbo.StockMovements s ON s.VoucherId=p.StockVoucherId AND s.BranchId=i.BranchId AND s.ProductId=l.ProductId WHERE p.IssueVoucherId=m.VoucherId) y
    WHERE rl.ReturnId={id} AND i.BranchId={BranchId} AND x.CreditRemaining>0 AND y.IssueRemaining>0
    """).OrderBy(x=>x.LineId).ThenBy(x=>x.IssueVoucherId).Take(101).ToListAsync(ct);
  if(rows.Count>100)return BadRequest(UiText.Pick("Too many issue lines; contact administrator.","عدد بنود الصرف كبير؛ اتصل بالمسؤول."));
  var history=await db.Database.SqlQuery<DeliveredPartReturnHistory>($"""
    SELECT v.Number VoucherNumber,o.Number IssueNumber,l.ProductName,m.Quantity,v.PostedUtc,v.Note
    FROM dbo.DeliveredPartReturns c JOIN dbo.JobPartReturns p ON p.StockVoucherId=c.StockVoucherId
    JOIN dbo.StockVouchers v ON v.Id=c.StockVoucherId JOIN dbo.StockVouchers o ON o.Id=p.IssueVoucherId
    JOIN dbo.StockMovements m ON m.VoucherId=v.Id JOIN dbo.SalesReturnLines rl ON rl.ReturnId=c.ReturnId AND rl.LineId=c.LineId
    JOIN dbo.SalesLines l ON l.Id=rl.LineId AND l.InvoiceId=rl.InvoiceId
    WHERE c.ReturnId={id} AND v.BranchId={BranchId} AND m.BranchId={BranchId}
    """).OrderByDescending(x=>x.PostedUtc).Take(200).ToListAsync(ct);
  return View(new DeliveredPartReturnPage(id,number,rows,history));
 }
 [HttpPost,ValidateAntiForgeryToken]
 public async Task<IActionResult> Record(DeliveredPartReturnInput input,CancellationToken ct)
 {
  if(!ModelState.IsValid||!input.Confirmed||input.Token==Guid.Empty||input.Quantity<=0||input.Quantity>999999||input.Quantity!=decimal.Round(input.Quantity,3)||string.IsNullOrWhiteSpace(input.Note))return BadRequest();
  foreach(var permission in new[]{("JobCards","Approve"),("Sales","Reverse"),("Inventory","Add"),("Inventory","Post"),("Inventory","Reverse")})
   if(!await access.CanAsync(permission.Item1,permission.Item2))return Forbid();
  try
  {
   await db.Database.ExecuteSqlInterpolatedAsync($"""
     EXEC dbo.RecordDeliveredPartReturn @BranchId={BranchId},@UserId={access.UserId!.Value},@ReturnId={input.ReturnId},@LineId={input.LineId},
     @IssueVoucherId={input.IssueVoucherId},@Quantity={input.Quantity},@Token={input.Token},@Note={input.Note.Trim()},@Confirmed={input.Confirmed}
     """,ct);
  }
  catch(SqlException e) when(e.Number is >=52200 and <=52205 or >=51000 and <=51012 or 2601 or 2627 or 1205 or 1222 or 8115)
  {TempData["CorrectionError"]=UiText.Pick("Part not returned. Check remaining credited/issued quantity, condition, permission and original unit.","لم ترجع القطعة. تحقق من الكمية المعتمدة والمصروفة والحالة والصلاحية والوحدة الأصلية.");}
  return RedirectToAction(nameof(Index),new{id=input.ReturnId});
 }
}
