using Garage_spare_parts.Data;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Localization;

var initializeDevelopment = args.Contains("--initialize-development");
var upgradeDatabase = args.Contains("--upgrade-database");
var createAdmin = args.Contains("--create-admin");
var builder = WebApplication.CreateBuilder(args.Where(x => x is not ("--create-admin" or "--initialize-development" or "--upgrade-database")).ToArray());
builder.Services.AddHttpContextAccessor();
builder.Services.AddLocalization();
builder.Services.Configure<RequestLocalizationOptions>(options =>
{
    options.SetDefaultCulture("en-KW").AddSupportedCultures("en-KW").AddSupportedUICultures("en-KW", "ar-KW");
    options.RequestCultureProviders = [new CookieRequestCultureProvider()];
});
builder.Services.AddDistributedMemoryCache();
builder.Services.AddSession(options =>
{
    options.Cookie.Name = ".GarageERP.Branch.Numeric.v1";
    options.Cookie.HttpOnly = true;
    options.Cookie.IsEssential = true;
    options.Cookie.SecurePolicy = builder.Environment.IsDevelopment() ? CookieSecurePolicy.SameAsRequest : CookieSecurePolicy.Always;
});
builder.Services.AddScoped<AccessControl>();
builder.Services.AddHttpClient("NotificationGateway",client=>client.Timeout=TimeSpan.FromSeconds(15))
    .ConfigurePrimaryHttpMessageHandler(()=>new HttpClientHandler{AllowAutoRedirect=false});
builder.Services.AddHostedService<NotificationWorker>();
builder.Services.AddScoped<StockPosting>();
builder.Services.AddScoped<PurchasePosting>();
builder.Services.AddScoped<Branding>();
builder.Services.AddScoped<PermissionFilter>();
builder.Services.AddScoped<BranchNumberFormatFilter>();
builder.Services.AddSingleton<IAntiforgeryAdditionalDataProvider,BranchAntiforgeryData>();
builder.Services.AddControllersWithViews(options =>
{
    options.MaxModelBindingCollectionSize = OpeningStockWorkbook.MaxRows;
    options.Filters.Add(new AutoValidateAntiforgeryTokenAttribute());
    options.Filters.AddService<BranchNumberFormatFilter>();
    options.Filters.AddService<PermissionFilter>();
    options.ModelBindingMessageProvider.SetValueMustNotBeNullAccessor(_ => Garage_spare_parts.Models.UiText.Get("A value is required."));
    options.ModelBindingMessageProvider.SetValueIsInvalidAccessor(_ => Garage_spare_parts.Models.UiText.Get("The value is invalid."));
    options.ModelBindingMessageProvider.SetValueMustBeANumberAccessor(name => string.Format(Garage_spare_parts.Models.UiText.Get("{0} must be a number."), name));
}).AddDataAnnotationsLocalization(options => options.DataAnnotationLocalizerProvider = (_, factory) =>
    factory.Create("Resources.UiStrings", typeof(Garage_spare_parts.Models.UiText).Assembly.GetName().Name!));
builder.Services.AddDbContext<AppDbContext>(options => options.UseSqlServer(
    builder.Configuration.GetConnectionString("DefaultConnection")
    ?? throw new InvalidOperationException("Configure ConnectionStrings:DefaultConnection.")));
var numericAdminBootstrap = createAdmin && !initializeDevelopment && !upgradeDatabase &&
    builder.Configuration["Admin:Password"] is { Length: > 0 } adminPassword &&
    adminPassword.All(char.IsAsciiDigit);

builder.Services.AddIdentity<AppUser, IdentityRole<int>>(options =>
{
    options.User.RequireUniqueEmail = false;
    // Only the one-shot admin command accepts long numeric passwords.
    if (numericAdminBootstrap)
    {
        options.Password.RequiredLength = 20;
        options.Password.RequiredUniqueChars = 6;
        options.Password.RequireLowercase = false;
        options.Password.RequireUppercase = false;
        options.Password.RequireNonAlphanumeric = false;
        options.Password.RequireDigit = true;
    }
}).AddEntityFrameworkStores<AppDbContext>().AddUserStore<DirectRoleUserStore>().AddRoleStore<DirectPermissionRoleStore>().AddDefaultTokenProviders()
    .AddClaimsPrincipalFactory<RolePrincipalFactory>();
builder.Services.ConfigureApplicationCookie(options =>
{
    options.Cookie.Name = ".GarageERP.Auth.Numeric.v1";
    options.LoginPath = "/Account/Login";
    options.AccessDeniedPath = "/Account/Denied";
});

CompanyLogoFiles.Configure(builder.Environment.ContentRootPath);
var app = builder.Build();
// Create only the confirmed missing database; never reset existing data.
if (upgradeDatabase)
{
    if (initializeDevelopment || createAdmin)
        throw new InvalidOperationException("Run the database upgrade and initialization commands separately.");
    await DatabaseInitialization.EnsureDatabaseAsync(app.Services, false, app.Lifetime.ApplicationStopping);
    await DatabaseInitialization.UpgradeAsync(app.Services, app.Lifetime.ApplicationStopping);
    return;
}
if (initializeDevelopment)
{
    if (!app.Environment.IsDevelopment())
        throw new InvalidOperationException("Development initialization requires the Development environment.");
    await DevelopmentSetup.InitializeAsync(app.Services, app.Configuration);
    return;
}
if (createAdmin)
{
    await AdminSetup.CreateAsync(app.Services, app.Configuration);
    return;
}
await DatabaseInitialization.EnsureDatabaseAsync(app.Services, true, app.Lifetime.ApplicationStopping,
    autoUpgrade: app.Environment.IsDevelopment());
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
    app.UseHttpsRedirection();
}
app.UseStaticFiles();
app.UseRequestLocalization();
app.UseRouting();
app.UseSession();
app.UseAuthentication();
app.UseAuthorization();
app.MapControllerRoute("default", "{controller=Home}/{action=Index}/{id?}");
app.Run();
