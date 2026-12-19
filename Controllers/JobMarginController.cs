using Garage_spare_parts.Data;
using Garage_spare_parts.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
namespace Garage_spare_parts.Controllers;
[Authorize]
public sealed class JobMarginController(AppDbContext db,AccessControl access):Controller
{
    private int BranchId=>HttpContext.Session.GetInt32("BranchId")!.Value;
    [HttpGet]
    public async Task<IActionResult> Index(DateOnly? from=null,DateOnly? to=null,int page=1,string? output=null,CancellationToken ct=default)
    {
        if(!await access.CanAsync("JobCards","View")||!await access.CanAsync("Sales","View")||!await access.CanAsync("Expenses","View")||!await access.CanAsync("Reports","View"))return Forbid();
        if((await access.SettingsAsync())!.SpareParts && !await access.CanAsync("Inventory","View"))return Forbid();
        if(output=="pdf"&&!await access.CanAsync("Reports","Print")||output=="csv"&&!await access.CanAsync("Reports","Export"))return Forbid();
        var today=DateOnly.FromDateTime(DateTime.UtcNow.AddHours(3));var first=from??today.AddDays(1-today.Day);var last=to??today;
        if(!ModelState.IsValid||first.Year<1900||first>last||last>today||last.DayNumber-first.DayNumber>366||output is not (null or "pdf" or "csv"))return BadRequest();
        var start=first.ToDateTime(TimeOnly.MinValue).AddHours(-3);var end=last.AddDays(1).ToDateTime(TimeOnly.MinValue).AddHours(-3);
        var query=JobMarginQuery.Query(db,BranchId,start,end);
        var ordered=query.OrderByDescending(x=>x.InvoiceId);
        var known=await query.Where(x=>x.PartsCost!=null&&x.LabourCost!=null).SumAsync(x=>x.Revenue-x.PartsCost!.Value-x.LabourCost!.Value,ct);
        var unknown=await query.LongCountAsync(x=>x.PartsCost==null||x.LabourCost==null,ct);
        var knownContribution=await query.Where(x=>x.PartsCost!=null&&x.LabourCost!=null&&x.ApprovedCommission!=null&&x.WarrantyPartsCost!=null&&x.WarrantyLabourCost!=null)
            .SumAsync(x=>x.Revenue-x.PartsCost!.Value-x.LabourCost!.Value-x.ApprovedCommission!.Value-x.WarrantyPartsCost!.Value-x.WarrantyLabourCost!.Value,ct);
        var incomplete=await query.LongCountAsync(x=>x.PartsCost==null||x.LabourCost==null||x.ApprovedCommission==null||x.WarrantyPartsCost==null||x.WarrantyLabourCost==null,ct);
        var attributed=await query.SumAsync(x=>x.AttributedExpense,ct);
        var overhead=await db.Database.SqlQuery<WorkshopOverheadTotals>($"""
            SELECT CONVERT(decimal(28,3),COALESCE(SUM(CASE WHEN a.Scope=2 THEN CONVERT(decimal(28,3),a.GarageAmount) ELSE 0 END),0)) Overhead,
                COUNT_BIG(CASE WHEN a.Id IS NULL THEN 1 END) UnclassifiedCount,
                CONVERT(decimal(28,3),COALESCE(SUM(CASE WHEN a.Id IS NULL THEN CONVERT(decimal(28,3),e.Amount) ELSE 0 END),0)) UnclassifiedAmount
            FROM dbo.Expenses e LEFT JOIN dbo.WorkshopExpenseAttributions a ON a.ExpenseId=e.Id AND a.RevokedUtc IS NULL
            WHERE e.BranchId={BranchId} AND e.ExpenseDate>={first.ToDateTime(TimeOnly.MinValue)} AND e.ExpenseDate<={last.ToDateTime(TimeOnly.MinValue)}
            AND e.OriginalId IS NULL AND NOT EXISTS(SELECT 1 FROM dbo.Expenses x WHERE x.OriginalId=e.Id)
            AND NOT EXISTS(SELECT 1 FROM dbo.CommissionApprovals c WHERE c.ExpenseId=e.Id)
            """).SingleAsync(ct);
        if(output!=null)
        {
            var rows=await ordered.Take(1001).ToListAsync(ct);
            if(rows.Count>1000)return BadRequest(UiText.Pick("Narrow report filters.","ضيق مرشحات التقرير."));
            var result=new JobMarginPage(first,last,1,false,rows,known,unknown,knownContribution,incomplete,attributed,overhead);
            string amount(decimal? n)=>n?.ToString("0.000",System.Globalization.CultureInfo.InvariantCulture)??UiText.Pick("Unknown","مجهول");
            Response.Headers.CacheControl="no-store";
            if(output=="csv")
            {
                var csv=new System.Text.StringBuilder();
                csv.AppendLine(string.Join(",",new[]{UiText.Pick("Invoice / job","الفاتورة / العمل"),UiText.Pick("Net revenue","صافي الإيراد"),UiText.Pick("Parts revenue","إيراد القطع"),UiText.Pick("Service revenue","إيراد الخدمة"),UiText.Pick("Labour revenue","إيراد الأجور"),UiText.Pick("Parts cost","تكلفة القطع"),UiText.Pick("Labour cost","تكلفة العمل"),UiText.Pick("Direct margin","الهامش المباشر"),UiText.Pick("Calculated commission","العمولة المحسوبة"),UiText.Pick("Approved commission","العمولة المعتمدة"),UiText.Pick("Warranty parts","قطع الضمان"),UiText.Pick("Warranty labour","عمل الضمان"),UiText.Pick("Contribution","المساهمة"),UiText.Pick("Additional job expenses","مصروفات العمل الإضافية"),UiText.Pick("After attribution","بعد التخصيص")}.Select(ReportCsv.Cell)));
                foreach(var row in rows)csv.AppendLine(string.Join(",",new[]{row.InvoiceNumber+" / "+row.JobNumber,amount(row.Revenue),amount(row.PartsRevenue),amount(row.ServiceRevenue),amount(row.LabourRevenue),amount(row.PartsCost),amount(row.LabourCost),amount(row.DirectMargin),amount(row.CalculatedCommission),amount(row.ApprovedCommission),amount(row.WarrantyPartsCost),amount(row.WarrantyLabourCost),amount(row.Contribution),amount(row.AttributedExpense),amount(row.NetAfterAttribution)}.Select(ReportCsv.Cell)));
                csv.AppendLine();csv.AppendLine(string.Join(",",new[]{UiText.Pick("Known contribution","المساهمة المعروفة"),amount(knownContribution)}.Select(ReportCsv.Cell)));
                csv.AppendLine(string.Join(",",new[]{UiText.Pick("Attributed job expenses","مصروفات العمل المخصصة"),amount(attributed)}.Select(ReportCsv.Cell)));
                csv.AppendLine(string.Join(",",new[]{UiText.Pick("General garage overhead","مصروفات الورشة العامة"),amount(overhead.Overhead)}.Select(ReportCsv.Cell)));
                csv.AppendLine(string.Join(",",new[]{UiText.Pick("Unclassified expense amount","المصروفات غير المصنفة"),amount(overhead.UnclassifiedAmount)}.Select(ReportCsv.Cell)));
                csv.AppendLine(string.Join(",",new[]{UiText.Pick("Cohort net","صافي الفواتير"),amount(result.CohortNet)}.Select(ReportCsv.Cell)));
                return File(new System.Text.UTF8Encoding(true).GetPreamble().Concat(System.Text.Encoding.UTF8.GetBytes(csv.ToString())).ToArray(),"text/csv; charset=utf-8","job-margin.csv");
            }
            var company=await db.Companies.AsNoTracking().SingleOrDefaultAsync(x=>x.Id==1,ct);
            var branch=await db.Branches.AsNoTracking().SingleAsync(x=>x.Id==BranchId,ct);
            return File(SupplierStatementPdf.RenderTable(UiText.Pick("Workshop direct margin","الهامش المباشر للورشة"),first.ToString("dd-MM-yyyy")+" – "+last.ToString("dd-MM-yyyy"),
                UiText.Pick("Cohort net (KD)","صافي الفواتير (د.ك)")+": "+amount(result.CohortNet)+" | "+UiText.Pick("Overhead","المصروفات العامة")+": "+amount(overhead.Overhead)+" | "+UiText.Pick("Unclassified","غير مصنف")+": "+amount(overhead.UnclassifiedAmount),result.Scope,
                [UiText.Pick("Invoice","الفاتورة"),UiText.Pick("Job","العمل"),UiText.Pick("Margin / commission","الهامش / العمولة"),UiText.Pick("Net revenue","صافي الإيراد"),UiText.Pick("Parts cost","تكلفة القطع"),UiText.Pick("Labour cost","تكلفة العمل")],
                rows.Select(r=>new object[]{r.InvoiceNumber,r.JobNumber,UiText.Pick("Parts / service / labour revenue","إيراد القطع / الخدمات / الأجور")+": "+amount(r.PartsRevenue)+" / "+amount(r.ServiceRevenue)+" / "+amount(r.LabourRevenue)+" | "+UiText.Pick("Approved commission","العمولة المعتمدة")+": "+amount(r.ApprovedCommission)+" | "+UiText.Pick("Warranty parts / labour","قطع / عمل الضمان")+": "+amount(r.WarrantyPartsCost)+" / "+amount(r.WarrantyLabourCost)+" | "+UiText.Pick("Contribution","المساهمة")+": "+amount(r.Contribution)+" | "+UiText.Pick("After attribution","بعد التخصيص")+": "+amount(r.NetAfterAttribution),r.Revenue,(object?)r.PartsCost??DBNull.Value,(object?)r.LabourCost??DBNull.Value}),
                company,branch,User.Identity?.Name??""),"application/pdf");
        }
        page=Math.Clamp(page,1,100000);var listQuery=ordered;
        page=await Garage_spare_parts.Data.ListPaging.PrepareAsync(this,listQuery,page,ct);
        var list=await listQuery.Skip((page-1)*10).Take(11).ToListAsync(ct);
        return View(new JobMarginPage(first,last,page,list.Count>10,list.Take(10).ToList(),known,unknown,knownContribution,incomplete,attributed,overhead));
    }
}
