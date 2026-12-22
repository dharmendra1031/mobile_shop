using System.Data;
using System.Text.Json;
using Garage_spare_parts.Data;
using Garage_spare_parts.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace Garage_spare_parts.Controllers;

[Authorize]
public sealed class SalesQuotationsController(AppDbContext db,AccessControl access,ILogger<SalesQuotationsController> logger) : Controller
{
    private int BranchId=>HttpContext.Session.GetInt32("BranchId")!.Value;
    private static DateOnly Today=>DateOnly.FromDateTime(DateTime.UtcNow.AddHours(3));
    private IQueryable<SalesQuotationRow> Rows()=>db.Database.SqlQuery<SalesQuotationRow>($"""
        SELECT q.Id,q.CustomerId,q.VehicleId,q.Number,q.Status,q.DocumentDate,q.ValidUntil,q.CustomerCode,q.CustomerName,q.Mobile,q.Email,q.Address,q.VehicleNumber,q.Note,q.Terms,q.ApprovalNote,q.RowVersion,
            q.CustomerApproved,q.InvoiceId,i.Number InvoiceNumber,i.PostedUtc ConvertedUtc,q.RevisionOfId,prior.Number RevisionOfNumber,nextQuote.Id SuccessorId
        FROM dbo.SalesQuotations q LEFT JOIN dbo.SalesInvoices i ON i.Id=q.InvoiceId AND i.BranchId=q.BranchId
        LEFT JOIN dbo.SalesQuotations prior ON prior.Id=q.RevisionOfId AND prior.BranchId=q.BranchId
        LEFT JOIN dbo.SalesQuotations nextQuote ON nextQuote.RevisionOfId=q.Id AND nextQuote.BranchId=q.BranchId
        WHERE q.BranchId={BranchId}
        """);
    private async Task<SalesQuotationDetail?> Load(int id,CancellationToken ct)
    {
        await using var read=await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead,ct);
        var header=await Rows().SingleOrDefaultAsync(x=>x.Id==id,ct);
        if(header is null) return null;
        var lines=await db.Database.SqlQuery<SalesQuotationLineRow>($"""
            SELECT ProductId,ProductCode,Barcode,ProductName,ArabicName,UnitCode,Quantity,Rate,Discount,QuoteDiscount,TaxId,NetAmount,TaxAmount
            FROM dbo.SalesQuotationLines WHERE QuotationId={id}
            """).OrderBy(x=>x.ProductId).ToListAsync(ct);
        await read.CommitAsync(ct);
        return new(header,lines);
    }
    [HttpGet]
    public async Task<IActionResult> Index(string? q,int? customerId,int page=1,CancellationToken ct=default)
    {
        q=q?.Trim()??"";
        if(!ModelState.IsValid || q.Length>150 || customerId is <=0) return BadRequest();
        page=Math.Clamp(page,1,100000);
        var query=Rows().Where(x=>x.Number.StartsWith(q)||x.CustomerName.StartsWith(q)||x.CustomerCode.StartsWith(q)||(x.Mobile!=null&&x.Mobile.StartsWith(q)));
        if(customerId.HasValue) query=query.Where(x=>x.CustomerId==customerId.Value);
        var listQuery=query.OrderByDescending(x=>x.Id);
        page=await Garage_spare_parts.Data.ListPaging.PrepareAsync(this,listQuery,page,ct);
        var rows=await listQuery.Skip((page-1)*10).Take(11).ToListAsync(ct);
        return View(new SalesQuotationList(q,page,rows.Count>10,rows.Take(10).ToList(),customerId));
    }
    [HttpGet]
    public async Task<IActionResult> Edit(int id=0,CancellationToken ct=default)
    {
        if(id<0 || !ModelState.IsValid) return BadRequest();
        if(id==0)
        {
            var days=await db.GeneralPreferences.AsNoTracking().Where(x=>x.BranchId==BranchId).Select(x=>(int?)x.QuotationValidityDays).SingleOrDefaultAsync(ct)??7;
            var today=Today;
            return await EditView(new SalesQuotationInput{Token=Guid.NewGuid(),DocumentDate=today,ValidUntil=today.AddDays(Math.Clamp(days,1,365)),Lines=[new()]},ct);
        }
        var detail=await Load(id,ct);
        if(detail is null) return NotFound();
        if(detail.Header.Status!=0 || detail.Header.SuccessorId.HasValue) return RedirectToAction(nameof(Details),new{id});
        var h=detail.Header;
        return await EditView(new SalesQuotationInput{Id=id,RevisionOfId=h.RevisionOfId,Token=Guid.NewGuid(),Version=Convert.ToBase64String(h.RowVersion),CustomerId=h.CustomerId,VehicleId=h.VehicleId,
            DocumentDate=h.DocumentDate,ValidUntil=h.ValidUntil,Note=h.Note,Terms=h.Terms,QuoteDiscount=detail.Lines.Sum(x=>x.QuoteDiscount),
            Lines=detail.Lines.Select(x=>new SalesQuotationLineInput{ProductId=x.ProductId,Quantity=x.Quantity,Rate=x.Rate,Discount=x.Discount,TaxId=x.TaxId}).ToList()},ct);
    }
    [HttpPost]
    public async Task<IActionResult> Edit(SalesQuotationInput input,CancellationToken ct)
    {
        var version=Decode(input.Version);
        if(input.Lines.Count>100) return BadRequest();
        if(input.Id<0 || input.RevisionOfId is <=0 || input.Token==Guid.Empty || (input.Id>0 && version is null) || input.Lines.Count<1 ||
            input.DocumentDate.Year<1900 || input.DocumentDate>Today || input.ValidUntil<input.DocumentDate || input.ValidUntil<Today || input.VehicleId is <=0 ||
            input.Lines.Select(x=>x.ProductId).Distinct().Count()!=input.Lines.Count || !Three(input.QuoteDiscount) ||
            input.Lines.Any(x=>!Three(x.Quantity)||!Three(x.Rate)||!Three(x.Discount)||x.TaxId is <=0))
            ModelState.AddModelError("",UiText.Pick("Check dates, product lines and three-decimal amounts.","تحقق من التواريخ والأصناف والمبالغ بثلاث منازل عشرية."));
        if(input.Lines.Count==0) input.Lines.Add(new());
        if(!ModelState.IsValid) return await EditView(input,ct);
        try
        {
            var id=await Execute(input.Id,0,input.Token,version,input,null,ct);
            return RedirectToAction(nameof(Details),new{id});
        }
        catch(SqlException ex) when(Known(ex)){ModelState.AddModelError("",Error(ex.Number));return await EditView(input,ct);}
    }
    private async Task<IActionResult> EditView(SalesQuotationInput input,CancellationToken ct)
    {
        ViewData["QuoteTaxes"]=(await access.SettingsAsync())?.Vat==true
            ? await db.Lookups.AsNoTracking().Where(x=>x.Active && x.Kind==LookupKind.Tax && x.Rate!=null).OrderBy(x=>x.Code).Take(200).ToListAsync(ct)
            : new List<LookupItem>();
        return View("Edit",input);
    }
    [HttpGet,ResponseCache(NoStore=true,Location=ResponseCacheLocation.None)]
    public async Task<IActionResult> Item(int id,CancellationToken ct)
    {
        if(id<=0 || !ModelState.IsValid) return BadRequest();
        var item=await db.Products.AsNoTracking().Where(x=>x.Id==id && x.Active).Select(x=>new{x.SellingPrice}).SingleOrDefaultAsync(ct);
        return item is null?NotFound():Json(new{rate=item.SellingPrice.ToString("0.000",System.Globalization.CultureInfo.InvariantCulture)});
    }
    [HttpGet]
    public async Task<IActionResult> Details(int id,CancellationToken ct)
    {
        var model=await Load(id,ct);
        return model is null?NotFound():View(model);
    }
    [HttpGet]
    public async Task<IActionResult> Revise(int id,CancellationToken ct)
    {
        if(id<=0 || !ModelState.IsValid) return BadRequest();
        var detail=await Load(id,ct);
        if(detail is null) return NotFound();
        var h=detail.Header;
        if(h.SuccessorId.HasValue) return RedirectToAction(nameof(Details),new{id=h.SuccessorId.Value});
        if(h.EffectiveStatus is not (QuotationStatus.Rejected or QuotationStatus.Expired or QuotationStatus.Cancelled)) return BadRequest();
        var settings=(await access.SettingsAsync())!;
        var ids=detail.Lines.Select(l=>l.ProductId).ToList();
        var prices=await db.Products.AsNoTracking().Where(x=>x.Active && ids.Contains(x.Id)).ToDictionaryAsync(x=>x.Id,x=>x.SellingPrice,ct);
        var days=await db.GeneralPreferences.AsNoTracking().Where(x=>x.BranchId==BranchId).Select(x=>(int?)x.QuotationValidityDays).SingleOrDefaultAsync(ct)??7;
        var today=Today;
        // Start an editable successor with current active prices. Review discounts and tax before saving.
        return await EditView(new SalesQuotationInput{RevisionOfId=id,Token=Guid.NewGuid(),CustomerId=h.CustomerId,VehicleId=settings.Vehicle?h.VehicleId:null,
            DocumentDate=today,ValidUntil=today.AddDays(Math.Clamp(days,1,365)),Note=h.Note,Terms=h.Terms,
            Lines=detail.Lines.Where(l=>prices.ContainsKey(l.ProductId)).Select(l=>new SalesQuotationLineInput{ProductId=l.ProductId,Quantity=l.Quantity,Rate=prices[l.ProductId]}).DefaultIfEmpty(new()).ToList()},ct);
    }
    [HttpPost]
    public Task<IActionResult> Cancel(int id,string version,string? note,CancellationToken ct)=>Transition(id,6,version,note,ct);
    [HttpPost]
    public Task<IActionResult> Send(int id,string version,CancellationToken ct)=>Transition(id,1,version,null,ct);
    [HttpPost]
    public Task<IActionResult> Approve(int id,string version,string? note,CancellationToken ct)=>Transition(id,2,version,note,ct);
    [HttpPost]
    public Task<IActionResult> Reject(int id,string version,string? note,CancellationToken ct)=>Transition(id,3,version,note,ct);
    private async Task<IActionResult> Transition(int id,int action,string version,string? note,CancellationToken ct)
    {
        var decoded=Decode(version);
        var settings=await access.SettingsAsync();
        if(id<=0 || decoded is null || !ModelState.IsValid || note?.Length>500 || ((action is 3 or 6) && string.IsNullOrWhiteSpace(note)) ||
            (action==2 && settings?.CustomerApproval==true && string.IsNullOrWhiteSpace(note))) return BadRequest();
        try { await Execute(id,action,null,decoded,null,note,ct); }
        catch(SqlException ex) when(Known(ex)){TempData["QuotationError"]=Error(ex.Number);}
        return RedirectToAction(nameof(Details),new{id});
    }
    [HttpPost]
    public async Task<IActionResult> Print(int id,CancellationToken ct)
    {
        var detail=await Load(id,ct);
        if(detail is null) return NotFound();
        var h=detail.Header; var lines=detail.Lines;
        var snapshot=new QuotationPrintSnapshot(h.Number,h.DocumentDate,h.ValidUntil,h.CustomerCode,h.CustomerName,h.Mobile,h.Email,h.Address,h.VehicleNumber,h.EffectiveStatus,h.ApprovalNote,h.Note,h.Terms,
            lines.Sum(x=>x.Gross),lines.Sum(x=>x.Discount),lines.Sum(x=>x.QuoteDiscount),lines.Sum(x=>x.NetAmount),lines.Sum(x=>x.TaxAmount),lines.Sum(x=>x.Total),
            lines.Select(x=>new QuotationPrintLine(x.ProductCode,x.Barcode??"",UiText.Arabic&&!string.IsNullOrWhiteSpace(x.ArabicName)?x.ArabicName!:x.ProductName,x.UnitCode,x.Quantity,x.Rate,x.Discount,x.TaxAmount,x.Total)).ToList());
        var company=await db.Companies.AsNoTracking().SingleOrDefaultAsync(x=>x.Id==1,ct);
        var branch=await db.Branches.AsNoTracking().SingleAsync(x=>x.Id==BranchId,ct);
        byte[] pdf;
        try {pdf=QuotationPdf.Render(snapshot,company,branch,User.Identity?.Name??"");}
        catch(Exception ex) when(ex is not OperationCanceledException){logger.LogError(ex,"Quotation PDF preparation failed for {Id}",id);TempData["QuotationError"]=UiText.Pick("Unable to prepare PDF. Retry from the quotation.","تعذر تجهيز الملف. أعد المحاولة من العرض.");return RedirectToAction(nameof(Details),new{id});}
        db.AccessAudits.Add(new AccessAudit{ActorId=access.UserId,TargetId=id,TargetType="SalesQuotation",Action="Quotation PDF prepared",ChangedUtc=DateTime.UtcNow});
        await db.SaveChangesAsync(ct);
        Response.Headers.CacheControl="no-store";
        return File(pdf,"application/pdf");
    }
    [HttpGet]
    public async Task<IActionResult> ConvertToInvoice(int id,CancellationToken ct)
    {
        if(id<=0 || !ModelState.IsValid) return BadRequest();
        var detail=await Load(id,ct);
        if(detail is null) return NotFound();
        if(detail.Header.EffectiveStatus!=QuotationStatus.Approved || ((await access.SettingsAsync())?.CustomerApproval==true && !detail.Header.CustomerApproved)) return RedirectToAction(nameof(Details),new{id});
        var editor=await ConversionEditor(detail,new(){Id=id,Token=Guid.NewGuid(),ConfirmedTotal=detail.Lines.Sum(x=>x.Total)},ct);
        if(editor.Terminals.Count==1) editor.Input.TerminalId=editor.Terminals[0].Id;
        return View(editor);
    }
    [HttpPost]
    public async Task<IActionResult> ConvertToInvoice(QuotationConversionInput input,bool print,CancellationToken ct)
    {
        if(print && !await access.CanAsync("Sales","Print")) return Forbid();
        if(input.Id<=0 || input.Payments.Count>100) return BadRequest();
        var detail=await Load(input.Id,ct);
        if(detail is null) return NotFound();
        if(detail.Header.EffectiveStatus!=QuotationStatus.Approved || ((await access.SettingsAsync())?.CustomerApproval==true && !detail.Header.CustomerApproved)) return RedirectToAction(nameof(Details),new{id=input.Id});
        if(input.Token==Guid.Empty || !Three(input.ConfirmedTotal) || input.ConfirmedTotal!=detail.Lines.Sum(x=>x.Total) ||
           input.Payments.Any(x=>!Three(x.Amount)))
            ModelState.AddModelError("",UiText.Pick("Check the confirmed quotation total and payment amounts.","تحقق من إجمالي العرض ومبالغ الدفع."));
        var saleLines=detail.Lines.Select(l=>new SaleLineInput{ProductId=l.ProductId,Quantity=l.Quantity,MobileUnits=input.MobileLines.FirstOrDefault(x=>x.ProductId==l.ProductId)?.MobileUnits??[]}).ToList();
        if(input.MobileLines.GroupBy(l=>l.ProductId).Any(g=>g.Count()>1) || input.MobileLines.Any(l=>!saleLines.Any(x=>x.ProductId==l.ProductId)) || !await MobileSaleDetails.ValidateAsync(db,saleLines,ct))
            ModelState.AddModelError("",MobileSaleDetails.Message);
        if(!ModelState.IsValid) return View(await ConversionEditor(detail,input,ct));
        try
        {
            var id=await Run("dbo.PostSalesInvoice",ct,
                Param("@BranchId",SqlDbType.Int,BranchId),Param("@UserId",SqlDbType.Int,access.UserId!.Value),
                Param("@TerminalId",SqlDbType.Int,input.TerminalId),Param("@Token",SqlDbType.UniqueIdentifier,input.Token),
                Param("@QuotationId",SqlDbType.Int,input.Id),Param("@Lines",SqlDbType.NVarChar,JsonSerializer.Serialize(saleLines),-1),
                Param("@Payments",SqlDbType.NVarChar,JsonSerializer.Serialize(input.Payments.Where(x=>x.Amount!=0)),-1),
                Amount("@ConfirmedTotal",input.ConfirmedTotal));
            HttpContext.Session.SetInt32("PosTerminalId",input.TerminalId);
            TempData["NewInvoicePrint"]=id;
            return RedirectToAction("Details","Sales",new{id,print});
        }
        catch(SqlException ex) when(ex.Number is >=52410 and <=52412 or >=51700 and <=51712 or >=51000 and <=51012 or 51713 or 51714 or 1205 or 1222 or 2601 or 2627 or 8115)
        {
            if(ex.Number==52411)
            {
                TempData["QuotationError"]=UiText.Pick("Quotation no longer available for conversion. Check its status.","العرض لم يعد متاحاً للتحويل. تحقق من حالته.");
                return RedirectToAction(nameof(Details),new{id=input.Id});
            }
            ModelState.AddModelError("",ex.Number switch {
                52412=>UiText.Pick("Product unit, tax or active status changed. Review the quotation.","تغيرت الوحدة أو الضريبة أو حالة الصنف. راجع العرض."),
                51706=>UiText.Pick("The approved customer snapshot does not meet this branch's required name/mobile settings. Review the quotation.","بيانات العميل المعتمدة لا تحقق شروط الاسم أو الجوال في هذا الفرع. راجع العرض."),
                51710=>UiText.Pick("Check actual payments and credit/split settings.","تحقق من الدفعات وإعدادات الآجل والتجزئة."),
                51010=>UiText.Pick("Insufficient stock.","المخزون غير كاف."),
                51711 or 51011=>UiText.Pick("Configure document numbering.","اضبط ترقيم المستندات."),
                51713=>MobileSaleDetails.Message,
                51714=>UiText.Pick("IMEI already sold on an active invoice.","تم بيع IMEI بالفعل في فاتورة نشطة."),
                51705=>UiText.Pick("Already posted. Check history before retrying.","تم الترحيل. راجع السجل قبل المحاولة."),
                _=>UiText.Pick("Invoice not posted. Check permissions, terminal, settings and totals.","لم ترحل الفاتورة. تحقق من الصلاحيات والجهاز والإعدادات والمبالغ.")
            });
            return View(await ConversionEditor(detail,input,ct));
        }
    }
    private async Task<QuotationConversionEditor> ConversionEditor(SalesQuotationDetail detail,QuotationConversionInput input,CancellationToken ct)
    {
        var terminals=await db.PosTerminals.AsNoTracking().Where(x=>x.BranchId==BranchId && x.Active).OrderBy(x=>x.Code).Take(100).ToListAsync(ct);
        var payments=await db.Lookups.AsNoTracking().Where(x=>x.Active && x.Kind==LookupKind.PaymentType && x.Code!="CREDIT").OrderBy(x=>x.Code).Take(100).ToListAsync(ct);
        var ids=detail.Lines.Select(x=>x.ProductId).ToArray();
        var mobile=await db.Products.AsNoTracking().Where(p=>ids.Contains(p.Id)&&p.ProductType==RetailProductType.Mobile).Select(p=>new{p.Id,p.WarrantyDays}).ToListAsync(ct);
        var prior=input.MobileLines;
        input.MobileLines=detail.Lines.Where(l=>mobile.Any(p=>p.Id==l.ProductId)).Select(l=>new SaleLineInput{ProductId=l.ProductId,Quantity=l.Quantity,MobileUnits=Enumerable.Range(0,(int)Math.Clamp(l.Quantity,0,MobileSaleDetails.MaxUnits)).Select(i=>prior.FirstOrDefault(x=>x.ProductId==l.ProductId)?.MobileUnits.ElementAtOrDefault(i)??new MobileUnitInput{WarrantyDays=mobile.Single(p=>p.Id==l.ProductId).WarrantyDays??0}).ToList()}).ToList();
        return new(detail,input,terminals,payments,(await access.SettingsAsync())!);
    }
    private Task<int> Execute(int id,int action,Guid? token,byte[]? version,SalesQuotationInput? input,string? note,CancellationToken ct)=>
        Run("dbo.SaveSalesQuotation",ct,
            Param("@BranchId",SqlDbType.Int,BranchId),Param("@UserId",SqlDbType.Int,access.UserId!.Value),
            Param("@Id",SqlDbType.Int,id),Param("@Action",SqlDbType.Int,action),
            Param("@Token",SqlDbType.UniqueIdentifier,token),Param("@Version",SqlDbType.Binary,version,8),
            Param("@CustomerId",SqlDbType.Int,input?.CustomerId),Param("@VehicleId",SqlDbType.Int,input?.VehicleId),
            Param("@DocumentDate",SqlDbType.Date,input?.DocumentDate.ToDateTime(TimeOnly.MinValue)),
            Param("@ValidUntil",SqlDbType.Date,input?.ValidUntil.ToDateTime(TimeOnly.MinValue)),
            Param("@Note",SqlDbType.NVarChar,input?.Note,500),Param("@Terms",SqlDbType.NVarChar,input?.Terms,500),
            Param("@ApprovalNote",SqlDbType.NVarChar,note,500),Amount("@QuoteDiscount",input?.QuoteDiscount??0m),
            Param("@Lines",SqlDbType.NVarChar,input is null?null:JsonSerializer.Serialize(input.Lines),-1),Param("@RevisionOfId",SqlDbType.Int,input?.RevisionOfId));
    private async Task<int> Run(string procedure,CancellationToken ct,params SqlParameter[] parameters)
    {
        var connection=db.Database.GetDbConnection();
        await db.Database.OpenConnectionAsync(ct);
        try
        {
            await using var cmd=connection.CreateCommand();
            cmd.CommandText=procedure; cmd.CommandType=CommandType.StoredProcedure;
            foreach(var parameter in parameters) cmd.Parameters.Add(parameter);
            return Convert.ToInt32(await cmd.ExecuteScalarAsync(ct));
        }
        finally{await db.Database.CloseConnectionAsync();}
    }
    private static SqlParameter Param(string name,SqlDbType type,object? value,int size=0)
    {
        var p=new SqlParameter(name,type){Value=value??DBNull.Value};
        if(size!=0)p.Size=size;
        return p;
    }
    private static SqlParameter Amount(string name,decimal value)=>new(name,SqlDbType.Decimal){Precision=28,Scale=9,Value=value};
    private static bool Three(decimal x)=>x==decimal.Round(x,3);
    private static byte[]? Decode(string? version){try{var bytes=Convert.FromBase64String(version??"");return bytes.Length==8?bytes:null;}catch(FormatException){return null;}}
    private static bool Known(SqlException ex)=>ex.Number is >=52400 and <=52409 or 1205 or 1222 or 2601 or 2627 or 8115;
    private static string Error(int n)=>n switch
    {
        52402=>UiText.Pick("Check quotation and discount permissions.","تحقق من صلاحيات العرض والخصم."),
        52403=>UiText.Pick("Quotation changed. Reopen it.","تغير العرض. أعد فتحه."),
        52404=>UiText.Pick("Invalid transition or expired quotation.","حالة غير صالحة أو عرض منتهي الصلاحية."),
        52406=>UiText.Pick("Product price or tax changed. Check the draft.","تغير سعر الصنف أو الضريبة. تحقق من المسودة."),
        52407=>UiText.Pick("Check quotation discount allocation.","تحقق من توزيع خصم العرض."),
        52408 or 2601 or 2627=>UiText.Pick("Duplicate quotation. Check history.","عرض مكرر. تحقق من السجل."),
        52409=>UiText.Pick("Configure quotation numbering.","اضبط ترقيم عروض الأسعار."),
        _=>UiText.Pick("Quotation not saved. Check settings and details.","لم يحفظ العرض. تحقق من الإعدادات والتفاصيل.")
    };
}
