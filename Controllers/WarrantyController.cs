using Garage_spare_parts.Data;
using Garage_spare_parts.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
namespace Garage_spare_parts.Controllers;

[Authorize]
public class WarrantyController(AppDbContext db,AccessControl access) : Controller
{
    private int BranchId=>HttpContext.Session.GetInt32("BranchId")!.Value;
    private IQueryable<WarrantyRow> Rows()=>db.Database.SqlQuery<WarrantyRow>($"""
        SELECT w.LineId,j.Id JobId,i.Id InvoiceId,j.Number JobNumber,i.Number InvoiceNumber,
            i.CustomerName Customer,COALESCE(v.Number,N'') Vehicle,l.ProductName Service,w.WarrantyDays,w.CapturedUtc,
            d.PostedUtc DeliveredUtc,DATEADD(day,w.WarrantyDays,d.PostedUtc) ExpiresUtc,
            CONVERT(bit,CASE WHEN EXISTS(SELECT 1 FROM dbo.SalesReturnLines r WHERE r.LineId=l.Id) THEN 1 ELSE 0 END) Returned,
            a.Status ClaimStatus
        FROM dbo.JobWarrantyTerms w JOIN dbo.SalesLines l ON l.Id=w.LineId
        JOIN dbo.SalesInvoices i ON i.Id=l.InvoiceId JOIN dbo.JobCards j ON j.Id=i.JobCardId LEFT JOIN dbo.Vehicles v ON v.Id=j.VehicleId
        LEFT JOIN dbo.SalesDeliveries d ON d.InvoiceId=i.Id AND d.ReversedUtc IS NULL
        OUTER APPLY(SELECT TOP(1) Status FROM dbo.JobWarrantyClaims WHERE LineId=w.LineId AND Status<>3 AND Status<>5 ORDER BY Id DESC) a
        WHERE i.BranchId={BranchId} AND j.BranchId={BranchId}
        """);
    private IQueryable<WarrantyClaimRow> Claims(int id)=>db.Database.SqlQuery<WarrantyClaimRow>($"""
        SELECT c.Id,c.Status,c.Complaint,c.ReportedUtc,u.UserName ReportedBy,c.RepeatJobId,r.Number RepeatJob,c.DecisionNote,
          c.DecidedUtc,d.UserName DecidedBy,c.ClosureNote,c.ClosedUtc,e.UserName ClosedBy,c.RowVersion,
          CONVERT(bit,CASE WHEN f.JobCardId IS NULL THEN 0 ELSE 1 END) FreeService,f.DeliveredUtc FreeDeliveredUtc
        FROM dbo.JobWarrantyClaims c JOIN dbo.JobWarrantyTerms w ON w.LineId=c.LineId
        JOIN dbo.SalesLines l ON l.Id=w.LineId JOIN dbo.SalesInvoices i ON i.Id=l.InvoiceId
        JOIN dbo.Users u ON u.UserId=c.ReportedBy LEFT JOIN dbo.Users d ON d.UserId=c.DecidedBy
        LEFT JOIN dbo.Users e ON e.UserId=c.ClosedBy LEFT JOIN dbo.JobCards r ON r.Id=c.RepeatJobId LEFT JOIN dbo.FreeWarrantyJobs f ON f.ClaimId=c.Id
        WHERE c.LineId={id} AND i.BranchId={BranchId}
        """);
    [HttpGet]
    public async Task<IActionResult> Index(string? q,string state="all",int? jobId=null,int page=1,CancellationToken ct=default,bool pdf=false)
    {
        q=q?.Trim()??"";
        if(!ModelState.IsValid || q.Length>150 || jobId is <=0 || state is not ("all" or "active" or "expired" or "pending" or "claimed" or "returned")) return BadRequest();
        var now=DateTime.UtcNow;var query=Rows();
        if(jobId.HasValue)query=query.Where(x=>x.JobId==jobId);
        if(q.Length>0)query=query.Where(x=>x.JobNumber.StartsWith(q)||x.InvoiceNumber.StartsWith(q)||x.Customer.StartsWith(q)||x.Vehicle.StartsWith(q)||x.Service.StartsWith(q));
        query=state switch {
            "active"=>query.Where(x=>!x.Returned&&x.ExpiresUtc>now),
            "expired"=>query.Where(x=>!x.Returned&&x.ExpiresUtc<=now),
            "pending"=>query.Where(x=>!x.Returned&&x.DeliveredUtc==null),
            "claimed"=>query.Where(x=>x.ClaimStatus!=null),
            "returned"=>query.Where(x=>x.Returned),_=>query};
        if(pdf)
        {
            if(!await access.CanAsync("Reports","View")||!await access.CanAsync("Reports","Print"))return Forbid();
            var export=await query.OrderByDescending(x=>x.LineId).Take(1001).ToListAsync(ct);
            if(export.Count>1000)return BadRequest(UiText.Pick("Narrow the filters to 1,000 rows before printing.","ضيق المرشحات إلى ١٠٠٠ صف قبل الطباعة."));
            var company=await db.Companies.AsNoTracking().SingleOrDefaultAsync(x=>x.Id==1,ct);
            var branch=await db.Branches.AsNoTracking().SingleAsync(x=>x.Id==BranchId,ct);
            var stateLabel=state switch {"active"=>UiText.Pick("Active","ساري"),"expired"=>UiText.Pick("Expired","منتهي"),"pending"=>UiText.Pick("Awaiting delivery","بانتظار التسليم"),"returned"=>UiText.Pick("Returned","مرتجع"),"claimed"=>UiText.Pick("With claim","مع مطالبة"),_=>UiText.Get("All")};
            Response.Headers.CacheControl="no-store";
            return File(SupplierStatementPdf.RenderTable(UiText.Pick("Workshop warranty history","سجل ضمان الورشة"),stateLabel+" | "+q,
                UiText.Pick("Records","السجلات")+": "+export.Count,UiText.Pick("Captured warranty terms · current branch","شروط الضمان المحفوظة · الفرع الحالي"),
                [UiText.Pick("Invoice / customer / item","الفاتورة والعميل والبند"),UiText.Pick("Coverage / expiry","التغطية والانتهاء"),UiText.Pick("Status / claim","الحالة والمطالبة"),"—","—","—"],
                export.Select(x=>new object[]{x.InvoiceNumber+" / "+x.JobNumber+" | "+x.Customer+" | "+x.Vehicle+" | "+x.Service,UiText.Pick("Warranty days","أيام الضمان")+": "+x.WarrantyDays+" | "+MobileDispatchRow.LocalTime(x.ExpiresUtc),x.Coverage+(x.ClaimStatus.HasValue?" | "+WarrantyClaimRow.Label(x.ClaimStatus.Value):""),0m,DBNull.Value,DBNull.Value}),company,branch,User.Identity?.Name??"",textOnly:true),"application/pdf");
        }
        page=Math.Clamp(page,1,100000);
        var listQuery=query.OrderByDescending(x=>x.LineId);
        page=await Garage_spare_parts.Data.ListPaging.PrepareAsync(this,listQuery,page,ct);
        var rows=await listQuery.Skip((page-1)*10).Take(11).ToListAsync(ct);
        return View(new WarrantyList(q,state,jobId,page,rows.Count>10,rows.Take(10).ToList()));
    }
    [HttpGet]
    public async Task<IActionResult> Details(int id,CancellationToken ct)
    {
        var row=await Rows().SingleOrDefaultAsync(x=>x.LineId==id,ct);if(row is null)return NotFound();
        return View(new WarrantyDetails(row,await Claims(id).OrderByDescending(x=>x.Id).Take(100).ToListAsync(ct)));
    }
    [HttpPost]
    public async Task<IActionResult> Claim(WarrantyClaimInput input,CancellationToken ct)
    {
        if(!ModelState.IsValid||string.IsNullOrWhiteSpace(input.Note)||(input.Action!=1&&(input.ClaimId is null or <=0||input.Version is not {Length:8}))||
            (input.Action==2&&input.RepeatJobId is null or <=0))return BadRequest();
        if(!await access.CanAsync("JobCards",input.Action==1?"Edit":"Approve"))return Forbid();
        try
        {
            await db.Database.ExecuteSqlInterpolatedAsync($"""
                EXEC dbo.RecordWarrantyClaim @BranchId={BranchId},@UserId={access.UserId!.Value},@LineId={input.LineId},
                  @Action={input.Action},@Note={input.Note.Trim()},@ClaimId={input.ClaimId},@Version={input.Version},@RepeatJobId={input.RepeatJobId},@FreeService={input.FreeService}
                """,ct);
        }
        catch(SqlException e) when(e.Number is >=52200 and <=52204 or 2601 or 2627 or 1205 or 1222)
        {
            TempData["WarrantyError"]=UiText.Pick("Claim not changed. Check coverage, return history, existing claims and repeat job. An approved claim can be cancelled only after its unworked repeat job is cancelled. Reload.",
               "لم تتغير المطالبة. تحقق من الضمان والمرتجعات والمطالبات والعمل المتكرر. لا يمكن إلغاء مطالبة معتمدة إلا بعد إلغاء العمل المتكرر غير المنفذ. أعد التحميل.");
        }
        return RedirectToAction(nameof(Details),new{id=input.LineId});
    }
    [HttpPost,ValidateAntiForgeryToken]
    public async Task<IActionResult> FreeDelivery(FreeWarrantyDeliveryInput input,CancellationToken ct)
    {
        if(!ModelState.IsValid||!input.Confirmed||input.Token==Guid.Empty||input.Version is not {Length:8}||string.IsNullOrWhiteSpace(input.ReceivedBy)||string.IsNullOrWhiteSpace(input.Note))return BadRequest();
        if(!await access.CanAsync("JobCards","Approve")||!await access.CanAsync("Sales","Post"))return Forbid();
        try
        {
            await db.Database.ExecuteSqlInterpolatedAsync($"""
                EXEC dbo.DeliverFreeWarrantyJob @BranchId={BranchId},@UserId={access.UserId!.Value},@JobId={input.Id},
                @Version={input.Version},@Token={input.Token},@ReceivedBy={input.ReceivedBy},@Note={input.Note}
                """,ct);
        }
        catch(SqlException e) when(e.Number is >=52200 and <=52204 or 2601 or 2627 or 1205 or 1222)
        {TempData["JobError"]=UiText.Pick("No-charge handover rejected. Check job status, covered service, quality, work sessions and record version.","تعذر تسليم الضمان المجاني. تحقق من حالة العمل والخدمة والجودة والجلسات وإصدار السجل.");}
        return RedirectToAction("Details","JobCards",new{id=input.Id});
    }

