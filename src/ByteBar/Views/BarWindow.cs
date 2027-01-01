using System;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Platform;
using Avalonia.Threading;
using ByteBar.Services;

namespace ByteBar.Views;

/// <summary>
/// Satu bar di bagian bawah satu layar. Di Windows bar ini mendaftar sebagai "appbar" supaya
/// jendela yang dimaksimalkan tidak menutupinya, kecuali saat sembunyi otomatis.
/// </summary>
public sealed class BarWindow : Window
{
    public BarView View { get; }
    public Screen Screen { get; private set; }
    private readonly ISystemSource _src;
    private bool _fullscreenHere;
    private readonly Spring _hide = new(0) { Epsilon = 0.002 };
    private bool _hideLoop;
    private TimeSpan _last;
#if WINDOWS
    private AppBar? _appBar;
    private PixelRect _lastRegion;
#endif

    public BarWindow(ISystemSource src, TaskModel model, Screen screen)
    {
        _src = src;
        Screen = screen;
        SystemDecorations = SystemDecorations.None;
        Background = Brushes.Transparent;
        Topmost = true;
        ShowInTaskbar = false;
        CanResize = false;
        ShowActivated = false;
        WindowStartupLocation = WindowStartupLocation.Manual;
        Title = "Byte Bar";
        View = new BarView(src, model) { Monitor = screen.Bounds.Position };
        Content = View;
        ApplyTransparency();
        View.PillChanged += UpdateRegion;
        View.Settled += UpdateRegion;
        Opened += (_, _) => OnOpenedNative();
        Settings.Changed += OnSettings;
        Place();
    }

    public double BarH => Settings.Current.BarHeight;
    public double WindowH => BarView.TotalH;
    /// <summary>Tinggi yang dipesan dari Windows: tanpa ruang pembesaran ikon, yang tembus klik.</summary>
    public double ReserveH => BarView.TotalH - BarView.Room;
    public IntPtr Handle => TryGetPlatformHandle()?.Handle ?? IntPtr.Zero;
    /// <summary>Bar sedang disembunyikan (sembunyi otomatis) atau sedang menyingkir untuk layar penuh.</summary>
    public bool Hidden => _hide.Target > 0.5;

    private void ApplyTransparency()
    {
        var s = Settings.Current;
        TransparencyLevelHint = !s.Floating && s.Glass
            ? new[] { WindowTransparencyLevel.AcrylicBlur, WindowTransparencyLevel.Blur, WindowTransparencyLevel.Transparent }
            : new[] { WindowTransparencyLevel.Transparent };
    }

    private void OnSettings()
    {
        ApplyTransparency();
        Place();
#if WINDOWS
        SyncAppBar();
#endif
        UpdateRegion();
    }

    public void SetScreen(Screen s)
    {
        Screen = s;
        View.Monitor = s.Bounds.Position;
        Place();
#if WINDOWS
        SyncAppBar();
#endif
    }

    /// <summary>Letakkan jendela di tepi bawah layarnya (dengan geseran sembunyi otomatis).</summary>
    public void Place()
    {
        var b = Screen.Bounds;
        double sc = Screen.Scaling;
        Width = b.Width / sc;
        Height = WindowH;
        int hPx = (int)Math.Ceiling(WindowH * sc);
        int slide = (int)Math.Round(_hide.Value * hPx);
        if (Settings.Current.Top)
        {
            int top = b.Y;
#if WINDOWS
            if (_appBar != null && !Settings.Current.AutoHide && _appBar.TopEdge >= b.Y && _appBar.TopEdge < b.Bottom) top = _appBar.TopEdge;
#endif
            // Di atas layar, bar sembunyi dengan naik ke luar layar.
            Position = new PixelPoint(b.X, top - slide);
            return;
        }
        int bottom = b.Bottom;
#if WINDOWS
        // Kalau taskbar Windows tetap tampil di bawah, bar duduk tepat di atasnya.
        if (_appBar != null && !Settings.Current.AutoHide && _appBar.Bottom > b.Y && _appBar.Bottom <= b.Bottom) bottom = _appBar.Bottom;
#endif
        Position = new PixelPoint(b.X, bottom - hPx + slide);
    }

    // ---------- Sembunyi otomatis dan layar penuh ----------

