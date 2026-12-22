using Garage_spare_parts.Data;
using Garage_spare_parts.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace Garage_spare_parts.Controllers;

[Authorize]
public class PurchaseBillingController(AppDbContext db,AccessControl access,PurchasePosting posting) : Controller
{
    private int BranchId=>HttpContext.Session.GetInt32("BranchId")!.Value;

    private static DateOnly Today=>DateOnly.FromDateTime(DateTime.UtcNow.AddHours(3));

    [HttpGet]
    public async Task<IActionResult> Invoice(int id,CancellationToken ct)
    {
        var source=await Source(id,ct);
        if(source==null) return NotFound();
        if(source.InvoiceId is int invoice) return RedirectToAction(nameof(Details),new{id=invoice});
        return View(new PurchaseInvoiceEditor(source,new PurchaseInvoiceInput {ReceiptId=id,Token=Guid.NewGuid(),InvoiceDate=Today},await Preview(id,ct)));
    }

    [HttpPost]
    public async Task<IActionResult> Invoice(PurchaseInvoiceInput input,CancellationToken ct)
    {
        var source=await Source(input.ReceiptId,ct);
        if(source==null) return NotFound();
        if(source.InvoiceId is int invoice) return RedirectToAction(nameof(Details),new{id=invoice});
        var lines=await Preview(source.Id,ct);
        if(input.Token==Guid.Empty || input.InvoiceDate.Year<1900 || input.InvoiceDate>Today ||
            (input.DueDate.HasValue && input.DueDate.Value<input.InvoiceDate) || string.IsNullOrWhiteSpace(input.SupplierReference) ||
            input.ConfirmedTotal!=decimal.Round(input.ConfirmedTotal,3) || input.ConfirmedTotal!=lines.Sum(x=>x.Total))
            ModelState.AddModelError("",UiText.Pick("Check invoice reference, dates and the exact approved receipt total.","تحقق من مرجع الفاتورة والتواريخ وإجمالي الاستلام المعتمد."));
        if(!ModelState.IsValid) return View(new PurchaseInvoiceEditor(source,input,lines));
        try {return RedirectToAction(nameof(Details),new{id=await posting.InvoiceAsync(BranchId,access.UserId!.Value,input,ct)});}
        catch(SqlException e) when(Known(e))
        {
            ModelState.AddModelError("",Error(e.Number));
            return View(new PurchaseInvoiceEditor(source,input,lines));
        }
    }

    [HttpGet]
    public Task<IActionResult> Index(string? q,int? supplierId,int page=1,CancellationToken ct=default)=>List(false,q,supplierId,page,ct);

    [HttpGet]
    public Task<IActionResult> Payables(string? q,int? supplierId,int page=1,CancellationToken ct=default)=>List(true,q,supplierId,page,ct);

    // Current invoice aging, not a historical as-of balance or a full supplier statement.
    [HttpGet]
    public async Task<IActionResult> Aging(int? supplierId,int page=1,CancellationToken ct=default,bool pdf=false)
    {
        if(!ModelState.IsValid || supplierId is <=0) return BadRequest();
        if(pdf && (!await access.CanAsync("Reports","View") || !await access.CanAsync("Reports","Print")))return Forbid();
        page=Math.Clamp(page,1,100000);
        var today=Today;
        var day30=today.AddDays(-30);
        var day60=today.AddDays(-60);
        var day90=today.AddDays(-90);
        var query=Invoices().Where(x=>x.Total-x.Returned>x.Paid);
        if(supplierId.HasValue) query=query.Where(x=>x.SupplierId==supplierId.Value);
        var groups=query.GroupBy(x=>new{x.SupplierId,x.SupplierName})
            .Select(g=>new SupplierAgingRow {
                SupplierId=g.Key.SupplierId,SupplierName=g.Key.SupplierName,
                Undated=g.Sum(x=>x.DueDate==null?x.Total-x.Returned-x.Paid:0m),
                Current=g.Sum(x=>x.DueDate>=today?x.Total-x.Returned-x.Paid:0m),
                Days1To30=g.Sum(x=>x.DueDate<today && x.DueDate>=day30?x.Total-x.Returned-x.Paid:0m),
                Days31To60=g.Sum(x=>x.DueDate<day30 && x.DueDate>=day60?x.Total-x.Returned-x.Paid:0m),
                Days61To90=g.Sum(x=>x.DueDate<day60 && x.DueDate>=day90?x.Total-x.Returned-x.Paid:0m),
                Over90=g.Sum(x=>x.DueDate<day90?x.Total-x.Returned-x.Paid:0m)
            }).OrderBy(x=>x.SupplierName).ThenBy(x=>x.SupplierId)
            ; 
        if(pdf)
        {
            var export=await groups.Take(1001).ToListAsync(ct);
            if(export.Count>1000)return BadRequest(UiText.Pick("Narrow the supplier filter to 1,000 report rows.","ضيق مرشح المورد إلى ١٠٠٠ صف."));
            var company=await db.Companies.AsNoTracking().SingleOrDefaultAsync(x=>x.Id==1,ct);
            var branch=await db.Branches.AsNoTracking().SingleAsync(x=>x.Id==BranchId,ct);
            Response.Headers.CacheControl="no-store";
            return File(SupplierStatementPdf.RenderAging(today,export,company,branch,User.Identity?.Name??""),"application/pdf");
        }
        var listQuery=groups;
        page=await Garage_spare_parts.Data.ListPaging.PrepareAsync(this,listQuery,page,ct);
        var rows=await listQuery.Skip((page-1)*10).Take(11).ToListAsync(ct);
        var total=await query.SumAsync(x=>x.Total-x.Returned-x.Paid,ct);
        var overdue=await query.Where(x=>x.DueDate<today).SumAsync(x=>x.Total-x.Returned-x.Paid,ct);
        return View(new SupplierAgingPage(supplierId,today,page,rows.Count>10,rows.Take(10).ToList()){FilteredTotal=total,FilteredOverdue=overdue});
    }

