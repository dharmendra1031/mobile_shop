using System.Data;
using Garage_spare_parts.Models;
using Microsoft.Reporting.NETCore;

namespace Garage_spare_parts.Data;

public sealed class PurchaseOrderPrintSource
{
    public string? SupplierCode { get; set; }
    public string? SupplierMobile { get; set; }
    public string? SupplierAddress { get; set; }
    public string? CreatedBy { get; set; }
    public string? ApprovedBy { get; set; }
    public DateTime CreatedUtc { get; set; }
}

public static class PurchaseOrderPdf
{
    public static byte[] Render(PurchaseRow order,PurchaseOrderPrintSource source,
        IReadOnlyList<DirectPurchasePrintLine> rows,decimal discount,CompanyProfile? company,Branch branch,string printedBy)
    {
        var assembly=typeof(PurchaseOrderPdf).Assembly;
        const string prefix="Garage_spare_parts.Reports.";
        using var schema=assembly.GetManifestResourceStream(prefix+"PurchaseOrderDataSet.xsd")
            ??throw new InvalidOperationException("Purchase order dataset missing.");
        using var layout=assembly.GetManifestResourceStream(prefix+"PurchaseOrderA4.rdlc")
            ??throw new InvalidOperationException("Purchase order RDLC missing.");
        using var data=new DataSet();
        data.ReadXmlSchema(schema);
        var details=data.Tables["PurchaseLines"]!;
        static string Two(string? first,string? second)
        {
            if(string.IsNullOrWhiteSpace(first))return second??"";
            return string.IsNullOrWhiteSpace(second)||first==second?first:first+"\n"+second;
        }
        decimal? salesTotal=rows.All(x=>x.SalePrice.HasValue)?0m:null;
        for(var i=0;i<rows.Count;i++)
        {
            var x=rows[i];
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
        header["SupplierName"]=order.SupplierName;
        header["SupplierCode"]=source.SupplierCode??"";
        header["SupplierMobile"]=source.SupplierMobile??"";
        header["SupplierAddress"]=source.SupplierAddress??"";
        header["SupplierReference"]=order.SupplierReference??"";
        header["OrderDate"]=order.DocumentDate.ToDateTime(TimeOnly.MinValue);
        header["OrderNo"]=order.Number;
        header["CreatedDate"]=source.CreatedUtc.AddHours(3);
        header["PrintedOn"]=DateTime.UtcNow.AddHours(3);
        header["OrderStatus"]=order.DisplayStatus();
        header["PaymentTerms"]=order.PaymentTerms??"";
        header["ApprovedBy"]=source.ApprovedBy??"—";
        header["CreatedBy"]=source.CreatedBy??"";
        header["PrintedBy"]=printedBy;
        header["NetCost"]=rows.Sum(x=>x.NetCost);
        header["Vat"]=rows.Sum(x=>x.TaxAmount);
        header["OrderTotal"]=order.Total;
        header["NetSale"]=(object?)salesTotal??DBNull.Value;
        header["Discount"]=discount;
        header["QuantityTotal"]=rows.Sum(x=>x.Quantity);
        header["GrossCost"]=rows.Sum(x=>x.NetCost)+discount;
        header["WordsEn"]=DinarWords.Format(order.Total,false);
        header["WordsAr"]=DinarWords.Format(order.Total,true);
        header.Table.Rows.Add(header);
        using var report=new LocalReport();
        report.LoadReportDefinition(layout);
        foreach(DataTable table in data.Tables)report.DataSources.Add(new ReportDataSource(table.TableName,table));
        return report.Render("PDF");
    }
}
