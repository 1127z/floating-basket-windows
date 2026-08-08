using System.IO;
using System.Text;

namespace FloatingBasket.App;

internal static class DiagnosticsService
{
    private static readonly object Sync = new();
    public static string DataDirectory { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "FloatingBasket");
    public static string LogPath => Path.Combine(DataDirectory, "floating-basket.log");

    public static void Initialize()
    {
        try
        {
            Directory.CreateDirectory(DataDirectory);
            if (File.Exists(LogPath) && new FileInfo(LogPath).Length > 512 * 1024)
                File.Move(LogPath, LogPath + ".1", true);
            Write("Application started.");
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }

    public static void Log(Exception exception, string context)
    {
        Write($"{context}{Environment.NewLine}{exception}");
    }

    public static void Write(string message)
    {
        try
        {
            lock (Sync)
            {
                Directory.CreateDirectory(DataDirectory);
                File.AppendAllText(
                    LogPath,
                    $"[{DateTimeOffset.Now:yyyy-MM-dd HH:mm:ss zzz}] {message}{Environment.NewLine}",
                    Encoding.UTF8);
            }
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }
}
