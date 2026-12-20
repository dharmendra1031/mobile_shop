using System.Data;
using Garage_spare_parts.Models;
using Microsoft.Reporting.NETCore;

namespace Garage_spare_parts.Data;

public static class SalesInvoicePdf
{
    public static byte[] Render(SaleDetail model,Branch branch,PrintKind kind,bool landscape,string printedBy,GeneralPreferences? preferences=null,string? customerAddress=null)
    {
        preferences??=new GeneralPreferences();
        var fmt=preferences.AmountFormat;
        var currency=" "+preferences.CurrencyLabel;
        var resource=kind switch {
            PrintKind.A4=>landscape?"InvoiceLandscape":"InvoiceA4",
            PrintKind.Thermal58=>"Invoice58",
            PrintKind.Thermal80=>"Invoice80",
            _=>throw new ArgumentOutOfRangeException(nameof(kind))
        };
        var assembly=typeof(SalesInvoicePdf).Assembly;
        const string prefix="Garage_spare_parts.Reports.";
        using var schema=assembly.GetManifestResourceStream(prefix+"InvoiceDataSet.xsd")
            ?? throw new InvalidOperationException("Invoice dataset schema missing.");
        using var template=assembly.GetManifestResourceStream(prefix+resource+".rdlc")
            ?? throw new InvalidOperationException("Invoice RDLC template missing.");
        using var data=new DataSet();
        data.ReadXmlSchema(schema);
        var table=data.Tables["InvoiceLines"]!;
        foreach(var line in model.Lines)
        {
            var summary=line.BatterySummary();
            var suffix=summary.Length==0?"":"\n"+summary;
            table.Rows.Add(line.ProductCode,(preferences.ShowArabicName?line.ProductName:line.EnglishName??line.ProductName)+suffix,
                line.UnitCode,line.Quantity,line.Rate,line.Discount,line.TaxAmount,line.Total,
                (line.EnglishName ?? line.ProductName)+suffix,kind==PrintKind.A4 || preferences.ShowArabicName ? line.ArabicName : null,
                line.NetAmount,line.TaxRate,line.BrandEnglish,line.BrandArabic);
        }
        var header = data.Tables["InvoiceHeader"]!.NewRow();
        header["Logo"] = (object?)CompanyLogoFiles.ReadPath(branch.LogoPath) ?? DBNull.Value;
        var invoice=model.Invoice;
        var vehicle=invoice.VehicleLabel==null?"":"\n"+invoice.VehicleLabel;
        if (resource == "InvoiceA4")
        {
            header["BranchName"] = branch.Name;
            header["ArabicName"] = branch.ArabicName ?? "";
            header["Phone"] = branch.Phone ?? "";
            header["Address"] = branch.Address ?? "";
            header["InvoiceNumber"] = invoice.Number;
            header["InvoiceDate"] = invoice.PostedUtc.AddHours(3);
            header["Customer"] = (invoice.CustomerName ?? "Walk-in / نقدي")+vehicle;
            header["Mobile"] = preferences.ShowCustomerMobile ? invoice.CustomerMobile ?? "" : "";
            header["CustomerAddress"] = customerAddress ?? "";
            header["Salesman"] = invoice.Cashier;
            header["Payment"] = string.Join(" / ", model.Payments.Where(p => p.Amount > 0).Select(p => p.PaymentCode).Distinct());
            header["Advance"] = invoice.AdvanceAllocated;
            header["Total"] = invoice.Total;
            header["Received"] = invoice.Paid;
            header["Balance"] = invoice.Due;
            header["Returned"] = invoice.ReturnedAmount;
            header["Cancelled"] = invoice.Cancelled;
            header["WordsEn"] = DinarWords.Format(invoice.Total, false);
            header["WordsAr"] = DinarWords.Format(invoice.Total, true);
            header["MessageEn"] = preferences.InvoiceMessageEn ?? "";
            header["MessageAr"] = preferences.InvoiceMessageAr ?? "";
            header["PrintedBy"] = printedBy;
        }
        header.Table.Rows.Add(header);
        using var report=new LocalReport();
        report.LoadReportDefinition(template);
        foreach(DataTable source in data.Tables) report.DataSources.Add(new ReportDataSource(source.TableName,source));
        if (resource == "InvoiceA4") return report.Render("PDF");
        var totals=UiText.Pick("Subtotal","الإجمالي قبل الخصم")+": "+model.Lines.Sum(x=>x.NetAmount+x.Discount).ToString(fmt)+currency+" | "+
            UiText.Pick("Discount","الخصم")+": "+model.Lines.Sum(x=>x.Discount).ToString(fmt)+currency+" | "+
            UiText.Pick("Taxable","الخاضع للضريبة")+": "+model.Lines.Sum(x=>x.NetAmount).ToString(fmt)+currency+" | "+
            UiText.Pick("VAT","الضريبة")+": "+model.Lines.Sum(x=>x.TaxAmount).ToString(fmt)+currency+"\n"+
            UiText.Pick("Total","الإجمالي")+": "+invoice.Total.ToString(fmt)+currency+" | "+
            UiText.Pick("Paid","المدفوع")+": "+invoice.Paid.ToString(fmt)+currency+" | "+
            UiText.Pick("Due","المتبقي")+": "+invoice.Due.ToString(fmt)+currency+(invoice.ReturnNumber!=null?"\n"+UiText.Pick("Returned","المرتجع")+": "+invoice.ReturnedAmount.ToString(fmt)+currency+" | "+UiText.Pick("Net invoice","صافي الفاتورة")+": "+invoice.NetTotal.ToString(fmt)+currency:"");
        report.SetParameters([
            new("Title",invoice.JobCardId.HasValue?UiText.Pick("Workshop invoice","فاتورة الورشة"):UiText.Pick("Sales invoice","فاتورة مبيعات")),
            new("Company",UiText.Arabic && !string.IsNullOrWhiteSpace(branch.ArabicName) ? branch.ArabicName : branch.Name),
            new("Branch",UiText.Pick("Branch code","رمز الفرع")+": "+branch.Code),
            new("Contact",string.Join(" · ",new[]{branch.Phone,branch.Address}.Where(x=>!string.IsNullOrWhiteSpace(x)))),
            new("Invoice",invoice.Number+" · "+invoice.PostedUtc.AddHours(3).ToString("dd-MM-yyyy HH:mm")),
            new("Customer",UiText.Pick("Customer","العميل")+": "+(invoice.CustomerName??UiText.Pick("Walk-in","نقدي"))+(preferences.ShowCustomerMobile?" "+invoice.CustomerMobile:"")+vehicle),
            new("Cashier",UiText.Pick("Cashier","أمين الصندوق")+": "+invoice.Cashier+" / "+invoice.Terminal),
            new("Totals",totals),
            new("Payments",string.Join(" | ",model.Payments.Select(x=>SaleText.Entry(x.EntryKind)+" "+x.PaymentCode+" "+x.Amount.ToString(fmt)+currency+(x.CashReceived.HasValue && x.ChangeAmount.HasValue?" | "+UiText.Pick("Cash received","النقد المستلم")+": "+x.CashReceived.Value.ToString(fmt)+currency+" | "+UiText.Pick("Change return","الباقي للعميل")+": "+x.ChangeAmount.Value.ToString(fmt)+currency:"")))+(invoice.AdvanceAllocated>0?" | "+UiText.Pick("Advance allocated","دفعة مقدمة مخصصة")+" "+invoice.AdvanceAllocated.ToString(fmt)+currency:"")),
            new("Direction",UiText.Arabic?"RTL":"LTR"),new("AmountFormat",fmt),new("ShowVatDetails",preferences.ShowVatDetails?"True":"False"),
            new("Code",UiText.Get("Code")),new("Description",UiText.Pick("Description","الوصف")),new("Unit",UiText.Get("Unit")),
            new("Quantity",UiText.Pick("Qty","الكمية")),new("Rate",UiText.Pick("Rate","السعر")),new("Discount",UiText.Pick("Discount","الخصم")),
            new("Tax",preferences.ShowVatDetails?UiText.Pick("VAT","الضريبة"):""),new("Total",UiText.Pick("Total","الإجمالي")),
            new("NoRows",UiText.Get("No records found.")),new("NetLabel",UiText.Pick("Net","الصافي")),
            new("PrintInfo",(kind==PrintKind.A4?UiText.Pick("Printed by","طبع بواسطة"):UiText.Pick("Prepared by","جهزه"))+": "+printedBy+(kind==PrintKind.A4?" | "+UiText.Pick("Print date","تاريخ الطباعة")+": ":" · ")+DateTime.UtcNow.AddHours(3).ToString("dd-MM-yyyy HH:mm")+(string.IsNullOrWhiteSpace(UiText.Arabic?preferences.InvoiceMessageAr:preferences.InvoiceMessageEn)?"":"\n"+(UiText.Arabic?preferences.InvoiceMessageAr:preferences.InvoiceMessageEn)))
        ]);
        return report.Render("PDF");
    }
}
