using System;
using Avalonia;
using Avalonia.Input;
using Avalonia.Media;

namespace ByteBar.Views;

/// <summary>Tombol dasar di bar: latar saat kursor di atasnya, mengecil sedikit saat ditekan.</summary>
public class BarButton : AnimControl, Avalonia.Rendering.ICustomHitTest
{
    public bool HitTest(Point point) => IsVisible && new Rect(Bounds.Size).Contains(point);

    protected readonly Spring HoverS = new(0) { Epsilon = 0.003 };
    protected readonly Spring PressS = new(0) { Epsilon = 0.003 };
    public bool IsHovered { get; private set; }
    public double Corner { get; set; } = 11;
    /// <summary>Teks petunjuk yang muncul saat kursor diam di atas tombol.</summary>
    public string? Tip { get; set; }

    public event Action<BarButton, MouseButton>? Clicked;
    public event Action<BarButton, bool>? HoverChanged;
    public event Action<BarButton, double>? Wheel;
    /// <summary>Seret mendatar dimulai / bergerak / selesai (posisi X di induk).</summary>
    public event Action<BarButton, double>? DragStarted, DragMoved, DragEnded;
    public bool CanDrag { get; set; }

    private Point? _downAt;
    private bool _dragging;
    /// <summary>Sedang ada ikon yang diseret (pratinjau dan tooltip ditahan dulu).</summary>
    public static bool AnyDragging { get; private set; }
    /// <summary>Dipanggil saat seret dimulai.</summary>
    public static event Action? AnyDragStarted;
    private MouseButton _downButton;

    public BarButton()
    {
        Cursor = new Cursor(StandardCursorType.Arrow);
        ClipToBounds = false;
    }

    protected override void OnPointerEntered(PointerEventArgs e)
    {
        base.OnPointerEntered(e);
        IsHovered = true;
        HoverS.Set(1, T(0.22), 1);
        Kick();
        HoverChanged?.Invoke(this, true);
    }

    protected override void OnPointerExited(PointerEventArgs e)
    {
        base.OnPointerExited(e);
        IsHovered = false;
        HoverS.Set(0, T(0.3), 1);
        if (!_dragging) PressS.Set(0, T(0.3), 0.7);
        Kick();
        HoverChanged?.Invoke(this, false);
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        var k = e.GetCurrentPoint(this).Properties.PointerUpdateKind;
        _downButton = k switch
        {
            PointerUpdateKind.MiddleButtonPressed => MouseButton.Middle,
            PointerUpdateKind.RightButtonPressed => MouseButton.Right,
            _ => MouseButton.Left,
        };
        _downAt = e.GetPosition(this);
        PressS.Set(1, T(0.16), 1);
        Kick();
        e.Pointer.Capture(this);
        e.Handled = true;
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        if (_downAt is not { } d || !CanDrag || _downButton != MouseButton.Left) return;
        var p = e.GetPosition(this);
        double px = e.GetPosition(Parent as Visual ?? this).X;
        if (!_dragging && Math.Abs(p.X - d.X) > 6)
        {
            _dragging = true;
            AnyDragging = true;
            AnyDragStarted?.Invoke();
            PressS.Set(0, T(0.25), 0.8);
            Kick();
            DragStarted?.Invoke(this, px);
        }
        if (_dragging) DragMoved?.Invoke(this, px);
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        base.OnPointerReleased(e);
        bool wasDrag = _dragging, wasDown = _downAt != null;
        _dragging = false;
        e.Pointer.Capture(null);
        PressS.Set(0, T(0.34), 0.55);
        Kick();
        AnyDragging = false;
        _downAt = null;
        if (!wasDown) { e.Handled = true; return; } // seret yang sudah berakhir, jangan dianggap klik
        if (wasDrag) { DragEnded?.Invoke(this, e.GetPosition(Parent as Visual ?? this).X); return; }
        var p = e.GetPosition(this);
        if (p.X >= 0 && p.Y >= 0 && p.X <= Bounds.Width && p.Y <= Bounds.Height)
            Clicked?.Invoke(this, e.InitialPressMouseButton);
        e.Handled = true;
    }

    protected override void OnPointerCaptureLost(PointerCaptureLostEventArgs e)
    {
        base.OnPointerCaptureLost(e);
        if (_dragging) { _dragging = false; AnyDragging = false; DragEnded?.Invoke(this, double.NaN); }
        _downAt = null;
        PressS.Set(0, T(0.3), 0.7);
        Kick();
    }

    protected override void OnPointerWheelChanged(PointerWheelEventArgs e)
    {
        base.OnPointerWheelChanged(e);
        Wheel?.Invoke(this, e.Delta.Y);
        e.Handled = true;
    }

    protected override bool Step(double dt)
    {
        bool a = HoverS.Step(dt);
        bool b = PressS.Step(dt);
        return a | b;
    }

