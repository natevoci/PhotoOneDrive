using PhotoOneDrive.Core.Models;

namespace PhotoOneDrive.Core.Services;

/// <summary>
/// Service for OneDrive folder navigation and photo enumeration.
/// </summary>
public interface IOneDriveService
{
    /// <summary>
    /// Gets the root OneDrive folders accessible to the current user.
    /// </summary>
    Task<List<Folder>> GetRootFoldersAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Gets child folders of a specified folder.
    /// </summary>
    Task<List<Folder>> GetChildFoldersAsync(string folderOneDriveId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Gets all photos in a folder (non-recursive).
    /// </summary>
    Task<List<Photo>> GetPhotosInFolderAsync(string folderPath, CancellationToken cancellationToken = default);

    /// <summary>
    /// Gets all photos recursively in a folder and its subfolders.
    /// </summary>
    Task<List<Photo>> GetAllPhotosRecursiveAsync(string folderPath, CancellationToken cancellationToken = default);

    /// <summary>
    /// Gets photos from multiple specified folders, optionally recursively.
    /// </summary>
    Task<List<Photo>> GetPhotosFromFoldersAsync(List<string> folderPaths, bool recursive = false, CancellationToken cancellationToken = default);

    /// <summary>
    /// Gets a specific photo by OneDrive ID.
    /// </summary>
    Task<Photo?> GetPhotoAsync(string oneDriveId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Gets photos by their OneDrive IDs.
    /// </summary>
    Task<List<Photo>> GetPhotosByIdsAsync(List<string> oneDriveIds, CancellationToken cancellationToken = default);

    /// <summary>
    /// Gets photos taken in a date range.
    /// </summary>
    Task<List<Photo>> GetPhotosInDateRangeAsync(DateTime startDate, DateTime endDate, List<string> folderPaths, bool recursive = false, CancellationToken cancellationToken = default);

    /// <summary>
    /// Event raised when photos are detected as added/changed/deleted.
    /// </summary>
    event EventHandler<PhotosChangedEventArgs>? PhotosChanged;
}

/// <summary>
/// Event arguments for photo changes.
/// </summary>
public class PhotosChangedEventArgs : EventArgs
{
    public PhotosChangedEventArgs(List<Photo>? added, List<Photo>? modified, List<string>? deletedIds)
    {
        Added = added ?? [];
        Modified = modified ?? [];
        DeletedIds = deletedIds ?? [];
    }

    public List<Photo> Added { get; }
    public List<Photo> Modified { get; }
    public List<string> DeletedIds { get; }
}
