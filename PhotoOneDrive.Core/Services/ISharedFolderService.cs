using PhotoOneDrive.Core.Models;

namespace PhotoOneDrive.Core.Services;

/// <summary>
/// Service for detecting and managing shared folders from other OneDrive users.
/// </summary>
public interface ISharedFolderService
{
    /// <summary>
    /// Gets all shared folders accessible to the current user.
    /// </summary>
    Task<List<Folder>> GetSharedFoldersAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Detects whether a folder is a shared/shortcut folder.
    /// </summary>
    Task<bool> IsSharedFolderAsync(string folderPath, CancellationToken cancellationToken = default);

    /// <summary>
    /// Gets the email of the user sharing a folder.
    /// </summary>
    Task<string?> GetSharingUserAsync(string folderPath, CancellationToken cancellationToken = default);

    /// <summary>
    /// Gets OneDrive metadata for shared folders (owner, share date, etc.).
    /// </summary>
    Task<FolderSharingInfo?> GetSharingInfoAsync(string folderOneDriveId, CancellationToken cancellationToken = default);
}

/// <summary>
/// Information about how a folder is shared.
/// </summary>
public class FolderSharingInfo
{
    public string FolderOneDriveId { get; set; } = string.Empty;
    public string SharingUserEmail { get; set; } = string.Empty;
    public string SharingUserDisplayName { get; set; } = string.Empty;
    public DateTime SharedDateTime { get; set; }
    public string? ShareLink { get; set; }
}
