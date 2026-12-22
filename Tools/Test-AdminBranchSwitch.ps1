# Test production branch context, ASP.NET antiforgery and consolidated arithmetic using synthetic data.
$ErrorActionPreference='Stop'
$root=Split-Path $PSScriptRoot -Parent
$temp=Join-Path ([IO.Path]::GetTempPath()) ('AdminBranchTest_'+[Guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $temp | Out-Null
$project=[System.Security.SecurityElement]::Escape((Join-Path $root 'Garage_spare_parts.csproj'))
@"
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup><OutputType>Exe</OutputType><TargetFramework>net8.0</TargetFramework><ImplicitUsings>enable</ImplicitUsings><Nullable>enable</Nullable></PropertyGroup>
  <ItemGroup><ProjectReference Include="$project" /><FrameworkReference Include="Microsoft.AspNetCore.App" /></ItemGroup>
</Project>
"@ | Set-Content (Join-Path $temp 'AdminBranchTest.csproj') -Encoding UTF8
@'
using System.Security.Claims;
using Garage_spare_parts.Controllers;
using Garage_spare_parts.Data;
using Garage_spare_parts.Models;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;

void Check(bool ok,string label)
{
    if(!ok)throw new Exception(label);
    Console.WriteLine("PASS "+label);
}
var services=new ServiceCollection();
services.AddLogging();
services.AddDataProtection();
services.AddSingleton<IAntiforgeryAdditionalDataProvider,BranchAntiforgeryData>();
services.AddAntiforgery(o=>{o.HeaderName="X-Branch-Test";o.Cookie.Name="BranchFixture";});
using var provider=services.BuildServiceProvider();
var antiforgery=provider.GetRequiredService<IAntiforgery>();
var session=new MemorySession();
DefaultHttpContext Context(string role)
{
    var h=new DefaultHttpContext{RequestServices=provider};
    h.Features.Set<ISessionFeature>(new FixtureSessionFeature{Session=session});
    h.User=new ClaimsPrincipal(new ClaimsIdentity(new[]{new Claim(ClaimTypes.NameIdentifier,"7"),new Claim(ClaimTypes.Name,"sample"),new Claim(ClaimTypes.Role,role)},"test"));
    h.Request.Scheme="http";
    return h;
}
(string cookie,string token) Token(string role,string? cookie=null)
{
    var ctx=Context(role);
    if(cookie!=null)ctx.Request.Headers.Cookie=cookie;
    var pair=antiforgery.GetAndStoreTokens(ctx);
    return (cookie??ctx.Response.Headers["Set-Cookie"].ToString().Split(';')[0],pair.RequestToken!);
}
async Task<bool> Valid(string role,(string cookie,string token) pair)
{
    var ctx=Context(role);
    ctx.Request.Method="POST";
    ctx.Request.Headers.Cookie=pair.cookie;
    ctx.Request.Headers["X-Branch-Test"]=pair.token;
    try{await antiforgery.ValidateRequestAsync(ctx);return true;}
    catch(AntiforgeryValidationException){return false;}
}
BranchContext.Set(session,7,BranchContext.AllBranches);
Check(BranchContext.IsAll(session),"Admin overview scope");
Check(BranchContext.CanOpenInAll("Home","Index") && BranchContext.CanOpenInAll("Account","SwitchBranch"),"Overview and branch switch allowed");
foreach(var route in new[]{("Users","Index"),("Users","Edit"),("Roles","Index"),("Roles","Edit"),("Branches","Index"),("Branches","Edit"),("Company","Edit"),("Settings","Modules"),("Masters","Index"),("Audit","Index"),("AdminDelete","Confirm"),("AdminDelete","Delete")})
    Check(BranchContext.CanOpenInAll(route.Item1,route.Item2),"Global administration allowed "+route);
foreach(var route in new[]{("Operations","Terminal"),("Operations","Series"),("MasterDelete","Delete"),("Notifications","Configure"),("Products","Edit"),("Sales","ReturnSelected")})
    Check(!BranchContext.CanOpenInAll(route.Item1,route.Item2),"Branch-scoped or destructive master route stays blocked "+route);
foreach(var route in new[]{("Sales","Create"),("Sales","Print"),("Purchase","Direct"),("Inventory","Transfer"),("Operations","General"),("CashBook","Index"),("References","ProductSearch")})
    Check(!BranchContext.CanOpenInAll(route.Item1,route.Item2),"All mode blocks "+route);
var overview=Token("Admin");
Check(await Valid("Admin",overview),"All scope switch token valid");
BranchContext.Set(session,7,1);
Check(!BranchContext.IsAll(session) && !await Valid("Admin",overview),"All scope token invalid after branch selection");
var first=Token("Admin",overview.cookie);
Check(await Valid("Admin",first),"Branch 1 token valid");
session.SetInt32("PosTerminalId",101);
BranchContext.Set(session,7,2);
Check(session.GetInt32("PosTerminalId")==null,"Switch forgets previous POS terminal");
Check(!await Valid("Admin",first),"Branch 1 token blocked in branch 2");
var second=Token("Admin",first.cookie);
Check(await Valid("Admin",second),"Branch 2 token valid");
BranchContext.Set(session,7,1);
Check(!await Valid("Admin",first) && !await Valid("Admin",second),"A to B to A blocks both old forms");
var back=Token("Admin",first.cookie);
Check(await Valid("Admin",back),"Reloaded branch 1 form valid");
BranchContext.Set(session,7,0);
Check(!await Valid("Admin",back),"Return to All invalidates transaction form");
BranchContext.Set(session,7,1);
var cashier=Token("Cashier");
Check(await Valid("Cashier",cashier),"Cashier existing antiforgery flow");
Check(!await Valid("Admin",cashier),"Cashier token cannot switch Admin branch");
var action=typeof(AccountController).GetMethod(nameof(AccountController.SwitchBranch))!;
Check(action.GetCustomAttributes(typeof(AuthorizeAttribute),false).Cast<AuthorizeAttribute>().Single().Roles=="Admin" &&
      action.IsDefined(typeof(HttpPostAttribute),false) && action.IsDefined(typeof(ValidateAntiForgeryTokenAttribute),false),"Switch POST requires Admin and antiforgery");
var a=new DashboardSummary(null,null,new StockDashboardRow{LowCount=1,OutCount=2,KnownCost=24.125m,UnknownCostCount=1},7.125m,3m,5m,new SalesDashboardRow{TodaySales=10.125m,TodayPartsSales=9m,TodayCollection=8m},2m,1m,11.125m,new GarageDashboardRow{OpenJobs=1,Pending=1},new WorkshopRevenueDashboard(3m,2m,1m),1.5m,1);
var b=new DashboardSummary(null,null,new StockDashboardRow{LowCount=2,OutCount=3,KnownCost=1.875m,UnknownCostCount=2},2.875m,1m,6m,new SalesDashboardRow{TodaySales=4.875m,TodayPartsSales=4m,TodayCollection=1m},3m,2m,1.875m,new GarageDashboardRow{OpenJobs=2,Pending=2},new WorkshopRevenueDashboard(1m,2m,3m),.5m,2);
var total=DashboardConsolidation.Combine(new[]{a,b},100,12);
Check(total.CustomerCount==100&&total.SupplierCount==12,"Shared master counts counted once");
Check(total.Stock is {LowCount:3,OutCount:5,KnownCost:26m,UnknownCostCount:3},"Branch-item and known/unknown stock totals");
Check(total.Sales is {TodaySales:15m,TodayPartsSales:13m,TodayCollection:9m} && total.TodayPurchase==10m && total.TodayExpense==4m,"Exact financial sums");
Check(total.SupplierOutstanding==11m && total.SupplierOverdue==3m && total.CustomerOutstanding==5m,"Outstanding sums");
Check(total.ExpectedCash==13m && total.Garage?.OpenJobs==3 && total.WorkshopRevenue?.Total==12m && total.TodayTechnicianHours==2m && total.DueMaintenance==3,"Cash and workshop sums");
Check(DashboardConsolidation.Combine(new[]{a,b with {ExpectedCash=null}},100,12).ExpectedCash==null,"Missing cash day does not become zero");
Check(DashboardConsolidation.Combine(Array.Empty<DashboardSummary>(),100,12).Stock==null,"Empty scope has no fabricated stock");
sealed class FixtureSessionFeature:ISessionFeature
{
    public ISession Session{get;set;}=null!;
}
sealed class MemorySession:ISession
{
    private readonly Dictionary<string,byte[]> data=new();
    public bool IsAvailable=>true;
    public string Id=>"fixture";
    public IEnumerable<string> Keys=>data.Keys;
    public void Clear()=>data.Clear();
    public Task CommitAsync(CancellationToken cancellationToken=default)=>Task.CompletedTask;
    public Task LoadAsync(CancellationToken cancellationToken=default)=>Task.CompletedTask;
    public void Remove(string key)=>data.Remove(key);
    public void Set(string key,byte[] value)=>data[key]=value;
    public bool TryGetValue(string key,out byte[]? value)=>data.TryGetValue(key,out value);
}
'@ | Set-Content (Join-Path $temp 'Program.cs') -Encoding UTF8
try {
    & dotnet run --project (Join-Path $temp 'AdminBranchTest.csproj') -c Release
    if($LASTEXITCODE -ne 0){throw "Admin branch tests failed."}
} finally {
    Remove-Item -LiteralPath $temp -Recurse -Force -ErrorAction SilentlyContinue
}
