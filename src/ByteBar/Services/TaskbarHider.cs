#if WINDOWS
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using Avalonia.Threading;

namespace ByteBar.Services;

/// <summary>
/// Menyembunyikan taskbar Windows selama Byte Bar berjalan, dan selalu mengembalikannya:
/// saat keluar, saat Byte Bar berhenti mendadak (dijaga proses kecil terpisah), dan saat
/// Byte Bar dibuka lagi setelah berhenti mendadak.
/// </summary>
public static class TaskbarHider
{
    private static string Marker => Path.Combine(Settings.Folder, "taskbar-disembunyikan.txt");
    private static bool _hidden;
    private static int _origState = -1;
    private static DispatcherTimer? _keep;
    private static Process? _watchdog;
    private static DateTime _peekUntil;
    private static bool _peeking;

    public static bool Hidden => _hidden;

    // Windows kadang memunculkan taskbar-nya sendiri (kursor di tepi bawah, jendela minta perhatian,
    // tombol Windows ditekan). Kait ini memberi tahu saat itu juga, jadi bisa langsung disembunyikan lagi.
    private delegate void WinEventProc(IntPtr hook, uint ev, IntPtr hwnd, int idObject, int idChild, uint thread, uint time);
    [DllImport("user32.dll")] private static extern IntPtr SetWinEventHook(uint min, uint max, IntPtr mod, WinEventProc proc, uint pid, uint tid, uint flags);
    [DllImport("user32.dll")] private static extern bool UnhookWinEvent(IntPtr hook);
    private const uint EVENT_OBJECT_SHOW = 0x8002, EVENT_OBJECT_LOCATIONCHANGE = 0x800B, WINEVENT_OUTOFCONTEXT = 0, WINEVENT_SKIPOWNPROCESS = 2;
    private static readonly WinEventProc HookProc = OnWinEvent;
    private static IntPtr _hookShow, _hookMove, _hookTray;
    private static readonly HashSet<IntPtr> _trays = new();
    private static DateTime _traysAt;

    private static void InstallHook()
    {
        if (_hookShow != IntPtr.Zero) return;
        var tray = Native.ExplorerTray();
        if (tray == IntPtr.Zero) return;
        _hookTray = tray;
        _traysAt = DateTime.MinValue;
        Native.GetWindowThreadProcessId(tray, out uint pid);
        _hookShow = SetWinEventHook(EVENT_OBJECT_SHOW, EVENT_OBJECT_SHOW, IntPtr.Zero, HookProc, pid, 0, WINEVENT_OUTOFCONTEXT | WINEVENT_SKIPOWNPROCESS);
        _hookMove = SetWinEventHook(EVENT_OBJECT_LOCATIONCHANGE, EVENT_OBJECT_LOCATIONCHANGE, IntPtr.Zero, HookProc, pid, 0, WINEVENT_OUTOFCONTEXT | WINEVENT_SKIPOWNPROCESS);
    }

    private static void RemoveHook()
    {
        if (_hookShow != IntPtr.Zero) UnhookWinEvent(_hookShow);
        if (_hookMove != IntPtr.Zero) UnhookWinEvent(_hookMove);
        _hookShow = _hookMove = IntPtr.Zero;
    }

    private static bool IsTray(IntPtr h)
    {
        if (DateTime.UtcNow - _traysAt > TimeSpan.FromSeconds(3))
        {
            _trays.Clear();
            foreach (var t in TrayWindows()) _trays.Add(t);
            _traysAt = DateTime.UtcNow;
        }
        return _trays.Contains(h);
    }

    private static void OnWinEvent(IntPtr hook, uint ev, IntPtr hwnd, int idObject, int idChild, uint thread, uint time)
    {
        if (!_hidden || _peeking || idObject != 0 || hwnd == IntPtr.Zero) return; // 0 = OBJID_WINDOW
        try
        {
            if (IsTray(hwnd) && Native.IsWindowVisible(hwnd)) Native.ShowWindow(hwnd, Native.SW_HIDE);
        }
        catch { }
    }

    public static void Apply(bool hide)
    {
        if (hide) Hide(); else Restore();
    }

    private static IEnumerable<IntPtr> TrayWindows()
    {
        var main = Native.ExplorerTray();
        if (main != IntPtr.Zero) yield return main;
        IntPtr prev = IntPtr.Zero;
        for (int i = 0; i < 16; i++)
        {
            prev = Native.FindWindowEx(IntPtr.Zero, prev, "Shell_SecondaryTrayWnd", null);
            if (prev == IntPtr.Zero) break;
            yield return prev;
        }
    }

    private static Native.APPBARDATA Abd() => new()
    {
        cbSize = System.Runtime.InteropServices.Marshal.SizeOf<Native.APPBARDATA>(),
        hWnd = Native.ExplorerTray(),
    };

    private static int GetState()
    {
        var a = Abd();
        return (int)Native.SHAppBarMessage(Native.ABM_GETSTATE, ref a);
    }

    private static void SetState(int state)
    {
        var a = Abd();
        a.lParam = new IntPtr(state);
        Native.SHAppBarMessage(Native.ABM_SETSTATE, ref a);
    }

