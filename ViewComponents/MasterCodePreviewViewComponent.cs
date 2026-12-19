using Garage_spare_parts.Data;
using Garage_spare_parts.Models;
using Microsoft.AspNetCore.Mvc;

namespace Garage_spare_parts.ViewComponents;

// Shared display-only field; existing POST actions remain the code allocation authority.
public sealed class MasterCodePreviewViewComponent(AppDbContext db) : ViewComponent
{
    public async Task<IViewComponentResult> InvokeAsync(string scope, bool creating, string? code, LookupKind? kind = null)
    {
        var value = creating
            ? await MasterCodes.PreviewAsync(db, scope, HttpContext.RequestAborted, kind)
            : code ?? "";
        return View("Default", value);
    }
}
