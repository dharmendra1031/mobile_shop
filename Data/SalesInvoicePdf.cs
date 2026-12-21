using System.Data;
using Garage_spare_parts.Models;
using Microsoft.Reporting.NETCore;

namespace Garage_spare_parts.Data;

public static class SalesInvoicePdf
{
    public static byte[] Render(SaleDetail model,Branch branch,string printedBy,GeneralPreferences? preferences=null,string? customerAddress=null,string? customerCode=null)
    {
        preferences??=new GeneralPreferences();
        var assembly=typeof(SalesInvoicePdf).Assembly;
        const string prefix="Garage_spare_parts.Reports.";
        using var schema=assembly.GetManifestResourceStream(prefix+"InvoiceDataSet.xsd")
            ?? throw new InvalidOperationException("Invoice dataset schema missing.");
        using var template=assembly.GetManifestResourceStream(prefix+"InvoiceA4.rdlc")
            ?? throw new InvalidOperationException("Invoice RDLC template missing.");
        using var data=new DataSet();
        data.ReadXmlSchema(schema);
        var table=data.Tables["InvoiceLines"]!;
        foreach(var line in model.Lines)
        {
            var summary=line.BatterySummary();
            var suffix=summary.Length==0?"":"\n"+summary;
            // Product descriptions are captured on posting; a historical invoice without one stays blank.
            table.Rows.Add(line.ProductCode,(line.ProductDescription??"")+suffix,
                line.UnitName??line.UnitCode,line.Quantity,line.Rate,line.Discount,line.TaxAmount,line.Total,
                line.EnglishName ?? line.ProductName,line.ArabicName,
                line.NetAmount,line.TaxRate,line.BrandEnglish,line.BrandArabic);
        }
        var header = data.Tables["InvoiceHeader"]!.NewRow();
        header["Logo"] = DBNull.Value;
        var invoice=model.Invoice;
        header["BranchName"] = branch.Name;
        header["ArabicName"] = branch.ArabicName ?? "";
        header["Phone"] = branch.Phone ?? "";
        header["Address"] = branch.Address ?? "";
        header["InvoiceNumber"] = invoice.Number;
        header["InvoiceDate"] = invoice.PostedUtc.AddHours(3);
        header["PrintedOn"] = DateTime.UtcNow.AddHours(3);
        header["CustomerCode"] = customerCode ?? "";
        header["BranchCode"] = branch.Code;
        header["Customer"] = invoice.CustomerName ?? "Walk-in / نقدي";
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
        header.Table.Rows.Add(header);
        using var report=new LocalReport();
        report.LoadReportDefinition(template);
        foreach(DataTable source in data.Tables) report.DataSources.Add(new ReportDataSource(source.TableName,source));
        return report.Render("PDF");
    }
}
