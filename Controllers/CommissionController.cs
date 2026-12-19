using Garage_spare_parts.Data;
using Garage_spare_parts.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
namespace Garage_spare_parts.Controllers;
[Authorize]
public sealed class CommissionController(AppDbContext db,AccessControl access):Controller
{
    private int BranchId=>HttpContext.Session.GetInt32("BranchId")!.Value;
    private IQueryable<CommissionCandidate> Rows()=>db.Database.SqlQuery<CommissionCandidate>($"""
        SELECT c.InvoiceId,c.InvoiceNumber,c.PostedUtc,c.Technician,c.Basis,c.Rate,c.Amount,a.Id ApprovalId,a.Status,a.Amount ApprovedAmount
        FROM dbo.CommissionCandidates c OUTER APPLY(SELECT TOP(1) Id,Status,Amount FROM dbo.CommissionApprovals WHERE InvoiceId=c.InvoiceId AND Status IN(1,2) ORDER BY Id DESC) a
        WHERE c.BranchId={BranchId}
        """);
    [HttpGet]
    public async Task<IActionResult> Index(DateOnly? from=null,DateOnly? to=null,int page=1,CancellationToken ct=default,bool pdf=false)
    {
        var today=DateOnly.FromDateTime(DateTime.UtcNow.AddHours(3));var first=from??today.AddDays(1-today.Day);var last=to??today;
        if(!ModelState.IsValid||first.Year<1900||first>last||last>today||last.DayNumber-first.DayNumber>366)return BadRequest();
        var start=first.ToDateTime(TimeOnly.MinValue).AddHours(-3);var end=last.AddDays(1).ToDateTime(TimeOnly.MinValue).AddHours(-3);
        var query=Rows().Where(x=>x.PostedUtc>=start&&x.PostedUtc<end);
        var payable=await query.Where(x=>x.Status==1).SumAsync(x=>x.ApprovedAmount,ct)??0;
        if(pdf)
        {
            if(!await access.CanAsync("Reports","View") || !await access.CanAsync("Reports","Print"))return Forbid();
            var company=await db.Companies.AsNoTracking().SingleOrDefaultAsync(x=>x.Id==1,ct);
            var branch=await db.Branches.AsNoTracking().SingleAsync(x=>x.Id==BranchId,ct);
            var export=await query.OrderByDescending(x=>x.InvoiceId).Take(1001).ToListAsync(ct);
            if(export.Count>1000)return BadRequest(UiText.Pick("Narrow the filters to 1,000 rows before printing.","ضيق المرشحات إلى ١٠٠٠ صف قبل الطباعة."));
            var bytes=SupplierStatementPdf.RenderTable(UiText.Pick("Technician commission","عمولة الفني"),first.ToString("dd-MM-yyyy")+" – "+last.ToString("dd-MM-yyyy"),
                UiText.Pick("Approved unpaid (KD)","المعتمد غير المدفوع (د.ك)")+": "+export.Where(x=>x.Status==1).Sum(x=>x.ApprovedAmount??0m).ToString("N3"),
                UiText.Pick("Current branch · invoice date cohort","الفرع الحالي · حسب تاريخ الفاتورة"),
                [UiText.Pick("Invoice / date","الفاتورة والتاريخ"),UiText.Get("Technician"),UiText.Get("Status"),UiText.Pick("Calculated (KD)","المحسوب (د.ك)"),UiText.Pick("Approved (KD)","المعتمد (د.ك)"),"—"],
                export.Select(x=>new object[]{x.InvoiceNumber+" / "+x.PostedUtc.AddHours(3).ToString("dd-MM-yyyy"),x.Technician,CommissionApprovalRow.Label(x.Status),x.Amount,(object?)x.ApprovedAmount??DBNull.Value,DBNull.Value}),company,branch,User.Identity?.Name??"");
            Response.Headers.CacheControl="no-store";
            return File(bytes,"application/pdf");
        }
        page=Math.Clamp(page,1,100000);
        var listQuery=query.OrderByDescending(x=>x.InvoiceId);
        page=await Garage_spare_parts.Data.ListPaging.PrepareAsync(this,listQuery,page,ct);
        var rows=await listQuery.Skip((page-1)*10).Take(11).ToListAsync(ct);
        return View(new CommissionPage(first,last,page,rows.Count>10,rows.Take(10).ToList(),payable));
    }
    [HttpGet]
    public async Task<IActionResult> Details(int id,CancellationToken ct)
    {
        var row=await Rows().SingleOrDefaultAsync(x=>x.InvoiceId==id,ct);
        if(row is null)return NotFound();
        var approvals=await db.Database.SqlQuery<CommissionApprovalRow>($"""
            SELECT a.Id,a.Amount,a.Status,a.ApprovedUtc,a.Note,e.Number ExpenseNumber,r.Number ReverseNumber,a.CancelReason,a.RowVersion
            FROM dbo.CommissionApprovals a JOIN dbo.SalesInvoices i ON i.Id=a.InvoiceId LEFT JOIN dbo.Expenses e ON e.Id=a.ExpenseId
            LEFT JOIN dbo.Expenses r ON r.Id=a.ReverseExpenseId WHERE a.InvoiceId={id} AND i.BranchId={BranchId}
            """).OrderByDescending(x=>x.Id).Take(100).ToListAsync(ct);
        return View(new CommissionDetail(row,approvals));
    }
    [HttpPost,ValidateAntiForgeryToken]
    public async Task<IActionResult> Record(CommissionInput input,CancellationToken ct)
    {
        if(!ModelState.IsValid||string.IsNullOrWhiteSpace(input.Note)||(input.Action!=1&&(input.Id is null or <=0||input.Version is not {Length:8}))
            ||(input.Action is 1 or 3 or 4)&&input.Token==Guid.Empty||(input.Action is 3 or 4)&&!input.Confirmed
            ||input.Action==3&&(input.CategoryId is null or <=0||input.PaymentTypeId is null or <=0))return BadRequest();
        if(!await access.CanAsync("Expenses","Post")||!await access.CanAsync("Expenses",input.Action is 1 or 3?"Add":"Reverse"))return Forbid();
        try
        {
            if(input.Action is 1 or 2)
                await db.Database.ExecuteSqlInterpolatedAsync($"""
                    EXEC dbo.RecordCommissionApproval @BranchId={BranchId},@UserId={access.UserId!.Value},@InvoiceId={input.InvoiceId},
                    @Action={input.Action},@Note={input.Note},@Token={input.Token},@Id={input.Id},@Version={input.Version}
                    """,ct);
            else
            {
                if(!await Rows().AnyAsync(x=>x.InvoiceId==input.InvoiceId&&x.ApprovalId==input.Id,ct))return BadRequest();
                await db.Database.ExecuteSqlInterpolatedAsync($"""
                    EXEC dbo.PostExpense @BranchId={BranchId},@UserId={access.UserId!.Value},@Token={input.Token},
                    @ExpenseDate={DateTime.UtcNow.AddHours(3).Date},@CategoryId={input.CategoryId},@PaymentTypeId={input.PaymentTypeId},
                    @Note={input.Note},@CommissionId={input.Id},@CommissionVersion={input.Version},@CommissionReverse={(input.Action==4)}
                    """,ct);
            }
        }
        catch(SqlException e) when(e.Number is >=51600 and <=51609 or 2601 or 2627 or 1205 or 1222 or 8115)
        {TempData["CommissionError"]=UiText.Pick("Commission not changed. Check permissions, approval status, payment details and record version.","لم تتغير العمولة. تحقق من الصلاحيات وحالة الاعتماد والدفع وإصدار السجل.");}
        return RedirectToAction(nameof(Details),new{id=input.InvoiceId});
    }
}
