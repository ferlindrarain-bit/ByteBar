using System;
using System.Collections.Generic;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Layout;
using Avalonia.Markup.Xaml;
using Avalonia.Media;
using ByteBar.Views;

namespace ByteBar;

/// <summary>
/// Jendela Pengaturan Byte Bar: beranda, tampilan, perilaku, dan tentang.
/// Setiap perubahan langsung disimpan dan langsung terlihat di bar.
/// </summary>
public partial class SettingsWindow : Window
{
    public const string Version = "1.7.0";

    /// <summary>Sumber sistem, untuk daftar ikon tray di halaman Tampilan.</summary>
    public static ByteBar.Services.ISystemSource? Source { get; set; }

    /// <summary>Buka panel Start dari halaman sambutan.</summary>
    public Action? OnTryStart { get; set; }

    private readonly Dictionary<string, RadioButton> _nav = new();

    private static readonly (string key, string label, string icon)[] Pages =
    {
        ("home", "Beranda", "M12,2.5 L14.2,9.8 L21.5,12 L14.2,14.2 L12,21.5 L9.8,14.2 L2.5,12 L9.8,9.8 Z"),
        ("look", "Tampilan", "F0 M4,3 H20 A2,2 0 0 1 22,5 V17 A2,2 0 0 1 20,19 H4 A2,2 0 0 1 2,17 V5 A2,2 0 0 1 4,3 Z M6,13 H18 A1.5,1.5 0 0 1 18,16 H6 A1.5,1.5 0 0 1 6,13 Z"),
        ("behavior", "Perilaku", "M3,5.5 H21 V7.5 H3 Z M3,11 H21 V13 H3 Z M3,16.5 H21 V18.5 H3 Z M8,3.5 A3,3 0 1 1 8,9.5 A3,3 0 1 1 8,3.5 Z M16,9 A3,3 0 1 1 16,15 A3,3 0 1 1 16,9 Z M10,14.5 A3,3 0 1 1 10,20.5 A3,3 0 1 1 10,14.5 Z"),
        ("about", "Tentang", "F0 M12,2 A10,10 0 1 1 11.99,2 Z M11,10.5 H13 V17 H11 Z M11,6.5 H13 V8.5 H11 Z"),
    };

    public SettingsWindow() : this("home") { }

