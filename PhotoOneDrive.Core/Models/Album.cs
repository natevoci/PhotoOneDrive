namespace PhotoOneDrive.Core.Models;

/// <summary>
/// Represents an album containing virtual references (links) to photos.
/// </summary>
public class Album
{
    /// <summary>
    /// Unique identifier for this album.
    /// </summary>
    public string Id { get; set; } = Guid.NewGuid().ToString();

    /// <summary>
    /// Display name of the album.
    /// </summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>
    /// ID of the parent album folder (null if top-level).
    /// </summary>
    public string? ParentId { get; set; }

    /// <summary>
    /// User email who created this album.
    /// </summary>
    public string CreatedBy { get; set; } = string.Empty;

    /// <summary>
    /// When this album was created.
    /// </summary>
    public DateTime CreatedDate { get; set; } = DateTime.UtcNow;

    /// <summary>
    /// When this album was last modified.
    /// </summary>
    public DateTime LastModifiedDate { get; set; } = DateTime.UtcNow;

    /// <summary>
    /// User email who last modified this album.
    /// </summary>
    public string? LastModifiedBy { get; set; }

    /// <summary>
    /// Soft delete flag (not removed from database, just marked as deleted).
    /// </summary>
    public bool IsDeleted { get; set; }

    /// <summary>
    /// Virtual references to photos in this album.
    /// </summary>
    public List<AlbumPhotoReference> PhotoReferences { get; set; } = [];

    /// <summary>
    /// Gets thumbnail URL/path (first photo in album, or empty).
    /// </summary>
    public string? ThumbnailOneDriveId => PhotoReferences.FirstOrDefault()?.OneDrivePhotoId;
}

/// <summary>
/// Reference to a photo in an album (virtual link, not a copy).
/// </summary>
public class AlbumPhotoReference
{
    /// <summary>
    /// OneDrive file ID of the referenced photo. Same across original and shared copies.
    /// </summary>
    public string OneDrivePhotoId { get; set; } = string.Empty;

    /// <summary>
    /// Local file path where this photo currently resides on this PC.
    /// This may change if the photo is moved in OneDrive.
    /// </summary>
    public string LocalPath { get; set; } = string.Empty;

    /// <summary>
    /// SHA256 hash of the photo for integrity verification.
    /// </summary>
    public string FileHash { get; set; } = string.Empty;

    /// <summary>
    /// When this photo was added to the album.
    /// </summary>
    public DateTime DateAdded { get; set; } = DateTime.UtcNow;

    /// <summary>
    /// User-provided notes about why this photo is in the album.
    /// </summary>
    public string? Notes { get; set; }

    /// <summary>
    /// Set to true if the source photo is no longer found.
    /// </summary>
    public bool IsBroken { get; set; }
}

/// <summary>
/// Hierarchical folder structure for organizing albums.
/// </summary>
public class AlbumFolder
{
    /// <summary>
    /// Unique identifier for this folder.
    /// </summary>
    public string Id { get; set; } = Guid.NewGuid().ToString();

    /// <summary>
    /// Display name of the folder.
    /// </summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>
    /// ID of the parent folder (null if top-level).
    /// </summary>
    public string? ParentId { get; set; }

    /// <summary>
    /// When this folder was created.
    /// </summary>
    public DateTime CreatedDate { get; set; } = DateTime.UtcNow;

    /// <summary>
    /// IDs of child albums or folders in this folder.
    /// </summary>
    public List<string> Children { get; set; } = [];

    /// <summary>
    /// Soft delete flag.
    /// </summary>
    public bool IsDeleted { get; set; }
}

/// <summary>
/// Root container for all albums and album folders.
/// </summary>
public class AlbumLibrary
{
    /// <summary>
    /// Database schema version.
    /// </summary>
    public string SchemaVersion { get; set; } = "1.0";

    /// <summary>
    /// When this database was last modified.
    /// </summary>
    public DateTime LastModified { get; set; } = DateTime.UtcNow;

    /// <summary>
    /// User email who last modified the database.
    /// </summary>
    public string? LastModifiedBy { get; set; }

    /// <summary>
    /// All albums in the library.
    /// </summary>
    public List<Album> Albums { get; set; } = [];

    /// <summary>
    /// Album folder hierarchy.
    /// </summary>
    public List<AlbumFolder> Folders { get; set; } = [];
}
