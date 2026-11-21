using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Input;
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

    private readonly ObservableCollection<string> _folderFilters = [];
    private readonly ObservableCollection<Photo> _photos = [];
    private readonly ObservableCollection<Album> _albums = [];
    private readonly ObservableCollection<Photo> _selectedAlbumPhotos = [];

    public MainWindow()
    {
        InitializeComponent();
        Closing += MainWindow_Closing;
        PreviewKeyDown += MainWindow_PreviewKeyDown;

        RootPathTextBox.Text = DetectDefaultOneDrivePath();
        _folderFilters.Add(RootPathTextBox.Text);

        FolderListBox.ItemsSource = _folderFilters;
        FolderListBox.SelectedItems.Add(RootPathTextBox.Text);

        PhotoGrid.ItemsSource = _photos;
        AlbumListBox.ItemsSource = _albums;
        AlbumPhotosListBox.ItemsSource = _selectedAlbumPhotos;

        _albumDatabase = new SqliteAlbumDatabase(BuildDatabasePath(RootPathTextBox.Text));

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

    private void BrowseRoot_Click(object sender, RoutedEventArgs e)
    {
        using var dialog = new Forms.FolderBrowserDialog
        {
            Description = "Select OneDrive root folder",
            UseDescriptionForTitle = true
        };

        if (dialog.ShowDialog() != Forms.DialogResult.OK || string.IsNullOrWhiteSpace(dialog.SelectedPath))
        {
            return;
        }

        RootPathTextBox.Text = dialog.SelectedPath;
        if (!_folderFilters.Contains(dialog.SelectedPath, StringComparer.OrdinalIgnoreCase))
        {
            _folderFilters.Add(dialog.SelectedPath);
        }

        FolderListBox.SelectedItems.Clear();
        FolderListBox.SelectedItems.Add(dialog.SelectedPath);
        SetStatus($"Root folder updated: {dialog.SelectedPath}");
    }

    private void AddFolder_Click(object sender, RoutedEventArgs e)
    {
        using var dialog = new Forms.FolderBrowserDialog
        {
            Description = "Add folder filter",
            UseDescriptionForTitle = true
        };

        if (dialog.ShowDialog() != Forms.DialogResult.OK || string.IsNullOrWhiteSpace(dialog.SelectedPath))
        {
            return;
        }

        if (!_folderFilters.Contains(dialog.SelectedPath, StringComparer.OrdinalIgnoreCase))
        {
            _folderFilters.Add(dialog.SelectedPath);
        }

        FolderListBox.SelectedItems.Add(dialog.SelectedPath);
        SetStatus($"Added folder filter: {dialog.SelectedPath}");
    }

    private void RemoveFolder_Click(object sender, RoutedEventArgs e)
    {
        var selected = FolderListBox.SelectedItems.Cast<string>().ToList();
        if (selected.Count == 0)
        {
            SetStatus("Select folder filters to remove.");
            return;
        }

        foreach (var folder in selected)
        {
            _folderFilters.Remove(folder);
        }

        SetStatus($"Removed {selected.Count} folder filter(s).");
    }

    private async void Scan_Click(object sender, RoutedEventArgs e)
    {
        await ScanAsync();
    }

    private async Task ScanAsync()
    {
        var selectedFolders = FolderListBox.SelectedItems.Cast<string>().ToList();
        if (selectedFolders.Count == 0)
        {
            selectedFolders = _folderFilters.ToList();
        }

        if (selectedFolders.Count == 0)
        {
            SetStatus("No folders selected to scan.");
            return;
        }

        SetStatus("Scanning photos...");
        try
        {
            var photos = await _photoDiscoveryService.ScanFoldersAsync(selectedFolders);
            _photos.Clear();
            foreach (var photo in photos)
            {
                _photos.Add(photo);
            }

            SetStatus($"Scan completed. {photos.Count} photo(s) found.");
        }
        catch (Exception ex)
        {
            SetStatus($"Scan failed: {ex.Message}");
        }
    }

    private async void CopySelected_Click(object sender, RoutedEventArgs e)
    {
        var selectedPhotos = PhotoGrid.SelectedItems.Cast<Photo>().ToList();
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
        if (PhotoGrid.SelectedItem is not Photo photo)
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

        var selected = PhotoGrid.SelectedItems.Cast<Photo>().ToList();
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

            await LoadSelectedAlbumPhotosAsync(album);
            SetStatus($"Added {selected.Count} photo(s) to album '{album.Name}'.");
        }
        catch (Exception ex)
        {
            SetStatus($"Add to album failed: {ex.Message}");
        }
    }

    private async void AlbumListBox_SelectionChanged(object sender, System.Windows.Controls.SelectionChangedEventArgs e)
    {
        if (AlbumListBox.SelectedItem is Album album)
        {
            await LoadSelectedAlbumPhotosAsync(album);
        }
    }

    private async Task LoadSelectedAlbumPhotosAsync(Album album)
    {
        var references = await _albumDatabase.GetAlbumPhotoReferencesAsync(album.Id);
        var photos = references
            .Select(reference => _photos.FirstOrDefault(photo => string.Equals(photo.OneDriveId, reference.OneDrivePhotoId, StringComparison.OrdinalIgnoreCase))
                               ?? new Photo
                               {
                                   OneDriveId = reference.OneDrivePhotoId,
                                   LocalPath = reference.LocalPath,
                                   FileName = Path.GetFileName(reference.LocalPath),
                                   DateTaken = reference.DateAdded
                               })
            .ToList();

        _selectedAlbumPhotos.Clear();
        foreach (var photo in photos)
        {
            _selectedAlbumPhotos.Add(photo);
        }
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

    private static string BuildDatabasePath(string rootPath)
    {
        var basePath = Directory.Exists(rootPath)
            ? Path.Combine(rootPath, ".photo-onedrive")
            : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "PhotoOneDrive");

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
}
