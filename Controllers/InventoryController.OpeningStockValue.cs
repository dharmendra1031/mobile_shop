using ClosedXML.Excel;
using Garage_spare_parts.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Garage_spare_parts.Controllers;

public partial class InventoryController
{
    [HttpGet,ResponseCache(NoStore=true,Location=ResponseCacheLocation.None)]
    public async Task<IActionResult> OpeningStockValue(DateOnly? from,DateOnly? to,bool excel=false,CancellationToken ct=default)
    {
        if(!ModelState.IsValid || !DatesValid(from,to))return BadRequest();
        if(excel && !await CanExport())return Forbid();
        var start=from is DateOnly a?KuwaitMidnight(a):(DateTime?)null;
        var end=to is DateOnly b?KuwaitMidnight(b.AddDays(1)):(DateTime?)null;
        var rows=await Db.Database.SqlQuery<OpeningStockValueRow>($"""
            SELECT v.Id VoucherId,v.Number,v.PostedUtc,COALESCE(b.Name,N'') Brand,p.Name PartNumber,u.Name Unit,
                   m.Quantity,m.CostAmount OpeningValue,
                   CONVERT(decimal(18,3),COALESCE(reversed.Quantity,0)) ReversedQuantity,
                   CONVERT(decimal(18,3),CASE WHEN reversed.Lines=0 THEN 0
                       WHEN reversed.Lines=reversed.Valued THEN reversed.Cost ELSE NULL END) ReversedValue
            FROM dbo.StockMovements m
            JOIN dbo.StockVouchers v ON v.Id=m.VoucherId
            JOIN dbo.Products p ON p.Id=m.ProductId
            JOIN dbo.Lookups u ON u.Id=m.UnitId
            LEFT JOIN dbo.Lookups b ON b.Id=p.BrandId AND b.Kind=7
            OUTER APPLY(
                SELECT COUNT_BIG(*) Lines,COUNT_BIG(x.CostAmount) Valued,
                       SUM(-x.Quantity) Quantity,SUM(-x.CostAmount) Cost
                FROM dbo.StockVouchers rv JOIN dbo.StockMovements x ON x.VoucherId=rv.Id
                WHERE rv.OriginalId=v.Id AND rv.Kind=8 AND x.ProductId=m.ProductId AND x.BranchId=m.BranchId
            ) reversed
            WHERE v.Kind=1 AND m.BranchId={BranchId}
                AND ({start} IS NULL OR v.PostedUtc>={start})
                AND ({end} IS NULL OR v.PostedUtc<{end})
            """).OrderBy(x=>x.PostedUtc).ThenBy(x=>x.VoucherId).ThenBy(x=>x.Brand).ThenBy(x=>x.PartNumber)
            .Take(10001).ToListAsync(ct);
        if(rows.Count>10000)return BadRequest(UiText.Pick("Narrow the report by date.","ضيّق التقرير حسب التاريخ."));
        if(!excel)
        {
            ViewData["From"]=from;ViewData["To"]=to;
            ViewData["CanExport"]=await CanExport();
            return View(rows);
        }
        using var book=new XLWorkbook();
        var sheet=book.AddWorksheet("Opening Stock Value");
        string[] headers=["Voucher","Posted date (Kuwait)","Brand","PartNumber","UOM","Opening quantity","Posted cost per unit KD","Opening value KD",
            "Reversed quantity","Reversed value KD","Effective opening quantity","Effective opening value KD"];
        for(var i=0;i<headers.Length;i++)sheet.Cell(1,i+1).Value=headers[i];
        for(var i=0;i<rows.Count;i++)
        {
            var x=rows[i];var r=i+2;
            sheet.Cell(r,1).Value=x.Number;
            sheet.Cell(r,2).Value=x.PostedUtc.AddHours(3);
            sheet.Cell(r,3).Value=x.Brand;sheet.Cell(r,4).Value=x.PartNumber;sheet.Cell(r,5).Value=x.Unit;
            sheet.Cell(r,6).Value=x.Quantity;if(x.PostedUnitCost.HasValue)sheet.Cell(r,7).Value=x.PostedUnitCost.Value;if(x.OpeningValue.HasValue)sheet.Cell(r,8).Value=x.OpeningValue.Value;
            sheet.Cell(r,9).Value=x.ReversedQuantity;if(x.ReversedValue.HasValue)sheet.Cell(r,10).Value=x.ReversedValue.Value;
            sheet.Cell(r,11).Value=x.EffectiveQuantity;if(x.EffectiveValue.HasValue)sheet.Cell(r,12).Value=x.EffectiveValue.Value;
        }
        var total=rows.Count+3;
        sheet.Cell(total,5).Value="Known value only";
        sheet.Cell(total,6).Value=rows.Sum(x=>x.Quantity);sheet.Cell(total,8).Value=rows.Sum(x=>x.OpeningValue??0m);
        sheet.Cell(total,9).Value=rows.Sum(x=>x.ReversedQuantity);sheet.Cell(total,10).Value=rows.Sum(x=>x.ReversedValue??0m);
        sheet.Cell(total,11).Value=rows.Sum(x=>x.EffectiveQuantity);sheet.Cell(total,12).Value=rows.Sum(x=>x.EffectiveValue??0m);
        sheet.Cell(total+1,5).Value="Unknown effective cost rows";sheet.Cell(total+1,12).Value=rows.Count(x=>!x.EffectiveValue.HasValue);
        sheet.Row(1).Style.Font.Bold=true;sheet.Row(total).Style.Font.Bold=true;
        sheet.Column(2).Style.DateFormat.Format="dd-MM-yyyy HH:mm";
        sheet.Columns(6,12).Style.NumberFormat.Format="0.000";
        for(var i=1;i<=headers.Length;i++)sheet.Column(i).Width=i==4?40:24;
        sheet.SheetView.FreezeRows(1);
        using var buffer=new MemoryStream();book.SaveAs(buffer);
        return File(buffer.ToArray(),"application/vnd.openxmlformats-officedocument.spreadsheetml.sheet","Opening_Stock_Value.xlsx");
    }
}
