using System.Data;
using Garage_spare_parts.Models;
using Microsoft.Reporting.NETCore;

namespace Garage_spare_parts.Data;

// Purchase quotation/order print layout only. All amounts and units come from the saved document.
internal static class PurchaseDocumentPdf
{
    private static string T(string en,string ar)=>UiText.Pick(en,ar);
    private static string Money(decimal value)=>value.ToString("N3");

    public static byte[] Render(PurchaseRow document,IReadOnlyList<PurchaseLineRow> lines,
        CompanyProfile? company,Branch branch,string printedBy)
    {
        using var template=typeof(PurchaseDocumentPdf).Assembly.GetManifestResourceStream("Garage_spare_parts.Reports.PurchaseDocument.rdlc")
            ?? throw new InvalidOperationException("Purchase document RDLC missing.");
        using var rows=new DataTable("StatementRows");
        foreach(var name in new[]{"Serial","Sku","Barcode","Product","Unit","Quantity","Rate","Discount","NetAmount","Vat","LineTotal"})
            rows.Columns.Add(name,typeof(string));
        for(var i=0;i<lines.Count;i++)
        {
            var line=lines[i];
            rows.Rows.Add((i+1).ToString(),line.ProductCode,string.IsNullOrWhiteSpace(line.Barcode)?"—":line.Barcode,
                line.ProductName,line.UnitCode,line.Quantity.ToString("N3"),Money(line.Rate),Money(line.Discount),
                Money(line.NetAmount),Money(line.TaxAmount),Money(line.Total));
        }
        using var header=new DataTable("StatementHeader");
        header.Columns.Add("Logo",typeof(byte[]));
        header.Rows.Add((object?)CompanyLogoFiles.Read(company)??DBNull.Value);
        using var report=new LocalReport();
        report.LoadReportDefinition(template);
        report.DataSources.Add(new ReportDataSource(rows.TableName,rows));
        report.DataSources.Add(new ReportDataSource(header.TableName,header));

        var companyName=(UiText.Arabic?company?.ArabicName:company?.Name)??company?.Name??"Automotive ERP";
        var branchName=(UiText.Arabic?branch.ArabicName:branch.Name)??branch.Name;
        var contacts=string.Join(" · ",new[]{company?.Address,company?.Phone,company?.Email,company?.TaxNumber,branch.Phone,branch.Address}
            .Where(x=>!string.IsNullOrWhiteSpace(x)));
        var details=new List<string>();
        if(!string.IsNullOrWhiteSpace(document.SupplierReference)) details.Add(T("Supplier reference","مرجع المورد")+": "+document.SupplierReference);
        if(!string.IsNullOrWhiteSpace(document.PaymentTerms)) details.Add(T("Payment terms","شروط الدفع")+": "+document.PaymentTerms);
        if(document.ValidUntil.HasValue) details.Add(T("Valid until","صالح حتى")+": "+document.ValidUntil.Value.ToString("dd-MM-yyyy"));
        if(!string.IsNullOrWhiteSpace(document.Note)) details.Add(document.Note);
        var net=lines.Sum(x=>x.NetAmount);
        var discount=lines.Sum(x=>x.Discount);
        report.SetParameters([
            new("Title",PurchaseText.Kind(document.Kind)+" — "+document.Number),
            new("Company",string.Join("\n",new[]{companyName,T("Branch","الفرع")+": "+branchName,contacts}.Where(x=>!string.IsNullOrWhiteSpace(x)))),
            new("Period",T("Date","التاريخ")+": "+document.DocumentDate.ToString("dd-MM-yyyy")+"   |   "+
                T("Supplier","المورد")+": "+document.SupplierName+"   |   "+T("Status","الحالة")+": "+document.DisplayStatus()),
            new("Scope",string.Join(" | ",details)),
            new("NoRows",UiText.Get("No records found.")),
            new("Direction",UiText.Arabic?"RTL":"LTR"),
            new("PrintInfo",T("Printed by","طبع بواسطة")+": "+printedBy+" | "+T("Print date","تاريخ الطباعة")+": "+DateTime.UtcNow.AddHours(3).ToString("dd-MM-yyyy HH:mm")),
            new("SerialLabel",T("Sr.","م")),
            new("SkuLabel",T("SKU","رمز الصنف")),
            new("BarcodeLabel",T("Barcode*","الباركود*")),
            new("ProductLabel",T("Model Number","رقم الموديل")),
            new("UnitLabel",T("Unit","الوحدة")),
            new("QuantityLabel",T("Qty","الكمية")),
            new("RateLabel",T("Rate (KD)","السعر (د.ك)")),
            new("DiscountLabel",T("Disc. (KD)","الخصم (د.ك)")),
            new("NetAmountLabel",T("Net (KD)","الصافي (د.ك)")),
            new("VatLabel",T("VAT (KD)","الضريبة (د.ك)")),
            new("LineTotalLabel",T("Total (KD)","الإجمالي (د.ك)")),
            new("SummaryLabels",string.Join("\n",T("Subtotal","المجموع الفرعي"),T("Discount","الخصم"),
                T("Net amount","الصافي"),T("VAT","الضريبة"),T("Grand total (KD)","الإجمالي (د.ك)"))),
            new("SummaryValues",string.Join("\n",Money(net+discount),Money(discount),Money(net),Money(lines.Sum(x=>x.TaxAmount)),Money(document.Total))),
            new("Signatures",T("Prepared by","أعده")+": ____________________     "+T("Authorized by","اعتمده")+": ____________________"+
                "\n"+T("* Barcode from current product master.","* الباركود من بيانات الصنف الحالية."))
        ]);
        return A4ReportFrame.Add(report.Render("PDF"));
    }
}
