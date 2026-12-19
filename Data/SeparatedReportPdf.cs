using System.Data;
using System.Globalization;
using System.Xml.Linq;
using Garage_spare_parts.Models;
using Microsoft.Reporting.NETCore;

namespace Garage_spare_parts.Data;

// Reuses the shared A4 RDLC with explicit, independently sized columns.
internal static class SeparatedReportPdf
{
    internal static byte[] Render(string title,string period,string total,string scope,string[] headers,
        double[] widths,IEnumerable<object?[]> rows,CompanyProfile? company,Branch? branch,string printedBy,
        int numericStart,bool portrait=false,string? companyLabel=null,string? branchLabel=null)
    {
        var width=portrait?7.1:10.5;
        if(headers.Length!=widths.Length || headers.Length<1 || widths.Any(x=>x<=0) || Math.Abs(widths.Sum()-width)>.001)
            throw new ArgumentException("Invalid report column widths.");
        using var source=typeof(SeparatedReportPdf).Assembly.GetManifestResourceStream("Garage_spare_parts.Reports.SupplierStatement.rdlc")
            ?? throw new InvalidOperationException("Shared RDLC missing.");
        var xml=XDocument.Load(source);
        var root=xml.Root!;
        XNamespace ns=root.Name.Namespace;
        XNamespace rd="http://schemas.microsoft.com/SQLServer/reporting/reportdesigner";
        string Inch(double value)=>value.ToString("0.###",CultureInfo.InvariantCulture)+"in";
        var items=root.Element(ns+"Body")!.Element(ns+"ReportItems")!;
        var table=items.Element(ns+"Tablix")!;
        var tableBody=table.Element(ns+"TablixBody")!;
        var tableColumns=tableBody.Element(ns+"TablixColumns")!;
        var tableRows=tableBody.Element(ns+"TablixRows")!.Elements(ns+"TablixRow").ToArray();
        var headerCells=tableRows[0].Element(ns+"TablixCells")!;
        var detailCells=tableRows[1].Element(ns+"TablixCells")!;
        var headerSample=new XElement(headerCells.Elements().First());
        var detailSample=new XElement(detailCells.Elements().First());
        var fields=root.Element(ns+"DataSets")!.Elements(ns+"DataSet").First().Element(ns+"Fields")!;
        var parameters=root.Element(ns+"ReportParameters")!;
        foreach(var p in parameters.Elements().Where(x=>new[]{"Code","Party","Documents","Gross","Reversals","Net"}.Contains((string?)x.Attribute("Name"))).ToList())p.Remove();
        fields.RemoveNodes();tableColumns.RemoveNodes();headerCells.RemoveNodes();detailCells.RemoveNodes();
        var members=table.Element(ns+"TablixColumnHierarchy")!.Element(ns+"TablixMembers")!;
        members.RemoveNodes();
        using var data=new DataTable("StatementRows");
        var reportParameters=new List<ReportParameter>();
        for(var i=0;i<headers.Length;i++)
        {
            var key="Column"+i;
            data.Columns.Add(key,typeof(string));
            fields.Add(new XElement(ns+"Field",new XAttribute("Name",key),new XElement(ns+"DataField",key),new XElement(rd+"TypeName","System.String")));
            parameters.Add(new XElement(ns+"ReportParameter",new XAttribute("Name",key),new XElement(ns+"DataType","String"),new XElement(ns+"Prompt",key)));
            reportParameters.Add(new ReportParameter(key,headers[i]));
            tableColumns.Add(new XElement(ns+"TablixColumn",new XElement(ns+"Width",Inch(widths[i]))));
            members.Add(new XElement(ns+"TablixMember"));
            XElement Cell(XElement sample,bool heading)
            {
                var cell=new XElement(sample);
                var box=cell.Descendants(ns+"Textbox").Single();
                box.SetAttributeValue("Name",key+(heading?"Header":"Detail"));
                box.Descendants(ns+"Value").Single().Value=heading?"=Parameters!"+key+".Value":"=Fields!"+key+".Value";
                box.Descendants(ns+"TextAlign").Single().Value=heading?"Center":i>=numericStart?"Right":"General";
                foreach(var padding in box.Descendants().Where(x=>x.Name.LocalName is "PaddingLeft" or "PaddingRight"))padding.Value="2pt";
                foreach(var size in box.Descendants(ns+"FontSize"))size.Value="8pt";
                return cell;
            }
            headerCells.Add(Cell(headerSample,true));detailCells.Add(Cell(detailSample,false));
        }
        foreach(var row in rows)
        {
            if(row.Length!=headers.Length)throw new ArgumentException("Report row/column mismatch.");
            data.Rows.Add(row.Select(value=>(object)(value switch {null=>"—",DBNull _=>"—",decimal amount=>amount.ToString("N3"),_=>Convert.ToString(value,CultureInfo.CurrentCulture)??""})).ToArray());
        }
        foreach(var item in items.Elements())
        {
            var w=item.Element(ns+"Width");
            if(w==null || (string?)item.Attribute("Name")=="CompanyLogo")continue;
            w.Value=Inch((string?)item.Attribute("Name") is "Title" or "Company"?width-2:width);
        }
        root.Element(ns+"Width")!.Value=Inch(width);
        var page=root.Element(ns+"Page")!;
        page.Element(ns+"PageHeight")!.Value=portrait?"11.69in":"8.27in";
        page.Element(ns+"PageWidth")!.Value=portrait?"8.27in":"11.69in";
        page.Element(ns+"LeftMargin")!.Value=page.Element(ns+"RightMargin")!.Value=portrait?"0.58in":"0.59in";
        // Resize only the footer report items, not nested border/style widths.
        foreach(var item in page.Descendants(ns+"ReportItems").SelectMany(x=>x.Elements()))
        {
            var w=item.Element(ns+"Width");
            if(w!=null)w.Value=Inch(width);
        }

        using var header=new DataTable("StatementHeader");
        header.Columns.Add("Logo",typeof(byte[]));
        header.Rows.Add((object?)CompanyLogoFiles.Read(company)??DBNull.Value);
        using var definition=new MemoryStream();
        xml.Save(definition);definition.Position=0;
        using var report=new LocalReport();
        report.LoadReportDefinition(definition);
        report.DataSources.Add(new ReportDataSource(data.TableName,data));
        report.DataSources.Add(new ReportDataSource(header.TableName,header));
        string T(string en,string ar)=>UiText.Pick(en,ar);
        var companyName=companyLabel??(UiText.Arabic?company?.ArabicName:company?.Name)??company?.Name??"Automotive ERP";
        var branchName=branchLabel??(UiText.Arabic?branch?.ArabicName:branch?.Name)??branch?.Name??"—";
        var contact=string.Join(" · ",new[]{company?.Address,company?.Phone,company?.Email,company?.TaxNumber}.Where(x=>!string.IsNullOrWhiteSpace(x)));
        reportParameters.AddRange([
            new("Title",title),new("Company",companyName+"\n"+T("Branch","الفرع")+": "+branchName+(contact.Length>0?"\n"+contact:"")),
            new("Period",period),new("Total",total),new("Scope",string.IsNullOrWhiteSpace(scope)?" ":scope),
            new("NoRows",UiText.Get("No records found.")),new("Direction",UiText.Arabic?"RTL":"LTR"),
            new("PrintInfo",T("Printed by","طبع بواسطة")+": "+printedBy+"   |   "+T("Print date","تاريخ الطباعة")+": "+DateTime.UtcNow.AddHours(3).ToString("dd-MM-yyyy HH:mm"))
        ]);
        report.SetParameters(reportParameters);
        return A4ReportFrame.Add(report.Render("PDF"));
    }
}
