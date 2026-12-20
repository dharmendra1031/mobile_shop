using System.Security.Cryptography;

namespace Garage_spare_parts.Models;

public static class BarcodeNumbers
{
    public static string GenerateForProduct(Product product)
    {
        // Match the preview: optional brand/subcategory use 00, keeping both formats numeric.
        var prefix = FormattableString.Invariant($"{product.CategoryId % 100:D2}{(product.SubcategoryId ?? 0) % 100:D2}{(product.BrandId ?? 0) % 100:D2}");
        if (product.BarcodeFormat == BarcodeFormat.Code128)
            return prefix + RandomNumberGenerator.GetInt32(100000000).ToString("D8");
        var digits = "20" + prefix + RandomNumberGenerator.GetInt32(10000).ToString("D4");
        return digits + CheckDigit(digits);
    }

    public static string Generate(BarcodeFormat format)
    {
        if (format == BarcodeFormat.Code128)
            return FormattableString.Invariant($"{RandomNumberGenerator.GetInt32(1000000):D6}{RandomNumberGenerator.GetInt32(1000000):D6}");
        var digits = "20" + RandomNumberGenerator.GetInt32(100000).ToString("D5") + RandomNumberGenerator.GetInt32(100000).ToString("D5");
        return digits + CheckDigit(digits);
    }

    public static bool Valid(string value, BarcodeFormat format) => format switch
    {
        BarcodeFormat.Code128 => value.Length is > 0 and <= 64 && value.All(x => x is >= ' ' and <= '~'),
        BarcodeFormat.Ean13 => value.Length == 13 && value.All(char.IsAsciiDigit) && value[12] - '0' == CheckDigit(value[..12]),
        _ => false
    };

    // Quiet zones included; the renderer uses Code128 C for even-length numeric values, otherwise B.
    public static int ModuleCount(string value, BarcodeFormat format) =>
        format == BarcodeFormat.Ean13 ? 117 :
        ((value.Length % 2 == 0 && value.All(char.IsAsciiDigit) ? value.Length / 2 : value.Length) + 2) * 11 + 33;

    private static int CheckDigit(string digits) =>
        (10 - digits.Select((x, i) => (x - '0') * (i % 2 == 0 ? 1 : 3)).Sum() % 10) % 10;
}
