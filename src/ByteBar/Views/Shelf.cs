using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using ByteBar.Services;

namespace ByteBar.Views;

/// <summary>
/// Saku: tempat menitipkan file sebentar di bar. Seret file dari mana saja ke Saku, pindah ke
/// aplikasi atau folder lain, lalu seret file itu keluar dari Saku ke tempat tujuannya.
/// Isinya hanya alamat file, jadi file aslinya tidak dipindah atau disalin.
/// </summary>
public static class ShelfStore
{
    public static IReadOnlyList<string> Items => Settings.Current.Shelf;
    public static event Action? Changed;

    public static int Add(IEnumerable<string> paths)
    {
        int n = 0;
        foreach (var p in paths)
        {
            if (string.IsNullOrWhiteSpace(p)) continue;
            if (Settings.Current.Shelf.Any(x => string.Equals(x, p, StringComparison.OrdinalIgnoreCase))) continue;
            Settings.Current.Shelf.Add(p);
            n++;
        }
        if (n > 0) Save();
        return n;
    }

    public static void Remove(string path)
    {
        if (Settings.Current.Shelf.RemoveAll(x => string.Equals(x, path, StringComparison.OrdinalIgnoreCase)) > 0) Save();
    }

    public static void Clear()
    {
        if (Settings.Current.Shelf.Count == 0) return;
        Settings.Current.Shelf.Clear();
        Save();
    }

    private static void Save()
    {
        Settings.Save(false);
        Changed?.Invoke();
    }

    public static bool Exists(string p)
    {
        try { return File.Exists(p) || Directory.Exists(p); } catch { return false; }
    }

    public static string NameOf(string p)
    {
        var t = p.TrimEnd('\\', '/');
        int i = t.LastIndexOfAny(new[] { '\\', '/' });
        return i >= 0 ? t[(i + 1)..] : t;
    }

    public static string FolderOf(string p)
    {
        var t = p.TrimEnd('\\', '/');
        int i = t.LastIndexOfAny(new[] { '\\', '/' });
        if (i <= 0) return "";
        var dir = t[..i];
        int j = dir.LastIndexOfAny(new[] { '\\', '/' });
        return j >= 0 ? dir[(j + 1)..] : dir;
    }

    public static string SizeOf(string p)
    {
        try
        {
            if (Directory.Exists(p)) return "Folder";
            var len = new FileInfo(p).Length;
            if (len < 1024) return len + " B";
            if (len < 1024 * 1024) return Math.Round(len / 1024.0) + " KB";
            if (len < 1024L * 1024 * 1024) return (len / 1024.0 / 1024).ToString("0.#") + " MB";
            return (len / 1024.0 / 1024 / 1024).ToString("0.#") + " GB";
        }
        catch { return ""; }
    }

    /// <summary>Data seret berisi file-file ini, untuk dilepas ke Explorer, browser, atau aplikasi lain.</summary>
    public static DataObject DragData(IReadOnlyList<string> paths, TopLevel? top)
    {
        var d = new DataObject();
#pragma warning disable CS0618 // Daftar alamat file: di Windows menjadi daftar file biasa (CF_HDROP) yang dikenali Explorer, browser, dan chat.
        d.Set(DataFormats.FileNames, paths.ToList());
#pragma warning restore CS0618
        return d;
    }
}

/// <summary>Tombol Saku di bar: ikon laci dengan jumlah file, menyala saat file diseret di atasnya.</summary>
public sealed class ShelfButton : BarButton
{
    private readonly Spring _drop = new(0) { Epsilon = 0.003 };
    private readonly Spring _bump = new(0) { Epsilon = 0.01 };
    private bool _dropOn;
    public int Count { get; set; }

    public ShelfButton() { Tip = L.T("Saku", "Shelf"); Corner = 10; }

    public bool DropTarget
    {
        get => _dropOn;
        set { if (_dropOn == value) return; _dropOn = value; _drop.Set(value ? 1 : 0, T(0.26), 0.7); Kick(); }
    }

    /// <summary>File baru masuk: ikon melompat kecil.</summary>
    public void Bump()
    {
        _bump.Value = 0; _bump.Velocity = 0;
        _bump.Velocity = -140;
        _bump.Set(0, T(0.4), 0.35);
        Kick();
    }

    protected override bool Step(double dt)
    {
        bool m = base.Step(dt);
        m |= _drop.Step(dt);
        m |= _bump.Step(dt);
        return m;
    }

