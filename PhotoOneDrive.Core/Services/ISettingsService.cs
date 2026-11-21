namespace PhotoOneDrive.Core.Services;

/// <summary>
/// Service for managing application settings and configuration.
/// </summary>
public interface ISettingsService
{
    /// <summary>
    /// Gets a setting value by key, returning default if not found.
    /// </summary>
    T? GetSetting<T>(string key, T? defaultValue = default);

    /// <summary>
    /// Sets a setting value.
    /// </summary>
    Task SetSettingAsync<T>(string key, T value, CancellationToken cancellationToken = default);

    /// <summary>
    /// Removes a setting.
    /// </summary>
    Task RemoveSettingAsync(string key, CancellationToken cancellationToken = default);

    /// <summary>
    /// Gets all configured folder paths that should be scanned for photos.
    /// </summary>
    Task<List<string>> GetConfiguredFoldersAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Adds a folder to the list of folders to scan.
    /// </summary>
    Task AddConfiguredFolderAsync(string folderPath, CancellationToken cancellationToken = default);

    /// <summary>
    /// Removes a folder from the list of folders to scan.
    /// </summary>
    Task RemoveConfiguredFolderAsync(string folderPath, CancellationToken cancellationToken = default);

    /// <summary>
    /// Gets the main OneDrive folder path (should be detected automatically).
    /// </summary>
    Task<string?> GetOneDriveFolderAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Sets the main OneDrive folder path (usually auto-detected).
    /// </summary>
    Task SetOneDriveFolderAsync(string folderPath, CancellationToken cancellationToken = default);

    /// <summary>
    /// Gets whether automatic photo detection is enabled.
    /// </summary>
    bool IsAutoDetectionEnabled { get; }

    /// <summary>
    /// Sets whether automatic photo detection is enabled.
    /// </summary>
    Task SetAutoDetectionEnabledAsync(bool enabled, CancellationToken cancellationToken = default);

    /// <summary>
    /// Gets the threshold (in days) for considering metadata as stale.
    /// </summary>
    int MetadataCacheAgeThresholdDays { get; }

    /// <summary>
    /// Gets thumbnail size preference.
    /// </summary>
    ThumbnailSize ThumbnailSize { get; }

    /// <summary>
    /// Event raised when settings change.
    /// </summary>
    event EventHandler<SettingsChangedEventArgs>? SettingsChanged;
}

/// <summary>
/// Event arguments for settings changes.
/// </summary>
public class SettingsChangedEventArgs : EventArgs
{
    public SettingsChangedEventArgs(string key, object? oldValue, object? newValue)
    {
        Key = key;
        OldValue = oldValue;
        NewValue = newValue;
    }

    public string Key { get; }
    public object? OldValue { get; }
    public object? NewValue { get; }
}
