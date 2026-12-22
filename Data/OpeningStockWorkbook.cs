using System.Globalization;
using System.IO.Compression;
using ClosedXML.Excel;
using Garage_spare_parts.Models;

namespace Garage_spare_parts.Data;

public static class OpeningStockWorkbook
{
    public const int MaxBytes = 5 * 1024 * 1024;
    // File/HTTP safeguards, not the manual 100-line voucher limit.
    public const int MaxRows = 5000;
    public const int FormValueLimit = MaxRows*5+100;
    private const decimal MaxAmount = 999999999999999.999m;
    private static readonly string[] Headers = ["Brand", "ModelNumber", "Quantity", "CostPrice", "SellingPrice"];
    private static readonly string[] PreviousHeaders = ["Brand", "PartNumber", "Quantity", "CostPrice", "SellingPrice"];
    private static readonly string[] LegacyHeaders = ["ProductCode", "Quantity", "UnitCost"];

    public static byte[] Template(IReadOnlyList<OpeningStockCatalogRow>? catalog=null)
    {
        using var book = new XLWorkbook();
        var sheet = book.AddWorksheet("Opening Stock");
        for (var i = 0; i < Headers.Length; i++)
        {
            sheet.Cell(1, i + 1).Value = Headers[i];
            sheet.Column(i + 1).Width = i==1?40:22;
        }
        sheet.Columns(1, 2).Style.NumberFormat.Format = "@";
        sheet.Columns(3, 5).Style.NumberFormat.Format = "0.000";
        if(catalog!=null)
            for(var i=0;i<catalog.Count;i++)
            {
                sheet.Cell(i+2,1).Value=catalog[i].Brand;
                sheet.Cell(i+2,2).Value=catalog[i].PartNumber;
            }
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
            if (zip.Entries.Count > 150 || zip.Entries.Sum(x => x.Length) > 30 * 1024 * 1024 ||
                zip.Entries.Any(x => x.FullName.StartsWith("xl/externalLinks/", StringComparison.OrdinalIgnoreCase)))
                throw new InvalidDataException();
        }

        buffer.Position = 0;
        using var book = new XLWorkbook(buffer);
        if (book.Worksheets.Count != 1) throw new InvalidDataException();
        var sheet = book.Worksheet(1);
        var lastRow = sheet.LastRowUsed()?.RowNumber() ?? 0;
        var lastCol=sheet.LastColumnUsed()?.ColumnNumber()??0;
        bool HeaderMatches(string[] columns)=>lastCol==columns.Length && columns.Select((value,index)=>
        {
            var cell=sheet.Cell(1,index+1);
            return !cell.HasFormula && cell.DataType==XLDataType.Text && cell.GetString()==value;
        }).All(x=>x);
        var legacy=HeaderMatches(LegacyHeaders);
        if(lastRow>MaxRows+1 || (!legacy && !HeaderMatches(Headers) && !HeaderMatches(PreviousHeaders)))throw new InvalidDataException();

        var rows = new List<OpeningStockExcelRow>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        for (var row = 2; row <= lastRow; row++)
        {
            ct.ThrowIfCancellationRequested();
            var cells=Enumerable.Range(1,lastCol).Select(col=>sheet.Cell(row,col)).ToArray();
            if(cells.Any(cell=>cell.HasFormula))
            {
                errors.Add(RowError(row,"Formulas are not allowed.","الصيغ غير مسموحة."));
                continue;
            }
            var qty=cells[legacy?1:2];var cost=cells[legacy?2:3];
            var sale=legacy?null:cells[4];
            // Prefilled catalog rows with no entered quantity or prices are not movements.
            if(qty.IsEmpty() && cost.IsEmpty() && (sale==null || sale.IsEmpty()))continue;
            var code=legacy?ReadText(cells[0]):"";
            var brand=legacy?"":ReadText(cells[0]);
            var part=legacy?"":ReadText(cells[1]);
            if((legacy && (code.Length is <1 or >30)) ||
                (!legacy && (part.Length is <1 or >150 || brand.Length>150 || (!cells[0].IsEmpty() && cells[0].DataType!=XLDataType.Text))))
            {
                errors.Add(RowError(row,legacy?"Enter a valid product code as text.":"Enter Brand and Model Number as text; leave Brand blank only for an unbranded item.",
                    legacy?"أدخل رمز الصنف كنص.":"أدخل العلامة التجارية ورقم الموديل كنص، واترك العلامة فارغة للصنف بدون علامة."));
                continue;
            }
            if(!TryAmount(qty,out var quantity) || quantity<=0)
            {
                errors.Add(RowError(row,"Quantity must be positive, with up to three decimals.","يجب أن تكون الكمية موجبة وبحد أقصى ثلاث منازل عشرية."));
                continue;
            }
            if(!seen.Add(legacy?code:MatchKey(brand,part)))
            {
                errors.Add(RowError(row,"The same item appears more than once.","الصنف مكرر."));
                continue;
            }
            decimal? unitCost=null,sellingPrice=null;
            if(!cost.IsEmpty())
            {
                if(!TryAmount(cost,out var amount))
                {
                    errors.Add(RowError(row,"Cost Price must be zero or greater with up to three decimals.","يجب أن تكون التكلفة صفراً أو أكثر وبحد أقصى ثلاث منازل عشرية."));
                    continue;
                }
                unitCost=amount;
            }
            if(sale!=null && !sale.IsEmpty())
            {
                if(!TryAmount(sale,out var amount) || amount<=0 || amount>ReceivingPriceUpdates.Maximum)
                {
                    errors.Add(RowError(row,"Selling Price must be positive with up to three decimals, or blank.","يجب أن يكون سعر البيع موجباً وبحد أقصى ثلاث منازل عشرية أو فارغاً."));
                    continue;
                }
                sellingPrice=amount;
            }
            var line = new StockLineInput { Quantity = quantity, UnitCost = unitCost };
            if (!line.CalculateCostAmount())
            {
                errors.Add(RowError(row, "Total cost is outside the supported range.", "إجمالي التكلفة خارج النطاق المسموح."));
                continue;
            }
            rows.Add(new(row,code,quantity,unitCost,brand,part,sellingPrice));
        }
        if (rows.Count == 0 && errors.Count == 0)
            errors.Add(UiText.Pick("Enter at least one product row with quantity.", "أدخل كمية لصنف واحد على الأقل."));
        return rows;
    }

    private static string ReadText(IXLCell cell)=>cell.DataType==XLDataType.Text?cell.GetString().Trim():"";
    public static string MatchKey(string brand,string part)=>brand.Trim()+"\u001f"+part.Trim();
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
