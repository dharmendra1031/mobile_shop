using Garage_spare_parts.Data;
using Garage_spare_parts.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace Garage_spare_parts.Controllers;

[Authorize]
public class PurchaseController(AppDbContext db,AccessControl access,PurchasePosting posting) : Controller
{
    private int BranchId => HttpContext.Session.GetInt32("BranchId")!.Value;


    [HttpGet]
    public async Task<IActionResult> Index(PurchaseKind kind=PurchaseKind.Quotation,string? q=null,int? supplierId=null,int? productId=null,int page=1,CancellationToken ct=default)
    {
        q=q?.Trim()??"";
        if(!ModelState.IsValid || !Enum.IsDefined(kind) || q.Length>150 || supplierId is <=0 || productId is <=0) return BadRequest();
        page=Math.Clamp(page,1,100000);
        var query=Documents(productId).Where(x=>x.Kind==kind && (x.Number.StartsWith(q)||x.SupplierName.StartsWith(q)));
        if(supplierId.HasValue) query=query.Where(x=>x.SupplierId==supplierId.Value);
        var listQuery=query.OrderByDescending(x=>x.Id);
        page=await Garage_spare_parts.Data.ListPaging.PrepareAsync(this,listQuery,page,ct);
        var rows=await listQuery.Skip((page-1)*10).Take(11).ToListAsync(ct);
        return View(new PurchaseList(kind,q,supplierId,productId,page,rows.Count>10,rows.Take(10).ToList()));
    }

    [HttpGet]
    public async Task<IActionResult> PriceComparison(int? productId,int? supplierId,DateOnly? from,DateOnly? to,int page=1,bool pdf=false,CancellationToken ct=default)
    {
        var today=DateOnly.FromDateTime(DateTime.UtcNow.AddHours(3));
        var first=from??today.AddDays(1-today.Day);
        var last=to??today;
        if(!ModelState.IsValid || productId is <=0 || supplierId is <=0 || first.Year<1900 || first>last || last>today || last.DayNumber-first.DayNumber>365) return BadRequest();
        if(pdf && !await access.CanAsync("Purchase","Print")) return Forbid();
        page=Math.Clamp(page,1,100000);
        if(!productId.HasValue)
            return pdf?BadRequest():View(new PriceComparisonPage(productId,supplierId,first,last,today,1,false,[]));
        var query=db.Database.SqlQuery<PriceComparisonRow>($"""
            SELECT d.Id,d.Number,d.DocumentDate,d.ValidUntil,d.Status,s.Name SupplierName,l.ProductCode,
            CONVERT(bit,CASE WHEN EXISTS(SELECT 1 FROM dbo.PurchaseDocuments o WHERE o.QuoteId=d.Id AND o.BranchId=d.BranchId) THEN 1 ELSE 0 END) Converted,
            CASE WHEN {UiText.Arabic}=1 THEN COALESCE(NULLIF(l.ArabicName,N''),l.ProductName) ELSE l.ProductName END ProductName,
            l.UnitCode,l.Quantity,l.Rate,l.Discount,l.NetAmount,l.TaxAmount,l.Total,
            CONVERT(decimal(28,3),l.NetAmount/NULLIF(l.Quantity,0)) NetRate
            FROM dbo.PurchaseDocuments d JOIN dbo.PurchaseLines l ON l.DocumentId=d.Id JOIN dbo.Suppliers s ON s.Id=d.SupplierId
            WHERE d.BranchId={BranchId} AND d.Kind=1 AND l.ProductId={productId.Value}
              AND ({supplierId} IS NULL OR d.SupplierId={supplierId})
              AND d.DocumentDate>={first} AND d.DocumentDate<={last}
            """);
        var ordered=query.OrderBy(x=>x.UnitCode).ThenBy(x=>x.NetRate).ThenByDescending(x=>x.DocumentDate).ThenByDescending(x=>x.Id);
        if(pdf)
        {
            var rows=await ordered.Take(1001).ToListAsync(ct);
            if(rows.Count>1000) return BadRequest(UiText.Pick("More than 1,000 quotations. Narrow the filters.","أكثر من ١٠٠٠ عرض. ضيق نطاق البحث."));
            var company=await db.Companies.AsNoTracking().SingleOrDefaultAsync(x=>x.Id==1,ct);
            var branch=await db.Branches.AsNoTracking().SingleAsync(x=>x.Id==BranchId,ct);
            Response.Headers.CacheControl="no-store";
            return File(PartOneReportsPdf.Comparison(new PriceComparisonPage(productId,supplierId,first,last,today,1,false,rows),company,branch,User.Identity?.Name??""),"application/pdf");
        }
        var listQuery=ordered;
        page=await Garage_spare_parts.Data.ListPaging.PrepareAsync(this,listQuery,page,ct);
        var result=await listQuery.Skip((page-1)*10).Take(11).ToListAsync(ct);
        return View(new PriceComparisonPage(productId,supplierId,first,last,today,page,result.Count>10,result.Take(10).ToList()));
    }

