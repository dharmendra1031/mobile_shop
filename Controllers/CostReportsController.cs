using Garage_spare_parts.Data;
using Garage_spare_parts.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Data.SqlClient;
namespace Garage_spare_parts.Controllers;
[Authorize]
public sealed class CostReportsController(AppDbContext db,AccessControl access):Controller
{
    private int BranchId=>HttpContext.Session.GetInt32("BranchId")!.Value;
    private async Task<bool> CanPrint()=>await access.CanAsync("Inventory","Print") && await access.CanAsync("Reports","Print");
    [HttpGet]
    public async Task<IActionResult> TechnicianCost(DateOnly? from=null,DateOnly? to=null,int page=1,string? output=null,CancellationToken ct=default)
    {
        if(!await access.CanAsync("JobCards","View")||!await access.CanAsync("Expenses","View")||!await access.CanAsync("Reports","View")||(await access.SettingsAsync())?.TechnicianAssignment!=true)return Forbid();
        if(output=="pdf"&&!await access.CanAsync("Reports","Print")||output=="csv"&&!await access.CanAsync("Reports","Export"))return Forbid();
        var today=DateOnly.FromDateTime(DateTime.UtcNow.AddHours(3));
        var first=from??today.AddDays(1-today.Day);var last=to??today;
        if(!ModelState.IsValid||first.Year<1900||first>last||last>today||last.DayNumber-first.DayNumber>366||output is not (null or "pdf" or "csv"))return BadRequest();
        var start=first.ToDateTime(TimeOnly.MinValue).AddHours(-3);var end=last.AddDays(1).ToDateTime(TimeOnly.MinValue).AddHours(-3);
        var query=db.Database.SqlQuery<TechnicianCostRow>($"""
            SELECT t.Id TechnicianId,t.Code,t.Name,SUM(q.Seconds) WorkSeconds,
                CONVERT(decimal(28,3),SUM(COALESCE(q.Cost,0))) KnownCost,COUNT_BIG(*)-COUNT_BIG(q.Cost) UnknownSessions
            FROM dbo.TechnicianWorkSessions w JOIN dbo.JobCards j ON j.Id=w.JobCardId JOIN dbo.Technicians t ON t.Id=w.TechnicianId
            CROSS APPLY(SELECT DATEDIFF_BIG(second,w.StartedUtc,w.EndedUtc) Seconds,
                CONVERT(decimal(28,3),ROUND(CONVERT(decimal(19,0),DATEDIFF_BIG(second,w.StartedUtc,w.EndedUtc))*w.HourlyCost/3600,3)) Cost) q
            WHERE j.BranchId={BranchId} AND w.EndedUtc>={start} AND w.EndedUtc<{end}
            GROUP BY t.Id,t.Code,t.Name
            """);
        var ordered=query.OrderBy(x=>x.Code).ThenBy(x=>x.TechnicianId);
        var total=await query.SumAsync(x=>x.KnownCost,ct);
        var unknown=await query.SumAsync(x=>x.UnknownSessions,ct);
        if(output!=null)
        {
            var rows=await ordered.Take(1001).ToListAsync(ct);
            if(rows.Count>1000)return BadRequest(UiText.Pick("Narrow report filters.","ضيق مرشحات التقرير."));
            var result=new TechnicianCostPage(first,last,1,false,rows,total,unknown);
            Response.Headers.CacheControl="no-store";
            if(output=="csv")
            {
                var csv=new System.Text.StringBuilder();
                csv.AppendLine(string.Join(",",new[]{UiText.Get("Code"),UiText.Pick("Technician","الفني"),UiText.Pick("Hours","الساعات"),UiText.Pick("Known cost (KD)","التكلفة المعروفة (د.ك)"),UiText.Pick("Unknown sessions","جلسات مجهولة"),UiText.Pick("Total cost (KD)","إجمالي التكلفة (د.ك)")}.Select(ReportCsv.Cell)));
                foreach(var row in rows)csv.AppendLine(string.Join(",",new[]{row.Code,row.Name,row.Hours.ToString("0.000",System.Globalization.CultureInfo.InvariantCulture),row.KnownCost.ToString("0.000",System.Globalization.CultureInfo.InvariantCulture),row.UnknownSessions.ToString(System.Globalization.CultureInfo.InvariantCulture),row.Cost?.ToString("0.000",System.Globalization.CultureInfo.InvariantCulture)??""}.Select(ReportCsv.Cell)));
                return File(new System.Text.UTF8Encoding(true).GetPreamble().Concat(System.Text.Encoding.UTF8.GetBytes(csv.ToString())).ToArray(),"text/csv; charset=utf-8","technician-cost.csv");
            }
            var company=await db.Companies.AsNoTracking().SingleOrDefaultAsync(x=>x.Id==1,ct);
            var branch=await db.Branches.AsNoTracking().SingleAsync(x=>x.Id==BranchId,ct);
            var data=rows.Select(r=>new object[]{r.Code,r.Name,UiText.Pick("Unknown sessions","جلسات مجهولة")+": "+r.UnknownSessions,r.Hours,r.KnownCost,(object?)r.Cost??DBNull.Value});
            return File(SupplierStatementPdf.RenderTable(UiText.Pick("Technician direct labour cost","تكلفة العمل المباشرة للفني"),first.ToString("dd-MM-yyyy")+" – "+last.ToString("dd-MM-yyyy"),
                UiText.Pick("Known subtotal (KD)","المجموع المعروف (د.ك)")+": "+total.ToString("N3")+" | "+UiText.Pick("Unknown sessions","جلسات مجهولة")+": "+unknown,result.Scope,
                [UiText.Get("Code"),UiText.Get("Name"),UiText.Pick("Unknown sessions","جلسات مجهولة"),UiText.Pick("Hours","الساعات"),UiText.Pick("Known cost (KD)","التكلفة المعروفة (د.ك)"),UiText.Pick("Total cost (KD)","إجمالي التكلفة (د.ك)")],data,company,branch,User.Identity?.Name??""),"application/pdf");
        }
        page=Math.Clamp(page,1,100000);
        var listQuery=ordered;
        page=await Garage_spare_parts.Data.ListPaging.PrepareAsync(this,listQuery,page,ct);
        var list=await listQuery.Skip((page-1)*10).Take(11).ToListAsync(ct);
        return View(new TechnicianCostPage(first,last,page,list.Count>10,list.Take(10).ToList(),total,unknown));
    }

