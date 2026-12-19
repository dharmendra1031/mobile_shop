using System.Buffers.Binary;
using Garage_spare_parts.Data;
using Garage_spare_parts.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace Garage_spare_parts.Controllers;

[Authorize]
public class CompanyController(AppDbContext db, AccessControl access) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Edit(CancellationToken ct) =>
        View(await db.Companies.AsNoTracking().SingleOrDefaultAsync(x => x.Id == 1, ct) ?? new CompanyProfile());

    // Only the current company's public branding image can be retrieved anonymously.
    [AllowAnonymous, HttpGet]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> Logo(CancellationToken ct)
    {
        var company = await db.Companies.AsNoTracking().SingleOrDefaultAsync(x => x.Id == 1, ct);
        var bytes = CompanyLogoFiles.Read(company);
        if (bytes is null) return NotFound();
        Response.Headers["X-Content-Type-Options"] = "nosniff";
        return File(bytes, "image/png");
    }

    [HttpPost, RequestSizeLimit(524288)]
    public async Task<IActionResult> Edit(CompanyProfile input, IFormFile? logo, bool removeLogo, CancellationToken ct)
    {
        // Uploads never control filesystem paths or MIME types. Persist only a relative file path.
        byte[]? bytes = null;
        if (logo is not null && logo.Length > 0)
        {
            if (logo.Length > 262144 || removeLogo)
                ModelState.AddModelError("logo", UiText.Get("Choose one PNG logo, maximum 256 KB."));
            else
            {
                using var buffer = new MemoryStream();
                await logo.CopyToAsync(buffer, ct);
                bytes = buffer.ToArray();
                if (!ValidPng(bytes))
                    ModelState.AddModelError("logo", UiText.Get("Invalid PNG logo. Maximum dimensions are 1024 × 1024."));
            }
        }
        if (!ModelState.IsValid) return View(input);
        input.Name = input.Name.Trim();
        input.ArabicName = string.IsNullOrWhiteSpace(input.ArabicName) ? input.Name : input.ArabicName.Trim();
        var item = await db.Companies.SingleOrDefaultAsync(x => x.Id == 1, ct);
        if (item != null && input.RowVersion is not { Length: 8 }) return BadRequest();
        // Move a legacy database image only after a successful file write; preserve old data on failure.
        var legacy = !removeLogo && bytes is null && item?.LogoPath is null ? item?.LogoPng : null;
        string? newPath = null;
        if (!removeLogo && (bytes is not null || (legacy is not null && ValidPng(legacy))))
        {
            try { newPath = await CompanyLogoFiles.SaveAsync((bytes ?? legacy)!, ct); }
            catch (IOException) { ModelState.AddModelError("logo", UiText.Pick("Unable to save the logo file. Check the upload folder.", "تعذر حفظ ملف الشعار. تحقق من مجلد الرفع.")); return View(input); }
            catch (UnauthorizedAccessException) { ModelState.AddModelError("logo", UiText.Pick("Unable to write to the logo folder.", "تعذرت الكتابة في مجلد الشعار.")); return View(input); }
        }
        if (item == null)
        {
            input.Id = 1;
            input.RowVersion = null;
            input.LogoPng = null;
            input.LogoPath = newPath;
            db.Companies.Add(input);
        }
        else
        {
            db.Entry(item).Property(x => x.RowVersion).OriginalValue = input.RowVersion;
            item.Name = input.Name;
            item.ArabicName = input.ArabicName;
            item.Phone = input.Phone;
            item.Email = input.Email;
            item.Address = input.Address;
            item.TaxNumber = input.TaxNumber;
            if (removeLogo) { item.LogoPng = null; item.LogoPath = null; }
            else if (newPath is not null) { item.LogoPath = newPath; item.LogoPng = null; }
        }
        db.AccessAudits.Add(new AccessAudit
        {
            ActorId = access.UserId, TargetId = 1, TargetType = "Company", Action = "Company settings saved",
            Details = removeLogo ? "Logo removed" : newPath is not null ? (bytes is not null ? "Logo replaced" : "Legacy logo moved to file") : null,
            ChangedUtc = DateTime.UtcNow
        });
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateConcurrencyException)
        {
            CompanyLogoFiles.DiscardUncommitted(newPath);
            ModelState.AddModelError("", UiText.Get("This record has changed. Reopen it before saving."));
            return View(input);
        }
        catch (DbUpdateException ex) when (ex.InnerException is SqlException { Number: 2601 or 2627 })
        {
            CompanyLogoFiles.DiscardUncommitted(newPath);
            ModelState.AddModelError("", UiText.Get("Company details already exist. Reopen the page."));
            return View(input);
        }
        TempData["Message"] = "Company details saved.";
        return RedirectToAction(nameof(Edit));
    }
    // Structural checks, including bounded dimensions and PNG chunk framing.
    internal static bool ValidPng(byte[] bytes, int maxBytes = 262144)
    {
        ReadOnlySpan<byte> data = bytes;
        if (data.Length < 45 || data.Length > maxBytes ||
            !data[..8].SequenceEqual(new byte[] {137,80,78,71,13,10,26,10}) ||
            BinaryPrimitives.ReadUInt32BigEndian(data.Slice(8,4)) != 13 ||
            !data.Slice(12,4).SequenceEqual("IHDR"u8)) return false;
        var width = BinaryPrimitives.ReadUInt32BigEndian(data.Slice(16,4));
        var height = BinaryPrimitives.ReadUInt32BigEndian(data.Slice(20,4));
        if (width is 0 or > 1024 || height is 0 or > 1024) return false;
        var hasImage = false;
        for (var offset = 8; offset <= data.Length - 12;)
        {
            var length = BinaryPrimitives.ReadUInt32BigEndian(data.Slice(offset,4));
            if (length > (uint)(data.Length - offset - 12)) return false;
            var type = data.Slice(offset+4,4);
            if (type.SequenceEqual("IDAT"u8)) hasImage = true;
            if (type.SequenceEqual("IEND"u8))
                return hasImage && length == 0 && offset + 12 == data.Length;
            offset += checked((int)length + 12);
        }
        return false;
    }
}
