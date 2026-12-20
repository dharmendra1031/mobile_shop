using System.Data;
using System.Text.Json;
using Garage_spare_parts.Data;
using Garage_spare_parts.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace Garage_spare_parts.Controllers;

[Authorize]
public class SalesController(AppDbContext db,AccessControl access,ILogger<SalesController> logger) : Controller
{
    private int BranchId=>HttpContext.Session.GetInt32("BranchId")!.Value;
    private sealed class PosAvailability
    {
        public int ProductId {get;set;}
        public decimal Quantity {get;set;}
    }
    private async Task<Dictionary<int,decimal>> AvailableStock(int[] ids,CancellationToken ct)
        =>await db.Database.SqlQuery<PosAvailability>($"SELECT ProductId,Quantity FROM dbo.StockBalances WHERE BranchId={BranchId}")
            .Where(x=>ids.Contains(x.ProductId)).ToDictionaryAsync(x=>x.ProductId,x=>x.Quantity,ct);
    private static string QtyText(decimal quantity)=>Math.Max(0m,quantity).ToString("0.000",System.Globalization.CultureInfo.InvariantCulture);
    [HttpGet]
    public async Task<IActionResult> Index(string? q,int? customerId,string? invoiceNo,string? customerName,string? mobileNo,int page=1,CancellationToken ct=default)
    {
        q=q?.Trim()??"";
        if(!ModelState.IsValid || invoiceNo?.Length>150 || customerName?.Length>150 || mobileNo?.Length>32 || q.Length>150 || customerId is <=0) return BadRequest();
        if(customerId.HasValue && !await access.CanAsync("Customers","View")) return Forbid();
        page=Math.Clamp(page,1,100000);
        var query=FilterHistory(invoiceNo,customerName,mobileNo).Where(x=>x.Number.StartsWith(q) || (x.CustomerName!=null && x.CustomerName.StartsWith(q)) ||
            (x.CustomerMobile!=null && x.CustomerMobile.StartsWith(q)));
        if(customerId.HasValue) query=query.Where(x=>x.CustomerId==customerId);
        var listQuery=query.OrderByDescending(x=>x.Id);
        page=await Garage_spare_parts.Data.ListPaging.PrepareAsync(this,listQuery,page,ct);
        var rows=await listQuery.Skip((page-1)*10).Take(11).ToListAsync(ct);
        return View(new SaleHistory(q,page,rows.Count>10,rows.Take(10).ToList(),customerId));
    }
    [HttpGet,ResponseCache(NoStore=true,Location=ResponseCacheLocation.None)]
    public async Task<IActionResult> PreviousInvoices(string? q,string? invoiceNo,string? customerName,string? mobileNo,int page=1,CancellationToken ct=default)
    {
        q=q?.Trim()??"";
        if(!ModelState.IsValid || invoiceNo?.Length>150 || customerName?.Length>150 || mobileNo?.Length>32 || q.Length>150 || page<1 || page>100000) return BadRequest();
        var query=FilterHistory(invoiceNo,customerName,mobileNo).Where(x=>!x.JobCardId.HasValue && (x.Number.StartsWith(q) ||
            (x.CustomerName!=null && x.CustomerName.StartsWith(q)) ||
            (x.CustomerMobile!=null && x.CustomerMobile.StartsWith(q))));
        var listQuery=query.OrderByDescending(x=>x.Number==(invoiceNo??q)).ThenByDescending(x=>x.Id);
        page=await Garage_spare_parts.Data.ListPaging.PrepareAsync(this,listQuery,page,ct);
        var rows=await listQuery.Skip((page-1)*10).Take(11).ToListAsync(ct);
        return PartialView("_PreviousInvoices",new SaleHistory(q,page,rows.Count>10,rows.Take(10).ToList(),null));
    }

    [HttpGet,ResponseCache(NoStore=true,Location=ResponseCacheLocation.None)]
    public async Task<IActionResult> PreviousInvoice(int id,CancellationToken ct)
    {
        if(!ModelState.IsValid || id<=0) return BadRequest();
        var detail=await LoadAsync(id,ct);
        if(detail==null || detail.Invoice.JobCardId.HasValue) return NotFound();
        return PartialView("_PreviousInvoice",detail);
    }

    [HttpGet]
    public async Task<IActionResult> CorrectInvoice(int id,CancellationToken ct)
    {
        var original=await ReturnData(id,ct);
        if(original is null)return NotFound();
        var invoice=original.Invoice;
        if(!invoice.CanCorrect)return Conflict(UiText.Pick("Invoice cannot be corrected. Check delivery, returns and paid invoice settings.","لا يمكن تصحيح الفاتورة. تحقق من التسليم والمرتجعات وإعدادات المدفوع."));
        var lines=await db.Database.SqlQuery<SaleLineInput>($"""
            SELECT l.ProductId,l.Quantity,l.Rate,l.Discount,l.TaxId
            FROM dbo.SalesLines l WHERE l.InvoiceId={id} AND l.ProductId IS NOT NULL
            """).ToListAsync(ct);
        if(lines.Count==0)return Conflict();
        var terminalId=await db.Database.SqlQuery<int>($"SELECT TerminalId AS Value FROM dbo.SalesInvoices WHERE Id={id} AND BranchId={BranchId}").SingleAsync(ct);
        var input=new SaleInput{Token=Guid.NewGuid(),CustomerId=invoice.CustomerId,TerminalId=terminalId,Lines=lines,CorrectsInvoiceId=id,OriginalNetTotal=invoice.NetTotal,OriginalPaid=invoice.Paid,OriginalRefunds=original.Tenders.ToList()};
        ViewData["CorrectionNumber"]=invoice.Number;
        return View("Create",await Editor(input,ct));
    }

    [HttpGet]
    public async Task<IActionResult> Create(CancellationToken ct,int? savedId=null,bool savedPrint=false,string? mode=null,bool savedA4=false,int? draftId=null)
    {
        if(!await SetPosMode(mode))return BadRequest();
        if(savedId is >0 && await Invoices().AnyAsync(x=>x.Id==savedId.Value && !x.JobCardId.HasValue,ct))
        {
            ViewData["SavedInvoiceId"]=savedId.Value;
            ViewData["SavedPrint"]=savedPrint && await access.CanAsync("Sales","Print");
            ViewData["SavedA4"]=savedA4 && ViewData["SavedPrint"] is true;
            if(mode!="barcode" && await access.CanAsync("Sales","View"))
            {
                var sources=await RetailBatterySources.ForInvoice(db,BranchId,savedId.Value)
                    .OrderBy(x=>x.LineId).Take(100).ToListAsync(ct);
                ViewData["RetailBatterySources"]=sources.Where(x=>x.Remaining>=1).ToList();
            }
        }
        var input=new SaleInput {Token=Guid.NewGuid()};
        if(string.IsNullOrEmpty(mode))
        {
            var drafts=CounterDrafts();
            ViewData["CounterDrafts"]=await drafts.OrderByDescending(x=>x.UpdatedUtc).Take(20).ToListAsync(ct);
            if(draftId is int requestedDraft)
            {
                var draft=await drafts.SingleOrDefaultAsync(x=>x.Id==requestedDraft,ct);
                if(draft==null)return NotFound();
                input=JsonSerializer.Deserialize<SaleInput>(draft.Payload)??throw new InvalidOperationException("Invalid saved draft.");
                if(input.OldBatteryReceived && string.IsNullOrWhiteSpace(input.OldBatteryBrandName) && input.OldBatteryBrandId is int legacyBrandId)
                    input.OldBatteryBrandName=await db.Lookups.AsNoTracking().Where(x=>x.Id==legacyBrandId && x.Kind==LookupKind.Brand)
                        .Select(x=>x.Name).SingleOrDefaultAsync(ct);
                // A multi-unit draft must be repriced explicitly before posting.
                if(input.OldBatteryReceived)
                {
                    if(input.OldBatteryQuantity!=1)input.OldBatteryUnitRate=null;
                    else input.OldBatteryUnitRate??=input.OldBatteryCredit;
                    input.OldBatteryQuantity=1;
                }
                input.DraftId=draft.Id;
                input.DraftVersion=Convert.ToBase64String(draft.RowVersion);
            }
        }
        else if(draftId.HasValue)return BadRequest();
        var editor=await Editor(input,ct);
        if(!editor.Terminals.Any(t=>t.Id==input.TerminalId))
        {
            var remembered=HttpContext.Session.GetInt32("PosTerminalId");
            input.TerminalId=editor.Terminals.FirstOrDefault(t=>t.Id==remembered)?.Id
                ??(editor.Terminals.Count==1?editor.Terminals[0].Id:0);
        }
        return View(editor);
    }
    [HttpGet]
    public async Task<IActionResult> CounterSetup(int? draftId,CancellationToken ct)
    {
        ViewData["DraftId"]=draftId;
        var settings=await access.SettingsAsync();
        var activeCodes=(await CounterLookups(settings?.Vat==true,ct))
            .Where(x=>x.Kind==LookupKind.PaymentType).Select(x=>x.Code).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var rules=await db.GeneralPreferences.AsNoTracking().Where(x=>x.BranchId==BranchId)
            .Select(x=>new{x.RequireCustomer,x.RequireCustomerMobile}).SingleOrDefaultAsync(ct);
        ViewData["WalkInAllowed"]=settings?.Customer!=true || (rules?.RequireCustomer!=true && rules?.RequireCustomerMobile!=true);
        ViewData["MissingCounterPayments"]=new[]{"CASH","KNET","WAMD","LINK"}.Where(code=>!activeCodes.Contains(code)).ToArray();
        return View(await ActiveTerminals(ct));
    }
    [HttpPost]
    public async Task<IActionResult> CounterSetup(int terminalId,int? draftId,CancellationToken ct)
    {
        if(!ModelState.IsValid || terminalId<=0 || !await db.PosTerminals.AsNoTracking().AnyAsync(t=>t.Id==terminalId && t.BranchId==BranchId && t.Active,ct))
        {
            TempData["CounterSetupError"]=UiText.Pick("Select an active counter for this branch.","اختر نقطة بيع نشطة لهذا الفرع.");
            return RedirectToAction(nameof(CounterSetup),new{draftId});
        }
        HttpContext.Session.SetInt32("PosTerminalId",terminalId);
        return RedirectToAction(nameof(Create),new{draftId});
    }
    private Task<List<PosTerminal>> ActiveTerminals(CancellationToken ct)=>db.PosTerminals.AsNoTracking()
        .Where(t=>t.BranchId==BranchId && t.Active).OrderBy(t=>t.Code).Take(100).ToListAsync(ct);

