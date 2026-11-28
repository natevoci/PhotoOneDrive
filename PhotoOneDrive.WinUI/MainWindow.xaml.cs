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
using PhotoOneDrive.Core.Services;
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
    private readonly IAuthenticationService _authenticationService;
    private readonly GraphMetadataService _graphMetadataService;
    private readonly IMetadataCacheService _metadataCacheService;

    private readonly string _settingsPath;
    private readonly ObservableCollection<Album> _albums = [];
    private readonly ObservableCollection<AlbumFolderOption> _albumFolders = [];
    private readonly List<Photo> _allPhotos = [];
    private readonly System.Windows.Threading.DispatcherTimer _slideshowTimer = new();

    public ObservableCollection<Photo> Photos { get; } = [];

    private string _rootPath = string.Empty;
    private List<string> _folderFilters = [];
    private string? _activeAlbumId;
    private System.Windows.Point _dragStartPoint;
    private bool _isDragging;
    private bool _isFirstRun;
    private CancellationTokenSource? _metadataLoadCts;

    public MainWindow()
    {
        InitializeComponent();
        Closing += MainWindow_Closing;
        PreviewKeyDown += MainWindow_PreviewKeyDown;
        DataContext = this;

        _settingsPath = BuildSettingsPath();
        LoadSettings();

        _albumDatabase = new SqliteAlbumDatabase(BuildDatabasePath());
        _authenticationService = new MsalAuthenticationService(() => BuildConfiguration.OneDriveGraphClientId);
        _authenticationService.AuthenticationChanged += AuthenticationService_AuthenticationChanged;
        _graphMetadataService = new GraphMetadataService(_authenticationService, () => _rootPath);
        _metadataCacheService = new SqliteMetadataCacheService(_albumDatabase, () => TimeSpan.FromDays(Math.Max(1, _settings.MetadataRefreshDays)));
        AlbumListBox.ItemsSource = _albums;
        AlbumFolderComboBox.ItemsSource = _albumFolders;
        AlbumFolderFilterComboBox.ItemsSource = _albumFolders;

        SortComboBox.SelectedIndex = Math.Clamp((int)_settings.SortMode, 0, 2);
        PhotoGalleryListBox.SelectionChanged += PhotoGalleryListBox_SelectionChanged;
        _fileWatcher.Changed += FileWatcher_Changed;
        _slideshowTimer.Interval = TimeSpan.FromSeconds(4);
        _slideshowTimer.Tick += (_, _) => MoveSelection(1);

        _ = InitializeAsync();
    }

    private AppUiSettings _settings = new();

    private async Task InitializeAsync()
    {
        try
        {
            if (!BuildConfiguration.IsGraphClientIdConfigured)
            {
                AppLogger.Warn("Startup validation failed: Graph client ID is missing.");
                SignInButton.IsEnabled = false;
                AuthStatusTextBlock.Text = "App not configured";
                SetStatus(BuildConfiguration.MissingClientIdMessage);
                System.Windows.MessageBox.Show(this,
                    $"{BuildConfiguration.MissingClientIdMessage}\n\nSet OneDriveGraphClientId for local builds or ONEDRIVE_GRAPH_CLIENT_ID in CI.",
                    "Configuration required",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);
            }

            await _albumDatabase.InitializeAsync();
            await RefreshAlbumFoldersAsync();
            await RefreshAlbumsAsync();
            ThumbnailCacheService.Configure(_settings.ThumbnailSize, _settings.ThumbnailCacheLimit);
            if (BuildConfiguration.IsGraphClientIdConfigured)
            {
                await _authenticationService.TryLoadSavedAccountAsync();
            }
            UpdateAuthenticationUi();

            if (_isFirstRun)
            {
                Dispatcher.Invoke(() =>
                {
                    var intro = System.Windows.MessageBox.Show(this,
                        "Welcome to Photo OneDrive. Configure folders and authentication now?",
                        "First Run Setup",
                        MessageBoxButton.YesNo,
                        MessageBoxImage.Information);
                    if (intro == MessageBoxResult.Yes)
                    {
                        OpenSettings_Click(this, new RoutedEventArgs());
                    }
                });
            }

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
            AppLogger.Error("Initialization failed.", ex);
            SetStatus($"Initialization failed: {ex.Message}");
        }
    }

    private async void MainWindow_Closing(object? sender, System.ComponentModel.CancelEventArgs e)
    {
        _authenticationService.AuthenticationChanged -= AuthenticationService_AuthenticationChanged;
        _metadataLoadCts?.Cancel();
        _metadataLoadCts?.Dispose();
        _slideshowTimer.Stop();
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

    private async void SignIn_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var account = await _authenticationService.AuthenticateAsync();
            if (account is null)
            {
                SetStatus("Sign in was not completed.");
                return;
            }

            SetStatus($"Signed in as {account.DisplayName}.");
            UpdateAuthenticationUi();
        }
        catch (Exception ex)
        {
            AppLogger.Error("Sign in failed.", ex);
            SetStatus($"Sign in failed: {ex.Message}");
        }
    }

    private async void SignOut_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            await _authenticationService.LogoutAsync();
            UpdateAuthenticationUi();
            SetStatus("Signed out.");
        }
        catch (Exception ex)
        {
            AppLogger.Error("Sign out failed.", ex);
            SetStatus($"Sign out failed: {ex.Message}");
        }
    }

    private async void LoadMetadataForSelection_Click(object sender, RoutedEventArgs e)
    {
        if (PhotoGalleryListBox.SelectedItem is not Photo photo)
        {
            SetStatus("Select a photo first.");
            return;
        }

        await EnsureMetadataForPhotoAsync(photo, forceRefresh: true);
        UpdateSelectionDetails();
    }

    private void AuthenticationService_AuthenticationChanged(object? sender, AuthenticationChangedEventArgs e)
    {
        Dispatcher.Invoke(UpdateAuthenticationUi);
    }

    private void UpdateAuthenticationUi()
    {
        if (!BuildConfiguration.IsGraphClientIdConfigured)
        {
            AuthStatusTextBlock.Text = "Graph client ID missing";
            SignInButton.IsEnabled = false;
            SignOutButton.IsEnabled = false;
            return;
        }

        var account = _authenticationService.CurrentAccount;
        var signedIn = account is not null;
        AuthStatusTextBlock.Text = signedIn
            ? $"Signed in: {account!.DisplayName}"
            : "Not signed in";
        SignInButton.IsEnabled = !signedIn;
        SignOutButton.IsEnabled = signedIn;
    }

    private async void OpenSettings_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new SettingsWindow(
            _rootPath,
            _folderFilters,
            _settings.SortMode,
            _settings.ExportConflictPolicy,
            _settings.MetadataRefreshDays,
            _settings.EnableAutoWatcher,
            _settings.ThumbnailSize,
            _settings.ThumbnailCacheLimit)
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
        _settings.ThumbnailSize = dialog.ThumbnailSize;
        _settings.ThumbnailCacheLimit = dialog.ThumbnailCacheLimit;
        _settings.LastSelectedAlbumId = _activeAlbumId;

        ThumbnailCacheService.Configure(_settings.ThumbnailSize, _settings.ThumbnailCacheLimit);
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
            AppLogger.Error("Scan failed.", ex);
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
            AppLogger.Error("Copy selected failed.", ex);
            SetStatus($"Copy failed: {ex.Message}");
        }
    }

    private async void MoveSelected_Click(object sender, RoutedEventArgs e)
    {
        var selectedPhotos = PhotoGalleryListBox.SelectedItems.Cast<Photo>().ToList();
        if (selectedPhotos.Count == 0)
        {
            SetStatus("Select photos to move.");
            return;
        }

        using var dialog = new Forms.FolderBrowserDialog
        {
            Description = "Select destination folder for move",
            UseDescriptionForTitle = true
        };

        if (dialog.ShowDialog() != Forms.DialogResult.OK || string.IsNullOrWhiteSpace(dialog.SelectedPath))
        {
            return;
        }

        var moved = 0;
        var skipped = 0;
        foreach (var photo in selectedPhotos)
        {
            try
            {
                if (!File.Exists(photo.LocalPath))
                {
                    skipped++;
                    continue;
                }

                var destination = Path.Combine(dialog.SelectedPath, Path.GetFileName(photo.LocalPath));
                if (File.Exists(destination))
                {
                    skipped++;
                    continue;
                }

                File.Move(photo.LocalPath, destination);
                moved++;
            }
            catch
            {
                skipped++;
            }
        }

        SetStatus($"Move complete. Moved: {moved}, skipped: {skipped}.");
        await ScanAsync(backgroundRefresh: true);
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

    private void PrevPhoto_Click(object sender, RoutedEventArgs e)
    {
        MoveSelection(-1);
    }

    private void NextPhoto_Click(object sender, RoutedEventArgs e)
    {
        MoveSelection(1);
    }

    private void SlideshowToggle_Click(object sender, RoutedEventArgs e)
    {
        if (_slideshowTimer.IsEnabled)
        {
            _slideshowTimer.Stop();
            SlideshowToggleButton.Content = "Start Slideshow";
            SetStatus("Slideshow stopped.");
        }
        else
        {
            _slideshowTimer.Start();
            SlideshowToggleButton.Content = "Stop Slideshow";
            SetStatus("Slideshow started.");
        }
    }

    private void ZoomSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        DetailImageScaleTransform.ScaleX = e.NewValue;
        DetailImageScaleTransform.ScaleY = e.NewValue;
    }

    private void MoveSelection(int delta)
    {
        if (Photos.Count == 0)
        {
            return;
        }

        var current = PhotoGalleryListBox.SelectedIndex;
        if (current < 0)
        {
            current = 0;
        }

        var next = current + delta;
        if (next >= Photos.Count)
        {
            next = 0;
        }
        else if (next < 0)
        {
            next = Photos.Count - 1;
        }

        PhotoGalleryListBox.SelectedIndex = next;
        PhotoGalleryListBox.ScrollIntoView(PhotoGalleryListBox.SelectedItem);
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
            ParentId = AlbumFolderComboBox.SelectedValue as string,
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
            AppLogger.Error("Create album failed.", ex);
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
        var folderFilterId = AlbumFolderFilterComboBox.SelectedValue as string;
        if (!string.IsNullOrWhiteSpace(folderFilterId))
        {
            albums = albums.Where(a => string.Equals(a.ParentId, folderFilterId, StringComparison.OrdinalIgnoreCase)).ToList();
        }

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

    private async Task RefreshAlbumFoldersAsync()
    {
        var folders = await _albumDatabase.GetAllAlbumFoldersAsync();
        var options = new List<AlbumFolderOption>
        {
            new() { Id = null, Name = "(No folder)" }
        };

        options.AddRange(folders
            .OrderBy(folder => folder.Name, StringComparer.OrdinalIgnoreCase)
            .Select(folder => new AlbumFolderOption { Id = folder.Id, Name = folder.Name }));

        var selectedCreate = AlbumFolderComboBox.SelectedValue as string;
        var selectedFilter = AlbumFolderFilterComboBox.SelectedValue as string;

        _albumFolders.Clear();
        foreach (var option in options)
        {
            _albumFolders.Add(option);
        }

        AlbumFolderComboBox.SelectedValue = selectedCreate;
        AlbumFolderFilterComboBox.SelectedValue = selectedFilter;

        if (AlbumFolderComboBox.SelectedIndex < 0)
        {
            AlbumFolderComboBox.SelectedIndex = 0;
        }

        if (AlbumFolderFilterComboBox.SelectedIndex < 0)
        {
            AlbumFolderFilterComboBox.SelectedIndex = 0;
        }
    }

    private async void CreateAlbumFolder_Click(object sender, RoutedEventArgs e)
    {
        var name = Interaction.InputBox("Album folder name:", "Create Album Folder", string.Empty)?.Trim();
        if (string.IsNullOrWhiteSpace(name))
        {
            return;
        }

        var folder = new AlbumFolder
        {
            Name = name,
            CreatedDate = DateTime.UtcNow
        };

        await _albumDatabase.InsertAlbumFolderAsync(folder);
        await RefreshAlbumFoldersAsync();
        AlbumFolderComboBox.SelectedValue = folder.Id;
        AlbumFolderFilterComboBox.SelectedValue = folder.Id;
        await RefreshAlbumsAsync();
        SetStatus($"Created album folder '{name}'.");
    }

    private async void RenameAlbumFolder_Click(object sender, RoutedEventArgs e)
    {
        var selectedId = AlbumFolderFilterComboBox.SelectedValue as string;
        if (string.IsNullOrWhiteSpace(selectedId))
        {
            SetStatus("Select a folder in the filter dropdown to rename.");
            return;
        }

        var folder = await _albumDatabase.GetAlbumFolderAsync(selectedId);
        if (folder is null)
        {
            return;
        }

        var newName = Interaction.InputBox("New folder name:", "Rename Album Folder", folder.Name)?.Trim();
        if (string.IsNullOrWhiteSpace(newName))
        {
            return;
        }

        folder.Name = newName;
        await _albumDatabase.UpdateAlbumFolderAsync(folder);
        await RefreshAlbumFoldersAsync();
        AlbumFolderComboBox.SelectedValue = selectedId;
        AlbumFolderFilterComboBox.SelectedValue = selectedId;
        await RefreshAlbumsAsync();
        SetStatus($"Renamed folder to '{newName}'.");
    }

    private async void DeleteAlbumFolder_Click(object sender, RoutedEventArgs e)
    {
        var selectedId = AlbumFolderFilterComboBox.SelectedValue as string;
        if (string.IsNullOrWhiteSpace(selectedId))
        {
            SetStatus("Select a folder in the filter dropdown to delete.");
            return;
        }

        var folder = await _albumDatabase.GetAlbumFolderAsync(selectedId);
        if (folder is null)
        {
            return;
        }

        var result = System.Windows.MessageBox.Show(this,
            $"Delete folder '{folder.Name}'? Albums in it will move to top level.",
            "Delete Album Folder",
            MessageBoxButton.YesNo,
            MessageBoxImage.Warning);
        if (result != MessageBoxResult.Yes)
        {
            return;
        }

        var albums = await _albumDatabase.GetAlbumsInFolderAsync(selectedId);
        foreach (var album in albums)
        {
            album.ParentId = null;
            album.LastModifiedDate = DateTime.UtcNow;
            album.LastModifiedBy = Environment.UserName;
            await _albumDatabase.UpdateAlbumAsync(album);
        }

        await _albumDatabase.DeleteAlbumFolderAsync(selectedId);
        await RefreshAlbumFoldersAsync();
        AlbumFolderComboBox.SelectedIndex = 0;
        AlbumFolderFilterComboBox.SelectedIndex = 0;
        await RefreshAlbumsAsync();
        SetStatus($"Deleted folder '{folder.Name}'.");
    }

    private async void MoveAlbumToFolder_Click(object sender, RoutedEventArgs e)
    {
        if (AlbumListBox.SelectedItem is not Album album)
        {
            SetStatus("Select an album to move.");
            return;
        }

        album.ParentId = AlbumFolderComboBox.SelectedValue as string;
        album.LastModifiedDate = DateTime.UtcNow;
        album.LastModifiedBy = Environment.UserName;
        await _albumDatabase.UpdateAlbumAsync(album);
        await RefreshAlbumsAsync();
        AlbumListBox.SelectedItem = _albums.FirstOrDefault(a => a.Id == album.Id);
        SetStatus($"Moved album '{album.Name}'.");
    }

    private async void AlbumFolderFilterComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!IsLoaded)
        {
            return;
        }

        await RefreshAlbumsAsync();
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
            AppLogger.Error("Add selected to album failed.", ex);
            SetStatus($"Add to album failed: {ex.Message}");
        }
    }

    private async void ValidateAlbumLinks_Click(object sender, RoutedEventArgs e)
    {
        if (AlbumListBox.SelectedItem is not Album album)
        {
            SetStatus("Select an album first.");
            return;
        }

        var references = await _albumDatabase.GetAlbumPhotoReferencesAsync(album.Id);
        var broken = 0;
        foreach (var reference in references)
        {
            var isBroken = !File.Exists(reference.LocalPath);
            if (reference.IsBroken != isBroken)
            {
                reference.IsBroken = isBroken;
                await _albumDatabase.UpdatePhotoReferenceAsync(album.Id, reference);
            }

            if (isBroken)
            {
                broken++;
            }
        }

        await ApplyAlbumFilterAsync(album.Id, album.Name);
        SetStatus($"Validation complete. Broken links: {broken}.");
    }

    private async void RelinkBrokenLinks_Click(object sender, RoutedEventArgs e)
    {
        if (AlbumListBox.SelectedItem is not Album album)
        {
            SetStatus("Select an album first.");
            return;
        }

        var references = await _albumDatabase.GetAlbumPhotoReferencesAsync(album.Id);
        var brokenReferences = references.Where(reference => reference.IsBroken || !File.Exists(reference.LocalPath)).ToList();
        if (brokenReferences.Count == 0)
        {
            SetStatus("No broken links to relink.");
            return;
        }

        var relinked = 0;
        foreach (var broken in brokenReferences)
        {
            var filename = Path.GetFileName(broken.LocalPath);
            var candidate = _allPhotos.FirstOrDefault(photo =>
                string.Equals(photo.FileName, filename, StringComparison.OrdinalIgnoreCase));

            if (candidate is null)
            {
                continue;
            }

            await _albumDatabase.RemovePhotoReferenceAsync(album.Id, broken.OneDrivePhotoId);
            await _albumDatabase.AddPhotoReferenceAsync(album.Id, new AlbumPhotoReference
            {
                OneDrivePhotoId = candidate.OneDriveId,
                LocalPath = candidate.LocalPath,
                FileHash = BuildLightweightFileHash(candidate),
                DateAdded = broken.DateAdded,
                Notes = broken.Notes,
                IsBroken = false
            });
            relinked++;
        }

        await ApplyAlbumFilterAsync(album.Id, album.Name);
        SetStatus($"Relink complete. Relinked {relinked}/{brokenReferences.Count} broken references.");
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
        UpdateSelectionDetails();
        if (PhotoGalleryListBox.SelectedItem is Photo selected)
        {
            _ = EnsureMetadataForPhotoAsync(selected, forceRefresh: false);
        }
    }

    private void UpdateSelectionDetails()
    {
        var photo = PhotoGalleryListBox.SelectedItem as Photo;
        if (photo is null)
        {
            SelectedPhotoImage.Source = null;
            SelectedPhotoNameText.Text = string.Empty;
            SelectedPhotoMetaText.Text = string.Empty;
            return;
        }

        ZoomSlider.Value = 1;
        SelectedPhotoNameText.Text = photo.FileName;
        var tags = photo.Metadata?.Tags?.Select(tag => tag.LocalizedName).Where(tag => !string.IsNullOrWhiteSpace(tag)).Take(8).ToList() ?? [];
        var tagText = tags.Count > 0 ? string.Join(", ", tags) : "(none)";
        var graphState = photo.Metadata?.IsGraphMetadataLoaded == true ? "Loaded" : "Not loaded";
        SelectedPhotoMetaText.Text = $"Path: {photo.LocalPath}\nTaken: {photo.DateTaken:yyyy-MM-dd HH:mm:ss}\nModified: {photo.LastModifiedDateTime:yyyy-MM-dd HH:mm:ss}\nSize: {photo.FileSize:N0} bytes\nShared: {photo.IsShared}\nGraph metadata: {graphState}\nTags: {tagText}";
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
            _isFirstRun = true;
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

            _isFirstRun = false;
        }
        catch
        {
            // Keep defaults when settings are invalid.
            _isFirstRun = true;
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

    private async Task EnsureMetadataForPhotoAsync(Photo photo, bool forceRefresh)
    {
        if (!_authenticationService.IsAuthenticated)
        {
            return;
        }

        var needsRefresh = forceRefresh ||
                           photo.Metadata is null ||
                           !photo.Metadata.IsGraphMetadataLoaded ||
                           !photo.Metadata.GraphMetadataLastRefreshedUtc.HasValue ||
                           DateTime.UtcNow - photo.Metadata.GraphMetadataLastRefreshedUtc.Value > TimeSpan.FromDays(Math.Max(1, _settings.MetadataRefreshDays));

        if (!needsRefresh)
        {
            return;
        }

        if (!forceRefresh && !string.IsNullOrWhiteSpace(photo.OneDriveId))
        {
            var cachedMetadata = await _metadataCacheService.GetAsync(photo.OneDriveId);
            if (cachedMetadata is not null)
            {
                photo.Metadata = cachedMetadata;
                Dispatcher.Invoke(UpdateSelectionDetails);
                return;
            }
        }

        _metadataLoadCts?.Cancel();
        _metadataLoadCts?.Dispose();
        _metadataLoadCts = new CancellationTokenSource();
        var token = _metadataLoadCts.Token;

        try
        {
            var lookup = await _graphMetadataService.GetPhotoMetadataByPathAsync(photo.LocalPath, token);
            if (lookup is null || token.IsCancellationRequested)
            {
                return;
            }

            photo.OneDriveId = lookup.OneDriveId;
            photo.IsShared = photo.IsShared || lookup.IsShared;
            photo.Metadata = lookup.Metadata;
            await _metadataCacheService.SetAsync(photo.OneDriveId, lookup.Metadata, token);
            await _albumDatabase.UpsertCachedPhotoAsync(MapPhotoToCachedPhoto(photo));
            Dispatcher.Invoke(UpdateSelectionDetails);
        }
        catch (Exception ex)
        {
            AppLogger.Error("Graph metadata load failed.", ex);
            SetStatus($"Metadata load failed: {ex.Message}");
        }
    }

    private sealed class AlbumFolderOption
    {
        public string? Id { get; init; }
        public string Name { get; init; } = string.Empty;
    }

    private sealed class AppUiSettings
    {
        public string RootPath { get; set; } = string.Empty;
        public List<string> IncludedFolders { get; set; } = [];
        public SortMode SortMode { get; set; } = SortMode.DateTaken;
        public int MetadataRefreshDays { get; set; } = 7;
        public int ThumbnailSize { get; set; } = 320;
        public int ThumbnailCacheLimit { get; set; } = 15000;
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
