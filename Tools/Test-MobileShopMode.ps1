# Application policy fixture, no connection or data writes.
$ErrorActionPreference='Stop'
$root=Split-Path $PSScriptRoot -Parent
$temp=Join-Path ([IO.Path]::GetTempPath()) ('MobilePolicy_'+[Guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $temp | Out-Null
$project=[System.Security.SecurityElement]::Escape((Join-Path $root 'Garage_spare_parts.csproj'))
@"
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup><OutputType>Exe</OutputType><TargetFramework>net8.0</TargetFramework><ImplicitUsings>enable</ImplicitUsings><Nullable>enable</Nullable></PropertyGroup>
  <ItemGroup><ProjectReference Include="$project" /></ItemGroup>
</Project>
"@ | Set-Content (Join-Path $temp 'MobilePolicy.csproj') -Encoding UTF8
@'
using Garage_spare_parts.Data;
using Garage_spare_parts.Models;
void Check(bool ok,string message){if(!ok)throw new Exception(message);Console.WriteLine("PASS "+message);}
var s=new BusinessSettings{SpareParts=false,Garage=true,Vehicle=true,JobCard=true,TechnicianAssignment=true,Battery=true,Mechanical=true,VehicleInspection=true,AutoDeductParts=true,Sales=true,Purchase=true,Inventory=true,Customer=true,Accounting=true,Reports=true,BarcodeScanning=true,EstimateQuotation=true,CreditSales=true,SplitPayment=true,Warranty=true};
MobileShopMode.Apply(s);
Check(s.SpareParts&&!s.Garage&&!s.Vehicle&&!s.JobCard&&!s.Battery&&!s.Mechanical&&!s.TechnicianAssignment&&!s.VehicleInspection&&!s.AutoDeductParts,"Legacy automotive features disabled; retail engine stays on");
foreach(var module in new[]{"Products","Sales","Purchase","Inventory","CustomerAccounts","SupplierAccounts","CashBook","Reports","SalesQuotations"})
    Check(PermissionCatalog.Enabled(module,s),"Retail module available: "+module);
foreach(var module in new[]{"Vehicles","Lookup.VehicleMake","Lookup.VehicleModel","Technicians","GarageServices","JobCards"})
    Check(MobileShopMode.AutomotiveModule(module)&&!PermissionCatalog.Enabled(module,s),"Automotive module unavailable: "+module);
Check(s.CreditSales&&s.SplitPayment&&s.BarcodeScanning&&s.Warranty,"Existing retail features preserved");
var sale=new SaleInput{Lines=new(){new SaleLineInput{ProductId=1,Quantity=2,Rate=20m}}};
Check(!MobileShopMode.LegacyBatteryInput(sale),"Normal retail sale not blocked");
sale.OldBatteryReceived=true;
Check(MobileShopMode.LegacyBatteryInput(sale),"Forged old battery exchange blocked");
sale.OldBatteryReceived=false;
sale.Lines[0].BatterySerial="LEGACY";
Check(MobileShopMode.LegacyBatteryInput(sale),"Forged legacy battery serial blocked");
var view=File.ReadAllText(Path.Combine(args[0],"Views","Sales","Create.cshtml"));
var line=File.ReadAllText(Path.Combine(args[0],"Views","Sales","_SaleLine.cshtml"));
Check(view.Contains("data-mobile-shop=\"true\"")&&!view.Contains("id=\"pos-exchange-panel\"")&&!view.Contains("saved-battery-dialog")&&!line.Contains("data-battery-line"),"Rendered POS markup has no battery controls");
var settings=File.ReadAllText(Path.Combine(args[0],"Views","Settings","Modules.cshtml"));
Check(!settings.Contains("asp-for=\"Garage\"")&&!settings.Contains("asp-for=\"Vehicle\"")&&!settings.Contains("asp-for=\"Battery\""),"Settings does not expose automotive toggles");
Check(File.ReadAllText(Path.Combine(args[0],"Controllers","SettingsController.cs")).Contains("MobileShopMode.Apply(input)")&&File.ReadAllText(Path.Combine(args[0],"Controllers","SalesController.cs")).Contains("MobileShopMode.LegacyBatteryInput(input)"),"Server enforces policies beyond markup");
'@ | Set-Content (Join-Path $temp 'Program.cs') -Encoding UTF8
try {
    & dotnet run --project (Join-Path $temp 'MobilePolicy.csproj') -c Release -- $root
    if($LASTEXITCODE -ne 0){throw "Mobile Shop policy tests failed."}
} finally {Remove-Item -LiteralPath $temp -Recurse -Force -ErrorAction SilentlyContinue}