    [HttpGet]
    public async Task<IActionResult> FreePrint(int id,CancellationToken ct)
    {
        var f=await FreeWarrantyJobs.Query(db,BranchId).SingleOrDefaultAsync(x=>x.JobCardId==id,ct);
        if(f is null||!f.DeliveredUtc.HasValue)return NotFound();
        var company=await db.Companies.AsNoTracking().SingleOrDefaultAsync(x=>x.Id==1,ct);
        var branch=await db.Branches.AsNoTracking().SingleAsync(x=>x.Id==BranchId,ct);
        var rows=new List<object[]>();
        void Add(string label,string value,string note="")=>rows.Add(new object[]{label,value,note,0m,DBNull.Value,DBNull.Value});
        Add(UiText.Pick("Original invoice / claim","الفاتورة الأصلية / المطالبة"),f.OriginalInvoice,"#"+f.ClaimId);
        Add(UiText.Get("Customer"),f.Customer,f.Vehicle);Add(UiText.Pick("Covered service","الخدمة المشمولة"),f.Service);
        Add(UiText.Pick("Delivered / received by","التسليم / المستلم"),MobileDispatchRow.LocalTime(f.DeliveredUtc),f.ReceivedBy??"");
        Add(UiText.Get("Notes"),f.DeliveryNote??"");
        Add(UiText.Pick("Customer charge","رسوم العميل"),"KD 0.000");
        var pdf=SupplierStatementPdf.RenderTable(UiText.Pick("No-charge warranty service handover","تسليم خدمة ضمان مجانية"),f.JobNumber,UiText.Pick("Warranty service completed","اكتملت خدمة الضمان"),
            UiText.Pick("Service handover record, not a sales invoice or payment receipt.","سجل تسليم خدمة، وليس فاتورة مبيعات أو إيصال دفع."),
            [UiText.Pick("Field","الحقل"),UiText.Pick("Value","القيمة"),UiText.Pick("Details","التفاصيل"),"—","—","—"],rows,company,branch,User.Identity?.Name??"",textOnly:true);
        db.AccessAudits.Add(new AccessAudit{ActorId=access.UserId,TargetId=id,TargetType="JobCard",Action="No-charge warranty handover print prepared",ChangedUtc=DateTime.UtcNow});
        await db.SaveChangesAsync(ct);Response.Headers.CacheControl="no-store";return File(pdf,"application/pdf");
    }

