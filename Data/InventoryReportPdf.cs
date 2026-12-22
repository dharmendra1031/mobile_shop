using Garage_spare_parts.Models;

namespace Garage_spare_parts.Data;

// Stock balances have their own compact layout; other inventory reports reuse the shared renderer.
public static class InventoryReportPdf
{
    public static byte[] Balances(IReadOnlyList<StockBalanceRow> rows,string search,string? status,CompanyProfile? company,Branch branch,string printedBy)
    {
        if(rows.Count>1000) throw new ArgumentException("A bounded complete report is required.");
        var title=status switch
        {
            "low"=>UiText.Pick("Low stock report","تقرير المخزون المنخفض"),
            "out"=>UiText.Pick("Out of stock report","تقرير المخزون النافد"),
            "over"=>UiText.Pick("Above maximum stock report","تقرير المخزون فوق الحد الأقصى"),
            _=>UiText.Pick("Current stock report","تقرير المخزون الحالي")
        };
        string[] headers=[UiText.Pick("SKU","رمز الصنف"),UiText.Pick("Model Number","رقم الموديل"),UiText.Get("Unit"),
            UiText.Pick("Available qty","الكمية المتاحة"),UiText.Pick("Minimum","الحد الأدنى"),UiText.Pick("Maximum","الحد الأقصى")];
        // Existing fractional piece records remain visible rather than silently rounded.
        static string Qty(decimal? value,string unit)=>value.HasValue
            ? value.Value.ToString(unit.Equals("PCS",StringComparison.OrdinalIgnoreCase) && value.Value==decimal.Truncate(value.Value)?"N0":"N3")
            : "—";
        var outCount=rows.Count(r=>r.Quantity<=0);
        var lowCount=rows.Count(r=>r.Quantity>0 && r.Quantity<=r.MinimumStock);
        var overCount=rows.Count(r=>r.Quantity>0 && r.Quantity>r.MinimumStock && r.MaximumStock.HasValue && r.Quantity>r.MaximumStock.Value);
        var normalCount=rows.Count-outCount-lowCount-overCount;
        string statusText(StockBalanceRow r)=>r.Quantity<=0?UiText.Pick("Out of stock","نفد المخزون"):
            r.Quantity<=r.MinimumStock?UiText.Pick("Low stock","مخزون منخفض"):
            r.MaximumStock.HasValue && r.Quantity>r.MaximumStock.Value?UiText.Pick("Above maximum","فوق الحد الأقصى"):
            UiText.Pick("In stock","متوفر");
        var summary=string.Join("   |   ",UiText.Pick("Products","الأصناف")+": "+rows.Count,
            UiText.Pick("In stock","متوفر")+": "+normalCount,UiText.Pick("Low stock","منخفض")+": "+lowCount,
            UiText.Pick("Out of stock","نافد")+": "+outCount,UiText.Pick("Above maximum","فوق الحد")+": "+overCount);
        return SupplierStatementPdf.RenderTable(title,
            UiText.Pick("Report date","تاريخ التقرير")+": "+DateTime.UtcNow.AddHours(3).ToString("dd-MM-yyyy HH:mm")+" | "+
            UiText.Pick("Search","بحث")+": "+(search.Length==0?UiText.Get("All"):search),
            summary,UiText.Pick("— = No maximum","— = بلا حد أقصى"),
            headers,rows.Select(row=>new object[]{row.Code,row.Name,row.Unit,row.Quantity,row.MinimumStock,
                (object?)row.MaximumStock??DBNull.Value,row.Barcode,statusText(row),Qty(row.Quantity,row.Unit),Qty(row.MinimumStock,row.Unit),Qty(row.MaximumStock,row.Unit)}),company,branch,printedBy,stockBalances:true);
    }

