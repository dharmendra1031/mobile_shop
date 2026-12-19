using Garage_spare_parts.Data;
using Garage_spare_parts.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
namespace Garage_spare_parts.Controllers;
[Authorize]
public sealed class ServiceReportsController(AppDbContext db,AccessControl access):Controller
{
 [HttpGet]
 public async Task<IActionResult> Index(int module,int? branchId=null,DateOnly? from=null,DateOnly? to=null,string? q=null,int? customerId=null,int? vehicleId=null,int? technicianId=null,int? serviceId=null,int? status=null,int page=1,string? output=null,CancellationToken ct=default)
 {
  var settings=(await access.SettingsAsync())!;
  if(!settings.EnabledServices().Contains((GarageServiceModule)module)||!await access.CanAsync("JobCards","View")||!await access.CanAsync("Reports","View"))return Forbid();
  if(vehicleId.HasValue&&!settings.Vehicle||technicianId.HasValue&&!settings.TechnicianAssignment)return Forbid();
  if(output=="pdf"&&!await access.CanAsync("Reports","Print")||output=="csv"&&!await access.CanAsync("Reports","Export"))return Forbid();
  var current=HttpContext.Session.GetInt32("BranchId")!.Value;var branch=branchId??current;
  var branches=await ReportBranchScope.Branches(db,access,current,ct);
  if(!branches.Any(b=>b.Id==branch)||!await access.CanUseBranchAsync(branch))return Forbid();
  var today=DateOnly.FromDateTime(DateTime.UtcNow.AddHours(3));var first=from??today.AddDays(1-today.Day);var last=to??today;q=q?.Trim()??"";
  if(!ModelState.IsValid||first.Year<1900||first>last||last>today||last.DayNumber-first.DayNumber>366||q.Length>150||customerId is <=0||vehicleId is <=0||technicianId is <=0||serviceId is <=0||status is <1 or >12||output is not (null or "pdf" or "csv"))return BadRequest();
  var start=first.ToDateTime(TimeOnly.MinValue).AddHours(-3);var end=last.AddDays(1).ToDateTime(TimeOnly.MinValue).AddHours(-3);
  var sales=await access.CanAsync("Sales","View");
  var inventory=await access.CanAsync("Inventory","View");
  var financial=sales&&await access.CanAsync("CustomerAccounts","View");
  var query=db.Database.SqlQuery<ServiceReportRow>($"""
   SELECT j.Id JobId,j.Number,j.CreatedUtc,c.Name Customer,COALESCE(v.Number,N'') Vehicle,t.Name Technician,j.Status,
   CASE WHEN {sales}=1 THEN i.Number END InvoiceNumber,
   CASE WHEN {sales}=1 AND i.Id IS NOT NULL THEN CONVERT(decimal(28,3),COALESCE(a.ServiceRevenue,0)) END ServiceRevenue,
   CASE WHEN {sales}=1 AND i.Id IS NOT NULL THEN CONVERT(decimal(28,3),COALESCE(a.LabourRevenue,0)) END LabourRevenue,
   CASE WHEN {sales}=1 AND i.Id IS NOT NULL THEN CONVERT(decimal(28,3),COALESCE(a.PartsRevenue,0)) END JobPartsRevenue,
   CASE WHEN {sales}=1 AND i.Id IS NOT NULL THEN CONVERT(decimal(28,3),COALESCE(a.InvoiceTotal,0)) END JobInvoiceTotal,
   CASE WHEN {financial}=1 AND i.Id IS NOT NULL THEN CONVERT(decimal(28,3),COALESCE(p.Paid,0)+COALESCE(ad.Amount,0)) END JobPaid,
   CASE WHEN {financial}=1 AND i.Id IS NOT NULL THEN CONVERT(decimal(28,3),COALESCE(a.InvoiceTotal,0)-COALESCE(p.Paid,0)-COALESCE(ad.Amount,0)) END JobOutstanding,
   CASE WHEN {sales}=1 AND i.Id IS NOT NULL AND {module}=10 THEN CONVERT(decimal(28,3),COALESCE(a.CallOut,0)) END CallOut,
   CASE WHEN {sales}=1 AND i.Id IS NOT NULL AND {module}=10 THEN CONVERT(decimal(28,3),COALESCE(a.Travel,0)) END Travel,
   CASE WHEN {sales}=1 AND i.Id IS NOT NULL AND {module}=10 THEN CONVERT(decimal(28,3),COALESCE(a.OnSite,0)) END OnSite,
   COALESCE((SELECT x.Name,x.Quantity,x.NetAmount,x.Requested FROM (
    SELECT l.Description Name,l.Quantity,l.NetAmount,N'' Requested FROM dbo.JobEstimateLines l JOIN dbo.GarageServices s ON s.Id=l.ServiceId WHERE l.JobCardId=j.Id AND s.Module={module} AND ({serviceId} IS NULL OR l.ServiceId={serviceId})
    UNION ALL SELECT r.ServiceName,CONVERT(decimal(18,3),1),NULL,N'Requested' FROM dbo.JobRequestedServices r WHERE r.JobCardId=j.Id AND r.Module={module} AND ({serviceId} IS NULL OR r.ServiceId={serviceId})
     AND NOT EXISTS(SELECT 1 FROM dbo.JobEstimateLines e WHERE e.JobCardId=j.Id AND e.ServiceId=r.ServiceId)
   ) x FOR JSON PATH),N'[]') ServicesJson,
   COALESCE((SELECT TOP(100) ch.Stage,ch.Component,ch.Findings,ch.Measurements,ch.ReadingsJson,ch.Passed,e.Description Service,u.UserName Recorder
     FROM dbo.JobServiceChecks ch LEFT JOIN dbo.JobEstimateLines e ON e.Id=ch.EstimateLineId JOIN dbo.Users u ON u.UserId=ch.UserId
     WHERE ch.JobCardId=j.Id AND ch.Module={module} AND ({serviceId} IS NULL OR e.ServiceId={serviceId})
     ORDER BY ch.Id DESC FOR JSON PATH),N'[]') ChecksJson,
   COALESCE((SELECT TOP(100) d.Stage,d.SystemType,d.TroubleCodes,d.Findings,d.LiveData,d.Cleared,d.ProgrammingNotes,u.UserName Recorder
     FROM dbo.JobDiagnosticRecords d JOIN dbo.Users u ON u.UserId=d.UserId WHERE d.JobCardId=j.Id AND {module}=4 ORDER BY d.Id DESC FOR JSON PATH),N'[]') DiagnosisJson,
   COALESCE((SELECT e.Description,e.Quantity,CONVERT(decimal(28,3),COALESCE(x.Issued,0)) Issued FROM dbo.JobEstimateLines e
    OUTER APPLY(SELECT -SUM(CONVERT(decimal(28,3),m.Quantity)) Issued FROM dbo.JobPartMovements m WHERE m.JobCardId=e.JobCardId AND m.ProductId=e.ProductId AND m.BranchId=j.BranchId) x
    WHERE e.JobCardId=j.Id AND e.ProductId IS NOT NULL AND {inventory}=1 FOR JSON PATH),N'[]') PartsJson,
   CASE WHEN {module}=1 AND {settings.Vehicle}=1 THEN COALESCE((SELECT DueDate,DueKm,Note FROM dbo.MaintenancePlans WHERE JobCardId=j.Id FOR JSON PATH),N'[]')
    WHEN {module}=10 THEN COALESCE((SELECT RequestType,CustomerLocation,VehicleLocation,MobileTeam,DispatchedUtc,ArrivedUtc,StartedUtc,CompletedUtc FROM dbo.MobileDispatches WHERE JobCardId=j.Id FOR JSON PATH),N'[]') ELSE N'[]' END ExtraJson,
   COALESCE((SELECT TOP(100) Id,Stage FROM dbo.JobPhotos WHERE JobCardId=j.Id AND {module}=8 AND {settings.PhotoUpload}=1 ORDER BY Id DESC FOR JSON PATH),N'[]') PhotosJson,
   COALESCE((SELECT TOP(100) b.Id,b.[Identity],b.Quantity,b.Status FROM dbo.BatteryCores b
    LEFT JOIN dbo.PartWarrantyClaims pc ON pc.Id=b.ClaimId LEFT JOIN dbo.SalesLines sl ON sl.Id=pc.LineId
    WHERE b.BranchId=j.BranchId AND (b.JobCardId=j.Id OR ({sales}=1 AND {settings.Warranty}=1 AND sl.InvoiceId=i.Id)) AND {module}=7 ORDER BY b.Id DESC FOR JSON PATH),N'[]') CoreJson,
   COALESCE((SELECT TOP(100) l.Id LineId,l.ProductName,w.WarrantyDays,pc.Id ClaimId FROM dbo.SalesLines l JOIN dbo.PartWarrantyTerms w ON w.LineId=l.Id LEFT JOIN dbo.PartWarrantyClaims pc ON pc.LineId=l.Id
    WHERE l.InvoiceId=i.Id AND {module}=7 AND {settings.Warranty}=1 AND {sales}=1 ORDER BY l.Id DESC,pc.Id DESC FOR JSON PATH),N'[]') WarrantyJson,
   COALESCE((SELECT TOP(100) Details FROM dbo.AccessLog WHERE TargetType=N'JobCard' AND TargetId=j.Id AND Action=N'Service package added' AND {module}=9 ORDER BY ChangedUtc DESC FOR JSON PATH),N'[]') PackageJson
   FROM dbo.JobCards j JOIN dbo.Customers c ON c.Id=j.CustomerId LEFT JOIN dbo.Vehicles v ON v.Id=j.VehicleId LEFT JOIN dbo.Technicians t ON t.Id=j.TechnicianId
   LEFT JOIN dbo.SalesInvoices i ON i.JobCardId=j.Id AND i.BranchId=j.BranchId
   OUTER APPLY(SELECT
    SUM(CONVERT(decimal(28,3),CASE WHEN s.Module={module} AND ({serviceId} IS NULL OR l.ServiceId={serviceId}) THEN n.NetRevenue-n.Labour ELSE 0 END)) ServiceRevenue,
    SUM(CONVERT(decimal(28,3),CASE WHEN s.Module={module} AND ({serviceId} IS NULL OR l.ServiceId={serviceId}) THEN n.Labour ELSE 0 END)) LabourRevenue,
    SUM(CONVERT(decimal(28,3),CASE WHEN l.ProductId IS NOT NULL THEN n.NetRevenue ELSE 0 END)) PartsRevenue,
    SUM(CONVERT(decimal(28,3),n.NetRevenue+l.TaxAmount-COALESCE(rr.Tax,0))) InvoiceTotal,
    SUM(CONVERT(decimal(28,3),CASE WHEN mt.ChargeType=1 THEN n.NetRevenue-n.Labour ELSE 0 END)) CallOut,
    SUM(CONVERT(decimal(28,3),CASE WHEN mt.ChargeType=2 THEN n.NetRevenue-n.Labour ELSE 0 END)) Travel,
    SUM(CONVERT(decimal(28,3),CASE WHEN mt.ChargeType=3 THEN n.NetRevenue-n.Labour ELSE 0 END)) OnSite
    FROM dbo.SalesLines l LEFT JOIN dbo.GarageServices s ON s.Id=l.ServiceId LEFT JOIN dbo.JobMobileChargeTypes mt ON mt.EstimateLineId=l.JobEstimateLineId
    OUTER APPLY(SELECT SUM(CONVERT(decimal(28,3),r.NetAmount)) Amount,SUM(CONVERT(decimal(28,3),r.TaxAmount)) Tax FROM dbo.SalesReturnLines r WHERE r.LineId=l.Id AND r.InvoiceId=l.InvoiceId) rr
    CROSS APPLY(SELECT CASE WHEN l.ProductId IS NULL AND l.Rate>0 THEN dbo.SalesReturnAllocation(l.NetAmount,l.Rate,l.LabourRate) ELSE CONVERT(decimal(18,3),0) END LabourNet) z
    CROSS APPLY(SELECT l.NetAmount-COALESCE(rr.Amount,0) NetRevenue,CASE WHEN l.ProductId IS NULL AND l.NetAmount>0 THEN z.LabourNet-dbo.SalesReturnAllocation(z.LabourNet,l.NetAmount,CONVERT(decimal(18,3),COALESCE(rr.Amount,0))) ELSE 0 END Labour) n
    WHERE l.InvoiceId=i.Id) a
   OUTER APPLY(SELECT SUM(CONVERT(decimal(28,3),CASE WHEN p.OriginalId IS NULL AND p.ReturnId IS NULL THEN p.Amount ELSE -p.Amount END)) Paid FROM dbo.SalesPayments p WHERE p.InvoiceId=i.Id) p
   OUTER APPLY(SELECT SUM(CONVERT(decimal(28,3),Amount)) Amount FROM dbo.AdvanceAllocations WHERE SalesInvoiceId=i.Id) ad
   WHERE j.BranchId={branch} AND j.CreatedUtc>={start} AND j.CreatedUtc<{end}
   AND ({customerId} IS NULL OR j.CustomerId={customerId}) AND ({vehicleId} IS NULL OR j.VehicleId={vehicleId}) AND ({technicianId} IS NULL OR j.TechnicianId={technicianId}) AND ({status} IS NULL OR j.Status={status})
   AND (EXISTS(SELECT 1 FROM dbo.JobEstimateLines e JOIN dbo.GarageServices s ON s.Id=e.ServiceId WHERE e.JobCardId=j.Id AND s.Module={module} AND ({serviceId} IS NULL OR e.ServiceId={serviceId}))
    OR EXISTS(SELECT 1 FROM dbo.JobRequestedServices r WHERE r.JobCardId=j.Id AND r.Module={module} AND ({serviceId} IS NULL OR r.ServiceId={serviceId})))
   """).Where(x=>x.Number.StartsWith(q)||x.Customer.StartsWith(q)||x.Vehicle.StartsWith(q)||(x.Technician!=null&&x.Technician.StartsWith(q)));
  var totalService=sales?await query.SumAsync(x=>x.ServiceRevenue??0,ct):(decimal?)null;
  var totalLabour=sales?await query.SumAsync(x=>x.LabourRevenue??0,ct):(decimal?)null;
  var ordered=query.OrderByDescending(x=>x.JobId);page=Math.Clamp(page,1,100000);
  if(output==null)page=await Garage_spare_parts.Data.ListPaging.PrepareAsync(this,ordered,page,ct);
  var data=output==null?await ordered.Skip((page-1)*10).Take(11).ToListAsync(ct):await ordered.Take(201).ToListAsync(ct);
  if(output!=null&&data.Count>200)return BadRequest(UiText.Pick("Narrow report filters to at most 200 jobs.","ضيق المرشحات إلى ٢٠٠ عمل كحد أقصى."));
  var result=new ServiceReportPage(module,branch,first,last,q,customerId,vehicleId,technicianId,serviceId,status,page,data.Count>10&&output==null,branches,output==null?data.Take(10).ToList():data,totalService,totalLabour);
  string Amount(decimal? x)=>x?.ToString("0.000",System.Globalization.CultureInfo.InvariantCulture)??"—";
  string Finance(ServiceReportRow x)=>string.Join(" | ",new[]{UiText.Pick("Service","الخدمة")+": "+Amount(x.ServiceRevenue),UiText.Pick("Labour","الأجور")+": "+Amount(x.LabourRevenue),UiText.Pick("Job parts","قطع العمل")+": "+Amount(x.JobPartsRevenue),UiText.Pick("Job invoice net","صافي فاتورة العمل")+": "+Amount(x.JobInvoiceTotal),UiText.Pick("Job paid","مدفوع العمل")+": "+Amount(x.JobPaid),UiText.Pick("Job outstanding","مستحق العمل")+": "+Amount(x.JobOutstanding),module==10?UiText.Pick("Call-out / travel / on-site","الزيارة / التنقل / ميداني")+": "+Amount(x.CallOut)+" / "+Amount(x.Travel)+" / "+Amount(x.OnSite):""});
  Response.Headers.CacheControl="no-store";
  if(output=="csv")
  {
   var b=new System.Text.StringBuilder();b.AppendLine(string.Join(",",new[]{UiText.Pick("Job","العمل"),UiText.Get("Date"),UiText.Get("Customer"),UiText.Get("Vehicle"),UiText.Pick("Technician","الفني"),UiText.Get("Status"),UiText.Pick("Financial amounts","المبالغ المالية"),UiText.Pick("Saved records","السجلات المحفوظة")}.Select(ReportCsv.Cell)));
   foreach(var row in data)b.AppendLine(string.Join(",",new[]{row.Number,MobileDispatchRow.LocalTime(row.CreatedUtc),row.Customer,row.Vehicle,row.Technician??"",JobStatusText.Name(row.Status),Finance(row),string.Join("\n",row.Details(module))}.Select(ReportCsv.Cell)));
   b.AppendLine(string.Join(",",new[]{UiText.Pick("Total module service / labour","إجمالي خدمة وأجور الوحدة"),Amount(totalService),Amount(totalLabour)}.Select(ReportCsv.Cell)));b.AppendLine(ReportCsv.Cell(result.Scope));
   return File(new System.Text.UTF8Encoding(true).GetPreamble().Concat(System.Text.Encoding.UTF8.GetBytes(b.ToString())).ToArray(),"text/csv; charset=utf-8","service-report.csv");
  }
  if(output=="pdf")
  {
   var rows=data.SelectMany(row=>new[]{new object[]{row.Number,row.Customer+" / "+row.Vehicle,JobStatusText.Name(row.Status)+" / "+row.Technician+" | "+Finance(row),0m,DBNull.Value,DBNull.Value}}.Concat(row.Details(module).Select(d=>new object[]{row.Number,"",d,0m,DBNull.Value,DBNull.Value}))).Take(1001).ToList();
   if(rows.Count>1000)return BadRequest(UiText.Pick("Narrow report filters for detailed PDF.","ضيق المرشحات لتقرير PDF المفصل."));
   var company=await db.Companies.AsNoTracking().SingleOrDefaultAsync(x=>x.Id==1,ct);
   return File(SupplierStatementPdf.RenderTable(result.Title,first.ToString("dd-MM-yyyy")+" – "+last.ToString("dd-MM-yyyy"),UiText.Pick("Module service / labour","خدمة وأجور الوحدة")+": "+Amount(totalService)+" / "+Amount(totalLabour),result.Scope,
    [UiText.Pick("Job","العمل"),UiText.Pick("Customer / vehicle","العميل / المركبة"),UiText.Pick("Saved details","التفاصيل المحفوظة"),"—","—","—"],rows,company,branches.Single(b=>b.Id==branch),User.Identity?.Name??"",textOnly:true),"application/pdf");
  }
  return View(result);
 }
}
