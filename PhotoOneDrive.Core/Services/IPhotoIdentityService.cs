using PhotoOneDrive.Core.Models;

namespace PhotoOneDrive.Core.Services;

/// <summary>
/// Service for identifying the same photo across different user accounts and folder structures.
/// Uses OneDrive GUIDs to match photos reliably across shared folders.
/// </summary>
public interface IPhotoIdentityService
{
    /// <summary>
    /// Gets or creates a canonical identity for a photo based on OneDrive GUID.
    /// </summary>
    Task<string> GetPhotoCanonicalIdAsync(string oneDriveId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Finds all local paths where a photo exists (original + shared copies).
    /// </summary>
    Task<List<string>> FindPhotoPathsAsync(string oneDriveId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Gets the OneDrive GUID for a photo given its local path.
    /// </summary>
    Task<string?> GetOneDriveIdByPathAsync(string localPath, CancellationToken cancellationToken = default);

    /// <summary>
    /// Determines if two photos are the same photo (by OneDrive GUID).
    /// </summary>
    Task<bool> AreSamePhotoAsync(string oneDriveId1, string oneDriveId2, CancellationToken cancellationToken = default);

    /// <summary>
    /// Maps a photo to all its known instances across different locations.
    /// </summary>
    Task<PhotoIdentityMapping> GetPhotoMappingAsync(string oneDriveId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Updates mapping when a photo is moved to a new location.
    /// </summary>
    Task UpdatePhotoLocationAsync(string oneDriveId, string newLocalPath, CancellationToken cancellationToken = default);
}

/// <summary>
/// Represents how a single photo is known across different users' systems.
/// </summary>
public class PhotoIdentityMapping
{
    /// <summary>
    /// OneDrive GUID (canonical identifier).
    /// </summary>
    public string OneDriveId { get; set; } = string.Empty;

    /// <summary>
    /// Map of user email -> local paths where this photo exists on their PC.
    /// </summary>
    public Dictionary<string, List<string>> UserPathMappings { get; set; } = [];

    /// <summary>
    /// Whether this photo is shared between users.
    /// </summary>
    public bool IsSharedBetweenUsers => UserPathMappings.Count > 1;

    /// <summary>
    /// All users who have access to this photo.
    /// </summary>
    public List<string> AccessibleTo => UserPathMappings.Keys.ToList();
}
