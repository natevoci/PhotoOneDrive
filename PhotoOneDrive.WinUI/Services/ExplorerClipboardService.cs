using PhotoOneDrive.Core.Models;
using Windows.ApplicationModel.DataTransfer;
using Windows.Storage;

namespace PhotoOneDrive.WinUI.Services;

public sealed class ExplorerClipboardService
{
    public async Task<int> CopyPhotosAsync(IEnumerable<Photo> photos, CancellationToken cancellationToken = default)
    {
        var storageItems = new List<IStorageItem>();

        foreach (var path in photos.Select(p => p.LocalPath).Distinct(StringComparer.OrdinalIgnoreCase))
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (!File.Exists(path))
            {
                continue;
            }

            try
            {
                var file = await StorageFile.GetFileFromPathAsync(path);
                storageItems.Add(file);
            }
            catch
            {
                // Skip inaccessible files.
            }
        }

        if (storageItems.Count == 0)
        {
            return 0;
        }

        var package = new DataPackage();
        package.SetStorageItems(storageItems);
        Clipboard.SetContent(package);
        Clipboard.Flush();
        return storageItems.Count;
    }
}