    [HttpGet]
    public async Task<IActionResult> Valuation(string? q,bool unknownOnly=false,int page=1,bool pdf=false,CancellationToken ct=default)
    {
        q=q?.Trim()??"";
        if(!ModelState.IsValid || q.Length>150) return BadRequest();
        if(pdf && !await CanPrint()) return Forbid();
        var query=db.Database.SqlQuery<StockValueRow>($"""
            SELECT p.Id ProductId,p.Code,CASE WHEN {UiText.Arabic}=1 THEN COALESCE(NULLIF(p.ArabicName,N''),p.Name) ELSE p.Name END Name,u.Code Unit,b.Quantity,b.CostValue,
            COALESCE((SELECT MAX(m.Id) FROM dbo.StockMovements m WHERE m.BranchId=b.BranchId AND m.ProductId=b.ProductId),CONVERT(bigint,0)) LastMovementId
            FROM dbo.StockBalances b JOIN dbo.Products p ON p.Id=b.ProductId JOIN dbo.Lookups u ON u.Id=b.UnitId
            WHERE b.BranchId={BranchId} AND (b.Quantity<>0 OR b.CostValue IS NULL)
            """).Where(x=>x.Code.StartsWith(q)||x.Name.StartsWith(q));
        if(unknownOnly) query=query.Where(x=>x.CostValue==null);
        var ordered=query.OrderBy(x=>x.Code).ThenBy(x=>x.ProductId);
        var total=await query.SumAsync(x=>x.CostValue??0m,ct);
        var unknown=await query.LongCountAsync(x=>x.CostValue==null,ct);
        if(pdf)
        {
            var rows=await ordered.Take(1001).ToListAsync(ct);
            if(rows.Count>1000) return BadRequest(UiText.Pick("Narrow report filters.","ضيق مرشحات التقرير."));
            var company=await db.Companies.AsNoTracking().SingleOrDefaultAsync(x=>x.Id==1,ct);
            var branch=await db.Branches.AsNoTracking().SingleAsync(x=>x.Id==BranchId,ct);
            return File(CostReportsPdf.Valuation(new(q,unknownOnly,1,false,rows,total,unknown),company,branch,User.Identity?.Name??""),"application/pdf");
        }
        page=Math.Clamp(page,1,100000);
        var listQuery=ordered;
        page=await Garage_spare_parts.Data.ListPaging.PrepareAsync(this,listQuery,page,ct);
        var data=await listQuery.Skip((page-1)*10).Take(11).ToListAsync(ct);
        return View(new StockValuePage(q,unknownOnly,page,data.Count>10,data.Take(10).ToList(),total,unknown));
    }
    [HttpPost]
    public async Task<IActionResult> Baseline(CostBaselineInput input,CancellationToken ct)
    {
        if(!ModelState.IsValid || input.ExpectedQuantity<0 || input.LastMovementId<0 || input.CostValue!=decimal.Round(input.CostValue,3) ||
           (input.ExpectedQuantity==0 && input.CostValue!=0) || string.IsNullOrWhiteSpace(input.Note)) return BadRequest();
        try
        {
            await db.Database.ExecuteSqlInterpolatedAsync($"EXEC dbo.SetStockCostBaseline @BranchId={BranchId},@UserId={access.UserId!.Value},@ProductId={input.ProductId},@ExpectedQuantity={input.ExpectedQuantity},@LastMovementId={input.LastMovementId},@CostValue={input.CostValue},@Note={input.Note.Trim()}",ct);
        }
        catch(SqlException e) when(e.Number is >=52700 and <=52704 or 1205 or 1222 or 8115){TempData["CostError"]=UiText.Pick("Valuation not recorded. Reload and check current quantity, cost and approval.","لم يسجل التقييم. أعد التحميل وتحقق من الكمية والتكلفة والاعتماد.");}
        return RedirectToAction(nameof(Valuation));
    }
    [HttpGet]
    public async Task<IActionResult> Profit(DateOnly? from,DateOnly? to,int page=1,bool pdf=false,CancellationToken ct=default)
    {
        var today=DateOnly.FromDateTime(DateTime.UtcNow.AddHours(3));
        var first=from??today.AddDays(1-today.Day);
        var last=to??today;
        if(!ModelState.IsValid || first.Year<1900 || first>last || last>today || last.DayNumber-first.DayNumber>365) return BadRequest();
        if(pdf && (!await CanPrint() || !await access.CanAsync("Sales","Print"))) return Forbid();
        var start=first.ToDateTime(TimeOnly.MinValue).AddHours(-3);var end=last.AddDays(1).ToDateTime(TimeOnly.MinValue).AddHours(-3);
        var query=db.Database.SqlQuery<ProductProfitRow>($"""
            SELECT p.Id ProductId,p.Code,CASE WHEN {UiText.Arabic}=1 THEN COALESCE(NULLIF(p.ArabicName,N''),p.Name) ELSE p.Name END Name,x.Unit,
                CONVERT(decimal(28,3),SUM(x.Revenue)) Revenue,
                CASE WHEN COUNT_BIG(*)=COUNT_BIG(x.Cost) THEN CONVERT(decimal(28,3),SUM(x.Cost)) ELSE NULL END Cost,
                COUNT_BIG(*)-COUNT_BIG(x.Cost) UnknownLines
            FROM (
                SELECT l.ProductId,l.UnitCode Unit,l.NetAmount Revenue,CASE WHEN i.JobCardId IS NOT NULL THEN jc.Cost ELSE -m.CostAmount END Cost
                FROM dbo.SalesInvoices i JOIN dbo.SalesLines l ON l.InvoiceId=i.Id
                LEFT JOIN dbo.StockMovements m ON m.VoucherId=i.StockVoucherId AND m.BranchId=i.BranchId AND m.ProductId=l.ProductId
                OUTER APPLY(SELECT CASE WHEN COUNT_BIG(*)>0 AND COUNT_BIG(*)=COUNT_BIG(jm.CostAmount) THEN CONVERT(decimal(28,3),-SUM(CONVERT(decimal(28,3),jm.CostAmount))) ELSE NULL END Cost
                    FROM dbo.JobPartMovements jm WHERE jm.JobCardId=i.JobCardId AND jm.BranchId=i.BranchId AND jm.ProductId=l.ProductId) jc
                WHERE i.BranchId={BranchId} AND i.PostedUtc>={start} AND i.PostedUtc<{end}
                UNION ALL
                SELECT l.ProductId,l.UnitCode,-rl.NetAmount,CASE WHEN i.JobCardId IS NOT NULL THEN CONVERT(decimal(28,3),0) ELSE -m.CostAmount END
                FROM dbo.SalesReturns r JOIN dbo.SalesInvoices i ON i.Id=r.InvoiceId AND i.BranchId=r.BranchId JOIN dbo.SalesReturnLines rl ON rl.ReturnId=r.Id
                JOIN dbo.SalesLines l ON l.InvoiceId=r.InvoiceId AND l.Id=rl.LineId
                LEFT JOIN dbo.StockMovements m ON m.VoucherId=r.StockVoucherId AND m.BranchId=r.BranchId AND m.ProductId=l.ProductId
                WHERE r.BranchId={BranchId} AND r.PostedUtc>={start} AND r.PostedUtc<{end}
            ) x JOIN dbo.Products p ON p.Id=x.ProductId GROUP BY p.Id,p.Code,p.Name,p.ArabicName,x.Unit
            """);
        var ordered=query.OrderBy(x=>x.Code).ThenBy(x=>x.Unit).ThenBy(x=>x.ProductId);
        var known=await query.Where(x=>x.Cost!=null).SumAsync(x=>x.Revenue-x.Cost!.Value,ct);
        var unknown=await query.LongCountAsync(x=>x.Cost==null,ct);
        if(pdf)
        {
            var rows=await ordered.Take(1001).ToListAsync(ct);
            if(rows.Count>1000) return BadRequest(UiText.Pick("Narrow report filters.","ضيق مرشحات التقرير."));
            var company=await db.Companies.AsNoTracking().SingleOrDefaultAsync(x=>x.Id==1,ct);
            var branch=await db.Branches.AsNoTracking().SingleAsync(x=>x.Id==BranchId,ct);
            return File(CostReportsPdf.Profit(new(first,last,1,false,rows,known,unknown),company,branch,User.Identity?.Name??""),"application/pdf");
        }
        page=Math.Clamp(page,1,100000);var listQuery=ordered;
        page=await Garage_spare_parts.Data.ListPaging.PrepareAsync(this,listQuery,page,ct);
        var data=await listQuery.Skip((page-1)*10).Take(11).ToListAsync(ct);
        return View(new ProductProfitPage(first,last,page,data.Count>10,data.Take(10).ToList(),known,unknown));
    }
}
