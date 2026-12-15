using System;
using System.IO;
using System.Threading.Tasks;
using Avalonia.Threading;

namespace ByteBar.Services;

/// <summary>
/// Kalau terjadi galat, catat ke %APPDATA%\ByteBar\log.txt dan biarkan Byte Bar tetap berjalan bila bisa.
/// </summary>
public static class CrashLog
{
    private static readonly object Gate = new();
    public static string PathName => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData, Environment.SpecialFolderOption.DoNotVerify), "ByteBar", "log.txt");

    public static void Install()
    {
        AppDomain.CurrentDomain.UnhandledException += (_, e) => Write("Galat fatal", e.ExceptionObject as Exception);
        TaskScheduler.UnobservedTaskException += (_, e) => { Write("Galat tugas latar", e.Exception); e.SetObserved(); };
    }

    /// <summary>Dipasang setelah tampilan siap: galat di tampilan dicatat, Byte Bar tidak ikut tertutup.</summary>
    public static void InstallUi()
    {
        Dispatcher.UIThread.UnhandledException += (_, e) => { Write("Galat tampilan", e.Exception); e.Handled = true; };
    }

    public static void Write(string what, Exception? ex)
    {
        try
        {
            lock (Gate)
            {
                var p = PathName;
                Directory.CreateDirectory(Path.GetDirectoryName(p)!);
                if (File.Exists(p) && new FileInfo(p).Length > 256 * 1024) File.Delete(p);
                File.AppendAllText(p, $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] {what}: {ex}{Environment.NewLine}");
            }
        }
        catch { }
    }
}