    [HttpPost]
    public async Task<IActionResult> Create(SaleInput input,bool print,CancellationToken ct,[FromQuery] string? mode=null,bool saveDraft=false)
    {
        if(!await SetPosMode(mode))return BadRequest();
        if(mode=="customer" && input.CustomerId is not >0) ModelState.AddModelError(nameof(input.CustomerId),UiText.Pick("Select a customer.","اختر العميل."));
        var ajax=Request.Headers["X-Pos-Submit"]=="1";
        var counter=string.IsNullOrEmpty(mode)&&!input.CorrectsInvoiceId.HasValue;
        if(!counter && input.Lines.Any(x=>x.ExtraUnits.Count>0))return BadRequest();
        if(print && !await access.CanAsync("Sales","Print")) return Forbid();
        if((saveDraft || input.DraftId.HasValue || input.OldBatteryReceived) && !counter) return BadRequest();
        var draftVersion=new byte[8];
        if(input.DraftId.HasValue && (input.DraftId<=0 || !Convert.TryFromBase64String(input.DraftVersion??"",draftVersion,out var versionLength) || versionLength!=8))
            return BadRequest();
        input.CounterName=input.CounterName?.Trim();
        input.CounterMobile=input.CounterMobile?.Trim();
        var hasContact=!string.IsNullOrEmpty(input.CounterName) || !string.IsNullOrEmpty(input.CounterMobile);
        if(hasContact && (!counter || (await access.SettingsAsync()) is not {Customer:true,Sales:true,SpareParts:true}))
            return Forbid();
        if(input.OldBatteryReceived)
        {
            const decimal maxExchangeCredit=999999999.999m;
            if(input.OldBatteryUnitRate is not decimal unitRate || unitRate<0 || unitRate>maxExchangeCredit ||
                unitRate!=decimal.Round(unitRate,3) || input.OldBatteryQuantity!=1)
                ModelState.AddModelError(nameof(input.OldBatteryUnitRate),UiText.Pick(
                    "Enter the exchange price for one old battery only.",
                    "أدخل قيمة الاستبدال لبطارية قديمة واحدة فقط."));
            else
                input.OldBatteryCredit=unitRate;
        }
        if(saveDraft)
        {
            ModelState.Remove(nameof(input.ConfirmedTotal));
            if(input.Token==Guid.Empty || input.Lines.Count is <1 or >100 || print)
                ModelState.AddModelError("",UiText.Pick("Add items before saving a draft.","أضف أصنافاً قبل حفظ المسودة."));
            if(!ModelState.IsValid) return await PosSaveFailure(input,ajax,ct);
            input.Payments.Clear(); // A draft never confirms or stores a tender.
            input.ConfirmedTotal=0;
            input.CounterCreditChoice=null;
            var payload=JsonSerializer.Serialize(input);
            if(payload.Length>131072) return BadRequest();
            try
            {
                var draftId=await ExecuteAsync("dbo.SaveCounterPosDraft",ct,
                    Param("@BranchId",SqlDbType.Int,BranchId),Param("@UserId",SqlDbType.Int,access.UserId!.Value),
                    Param("@Token",SqlDbType.UniqueIdentifier,input.Token),Param("@Payload",SqlDbType.NVarChar,payload,-1),
                    Param("@Id",SqlDbType.Int,input.DraftId),Param("@Version",SqlDbType.Binary,input.DraftId.HasValue?draftVersion:null,8));
                TempData["Message"]=UiText.Pick("Draft saved. No invoice or payment posted.","حفظت المسودة دون ترحيل فاتورة أو دفعة.");
                return ajax?Json(new{draftId,nextUrl=Url.Action(nameof(Create),new{draftId})}):RedirectToAction(nameof(Create),new{draftId});
            }
            catch(SqlException e) when(e.Number is 51712 or 2601 or 2627 or 1205 or 1222)
            {
                ModelState.AddModelError("",UiText.Pick("Draft changed or is already posted. Open it again from POS.","تغيرت المسودة أو رحلت بالفعل. افتحها مجدداً من نقطة البيع."));
                return await PosSaveFailure(input,ajax,ct);
            }
        }
        var serials=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach(var line in input.Lines)
        {
            line.BatterySerial=line.BatterySerial?.Trim();
            foreach(var unit in line.ExtraUnits)unit.BatterySerial=unit.BatterySerial?.Trim();
            if(line.ExtraUnits.All(u=>string.IsNullOrEmpty(u.BatterySerial) && (u.InstallationDate==null || u.InstallationDate==line.InstallationDate) && u.WarrantyMonths==null))
                line.ExtraUnits.Clear();
            if(line.ExtraUnits.Count>0 || !string.IsNullOrEmpty(line.BatterySerial))
            {
                if(line.ExtraUnits.Count+1!=line.Quantity || line.ExtraUnits.Count>=100 ||
                    line.ExtraUnits.Select(u=>u.BatterySerial).Prepend(line.BatterySerial)
                        .Any(s=>string.IsNullOrWhiteSpace(s) || !serials.Add(s)))
                {
                    ModelState.AddModelError("",UiText.Pick("Enter one distinct serial per battery (up to 100 per item).","أدخل رقماً تسلسلياً مختلفاً لكل بطارية (حتى 100 للصنف)."));
                    break;
                }
            }
        }
        input.OldBatteryBrandName=input.OldBatteryBrandName?.Trim();
        var exchangeModel=input.OldBatteryModel?.Trim();
        if(input.OldBatteryReceived && input.OldBatteryCapacityAh is int ah)
        {
            exchangeModel=$"{exchangeModel} {ah} Ah".Trim();
            if(exchangeModel.Length>80)
                ModelState.AddModelError("",UiText.Pick("Shorten the old battery model to fit the capacity.","اختصر طراز البطارية القديمة لإضافة السعة."));
        }
        if(input.OldBatteryReceived && (input.OldBatteryProductId is not >0 || string.IsNullOrEmpty(input.OldBatteryBrandName) || input.OldBatteryBrandName.Length>80 || !input.Lines.Any(l=>l.ProductId==input.OldBatteryProductId && l.Quantity>=1)))
            ModelState.AddModelError("",UiText.Pick("Select a battery line, enter the old battery brand (up to 80 characters), and check the exchange price.","حدد سطر البطارية، واكتب العلامة التجارية للبطارية القديمة (حتى ٨٠ حرفًا)، وتحقق من قيمة الاستبدال."));
        if(input.CorrectsInvoiceId.HasValue)
        {
            if(!await access.CanAsync("Sales","Approve") || !await access.CanAsync("Sales","Reverse") || !await access.CanAsync("Sales","View")) return Forbid();
            if(input.CorrectsInvoiceId<=0 || !input.CorrectionConfirmed || string.IsNullOrWhiteSpace(input.CorrectionReason) || input.CorrectionReason.Length>250 || input.OriginalNetTotal<=0 || input.OriginalPaid<0 || input.OriginalRefunds.Count>100 || input.OriginalRefunds.Any(r=>r.Amount<=0 || r.Amount!=decimal.Round(r.Amount,3) || r.PaymentTypeId<=0 || string.IsNullOrWhiteSpace(r.PaymentCode) || r.PaymentCode.Length>30) || input.OriginalRefunds.Sum(r=>r.Amount)!=input.OriginalPaid)
                ModelState.AddModelError("",UiText.Pick("Confirm the original refund and enter a correction reason.","أكد رد المبلغ الأصلي وأدخل سبب التصحيح."));
        }
        if(input.Token==Guid.Empty || input.Lines.Count is <1 or >100 || input.Payments.Count>100)
            ModelState.AddModelError("",UiText.Pick("Check invoice items and payment amounts.","تحقق من أصناف الفاتورة ومبالغ الدفع."));
        if(input.Payments.Any(x=>x.CashReceived is decimal received && (x.Amount<=0 || received<x.Amount || received!=decimal.Round(received,3))))
            ModelState.AddModelError("",UiText.Pick("Confirm the actual cash received again.","أكد النقد المستلم فعلياً مرة أخرى."));
        if(input.Lines.Any(x=>x.Rate<=0)) ModelState.AddModelError("",UiText.Pick("Selling price is not configured. Set a positive price in Product Master before selling.","سعر البيع غير محدد. حدد سعراً موجباً للصنف قبل البيع."));
        if(!ModelState.IsValid) return await PosSaveFailure(input,ajax,ct);
        var fractionalIds=input.Lines.Where(l=>l.Quantity!=decimal.Truncate(l.Quantity)).Select(l=>l.ProductId).Distinct().ToArray();
        if(fractionalIds.Length>0 && await (from p in db.Products.AsNoTracking()
            join u in db.Lookups.AsNoTracking() on p.UnitId equals u.Id
            where fractionalIds.Contains(p.Id) && u.Kind==LookupKind.Unit && u.Code.ToUpper()=="PCS"
            select p.Id).AnyAsync(ct))
        {
            ModelState.AddModelError("",UiText.Pick("Enter a whole quantity for PCS items.","أدخل كمية صحيحة للأصناف بالقطعة."));
            return await PosSaveFailure(input,ajax,ct);
        }
        if(counter && input.Payments.Sum(x=>x.Amount)<input.ConfirmedTotal)
        {
            var expected=input.Payments.Any(x=>x.Amount>0)?"partial":"credit";
            if(input.CounterCreditChoice!=expected || (input.CustomerId==null && !hasContact))
            {
                ModelState.AddModelError("",UiText.Pick("Select a customer and confirm Credit Sale or Partial payment.",
                    "اختر العميل وأكد البيع الآجل أو الدفع الجزئي."));
                return await PosSaveFailure(input,ajax,ct);
            }
        }
        var customerId=input.CustomerId;
        var mobile=input.CounterMobile;
        var name=input.CounterName;
        var creating=hasContact && customerId==null;
        if(counter && (await access.SettingsAsync()) is {Customer:true})
        {
            var rules=await db.GeneralPreferences.AsNoTracking().Where(x=>x.BranchId==BranchId)
                .Select(x=>new{x.RequireCustomer,x.RequireCustomerMobile}).SingleOrDefaultAsync(ct);
            if(customerId==null && !hasContact && (rules?.RequireCustomer==true || rules?.RequireCustomerMobile==true))
                ModelState.AddModelError("",UiText.Pick("Customer required.","العميل مطلوب."));
            if(creating && (string.IsNullOrWhiteSpace(name) ||
                (string.IsNullOrEmpty(mobile) ? rules?.RequireCustomerMobile==true : mobile.Length!=8 || mobile.Any(c=>c is < '0' or > '9'))))
                ModelState.AddModelError("",UiText.Pick("Enter a customer name and check the eight-digit mobile.","أدخل اسم العميل وتحقق من رقم الجوال المكون من ٨ أرقام."));
            if(!ModelState.IsValid)return await PosSaveFailure(input,ajax,ct);
        }
        try
        {
            await using var contactTx=hasContact ? await db.Database.BeginTransactionAsync(ct) : null;
            if(creating)
            {
                if(!await access.CanAsync("Customers","Add") || !await access.CanAsync("Sales","View") ||
                   !await access.CanAsync("Sales","Add") || !await access.CanAsync("Sales","Post"))return Forbid();
                if(!await MasterDuplicateRules.LockAsync(db,"Customers",ct))
                    ModelState.AddModelError("",UiText.Pick("Customer records are busy. Retry.","سجلات العملاء مشغولة. أعد المحاولة."));
                else if(!string.IsNullOrEmpty(mobile) &&
                        await MasterDuplicateRules.Customers(db.Customers.AsNoTracking(),0,mobile).AnyAsync(ct))
                    ModelState.AddModelError("",UiText.Pick("Mobile exists. Select the matching customer.","رقم الجوال مسجل. اختر العميل المطابق."));
                if(!ModelState.IsValid)return await PosSaveFailure(input,ajax,ct);
                var added=new Customer {Code=await MasterCodes.NextCustomerAsync(db,ct),Name=name!,
                    ArabicName=MasterCodes.Arabic(name!,null),Mobile=string.IsNullOrEmpty(mobile)?null:mobile,Active=true};
                db.Customers.Add(added);
                await db.SaveChangesAsync(ct);
                customerId=added.Id;
            }
            else if(hasContact)
            {
                var match=await db.Customers.AsNoTracking().Where(x=>x.Active && x.Id==customerId)
                    .Select(x=>new{x.Name,x.ArabicName,x.Mobile}).SingleOrDefaultAsync(ct);
                if(match==null || (match.Mobile??"").Trim()!=(mobile??"") ||
                   (match.Name.Trim()!=name && match.ArabicName?.Trim()!=name))
                {
                    ModelState.AddModelError("",UiText.Pick("Customer changed. Select again.","تغيرت بيانات العميل. أعد الاختيار."));
                    return await PosSaveFailure(input,ajax,ct);
                }
            }
            var id=await ExecuteAsync("dbo.PostSalesInvoice",ct,
                Param("@BranchId",SqlDbType.Int,BranchId),Param("@UserId",SqlDbType.Int,access.UserId!.Value),
                Param("@TerminalId",SqlDbType.Int,input.TerminalId),Param("@CustomerId",SqlDbType.Int,customerId),
                Param("@Token",SqlDbType.UniqueIdentifier,input.Token),
                Param("@Lines",SqlDbType.NVarChar,JsonSerializer.Serialize(input.Lines),-1),
                Param("@Payments",SqlDbType.NVarChar,JsonSerializer.Serialize(input.Payments.Where(x=>x.Amount!=0)),-1),
                Amount("@ConfirmedTotal",input.ConfirmedTotal),Param("@CorrectsInvoiceId",SqlDbType.Int,input.CorrectsInvoiceId),
                Param("@CorrectionReturnToken",SqlDbType.UniqueIdentifier,input.CorrectsInvoiceId.HasValue?(Guid?)Guid.NewGuid():null),
                Param("@CorrectionReason",SqlDbType.NVarChar,input.CorrectionReason?.Trim(),250),Amount("@OriginalNetTotal",input.OriginalNetTotal),Amount("@OriginalPaid",input.OriginalPaid),Param("@CorrectionConfirmed",SqlDbType.Bit,input.CorrectionConfirmed),Param("@CorrectionRefunds",SqlDbType.NVarChar,input.CorrectsInvoiceId.HasValue?JsonSerializer.Serialize(input.OriginalRefunds):null,-1),
                Param("@Counter",SqlDbType.Bit,counter),Param("@DraftId",SqlDbType.Int,input.DraftId),
                Param("@DraftVersion",SqlDbType.Binary,input.DraftId.HasValue?draftVersion:null,8),
                Param("@CoreCount",SqlDbType.Int,1),
                Param("@ExchangeProductId",SqlDbType.Int,input.OldBatteryReceived?input.OldBatteryProductId:null),
                Param("@ExchangeBrandName",SqlDbType.NVarChar,input.OldBatteryReceived?input.OldBatteryBrandName:null,80),
                Param("@ExchangeModel",SqlDbType.NVarChar,input.OldBatteryReceived?exchangeModel:null,80),
                new SqlParameter("@ExchangeCredit",SqlDbType.Decimal){Precision=28,Scale=9,Value=input.OldBatteryReceived?(object)input.OldBatteryCredit:DBNull.Value});
            if(contactTx!=null)await contactTx.CommitAsync(ct);
            HttpContext.Session.SetInt32("PosTerminalId",input.TerminalId);
            if(print || !counter) TempData["NewInvoicePrint"]=id;
            var requestA4=print && mode!="barcode" && !input.CorrectsInvoiceId.HasValue;
            if(ajax) return Json(new {id,invoiceUrl=Url.Action(nameof(Details),new {id,print,a4=requestA4}),
                nextUrl=Url.Action(nameof(Create),new {savedId=id,savedPrint=print,mode,savedA4=requestA4})});
            return RedirectToAction(nameof(Details),new {id,print,a4=requestA4});
        }
        catch(DbUpdateException) when(creating)
        {
            ModelState.AddModelError("",UiText.Pick("Customer could not be saved. Check the mobile and retry.","تعذر حفظ العميل. تحقق من الجوال وأعد المحاولة."));
            return await PosSaveFailure(input,ajax,ct);
        }
        catch(SqlException ex) when(ex.Number is >=51700 and <=51712 or >=51900 and <=51910 or >=51000 and <=51012 or 1205 or 1222 or 2601 or 2627 or 8115)
        {
            ModelState.AddModelError("",ex.Number switch {
                51906 or 51907=>UiText.Pick("Original invoice changed, is delivered, is already returned, or paid correction is disabled. Nothing was posted.","تغيرت الفاتورة الأصلية أو تم تسليمها أو إرجاعها أو التصحيح المدفوع غير مفعل. لم يتم الترحيل."),
                51910=>UiText.Pick("Warranty or linked transaction blocks correction. Nothing was posted.","يمنع الضمان أو مستند مرتبط التصحيح. لم يتم الترحيل."),
                51705=>UiText.Pick("Invoice already posted. Check history.","تم ترحيل الفاتورة. راجع السجل."),
                51707 or 51709=>UiText.Pick("Price or total changed. Refresh the product and verify payment.","تغير السعر أو الإجمالي. حدث الصنف وتحقق من الدفع."),
                51706=>UiText.Pick("Select an active customer with the required name and eight-digit mobile.","اختر عميلاً نشطاً بالاسم والجوال المطلوب من ٨ أرقام."),
                51710=>UiText.Pick("Check payment amounts and credit/split settings.","تحقق من مبالغ الدفع وإعدادات الآجل والدفع المجزأ."),
                51712=>UiText.Pick("Check the battery details, exchange amount or draft status. Nothing was posted.","تحقق من بيانات البطارية ومبلغ الاستبدال أو حالة المسودة. لم يرحل شيء."),
                51010=>UiText.Pick("Insufficient stock.","المخزون غير كاف."),
                51704 or 51004=>UiText.Pick("Check sales permission, branch and terminal.","تحقق من صلاحية البيع والفرع والجهاز."),
                51711 or 51011=>UiText.Pick("Configure document numbering.","اضبط ترقيم المستندات."),
                1205 or 1222 or 51702 or 51002=>UiText.Pick("System busy. Check history before retrying.","النظام مشغول. تحقق من السجل قبل المحاولة."),
                _=>UiText.Pick("Invoice was not posted. Check items, settings and amounts.","لم ترحل الفاتورة. تحقق من الأصناف والإعدادات والمبالغ.")
            });
            return await PosSaveFailure(input,ajax,ct);
        }
    }
    private IQueryable<PosDraftRow> CounterDrafts() => db.Database.SqlQuery<PosDraftRow>($"""
        SELECT d.Id,d.Payload,d.RowVersion,d.UpdatedUtc
        FROM dbo.SalesDrafts d
        WHERE d.BranchId={BranchId} AND d.UserId={access.UserId!.Value}
          AND NOT EXISTS (SELECT 1 FROM dbo.SalesInvoices i WHERE i.RequestToken=d.RequestToken)
        """);

