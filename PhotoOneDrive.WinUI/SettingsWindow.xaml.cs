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

    public SettingsWindow(string rootPath, IEnumerable<string> folders, SortMode sortMode, ExportConflictPolicy exportConflictPolicy, int metadataRefreshDays, bool enableAutoWatcher)
    {
        InitializeComponent();
        RootPathTextBox.Text = rootPath;
        _folders = new ObservableCollection<string>(folders.Distinct(StringComparer.OrdinalIgnoreCase));
        FoldersListBox.ItemsSource = _folders;
        SortModeComboBox.SelectedIndex = Math.Clamp((int)sortMode, 0, 2);
        ExportPolicyComboBox.SelectedIndex = Math.Clamp((int)exportConflictPolicy, 0, 2);
        MetadataDaysTextBox.Text = Math.Max(1, metadataRefreshDays).ToString();
        AutoWatcherCheckBox.IsChecked = enableAutoWatcher;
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

        Saved = true;
        DialogResult = true;
        Close();
    }
}
