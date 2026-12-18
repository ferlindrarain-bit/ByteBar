using System;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using ByteBar.Services;
using K = ByteBar.Services.Weather.Kind;

namespace ByteBar.Views;

/// <summary>Ikon cuaca berwarna yang digambar sendiri (kotak 24 x 24).</summary>
public sealed class WeatherIcon : Control
{
    public K Kind { get; set; }
    public bool Day { get; set; } = true;

    public WeatherIcon(double size = 20) { Width = size; Height = size; }

    public void Set(int code, bool day) { Kind = Weather.KindOf(code); Day = day; InvalidateVisual(); }

    public override void Render(DrawingContext ctx)
    {
        var sz = Math.Min(Bounds.Width, Bounds.Height);
        Draw(ctx, new Rect((Bounds.Width - sz) / 2, (Bounds.Height - sz) / 2, sz, sz), Kind, Day);
    }

    private static readonly Color SunC = Color.Parse("#F5C35A");
    private static readonly Color MoonC = Color.Parse("#D9DBE6");
    private static readonly Color CloudC = Color.Parse("#E6E6E1");
    private static readonly Color CloudBack = Color.Parse("#8C8C87");
    private static readonly Color StormC = Color.Parse("#9A9AA2");
    private static readonly Color RainC = Color.Parse("#78B4FF");

    private static readonly Geometry Cloud = Geometry.Parse("M7,19 H17 A4,4 0 0 0 17.6,11.1 A6,6 0 0 0 6.2,12.1 A3.5,3.5 0 0 0 7,19 Z");
    private static readonly Geometry Moon = Geometry.Parse("M19,14.2 A7.6,7.6 0 1 1 9.8,5 A6,6 0 0 0 19,14.2 Z");
    private static readonly Geometry Bolt = Geometry.Parse("M12.8,13 L9.6,18.2 H12.2 L11.2,22.4 L15.2,16.6 H12.6 L13.8,13 Z");

    public static void Draw(DrawingContext ctx, Rect r, K kind, bool day)
    {
        var s = r.Width / 24.0;
        using var _ = ctx.PushTransform(Matrix.CreateScale(s, s) * Matrix.CreateTranslation(r.X, r.Y));
        switch (kind)
        {
            case K.Clear:
                if (day) Sun(ctx, 12, 12, 4.4, 1); else ctx.DrawGeometry(new SolidColorBrush(MoonC), null, Moon);
                break;
            case K.MostlyClear:
            case K.Cloudy:
                if (day) Sun(ctx, 8.6, 8.4, kind == K.MostlyClear ? 3.8 : 3.4, 0.85);
                else Small(ctx, Moon, 0.66, -0.8, -0.8, new SolidColorBrush(MoonC));
                if (kind == K.MostlyClear) Small(ctx, Cloud, 0.78, 6, 5.6, new SolidColorBrush(CloudC));
                else Small(ctx, Cloud, 0.98, 1.4, 2.2, new SolidColorBrush(CloudC));
                break;
            case K.Overcast:
                Small(ctx, Cloud, 0.78, 6.2, -1.6, new SolidColorBrush(CloudBack));
                Small(ctx, Cloud, 1.0, -0.4, 2.4, new SolidColorBrush(CloudC));
                break;
            case K.Fog:
                Small(ctx, Cloud, 0.96, 0.2, -4.6, new SolidColorBrush(CloudC));
                var fp = new Pen(new SolidColorBrush(CloudC, 0.75), 1.7, lineCap: PenLineCap.Round);
                ctx.DrawLine(fp, new Point(5, 17.4), new Point(19, 17.4));
                ctx.DrawLine(fp, new Point(7.5, 20.6), new Point(17, 20.6));
                break;
            case K.Drizzle:
            case K.Rain:
            case K.HeavyRain:
            {
                Small(ctx, Cloud, 1.0, -0.4, -4.4, new SolidColorBrush(CloudC));
                var rp = new Pen(new SolidColorBrush(RainC), 1.7, lineCap: PenLineCap.Round);
                int n = kind == K.HeavyRain ? 4 : 3;
                double x0 = kind == K.HeavyRain ? 6.6 : 8, step = kind == K.HeavyRain ? 3.6 : 4;
                for (int i = 0; i < n; i++)
                {
                    double x = x0 + i * step;
                    if (kind == K.Drizzle) ctx.DrawLine(rp, new Point(x + 0.4, 18.2), new Point(x, 19.2));
                    else ctx.DrawLine(rp, new Point(x + 1.2, 16.4), new Point(x - 0.4, 20.6));
                }
                break;
            }
            case K.Snow:
            {
                Small(ctx, Cloud, 1.0, -0.4, -4.4, new SolidColorBrush(CloudC));
                var b = new SolidColorBrush(Colors.White);
                foreach (var (x, y) in new[] { (8.0, 18.0), (12.0, 20.0), (16.0, 18.0) }) ctx.DrawEllipse(b, null, new Point(x, y), 1.15, 1.15);
                break;
            }
            default:
                Small(ctx, Cloud, 1.0, -0.4, -4.4, new SolidColorBrush(StormC));
                ctx.DrawGeometry(new SolidColorBrush(SunC), null, Bolt);
                break;
        }
    }

    private static void Sun(DrawingContext ctx, double cx, double cy, double rad, double scale)
    {
        var b = new SolidColorBrush(SunC);
        ctx.DrawEllipse(b, null, new Point(cx, cy), rad, rad);
        var p = new Pen(b, 1.6 * scale, lineCap: PenLineCap.Round);
        for (int i = 0; i < 8; i++)
        {
            double a = i * Math.PI / 4;
            double r1 = rad + 2.2 * scale, r2 = rad + 4.2 * scale;
            ctx.DrawLine(p, new Point(cx + r1 * Math.Cos(a), cy + r1 * Math.Sin(a)), new Point(cx + r2 * Math.Cos(a), cy + r2 * Math.Sin(a)));
        }
    }

    private static void Small(DrawingContext ctx, Geometry g, double scale, double dx, double dy, IBrush fill)
    {
        using var _ = ctx.PushTransform(Matrix.CreateScale(scale, scale) * Matrix.CreateTranslation(dx, dy));
        ctx.DrawGeometry(fill, null, g);
    }
}
