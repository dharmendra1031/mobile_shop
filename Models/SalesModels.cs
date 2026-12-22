using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace Garage_spare_parts.Models;

public class SaleInput
{
    [BindRequired] public Guid Token { get; set; }
    [Range(1,int.MaxValue)] public int TerminalId { get; set; }
    public int? CustomerId { get; set; }
    [StringLength(150)] public string? CounterName { get; set; }
    [StringLength(8)] public string? CounterMobile { get; set; }
    public int? CorrectsInvoiceId { get; set; }
    public decimal OriginalNetTotal { get; set; }
    public decimal OriginalPaid { get; set; }
    public List<ReturnTender> OriginalRefunds { get; set; }=[];
    [StringLength(250)] public string? CorrectionReason { get; set; }
    public bool CorrectionConfirmed { get; set; }
    [Range(typeof(decimal),"0.001","999999999999999.999")] public decimal ConfirmedTotal { get; set; }
    public int? DraftId { get; set; }
    public string? DraftVersion { get; set; }
    [Range(1,1)] public int OldBatteryQuantity { get; set; }=1;
    public string? CounterCreditChoice { get; set; }
    public bool OldBatteryReceived { get; set; }
    public int? OldBatteryProductId { get; set; }
    // Compatibility with saved draft payloads that predate free-text exchange brands.
    public int? OldBatteryBrandId { get; set; }
    public string? OldBatteryBrandName { get; set; }
    [StringLength(80)] public string? OldBatteryModel { get; set; }
    [Range(1,9999)] public int? OldBatteryCapacityAh { get; set; }
    public decimal? OldBatteryUnitRate { get; set; }
    [BindNever] public decimal OldBatteryCredit { get; set; }
    public List<SaleLineInput> Lines { get; set; } = [];
    public List<SalePaymentInput> Payments { get; set; } = [];
}
public class SaleLineInput
{
    public List<BatteryUnitInput> ExtraUnits { get; set; }=[];
    [System.ComponentModel.DataAnnotations.Schema.NotMapped] public List<MobileUnitInput> MobileUnits { get; set; }=[];
    [Range(1,int.MaxValue)] public int ProductId { get; set; }
    [Range(typeof(decimal),"0.001","999999999")] public decimal Quantity { get; set; }=1;
    [Range(typeof(decimal),"0","999999999")] public decimal Rate { get; set; }
    [Range(typeof(decimal),"0","999999999999")] public decimal Discount { get; set; }
    public int? TaxId { get; set; }
    public decimal? MasterRate { get; set; }
    [StringLength(80)] public string? BatterySerial { get; set; }
    public DateOnly? InstallationDate { get; set; }
    [Range(1,1200)] public short? WarrantyMonths { get; set; }
}
public sealed class MobileUnitInput
{
    [Required,RegularExpression("^[0-9]{15}$")] public string? Imei1 { get; set; }
    [RegularExpression("^[0-9]{15}$")] public string? Imei2 { get; set; }
    [Required,Range(0,36500)] public int? WarrantyDays { get; set; }
}
public class BatteryUnitInput
{
    [StringLength(80)] public string? BatterySerial { get; set; }
    public DateOnly? InstallationDate { get; set; }
    [Range(1,1200)] public short? WarrantyMonths { get; set; }
}
public class SalePaymentInput
{
    [Range(1,int.MaxValue)] public int PaymentTypeId { get; set; }
    [Range(typeof(decimal),"0","999999999999999.999")] public decimal Amount { get; set; }
    [Range(typeof(decimal),"0","999999999999999.999")] public decimal? CashReceived { get; set; }
}
public record SaleEditor(SaleInput Input,BusinessSettings Settings,bool CanDiscount,IReadOnlyList<PosTerminal> Terminals,
    IReadOnlyList<LookupItem> Taxes,IReadOnlyList<LookupItem> PaymentTypes,bool RequireCustomer=false,bool RequireCustomerMobile=false);
