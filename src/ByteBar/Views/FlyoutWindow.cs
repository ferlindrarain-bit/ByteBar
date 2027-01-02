using System;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Threading;

namespace ByteBar.Views;

/// <summary>
/// Jendela panel yang muncul di atas bar (Start, pusat cepat, kalender, pratinjau, menu).
/// Muncul dengan naik dan membesar sedikit memakai pegas, hilang dengan cepat.
/// </summary>
public class FlyoutWindow : Window
{
    public const double Shadow = 22;
    public Border Card { get; }
    private readonly Border _outer;
    private readonly Spring _t = new(0) { Epsilon = 0.002 };
    private bool _loop, _closing;
    private TimeSpan _last;
    private PixelPoint _anchor;
    private double _gap;
    public bool Activating { get; }
    public bool IsOpen { get; private set; }
    /// <summary>Isi sudah selesai muncul (dipakai pratinjau untuk menampilkan isi jendela).</summary>
    public event Action? Shown;
    public event Action? Dismissed;
    /// <summary>Tombol bar yang membuka panel ini (untuk buka/tutup dengan klik yang sama).</summary>
    public object? Owner2 { get; set; }

    public FlyoutWindow(bool activating)
    {
        Activating = activating;
        SystemDecorations = SystemDecorations.None;
        Background = Brushes.Transparent;
        TransparencyLevelHint = new[] { WindowTransparencyLevel.Transparent };
        Topmost = true;
        ShowInTaskbar = false;
        CanResize = false;
        ShowActivated = activating;
        SizeToContent = SizeToContent.WidthAndHeight;
        WindowStartupLocation = WindowStartupLocation.Manual;
        Title = "Byte Bar";

        Card = CreateCard();
        Card.Focusable = true;
        _outer = new Border { Padding = new Thickness(Shadow), Child = Card, Background = Brushes.Transparent };
        Content = _outer;
        // Saat file sedang diseret keluar dari Saku, panel tetap terbuka sampai file dilepas.
        Deactivated += (_, _) => { if (Activating && IsOpen && !ShelfView.Dragging) Dismiss(); };
        Opened += (_, _) => NativeStyle();
    }

    /// <summary>Kartu gelap dengan bayangan, juga dipakai untuk gambar pratinjau.</summary>
    public static Border CreateCard()
    {
        return new Border
        {
            CornerRadius = new CornerRadius(18),
            // Hitam pekat seperti bar, dengan garis rambut yang sama.
            Background = new SolidColorBrush(Color.FromArgb(0xF8, 0, 0, 0)),
            BorderBrush = new SolidColorBrush(Tone.Hair(0.13)),
            BorderThickness = new Thickness(1),
            BoxShadow = new BoxShadows(new BoxShadow { OffsetY = 10, Blur = 30, Spread = -6, Color = Color.FromArgb(150, 0, 0, 0) }),
            RenderTransformOrigin = new RelativePoint(0.5, 1, RelativeUnit.Relative),
            Opacity = 0,
        };
    }

