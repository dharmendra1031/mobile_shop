using System.ComponentModel.DataAnnotations;

namespace Garage_spare_parts.Models;

public class BusinessSettings
{
    public int Id { get; set; } = 1;
    [Display(Name = "Retail products")] public bool SpareParts { get; set; } = true;
    [Display(Name = "Garage / Workshop")] public bool Garage { get; set; }
    [Display(Name = "Inventory")] public bool Inventory { get; set; } = true;
    [Display(Name = "Negative stock")] public bool NegativeStock { get; set; }
    [Display(Name = "Purchase")] public bool Purchase { get; set; } = true;
    [Display(Name = "Sales / POS")] public bool Sales { get; set; } = true;
    [Display(Name = "Customer")] public bool Customer { get; set; } = true;
    [Display(Name = "Vehicle")] public bool Vehicle { get; set; }
    [Display(Name = "Accounting")] public bool Accounting { get; set; }
    [Display(Name = "Reports")] public bool Reports { get; set; } = true;
    [Display(Name = "WhatsApp / SMS")] public bool Notifications { get; set; }
    [Display(Name = "General Car Service")] public bool GeneralService { get; set; }
    [Display(Name = "Mechanical")] public bool Mechanical { get; set; }
    [Display(Name = "Electrical")] public bool Electrical { get; set; }
    [Display(Name = "Computer Diagnosis")] public bool ComputerDiagnosis { get; set; }
    [Display(Name = "AC / Air Conditioning")] public bool AirConditioning { get; set; }
    [Display(Name = "Tyre / Wheel")] public bool TyreWheel { get; set; }
    [Display(Name = "Battery")] public bool Battery { get; set; }
    [Display(Name = "Body & Paint")] public bool BodyPaint { get; set; }
    [Display(Name = "Car Wash & Detailing")] public bool WashDetailing { get; set; }
    [Display(Name = "Emergency / Mobile Garage")] public bool MobileGarage { get; set; }
    [Display(Name = "Job Card")] public bool JobCard { get; set; }
    [Display(Name = "Vehicle inspection")] public bool VehicleInspection { get; set; }
    [Display(Name = "Estimate / quotation")] public bool EstimateQuotation { get; set; }
    [Display(Name = "Customer approval")] public bool CustomerApproval { get; set; }
    [Display(Name = "Technician assignment")] public bool TechnicianAssignment { get; set; }
    [Display(Name = "Service history")] public bool ServiceHistory { get; set; }
    [Display(Name = "Photo upload")] public bool PhotoUpload { get; set; }
    [Display(Name = "Warranty")] public bool Warranty { get; set; }
    [Display(Name = "Auto create product subcategory")] public bool AutoCreateProductSubcategory { get; set; }
    [Display(Name = "Barcode scanning")] public bool BarcodeScanning { get; set; }
    [Display(Name = "Auto deduct parts")] public bool AutoDeductParts { get; set; }
    [Display(Name = "Credit sales")] public bool CreditSales { get; set; }
    [Display(Name = "Split payment")] public bool SplitPayment { get; set; }
    [Display(Name = "VAT")] public bool Vat { get; set; }
    public bool ComplaintRequired {get;set;}=true;
    public bool CompletionTimeEnabled {get;set;}
    [Timestamp] public byte[]? RowVersion { get; set; }

    // Normalize only dependent feature preferences. Major modules retain their independent switches.
    public void NormalizeFeatureDependencies()
    {
        if(!Garage)
        {
            GeneralService=Mechanical=Electrical=ComputerDiagnosis=AirConditioning=TyreWheel=Battery=BodyPaint=WashDetailing=MobileGarage=false;
        }
        if(!Vehicle || !Garage || !JobCard || !Customer){VehicleInspection=false;ServiceHistory=false;}
        if(!Garage || !JobCard || !Customer){TechnicianAssignment=false;PhotoUpload=false;}
        if(!SpareParts || !Inventory){NegativeStock=false;AutoDeductParts=false;}
        if(!Garage || !JobCard || !Customer)AutoDeductParts=false;
        if(!SpareParts)AutoCreateProductSubcategory=false;
        if(!SpareParts || !Sales)BarcodeScanning=false;
        if(!Sales || (!SpareParts&&!Garage)){CreditSales=false;SplitPayment=false;Warranty=false;}
        if(!Customer)CreditSales=false;
    }

    public GarageServiceModule[] EnabledServices() => !Garage ? [] : new (GarageServiceModule Module, bool Enabled)[]
    {
        (GarageServiceModule.GeneralService, GeneralService),
        (GarageServiceModule.Mechanical, Mechanical),
        (GarageServiceModule.Electrical, Electrical),
        (GarageServiceModule.ComputerDiagnosis, ComputerDiagnosis),
        (GarageServiceModule.AirConditioning, AirConditioning),
        (GarageServiceModule.TyreWheel, TyreWheel),
        (GarageServiceModule.Battery, Battery),
        (GarageServiceModule.BodyPaint, BodyPaint),
        (GarageServiceModule.WashDetailing, WashDetailing),
        (GarageServiceModule.MobileGarage, MobileGarage),
    }.Where(x => x.Enabled).Select(x => x.Module).ToArray();
}

public class ModuleChange
{
    public long Id { get; set; }
    [StringLength(40)] public string Module { get; set; } = "";
    public bool OldValue { get; set; }
    public bool NewValue { get; set; }
    public int? UserId { get; set; }
    public DateTime ChangedUtc { get; set; }
}