    [HttpGet]
    public async Task<IActionResult> Edit(int id=0,PurchaseKind kind=PurchaseKind.Quotation,CancellationToken ct=default)
    {
        if(!ModelState.IsValid || !Enum.IsDefined(kind) || id<0) return BadRequest();
        if(id==0) return await OrderEditor(new PurchaseInput {Kind=kind,Token=Guid.NewGuid(),DocumentDate=DateOnly.FromDateTime(DateTime.UtcNow.AddHours(3)),PaymentTerms=kind==PurchaseKind.Order?"Credit":null},ct);
        var row=await Documents().SingleOrDefaultAsync(x=>x.Id==id,ct);
        if(row==null) return NotFound();
        if(row.Status!=0) return RedirectToAction(nameof(Details),new {id});
        var lines=await Lines(id).ToListAsync(ct);
        return await OrderEditor(new PurchaseInput {Id=id,Kind=row.Kind,Token=Guid.NewGuid(),Version=Convert.ToBase64String(row.RowVersion),
            SupplierId=row.SupplierId,DocumentDate=row.DocumentDate,ValidUntil=row.ValidUntil,SupplierReference=row.SupplierReference,
            PaymentTerms=row.PaymentTerms,Note=row.Note,Lines=lines.Select(x=>new PurchaseLineInput {ProductId=x.ProductId,Quantity=x.Quantity,Rate=x.Rate,Discount=x.Discount,TaxId=x.TaxId}).ToList()},ct,row.Number);
    }

    [HttpPost]
    public async Task<IActionResult> Edit(PurchaseInput input,CancellationToken ct)
    {
        if(input.Id<0 || input.Lines.Count>100) return BadRequest();
        var version=Decode(input.Version);
        await ValidatePurchase(input,version,ct);
        if(input.Kind==PurchaseKind.Order && input.DirectStoreId.HasValue && input.DirectStoreId!=BranchId) return Forbid();
        if(!ModelState.IsValid) return await OrderEditor(input,ct);
        try {return RedirectToAction(nameof(Details),new {id=await posting.SaveAsync(1,BranchId,access.UserId!.Value,input,version,ct)});}
        catch(SqlException ex) when(Known(ex)){ModelState.AddModelError("",Error(ex.Number));return await OrderEditor(input,ct);}
    }

    private async Task ValidatePurchase(PurchaseInput input,byte[]? version,CancellationToken ct)
    {
        if(!Enum.IsDefined(input.Kind) || input.Token==Guid.Empty || input.SupplierId<=0 || input.DocumentDate.Year<1900 ||
            (input.ValidUntil.HasValue && (input.Kind!=PurchaseKind.Quotation || input.ValidUntil.Value<input.DocumentDate)) ||
            (input.Id>0 && version==null) || input.Lines.Count==0 ||
            input.Lines.Select(x=>x.ProductId).Distinct().Count()!=input.Lines.Count ||
            input.Lines.Any(x=>x.ProductId<=0 || x.Quantity<=0 || x.Rate<0 || x.Discount<0 || x.TaxId is <=0 ||
                x.Quantity!=decimal.Round(x.Quantity,3) || x.Rate!=decimal.Round(x.Rate,3) || x.Discount!=decimal.Round(x.Discount,3)))
            ModelState.AddModelError("",UiText.Pick("Check dates, supplier and unique product lines with three-decimal amounts.","تحقق من التواريخ والمورد والأصناف دون تكرار والمبالغ بثلاث منازل عشرية."));
        if(await MobileQuantityRules.HasFractionalPieceAsync(db,input.Lines.Select(x=>(x.ProductId,x.Quantity)),ct))
            ModelState.AddModelError("",MobileQuantityRules.WholePieceMessage);
    }

    private async Task<IActionResult> OrderEditor(PurchaseInput input,CancellationToken ct,string? savedNumber=null)
    {
        if(input.Kind!=PurchaseKind.Order)return View("Edit",input);
        if(input.Id>0 && savedNumber==null)
            savedNumber=await Documents().Where(x=>x.Id==input.Id && x.Kind==PurchaseKind.Order).Select(x=>x.Number).SingleOrDefaultAsync(ct);
        if(input.Id>0 && savedNumber==null)return NotFound();
        input.DirectStoreId=BranchId;
        if(string.IsNullOrWhiteSpace(input.PaymentTerms))input.PaymentTerms="Credit";
        return await PurchaseEditor(input,false,savedNumber,ct);
    }

    private Task<IActionResult> DirectForm(PurchaseInput input,CancellationToken ct)=>PurchaseEditor(input,true,null,ct);

    private async Task<IActionResult> PurchaseEditor(PurchaseInput input,bool direct,string? savedNumber,CancellationToken ct)
    {
        var storeId=input.DirectStoreId??BranchId;
        if(!await access.CanUseBranchAsync(storeId))return Forbid();
        input.DirectStoreId=storeId;
        var arabic=UiText.Arabic;
        var store=await db.Branches.AsNoTracking().SingleOrDefaultAsync(x=>x.Id==storeId && x.Active,ct);
        if(store==null)return Forbid();
        var supplier=await db.Suppliers.AsNoTracking().SingleOrDefaultAsync(x=>x.Id==input.SupplierId && x.Active,ct);
        ViewData["DirectPurchase"]=direct;
        ViewData["PurchaseOrderNumberFixed"]=savedNumber!=null;
        ViewData["DirectStoreCode"]=store.Code;
        ViewData["DirectStoreName"]=arabic && !string.IsNullOrEmpty(store.ArabicName)?store.ArabicName:store.Name;
        ViewData["DirectNextNumber"]=savedNumber??PurchaseNumberPreview(await db.DocumentSeries.AsNoTracking()
            .SingleOrDefaultAsync(x=>x.BranchId==storeId && x.Kind==(direct?DocumentKind.PurchaseInvoice:DocumentKind.PurchaseOrder),ct));
        ViewData["DirectTransactionDate"]=DateOnly.FromDateTime(DateTime.UtcNow.AddHours(3)).ToString("yyyy-MM-dd",System.Globalization.CultureInfo.InvariantCulture);
        ViewData["DirectSupplierCode"]=supplier?.Code;
        ViewData["DirectSupplierName"]=supplier==null?null:arabic && !string.IsNullOrEmpty(supplier.ArabicName)?supplier.ArabicName:supplier.Name;
        ViewData["DirectSupplierMobile"]=supplier?.Mobile;
        if((await access.SettingsAsync())?.Vat==true)
            ViewData["DirectPurchaseTaxes"]=await db.Lookups.AsNoTracking().Where(t=>t.Kind==LookupKind.Tax&&t.Active&&t.Rate!=null)
                .OrderBy(t=>t.Code).ToListAsync(ct);
        if(supplier==null)input.SupplierId=0;
        return View("Edit",input);
    }

