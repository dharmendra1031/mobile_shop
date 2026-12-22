namespace Garage_spare_parts.Models;

public class StockDashboardRow
{
    public long LowCount { get; set; }
    public long OutCount { get; set; }
    public decimal KnownCost { get; set; }
    public long UnknownCostCount {get;set;}
}
public record DashboardSummary(long? CustomerCount,long? SupplierCount,StockDashboardRow? Stock,
    decimal? TodayPurchase,decimal? TodayExpense,decimal? SupplierOutstanding,SalesDashboardRow? Sales=null,decimal? CustomerOutstanding=null,
    decimal? SupplierOverdue=null,decimal? ExpectedCash=null,GarageDashboardRow? Garage=null,WorkshopRevenueDashboard? WorkshopRevenue=null,decimal? TodayTechnicianHours=null,long? DueMaintenance=null);
public record WorkshopRevenueDashboard(decimal Parts,decimal Service,decimal Labour)
{
    public decimal Total=>Parts+Service+Labour;
}
public class SupplierDashboardRow
{
    public decimal Outstanding { get; set; }
    public decimal Overdue { get; set; }
}
public class ReportSummaryRow
{
    public int Id { get; set; }
    public string Code { get; set; }="";
    public string Name { get; set; }="";
    public long DocumentCount { get; set; }
    public decimal GrossAmount { get; set; }
    public decimal ReversalAmount { get; set; }
    public decimal NetAmount { get; set; }
}
public record ReportSummaryPage(string Kind,DateOnly From,DateOnly To,int Page,bool HasNext,
    IReadOnlyList<ReportSummaryRow> Rows,decimal NetTotal);