    private async Task<IActionResult> PosSaveFailure(SaleInput input,bool ajax,CancellationToken ct)
    {
        if(ajax) return BadRequest(new {errors=ModelState.Values.SelectMany(v=>v.Errors)
            .Select(e=>string.IsNullOrWhiteSpace(e.ErrorMessage)?UiText.Pick("Check invoice fields and amounts.","تحقق من حقول الفاتورة والمبالغ."):e.ErrorMessage).Distinct().ToArray()});
        return View("Create",await Editor(input,ct));
    }
    [HttpGet]
    public async Task<IActionResult> JobInvoice(int id,CancellationToken ct)
    {
        if(!ModelState.IsValid || id<=0)return BadRequest();
        var existing=await Invoices().SingleOrDefaultAsync(x=>x.JobCardId==id,ct);
        if(existing!=null)return RedirectToAction(nameof(Details),new{id=existing.Id});
        var job=await db.Database.SqlQuery<JobInvoiceHeader>($"""
            SELECT j.Id,j.CustomerId,j.Number,c.Name Customer,COALESCE(v.Number,N'') Vehicle,j.Status,j.RowVersion
            FROM dbo.JobCards j JOIN dbo.Customers c ON c.Id=j.CustomerId LEFT JOIN dbo.Vehicles v ON v.Id=j.VehicleId
            WHERE j.Id={id} AND j.BranchId={BranchId}
            """).SingleOrDefaultAsync(ct);
        if(job is null)return NotFound();
        if(job.Status!=10){TempData["JobError"]=UiText.Pick("Complete and pass quality check before billing.","أكمل العمل واجتز فحص الجودة قبل الفوترة.");return RedirectToAction("Details","JobCards",new{id});}
        var lines=await db.Database.SqlQuery<JobEstimateLine>($"SELECT Id,ServiceId,ProductId,Description,Quantity,ServiceRate,LabourRate,Discount,NetAmount,TaxAmount FROM dbo.JobEstimateLines WHERE JobCardId={id}").OrderBy(x=>x.Id).Take(101).ToListAsync(ct);
        if(lines.Count is <1 or >100)return BadRequest(UiText.Pick("Approved estimate must have 1–100 lines.","يجب أن يحتوي التقدير المعتمد على ١–١٠٠ بند."));
        var terminals=await db.PosTerminals.AsNoTracking().Where(x=>x.BranchId==BranchId && x.Active).OrderBy(x=>x.Code).Take(100).ToListAsync(ct);
        var tenders=await PaymentTypes(ct);
        var settings=(await access.SettingsAsync())!;
        var advances=new List<JobInvoiceAdvance>();
        if(await access.CanAsync("CustomerAccounts","View") && await access.CanAsync("CustomerAccounts","Post"))
            advances=await db.Database.SqlQuery<JobInvoiceAdvance>($"""
                SELECT e.Id,e.PostedUtc,CONVERT(decimal(18,3),-e.Amount-CONVERT(decimal(28,3),COALESCE(a.Amount,0))) Available
                FROM dbo.PartyAccountEntries e OUTER APPLY(SELECT SUM(CONVERT(decimal(28,3),Amount)) Amount FROM dbo.AdvanceAllocations WHERE AdvanceId=e.Id) a
                WHERE e.BranchId={BranchId} AND e.CustomerId={job.CustomerId} AND e.Kind=3 AND e.OriginalId IS NULL
                AND NOT EXISTS(SELECT 1 FROM dbo.PartyAccountEntries r WHERE r.OriginalId=e.Id)
                AND -e.Amount>COALESCE(a.Amount,0)
                """).OrderByDescending(x=>x.Id).Take(100).ToListAsync(ct);
        Response.Headers.CacheControl="no-store";
        return View(new JobInvoiceEditor(job,lines,terminals,tenders,advances,settings.CreditSales,settings.SplitPayment));
    }
    [HttpPost,ValidateAntiForgeryToken]
    public async Task<IActionResult> JobInvoice(JobInvoiceInput input,CancellationToken ct)
    {
        if(!ModelState.IsValid || !input.Confirmed || input.Version is not {Length:8} || input.Token==Guid.Empty || input.Payments.Count>100 ||
           input.Payments.Any(x=>x.Amount<0 || x.Amount!=decimal.Round(x.Amount,3)) ||
           (input.AdvanceId.HasValue!=(input.AdvanceAmount>0)) || input.AdvanceAmount!=decimal.Round(input.AdvanceAmount,3))return BadRequest();
        try
        {
            var id=await ExecuteAsync("dbo.PostSalesInvoice",ct,Param("@BranchId",SqlDbType.Int,BranchId),
                Param("@UserId",SqlDbType.Int,access.UserId!.Value),Param("@TerminalId",SqlDbType.Int,input.TerminalId),
                Param("@Token",SqlDbType.UniqueIdentifier,input.Token),Param("@Lines",SqlDbType.NVarChar,"[]",-1),
                Param("@Payments",SqlDbType.NVarChar,JsonSerializer.Serialize(input.Payments.Where(p=>p.Amount>0)),-1),
                Amount("@ConfirmedTotal",input.ConfirmedTotal),Param("@JobId",SqlDbType.Int,input.JobId),
                Param("@JobVersion",SqlDbType.Binary,input.Version,8),Param("@AdvanceId",SqlDbType.Int,input.AdvanceId),
                Amount("@AdvanceAmount",input.AdvanceAmount));
            HttpContext.Session.SetInt32("PosTerminalId",input.TerminalId);
            TempData["NewInvoicePrint"]=id;
            return RedirectToAction(nameof(Details),new{id});
        }
        catch(SqlException e) when(e.Number is >=51700 and <=51712 or 1205 or 1222 or 2601 or 2627 or 8115)
        {
            TempData["SalesError"]=UiText.Pick("Invoice not posted. Reload the job and verify approved lines, issued parts, customer, payment and advance amounts.","لم ترحل الفاتورة. أعد تحميل العمل وتحقق من البنود المعتمدة والقطع المصروفة والعميل والدفع والسلفة.");
            return RedirectToAction(nameof(JobInvoice),new{id=input.JobId});
        }
    }
    [HttpGet,ResponseCache(NoStore=true,Location=ResponseCacheLocation.None)]
    public async Task<IActionResult> Catalog(string? q,int page,[FromServices] Microsoft.AspNetCore.Hosting.IWebHostEnvironment env,CancellationToken ct,int? brandId=null,int? categoryId=null)
    {
        q=q?.Trim()??"";
        if(!ModelState.IsValid || q.Length>150 || page<1 || page>10000 || brandId is <=0 || categoryId is <=0) return BadRequest();
        const int size=30;
        var terms=PosProductSearch.Terms(q);
        if(terms.Length>PosProductSearch.MaxTerms) return BadRequest();
        var query=PosProductSearch.Items(db,q,terms,UiText.Arabic,brandId,categoryId);
        var count=await query.CountAsync(ct);
        var last=Math.Max(1,(int)(((long)count+size-1)/size));
        page=Math.Min(page,last);
        var rows=await PosProductSearch.Order(query,q,terms).Skip((page-1)*size).Take(size+1).ToListAsync(ct);
        var inventory=(await access.SettingsAsync())!.Inventory;
        var balances=inventory?await AvailableStock(rows.Take(size).Select(x=>x.Id).ToArray(),ct):new Dictionary<int,decimal>();
        return Json(new {Page=page,LastPage=last,HasMore=page<last,Items=rows.Take(size).Select(x=>new {
            x.Id,x.Code,x.Barcode,x.Name,x.Unit,x.Brand,PartNumber=x.Name,x.OemNumber,Rate=x.Rate.ToString("0.000",System.Globalization.CultureInfo.InvariantCulture),
            Available=inventory?QtyText(balances.GetValueOrDefault(x.Id)):null,
            Image=Url.Content(ProductImages.Resolve(env.WebRootPath,x.Id,x.ImageUrl))
        })});
    }

