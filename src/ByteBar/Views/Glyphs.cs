using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace ByteBar.Views;

/// <summary>
/// Ikon garis yang digambar sendiri (kotak 24 x 24), supaya tajam di semua ukuran layar
/// dan bisa berubah halus (misal isi baterai atau gelombang volume).
/// </summary>
public static class Glyphs
{
    private static readonly Dictionary<string, (string? stroke, string? fill)> Defs = new()
    {
        ["search"] = ("M10.5,4 A6.5,6.5 0 1 1 10.49,4 Z M15.4,15.4 L20,20", null),
        ["cpu"] = ("M7,7 H17 V17 H7 Z M10,10 H14 V14 H10 Z M9.5,4 V7 M14.5,4 V7 M9.5,17 V20 M14.5,17 V20 M4,9.5 H7 M4,14.5 H7 M17,9.5 H20 M17,14.5 H20", null),
        ["drive"] = ("M3.5,7 H20.5 V17 H3.5 Z M3.5,12.5 H20.5", "M16.8,14.8 A1,1 0 1 1 16.79,14.8 Z"),
        ["volume"] = ("M4,9.5 H7.5 L12,5.5 V18.5 L7.5,14.5 H4 Z M15.5,9.2 A4,4 0 0 1 15.5,14.8 M18,6.6 A7.5,7.5 0 0 1 18,17.4", null),
        ["battery"] = ("M3.5,8 H18 V16 H3.5 Z M20.5,10.5 V13.5", "M5.5,10 H12 V14 H5.5 Z"),
        ["half-left"] = ("M3.5,5 H20.5 V19 H3.5 Z M12,5 V19", "M4.5,6 H11 V18 H4.5 Z"),
        ["half-right"] = ("M3.5,5 H20.5 V19 H3.5 Z M12,5 V19", "M13,6 H19.5 V18 H13 Z"),
        ["maximize"] = ("M3.5,5 H20.5 V19 H3.5 Z", "M4.5,6 H19.5 V18 H4.5 Z"),
        ["minimize-others"] = ("M4,8 H15 V19 H4 Z M8,4 H20 V15 M7,13.5 H12", null),
        ["widgets"] = ("M4,4 H10.5 V10.5 H4 Z M13.5,4 H20 V10.5 H13.5 Z M4,13.5 H10.5 V20 H4 Z M13.5,13.5 H20 V20 H13.5 Z", null),
        ["power"] = ("M12,3 V11 M7.1,6.4 A8,8 0 1 0 16.9,6.4", null),
        ["chevron-up"] = ("M6.5,14.5 L12,9 L17.5,14.5", null),
        ["chevron-down"] = ("M6.5,9.5 L12,15 L17.5,9.5", null),
        ["chevron-left"] = ("M14.5,6.5 L9,12 L14.5,17.5", null),
        ["chevron-right"] = ("M9.5,6.5 L15,12 L9.5,17.5", null),
        ["wifi"] = ("M2.5,10 A13.4,13.4 0 0 1 21.5,10 M5.6,13.1 A9,9 0 0 1 18.4,13.1 M8.75,16.25 A4.6,4.6 0 0 1 15.25,16.25", "M12,18.2 A1.4,1.4 0 1 1 11.99,18.2 Z"),
        ["ethernet"] = ("M4,5 H20 V15 H4 Z M12,15 V19 M8,19.5 H16", null),
        ["globe"] = ("M12,3 A9,9 0 1 1 11.99,3 Z M3,12 H21 M12,3 C8.3,6.6 8.3,17.4 12,21 M12,3 C15.7,6.6 15.7,17.4 12,21", null),
        ["shield"] = ("M12,3 L19,6 V11.5 C19,16 15.9,19.4 12,21 C8.1,19.4 5,16 5,11.5 V6 Z M9,12 L11.2,14.2 L15.2,10", null),
        ["timer"] = ("M12,5.5 A7.5,7.5 0 1 1 11.99,5.5 Z M12,9 V13 L14.5,15 M9.5,2.8 H14.5 M18.4,6.2 L19.8,4.8", null),
        ["tray"] = ("M3.5,13 L6.2,5.8 C6.5,5 7.1,4.5 8,4.5 H16 C16.9,4.5 17.5,5 17.8,5.8 L20.5,13 V18 C20.5,18.8 19.8,19.5 19,19.5 H5 C4.2,19.5 3.5,18.8 3.5,18 Z M3.5,13 H8.5 L10,15.5 H14 L15.5,13 H20.5", null),
        ["cloud"] = ("M7,18.5 H17 A4,4 0 0 0 17.6,10.6 A6,6 0 0 0 6.2,11.6 A3.5,3.5 0 0 0 7,18.5 Z", null),
        ["lock"] = ("M6,11 H18 V20 H6 Z M8.5,11 V8 A3.5,3.5 0 0 1 15.5,8 V11", null),
        ["moon"] = ("M20,14.5 A8.5,8.5 0 1 1 9.5,4 A6.8,6.8 0 0 0 20,14.5 Z", null),
        ["bluetooth"] = ("M7,7.5 L17,16.5 L12,21 V3 L17,7.5 L7,16.5", null),
        ["desktop"] = ("M3,5 H21 V16 H3 Z M9,20 H15 M12,16 V20", null),
        ["snip"] = ("M4,9 V4 H9 M15,4 H20 V9 M20,15 V20 H15 M9,20 H4 V15 M12,9.5 V14.5 M9.5,12 H14.5", null),
        ["leaf"] = ("M5,19 C5,10 10,5 20,4 C19,14 14,19 5,19 Z M5,19 L13,11", null),
        ["folder"] = ("M3,6.5 A1.5,1.5 0 0 1 4.5,5 H9.5 L11.5,7 H19.5 A1.5,1.5 0 0 1 21,8.5 V17.5 A1.5,1.5 0 0 1 19.5,19 H4.5 A1.5,1.5 0 0 1 3,17.5 Z", null),
        ["download"] = ("M12,4 V15 M7,10.5 L12,15.5 L17,10.5 M5,20 H19", null),
        ["image"] = ("M4,5 H20 V19 H4 Z M4,16 L9,11 L13,15 L16,12 L20,16", "M15.5,7 A1.6,1.6 0 1 1 15.49,7 Z"),
        ["restart"] = ("M19.5,12 A7.5,7.5 0 1 1 17,6.4 M17.6,2.6 V6.8 H13.4", null),
        ["signout"] = ("M14,4 H19 V20 H14 M10,8 L6,12 L10,16 M6,12 H15", null),
        ["close"] = ("M7,7 L17,17 M17,7 L7,17", null),
        ["code"] = ("M8.5,7.5 L4,12 L8.5,16.5 M15.5,7.5 L20,12 L15.5,16.5 M13.4,5.5 L10.6,18.5", null),
        ["music"] = ("M9,17 V6.2 L19,4 V15", "M6.6,14.6 A2.6,2.4 0 1 1 6.59,14.6 Z M16.6,12.6 A2.6,2.4 0 1 1 16.59,12.6 Z"),
        ["chat"] = ("M5,5 H19 A1.5,1.5 0 0 1 20.5,6.5 V15 A1.5,1.5 0 0 1 19,16.5 H10.5 L6.5,20 V16.5 H5 A1.5,1.5 0 0 1 3.5,15 V6.5 A1.5,1.5 0 0 1 5,5 Z", null),
        ["terminal"] = ("M4,5 H20 V19 H4 Z M7.5,10 L10.2,12.5 L7.5,15 M12.5,15 H16.5", null),
        ["doc"] = ("M6,3 H14 L19,8 V21 H6 Z M14,3 V8 H19 M9,12.5 H16 M9,16 H14", null),
        ["play"] = (null, "M8,5.5 L19,12 L8,18.5 Z"),
        ["pause"] = (null, "M7,5.5 H10.2 V18.5 H7 Z M13.8,5.5 H17 V18.5 H13.8 Z"),
        ["next"] = (null, "M5.5,6 L14,12 L5.5,18 Z M15.6,6 H18.4 V18 H15.6 Z"),
        ["prev"] = (null, "M18.5,6 L10,12 L18.5,18 Z M5.6,6 H8.4 V18 H5.6 Z"),
        ["game"] = ("M7,8 H17 A4,4 0 0 1 21,12 V13 A3.5,3.5 0 0 1 15,15.5 H9 A3.5,3.5 0 0 1 3,13 V12 A4,4 0 0 1 7,8 Z M7.5,10.5 V14 M5.75,12.25 H9.25", "M15.5,11.2 A1,1 0 1 1 15.49,11.2 Z M17.8,13 A1,1 0 1 1 17.79,13 Z"),
        ["pin"] = ("M9,4 H15 L14,10 L17,13.5 H7 L10,10 Z M12,13.5 V20", null),
        ["unpin"] = ("M9,4 H15 L14,10 L17,13.5 H7 L10,10 Z M12,13.5 V20 M4,4 L20,20", null),
        ["calc"] = ("M6,3.5 H18 V20.5 H6 Z M8.5,6.5 H15.5 V9.5 H8.5 Z", "M9.2,12.2 A1.1,1.1 0 1 1 9.19,12.2 Z M14.8,12.2 A1.1,1.1 0 1 1 14.79,12.2 Z M9.2,16.2 A1.1,1.1 0 1 1 9.19,16.2 Z M14.8,16.2 A1.1,1.1 0 1 1 14.79,16.2 Z M12,12.2 A1.1,1.1 0 1 1 11.99,12.2 Z M12,16.2 A1.1,1.1 0 1 1 11.99,16.2 Z"),
        ["apps"] = ("M4,4 H10 V10 H4 Z M14,4 H20 V10 H14 Z M4,14 H10 V20 H4 Z M14,14 H20 V20 H14 Z", null),
        ["calendar"] = ("M4,6 H20 V20 H4 Z M4,10 H20 M8,3.5 V7.5 M16,3.5 V7.5", null),
        ["plus"] = ("M12,5 V19 M5,12 H19", null),
        ["check"] = ("M5.5,12.5 L10,17 L18.5,7.5", null),
        ["plane"] = ("M21,15.5 V13.6 L13.5,9 V4.5 A1.5,1.5 0 0 0 10.5,4.5 V9 L3,13.6 V15.5 L10.5,13.2 V18 L8.5,19.5 V21 L12,20 L15.5,21 V19.5 L13.5,18 V13.2 Z", null),
        ["bell"] = ("M6.5,16.5 V11 A5.5,5.5 0 0 1 17.5,11 V16.5 L19.5,18.5 H4.5 Z M10,21 H14", null),
        ["ruler"] = ("M3.5,15.5 L15.5,3.5 L20.5,8.5 L8.5,20.5 Z M7.5,11.5 L9.5,13.5 M10.5,8.5 L12,10 M13.5,5.5 L15.5,7.5", null),
        ["clock"] = ("M12,3.5 A8.5,8.5 0 1 1 11.99,3.5 Z M12,7.5 V12 L15,14", null),
        ["window"] = ("M4,5 H20 V19 H4 Z M4,9 H20", null),
        ["open"] = ("M14,4 H20 V10 M20,4 L11,13 M18,14 V20 H4 V6 H10", null),
        ["copy"] = ("M8,8 H20 V20 H8 Z M16,8 V4 H4 V16 H8", null),
        ["user"] = ("M12,4 A4,4 0 1 1 11.99,4 Z M4.5,20.5 C5.5,15.5 18.5,15.5 19.5,20.5", null),
        ["sliders"] = ("M4,7 H20 M4,17 H20", "M9,4.6 A2.4,2.4 0 1 1 8.99,4.6 Z M15,14.6 A2.4,2.4 0 1 1 14.99,14.6 Z"),
        ["sparkle"] = (null, "M12,2.5 L14.2,9.8 L21.5,12 L14.2,14.2 L12,21.5 L9.8,14.2 L2.5,12 L9.8,9.8 Z"),
        ["info"] = ("M12,3 A9,9 0 1 1 11.99,3 Z M12,11 V16.5", "M12,6.9 A1.2,1.2 0 1 1 11.99,6.9 Z"),
        ["bolt"] = (null, "M13.5,2 L4,13.5 H11 L10,22 L20,10 H13 Z"),
        ["layout"] = ("M3,5 H21 V19 H3 Z M3,15 H21", null),
        ["mouse"] = ("M12,3 A6,6 0 0 1 18,9 V15 A6,6 0 0 1 6,15 V9 A6,6 0 0 1 12,3 Z M12,6.5 V10", null),
        ["keyboard"] = ("M3,6 H21 V18 H3 Z M7,14.5 H17", "M6.2,9.2 H7.8 V10.8 H6.2 Z M9.2,9.2 H10.8 V10.8 H9.2 Z M12.2,9.2 H13.8 V10.8 H12.2 Z M15.2,9.2 H16.8 V10.8 H15.2 Z"),
        ["drag"] = (null, "M9,5 A1.4,1.4 0 1 1 8.99,5 Z M15,5 A1.4,1.4 0 1 1 14.99,5 Z M9,10.6 A1.4,1.4 0 1 1 8.99,10.6 Z M15,10.6 A1.4,1.4 0 1 1 14.99,10.6 Z M9,16.2 A1.4,1.4 0 1 1 8.99,16.2 Z M15,16.2 A1.4,1.4 0 1 1 14.99,16.2 Z"),
    };