    private async Task<IActionResult> List(bool payables,string? q,int? supplierId,int page,CancellationToken ct)
    {
        q=q?.Trim()??"";
        if(!ModelState.IsValid || q.Length>150 || supplierId is <=0) return BadRequest();
        page=Math.Clamp(page,1,100000);
        var query=Invoices().Where(x=>x.Number.StartsWith(q)||x.SupplierName.StartsWith(q)||x.SupplierReference.StartsWith(q));
        if(supplierId.HasValue) query=query.Where(x=>x.SupplierId==supplierId.Value);
        if(payables) query=query.Where(x=>x.Total-x.Returned>x.Paid);
        var listQuery=query.OrderByDescending(x=>x.Id);
        page=await Garage_spare_parts.Data.ListPaging.PrepareAsync(this,listQuery,page,ct);
        var rows=await listQuery.Skip((page-1)*10).Take(11).ToListAsync(ct);
        return View("Index",new PurchaseInvoiceList(q,supplierId,page,rows.Count>10,payables,
            payables && await access.CanAsync("SupplierAccounts","Post"),rows.Take(10).ToList()));
    }

    [HttpGet]
    public async Task<IActionResult> Details(int id,CancellationToken ct,bool pdf=false,bool returned=false,int? storeId=null)
    {
        if(!ModelState.IsValid || id<=0 || storeId is <=0 || returned && !pdf) return BadRequest();
        if(pdf && !await access.CanAsync("Purchase","Print")) return Forbid();
        var selectedStore=storeId??BranchId;
        if(!await access.CanUseBranchAsync(selectedStore))return Forbid();
        var crossStore=selectedStore!=BranchId;
        if(crossStore && returned)return BadRequest();
        ViewData["DirectStoreId"]=selectedStore;
        ViewData["CrossStore"]=crossStore;
        ViewData["InvoiceStore"]=await db.Branches.AsNoTracking().Where(b=>b.Id==selectedStore).Select(b=>b.Code+" — "+b.Name).SingleAsync(ct);
        var row=await Invoices(selectedStore).SingleOrDefaultAsync(x=>x.Id==id,ct);
        if(row==null) return NotFound();
        ViewData["InvoicePaymentTerms"]=await db.Database.SqlQuery<string?>($"""
            SELECT d.PaymentTerms AS [Value] FROM dbo.PurchaseInvoices i
            JOIN dbo.PurchaseReceipts r ON r.Id=i.ReceiptId JOIN dbo.PurchaseDocuments d ON d.Id=r.OrderId
            WHERE i.Id={id} AND i.BranchId={selectedStore}
            """).SingleOrDefaultAsync(ct);
        var lines=await db.Database.SqlQuery<PurchaseInvoiceLine>($"""
            SELECT l.ProductCode,CASE WHEN {UiText.Arabic}=1 THEN COALESCE(NULLIF(l.ArabicName,N''),l.ProductName) ELSE l.ProductName END ProductName,
            l.UnitCode,r.Quantity,b.NetAmount,b.TaxAmount
            FROM dbo.PurchaseInvoiceLines b JOIN dbo.PurchaseInvoices i ON i.Id=b.InvoiceId
            JOIN dbo.PurchaseLines l ON l.Id=b.OrderLineId
            JOIN dbo.PurchaseReceiptLines r ON r.ReceiptId=i.ReceiptId AND r.OrderLineId=b.OrderLineId
            WHERE i.BranchId={selectedStore} AND i.Id={id}
            """).OrderBy(x=>x.ProductCode).ToListAsync(ct);
        if(pdf)
        {
            if(returned)
            {
                var lastReturn=await ReturnHeaders(id).OrderByDescending(x=>x.Id).FirstOrDefaultAsync(ct);
                return lastReturn is null?NotFound():RedirectToAction(nameof(ReturnDocument),new{id=lastReturn.Id,pdf=true});
            }
            // Dedicated posted purchase invoice print only; existing receipt and return flows are unchanged.
            var printSource=await db.Database.SqlQuery<DirectPurchasePrintSource>($"""
                SELECT s.Code SupplierCode,s.Mobile SupplierMobile,s.Address SupplierAddress,d.PaymentTerms,
                       u.UserName CreatedBy,i.PostedUtc
                FROM dbo.PurchaseInvoices i JOIN dbo.Suppliers s ON s.Id=i.SupplierId
                JOIN dbo.PurchaseReceipts r ON r.Id=i.ReceiptId JOIN dbo.PurchaseDocuments d ON d.Id=r.OrderId
                JOIN dbo.Users u ON u.UserId=i.UserId WHERE i.Id={id} AND i.BranchId={selectedStore}
                """).SingleAsync(ct);
            var printLines=await db.Database.SqlQuery<DirectPurchasePrintLine>($"""
                SELECT l.Id OrderLineId,p.Barcode,b.Name Brand,b.ArabicName BrandArabic,
                       l.ProductName PartNumber,l.ArabicName ArabicPartNumber,COALESCE(u.Name,l.UnitCode) Unit,
                       r.Quantity,l.Rate CostPrice,p.SellingPrice SalePrice,iLine.NetAmount NetCost,iLine.TaxAmount
                FROM dbo.PurchaseInvoiceLines iLine JOIN dbo.PurchaseInvoices i ON i.Id=iLine.InvoiceId
                JOIN dbo.PurchaseLines l ON l.Id=iLine.OrderLineId
                JOIN dbo.PurchaseReceiptLines r ON r.ReceiptId=i.ReceiptId AND r.OrderLineId=iLine.OrderLineId
                LEFT JOIN dbo.Products p ON p.Id=l.ProductId
                LEFT JOIN dbo.Lookups b ON b.Id=p.BrandId AND b.Kind=7
                LEFT JOIN dbo.Lookups u ON u.Id=l.UnitId AND u.Kind=5
                WHERE i.BranchId={selectedStore} AND i.Id={id}
                """).OrderBy(x=>x.OrderLineId).ToListAsync(ct);
            Response.Headers.CacheControl="no-store";
            return await OperationalDocumentPdf.ExportAsync(db,selectedStore,access.UserId,User.Identity?.Name??"","PurchaseInvoice",id,
                (company,branch,user)=>DirectPurchaseInvoicePdf.Render(row,printSource,printLines,company,branch,user),ct);
        }
        return View(new PurchaseInvoiceDetail(row,lines,await access.CanAsync("SupplierAccounts","View"),
            !crossStore && row.Outstanding>0 && await access.CanAsync("SupplierAccounts","Post"),
            !crossStore && row.HasReturnable && row.AdvanceAllocated==0 && await access.CanAsync("Purchase","Post") && await access.CanAsync("Purchase","Reverse")){Returns=crossStore?[]:await ReturnHeaders(id).OrderByDescending(x=>x.Id).ToListAsync(ct)});
    }

