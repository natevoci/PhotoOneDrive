using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media.Imaging;
using Microsoft.VisualBasic;
using PhotoOneDrive.Core.Models;
using PhotoOneDrive.Data;
using PhotoOneDrive.WinUI.Services;
using Forms = System.Windows.Forms;

namespace PhotoOneDrive.WinUI;

public partial class MainWindow : Window
{
    private readonly LocalPhotoDiscoveryService _photoDiscoveryService = new();
    private readonly ExplorerClipboardService _clipboardService = new();
    private readonly IAlbumDatabase _albumDatabase;
    private readonly FileWatcherCoordinator _fileWatcher = new();
    private readonly SemaphoreSlim _scanGate = new(1, 1);

    private readonly string _settingsPath;
    private readonly ObservableCollection<Album> _albums = [];
    private readonly List<Photo> _allPhotos = [];

    public ObservableCollection<Photo> Photos { get; } = [];

    private string _rootPath = string.Empty;
    private List<string> _folderFilters = [];
    private string? _activeAlbumId;
    private System.Windows.Point _dragStartPoint;
    private bool _isDragging;

    public MainWindow()
    {
        InitializeComponent();
        Closing += MainWindow_Closing;
        PreviewKeyDown += MainWindow_PreviewKeyDown;
        DataContext = this;

        _settingsPath = BuildSettingsPath();
        LoadSettings();

        _albumDatabase = new SqliteAlbumDatabase(BuildDatabasePath());
        AlbumListBox.ItemsSource = _albums;

        SortComboBox.SelectedIndex = Math.Clamp((int)_settings.SortMode, 0, 2);
        PhotoGalleryListBox.SelectionChanged += PhotoGalleryListBox_SelectionChanged;
        _fileWatcher.Changed += FileWatcher_Changed;

        _ = InitializeAsync();
    }

    private AppUiSettings _settings = new();

    private async Task InitializeAsync()
    {
        try
        {
            await _albumDatabase.InitializeAsync();
            await RefreshAlbumsAsync();
            var loadedFromCache = await TryLoadFromCacheAsync();
            UpdateWatcher();

            if (loadedFromCache)
            {
                SetStatus($"Loaded {_allPhotos.Count} cached photo(s). Refreshing from disk in background...");
                _ = ScanAsync(backgroundRefresh: true);
            }
            else
            {
                await ScanAsync();
            }

            if (_settings.LastSelectedAlbumId is not null)
            {
                var album = _albums.FirstOrDefault(a => a.Id == _settings.LastSelectedAlbumId);
                if (album is not null)
                {
                    AlbumListBox.SelectedItem = album;
                }
            }
        }
        catch (Exception ex)
        {
            SetStatus($"Initialization failed: {ex.Message}");
        }
    }

    private async void MainWindow_Closing(object? sender, System.ComponentModel.CancelEventArgs e)
    {
        _fileWatcher.Dispose();
        await _albumDatabase.CloseAsync();
    }

    private void MainWindow_PreviewKeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (Keyboard.Modifiers == ModifierKeys.Control && e.Key == Key.C)
        {
            e.Handled = true;
            CopySelected_Click(this, new RoutedEventArgs());
            return;
        }

