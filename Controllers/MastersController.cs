using Garage_spare_parts.Data;
using Garage_spare_parts.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Garage_spare_parts.Controllers;

[Authorize]
public class MastersController(AppDbContext db) : Controller
{
    public async Task<IActionResult> Index(CancellationToken ct) =>
        View(await db.BusinessSettings.AsNoTracking().SingleAsync(x => x.Id == 1, ct));
}