    [HttpGet]
    public Task<IActionResult> Direct(CancellationToken ct)=>DirectForm(new PurchaseInput {
        Kind=PurchaseKind.Order,Token=Guid.NewGuid(),DocumentDate=DateOnly.FromDateTime(DateTime.UtcNow.AddHours(3)),DirectStoreId=BranchId,PaymentTerms="Credit"
    },ct);

    [HttpPost,ValidateAntiForgeryToken]
    public async Task<IActionResult> Direct(PurchaseInput input,CancellationToken ct)
    {
        if(input.Id!=0 || input.Kind!=PurchaseKind.Order || input.Lines.Count>100 || input.Version!=null)
            return BadRequest();
        var storeId=input.DirectStoreId??BranchId;
        if(!await access.CanUseBranchAsync(storeId))return Forbid();
        input.DirectStoreId=storeId; // explicit target; never change workspace/POS session
        // Invoice type records the supplier's terms; it does not post or imply a payment.
        input.PaymentTerms=string.IsNullOrWhiteSpace(input.PaymentTerms)?"Credit":input.PaymentTerms.Trim();
        if(input.PaymentTerms is not ("Cash" or "Credit"))
            ModelState.AddModelError(nameof(input.PaymentTerms),UiText.Pick("Select Cash or Credit.","اختر نقدي أو آجل."));
        await ValidatePurchase(input,null,ct);
        var today=DateOnly.FromDateTime(DateTime.UtcNow.AddHours(3));
        var reference=input.SupplierReference?.Trim()??"";
        var total=input.DirectTotal.GetValueOrDefault();
        if(reference.Length==0 || input.DocumentDate>today || input.DirectDueDate<input.DocumentDate ||
            total<=0 || total!=decimal.Round(total,3))
            ModelState.AddModelError("",UiText.Pick("Check supplier invoice number, dates and total.","تحقق من رقم فاتورة المورد والتواريخ والإجمالي."));
        if(!ModelState.IsValid) return await DirectForm(input,ct);
        if(input.Lines.Any(x=>x.Rate<=0 || x.Discount>x.Quantity*x.Rate))
            return await Reject(UiText.Pick("Check purchase rates and discounts.","تحقق من أسعار الشراء والخصومات."));

        async Task<IActionResult> Reject(string message)
        {
            ModelState.AddModelError("",message);
            return await DirectForm(input,ct);
        }

        var duplicate=UiText.Pick("Check purchase history. This invoice or request already exists.","راجع سجل المشتريات. الفاتورة أو الطلب موجود مسبقاً.");
        var mismatch=UiText.Pick("Supplier total must match the items including tax.","يجب أن يطابق إجمالي المورد الأصناف شاملة الضريبة.");
        var userId=access.UserId!.Value;
        try
        {
            await using var tx=await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable,ct);
            // Match PostPurchaseReceipt's lock order before taking invoice key-range locks.
            await db.Database.ExecuteSqlRawAsync("""
                DECLARE @result int;
                EXEC @result=sys.sp_getapplock @Resource=N'GarageERP:StockPosting',@LockMode='Exclusive',@LockOwner='Transaction',@LockTimeout=10000;
                IF @result<0 THROW 51202,'Stock is busy. Retry.',1;
                EXEC @result=sys.sp_getapplock @Resource=N'GarageERP:PurchaseDocuments',@LockMode='Exclusive',@LockOwner='Transaction',@LockTimeout=10000;
                IF @result<0 THROW 51202,'Purchase is busy. Retry.',1;
                """,ct);
            if(await db.Database.SqlQuery<int>($"""
                SELECT Id AS [Value] FROM dbo.PurchaseInvoices WITH (UPDLOCK,HOLDLOCK)
                WHERE BranchId={storeId} AND SupplierId={input.SupplierId} AND SupplierReference={reference}
                """).AnyAsync(ct)) return await Reject(duplicate);

            var orderId=await posting.SaveAsync(1,storeId,userId,input,null,ct);
            var order=await Documents(storeId:storeId).SingleAsync(x=>x.Id==orderId,ct);
            if(order.Status!=0 || order.Kind!=PurchaseKind.Order || order.SupplierId!=input.SupplierId ||
                order.SupplierReference!=reference || order.DocumentDate!=input.DocumentDate) return await Reject(duplicate);
            if(order.Total!=total) return await Reject(mismatch);
            await posting.SaveAsync(2,storeId,userId,new PurchaseInput {Id=orderId,DocumentDate=today},order.RowVersion,ct);
            var rows=await OrderLines(orderId,storeId).ToListAsync(ct);
            var quantities=input.Lines.ToDictionary(x=>x.ProductId,x=>x.Quantity);
            if(rows.Count!=quantities.Count || rows.Any(x=>x.Received!=0 ||
                !quantities.TryGetValue(x.ProductId,out var qty) || x.Remaining!=qty ||
                (string.Equals(x.UnitCode,"PCS",StringComparison.OrdinalIgnoreCase) && qty!=decimal.Truncate(qty))))
                return await Reject(UiText.Pick("Check quantities. PCS must be whole numbers.","تحقق من الكميات. عدد القطع يجب أن يكون صحيحاً."));

            var receiptId=await posting.ReceiveAsync(storeId,userId,new ReceiptInput {
                OrderId=orderId,Token=Guid.NewGuid(),SupplierReference=reference,
                Lines=rows.Select(x=>new ReceiptLineInput {OrderLineId=x.OrderLineId,Quantity=x.Remaining}).ToList()
            },ct);
            var invoiceId=await posting.InvoiceAsync(storeId,userId,new PurchaseInvoiceInput {
                ReceiptId=receiptId,Token=Guid.NewGuid(),SupplierReference=reference,
                InvoiceDate=input.DocumentDate,DueDate=input.DirectDueDate,ConfirmedTotal=total
            },ct);
            await tx.CommitAsync(ct);
            return RedirectToAction("Details","PurchaseBilling",new {id=invoiceId,storeId});
        }
        catch(SqlException ex) when(Known(ex) || ex.Number is >=51300 and <=51311 or >=51400 and <=51413 or >=51000 and <=51012)
        {
            return await Reject(ex.Number switch {
                51406 or 51305 or 2601 or 2627=>duplicate,
                51408=>mismatch,
                51011 or 51309 or 51409=>UiText.Pick("Configure purchase and stock numbering.","اضبط ترقيم المشتريات والمخزون."),
                51413=>UiText.Pick("Check supplier credit limit.","تحقق من حد ائتمان المورد."),
                51007 when ex.Message.Contains("Whole mobile/PCS",StringComparison.Ordinal)=>MobileQuantityRules.WholePieceMessage,
                51010=>UiText.Pick("Insufficient available stock.","المخزون المتاح غير كاف."),
                _ when Known(ex)=>Error(ex.Number),
                _=>UiText.Pick("Purchase rejected. Check permissions, stock and supplier settings.","تعذر الشراء. تحقق من الصلاحيات والمخزون وإعدادات المورد.")
            });
        }
    }

    private static string? PurchaseNumberPreview(DocumentSeries? series)=>
        series is {NextNumber:>0 and <999999999}
            ? series.Prefix+series.NextNumber.ToString(System.Globalization.CultureInfo.InvariantCulture).PadLeft(series.Digits,'0')
            : null;

    [HttpGet,ResponseCache(NoStore=true,Location=ResponseCacheLocation.None)]
    public Task<IActionResult> DirectLookup(string kind,string? q,int page=1,CancellationToken ct=default)=>PurchaseLookup(kind,q,page,true,ct);

    [HttpGet,ResponseCache(NoStore=true,Location=ResponseCacheLocation.None)]
    public Task<IActionResult> OrderLookup(string kind,string? q,int page=1,CancellationToken ct=default)=>PurchaseLookup(kind,q,page,false,ct);

    private async Task<IActionResult> PurchaseLookup(string kind,string? q,int page,bool direct,CancellationToken ct)
    {
        q=q?.Trim()??"";
        if(!ModelState.IsValid || kind is not ("store" or "supplier") || q.Length>150 || page is <1 or >100000)return BadRequest();
        const int size=40;
        var arabic=UiText.Arabic;
        if(kind=="store")
        {
            var admin=await access.IsAdminAsync();
            var user=access.UserId;
            var rows=await db.Branches.AsNoTracking().Where(b=>b.Active && (direct||b.Id==BranchId) &&
                (admin||db.UserBranches.Any(u=>u.UserId==user && u.BranchId==b.Id)) &&
                (q==""||b.Code.StartsWith(q)||b.Name.Contains(q)||(b.ArabicName!=null&&b.ArabicName.Contains(q))))
                .OrderBy(b=>b.Code).ThenBy(b=>b.Id)
                .Select(b=>new {b.Id,b.Code,Name=arabic&&b.ArabicName!=null&&b.ArabicName!=""?b.ArabicName:b.Name})
                .Skip((page-1)*size).Take(size+1).ToListAsync(ct);
            var visible=rows.Take(size).ToList();
            var ids=visible.Select(b=>b.Id).ToArray();
            var series=await db.DocumentSeries.AsNoTracking().Where(x=>ids.Contains(x.BranchId)&&x.Kind==(direct?DocumentKind.PurchaseInvoice:DocumentKind.PurchaseOrder))
                .ToDictionaryAsync(x=>x.BranchId,ct);
            return Json(new {items=visible.Select(b=>new {b.Id,b.Code,b.Name,nextInvoice=PurchaseNumberPreview(series.GetValueOrDefault(b.Id))}),hasMore=rows.Count>size});
        }
        var suppliers=await db.Suppliers.AsNoTracking().Where(v=>v.Active&&
            (q==""||v.Code.StartsWith(q)||v.Name.Contains(q)||(v.ArabicName!=null&&v.ArabicName.Contains(q))||(v.Mobile!=null&&v.Mobile.StartsWith(q))))
            .OrderBy(v=>v.Code).ThenBy(v=>v.Id)
            .Select(v=>new {v.Id,v.Code,Name=arabic&&v.ArabicName!=null&&v.ArabicName!=""?v.ArabicName:v.Name,v.Mobile})
            .Skip((page-1)*size).Take(size+1).ToListAsync(ct);
        return Json(new {items=suppliers.Take(size),hasMore=suppliers.Count>size});
    }

    [HttpGet]
    public async Task<IActionResult> Details(int id,CancellationToken ct,bool pdf=false)
    {
        if(!ModelState.IsValid || id<=0) return BadRequest();
        if(pdf && !await access.CanAsync("Purchase","Print")) return Forbid();
        await using var read=pdf?await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable,ct):null;
        var row=await Documents().SingleOrDefaultAsync(x=>x.Id==id,ct);
        if(row==null) return NotFound();
        var lines=await Lines(id).ToListAsync(ct);
        if(pdf)
        {
            if(row.Kind==PurchaseKind.Order)
            {
                var source=await db.Database.SqlQuery<PurchaseOrderPrintSource>($"""
                    SELECT s.Code SupplierCode,s.Mobile SupplierMobile,s.Address SupplierAddress,
                           creator.UserName CreatedBy,approver.UserName ApprovedBy,d.CreatedUtc
                    FROM dbo.PurchaseDocuments d JOIN dbo.Suppliers s ON s.Id=d.SupplierId
                    JOIN dbo.Users creator ON creator.UserId=d.CreatedBy
                    LEFT JOIN dbo.Users approver ON approver.UserId=d.ApprovedBy
                    WHERE d.Id={id} AND d.BranchId={BranchId} AND d.Kind=2
                    """).SingleAsync(ct);
                var printLines=await db.Database.SqlQuery<DirectPurchasePrintLine>($"""
                    SELECT l.Id OrderLineId,p.Barcode,b.Name Brand,b.ArabicName BrandArabic,
                           l.ProductName PartNumber,l.ArabicName ArabicPartNumber,COALESCE(u.Name,l.UnitCode) Unit,
                           l.Quantity,l.Rate CostPrice,p.SellingPrice SalePrice,l.NetAmount NetCost,l.TaxAmount
                    FROM dbo.PurchaseLines l JOIN dbo.PurchaseDocuments d ON d.Id=l.DocumentId
                    LEFT JOIN dbo.Products p ON p.Id=l.ProductId
                    LEFT JOIN dbo.Lookups b ON b.Id=p.BrandId AND b.Kind=7
                    LEFT JOIN dbo.Lookups u ON u.Id=l.UnitId AND u.Kind=5
                    WHERE d.Id={id} AND d.BranchId={BranchId} AND d.Kind=2
                    """).OrderBy(x=>x.OrderLineId).ToListAsync(ct);
                await read!.CommitAsync(ct);
                Response.Headers.CacheControl="no-store";
                return await OperationalDocumentPdf.ExportAsync(db,BranchId,access.UserId,User.Identity?.Name??"","PurchaseDocument",id,
                    (company,branch,user)=>PurchaseOrderPdf.Render(row,source,printLines,lines.Sum(x=>x.Discount),company,branch,user),ct);
            }
            await read!.CommitAsync(ct);
            Response.Headers.CacheControl="no-store";
            return await OperationalDocumentPdf.ExportAsync(db,BranchId,access.UserId,User.Identity?.Name??"","PurchaseDocument",id,
                (company,branch,user)=>OperationalDocumentPdf.Purchase(row,lines,company,branch,user),ct);
        }
        return View(new PurchaseDetail(row,lines,
            row.Status==0 && await access.CanAsync("Purchase","Edit"),
            row.Status==0 && await access.CanAsync("Purchase","Approve"),
            row.Kind==PurchaseKind.Quotation && row.Status==1 && !row.Converted && await access.CanAsync("Purchase","Add")));
    }

    [HttpPost]
    public Task<IActionResult> Approve(int id,string version,CancellationToken ct)=>Transition(2,id,version,Guid.Empty,ct);

    [HttpPost]
    public Task<IActionResult> ConvertQuote(int id,string version,Guid token,CancellationToken ct)=>Transition(3,id,version,token,ct);

    [HttpGet]
    public async Task<IActionResult> Receive(int id=0,string? q=null,int? supplierId=null,int page=1,CancellationToken ct=default)
    {
        q=q?.Trim()??"";
        if(id<0 || !ModelState.IsValid || q.Length>150 || supplierId is <=0) return BadRequest();
        if(id==0)
        {
            var pending=Documents().Where(x=>x.Kind==PurchaseKind.Order && x.Status==1 && x.ReceiptState<2 &&
                (x.Number.StartsWith(q)||x.SupplierName.StartsWith(q)));
            if(supplierId.HasValue) pending=pending.Where(x=>x.SupplierId==supplierId.Value);
            var sorted=pending.OrderByDescending(x=>x.Id);
            page=await ListPaging.PrepareAsync(this,sorted,page,ct);
            var rows=await sorted.Skip((page-1)*10).Take(11).ToListAsync(ct);
            return View("PendingReceipts",new PurchaseList(PurchaseKind.Order,q,supplierId,null,page,rows.Count>10,rows.Take(10).ToList()));
        }
        var order=await Documents().SingleOrDefaultAsync(x=>x.Id==id && x.Kind==PurchaseKind.Order && x.Status==1,ct);
        if(order==null) return NotFound();
        var lines=await OrderLines(id).Where(x=>x.Remaining>0).OrderBy(x=>x.ProductCode).ToListAsync(ct);
        if(lines.Count==0) return RedirectToAction(nameof(Details),new {id});
        return View(new ReceiptEditor(order,new ReceiptInput {OrderId=id,Token=Guid.NewGuid()},lines));
    }

    [HttpPost]
    public async Task<IActionResult> Receive(ReceiptInput input,CancellationToken ct)
    {
        if(input.OrderId<=0 || input.Lines.Count>100) return BadRequest();
        var order=await Documents().SingleOrDefaultAsync(x=>x.Id==input.OrderId && x.Kind==PurchaseKind.Order && x.Status==1,ct);
        if(order==null) return NotFound();
        var lines=await OrderLines(order.Id).Where(x=>x.Remaining>0).OrderBy(x=>x.ProductCode).ToListAsync(ct);
        var available=lines.ToDictionary(x=>x.OrderLineId,x=>x.Remaining);
        if(input.Token==Guid.Empty || input.Lines.Select(x=>x.OrderLineId).Distinct().Count()!=input.Lines.Count ||
            !input.Lines.Any(x=>x.Quantity>0) || input.Lines.Any(x=>x.Quantity<0 || x.Quantity!=decimal.Round(x.Quantity,3) ||
                (x.Quantity>0 && (!available.TryGetValue(x.OrderLineId,out var remaining) || x.Quantity>remaining))))
            ModelState.AddModelError("",UiText.Pick("Enter positive quantities within the remaining order quantity.","أدخل كميات موجبة لا تتجاوز الكمية المتبقية في أمر الشراء."));
        var priceLines=input.Lines.Where(x=>x.NewSellingPrice.HasValue).ToList();
        if(priceLines.Count>0 && !await access.CanAsync("Products","Edit")) return Forbid();
        var products=lines.ToDictionary(x=>x.OrderLineId,x=>x.ProductId);
        if(await MobileQuantityRules.HasFractionalPieceAsync(db,input.Lines.Where(x=>products.ContainsKey(x.OrderLineId)).Select(x=>(products[x.OrderLineId],x.Quantity)),ct))
            ModelState.AddModelError("",MobileQuantityRules.WholePieceMessage);
        if(priceLines.Any(x=>x.Quantity<=0 || !products.ContainsKey(x.OrderLineId) || !ReceivingPriceUpdates.Valid(x.NewSellingPrice,x.ExpectedSellingPrice)) ||
            priceLines.Where(x=>products.ContainsKey(x.OrderLineId)).Select(x=>products[x.OrderLineId]).Distinct().Count()!=priceLines.Count)
            ModelState.AddModelError("",UiText.Pick("Set a positive selling price only for a product being received (up to three decimals).","حدد سعر بيع موجباً للصنف المستلم فقط (ثلاث منازل عشرية كحد أقصى)."));
        if(!ModelState.IsValid) return View(new ReceiptEditor(order,input,lines));
        var changes=priceLines.Select(x=>new ReceivingPriceChange(products[x.OrderLineId],x.ExpectedSellingPrice!.Value,x.NewSellingPrice!.Value)).ToList();
        try {return RedirectToAction(nameof(ReceiptDetails),new {id=await ReceivingPriceUpdates.PostAsync(db,access.UserId!.Value,"Goods receipt",changes,
            ()=>posting.ReceiveAsync(BranchId,access.UserId!.Value,input,ct),ct)});}
        catch(ReceivingPriceConflict) {ModelState.AddModelError("",UiText.Pick("Selling price changed. Reopen the receipt and verify prices; nothing was posted.","تغير سعر البيع. أعد فتح الاستلام وتحقق من الأسعار؛ لم يتم الترحيل."));return View(new ReceiptEditor(order,input,lines));}
        catch(SqlException ex) when(ex.Number is >=51300 and <=51311 or >=51000 and <=51012 or 1205 or 1222 or 2601 or 2627 or 8115)
        {
            var error=ex.Number switch {
                51305=>UiText.Pick("Request already received. Check history.","تم الاستلام مسبقاً. راجع السجل."),
                51308=>UiText.Pick("Receipt exceeds remaining order quantity.","الاستلام يتجاوز الكمية المتبقية."),
                51309 or 51011=>UiText.Pick("Configure receipt and stock numbering.","اضبط ترقيم سندات الاستلام والمخزون."),
                51303 or 51003=>UiText.Pick("Required module is disabled.","الوحدة المطلوبة غير مفعلة."),
                _=>UiText.Pick("Receipt was rejected. Check stock, permissions and order history.","تعذر الاستلام. تحقق من المخزون والصلاحيات وسجل الطلب.")
            };
            ModelState.AddModelError("",error);
            var current=await OrderLines(order.Id).Where(x=>x.Remaining>0).OrderBy(x=>x.ProductCode).ToListAsync(ct);
            return View(new ReceiptEditor(order,input,current));
        }
    }

    [HttpGet]
    public async Task<IActionResult> Receipts(string? q,int? orderId,int page=1,CancellationToken ct=default,bool uninvoiced=false)
    {
        q=q?.Trim()??"";
        if(!ModelState.IsValid || q.Length>150 || orderId is <=0) return BadRequest();
        page=Math.Clamp(page,1,100000);
        var query=ReceiptRows().Where(x=>x.Number.StartsWith(q)||x.OrderNumber.StartsWith(q)||x.SupplierName.StartsWith(q));
        if(orderId.HasValue) query=query.Where(x=>x.OrderId==orderId.Value);
        if(uninvoiced) query=query.Where(x=>x.InvoiceId==null);
        var listQuery=query.OrderByDescending(x=>x.Id);
        page=await Garage_spare_parts.Data.ListPaging.PrepareAsync(this,listQuery,page,ct);
        var rows=await listQuery.Skip((page-1)*10).Take(11).ToListAsync(ct);
        return View(new ReceiptList(q,orderId,page,rows.Count>10,rows.Take(10).ToList()){UninvoicedOnly=uninvoiced});
    }

    [HttpGet]
    public async Task<IActionResult> ReceiptDetails(int id,CancellationToken ct,bool pdf=false)
    {
        if(!ModelState.IsValid || id<=0) return BadRequest();
        if(pdf && !await access.CanAsync("Purchase","Print")) return Forbid();
        var row=await ReceiptRows().SingleOrDefaultAsync(x=>x.Id==id,ct);
        if(row==null) return NotFound();
        var lines=await db.Database.SqlQuery<ReceiptLineRow>($"""
            SELECT l.ProductCode,CASE WHEN {UiText.Arabic}=1 THEN COALESCE(NULLIF(l.ArabicName,N''),l.ProductName) ELSE l.ProductName END ProductName,l.UnitCode,r.Quantity
            FROM dbo.PurchaseReceiptLines r JOIN dbo.PurchaseLines l ON l.Id=r.OrderLineId
            JOIN dbo.PurchaseReceipts h ON h.Id=r.ReceiptId
            WHERE h.BranchId={BranchId} AND h.Id={id}
            """).OrderBy(x=>x.ProductCode).ToListAsync(ct);
        if(pdf)
        {
            Response.Headers.CacheControl="no-store";
            return await OperationalDocumentPdf.ExportAsync(db,BranchId,access.UserId,User.Identity?.Name??"","PurchaseReceipt",id,
                (company,branch,user)=>OperationalDocumentPdf.Receipt(row,lines,company,branch,user),ct);
        }
        return View(new ReceiptDetail(row,lines));
    }

    private IQueryable<ReceiptOrderLine> OrderLines(int orderId,int? storeId=null)=>db.Database.SqlQuery<ReceiptOrderLine>($"""
        SELECT l.Id OrderLineId,l.ProductId,p.SellingPrice,l.Rate PurchaseRate,l.ProductCode,CASE WHEN {UiText.Arabic}=1 THEN COALESCE(NULLIF(l.ArabicName,N''),l.ProductName) ELSE l.ProductName END ProductName,
        l.UnitCode,l.Quantity Ordered,CONVERT(decimal(18,3),COALESCE(r.Received,0)) Received,
        CONVERT(decimal(18,3),l.Quantity-COALESCE(r.Received,0)) Remaining
        FROM dbo.PurchaseLines l JOIN dbo.PurchaseDocuments d ON d.Id=l.DocumentId JOIN dbo.Products p ON p.Id=l.ProductId
        OUTER APPLY (SELECT CONVERT(decimal(18,3),SUM(rl.Quantity)) Received FROM dbo.PurchaseReceiptLines rl WHERE rl.OrderLineId=l.Id) r
        WHERE d.BranchId={storeId??BranchId} AND d.Id={orderId} AND d.Kind=2 AND d.Status=1
        """);

    private IQueryable<ReceiptRow> ReceiptRows()=>db.Database.SqlQuery<ReceiptRow>($"""
        SELECT r.Id,r.OrderId,r.Number,d.Number OrderNumber,s.Name SupplierName,r.SupplierReference,r.Note,r.InventoryEnabled,r.StockVoucherId,v.Number StockNumber,u.UserName,r.PostedUtc,
        i.Id InvoiceId,i.Number InvoiceNumber
        FROM dbo.PurchaseReceipts r JOIN dbo.PurchaseDocuments d ON d.Id=r.OrderId JOIN dbo.Suppliers s ON s.Id=d.SupplierId
        JOIN dbo.Users u ON u.UserId=r.UserId LEFT JOIN dbo.StockVouchers v ON v.Id=r.StockVoucherId
        LEFT JOIN dbo.PurchaseInvoices i ON i.ReceiptId=r.Id AND i.BranchId=r.BranchId
        WHERE r.BranchId={BranchId}
        """);

    private async Task<IActionResult> Transition(int operation,int id,string version,Guid token,CancellationToken ct)
    {
        var bytes=Decode(version);
        if(!ModelState.IsValid || id<=0 || bytes==null || (operation==3 && token==Guid.Empty)) return BadRequest();
        if(!await Documents().AnyAsync(x=>x.Id==id,ct)) return NotFound();
        try {return RedirectToAction(nameof(Details),new {id=await posting.SaveAsync(operation,BranchId,access.UserId!.Value,
            new PurchaseInput {Id=id,Token=token,DocumentDate=DateOnly.FromDateTime(DateTime.UtcNow.AddHours(3))},bytes,ct)});}
        catch(SqlException ex) when(Known(ex)){TempData["PurchaseError"]=Error(ex.Number);return RedirectToAction(nameof(Details),new {id});}
    }

    private IQueryable<PurchaseRow> Documents(int? productId=null,int? storeId=null)=>db.Database.SqlQuery<PurchaseRow>($"""
        SELECT d.Id,d.Kind,d.Number,d.Status,d.SupplierId,s.Name SupplierName,d.DocumentDate,d.ValidUntil,d.QuoteId,
        CONVERT(bit,CASE WHEN converted.Id IS NOT NULL THEN 1 ELSE 0 END) Converted,converted.Id ConvertedOrderId,
        CASE WHEN d.Kind<>2 OR d.Status<>1 OR progress.ReceivedLines=0 THEN 0 WHEN progress.PendingLines>0 THEN 1 ELSE 2 END ReceiptState,
        d.SupplierReference,d.PaymentTerms,d.Note,d.RowVersion,
        COALESCE((SELECT CONVERT(decimal(18,3),SUM(l.Total)) FROM dbo.PurchaseLines l WHERE l.DocumentId=d.Id),CONVERT(decimal(18,3),0)) Total
        FROM dbo.PurchaseDocuments d JOIN dbo.Suppliers s ON s.Id=d.SupplierId
        LEFT JOIN dbo.PurchaseDocuments converted ON converted.QuoteId=d.Id AND converted.BranchId=d.BranchId
        CROSS APPLY(SELECT COUNT(CASE WHEN received.Quantity>0 THEN 1 END) ReceivedLines,
            COUNT(CASE WHEN l.Quantity>COALESCE(received.Quantity,0) THEN 1 END) PendingLines
            FROM dbo.PurchaseLines l
            OUTER APPLY(SELECT SUM(rl.Quantity) Quantity FROM dbo.PurchaseReceiptLines rl WHERE rl.OrderLineId=l.Id) received
            WHERE d.Kind=2 AND d.Status=1 AND l.DocumentId=d.Id) progress
        WHERE d.BranchId={storeId??BranchId} AND ({productId} IS NULL OR EXISTS(SELECT 1 FROM dbo.PurchaseLines p WHERE p.DocumentId=d.Id AND p.ProductId={productId}))
        """);

    private IQueryable<PurchaseLineRow> Lines(int id)=>db.Database.SqlQuery<PurchaseLineRow>($"""
        SELECT l.ProductId,l.ProductCode,p.Barcode,CASE WHEN {UiText.Arabic}=1 THEN COALESCE(NULLIF(l.ArabicName,N''),l.ProductName) ELSE l.ProductName END ProductName,
        l.UnitCode,l.Quantity,l.Rate,l.Discount,l.TaxId,l.TaxRate,l.NetAmount,l.TaxAmount,l.Total,
        CONVERT(decimal(18,3),COALESCE(received.Quantity,0)) Received
        FROM dbo.PurchaseLines l JOIN dbo.PurchaseDocuments d ON d.Id=l.DocumentId
        LEFT JOIN dbo.Products p ON p.Id=l.ProductId
        OUTER APPLY(SELECT SUM(rl.Quantity) Quantity FROM dbo.PurchaseReceiptLines rl WHERE rl.OrderLineId=l.Id) received
        WHERE d.BranchId={BranchId} AND l.DocumentId={id}
        """).OrderBy(x=>x.ProductCode);

    private static byte[]? Decode(string? version)
    {
        if(string.IsNullOrEmpty(version)) return null;
        try {var bytes=Convert.FromBase64String(version);return bytes.Length==8?bytes:null;}
        catch(FormatException){return null;}
    }
    private static bool Known(SqlException e)=>e.Number is >=51200 and <=51214 or 1205 or 1222 or 2601 or 2627 or 8115;
    private static string Error(int n)=>n switch
    {
        51203=>UiText.Pick("Purchase is disabled.","المشتريات غير مفعلة."),
        51204=>UiText.Pick("User or branch access denied.","لا توجد صلاحية للمستخدم أو الفرع."),
        51206=>UiText.Pick("Document changed. Reopen before saving.","تغير المستند. أعد فتحه قبل الحفظ."),
        51207=>UiText.Pick("Only drafts may be edited or approved.","يمكن تعديل أو اعتماد المسودات فقط."),
        51208=>UiText.Pick("Check active supplier, products, units and VAT selection.","تحقق من المورد والأصناف والوحدات والضريبة."),
        51209=>UiText.Pick("Quotation expired.","انتهت صلاحية عرض السعر."),
        51210=>UiText.Pick("Quotation must be approved and not already converted.","يجب اعتماد عرض السعر وألا يكون محولاً مسبقاً."),
        51211=>UiText.Pick("Request already saved or invalid. Check history.","الطلب محفوظ مسبقاً أو غير صالح. راجع السجل."),
        51212 or 8115=>UiText.Pick("Check quantities, rates and discounts.","تحقق من الكميات والأسعار والخصومات."),
        51213=>UiText.Pick("Configure purchase document numbering.","اضبط ترقيم مستندات الشراء."),
        _=>UiText.Pick("Purchase operation rejected. Check history and retry.","تعذر تنفيذ العملية. راجع السجل وحاول مجدداً.")
    };
}
