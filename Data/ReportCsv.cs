using System.Globalization;
using System.Text;
using Garage_spare_parts.Models;
namespace Garage_spare_parts.Data;

public static class ReportCsv
{
    // Quote every text cell and neutralize spreadsheet formula prefixes.
    public static string Cell(string value)
    {
        var first=value.TrimStart();
        if((first.Length>0 && "=+-@".Contains(first[0])) || value.StartsWith('\t') || value.StartsWith('\r') || value.StartsWith('\n')) value="'"+value;
        return "\""+value.Replace("\"","\"\"")+"\"";
    }
    public static byte[] Render(string kind,IReadOnlyList<ReportSummaryRow> rows)
    {
        var b=new StringBuilder();
        b.AppendLine(string.Join(",",new[]{ReportText.Code(kind),ReportText.Party(kind),ReportText.Count(kind),ReportText.Gross(kind),ReportText.Reversals(kind),ReportText.Net(kind)}.Select(Cell)));
        foreach(var r in rows)
            b.AppendLine(string.Join(",",Cell(r.Code),Cell(r.Name),r.DocumentCount.ToString(CultureInfo.InvariantCulture),
                r.GrossAmount.ToString("0.000",CultureInfo.InvariantCulture),r.ReversalAmount.ToString("0.000",CultureInfo.InvariantCulture),r.NetAmount.ToString("0.000",CultureInfo.InvariantCulture)));
        return new UTF8Encoding(true).GetPreamble().Concat(Encoding.UTF8.GetBytes(b.ToString())).ToArray();
    }
}
