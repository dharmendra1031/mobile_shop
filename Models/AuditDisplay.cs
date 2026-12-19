using System.Text.Json;
using System.Text.RegularExpressions;

namespace Garage_spare_parts.Models;

public sealed record AuditDisplayField(string Label,string Value);

public static class AuditDisplay
{
    private static readonly Dictionary<string,string> ArabicLabels = new(StringComparer.OrdinalIgnoreCase)
    {
        ["User"]="المستخدم", ["Role"]="الدور", ["Company"]="الشركة", ["Branch"]="الفرع", ["Product"]="الصنف",
        ["Customer"]="العميل", ["Supplier"]="المورد", ["SalesInvoice"]="فاتورة المبيعات", ["SalesQuotation"]="عرض سعر المبيعات",
        ["SalesReturn"]="مرتجع المبيعات", ["PurchaseInvoice"]="فاتورة الشراء", ["PurchaseReturn"]="مرتجع الشراء",
        ["PurchaseOrder"]="أمر الشراء", ["PurchaseQuotation"]="عرض سعر الشراء", ["StockVoucher"]="سند المخزون",
        ["CustomerReceipt"]="سند قبض العميل", ["SupplierPayment"]="دفعة المورد", ["PartyAccountEntry"]="قيد حساب الطرف",
        ["AdvanceAllocation"]="تخصيص الدفعة المقدمة", ["JobCard"]="بطاقة العمل", ["ServiceBooking"]="حجز الخدمة",
        ["BatteryCore"]="البطارية القديمة", ["Expense"]="المصروف", ["CashDay"]="افتتاح الصندوق", ["CashClosure"]="إغلاق الصندوق",
        ["User created"]="تم إنشاء المستخدم", ["User updated"]="تم تعديل المستخدم", ["Master permanently deleted"]="تم حذف السجل نهائياً",
        ["Company settings saved"]="تم حفظ إعدادات الشركة", ["Sales invoice posted"]="تم ترحيل فاتورة المبيعات",
        ["Sales return posted"]="تم ترحيل مرتجع المبيعات", ["Purchase invoice posted"]="تم ترحيل فاتورة الشراء",
        ["Purchase return posted"]="تم ترحيل مرتجع الشراء", ["Supplier payment posted"]="تم ترحيل دفعة المورد",
        ["Supplier payment reversed"]="تم عكس دفعة المورد", ["Customer receipt posted"]="تم ترحيل سند القبض",
        ["Customer receipt reversed"]="تم عكس سند القبض", ["oldName"]="اسم الدخول السابق", ["UserName"]="اسم الدخول",
        ["Name"]="الاسم", ["oldActive"]="الحالة السابقة", ["Active"]="الحالة الحالية", ["OldRoles"]="الدور السابق",
        ["OldBranches"]="الفروع السابقة (الأرقام)", ["Branches"]="الفروع الحالية (الأرقام)", ["ProfileChanged"]="تعديل البيانات الشخصية",
        ["PasswordReset"]="إعادة تعيين كلمة المرور", ["BranchId"]="رقم الفرع", ["InvoiceId"]="رقم سجل الفاتورة",
        ["Number"]="رقم المستند", ["Amount"]="المبلغ", ["Total"]="الإجمالي", ["Paid"]="المدفوع", ["Due"]="المتبقي",
        ["Refund"]="المبلغ المسترد", ["Note"]="الملاحظات", ["Reason"]="السبب", ["Reference"]="المرجع",
        ["CustomerId"]="رقم العميل", ["SupplierId"]="رقم المورد", ["OriginalId"]="رقم السجل الأصلي",
        ["PaymentTypeId"]="رقم طريقة الدفع", ["BusinessDate"]="تاريخ العمل", ["Details"]="التفاصيل",
        ["Accountant"]="محاسب", ["Cashier"]="أمين الصندوق", ["Technician"]="فني", ["Admin"]="مدير النظام",
        ["Storekeeper"]="أمين المخزن", ["Branch Manager"]="مدير الفرع", ["Service Advisor"]="مستشار الخدمة"
    };
    private static readonly Dictionary<string,string> EnglishLabels = new(StringComparer.OrdinalIgnoreCase)
    {
        ["oldName"]="Previous login username", ["UserName"]="Login username", ["oldActive"]="Previous status",
        ["Active"]="Current status", ["OldRoles"]="Previous role", ["Role"]="Current role", ["OldBranches"]="Previous branch IDs",
        ["Branches"]="Current branch IDs", ["ProfileChanged"]="Personal details changed", ["PasswordReset"]="Password reset",
        ["PartyAccountEntry"]="Customer / supplier account entry", ["TargetId"]="Record ID", ["Number"]="Document number"
    };

    public static string Label(string? value)
    {
        if(string.IsNullOrWhiteSpace(value))return UiText.Pick("Not recorded","غير مسجل");
        if(UiText.Arabic && ArabicLabels.TryGetValue(value,out var ar))return ar;
        if(EnglishLabels.TryGetValue(value,out var en))return en;
        return Regex.Replace(Regex.Replace(value,"([a-z0-9])([A-Z])","$1 $2"),"([A-Z])([A-Z][a-z])","$1 $2");
    }

