using Garage_spare_parts.Data;
using Garage_spare_parts.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Garage_spare_parts.Controllers;

[Authorize]
public class ReportsController(AppDbContext db,AccessControl access,Branding branding) : Controller
{
    [HttpGet]
    public async Task<IActionResult> ProductMovement(string mode="fast",DateOnly? from=null,DateOnly? to=null,string? unit=null,int page=1,bool pdf=false,CancellationToken ct=default)
    {
        if(!(await access.SettingsAsync())!.SpareParts || !await access.CanAsync("Sales","View")) return Forbid();
        if(pdf && !await access.CanAsync("Reports","Print")) return Forbid();
        var today=DateOnly.FromDateTime(DateTime.UtcNow.AddHours(3));
        var first=from??today.AddDays(1-today.Day);
        var last=to??today;
        unit=unit?.Trim()??"";
        if(!ModelState.IsValid || mode is not ("fast" or "slow") || first.Year<1900 || first>last || last>today || last.DayNumber-first.DayNumber>365 || unit.Length>30) return BadRequest();
        var branchId=HttpContext.Session.GetInt32("BranchId")!.Value;
        var start=first.ToDateTime(TimeOnly.MinValue).AddHours(-3);
        var end=last.AddDays(1).ToDateTime(TimeOnly.MinValue).AddHours(-3);
        // Report unit snapshots separately; returns use their own posting date.
        var query=db.Database.SqlQuery<ProductMovementReportRow>($"""
            SELECT p.Id,p.Code,CASE WHEN {UiText.Arabic}=1 THEN COALESCE(NULLIF(p.ArabicName,N''),p.Name) ELSE p.Name END Name,x.UnitCode,
                CONVERT(decimal(28,3),SUM(x.Sold)) Sold,CONVERT(decimal(28,3),SUM(x.Returned)) Returned,
                CONVERT(decimal(28,3),SUM(x.Sold-x.Returned)) Net
            FROM (
                SELECT l.ProductId,l.UnitCode,CONVERT(decimal(28,3),l.Quantity) Sold,CONVERT(decimal(28,3),0) Returned
                FROM dbo.SalesInvoices i JOIN dbo.SalesLines l ON l.InvoiceId=i.Id
                WHERE i.BranchId={branchId} AND i.PostedUtc>={start} AND i.PostedUtc<{end}
                UNION ALL
                SELECT l.ProductId,l.UnitCode,CONVERT(decimal(28,3),0),CONVERT(decimal(28,3),rl.Quantity)
                FROM dbo.SalesReturns r JOIN dbo.SalesInvoices i ON i.Id=r.InvoiceId
                JOIN dbo.SalesReturnLines rl ON rl.ReturnId=r.Id JOIN dbo.SalesLines l ON l.InvoiceId=i.Id AND l.Id=rl.LineId
                WHERE r.BranchId={branchId} AND i.BranchId={branchId} AND r.PostedUtc>={start} AND r.PostedUtc<{end}
                UNION ALL
                SELECT p.Id,u.Code,CONVERT(decimal(28,3),0),CONVERT(decimal(28,3),0)
                FROM dbo.Products p JOIN dbo.Lookups u ON u.Id=p.UnitId WHERE p.Active=1
            ) x JOIN dbo.Products p ON p.Id=x.ProductId
            WHERE ({unit}='' OR x.UnitCode={unit})
            GROUP BY p.Id,p.Code,p.Name,p.ArabicName,x.UnitCode
            """);
        // No artificial fast/slow threshold; descending or ascending rank inside each unit.
        var ordered=(mode=="fast"?query.OrderBy(x=>x.UnitCode).ThenByDescending(x=>x.Net):query.OrderBy(x=>x.UnitCode).ThenBy(x=>x.Net)).ThenBy(x=>x.Code).ThenBy(x=>x.Id);
        if(pdf)
        {
            var all=await ordered.Take(1001).ToListAsync(ct);
            if(all.Count>1000) return BadRequest(UiText.Pick("More than 1,000 report groups. Narrow the dates or unit.","أكثر من ١٠٠٠ مجموعة. ضيق التواريخ أو الوحدة."));
            var company=await db.Companies.AsNoTracking().SingleOrDefaultAsync(x=>x.Id==1,ct);
            var branch=await db.Branches.AsNoTracking().SingleAsync(x=>x.Id==branchId,ct);
            Response.Headers.CacheControl="no-store";
            return File(PartOneReportsPdf.Movement(new ProductMovementReportPage(mode,first,last,unit,1,false,all),company,branch,User.Identity?.Name??""),"application/pdf");
        }
        page=Math.Clamp(page,1,100000);
        var listQuery=ordered;
        page=await Garage_spare_parts.Data.ListPaging.PrepareAsync(this,listQuery,page,ct);
        var rows=await listQuery.Skip((page-1)*10).Take(11).ToListAsync(ct);
        return View(new ProductMovementReportPage(mode,first,last,unit,page,rows.Count>10,rows.Take(10).ToList()));
    }

