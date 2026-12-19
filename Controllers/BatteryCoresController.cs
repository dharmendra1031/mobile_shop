using Garage_spare_parts.Data;
using Garage_spare_parts.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
namespace Garage_spare_parts.Controllers;
[Authorize]
public sealed class BatteryCoresController(AppDbContext db,AccessControl access):Controller
{
    private int BranchId=>HttpContext.Session.GetInt32("BranchId")!.Value;
    [HttpGet]
    public async Task<IActionResult> Index(string? q,int state=1,int page=1,int? claimId=null,string? jobNumber=null,CancellationToken ct=default,bool pdf=false)
    {
        q=q?.Trim()??"";
        if(!ModelState.IsValid||q.Length>150||state<0||state>4||claimId is <=0||jobNumber?.Length>32)return BadRequest();
        var warranty=await access.CanAsync("Sales","View");
        var query=db.Database.SqlQuery<BatteryCoreRow>($"""
            SELECT c.Id,c.JobCardId,j.Number JobNumber,c.ClaimId,c.[Identity],c.Quantity,c.Location,c.Status,c.ReceivedUtc,c.DispositionNote,c.DisposedUtc,c.RowVersion
            FROM dbo.BatteryCores c LEFT JOIN dbo.JobCards j ON j.Id=c.JobCardId
            WHERE c.BranchId={BranchId} AND c.RetailLineId IS NULL AND (c.ClaimId IS NULL OR {warranty}=1)
            """);
        var held=await query.Where(x=>x.Status==1).SumAsync(x=>(long)x.Quantity,ct);
        if(state>0)query=query.Where(x=>x.Status==state);
        if(q.Length>0)query=query.Where(x=>x.Identity.StartsWith(q)||x.JobNumber!=null&&x.JobNumber.StartsWith(q));
        if(pdf)
        {
            if(!await access.CanAsync("Reports","View") || !await access.CanAsync("Reports","Print"))return Forbid();
            var company=await db.Companies.AsNoTracking().SingleOrDefaultAsync(x=>x.Id==1,ct);
            var branch=await db.Branches.AsNoTracking().SingleAsync(x=>x.Id==BranchId,ct);
            var export=await query.OrderByDescending(x=>x.Id).Take(1001).ToListAsync(ct);
            if(export.Count>1000)return BadRequest(UiText.Pick("Narrow the filters to 1,000 rows before printing.","ضيق المرشحات إلى ١٠٠٠ صف قبل الطباعة."));
            var bytes=SupplierStatementPdf.RenderTable(UiText.Pick("Old battery / core custody","حيازة البطاريات القديمة"),UiText.Get("Search")+": "+(q.Length==0?UiText.Get("All"):q)+" | "+(state==0?UiText.Get("All"):BatteryCoreRow.Label(state)),
                UiText.Pick("Filtered quantity","الكمية حسب المرشح")+": "+export.Sum(x=>(long)x.Quantity),
                UiText.Pick("Physical custody only; not sellable stock or valuation","حيازة فعلية فقط؛ ليست مخزوناً قابلاً للبيع أو تقييماً"),
                [UiText.Pick("Source / identity","المصدر والهوية"),UiText.Pick("Location / receipt","الموقع والاستلام"),UiText.Pick("Status / disposition","الحالة والتصرف"),"—","—","—"],
                export.Select(x=>new object[]{(x.JobNumber??("Claim #"+x.ClaimId))+" | "+x.Identity+" | "+x.Quantity,x.Location+" | "+MobileDispatchRow.LocalTime(x.ReceivedUtc),BatteryCoreRow.Label(x.Status)+" | "+MobileDispatchRow.LocalTime(x.DisposedUtc)+" | "+x.DispositionNote,0m,DBNull.Value,DBNull.Value}),company,branch,User.Identity?.Name??"",textOnly:true);
            Response.Headers.CacheControl="no-store";
            return File(bytes,"application/pdf");
        }
        page=Math.Clamp(page,1,100000);
        var listQuery=query.OrderByDescending(x=>x.Id);
        page=await Garage_spare_parts.Data.ListPaging.PrepareAsync(this,listQuery,page,ct);
        var rows=await listQuery.Skip((page-1)*10).Take(11).ToListAsync(ct);
        return View(new BatteryCorePage(q,state,page,rows.Count>10,rows.Take(10).ToList(),held,warranty?claimId:null,jobNumber));
    }
    [HttpPost,ValidateAntiForgeryToken]
    public async Task<IActionResult> Record(BatteryCoreInput input,CancellationToken ct)
    {
        if(!ModelState.IsValid||!input.Confirmed||string.IsNullOrWhiteSpace(input.Note)||
            input.Action==1&&(input.Token==Guid.Empty||string.IsNullOrWhiteSpace(input.Location)||
            (input.ClaimId.HasValue==!string.IsNullOrWhiteSpace(input.JobNumber)))||
            input.Action!=1&&(input.Id is null or <=0||input.Version is not {Length:8}))return BadRequest();
        if(!await access.CanAsync("JobCards",input.Action==1?"Edit":"Approve"))return Forbid();
        try
        {
            await db.Database.ExecuteSqlInterpolatedAsync($"""
                EXEC dbo.RecordBatteryCore @BranchId={BranchId},@UserId={access.UserId!.Value},@Action={input.Action},@Note={input.Note},
                @Id={input.Id},@Version={input.Version},@JobNumber={input.JobNumber},@ClaimId={input.ClaimId},@Identity={input.Identity},
                @Quantity={input.Quantity},@Location={input.Location},@Token={input.Token}
                """,ct);
        }
        catch(SqlException e) when(e.Number is >=52200 and <=52204 or 2601 or 2627 or 1205 or 1222)
        {TempData["CoreError"]=UiText.Pick("Core not changed. Check source, identity, permissions and custody status.","لم يتغير سجل البطارية. تحقق من المصدر والهوية والصلاحيات والحيازة.");}
        return RedirectToAction(nameof(Index),new{state=0});
    }

