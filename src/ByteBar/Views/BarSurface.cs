using System;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace ByteBar.Views;

/// <summary>
/// Permukaan bar: satu potong hitam pekat seperti pulau di Byte, dengan garis rambut di tepinya.
/// Di dalamnya ada pelat abu gelap di belakang aplikasi yang sedang dipakai. Pelat itu meluncur
/// dan berubah lebar saat kamu pindah aplikasi. Hanya itu yang bergerak sendiri di bar.
/// </summary>
public sealed class BarSurface : Control
{
    public bool Floating { get; set; } = true;
    public bool Glass { get; set; }
    /// <summary>Bar menempel di tepi atas layar (garis tepi pindah ke bawah).</summary>
    public bool Top { get; set; }
    /// <summary>Kepekatan latar, 0.4..1. Makin kecil, desktop makin terlihat di balik bar.</summary>
    public double Strength { get; set; } = 1;
    public double Radius { get; set; } = 24;
    /// <summary>Kotak pelat aplikasi aktif (dalam permukaan) dan kekuatannya 0..1.</summary>
    public Rect Plate { get; set; }
    public double PlateA { get; set; }
    /// <summary>Garis pemisah antara aplikasi dan status (X dalam permukaan, kosong = tidak ada).</summary>
    public double DividerX { get; set; } = double.NaN;
    /// <summary>Garis waktu fokus di tepi bawah: kosong = tidak ada, 0..1 = seberapa penuh.</summary>
    public double Progress { get; set; } = double.NaN;
    /// <summary>Kilau saat waktu fokus selesai, 0..1.</summary>
    public double Done { get; set; }

    public BarSurface() { IsHitTestVisible = false; ClipToBounds = false; }

    public override void Render(DrawingContext ctx)
    {
        var b = new Rect(Bounds.Size);
        if (b.Width < 2 || b.Height < 2) return;
        double r = Floating ? Math.Min(Radius, b.Height / 2) : 0;
        var shape = new RoundedRect(b, r);
        byte baseA = Glass && !Floating ? (byte)0xC8 : (byte)0xF7;
        var tint = Tone.Surface;
        var body = new SolidColorBrush(Color.FromArgb((byte)Math.Round(baseA * Math.Clamp(Strength, 0.4, 1)), tint.R, tint.G, tint.B));

        if (Floating)
        {
            // Bayangan rapat di bawah dan satu bayangan lebar yang lembut: bar terasa melayang, bukan menyala.
            var shadows = new BoxShadows(
                new BoxShadow { OffsetY = 1, Blur = 1, Color = Color.FromArgb(110, 0, 0, 0) },
                new[] { new BoxShadow { OffsetY = 8, Blur = 24, Spread = -6, Color = Color.FromArgb(140, 0, 0, 0) } });
            ctx.DrawRectangle(body, null, shape, shadows);
        }
        else ctx.DrawRectangle(body, null, shape);

        using (ctx.PushClip(shape))
        {
            if (PlateA > 0.01 && Plate.Width > 2)
            {
                double pr = Floating ? Math.Max(4, r - (Plate.Y - b.Y)) : Plate.Height / 2 - 2;
                var prr = new RoundedRect(Plate, Math.Min(pr, Plate.Height / 2));
                ctx.DrawRectangle(new SolidColorBrush(tint == Tone.Ink ? Tone.Graphite : Tone.Mix(tint, Colors.White, 0.1), PlateA), new Pen(new SolidColorBrush(Tone.Hair(0.07), PlateA), 1), prr.Deflate(0.5, 0.5));
            }
            if (!double.IsNaN(DividerX))
            {
                double x = Math.Round(DividerX) + 0.5;
                ctx.DrawLine(new Pen(new SolidColorBrush(Tone.Hair(0.12)), 1), new Point(x, b.Height * 0.3), new Point(x, b.Height * 0.7));
            }
            DrawFocus(ctx, b, r);
        }

        // Tepi: garis rambut rata di semua sisi, seperti bingkai kaca layar.
        if (Floating) ctx.DrawRectangle(null, new Pen(new SolidColorBrush(Tone.Hair(0.13)), 1), shape.Deflate(0.5, 0.5));
        else
        {
            double ly = Top ? b.Height - 0.5 : 0.5;
            ctx.DrawLine(new Pen(new SolidColorBrush(Tone.Hair(0.1)), 1), new Point(0, ly), new Point(b.Width, ly));
        }
    }

    /// <summary>
    /// Garis tipis di bawah bar yang terisi selama waktu fokus. Jalurnya menyusuri tepi bawah pil,
    /// jadi seluruh bar terasa seperti satu penghitung waktu.
    /// </summary>
    private void DrawFocus(DrawingContext ctx, Rect b, double r)
    {
        bool on = !double.IsNaN(Progress);
        if (!on && Done < 0.01) return;
        double inset = Floating ? Math.Max(r, 12) : 0;
        double y = Top && !Floating ? 1.5 : b.Height - (Floating ? 2.5 : 1.5);
        double x0 = inset, x1 = b.Width - inset;
        if (x1 - x0 < 10) return;
        var round = new Pen(new SolidColorBrush(Tone.Hair(0.09)), 2) { LineCap = PenLineCap.Round };
        if (on)
        {
            ctx.DrawLine(round, new Point(x0, y), new Point(x1, y));
            double p = Math.Clamp(Progress, 0, 1);
            if (p > 0.001)
            {
                var fill = new Pen(new SolidColorBrush(Tone.Accent), 2) { LineCap = PenLineCap.Round };
                ctx.DrawLine(fill, new Point(x0, y), new Point(x0 + (x1 - x0) * p, y));
            }
        }
        if (Done > 0.01)
        {
            var glow = new Pen(new SolidColorBrush(Tone.Accent, Done), 2.5) { LineCap = PenLineCap.Round };
            ctx.DrawLine(glow, new Point(x0, y), new Point(x1, y));
        }
    }
}
