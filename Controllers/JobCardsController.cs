using Garage_spare_parts.Data;
using Garage_spare_parts.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
namespace Garage_spare_parts.Controllers;
[Authorize]
public class JobCardsController(AppDbContext db,AccessControl access) : Controller
{
    private int BranchId => HttpContext.Session.GetInt32("BranchId")!.Value;
    private IQueryable<JobCardRow> Rows() => db.Database.SqlQuery<JobCardRow>($"""
        SELECT j.Id,j.Number,c.Name Customer,COALESCE(v.Number,N'') Vehicle,j.Km,j.FuelLevel,j.Complaint,j.Inspection,j.Status,j.CreatedUtc,j.ExpectedCompletionUtc,j.RowVersion,t.Name Technician,j.Notes,ji.StockVoucherId PartsIssueVoucherId,si.Id InvoiceId
        FROM dbo.JobCards j JOIN dbo.Customers c ON c.Id=j.CustomerId LEFT JOIN dbo.Vehicles v ON v.Id=j.VehicleId LEFT JOIN dbo.Technicians t ON t.Id=j.TechnicianId OUTER APPLY(SELECT TOP(1) StockVoucherId FROM dbo.JobPartsIssues WHERE JobCardId=j.Id ORDER BY StockVoucherId DESC) ji LEFT JOIN dbo.SalesInvoices si ON si.JobCardId=j.Id WHERE j.BranchId={BranchId}
        """);
    [HttpGet]
    public async Task<IActionResult> Index(int page=1,string? q=null,int? status=null,DateOnly? from=null,DateOnly? to=null,CancellationToken ct=default,string group="all")
    {
        if(await access.IsTechnicianAsync())return RedirectToAction(nameof(MyJobs),new{q,page});
        q=q?.Trim()??"";
        if(!ModelState.IsValid || !WorkshopReportPage.Groups.Contains(group) || q.Length>150 || status is <1 or >12 || from?.Year<1900 || to?.Year<1900 ||
            to==DateOnly.MaxValue || (from.HasValue && to.HasValue && from>to)) return BadRequest();
        page=Math.Clamp(page,1,100000);
        var query=Rows();
        if(q.Length>0) query=query.Where(x=>x.Number.StartsWith(q)||x.Customer.StartsWith(q)||x.Vehicle.StartsWith(q));
        var (minStatus,maxStatus)=WorkshopReportPage.StatusRange(group);
        query=query.Where(x=>x.Status>=minStatus && x.Status<=maxStatus);
        if(status.HasValue) query=query.Where(x=>x.Status==status.Value);
        if(from.HasValue){var start=from.Value.ToDateTime(TimeOnly.MinValue).AddHours(-3);query=query.Where(x=>x.CreatedUtc>=start);}
        if(to.HasValue){var end=to.Value.AddDays(1).ToDateTime(TimeOnly.MinValue).AddHours(-3);query=query.Where(x=>x.CreatedUtc<end);}
        var listQuery=query.OrderByDescending(x=>x.Id);
        page=await Garage_spare_parts.Data.ListPaging.PrepareAsync(this,listQuery,page,ct);
        var rows=await listQuery.Skip((page-1)*10).Take(11).ToListAsync(ct);
        return View(new JobCardList(page,rows.Count>10,rows.Take(10).ToList(),q,status,from,to,group));
    }

    private IQueryable<TechnicianJobRow> AssignedJobs() => db.Database.SqlQuery<TechnicianJobRow>($"""
        SELECT j.Id,j.TechnicianId,j.Number,COALESCE(v.Number,N'') Vehicle,j.Complaint,j.Inspection,j.Notes,j.Status,j.CreatedUtc,j.RowVersion
        FROM dbo.JobCards j JOIN dbo.Technicians t ON t.Id=j.TechnicianId
        LEFT JOIN dbo.Vehicles v ON v.Id=j.VehicleId
        WHERE j.BranchId={BranchId} AND t.Active=1 AND t.UserId={access.UserId}
        """);

    [HttpGet]
    public async Task<IActionResult> MyJobs(string? q=null,int page=1,CancellationToken ct=default)
    {
        if(!await access.IsTechnicianAsync() || !await access.CanAsync("JobCards","View") ||
            (await access.SettingsAsync())?.TechnicianAssignment!=true)return Forbid();
        q=q?.Trim()??"";
        if(!ModelState.IsValid || q.Length>150)return BadRequest();
        page=Math.Clamp(page,1,100000);
        var linked=await db.Database.SqlQuery<int>($"SELECT Id AS Value FROM dbo.Technicians WHERE UserId={access.UserId} AND Active=1").AnyAsync(ct);
        var query=AssignedJobs();
        if(q.Length>0)query=query.Where(x=>x.Number.StartsWith(q)||x.Vehicle.StartsWith(q));
        var listQuery=query.OrderByDescending(x=>x.Id);
        page=await Garage_spare_parts.Data.ListPaging.PrepareAsync(this,listQuery,page,ct);
        var rows=await listQuery.Skip((page-1)*10).Take(11).ToListAsync(ct);
        return View(new TechnicianJobsPage(q,page,rows.Count>10,linked,rows.Take(10).ToList()));
    }