public record SaleLineEditor(string Index,SaleLineInput Line,bool CanDiscount,IReadOnlyList<LookupItem> Taxes,bool Counter=false);
public class SaleInvoiceRow
{
    public int Id { get; set; }
    public int? CustomerId { get; set; }
    public int? JobCardId { get; set; }
    public string Number { get; set; }="";
    public string? CustomerName { get; set; }
    public string? CustomerMobile { get; set; }
    public string Terminal { get; set; }="";
    public string Cashier { get; set; }="";
    public DateTime PostedUtc { get; set; }
    public decimal Total { get; set; }
    public decimal Paid { get; set; }
    public decimal AdvanceAllocated { get; set; }
    public string? ReturnNumber { get; set; }
    public decimal ReturnedAmount { get; set; }
    public bool Returned { get; set; }
    public bool Cancelled { get; set; }
    public bool Delivered { get; set; }
    public bool QuotationLinked { get; set; }
    public bool AllowPaidInvoiceEditCancel { get; set; }
    [System.ComponentModel.DataAnnotations.Schema.NotMapped] public bool CanCancel => !JobCardId.HasValue && !Returned && !Cancelled && !Delivered && AdvanceAllocated==0 && (Paid==0 || AllowPaidInvoiceEditCancel);
    [System.ComponentModel.DataAnnotations.Schema.NotMapped] public bool CanCorrect => CanCancel && ReturnNumber is null && !QuotationLinked;
    [System.ComponentModel.DataAnnotations.Schema.NotMapped] public decimal NetTotal=>Total-ReturnedAmount;
    [System.ComponentModel.DataAnnotations.Schema.NotMapped] public decimal Due=>NetTotal-Paid;
}
public class SaleLineRow
{
    public string? ExtraBatteryUnits { get; set; }
    public string? MobileUnits { get; set; }
    public string MobileSummary() => string.Join("\n",GetMobileUnits().Select((u,i)=>$"#{i+1} IMEI 1: {u.Imei1}"+(string.IsNullOrEmpty(u.Imei2)?"":$"\nIMEI 2: {u.Imei2}")+$"\nWarranty / الضمان: {u.WarrantyDays} days / يوم"));
    public List<MobileUnitInput> GetMobileUnits() => string.IsNullOrEmpty(MobileUnits)?[]:System.Text.Json.JsonSerializer.Deserialize<List<MobileUnitInput>>(MobileUnits)??[];
    public string BatterySummary()
    {
        var units=new List<BatteryUnitInput>();
        if(BatterySerial!=null || InstallationDate!=null || WarrantyMonths!=null)
            units.Add(new(){BatterySerial=BatterySerial,InstallationDate=InstallationDate,WarrantyMonths=WarrantyMonths});
        if(ExtraBatteryUnits!=null)
            units.AddRange(System.Text.Json.JsonSerializer.Deserialize<List<BatteryUnitInput>>(ExtraBatteryUnits) ?? []);
        return string.Join("\n",units.Select(x=>string.Join(" · ",new string?[]{
            x.BatterySerial,x.InstallationDate?.ToString("yyyy-MM-dd",System.Globalization.CultureInfo.InvariantCulture),
            x.WarrantyMonths is short months ? $"{months} mo / شهر" : null
        }.Where(s=>!string.IsNullOrWhiteSpace(s)))));
    }
    public string ProductCode { get; set; }="";
    public string ProductName { get; set; }="";
    public string? ProductDescription { get; set; }
    public string? UnitName { get; set; }
    public string? EnglishName { get; set; }
    public string? ArabicName { get; set; }
    public string? BrandEnglish { get; set; }
    public string? BrandArabic { get; set; }
    public string? BatterySerial { get; set; }
    public DateOnly? InstallationDate { get; set; }
    public short? WarrantyMonths { get; set; }
    public decimal ExchangeCredit { get; set; }
    // Receipt identity preserves the entered old brand/model, even outside the masters.
    public string? OldBatteryIdentity { get; set; }
    public int? OldBatteryQuantity { get; set; }
    public string UnitCode { get; set; }="";
    public decimal Quantity { get; set; }
    public decimal Rate { get; set; }
    public decimal Discount { get; set; }
    public decimal TaxRate { get; set; }
    public decimal NetAmount { get; set; }
    public decimal TaxAmount { get; set; }
    [System.ComponentModel.DataAnnotations.Schema.NotMapped] public decimal Total=>NetAmount+TaxAmount;
}
public class SalePaymentRow
{
    public int Id { get; set; }
    public string Number { get; set; }="";
    public int EntryKind { get; set; }
    public DateTime PostedUtc { get; set; }
    public string? Reference { get; set; }
    public bool Reversible { get; set; }
    public string PaymentCode { get; set; }="";
    public decimal Amount { get; set; }
    public decimal? CashReceived { get; set; }
    public decimal? ChangeAmount { get; set; }
}
public record SaleDetail(SaleInvoiceRow Invoice,IReadOnlyList<SaleLineRow> Lines,IReadOnlyList<SalePaymentRow> Payments);
public sealed class PosDraftRow
{
    public int Id { get; set; }
    public string Payload { get; set; } = "";
    public byte[] RowVersion { get; set; } = [];
    public DateTime UpdatedUtc { get; set; }
}
public record SaleHistory(string Search,int Page,bool HasNext,IReadOnlyList<SaleInvoiceRow> Rows,int? CustomerId);

