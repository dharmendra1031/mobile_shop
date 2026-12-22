using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace Garage_spare_parts.Models;

public class PurchaseInvoiceInput
{
    [Range(1,int.MaxValue)] public int ReceiptId { get; set; }
    [BindRequired] public Guid Token { get; set; }
    [Required,StringLength(100)] public string SupplierReference { get; set; }="";
    [BindRequired] public DateOnly InvoiceDate { get; set; }
    public DateOnly? DueDate { get; set; }
    [StringLength(250)] public string? CreditOverrideReason {get;set;}
    [BindRequired,Range(typeof(decimal),"0","999999999999999.999")] public decimal ConfirmedTotal { get; set; }
}
public class SupplierPaymentInput
{
    [Range(1,int.MaxValue)] public int InvoiceId { get; set; }
    [BindRequired] public Guid Token { get; set; }
    [Range(1,int.MaxValue)] public int PaymentTypeId { get; set; }
    [Range(typeof(decimal),"0.001","999999999999999.999")] public decimal Amount { get; set; }
    [StringLength(100)] public string? Reference { get; set; }
}
public class PurchaseBillSource
{
    public int Id { get; set; }
    public int? InvoiceId { get; set; }
    public string ReceiptNumber { get; set; }="";
    public string OrderNumber { get; set; }="";
    public string SupplierName { get; set; }="";
    public int? CreditDays {get;set;}
}
public class PurchaseInvoiceLine
{
    public string ProductCode { get; set; }="";
    public string ProductName { get; set; }="";
    public string UnitCode { get; set; }="";
    public decimal Quantity { get; set; }
    public decimal NetAmount { get; set; }
    public decimal TaxAmount { get; set; }
    [NotMapped] public decimal Total=>NetAmount+TaxAmount;
}
public class PurchaseInvoiceRow
{
    public int Id { get; set; }
    public int ReceiptId { get; set; }
    public int SupplierId { get; set; }
    public string Number { get; set; }="";
    public string SupplierName { get; set; }="";
    public string ReceiptNumber { get; set; }="";
    public string SupplierReference { get; set; }="";
    public DateOnly InvoiceDate { get; set; }
    public DateOnly? DueDate { get; set; }
    public decimal Total { get; set; }
    public decimal Paid { get; set; }
    public decimal AdvanceAllocated { get; set; }
    public decimal Returned { get; set; }
    public bool HasReturnable { get; set; }
    public string? ReturnNumber { get; set; }
    public string? ReturnNote { get; set; }
    public int? ReturnStockVoucherId { get; set; }
    [NotMapped] public decimal Outstanding=>Total-Returned-Paid;
}
public record PurchaseInvoiceEditor(PurchaseBillSource Source,PurchaseInvoiceInput Input,IReadOnlyList<PurchaseInvoiceLine> Lines);
public record PurchaseInvoiceDetail(PurchaseInvoiceRow Invoice,IReadOnlyList<PurchaseInvoiceLine> Lines,bool ShowAccounts,bool CanPay,bool CanReturn)
{
    public IReadOnlyList<PurchaseReturnHeader> Returns {get;init;}=[];
}
public record PurchaseInvoiceList(string Search,int? SupplierId,int Page,bool HasNext,bool Payables,bool CanPay,IReadOnlyList<PurchaseInvoiceRow> Rows);
public record SupplierPaymentEditor(PurchaseInvoiceRow Invoice,SupplierPaymentInput Input);
public class SupplierLedgerRow
{
    public int Id { get; set; }
    public int SupplierId { get; set; }
    public int EntryKind { get; set; }
    public string Number { get; set; }="";
    public string InvoiceNumber { get; set; }="";
    public string? Reference { get; set; }
    public string? PaymentType { get; set; }
    public DateTime PostedUtc { get; set; }
    public decimal Debit { get; set; }
    public decimal Credit { get; set; }
    public decimal Balance { get; set; }
    public bool Reversible { get; set; }
}
public record SupplierLedgerPage(int? SupplierId,int Page,bool HasNext,IReadOnlyList<SupplierLedgerRow> Rows,bool CanReverse=false);

