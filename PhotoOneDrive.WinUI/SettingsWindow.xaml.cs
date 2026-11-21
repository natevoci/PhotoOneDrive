using System.Collections.ObjectModel;
using System.Windows;
using Forms = System.Windows.Forms;

namespace PhotoOneDrive.WinUI;

public partial class SettingsWindow : Window
{
    private readonly ObservableCollection<string> _folders;

    public bool Saved { get; private set; }
    public string RootPath => RootPathTextBox.Text.Trim();
    public List<string> IncludedFolders => _folders.ToList();
    public SortMode SortMode => (SortMode)Math.Clamp(SortModeComboBox.SelectedIndex, 0, 2);
    public ExportConflictPolicy ExportConflictPolicy => (ExportConflictPolicy)Math.Clamp(ExportPolicyComboBox.SelectedIndex, 0, 2);
    public int MetadataRefreshDays => int.TryParse(MetadataDaysTextBox.Text, out var days) && days > 0 ? days : 7;
    public bool EnableAutoWatcher => AutoWatcherCheckBox.IsChecked == true;
    public int ThumbnailSize => int.TryParse(ThumbnailSizeTextBox.Text, out var size) ? Math.Clamp(size, 96, 640) : 320;
    public int ThumbnailCacheLimit => int.TryParse(ThumbnailCacheLimitTextBox.Text, out var count) ? Math.Clamp(count, 500, 100000) : 15000;
    public string GraphClientId => GraphClientIdTextBox.Text.Trim();

    public SettingsWindow(
        string rootPath,
        IEnumerable<string> folders,
        SortMode sortMode,
        ExportConflictPolicy exportConflictPolicy,
        int metadataRefreshDays,
        bool enableAutoWatcher,
        int thumbnailSize,
        int thumbnailCacheLimit,
        string graphClientId)
    {
        InitializeComponent();
        RootPathTextBox.Text = rootPath;
        _folders = new ObservableCollection<string>(folders.Distinct(StringComparer.OrdinalIgnoreCase));
        FoldersListBox.ItemsSource = _folders;
        SortModeComboBox.SelectedIndex = Math.Clamp((int)sortMode, 0, 2);
        ExportPolicyComboBox.SelectedIndex = Math.Clamp((int)exportConflictPolicy, 0, 2);
        MetadataDaysTextBox.Text = Math.Max(1, metadataRefreshDays).ToString();
        AutoWatcherCheckBox.IsChecked = enableAutoWatcher;
        ThumbnailSizeTextBox.Text = Math.Clamp(thumbnailSize, 96, 640).ToString();
        ThumbnailCacheLimitTextBox.Text = Math.Clamp(thumbnailCacheLimit, 500, 100000).ToString();
        GraphClientIdTextBox.Text = graphClientId;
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
    }

    private void AddFolder_Click(object sender, RoutedEventArgs e)
    {
        using var dialog = new Forms.FolderBrowserDialog
        {
            Description = "Select folder to include in photo scan",
            UseDescriptionForTitle = true
        };

        if (dialog.ShowDialog() != Forms.DialogResult.OK || string.IsNullOrWhiteSpace(dialog.SelectedPath))
        {
            return;
        }

        if (!_folders.Any(folder => string.Equals(folder, dialog.SelectedPath, StringComparison.OrdinalIgnoreCase)))
        {
            _folders.Add(dialog.SelectedPath);
        }
    }

    private void RemoveFolder_Click(object sender, RoutedEventArgs e)
    {
        var selected = FoldersListBox.SelectedItems.Cast<string>().ToList();
        foreach (var item in selected)
        {
            _folders.Remove(item);
        }
    }

    private void Cancel_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
        Close();
    }

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(RootPath))
        {
            System.Windows.MessageBox.Show(this, "Root path is required.", "Validation", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        if (!int.TryParse(MetadataDaysTextBox.Text, out var metadataDays) || metadataDays <= 0)
        {
            System.Windows.MessageBox.Show(this, "Metadata days must be a positive number.", "Validation", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        if (!int.TryParse(ThumbnailSizeTextBox.Text, out var thumbnailSize) || thumbnailSize < 96 || thumbnailSize > 640)
        {
            System.Windows.MessageBox.Show(this, "Thumbnail size must be between 96 and 640.", "Validation", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        if (!int.TryParse(ThumbnailCacheLimitTextBox.Text, out var cacheLimit) || cacheLimit < 500)
        {
            System.Windows.MessageBox.Show(this, "Thumbnail cache files must be at least 500.", "Validation", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        Saved = true;
        DialogResult = true;
        Close();
    }
}
