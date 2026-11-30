using SkiaSharp;

namespace QuizApp.Api.Services;

public sealed record OptimizedImageResult(string ImageUrl, string FileName, int Width, int Height, long SizeBytes);

/// <summary>
/// Auto-Image Optimizer untuk iPad 1 (iOS 5.1.1) menggunakan SkiaSharp (MIT):
/// Mengonversi gambar .jpg/.png/.webp ke .jpg baseline lebar maksimal 600px agar ringan di RAM 256 MB.
/// </summary>
public sealed class ImageService
{
    public const int MaxWidth = 600;
    public const long MaxUploadBytes = 10 * 1024 * 1024; // 10 MB

    private static readonly HashSet<string> AllowedExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".jpg", ".jpeg", ".png", ".webp", ".gif", ".bmp"
    };

    public string UploadsDir { get; }

    public ImageService(string uploadsDir)
    {
        UploadsDir = uploadsDir;
        Directory.CreateDirectory(uploadsDir);
    }

    public static bool IsAllowedImageExtension(string fileName)
        => AllowedExtensions.Contains(Path.GetExtension(fileName));

    public OptimizedImageResult OptimizeAndSave(Stream inputStream, string? originalFileName = null)
    {
        if (!string.IsNullOrEmpty(originalFileName) && !IsAllowedImageExtension(originalFileName))
            throw new InvalidOperationException("Format gambar tidak didukung. Gunakan .jpg, .png, atau .webp.");

        using var ms = new MemoryStream();
        inputStream.CopyTo(ms);
        return OptimizeAndSaveBytes(ms.ToArray(), originalFileName);
    }

    public OptimizedImageResult OptimizeAndSaveBytes(byte[] bytes, string? originalFileName = null)
    {
        if (!string.IsNullOrEmpty(originalFileName) && !IsAllowedImageExtension(originalFileName))
            throw new InvalidOperationException("Format gambar tidak didukung. Gunakan .jpg, .png, atau .webp.");

        using var original = SKBitmap.Decode(bytes)
                             ?? throw new InvalidOperationException("File gambar tidak dapat dibaca.");

        var targetWidth = original.Width;
        var targetHeight = original.Height;
        if (targetWidth > MaxWidth)
        {
            targetHeight = (int)Math.Round(original.Height * ((double)MaxWidth / original.Width));
            targetWidth = MaxWidth;
        }

        using var resized = targetWidth != original.Width
            ? original.Resize(new SKImageInfo(targetWidth, targetHeight), SKSamplingOptions.Default)
            : original;

        if (resized == null)
            throw new InvalidOperationException("Gagal mengubah ukuran gambar.");

        using var image = SKImage.FromBitmap(resized);
        using var data = image.Encode(SKEncodedImageFormat.Jpeg, 80);

        var fileName = $"{Guid.NewGuid():N}.jpg";
        var fullPath = Path.Combine(UploadsDir, fileName);
        using (var fs = File.OpenWrite(fullPath))
        {
            data.SaveTo(fs);
        }

        var fileInfo = new FileInfo(fullPath);
        return new OptimizedImageResult(
            ImageUrl: $"/uploads/{fileName}",
            FileName: fileName,
            Width: targetWidth,
            Height: targetHeight,
            SizeBytes: fileInfo.Length);
    }
}