public class SupplierAgingRow
{
    public int SupplierId { get; set; }
    public string SupplierName { get; set; }="";
    public decimal Undated { get; set; }
    public decimal Current { get; set; }
    public decimal Days1To30 { get; set; }
    public decimal Days31To60 { get; set; }
    public decimal Days61To90 { get; set; }
    public decimal Over90 { get; set; }
    public decimal Overdue=>Days1To30+Days31To60+Days61To90+Over90;
    public decimal Total=>Undated+Current+Overdue;
}
public record SupplierAgingPage(int? SupplierId,DateOnly Date,int Page,bool HasNext,IReadOnlyList<SupplierAgingRow> Rows)
{
    public decimal FilteredTotal {get;init;}
    public decimal FilteredOverdue {get;init;}
}

// A dated statement of recorded transactions. Opening is prior posted activity, not a master opening balance.
public sealed record SupplierStatementPage(int? SupplierId,DateOnly From,DateOnly To,string? Supplier,
    decimal Opening,IReadOnlyList<SupplierLedgerRow> Rows,bool TooMany,bool PaymentsOnly=false)
{
    public decimal Debit=>Rows.Sum(x=>x.Debit);
    public decimal Credit=>Rows.Sum(x=>x.Credit);
    public decimal Closing=>Opening+Debit-Credit;
    public decimal NetPaid=>Credit-Debit;
    public string Title=>PaymentsOnly?UiText.Pick("Supplier payment history","سجل دفعات المورد"):UiText.Pick("Supplier statement","كشف حساب المورد للفترة");
    public static string Entry(SupplierLedgerRow row)=>row.EntryKind switch
    {
        1=>UiText.Pick("Purchase invoice","فاتورة شراء"),
        2=>UiText.Pick("Supplier payment","دفعة مورد")+" "+row.PaymentType,
        3=>UiText.Pick("Payment reversal","عكس دفعة"),
        4=>UiText.Pick("Purchase return","مرتجع شراء"),
        5=>UiText.Pick("Supplier refund received","مبلغ مسترد من المورد"),
        6=>UiText.Pick("Opening balance","رصيد افتتاحي"),7=>UiText.Pick("Adjustment","تسوية"),8=>UiText.Pick("Advance","دفعة مقدمة"),9=>UiText.Pick("Advance reversal","عكس دفعة مقدمة"),10=>UiText.Pick("Opening settlement","تسوية الرصيد الافتتاحي"),11=>UiText.Pick("Opening settlement reversal","عكس تسوية الرصيد الافتتاحي"),
        _=>"-"
    };
    public string Scope=>PaymentsOnly?UiText.Pick("Actual payments, refunds, advances and reversals are listed. Running balances include all posted invoice activity; net paid equals payments less reversals.","يعرض الدفعات المخصصة وعكسها فقط. يشمل الرصيد الجاري جميع قيود الفواتير؛ صافي المدفوع يساوي الدفعات ناقص العكس."):UiText.Pick("Posted transactions only. Includes recorded opening balances, advances and adjustments.","المعاملات المرحلة فقط. يشمل الأرصدة الافتتاحية والسلف والتسويات المسجلة.");
}


