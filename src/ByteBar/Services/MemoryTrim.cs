using System;
using System.Runtime;
using System.Runtime.InteropServices;
using Avalonia.Threading;

namespace ByteBar.Services;

/// <summary>
/// Setelah panel ditutup dan bar dibiarkan diam sebentar, kembalikan memori yang sudah tidak dipakai
/// ke Windows. Bar sendiri tetap jalan seperti biasa; yang dilepas hanya sisa panel dan gambar lama.
/// </summary>
public static class MemoryTrim
{
    private static DispatcherTimer? _timer;
    private static Func<bool>? _busy;

    /// <summary>Mulai: rapikan sekali setelah bar selesai dimuat.</summary>
    public static void Start(Func<bool> busy)
    {
        _busy = busy;
        _timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(20) };
        _timer.Tick += (_, _) =>
        {
            _timer.Stop();
            if (_busy?.Invoke() == true) { _timer.Start(); return; }
            Trim();
        };
        _timer.Start();
    }

    /// <summary>Panel baru ditutup: rapikan kalau bar diam 20 detik.</summary>
    public static void Schedule()
    {
        if (_timer == null) return;
        _timer.Stop();
        _timer.Start();
    }

    private static void Trim()
    {
        try
        {
            GCSettings.LargeObjectHeapCompactionMode = GCLargeObjectHeapCompactionMode.CompactOnce;
            GC.Collect(2, GCCollectionMode.Forced, blocking: true, compacting: true);
            GC.WaitForPendingFinalizers();
#if WINDOWS
            SetProcessWorkingSetSize(GetCurrentProcess(), (IntPtr)(-1), (IntPtr)(-1));
#endif
        }
        catch { }
    }

#if WINDOWS
    [DllImport("kernel32.dll")] private static extern IntPtr GetCurrentProcess();
    [DllImport("kernel32.dll")] private static extern bool SetProcessWorkingSetSize(IntPtr p, IntPtr min, IntPtr max);
#endif
}
