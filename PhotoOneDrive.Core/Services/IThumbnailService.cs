using PhotoOneDrive.Core.Models;

namespace PhotoOneDrive.Core.Services;

/// <summary>
/// Service for creating and caching thumbnails for photo grid display.
/// </summary>
public interface IThumbnailService
{
    /// <summary>
    /// Gets a thumbnail for a photo, generating and caching when needed.
    /// </summary>
    Task<ThumbnailResult> GetThumbnailAsync(Photo photo, ThumbnailSize size, CancellationToken cancellationToken = default);

    /// <summary>
    /// Pre-generates thumbnails for a batch of photos.
    /// </summary>
    Task WarmCacheAsync(List<Photo> photos, ThumbnailSize size, CancellationToken cancellationToken = default);

    /// <summary>
    /// Invalidates all thumbnail cache entries for a photo.
    /// </summary>
    Task InvalidateAsync(string oneDriveId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Clears all thumbnail cache entries.
    /// </summary>
    Task ClearCacheAsync(CancellationToken cancellationToken = default);
}

public enum ThumbnailSize
{
    Small,
    Medium,
    Large
}

public class ThumbnailResult
{
    public string OneDriveId { get; set; } = string.Empty;
    public string CachePath { get; set; } = string.Empty;
    public int Width { get; set; }
    public int Height { get; set; }
    public DateTime GeneratedAtUtc { get; set; } = DateTime.UtcNow;
}