    public SettingsWindow(string page)
    {
        AvaloniaXamlLoader.Load(this);
        this.FindControl<TextBlock>("SideVersion")!.Text = "Versi " + Version;
        var nav = this.FindControl<StackPanel>("Nav")!;
        foreach (var (key, label, icon) in Pages)
        {
            var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 11 };
            row.Children.Add(new Path { Data = Geometry.Parse(icon), Width = 16, Height = 16, Stretch = Stretch.Uniform, VerticalAlignment = VerticalAlignment.Center });
            var tb = new TextBlock { Text = label, FontSize = 13.5, FontWeight = FontWeight.Medium, VerticalAlignment = VerticalAlignment.Center };
            row.Children.Add(tb);
            var rb = new RadioButton { Content = row, GroupName = "nav" };
            tb[!TextBlock.ForegroundProperty] = rb[!ForegroundProperty];
            rb.Classes.Add("nav");
            var k = key;
            rb.IsCheckedChanged += (_, _) => { if (rb.IsChecked == true) ShowPage(k); };
            _nav[key] = rb;
            nav.Children.Add(rb);
        }
        Opened += (_, _) => DarkTitleBar();
        Go(page);
    }

    public void Go(string page)
    {
        if (!_nav.ContainsKey(page)) page = "home";
        if (_nav[page].IsChecked == true) ShowPage(page);
        else _nav[page].IsChecked = true;
    }

    private void ShowPage(string key)
    {
        var p = this.FindControl<StackPanel>("Page")!;
        p.Children.Clear();
        switch (key)
        {
            case "look": BuildLook(p); break;
            case "behavior": BuildBehavior(p); break;
            case "about": BuildAbout(p); break;
            default: BuildHome(p); break;
        }
        this.FindControl<ScrollViewer>("Scroller")!.Offset = default;
    }

    private static void Save() => Settings.Save();

    // ================= Halaman =================

    private void BuildHome(StackPanel p)
    {
        // Sampul: bar di atas pemandangan fajar, supaya yang pertama terlihat adalah barnya sendiri.
        var hero = new Border
        {
            CornerRadius = new CornerRadius(18), ClipToBounds = true,
            BorderBrush = new SolidColorBrush(Tone.Hair(0.1)), BorderThickness = new Thickness(1),
        };
        var photo = new Image
        {
            Source = new Avalonia.Media.Imaging.Bitmap(Avalonia.Platform.AssetLoader.Open(new Uri("avares://ByteBar/Assets/hero.jpg"))),
            Stretch = Stretch.UniformToFill, Height = 170,
        };
        var stage = new Grid { Height = 170 };
        stage.Children.Add(photo);
        var mb = MiniBar();
        mb.HorizontalAlignment = HorizontalAlignment.Center;
        mb.VerticalAlignment = VerticalAlignment.Bottom;
        mb.Margin = new Thickness(0, 0, 0, 18);
        stage.Children.Add(mb);
        var text = new StackPanel { Margin = new Thickness(26, 22, 26, 24) };
        text.Children.Add(new TextBlock { Text = "Byte Bar", FontSize = 24, FontWeight = FontWeight.SemiBold, Foreground = new SolidColorBrush(Tone.Bone), Margin = new Thickness(0, 0, 0, 6) });
        text.Children.Add(new TextBlock
        {
            Text = "Taskbar hitam yang tenang untuk Windows. Aplikasi, lagu yang sedang diputar, kalender, dan ikon tray ada di satu bar. Saku menyimpan file yang sedang kamu pindahkan, dan Fokus menghitung mundur waktu kerjamu.",
            FontSize = 13.5, Foreground = new SolidColorBrush(Tone.Ash), TextWrapping = TextWrapping.Wrap, MaxWidth = 520, HorizontalAlignment = HorizontalAlignment.Left, LineHeight = 20,
        });
        var btns = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10, Margin = new Thickness(0, 18, 0, 0) };
        var setup = new Button { Content = "Atur tampilan" };
        setup.Classes.Add("primary");
        setup.Click += (_, _) => Go("look");
        var tryIt = new Button { Content = "Buka Start" };
        tryIt.Classes.Add("ghost");
        tryIt.Click += (_, _) => OnTryStart?.Invoke();
        btns.Children.Add(setup);
        btns.Children.Add(tryIt);
        text.Children.Add(btns);
        var hs = new StackPanel { Background = new SolidColorBrush(Tone.Ink) };
        hs.Children.Add(stage);
        hs.Children.Add(text);
        hero.Child = hs;
        p.Children.Add(hero);

        p.Children.Add(Section("Cara memakai"));
        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("*,10,*,10,*"), RowDefinitions = new RowDefinitions("Auto,10,Auto,10,Auto") };
        AddTip(grid, 0, 0, "mouse", "Diam di atas ikon", "Lihat isi jendela yang terbuka dan pilih yang mau dibuka.");
        AddTip(grid, 0, 2, "drag", "Seret ikon", "Atur urutan aplikasi yang disematkan sesukamu.");
        AddTip(grid, 0, 4, "keyboard", "Ctrl + Alt + Spasi", "Buka Start lalu langsung ketik nama aplikasi atau hitungan.");
        AddTip(grid, 2, 0, "calc", "Hitung di Start", "Ketik 12*8 atau 15% * 200, tekan Enter untuk menyalin hasilnya.");
        AddTip(grid, 2, 2, "sliders", "Klik ikon status", "Wi-Fi, volume, kecerahan, mode gelap, dan tangkap layar.");
        AddTip(grid, 2, 4, "pin", "Klik kanan", "Sematkan atau lepas aplikasi, tutup jendela, dan menu lainnya.");
        AddTip(grid, 4, 0, "tray", "Seret file ke bar", "File dititipkan di Saku, lalu bisa diseret keluar ke folder atau chat.");
        AddTip(grid, 4, 2, "timer", "Klik kanan jam", "Mulai fokus 15, 25, atau 50 menit. Bar menghitung mundur di bawah.");
        AddTip(grid, 4, 4, "chevron-up", "Ikon tray", "Ikon aplikasi latar ada di bar. Yang jarang dipakai masuk ke panah.");
        p.Children.Add(grid);

        p.Children.Add(Section("Mulai cepat"));
        p.Children.Add(Card(
            ToggleRow("Mulai bersama Windows", "Byte Bar langsung aktif setiap kali komputer menyala.",
                () => StartupManager.IsEnabled, v => StartupManager.Set(v), StartupManager.Supported),
            ToggleRow("Sembunyikan taskbar Windows", "Taskbar bawaan disembunyikan selama Byte Bar berjalan, dan kembali saat Byte Bar ditutup.",
                () => Settings.Current.HideWindowsTaskbar, v => Settings.Current.HideWindowsTaskbar = v)));
    }

    private void BuildLook(StackPanel p)
    {
        Header(p, "Tampilan", "Pilih gaya bar yang paling kamu suka. Perubahan langsung terlihat.");
        p.Children.Add(Section("Bar"));
        p.Children.Add(Card(
            ChoiceRow("Gaya", "Mengambang: pil di tengah dengan jarak dari tepi. Penuh: selebar layar.",
                new[] { ("Mengambang", "Mengambang"), ("Penuh", "Penuh") },
                () => Settings.Current.Style, v => Settings.Current.Style = v),
            ChoiceRow("Letak ikon", "Berlaku untuk gaya Penuh.",
                new[] { ("Tengah", "Tengah"), ("Kiri", "Kiri") },
                () => Settings.Current.Align, v => Settings.Current.Align = v),
            ChoiceRow("Ukuran", "Tinggi bar dan besar ikon aplikasi.",
                new[] { ("Kecil", "Kecil"), ("Normal", "Normal"), ("Besar", "Besar") },
                () => Settings.Current.IconSize, v => Settings.Current.IconSize = v),
            ToggleRow("Nama aplikasi aktif", "Aplikasi yang sedang dipakai ditandai pelat dengan namanya, dan pelat itu meluncur saat kamu pindah aplikasi.",
                () => Settings.Current.ActiveLabel, v => Settings.Current.ActiveLabel = v),
            ToggleRow("Efek kaca", "Latar bar gaya Penuh jadi bening dan sedikit buram.",
                () => Settings.Current.Glass, v => Settings.Current.Glass = v)));

        BuildTrayList(p);

        p.Children.Add(Section("Warna aksen"));
        var sw = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10 };
        foreach (var (name, hex) in Tone.Accents)
        {
            bool win = hex.Length == 0;
            var c = win ? Tone.WindowsAccent : Color.Parse(hex);
            bool on = Settings.Current.Accent == name || (win && !Array.Exists(Tone.Accents, a => a.name == Settings.Current.Accent));
            var dot = new Border
            {
                Width = 30, Height = 30, CornerRadius = new CornerRadius(15), Background = new SolidColorBrush(c),
                BorderBrush = new SolidColorBrush(Tone.Bone), BorderThickness = new Thickness(on ? 2.5 : 0), Cursor = new Avalonia.Input.Cursor(Avalonia.Input.StandardCursorType.Hand),
                // Pilihan "Ikuti Windows" diberi lubang hitam di tengah supaya beda dari warna biasa.
                Child = win ? new Border { Width = 10, Height = 10, CornerRadius = new CornerRadius(5), Background = Brushes.Black, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center } : null,
            };
            ToolTip.SetTip(dot, name);
            var n = name;
            dot.PointerReleased += (_, _) => { Settings.Current.Accent = n; Save(); ShowPage("look"); };
            sw.Children.Add(dot);
        }
        p.Children.Add(Card(Row("Warna", "Dipakai hemat, untuk ubin dan tombol yang menyala. Pilihan pertama mengikuti warna aksen Windows.", sw)));

        p.Children.Add(Section("Jam"));
        p.Children.Add(Card(
            ToggleRow("Tampilkan tanggal", "Hari dan tanggal di bawah jam.", () => Settings.Current.ShowDate, v => Settings.Current.ShowDate = v),
            ToggleRow("Tampilkan detik", "Jam di bar ikut menunjukkan detik.", () => Settings.Current.ShowSeconds, v => Settings.Current.ShowSeconds = v)));
    }

    private void BuildTrayList(StackPanel p)
    {
        var src = Source;
        if (src == null || !src.TrayAvailable || !Settings.Current.TrayIcons) return;
        p.Children.Add(Section("Ikon tray"));
        var icons = new List<TrayIcon>();
        var seen = new HashSet<string>();
        foreach (var t in src.Tray)
            if (seen.Add(t.ExeName)) icons.Add(t);
        if (icons.Count == 0)
        {
            p.Children.Add(Card(Row("Belum ada ikon", "Ikon dari aplikasi seperti Discord atau OneDrive muncul di sini setelah aplikasinya berjalan.", new Border())));
            return;
        }
        var rows = new List<Control>();
        foreach (var t in icons)
        {
            var key = t.ExeName;
            var img = new Image { Width = 20, Height = 20, Source = t.Icon, Margin = new Thickness(0, 0, 12, 0), VerticalAlignment = VerticalAlignment.Center };
            RenderOptions.SetBitmapInterpolationMode(img, Avalonia.Media.Imaging.BitmapInterpolationMode.HighQuality);
            var ts = new ToggleSwitch { IsChecked = BarView.ShownOnBar(src, t), OnContent = "Di bar", OffContent = "Tersembunyi" };
            ts.IsCheckedChanged += (_, _) =>
            {
                Settings.Current.TrayShow[key] = ts.IsChecked == true;
                Save();
            };
            var g = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto") };
            g.Children.Add(img);
            var name = new TextBlock { Text = t.Title, FontSize = 14, FontWeight = FontWeight.SemiBold, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis };
            Grid.SetColumn(name, 1); g.Children.Add(name);
            ts.VerticalAlignment = VerticalAlignment.Center;
            Grid.SetColumn(ts, 2); g.Children.Add(ts);
            rows.Add(g);
        }
        p.Children.Add(Card(rows.ToArray()));
        p.Children.Add(new TextBlock { Text = "Ikon yang tersembunyi tetap bisa dibuka dari tombol panah di samping jam.", Classes = { "muted" }, Margin = new Thickness(4, 8, 0, 0), TextWrapping = TextWrapping.Wrap });
    }

    private void BuildBehavior(StackPanel p)
    {
        Header(p, "Perilaku", "Cara Byte Bar bekerja bersama Windows.");
        p.Children.Add(Section("Bar"));
        p.Children.Add(Card(
            ToggleRow("Sembunyi otomatis", "Bar turun saat tidak dipakai. Arahkan kursor ke tepi bawah layar untuk memunculkannya.",
                () => Settings.Current.AutoHide, v => Settings.Current.AutoHide = v),
            ToggleRow("Tampil di semua monitor", "Setiap layar mendapat bar sendiri.",
                () => Settings.Current.AllMonitors, v => Settings.Current.AllMonitors = v),
            ToggleRow("Hanya jendela di layar ini", "Bar di tiap layar hanya menampilkan jendela yang ada di layar itu.",
                () => Settings.Current.OnlyThisMonitor, v => Settings.Current.OnlyThisMonitor = v),
            ToggleRow("Sembunyikan taskbar Windows", "Taskbar bawaan kembali otomatis saat Byte Bar ditutup.",
                () => Settings.Current.HideWindowsTaskbar, v => Settings.Current.HideWindowsTaskbar = v),
            ToggleRow("Ikon tray aplikasi lain", "Ikon Discord, OneDrive, antivirus, dan lainnya tampil langsung di Byte Bar, dekat jam.",
                () => Settings.Current.TrayIcons, v => Settings.Current.TrayIcons = v),
            ToggleRow("Panah taskbar Windows", "Kalau ikon tray dimatikan, tombol panah di samping jam memunculkan taskbar Windows sebentar.",
                () => Settings.Current.TrayButton, v => Settings.Current.TrayButton = v)));

        p.Children.Add(Section("Aplikasi"));
        p.Children.Add(Card(
            ToggleRow("Lagu di bar", "Lagu yang sedang diputar tampil di bar. Arahkan kursor ke situ untuk jeda atau ganti lagu.",
                () => Settings.Current.MediaPill, v => Settings.Current.MediaPill = v),
            ToggleRow("Saku", "Seret file ke bagian kosong bar untuk menitipkannya. Ambil lagi dengan menyeretnya keluar dari Saku.",
                () => Settings.Current.ShelfOn, v => Settings.Current.ShelfOn = v),
            ToggleRow("Pratinjau langsung", "Saat kursor diam di atas ikon, isi jendela ikut tampil.",
                () => Settings.Current.LivePreview, v => Settings.Current.LivePreview = v),
            ToggleRow("Ubah volume dengan roda mouse", "Putar roda mouse di atas ikon status.",
                () => Settings.Current.WheelVolume, v => Settings.Current.WheelVolume = v)));

        p.Children.Add(Section("Gerak dan sistem"));
        p.Children.Add(Card(
            ChoiceRow("Gaya gerak", "Seberapa cepat ikon dan panel bergerak.",
                new[] { ("Lembut", "Lembut"), ("Normal", "Normal"), ("Cepat", "Cepat") },
                () => Settings.Current.Motion, v => Settings.Current.Motion = v),
            ToggleRow("Mulai bersama Windows", "Byte Bar langsung aktif setiap kali komputer menyala.",
                () => StartupManager.IsEnabled, v => StartupManager.Set(v), StartupManager.Supported)));
    }

    private bool _resetArmed;

    private void BuildAbout(StackPanel p)
    {
        var top = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 16, Margin = new Thickness(0, 4, 0, 4) };
        top.Children.Add(new Image { Source = new Avalonia.Media.Imaging.Bitmap(Avalonia.Platform.AssetLoader.Open(new Uri("avares://ByteBar/Assets/icon.png"))), Width = 64, Height = 64 });
        var t = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Spacing = 3 };
        t.Children.Add(new TextBlock { Text = "Byte Bar", FontSize = 26, FontWeight = FontWeight.Bold });
        t.Children.Add(new TextBlock { Text = "Versi " + Version + " untuk Windows 10 dan 11", Classes = { "muted" }, FontSize = 13 });
        top.Children.Add(t);
        p.Children.Add(top);

        p.Children.Add(Section("Pintasan"));
        p.Children.Add(Card(
            Row("Buka Start", "Bisa dipakai dari aplikasi apa pun.", Key("Ctrl + Alt + Spasi")),
            Row("Buka jendela baru", "Klik tengah, atau tahan Shift lalu klik ikon aplikasi.", Key("Shift + klik")),
            Row("Buka file di aplikasi", "Seret file ke ikon aplikasi lalu lepas. Tahan sebentar untuk memunculkan jendelanya.", Key("Seret")),
            Row("Sematkan aplikasi", "Seret file .exe atau pintasan ke bagian kosong bar.", Key("Seret")),
            Row("Titip file di Saku", "Seret file lain ke bagian kosong bar atau ke ikon Saku.", Key("Seret")),
            Row("Jeda atau ganti lagu", "Arahkan kursor ke lagu di bar, lalu klik tombol putar, sebelumnya, atau berikutnya.", Key("Arahkan kursor")),
            Row("Mulai fokus", "Klik kanan jam, atau buka kalender lalu pilih lama fokus.", Key("Klik kanan jam")),
            Row("Ubah volume", "Putar roda mouse di atas ikon status.", Key("Roda mouse")),
            Row("Pilih hasil pencarian", "Di Start, pindah dengan panah lalu tekan Enter.", Key("↑ ↓ Enter"))));

        p.Children.Add(Section("Taskbar Windows"));
        p.Children.Add(Card(
            Row("Kalau taskbar Windows tidak muncul lagi", "Jalankan Byte Bar sekali lalu keluar lewat klik kanan > Keluar. Atau buka Pengaturan Windows > Personalisasi > Taskbar dan matikan sembunyi otomatis.",
                Ghost("Buka", () => Launch("ms-settings:taskbar")))));

        p.Children.Add(Section("Data"));
        var reset = new Button { Content = "Kembalikan" };
        reset.Classes.Add("ghost");
        reset.Click += (_, _) =>
        {
            if (!_resetArmed) { _resetArmed = true; reset.Content = "Klik lagi untuk yakin"; return; }
            _resetArmed = false;
            Settings.Reset();
            Settings.Save();
            reset.Content = "Sudah dikembalikan";
        };
        p.Children.Add(Card(
            Row("Pengaturan dan catatan", "Tersimpan di folder ByteBar di AppData milikmu.", Ghost("Buka folder", OpenDataFolder)),
            Row("Kembalikan pengaturan awal", "Semua pilihan kembali seperti semula. Aplikasi yang disematkan tetap ada.", reset)));
    }

    // ================= Bagian kecil =================

    private static Button Ghost(string text, Action click)
    {
        var b = new Button { Content = text };
        b.Classes.Add("ghost");
        b.Click += (_, _) => click();
        return b;
    }

    private static void Launch(string uri)
    {
        try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(uri) { UseShellExecute = true }); } catch { }
    }

    private static void Header(StackPanel p, string title, string sub)
    {
        p.Children.Add(new TextBlock { Text = title, Classes = { "h1" } });
        p.Children.Add(new TextBlock { Text = sub, Classes = { "muted" }, FontSize = 13.5, Margin = new Thickness(0, 4, 0, 0) });
    }

    private static TextBlock Section(string text) => new() { Text = text, Classes = { "section" } };

    private static Border Card(params Control[] rows)
    {
        var s = new StackPanel();
        for (int i = 0; i < rows.Length; i++)
        {
            if (i > 0) s.Children.Add(new Border { Height = 1, Background = new SolidColorBrush(Color.FromArgb(18, 255, 255, 255)), Margin = new Thickness(0, 12) });
            s.Children.Add(rows[i]);
        }
        var b = new Border { Child = s };
        b.Classes.Add("card");
        return b;
    }

    private static Control Row(string title, string desc, Control right)
    {
        var g = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
        var t = new StackPanel { Spacing = 3, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 16, 0) };
        t.Children.Add(new TextBlock { Text = title, FontSize = 14, FontWeight = FontWeight.SemiBold });
        t.Children.Add(new TextBlock { Text = desc, Classes = { "muted" } });
        g.Children.Add(t);
        right.VerticalAlignment = VerticalAlignment.Center;
        Grid.SetColumn(right, 1);
        g.Children.Add(right);
        return g;
    }

    private static Control ToggleRow(string title, string desc, Func<bool> get, Action<bool> set, bool enabled = true)
    {
        var ts = new ToggleSwitch { IsChecked = get(), IsEnabled = enabled };
        ts.IsCheckedChanged += (_, _) =>
        {
            set(ts.IsChecked == true);
            Save();
        };
        return Row(title, desc, ts);
    }

    private static Control ChoiceRow(string title, string desc, (string key, string label)[] items, Func<string> get, Action<string> set)
    {
        var group = "g" + Guid.NewGuid().ToString("N");
        var sp = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 2 };
        foreach (var (key, label) in items)
        {
            var tb = new TextBlock { Text = label, HorizontalAlignment = HorizontalAlignment.Center };
            var rb = new RadioButton { Content = tb, GroupName = group, IsChecked = get() == key };
            tb[!TextBlock.ForegroundProperty] = rb[!ForegroundProperty];
            tb[!TextBlock.FontSizeProperty] = rb[!FontSizeProperty];
            rb.Classes.Add("seg");
            var k = key;
            rb.IsCheckedChanged += (_, _) =>
            {
                if (rb.IsChecked != true || get() == k) return;
                set(k);
                Save();
            };
            sp.Children.Add(rb);
        }
        var box = new Border { Background = new SolidColorBrush(Color.Parse("#111115")), CornerRadius = new CornerRadius(9), Padding = new Thickness(3), Child = sp };
        return Row(title, desc, box);
    }

    private static Control Key(string text) => new Border
    {
        Background = new SolidColorBrush(Color.Parse("#2A2A33")),
        BorderBrush = new SolidColorBrush(Color.FromArgb(40, 255, 255, 255)),
        BorderThickness = new Thickness(0, 0, 0, 2),
        CornerRadius = new CornerRadius(7),
        Padding = new Thickness(10, 5),
        Child = new TextBlock { Text = text, FontSize = 12.5, FontWeight = FontWeight.SemiBold },
    };

    private static void AddTip(Grid g, int row, int col, string glyph, string title, string desc)
    {
        var s = new StackPanel { Spacing = 6 };
        var iconBox = new Border
        {
            Width = 34, Height = 34, CornerRadius = new CornerRadius(10),
            Background = new SolidColorBrush(Tone.Graphite), HorizontalAlignment = HorizontalAlignment.Left,
            BorderBrush = new SolidColorBrush(Tone.Hair(0.08)), BorderThickness = new Thickness(1),
            Child = new GlyphIcon(glyph, 18, Tone.Bone),
            Margin = new Thickness(0, 0, 0, 4),
        };
        s.Children.Add(iconBox);
        s.Children.Add(new TextBlock { Text = title, FontSize = 14, FontWeight = FontWeight.SemiBold });
        s.Children.Add(new TextBlock { Text = desc, Classes = { "muted" } });
        var b = new Border { Child = s };
        b.Classes.Add("card");
        b.Padding = new Thickness(16);
        Grid.SetColumn(b, col);
        Grid.SetRow(b, row);
        g.Children.Add(b);
    }

    /// <summary>Gambar bar kecil sebagai hiasan di halaman sambutan.</summary>
    private static Control MiniBar()
    {
        var pill = new Border
        {
            Background = new SolidColorBrush(Color.FromArgb(0xF7, 0, 0, 0)), CornerRadius = new CornerRadius(22), Height = 44,
            HorizontalAlignment = HorizontalAlignment.Left, Padding = new Thickness(8, 0, 6, 0),
            BorderBrush = new SolidColorBrush(Tone.Hair(0.13)), BorderThickness = new Thickness(1),
            BoxShadow = new BoxShadows(new BoxShadow { OffsetY = 8, Blur = 24, Spread = -6, Color = Color.FromArgb(150, 0, 0, 0) }),
        };
        var sp = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 4, VerticalAlignment = VerticalAlignment.Center };
        // Lambang Start: layar putih tulang dengan pulau hitam.
        var mark = new Border
        {
            Width = 20, Height = 20, CornerRadius = new CornerRadius(6), Background = new SolidColorBrush(Tone.Bone), Margin = new Thickness(6, 0, 8, 0),
            Child = new Border { Width = 10, Height = 4.5, CornerRadius = new CornerRadius(2.25), Background = Brushes.Black, VerticalAlignment = VerticalAlignment.Top, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 4, 0, 0) },
        };
        sp.Children.Add(mark);
        var apps = new[] { ("File Explorer", false), ("Google Chrome", false), ("Visual Studio Code", true), ("Spotify", false) };
        foreach (var (name, act) in apps)
        {
            var icon = new Image { Source = IconTile.Make(name, 56), Width = 24, Height = 24 };
            if (!act) { sp.Children.Add(new Border { Width = 34, Child = icon }); continue; }
            var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 7 };
            row.Children.Add(icon);
            row.Children.Add(new TextBlock { Text = "Visual Studio Code", FontSize = 12, FontWeight = FontWeight.Medium, Foreground = new SolidColorBrush(Tone.Bone), VerticalAlignment = VerticalAlignment.Center });
            sp.Children.Add(new Border
            {
                Background = new SolidColorBrush(Tone.Graphite), CornerRadius = new CornerRadius(16), Height = 32, Padding = new Thickness(5, 0, 12, 0),
                BorderBrush = new SolidColorBrush(Tone.Hair(0.07)), BorderThickness = new Thickness(1), Child = row,
            });
        }
        sp.Children.Add(new Border { Width = 1, Height = 18, Background = new SolidColorBrush(Tone.Hair(0.12)), Margin = new Thickness(8, 0) });
        sp.Children.Add(new TextBlock { Text = "09.41", FontSize = 12.5, FontWeight = FontWeight.SemiBold, Foreground = new SolidColorBrush(Tone.Bone), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(2, 0, 10, 0) });
        pill.Child = sp;
        return pill;
    }

    private static void OpenDataFolder()
    {
        try
        {
            var dir = Settings.Folder;
            System.IO.Directory.CreateDirectory(dir);
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
            {
                FileName = OperatingSystem.IsWindows() ? "explorer.exe" : "xdg-open",
                Arguments = "\"" + dir + "\"",
                UseShellExecute = false,
            });
        }
        catch { }
    }

    /// <summary>Bilah judul gelap di Windows 10 dan 11, supaya serasi dengan isi jendela.</summary>
    private void DarkTitleBar()
    {
#if WINDOWS
        try
        {
            var h = TryGetPlatformHandle()?.Handle ?? IntPtr.Zero;
            if (h == IntPtr.Zero) return;
            int on = 1;
            if (Services.Native.DwmSetWindowAttribute(h, 20, ref on, sizeof(int)) != 0)
                Services.Native.DwmSetWindowAttribute(h, 19, ref on, sizeof(int));
        }
        catch { }
#endif
    }
}
