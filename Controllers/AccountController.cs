using Garage_spare_parts.Data;
using Garage_spare_parts.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Localization;

namespace Garage_spare_parts.Controllers;

public class AccountController(SignInManager<AppUser> signIn, UserManager<AppUser> users, AppDbContext db, AccessControl access) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Login(string? returnUrl = null)
    {
        if (await access.CurrentBranchAsync() != null) return RedirectToAction("Index", "Home");
        ViewData["ReturnUrl"] = returnUrl;
        return View(new LoginInput());
    }

    [HttpPost]
    public async Task<IActionResult> Login(LoginInput input, string? returnUrl)
    {
        ViewData["ReturnUrl"] = returnUrl;
        if (!ModelState.IsValid) return View(input);
        var ct = HttpContext.RequestAborted;
        var user = await users.FindByNameAsync(input.UserName.Trim());
        if (user != null)
        {
            var assignments = await (from assignment in db.UserBranches
                                     join b in db.Branches on assignment.BranchId equals b.Id
                                     where assignment.UserId == user.Id
                                     select new { b.Id, b.Active }).Take(2).ToArrayAsync(ct);
            int? defaultBranch=assignments is [{ Active: true } branch]?branch.Id:null;
            // Only the canonical system Admin can fall back to an active branch if the assigned one is unavailable.
            // Every non-admin still needs exactly one active assigned branch.
            var isAdmin=(await users.GetRolesAsync(user)).Contains("Admin",StringComparer.Ordinal);
            if(!defaultBranch.HasValue && isAdmin)
                defaultBranch=await db.Branches.AsNoTracking().Where(b=>b.Active).OrderBy(b=>b.Code).ThenBy(b=>b.Id)
                    .Select(b=>(int?)b.Id).FirstOrDefaultAsync(ct);
            if (defaultBranch is int activeBranch &&
                (await signIn.PasswordSignInAsync(user, input.Password, input.RememberMe, true)).Succeeded)
            {
                try { await RecordLoginAsync(user.Id, activeBranch, true, ct); }
                catch
                {
                    await signIn.SignOutAsync();
                    HttpContext.Session.Clear();
                    throw;
                }
                HttpContext.Session.Clear();
                BranchContext.Set(HttpContext.Session,user.Id,isAdmin?BranchContext.AllBranches:activeBranch);
                if (!Request.Cookies.ContainsKey(CookieRequestCultureProvider.DefaultCookieName))
                {
                    var language = await db.GeneralPreferences.AsNoTracking().Where(x => x.BranchId == activeBranch)
                        .Select(x => x.Language).SingleOrDefaultAsync(ct);
                    if (language is "ar-KW") SetCulture(language);
                }
                return !isAdmin && Url.IsLocalUrl(returnUrl) ? LocalRedirect(returnUrl!) : RedirectToAction("Index", "Home");
            }
        }
        await RecordLoginAsync(user?.Id, null, false, ct);
        ModelState.AddModelError("", UiText.Get("Unable to sign in. Check your credentials or try again later."));
        return View(input);
    }

    [Authorize(Roles="Admin"), HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> SwitchBranch(int branchId,CancellationToken ct)
    {
        if(!ModelState.IsValid || branchId<0)return BadRequest();
        if(!await access.IsAdminAsync() || access.UserId is not int userId)return Forbid();
        if(branchId!=BranchContext.AllBranches && !await access.CanUseBranchAsync(branchId))return Forbid();
        if(HttpContext.Session.GetInt32("BranchId") is not int previousBranch)return Forbid();
        if(previousBranch==branchId)return RedirectToAction("Index","Home");
        db.AccessAudits.Add(new AccessAudit{
            ActorId=userId,TargetId=branchId==BranchContext.AllBranches?null:branchId,TargetType="Branch",Action="Branch switched",
            Details=System.Text.Json.JsonSerializer.Serialize(new {PreviousBranchId=previousBranch,BranchId=branchId}),
            ChangedUtc=DateTime.UtcNow});
        await db.SaveChangesAsync(ct);
        BranchContext.Set(HttpContext.Session,userId,branchId);
        TempData["Message"]=UiText.Pick("Branch changed. Reopen any forms from your previous branch.","تم تغيير الفرع. أعد فتح أي نماذج من الفرع السابق.");
        return RedirectToAction("Index","Home");
    }

    [Authorize, HttpPost]
    public async Task<IActionResult> Logout()
    {
        await signIn.SignOutAsync();
        HttpContext.Session.Clear();
        return RedirectToAction("Index", "Home");
    }

    [HttpGet]
    public IActionResult Denied() => StatusCode(403, UiText.Get("Access denied."));

    [HttpPost]
    public IActionResult Language(string culture, string? returnUrl)
    {
        if (culture is not ("en-KW" or "ar-KW")) return BadRequest();
        SetCulture(culture);
        return Url.IsLocalUrl(returnUrl) ? LocalRedirect(returnUrl!) : RedirectToAction("Index", "Home");
    }

    private void SetCulture(string culture)
    {
        Response.Cookies.Append(CookieRequestCultureProvider.DefaultCookieName,
            CookieRequestCultureProvider.MakeCookieValue(new RequestCulture("en-KW", culture)),
            new CookieOptions { IsEssential = true, HttpOnly = true, Secure = Request.IsHttps, SameSite = SameSiteMode.Lax,
                MaxAge = TimeSpan.FromDays(365) });
    }

    [Authorize, HttpGet]
    public IActionResult ChangePassword() => View(new ChangePasswordInput());

    [Authorize, HttpPost]
    public async Task<IActionResult> ChangePassword(ChangePasswordInput input, CancellationToken ct)
    {
        if (!ModelState.IsValid) return View(input);
        if (input.CurrentPassword == input.NewPassword)
        {
            ModelState.AddModelError(nameof(input.NewPassword), UiText.Get("Choose a different password."));
            return View(input);
        }

        var user = await users.GetUserAsync(User);
        if (user is null) return Challenge();
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var changed = await users.ChangePasswordAsync(user, input.CurrentPassword, input.NewPassword);
        if (!changed.Succeeded)
        {
            foreach (var error in changed.Errors)
                ModelState.AddModelError("", error.Description);
            return View(input);
        }

        db.AccessAudits.Add(new AccessAudit
        {
            ActorId = user.Id, TargetId = user.Id, TargetType = "User", Action = "ChangePassword", ChangedUtc = DateTime.UtcNow
        });
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        await signIn.SignOutAsync();
        HttpContext.Session.Clear();
        TempData["Message"] = "Password changed. Sign in with your new password.";
        return RedirectToAction(nameof(Login));
    }

    [Authorize, HttpGet]
    public async Task<IActionResult> LoginHistory(long? before, CancellationToken ct,int page=1)
    {
        if (before is <= 0) return BadRequest();
        var listQuery = (from audit in db.LoginAudits.AsNoTracking()
                          where before == null || audit.Id < before
                          join user in db.Users on audit.UserId equals (int?)user.Id into accounts
                          from user in accounts.DefaultIfEmpty()
                          join branch in db.Branches on audit.BranchId equals branch.Id into branches
                          from branch in branches.DefaultIfEmpty()
                          orderby audit.Id descending
                          select new LoginHistoryRow(audit.Id, audit.OccurredUtc, user.UserName, branch.Name, audit.Succeeded))
            ;
        page=await Garage_spare_parts.Data.ListPaging.PrepareAsync(this,listQuery,page,ct);
        var rows=await listQuery.Skip((page-1)*10).Take(10).ToListAsync(ct);
        return View(new LoginHistoryPage(rows,null));
    }

    private async Task RecordLoginAsync(int? userId, int? branchId, bool succeeded, CancellationToken ct)
    {
        db.LoginAudits.Add(new LoginAudit
        {
            UserId = userId, BranchId = branchId, Succeeded = succeeded, OccurredUtc = DateTime.UtcNow
        });
        await db.SaveChangesAsync(ct);
    }
}