        if (Keyboard.Modifiers == ModifierKeys.Control && e.Key == Key.R)
        {
            e.Handled = true;
            _ = ScanAsync();
        }
    }

    private async void OpenSettings_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new SettingsWindow(
            _rootPath,
            _folderFilters,
            _settings.SortMode,
            _settings.ExportConflictPolicy,
            _settings.MetadataRefreshDays,
            _settings.EnableAutoWatcher)
        {
            Owner = this
        };

        if (dialog.ShowDialog() != true || !dialog.Saved)
        {
            return;
        }

        _rootPath = dialog.RootPath;
        _folderFilters = dialog.IncludedFolders;
        _settings.SortMode = dialog.SortMode;
        _settings.ExportConflictPolicy = dialog.ExportConflictPolicy;
        _settings.MetadataRefreshDays = dialog.MetadataRefreshDays;
        _settings.EnableAutoWatcher = dialog.EnableAutoWatcher;
        _settings.LastSelectedAlbumId = _activeAlbumId;

        SortComboBox.SelectedIndex = Math.Clamp((int)_settings.SortMode, 0, 2);
        SaveSettings();
        SetStatus("Settings saved.");

        await ScanAsync();
        UpdateWatcher();
    }

    private async void Scan_Click(object sender, RoutedEventArgs e)
    {
        await ScanAsync();
    }

    private async Task ScanAsync()
    {
        await ScanAsync(backgroundRefresh: false);
    }

    private async Task ScanAsync(bool backgroundRefresh)
    {
        if (_folderFilters.Count == 0)
        {
            SetStatus("No included folders configured. Open Settings to add folders.");
            return;
        }

        await _scanGate.WaitAsync();
        try
        {
            if (!backgroundRefresh)
            {
                SetStatus("Scanning photos...");
            }

            var folders = _folderFilters.ToList();
            var rootPath = _rootPath;
            var photos = await Task.Run(async () =>
            {
                var scanned = await _photoDiscoveryService.ScanFoldersAsync(folders, rootPath).ConfigureAwait(false);
                await UpsertScanCacheAsync(scanned).ConfigureAwait(false);
                return scanned;
            });
            _allPhotos.Clear();
            _allPhotos.AddRange(photos);

            if (_activeAlbumId is null)
            {
                await ApplyCurrentFilterAndSortAsync();
            }
            else
            {
                await ApplyAlbumFilterAsync(_activeAlbumId);
            }
            SetStatus(backgroundRefresh
                ? $"Background refresh completed. {Photos.Count} visible, {_allPhotos.Count} total."
                : $"Scan completed. {Photos.Count} photo(s) visible, {_allPhotos.Count} total.");
        }
        catch (Exception ex)
        {
            SetStatus($"Scan failed: {ex.Message}");
        }
        finally
        {
            _scanGate.Release();
        }
    }

    private async void CopySelected_Click(object sender, RoutedEventArgs e)
    {
        var selectedPhotos = PhotoGalleryListBox.SelectedItems.Cast<Photo>().ToList();
        if (selectedPhotos.Count == 0)
        {
            SetStatus("Select photos before copying.");
            return;
        }

        try
        {
            var copied = await _clipboardService.CopyPhotosAsync(selectedPhotos);
            SetStatus(copied == 0
                ? "No valid files were copied."
                : $"Copied {copied} file(s) to clipboard. Paste in File Explorer.");
        }
        catch (Exception ex)
        {
            SetStatus($"Copy failed: {ex.Message}");
        }
    }

    private void OpenSelected_Click(object sender, RoutedEventArgs e)
    {
        if (PhotoGalleryListBox.SelectedItem is not Photo photo)
        {
            SetStatus("Select a photo to open.");
            return;
        }

        if (!File.Exists(photo.LocalPath))
        {
            SetStatus("Selected file no longer exists.");
            return;
        }

        Process.Start(new ProcessStartInfo
        {
            FileName = photo.LocalPath,
            UseShellExecute = true
        });
        SetStatus($"Opened: {photo.FileName}");
    }

    private async void CreateAlbum_Click(object sender, RoutedEventArgs e)
    {
        var name = NewAlbumNameTextBox.Text?.Trim();
        if (string.IsNullOrWhiteSpace(name))
        {
            SetStatus("Enter an album name.");
            return;
        }

        var album = new Album
        {
            Name = name,
            CreatedBy = Environment.UserName,
            CreatedDate = DateTime.UtcNow,
            LastModifiedDate = DateTime.UtcNow,
            LastModifiedBy = Environment.UserName
        };

        try
        {
            await _albumDatabase.InsertAlbumAsync(album);
            NewAlbumNameTextBox.Text = string.Empty;
            await RefreshAlbumsAsync();
            AlbumListBox.SelectedItem = _albums.FirstOrDefault(a => a.Id == album.Id);
            SetStatus($"Album created: {name}");
        }
        catch (Exception ex)
        {
            SetStatus($"Create album failed: {ex.Message}");
        }
    }

    private async void RefreshAlbums_Click(object sender, RoutedEventArgs e)
    {
        await RefreshAlbumsAsync();
    }

    private async Task RefreshAlbumsAsync()
    {
        var albums = await _albumDatabase.GetAllAlbumsAsync();
        _albums.Clear();
        foreach (var album in albums.OrderBy(a => a.Name, StringComparer.OrdinalIgnoreCase))
        {
            _albums.Add(album);
        }

        if (_albums.Count > 0 && AlbumListBox.SelectedItem is null)
        {
            AlbumListBox.SelectedIndex = 0;
        }
    }

    private async void RenameAlbum_Click(object sender, RoutedEventArgs e)
    {
        if (AlbumListBox.SelectedItem is not Album album)
        {
            SetStatus("Select an album to rename.");
            return;
        }

        var newName = Interaction.InputBox("Enter new album name:", "Rename Album", album.Name)?.Trim();
        if (string.IsNullOrWhiteSpace(newName) || string.Equals(newName, album.Name, StringComparison.Ordinal))
        {
            return;
        }

        album.Name = newName;
        album.LastModifiedDate = DateTime.UtcNow;
        album.LastModifiedBy = Environment.UserName;
        await _albumDatabase.UpdateAlbumAsync(album);
        await RefreshAlbumsAsync();
        AlbumListBox.SelectedItem = _albums.FirstOrDefault(a => a.Id == album.Id);
        SetStatus($"Album renamed to '{newName}'.");
    }

    private async void DeleteAlbum_Click(object sender, RoutedEventArgs e)
    {
        if (AlbumListBox.SelectedItem is not Album album)
        {
            SetStatus("Select an album to delete.");
            return;
        }

        var result = System.Windows.MessageBox.Show(this,
            $"Delete album '{album.Name}'? (Photos are not deleted.)",
            "Delete Album",
            MessageBoxButton.YesNo,
            MessageBoxImage.Warning);

        if (result != MessageBoxResult.Yes)
        {
            return;
        }

        await _albumDatabase.DeleteAlbumAsync(album.Id);
        if (_activeAlbumId == album.Id)
        {
            _activeAlbumId = null;
        }
        await RefreshAlbumsAsync();
        await ApplyCurrentFilterAndSortAsync();
        SetStatus($"Deleted album '{album.Name}'.");
    }

    private async void AddSelectedToAlbum_Click(object sender, RoutedEventArgs e)
    {
        if (AlbumListBox.SelectedItem is not Album album)
        {
            SetStatus("Select an album first.");
            return;
        }

        var selected = PhotoGalleryListBox.SelectedItems.Cast<Photo>().ToList();
        if (selected.Count == 0)
        {
            SetStatus("Select photos to add to album.");
            return;
        }

        try
        {
            foreach (var photo in selected)
            {
                var reference = new AlbumPhotoReference
                {
                    OneDrivePhotoId = photo.OneDriveId,
                    LocalPath = photo.LocalPath,
                    FileHash = BuildLightweightFileHash(photo),
                    DateAdded = DateTime.UtcNow
                };
                await _albumDatabase.AddPhotoReferenceAsync(album.Id, reference);
            }

            if (_activeAlbumId == album.Id)
            {
                await ApplyCurrentFilterAndSortAsync();
            }

            SetStatus($"Added {selected.Count} photo(s) to album '{album.Name}'.");
        }
        catch (Exception ex)
        {
            SetStatus($"Add to album failed: {ex.Message}");
        }
    }

    private async void AlbumListBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (AlbumListBox.SelectedItem is not Album album)
        {
            return;
        }

        _activeAlbumId = album.Id;
        _settings.LastSelectedAlbumId = _activeAlbumId;
        SaveSettings();
        ShowAllButton.Visibility = Visibility.Visible;
        await ApplyAlbumFilterAsync(album.Id, album.Name);
    }

    private void ShowAllPhotos_Click(object sender, RoutedEventArgs e)
    {
        _activeAlbumId = null;
        _settings.LastSelectedAlbumId = null;
        SaveSettings();
        ShowAllButton.Visibility = Visibility.Collapsed;
        AlbumListBox.SelectedItem = null;
        _ = ApplyCurrentFilterAndSortAsync();
        SetStatus("Showing all scanned photos.");
    }

    private async void Export_Click(object sender, RoutedEventArgs e)
    {
        var candidates = PhotoGalleryListBox.SelectedItems.Cast<Photo>().ToList();
        if (candidates.Count == 0)
        {
            candidates = Photos.ToList();
        }

        if (candidates.Count == 0)
        {
            SetStatus("No photos available to export.");
            return;
        }

        using var dialog = new Forms.FolderBrowserDialog
        {
            Description = "Select export destination folder",
            UseDescriptionForTitle = true
        };

        if (dialog.ShowDialog() != Forms.DialogResult.OK || string.IsNullOrWhiteSpace(dialog.SelectedPath))
        {
            return;
        }

        var destination = dialog.SelectedPath;
        var policy = _settings.ExportConflictPolicy;
        ExportProgressBar.Visibility = Visibility.Visible;
        ExportProgressBar.Value = 0;
        SetStatus($"Exporting {candidates.Count} photo(s)...");

        var copied = 0;
        var skipped = 0;
        var failed = 0;
        var processed = 0;
        IProgress<int> progress = new Progress<int>(value => ExportProgressBar.Value = value);

        await Task.Run(() =>
        {
            foreach (var photo in candidates)
            {
                var source = photo.LocalPath;
                if (!File.Exists(source))
                {
                    skipped++;
                    processed++;
                    progress.Report(processed * 100 / candidates.Count);
                    continue;
                }

                var targetName = Path.GetFileName(source);
                var targetPath = Path.Combine(destination, targetName);

                try
                {
                    if (File.Exists(targetPath))
                    {
                        switch (policy)
                        {
                            case ExportConflictPolicy.Skip:
                                skipped++;
                                processed++;
                                progress.Report(processed * 100 / candidates.Count);
                                continue;
                            case ExportConflictPolicy.Overwrite:
                                break;
                            case ExportConflictPolicy.Rename:
                                targetPath = GetUniquePath(targetPath);
                                break;
                        }
                    }

                    File.Copy(source, targetPath, overwrite: policy == ExportConflictPolicy.Overwrite);
                    copied++;
                }
                catch
                {
                    failed++;
                }

                processed++;
                progress.Report(processed * 100 / candidates.Count);
            }
        });

        ExportProgressBar.Visibility = Visibility.Collapsed;
        SetStatus($"Export complete. Copied: {copied}, skipped: {skipped}, failed: {failed}. Policy: {policy}.");
    }

    private void SortComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (SortComboBox.SelectedIndex < 0)
        {
            return;
        }

        _settings.SortMode = (SortMode)SortComboBox.SelectedIndex;
        SaveSettings();
        _ = ApplyCurrentFilterAndSortAsync();
    }

    private void PhotoGalleryListBox_PreviewMouseMove(object sender, System.Windows.Input.MouseEventArgs e)
    {
        if (e.LeftButton != MouseButtonState.Pressed)
        {
            _dragStartPoint = e.GetPosition(PhotoGalleryListBox);
            _isDragging = false;
            return;
        }

        if (_isDragging)
        {
            return;
        }

        var current = e.GetPosition(PhotoGalleryListBox);
        if (Math.Abs(current.X - _dragStartPoint.X) < SystemParameters.MinimumHorizontalDragDistance &&
            Math.Abs(current.Y - _dragStartPoint.Y) < SystemParameters.MinimumVerticalDragDistance)
        {
            return;
        }

        var selectedPaths = PhotoGalleryListBox.SelectedItems.Cast<Photo>()
            .Select(photo => photo.LocalPath)
            .Where(File.Exists)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();

        if (selectedPaths.Length == 0)
        {
            return;
        }

        _isDragging = true;
        try
        {
            var data = new System.Windows.DataObject(System.Windows.DataFormats.FileDrop, selectedPaths);
            System.Windows.DragDrop.DoDragDrop(PhotoGalleryListBox, data, System.Windows.DragDropEffects.Copy);
            SetStatus($"Drag initiated for {selectedPaths.Length} file(s).");
        }
        finally
        {
            _isDragging = false;
        }
    }

    private void PhotoGalleryListBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        var photo = PhotoGalleryListBox.SelectedItem as Photo;
        if (photo is null)
        {
            SelectedPhotoImage.Source = null;
            SelectedPhotoNameText.Text = string.Empty;
            SelectedPhotoMetaText.Text = string.Empty;
            return;
        }

        SelectedPhotoNameText.Text = photo.FileName;
        SelectedPhotoMetaText.Text = $"Path: {photo.LocalPath}\nTaken: {photo.DateTaken:yyyy-MM-dd HH:mm:ss}\nModified: {photo.LastModifiedDateTime:yyyy-MM-dd HH:mm:ss}\nSize: {photo.FileSize:N0} bytes\nShared: {photo.IsShared}";
        SelectedPhotoImage.Source = BuildImageSource(photo.LocalPath);
    }

    private async Task ApplyCurrentFilterAndSortAsync()
    {
        List<Photo> baseSet;
        if (_activeAlbumId is null)
        {
            baseSet = _allPhotos.ToList();
            ShowAllButton.Visibility = Visibility.Collapsed;
        }
        else
        {
            baseSet = Photos.ToList();
        }

        await ReplaceVisiblePhotosAsync(SortPhotos(baseSet));
        SummaryTextBlock.Text = _activeAlbumId is null
            ? $"{Photos.Count} photo(s)"
            : $"{Photos.Count} photo(s) in album";
    }

    private async Task ApplyAlbumFilterAsync(string albumId, string? albumName = null)
    {
        var references = await _albumDatabase.GetAlbumPhotoReferencesAsync(albumId);
        var referenceMap = references.ToDictionary(r => r.OneDrivePhotoId, StringComparer.OrdinalIgnoreCase);
        var filtered = _allPhotos.Where(photo => referenceMap.ContainsKey(photo.OneDriveId)).ToList();
        var missingCount = references.Count - filtered.Count;

        await ReplaceVisiblePhotosAsync(SortPhotos(filtered));
        SummaryTextBlock.Text = $"{Photos.Count} photo(s) in album";

        var label = albumName ?? _albums.FirstOrDefault(a => a.Id == albumId)?.Name ?? albumId;
        if (missingCount > 0)
        {
            SetStatus($"Album '{label}' loaded: {filtered.Count} photo(s), {missingCount} broken link(s).");
        }
        else
        {
            SetStatus($"Album '{label}' loaded: {filtered.Count} photo(s).");
        }
    }

    private List<Photo> SortPhotos(List<Photo> photos)
    {
        return _settings.SortMode switch
        {
            SortMode.DateModified => photos.OrderByDescending(photo => photo.LastModifiedDateTime).ThenBy(photo => photo.FileName, StringComparer.OrdinalIgnoreCase).ToList(),
            SortMode.FileName => photos.OrderBy(photo => photo.FileName, StringComparer.OrdinalIgnoreCase).ToList(),
            _ => photos.OrderByDescending(photo => photo.DateTaken ?? photo.CreatedDateTime).ThenBy(photo => photo.FileName, StringComparer.OrdinalIgnoreCase).ToList()
        };
    }

    private async Task ReplaceVisiblePhotosAsync(List<Photo> items)
    {
        Photos.Clear();
        const int batchSize = 200;
        for (var index = 0; index < items.Count; index += batchSize)
        {
            var upper = Math.Min(index + batchSize, items.Count);
            for (var i = index; i < upper; i++)
            {
                Photos.Add(items[i]);
            }

            await System.Windows.Threading.Dispatcher.Yield(System.Windows.Threading.DispatcherPriority.Background);
        }
    }

    private void FileWatcher_Changed(object? sender, EventArgs e)
    {
        Dispatcher.InvokeAsync(async () =>
        {
            SetStatus("Detected file changes. Refreshing...");
            await ScanAsync(backgroundRefresh: true);
        });
    }

    private void UpdateWatcher()
    {
        if (_settings.EnableAutoWatcher)
        {
            _fileWatcher.SetWatchedFolders(_folderFilters);
        }
        else
        {
            _fileWatcher.SetWatchedFolders([]);
        }
    }

    private void LoadSettings()
    {
        var fallbackRoot = DetectDefaultOneDrivePath();
        _rootPath = fallbackRoot;
        _folderFilters = [fallbackRoot];
        _settings = new AppUiSettings
        {
            RootPath = fallbackRoot,
            IncludedFolders = [fallbackRoot]
        };

        if (!File.Exists(_settingsPath))
        {
            return;
        }

        try
        {
            var text = File.ReadAllText(_settingsPath);
            var settings = JsonSerializer.Deserialize<AppUiSettings>(text);
            if (settings is null)
            {
                return;
            }

            _settings = settings;

            if (!string.IsNullOrWhiteSpace(settings.RootPath))
            {
                _rootPath = settings.RootPath;
            }

            if (settings.IncludedFolders?.Count > 0)
            {
                _folderFilters = settings.IncludedFolders
                    .Where(path => !string.IsNullOrWhiteSpace(path))
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .ToList();
            }
        }
        catch
        {
            // Keep defaults when settings are invalid.
        }
    }

    private void SaveSettings()
    {
        _settings.RootPath = _rootPath;
        _settings.IncludedFolders = _folderFilters;

        var directory = Path.GetDirectoryName(_settingsPath);
        if (!string.IsNullOrWhiteSpace(directory))
        {
            Directory.CreateDirectory(directory);
        }

        var json = JsonSerializer.Serialize(_settings, new JsonSerializerOptions { WriteIndented = true });
        File.WriteAllText(_settingsPath, json);
    }

    private static string BuildSettingsPath()
    {
        var appData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        return Path.Combine(appData, "PhotoOneDrive", "ui-settings.json");
    }

    private static string DetectDefaultOneDrivePath()
    {
        const string preferredPath = @"D:\Data\onedrive";
        if (Directory.Exists(preferredPath))
        {
            return preferredPath;
        }

        var profilePath = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        var fallback = Path.Combine(profilePath, "OneDrive");
        return Directory.Exists(fallback) ? fallback : profilePath;
    }

    private static string BuildDatabasePath()
    {
        var basePath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "PhotoOneDrive");
        Directory.CreateDirectory(basePath);
        return Path.Combine(basePath, "album-library.db");
    }

    private static string BuildLightweightFileHash(Photo photo)
    {
        var stamp = $"{photo.LocalPath}|{photo.FileSize}|{photo.LastModifiedDateTime:O}";
        var bytes = System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(stamp));
        return Convert.ToHexString(bytes);
    }

    private static BitmapImage? BuildImageSource(string path)
    {
        if (!File.Exists(path))
        {
            return null;
        }

        try
        {
            var bitmap = new BitmapImage();
            bitmap.BeginInit();
            bitmap.CacheOption = BitmapCacheOption.OnLoad;
            bitmap.DecodePixelWidth = 600;
            bitmap.UriSource = new Uri(path, UriKind.Absolute);
            bitmap.EndInit();
            bitmap.Freeze();
            return bitmap;
        }
        catch
        {
            return null;
        }
    }

    private static string GetUniquePath(string path)
    {
        var directory = Path.GetDirectoryName(path) ?? string.Empty;
        var name = Path.GetFileNameWithoutExtension(path);
        var extension = Path.GetExtension(path);
        var counter = 1;
        var candidate = path;

        while (File.Exists(candidate))
        {
            candidate = Path.Combine(directory, $"{name} ({counter}){extension}");
            counter++;
        }

        return candidate;
    }

    private void SetStatus(string message)
    {
        StatusTextBlock.Text = message;
    }

    private async Task<bool> TryLoadFromCacheAsync()
    {
        var cachedPhotos = await _albumDatabase.GetAllCachedPhotosAsync();
        if (cachedPhotos.Count == 0)
        {
            return false;
        }

        _allPhotos.Clear();
        _allPhotos.AddRange(cachedPhotos
            .Select(MapCachedPhotoToPhoto)
            .Where(photo => !string.IsNullOrWhiteSpace(photo.LocalPath))
            .ToList());

        if (_activeAlbumId is null)
        {
            await ApplyCurrentFilterAndSortAsync();
        }
        else
        {
            await ApplyAlbumFilterAsync(_activeAlbumId);
        }

        return true;
    }

    private async Task UpsertScanCacheAsync(List<Photo> photos)
    {
        var existing = await _albumDatabase.GetAllCachedPhotosAsync().ConfigureAwait(false);
        var existingById = existing.ToDictionary(item => item.OneDriveId, StringComparer.OrdinalIgnoreCase);
        var currentIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var photo in photos)
        {
            currentIds.Add(photo.OneDriveId);
            var newCache = MapPhotoToCachedPhoto(photo);
            if (existingById.TryGetValue(photo.OneDriveId, out var oldCache) && !HasCacheMaterialChange(oldCache, newCache))
            {
                continue;
            }

            await _albumDatabase.UpsertCachedPhotoAsync(newCache).ConfigureAwait(false);
        }

        foreach (var staleId in existingById.Keys.Where(id => !currentIds.Contains(id)))
        {
            await _albumDatabase.DeleteCachedPhotoAsync(staleId).ConfigureAwait(false);
        }
    }

    private static Photo MapCachedPhotoToPhoto(CachedPhoto cached)
    {
        var metadata = TryBuildMetadataFromCache(cached);
        return new Photo
        {
            OneDriveId = cached.OneDriveId,
            LocalPath = cached.LocalPath,
            FileName = cached.FileName,
            FileSize = cached.FileSize,
            Sha256Hash = cached.Sha256Hash,
            DateTaken = cached.DateTaken,
            CreatedDateTime = cached.DateTaken ?? cached.LastModifiedDateTime,
            LastModifiedDateTime = cached.LastModifiedDateTime,
            IsShared = cached.IsShared,
            FolderPath = Path.GetDirectoryName(cached.LocalPath) ?? string.Empty,
            Metadata = metadata
        };
    }

    private static CachedPhoto MapPhotoToCachedPhoto(Photo photo)
    {
        var metadataState = photo.Metadata?.IsGraphMetadataLoaded == true ? "loaded" : "pending";
        var metadataJson = photo.Metadata?.IsGraphMetadataLoaded == true
            ? JsonSerializer.Serialize(photo.Metadata)
            : null;

        return new CachedPhoto
        {
            OneDriveId = photo.OneDriveId,
            LocalPath = photo.LocalPath,
            FileName = photo.FileName,
            FileSize = photo.FileSize,
            Sha256Hash = string.IsNullOrWhiteSpace(photo.Sha256Hash) ? BuildLightweightFileHash(photo) : photo.Sha256Hash,
            LastModifiedDateTime = photo.LastModifiedDateTime,
            DateTaken = photo.DateTaken,
            IsShared = photo.IsShared,
            CacheTimestamp = DateTime.UtcNow,
            MetadataState = metadataState,
            MetadataLastSyncUtc = photo.Metadata?.GraphMetadataLastRefreshedUtc,
            MetadataCTag = photo.Metadata?.CTag,
            MetadataJson = metadataJson
        };
    }

    private static bool HasCacheMaterialChange(CachedPhoto existing, CachedPhoto current)
    {
        return !string.Equals(existing.LocalPath, current.LocalPath, StringComparison.OrdinalIgnoreCase) ||
               !string.Equals(existing.FileName, current.FileName, StringComparison.Ordinal) ||
               existing.FileSize != current.FileSize ||
               existing.LastModifiedDateTime != current.LastModifiedDateTime ||
               existing.DateTaken != current.DateTaken ||
               existing.IsShared != current.IsShared ||
               !string.Equals(existing.MetadataState, current.MetadataState, StringComparison.OrdinalIgnoreCase) ||
               existing.MetadataLastSyncUtc != current.MetadataLastSyncUtc ||
               !string.Equals(existing.MetadataCTag, current.MetadataCTag, StringComparison.Ordinal) ||
               !string.Equals(existing.MetadataJson, current.MetadataJson, StringComparison.Ordinal);
    }

    private static PhotoMetadata? TryBuildMetadataFromCache(CachedPhoto cached)
    {
        if (string.Equals(cached.MetadataState, "loaded", StringComparison.OrdinalIgnoreCase) &&
            !string.IsNullOrWhiteSpace(cached.MetadataJson))
        {
            try
            {
                var deserialized = JsonSerializer.Deserialize<PhotoMetadata>(cached.MetadataJson);
                if (deserialized is not null)
                {
                    if (string.IsNullOrWhiteSpace(deserialized.GraphMetadataSource))
                    {
                        deserialized.GraphMetadataSource = "cache";
                    }

                    return deserialized;
                }
            }
            catch
            {
                // Fall back to placeholder metadata below.
            }
        }

        return new PhotoMetadata
        {
            IsGraphMetadataLoaded = string.Equals(cached.MetadataState, "loaded", StringComparison.OrdinalIgnoreCase),
            GraphMetadataLastRefreshedUtc = cached.MetadataLastSyncUtc,
            GraphMetadataSource = "cache-placeholder",
            CTag = cached.MetadataCTag
        };
    }

    private sealed class AppUiSettings
    {
        public string RootPath { get; set; } = string.Empty;
        public List<string> IncludedFolders { get; set; } = [];
        public SortMode SortMode { get; set; } = SortMode.DateTaken;
        public int MetadataRefreshDays { get; set; } = 7;
        public ExportConflictPolicy ExportConflictPolicy { get; set; } = ExportConflictPolicy.Rename;
        public bool EnableAutoWatcher { get; set; } = true;
        public string? LastSelectedAlbumId { get; set; }
    }
}

public enum SortMode
{
    DateTaken = 0,
    DateModified = 1,
    FileName = 2
}

public enum ExportConflictPolicy
{
    Skip = 0,
    Overwrite = 1,
    Rename = 2
}
