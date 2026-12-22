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
            // Keep each saved battery field separate from the product description.
            List<BatteryUnitInput> extraUnits=string.IsNullOrEmpty(line.ExtraBatteryUnits)?[]:
                System.Text.Json.JsonSerializer.Deserialize<List<BatteryUnitInput>>(line.ExtraBatteryUnits) ?? [];
            var extraDetails=string.Join("\n",extraUnits.Select(unit=>string.Join(" | ",new string?[]{
                string.IsNullOrWhiteSpace(unit.BatterySerial)?null:"Serial No.: "+unit.BatterySerial,
                unit.InstallationDate is DateOnly date?"Installed: "+date.ToString("yyyy-MM-dd",System.Globalization.CultureInfo.InvariantCulture):null,
                unit.WarrantyMonths is short months?$"Warranty: {months} mo / شهر":null
            }.Where(x=>x!=null))).Where(x=>x.Length>0));
            table.Rows.Add(line.ProductCode,line.ProductDescription??"",
                line.UnitName??line.UnitCode,line.Quantity,line.Rate,line.Discount,line.TaxAmount,line.Total,
                line.EnglishName ?? line.ProductName,line.ArabicName,
                line.NetAmount,line.TaxRate,line.BrandEnglish,line.BrandArabic,
                line.BatterySerial,line.InstallationDate?.ToString("yyyy-MM-dd",System.Globalization.CultureInfo.InvariantCulture),
                line.WarrantyMonths,extraDetails,line.OldBatteryIdentity,line.OldBatteryQuantity,line.ExchangeCredit,line.MobileSummary());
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
