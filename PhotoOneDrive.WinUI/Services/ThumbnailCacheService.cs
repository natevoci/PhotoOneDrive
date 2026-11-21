using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Windows.Media.Imaging;

namespace PhotoOneDrive.WinUI.Services;

public static class ThumbnailCacheService
{
    private static readonly object Gate = new();

    public static string? GetOrCreateThumbnailPath(string sourcePath, int maxPixels = 320)
    {
        if (string.IsNullOrWhiteSpace(sourcePath) || !File.Exists(sourcePath))
        {
            return null;
        }

        var sourceInfo = new FileInfo(sourcePath);
        var cacheDirectory = BuildCacheDirectory();
        var key = $"{sourceInfo.FullName}|{sourceInfo.Length}|{sourceInfo.LastWriteTimeUtc.Ticks}|{maxPixels}";
        var fileName = $"{ComputeSha256(key)}.jpg";
        var cachedPath = Path.Combine(cacheDirectory, fileName);

        if (File.Exists(cachedPath))
        {
            return cachedPath;
        }

        lock (Gate)
        {
            if (File.Exists(cachedPath))
            {
                return cachedPath;
            }

            try
            {
                Directory.CreateDirectory(cacheDirectory);
                CreateThumbnail(sourcePath, cachedPath, maxPixels);
                return File.Exists(cachedPath) ? cachedPath : null;
            }
            catch
            {
                return null;
            }
        }
    }

    private static void CreateThumbnail(string sourcePath, string thumbnailPath, int maxPixels)
    {
        var bitmap = new BitmapImage();
        bitmap.BeginInit();
        bitmap.CacheOption = BitmapCacheOption.OnLoad;
        bitmap.CreateOptions = BitmapCreateOptions.PreservePixelFormat;
        bitmap.DecodePixelWidth = maxPixels;
        bitmap.UriSource = new Uri(sourcePath, UriKind.Absolute);
        bitmap.EndInit();
        bitmap.Freeze();

        var encoder = new JpegBitmapEncoder { QualityLevel = 80 };
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using var stream = new FileStream(thumbnailPath, FileMode.Create, FileAccess.Write, FileShare.Read);
        encoder.Save(stream);
    }

    private static string BuildCacheDirectory()
    {
        var appData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        return Path.Combine(appData, "PhotoOneDrive", "thumb-cache");
    }

    private static string ComputeSha256(string value)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(value));
        return Convert.ToHexString(bytes);
    }
}
