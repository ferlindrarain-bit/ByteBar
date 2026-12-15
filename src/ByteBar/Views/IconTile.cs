using System;
using Avalonia;
using Avalonia.Media;
using Avalonia.Media.Imaging;

namespace ByteBar.Views;

/// <summary>
/// Ikon cadangan saat Windows tidak memberi ikon aplikasi. Bentuknya benda (map, bola dunia,
/// lembar kertas) dengan bayangan lembut, seperti ikon Windows 11, bukan ubin warna yang seragam.
/// Aplikasi yang tidak dikenali dapat ubin grafit dengan huruf depannya.
/// </summary>
public static class IconTile
{
    private static readonly (string[] keys, string kind)[] Kinds =
    {
        (new[] { "explorer", "file", "folder", "berkas", "unduhan" }, "folder"),
        (new[] { "chrome", "edge", "firefox", "opera", "brave", "browser", "vivaldi" }, "globe"),
        (new[] { "code", "studio", "rider", "intellij", "pycharm", "sublime", "notepad++", "cursor" }, "code"),
        (new[] { "spotify", "music", "musik", "itunes", "deezer" }, "music"),
        (new[] { "discord", "whatsapp", "telegram", "slack", "teams", "line", "zoom", "chat" }, "chat"),
        (new[] { "terminal", "powershell", "cmd", "wt" }, "terminal"),
        (new[] { "setting", "pengaturan", "control" }, "gear"),
        (new[] { "kalkulator", "calc" }, "calc"),
        (new[] { "foto", "photo", "paint", "gambar", "image", "figma", "blender" }, "image"),
        (new[] { "word", "notepad", "doc", "excel", "powerpoint", "pdf" }, "doc"),
        (new[] { "vlc", "video", "player", "obs", "netflix", "youtube" }, "play"),
        (new[] { "steam", "roblox", "epic", "game", "xbox", "riot" }, "game"),
        (new[] { "capture", "snip", "tangkap" }, "snip"),
    };

    private static IBrush Grad(string a, string b, double x0 = 0.2, double y0 = 0, double x1 = 0.8, double y1 = 1) => new LinearGradientBrush
    {
        StartPoint = new RelativePoint(x0, y0, RelativeUnit.Relative),
        EndPoint = new RelativePoint(x1, y1, RelativeUnit.Relative),
        GradientStops = { new GradientStop(Color.Parse(a), 0), new GradientStop(Color.Parse(b), 1) },
    };

    private static BoxShadows Drop(double px) => new(new BoxShadow { OffsetY = px * 0.03, Blur = px * 0.06, Color = Color.FromArgb(90, 0, 0, 0) });

