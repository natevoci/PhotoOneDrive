using PhotoOneDrive.Core.Models;

namespace PhotoOneDrive.Core.Services;

/// <summary>
/// Service for caching enriched Graph metadata and controlling staleness.
/// </summary>
public interface IMetadataCacheService
{
    /// <summary>
    /// Gets cached metadata for a photo if present and not stale.
    /// </summary>
    Task<PhotoMetadata?> GetAsync(string oneDriveId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Stores metadata for a photo in cache.
    /// </summary>
    Task SetAsync(string oneDriveId, PhotoMetadata metadata, CancellationToken cancellationToken = default);

    /// <summary>
    /// Invalidates cached metadata for a specific photo.
    /// </summary>
    Task InvalidateAsync(string oneDriveId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Invalidates stale cached metadata entries.
    /// </summary>
    Task<int> InvalidateStaleAsync(TimeSpan maxAge, CancellationToken cancellationToken = default);
}
