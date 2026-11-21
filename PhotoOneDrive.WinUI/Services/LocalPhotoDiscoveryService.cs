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

    public Task<List<Photo>> ScanFoldersAsync(IEnumerable<string> folders, string? oneDriveRootPath, CancellationToken cancellationToken = default)
    {
        return Task.Run(() =>
        {
            var photos = new List<Photo>();
            var seenPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (var folder in folders.Where(Directory.Exists))
            {
                var isSharedRoot = IsSharedFolderPath(folder, oneDriveRootPath);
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
                        IsShared = isSharedRoot || HasSharedSignalsInPath(file, folder),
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

    private static bool IsSharedFolderPath(string folderPath, string? oneDriveRootPath)
    {
        if (folderPath.Contains("shared", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        if (HasReparsePoint(folderPath))
        {
            return true;
        }

        if (!string.IsNullOrWhiteSpace(oneDriveRootPath))
        {
            var root = EnsureTrailingSlash(Path.GetFullPath(oneDriveRootPath));
            var full = EnsureTrailingSlash(Path.GetFullPath(folderPath));
            if (full.StartsWith(root, StringComparison.OrdinalIgnoreCase))
            {
                var relative = full[root.Length..].Trim('\\');
                if (!string.IsNullOrWhiteSpace(relative) && relative.Split('\\').Length == 1 && HasReparsePoint(full))
                {
                    return true;
                }
            }
        }

        return false;
    }

    private static bool HasSharedSignalsInPath(string filePath, string scanRoot)
    {
        if (filePath.Contains("shared", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        var root = EnsureTrailingSlash(Path.GetFullPath(scanRoot));
        var current = Path.GetDirectoryName(filePath);
        while (!string.IsNullOrWhiteSpace(current))
        {
            var fullCurrent = EnsureTrailingSlash(Path.GetFullPath(current));
            if (!fullCurrent.StartsWith(root, StringComparison.OrdinalIgnoreCase))
            {
                break;
            }

            if (HasReparsePoint(fullCurrent))
            {
                return true;
            }

            current = Directory.GetParent(current)?.FullName;
        }

        return false;
    }

    private static bool HasReparsePoint(string path)
    {
        try
        {
            var attributes = File.GetAttributes(path);
            return (attributes & FileAttributes.ReparsePoint) == FileAttributes.ReparsePoint;
        }
        catch
        {
            return false;
        }
    }

    private static string EnsureTrailingSlash(string value)
    {
        return value.EndsWith("\\", StringComparison.Ordinal) ? value : $"{value}\\";
    }
}
