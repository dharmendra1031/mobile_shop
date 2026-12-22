using System.Data;
using Garage_spare_parts.Models;
using Microsoft.Reporting.NETCore;

namespace Garage_spare_parts.Data;

internal static class ItemPrintingPdf
{
    internal static byte[] Render(IReadOnlyList<ItemPrintingRow> rows, string filterName, Branch branch)
    {
        var assembly = typeof(ItemPrintingPdf).Assembly;
        using var template = assembly.GetManifestResourceStream("Garage_spare_parts.Reports.ItemPrinting.rdlc")
            ?? throw new InvalidOperationException("Item printing RDLC missing.");
        using var schema = assembly.GetManifestResourceStream("Garage_spare_parts.Reports.ItemPrintingDataSet.xsd")
            ?? throw new InvalidOperationException("Item printing dataset missing.");
        using var data = new DataSet();
        data.ReadXmlSchema(schema);
        var body = data.Tables["ItemPrintingRows"]!;
        for (var i = 0; i < rows.Count; i++)
        {
            var r = rows[i];
            body.Rows.Add(i + 1, r.BrandName, r.PartNumber, r.SellingPrice, r.CostPrice);
        }
        using var report = new LocalReport();
        report.LoadReportDefinition(template);
        foreach (DataTable table in data.Tables)
            report.DataSources.Add(new ReportDataSource(table.TableName, table));

        // Use the same branch fields as the existing A4 Sales Invoice.
        var branchName = string.Join("\n", new[] { branch.Name, branch.ArabicName }
            .Where(x => !string.IsNullOrWhiteSpace(x)).Distinct());
        var contact = string.Join("\n", new[] { branch.Address, branch.Phone }
            .Where(x => !string.IsNullOrWhiteSpace(x)));
        report.SetParameters([
            new("Title", UiText.Pick("Item Printing Report", "تقرير طباعة الأصناف")),
            new("BranchName", branchName),
            new("BranchContact", contact.Length == 0 ? " " : contact),
            new("Period", filterName),
            new("Total", UiText.Pick("Total items", "إجمالي الأصناف") + ": " + rows.Count),
            new("NoRows", UiText.Get("No records found.")),
            new("SerialHeader", UiText.Pick("S.No.", "م")),
            new("BrandHeader", UiText.Pick("Brand Name", "اسم العلامة التجارية")),
            new("PartHeader", UiText.Pick("Model Number", "رقم الموديل")),
            new("SaleHeader", UiText.Pick("Sale Price (KD)", "سعر البيع (د.ك)")),
            new("CostHeader", UiText.Pick("Cost Price (KD)", "سعر التكلفة (د.ك)")),
            new("Direction", UiText.Arabic ? "RTL" : "LTR")
        ]);
        return A4ReportFrame.Add(report.Render("PDF"));
    }
}
