namespace PhotoOneDrive.Core.Models;

/// <summary>
/// Represents a photo with its metadata and location information.
/// </summary>
public class Photo
{
    /// <summary>
    /// OneDrive unique file identifier (GUID). Same across original and shared copies.
    /// </summary>
    public string OneDriveId { get; set; } = string.Empty;

    /// <summary>
    /// Local file path to the photo on this PC's OneDrive.
    /// </summary>
    public string LocalPath { get; set; } = string.Empty;

    /// <summary>
    /// File name including extension.
    /// </summary>
    public string FileName { get; set; } = string.Empty;

    /// <summary>
    /// File size in bytes.
    /// </summary>
    public long FileSize { get; set; }

    /// <summary>
    /// SHA256 hash of the file for integrity verification.
    /// </summary>
    public string Sha256Hash { get; set; } = string.Empty;

    /// <summary>
    /// Date when the photo was taken.
    /// </summary>
    public DateTime? DateTaken { get; set; }

    /// <summary>
    /// Date when the file was created on OneDrive.
    /// </summary>
    public DateTime CreatedDateTime { get; set; }

    /// <summary>
    /// Date when the file was last modified on OneDrive.
    /// </summary>
    public DateTime LastModifiedDateTime { get; set; }

    /// <summary>
    /// Indicates whether this photo is in a shared/shortcut folder.
    /// </summary>
    public bool IsShared { get; set; }

    /// <summary>
    /// Folder path containing this photo (relative to OneDrive root).
    /// </summary>
    public string FolderPath { get; set; } = string.Empty;

    /// <summary>
    /// Enriched metadata loaded from OneDrive API (lazy-loaded).
    /// </summary>
    public PhotoMetadata? Metadata { get; set; }
}