    [HttpGet]
    public async Task<IActionResult> MyWork(int id,CancellationToken ct)
    {
        if(!await access.IsTechnicianAsync() || !await access.CanAsync("JobCards","View") ||
            (await access.SettingsAsync())?.TechnicianAssignment!=true)return Forbid();
        await using var read=await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable,ct);
        var job=await AssignedJobs().SingleOrDefaultAsync(x=>x.Id==id,ct);
        if(job is null)return NotFound();
        var tasks=await db.Database.SqlQuery<TechnicianTaskLine>($"""
            SELECT l.Description,l.Quantity,CONVERT(bit,CASE WHEN l.ProductId IS NULL THEN 0 ELSE 1 END) IsPart
            FROM dbo.JobEstimateLines l JOIN dbo.JobCards j ON j.Id=l.JobCardId JOIN dbo.Technicians t ON t.Id=j.TechnicianId
            WHERE j.Id={id} AND j.BranchId={BranchId} AND t.UserId={access.UserId} AND t.Active=1
            """).ToListAsync(ct);
        var work=await db.Database.SqlQuery<long>($"""
            SELECT COALESCE(SUM(DATEDIFF_BIG(second,w.StartedUtc,w.EndedUtc)),0) AS Value
            FROM dbo.TechnicianWorkSessions w WHERE w.JobCardId={id} AND w.TechnicianId={job.TechnicianId} AND w.EndedUtc IS NOT NULL
            """).SingleAsync(ct);
        var running=await db.Database.SqlQuery<int>($"SELECT Id AS Value FROM dbo.TechnicianWorkSessions WHERE JobCardId={id} AND TechnicianId={job.TechnicianId} AND EndedUtc IS NULL").AnyAsync(ct);
        ViewData["ServiceChecks"]=await ServiceChecks(id,job.Status,job.RowVersion,ct);
        if((await access.SettingsAsync())?.ComputerDiagnosis==true && await db.Database.SqlQuery<int>($"SELECT l.Id AS Value FROM dbo.JobEstimateLines l JOIN dbo.GarageServices s ON s.Id=l.ServiceId WHERE l.JobCardId={id} AND s.Module=4").AnyAsync(ct))
        {
            ViewData["DiagnosisSelected"]=true;
            ViewData["DiagnosticRecords"]=await DiagnosticRows(id).OrderByDescending(x=>x.Id).Take(50).ToListAsync(ct);
        }
        await read.CommitAsync(ct);
        return View(new TechnicianJobPage(job,tasks,work,running));
    }

    [HttpGet]
    public async Task<IActionResult> WorkshopReport(string group="all",string? q=null,int? customerId=null,int? vehicleId=null,
        int? technicianId=null,int? serviceId=null,int? module=null,DateOnly? from=null,DateOnly? to=null,int page=1,
        string? output=null,bool history=false,CancellationToken ct=default)
    {
        var settings=(await access.SettingsAsync())!;
        if(history && (!settings.ServiceHistory||!settings.Vehicle) || vehicleId.HasValue&&!settings.Vehicle) return Forbid();
        if(output=="pdf" && !await access.CanAsync("Reports","Print")) return Forbid();
        if(output=="csv" && !await access.CanAsync("Reports","Export")) return Forbid();
        var today=DateOnly.FromDateTime(DateTime.UtcNow.AddHours(3));
        var first=from??(history?today.AddDays(-365):today.AddDays(1-today.Day));
        var last=to??today;
        q=q?.Trim()??"";
        if(!ModelState.IsValid || q.Length>150 || first.Year<1900 || first>last || last>today ||
            last.DayNumber-first.DayNumber>366 || customerId is <=0 || vehicleId is <=0 || technicianId is <=0 || serviceId is <=0 ||
            (output is not (null or "pdf" or "csv")) ||
            group is not ("all" or "open" or "pending" or "service" or "waiting" or "completed" or "ready" or "delivered" or "cancelled") ||
            (module.HasValue && !settings.EnabledServices().Contains((GarageServiceModule)module.Value))) return BadRequest();
        var start=first.ToDateTime(TimeOnly.MinValue).AddHours(-3);
        var end=last.AddDays(1).ToDateTime(TimeOnly.MinValue).AddHours(-3);
        var query=db.Database.SqlQuery<WorkshopReportRow>($"""
            SELECT j.Id,j.Number,j.CustomerId,j.VehicleId,j.TechnicianId,c.Name Customer,COALESCE(v.Number,N'') Vehicle,j.Km,j.Status,j.CreatedUtc,t.Name Technician
            FROM dbo.JobCards j JOIN dbo.Customers c ON c.Id=j.CustomerId LEFT JOIN dbo.Vehicles v ON v.Id=j.VehicleId
            LEFT JOIN dbo.Technicians t ON t.Id=j.TechnicianId
            WHERE j.BranchId={BranchId} AND j.CreatedUtc>={start} AND j.CreatedUtc<{end}
            AND ({serviceId} IS NULL AND {module} IS NULL OR EXISTS(
                SELECT 1 FROM dbo.JobEstimateLines l JOIN dbo.GarageServices s ON s.Id=l.ServiceId WHERE l.JobCardId=j.Id
                AND ({serviceId} IS NULL OR l.ServiceId={serviceId}) AND ({module} IS NULL OR s.Module={module})))
            """);
        if(customerId.HasValue)query=query.Where(x=>x.CustomerId==customerId);
        if(vehicleId.HasValue)query=query.Where(x=>x.VehicleId==vehicleId);
        if(technicianId.HasValue)query=query.Where(x=>x.TechnicianId==technicianId);
        if(q.Length>0)query=query.Where(x=>x.Number.StartsWith(q)||x.Customer.StartsWith(q)||x.Vehicle.StartsWith(q)||(x.Technician!=null&&x.Technician.StartsWith(q)));
        var (minStatus,maxStatus)=WorkshopReportPage.StatusRange(group);
        query=query.Where(x=>x.Status>=minStatus && x.Status<=maxStatus);
        var ordered=query.OrderByDescending(x=>x.Id);
        if(output!=null)
        {
            var rows=await ordered.Take(1001).ToListAsync(ct);
            if(rows.Count>1000)return BadRequest(UiText.Pick("More than 1,000 jobs. Narrow the filters.","أكثر من ١٠٠٠ بطاقة. ضيق المرشحات."));
            var title=history?UiText.Pick("Service history","سجل الصيانة"):UiText.Pick("Workshop jobs","أعمال الورشة");
            Response.Headers.CacheControl="no-store";
            if(output=="csv")
            {
                var b=new System.Text.StringBuilder();
                b.AppendLine(string.Join(",",new[]{UiText.Pick("Job number","رقم البطاقة"),UiText.Get("Date"),UiText.Get("Customer"),UiText.Get("Vehicle"),UiText.Pick("Technician","الفني"),UiText.Get("Status"),UiText.Pick("KM","العداد")}.Select(ReportCsv.Cell)));
                foreach(var r in rows)b.AppendLine(string.Join(",",new[]{r.Number,r.CreatedUtc.AddHours(3).ToString("dd-MM-yyyy HH:mm"),r.Customer,r.Vehicle,r.Technician??"",JobStatusText.Name(r.Status),r.Km.ToString()}.Select(ReportCsv.Cell)));
                return File(new System.Text.UTF8Encoding(true).GetPreamble().Concat(System.Text.Encoding.UTF8.GetBytes(b.ToString())).ToArray(),"text/csv; charset=utf-8","workshop-jobs.csv");
            }
            var company=await db.Companies.AsNoTracking().SingleOrDefaultAsync(x=>x.Id==1,ct);
            var branch=await db.Branches.AsNoTracking().SingleAsync(x=>x.Id==BranchId,ct);
            var data=rows.Select(r=>new object[]{r.Number+" / "+r.CreatedUtc.AddHours(3).ToString("dd-MM-yyyy HH:mm"),r.Customer+" / "+r.Vehicle,
                JobStatusText.Name(r.Status)+" / "+(r.Technician??"—")+" / "+UiText.Pick("KM","العداد")+": "+r.Km,0m,DBNull.Value,DBNull.Value});
            var pdf=SupplierStatementPdf.RenderTable(title,first.ToString("dd-MM-yyyy")+" – "+last.ToString("dd-MM-yyyy"),
                WorkshopReportPage.GroupLabel(group)+" | "+rows.Count,UiText.Pick("Current branch · job creation dates · not posted revenue","الفرع الحالي · تواريخ إنشاء العمل · ليس إيراداً مرحلاً"),
                [UiText.Pick("Job / date","البطاقة / التاريخ"),UiText.Pick("Customer / vehicle","العميل / المركبة"),UiText.Pick("Status / technician / KM","الحالة / الفني / العداد"),"—","—","—"],
                data,company,branch,User.Identity?.Name??"",textOnly:true);
            db.AccessAudits.Add(new AccessAudit{ActorId=access.UserId,TargetType="JobCardReport",Action="Workshop report print prepared",Details=group,ChangedUtc=DateTime.UtcNow});
            await db.SaveChangesAsync(ct);
            return File(pdf,"application/pdf");
        }
        page=Math.Clamp(page,1,100000);
        var listQuery=ordered;
        page=await Garage_spare_parts.Data.ListPaging.PrepareAsync(this,listQuery,page,ct);
        var list=await listQuery.Skip((page-1)*10).Take(11).ToListAsync(ct);
        return View(new WorkshopReportPage(group,q,customerId,vehicleId,technicianId,serviceId,module,first,last,page,list.Count>10,history,list.Take(10).ToList(),settings.EnabledServices(),settings.TechnicianAssignment));
    }

    [HttpGet]
    public async Task<IActionResult> TechnicianWorkload(int page=1,CancellationToken ct=default,string? q=null,string? output=null)
    {
        if(!await access.CanAsync("JobCards","View") || !await access.CanAsync("Reports","View") ||
            !(await access.SettingsAsync())!.TechnicianAssignment) return Forbid();
        q=q?.Trim()??"";
        if(!ModelState.IsValid||q.Length>150||output is not (null or "pdf" or "csv"))return BadRequest();
        if(output=="pdf"&&!await access.CanAsync("Reports","Print")||output=="csv"&&!await access.CanAsync("Reports","Export"))return Forbid();
        page=Math.Clamp(page,1,100000);
        var query=db.Database.SqlQuery<TechnicianWorkloadRow>($"""
            SELECT t.Id TechnicianId,t.Code,t.Name,t.Specialization,
                COUNT(j.Id) AssignedJobs,
                SUM(CASE WHEN j.Status BETWEEN 1 AND 5 THEN 1 ELSE 0 END) AwaitingWork,
                SUM(CASE WHEN j.Status=6 THEN 1 ELSE 0 END) InService,
                SUM(CASE WHEN j.Status=7 THEN 1 ELSE 0 END) WaitingParts,
                SUM(CASE WHEN j.Status BETWEEN 8 AND 10 THEN 1 ELSE 0 END) Finishing,
                (SELECT COUNT(*) FROM dbo.TechnicianWorkSessions w JOIN dbo.JobCards s ON s.Id=w.JobCardId
                 WHERE w.TechnicianId=t.Id AND s.BranchId={BranchId} AND w.EndedUtc IS NULL) RunningSessions
            FROM dbo.Technicians t
            LEFT JOIN dbo.JobCards j ON j.TechnicianId=t.Id AND j.BranchId={BranchId} AND j.Status BETWEEN 1 AND 10
            WHERE t.Active=1
            GROUP BY t.Id,t.Code,t.Name,t.Specialization
            """).Where(x=>x.Code.StartsWith(q)||x.Name.StartsWith(q)||x.Specialization!=null&&x.Specialization.StartsWith(q))
            .OrderBy(x=>x.AssignedJobs).ThenBy(x=>x.Code).ThenBy(x=>x.TechnicianId);
        if(output!=null)
        {
            var export=await query.Take(1001).ToListAsync(ct);
            if(export.Count>1000)return BadRequest(UiText.Pick("Narrow the filters to 1,000 technicians.","ضيق المرشحات إلى ١٠٠٠ فني."));
            Response.Headers.CacheControl="no-store";
            if(output=="csv")
            {
                var csv=new System.Text.StringBuilder();
                csv.AppendLine(string.Join(",",TechnicianWorkloadRow.Headers().Select(ReportCsv.Cell)));
                foreach(var row in export)csv.AppendLine(string.Join(",",row.Cells().Select(ReportCsv.Cell)));
                return File(new System.Text.UTF8Encoding(true).GetPreamble().Concat(System.Text.Encoding.UTF8.GetBytes(csv.ToString())).ToArray(),"text/csv; charset=utf-8","technician-workload.csv");
            }
            var company=await db.Companies.AsNoTracking().SingleOrDefaultAsync(x=>x.Id==1,ct);
            var branch=await db.Branches.AsNoTracking().SingleAsync(x=>x.Id==BranchId,ct);
            return File(SupplierStatementPdf.RenderTable(UiText.Pick("Technician workload","عبء عمل الفنيين"),DateTime.UtcNow.AddHours(3).ToString("dd-MM-yyyy HH:mm")+" | "+q,
                UiText.Pick("Open jobs","الأعمال المفتوحة")+": "+export.Sum(x=>(long)x.AssignedJobs),UiText.Pick("Current assignments; not a capacity forecast","التكليفات الحالية؛ ليست توقعاً للطاقة"),
                [UiText.Pick("Technician / specialization","الفني والتخصص"),UiText.Pick("Open / awaiting / in service","المفتوحة والانتظار وقيد الخدمة"),UiText.Pick("Waiting parts / finishing / running","انتظار القطع والإنهاء والمؤقتات"),"—","—","—"],
                export.Select(x=>new object[]{x.Code+" — "+x.Name+" | "+x.Specialization,x.AssignedJobs+" / "+x.AwaitingWork+" / "+x.InService,x.WaitingParts+" / "+x.Finishing+" / "+x.RunningSessions,0m,DBNull.Value,DBNull.Value}),company,branch,User.Identity?.Name??"",textOnly:true),"application/pdf");
        }
        var listQuery=query;
        page=await Garage_spare_parts.Data.ListPaging.PrepareAsync(this,listQuery,page,ct);
        var rows=await listQuery.Skip((page-1)*10).Take(11).ToListAsync(ct);
        return View(new TechnicianWorkloadPage(page,rows.Count>10,rows.Take(10).ToList(),q));
    }

    [HttpGet]
    public async Task<IActionResult> TechnicianPerformance(DateOnly? from=null,DateOnly? to=null,
        int? technicianId=null,int page=1,string? output=null,CancellationToken ct=default)
    {
        if(!await access.CanAsync("JobCards","View") || !await access.CanAsync("Reports","View") ||
            !(await access.SettingsAsync())!.TechnicianAssignment) return Forbid();
        if(output=="pdf" && !await access.CanAsync("Reports","Print")) return Forbid();
        if(output=="csv" && !await access.CanAsync("Reports","Export")) return Forbid();
        var today=DateOnly.FromDateTime(DateTime.UtcNow.AddHours(3));
        var first=from??today.AddDays(1-today.Day);
        var last=to??today;
        if(!ModelState.IsValid || first.Year<1900 || first>last || last>today ||
            last.DayNumber-first.DayNumber>366 || technicianId is <=0 ||
            output is not (null or "pdf" or "csv")) return BadRequest();
        var start=first.ToDateTime(TimeOnly.MinValue).AddHours(-3);
        var end=last.AddDays(1).ToDateTime(TimeOnly.MinValue).AddHours(-3);
        // Attribute time to the technician recorded on each session, not the current job assignment.
        // Clip closed sessions to the selected Kuwait dates; unfinished sessions are not actual closed hours.
        var query=Garage_spare_parts.Data.TechnicianPerformance.Query(db,BranchId,start,end,technicianId).OrderBy(x=>x.Code).ThenBy(x=>x.TechnicianId);
        if(output!=null)
        {
            var rows=await query.Take(1001).ToListAsync(ct);
            if(rows.Count>1000)return BadRequest(UiText.Pick("More than 1,000 technicians. Narrow the filters.","أكثر من ١٠٠٠ فني. ضيق المرشحات."));
            Response.Headers.CacheControl="no-store";
            if(output=="csv")
            {
                var csv=new System.Text.StringBuilder();
                csv.AppendLine(string.Join(",",TechnicianPerformanceRow.Headers.Select(ReportCsv.Cell)));
                foreach(var row in rows)csv.AppendLine(string.Join(",",row.Cells().Select(ReportCsv.Cell)));
                return File(new System.Text.UTF8Encoding(true).GetPreamble().Concat(System.Text.Encoding.UTF8.GetBytes(csv.ToString())).ToArray(),
                    "text/csv; charset=utf-8","technician-performance.csv");
            }
            var company=await db.Companies.AsNoTracking().SingleOrDefaultAsync(x=>x.Id==1,ct);
            var branch=await db.Branches.AsNoTracking().SingleAsync(x=>x.Id==BranchId,ct);
            var data=rows.Select(r=>new object[]{r.Code,r.Name,
                UiText.Pick("Jobs","الأعمال")+": "+r.Jobs+" / "+UiText.Pick("Sessions","الجلسات")+": "+r.Sessions+" / "+
                UiText.Pick("Hours","الساعات")+": "+r.Hours.ToString("0.000"),0m,DBNull.Value,DBNull.Value});
            var pdf=SupplierStatementPdf.RenderTable(UiText.Pick("Technician performance","أداء الفنيين"),
                first.ToString("dd-MM-yyyy")+" – "+last.ToString("dd-MM-yyyy"),
                UiText.Pick("Technicians","الفنيون")+": "+rows.Count,
                UiText.Pick("Current branch · recorded closed hours only","الفرع الحالي · الساعات المغلقة المسجلة فقط"),
                [TechnicianPerformanceRow.Headers[0],TechnicianPerformanceRow.Headers[1],UiText.Pick("Jobs / sessions / hours","الأعمال / الجلسات / الساعات"),"—","—","—"],
                data,company,branch,User.Identity?.Name??"",textOnly:true);
            db.AccessAudits.Add(new AccessAudit{ActorId=access.UserId,TargetType="JobCardReport",Action="Technician performance print prepared",Details=first+" / "+last,ChangedUtc=DateTime.UtcNow});
            await db.SaveChangesAsync(ct);
            return File(pdf,"application/pdf");
        }
        page=Math.Clamp(page,1,100000);
        var listQuery=query;
        page=await Garage_spare_parts.Data.ListPaging.PrepareAsync(this,listQuery,page,ct);
        var list=await listQuery.Skip((page-1)*10).Take(11).ToListAsync(ct);
        return View(new TechnicianPerformancePage(first,last,technicianId,page,list.Count>10,list.Take(10).ToList()));
    }

    [HttpGet]
    public async Task<IActionResult> DispatchReport(string stage="all",string? q=null,DateOnly? from=null,DateOnly? to=null,
        int? technicianId=null,int page=1,string? output=null,CancellationToken ct=default)
    {
        if(output=="pdf" && !await access.CanAsync("Reports","Print")) return Forbid();
        if(output=="csv" && !await access.CanAsync("Reports","Export")) return Forbid();
        var today=DateOnly.FromDateTime(DateTime.UtcNow.AddHours(3));
        var first=from??today.AddDays(1-today.Day);
        var last=to??today;
        q=q?.Trim()??"";
        if(!ModelState.IsValid || q.Length>150 || first.Year<1900 || first>last || last>today ||
            last.DayNumber-first.DayNumber>366 || technicianId is <=0 || !DispatchReportPage.Stages.Contains(stage) ||
            output is not (null or "pdf" or "csv")) return BadRequest();
        var start=first.ToDateTime(TimeOnly.MinValue).AddHours(-3);
        var end=last.AddDays(1).ToDateTime(TimeOnly.MinValue).AddHours(-3);
        var query=db.Database.SqlQuery<DispatchReportRow>($"""
            SELECT d.JobCardId,j.Number,c.Name Customer,COALESCE(v.Number,N'') Vehicle,j.Status,j.TechnicianId,t.Name Technician,
                d.RequestType,d.CustomerLocation,d.VehicleLocation,d.EmergencyContact,d.MobileTeam,d.CreatedUtc,
                d.DispatchedUtc,d.ArrivedUtc,d.StartedUtc,d.CompletedUtc,
                CASE WHEN j.Status=12 THEN 6 WHEN j.Status=11 THEN 7 WHEN d.CompletedUtc IS NOT NULL AND j.Status>=8 THEN 5
                     WHEN d.StartedUtc IS NOT NULL THEN 4 WHEN d.ArrivedUtc IS NOT NULL THEN 3
                     WHEN d.DispatchedUtc IS NOT NULL THEN 2 ELSE 1 END Stage
            FROM dbo.MobileDispatches d JOIN dbo.JobCards j ON j.Id=d.JobCardId
            JOIN dbo.Customers c ON c.Id=j.CustomerId LEFT JOIN dbo.Vehicles v ON v.Id=j.VehicleId
            LEFT JOIN dbo.Technicians t ON t.Id=j.TechnicianId
            WHERE j.BranchId={BranchId} AND d.CreatedUtc>={start} AND d.CreatedUtc<{end}
            """);
        if(technicianId.HasValue) query=query.Where(x=>x.TechnicianId==technicianId);
        if(q.Length>0) query=query.Where(x=>x.Number.StartsWith(q)||x.Customer.StartsWith(q)||x.Vehicle.StartsWith(q)||
            x.RequestType.StartsWith(q)||(x.MobileTeam!=null && x.MobileTeam.StartsWith(q))||(x.Technician!=null && x.Technician.StartsWith(q)));
        if(stage!="all"){var value=int.Parse(stage,System.Globalization.CultureInfo.InvariantCulture);query=query.Where(x=>x.Stage==value);}
        var ordered=query.OrderByDescending(x=>x.CreatedUtc).ThenByDescending(x=>x.JobCardId);
        if(output!=null)
        {
            var rows=await ordered.Take(1001).ToListAsync(ct);
            if(rows.Count>1000) return BadRequest(UiText.Pick("More than 1,000 dispatch records. Narrow the filters.","أكثر من ١٠٠٠ سجل إرسال. ضيق المرشحات."));
            var title=UiText.Pick("Mobile garage dispatch report","تقرير إرسال الورشة المتنقلة");
            Response.Headers.CacheControl="no-store";
            byte[] bytes;
            if(output=="csv")
            {
                var csv=new System.Text.StringBuilder();
                csv.AppendLine(string.Join(",",DispatchReportPage.Headers.Select(ReportCsv.Cell)));
                foreach(var row in rows) csv.AppendLine(string.Join(",",row.Cells().Select(ReportCsv.Cell)));
                bytes=new System.Text.UTF8Encoding(true).GetPreamble().Concat(System.Text.Encoding.UTF8.GetBytes(csv.ToString())).ToArray();
            }
            else
            {
                var company=await db.Companies.AsNoTracking().SingleOrDefaultAsync(x=>x.Id==1,ct);
                var branch=await db.Branches.AsNoTracking().SingleAsync(x=>x.Id==BranchId,ct);
                var data=rows.Select(r=>new object[]{r.Number+" / "+MobileDispatchRow.LocalTime(r.CreatedUtc)+" / "+DispatchReportPage.StageLabel(r.Stage),
                    r.Customer+" / "+r.Vehicle+" / "+r.RequestType,
                    UiText.Pick("Team / technician","الفريق / الفني")+": "+(r.MobileTeam??"—")+" / "+(r.Technician??"—")+"\n"+
                    UiText.Pick("Vehicle location","موقع المركبة")+": "+r.VehicleLocation+"\n"+
                    UiText.Pick("Customer location","موقع العميل")+": "+r.CustomerLocation+" / "+r.EmergencyContact+"\n"+
                    string.Join(" | ",r.Times().Skip(1).Select(t=>t.Label+": "+MobileDispatchRow.LocalTime(t.Time))),0m,DBNull.Value,DBNull.Value});
                bytes=SupplierStatementPdf.RenderTable(title,first.ToString("dd-MM-yyyy")+" – "+last.ToString("dd-MM-yyyy"),
                    DispatchReportPage.FilterLabel(stage)+" | "+rows.Count,
                    UiText.Pick("Current branch · recorded request dates · elapsed times are not labour hours","الفرع الحالي · تواريخ الطلب المسجلة · الأوقات ليست ساعات العمل"),
                    [UiText.Pick("Job / request / stage","البطاقة / الطلب / المرحلة"),UiText.Pick("Customer / vehicle / type","العميل / المركبة / النوع"),UiText.Pick("Dispatch details and times","تفاصيل وأوقات الإرسال"),"—","—","—"],
                    data,company,branch,User.Identity?.Name??"",textOnly:true);
            }
            db.AccessAudits.Add(new AccessAudit{ActorId=access.UserId,TargetType="JobCardReport",Action=output=="pdf"?"Dispatch report print prepared":"Dispatch report CSV exported",Details=stage,ChangedUtc=DateTime.UtcNow});
            await db.SaveChangesAsync(ct);
            return output=="pdf"?File(bytes,"application/pdf"):File(bytes,"text/csv; charset=utf-8","mobile-dispatch.csv");
        }
        page=Math.Clamp(page,1,100000);
        var listQuery=ordered;
        page=await Garage_spare_parts.Data.ListPaging.PrepareAsync(this,listQuery,page,ct);
        var list=await listQuery.Skip((page-1)*10).Take(11).ToListAsync(ct);
        return View(new DispatchReportPage(stage,q,first,last,technicianId,page,list.Count>10,list.Take(10).ToList()));
    }

    private IQueryable<JobEstimateLine> EstimateLines(int id) =>
        db.Database.SqlQuery<JobEstimateLine>($"SELECT Id,ServiceId,ProductId,Description,Quantity,ServiceRate,LabourRate,Discount,NetAmount,TaxAmount FROM dbo.JobEstimateLines WHERE JobCardId={id}");

    [HttpGet]
    public Task<IActionResult> PrintJobCard(int id,CancellationToken ct) => PrintJobDocument(id,false,ct);

    [HttpGet]
    public Task<IActionResult> PrintInspection(int id,CancellationToken ct) => PrintJobDocument(id,true,ct);

    private async Task<IActionResult> PrintJobDocument(int id,bool inspection,CancellationToken ct)
    {
        if(!ModelState.IsValid || id<=0) return BadRequest();
        await using var read=await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable,ct);
        var job=await Rows().SingleOrDefaultAsync(x=>x.Id==id,ct);
        if(job is null) return NotFound();
        List<JobInspectionItem> items=[];
        List<JobEstimateLine> lines=[];
        if(inspection)
        {
            items=await db.Database.SqlQuery<JobInspectionItem>($"SELECT Item,Result,Note FROM dbo.JobInspections WHERE JobCardId={id}").OrderBy(x=>x.Item).ToListAsync(ct);
            if(!JobInspectionItem.Valid(items)) return Conflict(UiText.Pick("No complete saved inspection is available.","لا يوجد فحص محفوظ مكتمل."));
        }
        else
        {
            lines=await EstimateLines(id).OrderBy(x=>x.Id).Take(1001).ToListAsync(ct);
            if(lines.Count>1000) return BadRequest(UiText.Pick("Job exceeds the report limit.","تتجاوز بطاقة العمل حد التقرير."));
        }
        var company=await db.Companies.AsNoTracking().SingleOrDefaultAsync(x=>x.Id==1,ct);
        var branch=await db.Branches.AsNoTracking().SingleAsync(x=>x.Id==BranchId,ct);
        await read.CommitAsync(ct);
        var pdf=JobDocumentPdf.Render(job,items,lines,inspection,company,branch,User.Identity?.Name??"");
        db.AccessAudits.Add(new AccessAudit{ActorId=access.UserId,TargetId=id,TargetType="JobCard",
            Action=inspection?"Inspection print prepared":"Job card print prepared",ChangedUtc=DateTime.UtcNow});
        await db.SaveChangesAsync(ct);
        Response.Headers.CacheControl="no-store";
        return File(pdf,"application/pdf");
    }

    [HttpGet]
    public async Task<IActionResult> PrintEstimate(int id,CancellationToken ct)
    {
        if(!ModelState.IsValid || id<=0) return BadRequest();
        await using var read=await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable,ct);
        var row=await Rows().SingleOrDefaultAsync(x=>x.Id==id,ct);
        if(row is null) return NotFound();
        var lines=await EstimateLines(id).OrderBy(x=>x.Id).Take(1001).ToListAsync(ct);
        if(lines.Count>1000) return BadRequest(UiText.Pick("Estimate exceeds the report limit.","يتجاوز التقدير حد التقرير."));
        var company=await db.Companies.AsNoTracking().SingleOrDefaultAsync(x=>x.Id==1,ct);
        var branch=await db.Branches.AsNoTracking().SingleAsync(x=>x.Id==BranchId,ct);
        await read.CommitAsync(ct);
        Response.Headers.CacheControl="no-store";
        return File(JobEstimatePdf.Render(row,lines,company,branch,User.Identity?.Name??""),"application/pdf");
    }
    [HttpGet]
    public async Task<IActionResult> Details(int id,CancellationToken ct)
    {
        var row=await Rows().SingleOrDefaultAsync(x=>x.Id==id,ct);
        if(row is null) return NotFound();
        ViewData["EstimateLines"]=await EstimateLines(id).OrderBy(x=>x.Id).ToListAsync(ct);
        ViewData["RequestedServices"]=await db.Database.SqlQuery<RequestedServiceRow>($"""
            SELECT r.ServiceId,r.Module,r.ServiceName,r.EstimatedMinutes FROM dbo.JobRequestedServices r
            JOIN dbo.JobCards j ON j.Id=r.JobCardId WHERE j.Id={id} AND j.BranchId={BranchId}
            """).OrderBy(r=>r.Module).ThenBy(r=>r.ServiceId).ToListAsync(ct);
        if(await access.CanAsync("Sales","View")&&await access.CanAsync("CustomerAccounts","View"))
            ViewData["JobBalance"]=await db.Database.SqlQuery<JobBalanceRow>($"""
              SELECT CONVERT(decimal(28,3),COALESCE(a.Available,0)) CustomerAdvanceAvailable,
               CONVERT(decimal(28,3),COALESCE(t.Total,0)) InvoiceTotal,CONVERT(decimal(28,3),COALESCE(r.Amount,0)) Returned,
               CONVERT(decimal(28,3),COALESCE(p.Amount,0)) PaidNet,CONVERT(decimal(28,3),COALESCE(al.Amount,0)) AdvanceAllocated
              FROM dbo.JobCards j LEFT JOIN dbo.SalesInvoices i ON i.JobCardId=j.Id AND i.BranchId=j.BranchId
              OUTER APPLY(SELECT SUM(-CONVERT(decimal(28,3),e.Amount)-COALESCE(x.Amount,0)) Available
                FROM dbo.PartyAccountEntries e OUTER APPLY(SELECT SUM(CONVERT(decimal(28,3),Amount)) Amount FROM dbo.AdvanceAllocations WHERE AdvanceId=e.Id) x
                WHERE e.BranchId=j.BranchId AND e.CustomerId=j.CustomerId AND e.Kind=3 AND e.OriginalId IS NULL
                AND NOT EXISTS(SELECT 1 FROM dbo.PartyAccountEntries er WHERE er.OriginalId=e.Id)) a
              OUTER APPLY(SELECT SUM(CONVERT(decimal(28,3),l.NetAmount+l.TaxAmount)) Total FROM dbo.SalesLines l WHERE l.InvoiceId=i.Id) t
              OUTER APPLY(SELECT SUM(CONVERT(decimal(28,3),l.NetAmount+l.TaxAmount)) Amount FROM dbo.SalesReturnLines l WHERE l.InvoiceId=i.Id) r
              OUTER APPLY(SELECT SUM(CONVERT(decimal(28,3),CASE WHEN x.OriginalId IS NULL AND x.ReturnId IS NULL THEN x.Amount ELSE -x.Amount END)) Amount FROM dbo.SalesPayments x WHERE x.InvoiceId=i.Id) p
              OUTER APPLY(SELECT SUM(CONVERT(decimal(28,3),x.Amount)) Amount FROM dbo.AdvanceAllocations x WHERE x.SalesInvoiceId=i.Id) al
              WHERE j.Id={id} AND j.BranchId={BranchId}
              """).SingleAsync(ct);
        if(await access.CanAsync("Sales","View"))
        {
            ViewData["SupplementSource"]=await db.Database.SqlQuery<SupplementalJobLinkRow>($"""
                SELECT j.Id JobId,j.Number JobNumber,i.Id InvoiceId,i.Number InvoiceNumber,x.ReturnId,j.Status,x.Reason
                FROM dbo.JobSupplementLinks x JOIN dbo.SalesInvoices i ON i.Id=x.OriginalInvoiceId
                JOIN dbo.JobCards j ON j.Id=i.JobCardId AND j.BranchId={BranchId}
                JOIN dbo.JobCards child ON child.Id=x.JobCardId AND child.BranchId=j.BranchId
                WHERE x.JobCardId={id}
                """).SingleOrDefaultAsync(ct);
            ViewData["SupplementChildren"]=await db.Database.SqlQuery<SupplementalJobLinkRow>($"""
                SELECT j.Id JobId,j.Number JobNumber,ni.Id InvoiceId,ni.Number InvoiceNumber,x.ReturnId,j.Status,x.Reason
                FROM dbo.JobSupplementLinks x JOIN dbo.SalesInvoices i ON i.Id=x.OriginalInvoiceId AND i.BranchId={BranchId}
                JOIN dbo.JobCards j ON j.Id=x.JobCardId AND j.BranchId=i.BranchId
                LEFT JOIN dbo.SalesInvoices ni ON ni.JobCardId=j.Id AND ni.BranchId=j.BranchId
                WHERE i.JobCardId={id}
                """).OrderByDescending(x=>x.JobId).Take(100).ToListAsync(ct);
        }
        ViewData["OriginBooking"]=await BookingRows().SingleOrDefaultAsync(b=>b.JobCardId==id,ct);
        ViewData["IsFreeWarranty"]=await db.Database.SqlQuery<int>($"SELECT JobCardId AS Value FROM dbo.FreeWarrantyJobs WHERE JobCardId={id}").AnyAsync(ct);
        if(ViewData["IsFreeWarranty"] is true && (await access.SettingsAsync())?.Warranty==true && await access.CanAsync("Sales","View"))
            ViewData["FreeWarranty"]=await FreeWarrantyJobs.Query(db,BranchId).SingleOrDefaultAsync(f=>f.JobCardId==id,ct);
        var settings=(await access.SettingsAsync())!;
        if(settings.Vehicle && row.HasVehicle && settings.GeneralService && row.Status==11 && await db.Database.SqlQuery<int>($"SELECT l.Id AS Value FROM dbo.JobEstimateLines l JOIN dbo.GarageServices s ON s.Id=l.ServiceId WHERE l.JobCardId={id} AND s.Module=1").AnyAsync(ct))
        {
            ViewData["MaintenanceAvailable"]=true;
            ViewData["MaintenancePlan"]=await MaintenanceReminders.Query(db,BranchId).SingleOrDefaultAsync(p=>p.JobCardId==id,ct);
        }
        ViewData["PartsReady"]=await db.Database.SqlQuery<bool>($"""
            SELECT CONVERT(bit,CASE WHEN EXISTS(
              SELECT 1 FROM (SELECT ProductId,SUM(Quantity) Quantity FROM dbo.JobEstimateLines WHERE JobCardId={id} AND ProductId IS NOT NULL GROUP BY ProductId) e
              FULL OUTER JOIN (SELECT ProductId,-SUM(CONVERT(decimal(28,3),Quantity)) Net FROM dbo.JobPartMovements WHERE JobCardId={id} AND BranchId={BranchId} GROUP BY ProductId HAVING SUM(CONVERT(decimal(28,3),Quantity))<>0) m ON m.ProductId=e.ProductId
              WHERE e.ProductId IS NULL OR m.ProductId IS NULL OR e.Quantity<>m.Net) THEN 0 ELSE 1 END) [Value]
            """).SingleAsync(ct);
        ViewData["AllPartsReturned"]=!await db.Database.SqlQuery<int>($"""
            SELECT ProductId [Value] FROM dbo.JobPartMovements WHERE JobCardId={id} AND BranchId={BranchId}
            GROUP BY ProductId HAVING SUM(CONVERT(decimal(28,3),Quantity))<>0
            """).AnyAsync(ct);
        if(settings.SpareParts && settings.Inventory && await access.CanAsync("Inventory","View"))
        {
            ViewData["PartsAvailability"]=await db.Database.SqlQuery<JobPartAvailability>($"""
                SELECT l.ProductId,p.Code,p.Name,l.Quantity Required,
                    COALESCE(b.Quantity,CONVERT(decimal(18,3),0)) Available,p.Active,
                    CONVERT(decimal(28,3),COALESCE(q.Issued,0)) Issued,CONVERT(decimal(28,3),COALESCE(q.Returned,0)) Returned
                FROM dbo.JobEstimateLines l JOIN dbo.JobCards j ON j.Id=l.JobCardId
                JOIN dbo.Products p ON p.Id=l.ProductId
                LEFT JOIN dbo.StockBalances b ON b.BranchId=j.BranchId AND b.ProductId=p.Id
                OUTER APPLY(SELECT SUM(CASE WHEN m.Quantity<0 THEN -CONVERT(decimal(28,3),m.Quantity) ELSE 0 END) Issued,
                    SUM(CASE WHEN m.Quantity>0 THEN CONVERT(decimal(28,3),m.Quantity) ELSE 0 END) Returned
                    FROM dbo.JobPartMovements m WHERE m.JobCardId=j.Id AND m.BranchId=j.BranchId AND m.ProductId=l.ProductId) q
                WHERE j.Id={id} AND j.BranchId={BranchId}
                """).OrderBy(x=>x.Code).ToListAsync(ct);
            ViewData["JobPartHistory"]=await db.Database.SqlQuery<JobPartMovementRow>($"""
                SELECT m.VoucherId,m.IssueVoucherId,v.Number,m.MovementType,m.ProductId,p.Code,p.Name,m.Quantity,m.CostAmount,v.PostedUtc,
                    CONVERT(decimal(28,3),CASE WHEN m.MovementType=1 THEN -m.Quantity-COALESCE(q.Returned,0) ELSE 0 END) Returnable
                FROM dbo.JobPartMovements m JOIN dbo.StockVouchers v ON v.Id=m.VoucherId JOIN dbo.Products p ON p.Id=m.ProductId
                OUTER APPLY(SELECT SUM(CONVERT(decimal(28,3),r.Quantity)) Returned FROM dbo.JobPartMovements r
                    WHERE r.IssueVoucherId=m.VoucherId AND r.ProductId=m.ProductId AND r.BranchId=m.BranchId AND r.MovementType<>1) q
                WHERE m.JobCardId={id} AND m.BranchId={BranchId}
                """).OrderByDescending(x=>x.VoucherId).ThenBy(x=>x.Code).Take(501).ToListAsync(ct);
        }
        ViewData["InspectionItems"]=settings.Vehicle && row.HasVehicle && settings.VehicleInspection
            ? await db.Database.SqlQuery<JobInspectionItem>($"SELECT Item,Result,Note FROM dbo.JobInspections WHERE JobCardId={id}").OrderBy(x=>x.Item).ToListAsync(ct)
            : new List<JobInspectionItem>();
        ViewData["Photos"]=settings.PhotoUpload
            ? await db.Database.SqlQuery<JobPhotoRow>($"SELECT Id,Stage,CreatedUtc FROM dbo.JobPhotos WHERE JobCardId={id}").OrderBy(x=>x.Stage).ThenBy(x=>x.Id).ToListAsync(ct)
            : new List<JobPhotoRow>();
        if(settings.MobileGarage || settings.ComputerDiagnosis)
        {
            var modules=await db.Database.SqlQuery<int>($"""
                SELECT DISTINCT s.Module AS Value FROM dbo.JobEstimateLines l JOIN dbo.GarageServices s ON s.Id=l.ServiceId
                JOIN dbo.JobCards j ON j.Id=l.JobCardId WHERE j.Id={id} AND j.BranchId={BranchId}
                """).ToListAsync(ct);
            if(settings.MobileGarage && modules.Contains(10))
            {
                ViewData["MobileSelected"]=true;
                ViewData["MobileDispatch"]=await MobileRows(id).SingleOrDefaultAsync(ct);
            }
            if(settings.ComputerDiagnosis && modules.Contains(4))
            {
                ViewData["DiagnosisSelected"]=true;
                ViewData["DiagnosticRecords"]=await DiagnosticRows(id).OrderByDescending(x=>x.Id).Take(50).ToListAsync(ct);
            }
        }
        if(settings.TechnicianAssignment)
        {
            ViewData["WorkSessions"]=await db.Database.SqlQuery<TechnicianWorkRow>($"""
                SELECT w.Id,w.TechnicianId,t.Name Technician,w.StartedUtc,w.EndedUtc,w.EndReason,
                    COALESCE(u.UserName,N'—') StartedBy,e.UserName EndedBy
                FROM dbo.TechnicianWorkSessions w JOIN dbo.JobCards j ON j.Id=w.JobCardId
                JOIN dbo.Technicians t ON t.Id=w.TechnicianId JOIN dbo.Users u ON u.UserId=w.StartedBy
                LEFT JOIN dbo.Users e ON e.UserId=w.EndedBy
                WHERE j.Id={id} AND j.BranchId={BranchId}
                """).OrderByDescending(x=>x.Id).Take(100).ToListAsync(ct);
            ViewData["WorkSeconds"]=await db.Database.SqlQuery<long>($"""
                SELECT COALESCE(SUM(DATEDIFF_BIG(second,w.StartedUtc,w.EndedUtc)),CONVERT(bigint,0)) [Value]
                FROM dbo.TechnicianWorkSessions w JOIN dbo.JobCards j ON j.Id=w.JobCardId
                WHERE j.Id={id} AND j.BranchId={BranchId} AND w.EndedUtc IS NOT NULL
                """).SingleAsync(ct);
            ViewData["EstimatedMinutes"]=await db.Database.SqlQuery<decimal>($"""
                SELECT CONVERT(decimal(28,3),COALESCE(SUM(CONVERT(decimal(28,3),s.EstimatedMinutes)*l.Quantity),0)) [Value]
                FROM dbo.JobEstimateLines l JOIN dbo.GarageServices s ON s.Id=l.ServiceId
                JOIN dbo.JobCards j ON j.Id=l.JobCardId WHERE j.Id={id} AND j.BranchId={BranchId}
                """).SingleAsync(ct);
        }
        ViewData["ServiceChecks"]=await ServiceChecks(id,row.Status,row.RowVersion,ct);
        ViewData["QualityChecks"]=await QualityRows(id).OrderByDescending(x=>x.Id).Take(50).ToListAsync(ct);
        ViewData["JobHistory"]=await db.Database.SqlQuery<JobHistoryRow>($"""
            SELECT a.Id,a.Action,a.Details,a.ChangedUtc,COALESCE(u.UserName,N'—') Actor
            FROM dbo.AccessLog a JOIN dbo.JobCards j ON j.Id=a.TargetId
            LEFT JOIN dbo.Users u ON u.UserId=a.ActorId
            WHERE a.TargetType=N'JobCard' AND j.Id={id} AND j.BranchId={BranchId}
            """).OrderByDescending(x=>x.Id).Take(100).ToListAsync(ct);
        return View(row);
    }

    private IQueryable<JobServiceCheckRow> ServiceCheckRows(int id)=>db.Database.SqlQuery<JobServiceCheckRow>($"""
            SELECT c.Id,c.Module,c.Stage,c.EstimateLineId,l.Description Service,c.Component,c.ReadingsJson,c.Findings,c.Measurements,c.Passed,c.RecordedUtc,COALESCE(u.UserName,N'—') Recorder
            FROM dbo.JobServiceChecks c JOIN dbo.JobCards j ON j.Id=c.JobCardId JOIN dbo.Users u ON u.UserId=c.UserId
            LEFT JOIN dbo.JobEstimateLines l ON l.Id=c.EstimateLineId
            WHERE j.Id={id} AND j.BranchId={BranchId}
            """);
    private async Task<JobServiceChecksPage> ServiceChecks(int id,int status,byte[] version,CancellationToken ct)
    {
        var enabled=(await access.SettingsAsync())!.EnabledServices().Select(m=>(int)m).Where(JobServiceCheckRow.Supported).ToArray();
        if(enabled.Length==0)return new(id,status,version,[],[]);
        var targets=await db.Database.SqlQuery<JobServiceCheckTarget>($"""
            SELECT l.Id,s.Module,l.Description Service FROM dbo.JobEstimateLines l JOIN dbo.GarageServices s ON s.Id=l.ServiceId
            JOIN dbo.JobCards j ON j.Id=l.JobCardId WHERE j.Id={id} AND j.BranchId={BranchId}
            """).Where(m=>enabled.Contains(m.Module)).OrderBy(m=>m.Id).Take(100).ToListAsync(ct);
        var rows=await ServiceCheckRows(id).Where(c=>enabled.Contains(c.Module)).OrderByDescending(c=>c.Id).Take(100).ToListAsync(ct);
        return new(id,status,version,targets,rows);
    }

    [HttpPost,ValidateAntiForgeryToken]
    public async Task<IActionResult> RecordServiceCheck(JobServiceCheckInput input,CancellationToken ct)
    {
        if(!ModelState.IsValid || input.Version is not {Length:8} || !JobServiceCheckRow.Supported(input.Module) ||
            (input.Stage==1 && input.Passed==true) || string.IsNullOrWhiteSpace(input.Findings) || string.IsNullOrWhiteSpace(input.Measurements) || !ServiceCheckCatalog.TryReadings(input,out var readings))return BadRequest();
        try
        {
            await db.Database.ExecuteSqlInterpolatedAsync($"""
                EXEC dbo.RecordJobServiceCheck @BranchId={BranchId},@UserId={access.UserId!.Value},@JobId={input.Id},
                @Version={input.Version},@Module={input.Module},@Stage={input.Stage},@Findings={input.Findings},
                @Measurements={input.Measurements},@Passed={input.Passed},@EstimateLineId={input.EstimateLineId},@Component={input.Component},@ReadingsJson={readings}
                """,ct);
        }
        catch(SqlException e) when(e.Number is >=52200 and <=52204 or 1205)
        {
            TempData["JobError"]=UiText.Pick("Service check not saved. Check assignment, enabled service, status, initial findings and record version.",
                "لم يحفظ فحص الخدمة. تحقق من التعيين والخدمة النشطة والحالة والفحص الأولي وإصدار السجل.");
        }
        return RedirectToAction(await access.IsTechnicianAsync()?nameof(MyWork):nameof(Details),new{id=input.Id});
    }

    [HttpGet]
    public async Task<IActionResult> Maintenance(string filter="due",int page=1,CancellationToken ct=default,bool pdf=false)
    {
        if((await access.SettingsAsync()) is not {Vehicle:true,GeneralService:true})return Forbid();
        if(filter is not ("due" or "open" or "all"))return BadRequest();
        var query=MaintenanceReminders.Query(db,BranchId);
        if(filter=="due")query=query.Where(x=>x.IsDue);
        else if(filter=="open")query=query.Where(x=>x.CompletedJobId==null && x.CancelledUtc==null);
        page=Math.Clamp(page,1,100000);
        if(pdf)
        {
            if(!await access.CanAsync("Reports","View") || !await access.CanAsync("Reports","Print"))return Forbid();
            var company=await db.Companies.AsNoTracking().SingleOrDefaultAsync(x=>x.Id==1,ct);
            var branch=await db.Branches.AsNoTracking().SingleAsync(x=>x.Id==BranchId,ct);
            var export=await query.OrderByDescending(x=>x.IsDue).ThenBy(x=>x.DueDate).ThenByDescending(x=>x.JobCardId).Take(1001).ToListAsync(ct);
            if(export.Count>1000)return BadRequest(UiText.Pick("Narrow the filters to 1,000 rows before printing.","ضيق المرشحات إلى ١٠٠٠ صف قبل الطباعة."));
            var status=filter=="due"?UiText.Pick("Due","مستحق"):filter=="open"?UiText.Pick("All open","جميع المفتوحة"):UiText.Get("All");
            var bytes=SupplierStatementPdf.RenderTable(UiText.Pick("Periodic maintenance reminders","تذكيرات الصيانة الدورية"),status,
                UiText.Pick("Plans","الخطط")+": "+export.Count,UiText.Pick("Current branch; Kuwait date or saved vehicle KM","الفرع الحالي؛ تاريخ الكويت أو عداد المركبة المحفوظ"),
                [UiText.Pick("Job / customer / vehicle","العمل والعميل والمركبة"),UiText.Pick("Current KM / next date / KM","العداد الحالي والتاريخ والعداد القادم"),UiText.Pick("Status / notes","الحالة والملاحظات"),"—","—","—"],
                export.Select(x=>new object[]{x.Number+" | "+x.Customer+" | "+x.Vehicle,x.CurrentKm+" / "+x.DueDate?.ToString("dd-MM-yyyy")+" / "+x.DueKm,(x.Open?(x.IsDue?UiText.Pick("Due","مستحق"):UiText.Pick("Upcoming","قادم")):x.CompletedJobId.HasValue?UiText.Pick("Completed","مكتمل"):UiText.Pick("Cancelled","ملغى"))+" | "+x.Note+" "+x.CancellationReason,0m,DBNull.Value,DBNull.Value}),company,branch,User.Identity?.Name??"",textOnly:true);
            return File(bytes,"application/pdf");
        }
        var listQuery=query.OrderByDescending(x=>x.IsDue).ThenBy(x=>x.DueDate).ThenByDescending(x=>x.JobCardId);
        page=await Garage_spare_parts.Data.ListPaging.PrepareAsync(this,listQuery,page,ct);
        var rows=await listQuery.Skip((page-1)*10).Take(11).ToListAsync(ct);
        return View(new MaintenancePage(filter,page,rows.Count>10,rows.Take(10).ToList()));
    }

    [HttpPost,ValidateAntiForgeryToken]
    public async Task<IActionResult> RecordMaintenance(MaintenancePlanInput input,CancellationToken ct)
    {
        if(!await access.CanAsync("JobCards",input.Action==1?"Edit":"Approve")||(await access.SettingsAsync()) is not {Vehicle:true,GeneralService:true})return Forbid();
        if(!ModelState.IsValid || input.Version is not (null or {Length:8}) ||
          (input.Action==1 && ((!input.DueDate.HasValue&&!input.DueKm.HasValue)||string.IsNullOrWhiteSpace(input.Note))) ||
          (input.Action==2 && string.IsNullOrWhiteSpace(input.FollowupNumber)) ||
          (input.Action==3 && string.IsNullOrWhiteSpace(input.Reason)))return BadRequest();
        try
        {
            await db.Database.ExecuteSqlInterpolatedAsync($"""
                EXEC dbo.RecordMaintenancePlan @BranchId={BranchId},@UserId={access.UserId!.Value},@JobId={input.Id},
                @Action={input.Action},@Version={input.Version},@DueDate={input.DueDate},@DueKm={input.DueKm},
                @Note={input.Note},@FollowupNumber={input.FollowupNumber},@Reason={input.Reason}
                """,ct);
        }
        catch(SqlException e) when(e.Number is >=52200 and <=52204 or 2601 or 2627 or 1205)
        {
            TempData["MaintenanceError"]=UiText.Pick("Plan not saved. Check next date/KM, existing open plan, record version or later delivered job.","لم تحفظ الخطة. تحقق من التاريخ أو العداد والخطة المفتوحة وإصدار السجل أو العمل اللاحق المسلم.");
        }
        return RedirectToAction(nameof(Details),new{id=input.Id});
    }

    private IQueryable<ServiceBookingRow> BookingRows()
    {
        var arabic=UiText.Arabic;
        return db.Database.SqlQuery<ServiceBookingRow>($"""
            SELECT b.Id,b.CustomerId,b.VehicleId,b.ServiceId,s.Module,c.Name Customer,COALESCE(v.Number,N'') Vehicle,
                CASE WHEN {arabic}=1 THEN COALESCE(NULLIF(s.ArabicName,N''),s.Name) ELSE s.Name END Service,
                b.ScheduledUtc,b.Note,b.JobCardId,b.CancelledUtc,b.CancellationReason,b.RowVersion,v.CurrentKm Km
            FROM dbo.ServiceBookings b JOIN dbo.Customers c ON c.Id=b.CustomerId JOIN dbo.Vehicles v ON v.Id=b.VehicleId
            JOIN dbo.GarageServices s ON s.Id=b.ServiceId WHERE b.BranchId={BranchId}
            """);
    }
    private async Task<int[]> BookingModules() => (await access.SettingsAsync()) is {Vehicle:true} settings
        ? settings.EnabledServices().Select(m=>(int)m).Where(m=>m==1||m==9).ToArray() : [];

    [HttpGet]
    public async Task<IActionResult> Bookings(DateOnly? from=null,DateOnly? to=null,int page=1,CancellationToken ct=default)
    {
        var enabled=await BookingModules();
        if(enabled.Length==0)return Forbid();
        var today=DateOnly.FromDateTime(DateTime.UtcNow.AddHours(3));
        var first=from??today.AddDays(-7);var last=to??today.AddDays(30);
        if(!ModelState.IsValid || first.Year<1900 || first>last || last>today.AddYears(2) || last.DayNumber-first.DayNumber>366)return BadRequest();
        var start=first.ToDateTime(TimeOnly.MinValue).AddHours(-3);var end=last.AddDays(1).ToDateTime(TimeOnly.MinValue).AddHours(-3);
        page=Math.Clamp(page,1,100000);
        var listQuery=BookingRows().Where(b=>enabled.Contains(b.Module)&&b.ScheduledUtc>=start&&b.ScheduledUtc<end)
            .OrderBy(b=>b.ScheduledUtc).ThenBy(b=>b.Id);
        page=await Garage_spare_parts.Data.ListPaging.PrepareAsync(this,listQuery,page,ct);
        var rows=await listQuery.Skip((page-1)*10).Take(11).ToListAsync(ct);
        return View(new ServiceBookingsPage(first,last,page,rows.Count>10,rows.Take(10).ToList()));
    }

    [HttpGet]
    public async Task<IActionResult> BookingEdit(int id=0,int? maintenanceJobId=null,CancellationToken ct=default)
    {
        var enabled=await BookingModules();
        if(enabled.Length==0 || !await access.CanAsync("JobCards",id==0?"Add":"Edit"))return Forbid();
        if(id==0)
        {
            var input=new ServiceBookingInput{Token=Guid.NewGuid(),Scheduled=DateTime.UtcNow.AddHours(4)};
            if(maintenanceJobId.HasValue)
            {
                if(!enabled.Contains(1))return Forbid();
                var plan=await MaintenanceReminders.Query(db,BranchId).SingleOrDefaultAsync(p=>p.JobCardId==maintenanceJobId.Value,ct);
                if(plan is null || !plan.Open)return NotFound();
                input.CustomerId=plan.CustomerId;input.VehicleId=plan.VehicleId;input.Note=plan.Note;
                if(plan.DueDate is DateOnly due && due>DateOnly.FromDateTime(DateTime.UtcNow.AddHours(3)))input.Scheduled=due.ToDateTime(new TimeOnly(9,0));
            }
            return View(input);
        }
        var row=await BookingRows().Where(b=>enabled.Contains(b.Module)).SingleOrDefaultAsync(b=>b.Id==id,ct);
        if(row is null||!row.Open)return NotFound();
        return View(new ServiceBookingInput{Id=row.Id,Version=row.RowVersion,CustomerId=row.CustomerId,VehicleId=row.VehicleId,ServiceId=row.ServiceId,Scheduled=row.ScheduledUtc.AddHours(3),Note=row.Note});
    }

    [HttpPost,ValidateAntiForgeryToken]
    public async Task<IActionResult> BookingEdit(ServiceBookingInput input,CancellationToken ct)
    {
        if(!await access.CanAsync("JobCards",input.Id==0?"Add":"Edit") || (await BookingModules()).Length==0)return Forbid();
        if(!ModelState.IsValid || input.Id<0 || (input.Id==0?input.Token==Guid.Empty:input.Version is not {Length:8}) ||
            input.Scheduled.Year<1900 || input.Scheduled.Year>2100 || string.IsNullOrWhiteSpace(input.Note))return View(input);
        try
        {
            await db.Database.ExecuteSqlInterpolatedAsync($"""
                EXEC dbo.RecordServiceBooking @BranchId={BranchId},@UserId={access.UserId!.Value},@Action={(input.Id==0?1:2)},@Id={input.Id},
                @Version={input.Version},@CustomerId={input.CustomerId},@VehicleId={input.VehicleId},@ServiceId={input.ServiceId},
                @ScheduledUtc={input.Scheduled.AddHours(-3)},@Note={input.Note},@Token={input.Token}
                """,ct);
        }
        catch(SqlException e) when(e.Number is >=52200 and <=52204 or 2601 or 2627 or 1205)
        {
            ModelState.AddModelError("",UiText.Pick("Booking not saved. Check service, customer, date, duplicate slot and record version.","لم يحفظ الحجز. تحقق من الخدمة والعميل والتاريخ وتكرار الموعد وإصدار السجل."));
            return View(input);
        }
        return RedirectToAction(nameof(Bookings));
    }

    [HttpPost,ValidateAntiForgeryToken]
    public async Task<IActionResult> CancelBooking(int id,byte[]? version,string? reason,CancellationToken ct)
    {
        if(id<=0 || version is not {Length:8} || string.IsNullOrWhiteSpace(reason)||reason.Length>250)return BadRequest();
        try
        {
            await db.Database.ExecuteSqlInterpolatedAsync($"EXEC dbo.RecordServiceBooking @BranchId={BranchId},@UserId={access.UserId!.Value},@Action=3,@Id={id},@Version={version},@Reason={reason}",ct);
        }
        catch(SqlException e) when(e.Number is >=52200 and <=52204 or 1205)
        {
            TempData["BookingError"]=UiText.Pick("Booking not cancelled. Reload and check status.","لم يلغ الحجز. أعد التحميل وتحقق من الحالة.");
        }
        return RedirectToAction(nameof(Bookings));
    }

    private IQueryable<MobileDispatchRow> MobileRows(int id) => db.Database.SqlQuery<MobileDispatchRow>($"""
        SELECT d.JobCardId,d.RequestType,d.CustomerLocation,d.VehicleLocation,d.EmergencyContact,d.MobileTeam,d.CreatedUtc,
        d.DispatchedUtc,d.ArrivedUtc,d.StartedUtc,d.CompletedUtc
        FROM dbo.MobileDispatches d JOIN dbo.JobCards j ON j.Id=d.JobCardId WHERE j.Id={id} AND j.BranchId={BranchId}
        """);

    private IQueryable<JobDiagnosticRow> DiagnosticRows(int id) => db.Database.SqlQuery<JobDiagnosticRow>($"""
        SELECT d.Id,d.Stage,d.SystemType,d.TroubleCodes,d.Findings,d.LiveData,d.Cleared,d.ProgrammingNotes,d.RecordedUtc,COALESCE(u.UserName,N'—') Recorder
        FROM dbo.JobDiagnosticRecords d JOIN dbo.JobCards j ON j.Id=d.JobCardId JOIN dbo.Users u ON u.UserId=d.UserId
        WHERE j.Id={id} AND j.BranchId={BranchId}
        """);

    [HttpPost,ValidateAntiForgeryToken]
    public async Task<IActionResult> MobileDispatch(MobileDispatchInput input,CancellationToken ct)
    {
        if(!ModelState.IsValid || input.Version is not {Length:8}) return BadRequest();
        try
        {
            await db.Database.ExecuteSqlInterpolatedAsync($"""
                EXEC dbo.UpdateMobileDispatch @BranchId={BranchId},@UserId={access.UserId!.Value},@JobId={input.Id},@Version={input.Version},@Action={input.Action},
                @RequestType={input.RequestType},@CustomerLocation={input.CustomerLocation},@VehicleLocation={input.VehicleLocation},@EmergencyContact={input.EmergencyContact},@MobileTeam={input.MobileTeam}
                """,ct);
        }
        catch(SqlException e) when(e.Number is >=52200 and <=52204 or 1205)
        {
            TempData["JobError"]=UiText.Pick("Dispatch rejected. Check approval, assignment, required fields and job status.","تعذر تسجيل الإرسال. تحقق من الموافقة والتعيين والحقول وحالة العمل.");
        }
        return RedirectToAction(nameof(Details),new{id=input.Id});
    }

    [HttpPost,ValidateAntiForgeryToken]
    public async Task<IActionResult> RecordDiagnostic(JobDiagnosticInput input,CancellationToken ct)
    {
        if(!ModelState.IsValid || input.Version is not {Length:8} || string.IsNullOrWhiteSpace(input.Findings) || (input.Cleared && string.IsNullOrWhiteSpace(input.TroubleCodes))) return BadRequest();
        try
        {
            await db.Database.ExecuteSqlInterpolatedAsync($"""
                EXEC dbo.RecordJobDiagnostic @BranchId={BranchId},@UserId={access.UserId!.Value},@JobId={input.Id},@Version={input.Version},@Stage={input.Stage},@SystemType={input.SystemType},
                @TroubleCodes={input.TroubleCodes},@Findings={input.Findings},@LiveData={input.LiveData},@Cleared={input.Cleared},@ProgrammingNotes={input.ProgrammingNotes}
                """,ct);
        }
        catch(SqlException e) when(e.Number is >=52200 and <=52204 or 1205)
        {
            TempData["JobError"]=UiText.Pick("Diagnostic record rejected. Check job stage and reload.","تعذر تسجيل التشخيص. تحقق من مرحلة العمل وأعد التحميل.");
        }
        return RedirectToAction(await access.IsTechnicianAsync()?nameof(MyWork):nameof(Details),new{id=input.Id});
    }

    [HttpGet]
    public async Task<IActionResult> PrintServiceRecord(int id,string kind,CancellationToken ct,int? module=null)
    {
        if(!ModelState.IsValid || id<=0 || kind is not ("mobile" or "diagnosis" or "checks") || module.HasValue && (kind!="checks" || !JobServiceCheckRow.Supported(module.Value))) return BadRequest();
        var settings=(await access.SettingsAsync())!;
        if((kind=="mobile" && !settings.MobileGarage) || (kind=="diagnosis" && !settings.ComputerDiagnosis)) return Forbid();
        var job=await Rows().SingleOrDefaultAsync(x=>x.Id==id,ct);
        if(job is null)return NotFound();
        if(kind=="checks")
        {
            if(!await access.CanAsync("Reports","View")||!await access.CanAsync("Reports","Print"))return Forbid();
            var enabled=settings.EnabledServices().Select(m=>(int)m).Where(JobServiceCheckRow.Supported).ToArray();
            if(enabled.Length==0||module.HasValue&&!enabled.Contains(module.Value))return Forbid();
            var records=ServiceCheckRows(id).Where(r=>enabled.Contains(r.Module));
            if(module.HasValue)records=records.Where(r=>r.Module==module.Value);
            var saved=await records.OrderBy(r=>r.Id).Take(1001).ToListAsync(ct);
            if(saved.Count==0)return NotFound();
            if(saved.Count>1000)return BadRequest(UiText.Pick("Select a service category to print up to 1,000 checks.","اختر فئة خدمة لطباعة ما يصل إلى ١٠٠٠ فحص."));
            var checkCompany=await db.Companies.AsNoTracking().SingleOrDefaultAsync(x=>x.Id==1,ct);
            var checkBranch=await db.Branches.AsNoTracking().SingleAsync(x=>x.Id==BranchId,ct);
            var checkPdf=JobDocumentPdf.RenderChecks(job,saved,checkCompany,checkBranch,User.Identity?.Name??"");
            db.AccessAudits.Add(new AccessAudit{ActorId=access.UserId,TargetId=id,TargetType="JobCard",Action="Specialized checks print prepared",Details=module?.ToString()??"all",ChangedUtc=DateTime.UtcNow});
            await db.SaveChangesAsync(ct);
            Response.Headers.CacheControl="no-store";
            return File(checkPdf,"application/pdf");
        }
        var rows=new List<object[]>();
        void Add(string label,string value,string note="")=>rows.Add(new object[]{label,value,note,0m,DBNull.Value,DBNull.Value});
        Add(UiText.Get("Customer"),job.Customer);
        Add(UiText.Get("Vehicle"),job.Vehicle);
        Add(UiText.Pick("Technician","الفني"),job.Technician??"—");
        if(kind=="mobile")
        {
            var d=await MobileRows(id).SingleOrDefaultAsync(ct);
            if(d is null)return NotFound();
            Add(UiText.Pick("Request type","نوع الطلب"),d.RequestType);
            Add(UiText.Pick("Customer location","موقع العميل"),d.CustomerLocation);
            Add(UiText.Pick("Vehicle location","موقع المركبة"),d.VehicleLocation);
            Add(UiText.Pick("Emergency contact","هاتف الطوارئ"),d.EmergencyContact);
            Add(UiText.Pick("Mobile team","الفريق المتنقل"),d.MobileTeam??"—");
            foreach(var entry in d.Times())Add(entry.Label,MobileDispatchRow.LocalTime(entry.Time));
        }
        else
        {
            var records=await DiagnosticRows(id).OrderBy(x=>x.Id).Take(1001).ToListAsync(ct);
            if(records.Count==0)return NotFound();
            if(records.Count>1000)return BadRequest();
            foreach(var r in records)
            {
                Add(JobDiagnosticRow.StageLabel(r.Stage),JobDiagnosticRow.SystemLabel(r.SystemType),MobileDispatchRow.LocalTime(r.RecordedUtc)+" / "+r.Recorder);
                Add(UiText.Pick("Fault codes","رموز الأعطال"),r.TroubleCodes??"—",r.Cleared?UiText.Pick("Cleared (recorded)","تم تسجيل المسح"):"—");
                Add(UiText.Pick("Findings","نتائج التشخيص"),"",r.Findings);
                if(!string.IsNullOrEmpty(r.LiveData))Add(UiText.Pick("Live data","البيانات الحية"),"",r.LiveData);
                if(!string.IsNullOrEmpty(r.ProgrammingNotes))Add(UiText.Pick("Reset / programming record","سجل إعادة الضبط / البرمجة"),"",r.ProgrammingNotes);
            }
        }
        var company=await db.Companies.AsNoTracking().SingleOrDefaultAsync(x=>x.Id==1,ct);
        var branch=await db.Branches.AsNoTracking().SingleAsync(x=>x.Id==BranchId,ct);
        var title=kind=="mobile"?UiText.Pick("Mobile dispatch record","سجل الإرسال المتنقل"):UiText.Pick("Diagnostic report","تقرير التشخيص");
        var pdf=SupplierStatementPdf.RenderTable(title,job.Number,JobStatusText.Name(job.Status),
            UiText.Pick("Saved records — not an invoice or live hardware connection","سجلات محفوظة — ليست فاتورة أو اتصالاً مباشراً بالجهاز"),
            [UiText.Pick("Field","الحقل"),UiText.Pick("Value","القيمة"),UiText.Pick("Notes","الملاحظات"),"—","—","—"],rows,company,branch,User.Identity?.Name??"",textOnly:true);
        db.AccessAudits.Add(new AccessAudit{ActorId=access.UserId,TargetId=id,TargetType="JobCard",Action="Service record print prepared",Details=kind,ChangedUtc=DateTime.UtcNow});
        await db.SaveChangesAsync(ct);
        Response.Headers.CacheControl="no-store";
        return File(pdf,"application/pdf");
    }

    private IQueryable<JobQualityRow> QualityRows(int id) => db.Database.SqlQuery<JobQualityRow>($"""
        SELECT q.Id,q.WorkVerified,q.SafetyVerified,q.ConditionVerified,q.FinalInspection,q.Note,q.CheckedUtc,u.UserName Inspector
        FROM dbo.JobQualityChecks q JOIN dbo.JobCards j ON j.Id=q.JobCardId JOIN dbo.Users u ON u.UserId=q.UserId
        WHERE j.Id={id} AND j.BranchId={BranchId}
        """);

    [HttpPost,ValidateAntiForgeryToken]
    public async Task<IActionResult> Quality(JobQualityInput input,CancellationToken ct)
    {
        if(!ModelState.IsValid || input.Version is not {Length:8} || string.IsNullOrWhiteSpace(input.Note) ||
           input.WorkVerified is null || input.SafetyVerified is null || input.ConditionVerified is null || input.FinalInspection is null) return BadRequest();
        try
        {
            await db.Database.ExecuteSqlInterpolatedAsync($"""
                EXEC dbo.RecordJobQuality @BranchId={BranchId},@UserId={access.UserId!.Value},@JobId={input.Id},@Version={input.Version},
                @WorkVerified={input.WorkVerified},@SafetyVerified={input.SafetyVerified},@ConditionVerified={input.ConditionVerified},@FinalInspection={input.FinalInspection},@Note={input.Note.Trim()}
                """,ct);
        }
        catch(SqlException e) when(e.Number is >=52200 and <=52204 or 1205)
        {
            TempData["JobError"]=UiText.Pick("Quality check rejected. Verify permissions and reload.","تعذر تسجيل فحص الجودة. تحقق من الصلاحيات وأعد التحميل.");
        }
        return RedirectToAction(nameof(Details),new{id=input.Id});
    }

    [HttpGet]
    public async Task<IActionResult> PrintQuality(int id,int checkId,CancellationToken ct)
    {
        if(!ModelState.IsValid || id<=0 || checkId<=0) return BadRequest();
        var job=await Rows().SingleOrDefaultAsync(x=>x.Id==id,ct);
        var check=await QualityRows(id).SingleOrDefaultAsync(x=>x.Id==checkId,ct);
        if(job is null || check is null) return NotFound();
        var company=await db.Companies.AsNoTracking().SingleOrDefaultAsync(x=>x.Id==1,ct);
        var branch=await db.Branches.AsNoTracking().SingleAsync(x=>x.Id==BranchId,ct);
        var rows=new List<object[]>();
        void Add(string label,string result,string note="")=>rows.Add(new object[]{label,result,note,0m,DBNull.Value,DBNull.Value});
        Add(UiText.Get("Customer"),job.Customer);
        Add(UiText.Get("Vehicle"),job.Vehicle);
        Add(UiText.Pick("Inspector","الفاحص"),check.Inspector);
        Add(UiText.Get("Date"),check.CheckedUtc.AddHours(3).ToString("dd-MM-yyyy HH:mm"));
        foreach(var item in check.Results()) Add(item.Label,JobQualityRow.Result(item.Passed));
        Add(UiText.Get("Status"),JobQualityRow.Result(check.Passed),check.Note);
        var pdf=SupplierStatementPdf.RenderTable(UiText.Pick("Quality check","فحص الجودة"),job.Number+" / "+check.Id,
            JobQualityRow.Result(check.Passed),UiText.Pick("Saved checklist — not an invoice","قائمة الفحص المحفوظة — ليست فاتورة"),
            [UiText.Pick("Item","البند"),UiText.Get("Status"),UiText.Pick("Notes","ملاحظات"),"—","—","—"],rows,company,branch,User.Identity?.Name??"",textOnly:true);
        db.AccessAudits.Add(new AccessAudit{ActorId=access.UserId,TargetId=id,TargetType="JobCard",Action="Quality print prepared",Details=checkId.ToString(),ChangedUtc=DateTime.UtcNow});
        await db.SaveChangesAsync(ct);
        Response.Headers.CacheControl="no-store";
        return File(pdf,"application/pdf");
    }

    private async Task<IActionResult> IntakeView(JobCardInput input,CancellationToken ct)
    {
        var modules=(await access.SettingsAsync())!.EnabledServices();
        var selected=input.SelectedServiceIds.Take(100).Distinct().ToArray();
        ViewData["IntakeSelections"]=await db.GarageServices.AsNoTracking()
            .Where(x=>selected.Contains(x.Id)&&x.Active&&modules.Contains(x.Module))
            .OrderBy(x=>x.Code).Select(x=>new RequestedServiceRow{ServiceId=x.Id,Module=(int)x.Module,ServiceName=x.Name,EstimatedMinutes=x.EstimatedMinutes}).ToListAsync(ct);
        return View("Create",input);
    }

    [HttpGet]
    public async Task<IActionResult> Create(int? bookingId=null,int? originalJobId=null,int? returnId=null,int? returnLineId=null,CancellationToken ct=default)
    {
        if(originalJobId.HasValue)
        {
            if(bookingId.HasValue||returnId.HasValue!=returnLineId.HasValue||!await access.CanAsync("Sales","View"))return BadRequest();
            if(returnId.HasValue && (!await access.CanAsync("Sales","Reverse")||!await access.CanAsync("Inventory","View")))return Forbid();
            var source=await db.Database.SqlQuery<SupplementalSourceRow>($"""
                SELECT j.Id JobId,j.Number JobNumber,i.Id InvoiceId,i.Number InvoiceNumber,j.CustomerId,j.VehicleId,v.CurrentKm Km
                FROM dbo.JobCards j JOIN dbo.SalesInvoices i ON i.JobCardId=j.Id AND i.BranchId=j.BranchId
                JOIN dbo.SalesDeliveries d ON d.InvoiceId=i.Id AND d.ReversedUtc IS NULL LEFT JOIN dbo.Vehicles v ON v.Id=j.VehicleId
                WHERE j.Id={originalJobId} AND j.BranchId={BranchId} AND j.Status=11
                """).SingleOrDefaultAsync(ct);
            if(source==null)return NotFound();
            if(returnId.HasValue&&!await db.Database.SqlQuery<int>($"""
                SELECT l.LineId AS Value FROM dbo.SalesReturnLines l JOIN dbo.SalesReturns r ON r.Id=l.ReturnId AND r.InvoiceId=l.InvoiceId
                WHERE r.Id={returnId} AND r.BranchId={BranchId} AND r.InvoiceId={source.InvoiceId} AND l.LineId={returnLineId} AND l.ProductId IS NOT NULL
                AND NOT EXISTS(SELECT 1 FROM dbo.JobSupplementLinks x JOIN dbo.JobCards j ON j.Id=x.JobCardId WHERE x.ReturnId=r.Id AND x.ReturnLineId=l.LineId AND j.Status<>12)
                """).AnyAsync(ct))return NotFound();
            var vehicle=(await access.SettingsAsync())?.Vehicle==true;
            if(vehicle&&source.VehicleId==null)return Conflict(UiText.Pick("Original job has no vehicle. Use its applicable vehicle-free configuration for linked work.","العمل الأصلي دون مركبة. استخدم الإعداد الموافق للعمل المرتبط."));
            return await IntakeView(new JobCardInput{Token=Guid.NewGuid(),OriginalJobId=source.JobId,ReturnId=returnId,ReturnLineId=returnLineId,
                CustomerId=source.CustomerId,VehicleId=vehicle?source.VehicleId:null,Km=vehicle?source.Km:null,FuelLevel=vehicle?0:null},ct);
        }
        if(returnId.HasValue||returnLineId.HasValue)return BadRequest();
        if(!bookingId.HasValue)return await IntakeView(new JobCardInput{Token=Guid.NewGuid(),Km=(await access.SettingsAsync())?.Vehicle==true?0:null,FuelLevel=(await access.SettingsAsync())?.Vehicle==true?0:null},ct);
        var enabled=await BookingModules();
        if(enabled.Length==0)return Forbid();
        var b=await BookingRows().Where(x=>enabled.Contains(x.Module)).SingleOrDefaultAsync(x=>x.Id==bookingId.Value,ct);
        if(b is null || !b.Open)return NotFound();
        return await IntakeView(new JobCardInput{Token=Guid.NewGuid(),BookingId=b.Id,BookingVersion=b.RowVersion,CustomerId=b.CustomerId,
            VehicleId=b.VehicleId,Km=b.Km,FuelLevel=0,Complaint=b.Note,SelectedServiceIds=[b.ServiceId]},ct);
    }
    [HttpPost]
    public async Task<IActionResult> Create(JobCardInput input,CancellationToken ct)
    {
        var intakeSettings=(await access.SettingsAsync())!;
        var vehicle=intakeSettings.Vehicle;
        if(vehicle && (input.VehicleId is null or <=0||input.Km is null||input.FuelLevel is null) ||
           !vehicle && (input.VehicleId.HasValue||input.Km.HasValue||input.FuelLevel.HasValue||input.BookingId.HasValue))
            ModelState.AddModelError("",UiText.Pick("Check the applicable vehicle fields.","تحقق من حقول المركبة المطلوبة."));
        if(input.OriginalJobId.HasValue)
        {
            if(!await access.CanAsync("Sales","View") || input.ReturnId.HasValue && (!await access.CanAsync("Sales","Reverse")||!await access.CanAsync("Inventory","View")))return Forbid();
            if(input.BookingId.HasValue||input.ReturnId.HasValue!=input.ReturnLineId.HasValue||string.IsNullOrWhiteSpace(input.SupplementReason))
                ModelState.AddModelError("",UiText.Pick("Enter the supplemental job reason and source.","أدخل سبب العمل الإضافي ومصدره."));
        }
        else if(input.ReturnId.HasValue||input.ReturnLineId.HasValue||!string.IsNullOrWhiteSpace(input.SupplementReason))return BadRequest();
        if(input.Token==Guid.Empty || intakeSettings.ComplaintRequired&&string.IsNullOrWhiteSpace(input.Complaint) || input.SelectedServiceIds.Count>100 || input.SelectedServiceIds.Any(x=>x<=0) || input.SelectedServiceIds.Distinct().Count()!=input.SelectedServiceIds.Count || input.ExpectedCompletion.HasValue&&(!intakeSettings.CompletionTimeEnabled||input.ExpectedCompletion.Value<DateTime.UtcNow.AddHours(3)||input.ExpectedCompletion.Value>DateTime.UtcNow.AddHours(3).AddYears(2))) ModelState.AddModelError("",UiText.Pick("Check job card details.","تحقق من بيانات بطاقة العمل."));
        if(!ModelState.IsValid) return await IntakeView(input,ct);
        try
        {
            await db.Database.ExecuteSqlInterpolatedAsync($"EXEC dbo.SaveJobCard @BranchId={BranchId},@UserId={access.UserId!.Value},@Token={input.Token},@CustomerId={input.CustomerId},@VehicleId={input.VehicleId},@Km={input.Km},@FuelLevel={input.FuelLevel},@Complaint={input.Complaint?.Trim()??string.Empty},@BookingId={input.BookingId},@BookingVersion={input.BookingVersion},@OriginalJobId={input.OriginalJobId},@ReturnId={input.ReturnId},@ReturnLineId={input.ReturnLineId},@SupplementReason={input.SupplementReason?.Trim()},@Services={System.Text.Json.JsonSerializer.Serialize(input.SelectedServiceIds)},@ExpectedUtc={input.ExpectedCompletion?.AddHours(-3)}",ct);
        }
        catch(SqlException e) when(e.Number is >=52100 and <=52107 or 2601 or 2627 or 1205)
        {
            ModelState.AddModelError("",e.Number switch
            {
                52103=>UiText.Pick("Check vehicle ownership and KM reading.","تحقق من ملكية المركبة وقراءة العداد."),
                52104 or 2601 or 2627=>UiText.Pick("Duplicate job card. Check the list.","بطاقة عمل مكررة. تحقق من القائمة."),
                52105=>UiText.Pick("Configure job card numbering.","اضبط ترقيم بطاقات العمل."),
                52106=>UiText.Pick("Booking changed or already converted. Reopen the booking.","تغير الحجز أو تم تحويله. أعد فتح الحجز."),
                52107=>UiText.Pick("Supplement source changed, is not delivered or already has a replacement job. Reload the original document.","تغير مصدر العمل الإضافي أو لم يسلم أو له عمل استبدال. أعد تحميل المستند الأصلي."),
                _=>UiText.Pick("Job card rejected. Check access and details.","تعذر حفظ بطاقة العمل. تحقق من الصلاحيات والبيانات.")
            });
            return await IntakeView(input,ct);
        }
        {
            var id=await db.Database.SqlQuery<int>($"SELECT Id AS Value FROM dbo.JobCards WHERE RequestToken={input.Token} AND BranchId={BranchId}").SingleAsync(ct);
            return RedirectToAction(nameof(Details),new{id});
        }
    }
    [HttpPost]
    public async Task<IActionResult> PostParts(JobPartInput input,CancellationToken ct)
    {
        if(!ModelState.IsValid || input.Version is not {Length:8} || input.Token==Guid.Empty || !input.Confirmed ||
           string.IsNullOrWhiteSpace(input.Note) || (input.Action==1?input.IssueVoucherId.HasValue:input.IssueVoucherId is null or <=0)) return BadRequest();
        if(!await access.CanAsync("JobCards",input.Action==1?"Edit":"Approve") ||
           !await access.CanAsync("Inventory","Add") || !await access.CanAsync("Inventory","Post") ||
           input.Action!=1 && !await access.CanAsync("Inventory","Reverse")) return Forbid();
        try
        {
            var lines=System.Text.Json.JsonSerializer.Serialize(new[]{new{input.ProductId,input.Quantity}});
            await db.Database.ExecuteSqlInterpolatedAsync($"""
                EXEC dbo.PostJobPartMovement @BranchId={BranchId},@UserId={access.UserId!.Value},@JobId={input.Id},
                    @Version={input.Version},@Action={input.Action},@Token={input.Token},@Note={input.Note.Trim()},@Lines={lines},@IssueVoucherId={input.IssueVoucherId}
                """,ct);
        }
        catch(SqlException e) when(e.Number is >=52200 and <=52205 or >=51000 and <=51012 or 2601 or 2627 or 1205 or 1222 or 8115)
        {
            TempData["JobError"]=UiText.Pick("Parts movement rejected. Check remaining quantities, stock, permissions and job status; reload.","تعذر ترحيل حركة القطع. تحقق من الكميات المتبقية والمخزون والصلاحيات والحالة ثم أعد التحميل.");
        }
        return RedirectToAction(nameof(Details),new{id=input.Id});
    }

    [HttpPost]
    public async Task<IActionResult> AddPackage(JobPackageInput input,CancellationToken ct)
    {
        if(!ModelState.IsValid || input.Version is not {Length:8}) return BadRequest();
        try
        {
            await db.Database.ExecuteSqlInterpolatedAsync($"""
                EXEC dbo.AddJobPackage @BranchId={BranchId},@UserId={access.UserId!.Value},@JobId={input.Id},
                    @Version={input.Version},@PackageId={input.PackageId},@TaxId={input.PackageTaxId}
                """,ct);
        }
        catch(SqlException e) when(e.Number is >=52200 and <=52204 or 2601 or 2627 or 1205 or 8115)
        {
            TempData["JobError"]=UiText.Pick("Package rejected. Check current prices, enabled items, existing estimate lines and job status; reload.","تعذر إضافة الباقة. تحقق من الأسعار والبنود المفعلة والتقدير وحالة العمل ثم أعد التحميل.");
        }
        return RedirectToAction(nameof(Details),new{id=input.Id});
    }

    [HttpPost]
    public async Task<IActionResult> TechnicianWork(TechnicianWorkInput input,CancellationToken ct)
    {
        if(!ModelState.IsValid || input.Version is not {Length:8} || (!input.Start && string.IsNullOrWhiteSpace(input.Note))) return BadRequest();
        try
        {
            await db.Database.ExecuteSqlInterpolatedAsync($"""
                EXEC dbo.RecordTechnicianWork @BranchId={BranchId},@UserId={access.UserId!.Value},@JobId={input.Id},
                    @Version={input.Version},@Start={input.Start},@Note={input.Note}
                """,ct);
        }
        catch(SqlException e) when(e.Number is >=52200 and <=52204 or 2601 or 2627 or 1205)
        {
            TempData["JobError"]=UiText.Pick("Work time rejected. Check active assignment, running session, permissions and job status; reload.",
                "تعذر تسجيل وقت العمل. تحقق من التعيين والجلسة والصلاحيات والحالة ثم أعد التحميل.");
        }
        return RedirectToAction(await access.IsTechnicianAsync()?nameof(MyWork):nameof(Details),new{id=input.Id});
    }

    [HttpPost]
    public async Task<IActionResult> Workflow(JobWorkflowInput input,CancellationToken ct)
    {
        if(!ModelState.IsValid || input.Version is not {Length:8}) return BadRequest();
        try
        {
            await db.Database.ExecuteSqlInterpolatedAsync($"""
                EXEC dbo.UpdateJobEstimate @BranchId={BranchId},@UserId={access.UserId!.Value},@JobId={input.Id},@Version={input.Version},@Action={input.Action},
                @ServiceId={input.ServiceId},@ProductId={input.ProductId},@Quantity={input.Quantity},@Discount={input.Discount},@TaxId={input.TaxId},
                @LineId={input.LineId},@TechnicianId={input.TechnicianId},@Note={input.Note}
                """,ct);
        }
        catch(SqlException e) when(e.Number is >=52200 and <=52206 or >=51000 and <=51011 or 2601 or 2627 or 1205 or 8115)
        {
            TempData["JobError"]=e.Number switch
            {
                51010=>UiText.Pick("Insufficient stock for job parts.","المخزون غير كافٍ لقطع العمل."),
                51004=>UiText.Pick("Inventory posting permission is required.","صلاحية ترحيل المخزون مطلوبة."),
                51007 or 51009=>UiText.Pick("Check active parts and stock units.","تحقق من القطع النشطة ووحدات المخزون."),
                51011=>UiText.Pick("Configure stock voucher numbering.","اضبط ترقيم سندات المخزون."),
                52202=>UiText.Pick("Record changed. Reload and retry.","تغير السجل. أعد التحميل."),
                52205=>UiText.Pick("Parts must be issued before completion.","يجب صرف القطع قبل إكمال العمل."),
                52206=>UiText.Pick("Record passing specialized service tests and before/after diagnosis before completing service.","سجل اختبارات الخدمة الناجحة والتشخيص قبل وبعد الإصلاح قبل الإكمال."),
                52203=>UiText.Pick("Action unavailable at this status.","الإجراء غير متاح لهذه الحالة."),
                _=>UiText.Pick("Check enabled services, amounts, permissions and workflow.","تحقق من الخدمات والمبالغ والصلاحيات وسير العمل.")
            };
        }
        return RedirectToAction(await access.IsTechnicianAsync()?nameof(MyWork):nameof(Details),new{id=input.Id});
    }
    [HttpPost]
    public async Task<IActionResult> Inspect(int id,string? findings,byte[]? version,List<JobInspectionItem> items,CancellationToken ct)
    {
        if(!ModelState.IsValid || version is not {Length:8} || string.IsNullOrWhiteSpace(findings) || findings.Length>2000 || !JobInspectionItem.Valid(items)) return BadRequest();
        try
        {
            var json=System.Text.Json.JsonSerializer.Serialize(items);
            await db.Database.ExecuteSqlInterpolatedAsync($"EXEC dbo.SaveJobInspection @BranchId={BranchId},@UserId={access.UserId!.Value},@JobId={id},@Version={version},@Findings={findings.Trim()},@Items={json}",ct);
        }
        catch(SqlException e) when(e.Number is >=52300 and <=52303 or 1205)
        {
            return Conflict(UiText.Pick("Inspection rejected. Check access and reload the job.","تعذر حفظ الفحص. تحقق من الصلاحيات وأعد التحميل."));
        }
        return RedirectToAction(nameof(Details),new{id});
    }

    [HttpPost, RequestSizeLimit(2200000)]
    public async Task<IActionResult> UploadPhoto(int id,int stage,byte[]? version,IFormFile? photo,CancellationToken ct)
    {
        if(!ModelState.IsValid || stage is not (1 or 2) || version is not {Length:8} || photo is null || photo.Length is <45 or >2097152) return BadRequest();
        using var buffer=new MemoryStream((int)photo.Length);
        await photo.CopyToAsync(buffer,ct);
        var bytes=buffer.ToArray();
        if(!CompanyController.ValidPng(bytes,2097152)) return BadRequest(UiText.Pick("Choose a valid PNG image, up to 2 MB and 1024 × 1024 pixels.","اختر صورة PNG صالحة حتى ٢ ميغابايت و١٠٢٤ × ١٠٢٤ بكسل."));
        await using var transaction=await db.Database.BeginTransactionAsync(ct);
        var changed=await db.Database.ExecuteSqlInterpolatedAsync($"""
            UPDATE j SET Status=Status FROM dbo.JobCards j
            WHERE j.Id={id} AND j.BranchId={BranchId} AND j.RowVersion={version}
            AND (({stage}=1 AND j.Status IN(1,2)) OR ({stage}=2 AND j.Status IN(8,9,10)))
            AND EXISTS(SELECT 1 FROM dbo.ModuleSettings WHERE Id=1 AND Garage=1 AND JobCard=1 AND Customer=1 AND PhotoUpload=1)
            AND (SELECT COUNT(*) FROM dbo.JobPhotos WHERE JobCardId=j.Id AND Stage={stage})<5
            """,ct);
        if(changed!=1) return Conflict(UiText.Pick("Photo limit reached or job changed. Reload.","تم بلوغ حد الصور أو تغيرت البطاقة. أعد التحميل."));
        await db.Database.ExecuteSqlInterpolatedAsync($"INSERT dbo.JobPhotos(JobCardId,Stage,Content,UserId,CreatedUtc) VALUES({id},{stage},{bytes},{access.UserId!.Value},SYSUTCDATETIME())",ct);
        db.AccessAudits.Add(new AccessAudit{ActorId=access.UserId,TargetId=id,TargetType="JobCard",Action="Job photo added",ChangedUtc=DateTime.UtcNow});
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return RedirectToAction(nameof(Details),new{id});
    }

    [HttpGet]
    public async Task<IActionResult> Photo(int id,CancellationToken ct)
    {
        var bytes=await db.Database.SqlQuery<byte[]>($"SELECT p.Content AS Value FROM dbo.JobPhotos p JOIN dbo.JobCards j ON j.Id=p.JobCardId WHERE p.Id={id} AND j.BranchId={BranchId}").SingleOrDefaultAsync(ct);
        if(bytes is null) return NotFound();
        Response.Headers["X-Content-Type-Options"]="nosniff";
        Response.Headers["Cache-Control"]="no-store";
        return File(bytes,"image/png",$"job-photo-{id}.png");
    }
}
