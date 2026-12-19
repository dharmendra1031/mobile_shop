using Garage_spare_parts.Models;
using Microsoft.EntityFrameworkCore;

namespace Garage_spare_parts.Data;

public sealed record BrandDetails(string ProductName, string CompanyName, bool HasLogo, string Mode, string Description);

public sealed class Branding(AppDbContext db, IConfiguration config)
{
    private Task<BrandDetails>? _current;

    public Task<BrandDetails> GetAsync(CancellationToken ct = default) => _current ??= LoadAsync(ct);

    private async Task<BrandDetails> LoadAsync(CancellationToken ct)
    {
        var arabic = UiText.Arabic;
        var company = await db.Companies.AsNoTracking().Where(x => x.Id == 1)
            .Select(x => new { x.Name, x.ArabicName, HasLogo = x.LogoPath != null || x.LogoPng != null }).SingleOrDefaultAsync(ct);
        var settings = await db.BusinessSettings.AsNoTracking().Where(x => x.Id == 1)
            .Select(x => new { x.Garage, x.SpareParts }).SingleOrDefaultAsync(ct);
        var name = config[arabic ? "Branding:ProductNameAr" : "Branding:ProductName"];
        if (string.IsNullOrWhiteSpace(name)) name = UiText.Get("Automotive ERP");
        var companyName = arabic && !string.IsNullOrWhiteSpace(company?.ArabicName)
            ? company.ArabicName : company?.Name;
        var mode = (settings?.Garage == true, settings?.SpareParts == true) switch
        {
            (true, true) => ("Combined operations", "Workshop and auto spare parts management."),
            (true, false) => ("Workshop operations", "Vehicle and workshop service management."),
            (false, true) => ("Spare parts operations", "Auto spare parts and counter business management."),
            _ => ("Business setup", "Configure your business workspace.")
        };
        return new(name, string.IsNullOrWhiteSpace(companyName) ? name : companyName,
            company?.HasLogo == true, UiText.Get(mode.Item1), UiText.Get(mode.Item2));
    }
}
