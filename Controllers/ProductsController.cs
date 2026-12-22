using Garage_spare_parts.Data;
using Garage_spare_parts.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace Garage_spare_parts.Controllers;

[Authorize]
public class ProductsController(AppDbContext db, AccessControl access, IWebHostEnvironment env, ILogger<ProductsController> logger) : Controller
{
    public async Task<IActionResult> Index(string? q, int page = 1, CancellationToken ct = default)
    {
        if (!await db.BusinessSettings.AnyAsync(x => x.Id == 1 && x.SpareParts, ct)) return NotFound();
        q = q?.Trim();
        if (q?.Length > 150) return BadRequest();
        page = Math.Clamp(page, 1, 100000);
        var arabic = UiText.Arabic;
        var query = db.Products.AsNoTracking();
        if (!string.IsNullOrEmpty(q)) query = query.Where(x => x.Code.StartsWith(q) || x.Name.Contains(q) || (x.ArabicName != null && x.ArabicName.Contains(q)) || (x.BrandId!=null && db.Lookups.Any(b=>b.Id==x.BrandId && (b.Name.Contains(q) || (b.ArabicName!=null && b.ArabicName.Contains(q))))) || (x.Barcode != null && x.Barcode.StartsWith(q)) || (x.OemNumber != null && x.OemNumber.StartsWith(q)) || (x.AlternateNumber != null && x.AlternateNumber.StartsWith(q)));
        var listQuery=query.OrderByDescending(x => x.Code).ThenByDescending(x => x.Id);
        page=await Garage_spare_parts.Data.ListPaging.PrepareAsync(this,listQuery,page,ct);
        var rows=await listQuery.Skip((page-1)*10).Take(11)
            .Select(x => new MasterRow(x.Id, x.Code, arabic && x.ArabicName != null && x.ArabicName != "" ? x.ArabicName : x.Name, x.Barcode, x.Active) { ImageUrl=x.ImageUrl,ProductType=x.ProductType }).ToListAsync(ct);
        var displayRows=rows.Take(10).Select(x=>x with { ImageUrl=ProductImages.Resolve(env.WebRootPath,x.Id,x.ImageUrl) }).ToList();
        return View("MasterIndex", new MasterList("Products", q, page, rows.Count > 10, displayRows));
    }

    private async Task<BarcodeFormat> BranchBarcodeFormatAsync(CancellationToken ct)
    {
        var branch = HttpContext.Session.GetInt32("BranchId")!.Value;
        var format = await db.GeneralPreferences.AsNoTracking().Where(x => x.BranchId == branch)
            .Select(x => x.BarcodeFormat).SingleOrDefaultAsync(ct);
        return format == "EAN13" ? BarcodeFormat.Ean13 : BarcodeFormat.Code128;
    }

    [HttpGet]
    public async Task<IActionResult> Edit(int id = 0, CancellationToken ct = default)
    {
        if (!await db.BusinessSettings.AnyAsync(x => x.Id == 1 && x.SpareParts, ct)) return NotFound();
        var item = id == 0 ? new Product{ProductType=RetailProductType.Mobile} : await db.Products.AsNoTracking().SingleOrDefaultAsync(x => x.Id == id, ct);
        if(item == null) return NotFound();
        if (id == 0)
        {
            item.BarcodeFormat = await BranchBarcodeFormatAsync(ct);
            var units=await db.Lookups.AsNoTracking().Where(x=>x.Active&&x.Kind==LookupKind.Unit).Select(x=>new{x.Id,x.Code,x.Name}).ToListAsync(ct);
            var pieces=units.Where(x=>MobileProductRules.IsPiece(x.Code,x.Name)).Take(2).ToArray();
            if(pieces.Length==1)item.UnitId=pieces[0].Id;
        }
        ViewData["ProductImage"]=ProductImages.Resolve(env.WebRootPath,item.Id,item.ImageUrl);
        return View(item);
    }