    [HttpGet]
    public async Task<IActionResult> Index(string kind="purchase",DateOnly? from=null,DateOnly? to=null,int page=1,bool pdf=false,CancellationToken ct=default,bool csv=false)
    {
        var today=DateOnly.FromDateTime(DateTime.UtcNow.AddHours(3));
        var first=from??today.AddDays(1-today.Day);
        var last=to??today;
        if(!ModelState.IsValid || first.Year<1900 || last>today || first>last || last.DayNumber-first.DayNumber>366) return BadRequest();
        if(pdf && csv) return BadRequest();
        if(pdf && !await access.CanAsync("Reports","Print")) return Forbid();
        if(csv && !await access.CanAsync("Reports","Export")) return Forbid();
        var branch=HttpContext.Session.GetInt32("BranchId")!.Value;
        var dateStart=first.ToDateTime(TimeOnly.MinValue);
        var dateEnd=last.ToDateTime(TimeOnly.MinValue).AddDays(1);
        var includeAccountCash=await access.CanAsync("CustomerAccounts","View");
        IQueryable<ReportSummaryRow> query;
        if(kind is "branch-sales" or "branch-purchase" or "branch-collection" or "branch-expense")
        {
            if(!await access.CanAsync("Reports","Consolidated")) return Forbid();
            var module=kind switch {"branch-purchase"=>"Purchase","branch-expense"=>"Expenses",_=>"Sales"};
            if(!await access.CanAsync(module,"View")) return Forbid();
            var admin=await access.IsAdminAsync();
            var userId=access.UserId!.Value;
            var start=dateStart.AddHours(-3);
            var end=dateEnd.AddHours(-3);
            // Branch membership is part of the SQL query, not a client-side filter.
            if(kind=="branch-sales")
            {
                query=db.Database.SqlQuery<ReportSummaryRow>($"""
                    SELECT b.Id,b.Code,CASE WHEN {UiText.Arabic}=1 THEN COALESCE(NULLIF(b.ArabicName,N''),b.Name) ELSE b.Name END Name,
                       COUNT_BIG(x.BranchId) DocumentCount,CONVERT(decimal(28,3),COALESCE(SUM(x.Gross),0)) GrossAmount,
                       CONVERT(decimal(28,3),COALESCE(SUM(x.Returned),0)) ReversalAmount,
                       CONVERT(decimal(28,3),COALESCE(SUM(CONVERT(decimal(28,3),x.Gross)-CONVERT(decimal(28,3),x.Returned)),0)) NetAmount
                    FROM dbo.Branches b LEFT JOIN (
                       SELECT i.BranchId,SUM(CONVERT(decimal(28,3),l.NetAmount+l.TaxAmount)) Gross,CONVERT(decimal(28,3),0) Returned
                       FROM dbo.SalesInvoices i JOIN dbo.SalesLines l ON l.InvoiceId=i.Id
                       WHERE i.PostedUtc>={start} AND i.PostedUtc<{end} GROUP BY i.Id,i.BranchId
                       UNION ALL
                       SELECT r.BranchId,CONVERT(decimal(28,3),0),SUM(CONVERT(decimal(28,3),l.NetAmount+l.TaxAmount))
                       FROM dbo.SalesReturns r JOIN dbo.SalesReturnLines l ON l.ReturnId=r.Id
                       WHERE r.PostedUtc>={start} AND r.PostedUtc<{end} GROUP BY r.Id,r.BranchId
                    ) x ON x.BranchId=b.Id
                    WHERE b.Active=1 AND ({admin}=1 OR EXISTS(SELECT 1 FROM dbo.UserBranches u WHERE u.UserId={userId} AND u.BranchId=b.Id))
                    GROUP BY b.Id,b.Code,b.Name,b.ArabicName
                    """);
            }
            else if(kind=="branch-purchase")
            {
                query=db.Database.SqlQuery<ReportSummaryRow>($"""
                    SELECT b.Id,b.Code,CASE WHEN {UiText.Arabic}=1 THEN COALESCE(NULLIF(b.ArabicName,N''),b.Name) ELSE b.Name END Name,
                       COUNT_BIG(x.BranchId) DocumentCount,CONVERT(decimal(28,3),COALESCE(SUM(x.Gross),0)) GrossAmount,
                       CONVERT(decimal(28,3),COALESCE(SUM(x.Returned),0)) ReversalAmount,
                       CONVERT(decimal(28,3),COALESCE(SUM(CONVERT(decimal(28,3),x.Gross)-CONVERT(decimal(28,3),x.Returned)),0)) NetAmount
                    FROM dbo.Branches b LEFT JOIN (
                       SELECT i.BranchId,SUM(CONVERT(decimal(28,3),l.NetAmount+l.TaxAmount)) Gross,CONVERT(decimal(28,3),0) Returned
                       FROM dbo.PurchaseInvoices i JOIN dbo.PurchaseInvoiceLines l ON l.InvoiceId=i.Id
                       WHERE i.PostedUtc>={start} AND i.PostedUtc<{end} GROUP BY i.Id,i.BranchId
                       UNION ALL
                       SELECT r.BranchId,CONVERT(decimal(28,3),0),SUM(CONVERT(decimal(28,3),l.NetAmount+l.TaxAmount))
                       FROM dbo.PurchaseReturns r JOIN dbo.PurchaseInvoices i ON i.Id=r.InvoiceId AND i.BranchId=r.BranchId JOIN dbo.PurchaseReturnLines l ON l.ReturnId=r.Id
                       WHERE r.PostedUtc>={start} AND r.PostedUtc<{end} GROUP BY r.Id,r.BranchId
                    ) x ON x.BranchId=b.Id
                    WHERE b.Active=1 AND ({admin}=1 OR EXISTS(SELECT 1 FROM dbo.UserBranches u WHERE u.UserId={userId} AND u.BranchId=b.Id))
                    GROUP BY b.Id,b.Code,b.Name,b.ArabicName
                    """);
            }
            else if(kind=="branch-collection")
            {
                query=db.Database.SqlQuery<ReportSummaryRow>($"""
                    SELECT b.Id,b.Code,CASE WHEN {UiText.Arabic}=1 THEN COALESCE(NULLIF(b.ArabicName,N''),b.Name) ELSE b.Name END Name,
                       COUNT_BIG(x.BranchId) DocumentCount,CONVERT(decimal(28,3),COALESCE(SUM(x.Gross),0)) GrossAmount,
                       CONVERT(decimal(28,3),COALESCE(SUM(x.Returned),0)) ReversalAmount,
                       CONVERT(decimal(28,3),COALESCE(SUM(CONVERT(decimal(28,3),x.Gross)-CONVERT(decimal(28,3),x.Returned)),0)) NetAmount
                    FROM dbo.Branches b LEFT JOIN (
                       SELECT p.BranchId,CASE WHEN p.Amount>0 THEN p.Amount ELSE 0 END Gross,
                         CASE WHEN p.Amount<0 THEN -p.Amount ELSE 0 END Returned
                       FROM dbo.CustomerCashMovements p
                       WHERE (p.AccountEntry=0 OR {includeAccountCash}=1) AND p.PostedUtc>={start} AND p.PostedUtc<{end}
                    ) x ON x.BranchId=b.Id
                    WHERE b.Active=1 AND ({admin}=1 OR EXISTS(SELECT 1 FROM dbo.UserBranches u WHERE u.UserId={userId} AND u.BranchId=b.Id))
                    GROUP BY b.Id,b.Code,b.Name,b.ArabicName
                    """);
            }
            else
            {
                query=db.Database.SqlQuery<ReportSummaryRow>($"""
                    SELECT b.Id,b.Code,CASE WHEN {UiText.Arabic}=1 THEN COALESCE(NULLIF(b.ArabicName,N''),b.Name) ELSE b.Name END Name,
                       COUNT_BIG(e.Id) DocumentCount,
                       CONVERT(decimal(28,3),COALESCE(SUM(CASE WHEN e.OriginalId IS NULL THEN e.Amount ELSE 0 END),0)) GrossAmount,
                       CONVERT(decimal(28,3),COALESCE(SUM(CASE WHEN e.OriginalId IS NOT NULL THEN e.Amount ELSE 0 END),0)) ReversalAmount,
                       CONVERT(decimal(28,3),COALESCE(SUM(CASE WHEN e.OriginalId IS NULL THEN e.Amount ELSE -e.Amount END),0)) NetAmount
                    FROM dbo.Branches b LEFT JOIN dbo.Expenses e ON e.BranchId=b.Id AND e.ExpenseDate>={dateStart} AND e.ExpenseDate<{dateEnd}
                    WHERE b.Active=1 AND ({admin}=1 OR EXISTS(SELECT 1 FROM dbo.UserBranches u WHERE u.UserId={userId} AND u.BranchId=b.Id))
                    GROUP BY b.Id,b.Code,b.Name,b.ArabicName
                    """);
            }
        }
        else if(kind is "purchase" or "purchase-vat")
        {
            if(!await access.CanAsync("Purchase","View")) return Forbid();
            var taxOnly=kind=="purchase-vat";
            if(taxOnly && (await access.SettingsAsync())?.Vat!=true) return Forbid();
            var start=dateStart.AddHours(-3);
            var end=dateEnd.AddHours(-3);
            query=db.Database.SqlQuery<ReportSummaryRow>($"""
                SELECT s.Id,s.Code,s.Name,COUNT_BIG(*) DocumentCount,
                    CONVERT(decimal(28,3),SUM(x.Gross)) GrossAmount,CONVERT(decimal(28,3),SUM(x.Returned)) ReversalAmount,
                    CONVERT(decimal(28,3),SUM(CONVERT(decimal(28,3),x.Gross)-CONVERT(decimal(28,3),x.Returned))) NetAmount
                FROM (
                    SELECT i.SupplierId,SUM(CONVERT(decimal(28,3),CASE WHEN {taxOnly}=1 THEN l.TaxAmount ELSE l.NetAmount+l.TaxAmount END)) Gross,CONVERT(decimal(28,3),0) Returned
                    FROM dbo.PurchaseInvoices i JOIN dbo.PurchaseInvoiceLines l ON l.InvoiceId=i.Id
                    WHERE i.BranchId={branch} AND i.PostedUtc>={start} AND i.PostedUtc<{end}
                    GROUP BY i.Id,i.SupplierId
                    UNION ALL
                    SELECT i.SupplierId,CONVERT(decimal(28,3),0),SUM(CONVERT(decimal(28,3),CASE WHEN {taxOnly}=1 THEN l.TaxAmount ELSE l.NetAmount+l.TaxAmount END))
                    FROM dbo.PurchaseReturns r JOIN dbo.PurchaseInvoices i ON i.Id=r.InvoiceId JOIN dbo.PurchaseReturnLines l ON l.ReturnId=r.Id
                    WHERE r.BranchId={branch} AND r.PostedUtc>={start} AND r.PostedUtc<{end}
                    GROUP BY r.Id,i.SupplierId
                ) x JOIN dbo.Suppliers s ON s.Id=x.SupplierId GROUP BY s.Id,s.Code,s.Name
                """);
        }
        else if(kind=="purchase-return")
        {
            if(!await access.CanAsync("Purchase","View")) return Forbid();
            var start=dateStart.AddHours(-3);
            var end=dateEnd.AddHours(-3);
            // The current return schema permits one full return per invoice.
            query=db.Database.SqlQuery<ReportSummaryRow>($"""
                SELECT s.Id,s.Code,s.Name,COUNT_BIG(*) DocumentCount,
                CONVERT(decimal(28,3),SUM(x.Amount)) GrossAmount,
                CONVERT(decimal(28,3),0) ReversalAmount,CONVERT(decimal(28,3),SUM(x.Amount)) NetAmount
                FROM (
                    SELECT i.SupplierId,SUM(CONVERT(decimal(28,3),l.NetAmount+l.TaxAmount)) Amount
                    FROM dbo.PurchaseReturns r JOIN dbo.PurchaseInvoices i ON i.Id=r.InvoiceId
                    JOIN dbo.PurchaseReturnLines l ON l.ReturnId=r.Id
                    WHERE r.BranchId={branch} AND i.BranchId={branch} AND r.PostedUtc>={start} AND r.PostedUtc<{end}
                    GROUP BY r.Id,i.SupplierId
                ) x JOIN dbo.Suppliers s ON s.Id=x.SupplierId GROUP BY s.Id,s.Code,s.Name
                """);
        }
        else if(kind=="supplier-payment")
        {
            if(!await access.CanAsync("SupplierAccounts","View")) return Forbid();
            var start=dateStart.AddHours(-3);
            var end=dateEnd.AddHours(-3);
            query=db.Database.SqlQuery<ReportSummaryRow>($"""
                SELECT s.Id,s.Code,s.Name,COUNT_BIG(*) DocumentCount,
                CONVERT(decimal(28,3),SUM(CASE WHEN p.Amount>0 THEN p.Amount ELSE 0 END)) GrossAmount,
                CONVERT(decimal(28,3),SUM(CASE WHEN p.Amount<0 THEN -p.Amount ELSE 0 END)) ReversalAmount,
                CONVERT(decimal(28,3),SUM(p.Amount)) NetAmount
                FROM dbo.SupplierCashMovements p JOIN dbo.Suppliers s ON s.Id=p.SupplierId
                WHERE p.BranchId={branch} AND p.PostedUtc>={start} AND p.PostedUtc<{end}
                GROUP BY s.Id,s.Code,s.Name
                """);
        }
        else if(kind=="sales-return")
        {
            if(!(await access.SettingsAsync())!.SpareParts || !await access.CanAsync("Sales","View")) return Forbid();
            var start=dateStart.AddHours(-3);
            var end=dateEnd.AddHours(-3);
            query=db.Database.SqlQuery<ReportSummaryRow>($"""
                SELECT p.Id,p.Code,CASE WHEN {UiText.Arabic}=1 THEN COALESCE(NULLIF(p.ArabicName,N''),p.Name) ELSE p.Name END Name,
                COUNT_BIG(*) DocumentCount,CONVERT(decimal(28,3),SUM(CONVERT(decimal(28,3),l.NetAmount+l.TaxAmount))) GrossAmount,
                CONVERT(decimal(28,3),0) ReversalAmount,
                CONVERT(decimal(28,3),SUM(CONVERT(decimal(28,3),l.NetAmount+l.TaxAmount))) NetAmount
                FROM dbo.SalesReturns r JOIN dbo.SalesInvoices i ON i.Id=r.InvoiceId
                JOIN dbo.SalesReturnLines l ON l.ReturnId=r.Id JOIN dbo.Products p ON p.Id=l.ProductId
                WHERE r.BranchId={branch} AND i.BranchId={branch} AND r.PostedUtc>={start} AND r.PostedUtc<{end}
                GROUP BY p.Id,p.Code,p.Name,p.ArabicName
                """);
        }
        else if(kind=="refund")
        {
            if(!await access.CanAsync("Sales","View")) return Forbid();
            var start=dateStart.AddHours(-3);
            var end=dateEnd.AddHours(-3);
            // Actual returned tender only; a receipt correction is not a sales return refund.
            query=db.Database.SqlQuery<ReportSummaryRow>($"""
                SELECT p.PaymentTypeId Id,p.PaymentCode Code,
                CASE WHEN {UiText.Arabic}=1 THEN COALESCE(NULLIF(t.ArabicName,N''),t.Name) ELSE t.Name END Name,
                COUNT_BIG(*) DocumentCount,CONVERT(decimal(28,3),SUM(p.Amount)) GrossAmount,
                CONVERT(decimal(28,3),0) ReversalAmount,CONVERT(decimal(28,3),SUM(p.Amount)) NetAmount
                FROM dbo.SalesPayments p JOIN dbo.SalesInvoices i ON i.Id=p.InvoiceId
                JOIN dbo.SalesReturns r ON r.Id=p.ReturnId AND r.InvoiceId=i.Id
                JOIN dbo.Lookups t ON t.Id=p.PaymentTypeId
                WHERE i.BranchId={branch} AND r.BranchId={branch} AND p.PostedUtc>={start} AND p.PostedUtc<{end}
                GROUP BY p.PaymentTypeId,p.PaymentCode,t.Name,t.ArabicName
                """);
        }
        else if(kind=="expense")
        {
            if(!await access.CanAsync("Expenses","View")) return Forbid();
            query=db.Database.SqlQuery<ReportSummaryRow>($"""
                SELECT c.Id,c.Code,CASE WHEN {UiText.Arabic}=1 THEN COALESCE(NULLIF(c.ArabicName,N''),c.Name) ELSE c.Name END Name,
                COUNT_BIG(*) DocumentCount,CONVERT(decimal(28,3),SUM(CASE WHEN e.OriginalId IS NULL THEN e.Amount ELSE 0 END)) GrossAmount,
                CONVERT(decimal(28,3),SUM(CASE WHEN e.OriginalId IS NOT NULL THEN e.Amount ELSE 0 END)) ReversalAmount,
                CONVERT(decimal(28,3),SUM(CASE WHEN e.OriginalId IS NULL THEN e.Amount ELSE -e.Amount END)) NetAmount
                FROM dbo.Expenses e JOIN dbo.Lookups c ON c.Id=e.CategoryId
                WHERE e.BranchId={branch} AND e.ExpenseDate>={dateStart} AND e.ExpenseDate<{dateEnd}
                GROUP BY c.Id,c.Code,c.Name,c.ArabicName
                """);
        }
        else if(kind=="sales")
        {
            if(!(await access.SettingsAsync())!.SpareParts || !await access.CanAsync("Sales","View")) return Forbid();
            var start=dateStart.AddHours(-3);
            var end=dateEnd.AddHours(-3);
            query=db.Database.SqlQuery<ReportSummaryRow>($"""
                SELECT p.Id,p.Code,CASE WHEN {UiText.Arabic}=1 THEN COALESCE(NULLIF(p.ArabicName,N''),p.Name) ELSE p.Name END Name,
                    COUNT_BIG(*) DocumentCount,CONVERT(decimal(28,3),SUM(x.Gross)) GrossAmount,
                    CONVERT(decimal(28,3),SUM(x.Returned)) ReversalAmount,
                    CONVERT(decimal(28,3),SUM(CONVERT(decimal(28,3),x.Gross)-CONVERT(decimal(28,3),x.Returned))) NetAmount
                FROM (
                    SELECT l.ProductId,CONVERT(decimal(28,3),l.NetAmount+l.TaxAmount) Gross,CONVERT(decimal(28,3),0) Returned
                    FROM dbo.SalesInvoices i JOIN dbo.SalesLines l ON l.InvoiceId=i.Id
                    WHERE i.BranchId={branch} AND i.PostedUtc>={start} AND i.PostedUtc<{end}
                    UNION ALL
                    SELECT l.ProductId,CONVERT(decimal(28,3),0),CONVERT(decimal(28,3),l.NetAmount+l.TaxAmount)
                    FROM dbo.SalesReturns r JOIN dbo.SalesReturnLines l ON l.ReturnId=r.Id
                    WHERE r.BranchId={branch} AND r.PostedUtc>={start} AND r.PostedUtc<{end}
                ) x JOIN dbo.Products p ON p.Id=x.ProductId GROUP BY p.Id,p.Code,p.Name,p.ArabicName
                """);
        }
        else if(kind=="mobile-revenue")
        {
            if((await access.SettingsAsync())?.MobileGarage!=true || !await access.CanAsync("JobCards","View") || !await access.CanAsync("Sales","View"))return Forbid();
            query=MobileChargeRevenue.Query(db,branch,dateStart.AddHours(-3),dateEnd.AddHours(-3));
        }
        else if(kind is "garage-revenue" or "garage-category-revenue")
        {
            if(!await access.CanAsync("JobCards","View") || !await access.CanAsync("Sales","View")) return Forbid();
            var byModule=kind=="garage-category-revenue";
            query=WorkshopRevenue.Query(db,branch,dateStart.AddHours(-3),dateEnd.AddHours(-3),byModule);
            if(byModule)
            {
                var enabled=(await access.SettingsAsync())!.EnabledServices().Select(m=>(int)m).ToArray();
                if(enabled.Length==0)return Forbid();
                query=query.Where(r=>enabled.Contains(r.Id/10));
            }
        }
        else if(kind is "daily-sales" or "sales-vat")
        {
            if(!await access.CanAsync("Sales","View")) return Forbid();
            var taxOnly=kind=="sales-vat";
            if(taxOnly && (await access.SettingsAsync())?.Vat!=true) return Forbid();
            var start=dateStart.AddHours(-3);
            var end=dateEnd.AddHours(-3);
            query=db.Database.SqlQuery<ReportSummaryRow>($"""
                SELECT DATEDIFF(day,CONVERT(date,'20000101'),x.PostedDate) Id,
                    CONVERT(nvarchar(10),x.PostedDate,105) Code,
                    CASE WHEN {UiText.Arabic}=1 THEN COALESCE(NULLIF(b.ArabicName,N''),b.Name) ELSE b.Name END Name,
                    COUNT_BIG(*) DocumentCount,CONVERT(decimal(28,3),SUM(x.Gross)) GrossAmount,
                    CONVERT(decimal(28,3),SUM(x.Returned)) ReversalAmount,
                    CONVERT(decimal(28,3),SUM(CONVERT(decimal(28,3),x.Gross)-CONVERT(decimal(28,3),x.Returned))) NetAmount
                FROM (
                    SELECT i.BranchId,CONVERT(date,DATEADD(hour,3,i.PostedUtc)) PostedDate,
                        SUM(CONVERT(decimal(28,3),CASE WHEN {taxOnly}=1 THEN l.TaxAmount ELSE l.NetAmount+l.TaxAmount END)) Gross,CONVERT(decimal(28,3),0) Returned
                    FROM dbo.SalesInvoices i JOIN dbo.SalesLines l ON l.InvoiceId=i.Id
                    WHERE i.BranchId={branch} AND i.PostedUtc>={start} AND i.PostedUtc<{end}
                    GROUP BY i.Id,i.BranchId,i.PostedUtc
                    UNION ALL
                    SELECT r.BranchId,CONVERT(date,DATEADD(hour,3,r.PostedUtc)),CONVERT(decimal(28,3),0),
                        SUM(CONVERT(decimal(28,3),CASE WHEN {taxOnly}=1 THEN l.TaxAmount ELSE l.NetAmount+l.TaxAmount END))
                    FROM dbo.SalesReturns r JOIN dbo.SalesReturnLines l ON l.ReturnId=r.Id
                    WHERE r.BranchId={branch} AND r.PostedUtc>={start} AND r.PostedUtc<{end}
                    GROUP BY r.Id,r.BranchId,r.PostedUtc
                ) x JOIN dbo.Branches b ON b.Id=x.BranchId GROUP BY x.PostedDate,b.Name,b.ArabicName
                """);
        }
        else if(kind=="cashier-collection")
        {
            if(!await access.CanAsync("Sales","View")) return Forbid();
            var start=dateStart.AddHours(-3);
            var end=dateEnd.AddHours(-3);
            // Attribute actual receipts, refunds and corrections to the posting user, not the original invoice cashier.
            query=db.Database.SqlQuery<ReportSummaryRow>($"""
                SELECT p.UserId Id,p.PaymentCode Code,COALESCE(u.UserName,CONVERT(nvarchar(20),p.UserId)) Name,
                    COUNT_BIG(*) DocumentCount,
                    CONVERT(decimal(28,3),SUM(CASE WHEN p.Amount>0 THEN p.Amount ELSE 0 END)) GrossAmount,
                    CONVERT(decimal(28,3),SUM(CASE WHEN p.Amount<0 THEN -p.Amount ELSE 0 END)) ReversalAmount,
                    CONVERT(decimal(28,3),SUM(p.Amount)) NetAmount
                FROM dbo.CustomerCashMovements p
                LEFT JOIN dbo.Users u ON u.UserId=p.UserId
                WHERE p.BranchId={branch} AND (p.AccountEntry=0 OR {includeAccountCash}=1) AND p.PostedUtc>={start} AND p.PostedUtc<{end}
                GROUP BY p.UserId,p.PaymentCode,u.UserName
                """);
        }
        else if(kind=="collection")
        {
            if(!await access.CanAsync("Sales","View")) return Forbid();
            var start=dateStart.AddHours(-3);
            var end=dateEnd.AddHours(-3);
            query=db.Database.SqlQuery<ReportSummaryRow>($"""
                SELECT p.PaymentTypeId Id,p.PaymentCode Code,
                    CASE WHEN {UiText.Arabic}=1 THEN COALESCE(NULLIF(t.ArabicName,N''),t.Name) ELSE t.Name END Name,
                    COUNT_BIG(*) DocumentCount,
                    CONVERT(decimal(28,3),SUM(CASE WHEN p.Amount>0 THEN p.Amount ELSE 0 END)) GrossAmount,
                    CONVERT(decimal(28,3),SUM(CASE WHEN p.Amount<0 THEN -p.Amount ELSE 0 END)) ReversalAmount,
                    CONVERT(decimal(28,3),SUM(p.Amount)) NetAmount
                FROM dbo.CustomerCashMovements p JOIN dbo.Lookups t ON t.Id=p.PaymentTypeId
                WHERE p.BranchId={branch} AND (p.AccountEntry=0 OR {includeAccountCash}=1) AND p.PostedUtc>={start} AND p.PostedUtc<{end}
                GROUP BY p.PaymentTypeId,p.PaymentCode,t.Name,t.ArabicName
                """);
        }
        else return BadRequest();
        var ordered=(kind is "daily-sales" or "sales-vat")?query.OrderBy(x=>x.Id):query.OrderBy(x=>x.Code).ThenBy(x=>x.Id);
        if(csv)
        {
            const int limit=10000;
            var exportRows=await ordered.Take(limit+1).ToListAsync(ct);
            if(exportRows.Count>limit) return BadRequest(UiText.Pick("More than 10,000 groups. Narrow the dates.","أكثر من ١٠٠٠٠ مجموعة. ضيق التواريخ."));
            var bytes=ReportCsv.Render(kind,exportRows);
            db.AccessAudits.Add(new AccessAudit{ActorId=access.UserId,TargetType="Report",Action="Report CSV exported",
                Details=System.Text.Json.JsonSerializer.Serialize(new{kind,first,last,branch,Consolidated=ReportText.Consolidated(kind),Rows=exportRows.Count}),ChangedUtc=DateTime.UtcNow});
            await db.SaveChangesAsync(ct);
            Response.Headers.CacheControl="no-store";
            return File(bytes,"text/csv; charset=utf-8",$"{kind}-{first:yyyyMMdd}-{last:yyyyMMdd}.csv");
        }
        if(pdf)
        {
            const int limit=500;
            var exportRows=await ordered.Take(limit+1).ToListAsync(ct);
            if(exportRows.Count>limit)
                return BadRequest(UiText.Pick("The PDF limit is 500 report groups. Narrow the date range.","الحد الأقصى 500 مجموعة في التقرير. حدد نطاق تاريخ أقصر."));
            var identity=await branding.GetAsync(ct);
            Response.Headers.CacheControl="no-store";
            var profile=await db.Companies.AsNoTracking().SingleOrDefaultAsync(x=>x.Id==1,ct);
            var printBranch=await db.Branches.AsNoTracking().SingleAsync(x=>x.Id==branch,ct);
            return File(FinancialSummaryPdf.Render(kind,first,last,identity.CompanyName,exportRows.Sum(x=>x.NetAmount),exportRows,profile,printBranch,User.Identity?.Name??""),
                "application/pdf");
        }
        page=Math.Clamp(page,1,100000);
        var total=await query.SumAsync(x=>x.NetAmount,ct);
        var listQuery=ordered;
        page=await Garage_spare_parts.Data.ListPaging.PrepareAsync(this,listQuery,page,ct);
        var rows=await listQuery.Skip((page-1)*10).Take(11).ToListAsync(ct);
        return View(new ReportSummaryPage(kind,first,last,page,rows.Count>10,rows.Take(10).ToList(),total));
    }
}