    [HttpGet,ResponseCache(NoStore=true,Location=ResponseCacheLocation.None)]
    public async Task<IActionResult> Item(int? id,string? barcode,CancellationToken ct,[FromServices] Microsoft.AspNetCore.Hosting.IWebHostEnvironment env,string? ids=null)
    {
        if(!ModelState.IsValid)return BadRequest();
        var batch=ids!=null;
        var requested=new HashSet<int>();
        if(batch)
        {
            if(id.HasValue || barcode!=null || ids!.Length>1100)return BadRequest();
            var parts=ids.Split(',');
            if(parts.Length>100)return BadRequest();
            foreach(var part in parts)
            {
                if(!int.TryParse(part,out var key) || key<=0)return BadRequest();
                requested.Add(key);
            }
        }
        else if(id.HasValue==!string.IsNullOrWhiteSpace(barcode))return BadRequest();
        var settings=await access.SettingsAsync();
        if(barcode!=null && (settings?.BarcodeScanning!=true || barcode.Length>64)) return Forbid();
        var arabic=UiText.Arabic;
        var terms=db.Database.SqlQueryRaw<CounterProductTerms>(
            "SELECT Id,CONVERT(int,WarrantyDays) WarrantyDays FROM dbo.Products");
        var products=db.Products.AsNoTracking();
        var keys=requested.ToArray();
        products=batch ? products.Where(p=>keys.Contains(p.Id)) :
            id.HasValue ? products.Where(p=>p.Id==id) : products.Where(p=>p.Barcode==barcode);
        var query=from p in products
                  join term in terms on p.Id equals term.Id
                  join unit in db.Lookups.AsNoTracking() on p.UnitId equals unit.Id
                  where p.Active && unit.Active && unit.Kind==LookupKind.Unit
                  select new {p.Id,Text=p.Code+" - "+(arabic && p.ArabicName!=null && p.ArabicName!=""?p.ArabicName:p.Name)+" ("+unit.Code+")",
                    Rate=p.SellingPrice,Unit=unit.Code,p.Barcode,p.ImageUrl,term.WarrantyDays};
        var rows=await query.Take(batch?100:2).ToListAsync(ct);
        if(!batch && rows.Count!=1)return NotFound();
        var balances=settings?.Inventory==true && rows.Count>0
            ?await AvailableStock(rows.Select(x=>x.Id).ToArray(),ct):null;
        var result=rows.Select(item=>new {
            item.Id,item.Text,item.Unit,item.Barcode,WarrantyDays=settings?.Warranty==true?item.WarrantyDays:null,
            Image=Url.Content(ProductImages.Resolve(env.WebRootPath,item.Id,item.ImageUrl)),
            Rate=item.Rate.ToString("0.000",System.Globalization.CultureInfo.InvariantCulture),
            Available=balances==null?null:QtyText(balances.GetValueOrDefault(item.Id))
        }).ToArray();
        return batch?Json(result):Json(result[0]);
    }
    [HttpGet]
    public async Task<IActionResult> Details(int id,bool print=false,CancellationToken ct=default,bool a4=false)
    {
        var model=await LoadAsync(id,ct);
        if(model==null) return NotFound();
        if(print && !await access.CanAsync("Sales","Print")) return Forbid();
        var fresh=TempData["NewInvoicePrint"] is int postedId && postedId==id;
        ViewData["PrintRequested"]=print;
        ViewData["Returns"]=await db.Database.SqlQuery<PostedReturn>($"SELECT r.Id,r.Number,i.Number InvoiceNumber,i.CustomerName,r.Note,r.PostedUtc FROM dbo.SalesReturns r JOIN dbo.SalesInvoices i ON i.Id=r.InvoiceId WHERE r.InvoiceId={id} AND r.BranchId={BranchId}").OrderByDescending(x=>x.Id).ToListAsync(ct);
        if(await access.CanAsync("Sales","Print"))
        {
            var profiles=await Profiles(ct);
            var terminal=await db.PosTerminals.AsNoTracking().SingleOrDefaultAsync(x=>x.BranchId==BranchId && x.Code==model.Invoice.Terminal && x.Active,ct);
            var configured=profiles.FirstOrDefault(p=>p.Id==terminal?.InvoiceProfileId);
            var a4Profile=profiles.FirstOrDefault(p=>p.Id==terminal?.A4ProfileId && p.Kind==PrintKind.A4)
                ??profiles.FirstOrDefault(p=>p.Kind==PrintKind.A4)
                ??(!model.Invoice.JobCardId.HasValue?DefaultA4PdfProfile():null);
            if(a4Profile?.Id==0) profiles.Add(a4Profile);
            var receipt=profiles.FirstOrDefault(p=>p.Id==terminal?.ReceiptProfileId && (p.Kind==PrintKind.Thermal58 || p.Kind==PrintKind.Thermal80))
                ??profiles.FirstOrDefault(p=>p.Kind==PrintKind.Thermal58 || p.Kind==PrintKind.Thermal80);
            var explicitA4=print && a4;
            var chosen=explicitA4?a4Profile:configured??(terminal?.PreferReceipt==true?receipt??a4Profile:a4Profile??receipt);
            ViewData["MissingRequestedA4"]=explicitA4 && a4Profile is null;
            ViewData["InvoiceProfiles"]=profiles;
            ViewData["DefaultProfileId"]=chosen?.Id??0;
            ViewData["A4PrintProfile"]=a4Profile;
            ViewData["ReceiptPrintProfile"]=receipt;
            ViewData["DefaultLandscape"]=terminal?.A4Landscape==true;
            // Save & print explicitly requests a preview. Automatic preview on ordinary Save
            // still obeys workstation AutoPrint / AskBeforePrint settings.
            ViewData["AutoPrepare"]=fresh && chosen!=null &&
                (print || (terminal?.AutoPrint==true && terminal.AskBeforePrint==false && configured!=null));
        }
        return View(model);
    }
    [HttpPost]
    public async Task<IActionResult> Print(int id,int? profileId,bool landscape=false,CancellationToken ct=default)
    {
        if(!await access.CanAsync("Sales","Print")) return Forbid();
        if(!ModelState.IsValid || profileId is null or <0) return BadRequest();
        var model=await LoadAsync(id,ct);
        if(model==null) return NotFound();
        var profile=profileId==0 && !model.Invoice.JobCardId.HasValue
            ?DefaultA4PdfProfile()
            :await db.PrintProfiles.AsNoTracking().SingleOrDefaultAsync(x=>x.Id==profileId && x.BranchId==BranchId && x.Active && x.Kind!=PrintKind.Barcode,ct);
        if(profile==null || !Enum.IsDefined(profile.Kind) || (landscape && profile.Kind!=PrintKind.A4))
        {
            TempData["SalesError"]=UiText.Pick("Print profile unavailable or incompatible. Select an active profile and retry from this invoice.","ملف الطباعة غير متاح أو غير متوافق. اختر ملفاً نشطاً وأعد المحاولة من الفاتورة نفسها.");
            return RedirectToAction(nameof(Details),new{id});
        }
        var branchId = BranchId;
        var header = await db.Branches.AsNoTracking().Where(b => b.Id == branchId)
            .Select(b => new {
                Branch = b,
                Address = db.Customers.Where(c => c.Id == model.Invoice.CustomerId).Select(c => c.Address).FirstOrDefault()
            }).SingleAsync(ct);
        var printedBy=User.Identity?.Name??"";
        byte[] pdf;
        var preferences=await db.GeneralPreferences.AsNoTracking().SingleOrDefaultAsync(x=>x.BranchId==BranchId,ct)??new GeneralPreferences();
        try { pdf=InvoicePdfCopies.Repeat(SalesInvoicePdf.Render(model,header.Branch,profile.Kind,landscape,printedBy,preferences,header.Address),profile.Copies); }
        catch(Exception e) when(e is not OperationCanceledException)
        {
            logger.LogError(e,"Invoice PDF preparation failed for invoice {InvoiceId}",id);
            TempData["SalesError"]=UiText.Pick("PDF preparation failed. Retry from the original invoice; do not create another sale.","تعذر تجهيز PDF. أعد المحاولة من الفاتورة الأصلية ولا تنشئ بيعاً جديداً.");
            return RedirectToAction(nameof(Details),new {id});
        }
        db.AccessAudits.Add(new AccessAudit { ActorId=access.UserId,TargetId=id,TargetType="SalesInvoice",
            Action="Invoice PDF prepared",Details=JsonSerializer.Serialize(new {BranchId,profile.Code,profile.Kind,profile.DeviceName,profile.Copies,Landscape=landscape}),ChangedUtc=DateTime.UtcNow });
        await db.SaveChangesAsync(ct);
        Response.Headers.CacheControl="no-store";
        return File(pdf,"application/pdf");
    }
    // Built-in saved-invoice PDF, not a printer record and never written to settings.
    private static PrintProfile DefaultA4PdfProfile()=>new(){Code="A4-PDF",Name="A4 PDF",Kind=PrintKind.A4,Copies=1};

