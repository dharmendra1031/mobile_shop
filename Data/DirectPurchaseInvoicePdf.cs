using System.Data;
using Garage_spare_parts.Models;
using Microsoft.Reporting.NETCore;

namespace Garage_spare_parts.Data;

// Print-only projections. No sale-price or cost values are written to the database.
public sealed class DirectPurchasePrintSource
{
    public string? SupplierCode { get; set; }
    public string? SupplierMobile { get; set; }
    public string? SupplierAddress { get; set; }
    public string? PaymentTerms { get; set; }
    public string? CreatedBy { get; set; }
    public DateTime PostedUtc { get; set; }
}
public sealed class DirectPurchasePrintLine
{
    public int OrderLineId { get; set; }
    public string? Barcode { get; set; }
    public string? Brand { get; set; }
    public string? BrandArabic { get; set; }
    public string PartNumber { get; set; }="";
    public string? ArabicPartNumber { get; set; }
    public string Unit { get; set; }="";
    public decimal Quantity { get; set; }
    public decimal CostPrice { get; set; }
    public decimal? SalePrice { get; set; }
    public decimal NetCost { get; set; }
    public decimal TaxAmount { get; set; }
}

public static class DirectPurchaseInvoicePdf
{
    public static byte[] Render(PurchaseInvoiceRow invoice,DirectPurchasePrintSource source,
        IReadOnlyList<DirectPurchasePrintLine> lines,CompanyProfile? company,Branch branch,string printedBy)
    {
        var assembly=typeof(DirectPurchaseInvoicePdf).Assembly;
        const string prefix="Garage_spare_parts.Reports.";
        using var schema=assembly.GetManifestResourceStream(prefix+"DirectPurchaseInvoiceDataSet.xsd")
            ??throw new InvalidOperationException("Direct purchase dataset missing.");
        using var layout=assembly.GetManifestResourceStream(prefix+"DirectPurchaseInvoiceA4.rdlc")
            ??throw new InvalidOperationException("Direct purchase RDLC missing.");
        using var data=new DataSet();
        data.ReadXmlSchema(schema);
        var details=data.Tables["PurchaseLines"]!;
        static string Two(string? first,string? second)
        {
            if(string.IsNullOrWhiteSpace(first))return second??"";
            return string.IsNullOrWhiteSpace(second)||first==second?first:first+"\n"+second;
        }
        decimal? salesTotal=lines.All(x=>x.SalePrice.HasValue)?0m:null;
        for(var i=0;i<lines.Count;i++)
        {
            var x=lines[i];
            decimal? sale=x.SalePrice is decimal rate?decimal.Round(x.Quantity*rate,3,MidpointRounding.AwayFromZero):null;
            if(salesTotal.HasValue&&sale.HasValue)salesTotal+=sale;
            details.Rows.Add(i+1,x.Barcode,Two(x.Brand,x.BrandArabic),Two(x.PartNumber,x.ArabicPartNumber),
                x.Unit,x.Quantity,x.CostPrice,x.SalePrice,x.NetCost,sale);
        }
        var header=data.Tables["PurchaseHeader"]!.NewRow();
        header["CompanyName"]=string.IsNullOrWhiteSpace(company?.Name)?branch.Name:company.Name;
        header["CompanyArabic"]=string.IsNullOrWhiteSpace(company?.ArabicName)?branch.ArabicName??"":company.ArabicName;
        header["BranchCode"]=branch.Code;
        header["BranchName"]=branch.Name;
        header["BranchAddress"]=branch.Address??company?.Address??"";
        header["BranchPhone"]=branch.Phone??company?.Phone??"";
        header["SupplierName"]=invoice.SupplierName;
        header["SupplierCode"]=source.SupplierCode??"";
        header["SupplierMobile"]=source.SupplierMobile??"";
        header["SupplierAddress"]=source.SupplierAddress??"";
        header["SupplierInvoice"]=invoice.SupplierReference;
        header["InvoiceDate"]=invoice.InvoiceDate.ToDateTime(TimeOnly.MinValue);
        header["TransactionNo"]=invoice.Number;
        header["TransactionDate"]=source.PostedUtc.AddHours(3);
        header["PrintedOn"]=DateTime.UtcNow.AddHours(3);
        header["ReceiptNo"]=invoice.ReceiptNumber;
        header["InvoiceType"]=source.PaymentTerms??"";
        header["DueDate"]=invoice.DueDate is DateOnly due?(object)due.ToDateTime(TimeOnly.MinValue):DBNull.Value;
        header["CreatedBy"]=source.CreatedBy??"";
        header["PrintedBy"]=printedBy;
        header["NetCost"]=lines.Sum(x=>x.NetCost);
        header["Vat"]=lines.Sum(x=>x.TaxAmount);
        header["InvoiceTotal"]=invoice.Total;
        header["NetSale"]=(object?)salesTotal??DBNull.Value;
        header["Paid"]=invoice.Paid;
        header["Returned"]=invoice.Returned;
        header["Outstanding"]=invoice.Outstanding;
        header["WordsEn"]=DinarWords.Format(invoice.Total,false);
        header["WordsAr"]=DinarWords.Format(invoice.Total,true);
        header.Table.Rows.Add(header);
        using var report=new LocalReport();
        report.LoadReportDefinition(layout);
        foreach(DataTable table in data.Tables)report.DataSources.Add(new ReportDataSource(table.TableName,table));
        return report.Render("PDF");
    }
}