    [HttpGet]
    public async Task<IActionResult> Print(int id,CancellationToken ct)
    {
        var w=await Rows().SingleOrDefaultAsync(x=>x.LineId==id,ct);if(w is null)return NotFound();
        var claims=await Claims(id).OrderBy(x=>x.Id).Take(1001).ToListAsync(ct);
        if(claims.Count>1000)return BadRequest();
        var company=await db.Companies.AsNoTracking().SingleOrDefaultAsync(x=>x.Id==1,ct);
        var branch=await db.Branches.AsNoTracking().SingleAsync(x=>x.Id==BranchId,ct);
        var rows=new List<object[]>();
        void Add(string label,string value,string note="")=>rows.Add(new object[]{label,value,note,0m,DBNull.Value,DBNull.Value});
        Add(UiText.Pick("Invoice / job","الفاتورة / البطاقة"),w.InvoiceNumber,w.JobNumber);
        Add(UiText.Get("Customer"),w.Customer,w.Vehicle);
        Add(UiText.Pick("Covered service","الخدمة المشمولة"),w.Service);
        Add(UiText.Pick("Warranty days","أيام الضمان"),w.WarrantyDays.ToString(),w.Coverage);
        Add(UiText.Pick("Delivery / start","التسليم / البداية"),MobileDispatchRow.LocalTime(w.DeliveredUtc));
        Add(UiText.Pick("Expires","انتهاء الضمان"),MobileDispatchRow.LocalTime(w.ExpiresUtc));
        foreach(var x in claims)
        {
            Add(UiText.Pick("Claim","مطالبة")+" #"+x.Id,WarrantyClaimRow.Label(x.Status),x.Complaint+" | "+MobileDispatchRow.LocalTime(x.ReportedUtc)+" | "+x.ReportedBy);
            if(x.DecidedUtc.HasValue)Add(UiText.Pick("Decision","القرار"),x.RepeatJob??"—",(x.DecisionNote??"")+" | "+MobileDispatchRow.LocalTime(x.DecidedUtc)+" | "+x.DecidedBy);
            if(x.ClosedUtc.HasValue)Add(UiText.Pick("Closed","مغلق"),MobileDispatchRow.LocalTime(x.ClosedUtc),(x.ClosureNote??"")+" | "+x.ClosedBy);
        }
        var pdf=SupplierStatementPdf.RenderTable(UiText.Pick("Warranty record","سجل الضمان"),w.InvoiceNumber,w.Coverage,
            UiText.Pick("Coverage and claims only; not a refund or replacement authorization.","تغطية ومطالبات فقط؛ ليس إذناً برد مبلغ أو استبدال."),
            [UiText.Pick("Field","الحقل"),UiText.Pick("Value","القيمة"),UiText.Pick("Details","التفاصيل"),"—","—","—"],rows,company,branch,User.Identity?.Name??"",textOnly:true);
        db.AccessAudits.Add(new AccessAudit{ActorId=access.UserId,TargetId=id,TargetType="WarrantyClaim",Action="Warranty print prepared",ChangedUtc=DateTime.UtcNow});
        await db.SaveChangesAsync(ct);Response.Headers.CacheControl="no-store";return File(pdf,"application/pdf");
    }
}
