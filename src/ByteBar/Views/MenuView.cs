using System;
using System.Collections.Generic;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace ByteBar.Views;

/// <summary>Menu klik kanan dengan gaya Byte Bar.</summary>
public sealed class MenuView : StackPanel
{
    public Action? Close { get; set; }

    public sealed record Item(string Glyph, string Text, Action Run, bool Danger = false, bool Separator = false);

    public MenuView(string? title, IEnumerable<Item> items)
    {
        MinWidth = 236;
        Margin = new Thickness(6);
        Spacing = 1;
        if (title != null)
        {
            var t = Ui.Text(title, 12, FontWeight.SemiBold, Tone.Muted);
            t.Margin = new Thickness(12, 8, 12, 6);
            t.MaxWidth = 280;
            Children.Add(t);
        }
        foreach (var it in items)
        {
            if (it.Separator) { Children.Add(new Border { Height = 1, Margin = new Thickness(8, 4), Background = Tone.B(Color.FromArgb(20, 255, 255, 255)) }); continue; }
            var col = it.Danger ? Tone.Danger : Color.Parse("#EDEDE8");
            var sp = new StackPanel { Orientation = Avalonia.Layout.Orientation.Horizontal, Spacing = 12 };
            sp.Children.Add(new GlyphIcon(it.Glyph, 16, col));
            sp.Children.Add(Ui.Text(it.Text, 13, FontWeight.Medium, col));
            var row = new Border { Classes = { "row" }, Padding = new Thickness(12, 9), Child = sp };
            var run = it.Run;
            row.PointerReleased += (_, e) =>
            {
                if (e.InitialPressMouseButton != Avalonia.Input.MouseButton.Left && e.InitialPressMouseButton != Avalonia.Input.MouseButton.Right) return;
                Close?.Invoke();
                run();
            };
            Children.Add(row);
        }
    }

    public static Item Sep => new("", "", () => { }, false, true);
}

/// <summary>Tooltip kecil di atas tombol bar.</summary>
public sealed class TipView : TextBlock
{
    public TipView(string text)
    {
        Text = text;
        FontSize = 12.5;
        FontWeight = FontWeight.Medium;
        Foreground = Tone.B(Tone.Text);
        Margin = new Thickness(12, 7);
    }
}
