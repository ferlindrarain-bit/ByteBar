using System;
using System.Threading;
using Avalonia;

namespace ByteBar;

internal static class Program
{
    private static Mutex? _mutex;

    [STAThread]
    public static int Main(string[] args)
    {
#if WINDOWS
        // Jalan khusus tanpa tampilan: kembalikan taskbar Windows, atau jaga taskbar saat Byte Bar berjalan.
        if (args.Length > 0 && args[0] == "--restore-taskbar") { Services.TaskbarHider.Restore(force: true); return 0; }
        if (args.Length > 1 && args[0] == "--watchdog" && int.TryParse(args[1], out var pid)) { Services.TaskbarHider.Watch(pid); return 0; }
#endif
        // Hanya boleh satu Byte Bar yang berjalan.
        _mutex = new Mutex(true, "ByteBar.SingleInstance.4c1e", out bool isNew);
        if (!isNew && Array.IndexOf(args, "--restart") >= 0)
        {
            // Dibuka ulang dari Pengaturan (misalnya ganti bahasa): tunggu Byte Bar yang lama selesai menutup.
            try { isNew = _mutex.WaitOne(TimeSpan.FromSeconds(15)); }
            catch (AbandonedMutexException) { isNew = true; }
        }
        if (!isNew) return 0;

        Services.CrashLog.Install();
#if WINDOWS
        // Kalau Byte Bar sebelumnya berhenti mendadak, taskbar Windows dikembalikan dulu.
        Services.TaskbarHider.RecoverAfterCrash();
#endif
        try
        {
            BuildAvaloniaApp().StartWithClassicDesktopLifetime(args, Avalonia.Controls.ShutdownMode.OnExplicitShutdown);
        }
        catch (Exception ex)
        {
            Services.CrashLog.Write("Byte Bar berhenti", ex);
#if WINDOWS
            Services.TaskbarHider.Restore();
#endif
            throw;
        }
        return 0;
    }

    public static AppBuilder BuildAvaloniaApp() =>
        AppBuilder.Configure<App>()
            .UsePlatformDetect()
            .With(new Win32PlatformOptions
            {
                CompositionMode = new[]
                {
                    Win32CompositionMode.WinUIComposition,
                    Win32CompositionMode.DirectComposition,
                    Win32CompositionMode.RedirectionSurface,
                },
                RenderingMode = new[] { Win32RenderingMode.AngleEgl, Win32RenderingMode.Software },
            })
            // Batasi cache gambar kartu grafis supaya bar tetap ringan.
            .With(new SkiaOptions { MaxGpuResourceSizeBytes = 16 * 1024 * 1024 })
            .WithInterFont()
            .LogToTrace();
}
