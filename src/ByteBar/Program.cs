using System;
using System.Threading;
using Avalonia;

namespace ByteBar;

internal static class Program
{
    private static Mutex? _mutex;

    [STAThread]
    /// <summary>Uji singkat bagian yang hanya bisa dicoba di Windows (dipakai GitHub Actions). Hasilnya ditulis ke file.</summary>
    private static int SelfTest(string outFile)
    {
        var lines = new System.Collections.Generic.List<string>();
        try
        {
            ByteBar.Settings.Load();
            Services.GpuMeter.Read();
            System.Threading.Thread.Sleep(1200);
            var gpu = Services.GpuMeter.Read();
            lines.Add("GPU: " + (Services.GpuMeter.Available ? (double.IsNaN(gpu) ? "terbaca, belum ada angka" : System.Math.Round(gpu, 1) + "%") : "tidak tersedia di komputer ini"));
            var bt = Services.Bluetooth.Probe().GetAwaiter().GetResult();
            lines.Add("Bluetooth: " + bt);
            Views.NetMeter.Sample(); System.Threading.Thread.Sleep(600); Views.NetMeter.Sample();
            lines.Add("Jaringan: unduh " + System.Math.Round(Views.NetMeter.Down) + " B/d, unggah " + System.Math.Round(Views.NetMeter.Up) + " B/d");
            var sys = Services.SysMeter.Read(); System.Threading.Thread.Sleep(500); sys = Services.SysMeter.Read();
            lines.Add($"Prosesor {System.Math.Round(sys.Cpu)}%, memori {System.Math.Round(sys.Ram)}%, disk {sys.Drive} sisa {System.Math.Round(sys.DiskFreeGb)} GB");
            var entries = Views.StackView.Entries(System.Environment.GetFolderPath(System.Environment.SpecialFolder.Windows));
            lines.Add("Tumpukan folder Windows: " + entries.Count + " isi terbaca");
            lines.Add("SELFTEST SELESAI");
        }
        catch (System.Exception e) { lines.Add("SELFTEST GAGAL: " + e); }
        try { System.IO.File.WriteAllLines(outFile, lines); } catch { return 1; }
        return lines[^1] == "SELFTEST SELESAI" ? 0 : 1;
    }

    public static int Main(string[] args)
    {
        if (args.Length > 1 && args[0] == "--selftest") return SelfTest(args[1]);
        // Penjaga pembaruan, berjalan dari ByteBar.old.exe tanpa tampilan.
        if (args.Length > 1 && args[0] == "--update-guard" && int.TryParse(args[1], out var newPid)) return Services.Updates.Guard(newPid);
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