    protected override void DrawBackground(DrawingContext ctx, Rect r)
    {
        double dp = Math.Clamp(_drop.Value, 0, 1.1);
        var box = r.Deflate(new Thickness(2, 5));
        if (dp > 0.01)
        {
            ctx.DrawRectangle(new SolidColorBrush(Tone.WithAlpha(Tone.Accent, 0.16 * dp)),
                new Pen(new SolidColorBrush(Tone.WithAlpha(Tone.Accent, 0.9 * dp)), 1.5), box, Corner, Corner);
            return;
        }
        // Saat kosong (muncul karena ada file yang diseret di bar), garis putus-putus mengajak menaruh file.
        if (Count == 0)
            ctx.DrawRectangle(null, new Pen(new SolidColorBrush(Tone.Hair(0.28)), 1) { DashStyle = new DashStyle(new double[] { 3, 3 }, 0) }, box.Deflate(0.5), Corner, Corner);
        DrawHover(ctx, box);
    }

    protected override void RenderContent(DrawingContext ctx, Rect r)
    {
        double g = 18;
        double dp = Math.Clamp(_drop.Value, 0, 1);
        double lift = _bump.Value * 0.03 - 2 * dp;
        var col = Tone.Mix(Tone.Bone, Tone.Accent, dp);
        Glyphs.Draw(ctx, "tray", new Rect((r.Width - g) / 2, (r.Height - g) / 2 + lift, g, g), col);
        if (Count <= 0) return;
        var face = new Typeface("Inter", FontStyle.Normal, FontWeight.Bold);
        var txt = new FormattedText(Count > 99 ? "99" : Count.ToString(), System.Globalization.CultureInfo.InvariantCulture, FlowDirection.LeftToRight, face, 9.5, Brushes.Black);
        double w = Math.Max(15, txt.Width + 8), h = 15;
        var badge = new Rect(r.Width / 2 + 3, r.Height / 2 - 14 + lift, w, h);
        ctx.DrawRectangle(new SolidColorBrush(Tone.Bone), new Pen(Brushes.Black, 2), badge, h / 2, h / 2);
        ctx.DrawText(txt, new Point(badge.X + (w - txt.Width) / 2, badge.Y + (h - txt.Height) / 2));
    }
}

/// <summary>Isi panel Saku: daftar file yang bisa diseret keluar satu per satu atau sekaligus.</summary>
public sealed class ShelfView : StackPanel
{
    private readonly ISystemSource _src;
    private readonly StackPanel _list = new() { Spacing = 2 };
    private readonly TextBlock _count = Ui.Text("", 12, FontWeight.Medium, Tone.Muted);
    private readonly Border _all;
    /// <summary>Sedang menyeret file keluar (panel jangan ditutup dulu).</summary>
    public static bool Dragging { get; private set; }
    public Action? Close { get; set; }

