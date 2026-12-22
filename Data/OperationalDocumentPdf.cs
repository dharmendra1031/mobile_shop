using Garage_spare_parts.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Garage_spare_parts.Data;

// Reuse the existing bilingual A4 landscape RDLC; never repost business transactions.
public static class OperationalDocumentPdf
{
    private static string T(string en,string ar)=>UiText.Pick(en,ar);
    private static string A(string en,string ar,decimal amount)=>T(en,ar)+": "+amount.ToString("N3")+" KD";
    private static string[] MoneyHeaders(string fourth,string fifth)=>[T("SKU","رمز الصنف"),T("Model Number","رقم الموديل"),T("Unit","الوحدة"),T("Quantity","الكمية"),fourth,fifth,T("Total (KD)","الإجمالي (د.ك)")];

    public static async Task<FileContentResult> ExportAsync(AppDbContext db,int branchId,int? userId,string user,string type,int id,
        Func<CompanyProfile?,Branch,string,byte[]> render,CancellationToken ct)
    {
        var company=await db.Companies.AsNoTracking().SingleOrDefaultAsync(x=>x.Id==1,ct);
        var branch=await db.Branches.AsNoTracking().SingleAsync(x=>x.Id==branchId,ct);
        var bytes=render(company,branch,user);
        db.AccessAudits.Add(new AccessAudit{ActorId=userId,TargetId=id,TargetType=type,Action="Document PDF requested",ChangedUtc=DateTime.UtcNow});
        await db.SaveChangesAsync(ct);
        return new FileContentResult(bytes,"application/pdf");
    }

    public static byte[] Purchase(PurchaseRow d,IReadOnlyList<PurchaseLineRow> lines,CompanyProfile? company,Branch branch,string user)
    {
        return PurchaseDocumentPdf.Render(d,lines,company,branch,user);
    }

    public static byte[] Receipt(ReceiptRow r,IReadOnlyList<ReceiptLineRow> lines,CompanyProfile? company,Branch branch,string user)
    {
        string[] headers=[T("SKU","رمز الصنف"),T("Model Number","رقم الموديل"),UiText.Get("Unit"),T("Received","المستلم"),T("Stock in","وارد المخزون"),T("Without stock","بدون مخزون")];
        return SupplierStatementPdf.RenderTable(T("Goods receipt","سند استلام")+" — "+r.Number,
            r.PostedUtc.AddHours(3).ToString("dd-MM-yyyy HH:mm")+" | "+r.SupplierName+" | "+r.OrderNumber,
            T("Items","الأصناف")+": "+lines.Count,
            string.Join(" | ",new[]{T("Reference","المرجع")+": "+r.SupplierReference,T("Stock voucher","سند المخزون")+": "+(r.StockNumber??"—"),T("Posted by","المرحل")+": "+r.UserName,r.Note,T("No payable until invoice. No mixed-unit quantity total.","لا مستحقات حتى الفاتورة. لا تجمع الكميات بوحدات مختلفة.")}),
            headers,lines.Select(l=>new object[]{l.ProductCode,l.ProductName,l.UnitCode,l.Quantity,r.InventoryEnabled?l.Quantity:0m,r.InventoryEnabled?0m:l.Quantity}),company,branch,user);
    }

    public static byte[] Bill(PurchaseInvoiceRow r,IReadOnlyList<PurchaseInvoiceLine> lines,DateTime? returnDate,CompanyProfile? company,Branch branch,string user)
    {
        var isReturn=returnDate.HasValue;
        if(isReturn && string.IsNullOrWhiteSpace(r.ReturnNumber)) throw new ArgumentException("Posted return required.");
        return SeparatedReportPdf.Render((isReturn?T("Purchase return","مرتجع شراء"):T("Purchase invoice","فاتورة شراء"))+" — "+(isReturn?r.ReturnNumber:r.Number),
            (isReturn?returnDate!.Value.AddHours(3).ToString("dd-MM-yyyy HH:mm"):r.InvoiceDate.ToString("dd-MM-yyyy"))+" | "+r.SupplierName+" | "+r.Number,
            string.Join(" | ",A("Net","الصافي",lines.Sum(x=>x.NetAmount)),A("VAT","الضريبة",lines.Sum(x=>x.TaxAmount)),A("Total","الإجمالي",lines.Sum(x=>x.Total))),
            string.Join(" | ",new[]{T("Supplier invoice","فاتورة المورد")+": "+r.SupplierReference,T("Goods receipt","سند الاستلام")+": "+r.ReceiptNumber,
                isReturn?T("Full physical return / supplier credit, not cash refund.","إرجاع كامل وإشعار دائن للمورد وليس رداً نقدياً.")+" "+r.ReturnNote:
                    T("Due date","تاريخ الاستحقاق")+": "+r.DueDate?.ToString("dd-MM-yyyy")+(r.ReturnNumber==null?"":" | "+T("Returned","مرتجع")+" "+r.ReturnNumber)}),
            MoneyHeaders(T("Net (KD)","الصافي (د.ك)"),T("VAT (KD)","الضريبة (د.ك)")),
            [1,3.1,.7,1.1,1.5,1.5,1.6],
            lines.Select(l=>new object?[]{l.ProductCode,l.ProductName,l.UnitCode,l.Quantity,l.NetAmount,l.TaxAmount,l.Total}),company,branch,user,3);
    }

