using System.Globalization;
using System.IO.Compression;
using ClosedXML.Excel;
using Garage_spare_parts.Models;

namespace Garage_spare_parts.Data;

public static class OpeningStockWorkbook
{
    public const int MaxBytes = 2 * 1024 * 1024;
    public const int MaxRows = 100;
    private const decimal MaxAmount = 999999999999999.999m;
    private static readonly string[] Headers = ["ProductCode", "Quantity", "UnitCost"];

    public static byte[] Template()
    {
        using var book = new XLWorkbook();
        var sheet = book.AddWorksheet("Opening Stock");
        for (var i = 0; i < Headers.Length; i++)
        {
            sheet.Cell(1, i + 1).Value = Headers[i];
            sheet.Column(i + 1).Width = 22;
        }
        sheet.Column(1).Style.NumberFormat.Format = "@";
        sheet.Columns(2, 3).Style.NumberFormat.Format = "0.000";
        sheet.Row(1).Style.Font.Bold = true;
        sheet.SheetView.FreezeRows(1);
        using var buffer = new MemoryStream();
        book.SaveAs(buffer);
        return buffer.ToArray();
    }

    public static List<OpeningStockExcelRow> Read(Stream source, List<string> errors, CancellationToken ct)
    {
        using var buffer = new MemoryStream();
        source.CopyTo(buffer);
        if (buffer.Length > MaxBytes) throw new InvalidDataException();
        buffer.Position = 0;
        using (var zip = new ZipArchive(buffer, ZipArchiveMode.Read, leaveOpen: true))
        {
            if (zip.Entries.Count > 150 || zip.Entries.Sum(x => x.Length) > 12 * 1024 * 1024 ||
                zip.Entries.Any(x => x.FullName.StartsWith("xl/externalLinks/", StringComparison.OrdinalIgnoreCase)))
                throw new InvalidDataException();
        }

        buffer.Position = 0;
        using var book = new XLWorkbook(buffer);
        if (book.Worksheets.Count != 1) throw new InvalidDataException();
        var sheet = book.Worksheet(1);
        var lastRow = sheet.LastRowUsed()?.RowNumber() ?? 0;
        if (lastRow > MaxRows + 1 || (sheet.LastColumnUsed()?.ColumnNumber() ?? 0) != Headers.Length)
            throw new InvalidDataException();
        for (var col = 0; col < Headers.Length; col++)
        {
            var header = sheet.Cell(1, col + 1);
            if (header.HasFormula || header.DataType != XLDataType.Text || header.GetString() != Headers[col])
                throw new InvalidDataException();
        }

        var rows = new List<OpeningStockExcelRow>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        for (var row = 2; row <= lastRow; row++)
        {
            ct.ThrowIfCancellationRequested();
            var codeCell = sheet.Cell(row, 1);
            var qty = sheet.Cell(row, 2);
            var cost = sheet.Cell(row, 3);
            if (codeCell.HasFormula || qty.HasFormula || cost.HasFormula)
            {
                errors.Add(RowError(row, "Formulas are not allowed.", "الصيغ غير مسموحة."));
                continue;
            }
            if (codeCell.IsEmpty() && qty.IsEmpty() && cost.IsEmpty()) continue;
            var code = codeCell.DataType == XLDataType.Text ? codeCell.GetString().Trim() : "";
            if (code.Length is < 1 or > 30)
            {
                errors.Add(RowError(row, "Enter the product code as text (up to 30 characters).", "أدخل رمز الصنف كنص (حتى 30 حرفاً)."));
                continue;
            }
            if (!seen.Add(code))
            {
                errors.Add(RowError(row, "The product code appears more than once.", "رمز الصنف مكرر."));
                continue;
            }
            if (!TryAmount(qty, out var quantity) || quantity <= 0)
            {
                errors.Add(RowError(row, "Quantity must be positive, with up to three decimals.", "يجب أن تكون الكمية موجبة وبحد أقصى ثلاث منازل عشرية."));
                continue;
            }
            decimal? unitCost = null;
            if (!cost.IsEmpty())
            {
                if (!TryAmount(cost, out var amount))
                {
                    errors.Add(RowError(row, "Unit cost must be zero or greater, with up to three decimals.", "يجب أن تكون تكلفة الوحدة صفراً أو أكثر وبحد أقصى ثلاث منازل عشرية."));
                    continue;
                }
                unitCost = amount;
            }

            var line = new StockLineInput { Quantity = quantity, UnitCost = unitCost };
            if (!line.CalculateCostAmount())
            {
                errors.Add(RowError(row, "Total cost is outside the supported range.", "إجمالي التكلفة خارج النطاق المسموح."));
                continue;
            }
            rows.Add(new(row, code, quantity, unitCost));
        }
        if (rows.Count == 0 && errors.Count == 0)
            errors.Add(UiText.Pick("Enter at least one product row.", "أدخل صف صنف واحداً على الأقل."));
        return rows;
    }

    private static bool TryAmount(IXLCell cell, out decimal value)
    {
        value = 0;
        if (cell.DataType is not (XLDataType.Text or XLDataType.Number)) return false;
        var text = cell.DataType == XLDataType.Number ? cell.GetDouble().ToString("R", CultureInfo.InvariantCulture) : cell.GetString().Trim();
        return decimal.TryParse(text, NumberStyles.AllowDecimalPoint | NumberStyles.AllowLeadingSign,
                CultureInfo.InvariantCulture, out value) && value >= 0 && value <= MaxAmount &&
                value == decimal.Round(value, 3);
    }

    public static string RowError(int row, string english, string arabic) =>
        UiText.Pick($"Row {row}: {english}", $"الصف {row}: {arabic}");
}
