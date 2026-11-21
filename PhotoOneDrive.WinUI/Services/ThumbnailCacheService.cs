using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Windows.Media.Imaging;

namespace PhotoOneDrive.WinUI.Services;

public static class ThumbnailCacheService
{
    private static readonly object Gate = new();
    private static int _thumbnailPixelSize = 320;
    private static int _maxCachedFiles = 15000;

    public static int ThumbnailPixelSize => _thumbnailPixelSize;

    public static void Configure(int thumbnailPixelSize, int maxCachedFiles)
    {
        _thumbnailPixelSize = Math.Clamp(thumbnailPixelSize, 96, 640);
        _maxCachedFiles = Math.Clamp(maxCachedFiles, 500, 100000);
    }

    public static string? GetOrCreateThumbnailPath(string sourcePath, int? maxPixels = null)
    {
        if (string.IsNullOrWhiteSpace(sourcePath) || !File.Exists(sourcePath))
        {
            return null;
        }

        var pixelSize = maxPixels ?? _thumbnailPixelSize;
        var sourceInfo = new FileInfo(sourcePath);
        var cacheDirectory = BuildCacheDirectory();
        var key = $"{sourceInfo.FullName}|{sourceInfo.Length}|{sourceInfo.LastWriteTimeUtc.Ticks}|{pixelSize}";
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
                CreateThumbnail(sourcePath, cachedPath, pixelSize);
                TrimCacheIfNeeded(cacheDirectory);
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

    private static void TrimCacheIfNeeded(string cacheDirectory)
    {
        var files = new DirectoryInfo(cacheDirectory).GetFiles("*.jpg", SearchOption.TopDirectoryOnly);
        if (files.Length <= _maxCachedFiles)
        {
            return;
        }

        foreach (var stale in files.OrderBy(file => file.LastWriteTimeUtc).Take(files.Length - _maxCachedFiles))
        {
            try
            {
                stale.Delete();
            }
            catch
            {
                // ignore deletion failure for individual files
            }
        }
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