    /// <summary>Gambar latar hover. Turunan menggambar isinya setelah ini.</summary>
    protected void DrawHover(DrawingContext ctx, Rect r)
    {
        double a = 0.075 * HoverS.Value + 0.04 * Math.Max(0, PressS.Value);
        if (a <= 0.002) return;
        ctx.DrawRectangle(new SolidColorBrush(Color.FromArgb((byte)(a * 255), 255, 255, 255)), null, r, Corner, Corner);
    }

    /// <summary>Skala saat ditekan (sedikit mengecil, memantul saat dilepas).</summary>
    protected double PressScale => 1 - 0.085 * PressS.Value;

    public override void Render(DrawingContext ctx)
    {
        var r = new Rect(Bounds.Size);
        var s = PressScale;
        if (BarView.Vertical && CounterRotate)
        {
            // Bar tegak diputar 90 derajat searah jarum jam. Isi tombol diputar balik, jadi digambar tegak
            // di kotak yang lebar dan tingginya tertukar: lebarnya tebal bar, tingginya panjang tombol.
            var up = new Rect(0, 0, r.Height, r.Width);
            var m = Matrix.CreateTranslation(-up.Width / 2, -up.Height / 2) * Matrix.CreateScale(s, s) * Matrix.CreateRotation(-Math.PI / 2) * Matrix.CreateTranslation(r.Width / 2, r.Height / 2);
            using (ctx.PushTransform(m))
            {
                DrawBackground(ctx, up);
                RenderContent(ctx, up);
            }
            return;
        }
        using (ctx.PushTransform(Matrix.CreateTranslation(-r.Width / 2, -r.Height / 2) * Matrix.CreateScale(s, s) * Matrix.CreateTranslation(r.Width / 2, r.Height / 2)))
        {
            DrawBackground(ctx, r);
            RenderContent(ctx, r);
        }
    }

    /// <summary>Isi diputar balik di bar tegak (garis pemisah tipis tidak perlu).</summary>
    protected virtual bool CounterRotate => true;

    protected virtual void RenderContent(DrawingContext ctx, Rect r) { }

    /// <summary>Latar tombol (bawaan: kotak bulat saat disorot).</summary>
    protected virtual void DrawBackground(DrawingContext ctx, Rect r) => DrawHover(ctx, r.Deflate(new Thickness(1, 4)));

}

/// <summary>Tombol dengan satu ikon garis.</summary>
public class GlyphButton : BarButton
{
    public string Glyph { get; set; } = "apps";
    public double GlyphSize { get; set; } = 18;
    public Color Color { get; set; } = Color.Parse("#EDEDE8");

    protected override void RenderContent(DrawingContext ctx, Rect r)
    {
        var g = GlyphSize;
        Glyphs.Draw(ctx, Glyph, new Rect((r.Width - g) / 2, (r.Height - g) / 2, g, g), Color);
    }
}

/// <summary>Ikon tray aplikasi lain (Discord, antivirus, OneDrive) di bar.</summary>
public sealed class TrayButton : BarButton
{
    public TrayIcon Item { get; private set; }
    public double IconPx { get; set; } = 18;
    private DateTime _lastLeft;

    public TrayButton(TrayIcon t)
    {
        Item = t;
        Corner = 8;
        Tip = t.Title;
    }

    public void Update(TrayIcon t)
    {
        Item = t;
        Tip = t.Title;
        InvalidateVisual();
    }

    /// <summary>Klik kiri kedua yang cepat dianggap klik ganda, sama seperti di taskbar Windows.</summary>
    public TrayMouse Kind(MouseButton m)
    {
        if (m == MouseButton.Right) return TrayMouse.Right;
        if (m == MouseButton.Middle) return TrayMouse.Middle;
        var now = DateTime.UtcNow;
        bool dbl = (now - _lastLeft).TotalMilliseconds < 450;
        _lastLeft = dbl ? DateTime.MinValue : now;
        return dbl ? TrayMouse.Double : TrayMouse.Left;
    }

    protected override void DrawBackground(DrawingContext ctx, Rect r) =>
        DrawHover(ctx, new Rect((r.Width - (IconPx + 12)) / 2, (r.Height - (IconPx + 12)) / 2, IconPx + 12, IconPx + 12));

    protected override void RenderContent(DrawingContext ctx, Rect r)
    {
        var px = IconPx;
        var ir = new Rect(Math.Round((r.Width - px) / 2), Math.Round((r.Height - px) / 2), px, px);
        if (Item.Icon is { } bmp)
        {
            using (ctx.PushRenderOptions(new RenderOptions { BitmapInterpolationMode = Avalonia.Media.Imaging.BitmapInterpolationMode.HighQuality }))
                ctx.DrawImage(bmp, ir);
        }
        else Glyphs.Draw(ctx, "apps", ir, Tone.Ash);
    }
}
