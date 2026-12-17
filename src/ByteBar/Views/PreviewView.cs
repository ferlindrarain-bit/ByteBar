using System;
using System.Collections.Generic;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.VisualTree;
using ByteBar.Services;

namespace ByteBar.Views;

/// <summary>
/// Pratinjau jendela saat kursor diam di atas tombol aplikasi. Isi jendela digambar langsung
/// oleh Windows (thumbnail DWM) ke kotak gelap di tiap kartu.
/// </summary>
public sealed class PreviewView : StackPanel
{
    private const double ThumbW = 220, ThumbH = 132;
    private readonly ISystemSource _src;
    private readonly List<(WinInfo win, Border area)> _areas = new();
    private readonly List<(IThumb thumb, Border area)> _thumbs = new();

    public Action? Close { get; set; }
    public Action<WinInfo>? Picked { get; set; }

    public PreviewView(ISystemSource src, AppGroup g, bool live, IntPtr foreground)
    {
        _src = src;
        Margin = new Thickness(8);
        if (g.Windows.Count > 4 || !live)
        {
            // Banyak jendela: daftar ringkas.
            Spacing = 1;
            MinWidth = 260;
            MaxWidth = 380;
            var title = Ui.Text(g.Name, 12, FontWeight.SemiBold, Tone.Muted);
            title.Margin = new Thickness(10, 4, 10, 6);
            Children.Add(title);
            foreach (var w in g.Windows) Children.Add(ListRow(w, w.Handle == foreground));
            return;
        }
        Orientation = Orientation.Horizontal;
        Spacing = 6;
        foreach (var w in g.Windows) Children.Add(Card(w, w.Handle == foreground));
    }

    private Control Header(WinInfo w, double maxTitle)
    {
        var g = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto"), Height = 28 };
        g.Children.Add(new Image { Source = _src.GetIcon(w.IconSource), Width = 16, Height = 16, Margin = new Thickness(2, 0, 8, 0) });
        var t = Ui.Text(string.IsNullOrWhiteSpace(w.Title) ? w.AppName : w.Title, 12.5, FontWeight.Medium);
        t.MaxWidth = maxTitle;
        Grid.SetColumn(t, 1);
        g.Children.Add(t);
        var x = Ui.Flat("close", L.T("Tutup jendela", "Close window"), () => { _src.CloseWindow(w.Handle); Close?.Invoke(); }, 13);
        x.Padding = new Thickness(6);
        Grid.SetColumn(x, 2);
        g.Children.Add(x);
        return g;
    }

    private Control Card(WinInfo w, bool active)
    {
        var area = new Border
        {
            Width = ThumbW, Height = ThumbH, CornerRadius = new CornerRadius(8), Margin = new Thickness(0, 4, 0, 0),
            Background = new SolidColorBrush(Color.Parse("#0A0A0A")), ClipToBounds = true,
        };
        // Penanda saat isi jendela tidak bisa ditampilkan (atau sedang dimuat).
        area.Child = _src.Snapshot(w) is { } shot
            ? new Image { Source = shot, Stretch = Stretch.UniformToFill, Opacity = w.Minimized ? 0.5 : 0.85 }
            : new Image { Source = _src.GetIcon(w.IconSource), Width = 40, Height = 40, Opacity = w.Minimized ? 0.5 : 0.85, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        _areas.Add((w, area));
        var sp = new StackPanel { Children = { Header(w, ThumbW - 60), area } };
        var b = new Border { Classes = { "row" }, Padding = new Thickness(8, 4, 8, 8), Child = sp, CornerRadius = new CornerRadius(12) };
        if (active) b.Classes.Add("sel");
        b.PointerReleased += (_, e) => Pick(w, e);
        return b;
    }

    private Control ListRow(WinInfo w, bool active)
    {
        var b = new Border { Classes = { "row" }, Padding = new Thickness(8, 2), Child = Header(w, 300) };
        if (active) b.Classes.Add("sel");
        b.PointerReleased += (_, e) => Pick(w, e);
        return b;
    }

    private void Pick(WinInfo w, PointerReleasedEventArgs e)
    {
        if (e.InitialPressMouseButton == MouseButton.Middle) { _src.CloseWindow(w.Handle); Close?.Invoke(); return; }
        if (e.InitialPressMouseButton != MouseButton.Left) return;
        if (e.Source is Visual v && v.FindAncestorOfType<Button>(true) != null) return;
        Close?.Invoke();
        Picked?.Invoke(w);
    }

    /// <summary>Pasang isi jendela langsung (hanya di Windows). Dipanggil setelah panel selesai muncul.</summary>
    public void AttachThumbs(IntPtr host)
    {
        if (host == IntPtr.Zero || _thumbs.Count > 0) return;
        foreach (var (w, area) in _areas)
        {
            var t = _src.CreateThumbnail(host, w.Handle);
            if (t != null) _thumbs.Add((t, area));
        }
        UpdateThumbs(255);
    }

    public void UpdateThumbs(byte opacity)
    {
        var top = TopLevel.GetTopLevel(this);
        if (top == null) return;
        double s = top.RenderScaling;
        foreach (var (t, area) in _thumbs)
        {
            var p = area.TranslatePoint(new Point(0, 0), top);
            if (p == null) continue;
            var src = t.SourceSize;
            double aw = area.Bounds.Width, ah = area.Bounds.Height;
            double k = src.Width > 0 && src.Height > 0 ? Math.Min(aw / src.Width * s, ah / src.Height * s) : 0;
            k = Math.Min(k, 1);
            double w = src.Width * k / s, h = src.Height * k / s;
            double x = p.Value.X + (aw - w) / 2, y = p.Value.Y + (ah - h) / 2;
            var r = new PixelRect((int)Math.Round(x * s), (int)Math.Round(y * s), (int)Math.Round(w * s), (int)Math.Round(h * s));
            bool ok = r.Width > 4 && r.Height > 4;
            t.Update(r, opacity, ok);
            if (ok && area.Child != null) area.Child.Opacity = 0;
        }
    }

    public void DetachThumbs()
    {
        foreach (var (t, area) in _thumbs)
        {
            t.Dispose();
            if (area.Child != null) area.Child.Opacity = 0.85;
        }
        _thumbs.Clear();
    }
}
