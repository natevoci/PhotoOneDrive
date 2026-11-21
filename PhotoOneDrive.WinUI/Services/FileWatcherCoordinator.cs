using System.IO;
using Timer = System.Timers.Timer;

namespace PhotoOneDrive.WinUI.Services;

public sealed class FileWatcherCoordinator : IDisposable
{
    private readonly List<FileSystemWatcher> _watchers = [];
    private readonly object _lock = new();
    private readonly Timer _debounceTimer;

    public event EventHandler? Changed;

    public FileWatcherCoordinator()
    {
        _debounceTimer = new Timer(600);
        _debounceTimer.AutoReset = false;
        _debounceTimer.Elapsed += (_, _) => Changed?.Invoke(this, EventArgs.Empty);
    }

    public void SetWatchedFolders(IEnumerable<string> folders)
    {
        lock (_lock)
        {
            DisposeWatchers();

            foreach (var folder in folders
                         .Where(path => !string.IsNullOrWhiteSpace(path) && Directory.Exists(path))
                         .Distinct(StringComparer.OrdinalIgnoreCase))
            {
                var watcher = new FileSystemWatcher(folder)
                {
                    IncludeSubdirectories = true,
                    NotifyFilter = NotifyFilters.FileName | NotifyFilters.DirectoryName | NotifyFilters.LastWrite | NotifyFilters.CreationTime
                };

                watcher.Created += OnWatcherChanged;
                watcher.Deleted += OnWatcherChanged;
                watcher.Changed += OnWatcherChanged;
                watcher.Renamed += OnWatcherChanged;
                watcher.Error += OnWatcherError;
                watcher.EnableRaisingEvents = true;
                _watchers.Add(watcher);
            }
        }
    }

    public void Dispose()
    {
        lock (_lock)
        {
            DisposeWatchers();
            _debounceTimer.Stop();
            _debounceTimer.Dispose();
        }
    }

    private void OnWatcherChanged(object sender, FileSystemEventArgs e)
    {
        lock (_lock)
        {
            _debounceTimer.Stop();
            _debounceTimer.Start();
        }
    }

    private void OnWatcherError(object sender, ErrorEventArgs e)
    {
        lock (_lock)
        {
            _debounceTimer.Stop();
            _debounceTimer.Start();
        }
    }

    private void DisposeWatchers()
    {
        foreach (var watcher in _watchers)
        {
            watcher.EnableRaisingEvents = false;
            watcher.Created -= OnWatcherChanged;
            watcher.Deleted -= OnWatcherChanged;
            watcher.Changed -= OnWatcherChanged;
            watcher.Renamed -= OnWatcherChanged;
            watcher.Error -= OnWatcherError;
            watcher.Dispose();
        }

        _watchers.Clear();
    }
}
