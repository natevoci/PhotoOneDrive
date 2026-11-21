using System.IO;
using System.Text;

namespace PhotoOneDrive.WinUI.Services;

public static class AppLogger
{
    private static readonly object Gate = new();

    public static void Info(string message) => Write("INFO", message, null);
    public static void Warn(string message) => Write("WARN", message, null);
    public static void Error(string message, Exception? exception = null) => Write("ERROR", message, exception);

    private static void Write(string level, string message, Exception? exception)
    {
        try
        {
            var folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "PhotoOneDrive", "logs");
            Directory.CreateDirectory(folder);
            var file = Path.Combine(folder, $"app-{DateTime.UtcNow:yyyyMMdd}.log");
            var line = $"{DateTime.UtcNow:O}\t{level}\t{message}";

            if (exception is not null)
            {
                line = $"{line}\t{exception.GetType().Name}: {exception.Message}\t{exception.StackTrace}";
            }

            lock (Gate)
            {
                File.AppendAllText(file, line + Environment.NewLine, Encoding.UTF8);
            }
        }
        catch
        {
            // Never fail app flow due to logging failure.
        }
    }
}