    public Control? Body { get => Card.Child as Control; set => Card.Child = value; }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.Key == Key.Escape) { Dismiss(); e.Handled = true; }
    }

    /// <summary>Tampilkan dengan sisi bawah kartu di atas titik anchor (piksel layar, tengah atas tombol).</summary>
    public void ShowAbove(PixelPoint anchor, double gapDip = 10)
    {
        _anchor = anchor;
        _gap = gapDip;
        _closing = false;
        if (!IsVisible)
        {
            Position = new PixelPoint(-32000, -32000);
            Show();
            Dispatcher.UIThread.Post(() => { Place(); Begin(); }, DispatcherPriority.Loaded);
        }
        else
        {
            Place();
            Begin();
            Dispatcher.UIThread.Post(Place, DispatcherPriority.Loaded);
        }
        IsOpen = true;
        if (Activating)
        {
            Activate();
            // Supaya Esc tetap sampai walau panel tidak punya kotak ketik.
            Dispatcher.UIThread.Post(() =>
            {
                if (IsOpen && FocusManager?.GetFocusedElement() == null) Card.Focus();
            }, DispatcherPriority.Input);
        }
    }

    // Isi panel bisa tumbuh atau menyusut saat terbuka (file dihapus dari Saku, fokus dimulai).
    // Panel tetap menempel di atas bar, tidak menggantung di posisi lamanya.
    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == ClientSizeProperty && IsOpen && !_closing && IsVisible) Place();
    }

    /// <summary>Panel terbuka ke bawah (bar ada di atas layar).</summary>
    public bool OpensDown { get; private set; }
    /// <summary>Panel terbuka ke samping: 1 ke kanan (bar di kiri), -1 ke kiri (bar di kanan), 0 tidak.</summary>
    public int Side { get; private set; }

    /// <summary>Hitung ulang posisi (misal setelah isinya berubah ukuran).</summary>
    public void Place()
    {
        var screen = Screens.ScreenFromPoint(_anchor) ?? Screens.Primary;
        if (screen == null) return;
        double sc = screen.Scaling;
        var size = ClientSize;
        if (size.Width < 2) { UpdateLayout(); size = ClientSize; }
        int w = (int)Math.Ceiling(size.Width * sc), h = (int)Math.Ceiling(size.Height * sc);
        int sh = (int)(Shadow * sc);
        var b = screen.Bounds;
        string edge = Settings.Current.Edge;
        int x, y;
        if (edge is "Kiri" or "Kanan")
        {
            // Bar tegak: panel terbuka ke samping, sejajar dengan tombol yang membukanya.
            Side = edge == "Kiri" ? 1 : -1;
            OpensDown = false;
            x = edge == "Kiri" ? _anchor.X + (int)(_gap * sc) - sh : _anchor.X - (int)(_gap * sc) - w + sh;
            y = _anchor.Y - h / 2;
            int minY = b.Y + (int)(6 * sc) - sh, maxY = b.Bottom - (int)(6 * sc) + sh - h;
            y = Math.Clamp(y, minY, Math.Max(minY, maxY));
            Position = new PixelPoint(x, y);
            int cardH = h - 2 * sh;
            if (cardH > 0)
            {
                double oy = Math.Clamp((_anchor.Y - (y + sh)) / (double)cardH, 0.12, 0.88);
                Card.RenderTransformOrigin = new RelativePoint(edge == "Kiri" ? 0 : 1, oy, RelativeUnit.Relative);
            }
            return;
        }
        Side = 0;
        x = _anchor.X - w / 2;
        int minX = b.X + (int)(6 * sc) - sh, maxX = b.Right - (int)(6 * sc) + sh - w;
        x = Math.Clamp(x, minX, Math.Max(minX, maxX));
        // Bar di atas layar: panel turun dari bawah bar. Bar di bawah: panel naik di atas bar.
        bool below = _anchor.Y < b.Y + b.Height / 2;
        if (below)
        {
            y = _anchor.Y + (int)(_gap * sc) - sh;
            y = Math.Min(b.Bottom + sh - (int)(6 * sc) - h, y);
        }
        else
        {
            y = _anchor.Y - (int)(_gap * sc) - h + sh;
            y = Math.Max(b.Y - sh + (int)(6 * sc), y);
        }
        OpensDown = below;
        Position = new PixelPoint(x, y);
        // Kartu tumbuh dari arah tombol yang membukanya, bukan selalu dari tengah.
        int cardW = w - 2 * sh;
        if (cardW > 0)
        {
            double ox = Math.Clamp((_anchor.X - (x + sh)) / (double)cardW, 0.12, 0.88);
            Card.RenderTransformOrigin = new RelativePoint(ox, below ? 0 : 1, RelativeUnit.Relative);
        }
    }

    private void Begin()
    {
        _t.Set(1, 0.34 * Settings.Current.MotionScale, 0.78);
        Loop();
    }

    public void Dismiss()
    {
        if (!IsOpen) return;
        IsOpen = false;
        _closing = true;
        _t.Set(0, 0.2 * Settings.Current.MotionScale, 1);
        OnClosingAnim();
        Loop();
    }

    /// <summary>Mulai menutup (dipakai pratinjau untuk melepas isi jendela langsung).</summary>
    public event Action? StartedClosing;
    /// <summary>Kapan terakhir kali mulai menutup (supaya klik tombol yang sama tidak langsung membuka lagi).</summary>
    public DateTime ClosedAt { get; private set; }

    protected virtual void OnClosingAnim()
    {
        ClosedAt = DateTime.UtcNow;
        StartedClosing?.Invoke();
    }

    /// <summary>Tutup langsung tanpa gerak.</summary>
    public void HideNow()
    {
        IsOpen = false;
        _closing = false;
        _t.Snap(0);
        Apply();
        OnClosingAnim();
        Hide();
        Dismissed?.Invoke();
    }

    private void Loop()
    {
        if (!AnimControl.AnimationsEnabled)
        {
            for (int i = 0; i < 2000 && _t.Step(1 / 60.0); i++) { }
            Apply();
            Finish();
            return;
        }
        if (_loop) return;
        _loop = true;
        _last = TimeSpan.Zero;
        RequestAnimationFrame(Frame);
    }

    private void Frame(TimeSpan t)
    {
        double dt = _last == TimeSpan.Zero ? 1 / 60.0 : Math.Clamp((t - _last).TotalSeconds, 0.001, 0.05);
        _last = t;
        bool more = _t.Step(dt);
        Apply();
        if (more) RequestAnimationFrame(Frame);
        else { _loop = false; Finish(); }
    }

    private void Finish()
    {
        if (_closing && _t.Value <= 0.001)
        {
            _closing = false;
            Hide();
            Dismissed?.Invoke();
        }
        else if (!_closing) Shown?.Invoke();
    }

    private readonly TranslateTransform _bodyShift = new();

    private void Apply()
    {
        double v = _t.Value;
        Card.Opacity = Math.Clamp(v * 1.4, 0, 1);
        double s = 0.94 + 0.06 * v;
        double dir = OpensDown ? -1 : 1;
        var m = Side != 0
            ? Matrix.CreateScale(s, s) * Matrix.CreateTranslation(-(1 - v) * 14 * Side, 0)
            : Matrix.CreateScale(s, s) * Matrix.CreateTranslation(0, (1 - v) * 14 * dir);
        Card.RenderTransform = new MatrixTransform(m);
        // Isinya menyusul sedikit sesudah kartunya, jadi panel terasa terbuka, bukan sekadar muncul.
        if (Card.Child is Control body && (body.RenderTransform == null || body.RenderTransform == _bodyShift))
        {
            double c = _closing ? v : Math.Clamp((v - 0.18) / 0.82, 0, 1);
            body.Opacity = Math.Clamp(c * 1.2, 0, 1);
            if (Side != 0) { _bodyShift.X = -(1 - c) * 6 * Side; _bodyShift.Y = 0; }
            else { _bodyShift.X = 0; _bodyShift.Y = (1 - c) * 6 * dir; }
            body.RenderTransform = _bodyShift;
        }
    }

    public double Progress => _t.Value;

    /// <summary>Kotak kartu di layar (piksel), atau null kalau belum tampil.</summary>
    public PixelRect? CardScreenRect()
    {
        if (!IsVisible) return null;
        var tl = Card.TranslatePoint(new Point(0, 0), this);
        if (tl == null) return null;
        var a = this.PointToScreen(tl.Value);
        var b = this.PointToScreen(tl.Value + new Point(Card.Bounds.Width, Card.Bounds.Height));
        return new PixelRect(a, b);
    }

    public IntPtr Handle => TryGetPlatformHandle()?.Handle ?? IntPtr.Zero;