public class SaleReceiptInput
{
    [Range(1,int.MaxValue)] public int InvoiceId { get; set; }
    [BindRequired] public Guid Token { get; set; }
    [Range(1,int.MaxValue)] public int PaymentTypeId { get; set; }
    [Range(typeof(decimal),"0.001","999999999999999.999")] public decimal Amount { get; set; }
    [StringLength(100)] public string? Reference { get; set; }
}
public record SaleReceiptEditor(SaleInvoiceRow Invoice,SaleReceiptInput Input,IReadOnlyList<LookupItem> PaymentTypes);
public record SaleAccountsPage(int? CustomerId,int Page,bool HasNext,decimal Outstanding,IReadOnlyList<SaleInvoiceRow> Rows);
public class CustomerLedgerRow
{
    public int Id { get; set; }
    public int InvoiceId { get; set; }
    public int EntryKind { get; set; }
    public string Number { get; set; }="";
    public string InvoiceNumber { get; set; }="";
    public string? PaymentCode { get; set; }
    public string? Reference { get; set; }
    public DateTime PostedUtc { get; set; }
    public decimal Debit { get; set; }
    public decimal Credit { get; set; }
    public decimal Balance { get; set; }
    public bool Reversible { get; set; }
    public bool HasReceiptNumber { get; set; }
}
public record CustomerLedgerPage(int? CustomerId,int Page,bool HasNext,IReadOnlyList<CustomerLedgerRow> Rows,bool CanReverse);
public record CustomerStatementPage(int? CustomerId,DateOnly From,DateOnly To,string Mode,string? Customer,decimal Opening,IReadOnlyList<CustomerLedgerRow> Rows,bool TooMany)
{
    public bool Full=>Mode=="all";
    public decimal Debit=>Rows.Sum(x=>x.Debit);
    public decimal Credit=>Rows.Sum(x=>x.Credit);
    public decimal Closing=>Opening+Debit-Credit;
    public string Title=>Mode switch
    {
        "payments"=>UiText.Pick("Customer payment history","سجل دفعات العميل"),
        "refunds"=>UiText.Pick("Customer refund history","سجل المبالغ المستردة للعميل"),
        _=>UiText.Pick("Customer statement","كشف حساب العميل للفترة")
    };
    public string Scope=>Full
        ? UiText.Pick("Posted invoices, receipts, reversals, returns and refunds. Includes recorded opening, adjustments and advances; opening is prior posted activity.","الفواتير والقبض والعكس والمرتجعات والمبالغ المستردة المرحلة. يشمل الأرصدة الافتتاحية والتسويات والسلف المسجلة.")
        : UiText.Pick("Selected payment entries only; running balance includes all account entries. No opening/closing total for a filtered history.","قيود الدفع المحددة فقط؛ الرصيد الجاري يشمل كل قيود الحساب. لا يعرض رصيد افتتاحي أو ختامي للسجل المرشح.");
    public string Summary()
    {
        string A(string en,string ar,decimal v)=>UiText.Pick(en,ar)+": "+v.ToString("N3")+" KD";
        return Full?string.Join(" | ",A("Opening posted","الرصيد السابق",Opening),A("Debit","مدين",Debit),A("Credit","دائن",Credit),A("Closing posted","الرصيد الختامي",Closing)):
            Mode=="payments"?string.Join(" | ",A("Received","المقبوض",Credit),A("Reversed","المعكوس",Debit),A("Net received","صافي القبض",Credit-Debit)):
            A("Refunded","المسترد",Debit);
    }
}
public static class SaleText
{
    public static string Entry(int kind)=>kind switch {
        1=>UiText.Pick("Invoice","فاتورة"),2=>UiText.Pick("Receipt","قبض"),
        3=>UiText.Pick("Receipt reversal","عكس قبض"),4=>UiText.Pick("Sales return","مرتجع مبيعات"),
        5=>UiText.Pick("Refund","رد مبلغ"),6=>UiText.Pick("Opening balance","رصيد افتتاحي"),7=>UiText.Pick("Adjustment","تسوية"),8=>UiText.Pick("Advance","دفعة مقدمة"),9=>UiText.Pick("Advance reversal","عكس دفعة مقدمة"),10=>UiText.Pick("Opening settlement","تسوية الرصيد الافتتاحي"),11=>UiText.Pick("Opening settlement reversal","عكس تسوية الرصيد الافتتاحي"),_=>""
    };
}

public class CustomerReceiptPrintRow
{
    public int Id { get; set; }
    public string Number { get; set; }="";
    public string InvoiceNumber { get; set; }="";
    public string? CustomerName { get; set; }
    public string? CustomerMobile { get; set; }
    public string PaymentCode { get; set; }="";
    public decimal Amount { get; set; }
    public string? Reference { get; set; }
    public DateTime PostedUtc { get; set; }
    public string? PostedBy { get; set; }
    public bool IsReversal { get; set; }
    public string? OriginalNumber { get; set; }
    public string? ReversalNumber { get; set; }
    public string? ReturnNumber { get; set; }
}

