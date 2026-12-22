using System.Data;
using Garage_spare_parts.Models;
using Microsoft.Reporting.NETCore;

namespace Garage_spare_parts.Data;

public static class StockTransferPdf
{
    public static byte[] Render(StockVoucherRow voucher,IReadOnlyList<TransferPrintLine> lines,
        CompanyProfile? company,Branch source,Branch target,string printedBy,bool canViewCost)
    {
        var assembly=typeof(StockTransferPdf).Assembly;
        const string prefix="Garage_spare_parts.Reports.";
        using var schema=assembly.GetManifestResourceStream(prefix+"StockTransferDataSet.xsd")
            ??throw new InvalidOperationException("Transfer dataset missing.");
        using var layout=assembly.GetManifestResourceStream(prefix+(canViewCost?"StockTransferA4.rdlc":"StockTransferNoCostA4.rdlc"))
            ??throw new InvalidOperationException("Transfer RDLC missing.");
        using var data=new DataSet();
        data.ReadXmlSchema(schema);
        var items=data.Tables["TransferLines"]!;
        static string Two(string? a,string? b)=>string.IsNullOrWhiteSpace(a)?b??"":string.IsNullOrWhiteSpace(b)||a==b?a:a+"\n"+b;
        for(var i=0;i<lines.Count;i++)
        {
            var line=lines[i];
            decimal? lineCost=canViewCost?line.LineCost:null;
            decimal? unitCost=lineCost.HasValue && line.Quantity>0?decimal.Round(lineCost.Value/line.Quantity,3,MidpointRounding.AwayFromZero):null;
            items.Rows.Add(i+1,line.ItemCode,Two(line.Brand,line.BrandArabic),Two(line.PartNumber,line.ArabicPartNumber),
                line.Unit,line.Quantity,1m,(object?)unitCost??DBNull.Value,line.SellingPrice,(object?)lineCost??DBNull.Value);
        }
        var header=data.Tables["TransferHeader"]!.NewRow();
        header["CompanyName"]=string.IsNullOrWhiteSpace(company?.Name)?source.Name:company.Name;
        header["CompanyArabic"]=string.IsNullOrWhiteSpace(company?.ArabicName)?source.ArabicName??"":company.ArabicName;
        header["BranchCode"]=source.Code;
        header["BranchName"]=Two(source.Name,source.ArabicName);
        header["BranchAddress"]=source.Address??company?.Address??"";
        header["BranchPhone"]=source.Phone??company?.Phone??"";
        header["TargetCode"]=target.Code;
        header["TargetName"]=Two(target.Name,target.ArabicName);
        header["Year"]=voucher.PostedUtc.AddHours(3).Year;
        header["TransactionNo"]=voucher.Number;
        header["TransactionDate"]=voucher.PostedUtc.AddHours(3);
        header["Status"]=voucher.Reversed?"Fully reversed / معكوس بالكامل":voucher.HasReversals?"Partially reversed / معكوس جزئياً":"Posted / مرحل";
        header["Notes"]=voucher.Note;
        header["TotalCost"]=canViewCost && lines.Count>0 && lines.All(x=>x.LineCost.HasValue)?(object)lines.Sum(x=>x.LineCost!.Value):DBNull.Value;
        header["CreatedBy"]=voucher.UserName??"";
        header["PrintedBy"]=printedBy;
        header["PrintedOn"]=DateTime.UtcNow.AddHours(3);
        header.Table.Rows.Add(header);
        using var report=new LocalReport();
        report.LoadReportDefinition(layout);
        foreach(DataTable table in data.Tables)report.DataSources.Add(new ReportDataSource(table.TableName,table));
        return report.Render("PDF");
    }
}