    private static readonly Dictionary<string, (Geometry? s, Geometry? f)> Cache = new();

    static Glyphs()
    {
        Defs["gear"] = (Gear(), null);
        Defs["sun"] = (Sun(), null);
    }

    private static string F(double v) => v.ToString("0.###", CultureInfo.InvariantCulture);

    private static string Gear()
    {
        // Roda gigi: 8 gigi, dibuat dari titik-titik di sekeliling pusat.
        var sb = new StringBuilder();
        const int teeth = 8;
        double ro = 9.2, ri = 7.0;
        for (int i = 0; i < teeth; i++)
        {
            double a = i * Math.PI * 2 / teeth;
            double w = Math.PI / teeth * 0.55;
            var pts = new[] { (ri, a - w * 1.6), (ro, a - w * 0.8), (ro, a + w * 0.8), (ri, a + w * 1.6) };
            foreach (var (r, ang) in pts)
            {
                sb.Append(sb.Length == 0 ? "M" : " L");
                sb.Append(F(12 + r * Math.Cos(ang))).Append(',').Append(F(12 + r * Math.Sin(ang)));
            }
        }
        sb.Append(" Z M12,8.8 A3.2,3.2 0 1 1 11.99,8.8 Z");
        return sb.ToString();
    }

    private static string Sun()
    {
        var sb = new StringBuilder("M12,8 A4,4 0 1 1 11.99,8 Z");
        for (int i = 0; i < 8; i++)
        {
            double a = i * Math.PI / 4;
            sb.Append(" M").Append(F(12 + 6.8 * Math.Cos(a))).Append(',').Append(F(12 + 6.8 * Math.Sin(a)));
            sb.Append(" L").Append(F(12 + 9 * Math.Cos(a))).Append(',').Append(F(12 + 9 * Math.Sin(a)));
        }
        return sb.ToString();
    }

