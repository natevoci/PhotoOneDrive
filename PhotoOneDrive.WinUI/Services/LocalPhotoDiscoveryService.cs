using System.Security.Cryptography;
using System.Text;
using System.IO;
using PhotoOneDrive.Core.Models;

namespace PhotoOneDrive.WinUI.Services;

public sealed class LocalPhotoDiscoveryService
{
    private static readonly HashSet<string> SupportedExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".jpg", ".jpeg", ".png", ".bmp", ".gif", ".tiff", ".webp", ".heic"
    };

    public Task<List<Photo>> ScanFoldersAsync(IEnumerable<string> folders, CancellationToken cancellationToken = default)
    {
        return Task.Run(() =>
        {
            var photos = new List<Photo>();
            var seenPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (var folder in folders.Where(Directory.Exists))
            {
                foreach (var file in EnumerateFilesSafe(folder, cancellationToken))
                {
                    cancellationToken.ThrowIfCancellationRequested();

                    if (!SupportedExtensions.Contains(Path.GetExtension(file)))
                    {
                        continue;
                    }

                    if (!seenPaths.Add(file))
                    {
                        continue;
                    }

                    var fileInfo = new FileInfo(file);
                    photos.Add(new Photo
                    {
                        OneDriveId = BuildPseudoOneDriveId(file),
                        LocalPath = file,
                        FileName = fileInfo.Name,
                        FileSize = fileInfo.Exists ? fileInfo.Length : 0,
                        DateTaken = fileInfo.Exists ? fileInfo.CreationTimeUtc : null,
                        CreatedDateTime = fileInfo.Exists ? fileInfo.CreationTimeUtc : DateTime.UtcNow,
                        LastModifiedDateTime = fileInfo.Exists ? fileInfo.LastWriteTimeUtc : DateTime.UtcNow,
                        IsShared = file.Contains("shared", StringComparison.OrdinalIgnoreCase),
                        FolderPath = Path.GetDirectoryName(file) ?? string.Empty
                    });
                }
            }

            return photos.OrderByDescending(p => p.DateTaken ?? p.CreatedDateTime).ToList();
        }, cancellationToken);
    }

    private static IEnumerable<string> EnumerateFilesSafe(string rootFolder, CancellationToken cancellationToken)
    {
        var stack = new Stack<string>();
        stack.Push(rootFolder);

        while (stack.Count > 0)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var folder = stack.Pop();
            string[] files;
            string[] directories;

            try
            {
                files = Directory.GetFiles(folder);
            }
            catch
            {
                continue;
            }

            foreach (var file in files)
            {
                yield return file;
            }

            try
            {
                directories = Directory.GetDirectories(folder);
            }
            catch
            {
                continue;
            }

            foreach (var directory in directories)
            {
                stack.Push(directory);
            }
        }
    }

    private static string BuildPseudoOneDriveId(string fullPath)
    {
        var normalized = fullPath.Trim().ToLowerInvariant();
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(normalized));
        return Convert.ToHexString(bytes[..16]);
    }
}
