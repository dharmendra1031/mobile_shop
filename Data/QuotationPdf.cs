using System.Data;
using Garage_spare_parts.Models;
using Microsoft.Reporting.NETCore;

namespace Garage_spare_parts.Data;

public static class QuotationPdf
{
    // Check a supplied snapshot; never calculate new prices, allocate discounts or post a document.
    public static void Validate(QuotationPrintSnapshot quote)
    {
        static bool Amount(decimal value)=>value>=0 && value<=999999999999999.999m && value==decimal.Round(value,3);
        static decimal Gross(QuotationPrintLine line)=>decimal.Round(line.Quantity*line.Rate,3,MidpointRounding.AwayFromZero);
        if(string.IsNullOrWhiteSpace(quote.Number) || string.IsNullOrWhiteSpace(quote.CustomerCode) ||
            string.IsNullOrWhiteSpace(quote.CustomerName) || quote.ValidUntil<quote.Date || !Enum.IsDefined(quote.Status) ||
            quote.Lines.Count is <1 or >100 ||
            !new[]{quote.Subtotal,quote.LineDiscount,quote.QuotationDiscount,quote.Taxable,quote.TaxAmount,quote.GrandTotal}.All(Amount))
            throw new ArgumentException("Invalid quotation print snapshot.",nameof(quote));
        foreach(var line in quote.Lines)
        {
            if(string.IsNullOrWhiteSpace(line.Code) || string.IsNullOrWhiteSpace(line.Description) ||
                string.IsNullOrWhiteSpace(line.Unit) || line.Quantity<=0 || line.Quantity>999999999m ||
                line.Rate>999999999m || !new[]{line.Quantity,line.Rate,line.Discount,line.Tax,line.Total}.All(Amount))
                throw new ArgumentException("Invalid quotation line.",nameof(quote));
            var gross=Gross(line);
            if(!Amount(gross) || line.Discount>gross || line.Total<line.Tax || line.Total-line.Tax>gross-line.Discount)
                throw new ArgumentException("Quotation line amounts do not reconcile.",nameof(quote));
        }
        if(quote.Lines.Sum(Gross)!=quote.Subtotal || quote.Lines.Sum(x=>x.Discount)!=quote.LineDiscount ||
            quote.Subtotal-quote.LineDiscount-quote.QuotationDiscount!=quote.Taxable ||
            quote.Lines.Sum(x=>x.Tax)!=quote.TaxAmount || quote.Taxable+quote.TaxAmount!=quote.GrandTotal ||
            quote.Lines.Sum(x=>x.Total)!=quote.GrandTotal)
            throw new ArgumentException("Quotation totals do not reconcile.",nameof(quote));
    }

    public static byte[] Render(QuotationPrintSnapshot quote,CompanyProfile? company,Branch branch,string printedBy)
    {
        Validate(quote);
        const string prefix="Garage_spare_parts.Reports.";
        var assembly=typeof(QuotationPdf).Assembly;
        using var schema=assembly.GetManifestResourceStream(prefix+"QuotationDataSet.xsd")
            ?? throw new InvalidOperationException("Quotation dataset missing.");
        using var definition=assembly.GetManifestResourceStream(prefix+"QuotationA4.rdlc")
            ?? throw new InvalidOperationException("Quotation RDLC missing.");
        using var data=new DataSet();
        data.ReadXmlSchema(schema);
        data.Tables["QuotationHeader"]!.Rows.Add((object?)CompanyLogoFiles.Read(company)??DBNull.Value,quote.Subtotal,quote.LineDiscount,
            quote.QuotationDiscount,quote.Taxable,quote.TaxAmount,quote.GrandTotal);
        foreach(var line in quote.Lines)
            data.Tables["QuotationLines"]!.Rows.Add(line.Code,line.Barcode,line.Description,line.Unit,line.Quantity,line.Rate,line.Discount,line.Tax,line.Total);
        using var report=new LocalReport();
        report.LoadReportDefinition(definition);
        foreach(DataTable table in data.Tables) report.DataSources.Add(new ReportDataSource(table.TableName,table));
        var status=quote.Status switch
        {
            QuotationStatus.Draft=>UiText.Pick("Draft","مسودة"),
            QuotationStatus.Sent=>UiText.Pick("Sent","مرسل"),
            QuotationStatus.Approved=>UiText.Pick("Approved","معتمد"),
            QuotationStatus.Rejected=>UiText.Pick("Rejected","مرفوض"),
            QuotationStatus.Expired=>UiText.Pick("Expired","منتهي الصلاحية"),
            QuotationStatus.Converted=>UiText.Pick("Converted","محول إلى فاتورة"),
            QuotationStatus.Cancelled=>UiText.Pick("Cancelled","ملغى"),
            _=>throw new ArgumentOutOfRangeException(nameof(quote.Status))
        };
        string Join(params string?[] values)=>string.Join(" · ",values.Where(x=>!string.IsNullOrWhiteSpace(x)));
        report.SetParameters([
            new("Title",UiText.Pick("Customer quotation","عرض سعر للعميل")),
            new("Company",(UiText.Arabic?company?.ArabicName:company?.Name)??company?.Name??"Automotive ERP"),
            new("Branch",UiText.Pick("Branch","الفرع")+": "+((UiText.Arabic?branch.ArabicName:branch.Name)??branch.Name)),
            new("Contact",Join(company?.Address,company?.Phone,company?.Email,company?.TaxNumber,branch.Phone,branch.Address)),
            new("Quotation",quote.Number+" · "+quote.Date.ToString("dd-MM-yyyy")),
            new("Validity",UiText.Pick("Valid until","صالح حتى")+": "+quote.ValidUntil.ToString("dd-MM-yyyy")),
            new("Customer",Join(quote.CustomerCode,quote.CustomerName,quote.Mobile,quote.Email,quote.Address)),
            new("Vehicle",quote.Vehicle??""),new("Status",status),new("Approval",quote.Approval??""),
            new("SubtotalLabel",UiText.Pick("Subtotal","الإجمالي قبل الخصم")),
            new("LineDiscountLabel",UiText.Pick("Line discount","خصم الأصناف")),
            new("QuotationDiscountLabel",UiText.Pick("Quotation discount","خصم العرض")),
            new("TaxableLabel",UiText.Pick("Taxable","الخاضع للضريبة")),
            new("TaxLabel",UiText.Pick("VAT","الضريبة")),
            new("GrandTotalLabel",UiText.Pick("Grand total","الإجمالي النهائي")),
            new("Notes",quote.Notes??""),new("Terms",quote.Terms??""),
            new("Direction",UiText.Arabic?"RTL":"LTR"),new("Code",UiText.Pick("SKU","رمز الصنف")),new("Barcode",UiText.Pick("Barcode","الباركود")),
            new("Description",UiText.Pick("Description","الوصف")),new("Unit",UiText.Pick("Unit","الوحدة")),
            new("Quantity",UiText.Pick("Qty","الكمية")),new("Rate",UiText.Pick("Rate","السعر")),
            new("Discount",UiText.Pick("Discount","الخصم")),new("Tax",UiText.Pick("VAT","الضريبة")),
            new("Total",UiText.Pick("Total","الإجمالي")),new("NoRows",UiText.Pick("No items","لا توجد أصناف")),
            new("PrintInfo",UiText.Pick("Printed by","طبع بواسطة")+": "+printedBy+" | "+UiText.Pick("Print date","تاريخ الطباعة")+": "+DateTime.UtcNow.AddHours(3).ToString("dd-MM-yyyy HH:mm"))
        ]);
        return report.Render("PDF");
    }
}
