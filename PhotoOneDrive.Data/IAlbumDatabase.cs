using PhotoOneDrive.Core.Models;

namespace PhotoOneDrive.Data;

/// <summary>
/// Database layer for persisting album metadata, photo cache, and sync logs.
/// Uses SQLite stored on OneDrive for multi-user support.
/// </summary>
public interface IAlbumDatabase
{
    /// <summary>
    /// Initializes the database (creates tables if needed).
    /// </summary>
    Task InitializeAsync();

    /// <summary>
    /// Gets the database schema version.
    /// </summary>
    Task<string> GetSchemaVersionAsync();

    /// <summary>
    /// Gets all albums from the database.
    /// </summary>
    Task<List<Album>> GetAllAlbumsAsync();

    /// <summary>
    /// Gets an album by ID.
    /// </summary>
    Task<Album?> GetAlbumAsync(string albumId);

    /// <summary>
    /// Gets albums in a specific folder.
    /// </summary>
    Task<List<Album>> GetAlbumsInFolderAsync(string folderId);

    /// <summary>
    /// Inserts a new album.
    /// </summary>
    Task<Album> InsertAlbumAsync(Album album);

    /// <summary>
    /// Updates an album.
    /// </summary>
    Task UpdateAlbumAsync(Album album);

    /// <summary>
    /// Deletes an album (soft delete).
    /// </summary>
    Task DeleteAlbumAsync(string albumId);

    /// <summary>
    /// Gets all album folders.
    /// </summary>
    Task<List<AlbumFolder>> GetAllAlbumFoldersAsync();

    /// <summary>
    /// Gets an album folder by ID.
    /// </summary>
    Task<AlbumFolder?> GetAlbumFolderAsync(string folderId);

    /// <summary>
    /// Gets folders inside a parent folder.
    /// </summary>
    Task<List<AlbumFolder>> GetFoldersInFolderAsync(string parentId);

    /// <summary>
    /// Inserts a new album folder.
    /// </summary>
    Task<AlbumFolder> InsertAlbumFolderAsync(AlbumFolder folder);

    /// <summary>
    /// Updates an album folder.
    /// </summary>
    Task UpdateAlbumFolderAsync(AlbumFolder folder);

    /// <summary>
    /// Deletes an album folder (soft delete).
    /// </summary>
    Task DeleteAlbumFolderAsync(string folderId);

    /// <summary>
    /// Gets all photo references in an album.
    /// </summary>
    Task<List<AlbumPhotoReference>> GetAlbumPhotoReferencesAsync(string albumId);

    /// <summary>
    /// Adds a photo reference to an album.
    /// </summary>
    Task AddPhotoReferenceAsync(string albumId, AlbumPhotoReference reference);

    /// <summary>
    /// Removes a photo reference from an album.
    /// </summary>
    Task RemovePhotoReferenceAsync(string albumId, string oneDrivePhotoId);

    /// <summary>
    /// Updates a photo reference.
    /// </summary>
    Task UpdatePhotoReferenceAsync(string albumId, AlbumPhotoReference reference);

    /// <summary>
    /// Gets all cached photo entries.
    /// </summary>
    Task<List<CachedPhoto>> GetAllCachedPhotosAsync();

    /// <summary>
    /// Gets a cached photo by OneDrive ID.
    /// </summary>
    Task<CachedPhoto?> GetCachedPhotoAsync(string oneDriveId);

    /// <summary>
    /// Gets cached photos by local path.
    /// </summary>
    Task<List<CachedPhoto>> GetCachedPhotosByPathAsync(string localPath);

    /// <summary>
    /// Inserts or updates cached photo entry.
    /// </summary>
    Task UpsertCachedPhotoAsync(CachedPhoto photo);

    /// <summary>
    /// Deletes a cached photo entry.
    /// </summary>
    Task DeleteCachedPhotoAsync(string oneDriveId);

    /// <summary>
    /// Records a sync log entry.
    /// </summary>
    Task AddSyncLogEntryAsync(SyncLogEntry entry);

    /// <summary>
    /// Gets sync log entries within a date range.
    /// </summary>
    Task<List<SyncLogEntry>> GetSyncLogEntriesAsync(DateTime startDate, DateTime endDate);

    /// <summary>
    /// Gets unapplied sync log entries (for multi-user sync).
    /// </summary>
    Task<List<SyncLogEntry>> GetUnappliedSyncEntriesAsync();

    /// <summary>
    /// Marks sync entries as applied.
    /// </summary>
    Task MarkSyncEntriesAsAppliedAsync(List<string> syncEntryIds);

    /// <summary>
    /// Closes and releases database resources.
    /// </summary>
    Task CloseAsync();
}
