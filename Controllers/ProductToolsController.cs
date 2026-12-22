using System.ComponentModel.DataAnnotations;
using System.Data;
using Garage_spare_parts.Data;
using Garage_spare_parts.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
namespace Garage_spare_parts.Controllers;
[Authorize]
public sealed class ProductToolsController(AppDbContext db,AccessControl access):Controller
{
 [HttpGet]
 public async Task<IActionResult> PriceChecker(string? q,int page=1,CancellationToken ct=default)
 {
  if(!await access.CanAsync("Products","View"))return Forbid();
  q=q?.Trim();if(q?.Length>150)return BadRequest();page=Math.Clamp(page,1,10000);
  if(string.IsNullOrEmpty(q))return View(new PriceCheckerPage(q,page,false,[]));
  var listQuery=db.Products.AsNoTracking().Where(x=>x.Code.StartsWith(q)||x.Name.StartsWith(q)||(x.ArabicName!=null&&x.ArabicName.StartsWith(q))||(x.Barcode!=null&&x.Barcode==q))
   .OrderByDescending(x=>x.Barcode==q || x.Code==q).ThenBy(x=>x.Code);
        page=await Garage_spare_parts.Data.ListPaging.PrepareAsync(this,listQuery,page,ct);
        var rows=await listQuery.Skip((page-1)*10).Take(11).ToListAsync(ct);
  return View(new PriceCheckerPage(q,page,rows.Count>10,rows.Take(10).ToList()));
 }
 [HttpGet]
 public async Task<IActionResult> Bulk()=>await access.CanAsync("Products","Add")?View(new BulkProductPage([])):Forbid();
 [HttpGet]
 public async Task<IActionResult> Template()=>await access.CanAsync("Products","Add")?File(ProductWorkbook.Template(),"application/vnd.openxmlformats-officedocument.spreadsheetml.sheet","Products_Template.xlsx"):Forbid();
 [HttpPost,ValidateAntiForgeryToken,RequestSizeLimit(5*1024*1024)]
 public async Task<IActionResult> Import(IFormFile? workbook,CancellationToken ct)
 {
  if(!await access.CanAsync("Products","Add"))return Forbid();
  IActionResult Failure(params string[] errors)=>View("Bulk",new BulkProductPage(errors));
  if(workbook==null||workbook.Length==0||workbook.Length>4*1024*1024||!Path.GetExtension(workbook.FileName).Equals(".xlsx",StringComparison.OrdinalIgnoreCase))return Failure("Select an XLSX file (maximum 4 MB).");
  var branch=HttpContext.Session.GetInt32("BranchId")!.Value;
  var format=await db.GeneralPreferences.Where(x=>x.BranchId==branch).Select(x=>x.BarcodeFormat).SingleOrDefaultAsync(ct);
  var errors=new List<string>();List<ImportProduct> rows;
  try {using var stream=workbook.OpenReadStream();rows=ProductWorkbook.Read(stream,format=="EAN13"?BarcodeFormat.Ean13:BarcodeFormat.Code128,errors);}
  catch(Exception e) when(e is not OperationCanceledException and not OutOfMemoryException){return Failure("Invalid workbook. Use the downloaded template.");}
  if(errors.Count>0)return Failure(errors.ToArray());
  await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct);
  var keys=rows.SelectMany(r=>new[]{r.Category,r.Unit,r.Subcategory,r.Brand}).OfType<string>().Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
  var lookups=await db.Lookups.AsNoTracking().Where(x=>x.Active&&keys.Contains(x.Code)).ToListAsync(ct);
  var suppliers=rows.Select(x=>x.Supplier).OfType<string>().Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
  var parties=await db.Suppliers.AsNoTracking().Where(x=>x.Active&&suppliers.Contains(x.Code)).Select(x=>new{x.Id,x.Code}).ToListAsync(ct);
  var codes=rows.Select(r=>r.Item.Code).ToArray();var barcodes=rows.Select(r=>r.Item.Barcode!).ToArray();
  var existing=await db.Products.AsNoTracking().Where(x=>codes.Contains(x.Code)||barcodes.Contains(x.Barcode!)).Select(x=>new{x.Code,x.Barcode,x.Name}).ToListAsync(ct);
  var existingCodes=existing.ToLookup(x=>x.Code,StringComparer.OrdinalIgnoreCase);
  var existingBarcodes=existing.Where(x=>x.Barcode!=null).ToLookup(x=>x.Barcode!,StringComparer.OrdinalIgnoreCase);
  var codeRows=new Dictionary<string,int>(StringComparer.OrdinalIgnoreCase);
  var variants=new Dictionary<(int? Brand,string Model,int? Ram,int? Storage,string Color),int>();
  var canSetWarranty=await access.IsAdminAsync();
  var barcodeRows=new Dictionary<string,int>(StringComparer.OrdinalIgnoreCase);
  foreach(var r in rows){
   var p=r.Item;
   if(string.IsNullOrWhiteSpace(p.Code))
   {
    do {p.Code=await MasterCodes.NextAsync(db,"Products",ct);} while(codes.Contains(p.Code,StringComparer.OrdinalIgnoreCase)||codeRows.ContainsKey(p.Code));
   }

   int? L(string? code,LookupKind kind,int? parent=null){if(code==null)return null;return lookups.SingleOrDefault(x=>x.Kind==kind&&string.Equals(x.Code,code,StringComparison.OrdinalIgnoreCase)&&(parent==null||x.ParentId==parent))?.Id;}
   p.CategoryId=L(r.Category,LookupKind.ProductCategory)??0;p.UnitId=L(r.Unit,LookupKind.Unit)??0;
   p.SubcategoryId=L(r.Subcategory,LookupKind.ProductSubcategory,p.CategoryId);p.BrandId=L(r.Brand,LookupKind.Brand);
   p.SupplierId=parties.SingleOrDefault(x=>string.Equals(x.Code,r.Supplier,StringComparison.OrdinalIgnoreCase))?.Id;
   foreach(var issue in MobileProductRules.Prepare(p))errors.Add($"Row {r.Row}: {issue.Error}");
   p.ArabicName=MasterCodes.Arabic(p.Name,p.ArabicName);
   if(!canSetWarranty && p.WarrantyDays.HasValue)errors.Add($"Row {r.Row}: only Admin can set warranty days.");
   if(p.ProductType==RetailProductType.Mobile)
   {
    if(!lookups.Any(x=>x.Id==p.UnitId&&MobileProductRules.IsPiece(x.Code,x.Name)))errors.Add($"Row {r.Row}: Mobile quantity must use PCS/Piece.");
    var key=(p.BrandId,(p.ModelName??"").ToUpperInvariant(),p.RamGb,p.StorageGb,(p.Color??"").ToUpperInvariant());
    if(!variants.TryAdd(key,r.Row))errors.Add($"Row {r.Row}: duplicate mobile variant in row {variants[key]}.");
   }
   if(r.Subcategory!=null&&p.SubcategoryId==null)errors.Add(UiText.Pick($"Row {r.Row}: select an active subcategory from the selected category or leave it blank.",$"الصف {r.Row}: اختر فئة فرعية نشطة تابعة للفئة المحددة أو اتركها فارغة."));
   if(r.Brand!=null&&p.BrandId==null||r.Supplier!=null&&p.SupplierId==null)errors.Add(UiText.Pick($"Row {r.Row}: invalid brand or optional supplier code.",$"الصف {r.Row}: رمز العلامة التجارية أو المورد الاختياري غير صالح."));
   var sameCode=existingCodes[p.Code].FirstOrDefault();
   var sameBarcode=existingBarcodes[p.Barcode!].FirstOrDefault();
   if(sameCode!=null)errors.Add(UiText.Pick($"Row {r.Row}: SKU {p.Code} already exists for {sameCode.Name}.",$"الصف {r.Row}: رمز الصنف {p.Code} موجود للصنف {sameCode.Name}."));
   if(sameBarcode!=null)errors.Add(UiText.Pick($"Row {r.Row}: barcode {p.Barcode} already exists for {sameBarcode.Code} - {sameBarcode.Name}.",$"الصف {r.Row}: الباركود {p.Barcode} موجود للصنف {sameBarcode.Code} - {sameBarcode.Name}."));
   if(!codeRows.TryAdd(p.Code,r.Row))errors.Add(UiText.Pick($"Row {r.Row}: SKU {p.Code} duplicates row {codeRows[p.Code]}.",$"الصف {r.Row}: رمز الصنف {p.Code} مكرر في الصف {codeRows[p.Code]}."));
   if(!barcodeRows.TryAdd(p.Barcode!,r.Row))errors.Add(UiText.Pick($"Row {r.Row}: barcode {p.Barcode} duplicates row {barcodeRows[p.Barcode!]}.",$"الصف {r.Row}: الباركود {p.Barcode} مكرر في الصف {barcodeRows[p.Barcode!]}."));
   if(p.CategoryId==0||p.UnitId==0)errors.Add(UiText.Pick($"Row {r.Row}: select valid active category and unit codes.",$"الصف {r.Row}: اختر رموز فئة ووحدة نشطة وصحيحة."));
   if(p.MaximumStock.HasValue&&p.MaximumStock<p.MinimumStock)errors.Add($"Row {r.Row}: maximum stock below minimum.");
   var validation=new List<ValidationResult>();Validator.TryValidateObject(p,new ValidationContext(p),validation,true);
   errors.AddRange(validation.Select(x=>$"Row {r.Row}: {x.ErrorMessage}"));
  }
  if(errors.Count>0)return Failure(errors.ToArray());
  try{
   db.Products.AddRange(rows.Select(x=>x.Item));await db.SaveChangesAsync(ct);
   db.AccessAudits.AddRange(rows.Select(x=>new AccessAudit{ActorId=access.UserId,TargetId=x.Item.Id,TargetType="Product",Action="Product imported",Details=System.Text.Json.JsonSerializer.Serialize(new{x.Item.Code,x.Item.PurchasePrice,x.Item.SellingPrice,BranchId=branch}),ChangedUtc=DateTime.UtcNow}));
   await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);
  }catch(DbUpdateException e) when(e.InnerException is SqlException{Number:2601 or 2627 or 547 or 1205 or 1222}){return Failure("Duplicate or changed master reference. No items imported. Refresh and retry.");}
  var zeroPrices=rows.Count(r=>r.Item.SellingPrice==0);
  TempData["Message"]=UiText.Pick($"{rows.Count} products imported.",$"تم استيراد {rows.Count} صنف.")+
   (zeroPrices==0?"":UiText.Pick($" Set a selling price before selling {zeroPrices} zero-priced items.",
       $" حدد سعر البيع للأصناف ذات السعر الصفري ({zeroPrices}) قبل بيعها."));
  return RedirectToAction(nameof(Bulk));
 }
}
