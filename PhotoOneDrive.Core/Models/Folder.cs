namespace PhotoOneDrive.Core.Models;

/// <summary>
/// Represents an OneDrive folder or shortcut folder.
/// </summary>
public class Folder
{
    /// <summary>
    /// OneDrive folder ID/GUID.
    /// </summary>
    public string OneDriveId { get; set; } = string.Empty;

    /// <summary>
    /// Display name of the folder.
    /// </summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>
    /// Full local file system path to this folder.
    /// </summary>
    public string LocalPath { get; set; } = string.Empty;

    /// <summary>
    /// Whether this is a shared/shortcut folder from another user.
    /// </summary>
    public bool IsShared { get; set; }

    /// <summary>
    /// If shared, the user email who is sharing this folder.
    /// </summary>
    public string? SharedBy { get; set; }

    /// <summary>
    /// Whether this folder is included in photo browsing.
    /// </summary>
    public bool IsIncluded { get; set; } = true;

    /// <summary>
    /// ID of the parent folder (null if root).
    /// </summary>
    public string? ParentId { get; set; }

    /// <summary>
    /// Child folder IDs.
    /// </summary>
    public List<string> ChildrenIds { get; set; } = [];

    /// <summary>
    /// Whether this folder should be expanded in the tree view by default.
    /// </summary>
    public bool IsExpanded { get; set; }

    /// <summary>
    /// Number of photos in this folder (including subfolders if set).
    /// </summary>
    public int PhotoCount { get; set; }
}

/// <summary>
/// Sync log entry for tracking changes and enabling conflict resolution.
/// </summary>
public class SyncLogEntry
{
    /// <summary>
    /// Unique identifier for this sync entry.
    /// </summary>
    public string Id { get; set; } = Guid.NewGuid().ToString();

    /// <summary>
    /// Database table that was modified (albums, album_folders, photo_cache, etc.).
    /// </summary>
    public string TableName { get; set; } = string.Empty;

    /// <summary>
    /// Operation type: INSERT, UPDATE, DELETE.
    /// </summary>
    public string Operation { get; set; } = string.Empty;

    /// <summary>
    /// When this operation occurred.
    /// </summary>
    public DateTime Timestamp { get; set; } = DateTime.UtcNow;

    /// <summary>
    /// User email who performed the operation.
    /// </summary>
    public string User { get; set; } = string.Empty;

    /// <summary>
    /// ID of the record that was modified.
    /// </summary>
    public string RecordId { get; set; } = string.Empty;

    /// <summary>
    /// JSON snapshot of the data before modification (for rollback capability).
    /// </summary>
    public string? DataSnapshot { get; set; }

    /// <summary>
    /// Whether this change has been applied locally (for multi-user sync).
    /// </summary>
    public bool IsApplied { get; set; } = true;
}

/// <summary>
/// Cached photo inventory entry for quick browsing without file system scans.
/// </summary>
public class CachedPhoto
{
    /// <summary>
    /// OneDrive file ID (GUID).
    /// </summary>
    public string OneDriveId { get; set; } = string.Empty;

    /// <summary>
    /// Local file path.
    /// </summary>
    public string LocalPath { get; set; } = string.Empty;

    /// <summary>
    /// File name.
    /// </summary>
    public string FileName { get; set; } = string.Empty;

    /// <summary>
    /// File size in bytes.
    /// </summary>
    public long FileSize { get; set; }

    /// <summary>
    /// SHA256 hash for integrity.
    /// </summary>
    public string Sha256Hash { get; set; } = string.Empty;

    /// <summary>
    /// When the file was last modified.
    /// </summary>
    public DateTime LastModifiedDateTime { get; set; }

    /// <summary>
    /// When the photo was taken.
    /// </summary>
    public DateTime? DateTaken { get; set; }

    /// <summary>
    /// Whether this photo is in a shared folder.
    /// </summary>
    public bool IsShared { get; set; }

    /// <summary>
    /// When this cache entry was last updated.
    /// </summary>
    public DateTime CacheTimestamp { get; set; } = DateTime.UtcNow;

    /// <summary>
    /// Metadata cache state (for Graph placeholders): pending, loaded, stale, or error.
    /// </summary>
    public string MetadataState { get; set; } = "pending";

    /// <summary>
    /// Last successful Graph metadata sync timestamp (UTC).
    /// </summary>
    public DateTime? MetadataLastSyncUtc { get; set; }

    /// <summary>
    /// Cached Graph cTag for change tracking.
    /// </summary>
    public string? MetadataCTag { get; set; }

    /// <summary>
    /// Optional serialized metadata payload placeholder for Graph integration.
    /// </summary>
    public string? MetadataJson { get; set; }
}
