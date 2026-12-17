using System;
using System.Globalization;
using Avalonia;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Threading;

namespace ByteBar.Views;

/// <summary>
/// Lagu yang sedang diputar, langsung di bar: sampul, judul, dan equalizer yang bergerak mengikuti
/// irama. Saat kursor masuk, judulnya bergeser keluar dan tombol putar muncul di tempat yang sama,
/// jadi bar tidak ikut bergeser. Ganti lagu membuat judul lama naik dan judul baru masuk dari bawah.
/// </summary>
public sealed class NowPlayingButton : BarButton
{
    private static readonly Typeface Bold = new("Inter", FontStyle.Normal, FontWeight.SemiBold);
    private static readonly Typeface Reg = new("Inter", FontStyle.Normal, FontWeight.Normal);
    private static readonly CultureInfo C = CultureInfo.InvariantCulture;

    public MediaInfo? Media { get; private set; }
    private MediaInfo? _old;
    private readonly Spring _swap = new(1) { Epsilon = 0.004 };
    private readonly Spring _ctl = new(0) { Epsilon = 0.003 };
    private readonly Spring _tap = new(0) { Epsilon = 0.01 };
    private readonly DispatcherTimer _eq;
    private double _downX = -1, _moveX = -1;
    private MediaCmd? _tapCmd;

    public double BarH { get; set; } = 44;
    private double ArtS => Math.Round(BarH * 0.6);
    private const double PadL = 6, TextW = 116, EqW = 14, PadR = 10, Gap = 9;
    /// <summary>Lebar penuh tombol ini di bar.</summary>
    public double FullW => PadL + ArtS + Gap + TextW + 8 + EqW + PadR;

    public NowPlayingButton()
    {
        Corner = 12;
        _eq = new DispatcherTimer(TimeSpan.FromMilliseconds(70), DispatcherPriority.Render, (_, _) => InvalidateVisual());
        DetachedFromVisualTree += (_, _) => _eq.Stop();
        AttachedToVisualTree += (_, _) => SyncEq();
    }

    public void Set(MediaInfo? m)
    {
        var prev = Media;
        Media = m;
        if (prev != null && m != null && (prev.Title != m.Title || prev.Artist != m.Artist))
        {
            _old = prev;
            _swap.Snap(0);
            _swap.Set(1, T(0.42), 0.86);
            Kick();
        }
        SyncEq();
        InvalidateVisual();
    }