#if WINDOWS
    private bool _hooked;

    /// <summary>Area bayangan di luar kartu tembus klik, supaya bar di bawahnya tetap bisa diklik.</summary>
    private IntPtr HitTest(IntPtr hwnd, uint msg, IntPtr w, IntPtr l, ref bool handled)
    {
        if (msg != 0x0084) return IntPtr.Zero; // WM_NCHITTEST
        try
        {
            long lp = l.ToInt64();
            var pt = new PixelPoint((short)(lp & 0xFFFF), (short)((lp >> 16) & 0xFFFF));
            var tl = Card.TranslatePoint(new Point(0, 0), this);
            if (tl == null) return IntPtr.Zero;
            var a = this.PointToScreen(tl.Value);
            var b = this.PointToScreen(tl.Value + new Point(Card.Bounds.Width, Card.Bounds.Height));
            if (pt.X < a.X || pt.X >= b.X || pt.Y < a.Y || pt.Y >= b.Y)
            {
                handled = true;
                return new IntPtr(-1); // HTTRANSPARENT
            }
        }
        catch { }
        return IntPtr.Zero;
    }
#endif

    private void NativeStyle()
    {
#if WINDOWS
        var h = Handle;
        if (h == IntPtr.Zero) return;
        long ex = Services.Native.GetWindowLongPtr(h, Services.Native.GWL_EXSTYLE).ToInt64();
        ex |= Services.Native.WS_EX_TOOLWINDOW;
        if (!Activating) ex |= Services.Native.WS_EX_NOACTIVATE;
        ex &= ~Services.Native.WS_EX_APPWINDOW;
        Services.Native.SetWindowLongPtr(h, Services.Native.GWL_EXSTYLE, new IntPtr(ex));
        if (!_hooked)
        {
            _hooked = true;
            Win32Properties.AddWndProcHookCallback(this, HitTest);
        }
#endif
        OwnHandle?.Invoke(Handle);
    }

    /// <summary>Dipanggil dengan handle jendela ini supaya tidak dianggap aplikasi.</summary>
    public static Action<IntPtr>? OwnHandle { get; set; }
}
