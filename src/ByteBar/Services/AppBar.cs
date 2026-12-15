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
        uEdge = Native.ABE_BOTTOM,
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

    private IntPtr WndProc(IntPtr hwnd, uint msg, IntPtr w, IntPtr l, ref bool handled)
    {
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

    /// <summary>Pesan ruang setinggi bar di bawah layar. Mengembalikan batas bawah yang dipakai (piksel).</summary>
    public int Reserve(PixelRect screen, int heightPx, bool force = false)
    {
        if (screen.Width == 0) return screen.Bottom;
        if (_registered && !force && screen == _lastScreen && heightPx == _lastHeight) return Bottom;
        _lastScreen = screen;
        _lastHeight = heightPx;
        try
        {
            var d = Data();
            if (!_registered)
            {
                Native.SHAppBarMessage(Native.ABM_NEW, ref d);
                _registered = true;
            }
            d.rc = new Native.RECT { Left = screen.X, Right = screen.Right, Top = screen.Bottom - heightPx, Bottom = screen.Bottom };
            Native.SHAppBarMessage(Native.ABM_QUERYPOS, ref d);
            d.rc.Top = d.rc.Bottom - heightPx;
            Native.SHAppBarMessage(Native.ABM_SETPOS, ref d);
            Bottom = d.rc.Bottom;
        }
        catch (Exception ex) { CrashLog.Write("Appbar", ex); Bottom = screen.Bottom; }
        return Bottom;
    }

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
