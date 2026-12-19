using Garage_spare_parts.Models;

namespace Garage_spare_parts.Data;

// The stored value is a relative application path, never a client-provided filename.
public static class CompanyLogoFiles
{
    private const string Prefix = "App_Data/CompanyLogos/";
    private static string _root = AppContext.BaseDirectory;
    public static void Configure(string contentRoot) => _root = contentRoot;

    private static string? Resolve(string? relative)
    {
        if (relative is null || !relative.StartsWith(Prefix, StringComparison.Ordinal)) return null;
        var name = relative[Prefix.Length..];
        if (!name.EndsWith(".png", StringComparison.Ordinal) ||
            !Guid.TryParseExact(name[..^4], "N", out _)) return null;
        return Path.Combine(_root, "App_Data", "CompanyLogos", name);
    }

    public static byte[]? Read(CompanyProfile? company)
    {
        if (company is null) return null;
        var path = Resolve(company.LogoPath);
        if (path is null) return company.LogoPng;
        try
        {
            using var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
            if (file.Length is <= 0 or > 262144) return company.LogoPng;
            var bytes = new byte[(int)file.Length];
            file.ReadExactly(bytes);
            return Controllers.CompanyController.ValidPng(bytes) ? bytes : company.LogoPng;
        }
        catch (IOException) { return company.LogoPng; }
        catch (UnauthorizedAccessException) { return company.LogoPng; }
    }

    internal static void DiscardUncommitted(string? relative)
    {
        var path = Resolve(relative);
        if (path is null) return;
        try { File.Delete(path); } catch (IOException) { } catch (UnauthorizedAccessException) { }
    }

    public static async Task<string> SaveAsync(byte[] bytes, CancellationToken ct)
    {
        if (!Controllers.CompanyController.ValidPng(bytes)) throw new InvalidDataException("Invalid company logo.");
        var relative = Prefix + Guid.NewGuid().ToString("N") + ".png";
        var path = Resolve(relative)!;
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var created = false;
        try
        {
            await using var file = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None);
            created = true;
            await file.WriteAsync(bytes, ct);
            await file.FlushAsync(ct);
        }
        catch
        {
            // The DB has not been updated yet.
            if (created) DiscardUncommitted(relative);
            throw;
        }
        return relative;
    }
}