    private Task<List<PrintProfile>> Profiles(CancellationToken ct)=>db.PrintProfiles.AsNoTracking()
        .Where(x=>x.BranchId==BranchId && x.Active && x.Kind!=PrintKind.Barcode)
        .OrderBy(x=>x.Kind).ThenBy(x=>x.Code).Take(100).ToListAsync(ct);

    [HttpGet,ResponseCache(NoStore=true,Location=ResponseCacheLocation.None)]
    public async Task<IActionResult> PosCustomerAccount(int customerId,CancellationToken ct)
    {
        if(!ModelState.IsValid || customerId<=0)return BadRequest();
        if((await access.SettingsAsync()) is not {SpareParts:true,Sales:true,Customer:true} || !await access.CanAsync("Sales","Add") || !await access.CanAsync("Sales","Post") || !await access.CanAsync("CustomerAccounts","View"))return Forbid();
        if(!await db.Customers.AsNoTracking().AnyAsync(x=>x.Id==customerId && x.Active,ct))return NotFound();
        // Same branch-scoped outstanding invoices calculation as Accounts, not a payment or new transaction.
        var outstanding=await Invoices().Where(x=>x.CustomerId==customerId && x.Total-x.ReturnedAmount>x.Paid).SumAsync(x=>x.Total-x.ReturnedAmount-x.Paid,ct);
        return Json(new {customerId,outstanding=outstanding.ToString("0.000",System.Globalization.CultureInfo.InvariantCulture)});
    }
    [HttpGet]
    public async Task<IActionResult> Accounts(int? customerId,int page=1,CancellationToken ct=default)
    {
        if(!ModelState.IsValid || customerId is <=0) return BadRequest();
        page=Math.Clamp(page,1,100000);
        var query=Invoices().Where(x=>x.CustomerId!=null && x.Total-x.ReturnedAmount>x.Paid);
        if(customerId.HasValue) query=query.Where(x=>x.CustomerId==customerId);
        var outstanding=await query.SumAsync(x=>x.Total-x.ReturnedAmount-x.Paid,ct);
        var listQuery=query.OrderByDescending(x=>x.Id);
        page=await Garage_spare_parts.Data.ListPaging.PrepareAsync(this,listQuery,page,ct);
        var rows=await listQuery.Skip((page-1)*10).Take(11).ToListAsync(ct);
        return View(new SaleAccountsPage(customerId,page,rows.Count>10,outstanding,rows.Take(10).ToList()));
    }
    [HttpGet]
    public async Task<IActionResult> Ledger(int? customerId,int page=1,CancellationToken ct=default)
    {
        if(!ModelState.IsValid || customerId is <=0) return BadRequest();
        page=Math.Clamp(page,1,100000);
        var reverse=await access.CanAsync("CustomerAccounts","Reverse") && await access.CanAsync("CustomerAccounts","Post");
        if(customerId==null) return View(new CustomerLedgerPage(null,1,false,[],reverse));
        var listQuery=CustomerLedgerRows(customerId.Value).OrderByDescending(x=>x.PostedUtc).ThenByDescending(x=>x.EntryKind).ThenByDescending(x=>x.Id)
            ;
        page=await Garage_spare_parts.Data.ListPaging.PrepareAsync(this,listQuery,page,ct);
        var rows=await listQuery.Skip((page-1)*10).Take(11).ToListAsync(ct);
        return View(new CustomerLedgerPage(customerId,page,rows.Count>10,rows.Take(10).ToList(),reverse));
    }
    private IQueryable<CustomerLedgerRow> CustomerLedgerRows(int customerId) =>
        db.Database.SqlQuery<CustomerLedgerRow>($"""
            SELECT e.Id,e.InvoiceId,e.EntryKind,e.Number,e.InvoiceNumber,e.PaymentCode,e.Reference,e.PostedUtc,e.Debit,e.Credit,e.Reversible,e.HasReceiptNumber,
                CONVERT(decimal(28,3),SUM(CONVERT(decimal(28,3),e.Debit)-CONVERT(decimal(28,3),e.Credit))
                OVER(ORDER BY e.PostedUtc,e.EntryKind,e.Id ROWS UNBOUNDED PRECEDING)) Balance
            FROM (
                SELECT i.Id,i.Id InvoiceId,1 EntryKind,i.Number,i.Number InvoiceNumber,
                    CAST(NULL AS nvarchar(30)) PaymentCode,CAST(NULL AS nvarchar(250)) Reference,i.PostedUtc,
                    CONVERT(decimal(18,3),SUM(CONVERT(decimal(28,3),l.NetAmount+l.TaxAmount))) Debit,
                    CONVERT(decimal(18,3),0) Credit,CONVERT(bit,0) Reversible,CONVERT(bit,0) HasReceiptNumber
                FROM dbo.SalesInvoices i JOIN dbo.SalesLines l ON l.InvoiceId=i.Id
                WHERE i.BranchId={BranchId} AND i.CustomerId={customerId} GROUP BY i.Id,i.Number,i.PostedUtc
                UNION ALL
                SELECT p.Id,i.Id,CASE WHEN p.ReturnId IS NOT NULL THEN 5 WHEN p.OriginalId IS NOT NULL THEN 3 ELSE 2 END,
                    COALESCE(p.ReceiptNumber,r.Number,i.Number),i.Number,p.PaymentCode,p.Reference,p.PostedUtc,
                    CASE WHEN p.ReturnId IS NOT NULL OR p.OriginalId IS NOT NULL THEN p.Amount ELSE CONVERT(decimal(18,3),0) END,
                    CASE WHEN p.ReturnId IS NULL AND p.OriginalId IS NULL THEN p.Amount ELSE CONVERT(decimal(18,3),0) END,
                    CONVERT(bit,CASE WHEN p.ReturnId IS NULL AND p.OriginalId IS NULL AND NOT EXISTS(SELECT 1 FROM dbo.SalesPayments v WHERE v.OriginalId=p.Id)
                      AND NOT EXISTS(SELECT 1 FROM dbo.SalesReturns v WHERE v.InvoiceId=i.Id) THEN 1 ELSE 0 END),CONVERT(bit,CASE WHEN p.ReceiptNumber IS NOT NULL AND p.ReturnId IS NULL THEN 1 ELSE 0 END)
                FROM dbo.SalesPayments p JOIN dbo.SalesInvoices i ON i.Id=p.InvoiceId LEFT JOIN dbo.SalesReturns r ON r.Id=p.ReturnId
                WHERE i.BranchId={BranchId} AND i.CustomerId={customerId}
                UNION ALL
                SELECT r.Id,i.Id,4,r.Number,i.Number,CAST(NULL AS nvarchar(30)),r.Note,r.PostedUtc,
                    CONVERT(decimal(18,3),0),CONVERT(decimal(18,3),SUM(CONVERT(decimal(28,3),l.NetAmount+l.TaxAmount))),CONVERT(bit,0),CONVERT(bit,0)
                FROM dbo.SalesReturns r JOIN dbo.SalesInvoices i ON i.Id=r.InvoiceId JOIN dbo.SalesReturnLines l ON l.ReturnId=r.Id
                WHERE i.BranchId={BranchId} AND i.CustomerId={customerId} GROUP BY r.Id,i.Id,r.Number,i.Number,r.Note,r.PostedUtc
                UNION ALL
                SELECT e.Id,0,CASE WHEN e.Kind=1 THEN 6 WHEN e.Kind=2 THEN 7 WHEN e.Kind=4 THEN CASE WHEN e.OriginalId IS NULL THEN 10 ELSE 11 END WHEN e.OriginalId IS NULL THEN 8 ELSE 9 END,
                  CONCAT(N'AE-',e.Id),N'',e.PaymentCode,e.Note,e.PostedUtc,
                  CASE WHEN e.Amount>0 THEN e.Amount ELSE CONVERT(decimal(18,3),0) END,
                  CASE WHEN e.Amount<0 THEN -e.Amount ELSE CONVERT(decimal(18,3),0) END,CONVERT(bit,0),CONVERT(bit,0)
                FROM dbo.PartyAccountEntries e WHERE e.BranchId={BranchId} AND e.CustomerId={customerId}
            ) e
            """);