    [HttpGet]
    public async Task<IActionResult> Pay(int id,CancellationToken ct)
    {
        var row=await Invoices().SingleOrDefaultAsync(x=>x.Id==id,ct);
        if(row==null) return NotFound();
        if(row.Outstanding<=0) return RedirectToAction(nameof(Payables));
        return View(new SupplierPaymentEditor(row,new SupplierPaymentInput {InvoiceId=id,Token=Guid.NewGuid(),Amount=row.Outstanding}));
    }

    [HttpPost]
    public async Task<IActionResult> Pay(SupplierPaymentInput input,CancellationToken ct)
    {
        var row=await Invoices().SingleOrDefaultAsync(x=>x.Id==input.InvoiceId,ct);
        if(row==null) return NotFound();
        if(input.Token==Guid.Empty || input.Amount<=0 || input.Amount>row.Outstanding || input.Amount!=decimal.Round(input.Amount,3))
            ModelState.AddModelError("",UiText.Pick("Enter a positive payment within the outstanding amount.","أدخل دفعة موجبة لا تتجاوز المبلغ المستحق."));
        if(!ModelState.IsValid) return View(new SupplierPaymentEditor(row,input));
        try
        {
            await posting.PayAsync(BranchId,access.UserId!.Value,input,ct);
            return RedirectToAction(nameof(Ledger),new{supplierId=row.SupplierId});
        }
        catch(SqlException e) when(Known(e))
        {
            ModelState.AddModelError("",Error(e.Number));
            return View(new SupplierPaymentEditor(row,input));
        }
    }

