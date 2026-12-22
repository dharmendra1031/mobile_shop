using Garage_spare_parts.Data;
using Garage_spare_parts.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace Garage_spare_parts.Controllers;

[Authorize]
public class BranchesController(AppDbContext db, AccessControl access) : Controller
{
    public async Task<IActionResult> Index(string? q, int page = 1, CancellationToken ct = default)
    {
        q = q?.Trim();
        if (q?.Length > 150) return BadRequest();
        page = Math.Clamp(page, 1, 100000);
        var arabic = UiText.Arabic;
        var query = db.Branches.AsNoTracking();
        if (!string.IsNullOrEmpty(q))
            query = query.Where(x => x.Code.StartsWith(q) || x.Name.StartsWith(q) || (x.ArabicName != null && x.ArabicName.StartsWith(q)) || (x.Phone != null && x.Phone.StartsWith(q)));
        var listQuery=query.OrderBy(x => x.Code).ThenBy(x => x.Id);
        page=await Garage_spare_parts.Data.ListPaging.PrepareAsync(this,listQuery,page,ct);
        var rows=await listQuery.Skip((page-1)*10).Take(11)
            .Select(x => new MasterRow(x.Id, x.Code, arabic && x.ArabicName != null && x.ArabicName != "" ? x.ArabicName : x.Name, x.Phone, x.Active)).ToListAsync(ct);
        return View("MasterIndex", new MasterList("Branches", q, page, rows.Count > 10, rows.Take(10).ToList()));
    }

    [HttpGet]
    public async Task<IActionResult> Edit(int id = 0, CancellationToken ct = default)
    {
        var item = id == 0 ? new Branch() : await db.Branches.AsNoTracking().SingleOrDefaultAsync(x => x.Id == id, ct);
        if(item==null) return NotFound();
        if(id==0) ViewData["BranchCodePreview"]=await MasterCodes.PreviewBranchAsync(db,ct);
        return View(item);
    }

    [HttpPost, RequestSizeLimit(524288)]
    public async Task<IActionResult> Edit(Branch input, IFormFile? logo, bool removeLogo, CancellationToken ct)
    {
        ModelState.Remove(nameof(input.Code)); // Never accept a client-supplied branch code.
        if(input.Id==0)
            ViewData["BranchCodePreview"]=await MasterCodes.PreviewBranchAsync(db,ct);
        else
        {
            var saved=await db.Branches.AsNoTracking().Where(x=>x.Id==input.Id).Select(x=>new { x.Code, x.LogoPath }).SingleOrDefaultAsync(ct);
            if(saved==null) return NotFound();
            input.Code=saved.Code;
            input.LogoPath=saved.LogoPath;
        }
        var bytes = await CompanyLogoFiles.UploadAsync(logo, removeLogo, ModelState, ct);
        if (!ModelState.IsValid) return View(input);
        input.Name = input.Name.Trim();
        input.ArabicName = MasterCodes.Arabic(input.Name,input.ArabicName);
        var creating = input.Id == 0;
        await using var tx=await db.Database.BeginTransactionAsync(ct);
        if(!await MasterDuplicateRules.LockAsync(db,"Branches",ct))
        {
            ModelState.AddModelError("",UiText.Pick("Records are busy. Please retry.","السجلات مشغولة. حاول مرة أخرى."));
            return View(input);
        }
        if(await db.Branches.AsNoTracking().AnyAsync(x=>x.Id!=input.Id && x.Name==input.Name,ct))
        {
            ModelState.AddModelError(nameof(input.Name),UiText.Pick("Branch name already exists.","اسم الفرع موجود بالفعل."));
            return View(input);
        }
        Branch target;
        if (creating)
        {
            target = input;
            input.Code = await MasterCodes.NextAsync(db,"Branches",ct);
            input.RowVersion = null;
            db.Branches.Add(input);
        }
        else
        {
            var item = await db.Branches.SingleOrDefaultAsync(x => x.Id == input.Id, ct);
            if (item == null) return NotFound();
            target = item;
            if (input.RowVersion is not { Length: 8 }) return BadRequest();
            db.Entry(item).Property(x => x.RowVersion).OriginalValue = input.RowVersion;
            input.Code = item.Code; // Existing codes are immutable.
            item.Name = input.Name;
            item.ArabicName = input.ArabicName;
            item.Phone = input.Phone;
            item.Address = input.Address;
            var statusModule = "Branches";
            if (item.Active != input.Active && PermissionCatalog.Valid(statusModule + ".Delete"))
            {
                if (!await access.CanAsync(statusModule,"Delete")) return Forbid();
                if (!input.Active && !await db.Branches.AnyAsync(b=>b.Id!=item.Id && b.Active,ct))
                {
                    ModelState.AddModelError(nameof(input.Active),UiText.Pick("Keep at least one active branch.","احتفظ بفرع نشط واحد على الأقل."));
                    return View(input);
                }
                if (!input.Active && HttpContext.Session.GetInt32("BranchId") == item.Id)
                {
                    ModelState.AddModelError(nameof(input.Active),UiText.Pick("Switch to another active branch before deactivating this branch.","انتقل إلى فرع نشط آخر قبل تعطيل هذا الفرع."));
                    return View(input);
                }
                db.AccessAudits.Add(new AccessAudit { ActorId=access.UserId, TargetId=item.Id, TargetType="Branch",
                    Action=input.Active?"Master reactivated":"Master deactivated", Details=System.Text.Json.JsonSerializer.Serialize(new { Module=statusModule, Previous=item.Active, Current=input.Active }), ChangedUtc=DateTime.UtcNow });
            }
            item.Active = input.Active;
        }
        string? newPath = null;
        if (bytes != null)
        {
            try { newPath = await CompanyLogoFiles.SaveAsync(bytes, ct); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                ModelState.AddModelError("logo", UiText.Pick("Unable to save the branch logo.", "تعذر حفظ شعار الفرع."));
                return View(input);
            }
        }
        if (removeLogo || newPath != null) target.LogoPath = newPath;
        var committing = false;
        try
        {
            await db.SaveChangesAsync(ct);
            if(creating)
            {
                MasterCodes.AddBranchDefaults(db,input);
                await db.SaveChangesAsync(ct);
            }
            committing = true;
            await tx.CommitAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            ModelState.AddModelError("", UiText.Get("This record has changed. Reopen it before saving."));
            return View(input);
        }
        catch (DbUpdateException ex) when (ex.InnerException is SqlException { Number: 2601 or 2627 })
        {
            ModelState.AddModelError(nameof(input.Code), UiText.Get("This code already exists."));
            return View(input);
        }
        finally
        {
            if (!committing) CompanyLogoFiles.DiscardUncommitted(newPath);
        }
        TempData["Message"] = creating ? UiText.Get("Record saved.")+" "+UiText.Get("Code")+": "+input.Code : "Record saved.";
        return RedirectToAction(nameof(Index));
    }
}
