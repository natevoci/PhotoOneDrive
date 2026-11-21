using System.Collections.ObjectModel;
using System.Diagnostics;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using PhotoOneDrive.Core.Models;
using PhotoOneDrive.Data;
using PhotoOneDrive.WinUI.Services;
using Windows.Storage.Pickers;
using WinRT.Interop;

namespace PhotoOneDrive.WinUI;

public sealed partial class MainWindow : Window
{
    private readonly LocalPhotoDiscoveryService _photoDiscoveryService = new();
    private readonly ExplorerClipboardService _clipboardService = new();
    private readonly IAlbumDatabase _albumDatabase;

    public ObservableCollection<string> FolderFilters { get; } = [];
    public ObservableCollection<Photo> Photos { get; } = [];
    public ObservableCollection<Album> Albums { get; } = [];
    public ObservableCollection<Photo> SelectedAlbumPhotos { get; } = [];

    public MainWindow()
    {
        InitializeComponent();
        Closed += MainWindow_Closed;

        RootPathTextBox.Text = DetectDefaultOneDrivePath();
        FolderFilters.Add(RootPathTextBox.Text);
        FolderListView.SelectedItems.Add(RootPathTextBox.Text);

        _albumDatabase = new SqliteAlbumDatabase(BuildDatabasePath(RootPathTextBox.Text));

        _ = InitializeAsync();
    }

