using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Input;
using PhotoOneDrive.Core.Models;
using PhotoOneDrive.Data;
using PhotoOneDrive.WinUI.Services;

namespace PhotoOneDrive.WinUI;

public partial class MainWindow : Window
{
    private readonly LocalPhotoDiscoveryService _photoDiscoveryService = new();
    private readonly ExplorerClipboardService _clipboardService = new();
    private readonly IAlbumDatabase _albumDatabase;

    private readonly string _settingsPath;
    private readonly ObservableCollection<Album> _albums = [];

    public ObservableCollection<Photo> Photos { get; } = [];

    private string _rootPath = string.Empty;
    private List<string> _folderFilters = [];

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

        _ = InitializeAsync();
    }

    private async Task InitializeAsync()
    {
        try
        {
            await _albumDatabase.InitializeAsync();
            await RefreshAlbumsAsync();
            await ScanAsync();
        }
        catch (Exception ex)
        {
            SetStatus($"Initialization failed: {ex.Message}");
        }
    }

    private async void MainWindow_Closing(object? sender, System.ComponentModel.CancelEventArgs e)
    {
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
        var dialog = new SettingsWindow(_rootPath, _folderFilters)
        {
            Owner = this
        };

        if (dialog.ShowDialog() != true || !dialog.Saved)
        {
            return;
        }

        _rootPath = dialog.RootPath;
        _folderFilters = dialog.IncludedFolders;
        SaveSettings();
        SetStatus("Settings saved.");
        await ScanAsync();
    }

    private async void Scan_Click(object sender, RoutedEventArgs e)
    {
        await ScanAsync();
    }

    private async Task ScanAsync()
    {
        if (_folderFilters.Count == 0)
        {
            SetStatus("No included folders configured. Open Settings to add folders.");
            return;
        }

        SetStatus("Scanning photos...");
        try
        {
            var photos = await _photoDiscoveryService.ScanFoldersAsync(_folderFilters, _rootPath);
            Photos.Clear();
            foreach (var photo in photos)
            {
                Photos.Add(photo);
            }

            SummaryTextBlock.Text = $"{Photos.Count} photo(s)";
            SetStatus($"Scan completed. {photos.Count} photo(s) found.");
        }
        catch (Exception ex)
        {
            SetStatus($"Scan failed: {ex.Message}");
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
        foreach (var album in albums)
        {
            _albums.Add(album);
        }

        if (AlbumListBox.SelectedItem is null && _albums.Count > 0)
        {
            AlbumListBox.SelectedIndex = 0;
        }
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

            SetStatus($"Added {selected.Count} photo(s) to album '{album.Name}'.");
        }
        catch (Exception ex)
        {
            SetStatus($"Add to album failed: {ex.Message}");
        }
    }

    private void AlbumListBox_SelectionChanged(object sender, System.Windows.Controls.SelectionChangedEventArgs e)
    {
        // Reserved for next iteration (album-filtered gallery mode).
    }

    private void LoadSettings()
    {
        var fallbackRoot = DetectDefaultOneDrivePath();
        _rootPath = fallbackRoot;
        _folderFilters = [fallbackRoot];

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
        var directory = Path.GetDirectoryName(_settingsPath);
        if (!string.IsNullOrWhiteSpace(directory))
        {
            Directory.CreateDirectory(directory);
        }

        var settings = new AppUiSettings
        {
            RootPath = _rootPath,
            IncludedFolders = _folderFilters
        };

        var json = JsonSerializer.Serialize(settings, new JsonSerializerOptions { WriteIndented = true });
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

    private void SetStatus(string message)
    {
        StatusTextBlock.Text = message;
    }

    private sealed class AppUiSettings
    {
        public string RootPath { get; set; } = string.Empty;
        public List<string> IncludedFolders { get; set; } = [];
    }
}