    public static byte[] PurchaseReturn(PurchaseReturnDocument model,CompanyProfile? company,Branch branch,string user)
    {
        var r=model.Return;
        return SeparatedReportPdf.Render(T("Purchase return","مرتجع شراء")+" — "+r.Number,
            r.PostedUtc.AddHours(3).ToString("dd-MM-yyyy HH:mm")+" | "+model.Invoice.SupplierName+" | "+model.Invoice.Number,
            string.Join(" | ",A("Net","الصافي",model.Lines.Sum(x=>x.NetAmount)),A("VAT","الضريبة",model.Lines.Sum(x=>x.TaxAmount)),A("Total","الإجمالي",r.Total),A("Refund received","المبلغ المسترد",r.RefundAmount)),
            r.Note+" | "+r.RefundMethod+" | "+r.RefundReference,
            MoneyHeaders(T("Net (KD)","الصافي (د.ك)"),T("VAT (KD)","الضريبة (د.ك)")),
            [1,3.1,.7,1.1,1.5,1.5,1.6],
            model.Lines.Select(l=>new object?[]{l.ProductCode,l.ProductName,l.UnitCode,l.Quantity,l.NetAmount,l.TaxAmount,l.Total}),company,branch,user,3);
    }

    public static byte[] SupplierPayment(SupplierLedgerRow r,string supplier,CompanyProfile? company,Branch branch,string user)
    {
        if(r.EntryKind is not (2 or 3)) throw new ArgumentException("Payment or reversal required.");
        return SupplierStatementPdf.RenderTable((r.EntryKind==2?T("Supplier payment","دفعة المورد"):T("Supplier payment reversal","عكس دفعة المورد"))+" — "+r.Number,
            r.PostedUtc.AddHours(3).ToString("dd-MM-yyyy HH:mm")+" | "+supplier,
            A("Net payment","صافي الدفعة",r.Credit-r.Debit),T("Recorded payment entry only; no external payment executed.","قيد دفع مسجل فقط؛ لا تنفيذ دفع خارجي."),
            [T("Invoice","الفاتورة"),T("Payment type","نوع الدفع"),T("Reference","المرجع"),T("Paid (KD)","المدفوع (د.ك)"),T("Reversed (KD)","المعكوس (د.ك)"),T("Net (KD)","الصافي (د.ك)")],
            [new object[]{r.InvoiceNumber,r.PaymentType??"",r.Reference??"",r.Credit,r.Debit,r.Credit-r.Debit}],company,branch,user);
    }

    public static byte[] Expense(ExpenseRow r,CompanyProfile? company,Branch branch,string user)
    {
        var status=r.OriginalNumber!=null?T("Reversal of","عكس")+" "+r.OriginalNumber:r.Reversed?T("Reversed","معكوس"):T("Posted","مرحل");
        return SupplierStatementPdf.RenderTable(T("Expense voucher","سند مصروف")+" — "+r.Number,
            r.ExpenseDate.ToString("dd-MM-yyyy")+" | "+status,A("Signed amount","المبلغ بالإشارة",r.Amount),
            T("Posted by","المرحل")+": "+r.UserName+" | "+r.Note,
            [T("Document","المستند"),T("Category","الفئة"),T("Payment type","نوع الدفع"),T("Expense (KD)","المصروف (د.ك)"),T("Reversed (KD)","المعكوس (د.ك)"),T("Net entry (KD)","صافي القيد (د.ك)")],
            [new object[]{r.Number,r.Category,r.PaymentType,Math.Max(0m,r.Amount),Math.Max(0m,-r.Amount),r.Amount}],company,branch,user);
    }
}