    private async void MainWindow_Closed(object sender, WindowEventArgs args)
    {
        await _albumDatabase.CloseAsync();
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
            SetStatus($"Initialization failed: {ex.Message}", InfoBarSeverity.Error);
        }
    }

    private async void BrowseRoot_Click(object sender, RoutedEventArgs e)
    {
        var picker = new FolderPicker();
        var hwnd = WindowNative.GetWindowHandle(this);
        InitializeWithWindow.Initialize(picker, hwnd);
        picker.FileTypeFilter.Add("*");

        var folder = await picker.PickSingleFolderAsync();
        if (folder is null)
        {
            return;
        }

        RootPathTextBox.Text = folder.Path;

        if (!FolderFilters.Contains(folder.Path, StringComparer.OrdinalIgnoreCase))
        {
            FolderFilters.Add(folder.Path);
        }

        FolderListView.SelectedItems.Clear();
        FolderListView.SelectedItems.Add(folder.Path);
        SetStatus($"Root folder updated: {folder.Path}");
    }

    private async void AddFolder_Click(object sender, RoutedEventArgs e)
    {
        var picker = new FolderPicker();
        var hwnd = WindowNative.GetWindowHandle(this);
        InitializeWithWindow.Initialize(picker, hwnd);
        picker.FileTypeFilter.Add("*");

        var folder = await picker.PickSingleFolderAsync();
        if (folder is null)
        {
            return;
        }

        if (!FolderFilters.Contains(folder.Path, StringComparer.OrdinalIgnoreCase))
        {
            FolderFilters.Add(folder.Path);
        }

        FolderListView.SelectedItems.Add(folder.Path);
        SetStatus($"Added folder filter: {folder.Path}");
    }

    private void RemoveFolder_Click(object sender, RoutedEventArgs e)
    {
        var selected = FolderListView.SelectedItems.Cast<string>().ToList();
        if (selected.Count == 0)
        {
            SetStatus("Select folder filters to remove.", InfoBarSeverity.Warning);
            return;
        }

        foreach (var folder in selected)
        {
            FolderFilters.Remove(folder);
        }

        SetStatus($"Removed {selected.Count} folder filter(s).");
    }

    private async void Scan_Click(object sender, RoutedEventArgs e)
    {
        await ScanAsync();
    }

    private async Task ScanAsync()
    {
        var selectedFolders = FolderListView.SelectedItems.Cast<string>().ToList();
        if (selectedFolders.Count == 0)
        {
            selectedFolders = FolderFilters.ToList();
        }

        if (selectedFolders.Count == 0)
        {
            SetStatus("No folders selected to scan.", InfoBarSeverity.Warning);
            return;
        }

        SetStatus("Scanning photos...");
        try
        {
            var photos = await _photoDiscoveryService.ScanFoldersAsync(selectedFolders);
            Photos.Clear();
            foreach (var photo in photos)
            {
                Photos.Add(photo);
            }

            SetStatus($"Scan completed. {photos.Count} photo(s) found.");
        }
        catch (Exception ex)
        {
            SetStatus($"Scan failed: {ex.Message}", InfoBarSeverity.Error);
        }
    }

    private async void CopySelected_Click(object sender, RoutedEventArgs e)
    {
        var selectedPhotos = PhotoListView.SelectedItems.Cast<Photo>().ToList();
        if (selectedPhotos.Count == 0)
        {
            SetStatus("Select photos before copying.", InfoBarSeverity.Warning);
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
            SetStatus($"Copy failed: {ex.Message}", InfoBarSeverity.Error);
        }
    }

    private void OpenSelected_Click(object sender, RoutedEventArgs e)
    {
        if (PhotoListView.SelectedItem is not Photo photo)
        {
            SetStatus("Select a photo to open.", InfoBarSeverity.Warning);
            return;
        }

        if (!File.Exists(photo.LocalPath))
        {
            SetStatus("Selected file no longer exists.", InfoBarSeverity.Error);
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
            SetStatus("Enter an album name.", InfoBarSeverity.Warning);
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
            SetStatus($"Create album failed: {ex.Message}", InfoBarSeverity.Error);
        }
    }

    private async void RefreshAlbums_Click(object sender, RoutedEventArgs e)
    {
        await RefreshAlbumsAsync();
    }

    private async Task RefreshAlbumsAsync()
    {
        var albums = await _albumDatabase.GetAllAlbumsAsync();
        Albums.Clear();
        foreach (var album in albums)
        {
            Albums.Add(album);
        }

        if (AlbumListView.SelectedItem is null && Albums.Count > 0)
        {
            AlbumListView.SelectedIndex = 0;
        }
    }

    private async void AddSelectedToAlbum_Click(object sender, RoutedEventArgs e)
    {
        if (AlbumListView.SelectedItem is not Album album)
        {
            SetStatus("Select an album first.", InfoBarSeverity.Warning);
            return;
        }

        var selected = PhotoListView.SelectedItems.Cast<Photo>().ToList();
        if (selected.Count == 0)
        {
            SetStatus("Select photos to add to album.", InfoBarSeverity.Warning);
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
            SetStatus($"Add to album failed: {ex.Message}", InfoBarSeverity.Error);
        }
    }

    private async void AlbumListView_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (AlbumListView.SelectedItem is Album album)
        {
            await LoadSelectedAlbumPhotosAsync(album);
        }
    }

    private async Task LoadSelectedAlbumPhotosAsync(Album album)
    {
        var references = await _albumDatabase.GetAlbumPhotoReferencesAsync(album.Id);
        var photos = references
            .Select(reference => Photos.FirstOrDefault(photo => string.Equals(photo.OneDriveId, reference.OneDrivePhotoId, StringComparison.OrdinalIgnoreCase))
                               ?? new Photo
                               {
                                   OneDriveId = reference.OneDrivePhotoId,
                                   LocalPath = reference.LocalPath,
                                   FileName = Path.GetFileName(reference.LocalPath),
                                   DateTaken = reference.DateAdded
                               })
            .ToList();

        SelectedAlbumPhotos.Clear();
        foreach (var photo in photos)
        {
            SelectedAlbumPhotos.Add(photo);
        }
    }

    private async void CopyKeyboardAccelerator_Invoked(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args)
    {
        args.Handled = true;
        CopySelected_Click(this, new RoutedEventArgs());
        await Task.CompletedTask;
    }

    private async void RefreshKeyboardAccelerator_Invoked(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args)
    {
        args.Handled = true;
        await ScanAsync();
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

    private void SetStatus(string message, InfoBarSeverity severity = InfoBarSeverity.Informational)
    {
        StatusInfoBar.Severity = severity;
        StatusInfoBar.Message = message;
        StatusInfoBar.IsOpen = true;
    }
}
