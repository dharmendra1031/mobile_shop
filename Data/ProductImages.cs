using SkiaSharp;

namespace Garage_spare_parts.Data;

internal static class ProductImages
{
    public const int MaxUploadBytes = 8 * 1024 * 1024;
    public const int MaxSide = 1200;
    private const string PublicPrefix = "/images/products/";

    public static byte[]? EncodeWebP(byte[] bytes)
    {
        if (bytes.Length is 0 or > MaxUploadBytes) return null;
        using var input = SKData.CreateCopy(bytes);
        using var codec = SKCodec.Create(input);
        if (codec == null || codec.EncodedFormat is not (SKEncodedImageFormat.Jpeg or SKEncodedImageFormat.Png
            or SKEncodedImageFormat.Webp or SKEncodedImageFormat.Gif or SKEncodedImageFormat.Bmp))
            return null;

        var width = codec.Info.Width;
        var height = codec.Info.Height;
        if (width is < 1 or > 10000 || height is < 1 or > 10000 || (long)width * height > 40000000) return null;

        var info = new SKImageInfo(width, height, SKColorType.Rgba8888, SKAlphaType.Premul);
        using var decoded = new SKBitmap(info);
        if (codec.GetPixels(info, decoded.GetPixels()) != SKCodecResult.Success) return null;

        var origin = (int)codec.EncodedOrigin;
        var swap = origin is >= 5 and <= 8;
        var scale = Math.Min(1f, (float)MaxSide / Math.Max(width, height));
        var outWidth = Math.Max(1, (int)Math.Round((swap ? height : width) * scale));
        var outHeight = Math.Max(1, (int)Math.Round((swap ? width : height) * scale));
        using var output = new SKBitmap(new SKImageInfo(outWidth, outHeight, SKColorType.Rgba8888, SKAlphaType.Premul));
        using (var canvas = new SKCanvas(output))
        {
            canvas.Clear(SKColors.Transparent);
            canvas.Scale((float)outWidth / (swap ? height : width), (float)outHeight / (swap ? width : height));
            var matrix = origin switch
            {
                2 => Matrix(-1, 0, width, 0, 1, 0),
                3 => Matrix(-1, 0, width, 0, -1, height),
                4 => Matrix(1, 0, 0, 0, -1, height),
                5 => Matrix(0, 1, 0, 1, 0, 0),
                6 => Matrix(0, -1, height, 1, 0, 0),
                7 => Matrix(0, -1, height, -1, 0, width),
                8 => Matrix(0, 1, 0, -1, 0, width),
                _ => SKMatrix.Identity
            };
            canvas.Concat(matrix);
            using var image = SKImage.FromBitmap(decoded);
            canvas.DrawImage(image, new SKRect(0, 0, width, height), new SKSamplingOptions(SKCubicResampler.Mitchell));
        }

        using var normalized = SKImage.FromBitmap(output);
        using var webp = normalized.Encode(SKEncodedImageFormat.Webp, 78);
        return webp?.ToArray();
    }

    private static SKMatrix Matrix(float sx, float kx, float tx, float ky, float sy, float ty) =>
        new(sx, kx, tx, ky, sy, ty, 0, 0, 1);

    public static string? Resolve(string webRoot, int productId, string? savedUrl)
    {
        if (string.IsNullOrWhiteSpace(webRoot) || productId < 1) return null;
        if (IsManaged(savedUrl) && File.Exists(Physical(webRoot, savedUrl!))) return "~" + savedUrl;
        var legacy = PublicPrefix + productId.ToString(System.Globalization.CultureInfo.InvariantCulture) + ".webp";
        return File.Exists(Physical(webRoot, legacy)) ? "~" + legacy : null;
    }

    public static async Task<string> SaveAsync(string webRoot, byte[] bytes, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(webRoot)) throw new IOException("Web root is unavailable.");
        var url = PublicPrefix + Guid.NewGuid().ToString("N") + ".webp";
        var file = Physical(webRoot, url);
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        var temp = file + ".tmp";
        try
        {
            await File.WriteAllBytesAsync(temp, bytes, ct);
            File.Move(temp, file);
            return url;
        }
        finally
        {
            Delete(temp);
        }
    }

    public static void DiscardUncommitted(string webRoot, string? url)
    {
        if (IsManaged(url)) Delete(Physical(webRoot, url!));
    }

    private static bool IsManaged(string? url) =>
        url != null && url.Length == PublicPrefix.Length + 37 && url.StartsWith(PublicPrefix, StringComparison.Ordinal) &&
        url.EndsWith(".webp", StringComparison.Ordinal) && Guid.TryParseExact(url.AsSpan(PublicPrefix.Length, 32), "N", out _);

    private static string Physical(string webRoot, string url) =>
        Path.Combine(webRoot, "images", "products", url[PublicPrefix.Length..]);

    private static void Delete(string path)
    {
        try { File.Delete(path); }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }
}
