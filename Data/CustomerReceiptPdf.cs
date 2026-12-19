using System.Data;
using Garage_spare_parts.Models;
using Microsoft.Reporting.NETCore;

namespace Garage_spare_parts.Data;

public static class CustomerReceiptPdf
{
    public static byte[] Render(CustomerReceiptPrintRow receipt,CompanyProfile? company,Branch branch,string printedBy)
    {
        if(receipt.Amount<=0 || string.IsNullOrWhiteSpace(receipt.Number) || string.IsNullOrWhiteSpace(receipt.InvoiceNumber)
            || receipt.IsReversal && string.IsNullOrWhiteSpace(receipt.OriginalNumber))
            throw new ArgumentException("Invalid posted receipt.",nameof(receipt));
        var assembly=typeof(CustomerReceiptPdf).Assembly;
        const string prefix="Garage_spare_parts.Reports.";
        using var schema=assembly.GetManifestResourceStream(prefix+"CustomerReceiptDataSet.xsd")
            ?? throw new InvalidOperationException("Receipt dataset missing.");
        using var template=assembly.GetManifestResourceStream(prefix+"CustomerReceiptA4.rdlc")
            ?? throw new InvalidOperationException("Receipt RDLC missing.");
        using var data=new DataSet();
        data.ReadXmlSchema(schema);
        data.Tables["ReceiptHeader"]!.Rows.Add((object?)CompanyLogoFiles.Read(company)??DBNull.Value,receipt.IsReversal?-receipt.Amount:receipt.Amount);
        using var report=new LocalReport();
        report.LoadReportDefinition(template);
        var table=data.Tables["ReceiptHeader"]!;
        report.DataSources.Add(new ReportDataSource(table.TableName,table));
        string Label(string en,string ar,string? value)=>UiText.Pick(en,ar)+": "+(value??"—");
        var status=receipt.IsReversal?Label("Reverses","عكس المستند",receipt.OriginalNumber):
            receipt.ReversalNumber!=null?Label("Reversed by","عكس بواسطة",receipt.ReversalNumber):UiText.Pick("Posted receipt","سند قبض مرحل");
        if(receipt.ReturnNumber!=null) status+="\n"+Label("Latest invoice return","آخر مرتجع للفاتورة",receipt.ReturnNumber);
        report.SetParameters([
            new("Title",receipt.IsReversal?UiText.Pick("Customer receipt reversal","عكس سند قبض العميل"):UiText.Pick("Customer payment receipt","سند قبض العميل")),
            new("Company",(UiText.Arabic?company?.ArabicName:company?.Name)??company?.Name??"Automotive ERP"),
            new("Branch",UiText.Pick("Branch","الفرع")+": "+((UiText.Arabic?branch.ArabicName:branch.Name)??branch.Name)),
            new("Contact",string.Join(" · ",new[]{company?.Address,company?.Phone,company?.Email,company?.TaxNumber,branch.Phone,branch.Address}.Where(x=>!string.IsNullOrWhiteSpace(x)))),
            new("Receipt",Label("Receipt no.","رقم السند",receipt.Number)+" · "+receipt.PostedUtc.AddHours(3).ToString("dd-MM-yyyy HH:mm")),
            new("Invoice",Label("Original invoice","الفاتورة الأصلية",receipt.InvoiceNumber)),
            new("Customer",Label("Customer","العميل",receipt.CustomerName)+" "+receipt.CustomerMobile),
            new("Method",Label("Payment method","طريقة الدفع",receipt.PaymentCode)),
            new("Reference",Label("Reference","المرجع",receipt.Reference)),
            new("AmountLabel",receipt.IsReversal?UiText.Pick("Reversed amount (KD)","المبلغ المعكوس (د.ك)"):UiText.Pick("Received amount (KD)","المبلغ المقبوض (د.ك)")),
            new("Status",status),
            new("PostedBy",Label("Posted by","رحل بواسطة",receipt.PostedBy)),
            new("PrintInfo",Label("Printed by","طبع بواسطة",printedBy)+" | "+UiText.Pick("Print date","تاريخ الطباعة")+": "+DateTime.UtcNow.AddHours(3).ToString("dd-MM-yyyy HH:mm")),
            new("Direction",UiText.Arabic?"RTL":"LTR")
        ]);
        return report.Render("PDF");
    }
}
