using PhotoOneDrive.Core.Models;

namespace PhotoOneDrive.Core.Services;

/// <summary>
/// Service for copy/paste and drag-drop operations with Windows Explorer.
/// Supports copying photo file paths to clipboard for pasting in Explorer.
/// </summary>
public interface IClipboardService
{
    /// <summary>
    /// Copies photo file paths to clipboard in a format that Windows Explorer understands.
    /// </summary>
    Task CopyPhotosToClipboardAsync(List<Photo> photos, CancellationToken cancellationToken = default);

    /// <summary>
    /// Copies photo file paths from a list of OneDrive IDs.
    /// </summary>
    Task CopyPhotosByIdsToClipboardAsync(List<string> oneDriveIds, CancellationToken cancellationToken = default);

    /// <summary>
    /// Gets file paths of photos currently in clipboard (if any).
    /// </summary>
    Task<List<string>?> GetPhotoPathsFromClipboardAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Checks if clipboard contains file paths that could be photos.
    /// </summary>
    Task<bool> HasPhotoPathsInClipboardAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Clears the clipboard.
    /// </summary>
    Task ClearClipboardAsync(CancellationToken cancellationToken = default);
}

/// <summary>
/// Service for handling drag-and-drop operations.
/// </summary>
public interface IDragDropService
{
    /// <summary>
    /// Initiates a drag operation for selected photos.
    /// </summary>
    Task<bool> StartDragAsync(List<Photo> photos, CancellationToken cancellationToken = default);

    /// <summary>
    /// Handles drop target validation - checks if photos can be dropped to a path.
    /// </summary>
    Task<bool> CanDropAsync(List<Photo> photos, string dropTargetPath, CancellationToken cancellationToken = default);

    /// <summary>
    /// Handles drop completion - copies or moves photos to target.
    /// </summary>
    Task<DragDropResult> HandleDropAsync(List<Photo> photos, string dropTargetPath, DragDropAction action, CancellationToken cancellationToken = default);
}

/// <summary>
/// Action to perform during drag-drop.
/// </summary>
public enum DragDropAction
{
    Copy,
    Move,
    Link,
    Ask
}

/// <summary>
/// Results of a drag-drop operation.
/// </summary>
public class DragDropResult
{
    public bool IsSuccess { get; set; }
    public int PhotosProcessed { get; set; }
    public int PhotosFailed { get; set; }
    public string? ErrorMessage { get; set; }
    public List<string> ResultingPaths { get; set; } = [];
}
