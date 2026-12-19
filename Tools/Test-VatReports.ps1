# Synthetic VAT summary PDF checks; no SQL connection or application data.
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$project = Join-Path $root 'Garage_spare_parts.csproj'
$temp = Join-Path ([System.IO.Path]::GetTempPath()) ('GarageVatRender_' + [Guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $temp | Out-Null
$escaped = [System.Security.SecurityElement]::Escape($project)
@"
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup><OutputType>Exe</OutputType><TargetFramework>net8.0</TargetFramework><ImplicitUsings>enable</ImplicitUsings><Nullable>enable</Nullable></PropertyGroup>
  <ItemGroup><ProjectReference Include="$escaped" /></ItemGroup>
</Project>
"@ | Set-Content -Path (Join-Path $temp 'VatRenderTest.csproj') -Encoding UTF8
@'
using System.Globalization;
using Garage_spare_parts.Data;
using Garage_spare_parts.Models;
int count=0;
foreach(var language in new[]{"en-KW","ar-KW"})
{
    CultureInfo.CurrentCulture=CultureInfo.GetCultureInfo("en-KW");
    CultureInfo.CurrentUICulture=CultureInfo.GetCultureInfo(language);
    foreach(var kind in new[]{"sales-vat","purchase-vat"})
    {
        if(!ReportText.IsVat(kind) || ReportText.IsVat("sales") ||
           ReportText.Title(kind)==ReportText.Title("sales") ||
           ReportText.Gross(kind)==ReportText.Gross("sales") ||
           ReportText.NetTotal(kind)==ReportText.NetTotal("sales") ||
           ReportText.Reversals(kind)==ReportText.Reversals("sales"))
            throw new Exception("VAT-specific report labels missing.");
        foreach(var scenario in new[]{"posted","return-only","empty"})
        {
            var rows=new List<ReportSummaryRow>();
            if(scenario!="empty")
                rows.Add(new(){Id=1,Code="TEST",Name=language=="ar-KW"?"اختبار":"Test",
                    DocumentCount=1,GrossAmount=scenario=="posted"?1.234m:0m,
                    ReversalAmount=.567m,NetAmount=scenario=="posted" ? 0.667m : -0.567m});
            var bytes=FinancialSummaryPdf.Render(kind,new DateOnly(2026,12,1),new DateOnly(2026,12,7),"Test",rows.Sum(x=>x.NetAmount),rows);
            if(bytes.Length<100 || System.Text.Encoding.ASCII.GetString(bytes,0,4)!="%PDF")
                throw new Exception("Invalid VAT PDF.");
            File.WriteAllBytes(Path.Combine(args[0],$"{language}-{kind}-{scenario}.pdf"),bytes);
            count++;
        }
    }
}
Console.WriteLine($"PASS {count}/12 synthetic VAT PDF cases; SQL aggregation and physical printing not exercised.");
int additions=0;
foreach(var language in new[]{"en-KW","ar-KW"})
{
    CultureInfo.CurrentUICulture=CultureInfo.GetCultureInfo(language);
    foreach(var kind in new[]{"purchase-return","sales-return","refund","supplier-payment"})
    {
        if(ReportText.IsVat(kind) || ReportText.Title(kind)==ReportText.Title("unknown") || ReportText.Gross(kind)==ReportText.Gross("sales"))
            throw new Exception("Missing operational report labels.");
        foreach(var empty in new[]{false,true})
        {
            var rows=new List<ReportSummaryRow>();
            if(!empty) rows.Add(new(){Id=1,Code="TEST",Name="Test",DocumentCount=1,GrossAmount=3.500m,ReversalAmount=kind=="supplier-payment"?1m:0m,NetAmount=kind=="supplier-payment"?2.500m:3.500m});
            var bytes=FinancialSummaryPdf.Render(kind,new DateOnly(2026,12,1),new DateOnly(2026,12,8),"Test",rows.Sum(x=>x.NetAmount),rows);
            if(bytes.Length<100 || System.Text.Encoding.ASCII.GetString(bytes,0,4)!="%PDF") throw new Exception("Invalid operational report PDF.");
            File.WriteAllBytes(Path.Combine(args[0],$"{language}-{kind}-{empty}.pdf"),bytes);
            additions++;
        }
    }
}
Console.WriteLine($"PASS {additions}/16 synthetic return/refund/payment PDF cases; SQL not exercised.");
int statements=0;
foreach(var language in new[]{"en-KW","ar-KW"})
{
    CultureInfo.CurrentUICulture=CultureInfo.GetCultureInfo(language);
    foreach(var countRows in new[]{0,2,120})
    {
        var rows=new List<SupplierLedgerRow>();
        decimal balance=12.345m;
        for(int i=0;i<countRows;i++)
        {
            var debit=i%2==0?3.500m:0m;var credit=i%2==0?0m:1.250m;
            balance+=debit-credit;
            rows.Add(new(){Id=i+1,EntryKind=i%2==0?1:2,Number="DOC-"+(i+1),InvoiceNumber="INV-001",Reference="REF",PaymentType="CASH",PostedUtc=new DateTime(2026,12,1,12,0,0).AddMinutes(i),Debit=debit,Credit=credit,Balance=balance});
        }
        var statement=new SupplierStatementPage(1,new DateOnly(2026,12,1),new DateOnly(2026,12,8),"S001 — "+(language=="ar-KW"?"مورد":"Supplier"),12.345m,rows,false);
        if(statement.Closing!=balance || statement.Debit!=rows.Sum(x=>x.Debit) || statement.Credit!=rows.Sum(x=>x.Credit)) throw new Exception("Supplier statement balance mismatch.");
        var bytes=SupplierStatementPdf.Render(statement,new CompanyProfile{Name="Test company"},new Branch{Code="B1",Name="Test branch"},"Tester");
        if(bytes.Length<100 || System.Text.Encoding.ASCII.GetString(bytes,0,4)!="%PDF") throw new Exception("Invalid supplier statement PDF.");
        File.WriteAllBytes(Path.Combine(args[0],$"{language}-supplier-statement-{countRows}.pdf"),bytes);
        statements++;
    }
}
Console.WriteLine($"PASS {statements}/6 synthetic supplier statement PDF cases; SQL and physical printing not exercised.");
int histories=0;
foreach(var language in new[]{"en-KW","ar-KW"})
{
    CultureInfo.CurrentUICulture=CultureInfo.GetCultureInfo(language);
    var rows=new List<SupplierLedgerRow>{
        new(){Id=1,EntryKind=2,Number="PAY-1",InvoiceNumber="INV-1",Reference="REF-1",PostedUtc=new DateTime(2026,12,1),PaymentType="CASH",Credit=10.500m,Balance=89.500m},
        new(){Id=2,EntryKind=3,Number="REV-1",InvoiceNumber="INV-1",Reference="Correction",PostedUtc=new DateTime(2026,12,2),PaymentType="CASH",Debit=10.500m,Balance=100m},
        new(){Id=3,EntryKind=2,Number="PAY-2",InvoiceNumber="INV-1",PostedUtc=new DateTime(2026,12,3),PaymentType="KNET",Credit=5.250m,Balance=94.750m}
    };
    var history=new SupplierStatementPage(1,new DateOnly(2026,12,1),new DateOnly(2026,12,8),"S001",0m,rows,false,true);
    if(history.Credit!=15.750m || history.Debit!=10.500m || history.NetPaid!=5.250m) throw new Exception("Supplier payment history mismatch.");
    var bytes=SupplierStatementPdf.Render(history,new CompanyProfile{Name="Test"},new Branch{Code="B1",Name="Branch"},"Tester");
    if(bytes.Length<100 || System.Text.Encoding.ASCII.GetString(bytes,0,4)!="%PDF") throw new Exception("Invalid supplier payment history PDF.");
    File.WriteAllBytes(Path.Combine(args[0],$"{language}-supplier-payment-history.pdf"),bytes); histories++;
}
Console.WriteLine($"PASS {histories}/2 synthetic supplier payment history cases.");
int activities=0;
foreach(var language in new[]{"en-KW","ar-KW"})
{
    CultureInfo.CurrentUICulture=CultureInfo.GetCultureInfo(language);
    foreach(var kind in new[]{"balance","stock"})
    foreach(var countRows in new[]{0,2,120})
    {
        var rows=new List<SupplierActivityRow>();
        for(int i=0;i<countRows;i++)
        {
            var opening=kind=="stock"?0m:10.125m;
            var first=i%2==0?5.250m:0m;var second=i%2==0?1.500m:2m;
            rows.Add(new(){Id=i+1,Code="CODE-"+i,Name=language=="ar-KW"?"صنف / مورد":"Product / supplier",UnitCode=kind=="stock"?"PCS":null,Opening=opening,First=first,Second=second,Net=opening+first-second});
        }
        var activity=new SupplierActivityPage(kind,1,new DateOnly(2026,12,1),new DateOnly(2026,12,8),1,false,rows,kind=="stock"?"S001":null);
        if(activity.Headers.Length!=6 || rows.Any(x=>x.Net!=x.Opening+x.First-x.Second)) throw new Exception("Activity report arithmetic mismatch.");
        var bytes=SupplierStatementPdf.RenderActivity(activity,new CompanyProfile{Name="Test"},new Branch{Code="B1",Name="Branch"},"Tester");
        if(bytes.Length<100 || System.Text.Encoding.ASCII.GetString(bytes,0,4)!="%PDF") throw new Exception("Invalid supplier activity PDF.");
        File.WriteAllBytes(Path.Combine(args[0],$"{language}-supplier-{kind}-{countRows}.pdf"),bytes); activities++;
    }
}
Console.WriteLine($"PASS {activities}/12 synthetic supplier balance and stock purchase PDF cases; SQL not exercised.");
int stockReports=0;
foreach(var language in new[]{"en-KW","ar-KW"})
{
    CultureInfo.CurrentUICulture=CultureInfo.GetCultureInfo(language);
    foreach(var n in new[]{0,2,120})
    {
        var balances=Enumerable.Range(1,n).Select(i=>new StockBalanceRow{ProductId=i,Code="P"+i,Name=language=="ar-KW"?"صنف":"Product",Unit="PCS",Quantity=i%2==0?0m:1.234m,MinimumStock=2m,MaximumStock=i%2==0?null:20m}).ToList();
        var movements=Enumerable.Range(1,n).Select(i=>new StockMovementRow{Id=i,VoucherId=i,Number="ST"+i,Kind=i%2==0?StockKind.Out:StockKind.In,PostedUtc=new DateTime(2026,12,1),Code="P1",Name=language=="ar-KW"?"صنف":"Product",Unit="PCS",Quantity=i%2==0?-1m:2m,RunningQuantity=i%2==0?null:3m}).ToList();
        var branch=new Branch{Code="B1",Name="Branch"};
        var company=new CompanyProfile{Name="Test"};
        foreach(var pair in new[]{("stock-balance",InventoryReportPdf.Balances(balances,"",null,company,branch,"Tester")),("stock-ledger",InventoryReportPdf.Ledger(movements,"",null,null,null,null,company,branch,"Tester"))})
        {
            if(pair.Item2.Length<100 || System.Text.Encoding.ASCII.GetString(pair.Item2,0,4)!="%PDF") throw new Exception("Invalid inventory report PDF.");
            File.WriteAllBytes(Path.Combine(args[0],$"{language}-{pair.Item1}-{n}.pdf"),pair.Item2); stockReports++;
        }
    }
}
Console.WriteLine($"PASS {stockReports}/12 synthetic stock report PDF cases; SQL not exercised.");
foreach(var lang in new[]{"en-KW","ar-KW"})
{
    System.Globalization.CultureInfo.CurrentUICulture=new System.Globalization.CultureInfo(lang);
    var summary=new StockLedgerSummary("QA13 Air Filter","PCS",10m,1m,5m);
    if(summary.Closing!=6m)throw new Exception("Ledger balance contract failed.");
    var sample=new List<StockMovementRow>{
        new(){Id=1,VoucherId=27,Number="STOCK-000027",Kind=StockKind.Out,PostedUtc=new DateTime(2026,12,14,8,0,0),Code="3",Name="QA13 Air Filter",Unit="PCS",Quantity=-5m,RunningQuantity=5m},
        new(){Id=2,VoucherId=29,Number="STOCK-000029",Kind=StockKind.In,PostedUtc=new DateTime(2026,12,14,9,0,0),Code="3",Name="QA13 Air Filter",Unit="PCS",Quantity=1m,RunningQuantity=6m}
    };
    var bytes=InventoryReportPdf.Ledger(sample,"",summary.Product,new DateOnly(2026,12,14),new DateOnly(2026,12,14),null,new CompanyProfile{Name="Test"},new Branch{Code="1",Name="Branch"},"Tester",summary);
    if(bytes.Length<1000)throw new Exception("Ledger summary PDF failed.");
}
Console.WriteLine("PASS 2 bilingual ledger opening / movement / closing PDF cases; SQL not exercised.");
int garageEstimates=0;
foreach(var language in new[]{"en-KW","ar-KW"})
{
    CultureInfo.CurrentUICulture=CultureInfo.GetCultureInfo(language);
    foreach(var n in new[]{0,2,120})
    {
        var job=new JobCardRow{Id=1,Number="JOB-001",Customer="Customer",Vehicle="CAR-1",Status=5,CreatedUtc=new DateTime(2026,12,8)};
        var estimate=Enumerable.Range(1,n).Select(i=>new JobEstimateLine{Id=i,ServiceId=i%2==0?i:null,ProductId=i%2!=0?i:null,Description=language=="ar-KW"?"خدمة / قطعة":"Service / part",Quantity=2m,ServiceRate=5m,LabourRate=1m,Discount=1m,NetAmount=11m,TaxAmount=0.550m}).ToList();
        var bytes=JobEstimatePdf.Render(job,estimate,new CompanyProfile{Name="Test company"},new Branch{Code="B1",Name="Branch"},"Tester");
        if(bytes.Length<100 || System.Text.Encoding.ASCII.GetString(bytes,0,4)!="%PDF") throw new Exception("Invalid job estimate PDF.");
        File.WriteAllBytes(Path.Combine(args[0],$"{language}-job-estimate-{n}.pdf"),bytes); garageEstimates++;
    }
}
Console.WriteLine($"PASS {garageEstimates}/6 synthetic garage estimate PDF cases; no job/stock posting.");
int customerStatements=0;
foreach(var language in new[]{"en-KW","ar-KW"})
{
    CultureInfo.CurrentUICulture=CultureInfo.GetCultureInfo(language);
    foreach(var n in new[]{0,5,120})
    {
        var rows=new List<CustomerLedgerRow>();
        var balance=15.125m;
        for(int i=0;i<n;i++)
        {
            var kind=i%5+1;
            var debit=kind is 1 or 3 or 5?4m:0m;
            var credit=kind is 2 or 4?3m:0m;
            balance+=debit-credit;
            rows.Add(new(){Id=i+1,EntryKind=kind,Number="DOC"+i,InvoiceNumber="INV-1",PaymentCode="CASH",PostedUtc=new DateTime(2026,12,1).AddMinutes(i),Debit=debit,Credit=credit,Balance=balance});
        }
        foreach(var mode in new[]{"all","payments","refunds"})
        {
            var entries=rows.Where(r=>mode=="all" || (mode=="payments" && r.EntryKind is 2 or 3) || (mode=="refunds" && r.EntryKind==5)).ToList();
            var statement=new CustomerStatementPage(1,new DateOnly(2026,12,1),new DateOnly(2026,12,8),mode,"C1",15.125m,entries,false);
            if(statement.Full && statement.Closing!=balance) throw new Exception("Customer balance mismatch.");
            if(mode=="payments" && entries.Any(x=>x.EntryKind is not (2 or 3))) throw new Exception("Payment history mismatch.");
            if(mode=="refunds" && entries.Any(x=>x.EntryKind!=5)) throw new Exception("Refund history mismatch.");
            var bytes=CustomerStatementPdf.Render(statement,new CompanyProfile{Name="Test"},new Branch{Code="B1",Name="Branch"},"Tester");
            if(bytes.Length<100 || System.Text.Encoding.ASCII.GetString(bytes,0,4)!="%PDF") throw new Exception("Invalid customer statement PDF.");
            File.WriteAllBytes(Path.Combine(args[0],$"{language}-customer-{mode}-{n}.pdf"),bytes);customerStatements++;
        }
    }
}
Console.WriteLine($"PASS {customerStatements}/18 synthetic customer statement/history PDF cases; no SQL.");
int returnReports=0;
foreach(var language in new[]{"en-KW","ar-KW"})
{
    CultureInfo.CurrentUICulture=CultureInfo.GetCultureInfo(language);
    foreach(var qty in new[]{.001m,1m,3m})
    {
        var net=ReturnAllocation.Allocate(10m,3m,qty);
        var tax=ReturnAllocation.Allocate(.5m,3m,qty);
        var model=new PostedReturnDetail(new PostedReturn{Id=1,Number="RET-1",InvoiceNumber="INV-1",CustomerName="Customer",Note="Test only",PostedUtc=new DateTime(2026,12,8)},
            [new PostedReturnLine{ProductCode="P1",ProductName=language=="ar-KW"?"قطعة":"Part",Quantity=qty,NetAmount=net,TaxAmount=tax}],
            [new ReturnTender{PaymentTypeId=1,PaymentCode="CASH",Amount=net+tax}]);
        var bytes=SalesReturnPdf.Render(model,new CompanyProfile{Name="Test"},new Branch{Code="B1",Name="Branch"},"Tester");
        if(bytes.Length<100 || System.Text.Encoding.ASCII.GetString(bytes,0,4)!="%PDF") throw new Exception("Invalid return PDF.");
        File.WriteAllBytes(Path.Combine(args[0],$"{language}-return-{returnReports}.pdf"),bytes);returnReports++;
    }
}
Console.WriteLine($"PASS {returnReports}/6 synthetic sales return PDF cases; no SQL.");
foreach(var language in new[]{"en-KW","ar-KW"})
{
    CultureInfo.CurrentUICulture=CultureInfo.GetCultureInfo(language);
    var orderStatus=new PurchaseRow{Kind=PurchaseKind.Order,Status=0};
    if(orderStatus.DisplayStatus()!=PurchaseText.Status(0)) throw new Exception("Draft status");
    orderStatus.Status=1;
    if(orderStatus.DisplayStatus()!=PurchaseText.Status(1)) throw new Exception("Approved status");
    orderStatus.ReceiptState=1;
    if(orderStatus.DisplayStatus()!=UiText.Pick("Partially received","تم الاستلام جزئياً")) throw new Exception("Partial receipt status");
    orderStatus.ReceiptState=2;
    if(orderStatus.DisplayStatus()!=UiText.Pick("Fully received","تم الاستلام بالكامل")) throw new Exception("Full receipt status");
    var converted=new PriceComparisonRow{Status=1,Converted=true,ValidUntil=new DateOnly(2026,12,1)};
    if(converted.StatusAt(new DateOnly(2026,12,15))!=PurchaseText.Status(1,true)) throw new Exception("Converted quote status");
}
Console.WriteLine("PASS 10 bilingual purchase workflow status cases (in-memory).");
int purchaseDocs=0;
foreach(var lang in new[]{"en-KW","ar-KW"})
{
    CultureInfo.CurrentUICulture=CultureInfo.GetCultureInfo(lang);
    var company=new CompanyProfile{Name="Test"};
    var branch=new Branch{Code="B1",Name="Branch"};
    var date=new DateOnly(2026,12,9);
    var utc=new DateTime(2026,12,9);
    var q=new PurchaseRow{Kind=PurchaseKind.Quotation,Number="PQ-1",SupplierName="Supplier",DocumentDate=date,Total=10.500m};
    var line=new PurchaseLineRow{ProductCode="P1",Barcode="001234567890",ProductName="Part",UnitCode="BOX",Quantity=2.5m,Rate=4.4m,Discount=1m,NetAmount=10m,TaxAmount=.5m,Total=10.5m};
    var receipt=new ReceiptRow{Number="GRN-1",OrderNumber="PO-1",SupplierName="Supplier",PostedUtc=utc,InventoryEnabled=true,StockNumber="ST-1"};
    var receiptLine=new ReceiptLineRow{ProductCode="P1",ProductName="Part",UnitCode="PCS",Quantity=2m};
    var bill=new PurchaseInvoiceRow{Number="PI-1",ReceiptNumber="GRN-1",SupplierReference="REF",SupplierName="Supplier",InvoiceDate=date,Total=10.5m,ReturnNumber="PR-1"};
    var billLine=new PurchaseInvoiceLine{ProductCode="P1",ProductName="Part",UnitCode="PCS",Quantity=2m,NetAmount=10m,TaxAmount=.5m};
    var pdfs=new List<(string Name,byte[] Bytes)>{
        ("purchase-quote",OperationalDocumentPdf.Purchase(q,[line],company,branch,"Tester")),
        ("goods-receipt",OperationalDocumentPdf.Receipt(receipt,[receiptLine],company,branch,"Tester")),
        ("purchase-invoice",OperationalDocumentPdf.Bill(bill,[billLine],null,company,branch,"Tester")),
        ("purchase-return",OperationalDocumentPdf.Bill(bill,[billLine],utc,company,branch,"Tester"))};
    q.Kind=PurchaseKind.Order;
    pdfs.Add(("purchase-order",OperationalDocumentPdf.Purchase(q,[line],company,branch,"Tester")));
    receipt.InventoryEnabled=false;
    pdfs.Add(("goods-receipt-no-stock",OperationalDocumentPdf.Receipt(receipt,[receiptLine],company,branch,"Tester")));
    foreach(var doc in pdfs)
    {
        if(doc.Bytes.Length<100 || System.Text.Encoding.ASCII.GetString(doc.Bytes,0,4)!="%PDF") throw new Exception("Invalid purchase PDF: "+doc.Name);
        File.WriteAllBytes(Path.Combine(args[0],$"{lang}-{doc.Name}.pdf"),doc.Bytes);
        purchaseDocs++;
    }
}
Console.WriteLine($"PASS {purchaseDocs}/12 purchase document renderer cases; no SQL or posting.");
int accountDocCases=0;
foreach(var lang in new[]{"en-KW","ar-KW"})
{
    CultureInfo.CurrentUICulture=CultureInfo.GetCultureInfo(lang);
    var company=new CompanyProfile{Name="Test"};
    var branch=new Branch{Code="B1",Name="Branch"};
    var payment=new SupplierLedgerRow{EntryKind=2,Number="SP-1",InvoiceNumber="PI-1",PostedUtc=new DateTime(2026,12,9),Credit=5m,PaymentType="CASH"};
    var reversal=new SupplierLedgerRow{EntryKind=3,Number="SP-2",InvoiceNumber="PI-1",PostedUtc=new DateTime(2026,12,9),Debit=5m,PaymentType="CASH"};
    var expense=new ExpenseRow{Number="EX-1",Category="Rent",PaymentType="CASH",ExpenseDate=new DateOnly(2026,12,9),Amount=3m};
    var expReversal=new ExpenseRow{Number="EX-2",Category="Rent",PaymentType="CASH",ExpenseDate=new DateOnly(2026,12,9),Amount=-3m,OriginalNumber="EX-1"};
    foreach(var doc in new[]{
        ("supplier-payment",OperationalDocumentPdf.SupplierPayment(payment,"Supplier",company,branch,"Tester")),
        ("supplier-reversal",OperationalDocumentPdf.SupplierPayment(reversal,"Supplier",company,branch,"Tester")),
        ("expense",OperationalDocumentPdf.Expense(expense,company,branch,"Tester")),
        ("expense-reversal",OperationalDocumentPdf.Expense(expReversal,company,branch,"Tester"))})
    {
        if(doc.Item2.Length<100 || System.Text.Encoding.ASCII.GetString(doc.Item2,0,4)!="%PDF") throw new Exception("Invalid account document PDF: "+doc.Item1);
        File.WriteAllBytes(Path.Combine(args[0],$"{lang}-{doc.Item1}.pdf"),doc.Item2);
        accountDocCases++;
    }
}
Console.WriteLine($"PASS {accountDocCases}/8 supplier payment and expense renderer cases; no SQL or posting.");
int partOneReportCases=0;
foreach(var lang in new[]{"en-KW","ar-KW"})
{
    CultureInfo.CurrentUICulture=CultureInfo.GetCultureInfo(lang);
    var company=new CompanyProfile{Name="Test"};
    var branch=new Branch{Code="B1",Name="Branch"};
    var date=new DateOnly(2026,12,9);
    var expired=new PriceComparisonRow{Id=1,Number="PQ-1",DocumentDate=date.AddDays(-2),ValidUntil=date.AddDays(-1),Status=1,SupplierName="Supplier",ProductCode="P1",ProductName="Part",UnitCode="PCS",Quantity=2m,NetRate=4m,NetAmount=8m,Total=8m};
    if(expired.StatusAt(date)!=UiText.Pick("Expired","منتهي") || expired.StatusAt(date.AddDays(-1))!=PurchaseText.Status(1)) throw new Exception("Comparison validity boundary failed.");
    foreach(var n in new[]{0,3,120})
    {
        var quoteRows=Enumerable.Range(1,n).Select(i=>new PriceComparisonRow{Id=i,Number="PQ"+i,DocumentDate=date,Status=1,SupplierName="Supplier "+i,ProductCode="P1",ProductName="Part",UnitCode="PCS",Quantity=2m,NetRate=4m,Total=8m}).ToList();
        var movement=Enumerable.Range(1,n).Select(i=>new ProductMovementReportRow{Id=i,Code="P"+i,Name="Part",UnitCode=i%2==0?"PCS":"SET",Sold=i%3==0?0m:2m,Returned=i%2==0?3m:0m,Net=(i%3==0?0m:2m)-(i%2==0?3m:0m)}).ToList();
        foreach(var doc in new[]{
            ("comparison",PartOneReportsPdf.Comparison(new PriceComparisonPage(1,null,date,date,date,1,false,quoteRows),company,branch,"Tester")),
            ("fast",PartOneReportsPdf.Movement(new ProductMovementReportPage("fast",date,date,"",1,false,movement),company,branch,"Tester")),
            ("slow",PartOneReportsPdf.Movement(new ProductMovementReportPage("slow",date,date,"",1,false,movement),company,branch,"Tester"))})
        {
            if(doc.Item2.Length<100 || System.Text.Encoding.ASCII.GetString(doc.Item2,0,4)!="%PDF") throw new Exception("Invalid Part 1 report PDF: "+doc.Item1);
            File.WriteAllBytes(Path.Combine(args[0],$"{lang}-{doc.Item1}-{n}.pdf"),doc.Item2);
            partOneReportCases++;
        }
    }
}
Console.WriteLine($"PASS {partOneReportCases}/18 synthetic comparison and movement report renderer cases; no SQL.");
int cashierCases=0;
foreach(var lang in new[]{"en-KW","ar-KW"})
{
    CultureInfo.CurrentUICulture=CultureInfo.GetCultureInfo(lang);
    foreach(var empty in new[]{true,false})
    {
        var rows=new List<ReportSummaryRow>();
        if(!empty)
        {
            rows.Add(new(){Id=1,Code="CASH",Name="Cashier 1",DocumentCount=3,GrossAmount=12.500m,ReversalAmount=2.500m,NetAmount=10m});
            rows.Add(new(){Id=2,Code="KNET",Name="Cashier 2",DocumentCount=1,GrossAmount=0m,ReversalAmount=1.500m,NetAmount=-1.500m});
            if(rows.Sum(x=>x.NetAmount)!=8.500m) throw new Exception("Collection total mismatch.");
        }
        var bytes=FinancialSummaryPdf.Render("cashier-collection",new DateOnly(2026,12,1),new DateOnly(2026,12,9),"Test",rows.Sum(x=>x.NetAmount),rows);
        if(bytes.Length<100 || System.Text.Encoding.ASCII.GetString(bytes,0,4)!="%PDF") throw new Exception("Invalid cashier collection PDF.");
        File.WriteAllBytes(Path.Combine(args[0],$"{lang}-cashier-collection-{empty}.pdf"),bytes);
        cashierCases++;
    }
}
Console.WriteLine($"PASS {cashierCases}/4 synthetic cashier collection PDF cases; no SQL.");
int extraDocumentCases=0;
foreach(var lang in new[]{"en-KW","ar-KW"})
{
    CultureInfo.CurrentUICulture=CultureInfo.GetCultureInfo(lang);
    var company=new CompanyProfile{Name="Test"};
    var branch=new Branch{Code="B1",Name="Branch"};
    var day=new CashDayRow{Id=1,BusinessDate=new DateOnly(2026,12,9),OpeningAmount=10m,Note="Opening"};
    var close=new CashClosureRow{Id=1,CashDayId=1,InAmount=5m,OutAmount=2m,ExpectedAmount=13m,CountedAmount=12.750m,ActivityCount=3,Note="Closing",ClosedUtc=new DateTime(2026,12,9),ClosedByName="Tester"};
    var bill=new PurchaseInvoiceRow{Id=1,Number="PI-1",SupplierName="Supplier",ReceiptNumber="GRN-1",Total=10m,Returned=2m,Paid=8m};
    var returned=new PurchaseReturnHeader{Id=1,InvoiceId=1,Number="PR-1",Total=2m,RefundAmount=1m,PostedUtc=new DateTime(2026,12,9),RefundMethod="CASH",RefundReference="REF"};
    var line=new PurchaseInvoiceLine{ProductCode="P1",ProductName="Part",UnitCode="PCS",Quantity=1m,NetAmount=2m};
    foreach(var doc in new[]{("cash-closing",CashBookPdf.Render(day,close,company,branch,"Tester")),("partial-purchase-return",OperationalDocumentPdf.PurchaseReturn(new(bill,returned,[line]),company,branch,"Tester"))})
    {
        if(doc.Item2.Length<100 || System.Text.Encoding.ASCII.GetString(doc.Item2,0,4)!="%PDF") throw new Exception("Invalid PDF "+doc.Item1);
        File.WriteAllBytes(Path.Combine(args[0],$"{lang}-{doc.Item1}.pdf"),doc.Item2);extraDocumentCases++;
    }
}
Console.WriteLine($"PASS {extraDocumentCases}/4 cash closing and partial purchase return PDF cases.");
int costReportCases=0;
foreach(var lang in new[]{"en-KW","ar-KW"})
{
    CultureInfo.CurrentUICulture=CultureInfo.GetCultureInfo(lang);
    var company=new CompanyProfile{Name="Test"};
    var branch=new Branch{Code="B1",Name="Branch"};
    var date=new DateOnly(2026,12,9);
    var valuation=new StockValuePage("",false,1,false,[new StockValueRow{ProductId=1,Code="P1",Name="Known",Unit="PCS",Quantity=3m,CostValue=1m},new StockValueRow{ProductId=2,Code="P2",Name="Unknown",Unit="PCS",Quantity=2m}],1m,1);
    var profit=new ProductProfitPage(date,date,1,false,[new ProductProfitRow{ProductId=1,Code="P1",Name="Known",Unit="PCS",Revenue=3m,Cost=1m},new ProductProfitRow{ProductId=2,Code="P2",Name="Unknown",Unit="PCS",Revenue=5m,UnknownLines=1}],2m,1);
    foreach(var doc in new[]{("valuation",CostReportsPdf.Valuation(valuation,company,branch,"Tester")),("gross-profit",CostReportsPdf.Profit(profit,company,branch,"Tester"))})
    {
        if(doc.Item2.Length<100 || System.Text.Encoding.ASCII.GetString(doc.Item2,0,4)!="%PDF") throw new Exception("Invalid cost report PDF.");
        File.WriteAllBytes(Path.Combine(args[0],$"{lang}-{doc.Item1}.pdf"),doc.Item2);costReportCases++;
    }
}
Console.WriteLine($"PASS {costReportCases}/4 valuation and gross profit PDF cases including unknown cost.");
int workshopDocs=0;
foreach(var lang in new[]{"en-KW","ar-KW"})
{
    CultureInfo.CurrentUICulture=CultureInfo.GetCultureInfo(lang);
    var company=new CompanyProfile{Name="Test",ArabicName="اختبار"};
    var branch=new Branch{Code="1",Name="Test branch",ArabicName="فرع"};
    var job=new JobCardRow{Number="JOB-1",Customer="Customer",Vehicle="Vehicle",Km=12345,FuelLevel=2,Complaint="Brake check",Status=5,CreatedUtc=new DateTime(2026,12,12)};
    var checks=Enumerable.Range(1,13).Select(i=>new JobInspectionItem{Item=i,Result=i%3+1,Note="Saved test reading"}).ToArray();
    var lines=new[]{new JobEstimateLine{ServiceId=1,Description="Service",Quantity=1},new JobEstimateLine{ProductId=2,Description="Part",Quantity=2}};
    var customerOnly=new JobCardRow{Number="JOB-2",Customer="Customer",Status=1,CreatedUtc=job.CreatedUtc};
    foreach(var doc in new[]{("job-card",JobDocumentPdf.Render(job,checks,lines,false,company,branch,"Tester")),("inspection",JobDocumentPdf.Render(job,checks,lines,true,company,branch,"Tester")),("vehicle-off-job",JobDocumentPdf.Render(customerOnly,[],[],false,company,branch,"Tester")),("stock-voucher",InventoryReportPdf.Voucher(new StockVoucherRow{Number="ST-1",Kind=StockKind.Opening,PostedUtc=job.CreatedUtc,BranchName="Test branch"},[new StockMovementRow{Code="1",Name="Part",Unit="PCS",Quantity=2}],company,branch,"Tester"))})
    {
        if(doc.Item2.Length<100 || System.Text.Encoding.ASCII.GetString(doc.Item2,0,4)!="%PDF")throw new Exception("Invalid workshop or stock PDF "+doc.Item1);
        File.WriteAllBytes(Path.Combine(args[0],$"{lang}-{doc.Item1}.pdf"),doc.Item2);workshopDocs++;
    }
}
Console.WriteLine($"PASS {workshopDocs}/8 bilingual job card, inspection, vehicle-off and stock voucher PDF cases.");

int checkDocuments=0;
foreach(var lang in new[]{"en-KW","ar-KW"})
{
    CultureInfo.CurrentUICulture=CultureInfo.GetCultureInfo(lang);
    var company=new CompanyProfile{Name="Test"};
    var branch=new Branch{Code="1",Name="Branch"};
    var job=new JobCardRow{Number="JOB-CHECK",Customer="Customer",Status=8};
    foreach(var module in Enumerable.Range(1,10).Where(JobServiceCheckRow.Supported))
    {
        var component=ServiceCheckCatalog.Components(module).First();
        var field=ServiceCheckCatalog.Fields(module).First();
        var input=new JobServiceCheckInput{Module=module,Component=component.Code,Readings=new(){[field.Key]=field.Numeric?field.Minimum.ToString(CultureInfo.InvariantCulture):"Actual test"}};
        if(!ServiceCheckCatalog.TryReadings(input,out var json))throw new Exception("Invalid fixture "+module);
        var row=new JobServiceCheckRow{Module=module,Component=component.Code,Stage=2,Passed=true,Service="Test service",Findings="Saved findings",Measurements="Saved measurement",ReadingsJson=json,Recorder="Tester",RecordedUtc=new DateTime(2026,12,12)};
        var bytes=JobDocumentPdf.RenderChecks(job,[row],company,branch,"Tester");
        if(bytes.Length<100||System.Text.Encoding.ASCII.GetString(bytes,0,4)!="%PDF")throw new Exception("Invalid specialized check PDF "+module);
        File.WriteAllBytes(Path.Combine(args[0],$"{lang}-service-check-{module}.pdf"),bytes);checkDocuments++;
    }
}
Console.WriteLine($"PASS {checkDocuments}/16 specialized service-check PDF cases.");

foreach(var lang in new[]{"en-KW","ar-KW"})
{
 CultureInfo.CurrentUICulture=CultureInfo.GetCultureInfo(lang);
 var aging=new SupplierAgingRow{SupplierId=1,SupplierName="Supplier",Undated=1m,Current=2m,Days1To30=3m,Days31To60=4m,Days61To90=5m,Over90=6m};
 if(aging.Total!=21m||aging.Overdue!=18m)throw new Exception("Aging totals mismatch.");
 foreach(var empty in new[]{false,true})
 {
  var pdf=SupplierStatementPdf.RenderAging(new DateOnly(2026,12,12),empty?[]:[aging],new CompanyProfile{Name="Test"},new Branch{Code="1",Name="Branch"},"Tester");
  if(pdf.Length<100||System.Text.Encoding.ASCII.GetString(pdf,0,4)!="%PDF")throw new Exception("Aging PDF invalid.");
  File.WriteAllBytes(Path.Combine(args[0],$"{lang}-supplier-aging-{empty}.pdf"),pdf);
 }
}
Console.WriteLine("PASS 4 bilingual supplier aging PDF cases.");
int stockChecks=0;
foreach(var lang in new[]{"en-KW","ar-KW"})
{
 CultureInfo.CurrentUICulture=CultureInfo.GetCultureInfo(lang);
 foreach(var stockRowCount in new[]{0,5,120})
 {
  var rows=Enumerable.Range(1,stockRowCount).Select(i=>new StockBalanceRow{
   Code=i.ToString(),Barcode="000"+i,Name=lang=="ar-KW"?"قطعة اختبار "+i:"Test brake pad "+i,
   Unit=i%5==0?"LTR":"PCS",Quantity=i%5==0?1.125m:i%4==0?0: i%4==1?1:20,
   MinimumStock=2,MaximumStock=i%3==0?null:10m
  }).ToList();
  var bytes=InventoryReportPdf.Balances(rows,"",null,new CompanyProfile{Name="Test"},new Branch{Code="1",Name="Branch"},"Tester");
  using var stream=new MemoryStream(bytes,false);
  using var pdf=PdfSharp.Pdf.IO.PdfReader.Open(stream,PdfSharp.Pdf.IO.PdfDocumentOpenMode.Import);
  if(pdf.PageCount<1 || stockRowCount==120 && pdf.PageCount<2)throw new Exception("Stock PDF pagination incorrect.");
  File.WriteAllBytes(Path.Combine(args[0],$"{lang}-stock-{stockRowCount}.pdf"),bytes);
  stockChecks++;
 }
}
Console.WriteLine($"PASS {stockChecks}/6 stock PDF render cases, including multipage and Arabic.");
'@ | Set-Content -Path (Join-Path $temp 'Program.cs') -Encoding UTF8
& dotnet run --project (Join-Path $temp 'VatRenderTest.csproj') -c Release -- $temp
if ($LASTEXITCODE -ne 0) { throw "VAT render test failed; inspect $temp" }
