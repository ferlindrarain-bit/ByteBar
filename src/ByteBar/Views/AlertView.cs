using System;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;

namespace ByteBar.Views;

/// <summary>
/// Kartu pengingat di atas jam. Tidak hilang sendiri, supaya orang yang baru kembali ke meja tetap melihatnya,
/// dan bisa ditunda 10 menit dengan satu klik.
/// </summary>
public sealed class AlertView : StackPanel
{
    /// <summary>Ditunda sekian menit.</summary>
    public event Action<int>? Snooze;
    public event Action? Done;

    public AlertView(string head, string text, bool snooze = true, string glyph = "bell")
    {
        Width = snooze ? 340 : 300;
        Margin = new Thickness(16, 14, 16, 14);
        Spacing = 12;

        var top = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*") };
        var icon = new GlyphIcon(glyph, 18, Tone.Accent) { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        var ring = new Border
        {
            Width = 34, Height = 34, CornerRadius = new CornerRadius(17),
            Background = new SolidColorBrush(Tone.WithAlpha(Tone.Accent, 0.16)),
            Child = icon,
        };
        // Lingkaran yang mengembang di belakang ikon, dua kali, saat kartu muncul.
        var pulse = new Border { Width = 34, Height = 34, CornerRadius = new CornerRadius(17), Background = new SolidColorBrush(Tone.WithAlpha(Tone.Accent, 0.5)), Opacity = 0, IsHitTestVisible = false };
        var holder = new Panel { Width = 34, Height = 34, VerticalAlignment = VerticalAlignment.Top, Children = { pulse, ring } };
        top.Children.Add(holder);
        AttachedToVisualTree += (_, _) =>
        {
            Avalonia.Threading.DispatcherTimer.RunOnce(() =>
            {
                Motion.Pulse(pulse);
                if (glyph == "bell") Motion.Ring(icon);
            }, TimeSpan.FromMilliseconds(220));
        };
        var t = new StackPanel { Margin = new Thickness(12, 0, 0, 0), Spacing = 2, VerticalAlignment = VerticalAlignment.Center };
        t.Children.Add(Ui.Text(head, 11.5, FontWeight.Medium, Tone.Muted));
        var body = Ui.Text(text, 15, FontWeight.SemiBold);
        body.TextWrapping = TextWrapping.Wrap;
        body.MaxHeight = 64;
        body.TextTrimming = TextTrimming.CharacterEllipsis;
        t.Children.Add(body);
        Grid.SetColumn(t, 1);
        top.Children.Add(t);
        Children.Add(top);

        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6, HorizontalAlignment = HorizontalAlignment.Right };
        if (snooze)
        {
            row.Children.Add(new TextBlock { Text = L.T("Tunda", "Snooze"), FontSize = 12, Foreground = new SolidColorBrush(Tone.Muted), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 2, 0) });
            row.Children.Add(Pill(L.T("10 menit", "10 min"), false, () => Snooze?.Invoke(10)));
            row.Children.Add(Pill(L.T("1 jam", "1 hour"), false, () => Snooze?.Invoke(60)));
            row.Children.Add(Pill(L.T("Besok", "Tomorrow"), false, () => Snooze?.Invoke(-1)));
        }
        row.Children.Add(Pill(snooze ? L.T("Selesai", "Done") : L.T("Oke", "OK"), true, () => Done?.Invoke()));
        Children.Add(row);
    }

    private static Border Pill(string text, bool strong, Action run)
    {
        var b = new Border
        {
            Classes = { "row" },
            CornerRadius = new CornerRadius(15),
            Padding = new Thickness(12, 7),
            Background = new SolidColorBrush(strong ? Tone.Bone : Tone.Hair(0.08)),
            Child = Ui.Text(text, 12.5, FontWeight.SemiBold, strong ? Colors.Black : Tone.Text),
            Cursor = new Cursor(StandardCursorType.Hand),
        };
        b.PointerReleased += (_, e) => { if (e.InitialPressMouseButton == MouseButton.Left) run(); };
        return b;
    }
}
