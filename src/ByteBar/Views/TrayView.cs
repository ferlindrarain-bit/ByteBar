using System;
using System.Collections.Generic;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;

namespace ByteBar.Views;

/// <summary>
/// Isi panel di atas tombol panah: ikon tray yang tidak ditaruh di bar.
/// Klik, klik ganda, dan klik kanan diteruskan ke aplikasinya, sama seperti di Windows.
/// </summary>
public sealed class TrayView : StackPanel
{
    /// <summary>Ikon ditekan: ikon, jenis tekan, dan titik tengahnya di layar.</summary>
    public event Action<TrayIcon, TrayMouse, PixelPoint>? Input;
    public event Action? ManageClicked;
    public event Action? WindowsTaskbarClicked;

    private readonly UniformGrid _grid = new() { Columns = 5 };
    private readonly TextBlock _empty;

    public TrayView()
    {
        Margin = new Thickness(10, 10, 10, 8);
        Spacing = 6;
        Children.Add(_grid);
        _empty = Ui.Text(L.T("Semua ikon tray sudah ada di bar.", "All tray icons are already on the bar."), 12.5, FontWeight.Normal, Tone.Muted);
        _empty.Margin = new Thickness(6, 6, 6, 4);
        _empty.MaxWidth = 220;
        _empty.TextWrapping = TextWrapping.Wrap;
        Children.Add(_empty);
        Children.Add(new Border { Height = 1, Margin = new Thickness(2, 2), Background = Tone.B(Tone.Hair(0.08)) });
        var foot = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 2 };
        foot.Children.Add(Link(L.T("Atur ikon", "Manage icons"), "sliders", () => ManageClicked?.Invoke()));
        foot.Children.Add(Link(L.T("Taskbar Windows", "Windows taskbar"), "chevron-up", () => WindowsTaskbarClicked?.Invoke()));
        Children.Add(foot);
    }

    private static Border Link(string text, string glyph, Action run)
    {
        var sp = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 7 };
        sp.Children.Add(new GlyphIcon(glyph, 14, Tone.Ash));
        sp.Children.Add(Ui.Text(text, 12, FontWeight.Medium, Tone.Muted));
        var b = new Border { Classes = { "row" }, Padding = new Thickness(9, 7), Child = sp, CornerRadius = new CornerRadius(8) };
        b.PointerReleased += (_, e) => { if (e.InitialPressMouseButton == MouseButton.Left) run(); };
        return b;
    }

    public void SetIcons(IReadOnlyList<TrayIcon> icons)
    {
        _grid.Children.Clear();
        _grid.Columns = Math.Clamp(icons.Count, 3, 4);
        foreach (var t in icons) _grid.Children.Add(Cell(t));
        _grid.IsVisible = icons.Count > 0;
        _empty.IsVisible = icons.Count == 0;
    }

    private Control Cell(TrayIcon t)
    {
        // Ubin kecil: ikon di atas, nama di bawah. Nama membantu membedakan ikon yang mirip.
        var img = new Image { Width = 22, Height = 22, Source = t.Icon, Stretch = Stretch.Uniform, HorizontalAlignment = HorizontalAlignment.Center };
        RenderOptions.SetBitmapInterpolationMode(img, Avalonia.Media.Imaging.BitmapInterpolationMode.HighQuality);
        var label = Ui.Text(t.Title, 11, FontWeight.Medium, Tone.Muted);
        label.HorizontalAlignment = HorizontalAlignment.Center;
        label.TextTrimming = TextTrimming.CharacterEllipsis;
        label.MaxWidth = 76;
        var stack = new StackPanel { Spacing = 6, VerticalAlignment = VerticalAlignment.Center };
        stack.Children.Add(t.Icon != null ? img : new GlyphIcon("apps", 20, Tone.Ash) { HorizontalAlignment = HorizontalAlignment.Center });
        stack.Children.Add(label);
        var cell = new Border
        {
            Classes = { "row" },
            Width = 84, Height = 64,
            CornerRadius = new CornerRadius(10),
            Child = stack,
            Background = Brushes.Transparent,
        };
        ToolTip.SetTip(cell, t.Title);
        DateTime last = DateTime.MinValue;
        cell.PointerReleased += (_, e) =>
        {
            TrayMouse kind;
            if (e.InitialPressMouseButton == MouseButton.Right) kind = TrayMouse.Right;
            else if (e.InitialPressMouseButton == MouseButton.Middle) kind = TrayMouse.Middle;
            else
            {
                bool dbl = (DateTime.UtcNow - last).TotalMilliseconds < 450;
                last = dbl ? DateTime.MinValue : DateTime.UtcNow;
                kind = dbl ? TrayMouse.Double : TrayMouse.Left;
            }
            var c = cell.PointToScreen(new Point(cell.Bounds.Width / 2, cell.Bounds.Height / 2));
            Input?.Invoke(t, kind, c);
            e.Handled = true;
        };
        return cell;
    }
}