// Preview is informational; the database repeats every check before posting.
public class ReturnableLine
{
    public int LineId {get;set;}
    public string ProductCode {get;set;}="";
    public string ProductName {get;set;}="";
    public decimal Quantity {get;set;}
    public decimal PriorQuantity {get;set;}
    public decimal Rate {get;set;}
    public decimal Discount {get;set;}
    public decimal NetAmount {get;set;}
    public decimal TaxAmount {get;set;}
    public decimal PriorNet {get;set;}
    public decimal PriorTax {get;set;}
    [System.ComponentModel.DataAnnotations.Schema.NotMapped] public decimal Remaining=>Quantity-PriorQuantity;
}
public class ReturnQuantity
{
    public int LineId {get;set;}
    public decimal Quantity {get;set;}
}
public class ReturnTender
{
    public int PaymentTypeId {get;set;}
    public string PaymentCode {get;set;}="";
    public decimal Amount {get;set;}
}
public record ReturnEditor(SaleInvoiceRow Invoice,IReadOnlyList<ReturnableLine> Lines,IReadOnlyList<ReturnTender> Tenders,
    IReadOnlyList<ReturnQuantity>? Selected=null,decimal Value=0m,decimal Refund=0m,Guid Token=default);
public static class ReturnAllocation
{
    public static decimal Allocate(decimal amount,decimal quantity,decimal cumulative)
    {
        if(amount<0 || quantity<=0 || cumulative<0 || cumulative>quantity || amount!=decimal.Round(amount,3) || quantity!=decimal.Round(quantity,3) || cumulative!=decimal.Round(cumulative,3)) throw new ArgumentOutOfRangeException();
        var denominator=new System.Numerics.BigInteger(quantity*1000m);
        var numerator=new System.Numerics.BigInteger(amount*1000m)*new System.Numerics.BigInteger(cumulative*1000m);
        var whole=System.Numerics.BigInteger.DivRem(numerator,denominator,out var remainder);
        return (decimal)(whole+(remainder*2>=denominator?1:0))/1000m;
    }
}
public class PostedReturnLine
{
    public string ProductCode {get;set;}="";
    public string ProductName {get;set;}="";
    public decimal Quantity {get;set;}
    public decimal Discount {get;set;}
    public decimal NetAmount {get;set;}
    public decimal TaxAmount {get;set;}
}
public class PostedReturn
{
    public int Id {get;set;}
    public string Number {get;set;}="";
    public string InvoiceNumber {get;set;}="";
    public string? CustomerName {get;set;}
    public string Note {get;set;}="";
    public DateTime PostedUtc {get;set;}
}
public record PostedReturnDetail(PostedReturn Header,IReadOnlyList<PostedReturnLine> Lines,IReadOnlyList<ReturnTender> Refunds);

public sealed class JobInvoiceInput
{
    [Range(1,int.MaxValue)] public int JobId {get;set;}
    public byte[]? Version {get;set;}
    [BindRequired] public Guid Token {get;set;}
    [Range(1,int.MaxValue)] public int TerminalId {get;set;}
    [Range(typeof(decimal),"0.001","999999999999999.999")] public decimal ConfirmedTotal {get;set;}
    public int? AdvanceId {get;set;}
    [Range(typeof(decimal),"0","999999999999999.999")] public decimal AdvanceAmount {get;set;}
    public bool Confirmed {get;set;}
    public List<SalePaymentInput> Payments {get;set;}=[];
}
public sealed class JobInvoiceHeader
{
    public int Id {get;set;} public int CustomerId {get;set;} public string Number {get;set;}="";
    public string Customer {get;set;}=""; public string Vehicle {get;set;}="";
    public int Status {get;set;} public byte[] RowVersion {get;set;}=[];
}
public sealed class JobInvoiceAdvance
{
    public int Id {get;set;} public decimal Available {get;set;} public DateTime PostedUtc {get;set;}
}
public sealed record JobInvoiceEditor(JobInvoiceHeader Job,IReadOnlyList<JobEstimateLine> Lines,IReadOnlyList<PosTerminal> Terminals,
    IReadOnlyList<LookupItem> PaymentTypes,IReadOnlyList<JobInvoiceAdvance> Advances,bool Credit,bool Split)
{
    public decimal Total=>Lines.Sum(l=>l.NetAmount+l.TaxAmount);
}

public record PosFilterOption(int Id,LookupKind Kind,string Name);

public sealed class CounterProductTerms
{
    public int Id { get; set; }
    public int? WarrantyDays { get; set; }
}
