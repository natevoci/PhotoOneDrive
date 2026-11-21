using PhotoOneDrive.Core.Models;

namespace PhotoOneDrive.Core.Services;

/// <summary>
/// Service for fetching enriched photo metadata from Microsoft Graph API.
/// Tags, people, location info, EXIF data, etc.
/// </summary>
public interface IGraphMetadataService
{
    /// <summary>
    /// Gets enriched metadata for a single photo by OneDrive ID.
    /// </summary>
    Task<PhotoMetadata?> GetPhotoMetadataAsync(string oneDriveId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Gets enriched metadata for multiple photos by OneDrive IDs.
    /// </summary>
    Task<Dictionary<string, PhotoMetadata>> GetPhotoMetadataBatchAsync(List<string> oneDriveIds, CancellationToken cancellationToken = default);

    /// <summary>
    /// Gets photos with specific tags.
    /// </summary>
    Task<List<Photo>> GetPhotosByTagsAsync(List<string> tags, List<string> folderPaths, bool recursive = false, CancellationToken cancellationToken = default);

    /// <summary>
    /// Gets photos with recognized people.
    /// </summary>
    Task<List<Photo>> GetPhotosByPeopleAsync(List<string> personNames, List<string> folderPaths, bool recursive = false, CancellationToken cancellationToken = default);

    /// <summary>
    /// Searches photos by text in tags/metadata.
    /// </summary>
    Task<List<Photo>> SearchPhotosAsync(string searchText, List<string> folderPaths, bool recursive = false, CancellationToken cancellationToken = default);

    /// <summary>
    /// Gets photos taken in a geographic location.
    /// </summary>
    Task<List<Photo>> GetPhotosByLocationAsync(double latitude, double longitude, double radiusKm, List<string> folderPaths, bool recursive = false, CancellationToken cancellationToken = default);
}