    private IQueryable<PurchaseReturnHeader> ReturnHeaders(int invoiceId)=>db.Database.SqlQuery<PurchaseReturnHeader>($"""
        SELECT r.Id,r.InvoiceId,r.Number,r.Note,r.PostedUtc,r.StockVoucherId,r.RefundAmount,r.RefundReference,t.Name RefundMethod,
        CONVERT(decimal(18,3),(SELECT SUM(l.NetAmount+l.TaxAmount) FROM dbo.PurchaseReturnLines l WHERE l.ReturnId=r.Id)) Total
        FROM dbo.PurchaseReturns r LEFT JOIN dbo.Lookups t ON t.Id=r.RefundPaymentTypeId WHERE r.BranchId={BranchId} AND ({invoiceId}=0 OR r.InvoiceId={invoiceId})
        """);
    private Task<List<PurchaseReturnSource>> ReturnSources(int id,CancellationToken ct)=>db.Database.SqlQuery<PurchaseReturnSource>($"""
        SELECT l.OrderLineId,p.ProductCode,CASE WHEN {UiText.Arabic}=1 THEN COALESCE(NULLIF(p.ArabicName,N''),p.ProductName) ELSE p.ProductName END ProductName,p.UnitCode,
        rl.Quantity,l.NetAmount,l.TaxAmount,CONVERT(decimal(18,3),COALESCE(x.Qty,0)) ReturnedQty,
        CONVERT(decimal(18,3),COALESCE(x.Net,0)) ReturnedNet,CONVERT(decimal(18,3),COALESCE(x.Tax,0)) ReturnedTax
        FROM dbo.PurchaseInvoices i JOIN dbo.PurchaseInvoiceLines l ON l.InvoiceId=i.Id JOIN dbo.PurchaseLines p ON p.Id=l.OrderLineId
        JOIN dbo.PurchaseReceiptLines rl ON rl.ReceiptId=i.ReceiptId AND rl.OrderLineId=l.OrderLineId
        OUTER APPLY(SELECT SUM(z.Quantity) Qty,SUM(z.NetAmount) Net,SUM(z.TaxAmount) Tax FROM dbo.PurchaseReturnLines z WHERE z.InvoiceId=i.Id AND z.OrderLineId=l.OrderLineId) x
        WHERE i.BranchId={BranchId} AND i.Id={id}
        """).OrderBy(x=>x.OrderLineId).ToListAsync(ct);
    [HttpGet]
    public async Task<IActionResult> PartialReturn(int id,CancellationToken ct)
    {
        if(!ModelState.IsValid || id<=0) return BadRequest();
        var invoice=await Invoices().SingleOrDefaultAsync(x=>x.Id==id,ct);
        if(invoice is null) return NotFound();
        if(invoice.AdvanceAllocated>0) return Conflict(UiText.Pick("Reverse allocations first.","اعكس التخصيص أولاً."));
        var lines=await ReturnSources(id,ct);
        return View(new PurchaseReturnEditor(invoice,new(){InvoiceId=id,Token=Guid.NewGuid(),Lines=lines.Select(x=>new ReceiptLineInput{OrderLineId=x.OrderLineId}).ToList()},lines,false,0m,0m,[]));
    }
    [HttpPost]
    public async Task<IActionResult> PartialReturn(PurchaseReturnInput input,bool review,CancellationToken ct)
    {
        if(input.InvoiceId<=0 || input.Token==Guid.Empty || input.Lines.Count>100) return BadRequest();
        var invoice=await Invoices().SingleOrDefaultAsync(x=>x.Id==input.InvoiceId,ct);
        if(invoice is null) return NotFound();
        if(invoice.AdvanceAllocated>0) return Conflict(UiText.Pick("Reverse allocations first.","اعكس التخصيص أولاً."));
        var lines=await ReturnSources(input.InvoiceId,ct);
        var selected=input.Lines.Where(x=>x.Quantity>0).ToList();
        if(input.Lines.Any(x=>x.Quantity<0 || x.Quantity!=decimal.Round(x.Quantity,3)) || selected.Count==0 || selected.Select(x=>x.OrderLineId).Distinct().Count()!=selected.Count ||
            selected.Any(x=>!lines.Any(l=>l.OrderLineId==x.OrderLineId && l.Remaining>=x.Quantity)))
            ModelState.AddModelError("",UiText.Pick("Check remaining return quantities.","تحقق من كميات المرتجع المتبقية."));
        if(await MobileQuantityRules.FractionalPurchaseReturnAsync(db,input.InvoiceId,selected,ct))ModelState.AddModelError("",MobileQuantityRules.WholePieceMessage);
        if(!ModelState.IsValid) return View(new PurchaseReturnEditor(invoice,input,lines,false,0m,0m,[]));
        var amount=selected.Sum(x=>lines.Single(l=>l.OrderLineId==x.OrderLineId).AmountFor(x.Quantity));
        var refund=Math.Max(0m,invoice.Paid-(invoice.Total-invoice.Returned-amount));
        var payments=refund>0?await db.Lookups.AsNoTracking().Where(x=>x.Kind==LookupKind.PaymentType && x.Active && x.Code!="CREDIT").OrderBy(x=>x.Code).ToListAsync(ct):new List<LookupItem>();
        if(review)
        {
            input.ConfirmedTotal=amount;input.RefundAmount=refund;input.Confirmed=false;
            if(refund>0 && !await access.CanAsync("SupplierAccounts","Post")) return Forbid();
            return View(new PurchaseReturnEditor(invoice,input,lines,true,amount,refund,payments));
        }
        if(!input.Confirmed || input.ConfirmedTotal!=amount || input.RefundAmount!=refund ||
           (refund>0 && (!await access.CanAsync("SupplierAccounts","Post") || !payments.Any(x=>x.Id==input.RefundPaymentTypeId) || string.IsNullOrWhiteSpace(input.RefundReference))))
            return BadRequest(UiText.Pick("Review the current return total and confirm any actual supplier refund.","راجع إجمالي المرتجع وأكد المبلغ المسترد الفعلي من المورد."));
        try {var id=await posting.PartialReturnAsync(BranchId,access.UserId!.Value,input,ct);return RedirectToAction(nameof(ReturnDocument),new{id});}
        catch(SqlException e) when(Known(e)){ModelState.AddModelError("",Error(e.Number));return View(new PurchaseReturnEditor(invoice,input,lines,false,amount,refund,payments));}
    }
    [HttpGet]
    public async Task<IActionResult> ReturnDocument(int id,bool pdf=false,CancellationToken ct=default)
    {
        if(!ModelState.IsValid || id<=0) return BadRequest();
        if(pdf && !await access.CanAsync("Purchase","Print")) return Forbid();
        var header=await ReturnHeaders(0).SingleOrDefaultAsync(x=>x.Id==id,ct);
        if(header is null) return NotFound();
        var invoice=await Invoices().SingleAsync(x=>x.Id==header.InvoiceId,ct);
        var lines=await db.Database.SqlQuery<PurchaseInvoiceLine>($"""
            SELECT p.ProductCode,CASE WHEN {UiText.Arabic}=1 THEN COALESCE(NULLIF(p.ArabicName,N''),p.ProductName) ELSE p.ProductName END ProductName,p.UnitCode,l.Quantity,l.NetAmount,l.TaxAmount
            FROM dbo.PurchaseReturnLines l JOIN dbo.PurchaseLines p ON p.Id=l.OrderLineId WHERE l.ReturnId={id}
            """).OrderBy(x=>x.ProductCode).ToListAsync(ct);
        var model=new PurchaseReturnDocument(invoice,header,lines);
        if(!pdf) return View(model);
        Response.Headers.CacheControl="no-store";
        return await OperationalDocumentPdf.ExportAsync(db,BranchId,access.UserId,User.Identity?.Name??"","PurchaseReturn",id,
            (company,branch,user)=>OperationalDocumentPdf.PurchaseReturn(model,company,branch,user),ct);
    }
    [HttpPost]
    public async Task<IActionResult> ReturnInvoice(int id,Guid token,string? note,bool confirmed,CancellationToken ct)
    {
        if(!ModelState.IsValid || id<=0 || token==Guid.Empty || !confirmed || string.IsNullOrWhiteSpace(note) || note.Length>250) return BadRequest();
        if(!await Invoices().AnyAsync(x=>x.Id==id,ct)) return NotFound();
        try {await posting.ReturnAsync(BranchId,access.UserId!.Value,id,token,note,ct);}
        catch(SqlException e) when(Known(e)){TempData["BillingError"]=Error(e.Number);}
        return RedirectToAction(nameof(Details),new{id});
    }

    [HttpPost]
    public async Task<IActionResult> ReversePayment(int id,Guid token,string? note,bool confirmed,CancellationToken ct)
    {
        if(!ModelState.IsValid || id<=0 || token==Guid.Empty || !confirmed || string.IsNullOrWhiteSpace(note) || note.Length>100) return BadRequest();
        var supplierId=await db.Database.SqlQuery<int>($"""
            SELECT i.SupplierId AS [Value] FROM dbo.SupplierPayments p JOIN dbo.PurchaseInvoices i ON i.Id=p.InvoiceId
            WHERE p.Id={id} AND p.BranchId={BranchId} AND i.BranchId={BranchId}
            """).SingleOrDefaultAsync(ct);
        if(supplierId<=0) return NotFound();
        try {await posting.ReversePaymentAsync(BranchId,access.UserId!.Value,id,token,note,ct);}
        catch(SqlException e) when(Known(e)){TempData["BillingError"]=Error(e.Number);}
        return RedirectToAction(nameof(Ledger),new{supplierId});
    }