    public void SetHidden(bool hidden)
    {
        double target = hidden ? 1 : 0;
        if (Math.Abs(_hide.Target - target) < 0.01) return;
        double k = Settings.Current.MotionScale;
        _hide.Set(target, hidden ? 0.32 * k : 0.26 * k, hidden ? 1 : 0.86);
        if (!AnimControl.AnimationsEnabled) { _hide.Snap(target); Place(); return; }
        if (!_hideLoop) { _hideLoop = true; _last = TimeSpan.Zero; RequestAnimationFrame(HideFrame); }
    }

    private void HideFrame(TimeSpan t)
    {
        double dt = _last == TimeSpan.Zero ? 1 / 60.0 : Math.Clamp((t - _last).TotalSeconds, 0.001, 0.05);
        _last = t;
        bool m = _hide.Step(dt);
        Place();
        if (m) RequestAnimationFrame(HideFrame); else _hideLoop = false;
    }

    public void SetFullscreen(bool full)
    {
        if (_fullscreenHere == full) return;
        _fullscreenHere = full;
        if (full) Hide(); else { Show(); KeepOnTop(); }
    }

    public bool FullscreenHere => _fullscreenHere;

    // ---------- Windows ----------

    private void OnOpenedNative()
    {
        _src.AddOwnWindow(Handle);
#if WINDOWS
        var h = Handle;
        long ex = Native.GetWindowLongPtr(h, Native.GWL_EXSTYLE).ToInt64();
        ex |= Native.WS_EX_TOOLWINDOW | Native.WS_EX_NOACTIVATE;
        ex &= ~Native.WS_EX_APPWINDOW;
        Native.SetWindowLongPtr(h, Native.GWL_EXSTYLE, new IntPtr(ex));
        _appBar = new AppBar(this);
        _appBar.HookShell();
        SyncAppBar();
        UpdateRegion();
#endif
    }

    public void KeepOnTop()
    {
#if WINDOWS
        if (_fullscreenHere || Handle == IntPtr.Zero) return;
        Native.SetWindowPos(Handle, Native.HWND_TOPMOST, 0, 0, 0, 0, Native.SWP_NOMOVE | Native.SWP_NOSIZE | Native.SWP_NOACTIVATE);
#endif
    }

#if WINDOWS
    private void SyncAppBar()
    {
        if (_appBar == null) return;
        if (Settings.Current.AutoHide) _appBar.Remove();
        else _appBar.Reserve(Screen.Bounds, (int)Math.Ceiling(ReserveH * Screen.Scaling));
        Place();
    }

    /// <summary>Windows mengubah tata letak appbar (misalnya resolusi berubah): pasang ulang.</summary>
    public void AppBarChanged()
    {
        if (_appBar != null && !Settings.Current.AutoHide)
            _appBar.Reserve(Screen.Bounds, (int)Math.Ceiling(ReserveH * Screen.Scaling), true);
        Place();
    }
#endif

    /// <summary>Di gaya mengambang hanya pil yang bisa diklik; sisanya tembus ke desktop.</summary>
    private void UpdateRegion()
    {
#if WINDOWS
        var h = Handle;
        if (h == IntPtr.Zero) return;
        double s = RenderScaling;
        PixelRect r;
        if (Settings.Current.Floating || BarView.Room > 0)
        {
            var p = View.HitRect.Inflate(Settings.Current.Floating ? new Thickness(4, 4, 4, 2) : new Thickness(0, 0, 0, 0));
            r = new PixelRect((int)Math.Floor(p.X * s), (int)Math.Floor(p.Y * s), (int)Math.Ceiling(p.Width * s), (int)Math.Ceiling(p.Height * s));
        }
        else r = new PixelRect(0, 0, (int)Math.Ceiling(Bounds.Width * s) + 2, (int)Math.Ceiling(Bounds.Height * s) + 2);
        if (r == _lastRegion) return;
        _lastRegion = r;
        var rgn = Native.CreateRectRgn(r.X, r.Y, r.Right, r.Bottom);
        Native.SetWindowRgn(h, rgn, true); // Windows memiliki region ini sekarang, jangan dihapus.
#endif
    }

    protected override void OnClosed(EventArgs e)
    {
        Settings.Changed -= OnSettings;
        View.Detach();
#if WINDOWS
        _appBar?.Remove();
#endif
        base.OnClosed(e);
    }
}
