using Garage_spare_parts.Data;
using Garage_spare_parts.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Data.SqlClient;
using System.Data;
namespace Garage_spare_parts.Controllers;
[Authorize]
public sealed class CashBookController(AppDbContext db,AccessControl access):Controller
{
    private int BranchId=>HttpContext.Session.GetInt32("BranchId")!.Value;
    private static DateOnly Today=>DateOnly.FromDateTime(DateTime.UtcNow.AddHours(3));
    private IQueryable<CashDayRow> Days()=>db.Database.SqlQuery<CashDayRow>($"""
        SELECT d.Id,d.BusinessDate,d.OpeningAmount,d.OpenedUtc,d.Note,u.UserName OpenedByName FROM dbo.CashDays d JOIN dbo.Users u ON u.UserId=d.OpenedBy WHERE d.BranchId={BranchId}
        """);
    private IQueryable<CashClosureRow> Closures()=>db.Database.SqlQuery<CashClosureRow>($"""
        SELECT c.Id,c.CashDayId,c.InAmount,c.OutAmount,c.ActivityCount,c.ExpectedAmount,c.CountedAmount,c.Note,c.ClosedUtc,u.UserName ClosedByName
        FROM dbo.CashClosures c JOIN dbo.CashDays d ON d.Id=c.CashDayId JOIN dbo.Users u ON u.UserId=c.ClosedBy WHERE d.BranchId={BranchId}
        """);
    [HttpGet]
    public async Task<IActionResult> Index(DateOnly? date,CancellationToken ct)
    {
        var day=date??Today;
        if(!ModelState.IsValid || day.Year<1900 || day>Today) return BadRequest();
        await using var read=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct);
        var opening=await Days().SingleOrDefaultAsync(x=>x.BusinessDate==day,ct);
        var activity=await db.Database.SqlQuery<CashActivity>($"SELECT InAmount,OutAmount,ActivityCount FROM dbo.CashDayTotals({BranchId},{day})").SingleAsync(ct);
        var closings=opening is null?new List<CashClosureRow>():await Closures().Where(x=>x.CashDayId==opening.Id).OrderByDescending(x=>x.Id).Take(100).ToListAsync(ct);
        await read.CommitAsync(ct);
        return View(new CashBookPage(day,Today,opening,activity,closings));
    }
    [HttpPost]
    public async Task<IActionResult> Post(CashBookInput input,CancellationToken ct)
    {
        if(!ModelState.IsValid || !input.Confirmed || input.Date.Year<1900 || input.Date>Today || input.Amount!=decimal.Round(input.Amount,3) || string.IsNullOrWhiteSpace(input.Note)) return BadRequest();
        if(!await access.CanAsync("CashBook",input.Action==1?"Add":"Post")) return Forbid();
        if(input.Action==2 && input.PriorCloseId.HasValue && !await access.CanAsync("CashBook","Approve")) return Forbid();
        await db.Database.OpenConnectionAsync(ct);
        try
        {
            await using var cmd=db.Database.GetDbConnection().CreateCommand();
            cmd.CommandType=CommandType.StoredProcedure;cmd.CommandText="dbo.PostCashDay";
            void Add(string name,SqlDbType type,object? value,int size=0)
            {
                var p=new SqlParameter(name,type){Value=value??DBNull.Value};
                if(size>0)p.Size=size;
                if(type==SqlDbType.Decimal){p.Precision=28;p.Scale=name=="@Amount"?(byte)9:(byte)3;}
                cmd.Parameters.Add(p);
            }
            Add("@BranchId",SqlDbType.Int,BranchId);Add("@UserId",SqlDbType.Int,access.UserId!.Value);
            Add("@BusinessDate",SqlDbType.Date,input.Date.ToDateTime(TimeOnly.MinValue));Add("@Action",SqlDbType.Int,input.Action);Add("@Amount",SqlDbType.Decimal,input.Amount);
            Add("@Note",SqlDbType.NVarChar,input.Note.Trim(),250);Add("@PriorCloseId",SqlDbType.Int,input.PriorCloseId);
            Add("@ConfirmedExpected",SqlDbType.Decimal,input.ConfirmedExpected);Add("@ConfirmedCount",SqlDbType.BigInt,input.ConfirmedCount);
            await cmd.ExecuteScalarAsync(ct);
        }
        catch(SqlException e) when(e.Number is >=52600 and <=52605 or 1205 or 1222 or 2601 or 2627 or 8115)
        {
            TempData["CashError"]=UiText.Pick("Cash entry was not posted. Review permissions, actual amounts and current cash activity.","لم يرحل قيد النقد. راجع الصلاحيات والمبالغ الفعلية والحركة الحالية.");
        }
        finally{await db.Database.CloseConnectionAsync();}
        return RedirectToAction(nameof(Index),new{date=input.Date.ToString("yyyy-MM-dd")});
    }
    [HttpGet]
    public async Task<IActionResult> Print(int id,CancellationToken ct)
    {
        if(!ModelState.IsValid || id<=0) return BadRequest();
        var close=await Closures().SingleOrDefaultAsync(x=>x.Id==id,ct);
        if(close is null) return NotFound();
        var day=await Days().SingleAsync(x=>x.Id==close.CashDayId,ct);
        Response.Headers.CacheControl="no-store";
        return await OperationalDocumentPdf.ExportAsync(db,BranchId,access.UserId,User.Identity?.Name??"","CashClosure",id,
            (company,branch,user)=>CashBookPdf.Render(day,close,company,branch,user),ct);
    }
}
