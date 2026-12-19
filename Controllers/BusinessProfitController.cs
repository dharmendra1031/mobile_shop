using Garage_spare_parts.Data;
using Garage_spare_parts.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
namespace Garage_spare_parts.Controllers;
[Authorize]
public sealed class BusinessProfitController(AppDbContext db,AccessControl access):Controller
{
 [HttpGet]
 public async Task<IActionResult> Index(DateOnly? from=null,DateOnly? to=null,int? branchId=null,string? mode=null,string? output=null,CancellationToken ct=default)
 {
  var settings=(await access.SettingsAsync())!;
  if(!await access.CanAsync("Reports","View")||!await access.CanAsync("Sales","View")||!await access.CanAsync("Expenses","View"))return Forbid();
  var parts=settings.SpareParts&&await access.CanAsync("Inventory","View");
  var garage=settings.Garage&&await access.CanAsync("JobCards","View")&&(!settings.SpareParts||parts);
  mode??=parts&&garage?"combined":garage?"garage":"parts";
  if(mode is not ("parts" or "garage" or "combined"))return BadRequest();
  var useParts=mode is "parts" or "combined";var useGarage=mode is "garage" or "combined";
  if(useParts&&!parts||useGarage&&!garage)return Forbid();
  if(output=="pdf"&&!await access.CanAsync("Reports","Print")||output=="csv"&&!await access.CanAsync("Reports","Export"))return Forbid();
  var current=HttpContext.Session.GetInt32("BranchId")!.Value;var id=branchId??current;
  var branches=await ReportBranchScope.Branches(db,access,current,ct);
  if(!branches.Any(b=>b.Id==id)||!await access.CanUseBranchAsync(id))return Forbid();
  var today=DateOnly.FromDateTime(DateTime.UtcNow.AddHours(3));var first=from??today.AddDays(1-today.Day);var last=to??today;
  if(!ModelState.IsValid||first.Year<1900||first>last||last>today||last.DayNumber-first.DayNumber>366||output is not (null or "pdf" or "csv"))return BadRequest();
  var start=first.ToDateTime(TimeOnly.MinValue).AddHours(-3);var end=last.AddDays(1).ToDateTime(TimeOnly.MinValue).AddHours(-3);
  decimal retailGross=0,retailReturns=0,retailCost=0,retailWarranty=0,garageGross=0,garageReturns=0,garageParts=0,service=0,labour=0,partsCost=0,labourCost=0,commission=0,warranty=0,direct=0;
  long unknownRetail=0,unknownGarage=0;
  if(useParts)
  {
   var x=await RetailMarginQuery.Query(db,id,start,end).GroupBy(r=>1).Select(g=>new{Gross=g.Sum(r=>r.Revenue),Returned=g.Sum(r=>r.Returned),Cost=g.Sum(r=>r.PartsCost??0),Warranty=g.Sum(r=>r.WarrantyCost??0),Unknown=g.LongCount(r=>r.PartsCost==null||r.WarrantyCost==null)}).SingleOrDefaultAsync(ct);
   if(x!=null){retailGross=x.Gross;retailReturns=x.Returned;retailCost=x.Cost;retailWarranty=x.Warranty;unknownRetail=x.Unknown;}
  }
  if(useGarage)
  {
   var x=await JobMarginQuery.Query(db,id,start,end).GroupBy(r=>1).Select(g=>new{Gross=g.Sum(r=>r.OriginalRevenue),Returned=g.Sum(r=>r.ReturnedRevenue),Parts=g.Sum(r=>r.PartsRevenue),Service=g.Sum(r=>r.ServiceRevenue),Labour=g.Sum(r=>r.LabourRevenue),Cost=g.Sum(r=>r.PartsCost??0),LabourCost=g.Sum(r=>r.LabourCost??0),Commission=g.Sum(r=>r.ApprovedCommission??0),Warranty=g.Sum(r=>(r.WarrantyPartsCost??0)+(r.WarrantyLabourCost??0)),Direct=g.Sum(r=>r.AttributedExpense),Unknown=g.LongCount(r=>r.PartsCost==null||r.LabourCost==null||r.ApprovedCommission==null||r.WarrantyPartsCost==null||r.WarrantyLabourCost==null)}).SingleOrDefaultAsync(ct);
   if(x!=null){garageGross=x.Gross;garageReturns=x.Returned;garageParts=x.Parts;service=x.Service;labour=x.Labour;partsCost=x.Cost;labourCost=x.LabourCost;commission=x.Commission;warranty=x.Warranty;direct=x.Direct;unknownGarage=x.Unknown;}
  }
  var expense=await db.Database.SqlQuery<CombinedExpenseRow>($"""
   SELECT CONVERT(decimal(28,3),COALESCE(SUM(CASE WHEN a.Scope=2 THEN a.GarageAmount ELSE 0 END),0)) GarageOverhead,
     CONVERT(decimal(28,3),COALESCE(SUM(CASE WHEN a.Scope IN(1,2) THEN e.Amount-a.GarageAmount WHEN a.Scope=3 THEN e.Amount ELSE 0 END),0)) OtherExpense,
     CONVERT(decimal(28,3),COALESCE(SUM(CASE WHEN a.Id IS NULL THEN e.Amount ELSE 0 END),0)) Unclassified,
     COUNT_BIG(CASE WHEN a.Id IS NULL THEN 1 END) UnclassifiedCount
   FROM dbo.Expenses e LEFT JOIN dbo.WorkshopExpenseAttributions a ON a.ExpenseId=e.Id AND a.RevokedUtc IS NULL
   WHERE e.BranchId={id} AND e.ExpenseDate>={first.ToDateTime(TimeOnly.MinValue)} AND e.ExpenseDate<={last.ToDateTime(TimeOnly.MinValue)}
   AND e.OriginalId IS NULL AND NOT EXISTS(SELECT 1 FROM dbo.Expenses er WHERE er.OriginalId=e.Id)
   AND NOT EXISTS(SELECT 1 FROM dbo.CommissionApprovals c WHERE c.ExpenseId=e.Id)
   """).SingleAsync(ct);
  // Unclassified expenses in a strictly spare-parts-only installation have no garage allocation.
  // In any installation with garage history, require explicit classification rather than guessing.
  var hasGarageHistory=await db.Database.SqlQuery<int>($"SELECT Id AS Value FROM dbo.JobCards WHERE BranchId={id}").AnyAsync(ct);
  var other=useParts?expense.OtherExpense+(!settings.Garage&&!hasGarageHistory?expense.Unclassified:0):0;
  var unclassified=!settings.Garage&&!hasGarageHistory?0:expense.UnclassifiedCount;
  var overhead=useGarage?expense.GarageOverhead:0;
  var revenue=retailGross+garageGross-retailReturns-garageReturns;
  var unknown=unknownRetail+unknownGarage;
  decimal? gross=unknown==0?revenue-retailCost-partsCost-labourCost:null;
  decimal? net=unknown==0&&unclassified==0?gross-commission-warranty-retailWarranty-direct-overhead-other:null;
  var metrics=new List<ProfitMetric>();
  void Add(string en,string ar,decimal? v)=>metrics.Add(new(UiText.Pick(en,ar),v));
  Add("Spare parts retail net revenue","صافي إيراد بيع القطع",retailGross-retailReturns);
  Add("Garage parts net revenue","صافي إيراد قطع الورشة",garageParts);
  Add("Garage service net revenue","صافي إيراد الخدمة",service);
  Add("Garage labour net revenue","صافي إيراد الأجور",labour);
  Add("Original revenue excluding VAT","الإيراد الأصلي دون الضريبة",retailGross+garageGross);
  Add("Sales returns excluding VAT","المرتجعات دون الضريبة",retailReturns+garageReturns);
  Add("Combined net revenue","صافي الإيراد المجمع",revenue);
  Add("Known actual parts cost","تكلفة القطع الفعلية المعروفة",retailCost+partsCost);
  Add("Known direct labour cost","تكلفة العمل المباشرة المعروفة",labourCost);
  Add("Gross profit (only if costs known)","الربح الإجمالي عند اكتمال التكلفة",gross);
  Add("Approved commission","العمولة المعتمدة",commission);
  Add("Known warranty cost","تكلفة الضمان المعروفة",warranty+retailWarranty);
  Add("Attributed job expenses","مصروفات العمل المخصصة",direct);
  Add("Garage overhead","المصروفات العامة للورشة",overhead);
  Add("Other business expenses","مصروفات الأعمال الأخرى",other);
  Add("Unclassified expenses (all scopes)","المصروفات غير المصنفة",unclassified==0?0:expense.Unclassified);
  Add("Operating net profit","صافي الربح التشغيلي",net);
  var result=new CombinedProfitPage(first,last,id,mode,branches,parts,garage,metrics,unknown,unclassified);
  string Amount(decimal? v)=>v?.ToString("0.000",System.Globalization.CultureInfo.InvariantCulture)??UiText.Pick("Unknown","مجهول");
  Response.Headers.CacheControl="no-store";
  if(output=="csv")
  {
   var b=new System.Text.StringBuilder();b.AppendLine(string.Join(",",new[]{UiText.Pick("Metric","المؤشر"),"KD"}.Select(ReportCsv.Cell)));
   foreach(var m in metrics)b.AppendLine(string.Join(",",new[]{m.Label,Amount(m.Value)}.Select(ReportCsv.Cell)));
   b.AppendLine(ReportCsv.Cell(result.Scope));
   return File(new System.Text.UTF8Encoding(true).GetPreamble().Concat(System.Text.Encoding.UTF8.GetBytes(b.ToString())).ToArray(),"text/csv; charset=utf-8","business-profit.csv");
  }
  if(output=="pdf")
  {
   var company=await db.Companies.AsNoTracking().SingleOrDefaultAsync(x=>x.Id==1,ct);
   return File(SupplierStatementPdf.RenderTable(UiText.Pick("Business operating profit","الربح التشغيلي للأعمال"),first.ToString("dd-MM-yyyy")+" – "+last.ToString("dd-MM-yyyy"),mode,result.Scope,
   [UiText.Pick("Metric","المؤشر"),"KD","—","—","—","—"],metrics.Select(m=>new object[]{m.Label,Amount(m.Value),"",0m,DBNull.Value,DBNull.Value}),company,branches.Single(b=>b.Id==id),User.Identity?.Name??"",textOnly:true),"application/pdf");
  }
  return View(result);
 }
}
