using PhotoOneDrive.Core.Models;
using System.Collections.Specialized;
using System.IO;

namespace PhotoOneDrive.WinUI.Services;

public sealed class ExplorerClipboardService
{
    public Task<int> CopyPhotosAsync(IEnumerable<Photo> photos, CancellationToken cancellationToken = default)
    {
        var files = new StringCollection();

        foreach (var path in photos.Select(p => p.LocalPath).Distinct(StringComparer.OrdinalIgnoreCase))
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (!File.Exists(path))
            {
                continue;
            }

            try
            {
                files.Add(path);
            }
            catch
            {
                // Skip inaccessible files.
            }
        }

        if (files.Count == 0)
        {
            return Task.FromResult(0);
        }

        System.Windows.Clipboard.SetFileDropList(files);
        return Task.FromResult(files.Count);
    }
}