    [HttpGet]
    public async Task<IActionResult> Ledger(int? supplierId,int page=1,CancellationToken ct=default)
    {
        if(!ModelState.IsValid || supplierId is <=0) return BadRequest();
        page=Math.Clamp(page,1,100000);
        if(supplierId==null) return View(new SupplierLedgerPage(null,1,false,[]));
        var listQuery=LedgerRows(supplierId.Value).OrderByDescending(x=>x.PostedUtc).ThenByDescending(x=>x.EntryKind).ThenByDescending(x=>x.Id)
            ;
        page=await Garage_spare_parts.Data.ListPaging.PrepareAsync(this,listQuery,page,ct);
        var rows=await listQuery.Skip((page-1)*10).Take(11).ToListAsync(ct);
        return View(new SupplierLedgerPage(supplierId,page,rows.Count>10,rows.Take(10).ToList(),
            await access.CanAsync("SupplierAccounts","Post") && await access.CanAsync("SupplierAccounts","Reverse")));
    }

    [HttpGet]
    public async Task<IActionResult> PrintPayment(int id,int supplierId,CancellationToken ct)
    {
        if(!ModelState.IsValid || id<=0 || supplierId<=0) return BadRequest();
        var row=await LedgerRows(supplierId).SingleOrDefaultAsync(x=>x.Id==id && (x.EntryKind==2 || x.EntryKind==3),ct);
        if(row==null) return NotFound();
        var supplier=await db.Suppliers.AsNoTracking().Where(x=>x.Id==supplierId).Select(x=>x.Name).SingleAsync(ct);
        Response.Headers.CacheControl="no-store";
        return await OperationalDocumentPdf.ExportAsync(db,BranchId,access.UserId,User.Identity?.Name??"","SupplierPayment",id,
            (company,branch,user)=>OperationalDocumentPdf.SupplierPayment(row,supplier,company,branch,user),ct);
    }

    // One source for ledger and statement; the running balance is calculated before date filtering.
    private IQueryable<SupplierLedgerRow> LedgerRows(int supplierId)=>db.Database.SqlQuery<SupplierLedgerRow>($"""
            SELECT e.Id,e.SupplierId,e.EntryKind,e.Number,e.InvoiceNumber,e.Reference,e.PaymentType,e.PostedUtc,e.Debit,e.Credit,e.Reversible,
                   CONVERT(decimal(18,3),SUM(e.Debit-e.Credit) OVER(PARTITION BY e.SupplierId ORDER BY e.PostedUtc,e.EntryKind,e.Id ROWS UNBOUNDED PRECEDING)) Balance
            FROM (
                SELECT i.Id,i.SupplierId,1 EntryKind,i.Number,i.Number InvoiceNumber,i.SupplierReference Reference,CAST(NULL AS nvarchar(150)) PaymentType,
                       i.PostedUtc,CONVERT(decimal(18,3),SUM(l.NetAmount+l.TaxAmount)) Debit,CONVERT(decimal(18,3),0) Credit,CONVERT(bit,0) Reversible
                FROM dbo.PurchaseInvoices i JOIN dbo.PurchaseInvoiceLines l ON l.InvoiceId=i.Id
                WHERE i.BranchId={BranchId} AND ({supplierId}=0 OR i.SupplierId={supplierId})
                GROUP BY i.Id,i.SupplierId,i.Number,i.SupplierReference,i.PostedUtc
                UNION ALL
                SELECT p.Id,i.SupplierId,CASE WHEN p.OriginalId IS NULL THEN 2 ELSE 3 END,p.Number,i.Number,p.Reference,
                       CASE WHEN {UiText.Arabic}=1 THEN COALESCE(NULLIF(t.ArabicName,N''),t.Name) ELSE t.Name END,p.PostedUtc,
                       CASE WHEN p.OriginalId IS NULL THEN CONVERT(decimal(18,3),0) ELSE p.Amount END,
                       CASE WHEN p.OriginalId IS NULL THEN p.Amount ELSE CONVERT(decimal(18,3),0) END,
                       CONVERT(bit,CASE WHEN p.OriginalId IS NULL AND NOT EXISTS(SELECT 1 FROM dbo.SupplierPayments v WHERE v.OriginalId=p.Id)
                           AND p.Amount<=(SELECT COALESCE(SUM(CASE WHEN z.OriginalId IS NULL THEN z.Amount ELSE -z.Amount END),0) FROM dbo.SupplierPayments z WHERE z.InvoiceId=i.Id)-COALESCE((SELECT SUM(z.RefundAmount) FROM dbo.PurchaseReturns z WHERE z.InvoiceId=i.Id),0) THEN 1 ELSE 0 END)
                FROM dbo.SupplierPayments p JOIN dbo.PurchaseInvoices i ON i.Id=p.InvoiceId JOIN dbo.Lookups t ON t.Id=p.PaymentTypeId
                WHERE p.BranchId={BranchId} AND i.BranchId={BranchId} AND ({supplierId}=0 OR i.SupplierId={supplierId})
                UNION ALL
                SELECT r.Id,i.SupplierId,4,r.Number,i.Number,r.Note,CAST(NULL AS nvarchar(150)),r.PostedUtc,CONVERT(decimal(18,3),0),
                       CONVERT(decimal(18,3),SUM(l.NetAmount+l.TaxAmount)),CONVERT(bit,0)
                FROM dbo.PurchaseReturns r JOIN dbo.PurchaseInvoices i ON i.Id=r.InvoiceId JOIN dbo.PurchaseReturnLines l ON l.ReturnId=r.Id
                WHERE r.BranchId={BranchId} AND i.BranchId={BranchId} AND ({supplierId}=0 OR i.SupplierId={supplierId})
                GROUP BY r.Id,i.SupplierId,r.Number,i.Number,r.Note,r.PostedUtc
                UNION ALL
                SELECT r.Id,i.SupplierId,5,r.Number,i.Number,r.RefundReference,t.Name,r.PostedUtc,r.RefundAmount,CONVERT(decimal(18,3),0),CONVERT(bit,0)
                FROM dbo.PurchaseReturns r JOIN dbo.PurchaseInvoices i ON i.Id=r.InvoiceId JOIN dbo.Lookups t ON t.Id=r.RefundPaymentTypeId
                WHERE r.BranchId={BranchId} AND i.BranchId={BranchId} AND r.RefundAmount>0 AND ({supplierId}=0 OR i.SupplierId={supplierId})
                UNION ALL
                SELECT e.Id,e.SupplierId,CASE WHEN e.Kind=1 THEN 6 WHEN e.Kind=2 THEN 7 WHEN e.Kind=4 THEN CASE WHEN e.OriginalId IS NULL THEN 10 ELSE 11 END WHEN e.OriginalId IS NULL THEN 8 ELSE 9 END,
                  CONCAT(N'AE-',e.Id),N'',e.Note,e.PaymentCode,e.PostedUtc,
                  CASE WHEN e.Amount>0 THEN e.Amount ELSE CONVERT(decimal(18,3),0) END,
                  CASE WHEN e.Amount<0 THEN -e.Amount ELSE CONVERT(decimal(18,3),0) END,CONVERT(bit,0)
                FROM dbo.PartyAccountEntries e WHERE e.BranchId={BranchId} AND e.SupplierId IS NOT NULL AND ({supplierId}=0 OR e.SupplierId={supplierId})
            ) e
            """);
    