    private static void Hide()
    {
        if (!_hidden)
        {
            try
            {
                _origState = GetState();
                Directory.CreateDirectory(Settings.Folder);
                File.WriteAllText(Marker, _origState.ToString());
                // Sembunyi otomatis membebaskan ruang di bawah layar untuk Byte Bar.
                if ((_origState & Native.ABS_AUTOHIDE) == 0) SetState(_origState | Native.ABS_AUTOHIDE);
                StartWatchdog();
            }
            catch (Exception ex) { CrashLog.Write("Menyembunyikan taskbar", ex); }
            _hidden = true;
            _keep ??= new DispatcherTimer(TimeSpan.FromMilliseconds(250), DispatcherPriority.Background, (_, _) => Tick());
            _keep.Start();
            InstallHook();
        }
        HideWindows();
    }

    private static void HideWindows()
    {
        foreach (var h in TrayWindows())
            if (Native.IsWindowVisible(h)) Native.ShowWindow(h, Native.SW_HIDE);
    }

    private static void ShowWindows()
    {
        foreach (var h in TrayWindows())
            if (!Native.IsWindowVisible(h)) Native.ShowWindow(h, Native.SW_SHOWNA);
    }

    private static void Tick()
    {
        if (!_hidden) return;
        if (_peeking)
        {
            // Tetap tampil selama dipakai (misalnya menu ikon tray terbuka).
            var fg = Native.GetForegroundWindow();
            var cls = fg == IntPtr.Zero ? "" : Native.ClassName(fg);
            bool usingIt = cls is "Shell_TrayWnd" or "Shell_SecondaryTrayWnd" or "NotifyIconOverflowWindow"
                or "TopLevelWindowForOverflowXamlIsland" or "Xaml_WindowedPopupClass" or "#32768";
            if (usingIt) _peekUntil = DateTime.UtcNow.AddSeconds(1.2);
            if (DateTime.UtcNow < _peekUntil) return;
            _peeking = false;
        }
        // Explorer bisa dimulai ulang; pasang lagi kaitnya ke proses yang baru.
        var tray = Native.ExplorerTray();
        if (tray != IntPtr.Zero && tray != _hookTray) { RemoveHook(); InstallHook(); }
        HideWindows();
    }

    /// <summary>Munculkan taskbar Windows sebentar, misalnya untuk membuka ikon tray aplikasi lain.</summary>
    public static void Peek()
    {
        var tray = Native.ExplorerTray();
        if (tray == IntPtr.Zero) return;
        _peeking = true;
        _peekUntil = DateTime.UtcNow.AddSeconds(4);
        Native.ShowWindow(tray, Native.SW_SHOWNA);
        Native.SetForegroundWindow(tray);
    }

    /// <summary>Kembalikan taskbar Windows seperti semula.</summary>
    public static void Restore(bool force = false)
    {
        if (!_hidden && !force) return;
        _keep?.Stop();
        RemoveHook();
        _hidden = false;
        _peeking = false;
        try
        {
            int orig = _origState;
            if (orig < 0 && File.Exists(Marker) && int.TryParse(File.ReadAllText(Marker).Trim(), out var m)) orig = m;
            if (orig < 0) orig = force ? Native.ABS_ALWAYSONTOP : -1;
            if (orig >= 0) SetState(orig);
            ShowWindows();
            if (File.Exists(Marker)) File.Delete(Marker);
        }
        catch (Exception ex) { CrashLog.Write("Mengembalikan taskbar", ex); }
        StopWatchdog();
    }

    /// <summary>Dipanggil saat Byte Bar mulai: kalau sebelumnya berhenti mendadak, kembalikan taskbar dulu.</summary>
    public static void RecoverAfterCrash()
    {
        try { if (File.Exists(Marker)) Restore(force: true); } catch { }
    }

    // ---------- Penjaga ----------

    private static void StartWatchdog()
    {
        try
        {
            var exe = Environment.ProcessPath;
            if (exe == null || _watchdog is { HasExited: false }) return;
            _watchdog = Process.Start(new ProcessStartInfo(exe, $"--watchdog {Environment.ProcessId}")
            {
                UseShellExecute = false, CreateNoWindow = true,
            });
        }
        catch (Exception ex) { CrashLog.Write("Penjaga taskbar", ex); }
    }

    private static void StopWatchdog()
    {
        try { if (_watchdog is { HasExited: false }) _watchdog.Kill(); } catch { }
        _watchdog = null;
    }

    /// <summary>Jalan di proses penjaga: tunggu Byte Bar selesai, lalu pastikan taskbar kembali.</summary>
    public static void Watch(int pid)
    {
        try
        {
            using var p = Process.GetProcessById(pid);
            p.WaitForExit();
        }
        catch { }
        Thread.Sleep(300);
        // Byte Bar yang baru sudah berjalan (dibuka ulang, misalnya setelah ganti bahasa): biarkan dia yang menjaga taskbar.
        if (AnotherRunning()) return;
        if (File.Exists(Marker)) Restore(force: true);
    }

    private static bool AnotherRunning()
    {
        try
        {
            using var m = Mutex.OpenExisting("ByteBar.SingleInstance.4c1e");
            return true;
        }
        catch { return false; }
    }
}
#endif
