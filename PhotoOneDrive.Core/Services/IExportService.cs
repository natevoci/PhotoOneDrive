using PhotoOneDrive.Core.Models;

namespace PhotoOneDrive.Core.Services;

/// <summary>
/// Service for exporting album photos to external locations.
/// Copies photos while maintaining folder structure and metadata.
/// </summary>
public interface IExportService
{
    /// <summary>
    /// Exports an album to a folder, copying all photos.
    /// </summary>
    Task<ExportResult> ExportAlbumAsync(string albumId, string destinationPath, ExportOptions? options = null, CancellationToken cancellationToken = default);

    /// <summary>
    /// Exports multiple albums to a folder structure.
    /// </summary>
    Task<ExportResult> ExportAlbumsAsync(List<string> albumIds, string destinationPath, ExportOptions? options = null, CancellationToken cancellationToken = default);

    /// <summary>
    /// Exports specific photos to a folder.
    /// </summary>
    Task<ExportResult> ExportPhotosAsync(List<string> oneDriveIds, string destinationPath, ExportOptions? options = null, CancellationToken cancellationToken = default);

    /// <summary>
    /// Gets metadata about what will be exported without performing the export.
    /// </summary>
    Task<ExportPreview> PreviewExportAsync(List<string> oneDriveIds, string destinationPath, CancellationToken cancellationToken = default);
}

/// <summary>
/// Options for controlling export behavior.
/// </summary>
public class ExportOptions
{
    /// <summary>
    /// Whether to organize exported photos in folder structure matching album hierarchy.
    /// </summary>
    public bool PreserveFolderStructure { get; set; } = true;

    /// <summary>
    /// Whether to copy original files or create shortcuts/links.
    /// </summary>
    public bool CopyFiles { get; set; } = true;

    /// <summary>
    /// Whether to preserve original file timestamps.
    /// </summary>
    public bool PreserveTimestamps { get; set; } = true;

    /// <summary>
    /// Whether to export metadata (EXIF, tags, etc.) as sidecar files.
    /// </summary>
    public bool ExportMetadataFiles { get; set; } = false;

    /// <summary>
    /// Format for metadata export (json, xml, txt).
    /// </summary>
    public ExportMetadataFormat MetadataFormat { get; set; } = ExportMetadataFormat.Json;

    /// <summary>
    /// Whether to overwrite existing files.
    /// </summary>
    public bool OverwriteExisting { get; set; } = false;

    /// <summary>
    /// Action to take on name conflicts: skip, overwrite, rename.
    /// </summary>
    public ExportConflictResolution ConflictResolution { get; set; } = ExportConflictResolution.Rename;
}

/// <summary>
/// Results of an export operation.
/// </summary>
public class ExportResult
{
    public string DestinationPath { get; set; } = string.Empty;
    public int TotalPhotos { get; set; }
    public int SuccessfulPhotos { get; set; }
    public int FailedPhotos { get; set; }
    public long TotalBytesCopied { get; set; }
    public TimeSpan Duration { get; set; }
    public List<ExportError> Errors { get; set; } = [];
    public bool IsSuccess => FailedPhotos == 0;
}

/// <summary>
/// Individual export error details.
/// </summary>
public class ExportError
{
    public string PhotoPath { get; set; } = string.Empty;
    public string? DestinationPath { get; set; }
    public string ErrorMessage { get; set; } = string.Empty;
    public Exception? Exception { get; set; }
}

/// <summary>
/// Preview of what an export will do without performing it.
/// </summary>
public class ExportPreview
{
    public int PhotoCount { get; set; }
    public long TotalSize { get; set; }
    public List<ExportedFileInfo> Files { get; set; } = [];
    public List<string> NewFoldersToCreate { get; set; } = [];
    public List<ExportConflict> PotentialConflicts { get; set; } = [];
}

/// <summary>
/// Information about a file that will be exported.
/// </summary>
public class ExportedFileInfo
{
    public string SourcePath { get; set; } = string.Empty;
    public string DestinationPath { get; set; } = string.Empty;
    public long FileSize { get; set; }
}

/// <summary>
/// Information about a potential conflict during export.
/// </summary>
public class ExportConflict
{
    public string DestinationPath { get; set; } = string.Empty;
    public bool FileExists { get; set; }
    public long? ExistingFileSize { get; set; }
}

public enum ExportMetadataFormat
{
    Json,
    Xml,
    Txt
}

public enum ExportConflictResolution
{
    Skip,
    Overwrite,
    Rename
}