    [HttpGet]
    public async Task<IActionResult> Statement(int? customerId,DateOnly? from,DateOnly? to,string mode="all",bool pdf=false,CancellationToken ct=default)
    {
        var today=DateOnly.FromDateTime(DateTime.UtcNow.AddHours(3));
        var first=from??new DateOnly(today.Year,today.Month,1);
        var last=to??today;
        if(!ModelState.IsValid || customerId is <=0 || mode is not ("all" or "payments" or "refunds") ||
            first.Year<1900 || last>today || last<first || last.DayNumber-first.DayNumber>365) return BadRequest();
        if(pdf && (!await access.CanAsync("CustomerAccounts","Print") || !await access.CanAsync("Reports","Print"))) return Forbid();
        var model=new CustomerStatementPage(customerId,first,last,mode,null,0m,[],false);
        if(customerId.HasValue)
        {
            var begin=first.ToDateTime(TimeOnly.MinValue).AddHours(-3);
            var end=last.AddDays(1).ToDateTime(TimeOnly.MinValue).AddHours(-3);
            await using var read=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct);
            var customer=await db.Customers.AsNoTracking().Where(x=>x.Id==customerId.Value)
                .Select(x=>x.Code+" — "+x.Name).SingleOrDefaultAsync(ct);
            if(customer is null) return NotFound();
            var entries=CustomerLedgerRows(customerId.Value);
            var opening=await entries.Where(x=>x.PostedUtc<begin).OrderByDescending(x=>x.PostedUtc)
                .ThenByDescending(x=>x.EntryKind).ThenByDescending(x=>x.Id).Select(x=>(decimal?)x.Balance).FirstOrDefaultAsync(ct)??0m;
            var period=entries.Where(x=>x.PostedUtc>=begin && x.PostedUtc<end);
            if(mode=="payments") period=period.Where(x=>x.EntryKind==2 || x.EntryKind==3 || x.EntryKind==8 || x.EntryKind==9 || x.EntryKind==10 || x.EntryKind==11);
            if(mode=="refunds") period=period.Where(x=>x.EntryKind==5);
            var rows=await period.OrderBy(x=>x.PostedUtc).ThenBy(x=>x.EntryKind).ThenBy(x=>x.Id).Take(1001).ToListAsync(ct);
            await read.CommitAsync(ct);
            model=new(customerId,first,last,mode,customer,opening,rows.Count>1000?Array.Empty<CustomerLedgerRow>():rows,rows.Count>1000);
        }
        if(!pdf || model.Customer is null || model.TooMany) return View(model);
        var company=await db.Companies.AsNoTracking().SingleOrDefaultAsync(x=>x.Id==1,ct);
        var branch=await db.Branches.AsNoTracking().SingleAsync(x=>x.Id==BranchId,ct);
        Response.Headers.CacheControl="no-store";
        return File(CustomerStatementPdf.Render(model,company,branch,User.Identity?.Name??""),"application/pdf");
    }

    [HttpPost]
    public async Task<IActionResult> PrintReceipt(int id,int customerId,CancellationToken ct)
    {
        if(!ModelState.IsValid || id<=0 || customerId<=0) return BadRequest();
        var receipt=await db.Database.SqlQuery<CustomerReceiptPrintRow>($"""
            SELECT p.Id,p.ReceiptNumber Number,i.Number InvoiceNumber,i.CustomerName,i.CustomerMobile,
                p.PaymentCode,p.Amount,p.Reference,p.PostedUtc,u.UserName PostedBy,
                CONVERT(bit,CASE WHEN p.OriginalId IS NOT NULL THEN 1 ELSE 0 END) IsReversal,
                COALESCE(o.ReceiptNumber,CASE WHEN p.OriginalId IS NOT NULL THEN i.Number END) OriginalNumber,
                v.ReceiptNumber ReversalNumber,r.Number ReturnNumber
            FROM dbo.SalesPayments p JOIN dbo.SalesInvoices i ON i.Id=p.InvoiceId
            JOIN dbo.Users u ON u.UserId=p.UserId
            LEFT JOIN dbo.SalesPayments o ON o.Id=p.OriginalId
            LEFT JOIN dbo.SalesPayments v ON v.OriginalId=p.Id
            OUTER APPLY(SELECT TOP(1) Number FROM dbo.SalesReturns WHERE InvoiceId=i.Id ORDER BY Id DESC) r
            WHERE p.Id={id} AND i.BranchId={BranchId} AND i.CustomerId={customerId}
                AND p.ReceiptNumber IS NOT NULL AND p.ReturnId IS NULL
            """).SingleOrDefaultAsync(ct);
        if(receipt==null) return NotFound();
        var branch=await db.Branches.AsNoTracking().SingleAsync(x=>x.Id==BranchId,ct);
        var company=await db.Companies.AsNoTracking().SingleOrDefaultAsync(x=>x.Id==1,ct);
        byte[] pdf;
        try { pdf=CustomerReceiptPdf.Render(receipt,company,branch,User.Identity?.Name??""); }
        catch(Exception e) when(e is not OperationCanceledException)
        {
            logger.LogError(e,"Receipt PDF preparation failed for payment {PaymentId}",id);
            TempData["SalesError"]=UiText.Pick("Receipt PDF preparation failed. Retry from the existing payment.","تعذر تجهيز سند القبض. أعد المحاولة من الدفعة الأصلية.");
            return RedirectToAction(nameof(Ledger),new {customerId});
        }
        db.AccessAudits.Add(new AccessAudit {ActorId=access.UserId,TargetId=id,TargetType="CustomerReceipt",
            Action="Receipt PDF prepared",Details=receipt.Number,ChangedUtc=DateTime.UtcNow});
        await db.SaveChangesAsync(ct);
        Response.Headers.CacheControl="no-store";
        return File(pdf,"application/pdf");
    }

    [HttpGet]
    public async Task<IActionResult> Receipt(int id,CancellationToken ct)
    {
        var invoice=await Invoices().SingleOrDefaultAsync(x=>x.Id==id && x.CustomerId!=null,ct);
        if(invoice==null || invoice.Returned || invoice.Due<=0) return NotFound();
        return View(new SaleReceiptEditor(invoice,new SaleReceiptInput {InvoiceId=id,Token=Guid.NewGuid(),Amount=invoice.Due},await PaymentTypes(ct)));
    }
    [HttpPost]
    public async Task<IActionResult> Receipt(SaleReceiptInput input,CancellationToken ct)
    {
        var invoice=await Invoices().SingleOrDefaultAsync(x=>x.Id==input.InvoiceId && x.CustomerId!=null,ct);
        if(invoice==null || invoice.Returned) return NotFound();
        if(input.Token==Guid.Empty || input.Amount>invoice.Due) ModelState.AddModelError("",UiText.Pick("Check outstanding and receipt amount.","تحقق من المستحق ومبلغ القبض."));
        if(ModelState.IsValid)
        {
            try
            {
                await PostReceipt(input,null,ct);
                return RedirectToAction(nameof(Ledger),new {customerId=invoice.CustomerId});
            }
            catch(SqlException e) when(CorrectionError(e)){ModelState.AddModelError("",CorrectionMessage(e.Number));}
        }
        return View(new SaleReceiptEditor(invoice,input,await PaymentTypes(ct)));
    }
    [HttpPost]
    public async Task<IActionResult> ReverseReceipt(int id,Guid token,string note,bool confirmed,int customerId,CancellationToken ct)
    {
        if(!confirmed || token==Guid.Empty || string.IsNullOrWhiteSpace(note) || note.Length>100 || customerId<=0) return BadRequest();
        var invoiceId=await db.Database.SqlQuery<int>($"""
            SELECT p.InvoiceId AS [Value] FROM dbo.SalesPayments p JOIN dbo.SalesInvoices i ON i.Id=p.InvoiceId
            WHERE p.Id={id} AND i.BranchId={BranchId} AND i.CustomerId={customerId}
            """).SingleOrDefaultAsync(ct);
        if(invoiceId==0) return NotFound();
        try {await PostReceipt(new SaleReceiptInput {InvoiceId=invoiceId,Token=token,Reference=note},id,ct);}
        catch(SqlException e) when(CorrectionError(e)){TempData["SalesError"]=CorrectionMessage(e.Number);}
        return RedirectToAction(nameof(Ledger),new {customerId});
    }
    private async Task<ReturnEditor?> ReturnData(int id,CancellationToken ct)
    {
        await using var read=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct);
        var invoice=await Invoices().SingleOrDefaultAsync(x=>x.Id==id,ct);
        if(invoice is null || invoice.Returned || invoice.AdvanceAllocated>0) return null;
        var lines=await db.Database.SqlQuery<ReturnableLine>($"""
            SELECT l.Id LineId,l.ProductCode,l.ProductName,l.Quantity,l.Rate,l.Discount,l.NetAmount,l.TaxAmount,
              CONVERT(decimal(18,3),COALESCE(r.Quantity,0)) PriorQuantity,
              CONVERT(decimal(18,3),COALESCE(r.NetAmount,0)) PriorNet,CONVERT(decimal(18,3),COALESCE(r.TaxAmount,0)) PriorTax
            FROM dbo.SalesLines l OUTER APPLY(SELECT SUM(Quantity) Quantity,SUM(NetAmount) NetAmount,SUM(TaxAmount) TaxAmount
                FROM dbo.SalesReturnLines WHERE InvoiceId=l.InvoiceId AND LineId=l.Id) r
            WHERE l.InvoiceId={id}
            """).OrderBy(x=>x.ProductCode).ToListAsync(ct);
        var tenders=await db.Database.SqlQuery<ReturnTender>($"""
            SELECT PaymentTypeId,PaymentCode,CONVERT(decimal(18,3),SUM(CASE WHEN OriginalId IS NULL AND ReturnId IS NULL THEN Amount ELSE -Amount END)) Amount
            FROM dbo.SalesPayments WHERE InvoiceId={id} GROUP BY PaymentTypeId,PaymentCode
            HAVING SUM(CASE WHEN OriginalId IS NULL AND ReturnId IS NULL THEN Amount ELSE -Amount END)>0
            """).OrderBy(x=>x.PaymentCode).ToListAsync(ct);
        await read.CommitAsync(ct);
        return new(invoice,lines,tenders);
    }
    [HttpGet]
    public async Task<IActionResult> PartialReturn(int id,CancellationToken ct,bool full=false)
    {
        var model=await ReturnData(id,ct);
        if(model is null) return NotFound();
        if(!full) return View(model);
        if(!model.Invoice.CanCancel)return Conflict(UiText.Pick("Invoice cannot be cancelled. Check delivery, returns and paid invoice settings.","لا يمكن إلغاء الفاتورة. تحقق من التسليم والمرتجعات وإعدادات المدفوع."));
        var selected=model.Lines.Where(x=>x.Remaining>0).Select(x=>new ReturnQuantity {LineId=x.LineId,Quantity=x.Remaining}).ToList();
        if(selected.Count==0) return NotFound();
        ViewData["FullReturnPreview"]=true;
        return View(model with {Selected=selected,Value=model.Invoice.NetTotal,Refund=model.Invoice.Paid,Token=Guid.NewGuid()});
    }
    [HttpPost]
    public async Task<IActionResult> PreviewReturn(int id,List<ReturnQuantity> lines,CancellationToken ct)
    {
        if(!ModelState.IsValid || lines.Count is <1 or >100 || lines.Any(x=>x.Quantity<0 || x.Quantity!=decimal.Round(x.Quantity,3))) return BadRequest();
        var model=await ReturnData(id,ct);
        if(model is null) return NotFound();
        var selected=lines.Where(x=>x.Quantity>0).ToList();
        if(selected.Count==0 || selected.Select(x=>x.LineId).Distinct().Count()!=selected.Count) return BadRequest();
        decimal value=0;
        foreach(var item in selected)
        {
            var line=model.Lines.SingleOrDefault(x=>x.LineId==item.LineId);
            if(line is null || item.Quantity>line.Remaining) return BadRequest(UiText.Pick("Check remaining returnable quantity.","تحقق من الكمية المتبقية للإرجاع."));
            var cumulative=line.PriorQuantity+item.Quantity;
            value+=ReturnAllocation.Allocate(line.NetAmount,line.Quantity,cumulative)-line.PriorNet+
                ReturnAllocation.Allocate(line.TaxAmount,line.Quantity,cumulative)-line.PriorTax;
        }
        return View("PartialReturn",model with{Selected=selected,Value=value,Refund=Math.Max(0m,model.Invoice.Paid-model.Invoice.NetTotal+value),Token=Guid.NewGuid()});
    }
    [HttpPost]
    public async Task<IActionResult> ReturnSelected(int id,Guid token,string note,List<ReturnQuantity> lines,List<ReturnTender> refunds,decimal confirmedReturnAmount,decimal confirmedRefund,bool confirmed,CancellationToken ct,bool cancelInvoice=false)
    {
        if(!ModelState.IsValid || !confirmed || token==Guid.Empty || string.IsNullOrWhiteSpace(note) || note.Length>250 ||
            lines.Count is <1 or >100 || refunds.Count>100 || refunds.Any(x=>x.Amount<0 || x.Amount!=decimal.Round(x.Amount,3))) return BadRequest();
        if(!await Invoices().AnyAsync(x=>x.Id==id,ct)) return NotFound();
        if(cancelInvoice)
        {
            var original=await Invoices().SingleAsync(x=>x.Id==id,ct);
            if(!original.CanCancel)return Conflict();
            var actual=await ReturnData(id,ct);
            if(actual is null || refunds.Sum(x=>x.Amount)!=confirmedRefund || actual.Tenders.Count!=refunds.Count || actual.Tenders.Any(t=>!refunds.Any(r=>r.PaymentTypeId==t.PaymentTypeId && r.PaymentCode==t.PaymentCode && r.Amount==t.Amount))) return Conflict(UiText.Pick("Confirm the complete actual refund by original methods.","أكد رد المبلغ كاملاً بطرق الدفع الأصلية."));
        }
        try
        {
            await ExecuteAsync("dbo.PostSalesReturn",ct,Param("@BranchId",SqlDbType.Int,BranchId),
                Param("@UserId",SqlDbType.Int,access.UserId!.Value),Param("@InvoiceId",SqlDbType.Int,id),
                Param("@Token",SqlDbType.UniqueIdentifier,token),Param("@Note",SqlDbType.NVarChar,note.Trim(),250),
                Amount("@ConfirmedRefund",confirmedRefund),Param("@Confirmed",SqlDbType.Bit,confirmed),
                Param("@Lines",SqlDbType.NVarChar,cancelInvoice?null:JsonSerializer.Serialize(lines),-1),
                Param("@Refunds",SqlDbType.NVarChar,JsonSerializer.Serialize(refunds.Where(x=>x.Amount>0)),-1),
                Amount("@ConfirmedReturnAmount",confirmedReturnAmount),Param("@CancelInvoice",SqlDbType.Bit,cancelInvoice));
        }
        catch(SqlException e) when(CorrectionError(e)){TempData["SalesError"]=CorrectionMessage(e.Number);}
        return RedirectToAction(nameof(Details),new{id});
    }
    [HttpGet]
    public async Task<IActionResult> ReturnDocument(int id,bool pdf=false,CancellationToken ct=default)
    {
        if(pdf && !await access.CanAsync("Sales","Print")) return Forbid();
        var header=await db.Database.SqlQuery<PostedReturn>($"SELECT r.Id,r.Number,i.Number InvoiceNumber,i.CustomerName,r.Note,r.PostedUtc FROM dbo.SalesReturns r JOIN dbo.SalesInvoices i ON i.Id=r.InvoiceId WHERE r.Id={id} AND r.BranchId={BranchId}").SingleOrDefaultAsync(ct);
        if(header is null) return NotFound();
        var lines=await db.Database.SqlQuery<PostedReturnLine>($"""
            SELECT l.ProductCode,l.ProductName,r.Quantity,r.Discount,r.NetAmount,r.TaxAmount
            FROM dbo.SalesReturnLines r JOIN dbo.SalesLines l ON l.InvoiceId=r.InvoiceId AND l.Id=r.LineId WHERE r.ReturnId={id}
            """).OrderBy(x=>x.ProductCode).ToListAsync(ct);
        var refunds=await db.Database.SqlQuery<ReturnTender>($"SELECT PaymentTypeId,PaymentCode,Amount FROM dbo.SalesPayments WHERE ReturnId={id}").ToListAsync(ct);
        var model=new PostedReturnDetail(header,lines,refunds);
        if(!pdf)
        {
            if(await access.CanAsync("JobCards","View")&&await access.CanAsync("Inventory","View"))
                ViewData["DeliveredPartCorrection"]=await db.Database.SqlQuery<int>($"""
                    SELECT r.Id AS Value FROM dbo.SalesReturns r JOIN dbo.SalesInvoices i ON i.Id=r.InvoiceId
                    JOIN dbo.JobCards j ON j.Id=i.JobCardId AND j.BranchId=i.BranchId JOIN dbo.SalesDeliveries d ON d.InvoiceId=i.Id AND d.ReversedUtc IS NULL
                    WHERE r.Id={id} AND i.BranchId={BranchId} AND r.BranchId={BranchId} AND j.Status=11 AND r.StockVoucherId IS NULL
                    AND EXISTS(SELECT 1 FROM dbo.SalesReturnLines l WHERE l.ReturnId=r.Id AND l.ProductId IS NOT NULL)
                    """).AnyAsync(ct);
            if(await access.CanAsync("JobCards","Add")&&await access.CanAsync("Sales","Reverse")&&await access.CanAsync("Inventory","View"))
                ViewData["ReplacementOptions"]=await db.Database.SqlQuery<SupplementReplacementOption>($"""
                    SELECT j.Id OriginalJobId,l.Id LineId,l.ProductName,rl.Quantity
                    FROM dbo.SalesReturnLines rl JOIN dbo.SalesReturns r ON r.Id=rl.ReturnId AND r.InvoiceId=rl.InvoiceId
                    JOIN dbo.SalesInvoices i ON i.Id=r.InvoiceId JOIN dbo.JobCards j ON j.Id=i.JobCardId AND j.BranchId=i.BranchId
                    JOIN dbo.SalesDeliveries d ON d.InvoiceId=i.Id AND d.ReversedUtc IS NULL
                    JOIN dbo.SalesLines l ON l.Id=rl.LineId AND l.InvoiceId=i.Id
                    WHERE r.Id={id} AND r.BranchId={BranchId} AND i.BranchId={BranchId} AND j.Status=11 AND l.ProductId IS NOT NULL
                    AND NOT EXISTS(SELECT 1 FROM dbo.JobSupplementLinks x JOIN dbo.JobCards child ON child.Id=x.JobCardId WHERE x.ReturnId=r.Id AND x.ReturnLineId=l.Id AND child.Status<>12)
                    """).OrderBy(x=>x.LineId).Take(100).ToListAsync(ct);
            return View(model);
        }
        var company=await db.Companies.AsNoTracking().SingleOrDefaultAsync(x=>x.Id==1,ct);
        var branch=await db.Branches.AsNoTracking().SingleAsync(x=>x.Id==BranchId,ct);
        Response.Headers.CacheControl="no-store";
        return File(SalesReturnPdf.Render(model,company,branch,User.Identity?.Name??""),"application/pdf");
    }
    private Task<int> PostReceipt(SaleReceiptInput input,int? originalId,CancellationToken ct)=>
        ExecuteAsync("dbo.PostCustomerReceipt",ct,Param("@BranchId",SqlDbType.Int,BranchId),Param("@UserId",SqlDbType.Int,access.UserId!.Value),
            Param("@InvoiceId",SqlDbType.Int,input.InvoiceId),Param("@Token",SqlDbType.UniqueIdentifier,input.Token),
            Param("@PaymentTypeId",SqlDbType.Int,input.PaymentTypeId),Amount("@Amount",input.Amount),
            Param("@Reference",SqlDbType.NVarChar,input.Reference?.Trim(),100),Param("@OriginalId",SqlDbType.Int,originalId));
    private Task<List<LookupItem>> CounterLookups(bool vat,CancellationToken ct)=>
        db.Lookups.AsNoTracking().Where(x=>x.Active && ((x.Kind==LookupKind.PaymentType && x.Code!="CREDIT") ||
            (vat && x.Kind==LookupKind.Tax && x.Rate!=null))).OrderBy(x=>x.Code).Take(200).ToListAsync(ct);
    private Task<List<LookupItem>> PaymentTypes(CancellationToken ct)=>db.Lookups.AsNoTracking().Where(x=>x.Active && x.Kind==LookupKind.PaymentType && x.Code!="CREDIT").OrderBy(x=>x.Code).Take(100).ToListAsync(ct);
    private static bool CorrectionError(SqlException e)=>e.Number is >=51800 and <=51910 or >=51000 and <=51012 or 1205 or 1222 or 2601 or 2627 or 8115;
    private static string CorrectionMessage(int error)=>error switch {
        51805 or 51905=>UiText.Pick("Already posted. Check history.","تم الترحيل مسبقاً. راجع السجل."),
        51807 or 51907=>UiText.Pick("Balance changed or confirmed refund is incorrect. Reload and check actual funds.","تغير الرصيد أو مبلغ الرد غير صحيح. أعد التحميل وتحقق من المبالغ الفعلية."),
        51808 or 51908 or 51011=>UiText.Pick("Configure available document numbering.","اضبط ترقيم المستندات."),
        51910=>UiText.Pick("Check the old battery receipt or warranty claim before returning this invoice.","راجع استلام البطارية القديمة أو مطالبة الضمان قبل إرجاع الفاتورة."),
        51909=>UiText.Pick("Return quantities changed or exceed remaining quantities.","تغيرت كميات الإرجاع أو تجاوزت الكميات المتبقية."),
        51906 or 51003=>UiText.Pick("Check inventory settings and original invoice.","تحقق من إعدادات المخزون والفاتورة الأصلية."),
        _=>UiText.Pick("Not posted. Check document state, permissions and amount.","لم يرحل. تحقق من حالة المستند والصلاحيات والمبلغ.")
    };
    private async Task<int> ExecuteAsync(string procedure,CancellationToken ct,params SqlParameter[] parameters)
    {
        await db.Database.OpenConnectionAsync(ct);
        try
        {
            await using var cmd=db.Database.GetDbConnection().CreateCommand();
            cmd.Transaction=db.Database.CurrentTransaction?.GetDbTransaction();
            cmd.CommandType=CommandType.StoredProcedure;
            cmd.CommandText=procedure;
            foreach(var parameter in parameters) cmd.Parameters.Add(parameter);
            return Convert.ToInt32(await cmd.ExecuteScalarAsync(ct));
        }
        finally {await db.Database.CloseConnectionAsync();}
    }
    private static SqlParameter Param(string name,SqlDbType type,object? value,int size=0)
    {
        var p=new SqlParameter(name,type){Value=value??DBNull.Value};
        if(size!=0)p.Size=size;
        return p;
    }
    private static SqlParameter Amount(string name,decimal value)=>new(name,SqlDbType.Decimal){Precision=28,Scale=9,Value=value};

    private async Task<bool> SetPosMode(string? mode)
    {
        if(mode is null or "")return true;
        var settings=(await access.SettingsAsync())!;
        if(mode=="customer" && !settings.Customer || mode=="barcode" && !settings.BarcodeScanning || mode is not ("customer" or "barcode"))return false;
        ViewData["PosMode"]=mode;
        return true;
    }
    private async Task<SaleEditor> Editor(SaleInput input,CancellationToken ct)
    {
        var settings=(await access.SettingsAsync())!;
        if(input.CorrectsInvoiceId.HasValue && ViewData["CorrectionNumber"] is null) ViewData["CorrectionNumber"]=await Invoices().Where(x=>x.Id==input.CorrectsInvoiceId.Value).Select(x=>x.Number).SingleOrDefaultAsync(ct);
        var series=await db.DocumentSeries.AsNoTracking().SingleOrDefaultAsync(x=>x.BranchId==BranchId && x.Kind==DocumentKind.Invoice,ct);
        ViewData["NextInvoiceNumber"]=series==null?null:series.Prefix+series.NextNumber.ToString(System.Globalization.CultureInfo.InvariantCulture).PadLeft(series.Digits,'0');
        var terminal=await ActiveTerminals(ct);
        var lookups=await CounterLookups(settings.Vat,ct);
        var preferences=await db.GeneralPreferences.AsNoTracking().Where(x=>x.BranchId==BranchId)
            .Select(x=>new{x.RequireCustomer,x.RequireCustomerMobile}).SingleOrDefaultAsync(ct);
        var mobile=settings.Customer && preferences?.RequireCustomerMobile==true;
        var counter=ViewData["PosMode"] is null && !input.CorrectsInvoiceId.HasValue;
        if(counter)
        {
            var arabic=UiText.Arabic;
            ViewData["PosFilterOptions"]=await db.Lookups.AsNoTracking()
                .Where(x=>x.Active && (x.Kind==LookupKind.Brand || x.Kind==LookupKind.ProductCategory))
                .OrderBy(x=>x.Name).ThenBy(x=>x.Id)
                .Select(x=>new PosFilterOption(x.Id,x.Kind,arabic && x.ArabicName!=null && x.ArabicName!=""?x.ArabicName:x.Name))
                .ToListAsync(ct);
        }
        var customer=settings.Customer && (preferences?.RequireCustomer==true || mobile || ViewData["PosMode"] as string=="customer");
        return new(input,settings,await access.CanAsync("Sales","Approve"),terminal,lookups.Where(x=>x.Kind==LookupKind.Tax).ToList(),
            lookups.Where(x=>x.Kind==LookupKind.PaymentType).ToList(),customer,mobile);
    }
    private IQueryable<SaleInvoiceRow> FilterHistory(string? invoiceNo,string? customerName,string? mobileNo)
    {
        var rows=Invoices();
        var number=invoiceNo?.Trim();
        var name=customerName?.Trim();
        var mobile=mobileNo?.Trim();
        if(!string.IsNullOrEmpty(number)) rows=rows.Where(x=>x.Number.StartsWith(number));
        if(!string.IsNullOrEmpty(name)) rows=rows.Where(x=>x.CustomerName!=null && x.CustomerName.StartsWith(name));
        if(!string.IsNullOrEmpty(mobile)) rows=rows.Where(x=>x.CustomerMobile!=null && x.CustomerMobile.StartsWith(mobile));
        return rows;
    }

    private IQueryable<SaleInvoiceRow> Invoices()=>db.Database.SqlQuery<SaleInvoiceRow>($"""
        SELECT i.Id,i.CustomerId,i.JobCardId,i.Number,i.CustomerName,i.CustomerMobile,t.Code Terminal,u.UserName Cashier,i.PostedUtc,r.Number ReturnNumber,
        CONVERT(decimal(18,3),a.Total) Total,CONVERT(decimal(18,3),CONVERT(decimal(28,3),COALESCE(p.Paid,0))+CONVERT(decimal(28,3),COALESCE(aa.Amount,0))) Paid,CONVERT(decimal(18,3),CONVERT(decimal(28,3),COALESCE(aa.Amount,0))) AdvanceAllocated,
        CONVERT(decimal(18,3),COALESCE(rl.Amount,0)) ReturnedAmount,
        CONVERT(bit,CASE WHEN r.Number IS NOT NULL AND NOT EXISTS(SELECT 1 FROM dbo.SalesLines sl WHERE sl.InvoiceId=i.Id AND sl.Quantity>COALESCE((SELECT SUM(x.Quantity) FROM dbo.SalesReturnLines x WHERE x.InvoiceId=i.Id AND x.LineId=sl.Id),0)) THEN 1 ELSE 0 END) Returned,
        CONVERT(bit,CASE WHEN EXISTS(SELECT 1 FROM dbo.AccessLog al WHERE al.TargetType=N'SalesInvoice' AND al.TargetId=i.Id AND al.Action=N'Invoice cancelled') THEN 1 ELSE 0 END) Cancelled,
        CONVERT(bit,CASE WHEN EXISTS(SELECT 1 FROM dbo.SalesDeliveries d WHERE d.InvoiceId=i.Id AND d.ReversedUtc IS NULL) THEN 1 ELSE 0 END) Delivered,
        CONVERT(bit,CASE WHEN EXISTS(SELECT 1 FROM dbo.SalesQuotations q WHERE q.InvoiceId=i.Id) THEN 1 ELSE 0 END) QuotationLinked,
        CONVERT(bit,COALESCE((SELECT g.AllowPaidInvoiceEditCancel FROM dbo.GeneralPreferences g WHERE g.BranchId=i.BranchId),0)) AllowPaidInvoiceEditCancel
        FROM dbo.SalesInvoices i JOIN dbo.PosTerminals t ON t.Id=i.TerminalId JOIN dbo.Users u ON u.UserId=i.UserId
        OUTER APPLY(SELECT TOP(1) Number FROM dbo.SalesReturns WHERE InvoiceId=i.Id ORDER BY Id DESC) r
        OUTER APPLY(SELECT SUM(CONVERT(decimal(28,3),NetAmount+TaxAmount)) Amount FROM dbo.SalesReturnLines WHERE InvoiceId=i.Id) rl
        CROSS APPLY(SELECT SUM(CONVERT(decimal(28,3),l.NetAmount+l.TaxAmount)) Total FROM dbo.SalesLines l WHERE l.InvoiceId=i.Id) a
        OUTER APPLY(SELECT SUM(CONVERT(decimal(28,3),CASE WHEN p.OriginalId IS NULL AND p.ReturnId IS NULL THEN p.Amount ELSE -p.Amount END)) Paid FROM dbo.SalesPayments p WHERE p.InvoiceId=i.Id) p
        OUTER APPLY(SELECT SUM(Amount) Amount FROM dbo.AdvanceAllocations WHERE SalesInvoiceId=i.Id) aa
        WHERE i.BranchId={BranchId}
        """);
    private async Task<SaleDetail?> LoadAsync(int id,CancellationToken ct)
    {
        await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct);
        var invoice=await Invoices().SingleOrDefaultAsync(x=>x.Id==id,ct);
        if(invoice==null) return null;
        var lines=await db.Database.SqlQuery<SaleLineRow>($"""
            SELECT l.ProductCode,CASE WHEN {UiText.Arabic}=1 THEN COALESCE(NULLIF(l.ArabicName,N''),l.ProductName) ELSE l.ProductName END ProductName,
            l.ProductName EnglishName,l.ArabicName,l.UnitCode,l.Quantity,l.Rate,l.Discount,l.TaxRate,l.NetAmount,l.TaxAmount,
            b.Name BrandEnglish,b.ArabicName BrandArabic,l.ExtraBatteryUnits,l.BatterySerial,l.InstallationDate,l.WarrantyMonths,l.ExchangeCredit
            FROM dbo.SalesLines l
            LEFT JOIN dbo.Products p ON p.Id=l.ProductId
            LEFT JOIN dbo.Lookups b ON b.Id=p.BrandId
            WHERE l.InvoiceId={id}
            """).OrderBy(x=>x.ProductCode).ToListAsync(ct);
        var payments=await db.Database.SqlQuery<SalePaymentRow>($"""
            SELECT p.Id,COALESCE(p.ReceiptNumber,r.Number,i.Number) Number,p.PaymentCode,p.Reference,p.PostedUtc,p.CashReceived,p.ChangeAmount,
            CASE WHEN p.ReturnId IS NOT NULL THEN 5 WHEN p.OriginalId IS NOT NULL THEN 3 ELSE 2 END EntryKind,
            CASE WHEN p.OriginalId IS NULL AND p.ReturnId IS NULL THEN p.Amount ELSE -p.Amount END Amount,
            CONVERT(bit,CASE WHEN i.CustomerId IS NOT NULL AND p.OriginalId IS NULL AND p.ReturnId IS NULL
             AND NOT EXISTS(SELECT 1 FROM dbo.SalesPayments v WHERE v.OriginalId=p.Id)
             AND NOT EXISTS(SELECT 1 FROM dbo.SalesReturns v WHERE v.InvoiceId=i.Id) THEN 1 ELSE 0 END) Reversible
            FROM dbo.SalesPayments p JOIN dbo.SalesInvoices i ON i.Id=p.InvoiceId LEFT JOIN dbo.SalesReturns r ON r.Id=p.ReturnId
            WHERE p.InvoiceId={id}
            """).OrderBy(x=>x.PostedUtc).ThenBy(x=>x.Id).ToListAsync(ct);
        await tx.CommitAsync(ct);
        return new(invoice,lines,payments);
    }
}
