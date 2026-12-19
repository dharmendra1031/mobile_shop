# Model/schema contract only; no connection or database created.
$ErrorActionPreference='Stop'
$root=Split-Path $PSScriptRoot -Parent
$project=Join-Path $root 'Garage_spare_parts.csproj'
$temp=Join-Path ([System.IO.Path]::GetTempPath()) ('GarageSchemaContract_'+[Guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $temp | Out-Null
$escaped=[System.Security.SecurityElement]::Escape($project)
@"
<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><OutputType>Exe</OutputType><TargetFramework>net8.0</TargetFramework><ImplicitUsings>enable</ImplicitUsings></PropertyGroup><ItemGroup><ProjectReference Include="$escaped" /></ItemGroup></Project>
"@ | Set-Content (Join-Path $temp 'Contract.csproj')
@'
using Garage_spare_parts.Data;
using Garage_spare_parts.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.Options;
using System.Security.Claims;
using System.ComponentModel.DataAnnotations;
using var db=new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseSqlServer("Server=localhost;Database=Garage_spare_parts;Integrated Security=True;TrustServerCertificate=True").Options);
using(var workbook=new ClosedXML.Excel.XLWorkbook(new MemoryStream(ProductWorkbook.Template())))
{
 var ws=workbook.Worksheet(1);
 ws.Cell(2,1).Value="0001";ws.Cell(2,2).Value="Test";ws.Cell(2,4).Value="000123";ws.Cell(2,8).Value="CAT";ws.Cell(2,9).Value="SUB";ws.Cell(2,11).Value="PCS";ws.Cell(2,13).Value=1.234;ws.Cell(2,14).Value=2.3459;
 using var ms=new MemoryStream();workbook.SaveAs(ms);ms.Position=0;var errors=new List<string>();var products=ProductWorkbook.Read(ms,BarcodeFormat.Code128,errors);
 if(errors.Count!=0 || products.Single().Item.Code!="0001" || products.Single().Item.Barcode!="000123" || products.Single().Item.SellingPrice!=2.345m)throw new Exception("Workbook import contract failed.");
 ws.Cell(2,9).Clear();using var missingSubcategory=new MemoryStream();workbook.SaveAs(missingSubcategory);missingSubcategory.Position=0;
 errors.Clear();var rejected=ProductWorkbook.Read(missingSubcategory,BarcodeFormat.Code128,errors);
 if(rejected.Count!=0 || !errors.Any(x=>x.Contains("SubcategoryCode is required")))throw new Exception("Mandatory subcategory import contract failed.");
}
var costLine=new StockLineInput{Quantity=20,UnitCost=5};
if(!costLine.CalculateCostAmount() || costLine.CostAmount!=100)throw new Exception("Stock unit cost calculation failed.");
costLine.Quantity=1.125m;costLine.UnitCost=2.345m;
if(!costLine.CalculateCostAmount() || costLine.CostAmount!=2.638m)throw new Exception("Stock cost rounding failed.");
costLine.Quantity=999999999999999.999m;costLine.UnitCost=999999999999999.999m;
if(costLine.CalculateCostAmount())throw new Exception("Stock cost overflow accepted.");
costLine=new StockLineInput{Quantity=1,UnitCost=null};
if(!costLine.CalculateCostAmount() || costLine.CostAmount!=null)throw new Exception("Unknown stock cost changed.");
costLine.UnitCost=0;
if(!costLine.CalculateCostAmount() || costLine.CostAmount!=0)throw new Exception("Zero cost changed.");
if(System.Text.Json.JsonSerializer.Serialize(costLine).Contains("UnitCost"))throw new Exception("Stock SQL payload changed.");
var openingCorrectionSql=db.GetService<IMigrator>().GenerateScript("20261213075000_SupplierTechnicianArabicNames","20261213080000_ReopenReversedOpeningStock",MigrationsSqlGenerationOptions.Idempotent);
foreach(var marker in new[]{"ALTER PROCEDURE dbo.PostStockVoucherCore","GarageERP:StockPosting","m.BranchId=@BranchId","NextOriginalId=VoucherId","NextQuantity=-Quantity","PreviousVoucherId","OriginalId=PreviousVoucherId","NextCost=-CostAmount","b.Quantity<>0 OR COALESCE(b.CostValue,0)<>0","WHEN @Kind=1 THEN d.CostAmount","THROW 51008"})
    if(!openingCorrectionSql.Contains(marker,StringComparison.Ordinal))throw new Exception("Opening correction contract missing: "+marker);
foreach(var marker in new[]{"OBJECT_DEFINITION","dbo.RolePermissionClaims","EXEC sys.sp_executesql @definition","DATALENGTH(@oldRule)","DATALENGTH(@oldCost)"})
    if(!openingCorrectionSql.Contains(marker,StringComparison.Ordinal))throw new Exception("Opening procedure must preserve current permission schema: "+marker);
if(openingCorrectionSql.Contains("DELETE FROM dbo.StockMovements")||openingCorrectionSql.Contains("DELETE FROM dbo.StockBalances")||openingCorrectionSql.Contains("CREATE TABLE"))throw new Exception("Opening correction must preserve stock history/schema.");
var settlementSql=db.GetService<IMigrator>().GenerateScript("20261209193000_FinancialAuditAndPrecision","20261209203000_OpeningSettlements",MigrationsSqlGenerationOptions.Idempotent);
foreach(var marker in new[]{"OpeningId","Kind IN(1,2,3,4)","Settlement exceeds remaining opening balance","Reverse opening settlements","e.Kind IN(3,4)","Kind IN(1,2,4)"})if(!settlementSql.Contains(marker))throw new Exception("Missing settlement contract: "+marker);
var deliverySql=db.GetService<IMigrator>().GenerateScript("20261209203000_OpeningSettlements","20261209213000_SalesDeliveries",MigrationsSqlGenerationOptions.Idempotent);
foreach(var marker in new[]{"CREATE TABLE dbo.SalesDeliveries","CREATE PROCEDURE dbo.PostSalesDelivery","UX_SalesDeliveries_Active","GarageERP:SalesDocuments","No remaining items to deliver.","Delivery reversed"})if(!deliverySql.Contains(marker))throw new Exception("Delivery contract missing: "+marker);
if(deliverySql.Contains("UPDATE dbo.StockBalances")||deliverySql.Contains("INSERT dbo.SalesPayments"))throw new Exception("Delivery must not repost stock or payments.");
var cashReportSql=db.GetService<IMigrator>().GenerateScript("20261209213000_SalesDeliveries","20261209223000_CashMovementReports",MigrationsSqlGenerationOptions.Idempotent);
foreach(var marker in new[]{"CREATE VIEW dbo.CustomerCashMovements","CREATE VIEW dbo.SupplierCashMovements","e.Kind IN(3,4)"})if(!cashReportSql.Contains(marker))throw new Exception("Missing cash reporting contract: "+marker);
if(cashReportSql.Contains("AdvanceAllocations"))throw new Exception("Allocations must not count as new cash.");
var user=db.Model.FindEntityType(typeof(AppUser))!;
var expected=new[]{"Id","RoleId","UserName","NormalizedUserName","PasswordHash","SecurityStamp","ConcurrencyStamp","LockoutEnd","LockoutEnabled","AccessFailedCount","Name","ArabicName","Mobile","Address"};
if(!user.GetProperties().Select(p=>p.Name).OrderBy(x=>x).SequenceEqual(expected.OrderBy(x=>x))) throw new Exception("Unexpected Users mapping.");
if(db.Database.GetMigrations().Count()!=83 || db.Database.GetMigrations().Last()!="20261214183000_PosCashReceived") throw new Exception("Unexpected migration chain.");
var matrixEntity=db.Model.FindEntityType(typeof(RolePermissionRow))!;
if(matrixEntity.GetTableName()!="RolePermissions" || matrixEntity.FindPrimaryKey()!.Properties.Select(x=>x.Name).SequenceEqual(new[]{"RoleId","ModuleId"})!=true ||
   matrixEntity.GetProperties().Count(x=>x.ClrType==typeof(bool))!=12 ||
   db.Model.FindEntityType(typeof(PermissionModule))!.GetTableName()!="PermissionModules")
    throw new Exception("Permission matrix mapping.");
var allPermissions=PermissionCatalog.Rows.SelectMany(m=>m.Actions.Select(a=>m.Module+"."+a)).ToArray();
if(PermissionMatrix.ModuleIds.Count!=PermissionCatalog.Rows.Length || PermissionMatrix.ModuleIds.Values.Distinct().Count()!=PermissionCatalog.Rows.Length)
    throw new Exception("Stable module IDs.");
foreach(var grants in new[]{Array.Empty<string>(),allPermissions,new[]{"Products.View","Products.Add","Reports.View","Reports.Print","Company.Settings"}})
{
 var rows=PermissionMatrix.Build(2,grants);
 var grantedModules=PermissionCatalog.Rows.Where(m=>m.Actions.Any(a=>grants.Contains(m.Module+"."+a))).ToArray();
 var roundTrip=grantedModules.SelectMany(m=>PermissionMatrix.Expand(m.Module,rows.Single(r=>r.ModuleId==PermissionMatrix.ModuleIds[m.Module]))).OrderBy(x=>x);
 if(rows.Length!=grantedModules.Length || rows.Any(r=>r.RoleId!=2) || !roundTrip.SequenceEqual(grants.OrderBy(x=>x)))
     throw new Exception("Permission matrix grant round trip.");
}
var permissionSql=db.GetService<IMigrator>().GenerateScript("20261212013000_UserProfileDetails","20261212014000_RolePermissionMatrix",MigrationsSqlGenerationOptions.Idempotent);
foreach(var marker in new[]{"CREATE TABLE dbo.PermissionModules","CanView bit","CanPost bit","PRIMARY KEY(RoleId,ModuleId)","Permission grant reconciliation failed","RolePermissionClaims","Unknown legacy permission claim"})
 if(!permissionSql.Contains(marker))throw new Exception("Missing permission migration contract "+marker);
if(PermissionMatrix.Build(8,Array.Empty<string>()).Length!=0 ||
   PermissionMatrix.Build(8,new[]{"Branches.View","Branches.Add","Branches.Edit"}).Length!=1 ||
   PermissionMatrix.Build(8,new[]{"Company.Settings"}).Single().CanSettings!=true ||
   PermissionMatrix.Build(8,new[]{"Branches.View","Branches.Edit"}).Single().CanAdd)
    throw new Exception("Sparse role grants contract.");
foreach(var entityType in new[]{typeof(Customer),typeof(Supplier),typeof(Technician)})
{
    var prop=db.Model.FindEntityType(entityType)?.FindProperty("ArabicName");
    if(prop==null || prop.GetMaxLength()!=150 || !prop.IsNullable)throw new Exception("Bilingual master mapping missing: "+entityType.Name);
}
if(MasterCodes.Arabic("Test",null)!="Test" || MasterCodes.Arabic("Test","عربي")!="عربي")throw new Exception("Arabic name defaults failed.");
var autoSubcategorySql=db.GetService<IMigrator>().GenerateScript("20261213073000_CustomerArabicName","20261213074000_AutoProductSubcategory",MigrationsSqlGenerationOptions.Idempotent);
if(!autoSubcategorySql.Contains("AutoCreateProductSubcategory") || new BusinessSettings().AutoCreateProductSubcategory ||
    db.Model.FindEntityType(typeof(BusinessSettings))?.FindProperty(nameof(BusinessSettings.AutoCreateProductSubcategory))==null)
    throw new Exception("Auto subcategory setting contract missing.");
var autoSetting=new BusinessSettings{SpareParts=true,AutoCreateProductSubcategory=true};
autoSetting.NormalizeFeatureDependencies();
if(!autoSetting.AutoCreateProductSubcategory)throw new Exception("Parts mode must preserve auto subcategory.");
autoSetting.SpareParts=false;autoSetting.NormalizeFeatureDependencies();
if(autoSetting.AutoCreateProductSubcategory)throw new Exception("Disabled parts must disable auto subcategory.");
var sparsePermissionSql=db.GetService<IMigrator>().GenerateScript("20261212014000_RolePermissionMatrix","20261212015000_SparseRolePermissions",MigrationsSqlGenerationOptions.Idempotent);
foreach(var marker in new[]{"DELETE FROM dbo.RolePermissions","CanView=0 AND CanAdd=0 AND CanEdit=0 AND CanDelete=0 AND CanApprove=0 AND CanPost=0 AND CanReverse=0 AND CanPrint=0 AND CanReceive=0 AND CanExport=0 AND CanConsolidated=0 AND CanSettings=0","CK_RPM_NonEmpty","CanView=1 OR CanAdd=1 OR CanEdit=1 OR CanDelete=1 OR CanApprove=1 OR CanPost=1 OR CanReverse=1 OR CanPrint=1 OR CanReceive=1 OR CanExport=1 OR CanConsolidated=1 OR CanSettings=1"})
 if(!sparsePermissionSql.Contains(marker))throw new Exception("Missing sparse permission migration contract "+marker);
var userProfileSql=db.GetService<IMigrator>().GenerateScript("20261212012000_CompleteServiceTaskCatalog","20261212013000_UserProfileDetails",MigrationsSqlGenerationOptions.Idempotent);
foreach(var field in new (string Name,int Length)[]{("Name",150),("ArabicName",150),("Mobile",8),("Address",250)})
{
 var property=user.FindProperty(field.Name);
 if(property==null||property.GetMaxLength()!=field.Length||!property.IsNullable||!userProfileSql.Contains("ADD ["+field.Name+"]"))throw new Exception("Missing user profile field "+field.Name);
}
foreach(var mobile in new[]{"12345678","1234567","123456789","12ab5678"})
{
 var input=new UserInput{Name="Test",UserName="tester",RoleId=1,Mobile=mobile};
 var valid=Validator.TryValidateProperty(input.Mobile,new ValidationContext(input){MemberName=nameof(UserInput.Mobile)},new List<ValidationResult>());
 if(valid!=(mobile=="12345678"))throw new Exception("User mobile validation.");
}
foreach(var mode in new[]{(false,false),(true,false),(false,true),(true,true)})
{
 var s=new BusinessSettings{SpareParts=mode.Item1,Garage=mode.Item2,Inventory=true,Purchase=true,Sales=true,Customer=true,JobCard=true,Accounting=true,Reports=true,GeneralService=true,TechnicianAssignment=true,BarcodeScanning=true,Vehicle=true,ServiceHistory=true,VehicleInspection=true,AutoDeductParts=true};
 s.NormalizeFeatureDependencies();
 if(PermissionCatalog.Enabled("Products",s)!=mode.Item1||PermissionCatalog.Enabled("Inventory",s)!=mode.Item1||PermissionCatalog.Enabled("Purchase",s)!=mode.Item1||
    PermissionCatalog.Enabled("JobCards",s)!=mode.Item2||PermissionCatalog.Enabled("GarageServices",s)!=mode.Item2||
    PermissionCatalog.Enabled("Sales",s)!=(mode.Item1||mode.Item2)||s.BarcodeScanning!=mode.Item1||s.TechnicianAssignment!=mode.Item2||
    s.AutoDeductParts!=(mode.Item1&&mode.Item2)||s.EnabledServices().Length!=(mode.Item2?1:0))
  throw new Exception("Module dependency contract failed for "+mode);
 s.Reports=false;
 if(PermissionCatalog.Enabled("Reports",s))throw new Exception("Reports OFF must deny even admin grants.");
 s.Customer=false;s.NormalizeFeatureDependencies();
 if(PermissionCatalog.Enabled("JobCards",s)||s.TechnicianAssignment||s.ServiceHistory||s.VehicleInspection)
  throw new Exception("Customer OFF must deny dependent job features.");
}
var masterContacts=new[]{new Customer{Id=1,Mobile="12345678"},new Customer{Id=2,Mobile="87654321",Active=false},new Customer{Id=3}}.AsQueryable();
if(!MasterDuplicateRules.Customers(masterContacts,0,"12345678").Any()||MasterDuplicateRules.Customers(masterContacts,1,"12345678").Any()||
   !MasterDuplicateRules.Customers(masterContacts,1,"87654321").Any()||MasterDuplicateRules.Customers(masterContacts,0,null).Any()||
   !MasterDuplicateRules.Suppliers(new[]{new Supplier{Id=1,Mobile="12345678"}}.AsQueryable(),0,"12345678").Any()||
   !MasterDuplicateRules.Technicians(new[]{new Technician{Id=1,Mobile="12345678"}}.AsQueryable(),0,"12345678").Any())
 throw new Exception("Master contact duplicate contract.");
var lookupRows=new[]{new LookupItem{Id=1,Kind=LookupKind.ProductSubcategory,ParentId=1,Name="Filter"},new LookupItem{Id=2,Kind=LookupKind.ProductSubcategory,ParentId=2,Name="Filter"}}.AsQueryable();
if(!MasterDuplicateRules.Lookups(lookupRows,0,LookupKind.ProductSubcategory,1,"Filter").Any()||MasterDuplicateRules.Lookups(lookupRows,1,LookupKind.ProductSubcategory,1,"Filter").Any()||
   MasterDuplicateRules.Lookups(lookupRows,0,LookupKind.ProductCategory,null,"Filter").Any()||MasterDuplicateRules.Lookups(lookupRows,0,LookupKind.ProductSubcategory,3,"Filter").Any())
 throw new Exception("Scoped lookup duplicate contract.");
_ = MasterDuplicateRules.Customers(db.Customers,1,"12345678").ToQueryString();
_ = MasterDuplicateRules.Lookups(db.Lookups,1,LookupKind.ProductCategory,null,"Filter").ToQueryString();
var mobileUsers=new[]{new AppUser{Id=1,Mobile="12345678"},new AppUser{Id=2,Mobile="87654321",LockoutEnd=DateTimeOffset.MaxValue},new AppUser{Id=3,Mobile=null}}.AsQueryable();
if(!UserMobileRules.Conflicts(mobileUsers,0,"12345678").Any() ||
   UserMobileRules.Conflicts(mobileUsers,1,"12345678").Any() ||
   !UserMobileRules.Conflicts(mobileUsers,1,"87654321").Any() ||
   UserMobileRules.Conflicts(mobileUsers,0,"11223344").Any() ||
   UserMobileRules.Conflicts(mobileUsers,0,null).Any() ||
   !UserMobileRules.Conflicts(mobileUsers.Concat(new[]{new AppUser{Id=4,Mobile="12345678"}}),1,"12345678").Any())
    throw new Exception("User mobile uniqueness contract failed.");
var mobileCheckSql=UserMobileRules.Conflicts(db.Users.AsNoTracking(),1,"12345678").ToQueryString();
if(!mobileCheckSql.Contains("[Mobile]") || !mobileCheckSql.Contains("[UserId]"))
    throw new Exception("User mobile uniqueness SQL mapping failed.");
var auditFields=AuditDisplay.Fields("{\"oldName\":\"Test\",\"UserName\":\"Test\",\"oldActive\":true,\"Active\":true,\"OldRoles\":[\"Accountant\"],\"Role\":\"Cashier\",\"OldBranches\":[1,2],\"Branches\":[1,2],\"ProfileChanged\":false,\"PasswordReset\":false}");
if(AuditDisplay.Summary("{\"OldRoles\":[\"Accountant\"],\"Role\":\"Cashier\"}")?.Contains("Accountant → Cashier")!=true || auditFields.Count!=10 || !auditFields.Any(x=>x.Value=="Cashier") || AuditDisplay.Reference("{\"Name\":\"deleted-user\"}")!="deleted-user" ||
   AuditDisplay.Fields("plain historical note").Single().Value!="plain historical note" ||
   AuditDisplay.Fields(null).Count!=0 || AuditDisplay.Actor(1,"2830",null,null)!="2830")
    throw new Exception("Readable audit history contract.");
var taskCatalogSql=db.GetService<IMigrator>().GenerateScript("20261212011000_SequentialPartWarrantyClaims","20261212012000_CompleteServiceTaskCatalog",MigrationsSqlGenerationOptions.Idempotent);
foreach(var task in new (int Module,string Code)[]{(1,"periodic"),(2,"brake-pad"),(3,"inspection"),(5,"inspection"),(5,"gas-check"),(6,"repair"),(8,"damage-assessment"),(8,"full-paint"),(8,"paint-match"),(9,"polish"),(9,"interior-detail"),(9,"exterior-detail")})
 if(!ServiceCheckCatalog.Components(task.Module).Any(c=>c.Code==task.Code)||!ServiceCheckCatalog.TryReadings(new JobServiceCheckInput{Module=task.Module,Component=task.Code},out _)||!taskCatalogSql.Contains(task.Code))throw new Exception("Missing explicit service task: "+task.Code);
var workload=new TechnicianWorkloadRow{Code="1",Name="Test",AssignedJobs=4,AwaitingWork=1,InService=1,WaitingParts=1,Finishing=1,RunningSessions=1};
if(workload.Cells().Length!=TechnicianWorkloadRow.Headers().Length || workload.Cells()[2]!="4")throw new Exception("Workload export contract.");
var sequentialWarrantySql=db.GetService<IMigrator>().GenerateScript("20261212010000_RetailBatteryCore","20261212011000_SequentialPartWarrantyClaims",MigrationsSqlGenerationOptions.Idempotent);
foreach(var marker in new[]{"DROP INDEX UX_PartWarrantyClaims_Active","WHERE Status<3","CREATE OR ALTER PROCEDURE dbo.RecordPartWarrantyClaim","Claim quantity exceeds remaining original warranty quantity","Status IN(1,2,4)"})
 if(!sequentialWarrantySql.Contains(marker,StringComparison.Ordinal))throw new Exception("Sequential warranty contract missing "+marker);
var warrantyQuantity=new PartWarrantyRow{Quantity=3,ClaimedQuantity=1,ClaimStatus=4,StartUtc=DateTime.UtcNow.AddDays(-1),ExpiresUtc=DateTime.UtcNow.AddDays(1)};
if(!warrantyQuantity.CanClaim||warrantyQuantity.RemainingClaimQuantity!=2)throw new Exception("Remaining warranty quantity.");
warrantyQuantity.ClaimStatus=2;if(warrantyQuantity.CanClaim)throw new Exception("Pending claim overlap.");
warrantyQuantity.ClaimStatus=4;warrantyQuantity.ClaimedQuantity=3;if(warrantyQuantity.CanClaim)throw new Exception("Warranty quantity exhausted.");
warrantyQuantity.ClaimedQuantity=1;warrantyQuantity.Returned=true;if(warrantyQuantity.CanClaim)throw new Exception("Returned warranty line cannot claim.");
var retailMigrationAssembly=db.GetService<IMigrationsAssembly>();
var retailMigration=retailMigrationAssembly.CreateMigration(retailMigrationAssembly.Migrations["20261212010000_RetailBatteryCore"],db.Database.ProviderName!);
var retailBatches=retailMigration.UpOperations.OfType<Microsoft.EntityFrameworkCore.Migrations.Operations.SqlOperation>().Select(x=>x.Sql).ToArray();
if(retailBatches.Length<4 || !retailBatches[0].Contains("ADD RetailLineId int NULL") ||
   retailBatches[0].Contains("CHECK(") || retailBatches[0].Contains("CREATE INDEX IX_BatteryCores_RetailLine") ||
   !retailBatches[1].Contains("CK_BatteryCores_Source CHECK") || !retailBatches[1].Contains("CREATE INDEX IX_BatteryCores_RetailLine"))
    throw new Exception("Retail core columns must be added in a separate SQL batch before dependent DDL.");
var retailCoreSql=db.GetService<IMigrator>().GenerateScript("20261210025000_NumericMasterCodes","20261212010000_RetailBatteryCore",MigrationsSqlGenerationOptions.Idempotent);
foreach(var marker in new[]{"BatteryCoreEligible bit","RetailLineId int NULL","CREATE OR ALTER PROCEDURE dbo.RecordRetailBatteryCore","AND RetailLineId IS NULL","@received+@Quantity>@sold-@returned","GarageERP:SalesDocuments"})
 if(!retailCoreSql.Contains(marker,StringComparison.Ordinal))throw new Exception("Retail core contract missing "+marker);
var numericSql=db.GetService<IMigrator>().GenerateScript("20261210024000_CompanyLogoPath","20261210025000_NumericMasterCodes",MigrationsSqlGenerationOptions.Idempotent);
if(!numericSql.Contains("CREATE SEQUENCE dbo.SeqCode_Branches") || !numericSql.Contains("CREATE SEQUENCE dbo.SeqCode_Lookup6") ||
    MasterCodes.NewSeries(1,"1",DocumentKind.Invoice).Prefix!="1-08-" || MasterCodes.NewSeries(2,"2",DocumentKind.Invoice).NextNumber!=1 ||
    MasterCodes.Arabic("Test",null)!="Test" || MasterCodes.Arabic("Test","شركة")!="شركة" || MasterCodes.Automatic(LookupKind.PaymentType))
    throw new Exception("Numeric master code contract failed.");
var logoSql=db.GetService<IMigrator>().GenerateScript("20261210023000_NotificationDeliveryReceipts","20261210024000_CompanyLogoPath",MigrationsSqlGenerationOptions.Idempotent);
if(!logoSql.Contains("ADD LogoPath nvarchar(120)") || db.Model.FindEntityType(typeof(CompanyProfile))?.FindProperty("LogoPath")?.GetMaxLength()!=120)
    throw new Exception("Company logo file path mapping missing.");
var logoRoot=Path.Combine(Path.GetTempPath(),"garage-logo-"+Guid.NewGuid().ToString("N"));
try
{
    CompanyLogoFiles.Configure(logoRoot);
    byte[] png=Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mP8/x8AAwMCAO+aX1kAAAAASUVORK5CYII=");
    var relative=await CompanyLogoFiles.SaveAsync(png,CancellationToken.None);
    if(!relative.StartsWith("App_Data/CompanyLogos/") || !File.Exists(Path.Combine(logoRoot,relative)) ||
       !CompanyLogoFiles.Read(new CompanyProfile{LogoPath=relative})!.SequenceEqual(png) ||
       CompanyLogoFiles.Read(new CompanyProfile{LogoPath="../outside.png"})!=null ||
       !CompanyLogoFiles.Read(new CompanyProfile{LogoPng=png})!.SequenceEqual(png))
        throw new Exception("Company logo file storage contract failed.");
}
finally { CompanyLogoFiles.Configure(AppContext.BaseDirectory); if(Directory.Exists(logoRoot))Directory.Delete(logoRoot,true); }
var script=db.GetService<IMigrator>().GenerateScript("20261207103000_RemoveUnusedLegacyAuditIds","20261207110500_SimplifyUserContactFields");
foreach(var field in new[]{"Email","NormalizedEmail","EmailConfirmed","PhoneNumber","PhoneNumberConfirmed","TwoFactorEnabled"})
    if(!script.Contains("DROP COLUMN ["+field+"]")) throw new Exception("Missing drop: "+field);
if(!script.Contains("52003") || !script.Contains("DROP INDEX [EmailIndex]")) throw new Exception("Missing guarded drop.");
if(db.Model.FindEntityType(typeof(IdentityUserLogin<int>))!=null || db.Model.FindEntityType(typeof(IdentityUserToken<int>))!=null) throw new Exception("External authentication mappings remain.");
if(db.Model.FindEntityType(typeof(IdentityUserClaim<int>))!=null || db.Model.FindEntityType(typeof(IdentityUserRole<int>))!=null || db.Model.FindEntityType(typeof(IdentityRoleClaim<int>))!=null) throw new Exception("Unexpected claims/roles mapping.");
var claimsDrop=db.GetService<IMigrator>().GenerateScript("20261207112000_RemoveUnusedExternalLoginTables","20261207113000_RemoveUnusedUserClaims");
if(!claimsDrop.Contains("52007") || !claimsDrop.Contains("DROP TABLE [UserClaims]")) throw new Exception("Missing guarded per-user claims drop.");
var drop=db.GetService<IMigrator>().GenerateScript("20261207110500_SimplifyUserContactFields","20261207112000_RemoveUnusedExternalLoginTables");
if(!drop.Contains("52005") || !drop.Contains("DROP TABLE [UserLogins]") || !drop.Contains("DROP TABLE [UserTokens]")) throw new Exception("Missing guarded table removal.");
var services=new ServiceCollection();
services.AddLogging();
services.AddDataProtection().UseEphemeralDataProtectionProvider();
services.AddDbContext<AppDbContext>(o=>o.UseSqlServer("Server=localhost;Database=Garage_spare_parts;Integrated Security=True;TrustServerCertificate=True"));
services.AddIdentityCore<AppUser>(o=>o.User.RequireUniqueEmail=false).AddRoles<IdentityRole<int>>().AddEntityFrameworkStores<AppDbContext>().AddUserStore<DirectRoleUserStore>().AddRoleStore<DirectPermissionRoleStore>().AddDefaultTokenProviders().AddClaimsPrincipalFactory<RolePrincipalFactory>();
using var provider=services.BuildServiceProvider();
using var scope=provider.CreateScope();
var manager=scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();
var account=new AppUser{Id=1,RoleId=2,UserName="offline-contract",SecurityStamp=Guid.NewGuid().ToString(),LockoutEnabled=true};
const string password="Synthetic!Password123";
account.PasswordHash=manager.PasswordHasher.HashPassword(account,password);
if(!await manager.CheckPasswordAsync(account,password) || await manager.CheckPasswordAsync(account,"invalid")) throw new Exception("Password verification failed.");
var token=await manager.GeneratePasswordResetTokenAsync(account);
if(!await manager.VerifyUserTokenAsync(account,manager.Options.Tokens.PasswordResetTokenProvider,"ResetPassword",token)) throw new Exception("Password reset token failed.");
account.SecurityStamp=Guid.NewGuid().ToString();
if(await manager.VerifyUserTokenAsync(account,manager.Options.Tokens.PasswordResetTokenProvider,"ResetPassword",token)) throw new Exception("Old token survived stamp change.");
if(scope.ServiceProvider.GetRequiredService<IUserClaimsPrincipalFactory<AppUser>>() is not RolePrincipalFactory) throw new Exception("Role principal factory not registered.");
using var offlineManager=new OfflineRoleManager(scope.ServiceProvider);
var factory=new RolePrincipalFactory(offlineManager,scope.ServiceProvider.GetRequiredService<IOptions<IdentityOptions>>());
var principal=await factory.CreateAsync(account);
var options=manager.Options.ClaimsIdentity;
if(principal.Identity?.IsAuthenticated!=true || principal.Identity.Name!=account.UserName || principal.FindFirstValue(options.UserIdClaimType)!="1" || principal.FindFirstValue(options.SecurityStampClaimType)!=account.SecurityStamp || !principal.IsInRole("Cashier") || principal.IsInRole("Admin") || principal.Claims.Count()!=4)
    throw new Exception("Role principal contract failed.");
if(scope.ServiceProvider.GetRequiredService<IUserStore<AppUser>>() is not DirectRoleUserStore) throw new Exception("Direct role store not registered.");
if(!user.GetForeignKeys().Any(k=>k.Properties.Single().Name=="RoleId" && k.PrincipalEntityType.ClrType==typeof(IdentityRole<int>))) throw new Exception("Direct role FK missing.");
var roleSql=db.GetService<IMigrator>().GenerateScript("20261207113000_RemoveUnusedUserClaims","20261207114500_DirectUserRole");
if(!roleSql.Contains("52009") || !roleSql.Contains("DROP TABLE dbo.UserRoles") || !roleSql.Contains("ALTER PROCEDURE dbo.PostSalesInvoice")) throw new Exception("Direct role migration incomplete.");
var jobSql=db.GetService<IMigrator>().GenerateScript("20261207114500_DirectUserRole","20261207123000_JobCardIntake");
if(!jobSql.Contains("CREATE TABLE dbo.JobCards") || !jobSql.Contains("CREATE PROCEDURE dbo.SaveJobCard") || !jobSql.Contains("UX_JobCards_Token")) throw new Exception("Job card intake contract missing.");
var estimateSql=db.GetService<IMigrator>().GenerateScript("20261207123000_JobCardIntake","20261207131000_JobCardEstimate");
if(!estimateSql.Contains("CREATE TABLE dbo.JobEstimateLines") || !estimateSql.Contains("CREATE PROCEDURE dbo.UpdateJobEstimate") || !estimateSql.Contains("UX_JobEstimateLines_Service")) throw new Exception("Job estimate contract missing.");
var inspectionSql=db.GetService<IMigrator>().GenerateScript("20261207131000_JobCardEstimate","20261207135000_JobInspection");
if(!inspectionSql.Contains("CREATE TABLE dbo.JobInspections") || !inspectionSql.Contains("CREATE TABLE dbo.JobPhotos") || !inspectionSql.Contains("CREATE PROCEDURE dbo.SaveJobInspection")) throw new Exception("Inspection contract missing.");
if(!JobInspectionItem.Valid(Enumerable.Range(1,13).Select(i=>new JobInspectionItem{Item=i,Result=3}).ToArray()) || JobInspectionItem.Valid(Enumerable.Repeat(new JobInspectionItem{Item=1,Result=1},13).ToArray()) || JobInspectionItem.Valid([])) throw new Exception("Inspection validation contract failed.");
var quoteSql=db.GetService<IMigrator>().GenerateScript("20261207135000_JobInspection","20261208120000_SparePartsQuotations");
foreach(var name in new[]{"CREATE TABLE dbo.SalesQuotations","CREATE TABLE dbo.SalesQuotationLines","CREATE PROCEDURE dbo.SaveSalesQuotation","UX_SalesQuotations_Token","SalesQuotations.Approve"})
    if(!quoteSql.Contains(name)) throw new Exception("Quotation migration contract missing: "+name);
if(quoteSql.Contains("EXEC dbo.PostSalesInvoice") || quoteSql.Contains("EXEC dbo.PostStockVoucherCore"))
    throw new Exception("Quotation must not post an invoice or stock.");
var quoteSettings=new BusinessSettings{SpareParts=true,Sales=true,Customer=true,EstimateQuotation=true};
if(!PermissionCatalog.Enabled("SalesQuotations",quoteSettings) || !PermissionCatalog.Valid("SalesQuotations.Approve")) throw new Exception("Quotation grants unavailable.");
quoteSettings.SpareParts=false;
if(PermissionCatalog.Enabled("SalesQuotations",quoteSettings)) throw new Exception("Disabled Spare Parts must block quotations.");
var conversionSql=db.GetService<IMigrator>().GenerateScript("20261208120000_SparePartsQuotations","20261208124500_QuotationConversion");
foreach(var name in new[]{"ALTER PROCEDURE dbo.PostSalesInvoice","UX_SalesQuotations_Invoice","@QuotationId int=NULL","q.Status=2 AND q.InvoiceId IS NULL","Discount+QuoteDiscount","EXEC dbo.PostStockVoucherCore","UPDATE dbo.SalesQuotations SET InvoiceId=@id"})
    if(!conversionSql.Contains(name)) throw new Exception("Quotation conversion contract missing: "+name);
// Guard against SQL Server error 207: dependent statements must not bind before the ADD.
foreach(var conversionBatch in new[]{conversionSql,db.GetService<IMigrator>().GenerateScript("20261208120000_SparePartsQuotations","20261208124500_QuotationConversion",MigrationsSqlGenerationOptions.Idempotent)})
{
    var add=conversionBatch.IndexOf("ADD InvoiceId int NULL",StringComparison.Ordinal);
    var check=conversionBatch.IndexOf("EXEC(N'ALTER TABLE dbo.SalesQuotations ADD CONSTRAINT CK_SalesQuotations_Converted",StringComparison.Ordinal);
    var index=conversionBatch.IndexOf("EXEC(N'CREATE UNIQUE INDEX UX_SalesQuotations_Invoice",StringComparison.Ordinal);
    if(add<0 || check<=add || index<=check) throw new Exception("Quotation conversion new-column DDL order invalid.");
}
var converted=new SalesQuotationRow{Status=2,InvoiceId=5,ValidUntil=new DateOnly(2000,1,1)};
if(converted.EffectiveStatus!=QuotationStatus.Converted || new SalesQuotationRow{Status=2,ValidUntil=new DateOnly(2000,1,1)}.EffectiveStatus!=QuotationStatus.Expired)
    throw new Exception("Quotation status precedence failed.");
var fixSql=db.GetService<IMigrator>().GenerateScript("20261208124500_QuotationConversion","20261208133000_QuotationRemainingFixes");
foreach(var name in new[]{"QuotationValidityDays","CustomerApproved","ALTER PROCEDURE dbo.SaveSalesQuotation","ALTER PROCEDURE dbo.PostSalesInvoice","q.CustomerApproved=1","Internal quotation approval"})
    if(!fixSql.Contains(name)) throw new Exception("Quotation remaining fix missing: "+name);
foreach(var settingsBatch in new[]{fixSql,db.GetService<IMigrator>().GenerateScript("20261208124500_QuotationConversion","20261208133000_QuotationRemainingFixes",MigrationsSqlGenerationOptions.Idempotent)})
{
    var validity=settingsBatch.IndexOf("ADD QuotationValidityDays int NOT NULL",StringComparison.Ordinal);
    var approval=settingsBatch.IndexOf("ADD CustomerApproved bit NOT NULL",StringComparison.Ordinal);
    var check=settingsBatch.IndexOf("EXEC(N'ALTER TABLE dbo.GeneralPreferences ADD CONSTRAINT CK_GeneralPreferences_QuotationValidityDays",StringComparison.Ordinal);
    var update=settingsBatch.IndexOf("EXEC(N'UPDATE dbo.SalesQuotations SET CustomerApproved=1",StringComparison.Ordinal);
    var approvalCheck=settingsBatch.IndexOf("EXEC(N'ALTER TABLE dbo.SalesQuotations ADD CONSTRAINT CK_SalesQuotations_CustomerApproved",StringComparison.Ordinal);
    if(validity<0 || approval<0 || check<=validity || update<=approval || approvalCheck<=update)
        throw new Exception("Quotation settings new-column DDL order invalid.");
}
if(db.Model.FindEntityType(typeof(GeneralPreferences))?.FindProperty("QuotationValidityDays")==null || new GeneralPreferences().QuotationValidityDays!=7) throw new Exception("Quotation validity mapping missing.");
// Validate the same model attributes MVC uses, without touching real data.
foreach(var item in new (object Model,string Field)[]{(new CompanyProfile(),"Phone"),(new Branch(),"Phone"),(new Customer(),"Mobile"),(new Customer(),"WhatsApp"),(new Supplier(),"Mobile"),(new Supplier(),"WhatsApp"),(new Technician(),"Mobile")})
{
    foreach(var value in new string?[]{null,"","01234567","12345678","1234567","123456789","+96512345678","1234ABCD","1234 678","١٢٣٤٥٦٧٨"})
    {
        var valid=Validator.TryValidateProperty(value,new ValidationContext(item.Model){MemberName=item.Field},new List<ValidationResult>());
        var expectedValid=value is null or "" or "01234567" or "12345678";
        if(valid!=expectedValid) throw new Exception("Contact validation mismatch: "+item.Model.GetType().Name+"."+item.Field+" "+value);
    }
}
foreach(var value in new[]{0m,1.234m,1.2345m,-1m})
{
    var valid=Validator.TryValidateProperty(value,new ValidationContext(new Product()){MemberName="PurchasePrice"},new List<ValidationResult>());
    if(valid!=(value==0m || value==1.234m)) throw new Exception("Master decimal validation mismatch.");
}
var requirementSql=db.GetService<IMigrator>().GenerateScript("20261208133000_QuotationRemainingFixes","20261208183000_SalesCustomerRequirements");
foreach(var customerBatch in new[]{requirementSql,db.GetService<IMigrator>().GenerateScript("20261208133000_QuotationRemainingFixes","20261208183000_SalesCustomerRequirements",MigrationsSqlGenerationOptions.Idempotent)})
{
    var add=customerBatch.IndexOf("ADD RequireCustomer bit NOT NULL",StringComparison.Ordinal);
    var proc=customerBatch.IndexOf("ALTER PROCEDURE dbo.PostSalesInvoice",StringComparison.Ordinal);
    if(add<0 || proc<=add || !customerBatch.Contains("DATALENGTH(@mobile)<>16") || !customerBatch.Contains("@QuotationId IS NOT NULL") || !customerBatch.Contains("Latin1_General_100_BIN2"))
        throw new Exception("Sales customer settings migration contract missing.");
}
if(new GeneralPreferences().AllowPaidInvoiceEditCancel || db.Model.FindEntityType(typeof(GeneralPreferences))?.FindProperty("AllowPaidInvoiceEditCancel")==null) throw new Exception("Paid invoice correction must default to disabled.");
var testInvoice=new SaleInvoiceRow{Total=10m};
if(!testInvoice.CanCorrect || !testInvoice.CanCancel) throw new Exception("Unpaid retail correction eligibility.");
testInvoice.Paid=10m;if(testInvoice.CanCorrect || testInvoice.CanCancel) throw new Exception("Paid correction disabled.");
testInvoice.AllowPaidInvoiceEditCancel=true;if(!testInvoice.CanCorrect || !testInvoice.CanCancel) throw new Exception("Enabled paid correction eligibility.");
testInvoice.Delivered=true;if(testInvoice.CanCorrect || testInvoice.CanCancel) throw new Exception("Delivered correction lock.");
testInvoice.Delivered=false;testInvoice.ReturnNumber="R1";if(testInvoice.CanCorrect || !testInvoice.CanCancel) throw new Exception("Partial return correction lock.");
testInvoice.Cancelled=true;if(testInvoice.CanCorrect || testInvoice.CanCancel) throw new Exception("Cancelled correction lock.");
if(new GeneralPreferences().RequireCustomer || new GeneralPreferences().RequireCustomerMobile ||
    db.Model.FindEntityType(typeof(GeneralPreferences))?.FindProperty("RequireCustomerMobile")==null)
    throw new Exception("Customer requirement mapping/defaults incorrect.");
var returnsSql=db.GetService<IMigrator>().GenerateScript("20261208183000_SalesCustomerRequirements","20261208190000_PartialSalesReturns");
foreach(var returnBatch in new[]{returnsSql,db.GetService<IMigrator>().GenerateScript("20261208183000_SalesCustomerRequirements","20261208190000_PartialSalesReturns",MigrationsSqlGenerationOptions.Idempotent)})
{
    var table=returnBatch.IndexOf("CREATE TABLE dbo.SalesReturnLines",StringComparison.Ordinal);
    var backfill=returnBatch.IndexOf("INSERT dbo.SalesReturnLines",StringComparison.Ordinal);
    var function=returnBatch.IndexOf("CREATE FUNCTION dbo.SalesReturnAllocation",StringComparison.Ordinal);
    var procedure=returnBatch.IndexOf("ALTER PROCEDURE dbo.PostSalesReturn",StringComparison.Ordinal);
    if(table<0 || backfill<=table || function<=backfill || procedure<=function ||
        !returnBatch.Contains("FK_SalesReturnLines_Original") || !returnBatch.Contains("Quantity>r.Quantity-r.PriorQuantity") ||
        !returnBatch.Contains("a.Amount>v.Amount") || !returnBatch.Contains("GarageERP:SalesDocuments"))
        throw new Exception("Partial sales return migration contract missing.");
}
// Exact cumulative rounding, residual allocation, and invoice net balance.
foreach(var originalAmount in new[]{0m,.001m,.002m,.005m,1.005m,999999999999999.999m})
{
    decimal prior=0m,total=0m;
    foreach(var quantity in new[]{.333m,1.222m,2.500m,3m})
    {
        var allocated=ReturnAllocation.Allocate(originalAmount,3m,quantity);
        if(allocated<prior || allocated>originalAmount) throw new Exception("Return allocation out of bounds.");
        total+=allocated-prior;
        prior=allocated;
    }
    if(total!=originalAmount) throw new Exception("Cumulative return residual mismatch.");
}
if(ReturnAllocation.Allocate(.005m,2m,1m)!=.003m) throw new Exception("Midpoint return allocation mismatch.");
var partial=new SaleInvoiceRow{Total=10m,ReturnedAmount=3m,Paid=5m,ReturnNumber="RET-1"};
if(partial.Returned || partial.NetTotal!=7m || partial.Due!=2m) throw new Exception("Partial invoice balance mismatch.");
var fully=new SaleInvoiceRow{Total=10m,ReturnedAmount=10m,Paid=0m,ReturnNumber="RET-2",Returned=true};
if(!fully.Returned || fully.Due!=0m) throw new Exception("Full return balance mismatch.");
var issueSql=db.GetService<IMigrator>().GenerateScript("20261208190000_PartialSalesReturns","20261208193000_JobPartsIssue");
foreach(var marker in new[]{"CREATE TABLE dbo.JobPartsIssues","UQ_JobPartsIssues_Voucher","ALTER PROCEDURE dbo.PostStockVoucherCore","ALTER PROCEDURE dbo.UpdateJobEstimate","@Action=14","@autoDeduct=0","INSERT dbo.JobPartsIssues","dbo.JobPartsIssues WHERE StockVoucherId=@OriginalId","@VoucherId=@stockId OUTPUT"})
    if(!issueSql.Contains(marker)) throw new Exception("Job parts issue contract missing: "+marker);
if(!Validator.TryValidateProperty(14,new ValidationContext(new JobWorkflowInput()){MemberName="Action"},new List<ValidationResult>()) ||
   Validator.TryValidateProperty(15,new ValidationContext(new JobWorkflowInput()){MemberName="Action"},new List<ValidationResult>()))
    throw new Exception("Job issue action validation failed.");
// Phase 01: exercise the actual permission catalog in memory, not a mock of its rules.
static void Phase01Gate(BusinessSettings settings, string module, bool expected)
{
    if(PermissionCatalog.Enabled(module,settings)!=expected)
        throw new Exception("Phase 01 mode gate mismatch: "+module);
}
var phase01Spare=new BusinessSettings{SpareParts=true,Garage=false,Inventory=true,Purchase=true,Sales=true,Customer=true,Accounting=true,EstimateQuotation=true,Vehicle=false,JobCard=true,GeneralService=true};
var phase01Garage=new BusinessSettings{SpareParts=false,Garage=true,Inventory=true,Purchase=true,Sales=true,Customer=true,Accounting=true,EstimateQuotation=true,Vehicle=true,JobCard=true,Mechanical=true};
var phase01Both=new BusinessSettings{SpareParts=true,Garage=true,Inventory=true,Purchase=true,Sales=true,Customer=true,Accounting=true,EstimateQuotation=true,Vehicle=true,JobCard=true,Mechanical=true};
foreach(var phase01Mode in new[]{(Settings:phase01Spare,Parts:true,Garage:false),(Settings:phase01Garage,Parts:false,Garage:true),(Settings:phase01Both,Parts:true,Garage:true)})
{
    foreach(var phase01Module in new[]{"Products","Purchase","Inventory","SalesQuotations","SupplierAccounts"})
        Phase01Gate(phase01Mode.Settings,phase01Module,phase01Mode.Parts);
    foreach(var phase01Module in new[]{"Sales","CustomerAccounts","CashBook"})
        Phase01Gate(phase01Mode.Settings,phase01Module,phase01Mode.Parts||phase01Mode.Garage);
    foreach(var phase01Module in new[]{"JobCards","GarageServices","Technicians","Vehicles"})
        Phase01Gate(phase01Mode.Settings,phase01Module,phase01Mode.Garage);
    if(phase01Mode.Settings.EnabledServices().Length!=(phase01Mode.Garage?1:0))
        throw new Exception("Phase 01 garage service parent gate mismatch.");
}
var phase01Categories=new (string Property,GarageServiceModule Service)[]
{
    (nameof(BusinessSettings.GeneralService),GarageServiceModule.GeneralService),
    (nameof(BusinessSettings.Mechanical),GarageServiceModule.Mechanical),
    (nameof(BusinessSettings.Electrical),GarageServiceModule.Electrical),
    (nameof(BusinessSettings.ComputerDiagnosis),GarageServiceModule.ComputerDiagnosis),
    (nameof(BusinessSettings.AirConditioning),GarageServiceModule.AirConditioning),
    (nameof(BusinessSettings.TyreWheel),GarageServiceModule.TyreWheel),
    (nameof(BusinessSettings.Battery),GarageServiceModule.Battery),
    (nameof(BusinessSettings.BodyPaint),GarageServiceModule.BodyPaint),
    (nameof(BusinessSettings.WashDetailing),GarageServiceModule.WashDetailing),
    (nameof(BusinessSettings.MobileGarage),GarageServiceModule.MobileGarage)
};
foreach(var phase01Category in phase01Categories)
{
    var phase01Settings=new BusinessSettings{Garage=true};
    typeof(BusinessSettings).GetProperty(phase01Category.Property)!.SetValue(phase01Settings,true);
    if(!phase01Settings.EnabledServices().SequenceEqual(new[]{phase01Category.Service}))
        throw new Exception("Phase 01 individual service gate mismatch: "+phase01Category.Property);
    Phase01Gate(phase01Settings,"GarageServices",true);
    phase01Settings.Garage=false;
    Phase01Gate(phase01Settings,"GarageServices",false);
    if(phase01Settings.EnabledServices().Length!=0)
        throw new Exception("Phase 01 disabled garage exposes service: "+phase01Category.Property);
}
phase01Both.Inventory=false;
Phase01Gate(phase01Both,"Inventory",false);
Phase01Gate(phase01Both,"Sales",true);
phase01Both.Accounting=false;
Phase01Gate(phase01Both,"CustomerAccounts",false);
Phase01Gate(phase01Both,"SupplierAccounts",false);
phase01Both.EstimateQuotation=false;
Phase01Gate(phase01Both,"SalesQuotations",false);
phase01Both.Reports=false;
Phase01Gate(phase01Both,"Reports",false);
phase01Both.JobCard=false;
Phase01Gate(phase01Both,"JobCards",false);
Console.WriteLine("PASS: Phase 01 offline mode gates, 3 configurations, 10 individual service categories and feature dependencies. No SQL, HTTP or transaction acceptance.");
var revisionSql=db.GetService<IMigrator>().GenerateScript("20261208193000_JobPartsIssue","20261209113000_QuotationRevisionDiscount",MigrationsSqlGenerationOptions.Idempotent);
foreach(var marker in new[]{"RevisionOfId","UX_SalesQuotations_Revision","CK_SalesQuotations_Status","@discountFils","PriorNumerator","Quotation cancelled","Quotation has a revision and cannot be changed"})
    if(!revisionSql.Contains(marker)) throw new Exception("Revision migration contract missing: "+marker);
if(new SalesQuotationRow{Status=6,ValidUntil=new DateOnly(2000,1,1)}.EffectiveStatus!=QuotationStatus.Cancelled)
    throw new Exception("Cancelled status precedence invalid.");
if(!PermissionCatalog.Valid("Reports.Export") || !PermissionCatalog.Valid("Reports.Consolidated") || PermissionCatalog.Enabled("Reports",new BusinessSettings{Reports=false})) throw new Exception("Report authorization contract missing.");
if(ReportCsv.Cell("=SUM(1,2)")!="\"'=SUM(1,2)\"" || ReportCsv.Cell("x\"y")!="\"x\"\"y\"") throw new Exception("CSV cell encoding unsafe.");
var exportBytes=ReportCsv.Render("branch-sales",[new ReportSummaryRow{Code="B1",Name="Branch",DocumentCount=2,GrossAmount=5m,ReversalAmount=1.25m,NetAmount=3.75m}]);
if(!System.Text.Encoding.UTF8.GetString(exportBytes).Contains("5.000,1.250,3.750")) throw new Exception("CSV numeric values failed.");
Console.WriteLine("PASS: consolidated report permissions and CSV safety contracts; no live branch SQL.");
var purchaseReturnSql=db.GetService<IMigrator>().GenerateScript("20261209113000_QuotationRevisionDiscount","20261209123000_PartialPurchaseReturns",MigrationsSqlGenerationOptions.Idempotent);
foreach(var marker in new[]{"CREATE TABLE dbo.PurchaseReturnLines","RefundAmount","DROP INDEX UX_PurchaseReturns_Invoice","dbo.SalesReturnAllocation","@requiredRefund","@ReturnId=@id","Purchase return posted"})
    if(!purchaseReturnSql.Contains(marker)) throw new Exception("Purchase return migration contract missing: "+marker);
var purchaseReturnTest=new PurchaseReturnSource{Quantity=3m,NetAmount=1m,TaxAmount=.050m,ReturnedQty=1m,ReturnedNet=.333m,ReturnedTax=.017m};
if(purchaseReturnTest.AmountFor(2m)!=.700m || new PurchaseInvoiceRow{Total=10m,Returned=3m,Paid=4m}.Outstanding!=3m)
    throw new Exception("Purchase return allocation or balance failed.");
var cashSql=db.GetService<IMigrator>().GenerateScript("20261209123000_PartialPurchaseReturns","20261209133000_CashDayClosing",MigrationsSqlGenerationOptions.Idempotent);
foreach(var marker in new[]{"CREATE TABLE dbo.CashDays","CREATE TABLE dbo.CashClosures","CREATE FUNCTION dbo.CashDayTotals","CREATE PROCEDURE dbo.PostCashDay","CashBook.Approve","@ConfirmedCount","RefundAmount"})
    if(!cashSql.Contains(marker)) throw new Exception("Cash closing migration contract missing: "+marker);
var cashDay=new CashDayRow{Id=1,OpeningAmount=10m};var cashClose=new CashClosureRow{Id=2,CashDayId=1,InAmount=8m,OutAmount=3m,ExpectedAmount=15m,CountedAmount=14.750m,ActivityCount=3};
var cashPage=new CashBookPage(new DateOnly(2026,12,9),new DateOnly(2026,12,9),cashDay,new CashActivity{InAmount=8m,OutAmount=3m,ActivityCount=3},[cashClose]);
if(cashPage.Expected!=15m || cashPage.Changed || cashClose.Difference!=-.250m || !(cashPage with {Activity=new CashActivity{InAmount=8m,OutAmount=3m,ActivityCount=4}}).Changed || !PermissionCatalog.Valid("CashBook.Approve"))
    throw new Exception("Cash closing contract failed.");
var creditSql=db.GetService<IMigrator>().GenerateScript("20261209133000_CashDayClosing","20261209143000_SupplierCreditControl",MigrationsSqlGenerationOptions.Idempotent);
foreach(var marker in new[]{"CreditDays","CK_Suppliers_CreditDays","SupplierCreditExposure","@exposure+@total>@creditLimit","@overdue>0","Purchase invoice credit override","@CreditOverrideReason"})
    if(!creditSql.Contains(marker)) throw new Exception("Supplier credit migration contract missing: "+marker);
if(db.Model.FindEntityType(typeof(Supplier))?.FindProperty("CreditDays")==null) throw new Exception("Supplier credit days mapping missing.");
var costSql=db.GetService<IMigrator>().GenerateScript("20261209143000_SupplierCreditControl","20261209153000_InventoryCosting",MigrationsSqlGenerationOptions.Idempotent);
foreach(var marker in new[]{"CostValue decimal(18,3) NULL","CostAmount decimal(18,3) NULL","dbo.SetStockCostBaseline","Verified cost baseline","dbo.SalesReturnAllocation","dbo.PurchaseInvoiceAmounts(@ReceiptId)","@SalesReturnId","d.NextValue"})
    if(!costSql.Contains(marker)) throw new Exception("Costing migration contract missing: "+marker);
if(new StockValueRow{Quantity=3m,CostValue=1m}.AverageCost!=.333m || new StockValueRow{Quantity=3m}.AverageCost!=null || new ProductProfitRow{Revenue=5m,Cost=2m}.Profit!=3m || new ProductProfitRow{Revenue=5m}.Profit!=null)
    throw new Exception("Valuation/profit contract failed.");
foreach(var master in new[]{"Branches","Customers","Suppliers","Products","Lookup.PaymentType","Lookup.Tax","Lookup.Discount","Lookup.ExpenseCategory","Lookup.Unit","Lookup.ProductCategory","Lookup.ProductSubcategory","Lookup.Brand"})
    if(!PermissionCatalog.Valid(master+".Delete")) throw new Exception("Missing master deactivation permission: "+master);
foreach(var posted in new[]{"Sales","Purchase","Inventory","CustomerAccounts","SupplierAccounts","Expenses","CashBook","Reports","JobCards"})
    if(PermissionCatalog.Valid(posted+".Delete")) throw new Exception("Posted history must not have physical delete grants: "+posted);
foreach(var master in new[]{"Branches","Customers","Suppliers","Products","Vehicles","Technicians","GarageServices","Lookup.PaymentType","Lookup.Tax","Lookup.Discount","Lookup.ExpenseCategory","Lookup.Unit","Lookup.ProductCategory","Lookup.ProductSubcategory","Lookup.Brand","Lookup.VehicleMake","Lookup.VehicleModel"})
    if(MasterDeleteTarget.Find(master)==null || !PermissionCatalog.Valid(master+".Delete")) throw new Exception("Master delete route/permission missing: "+master);
foreach(var invalid in new[]{"Sales","Users","Roles","Company","Lookup.1","Lookup.999","Products;DROP TABLE"})
    if(MasterDeleteTarget.Find(invalid)!=null) throw new Exception("Unsafe delete target: "+invalid);
if(MasterDeleteTarget.Find("Lookup.PaymentType")?.ProtectedCode("CASH")!=true || MasterDeleteTarget.Find("Lookup.Brand")?.ProtectedCode("CASH")!=false)
    throw new Exception("Protected payment code contract failed.");
Console.WriteLine("PASS: physical master delete allowlist and permission catalogue; transaction records use reversal.");
var allocationSql=db.GetService<IMigrator>().GenerateScript("20261209163000_PartyAccountEntries","20261209173000_AdvanceAllocations",MigrationsSqlGenerationOptions.Idempotent);
foreach(var marker in new[]{"CREATE TABLE dbo.AdvanceAllocations","CREATE VIEW dbo.AdvanceInvoiceBalances","CREATE PROCEDURE dbo.PostAdvanceAllocation","GarageERP:PurchaseDocuments","GarageERP:SalesDocuments","Allocation exceeds available advance or invoice due","Reverse advance allocations before returning","ALTER PROCEDURE dbo.PostSupplierPayment","ALTER PROCEDURE dbo.PostCustomerReceipt","ALTER PROCEDURE dbo.PostPartyAccountEntry","ALTER FUNCTION dbo.SupplierCreditExposure"})
    if(!allocationSql.Contains(marker)) throw new Exception("Advance allocation migration contract missing: "+marker);
var printSettingsSql=db.GetService<IMigrator>().GenerateScript("20261209173000_AdvanceAllocations","20261209183000_OperationalPrintSettings",MigrationsSqlGenerationOptions.Idempotent);
foreach(var marker in new[]{"CurrencyLabel","GroupDigits","ShowVatDetails","A4ProfileId","ReceiptProfileId","BarcodeProfileId","CK_PosTerminals_AutoPrint","FK_PosTerminals_ReceiptProfile"})
    if(!printSettingsSql.Contains(marker)) throw new Exception("Operational print settings migration missing: "+marker);
 var auditSql=db.GetService<IMigrator>().GenerateScript("20261209183000_OperationalPrintSettings","20261209193000_FinancialAuditAndPrecision",MigrationsSqlGenerationOptions.Idempotent);
 foreach(var marker in new[]{"ALTER VIEW dbo.AdvanceInvoiceBalances","ALTER FUNCTION dbo.SupplierCreditExposure","ALTER PROCEDURE dbo.PostAdvanceAllocation","ALTER PROCEDURE dbo.PostExpense","Sales invoice posted","Sales return posted","Expense reversed","Cash closing revised","CONVERT(decimal(28,3),COALESCE"})
     if(!auditSql.Contains(marker)) throw new Exception("Financial audit and precision contract missing: "+marker);
if(new GeneralPreferences().AmountFormat!="N3" || new GeneralPreferences{GroupDigits=false}.AmountFormat!="F3" || new PosTerminal{A4ProfileId=1,ReceiptProfileId=2,PreferReceipt=true}.InvoiceProfileId!=2)
    throw new Exception("Operational print default contract failed.");
foreach(var (constraintScript,variable) in new[]{(revisionSql,"@dropStatusSql"),(settlementSql,"@dropKindSql")})
{
    if(!constraintScript.Contains("DECLARE "+variable+" nvarchar(max)") || !constraintScript.Contains("EXEC sys.sp_executesql "+variable) ||
       System.Text.RegularExpressions.Regex.IsMatch(constraintScript,@"EXEC\s*\(\s*N'[^']*'\s*\+\s*QUOTENAME\s*\(",System.Text.RegularExpressions.RegexOptions.IgnoreCase))
        throw new Exception("Unsafe EXEC/QUOTENAME migration syntax.");
}
var qualitySql=db.GetService<IMigrator>().GenerateScript("20261209223000_CashMovementReports","20261209233000_JobQualityChecks",MigrationsSqlGenerationOptions.Idempotent);
foreach(var marker in new[]{"CREATE TABLE dbo.JobQualityChecks","CREATE PROCEDURE dbo.RecordJobQuality","JobCards.Approve","A passed quality checklist is required","Quality failed - rework","GROUP BY ProductId FOR JSON PATH"})
    if(!qualitySql.Contains(marker)) throw new Exception("Job quality contract missing: "+marker);
if(new JobQualityRow{WorkVerified=true,SafetyVerified=true,ConditionVerified=true}.Passed ||
   !new JobQualityRow{WorkVerified=true,SafetyVerified=true,ConditionVerified=true,FinalInspection=true}.Passed)
    throw new Exception("Quality pass rule failed.");
if(WorkshopReportPage.StatusRange("open")!=(1,10) || WorkshopReportPage.StatusRange("pending")!=(1,7) ||
   WorkshopReportPage.StatusRange("completed")!=(8,11) || WorkshopReportPage.StatusRange("delivered")!=(11,11))
    throw new Exception("Workshop status grouping contract failed.");
var servicesSql=db.GetService<IMigrator>().GenerateScript("20261209233000_JobQualityChecks","20261209234000_WorkshopServiceRecords",MigrationsSqlGenerationOptions.Idempotent);
foreach(var marker in new[]{"CREATE TABLE dbo.MobileDispatches","CREATE TABLE dbo.JobDiagnosticRecords","CREATE PROCEDURE dbo.UpdateMobileDispatch","CREATE PROCEDURE dbo.RecordJobDiagnostic","Record mobile dispatch and arrival before starting service","A passed quality checklist is required","SET CompletedUtc=SYSUTCDATETIME()"})
    if(!servicesSql.Contains(marker)) throw new Exception("Workshop service records contract missing: "+marker);
var workshopBillingSql=db.GetService<IMigrator>().GenerateScript("20261209234000_WorkshopServiceRecords","20261209235000_WorkshopBilling");
foreach(var marker in new[]{"UX_SalesInvoices_JobCard","FK_SalesReturnLines_OriginalLine","CK_SalesInvoices_JobNoDoubleStock","Issue approved job parts before invoicing","@JobVersion","@AdvanceAmount","Vehicle delivered","A passed job quality check is required","GarageERP:SalesDocuments","LineId int"})
    if(!workshopBillingSql.Contains(marker,StringComparison.Ordinal))throw new Exception("Workshop billing contract missing "+marker);
var timeSql=db.GetService<IMigrator>().GenerateScript("20261209235000_WorkshopBilling","20261210000000_TechnicianWorkSessions",MigrationsSqlGenerationOptions.Idempotent);
foreach(var marker in new[]{"CREATE TABLE dbo.TechnicianWorkSessions","UX_TechnicianWorkSessions_Open","CREATE PROCEDURE dbo.RecordTechnicianWork","JobCards.Approve","CREATE TRIGGER dbo.CloseTechnicianWorkOnJobTransition"})
    if(!timeSql.Contains(marker,StringComparison.Ordinal))throw new Exception("Technician work contract missing "+marker);
var packagesSql=db.GetService<IMigrator>().GenerateScript("20261210000000_TechnicianWorkSessions","20261210001000_ServicePackages",MigrationsSqlGenerationOptions.Idempotent);
foreach(var marker in new[]{"CREATE TABLE dbo.ServicePackages","CREATE TABLE dbo.ServicePackageLines","CREATE PROCEDURE dbo.AddJobPackage","Package overlaps existing estimate lines","UX_ServicePackageLines_Service","JobCards.Edit"})
    if(!packagesSql.Contains(marker,StringComparison.Ordinal))throw new Exception("Service package contract missing "+marker);
var warrantySql=db.GetService<IMigrator>().GenerateScript("20261210001000_ServicePackages","20261210002000_WorkshopWarranty",MigrationsSqlGenerationOptions.Idempotent);
foreach(var marker in new[]{"CREATE TABLE dbo.JobWarrantyTerms","CREATE TABLE dbo.JobWarrantyClaims","CREATE TRIGGER dbo.CaptureJobWarranty","CREATE TRIGGER dbo.ProtectClaimedWarrantyReturn","CREATE PROCEDURE dbo.RecordWarrantyClaim","UX_JobWarrantyClaims_NonRejected"})
    if(!warrantySql.Contains(marker,StringComparison.Ordinal))throw new Exception("Workshop warranty contract missing "+marker);
var jobPartsSql=db.GetService<IMigrator>().GenerateScript("20261210002000_WorkshopWarranty","20261210003000_MultipleJobPartsMovements",MigrationsSqlGenerationOptions.Idempotent);
foreach(var marker in new[]{"CREATE TABLE dbo.JobPartReturns","CREATE VIEW dbo.JobPartMovements","CREATE PROCEDURE dbo.PostJobPartMovement","Net issued part quantities or units differ","Approved unused parts amendment","Return exceeds original issue quantity or unit","Return all net issued parts before cancelling","@JobReturnIssueId"})
    if(!jobPartsSql.Contains(marker,StringComparison.Ordinal))throw new Exception("Multiple job parts contract missing "+marker);
var warrantyCancellationSql=db.GetService<IMigrator>().GenerateScript("20261210003000_MultipleJobPartsMovements","20261210004000_WarrantyClaimCancellation",MigrationsSqlGenerationOptions.Idempotent);
foreach(var marker in new[]{"CK_JobWarrantyClaims_StatusRange","Status BETWEEN 1 AND 5","Status<>3 AND Status<>5","ALTER TRIGGER dbo.ProtectClaimedWarrantyReturn","ALTER PROCEDURE dbo.RecordWarrantyClaim","@Action=5 AND @state IN(1,2)","Cancel the unworked repeat job first.","Warranty claim cancelled","dbo.TechnicianWorkSessions","dbo.JobPartsIssues","dbo.SalesInvoices","EXEC sys.sp_executesql @dropRangeSql"})
    if(!warrantyCancellationSql.Contains(marker,StringComparison.Ordinal))throw new Exception("Warranty cancellation contract missing "+marker);
if(new TechnicianPerformanceRow{WorkSeconds=5400}.Hours!=1.5m ||
    new TechnicianPerformanceRow{WorkSeconds=0}.Hours!=0m)
    throw new Exception("Technician performance recorded hours conversion failed.");
var technicianAccountSql=db.GetService<IMigrator>().GenerateScript("20261210004000_WarrantyClaimCancellation","20261210005000_TechnicianAccounts",MigrationsSqlGenerationOptions.Idempotent);
foreach(var marker in new[]{"ADD UserId int NULL","FK_Technicians_User","UX_Technicians_User","ALTER PROCEDURE dbo.RecordTechnicianWork","Technician can only record time on assigned jobs.","ALTER PROCEDURE dbo.UpdateJobEstimate","Technician can only update assigned service work.","Issue approved parts before technician completion.","UserId=@UserId AND Active=1"})
    if(!technicianAccountSql.Contains(marker,StringComparison.Ordinal))throw new Exception("Technician account contract missing "+marker);
if(Enumerable.Range(1,14).Where(TechnicianJobRow.AllowsAction).SequenceEqual(new[]{7,8,9,10})==false)
    throw new Exception("Technician workflow action scope failed.");
foreach(var module in Enumerable.Range(1,10).Where(JobServiceCheckRow.Supported))
{
 var components=ServiceCheckCatalog.Components(module);var fields=ServiceCheckCatalog.Fields(module);
 if(components.Count==0||fields.Count==0||components.Select(c=>c.Code).Distinct().Count()!=components.Count||fields.Select(f=>f.Key).Distinct().Count()!=fields.Count)
  throw new Exception("Incomplete specialized catalog "+module);
 foreach(var component in components)
  if(!ServiceCheckCatalog.TryReadings(new JobServiceCheckInput{Module=module,Component=component.Code},out _))throw new Exception("Invalid specialized component "+component.Code);
}
var specializedSql=db.GetService<IMigrator>().GenerateScript("20261210005000_TechnicianAccounts","20261210006000_SpecializedServiceChecks",MigrationsSqlGenerationOptions.Idempotent);
foreach(var marker in new[]{"RequireServiceChecks","DEFAULT(0)","DEFAULT(1)","CREATE TABLE dbo.JobServiceChecks","CREATE PROCEDURE dbo.RecordJobServiceCheck","Technician can only record assigned work.","Complete specialized service checks","Record before and after diagnostic scans.","ALTER PROCEDURE dbo.UpdateJobEstimate"})
    if(!specializedSql.Contains(marker,StringComparison.Ordinal))throw new Exception("Specialized service contract missing "+marker);
if(!Enumerable.Range(1,10).Where(JobServiceCheckRow.Supported).SequenceEqual(new[]{1,2,3,5,6,7,8,9}))throw new Exception("Specialized module scope.");
var bookingSql=db.GetService<IMigrator>().GenerateScript("20261210006000_SpecializedServiceChecks","20261210007000_ServiceBookings",MigrationsSqlGenerationOptions.Idempotent);
foreach(var marker in new[]{"CREATE TABLE dbo.ServiceBookings","UX_ServiceBookings_OpenSlot","CREATE PROCEDURE dbo.RecordServiceBooking","ALTER PROCEDURE dbo.SaveJobCard","@BookingVersion","Booking changed, converted, cancelled or disabled.","Booking converted"})
    if(!bookingSql.Contains(marker,StringComparison.Ordinal))throw new Exception("Booking contract missing "+marker);
var technicianCostSql=db.GetService<IMigrator>().GenerateScript("20261210007000_ServiceBookings","20261210008000_TechnicianHourlyCost",MigrationsSqlGenerationOptions.Idempotent);
foreach(var marker in new[]{"ALTER TABLE dbo.Technicians ADD HourlyCost","ALTER TABLE dbo.TechnicianWorkSessions ADD HourlyCost","ALTER PROCEDURE dbo.RecordTechnicianWork","StartedUtc,StartedBy,HourlyCost","SELECT @JobId,@tech,@now,@UserId,HourlyCost"})
    if(!technicianCostSql.Contains(marker,StringComparison.Ordinal))throw new Exception("Technician cost contract missing "+marker);
if(new TechnicianCostRow{KnownCost=1.234m,UnknownSessions=0}.Cost!=1.234m || new TechnicianCostRow{KnownCost=1.234m,UnknownSessions=1}.Cost!=null)
    throw new Exception("Unknown technician cost must not become zero or known.");
var maintenanceSql=db.GetService<IMigrator>().GenerateScript("20261210008000_TechnicianHourlyCost","20261210009000_MaintenancePlans",MigrationsSqlGenerationOptions.Idempotent);
foreach(var marker in new[]{"CREATE TABLE dbo.MaintenancePlans","CREATE PROCEDURE dbo.RecordMaintenancePlan","UX_MaintenancePlans_CompletedJob","Close the previous open maintenance plan","Enter a later delivered general service job","Maintenance completed"})
    if(!maintenanceSql.Contains(marker,StringComparison.Ordinal))throw new Exception("Maintenance contract missing "+marker);
var partWarrantyCommissionSql=db.GetService<IMigrator>().GenerateScript("20261210009000_MaintenancePlans","20261210010000_PartWarrantyCommission",MigrationsSqlGenerationOptions.Idempotent);
foreach(var marker in new[]{"CREATE TABLE dbo.PartWarrantyTerms","CREATE TRIGGER dbo.CapturePartWarranty","CREATE TRIGGER dbo.CaptureJobCommission","CREATE TABLE dbo.JobCommissionTerms"})
    if(!partWarrantyCommissionSql.Contains(marker,StringComparison.Ordinal))throw new Exception("Warranty/commission contract missing "+marker);
if(new JobMarginRow{Revenue=10m,PartsCost=3m,LabourCost=2m}.DirectMargin!=5m || new JobMarginRow{Revenue=10m,PartsCost=3m}.DirectMargin!=null)
    throw new Exception("Job margin must retain unknown cost.");
var partReplacementSql=db.GetService<IMigrator>().GenerateScript("20261210010000_PartWarrantyCommission","20261210011000_PartWarrantyReplacement",MigrationsSqlGenerationOptions.Idempotent);
foreach(var marker in new[]{"CREATE TABLE dbo.PartWarrantyClaims","CREATE PROCEDURE dbo.RecordPartWarrantyClaim","CREATE TRIGGER dbo.ProtectWarrantyStockReversal","CREATE TRIGGER dbo.ProtectPartWarrantySalesReturn","GarageERP:StockPosting","GarageERP:SalesDocuments","@Kind=3","@Kind=8","@OriginalId=@original","@Quantity>@sold","b.Quantity>=@qty","ReverseToken=@Token"})
    if(!partReplacementSql.Contains(marker,StringComparison.Ordinal))throw new Exception("Part replacement contract missing "+marker);
var commissionPaymentSql=db.GetService<IMigrator>().GenerateScript("20261210011000_PartWarrantyReplacement","20261210012000_CommissionPayments",MigrationsSqlGenerationOptions.Idempotent);
foreach(var marker in new[]{"CREATE TABLE dbo.CommissionApprovals","CREATE VIEW dbo.CommissionCandidates","CREATE PROCEDURE dbo.RecordCommissionApproval","ALTER PROCEDURE dbo.PostExpense","ProtectCommissionSalesReturn","Reverse commission from commission history.","Technician can only diagnose assigned active work.","ALTER PROCEDURE dbo.RecordJobDiagnostic"})
    if(!commissionPaymentSql.Contains(marker,StringComparison.Ordinal))throw new Exception("Commission payment contract missing "+marker);
// SQL Server 8124: commission basis must be local to the aggregate query, not an outer reference.
if(commissionPaymentSql.Contains("SUM(CONVERT(decimal(28,3),CASE c.Basis",StringComparison.Ordinal) ||
   !commissionPaymentSql.Contains("SUM(CONVERT(decimal(28,3),CASE terms.Basis",StringComparison.Ordinal) ||
   !commissionPaymentSql.Contains("JOIN dbo.JobCommissionTerms terms ON terms.InvoiceId=l.InvoiceId",StringComparison.Ordinal))
    throw new Exception("Commission aggregate references an outer basis or lost its local invoice terms join.");
var coreCustodySql=db.GetService<IMigrator>().GenerateScript("20261210012000_CommissionPayments","20261210013000_BatteryCoreCustody",MigrationsSqlGenerationOptions.Idempotent);
foreach(var marker in new[]{"CREATE TABLE dbo.BatteryCores","CREATE PROCEDURE dbo.RecordBatteryCore","CREATE TRIGGER dbo.BatteryCoreWarrantyReversal","UX_BatteryCores_HeldIdentity","Battery core already released or disposed"})
    if(!coreCustodySql.Contains(marker,StringComparison.Ordinal))throw new Exception("Battery custody contract missing "+marker);
var freeWarrantySql=db.GetService<IMigrator>().GenerateScript("20261210013000_BatteryCoreCustody","20261210014000_FreeWarrantyService",MigrationsSqlGenerationOptions.Idempotent);
foreach(var marker in new[]{"CREATE TABLE dbo.FreeWarrantyJobs","ALTER PROCEDURE dbo.RecordWarrantyClaim","CREATE TRIGGER dbo.ProtectFreeWarrantyEstimate","CREATE TRIGGER dbo.ProtectFreeWarrantyInvoice","CREATE PROCEDURE dbo.DeliverFreeWarrantyJob","No-charge warranty service delivered","NetAmount=0,TaxAmount=0"})
    if(!freeWarrantySql.Contains(marker,StringComparison.Ordinal))throw new Exception("Free warranty contract missing "+marker);
var optionalVehicleSql=db.GetService<IMigrator>().GenerateScript("20261210014000_FreeWarrantyService","20261210015000_OptionalJobVehicle",MigrationsSqlGenerationOptions.Idempotent);
foreach(var marker in new[]{"ALTER COLUMN VehicleId int NULL","CK_JobCards_VehicleFields","@vehicleEnabled","ALTER PROCEDURE dbo.SaveJobCard"})
    if(!optionalVehicleSql.Contains(marker,StringComparison.Ordinal))throw new Exception("Optional vehicle contract missing "+marker);
var vehicleOff=new BusinessSettings{Garage=true,JobCard=true,Customer=true,Vehicle=false};
Phase01Gate(vehicleOff,"JobCards",true);
Phase01Gate(vehicleOff,"Vehicles",false);
var deliveredReturnSql=db.GetService<IMigrator>().GenerateScript("20261210015000_OptionalJobVehicle","20261210016000_DeliveredPartReturns",MigrationsSqlGenerationOptions.Idempotent);
foreach(var marker in new[]{"CREATE TABLE dbo.DeliveredPartReturns","CREATE PROCEDURE dbo.RecordDeliveredPartReturn","@DeliveredReturnId","@restored+@Quantity>@creditQty","ProtectDeliveredPartHandover","ALTER PROCEDURE dbo.PostStockVoucherCore"})
 if(!deliveredReturnSql.Contains(marker,StringComparison.Ordinal))throw new Exception("Delivered return contract missing "+marker);
var attributionSql=db.GetService<IMigrator>().GenerateScript("20261210016000_DeliveredPartReturns","20261210017000_WorkshopExpenseAttribution",MigrationsSqlGenerationOptions.Idempotent);
foreach(var marker in new[]{"CREATE TABLE dbo.WorkshopExpenseAttributions","CREATE PROCEDURE dbo.RecordWorkshopExpenseAttribution","UX_WorkshopExpenseAttributions_Active","@GarageAmount>@amount","CommissionApprovals"})
 if(!attributionSql.Contains(marker,StringComparison.Ordinal))throw new Exception("Expense attribution contract missing "+marker);
var marginWithExpense=new JobMarginRow{Revenue=100m,PartsCost=20m,LabourCost=10m,ApprovedCommission=5m,WarrantyPartsCost=2m,WarrantyLabourCost=3m,AttributedExpense=4m};
if(marginWithExpense.NetAfterAttribution!=56m)throw new Exception("Wrong attributed job margin.");
var structuredSql=db.GetService<IMigrator>().GenerateScript("20261210017000_WorkshopExpenseAttribution","20261210018000_StructuredServiceChecks",MigrationsSqlGenerationOptions.Idempotent);
foreach(var marker in new[]{"CK_JobServiceChecks_Structured","RequireStructuredChecks","ALTER PROCEDURE dbo.RecordJobServiceCheck","Complete passing final tests for each checked service and component.","Record an after-scan for every diagnosed system."})
 if(!structuredSql.Contains(marker,StringComparison.Ordinal))throw new Exception("Structured check contract missing "+marker);
var acCheck=new JobServiceCheckInput{Module=5,Component="refill",Readings=new(){["gasGrams"]="450.250",["ventC"]="5.5"}};
if(!ServiceCheckCatalog.TryReadings(acCheck,out _) || ServiceCheckCatalog.TryReadings(new JobServiceCheckInput{Module=5,Component="alignment"},out _)
 || ServiceCheckCatalog.TryReadings(new JobServiceCheckInput{Module=5,Component="refill",Readings=new(){["gasGrams"]="-1"}},out _))
 throw new Exception("Specialized measurement validation failed.");
var notifySql=db.GetService<IMigrator>().GenerateScript("20261210018000_StructuredServiceChecks","20261210019000_NotificationQueue",MigrationsSqlGenerationOptions.Idempotent);
foreach(var marker in new[]{"NotificationConsents","UX_NotificationQueue_Event","CREATE OR ALTER VIEW dbo.NotificationRecipients","CREATE OR ALTER PROCEDURE dbo.EnqueueNotifications","CREATE OR ALTER PROCEDURE dbo.ClaimNotification","CREATE OR ALTER PROCEDURE dbo.FinishNotification","e.EventUtc>=e.EnabledUtc"})
 if(!notifySql.Contains(marker,StringComparison.Ordinal))throw new Exception("Notification contract missing "+marker);
if(NotificationGateway.Recipient(1,"12345678")!="+96512345678"||NotificationGateway.Recipient(2,"123")!=null||NotificationGateway.Recipient(3,"bad email")!=null)
 throw new Exception("Notification recipient validation failed.");
var notifyKey=Guid.Parse("a0154b62-4b9d-4a7a-845c-f645b2a974ff");
var notifyRow=new NotificationDelivery{Channel=1,Kind=4,Arabic=true,Recipient="12345678",Reference="JOB-TEST",RequestKey=notifyKey};
var fakeOptions=new NotificationGatewayOptions(new Uri("https://example.invalid/notifications"),"offline-test-token");
foreach(var c in new[]{(Code:200,Reference:"test-ref",Expected:2),(Code:429,Reference:"",Expected:0),(Code:400,Reference:"",Expected:3),(Code:200,Reference:"",Expected:3),(Code:503,Reference:"",Expected:0)})
{
 using var handler=new OfflineNotificationHandler(c.Code,c.Reference,notifyKey);
 using var client=new System.Net.Http.HttpClient(handler);
 var result=NotificationGateway.SendAsync(client,fakeOptions,notifyRow,CancellationToken.None).GetAwaiter().GetResult();
 if(result.Status!=c.Expected||!handler.Checked||(c.Expected==2&&result.ProviderReference!="test-ref"))
    throw new Exception("Notification mock gateway contract failed.");
}
var mobileChargesSql=db.GetService<IMigrator>().GenerateScript("20261210019000_NotificationQueue","20261210020000_MobileChargeClassification",MigrationsSqlGenerationOptions.Idempotent);
foreach(var marker in new[]{"CREATE TABLE dbo.MobileServiceChargeTypes","CREATE TABLE dbo.JobMobileChargeTypes","CREATE OR ALTER TRIGGER dbo.CaptureMobileChargeType","COALESCE(t.ChargeType,0)"})
 if(!mobileChargesSql.Contains(marker,StringComparison.Ordinal))throw new Exception("Mobile charge contract missing "+marker);
var dependentOff=new BusinessSettings{Garage=false,SpareParts=false,Vehicle=false,Customer=false,Sales=false,Inventory=false,JobCard=true,GeneralService=true,VehicleInspection=true,ServiceHistory=true,TechnicianAssignment=true,PhotoUpload=true,NegativeStock=true,AutoDeductParts=true,BarcodeScanning=true,CreditSales=true,SplitPayment=true,Warranty=true};
dependentOff.NormalizeFeatureDependencies();
if(dependentOff.GeneralService||dependentOff.VehicleInspection||dependentOff.ServiceHistory||dependentOff.TechnicianAssignment||dependentOff.PhotoUpload||dependentOff.NegativeStock||dependentOff.AutoDeductParts||dependentOff.BarcodeScanning||dependentOff.CreditSales||dependentOff.SplitPayment||dependentOff.Warranty)
 throw new Exception("Dependent feature normalization failed.");
var garageOnlyFeatures=new BusinessSettings{Garage=true,SpareParts=false,Customer=true,Vehicle=false,JobCard=true,Sales=true,Mechanical=true,TechnicianAssignment=true,PhotoUpload=true,SplitPayment=true,Warranty=true,VehicleInspection=true,ServiceHistory=true,AutoDeductParts=true};
garageOnlyFeatures.NormalizeFeatureDependencies();
if(!garageOnlyFeatures.Mechanical||!garageOnlyFeatures.TechnicianAssignment||!garageOnlyFeatures.PhotoUpload||!garageOnlyFeatures.SplitPayment||!garageOnlyFeatures.Warranty||garageOnlyFeatures.VehicleInspection||garageOnlyFeatures.ServiceHistory||garageOnlyFeatures.AutoDeductParts)
 throw new Exception("Garage-only feature normalization failed.");
var supplementSql=db.GetService<IMigrator>().GenerateScript("20261210020000_MobileChargeClassification","20261210021000_SupplementalWorkshopJobs",MigrationsSqlGenerationOptions.Idempotent);
foreach(var marker in new[]{"CREATE TABLE dbo.JobSupplementLinks","ALTER PROCEDURE dbo.SaveJobCard","@OriginalJobId","@ReturnLineId","Supplemental job created","ProtectSupplementSourceDelivery","j.Status<>12"})
 if(!supplementSql.Contains(marker,StringComparison.Ordinal))throw new Exception("Supplemental job contract missing "+marker);
var intakeSql=db.GetService<IMigrator>().GenerateScript("20261210021000_SupplementalWorkshopJobs","20261210022000_JobIntakePlanning",MigrationsSqlGenerationOptions.Idempotent);
foreach(var marker in new[]{"CREATE TABLE dbo.JobRequestedServices","ComplaintRequired","CompletionTimeEnabled","ExpectedCompletionUtc","ALTER PROCEDURE dbo.SaveJobCard","Requested service disabled or inactive."})
 if(!intakeSql.Contains(marker,StringComparison.Ordinal))throw new Exception("Job intake contract missing "+marker);
var receiptSql=db.GetService<IMigrator>().GenerateScript("20261210022000_JobIntakePlanning","20261210023000_NotificationDeliveryReceipts",MigrationsSqlGenerationOptions.Idempotent);
foreach(var marker in new[]{"DeliveryStatus int NULL","CK_NotificationQueue_DeliveryStatus","IX_NotificationQueue_DeliveryPoll"})
 if(!receiptSql.Contains(marker,StringComparison.Ordinal))throw new Exception("Notification receipt contract missing "+marker);
if(NotificationGateway.ParseDeliveryStatus("delivered")!=1||NotificationGateway.ParseDeliveryStatus("undeliverable")!=2||NotificationGateway.ParseDeliveryStatus("pending")!=0||NotificationGateway.ParseDeliveryStatus("accepted")!=null)
 throw new Exception("Provider acceptance must not be interpreted as delivery.");
Console.WriteLine("PASS: 83 migrations including numeric master codes, company logo paths, job intake, notification delivery receipts and previous contracts; no SQL connection or external messaging.");

sealed class OfflineNotificationHandler(int code,string reference,Guid key):System.Net.Http.HttpMessageHandler
{
 public bool Checked{get;private set;}
 protected override async Task<System.Net.Http.HttpResponseMessage> SendAsync(System.Net.Http.HttpRequestMessage request,CancellationToken ct)
 {
  if(request.Method!=System.Net.Http.HttpMethod.Post||request.RequestUri?.Host!="example.invalid"||
   request.Headers.Authorization?.Scheme!="Bearer"||request.Headers.Authorization?.Parameter!="offline-test-token"||
   !request.Headers.TryGetValues("Idempotency-Key",out var keys)||keys.Single()!=key.ToString("D"))
   throw new Exception("Notification mock request headers.");
  using var doc=System.Text.Json.JsonDocument.Parse(await request.Content!.ReadAsStringAsync(ct));
  var root=doc.RootElement;
  if(root.GetProperty("recipient").GetString()!="+96512345678"||root.GetProperty("templateKey").GetString()!="garage-event-4"||
   root.GetProperty("language").GetString()!="ar"||root.GetProperty("reference").GetString()!="JOB-TEST")
   throw new Exception("Notification mock request body.");
  Checked=true;
  var response=new System.Net.Http.HttpResponseMessage((System.Net.HttpStatusCode)code);
  if(reference.Length>0)response.Headers.Add("X-Message-Id",reference);
  return response;
 }
}

sealed class OfflineRoleManager(IServiceProvider services) : UserManager<AppUser>(
    services.GetRequiredService<IUserStore<AppUser>>(),
    services.GetRequiredService<IOptions<IdentityOptions>>(),
    services.GetRequiredService<IPasswordHasher<AppUser>>(),
    services.GetServices<IUserValidator<AppUser>>(),
    services.GetServices<IPasswordValidator<AppUser>>(),
    services.GetRequiredService<ILookupNormalizer>(),
    services.GetRequiredService<IdentityErrorDescriber>(),
    services,
    services.GetRequiredService<Microsoft.Extensions.Logging.ILogger<UserManager<AppUser>>>())
{
    public override Task<IList<string>> GetRolesAsync(AppUser user) => Task.FromResult<IList<string>>(new List<string>{"Cashier"});
    public override Task<IList<Claim>> GetClaimsAsync(AppUser user) => throw new Exception("Per-user claims must never be queried.");
}
'@ | Set-Content (Join-Path $temp 'Program.cs')
& dotnet run --project (Join-Path $temp 'Contract.csproj') -c Release
if($LASTEXITCODE -ne 0){throw "Database model contract failed"}