    private static (Geometry? s, Geometry? f) Get(string name)
    {
        if (Cache.TryGetValue(name, out var g)) return g;
        if (!Defs.TryGetValue(name, out var d)) d = Defs["apps"];
        g = (d.stroke != null ? Geometry.Parse(d.stroke) : null, d.fill != null ? Geometry.Parse(d.fill) : null);
        Cache[name] = g;
        return g;
    }

    public static bool Has(string name) => Defs.ContainsKey(name);

    public static void Draw(DrawingContext ctx, string name, Rect r, Color c, double weight = 1.75)
    {
        var s = r.Width / 24.0;
        using (ctx.PushTransform(Matrix.CreateScale(s, s) * Matrix.CreateTranslation(r.X, r.Y)))
        {
            var (st, fi) = Get(name);
            var brush = new SolidColorBrush(c);
            if (fi != null) ctx.DrawGeometry(brush, null, fi);
            if (st != null) ctx.DrawGeometry(null, new Pen(brush, weight, lineCap: PenLineCap.Round, lineJoin: PenLineJoin.Round), st);
        }
    }

    /// <summary>Speaker dengan gelombang sesuai volume, atau tanda silang saat dibisukan.</summary>
    public static void Volume(DrawingContext ctx, Rect r, Color c, double level, bool muted, double weight = 1.75)
    {
        var s = r.Width / 24.0;
        using (ctx.PushTransform(Matrix.CreateScale(s, s) * Matrix.CreateTranslation(r.X, r.Y)))
        {
            var brush = new SolidColorBrush(c);
            var pen = new Pen(brush, weight, lineCap: PenLineCap.Round, lineJoin: PenLineJoin.Round);
            var body = Geometry.Parse("M3.5,9.5 H7 L11.5,5.5 V18.5 L7,14.5 H3.5 Z");
            ctx.DrawGeometry(brush, pen, body);
            if (muted || level <= 0.001)
            {
                ctx.DrawGeometry(null, pen, Geometry.Parse("M15.5,9.5 L20.5,14.5 M20.5,9.5 L15.5,14.5"));
                return;
            }
            var w1 = Geometry.Parse("M15,9 A4.2,4.2 0 0 1 15,15");
            var w2 = Geometry.Parse("M17.6,6.2 A8.2,8.2 0 0 1 17.6,17.8");
            ctx.DrawGeometry(null, pen, w1);
            var a = Math.Clamp((level - 0.34) / 0.2, 0, 1);
            if (a > 0) ctx.DrawGeometry(null, new Pen(new SolidColorBrush(c, a), weight, lineCap: PenLineCap.Round), w2);
        }
    }