    private void SyncEq()
    {
        if (Media is { Playing: true } && IsVisible && VisualRoot != null) _eq.Start(); else _eq.Stop();
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == IsVisibleProperty) SyncEq();
    }

    // ---------- Zona tombol ----------
    private double CtlLeft => PadL + ArtS + Gap;
    private double CtlRight => FullW - PadR + 4;

    /// <summary>Perintah di bawah posisi x, atau null kalau di sampul.</summary>
    private MediaCmd? CmdAt(double x)
    {
        if (x < CtlLeft - 4) return null;
        double w = (CtlRight - CtlLeft) / 3;
        int i = Math.Clamp((int)((x - CtlLeft) / w), 0, 2);
        return i switch { 0 => MediaCmd.Prev, 1 => MediaCmd.PlayPause, _ => MediaCmd.Next };
    }

    /// <summary>Perintah dari tekanan terakhir (null kalau yang ditekan sampulnya).</summary>
    public MediaCmd? PressedCommand => _downX < 0 ? null : CmdAt(_downX);

    /// <summary>Efek kecil saat tombol putar ditekan.</summary>
    public void Tap(MediaCmd c)
    {
        _tapCmd = c;
        _tap.Snap(1);
        _tap.Set(0, T(0.4), 0.7);
        Kick();
    }

    protected override void OnPointerEntered(PointerEventArgs e)
    {
        base.OnPointerEntered(e);
        _ctl.Set(1, T(0.26), 0.9);
        Kick();
    }

    protected override void OnPointerExited(PointerEventArgs e)
    {
        base.OnPointerExited(e);
        _moveX = -1;
        _ctl.Set(0, T(0.34), 1);
        Kick();
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        double x = e.GetPosition(this).X;
        if (CmdAt(x) != CmdAt(_moveX)) InvalidateVisual();
        _moveX = x;
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        _downX = e.GetPosition(this).X;
        base.OnPointerPressed(e);
    }

    protected override bool Step(double dt)
    {
        bool m = base.Step(dt);
        m |= _swap.Step(dt);
        m |= _ctl.Step(dt);
        m |= _tap.Step(dt);
        return m;
    }

    // Tekanan hanya mengecilkan sampul, bukan seluruh tombol.
    public override void Render(DrawingContext ctx)
    {
        var r = new Rect(Bounds.Size);
        if (r.Width < 4) return;
        using (ctx.PushClip(new RoundedRect(r.Deflate(new Thickness(0, 3)), Corner)))
        {
            DrawHover(ctx, r.Deflate(new Thickness(1, 4)));
            RenderContent(ctx, r);
        }
    }

    protected override void RenderContent(DrawingContext ctx, Rect r)
    {
        var m = Media;
        if (m == null) return;
        double fade = Math.Clamp((r.Width - 30) / Math.Max(1, FullW - 30), 0, 1);
        using var op = ctx.PushOpacity(fade);

        // Sampul.
        double a = ArtS, ay = Math.Round((r.Height - a) / 2);
        double press = CmdAt(_downX) == null ? PressS.Value : 0;
        double sc = 1 - 0.08 * press;
        var ar = new Rect(PadL + a * (1 - sc) / 2, ay + a * (1 - sc) / 2, a * sc, a * sc);
        DrawArt(ctx, m.Art, ar, 1);
        if (_old != null && _swap.Value < 0.999) DrawArt(ctx, _old.Art, ar, 1 - Math.Clamp(_swap.Value, 0, 1));
        if (!m.Playing)
            ctx.DrawRectangle(new SolidColorBrush(Color.FromArgb(90, 0, 0, 0)), null, ar, 7, 7);

        double ctl = Math.Clamp(_ctl.Value, 0, 1);
        double tx = CtlLeft;
        var textRect = new Rect(tx, 0, TextW, r.Height);

        // Judul dan penyanyi, bergeser ke kiri dan memudar saat tombol muncul.
        if (ctl < 0.999)
        {
            double off = -10 * ctl;
            using (ctx.PushOpacity(1 - ctl))
            using (ctx.PushClip(textRect))
            {
                double sw = Math.Clamp(_swap.Value, 0, 1.2);
                if (_old != null && sw < 0.999) DrawTexts(ctx, _old, tx + off, r.Height, -12 * sw, 1 - sw);
                DrawTexts(ctx, m, tx + off, r.Height, 12 * (1 - sw), Math.Clamp(sw, 0, 1));
            }
            DrawEq(ctx, m.Playing, new Rect(tx + TextW + 8, 0, EqW, r.Height), 1 - ctl);
        }

        // Tombol sebelumnya, putar/jeda, berikutnya.
        if (ctl > 0.001)
        {
            double w = (CtlRight - CtlLeft) / 3;
            var hover = IsHovered && _moveX >= 0 ? CmdAt(_moveX) : null;
            using (ctx.PushOpacity(ctl))
            {
                for (int i = 0; i < 3; i++)
                {
                    var cmd = i == 0 ? MediaCmd.Prev : i == 1 ? MediaCmd.PlayPause : MediaCmd.Next;
                    bool enabled = cmd switch { MediaCmd.Prev => m.CanPrev, MediaCmd.Next => m.CanNext, _ => true };
                    double cx = CtlLeft + w * i + w / 2 + 8 * (1 - ctl);
                    double cy = r.Height / 2;
                    double big = cmd == MediaCmd.PlayPause ? 1 : 0;
                    double s = (cmd == MediaCmd.PlayPause ? 28 : 26);
                    double tap = _tapCmd == cmd ? Math.Clamp(_tap.Value, 0, 1) : 0;
                    double k = 1 - 0.12 * tap;
                    if (big > 0)
                        ctx.DrawEllipse(new SolidColorBrush(Tone.Bone), null, new Point(cx, cy), s / 2 * k, s / 2 * k);
                    else if (hover == cmd && enabled)
                        ctx.DrawEllipse(new SolidColorBrush(Tone.Hair(0.1)), null, new Point(cx, cy), s / 2, s / 2);
                    string g = cmd switch { MediaCmd.Prev => "prev", MediaCmd.Next => "next", _ => m.Playing ? "pause" : "play" };
                    double gs = (big > 0 ? 13 : 15) * k;
                    var col = big > 0 ? Colors.Black : enabled ? Tone.Bone : Tone.Hair(0.25);
                    Glyphs.Draw(ctx, g, new Rect(cx - gs / 2, cy - gs / 2, gs, gs), col, big > 0 ? 2.2 : 1.8);
                }
            }
        }
    }

    private static void DrawArt(DrawingContext ctx, Bitmap? art, Rect ar, double alpha)
    {
        if (alpha <= 0.01) return;
        using var op = ctx.PushOpacity(alpha);
        if (art != null)
        {
            using (ctx.PushClip(new RoundedRect(ar, 7)))
            using (ctx.PushRenderOptions(new RenderOptions { BitmapInterpolationMode = BitmapInterpolationMode.HighQuality }))
                ctx.DrawImage(art, new Rect(art.Size), ar);
            ctx.DrawRectangle(null, new Pen(new SolidColorBrush(Tone.Hair(0.12)), 1), ar.Deflate(0.5), 6.5, 6.5);
        }
        else
        {
            ctx.DrawRectangle(new SolidColorBrush(Tone.WithAlpha(Tone.Accent, 0.2)), null, ar, 7, 7);
            double g = ar.Width * 0.55;
            Glyphs.Draw(ctx, "music", new Rect(ar.Center.X - g / 2, ar.Center.Y - g / 2, g, g), Tone.Accent);
        }
    }

    private static void DrawTexts(DrawingContext ctx, MediaInfo m, double x, double h, double dy, double alpha)
    {
        if (alpha <= 0.01) return;
        var t = new FormattedText(m.Title, C, FlowDirection.LeftToRight, Bold, 12.5, new SolidColorBrush(m.Playing ? Tone.Bone : Tone.WithAlpha(Tone.Bone, 0.7)));
        var who = string.IsNullOrWhiteSpace(m.Artist) ? (m.Playing ? L.T("Sedang diputar", "Now playing") : L.T("Dijeda", "Paused")) : m.Artist;
        var s = new FormattedText(who, C, FlowDirection.LeftToRight, Reg, 11, new SolidColorBrush(Tone.Ash));
        t.MaxLineCount = 1; s.MaxLineCount = 1;
        double total = t.Height + s.Height - 3;
        double y = (h - total) / 2 + dy;
        using var op = ctx.PushOpacity(alpha);
        bool cut = t.Width > TextW || s.Width > TextW;
        if (cut)
        {
            // Teks yang terlalu panjang memudar di ujung kanan, bukan dipotong dengan titik-titik.
            var mask = new LinearGradientBrush
            {
                StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative),
                EndPoint = new RelativePoint(1, 0, RelativeUnit.Relative),
                GradientStops = { new GradientStop(Colors.White, 0.78), new GradientStop(Colors.Transparent, 1) },
            };
            using (ctx.PushOpacityMask(mask, new Rect(x, 0, TextW, h)))
            {
                ctx.DrawText(t, new Point(x, y));
                ctx.DrawText(s, new Point(x, y + t.Height - 3));
            }
        }
        else
        {
            ctx.DrawText(t, new Point(x, y));
            ctx.DrawText(s, new Point(x, y + t.Height - 3));
        }
    }

    private static void DrawEq(DrawingContext ctx, bool playing, Rect r, double alpha)
    {
        if (alpha <= 0.01) return;
        double t = DateTime.UtcNow.TimeOfDay.TotalSeconds;
        var b = new SolidColorBrush(playing ? Tone.Accent : Tone.Hair(0.3), alpha);
        double baseY = r.Height / 2 + 7;
        for (int i = 0; i < 4; i++)
        {
            double h = 2.5;
            if (playing)
            {
                double ph = t * (4.3 + i * 1.3) + i * 2.1;
                h = 3 + 11 * (0.5 + 0.5 * Math.Sin(ph)) * (0.55 + 0.45 * Math.Abs(Math.Sin(ph * 0.41 + i)));
            }
            double x = r.X + i * 3.6;
            ctx.DrawRectangle(b, null, new RoundedRect(new Rect(x, baseY - h, 2, h), 1));
        }
    }
}
