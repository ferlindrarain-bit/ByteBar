using System;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;

namespace ByteBar.Views;

/// <summary>Potongan tampilan kecil yang dipakai di banyak panel.</summary>
public static class Ui
{
    public static TextBlock Text(string text, double size = 13, FontWeight? weight = null, Color? color = null) => new()
    {
        Text = text, FontSize = size, FontWeight = weight ?? FontWeight.Normal,
        Foreground = new SolidColorBrush(color ?? Tone.Text), TextTrimming = TextTrimming.CharacterEllipsis,
        VerticalAlignment = VerticalAlignment.Center,
    };

    public static TextBlock Head(string text) => new() { Text = text, Classes = { "head" }, Margin = new Thickness(6, 0, 0, 8) };

    public static Button Flat(string glyph, string? tip, Action click, double size = 18, Color? color = null)
    {
        var b = new Button { Content = new GlyphIcon(glyph, size, color ?? Color.Parse("#DCDCD6")) };
        b.Classes.Add("flat");
        if (tip != null) ToolTip.SetTip(b, tip);
        b.Click += (_, _) => click();
        return b;
    }

    public static Button FlatText(string glyph, string text, Action click)
    {
        var sp = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        sp.Children.Add(new GlyphIcon(glyph, 16, Color.Parse("#C8C8C2")));
        sp.Children.Add(Text(text, 12.5, FontWeight.Medium, Color.Parse("#EDEDE8")));
        var b = new Button { Content = sp, Padding = new Thickness(10, 7) };
        b.Classes.Add("flat");
        b.Click += (_, _) => click();
        return b;
    }

    /// <summary>Lingkaran putih tulang dengan huruf depan nama.</summary>
    public static Control Avatar(string name, double size = 34)
    {
        var letter = string.IsNullOrWhiteSpace(name) ? "?" : char.ToUpperInvariant(name.Trim()[0]).ToString();
        return new Border
        {
            Width = size, Height = size, CornerRadius = new CornerRadius(size / 2),
            Background = new SolidColorBrush(Tone.Bone),
            Child = new TextBlock { Text = letter, FontSize = size * 0.44, FontWeight = FontWeight.SemiBold, Foreground = Brushes.Black, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center },
        };
    }

    public static Border Line() => new() { Height = 1, Background = new SolidColorBrush(Color.FromArgb(18, 255, 255, 255)) };
}