    [HttpPost, RequestSizeLimit(9 * 1024 * 1024)]
    public async Task<IActionResult> Edit(Product input, CancellationToken ct, bool printBarcode=false, IFormFile? photo=null)
    {
        if (!await db.BusinessSettings.AnyAsync(x => x.Id == 1 && x.SpareParts, ct)) return NotFound();
        if (printBarcode && !await access.CanAsync("Products","Print")) return Forbid();
        input.SupplierId = null;
        var canSetWarranty=await access.IsAdminAsync();
        if(!canSetWarranty && input.WarrantyDays.HasValue)return Forbid();
        string? savedBarcode = null;
        if(input.Id>0)
        {
            var saved = await db.Products.Where(x => x.Id == input.Id)
                .Select(x => new { x.ImageUrl, x.BarcodeFormat, x.Barcode }).SingleOrDefaultAsync(ct);
            if (saved == null) return NotFound();
            input.BarcodeFormat = saved.BarcodeFormat;
            savedBarcode = saved.Barcode;
            ViewData["ProductImage"]=ProductImages.Resolve(env.WebRootPath,input.Id,saved.ImageUrl);
        }
        else input.BarcodeFormat = await BranchBarcodeFormatAsync(ct);
        ModelState.Remove(nameof(input.Code)); // The server allocates codes.
        if(input.ProductType==RetailProductType.Mobile)
        {
            ModelState.Remove(nameof(input.Name));
            ModelState.Remove(nameof(input.ArabicName));
        }
        else if(input.ProductType==RetailProductType.Accessory)
        {
            foreach(var field in new[]{nameof(input.ModelName),nameof(input.RamGb),nameof(input.StorageGb),nameof(input.Color)}) ModelState.Remove(field);
        }
        foreach(var issue in MobileProductRules.Prepare(input))ModelState.AddModelError(issue.Field,issue.Error);
        if (!ModelState.IsValid) return View(input);
        input.Name = input.Name.Trim();
        input.OriginCountry = string.IsNullOrWhiteSpace(input.OriginCountry) ? null : input.OriginCountry.Trim();
        input.Description = string.IsNullOrWhiteSpace(input.Description) ? null : input.Description.Trim();
        input.ArabicName = MasterCodes.Arabic(input.Name,input.ArabicName);
        var lookupIds = new[] { input.CategoryId, input.UnitId, input.BrandId ?? 0, input.SubcategoryId ?? 0 };
        var lookups = await db.Lookups.AsNoTracking().Where(x => lookupIds.Contains(x.Id) && x.Active)
            .Select(x => new { x.Id, x.Kind, x.ParentId,x.Code,x.Name }).ToListAsync(ct);
        if (!lookups.Any(x => x.Id == input.CategoryId && x.Kind == LookupKind.ProductCategory))
            ModelState.AddModelError(nameof(input.CategoryId), UiText.Pick("Select a valid active product category.", "اختر فئة أصناف نشطة وصحيحة."));
        if (!lookups.Any(x => x.Id == input.UnitId && x.Kind == LookupKind.Unit))
            ModelState.AddModelError(nameof(input.UnitId), "Select a valid active unit.");
        else if(input.ProductType==RetailProductType.Mobile && !lookups.Any(x=>x.Id==input.UnitId && MobileProductRules.IsPiece(x.Code,x.Name)))
            ModelState.AddModelError(nameof(input.UnitId),"Mobile quantity must use PCS/Piece.");
        if (input.BrandId.HasValue && !lookups.Any(x => x.Id == input.BrandId && x.Kind == LookupKind.Brand))
            ModelState.AddModelError(nameof(input.BrandId), UiText.Pick("Select a valid active brand.", "اختر علامة تجارية نشطة وصحيحة."));
        if (input.SubcategoryId.HasValue && !lookups.Any(x => x.Id == input.SubcategoryId && x.Kind == LookupKind.ProductSubcategory && x.ParentId == input.CategoryId))
            ModelState.AddModelError(nameof(input.SubcategoryId), UiText.Pick("Select a valid active subcategory for the selected category.", "اختر فئة فرعية نشطة وصحيحة للفئة المحددة."));
        if (input.MaximumStock.HasValue && input.MaximumStock < input.MinimumStock)
            ModelState.AddModelError(nameof(input.MaximumStock), "Maximum stock must not be below minimum stock.");
        if (!Enum.IsDefined(input.BarcodeFormat))
            ModelState.AddModelError(nameof(input.BarcodeFormat), "Select a barcode type.");
        else
        {
            input.Barcode = string.IsNullOrWhiteSpace(input.Barcode) ? BarcodeNumbers.GenerateForProduct(input) : input.Barcode.Trim();
            // Unchanged legacy barcodes remain usable; only new or changed Code 128 values must be numeric.
            if (input.BarcodeFormat == BarcodeFormat.Code128 &&
                !string.Equals(input.Barcode, savedBarcode, StringComparison.Ordinal) &&
                input.Barcode?.All(c => c is >= '0' and <= '9') != true)
            {
                ModelState.AddModelError(nameof(input.Barcode),
                    UiText.Pick("Use digits 0–9 only for the barcode.", "استخدم الأرقام من 0 إلى 9 فقط للباركود."));
            }
            else if (!BarcodeNumbers.Valid(input.Barcode, input.BarcodeFormat))
                ModelState.AddModelError(nameof(input.Barcode), input.BarcodeFormat == BarcodeFormat.Ean13
                    ? UiText.Pick("Enter a valid 13-digit EAN barcode.", "أدخل باركود EAN صالحاً من 13 رقماً.")
                    : UiText.Pick("Use printable ASCII characters for the barcode.", "استخدم أحرف ASCII قابلة للطباعة للباركود."));
            else
            {
                var existing = await db.Products.AsNoTracking().Where(x => x.Id != input.Id && x.Barcode == input.Barcode)
                    .Select(x => x.Name).FirstOrDefaultAsync(ct);
                if (existing != null)
                    ModelState.AddModelError(nameof(input.Barcode), UiText.Pick($"Barcode already exists for {existing}.", $"الباركود مستخدم بالفعل للصنف {existing}."));
            }
        }
        if (!ModelState.IsValid) return View(input);
        byte[]? webp=null;
        if(photo != null)
        {
            if(photo.Length is <= 0 or > ProductImages.MaxUploadBytes)
                ModelState.AddModelError(nameof(photo),UiText.Pick("Choose an image up to 8 MB.", "اختر صورة بحجم لا يتجاوز ٨ ميغابايت."));
            else
            {
                try
                {
                    using var buffer=new MemoryStream((int)photo.Length);
                    await photo.CopyToAsync(buffer,ct);
                    webp=ProductImages.EncodeWebP(buffer.ToArray());
                    if(webp == null)
                        ModelState.AddModelError(nameof(photo),UiText.Pick("Choose a readable JPG, PNG, WebP, GIF or BMP up to 40 megapixels.",
                            "اختر صورة JPG أو PNG أو WebP أو GIF أو BMP قابلة للقراءة حتى ٤٠ ميغابكسل."));
                }
                catch(IOException ex)
                {
                    logger.LogWarning(ex,"Could not read the uploaded product image");
                    ModelState.AddModelError(nameof(photo),UiText.Pick("The photo could not be read. Choose it again.", "تعذرت قراءة الصورة. اخترها مجدداً."));
                }
            }
        }
        if(!ModelState.IsValid) return View(input);
        ModelState.Remove(nameof(input.Barcode));
        await using var tx = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, ct);
        if(input.ProductType==RetailProductType.Mobile && await db.Products.AsNoTracking().AnyAsync(x=>x.Id!=input.Id && x.ProductType==RetailProductType.Mobile &&
            x.BrandId==input.BrandId && x.ModelName==input.ModelName && x.RamGb==input.RamGb && x.StorageGb==input.StorageGb && x.Color==input.Color,ct))
        {
            ModelState.AddModelError(nameof(input.ModelName),"This mobile variant already exists. Use the existing item.");
            return View(input);
        }
        Product target;
        if (input.Id == 0)
        {
            target=input;
            input.OemNumber=input.AlternateNumber=input.VehicleCompatibility=null;
            input.Code = await MasterCodes.NextAsync(db,"Products",ct);
            input.RowVersion = null;
            db.Products.Add(input);
        }
        else
        {
            var item = await db.Products.SingleOrDefaultAsync(x => x.Id == input.Id, ct);
            if (item == null) return NotFound();
            target=item;
            if (input.RowVersion is not { Length: 8 }) return BadRequest();
            db.Entry(item).Property(x => x.RowVersion).OriginalValue = input.RowVersion;
            input.Code = item.Code; // Existing codes are immutable.
            if(!MobileProductRules.SameIdentity(item,input) && (item.ProductType==RetailProductType.Mobile || input.ProductType==RetailProductType.Mobile) &&
                await db.Database.SqlQuery<int>($"SELECT ProductId AS [Value] FROM dbo.StockMovements WHERE ProductId={input.Id}").AnyAsync(ct))
            {
                ModelState.AddModelError(nameof(input.ProductType),"Create a new item for a different device variant after stock activity.");
                return View(input);
            }
            item.ProductType=input.ProductType;
            item.ModelName=input.ModelName;
            item.RamGb=input.RamGb;
            item.StorageGb=input.StorageGb;
            item.Color=input.Color;
            if(canSetWarranty && item.WarrantyDays!=input.WarrantyDays)
            {
                db.AccessAudits.Add(new AccessAudit { ActorId=access.UserId,TargetId=item.Id,TargetType="Product",Action="Warranty terms changed",Details=System.Text.Json.JsonSerializer.Serialize(new {Previous=item.WarrantyDays,Current=input.WarrantyDays}),ChangedUtc=DateTime.UtcNow });
                item.WarrantyDays=input.WarrantyDays;
            }
            item.Name = input.Name;
            item.ArabicName = input.ArabicName;
            item.Barcode = input.Barcode;
            item.OriginCountry = input.OriginCountry;
            item.Description = input.Description;
            item.CategoryId = input.CategoryId;
            item.SubcategoryId = input.SubcategoryId;
            item.BrandId = input.BrandId;
            if (item.UnitId != input.UnitId && await db.Database.SqlQuery<int>($"SELECT ProductId AS [Value] FROM dbo.StockBalances WHERE ProductId={input.Id}").AnyAsync(ct))
            {
                ModelState.AddModelError(nameof(input.UnitId), UiText.Pick("Unit cannot change after stock movements.", "لا يمكن تغيير الوحدة بعد حركات المخزون."));
                return View(input);
            }
            item.UnitId = input.UnitId;
            if (item.PurchasePrice != input.PurchasePrice || item.SellingPrice != input.SellingPrice)
                db.AccessAudits.Add(new AccessAudit { ActorId=access.UserId, TargetId=item.Id, TargetType="Product", Action="Product prices changed", Details=System.Text.Json.JsonSerializer.Serialize(new { OldPurchasePrice=item.PurchasePrice, NewPurchasePrice=input.PurchasePrice, OldSellingPrice=item.SellingPrice, NewSellingPrice=input.SellingPrice }), ChangedUtc=DateTime.UtcNow });
            item.PurchasePrice = input.PurchasePrice;
            item.SellingPrice = input.SellingPrice;
            item.MinimumStock = input.MinimumStock;
            item.MaximumStock = input.MaximumStock;
            var statusModule = "Products";
            if (item.Active != input.Active && PermissionCatalog.Valid(statusModule + ".Delete"))
            {
                if (!await access.CanAsync(statusModule,"Delete")) return Forbid();
                db.AccessAudits.Add(new AccessAudit { ActorId=access.UserId, TargetId=item.Id, TargetType="Product",
                    Action=input.Active?"Master reactivated":"Master deactivated", Details=System.Text.Json.JsonSerializer.Serialize(new { Module=statusModule, Previous=item.Active, Current=input.Active }), ChangedUtc=DateTime.UtcNow });
            }
            item.Active = input.Active;
        }
        string? newImageUrl=null;
        var commitStarted=false;
        try
        {
            if(webp!=null)
            {
                try { newImageUrl=await ProductImages.SaveAsync(env.WebRootPath,webp,ct); }
                catch(Exception ex) when (ex is IOException or UnauthorizedAccessException)
                {
                    logger.LogWarning(ex,"Could not write the product images folder");
                    ModelState.AddModelError(nameof(photo),UiText.Pick("Photo could not be saved. Check the upload folder and try again.",
                        "تعذر حفظ الصورة. تحقق من مجلد الرفع وأعد المحاولة."));
                    return View(input);
                }
                target.ImageUrl=newImageUrl;
            }
            await db.SaveChangesAsync(ct);
            commitStarted=true;
            await tx.CommitAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            ModelState.AddModelError("", UiText.Get("This record has changed. Reopen it before saving."));
            return View(input);
        }
        catch (DbUpdateException ex) when (ex.InnerException is SqlException { Number: 2601 or 2627 })
        {
            ModelState.AddModelError("", UiText.Get("A record with this unique code or identifier already exists."));
            return View(input);
        }
        finally
        {
            // A commit error can have an unknown database outcome. Keep the file in that case.
            if(!commitStarted) ProductImages.DiscardUncommitted(env.WebRootPath,newImageUrl);
        }
        TempData["Message"] = target.SellingPrice == 0
            ? UiText.Pick("Item saved. Set a positive selling price before using it in POS.", "تم حفظ الصنف. حدد سعر بيع موجباً قبل استخدامه في نقطة البيع.")
            : "Record saved.";
        return printBarcode ? RedirectToAction(nameof(Barcode),new {id=input.Id,direct=true}) : RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> Barcode(int id,[FromServices] Branding branding,CancellationToken ct,bool direct=false)
    {
        var product=await db.Products.AsNoTracking().SingleOrDefaultAsync(x=>x.Id==id,ct);
        if(product?.Barcode is not string barcode || !BarcodeNumbers.Valid(barcode,product.BarcodeFormat))
            return BadRequest(UiText.Pick("Save a valid product barcode first.","احفظ باركود صنف صالح أولاً."));
        var branch=HttpContext.Session.GetInt32("BranchId")!.Value;
        var pref=await db.GeneralPreferences.AsNoTracking().SingleOrDefaultAsync(x=>x.BranchId==branch,ct)??new GeneralPreferences();
        var input=new BarcodeLabelInput {ProductId=id,ShowArabic=pref.ShowArabicName};
        var size=BarcodeLabelPdf.ApplyFixedSize(product,input);
        var page=new BarcodeLabelPage(product,input,size);
        return direct && size.Fits ? await PrepareBarcodePdf(page,pref,branch,branding,ct) : View(page);
    }

