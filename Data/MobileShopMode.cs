using Garage_spare_parts.Models;

namespace Garage_spare_parts.Data;

// The inherited SpareParts bit is the retail engine switch; do not rename database columns.
public static class MobileShopMode
{
    public static void Apply(BusinessSettings s)
    {
        s.SpareParts=true;
        s.Garage=s.Vehicle=s.JobCard=false;
        s.GeneralService=s.Mechanical=s.Electrical=s.ComputerDiagnosis=s.AirConditioning=
            s.TyreWheel=s.Battery=s.BodyPaint=s.WashDetailing=s.MobileGarage=false;
        s.VehicleInspection=s.CustomerApproval=s.TechnicianAssignment=s.ServiceHistory=
            s.PhotoUpload=s.AutoDeductParts=s.CompletionTimeEnabled=false;
        s.NormalizeFeatureDependencies();
    }
    public static bool AutomotiveModule(string module)=>module is
        "Lookup.VehicleMake" or "Lookup.VehicleModel" or "Vehicles" or "Technicians" or "GarageServices" or "JobCards";
    public static bool LegacyBatteryInput(SaleInput input)=>input.OldBatteryReceived ||
        input.OldBatteryProductId.HasValue || input.OldBatteryBrandId.HasValue || input.OldBatteryUnitRate.HasValue ||
        !string.IsNullOrWhiteSpace(input.OldBatteryBrandName) || !string.IsNullOrWhiteSpace(input.OldBatteryModel) ||
        input.OldBatteryCapacityAh.HasValue || input.OldBatteryCredit!=0 ||
        input.Lines.Any(l=>!string.IsNullOrWhiteSpace(l.BatterySerial)||l.InstallationDate.HasValue||l.WarrantyMonths.HasValue||l.ExtraUnits.Count!=0);
}
