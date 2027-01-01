using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using ByteBar.Services;

namespace ByteBar.Views;

/// <summary>
/// Tumpukan folder: folder yang disematkan di bar terbuka sebagai kisi isi folder, yang terbaru di depan.
/// Klik untuk membuka, seret keluar ke jendela lain, atau buka foldernya di File Explorer.
/// </summary>
public sealed class StackView : StackPanel
{
    private readonly ISystemSource _src;
    private readonly WrapPanel _grid = new() { Orientation = Orientation.Horizontal };
    private readonly ScrollViewer _scroll;
    private readonly TextBlock _title = Ui.Text("", 14, FontWeight.SemiBold);
    private readonly TextBlock _count = Ui.Text("", 11.5, null, Tone.Ash);
    private readonly Dictionary<string, Image> _icons = new();
    private string _folder = "";
    public Action? Close { get; set; }
    public const int Max = 40;

    public StackView(ISystemSource src)
    {
        _src = src;
        Width = 396;
        Margin = new Thickness(12, 14, 12, 10);
        Spacing = 8;
        var head = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), Margin = new Thickness(6, 0, 4, 0) };
        var names = new StackPanel { Spacing = 1 };
        names.Children.Add(_title);
        names.Children.Add(_count);
        head.Children.Add(names);
        var open = Ui.FlatText("folder", L.T("Buka folder", "Open folder"), () => { Close?.Invoke(); _src.Launch(_folder); });
        Grid.SetColumn(open, 1);
        head.Children.Add(open);
        Children.Add(head);
        _scroll = new ScrollViewer { Content = _grid, MaxHeight = 380, HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled };
        Children.Add(_scroll);
        src.IconReady += s => Avalonia.Threading.Dispatcher.UIThread.Post(() => { if (_icons.TryGetValue(s, out var img)) img.Source = _src.GetIcon(s); });
    }

    /// <summary>Isi folder, yang paling baru diubah lebih dulu. File tersembunyi dan file sistem dilewati.</summary>
    public static List<FileSystemInfo> Entries(string folder, int max = Max)
    {
        try
        {
            var d = new DirectoryInfo(folder);
            return d.EnumerateFileSystemInfos()
                .Where(e => (e.Attributes & (FileAttributes.Hidden | FileAttributes.System)) == 0 && !e.Name.StartsWith('.') && !e.Name.Equals("desktop.ini", StringComparison.OrdinalIgnoreCase))
                .OrderByDescending(e => e.LastWriteTimeUtc)
                .Take(max).ToList();
        }
        catch { return new List<FileSystemInfo>(); }
    }

    public void Show(string folder, string name)
    {
        _folder = folder;
        _title.Text = name;
        _grid.Children.Clear();
        _icons.Clear();
        var items = Entries(folder);
        int total;
        try { total = new DirectoryInfo(folder).EnumerateFileSystemInfos().Count(e => (e.Attributes & (FileAttributes.Hidden | FileAttributes.System)) == 0 && !e.Name.StartsWith('.')); }
        catch { total = items.Count; }
        _count.Text = total == 0 ? L.T("Folder ini kosong", "This folder is empty")
            : total > items.Count ? L.T($"{items.Count} terbaru dari {total}", $"{items.Count} newest of {total}")
            : L.T($"{total} isi, terbaru di depan", $"{total} items, newest first");
        foreach (var e in items) _grid.Children.Add(Cell(e));
        _scroll.Offset = default;
    }

    private Control Cell(FileSystemInfo e)
    {
        var img = new Image { Width = 40, Height = 40, Source = _src.GetIcon(e.FullName), HorizontalAlignment = HorizontalAlignment.Center };
        _icons[e.FullName] = img;
        var label = new TextBlock
        {
            Text = e.Name, FontSize = 11, Foreground = new SolidColorBrush(Tone.Bone), TextAlignment = TextAlignment.Center,
            TextWrapping = TextWrapping.Wrap, MaxLines = 2, TextTrimming = TextTrimming.CharacterEllipsis, Height = 30, Margin = new Thickness(0, 5, 0, 0),
        };
        var sp = new StackPanel();
        sp.Children.Add(img);
        sp.Children.Add(label);
        var b = new Border
        {
            Width = 90, Padding = new Thickness(5, 9, 5, 5), CornerRadius = new CornerRadius(12), Background = Brushes.Transparent,
            Cursor = new Cursor(StandardCursorType.Hand), Child = sp,
        };
        ToolTip.SetTip(b, e.Name + "\n" + Commands.Span(DateTime.UtcNow - e.LastWriteTimeUtc) + L.T(" lalu", " ago"));
        b.PointerEntered += (_, _) => b.Background = new SolidColorBrush(Tone.Hair(0.08));
        b.PointerExited += (_, _) => b.Background = Brushes.Transparent;
        Point? down = null;
        PointerPressedEventArgs? pressArgs = null;
        b.PointerPressed += (_, a) => { if (a.GetCurrentPoint(b).Properties.IsLeftButtonPressed) { down = a.GetPosition(b); pressArgs = a; } };
        b.PointerMoved += async (_, a) =>
        {
            // Seret keluar: file bisa langsung dijatuhkan ke folder, browser, atau chat.
            if (down is not { } d || pressArgs == null) return;
            var p = a.GetPosition(b);
            if (Math.Abs(p.X - d.X) + Math.Abs(p.Y - d.Y) < 8) return;
            down = null;
            try
            {
                var data = ShelfStore.DragData(new[] { e.FullName }, TopLevel.GetTopLevel(this));
                await DragDrop.DoDragDrop(pressArgs, data, DragDropEffects.Copy | DragDropEffects.Link);
            }
            catch (Exception ex) { CrashLog.Write("Seret dari tumpukan", ex); }
        };
        b.PointerReleased += (_, a) =>
        {
            if (down == null) return;
            down = null;
            if (a.InitialPressMouseButton != MouseButton.Left) return;
            Close?.Invoke();
            _src.Launch(e.FullName);
        };
        return b;
    }
}