    public static Bitmap Make(string name, int px = 64)
    {
        var lower = name.ToLowerInvariant();
        string? kind = null;
        foreach (var (keys, k) in Kinds)
        {
            foreach (var key in keys) if (lower.Contains(key)) { kind = k; break; }
            if (kind != null) break;
        }

        var rtb = new RenderTargetBitmap(new PixelSize(px, px), new Vector(96, 96));
        using (var ctx = rtb.CreateDrawingContext())
        {
            double u = px / 64.0;
            Rect R(double x, double y, double w, double h) => new(x * u, y * u, w * u, h * u);
            Point P(double x, double y) => new(x * u, y * u);
            switch (kind)
            {
                case "folder":
                    ctx.DrawRectangle(Grad("#F2B33D", "#D9921C"), null, new RoundedRect(R(6, 12, 52, 40), 5 * u), Drop(px));
                    ctx.DrawRectangle(Grad("#F2B33D", "#D9921C"), null, new RoundedRect(R(6, 10, 22, 10), 4 * u));
                    ctx.DrawRectangle(new SolidColorBrush(Color.Parse("#FFF4D8")), null, new RoundedRect(R(10, 18, 44, 20), 2 * u));
                    ctx.DrawRectangle(Grad("#FFD86E", "#F5B83C", 0.5, 0, 0.5, 1), null, new RoundedRect(R(5, 23, 54, 30), 5 * u));
                    break;
                case "globe":
                {
                    var c = P(32, 32);
                    ctx.DrawEllipse(Grad("#5DB8FF", "#1667D8"), null, c, 26 * u, 26 * u);
                    var line = new Pen(new SolidColorBrush(Color.FromArgb(120, 255, 255, 255)), 2.2 * u);
                    ctx.DrawEllipse(null, line, c, 11 * u, 25 * u);
                    ctx.DrawLine(line, P(32, 7), P(32, 57));
                    ctx.DrawLine(line, P(8, 32), P(56, 32));
                    ctx.DrawLine(line, P(12, 20), P(52, 20));
                    ctx.DrawLine(line, P(12, 44), P(52, 44));
                    ctx.DrawEllipse(Grad("#40FFFFFF", "#00FFFFFF", 0.3, 0, 0.6, 1), null, P(26, 22), 15 * u, 11 * u);
                    break;
                }
                case "code":
                    ctx.DrawRectangle(Grad("#2A3B63", "#141C33"), null, new RoundedRect(R(6, 6, 52, 52), 13 * u), Drop(px));
                    Glyphs.Draw(ctx, "code", R(16, 16, 32, 32), Color.Parse("#7CCBFF"), 2.6);
                    break;
                case "music":
                    ctx.DrawEllipse(Grad("#3BDB78", "#14984A"), null, P(32, 32), 26 * u, 26 * u);
                    Glyphs.Draw(ctx, "music", R(18, 17, 28, 28), Color.Parse("#062B14"), 2.8);
                    break;
                case "chat":
                {
                    var g = new StreamGeometry();
                    using (var s = g.Open())
                    {
                        s.BeginFigure(P(18, 10), true);
                        s.LineTo(P(46, 10)); s.ArcTo(P(56, 20), new Size(10 * u, 10 * u), 0, false, SweepDirection.Clockwise);
                        s.LineTo(P(56, 38)); s.ArcTo(P(46, 48), new Size(10 * u, 10 * u), 0, false, SweepDirection.Clockwise);
                        s.LineTo(P(26, 48)); s.LineTo(P(14, 56)); s.LineTo(P(16, 47));
                        s.ArcTo(P(8, 38), new Size(9 * u, 9 * u), 0, false, SweepDirection.Clockwise);
                        s.LineTo(P(8, 20)); s.ArcTo(P(18, 10), new Size(10 * u, 10 * u), 0, false, SweepDirection.Clockwise);
                        s.EndFigure(true);
                    }
                    ctx.DrawGeometry(Grad("#8A90FF", "#545CE8"), null, g);
                    foreach (var x in new[] { 22.0, 32, 42 }) ctx.DrawEllipse(Brushes.White, null, P(x, 29), 3.2 * u, 3.2 * u);
                    break;
                }
                case "terminal":
                    ctx.DrawRectangle(Grad("#2A2D33", "#0E0F12"), new Pen(new SolidColorBrush(Color.FromArgb(50, 255, 255, 255)), u), new RoundedRect(R(6, 9, 52, 46), 8 * u), Drop(px));
                    Glyphs.Draw(ctx, "terminal", R(16, 18, 30, 30), Color.Parse("#EDEDE8"), 2.4);
                    break;
                case "gear":
                    ctx.DrawRectangle(Grad("#4A505A", "#24272D"), null, new RoundedRect(R(6, 6, 52, 52), 13 * u), Drop(px));
                    Glyphs.Draw(ctx, "gear", R(15, 15, 34, 34), Color.Parse("#EDEDE8"), 2.4);
                    break;
                case "calc":
                    ctx.DrawRectangle(Grad("#3C4048", "#1E2127"), null, new RoundedRect(R(12, 6, 40, 52), 8 * u), Drop(px));
                    ctx.DrawRectangle(new SolidColorBrush(Color.Parse("#B8E3C8")), null, new RoundedRect(R(17, 11, 30, 11), 2.5 * u));
                    for (int i = 0; i < 3; i++) for (int j = 0; j < 3; j++)
                        ctx.DrawRectangle(new SolidColorBrush(i == 2 && j == 2 ? Color.Parse("#FF9F43") : Color.Parse("#5A5F69")), null, new RoundedRect(R(17 + j * 10.5, 27 + i * 9.5, 8, 7), 2 * u));
                    break;
                case "image":
                    ctx.DrawRectangle(Grad("#8FD3FF", "#4C9AF0", 0.5, 0, 0.5, 1), null, new RoundedRect(R(6, 10, 52, 44), 8 * u), Drop(px));
                    ctx.DrawEllipse(new SolidColorBrush(Color.Parse("#FFE08A")), null, P(44, 22), 5 * u, 5 * u);
                    using (ctx.PushClip(new RoundedRect(R(6, 10, 52, 44), 8 * u)))
                    {
                        var m = new StreamGeometry();
                        using (var s = m.Open()) { s.BeginFigure(P(2, 56), true); s.LineTo(P(22, 30)); s.LineTo(P(34, 44)); s.LineTo(P(42, 36)); s.LineTo(P(62, 56)); s.EndFigure(true); }
                        ctx.DrawGeometry(Grad("#3FBF7A", "#1D7F4C", 0.5, 0, 0.5, 1), null, m);
                    }
                    break;
                case "doc":
                {
                    var g = new StreamGeometry();
                    using (var s = g.Open()) { s.BeginFigure(P(14, 6), true); s.LineTo(P(40, 6)); s.LineTo(P(52, 18)); s.LineTo(P(52, 58)); s.LineTo(P(14, 58)); s.EndFigure(true); }
                    ctx.DrawGeometry(new SolidColorBrush(Color.Parse("#F7F7F4")), null, g);
                    var fold = new StreamGeometry();
                    using (var s = fold.Open()) { s.BeginFigure(P(40, 6), true); s.LineTo(P(52, 18)); s.LineTo(P(40, 18)); s.EndFigure(true); }
                    ctx.DrawGeometry(new SolidColorBrush(Color.Parse("#C9CDD4")), null, fold);
                    var ln = new Pen(new SolidColorBrush(Color.Parse("#3C7BE8")), 2.6 * u, lineCap: PenLineCap.Round);
                    foreach (var (yy, w) in new[] { (28.0, 26.0), (36, 26), (44, 18) }) ctx.DrawLine(ln, P(20, yy), P(20 + w, yy));
                    break;
                }
                case "play":
                    ctx.DrawRectangle(Grad("#FF5A4E", "#D62A2A"), null, new RoundedRect(R(6, 13, 52, 38), 11 * u), Drop(px));
                    var tri = new StreamGeometry();
                    using (var s = tri.Open()) { s.BeginFigure(P(27, 23), true); s.LineTo(P(42, 32)); s.LineTo(P(27, 41)); s.EndFigure(true); }
                    ctx.DrawGeometry(Brushes.White, null, tri);
                    break;
                case "game":
                    ctx.DrawRectangle(Grad("#3A3F4A", "#1A1D23"), null, new RoundedRect(R(5, 17, 54, 30), 15 * u), Drop(px));
                    Glyphs.Draw(ctx, "game", R(14, 14, 36, 36), Color.Parse("#EDEDE8"), 2.4);
                    break;
                case "snip":
                    ctx.DrawRectangle(Grad("#2F3540", "#171A20"), null, new RoundedRect(R(6, 6, 52, 52), 13 * u), Drop(px));
                    Glyphs.Draw(ctx, "snip", R(16, 16, 32, 32), Color.Parse("#7CE0C3"), 2.4);
                    break;
                default:
                {
                    ctx.DrawRectangle(Grad("#34343A", "#1C1C20"), new Pen(new SolidColorBrush(Color.FromArgb(40, 255, 255, 255)), u), new RoundedRect(R(6, 6, 52, 52), 13 * u), Drop(px));
                    var letter = name.Trim().Length > 0 ? char.ToUpperInvariant(name.Trim()[0]).ToString() : "?";
                    var ft = new FormattedText(letter, System.Globalization.CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
                        new Typeface("Inter", FontStyle.Normal, FontWeight.SemiBold), px * 0.42, new SolidColorBrush(Color.Parse("#EDEDE8")));
                    ctx.DrawText(ft, new Point((px - ft.Width) / 2, (px - ft.Height) / 2));
                    break;
                }
            }
        }
        return rtb;
    }
}