    public static byte[] Ledger(IReadOnlyList<StockMovementRow> rows,string search,string? product,DateOnly? from,DateOnly? to,StockKind? kind,CompanyProfile? company,Branch branch,string printedBy,StockLedgerSummary? summary=null)
    {
        if(rows.Count>1000) throw new ArgumentException("A bounded complete report is required.");
        string[] headers=[UiText.Pick("Posted date / time","تاريخ ووقت الترحيل"),UiText.Pick("Voucher","السند"),UiText.Get("Type"),UiText.Pick("SKU","رمز الصنف"),UiText.Pick("Model Number","رقم الموديل"),UiText.Get("Unit"),
            UiText.Pick("Quantity in","كمية الوارد"),UiText.Pick("Quantity out","كمية الصادر"),UiText.Pick("Running balance","الرصيد الجاري")];
        var all=UiText.Get("All");
        var period=ReportPeriod.Range(from,to)+" | "+(kind.HasValue?StockText.Name(kind.Value):all)
            +" | "+(product??all)+(search.Length==0?"":" | "+search);
        var reportRows=rows.Select(row=>new object[]{row.PostedUtc.AddHours(3).ToString("dd-MM-yyyy HH:mm"),row.Number,StockText.Name(row.Kind),
                row.Code,row.Name,row.Unit,Math.Max(0m,row.Quantity),Math.Max(0m,-row.Quantity),(object?)row.RunningQuantity??DBNull.Value}).ToList();
        var total=UiText.Pick("Movements","الحركات")+": "+rows.Count;
        if(summary is not null)
        {
            reportRows.Insert(0,new object[]{"—",UiText.Pick("Opening balance","الرصيد الافتتاحي"),"—","—",summary.Product,summary.Unit,0m,0m,summary.Opening});
            reportRows.Add(new object[]{"—",UiText.Pick("Total / closing balance","الإجمالي / الرصيد الختامي"),"—","—",summary.Product,summary.Unit,summary.QuantityIn,summary.QuantityOut,summary.Closing});
            total=UiText.Pick("Opening","الافتتاحي")+": "+summary.Opening.ToString("N3")+" | "+
                UiText.Pick("Total in","إجمالي الوارد")+": "+summary.QuantityIn.ToString("N3")+" | "+
                UiText.Pick("Total out","إجمالي الصادر")+": "+summary.QuantityOut.ToString("N3")+" | "+
                UiText.Pick("Closing","الختامي")+": "+summary.Closing.ToString("N3")+" "+summary.Unit;
        }
        var scope=summary is null
            ?UiText.Pick("Running balance is per product. Select a product for opening, in/out totals and closing; no mixed-product totals.","الرصيد الجاري لكل صنف. اختر صنفاً للأرصدة والإجماليات؛ لا جمع للأصناف المختلفة.")
            :UiText.Pick("Balances and totals include all posted movements for the product and date range. Search and voucher type only filter displayed movement rows.","تشمل الأرصدة والإجماليات جميع حركات الصنف والفترة المرحّلة. البحث ونوع السند يرشحان صفوف الحركات فقط.");
        return SeparatedReportPdf.Render(UiText.Pick("Stock ledger","دفتر المخزون"),period,total,scope,headers,[1.3,1.3,1.1,.7,1.7,.6,1.2,1.2,1.4],reportRows,company,branch,printedBy,6);
    }

    public static byte[] Voucher(StockVoucherRow voucher,IReadOnlyList<StockMovementRow> rows,CompanyProfile? company,Branch branch,string printedBy)
    {
        bool adjustment=voucher.Kind is StockKind.AdjustmentIn or StockKind.AdjustmentOut;
        string[] headers=[UiText.Pick("SKU / item code","رمز الصنف"),UiText.Get("Product"),UiText.Get("Unit"),
            UiText.Pick("Before qty","الكمية قبل"),
            adjustment?UiText.Pick("Adjustment qty","كمية التسوية"):UiText.Pick("Movement qty (+/-)","كمية الحركة (+/-)"),
            UiText.Pick("After qty","الكمية بعد")];
        return SupplierStatementPdf.RenderTable(UiText.Pick("Stock voucher","سند مخزون")+" — "+voucher.Number,
            voucher.PostedUtc.AddHours(3).ToString("dd-MM-yyyy HH:mm")+" | "+StockText.Name(voucher.Kind)+" | "+voucher.BranchName+" "+voucher.DestinationName,
            UiText.Pick("Movements","الحركات")+": "+rows.Count+" | "+UiText.Get("Status")+": "+voucher.StatusLabel, string.Join(" | ",new[]{UiText.Pick("Reason / notes","السبب / الملاحظات")+": "+voucher.Note,UiText.Pick("Posted by","رحل بواسطة")+": "+voucher.UserName,voucher.OriginalNumber is null?"":UiText.Pick("Original voucher","السند الأصلي")+": "+voucher.OriginalNumber}.Where(x=>x.Length>0)),
            headers,rows.Select(row=>new object[]{row.Code,row.Name,row.Unit,
                (object?)(row.RunningQuantity-row.Quantity)??DBNull.Value,row.Quantity,(object?)row.RunningQuantity??DBNull.Value}),company,branch,printedBy);
    }
}