    public static string Actor(int? id,string? username,string? name,string? arabicName)
    {
        if(!id.HasValue)return UiText.Pick("Not recorded","غير مسجل");
        var display=UiText.Arabic && !string.IsNullOrWhiteSpace(arabicName)?arabicName:name;
        if(string.IsNullOrWhiteSpace(username))return UiText.Pick("Unavailable user","مستخدم غير متاح")+" (#"+id+")";
        return string.IsNullOrWhiteSpace(display)||display==username?username:display+" ("+username+")";
    }

    public static string? Reference(string? details)
    {
        if(string.IsNullOrWhiteSpace(details))return null;
        try
        {
            using var doc=JsonDocument.Parse(details);
            if(doc.RootElement.ValueKind!=JsonValueKind.Object)return null;
            foreach(var key in new[]{"Number","UserName","Name","Reference","oldName"})
                if(doc.RootElement.TryGetProperty(key,out var field)&&field.ValueKind==JsonValueKind.String&&!string.IsNullOrWhiteSpace(field.GetString()))
                    return field.GetString();
        }
        catch(JsonException){}
        return null;
    }

    public static string? Summary(string? details)
    {
        if(string.IsNullOrWhiteSpace(details))return null;
        try
        {
            using var doc=JsonDocument.Parse(details);
            var root=doc.RootElement;
            if(root.ValueKind!=JsonValueKind.Object)return null;
            var parts=new List<string>();
            if(root.TryGetProperty("OldRoles",out var oldRoles)&&root.TryGetProperty("Role",out var role))
            {
                var old=RoleValue(oldRoles);var current=RoleValue(role);
                if(old.Length>0 && current.Length>0 && old!=current)
                    parts.Add(UiText.Get("Role")+": "+old+" → "+current);
            }
            if(root.TryGetProperty("oldActive",out var oldActive)&&root.TryGetProperty("Active",out var active) &&
                (oldActive.ValueKind is JsonValueKind.True or JsonValueKind.False) &&
                (active.ValueKind is JsonValueKind.True or JsonValueKind.False) &&
                oldActive.GetBoolean()!=active.GetBoolean())
                parts.Add(UiText.Get("Status")+": "+(active.GetBoolean()?UiText.Get("Active"):UiText.Get("Inactive")));
            if(root.TryGetProperty("ProfileChanged",out var profile)&&profile.ValueKind==JsonValueKind.True)
                parts.Add(UiText.Pick("Personal details changed","تم تعديل البيانات الشخصية"));
            if(root.TryGetProperty("PasswordReset",out var password)&&password.ValueKind==JsonValueKind.True)
                parts.Add(UiText.Pick("Password reset","تمت إعادة تعيين كلمة المرور"));
            if(root.TryGetProperty("Amount",out var amount))parts.Add(Label("Amount")+": "+Value(amount));
            else if(root.TryGetProperty("Total",out var total))parts.Add(Label("Total")+": "+Value(total));
            return parts.Count==0?null:string.Join(" · ",parts);
        }
        catch(JsonException){return null;}
    }

    private static string RoleValue(JsonElement value)=>value.ValueKind switch
    {
        JsonValueKind.Array=>string.Join(", ",value.EnumerateArray().Select(RoleValue)),
        JsonValueKind.String=>Label(value.GetString()),
        _=>Value(value)
    };

    public static IReadOnlyList<AuditDisplayField> Fields(string? details)
    {
        if(string.IsNullOrWhiteSpace(details))return [];
        try
        {
            using var doc=JsonDocument.Parse(details);
            if(doc.RootElement.ValueKind!=JsonValueKind.Object)return [new(Label("Details"),Value(doc.RootElement))];
            return doc.RootElement.EnumerateObject().Select(p=>new AuditDisplayField(Label(p.Name),
                (p.Name is "Active" or "oldActive") && (p.Value.ValueKind is JsonValueKind.True or JsonValueKind.False)
                ? (p.Value.GetBoolean()?UiText.Get("Active"):UiText.Get("Inactive")):(p.Name is "OldRoles" or "Role")?RoleValue(p.Value):Value(p.Value))).ToList();
        }
        catch(JsonException){return [new(Label("Details"),details)];}
    }

    private static string Value(JsonElement value)=>value.ValueKind switch
    {
        JsonValueKind.True=>UiText.Pick("Yes","نعم"),
        JsonValueKind.False=>UiText.Pick("No","لا"),
        JsonValueKind.Null=>UiText.Pick("Not recorded","غير مسجل"),
        JsonValueKind.String=>value.GetString()??"",
        JsonValueKind.Array=>string.Join(", ",value.EnumerateArray().Select(Value)),
        JsonValueKind.Object=>string.Join("; ",value.EnumerateObject().Select(x=>Label(x.Name)+": "+Value(x.Value))),
        _=>value.GetRawText()
    };
}