    [HttpPost]
    public async Task<IActionResult> Barcode(BarcodeLabelInput input,[FromServices] Branding branding,CancellationToken ct)
    {
        var product=await db.Products.AsNoTracking().SingleOrDefaultAsync(x=>x.Id==input.ProductId,ct);
        if(product?.Barcode is not string barcode || !BarcodeNumbers.Valid(barcode,product.BarcodeFormat))
            return BadRequest(UiText.Pick("Save a valid product barcode first.","احفظ باركود صنف صالح أولاً."));
        var branch=HttpContext.Session.GetInt32("BranchId")!.Value;
        var pref=await db.GeneralPreferences.AsNoTracking().SingleOrDefaultAsync(x=>x.BranchId==branch,ct)??new GeneralPreferences();
        input.ShowArabic=pref.ShowArabicName;
        var size=BarcodeLabelPdf.ApplyFixedSize(product,input);
        var page=new BarcodeLabelPage(product,input,size);
        if(!ModelState.IsValid || !size.Fits) return View(page);
        return await PrepareBarcodePdf(page,pref,branch,branding,ct);
    }

    private async Task<IActionResult> PrepareBarcodePdf(BarcodeLabelPage page,GeneralPreferences pref,
        int branch,Branding branding,CancellationToken ct)
    {
        var product=page.Product;
        var input=page.Input;
        var currency=input.ShowPrice?pref.CurrencyLabel:null;
        var company=input.ShowCompany?(await branding.GetAsync(ct)).CompanyName:"";
        byte[] pdf;
        try { pdf=BarcodeLabelPdf.Render(product,input,company,currency??"KD"); }
        catch(Exception e) when(e is not OperationCanceledException)
        {
            logger.LogError(e,"Barcode label PDF preparation failed for product {ProductId}",product.Id);
            ModelState.AddModelError("",UiText.Pick("Could not prepare barcode PDF. Your product is saved; retry from here.",
                "تعذر تجهيز ملف الباركود. تم حفظ الصنف؛ أعد المحاولة من هنا."));
            return View(nameof(Barcode),page);
        }
        db.AccessAudits.Add(new AccessAudit { ActorId=access.UserId,TargetId=product.Id,TargetType="Product",
            Action="Barcode print prepared",ChangedUtc=DateTime.UtcNow,
            Details=System.Text.Json.JsonSerializer.Serialize(new {branch,input.Quantity,input.WidthMm,input.HeightMm,input.MarginMm}) });
        await db.SaveChangesAsync(ct);
        Response.Headers.CacheControl="no-store";
        return File(pdf,"application/pdf");
    }

}
