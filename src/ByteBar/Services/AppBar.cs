#if WINDOWS
using System;
using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Threading;
using ByteBar.Views;

namespace ByteBar.Services;

/// <summary>
/// Mendaftarkan bar sebagai appbar Windows, supaya jendela yang dimaksimalkan berhenti di atas bar.
/// </summary>
internal sealed class AppBar
{
    private readonly BarWindow _w;
    private readonly uint _msg = Native.RegisterWindowMessage("ByteBar.AppBar");
    private static readonly uint TaskbarCreated = Native.RegisterWindowMessage("TaskbarCreated");
    private static readonly uint ShellHook = Native.RegisterWindowMessage("SHELLHOOK");
    private const int HSHELL_FLASH = 0x8006;
    private bool _hooked;
    private bool _registered;
    private PixelRect _lastScreen;
    private int _lastHeight;

    public AppBar(BarWindow w)
    {
        _w = w;
        Win32Properties.AddWndProcHookCallback(w, WndProc);
    }

    private Native.APPBARDATA Data() => new()
    {
        cbSize = Marshal.SizeOf<Native.APPBARDATA>(),
        hWnd = _w.Handle,
        uCallbackMessage = _msg,
        uEdge = Settings.Current.Edge switch { "Atas" => Native.ABE_TOP, "Kiri" => Native.ABE_LEFT, "Kanan" => Native.ABE_RIGHT, _ => Native.ABE_BOTTOM },
    };

    private const uint WM_SETTINGCHANGE = 0x001A, WM_DWMCOLORIZATIONCOLORCHANGED = 0x0320, WM_POWERBROADCAST = 0x0218;
    private const int PBT_APMRESUMEAUTOMATIC = 0x12, PBT_APMRESUMESUSPEND = 0x07;
    private static DispatcherTimer? _accentTimer;

    /// <summary>Warna aksen Windows bisa berubah kapan saja. Tunggu sebentar (pesannya datang beruntun), lalu warnai ulang.</summary>
    private static void AccentMaybeChanged()
    {
        _accentTimer ??= new DispatcherTimer(TimeSpan.FromMilliseconds(400), DispatcherPriority.Background, (s, _) =>
        {
            ((DispatcherTimer)s!).Stop();
            var before = Tone.WindowsAccent;
            Tone.ResetWindowsAccent();
            if (Tone.WindowsAccent != before && Tone.Accent == Tone.WindowsAccent) Settings.Notify();
        });
        _accentTimer.Stop();
        _accentTimer.Start();
    }

    /// <summary>Minta Windows mengirim kejadian shell (misalnya jendela yang berkedip minta perhatian) ke bar ini.</summary>
    public void HookShell()
    {
        if (_hooked || _w.Handle == IntPtr.Zero) return;
        try { _hooked = Native.RegisterShellHookWindow(_w.Handle); }
        catch (Exception ex) { CrashLog.Write("Shell hook", ex); }
    }

    private IntPtr WndProc(IntPtr hwnd, uint msg, IntPtr w, IntPtr l, ref bool handled)
    {
        if (msg == ShellHook && msg != 0)
        {
            if ((w.ToInt64() & 0xFFFF) == HSHELL_FLASH) { var h = l; Dispatcher.UIThread.Post(() => ShellEvents.RaiseFlash(h)); }
            return IntPtr.Zero;
        }
        if (msg == WM_DWMCOLORIZATIONCOLORCHANGED || msg == WM_SETTINGCHANGE)
            Dispatcher.UIThread.Post(AccentMaybeChanged);
        else if (msg == WM_POWERBROADCAST && (w.ToInt64() == PBT_APMRESUMEAUTOMATIC || w.ToInt64() == PBT_APMRESUMESUSPEND))
        {
            // Bangun dari tidur: Windows kadang lupa appbar dan memunculkan taskbar-nya lagi.
            Dispatcher.UIThread.Post(() =>
            {
                _registered = false;
                _w.AppBarChanged();
                if (Settings.Current.HideWindowsTaskbar) TaskbarHider.Apply(true);
            }, DispatcherPriority.Background);
        }
        else if (msg == _msg && (uint)w.ToInt64() == Native.ABN_POSCHANGED)
            Dispatcher.UIThread.Post(() => Reserve(_lastScreen, _lastHeight, true));
        else if (msg == TaskbarCreated)
        {
            // Explorer dimulai ulang: semua appbar hilang, daftar lagi.
            _registered = false;
            Dispatcher.UIThread.Post(_w.AppBarChanged);
        }
        return IntPtr.Zero;
    }

    /// <summary>Pesan ruang setebal bar di tepi layar yang dipilih. Mengembalikan tepi bar yang menempel ke layar (piksel).</summary>
    public int Reserve(PixelRect screen, int heightPx, bool force = false)
    {
        string edge = Settings.Current.Edge;
        if (screen.Width == 0) return screen.Bottom;
        if (_registered && !force && screen == _lastScreen && heightPx == _lastHeight && edge == _lastEdge) return Bottom;
        // Pindah tepi: daftar ulang supaya Windows melepas ruang di tepi yang lama.
        if (_registered && edge != _lastEdge) Remove();
        _lastScreen = screen;
        _lastHeight = heightPx;
        _lastEdge = edge;
        try
        {
            var d = Data();
            if (!_registered)
            {
                Native.SHAppBarMessage(Native.ABM_NEW, ref d);
                _registered = true;
            }
            d.rc = edge switch
            {
                "Atas" => new Native.RECT { Left = screen.X, Right = screen.Right, Top = screen.Y, Bottom = screen.Y + heightPx },
                "Kiri" => new Native.RECT { Left = screen.X, Right = screen.X + heightPx, Top = screen.Y, Bottom = screen.Bottom },
                "Kanan" => new Native.RECT { Left = screen.Right - heightPx, Right = screen.Right, Top = screen.Y, Bottom = screen.Bottom },
                _ => new Native.RECT { Left = screen.X, Right = screen.Right, Top = screen.Bottom - heightPx, Bottom = screen.Bottom },
            };
            Native.SHAppBarMessage(Native.ABM_QUERYPOS, ref d);
            switch (edge)
            {
                case "Atas": d.rc.Bottom = d.rc.Top + heightPx; break;
                case "Kiri": d.rc.Right = d.rc.Left + heightPx; break;
                case "Kanan": d.rc.Left = d.rc.Right - heightPx; break;
                default: d.rc.Top = d.rc.Bottom - heightPx; break;
            }
            Native.SHAppBarMessage(Native.ABM_SETPOS, ref d);
            Bottom = d.rc.Bottom;
            TopEdge = d.rc.Top;
            LeftEdge = d.rc.Left;
            RightEdge = d.rc.Right;
        }
        catch (Exception ex) { CrashLog.Write("Appbar", ex); Bottom = screen.Bottom; TopEdge = screen.Y; LeftEdge = screen.X; RightEdge = screen.Right; }
        return Bottom;
    }

    private string _lastEdge = "";
    public int LeftEdge { get; private set; }
    public int RightEdge { get; private set; }

    /// <summary>Tepi atas ruang yang dipesan (dipakai saat bar di atas layar).</summary>
    public int TopEdge { get; private set; }

    public int Bottom { get; private set; }

    public void Remove()
    {
        if (!_registered) return;
        _registered = false;
        try
        {
            var d = Data();
            Native.SHAppBarMessage(Native.ABM_REMOVE, ref d);
        }
        catch { }
    }
}
#endif