public class SalesDashboardRow
{
    public decimal TodaySales { get; set; }
    public decimal TodayPartsSales { get; set; }
    public decimal TodayCollection { get; set; }
}
public static class ReportText
{
    public static string Title(string kind)=>kind switch
    {
        "branch-sales"=>UiText.Pick("Consolidated branch sales","ملخص مبيعات الفروع"),
        "branch-purchase"=>UiText.Pick("Consolidated branch purchases","ملخص مشتريات الفروع"),
        "branch-collection"=>UiText.Pick("Consolidated branch collections","ملخص تحصيلات الفروع"),
        "branch-expense"=>UiText.Pick("Consolidated branch expenses","ملخص مصروفات الفروع"),
        "purchase"=>UiText.Pick("Supplier Purchase Report","ملخص مشتريات الموردين"),
        "expense"=>UiText.Pick("Expense Category Report","ملخص فئات المصروفات"),
        "purchase-return"=>UiText.Pick("Purchase Return Report by Supplier","مرتجعات الشراء حسب المورد"),
        "supplier-payment"=>UiText.Pick("Supplier Payment Summary Report","ملخص دفعات الموردين"),
        "sales-return"=>UiText.Pick("Sales Return Report by Product","مرتجعات المبيعات حسب الصنف"),
        "refund"=>UiText.Pick("Sales Refund Report by Payment Method","المبالغ المستردة حسب طريقة الدفع"),
        "sales"=>UiText.Pick("Product Sales Report","مبالغ مبيعات الأصناف"),
        "daily-sales"=>UiText.Pick("Daily Sales Report","المبيعات اليومية"),
        "mobile-revenue"=>UiText.Pick("Mobile Garage Revenue Report (Excl. VAT)","رسوم وإيراد الورشة المتنقلة (دون الضريبة)"),
        "garage-revenue"=>UiText.Pick("Garage Service, Labour & Parts Revenue (Excl. VAT)","صافي إيراد الورشة (دون الضريبة)"),
        "garage-category-revenue"=>UiText.Pick("Service & Labour Revenue by Category (Excl. VAT)","إيراد الخدمات والأجور حسب الفئة النشطة الحالية (دون الضريبة)"),
        "collection"=>UiText.Pick("Payment Collection Report","تحصيل المدفوعات"),
        "cashier-collection"=>UiText.Pick("Cashier Collection Report","تحصيل المدفوعات حسب المستخدم"),
        "sales-vat"=>UiText.Pick("Sales VAT Report","ملخص ضريبة المبيعات"),
        "purchase-vat"=>UiText.Pick("Purchase VAT Report","ملخص ضريبة المشتريات"),
        _=>UiText.Pick("Report","تقرير")
    };
    public static bool Consolidated(string kind)=>kind is "branch-sales" or "branch-purchase" or "branch-collection" or "branch-expense";
    public static bool IsVat(string kind)=>kind is "sales-vat" or "purchase-vat";
    public static string NetTotal(string kind)=>kind switch
    {
        "purchase-return" or "sales-return"=>UiText.Pick("Total returned (KD)","إجمالي المرتجعات (د.ك)"),
        "refund"=>UiText.Pick("Total refunded (KD)","إجمالي المبالغ المستردة (د.ك)"),
        "supplier-payment"=>UiText.Pick("Net payments (KD)","صافي الدفعات (د.ك)"),
        "garage-revenue" or "garage-category-revenue" or "mobile-revenue"=>UiText.Pick("Net revenue excl. VAT (KD)","صافي الإيراد دون الضريبة (د.ك)"),
        _=>IsVat(kind)?UiText.Pick("Net VAT (KD)","صافي الضريبة (د.ك)"):UiText.Pick("Net total (KD)","الصافي (د.ك)")
    };
    public static string Gross(string kind)=>kind switch
    {
        "purchase-return" or "sales-return"=>UiText.Pick("Returned (KD)","المرتجع (د.ك)"),
        "refund"=>UiText.Pick("Refunded (KD)","المسترد (د.ك)"),
        "supplier-payment"=>UiText.Pick("Paid (KD)","المدفوع (د.ك)"),
        "garage-revenue" or "garage-category-revenue" or "mobile-revenue"=>UiText.Pick("Posted excl. VAT (KD)","المرحل دون الضريبة (د.ك)"),
        _=>IsVat(kind)?UiText.Pick("Posted VAT (KD)","الضريبة المرحلة (د.ك)"):UiText.Pick("Posted (KD)","مرحل (د.ك)")
    };
    public static string Reversals(string kind)=>IsVat(kind)?UiText.Pick("Returned VAT (KD)","ضريبة المرتجعات (د.ك)"):UiText.Pick("Returns / reversals (KD)","المرتجعات / العكس (د.ك)");
    public static string Net(string kind)=>IsVat(kind) || kind is "purchase-return" or "sales-return" or "refund" or "supplier-payment"?NetTotal(kind):UiText.Pick("Net (KD)","الصافي (د.ك)");
    public static string Code(string kind)=>(kind is "daily-sales" or "sales-vat")?UiText.Get("Date"):kind=="cashier-collection"?UiText.Pick("Payment type","طريقة الدفع"):UiText.Get("Code");
    public static string Party(string kind)=>kind switch {
        "purchase" or "purchase-vat" or "purchase-return" or "supplier-payment"=>UiText.Pick("Supplier","المورد"),
        "expense"=>UiText.Pick("Category","الفئة"),
        "sales" or "sales-return"=>UiText.Pick("Model Number","رقم الموديل"),
        "garage-revenue" or "mobile-revenue"=>UiText.Pick("Revenue type","نوع الإيراد"),
        "garage-category-revenue"=>UiText.Pick("Category / revenue type","الفئة / نوع الإيراد"),
        "daily-sales" or "sales-vat" or "branch-sales" or "branch-purchase" or "branch-collection" or "branch-expense"=>UiText.Get("Branch"),
        "collection" or "refund"=>UiText.Pick("Payment type","طريقة الدفع"),
        "cashier-collection"=>UiText.Pick("Posting user","المستخدم المرحل"),
        _=>UiText.Get("Name")
    };
    public static string Count(string kind)=>kind is "collection" or "cashier-collection" or "branch-collection" or "refund" or "supplier-payment"?UiText.Pick("Entries","القيود"):UiText.Pick("Documents","المستندات");
}

public class GarageDashboardRow
{
    public long OpenJobs {get;set;}
    public long Pending {get;set;}
    public long UnderService {get;set;}
    public long Waiting {get;set;}
    public long Completed {get;set;}
    public long Ready {get;set;}
    public long Delivered {get;set;}
    public long Cancelled {get;set;}
}