    [HttpGet]
    public async Task<IActionResult> Statement(int? supplierId,DateOnly? from,DateOnly? to,bool pdf=false,bool paymentsOnly=false,CancellationToken ct=default)
    {
        if(!ModelState.IsValid || supplierId is <=0) return BadRequest();
        var today=Today;
        var first=from??new DateOnly(today.Year,today.Month,1);
        var last=to??today;
        if(first.Year<1900 || last>today || last<first || last.DayNumber-first.DayNumber>365)
            return BadRequest(UiText.Pick("Select a valid statement period of up to 366 days.","حدد فترة كشف صحيحة لا تزيد عن ٣٦٦ يوماً."));
        if(pdf && !await access.CanAsync("Reports","Print")) return Forbid();
        var model=new SupplierStatementPage(supplierId,first,last,null,0m,[],false,paymentsOnly);
        if(supplierId.HasValue)
        {
            var start=first.ToDateTime(TimeOnly.MinValue).AddHours(-3);
            var end=last.AddDays(1).ToDateTime(TimeOnly.MinValue).AddHours(-3);
            // Read the prior balance and period movements in a consistent transaction.
            await using var read=await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable,ct);
            var supplier=await db.Suppliers.AsNoTracking().Where(x=>x.Id==supplierId.Value).Select(x=>new{x.Code,x.Name}).SingleOrDefaultAsync(ct);
            if(supplier is null) return NotFound();
            var ledger=LedgerRows(supplierId.Value);
            var opening=paymentsOnly?0m:await ledger.Where(x=>x.PostedUtc<start).OrderByDescending(x=>x.PostedUtc)
                .ThenByDescending(x=>x.EntryKind).ThenByDescending(x=>x.Id).Select(x=>(decimal?)x.Balance).FirstOrDefaultAsync(ct)??0m;
            var period=ledger.Where(x=>x.PostedUtc>=start && x.PostedUtc<end);
            if(paymentsOnly) period=period.Where(x=>x.EntryKind==2 || x.EntryKind==3 || x.EntryKind==5 || x.EntryKind==8 || x.EntryKind==9 || x.EntryKind==10 || x.EntryKind==11);
            var rows=await period.OrderBy(x=>x.PostedUtc)
                .ThenBy(x=>x.EntryKind).ThenBy(x=>x.Id).Take(1001).ToListAsync(ct);
            await read.CommitAsync(ct);
            model=new(supplierId,first,last,supplier.Code+" — "+supplier.Name,opening,
                rows.Count>1000?Array.Empty<SupplierLedgerRow>():rows,rows.Count>1000,paymentsOnly);
        }
        if(!pdf || model.Supplier is null || model.TooMany) return View(model);
        var company=await db.Companies.AsNoTracking().SingleOrDefaultAsync(x=>x.Id==1,ct);
        var branch=await db.Branches.AsNoTracking().SingleAsync(x=>x.Id==BranchId,ct);
        Response.Headers.CacheControl="no-store";
        return File(SupplierStatementPdf.Render(model,company,branch,User.Identity?.Name??""),"application/pdf");
    }

    [HttpGet]
    public async Task<IActionResult> BalanceSummary(int? supplierId,DateOnly? from,DateOnly? to,int page=1,bool pdf=false,CancellationToken ct=default)
    {
        var today=Today;
        var first=from??new DateOnly(today.Year,today.Month,1);
        var last=to??today;
        if(!ModelState.IsValid || supplierId is <=0 || first.Year<1900 || last>today || last<first || last.DayNumber-first.DayNumber>365)
            return BadRequest();
        if(pdf && !await access.CanAsync("Reports","Print")) return Forbid();
        var start=first.ToDateTime(TimeOnly.MinValue).AddHours(-3);
        var end=last.AddDays(1).ToDateTime(TimeOnly.MinValue).AddHours(-3);
        // Use the exact same posted entry union as the individual supplier statement.
        var groups=LedgerRows(supplierId??0).Where(x=>x.PostedUtc<end).GroupBy(x=>x.SupplierId)
            .Select(g=>new{SupplierId=g.Key,
                Opening=g.Sum(x=>x.PostedUtc<start?x.Debit-x.Credit:0m),
                Debit=g.Sum(x=>x.PostedUtc>=start?x.Debit:0m),
                Credit=g.Sum(x=>x.PostedUtc>=start?x.Credit:0m),
                Closing=g.Sum(x=>x.Debit-x.Credit)});
        var query=from g in groups
                  join s in db.Suppliers.AsNoTracking() on g.SupplierId equals s.Id
                  select new SupplierActivityRow{Id=s.Id,Code=s.Code,Name=s.Name,
                      UnitCode=null,Opening=g.Opening,First=g.Debit,Second=g.Credit,Net=g.Closing};
        string? supplier=null;
        if(supplierId.HasValue)
        {
            supplier=await db.Suppliers.AsNoTracking().Where(x=>x.Id==supplierId.Value)
                .Select(x=>x.Code+" — "+x.Name).SingleOrDefaultAsync(ct);
            if(supplier is null) return NotFound();
        }
        return await ActivityReport(query,"balance",supplierId,first,last,page,pdf,supplier,ct);
    }

    [HttpGet]
    public async Task<IActionResult> StockPurchases(int? supplierId,DateOnly? from,DateOnly? to,int page=1,bool pdf=false,CancellationToken ct=default)
    {
        var today=Today;
        var first=from??new DateOnly(today.Year,today.Month,1);
        var last=to??today;
        if(!ModelState.IsValid || supplierId is <=0 || first.Year<1900 || last>today || last<first || last.DayNumber-first.DayNumber>365)
            return BadRequest();
        if(pdf && !await access.CanAsync("Reports","Print")) return Forbid();
        if(supplierId is null) return View("SupplierActivity",new SupplierActivityPage("stock",null,first,last,1,false,[],null));
        var supplier=await db.Suppliers.AsNoTracking().Where(x=>x.Id==supplierId.Value)
            .Select(x=>x.Code+" — "+x.Name).SingleOrDefaultAsync(ct);
        if(supplier is null) return NotFound();
        var start=first.ToDateTime(TimeOnly.MinValue).AddHours(-3);
        var end=last.AddDays(1).ToDateTime(TimeOnly.MinValue).AddHours(-3);
        // Count the physical stock GRN once, whether invoiced or not. A full stock return
        // is counted on its own posting date, even when the original GRN predates the period.
        var query=db.Database.SqlQuery<SupplierActivityRow>($"""
            SELECT x.ProductId Id,p.Code,CASE WHEN {UiText.Arabic}=1 THEN COALESCE(NULLIF(p.ArabicName,N''),p.Name) ELSE p.Name END Name,
                   x.UnitCode,CONVERT(decimal(28,3),0) Opening,
                   CONVERT(decimal(28,3),SUM(x.Received)) [First],
                   CONVERT(decimal(28,3),SUM(x.Returned)) [Second],
                   CONVERT(decimal(28,3),SUM(x.Received-x.Returned)) Net
            FROM (
                SELECT l.ProductId,l.UnitCode,rl.Quantity Received,CONVERT(decimal(18,3),0) Returned
                FROM dbo.PurchaseReceipts gr JOIN dbo.PurchaseDocuments d ON d.Id=gr.OrderId
                JOIN dbo.PurchaseReceiptLines rl ON rl.ReceiptId=gr.Id
                JOIN dbo.PurchaseLines l ON l.Id=rl.OrderLineId AND l.DocumentId=d.Id
                WHERE gr.BranchId={BranchId} AND d.BranchId={BranchId} AND d.SupplierId={supplierId.Value}
                  AND gr.InventoryEnabled=1 AND gr.StockVoucherId IS NOT NULL
                  AND gr.PostedUtc>={start} AND gr.PostedUtc<{end}
                UNION ALL
                SELECT l.ProductId,l.UnitCode,CONVERT(decimal(18,3),0),rl.Quantity
                FROM dbo.PurchaseReturns ret JOIN dbo.PurchaseInvoices i ON i.Id=ret.InvoiceId
                JOIN dbo.PurchaseReceipts gr ON gr.Id=i.ReceiptId
                JOIN dbo.PurchaseReturnLines rl ON rl.ReturnId=ret.Id
                JOIN dbo.PurchaseLines l ON l.Id=rl.OrderLineId
                WHERE ret.BranchId={BranchId} AND i.BranchId={BranchId} AND gr.BranchId={BranchId}
                  AND i.SupplierId={supplierId.Value} AND ret.StockVoucherId IS NOT NULL
                  AND gr.InventoryEnabled=1 AND gr.StockVoucherId IS NOT NULL
                  AND ret.PostedUtc>={start} AND ret.PostedUtc<{end}
            ) x JOIN dbo.Products p ON p.Id=x.ProductId
            GROUP BY x.ProductId,p.Code,p.Name,p.ArabicName,x.UnitCode
            """);
        return await ActivityReport(query,"stock",supplierId,first,last,page,pdf,supplier,ct);
    }

    private async Task<IActionResult> ActivityReport(IQueryable<SupplierActivityRow> query,string kind,int? supplierId,
        DateOnly first,DateOnly last,int page,bool pdf,string? supplier,CancellationToken ct)
    {
        var ordered=query.OrderBy(x=>x.Code).ThenBy(x=>x.Id).ThenBy(x=>x.UnitCode);
        if(pdf)
        {
            var rows=await ordered.Take(1001).ToListAsync(ct);
            if(rows.Count>1000) return BadRequest(UiText.Pick("More than 1,000 report groups. Narrow the filters.","أكثر من ١٠٠٠ مجموعة. ضيق نطاق البحث."));
            var report=new SupplierActivityPage(kind,supplierId,first,last,1,false,rows,supplier);
            var company=await db.Companies.AsNoTracking().SingleOrDefaultAsync(x=>x.Id==1,ct);
            var branch=await db.Branches.AsNoTracking().SingleAsync(x=>x.Id==BranchId,ct);
            Response.Headers.CacheControl="no-store";
            return File(SupplierStatementPdf.RenderActivity(report,company,branch,User.Identity?.Name??""),"application/pdf");
        }
        page=Math.Clamp(page,1,100000);
        var listQuery=ordered;
        page=await Garage_spare_parts.Data.ListPaging.PrepareAsync(this,listQuery,page,ct);
        var items=await listQuery.Skip((page-1)*10).Take(11).ToListAsync(ct);
        return View("SupplierActivity",new SupplierActivityPage(kind,supplierId,first,last,page,items.Count>10,items.Take(10).ToList(),supplier));
    }

    private Task<PurchaseBillSource?> Source(int id,CancellationToken ct)=>db.Database.SqlQuery<PurchaseBillSource>($"""
        SELECT r.Id,i.Id InvoiceId,r.Number ReceiptNumber,d.Number OrderNumber,s.Name SupplierName,s.CreditDays
        FROM dbo.PurchaseReceipts r JOIN dbo.PurchaseDocuments d ON d.Id=r.OrderId JOIN dbo.Suppliers s ON s.Id=d.SupplierId
        LEFT JOIN dbo.PurchaseInvoices i ON i.ReceiptId=r.Id
        WHERE r.Id={id} AND r.BranchId={BranchId}
        """).SingleOrDefaultAsync(ct);

    private Task<List<PurchaseInvoiceLine>> Preview(int id,CancellationToken ct)=>db.Database.SqlQuery<PurchaseInvoiceLine>($"""
        SELECT l.ProductCode,CASE WHEN {UiText.Arabic}=1 THEN COALESCE(NULLIF(l.ArabicName,N''),l.ProductName) ELSE l.ProductName END ProductName,
        l.UnitCode,a.Quantity,a.NetAmount,a.TaxAmount
        FROM dbo.PurchaseInvoiceAmounts({id}) a JOIN dbo.PurchaseLines l ON l.Id=a.OrderLineId
        JOIN dbo.PurchaseReceipts r ON r.Id={id} WHERE r.BranchId={BranchId}
        """).OrderBy(x=>x.ProductCode).ToListAsync(ct);

    private IQueryable<PurchaseInvoiceRow> Invoices(int? storeId=null)=>db.Database.SqlQuery<PurchaseInvoiceRow>($"""
        SELECT i.Id,i.ReceiptId,i.SupplierId,i.Number,s.Name SupplierName,r.Number ReceiptNumber,i.SupplierReference,i.InvoiceDate,i.DueDate,
        CONVERT(decimal(18,3),COALESCE(a.Total,0)) Total,CONVERT(decimal(18,3),CONVERT(decimal(28,3),COALESCE(p.Paid,0))-CONVERT(decimal(28,3),COALESCE(refunds.Amount,0))+CONVERT(decimal(28,3),COALESCE(aa.Amount,0))) Paid,CONVERT(decimal(18,3),CONVERT(decimal(28,3),COALESCE(aa.Amount,0))) AdvanceAllocated,
        CONVERT(decimal(18,3),COALESCE(credits.Amount,0)) Returned,
        CONVERT(bit,CASE WHEN EXISTS(SELECT 1 FROM dbo.PurchaseReceiptLines rl WHERE rl.ReceiptId=i.ReceiptId AND rl.Quantity>COALESCE((SELECT SUM(z.Quantity) FROM dbo.PurchaseReturnLines z WHERE z.InvoiceId=i.Id AND z.OrderLineId=rl.OrderLineId),0)) THEN 1 ELSE 0 END) HasReturnable,
        ret.Number ReturnNumber,ret.Note ReturnNote,ret.StockVoucherId ReturnStockVoucherId
        FROM dbo.PurchaseInvoices i JOIN dbo.Suppliers s ON s.Id=i.SupplierId JOIN dbo.PurchaseReceipts r ON r.Id=i.ReceiptId
        OUTER APPLY(SELECT SUM(l.NetAmount+l.TaxAmount) Total FROM dbo.PurchaseInvoiceLines l WHERE l.InvoiceId=i.Id) a
        OUTER APPLY(SELECT SUM(CASE WHEN x.OriginalId IS NULL THEN x.Amount ELSE -x.Amount END) Paid FROM dbo.SupplierPayments x WHERE x.InvoiceId=i.Id) p
        OUTER APPLY(SELECT TOP(1) Number,Note,StockVoucherId FROM dbo.PurchaseReturns x WHERE x.InvoiceId=i.Id ORDER BY x.Id DESC) ret
        OUTER APPLY(SELECT SUM(NetAmount+TaxAmount) Amount FROM dbo.PurchaseReturnLines x WHERE x.InvoiceId=i.Id) credits
        OUTER APPLY(SELECT SUM(RefundAmount) Amount FROM dbo.PurchaseReturns x WHERE x.InvoiceId=i.Id) refunds
        OUTER APPLY(SELECT SUM(Amount) Amount FROM dbo.AdvanceAllocations WHERE PurchaseInvoiceId=i.Id) aa
        WHERE i.BranchId={storeId??BranchId}
        """);

    private static bool Known(SqlException e)=>e.Number is >=51400 and <=51413 or >=51500 and <=51511 or >=51000 and <=51012 or 1205 or 1222 or 2601 or 2627 or 8115;
    private static string Error(int n)=>n switch
    {
        51403=>UiText.Pick("Required module is disabled.","الوحدة المطلوبة غير مفعلة."),
        51406=>UiText.Pick("Document or request already posted. Check history.","المستند أو الطلب مرحل مسبقاً. راجع السجل."),
        51407=>UiText.Pick("Check VAT or payment type configuration.","تحقق من إعداد الضريبة أو نوع الدفع."),
        51408=>UiText.Pick("Amount does not match the permitted invoice or outstanding balance.","المبلغ لا يطابق الفاتورة أو الرصيد المستحق."),
        51411=>UiText.Pick("Payment has already been reversed or cannot be reversed.","تم عكس الدفعة مسبقاً أو لا يمكن عكسها."),
        51413=>UiText.Pick("Supplier credit limit or overdue balance requires authorized approval and an override reason.","يتطلب حد ائتمان المورد أو المتأخرات اعتماداً وسبب تجاوز."),
        51412=>UiText.Pick("Returned invoice cannot be paid.","لا يمكن الدفع لفاتورة مرتجعة."),
        51506=>UiText.Pick("Return already posted.","تم ترحيل المرتجع مسبقاً."),
        51507=>UiText.Pick("Record the exact actual refund from the supplier, if required.","يجب تسجيل تصحيح الدفعات الفعلية قبل الإرجاع الكامل."),
        51508=>UiText.Pick("Enable inventory and review the original receipt stock before returning.","فعّل المخزون وراجع حركة الاستلام الأصلية قبل الإرجاع."),
        51010=>UiText.Pick("Insufficient stock to return.","المخزون غير كافٍ للإرجاع."),
        51509 or 51011 or 51409=>UiText.Pick("Configure document numbering.","اضبط ترقيم المستندات."),
        _=>UiText.Pick("Posting rejected. Check permissions and document history.","تعذر الترحيل. تحقق من الصلاحيات وسجل المستند.")
    };
}