    private async Task<bool> RetailAllowed()=> (await access.SettingsAsync()) is {SpareParts:true,Sales:true} && await access.CanAsync("Sales","View");
    [HttpGet]
    public async Task<IActionResult> Retail(int? invoiceId=null,string? q=null,int state=0,int page=1,bool pdf=false,CancellationToken ct=default)
    {
        if(!await RetailAllowed())return Forbid();
        q=q?.Trim()??"";
        if(!ModelState.IsValid||invoiceId is <=0||q.Length>150||state<0||state>4)return BadRequest();
        List<RetailCoreSource> sources=[];
        if(invoiceId.HasValue)
        {
            if(!await db.Database.SqlQuery<int>($"SELECT Id AS [Value] FROM dbo.SalesInvoices WHERE Id={invoiceId} AND BranchId={BranchId} AND JobCardId IS NULL").AnyAsync(ct))return NotFound();
            sources=await db.Database.SqlQuery<RetailCoreSource>($"""
                SELECT l.Id LineId,l.ProductCode+N' — '+l.ProductName Product,l.Quantity Sold,
                 CONVERT(decimal(28,3),COALESCE(r.Qty,0)) Returned,CONVERT(decimal(28,3),COALESCE(c.Qty,0)) Received
                FROM dbo.SalesLines l JOIN dbo.SalesInvoices i ON i.Id=l.InvoiceId JOIN dbo.Products p ON p.Id=l.ProductId
                JOIN dbo.Lookups u ON u.Id=l.UnitId
                OUTER APPLY(SELECT SUM(Quantity) Qty FROM dbo.SalesReturnLines WHERE LineId=l.Id) r
                OUTER APPLY(SELECT SUM(CONVERT(decimal(28,3),Quantity)) Qty FROM dbo.BatteryCores WHERE RetailLineId=l.Id) c
                WHERE i.Id={invoiceId} AND i.BranchId={BranchId} AND i.JobCardId IS NULL AND p.BatteryCoreEligible=1 AND u.Code=N'PCS'
                """).OrderBy(x=>x.LineId).Take(1001).ToListAsync(ct);
            if(sources.Count>1000)return BadRequest();
        }
        var query=db.Database.SqlQuery<RetailCoreRow>($"""
            SELECT c.Id,i.Id InvoiceId,i.Number Invoice,l.ProductCode+N' — '+l.ProductName Product,c.[Identity],c.Quantity,c.Location,c.Status,c.ReceivedUtc,c.DisposedUtc,c.DispositionNote,c.RowVersion
            FROM dbo.BatteryCores c JOIN dbo.SalesLines l ON l.Id=c.RetailLineId JOIN dbo.SalesInvoices i ON i.Id=l.InvoiceId
            WHERE c.BranchId={BranchId} AND i.BranchId={BranchId}
            """);
        if(invoiceId.HasValue)query=query.Where(x=>x.InvoiceId==invoiceId);
        if(state>0)query=query.Where(x=>x.Status==state);
        if(q.Length>0)query=query.Where(x=>x.Identity.StartsWith(q)||x.Invoice.StartsWith(q)||x.Product.StartsWith(q));
        if(pdf)
        {
            if(!await access.CanAsync("Reports","View")||!await access.CanAsync("Reports","Print"))return Forbid();
            var export=await query.OrderByDescending(x=>x.Id).Take(1001).ToListAsync(ct);
            if(export.Count>1000)return BadRequest(UiText.Pick("Narrow the filters to 1,000 rows before printing.","ضيق المرشحات إلى ١٠٠٠ صف قبل الطباعة."));
            var company=await db.Companies.AsNoTracking().SingleOrDefaultAsync(x=>x.Id==1,ct);
            var branch=await db.Branches.AsNoTracking().SingleAsync(x=>x.Id==BranchId,ct);
            Response.Headers.CacheControl="no-store";
            return File(SupplierStatementPdf.RenderTable(UiText.Pick("Retail battery core custody","حيازة بطاريات البيع القديمة"),q+" | "+(state==0?UiText.Get("All"):BatteryCoreRow.Label(state)),UiText.Get("Quantity")+": "+export.Sum(x=>(long)x.Quantity),UiText.Pick("Physical custody only","حيازة فعلية فقط"),
                [UiText.Pick("Invoice / product / identity","الفاتورة والصنف والهوية"),UiText.Pick("Quantity / location / receipt","الكمية والموقع والاستلام"),UiText.Pick("Status / disposition","الحالة والتصرف"),"—","—","—"],
                export.Select(x=>new object[]{x.Invoice+" | "+x.Product+" | "+x.Identity,x.Quantity+" | "+x.Location+" | "+MobileDispatchRow.LocalTime(x.ReceivedUtc),BatteryCoreRow.Label(x.Status)+" | "+MobileDispatchRow.LocalTime(x.DisposedUtc)+" | "+x.DispositionNote,0m,DBNull.Value,DBNull.Value}),company,branch,User.Identity?.Name??"",textOnly:true),"application/pdf");
        }
        page=Math.Clamp(page,1,100000);
        var listQuery=query.OrderByDescending(x=>x.Id);
        page=await Garage_spare_parts.Data.ListPaging.PrepareAsync(this,listQuery,page,ct);
        var rows=await listQuery.Skip((page-1)*10).Take(11).ToListAsync(ct);
        return View(new RetailCorePage(invoiceId,q,state,page,rows.Count>10,sources,rows.Take(10).ToList()));
    }
    [HttpPost,ValidateAntiForgeryToken]
    public async Task<IActionResult> RetailRecord(RetailCoreInput input,CancellationToken ct)
    {
        if(!await RetailAllowed()||!await access.CanAsync("Sales",input.Action==1?"Add":"Reverse"))return Forbid();
        if(!ModelState.IsValid||!input.Confirmed||string.IsNullOrWhiteSpace(input.Note)||
            input.Action==1&&(input.InvoiceId is null or <=0||input.LineId is null or <=0||input.Token==Guid.Empty||input.Quantity is null||string.IsNullOrWhiteSpace(input.Identity)||string.IsNullOrWhiteSpace(input.Location))||
            input.Action!=1&&(input.Id is null or <=0||input.Version is not {Length:8}))return BadRequest();
        if(input.Action==1 && !await db.Database.SqlQuery<int>($"SELECT l.Id AS [Value] FROM dbo.SalesLines l JOIN dbo.SalesInvoices i ON i.Id=l.InvoiceId WHERE l.Id={input.LineId} AND i.Id={input.InvoiceId} AND i.BranchId={BranchId} AND i.JobCardId IS NULL").AnyAsync(ct))return NotFound();
        try
        {
            await db.Database.ExecuteSqlInterpolatedAsync($"""
                EXEC dbo.RecordRetailBatteryCore @BranchId={BranchId},@UserId={access.UserId!.Value},@Action={input.Action},@Note={input.Note},
                 @Id={input.Id},@Version={input.Version},@LineId={input.LineId},@Identity={input.Identity},@Quantity={input.Quantity},@Location={input.Location},@Token={input.Token}
                """,ct);
        }
        catch(SqlException e) when(e.Number is >=52200 and <=52204 or 2601 or 2627 or 1205 or 1222)
        {TempData["CoreError"]=UiText.Pick("Core not changed. Check invoice, remaining quantity, physical identity and custody status.","لم يتغير السجل. تحقق من الفاتورة والكمية والهوية والحيازة.");}
        return RedirectToAction(nameof(Retail),new{invoiceId=input.InvoiceId});
    }
    [HttpGet]
    public async Task<IActionResult> RetailProduct(int id,CancellationToken ct)
    {
        if(!await access.IsAdminAsync()||!await access.CanAsync("Products","Edit"))return Forbid();
        var p=await db.Products.AsNoTracking().SingleOrDefaultAsync(x=>x.Id==id,ct);
        if(p is null)return NotFound();
        var enabled=await db.Database.SqlQuery<bool>($"SELECT BatteryCoreEligible AS [Value] FROM dbo.Products WHERE Id={id}").SingleAsync(ct);
        return View(new RetailCoreProduct(p.Id,p.Code+" — "+p.Name,enabled,p.RowVersion));
    }
    [HttpPost,ValidateAntiForgeryToken]
    public async Task<IActionResult> RetailProduct(int id,bool eligible,byte[]? version,CancellationToken ct)
    {
        if(!await access.IsAdminAsync()||!await access.CanAsync("Products","Edit"))return Forbid();
        if(!ModelState.IsValid||id<=0||version is not {Length:8})return BadRequest();
        await using var tx=await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable,ct);
        if(eligible && !await db.Database.SqlQuery<int>($"SELECT p.Id AS [Value] FROM dbo.Products p JOIN dbo.Lookups u ON u.Id=p.UnitId WHERE p.Id={id} AND u.Code=N'PCS'").AnyAsync(ct))return BadRequest(UiText.Pick("Battery core eligibility requires the PCS unit.","تتطلب أهلية البطارية القديمة وحدة القطعة."));
        var old=await db.Database.SqlQuery<bool>($"SELECT BatteryCoreEligible AS [Value] FROM dbo.Products WITH(UPDLOCK,HOLDLOCK) WHERE Id={id}").SingleOrDefaultAsync(ct);
        if(await db.Database.ExecuteSqlInterpolatedAsync($"UPDATE dbo.Products SET BatteryCoreEligible={eligible} WHERE Id={id} AND RowVersion={version}",ct)!=1)return Conflict();
        db.AccessAudits.Add(new AccessAudit{ActorId=access.UserId,TargetId=id,TargetType="Product",Action="Retail battery core eligibility changed",Details=System.Text.Json.JsonSerializer.Serialize(new{Old=old,New=eligible}),ChangedUtc=DateTime.UtcNow});
        await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);
        return RedirectToAction("Edit","Products",new{id});
    }
}
