using PhotoOneDrive.Core.Models;

namespace PhotoOneDrive.Core.Services;

/// <summary>
/// Service for monitoring file system changes and updating photo cache.
/// </summary>
public interface IFileWatcherService
{
    /// <summary>
    /// Starts monitoring specified folder paths for changes.
    /// </summary>
    Task StartWatchingAsync(List<string> folderPaths, CancellationToken cancellationToken = default);

    /// <summary>
    /// Stops monitoring all folders.
    /// </summary>
    Task StopWatchingAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Whether the watcher is currently active.
    /// </summary>
    bool IsWatching { get; }

    /// <summary>
    /// Gets the currently watched folders.
    /// </summary>
    IReadOnlyList<string> WatchedFolders { get; }

    /// <summary>
    /// Event raised when photos are detected as added/changed/deleted.
    /// </summary>
    event EventHandler<PhotosChangedEventArgs>? PhotosChanged;

    /// <summary>
    /// Event raised when watcher encounters an error.
    /// </summary>
    event EventHandler<FileWatcherErrorEventArgs>? WatcherError;
}

/// <summary>
/// Event arguments for file watcher errors.
/// </summary>
public class FileWatcherErrorEventArgs : EventArgs
{
    public FileWatcherErrorEventArgs(string folderPath, Exception error)
    {
        FolderPath = folderPath;
        Error = error;
    }

    public string FolderPath { get; }
    public Exception Error { get; }
}
