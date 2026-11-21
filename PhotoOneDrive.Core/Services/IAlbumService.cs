using PhotoOneDrive.Core.Models;

namespace PhotoOneDrive.Core.Services;

/// <summary>
/// Service for managing virtual album references and album library.
/// </summary>
public interface IAlbumService
{
    /// <summary>
    /// Gets all albums and folders from the album library.
    /// </summary>
    Task<AlbumLibrary> GetLibraryAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Gets a specific album by ID.
    /// </summary>
    Task<Album?> GetAlbumAsync(string albumId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Gets all albums in a folder.
    /// </summary>
    Task<List<Album>> GetAlbumsInFolderAsync(string folderId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Creates a new album.
    /// </summary>
    Task<Album> CreateAlbumAsync(string name, string? parentId = null, CancellationToken cancellationToken = default);

    /// <summary>
    /// Creates a new album folder.
    /// </summary>
    Task<AlbumFolder> CreateAlbumFolderAsync(string name, string? parentId = null, CancellationToken cancellationToken = default);

    /// <summary>
    /// Updates album metadata.
    /// </summary>
    Task UpdateAlbumAsync(Album album, CancellationToken cancellationToken = default);

    /// <summary>
    /// Deletes an album (soft delete).
    /// </summary>
    Task DeleteAlbumAsync(string albumId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Adds a photo to an album (creates virtual link).
    /// </summary>
    Task AddPhotoToAlbumAsync(string albumId, string oneDrivePhotoId, string localPath, string fileHash, CancellationToken cancellationToken = default);

    /// <summary>
    /// Removes a photo from an album.
    /// </summary>
    Task RemovePhotoFromAlbumAsync(string albumId, string oneDrivePhotoId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Gets all photos in an album (follows virtual links).
    /// </summary>
    Task<List<Photo>> GetAlbumPhotosAsync(string albumId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Gets album photo references (metadata only, not full photo data).
    /// </summary>
    Task<List<AlbumPhotoReference>> GetAlbumPhotoReferencesAsync(string albumId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Validates that album photo links are still valid (photos exist).
    /// </summary>
    Task<AlbumLinkValidationResult> ValidateAlbumLinksAsync(string albumId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Event raised when album library changes.
    /// </summary>
    event EventHandler<AlbumLibraryChangedEventArgs>? LibraryChanged;
}

/// <summary>
/// Results of album link validation.
/// </summary>
public class AlbumLinkValidationResult
{
    public string AlbumId { get; set; } = string.Empty;
    public List<AlbumPhotoReference> ValidReferences { get; set; } = [];
    public List<AlbumPhotoReference> BrokenReferences { get; set; } = [];
    public int TotalReferences => ValidReferences.Count + BrokenReferences.Count;
    public double ValidityPercentage => TotalReferences == 0 ? 100 : (ValidReferences.Count * 100.0) / TotalReferences;
}

/// <summary>
/// Event arguments for album library changes.
/// </summary>
public class AlbumLibraryChangedEventArgs : EventArgs
{
    public AlbumLibraryChangedEventArgs(AlbumLibraryChangeType changeType, string? affectedAlbumId = null, string? affectedFolderId = null)
    {
        ChangeType = changeType;
        AffectedAlbumId = affectedAlbumId;
        AffectedFolderId = affectedFolderId;
        Timestamp = DateTime.UtcNow;
    }

    public AlbumLibraryChangeType ChangeType { get; }
    public string? AffectedAlbumId { get; }
    public string? AffectedFolderId { get; }
    public DateTime Timestamp { get; }
}

public enum AlbumLibraryChangeType
{
    AlbumCreated,
    AlbumUpdated,
    AlbumDeleted,
    AlbumFolderCreated,
    AlbumFolderUpdated,
    AlbumFolderDeleted,
    PhotoAdded,
    PhotoRemoved,
    LinksValidated
}