// Shared six-column supplier report layout; amounts and quantities remain typed decimals.
public class SupplierActivityRow
{
    public int Id { get; set; }
    public string Code { get; set; }="";
    public string Name { get; set; }="";
    public string? UnitCode { get; set; }
    public decimal Opening { get; set; }
    public decimal First { get; set; }
    public decimal Second { get; set; }
    public decimal Net { get; set; }
}
public sealed record SupplierActivityPage(string Kind,int? SupplierId,DateOnly From,DateOnly To,int Page,bool HasNext,
    IReadOnlyList<SupplierActivityRow> Rows,string? Supplier)
{
    public bool Stock=>Kind=="stock";
    public string Action=>Stock?"StockPurchases":"BalanceSummary";
    public string Title=>Stock?UiText.Pick("Supplier-wise stock purchase","مشتريات المخزون حسب المورد"):UiText.Pick("Supplier posted balance summary","ملخص أرصدة الموردين المرحلة");
    public string Scope=>Stock
        ?UiText.Pick("Physical stock receipts and full and partial stock returns on their posting dates. Includes uninvoiced GRNs; excludes non-stock receipts. Quantities are not added across units; no inventory valuation.","استلامات المخزون ومرتجعاته الكاملة حسب تاريخ الترحيل. يشمل الاستلام غير المفوتر دون الاستلام غير المخزني. لا تجمع كميات الوحدات المختلفة؛ ليس تقييماً للمخزون.")
        :UiText.Pick("Posted transactions only, by Kuwait posting date. Includes recorded opening balances, advances and adjustments.","المعاملات المرحلة فقط حسب تاريخ الترحيل في الكويت. يشمل الأرصدة الافتتاحية والسلف والتسويات المسجلة.");
    public string[] Headers=>Stock
        ?[UiText.Get("Code"),UiText.Pick("Model Number","رقم الموديل"),UiText.Pick("Unit","الوحدة"),UiText.Pick("Received qty","الكمية المستلمة"),UiText.Pick("Returned qty","الكمية المرتجعة"),UiText.Pick("Net qty","صافي الكمية")]
        :[UiText.Get("Code"),UiText.Get("Supplier"),UiText.Pick("Opening posted (KD)","الرصيد السابق (د.ك)"),UiText.Pick("Debit (KD)","مدين (د.ك)"),UiText.Pick("Credit (KD)","دائن (د.ك)"),UiText.Pick("Closing posted (KD)","الرصيد الختامي (د.ك)")];
    public string Totals(string label)=>Stock
        ?UiText.Pick("Product / unit quantities only","الكميات حسب الصنف والوحدة فقط")
        :label+": "+string.Join("   |   ",new[]{Rows.Sum(x=>x.Opening),Rows.Sum(x=>x.First),Rows.Sum(x=>x.Second),Rows.Sum(x=>x.Net)}
            .Select((x,i)=>Headers[i+2]+": "+x.ToString("N3")));
}

public sealed class PurchaseReturnHeader
{
    public int Id {get;set;}
    public int InvoiceId {get;set;}
    public string Number {get;set;}="";
    public string Note {get;set;}="";
    public DateTime PostedUtc {get;set;}
    public int? StockVoucherId {get;set;}
    public decimal Total {get;set;}
    public decimal RefundAmount {get;set;}
    public string? RefundMethod {get;set;}
    public string? RefundReference {get;set;}
}
public sealed class PurchaseReturnSource
{
    public int OrderLineId {get;set;}
    public string ProductCode {get;set;}="";
    public string ProductName {get;set;}="";
    public string UnitCode {get;set;}="";
    public decimal Quantity {get;set;}
    public decimal ReturnedQty {get;set;}
    public decimal NetAmount {get;set;}
    public decimal TaxAmount {get;set;}
    public decimal ReturnedNet {get;set;}
    public decimal ReturnedTax {get;set;}
    public decimal Remaining=>Quantity-ReturnedQty;
    public decimal AmountFor(decimal quantity)=>
        decimal.Round(NetAmount*(ReturnedQty+quantity)/Quantity,3,MidpointRounding.AwayFromZero)-ReturnedNet+
        decimal.Round(TaxAmount*(ReturnedQty+quantity)/Quantity,3,MidpointRounding.AwayFromZero)-ReturnedTax;
}
public sealed class PurchaseReturnInput
{
    public int InvoiceId {get;set;}
    [BindRequired] public Guid Token {get;set;}
    [Required,StringLength(250)] public string Note {get;set;}="";
    public bool Confirmed {get;set;}
    public decimal ConfirmedTotal {get;set;}
    public decimal RefundAmount {get;set;}
    public int? RefundPaymentTypeId {get;set;}
    [StringLength(100)] public string? RefundReference {get;set;}
    public List<ReceiptLineInput> Lines {get;set;}=[];
}
public sealed record PurchaseReturnEditor(PurchaseInvoiceRow Invoice,PurchaseReturnInput Input,IReadOnlyList<PurchaseReturnSource> Lines,bool Review,decimal ReturnTotal,decimal RequiredRefund,IReadOnlyList<LookupItem> PaymentTypes);
public sealed record PurchaseReturnDocument(PurchaseInvoiceRow Invoice,PurchaseReturnHeader Return,IReadOnlyList<PurchaseInvoiceLine> Lines);
