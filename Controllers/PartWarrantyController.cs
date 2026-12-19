using Garage_spare_parts.Data;
using Garage_spare_parts.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
namespace Garage_spare_parts.Controllers;
[Authorize]
public sealed class PartWarrantyController(AppDbContext db,AccessControl access):Controller
{
    private int BranchId=>HttpContext.Session.GetInt32("BranchId")!.Value;
    private async Task<bool> TermsAllowed()=>await access.IsAdminAsync() && await access.CanAsync("Products","Edit") && (await access.SettingsAsync()) is {SpareParts:true,Warranty:true};
    [HttpGet]
    public async Task<IActionResult> Terms(int id,CancellationToken ct)
    {
        if(!await TermsAllowed())return Forbid();
        var p=await db.Products.AsNoTracking().SingleOrDefaultAsync(x=>x.Id==id,ct);
        if(p is null)return NotFound();
        var days=await db.Database.SqlQuery<int?>($"SELECT WarrantyDays AS Value FROM dbo.Products WHERE Id={id}").SingleAsync(ct);
        return View(new ProductWarrantyInput{Id=id,Name=p.Code+" - "+p.Name,Version=p.RowVersion,Days=days});
    }
    [HttpPost,ValidateAntiForgeryToken]
    public async Task<IActionResult> Terms(ProductWarrantyInput input,CancellationToken ct)
    {
        if(!await TermsAllowed())return Forbid();
        if(!ModelState.IsValid||input.Version is not {Length:8})return BadRequest();
        await using var tx=await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable,ct);
        try
        {
            var old=await db.Database.SqlQuery<int?>($"SELECT WarrantyDays AS Value FROM dbo.Products WITH(UPDLOCK,HOLDLOCK) WHERE Id={input.Id}").SingleOrDefaultAsync(ct);
            if(await db.Database.ExecuteSqlInterpolatedAsync($"UPDATE dbo.Products SET WarrantyDays={input.Days} WHERE Id={input.Id} AND RowVersion={input.Version}",ct)!=1)
            {TempData["TermsError"]=UiText.Pick("Record changed. Reload.","تغير السجل. أعد التحميل.");return RedirectToAction(nameof(Terms),new{id=input.Id});}
            db.AccessAudits.Add(new AccessAudit{ActorId=access.UserId,TargetId=input.Id,TargetType="Product",Action="Product warranty terms changed",
                Details=System.Text.Json.JsonSerializer.Serialize(new{Old=old,New=input.Days}),ChangedUtc=DateTime.UtcNow});
            await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);
        }
        catch(SqlException e) when(e.Number is 1205 or 1222)
        {TempData["TermsError"]=UiText.Pick("Record busy. Reload.","السجل مشغول. أعد التحميل.");return RedirectToAction(nameof(Terms),new{id=input.Id});}
        return RedirectToAction("Edit","Products",new{id=input.Id});
    }
    private IQueryable<PartWarrantyRow> Rows()=>db.Database.SqlQuery<PartWarrantyRow>($"""
            SELECT w.LineId,i.Id InvoiceId,i.Number InvoiceNumber,i.CustomerName Customer,l.ProductCode,l.ProductName,l.Quantity,w.WarrantyDays,
                x.StartUtc,DATEADD(day,w.WarrantyDays,x.StartUtc) ExpiresUtc,
                CONVERT(bit,CASE WHEN EXISTS(SELECT 1 FROM dbo.SalesReturnLines r WHERE r.LineId=l.Id) THEN 1 ELSE 0 END) Returned,a.Status ClaimStatus,CONVERT(decimal(28,3),COALESCE(q.Quantity,0)) ClaimedQuantity
            FROM dbo.PartWarrantyTerms w JOIN dbo.SalesLines l ON l.Id=w.LineId JOIN dbo.SalesInvoices i ON i.Id=l.InvoiceId
            LEFT JOIN dbo.SalesDeliveries d ON d.InvoiceId=i.Id AND d.ReversedUtc IS NULL
            CROSS APPLY(SELECT CASE WHEN i.JobCardId IS NULL THEN i.PostedUtc ELSE d.PostedUtc END StartUtc) x
            OUTER APPLY(SELECT TOP(1) Status FROM dbo.PartWarrantyClaims c WHERE c.LineId=l.Id AND c.Status IN(1,2,4) ORDER BY CASE WHEN c.Status IN(1,2) THEN 0 ELSE 1 END,c.Id DESC) a
            OUTER APPLY(SELECT SUM(CONVERT(decimal(28,3),c.Quantity)) Quantity FROM dbo.PartWarrantyClaims c WHERE c.LineId=l.Id AND c.Status IN(1,2,4)) q
            WHERE i.BranchId={BranchId}
            """);
    [HttpGet]
    public async Task<IActionResult> Index(string? q,string state="all",int? invoiceId=null,int page=1,CancellationToken ct=default,bool pdf=false)
    {
        if((await access.SettingsAsync()) is not {SpareParts:true,Warranty:true}||!await access.CanAsync("Sales","View"))return Forbid();
        q=q?.Trim()??"";
        if(!ModelState.IsValid||q.Length>150||invoiceId is <=0||state is not ("all" or "active" or "expired" or "returned" or "claimed"))return BadRequest();
        var query=Rows();
        if(invoiceId.HasValue)query=query.Where(x=>x.InvoiceId==invoiceId);
        if(q.Length>0)query=query.Where(x=>x.InvoiceNumber.StartsWith(q)||x.Customer.StartsWith(q)||x.ProductCode.StartsWith(q)||x.ProductName.StartsWith(q));
        var now=DateTime.UtcNow;
        query=state switch{"active"=>query.Where(x=>!x.Returned&&x.ExpiresUtc>now),"expired"=>query.Where(x=>!x.Returned&&x.ExpiresUtc<=now),"returned"=>query.Where(x=>x.Returned),"claimed"=>query.Where(x=>x.ClaimStatus!=null),_=>query};
        if(pdf)
        {
            if(!await access.CanAsync("Reports","View")||!await access.CanAsync("Reports","Print"))return Forbid();
            var export=await query.OrderByDescending(x=>x.LineId).Take(1001).ToListAsync(ct);
            if(export.Count>1000)return BadRequest(UiText.Pick("Narrow the filters to 1,000 rows before printing.","ضيق المرشحات إلى ١٠٠٠ صف قبل الطباعة."));
            var company=await db.Companies.AsNoTracking().SingleOrDefaultAsync(x=>x.Id==1,ct);
            var branch=await db.Branches.AsNoTracking().SingleAsync(x=>x.Id==BranchId,ct);
            var stateLabel=state switch {"active"=>UiText.Pick("Active","ساري"),"expired"=>UiText.Pick("Expired","منتهي"),"pending"=>UiText.Pick("Awaiting delivery","بانتظار التسليم"),"returned"=>UiText.Pick("Returned","مرتجع"),"claimed"=>UiText.Pick("With claim","مع مطالبة"),_=>UiText.Get("All")};
            Response.Headers.CacheControl="no-store";
            return File(SupplierStatementPdf.RenderTable(UiText.Pick("Parts / battery warranty register","سجل ضمان القطع والبطاريات"),stateLabel+" | "+q,
                UiText.Pick("Records","السجلات")+": "+export.Count,UiText.Pick("Captured warranty terms · current branch","شروط الضمان المحفوظة · الفرع الحالي"),
                [UiText.Pick("Invoice / customer / item","الفاتورة والعميل والبند"),UiText.Pick("Coverage / expiry","التغطية والانتهاء"),UiText.Pick("Status / claim","الحالة والمطالبة"),"—","—","—"],
                export.Select(x=>new object[]{x.InvoiceNumber+" | "+x.Customer+" | "+x.ProductCode+" — "+x.ProductName,UiText.Get("Quantity")+": "+x.Quantity.ToString("N3")+" | "+UiText.Pick("Remaining claim quantity","كمية الضمان المتبقية")+": "+x.RemainingClaimQuantity.ToString("N3")+" | "+UiText.Pick("Warranty days","أيام الضمان")+": "+x.WarrantyDays+" | "+MobileDispatchRow.LocalTime(x.ExpiresUtc),x.Coverage+(x.ClaimStatus.HasValue?" | "+PartWarrantyClaimRow.Label(x.ClaimStatus.Value):""),0m,DBNull.Value,DBNull.Value}),company,branch,User.Identity?.Name??"",textOnly:true),"application/pdf");
        }
        page=Math.Clamp(page,1,100000);
        var listQuery=query.OrderByDescending(x=>x.LineId);
        page=await Garage_spare_parts.Data.ListPaging.PrepareAsync(this,listQuery,page,ct);
        var rows=await listQuery.Skip((page-1)*10).Take(11).ToListAsync(ct);
        return View(new PartWarrantyPage(q,state,invoiceId,page,rows.Count>10,rows.Take(10).ToList()));
    }

    [HttpGet]
    public async Task<IActionResult> Details(int id,CancellationToken ct)
    {
        if(id<=0)return BadRequest();
        var row=await Rows().SingleOrDefaultAsync(x=>x.LineId==id,ct);
        if(row is null)return NotFound();
        var showCost=await access.CanAsync("Inventory","View")&&await access.CanAsync("Expenses","View");
        var claims=await db.Database.SqlQuery<PartWarrantyClaimRow>($"""
            SELECT c.Id,c.Status,c.Quantity,c.Complaint,c.ReportedUtc,c.DecisionNote,c.DefectiveIdentity,c.ReplacementIdentity,c.ReplacementNote,c.ReplacedUtc,
                c.StockVoucherId,v.Number StockNumber,
                CASE WHEN {showCost}=1 AND m.CostAmount IS NOT NULL THEN -m.CostAmount ELSE NULL END ReplacementCost,
                c.ReverseVoucherId,r.Number ReverseNumber,c.ReversalNote,c.CancellationNote,c.RowVersion
            FROM dbo.PartWarrantyClaims c JOIN dbo.SalesLines l ON l.Id=c.LineId JOIN dbo.SalesInvoices i ON i.Id=l.InvoiceId
            LEFT JOIN dbo.StockVouchers v ON v.Id=c.StockVoucherId AND v.BranchId=i.BranchId
            LEFT JOIN dbo.StockMovements m ON m.VoucherId=v.Id AND m.BranchId=i.BranchId AND m.ProductId=l.ProductId
            LEFT JOIN dbo.StockVouchers r ON r.Id=c.ReverseVoucherId AND r.BranchId=i.BranchId
            WHERE c.LineId={id} AND i.BranchId={BranchId}
            """).OrderByDescending(x=>x.Id).Take(100).ToListAsync(ct);
        return View(new PartWarrantyDetail(row,claims,showCost));
    }

    [HttpPost,ValidateAntiForgeryToken]
    public async Task<IActionResult> Claim(PartWarrantyClaimInput input,CancellationToken ct)
    {
        if(!ModelState.IsValid||string.IsNullOrWhiteSpace(input.Note)||
            (input.Action!=1&&(input.Id is null or <=0||input.Version is not {Length:8}))||
            (input.Action==1&&(input.Quantity is not decimal qty||qty<=0||qty>999999999999999.999m||qty!=decimal.Round(qty,3)))||
            (input.Action is 1 or 4 or 5)&&input.Token==Guid.Empty||
            (input.Action is 4 or 5)&&!input.Confirmed||
            input.Action==4&&(string.IsNullOrWhiteSpace(input.DefectiveIdentity)||string.IsNullOrWhiteSpace(input.ReplacementIdentity)))return BadRequest();
        if(!await access.CanAsync("Sales",input.Action==1?"Add":"Reverse"))return Forbid();
        if(input.Action is 4 or 5 && (!await access.CanAsync("Inventory","View")||!await access.CanAsync("Inventory","Post")||!await access.CanAsync("Inventory",input.Action==4?"Add":"Reverse")))return Forbid();
        try
        {
            await db.Database.ExecuteSqlInterpolatedAsync($"""
                EXEC dbo.RecordPartWarrantyClaim @BranchId={BranchId},@UserId={access.UserId!.Value},@LineId={input.LineId},
                 @Action={input.Action},@Note={input.Note},@Id={input.Id},@Version={input.Version},@Token={input.Token},
                 @Quantity={input.Quantity},@DefectiveIdentity={input.DefectiveIdentity},@ReplacementIdentity={input.ReplacementIdentity},@Confirmed={input.Confirmed}
                """,ct);
        }
        catch(SqlException e) when(e.Number is >=52200 and <=52204 or >=51000 and <=51011 or 2601 or 2627 or 1205 or 1222 or 8115)
        {TempData["ClaimError"]=UiText.Pick("Claim not changed. Check coverage, returns, permissions, available stock, physical handover and record version.","لم تتغير المطالبة. تحقق من الضمان والمرتجعات والصلاحيات والمخزون والتسليم الفعلي وإصدار السجل.");}
        return RedirectToAction(nameof(Details),new{id=input.LineId});
    }
}