    /// <summary>Baterai dengan isi sesuai persen. Hijau saat mengisi, merah saat lemah.</summary>
    public static void Battery(DrawingContext ctx, Rect r, Color c, int percent, bool charging)
    {
        var s = r.Width / 24.0;
        using (ctx.PushTransform(Matrix.CreateScale(s, s) * Matrix.CreateTranslation(r.X, r.Y)))
        {
            var pen = new Pen(new SolidColorBrush(c, 0.85), 1.5);
            ctx.DrawRectangle(null, pen, new Rect(2.2, 7.2, 17, 9.6), 2.8, 2.8);
            ctx.DrawRectangle(new SolidColorBrush(c, 0.85), null, new Rect(20.2, 10.2, 1.8, 3.6), 0.9, 0.9);
            var fill = charging ? Tone.Mint : percent <= 20 ? Tone.Danger : c;
            double w = 14 * Math.Clamp(percent / 100.0, 0.06, 1);
            ctx.DrawRectangle(new SolidColorBrush(fill), null, new Rect(3.7, 8.7, w, 6.6), 1.4, 1.4);
            if (charging)
            {
                var bolt = Geometry.Parse("M11.8,7.6 L7.9,12.4 H10.6 L9.6,16.6 L14.1,11.4 H11.3 Z");
                ctx.DrawGeometry(new SolidColorBrush(Color.Parse("#101014")), new Pen(new SolidColorBrush(Color.Parse("#101014")), 0.8), bolt);
            }
        }
    }
}