    public ShelfView(ISystemSource src)
    {
        _src = src;
        Width = 340;
        Margin = new Thickness(10, 12, 10, 10);
        Spacing = 8;

        var head = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), Margin = new Thickness(8, 0, 4, 0) };
        var title = new StackPanel { Spacing = 2 };
        title.Children.Add(Ui.Text(L.T("Saku", "Shelf"), 15, FontWeight.SemiBold));
        title.Children.Add(_count);
        head.Children.Add(title);
        var clear = Ui.FlatText("close", L.T("Kosongkan", "Clear"), ShelfStore.Clear);
        Grid.SetColumn(clear, 1);
        clear.VerticalAlignment = VerticalAlignment.Center;
        head.Children.Add(clear);
        Children.Add(head);

        Children.Add(new ScrollViewer { Content = _list, MaxHeight = 320, HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled });

        // Pegangan besar di bawah: seret dari sini untuk membawa semua file sekaligus.
        var sp = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, HorizontalAlignment = HorizontalAlignment.Center };
        sp.Children.Add(new GlyphIcon("drag", 16, Tone.Bone));
        sp.Children.Add(Ui.Text(L.T("Seret semua", "Drag all"), 12.5, FontWeight.SemiBold));
        _all = new Border
        {
            Classes = { "row" }, Height = 40, CornerRadius = new CornerRadius(12), Child = sp,
            Background = new SolidColorBrush(Tone.Hair(0.06)),
            BorderBrush = new SolidColorBrush(Tone.Hair(0.14)), BorderThickness = new Thickness(1),
            Cursor = new Cursor(StandardCursorType.DragMove),
        };
        ToolTip.SetTip(_all, L.T("Seret ke folder, browser, atau chat untuk membawa semua file", "Drag to a folder, browser or chat to take every file"));
        HookDrag(_all, () => ShelfStore.Items.Where(ShelfStore.Exists).ToList(), null);
        Children.Add(_all);

        ShelfStore.Changed += Refresh;
        Refresh();
    }

    public void Refresh()
    {
        _list.Children.Clear();
        var items = ShelfStore.Items.ToList();
        int missing = items.Count(p => !ShelfStore.Exists(p));
        _count.Text = items.Count == 0 ? L.T("Kosong", "Empty") : L.T($"{items.Count} file", items.Count == 1 ? "1 file" : $"{items.Count} files") + (missing > 0 ? L.T($", {missing} tidak ditemukan", $", {missing} missing") : "");
        _all.IsVisible = items.Count - missing > 1;
        if (items.Count == 0)
        {
            var t = Ui.Text(L.T("Seret file dari mana saja ke bar untuk menitipkannya di sini. Lalu seret keluar ke folder, browser, atau chat.", "Drag files from anywhere onto the bar to keep them here. Then drag them out to a folder, browser or chat."), 12.5, null, Tone.Muted);
            t.TextWrapping = TextWrapping.Wrap;
            t.Margin = new Thickness(8, 4, 8, 8);
            _list.Children.Add(t);
            return;
        }
        foreach (var p in items) _list.Children.Add(Row(p));
    }

    private Control Row(string path)
    {
        bool ok = ShelfStore.Exists(path);
        var icon = new Image { Width = 28, Height = 28, Source = _src.GetIcon(path), Opacity = ok ? 1 : 0.4 };
        RenderOptions.SetBitmapInterpolationMode(icon, Avalonia.Media.Imaging.BitmapInterpolationMode.HighQuality);
        var name = Ui.Text(ShelfStore.NameOf(path), 13, FontWeight.Medium, ok ? Tone.Text : Tone.Muted);
        var meta = ok ? string.Join("   ", new[] { ShelfStore.SizeOf(path), ShelfStore.FolderOf(path) }.Where(x => x.Length > 0)) : L.T("Tidak ditemukan, mungkin sudah dipindah", "Not found, it may have moved");
        var sub = Ui.Text(meta, 11.5, null, Tone.Muted);
        var text = new StackPanel { Spacing = 1, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(10, 0, 6, 0) };
        text.Children.Add(name);
        text.Children.Add(sub);
        var remove = Ui.Flat("close", L.T("Keluarkan dari Saku", "Remove from Shelf"), () => ShelfStore.Remove(path), 14, Tone.Ash);
        remove.Opacity = 0;
        var g = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto") };
        g.Children.Add(icon);
        Grid.SetColumn(text, 1); g.Children.Add(text);
        Grid.SetColumn(remove, 2); g.Children.Add(remove);
        var row = new Border { Classes = { "row" }, Padding = new Thickness(8, 6), CornerRadius = new CornerRadius(10), Child = g, Background = Brushes.Transparent };
        ToolTip.SetTip(row, ok ? L.T("Seret keluar untuk memakai, klik ganda untuk membuka", "Drag out to use, double-click to open") : path);
        row.PointerEntered += (_, _) => remove.Opacity = 1;
        row.PointerExited += (_, _) => remove.Opacity = 0;
        if (ok)
        {
            row.Cursor = new Cursor(StandardCursorType.Hand);
            HookDrag(row, () => new List<string> { path }, () => { Close?.Invoke(); _src.Launch(path); });
        }
        return row;
    }

    /// <summary>Tekan lalu geser sedikit: mulai seret file keluar. Klik ganda: buka.</summary>
    private void HookDrag(Border b, Func<List<string>> files, Action? open)
    {
        Point? down = null;
        PointerPressedEventArgs? pressArgs = null;
        b.PointerPressed += (_, e) =>
        {
            if (!e.GetCurrentPoint(b).Properties.IsLeftButtonPressed) return;
            if (e.ClickCount >= 2 && open != null) { open(); e.Handled = true; return; }
            down = e.GetPosition(b);
            pressArgs = e;
        };
        b.PointerMoved += async (_, e) =>
        {
            if (down is not { } d || pressArgs == null) return;
            var p = e.GetPosition(b);
            if (Math.Abs(p.X - d.X) < 5 && Math.Abs(p.Y - d.Y) < 5) return;
            down = null;
            var list = files();
            if (list.Count == 0) return;
            Dragging = true;
            try
            {
                var data = ShelfStore.DragData(list, TopLevel.GetTopLevel(this));
                var result = await DragDrop.DoDragDrop(pressArgs, data, DragDropEffects.Copy | DragDropEffects.Move | DragDropEffects.Link);
                // File yang dipindah (bukan disalin) ke tempat lain tidak perlu dititipkan lagi.
                if (result == DragDropEffects.Move) foreach (var f in list) if (!ShelfStore.Exists(f)) ShelfStore.Remove(f);
            }
            catch { }
            finally { Dragging = false; pressArgs = null; }
        };
        b.PointerReleased += (_, _) => { down = null; pressArgs = null; };
    }

    public void Detach() => ShelfStore.Changed -= Refresh;
}
