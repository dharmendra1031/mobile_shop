using System.Data;
using Garage_spare_parts.Models;
using Microsoft.Reporting.NETCore;

namespace Garage_spare_parts.Data;

public static class SupplierStatementPdf
{
    public static byte[] Render(SupplierStatementPage model,CompanyProfile? company,Branch branch,string printedBy)
    {
        if(model.TooMany || model.Supplier is null || model.Rows.Count>1000)
            throw new ArgumentException("A complete supplier statement is required.",nameof(model));
        string Amount(string en,string ar,decimal amount)=>UiText.Pick(en,ar)+": "+amount.ToString("N3")+" KD";
        var total=model.PaymentsOnly
            ? string.Join("   |   ",Amount("Paid","المدفوع",model.Credit),Amount("Reversed","المعكوس",model.Debit),Amount("Net paid","صافي المدفوع",model.NetPaid))
            : string.Join("   |   ",Amount("Opening posted","الرصيد السابق",model.Opening),Amount("Debit","مدين",model.Debit),Amount("Credit","دائن",model.Credit),Amount("Closing posted","الرصيد الختامي",model.Closing));
        string[] headers=[UiText.Get("Date"),UiText.Pick("Document","المستند"),UiText.Get("Type"),
            UiText.Pick("Invoice","الفاتورة"),UiText.Pick("Reference","المرجع"),
            model.PaymentsOnly?UiText.Pick("Reversed (KD)","المعكوس (د.ك)"):UiText.Pick("Debit (KD)","مدين (د.ك)"),
            model.PaymentsOnly?UiText.Pick("Paid (KD)","المدفوع (د.ك)"):UiText.Pick("Credit (KD)","دائن (د.ك)"),
            UiText.Pick("Running balance (KD)","الرصيد الجاري (د.ك)")];
        return SeparatedReportPdf.Render(model.Title,model.Supplier+" | "+ReportPeriod.Range(model.From,model.To),
            total,model.Scope,headers,[1.3,1.5,1.8,1.4,1.1,1.05,1.05,1.3],model.Rows.Select(row=>new object?[]{row.PostedUtc.AddHours(3).ToString("dd-MM-yyyy HH:mm"),
                row.Number,SupplierStatementPage.Entry(row),row.InvoiceNumber,row.Reference,row.Debit,row.Credit,row.Balance}),company,branch,printedBy,5);
    }

    public static byte[] RenderActivity(SupplierActivityPage model,CompanyProfile? company,Branch branch,string printedBy)
    {
        if(model.HasNext || model.Rows.Count>1000 || model.Stock && model.Supplier is null)
            throw new ArgumentException("A complete filtered report is required.",nameof(model));
        return RenderTable(model.Title,(model.Supplier is null?"":model.Supplier+" | ")+ReportPeriod.Range(model.From,model.To),
            model.Totals(UiText.Get("Total")),model.Scope,model.Headers,model.Rows.Select(row=>new object[]{row.Code,row.Name,
                model.Stock?row.UnitCode??"":row.Opening.ToString("N3"),row.First,row.Second,row.Net}),company,branch,printedBy);
    }

    public static byte[] RenderAging(DateOnly date,IReadOnlyList<SupplierAgingRow> rows,CompanyProfile? company,Branch branch,string printedBy)
    {
        if(rows.Count>1000)throw new ArgumentException("A bounded supplier aging report is required.");
        var title=UiText.Pick("Supplier Payable Aging Report","تقرير أعمار مستحقات الموردين");
        var total=UiText.Pick("Total outstanding (KD)","إجمالي المستحقات (د.ك)")+": "+rows.Sum(x=>x.Total).ToString("N3")+" | "+
                  UiText.Pick("Total overdue (KD)","إجمالي المتأخرات (د.ك)")+": "+rows.Sum(x=>x.Overdue).ToString("N3");
        var detail=rows.SelectMany(r=>new (string Band,bool Overdue,decimal Amount)[]{
            (UiText.Pick("No due date","بلا تاريخ استحقاق"),false,r.Undated),
            (UiText.Pick("Not overdue","غير متأخر"),false,r.Current),
            ("1–30",true,r.Days1To30),("31–60",true,r.Days31To60),("61–90",true,r.Days61To90),("90+",true,r.Over90)
        }.Select(b=>new object[]{r.SupplierId.ToString(),r.SupplierName,b.Band,b.Overdue?0m:b.Amount,b.Overdue?b.Amount:0m,b.Amount}));
        return RenderTable(title,date.ToString("dd-MM-yyyy"),total,
            UiText.Pick("Current branch; unpaid posted invoices only. Opening balances and advances excluded.","الفرع الحالي؛ الفواتير المرحلة غير المسددة فقط. تستثنى الأرصدة الافتتاحية والسلف."),
            [UiText.Pick("Supplier ID","رقم المورد"),UiText.Get("Supplier"),UiText.Pick("Age band (days)","فترة التأخر (أيام)"),
             UiText.Pick("Undated / not overdue (KD)","بلا تاريخ / غير متأخر (د.ك)"),UiText.Pick("Overdue (KD)","المتأخر (د.ك)"),UiText.Pick("Outstanding (KD)","المستحق (د.ك)")],
            detail,company,branch,printedBy);
    }