/// <summary>Kontrol kecil yang menggambar satu ikon garis.</summary>
public sealed class GlyphIcon : Control
{
    public static readonly StyledProperty<string> GlyphProperty = AvaloniaProperty.Register<GlyphIcon, string>(nameof(Glyph), "apps");
    public static readonly StyledProperty<Color> ColorProperty = AvaloniaProperty.Register<GlyphIcon, Color>(nameof(Color), Colors.White);
    public static readonly StyledProperty<double> WeightProperty = AvaloniaProperty.Register<GlyphIcon, double>(nameof(Weight), 1.75);

    static GlyphIcon() => AffectsRender<GlyphIcon>(GlyphProperty, ColorProperty, WeightProperty);

    public string Glyph { get => GetValue(GlyphProperty); set => SetValue(GlyphProperty, value); }
    public Color Color { get => GetValue(ColorProperty); set => SetValue(ColorProperty, value); }
    public double Weight { get => GetValue(WeightProperty); set => SetValue(WeightProperty, value); }

    public GlyphIcon() { Width = 18; Height = 18; }
    public GlyphIcon(string glyph, double size = 18, Color? color = null) : this()
    {
        Glyph = glyph; Width = size; Height = size;
        if (color is { } c) Color = c;
    }

    public override void Render(DrawingContext ctx)
    {
        var sz = Math.Min(Bounds.Width, Bounds.Height);
        Glyphs.Draw(ctx, Glyph, new Rect((Bounds.Width - sz) / 2, (Bounds.Height - sz) / 2, sz, sz), Color, Weight);
    }
}