    // Reuse the existing landscape report, including logo, branch, repeating headers and page footer.
    internal static byte[] RenderTable(string title,string period,string total,string scope,string[] headers,IEnumerable<object[]> rows,
        CompanyProfile? company,Branch branch,string printedBy,bool textOnly=false,bool stockBalances=false)
    {
        var assembly=typeof(SupplierStatementPdf).Assembly;
        const string prefix="Garage_spare_parts.Reports.SupplierStatement";
        using var schema=assembly.GetManifestResourceStream(prefix+"DataSet.xsd")??throw new InvalidOperationException("Statement dataset missing.");
        using var template=assembly.GetManifestResourceStream(stockBalances?"Garage_spare_parts.Reports.StockBalance.rdlc":textOnly?"Garage_spare_parts.Reports.JobDocument.rdlc":prefix+".rdlc")??throw new InvalidOperationException("Report RDLC missing.");
        using var data=new DataSet();
        data.ReadXmlSchema(schema);
        var statementRows=data.Tables["StatementRows"]!;
        if(stockBalances)
        {
            statementRows.Columns.Add("Barcode",typeof(string));
            statementRows.Columns.Add("StockStatus",typeof(string));
            statementRows.Columns.Add("AvailableDisplay",typeof(string));
            statementRows.Columns.Add("MinimumDisplay",typeof(string));
            statementRows.Columns.Add("MaximumDisplay",typeof(string));
        }
        foreach(var row in rows) statementRows.Rows.Add(row);
        data.Tables["StatementHeader"]!.Rows.Add((object?)CompanyLogoFiles.Read(company)??DBNull.Value);
        using var report=new LocalReport();
        report.LoadReportDefinition(template);
        foreach(DataTable table in data.Tables) report.DataSources.Add(new ReportDataSource(table.TableName,table));
        var contact=string.Join(" · ",new[]{company?.Address,company?.Phone,company?.Email,company?.TaxNumber,branch.Phone,branch.Address}.Where(x=>!string.IsNullOrWhiteSpace(x)));
        var companyName=(UiText.Arabic?company?.ArabicName:company?.Name)??company?.Name??"Automotive ERP";
        var branchName=(UiText.Arabic?branch.ArabicName:branch.Name)??branch.Name;
        report.SetParameters([
            new("Title",title),
            new("Company",companyName+"\n"+UiText.Pick("Branch","الفرع")+": "+branchName+(contact.Length==0?"":"\n"+contact)),
            new("Period",period),
            new("Total",total),
            new("Scope",string.IsNullOrWhiteSpace(scope)?" ":scope),
            new("NoRows",UiText.Get("No records found.")),
            new("Code",headers[0]),
            new("Party",headers[1]),
            new("Documents",headers[2]),
            new("Gross",headers[3]),
            new("Reversals",headers[4]),
            new("Net",headers[5]),
            new("PrintInfo",UiText.Pick("Printed by","طبع بواسطة")+": "+printedBy+"   |   "+UiText.Pick("Print date","تاريخ الطباعة")+": "+DateTime.UtcNow.AddHours(3).ToString("dd-MM-yyyy HH:mm")),
            new("Direction",UiText.Arabic?"RTL":"LTR")
        ]);
        return A4ReportFrame.Add(report.Render("PDF"));
    }
}
