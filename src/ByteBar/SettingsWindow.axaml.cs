using System;
using System.Linq;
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
    public const string Version = "3.2.0";

    /// <summary>Sumber sistem, untuk daftar ikon tray di halaman Tampilan.</summary>
    public static ByteBar.Services.ISystemSource? Source { get; set; }

    /// <summary>Buka panel Start dari halaman sambutan.</summary>
    public Action? OnTryStart { get; set; }

    /// <summary>Buka ulang Byte Bar, lalu buka Pengaturan di halaman ini.</summary>
    public Action<string>? Restart { get; set; }

    private readonly Dictionary<string, RadioButton> _nav = new();

    private static (string key, string label, string icon)[] Pages => new[]
    {
        ("home", L.T("Beranda", "Home"), "M12,2.5 L14.2,9.8 L21.5,12 L14.2,14.2 L12,21.5 L9.8,14.2 L2.5,12 L9.8,9.8 Z"),
        ("look", L.T("Tampilan", "Appearance"), "F0 M4,3 H20 A2,2 0 0 1 22,5 V17 A2,2 0 0 1 20,19 H4 A2,2 0 0 1 2,17 V5 A2,2 0 0 1 4,3 Z M6,13 H18 A1.5,1.5 0 0 1 18,16 H6 A1.5,1.5 0 0 1 6,13 Z"),
        ("widgets", L.T("Widget", "Widgets"), "M3,3 H10.5 V10.5 H3 Z M13.5,3 H21 V10.5 H13.5 Z M3,13.5 H10.5 V21 H3 Z M13.5,13.5 H21 V21 H13.5 Z"),
        ("behavior", L.T("Perilaku", "Behavior"), "M3,5.5 H21 V7.5 H3 Z M3,11 H21 V13 H3 Z M3,16.5 H21 V18.5 H3 Z M8,3.5 A3,3 0 1 1 8,9.5 A3,3 0 1 1 8,3.5 Z M16,9 A3,3 0 1 1 16,15 A3,3 0 1 1 16,9 Z M10,14.5 A3,3 0 1 1 10,20.5 A3,3 0 1 1 10,14.5 Z"),
        ("about", L.T("Tentang", "About"), "F0 M12,2 A10,10 0 1 1 11.99,2 Z M11,10.5 H13 V17 H11 Z M11,6.5 H13 V8.5 H11 Z"),
    };

    public SettingsWindow() : this("home") { }

    public SettingsWindow(string page)
    {
        AvaloniaXamlLoader.Load(this);
        this.FindControl<TextBlock>("SideVersion")!.Text = L.T("Versi ", "Version ") + Version;
        this.FindControl<TextBlock>("SideHint")!.Text = Services.Hotkey.Current + L.T(" membuka Start", " opens Start");
        Title = L.T("Pengaturan Byte Bar", "Byte Bar settings");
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

    private string _page = "home";

    private void ShowPage(string key)
    {
        _page = key;
        var p = this.FindControl<StackPanel>("Page")!;
        p.Children.Clear();
        switch (key)
        {
            case "look": BuildLook(p); break;
            case "behavior": BuildBehavior(p); break;
            case "widgets": BuildWidgets(p); break;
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
            Text = L.T("Taskbar hitam yang tenang untuk Windows. Aplikasi, lagu yang sedang diputar, kalender, dan ikon tray ada di satu bar. Saku menyimpan file yang sedang kamu pindahkan, Fokus menghitung mundur waktu kerjamu, dan Start bisa memasang pengingat.", "A calm black taskbar for Windows. Your apps, the song that's playing, a calendar and tray icons share one bar. The Shelf holds files while you move them, Focus counts down your work time, and Start can set reminders."),
            FontSize = 13.5, Foreground = new SolidColorBrush(Tone.Ash), TextWrapping = TextWrapping.Wrap, MaxWidth = 520, HorizontalAlignment = HorizontalAlignment.Left, LineHeight = 20,
        });
        var btns = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10, Margin = new Thickness(0, 18, 0, 0) };
        var setup = new Button { Content = L.T("Atur tampilan", "Customize") };
        setup.Classes.Add("primary");
        setup.Click += (_, _) => Go("look");
        var tryIt = new Button { Content = L.T("Buka Start", "Open Start") };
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

        p.Children.Add(Section(L.T("Cara memakai", "How to use it")));
        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("*,10,*,10,*"), RowDefinitions = new RowDefinitions("Auto,10,Auto,10,Auto") };
        AddTip(grid, 0, 0, "mouse", L.T("Diam di atas ikon", "Hover an icon"), L.T("Lihat isi jendela yang terbuka dan pilih yang mau dibuka.", "See what's in each open window and pick one."));
        AddTip(grid, 0, 2, "drag", L.T("Seret ikon", "Drag icons"), L.T("Atur urutan aplikasi yang disematkan sesukamu.", "Put your pinned apps in any order."));
        AddTip(grid, 0, 4, "keyboard", Services.Hotkey.Current, L.T("Buka Start lalu langsung ketik nama aplikasi atau hitungan.", "Open Start and type an app name or a sum."));
        AddTip(grid, 2, 0, "bell", L.T("Ketik di Start", "Type in Start"), L.T("Coba \"ingatkan 10 menit lagi angkat jemuran\" atau \"5 km ke mil\". Ketik ? untuk contoh lainnya.", "Try \"remind me in 10 min to call mom\" or \"5 km to mi\". Type ? for more."));
        AddTip(grid, 2, 2, "sliders", L.T("Klik ikon status", "Click the status icons"), L.T("Wi-Fi, volume, kecerahan, mode gelap, dan tangkap layar.", "Wi-Fi, volume, brightness, dark mode and screenshots."));
        AddTip(grid, 2, 4, "pin", L.T("Klik kanan", "Right-click"), L.T("Sematkan atau lepas aplikasi, tutup jendela, dan menu lainnya.", "Pin or unpin apps, close windows and more."));
        AddTip(grid, 4, 0, "tray", L.T("Seret file ke bar", "Drop files on the bar"), L.T("File dititipkan di Saku, lalu bisa diseret keluar ke folder atau chat.", "They wait on the Shelf until you drag them to a folder or chat."));
        AddTip(grid, 4, 2, "timer", L.T("Klik kanan jam", "Right-click the clock"), L.T("Mulai fokus 15, 25, atau 50 menit. Bar menghitung mundur di bawah.", "Start a 15, 25 or 50 minute focus. The bar counts it down."));
        AddTip(grid, 4, 4, "chevron-up", L.T("Ikon tray", "Tray icons"), L.T("Ikon aplikasi latar ada di bar. Yang jarang dipakai masuk ke panah.", "Background apps sit on the bar. The ones you rarely use go under the arrow."));
        p.Children.Add(grid);

        p.Children.Add(Section(L.T("Mulai cepat", "Quick start")));
        p.Children.Add(Card(
            LanguageRow(),
            ToggleRow(L.T("Mulai bersama Windows", "Start with Windows"), L.T("Byte Bar langsung aktif setiap kali komputer menyala.", "Byte Bar is ready every time your PC turns on."),
                () => StartupManager.IsEnabled, v => StartupManager.Set(v), StartupManager.Supported),
            ToggleRow(L.T("Sembunyikan taskbar Windows", "Hide the Windows taskbar"), L.T("Taskbar bawaan disembunyikan selama Byte Bar berjalan, dan kembali saat Byte Bar ditutup.", "The built-in taskbar hides while Byte Bar runs and comes back when you close it."),
                () => Settings.Current.HideWindowsTaskbar, v => Settings.Current.HideWindowsTaskbar = v)));
    }

    private void BuildWidgets(StackPanel p)
    {
        Header(p, L.T("Widget desktop", "Desktop widgets"), L.T("Kartu kecil yang duduk di desktop, di bawah jendela lain. Seret untuk memindahkan, Ctrl + roda tetikus untuk mengubah ukuran, klik kanan untuk pilihan lain.", "Small cards that sit on the desktop, behind your windows. Drag to move, Ctrl + mouse wheel to resize, right-click for more."));
        var desc = new Dictionary<string, (string id, string en)>
        {
            ["jam"] = ("Jam besar dengan tanggal, hari libur, dan pengingat berikutnya hari ini.", "A large clock with the date, holidays and today's next reminder."),
            ["kalender"] = ("Bulan ini, hari ini ditandai, hari Minggu dan libur merah.", "This month, with today marked and Sundays and holidays in red."),
            ["cuaca"] = ("Suhu dan keadaan cuaca sekarang, dengan suhu tertinggi dan terendah hari ini.", "Current temperature and conditions, with today's high and low."),
            ["sistem"] = ("Prosesor, memori, GPU, dan disk, dengan garis riwayat prosesor satu menit.", "CPU, memory, GPU and disk, with a one-minute CPU history line."),
            ["jaringan"] = ("Kecepatan unduh dan unggah sekarang dan satu menit terakhir.", "Current download and upload speed and the last minute."),
            ["koneksi"] = ("Jaringan yang tersambung, status internet, dan sakelar Bluetooth.", "The network you're on, internet status, and a Bluetooth switch."),
            ["baterai"] = ("Isi baterai, sedang diisi atau tidak, dan perkiraan sisa waktunya.", "Battery level, whether it's charging, and the estimated time left."),
            ["penyimpanan"] = ("Sisa ruang setiap disk.", "Free space on each drive."),
            ["lagu"] = ("Lagu yang sedang diputar dengan sampul dan tombol putar.", "The song that's playing, with cover art and playback buttons."),
            ["volume"] = ("Geser untuk mengatur volume, klik ikon untuk membisukan.", "Drag to set the volume, click the icon to mute."),
            ["nyala"] = ("Sudah berapa lama komputer menyala.", "How long the computer has been on."),
            ["catatan"] = ("Catatanmu dari Start dan kalender. Centang untuk menyelesaikan, tulis yang baru lewat Start.", "Your notes from Start and the calendar. Tick to finish, write new ones through Start."),
            ["pengingat"] = ("Empat pengingat berikutnya, dan tombol untuk memasang yang baru lewat Start.", "Your next four reminders, and a button to set a new one through Start."),
            ["fokus"] = ("Mulai fokus 15, 25, atau 50 menit, tambah 5 menit, atau berhenti.", "Start 15, 25 or 50 minutes of focus, add 5 minutes, or stop."),
            ["hitung"] = ("Hitung mundur 1, 5, 10, atau 25 menit. Saat habis, Byte Bar memberi tahu seperti pengingat.", "A 1, 5, 10 or 25 minute countdown. When it ends, Byte Bar tells you like a reminder."),
            ["stopwatch"] = ("Stopwatch dengan putaran.", "A stopwatch with laps."),
            ["pintasan"] = ("Aplikasi yang kamu sematkan, satu klik untuk membuka.", "The apps you pinned, one click to open."),
        };
        p.Children.Add(Section(L.T("Tampilkan di desktop", "Show on the desktop")));
        var rows = DeskWidgets.Kinds.Select(k => ToggleRow(DeskWidgets.Label(k), desc.TryGetValue(k.Key, out var d) ? L.T(d.id, d.en) : "",
            () => DeskWidgets.Has(k.Key), v => { if (v != DeskWidgets.Has(k.Key)) DeskWidgets.Toggle(k.Key); })).ToArray();
        p.Children.Add(Card(rows));
        var tidy = new Button { Content = L.T("Rapikan letak widget", "Tidy up widget positions"), Margin = new Thickness(0, 14, 0, 0) };
        tidy.Classes.Add("ghost");
        tidy.Click += (_, _) => DeskWidgets.Tidy();
        p.Children.Add(tidy);
    }

    private void BuildLook(StackPanel p)
    {
        Header(p, L.T("Tampilan", "Appearance"), L.T("Pilih gaya bar yang paling kamu suka. Perubahan langsung terlihat.", "Pick the bar style you like. Changes show right away."));
        BuildThemes(p);
        p.Children.Add(Section(L.T("Bahasa", "Language")));
        p.Children.Add(Card(
            LanguageRow()));

        p.Children.Add(Section(L.T("Bar", "Bar")));
        p.Children.Add(Card(
            ChoiceRow(L.T("Gaya", "Style"), L.T("Mengambang: pil di tengah dengan jarak dari tepi. Penuh: selebar layar.", "Floating: a centered pill with space around it. Full: as wide as the screen."),
                new[] { ("Mengambang", L.T("Mengambang", "Floating")), ("Penuh", L.T("Penuh", "Full")) },
                () => Settings.Current.Style, v => Settings.Current.Style = v),
            ChoiceRow(L.T("Posisi", "Position"), L.T("Tepi layar tempat bar duduk. Panel dan pratinjau ikut terbuka ke arah tengah layar.", "The screen edge the bar sits on. Panels and previews open toward the middle of the screen."),
                new[] { ("Bawah", L.T("Bawah", "Bottom")), ("Atas", L.T("Atas", "Top")), ("Kiri", L.T("Kiri", "Left")), ("Kanan", L.T("Kanan", "Right")) },
                () => Settings.Current.Edge, v => Settings.Current.Edge = v),
            ChoiceRow(L.T("Sudut", "Corners"), L.T("Bentuk sudut bar mengambang dan widget desktop.", "The corner shape of the floating bar and desktop widgets."),
                new[] { ("Bulat", L.T("Bulat", "Round")), ("Sedang", L.T("Sedang", "Soft")), ("Kotak", L.T("Kotak", "Square")) },
                () => Settings.Current.Corners, v => Settings.Current.Corners = v),
            ChoiceRow(L.T("Letak ikon", "Icon position"), L.T("Berlaku untuk gaya Penuh.", "For the Full style."),
                new[] { ("Tengah", L.T("Tengah", "Center")), ("Kiri", L.T("Kiri", "Left")) },
                () => Settings.Current.Align, v => Settings.Current.Align = v),
            ChoiceRow(L.T("Ukuran", "Size"), L.T("Tinggi bar dan besar ikon aplikasi.", "Bar height and app icon size."),
                new[] { ("Kecil", L.T("Kecil", "Small")), ("Normal", "Normal"), ("Besar", L.T("Besar", "Large")) },
                () => Settings.Current.IconSize, v => Settings.Current.IconSize = v),
            ChoiceRow(L.T("Perbesar ikon", "Magnify icons"), L.T("Ikon aplikasi membesar di bawah kursor seperti dock, lalu kembali saat kursor pergi.", "App icons grow under the pointer like a dock, then settle when it leaves."),
                new[] { ("0", L.T("Mati", "Off")), ("1", L.T("Kecil", "Small")), ("2", L.T("Sedang", "Medium")), ("3", L.T("Besar", "Large")) },
                () => Settings.Current.Magnify.ToString(), v => Settings.Current.Magnify = int.Parse(v)),
            ChoiceRow(L.T("Kepekatan", "Opacity"), L.T("Seberapa pekat latar bar. Makin rendah, desktop makin terlihat di baliknya.", "How solid the bar background is. Lower lets more of the desktop show through."),
                new[] { ("100", "100%"), ("85", "85%"), ("70", "70%"), ("55", "55%") },
                () => Settings.Current.BarOpacity.ToString(), v => Settings.Current.BarOpacity = int.Parse(v)),
            ToggleRow(L.T("Nama aplikasi aktif", "Active app name"), L.T("Aplikasi yang sedang dipakai ditandai pelat dengan namanya, dan pelat itu meluncur saat kamu pindah aplikasi.", "The app you're using gets a plate with its name, and the plate slides when you switch apps."),
                () => Settings.Current.ActiveLabel, v => Settings.Current.ActiveLabel = v),
            ToggleRow(L.T("Efek kaca", "Glass effect"), L.T("Latar bar gaya Penuh jadi bening dan sedikit buram.", "The Full bar turns clear and slightly blurred."),
                () => Settings.Current.Glass, v => Settings.Current.Glass = v)));

        BuildTrayList(p);

        p.Children.Add(Section(L.T("Warna aksen", "Accent color")));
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
            ToolTip.SetTip(dot, Tone.AccentLabel(name));
            var n = name;
            dot.PointerReleased += (_, _) => { Settings.Current.Accent = n; Save(); ShowPage("look"); };
            sw.Children.Add(dot);
        }
        p.Children.Add(Card(Row(L.T("Warna", "Color"), L.T("Dipakai hemat, untuk ubin dan tombol yang menyala. Pilihan pertama mengikuti warna aksen Windows.", "Used sparingly, for tiles and buttons that are on. The first one follows your Windows accent color."), sw)));

        var tints = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10 };
        foreach (var (hex, id, en) in Tone.Tints)
        {
            var c = hex.Length == 0 ? Colors.Black : Color.Parse(hex);
            bool on = string.Equals(Settings.Current.BarTint, hex, StringComparison.OrdinalIgnoreCase);
            var dot = new Border
            {
                Width = 30, Height = 30, CornerRadius = new CornerRadius(15), Background = new SolidColorBrush(c),
                BorderBrush = new SolidColorBrush(on ? Tone.Bone : Tone.Hair(0.25)), BorderThickness = new Thickness(on ? 2.5 : 1), Cursor = new Avalonia.Input.Cursor(Avalonia.Input.StandardCursorType.Hand),
            };
            ToolTip.SetTip(dot, L.T(id, en));
            var h = hex;
            dot.PointerReleased += (_, _) => { Settings.Current.BarTint = h; Save(); ShowPage("look"); };
            tints.Children.Add(dot);
        }
        p.Children.Add(Card(Row(L.T("Warna dasar", "Base color"), L.T("Warna latar bar dan widget. Semuanya gelap supaya tulisan tetap mudah dibaca.", "The background of the bar and widgets. All of them are dark so text stays easy to read."), tints)));

        p.Children.Add(Section(L.T("Jam", "Clock")));
        p.Children.Add(Card(
            ToggleRow(L.T("Tampilkan tanggal", "Show date"), L.T("Hari dan tanggal di bawah jam.", "Day and date under the time."), () => Settings.Current.ShowDate, v => Settings.Current.ShowDate = v),
            ToggleRow(L.T("Tampilkan detik", "Show seconds"), L.T("Jam di bar ikut menunjukkan detik.", "The clock on the bar shows seconds too."), () => Settings.Current.ShowSeconds, v => Settings.Current.ShowSeconds = v)));

        BuildProfiles(p);
    }

    // ---------- Tema ----------

    private void BuildThemes(StackPanel p)
    {
        p.Children.Add(Section(L.T("Tema", "Themes")));
        var wrap = new WrapPanel { Orientation = Orientation.Horizontal };
        foreach (var t in Services.Themes.Presets)
        {
            var tile = ThemeTile(t, Services.Themes.IsCurrent(t));
            var theme = t;
            tile.PointerReleased += (_, e) =>
            {
                if (e.InitialPressMouseButton != Avalonia.Input.MouseButton.Left) return;
                Services.Themes.Apply(theme);
                ShowPage("look");
                Toast(L.T("Tema " + theme.Name + " dipakai.", theme.Name + " theme applied."));
            };
            wrap.Children.Add(tile);
        }
        var box = new Border { Background = new SolidColorBrush(Color.Parse("#0C0C0F")), CornerRadius = new CornerRadius(14), Padding = new Thickness(10), Child = wrap };
        p.Children.Add(box);
        var btns = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10, Margin = new Thickness(0, 10, 0, 0) };
        var save = new Button { Content = L.T("Simpan tema ke file", "Save theme to a file") };
        save.Classes.Add("ghost");
        save.Click += async (_, _) => await ExportThemeAsync();
        var load = new Button { Content = L.T("Pakai tema dari file", "Use a theme file") };
        load.Classes.Add("ghost");
        load.Click += async (_, _) => await ImportThemeAsync();
        btns.Children.Add(save);
        btns.Children.Add(load);
        p.Children.Add(btns);
    }

    /// <summary>Kotak kecil berisi gambar bar dalam tema itu, supaya terlihat sebelum dipilih.</summary>
    private static Border ThemeTile(Services.ThemeData t, bool on)
    {
        var tint = string.IsNullOrEmpty(t.BarTint) ? Colors.Black : Color.Parse(t.BarTint);
        var accentHex = Tone.Accents.FirstOrDefault(a => a.name == t.Accent).hex;
        var accent = string.IsNullOrEmpty(accentHex) ? Tone.WindowsAccent : Color.Parse(accentHex);
        bool full = t.Style == "Penuh";
        var icons = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 5, VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = full && t.Align == "Kiri" ? HorizontalAlignment.Left : HorizontalAlignment.Center, Margin = new Thickness(full ? 8 : 0, 0) };
        for (int i = 0; i < 5; i++)
        {
            double sz = t.Magnify > 0 && i == 2 ? 14 : 10;
            icons.Children.Add(new Border
            {
                Width = sz, Height = sz, CornerRadius = new CornerRadius(3), VerticalAlignment = t.Edge == "Atas" ? VerticalAlignment.Top : VerticalAlignment.Bottom,
                Background = new SolidColorBrush(i == 1 ? accent : Tone.Hair(0.55)),
            });
        }
        var bar = new Border
        {
            Height = 20, CornerRadius = new CornerRadius(full ? 0 : 10),
            Background = new SolidColorBrush(Color.FromArgb((byte)Math.Round(255 * Math.Clamp(t.BarOpacity / 100.0, 0.4, 1)), tint.R, tint.G, tint.B)),
            BorderBrush = new SolidColorBrush(Tone.Hair(0.16)), BorderThickness = new Thickness(full ? 0 : 1),
            Margin = full ? new Thickness(0) : new Thickness(14, 0),
            VerticalAlignment = t.Edge == "Atas" ? VerticalAlignment.Top : VerticalAlignment.Bottom,
            Child = icons,
        };
        var screen = new Border
        {
            Height = 56, CornerRadius = new CornerRadius(8), ClipToBounds = true,
            Background = new LinearGradientBrush
            {
                StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative), EndPoint = new RelativePoint(1, 1, RelativeUnit.Relative),
                GradientStops = { new GradientStop(Color.Parse("#4B5A70"), 0), new GradientStop(Color.Parse("#2A2F3A"), 1) },
            },
            Padding = new Thickness(0, full ? 0 : 5),
            Child = bar,
        };
        var name = new TextBlock { Text = t.Name, FontSize = 12, FontWeight = FontWeight.SemiBold, Foreground = new SolidColorBrush(Tone.Bone), Margin = new Thickness(2, 7, 0, 0) };
        var sp = new StackPanel();
        sp.Children.Add(screen);
        sp.Children.Add(name);
        return new Border
        {
            Width = 140, Margin = new Thickness(4), Padding = new Thickness(7), CornerRadius = new CornerRadius(12),
            Background = new SolidColorBrush(on ? Color.Parse("#1B1B20") : Color.Parse("#131317")),
            BorderBrush = new SolidColorBrush(on ? Tone.Accent : Color.FromArgb(0, 0, 0, 0)), BorderThickness = new Thickness(2),
            Cursor = new Avalonia.Input.Cursor(Avalonia.Input.StandardCursorType.Hand), Child = sp,
        };
    }

    private async System.Threading.Tasks.Task ExportThemeAsync()
    {
        try
        {
            string? path = null;
            if (StorageProvider.CanSave)
            {
                var f = await StorageProvider.SaveFilePickerAsync(new Avalonia.Platform.Storage.FilePickerSaveOptions
                {
                    Title = L.T("Simpan tema Byte Bar", "Save Byte Bar theme"),
                    SuggestedFileName = "Byte Bar tema.json", DefaultExtension = "json",
                    FileTypeChoices = new[] { new Avalonia.Platform.Storage.FilePickerFileType("JSON") { Patterns = new[] { "*.json" } } },
                });
                if (f == null) return;
                path = Avalonia.Platform.Storage.StorageProviderExtensions.TryGetLocalPath(f);
            }
            path ??= Services.Themes.ExportFileDefault;
            Services.Themes.Export(path, System.IO.Path.GetFileNameWithoutExtension(path));
            Toast(L.T("Tema disimpan di " + path, "Theme saved to " + path));
        }
        catch (Exception ex) { Services.CrashLog.Write("Menyimpan tema", ex); Toast(L.T("Tema belum bisa disimpan di situ. Coba folder lain.", "Couldn't save the theme there. Try another folder.")); }
    }

    private async System.Threading.Tasks.Task ImportThemeAsync()
    {
        try
        {
            string? path = null;
            if (StorageProvider.CanOpen)
            {
                var fs = await StorageProvider.OpenFilePickerAsync(new Avalonia.Platform.Storage.FilePickerOpenOptions
                {
                    Title = L.T("Pilih tema Byte Bar", "Choose a Byte Bar theme"), AllowMultiple = false,
                    FileTypeFilter = new[] { new Avalonia.Platform.Storage.FilePickerFileType("JSON") { Patterns = new[] { "*.json" } } },
                });
                if (fs.Count == 0) return;
                path = Avalonia.Platform.Storage.StorageProviderExtensions.TryGetLocalPath(fs[0]);
            }
            path ??= Services.Themes.ExportFileDefault;
            if (!Services.Themes.Import(path, out var name)) { Toast(L.T("File itu bukan tema Byte Bar.", "That file isn't a Byte Bar theme.")); return; }
            ShowPage("look");
            Toast(L.T("Tema " + name + " dipakai.", name + " theme applied."));
        }
        catch (Exception ex) { Services.CrashLog.Write("Memakai tema", ex); Toast(L.T("Tema belum bisa dibaca.", "Couldn't read the theme.")); }
    }

    // ---------- Profil ----------

    private void BuildProfiles(StackPanel p)
    {
        p.Children.Add(Section(L.T("Profil", "Profiles")));
        var rows = new List<Control>();
        foreach (var name in Services.Profiles.Names)
        {
            var n = name;
            var right = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6 };
            var use = new Button { Content = L.T("Pakai", "Use") };
            use.Classes.Add("ghost");
            use.Click += (_, _) => { if (Services.Profiles.Apply(n)) { ShowPage("look"); Toast(L.T("Profil " + n + " dipakai.", n + " profile applied.")); } };
            var upd = new Button { Content = L.T("Perbarui", "Update") };
            upd.Classes.Add("ghost");
            upd.Click += (_, _) => { Services.Profiles.Save(n); Toast(L.T("Profil " + n + " diperbarui dengan pilihan sekarang.", n + " profile updated with your current choices.")); };
            var del = new Button { Content = L.T("Hapus", "Delete") };
            del.Classes.Add("ghost");
            del.Click += (_, _) => { Services.Profiles.Delete(n); ShowPage("look"); };
            right.Children.Add(use);
            right.Children.Add(upd);
            right.Children.Add(del);
            rows.Add(Row(n, L.T("Tampilan, widget, aplikasi yang disematkan, dan pilihan lain.", "Look, widgets, pinned apps and other choices."), right));
        }
        var box = new TextBox { Watermark = L.T("Nama profil, misalnya Kerja", "Profile name, for example Work"), Width = 220 };
        var add = new Button { Content = L.T("Simpan", "Save"), Margin = new Thickness(8, 0, 0, 0) };
        add.Classes.Add("primary");
        void SaveNew()
        {
            var n = (box.Text ?? "").Trim();
            if (n.Length == 0) return;
            Services.Profiles.Save(n);
            ShowPage("look");
            Toast(L.T("Profil " + n + " disimpan.", n + " profile saved."));
        }
        add.Click += (_, _) => SaveNew();
        box.KeyDown += (_, e) => { if (e.Key == Avalonia.Input.Key.Enter) SaveNew(); };
        var newRow = new StackPanel { Orientation = Orientation.Horizontal };
        newRow.Children.Add(box);
        newRow.Children.Add(add);
        rows.Add(Row(L.T("Simpan pilihan sekarang", "Save current choices"), L.T("Catatan, pengingat, dan isi Saku tidak ikut, jadi pindah profil tidak menghapus apa pun.", "Notes, reminders and the Shelf stay put, so switching profiles never deletes anything."), newRow));
        p.Children.Add(Card(rows.ToArray()));
    }

    private void BuildTrayList(StackPanel p)
    {
        var src = Source;
        if (src == null || !src.TrayAvailable || !Settings.Current.TrayIcons) return;
        p.Children.Add(Section(L.T("Ikon tray", "Tray icons")));
        var icons = new List<TrayIcon>();
        var seen = new HashSet<string>();
        foreach (var t in src.Tray)
            if (seen.Add(t.ExeName)) icons.Add(t);
        if (icons.Count == 0)
        {
            p.Children.Add(Card(Row(L.T("Belum ada ikon", "No icons yet"), L.T("Ikon dari aplikasi seperti Discord atau OneDrive muncul di sini setelah aplikasinya berjalan.", "Icons from apps like Discord or OneDrive show up here once they're running."), new Border())));
            return;
        }
        var rows = new List<Control>();
        foreach (var t in icons)
        {
            var key = t.ExeName;
            var img = new Image { Width = 20, Height = 20, Source = t.Icon, Margin = new Thickness(0, 0, 12, 0), VerticalAlignment = VerticalAlignment.Center };
            RenderOptions.SetBitmapInterpolationMode(img, Avalonia.Media.Imaging.BitmapInterpolationMode.HighQuality);
            var ts = new ToggleSwitch { IsChecked = BarView.ShownOnBar(src, t), OnContent = L.T("Di bar", "On bar"), OffContent = L.T("Tersembunyi", "Hidden") };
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
        p.Children.Add(new TextBlock { Text = L.T("Ikon yang tersembunyi tetap bisa dibuka dari tombol panah di samping jam.", "Hidden icons are still under the arrow next to the clock."), Classes = { "muted" }, Margin = new Thickness(4, 8, 0, 0), TextWrapping = TextWrapping.Wrap });
    }

    private void BuildBehavior(StackPanel p)
    {
        Header(p, L.T("Perilaku", "Behavior"), L.T("Cara Byte Bar bekerja bersama Windows.", "How Byte Bar works with Windows."));
        p.Children.Add(Section(L.T("Bar", "Bar")));
        p.Children.Add(Card(
            ToggleRow(L.T("Sembunyi otomatis", "Auto-hide"), L.T("Bar turun saat tidak dipakai. Arahkan kursor ke tepi bawah layar untuk memunculkannya.", "The bar slides away when not in use. Move the pointer to the bottom edge to bring it back."),
                () => Settings.Current.AutoHide, v => Settings.Current.AutoHide = v),
            ToggleRow(L.T("Tampil di semua monitor", "Show on all monitors"), L.T("Setiap layar mendapat bar sendiri.", "Every screen gets its own bar."),
                () => Settings.Current.AllMonitors, v => Settings.Current.AllMonitors = v),
            ToggleRow(L.T("Hanya jendela di layar ini", "Only windows on this screen"), L.T("Bar di tiap layar hanya menampilkan jendela yang ada di layar itu.", "Each bar shows only the windows on its own screen."),
                () => Settings.Current.OnlyThisMonitor, v => Settings.Current.OnlyThisMonitor = v),
            ToggleRow(L.T("Sembunyikan taskbar Windows", "Hide the Windows taskbar"), L.T("Taskbar bawaan kembali otomatis saat Byte Bar ditutup.", "The built-in taskbar comes back when Byte Bar closes."),
                () => Settings.Current.HideWindowsTaskbar, v => Settings.Current.HideWindowsTaskbar = v),
            ToggleRow(L.T("Ikon tray aplikasi lain", "Other apps' tray icons"), L.T("Ikon Discord, OneDrive, antivirus, dan lainnya tampil langsung di Byte Bar, dekat jam.", "Discord, OneDrive, antivirus and other icons show right on Byte Bar, next to the clock."),
                () => Settings.Current.TrayIcons, v => Settings.Current.TrayIcons = v),
            ToggleRow(L.T("Panah taskbar Windows", "Windows taskbar arrow"), L.T("Kalau ikon tray dimatikan, tombol panah di samping jam memunculkan taskbar Windows sebentar.", "With tray icons off, the arrow next to the clock shows the Windows taskbar briefly."),
                () => Settings.Current.TrayButton, v => Settings.Current.TrayButton = v)));

        p.Children.Add(Section(L.T("Aplikasi", "Apps")));
        p.Children.Add(Card(
            ToggleRow(L.T("Lagu di bar", "Music on the bar"), L.T("Lagu yang sedang diputar tampil di bar. Arahkan kursor ke situ untuk jeda atau ganti lagu.", "The song that's playing shows on the bar. Hover it to pause or skip."),
                () => Settings.Current.MediaPill, v => Settings.Current.MediaPill = v),
            ToggleRow(L.T("Saku", "Shelf"), L.T("Seret file ke bagian kosong bar untuk menitipkannya. Ambil lagi dengan menyeretnya keluar dari Saku.", "Drop files on an empty part of the bar to keep them. Drag them out of the Shelf when you need them."),
                () => Settings.Current.ShelfOn, v => Settings.Current.ShelfOn = v),
            ToggleRow(L.T("Riwayat salinan di Start", "Copy history in Start"), L.T("Teks yang baru kamu salin tampil di Start untuk ditempel lagi. Hanya disimpan selama Byte Bar berjalan, dan salinan kata sandi dilewati.", "Text you copy shows in Start so you can copy it again. It's kept only while Byte Bar runs, and copied passwords are skipped."),
                () => Settings.Current.ClipHistory, v => Settings.Current.ClipHistory = v),
            ToggleRow(L.T("Pemakaian komputer di Pusat cepat", "System usage in Quick settings"), L.T("Prosesor, memori, dan disk. Klik untuk membuka Pengelola Tugas.", "CPU, memory and disk. Click to open Task Manager."),
                () => Settings.Current.ShowSysMeter, v => Settings.Current.ShowSysMeter = v),
            ToggleRow(L.T("Ingat pencarian di Start", "Remember Start searches"), L.T("Delapan pencarian terakhir tampil di halaman awal Start. Pencarian kata sandi tidak pernah diingat. Mematikannya menghapus daftarnya.", "Your last eight searches show on the Start home page. Password searches are never kept. Turning this off clears the list."),
                () => Settings.Current.RememberSearches, v => { Settings.Current.RememberSearches = v; if (!v) Settings.Current.SearchHistory.Clear(); }),
            ToggleRow(L.T("File terbaru di Start", "Recent files in Start"), L.T("File yang baru kamu buka tampil di Start dan ikut dicari.", "Files you opened recently show in Start and come up in search."),
                () => Settings.Current.ShowRecentFiles, v => Settings.Current.ShowRecentFiles = v),
            ToggleRow(L.T("Peringatan baterai", "Battery alerts"), L.T("Kabar saat baterai tinggal 20% dan 10%, dan saat sudah penuh waktu diisi.", "A heads-up at 20% and 10%, and when it's full while charging."),
                () => Settings.Current.BatteryAlerts, v => Settings.Current.BatteryAlerts = v),
            ToggleRow(L.T("Pratinjau langsung", "Live previews"), L.T("Saat kursor diam di atas ikon, isi jendela ikut tampil.", "Hovering an icon shows what's in its windows."),
                () => Settings.Current.LivePreview, v => Settings.Current.LivePreview = v),
            ToggleRow(L.T("Ubah volume dengan roda mouse", "Scroll to change volume"), L.T("Putar roda mouse di atas ikon status.", "Scroll over the status icons."),
                () => Settings.Current.WheelVolume, v => Settings.Current.WheelVolume = v)));

        p.Children.Add(Section(L.T("Start dan kalender", "Start and calendar")));
        p.Children.Add(Card(
            ChoiceRow(L.T("Mesin cari", "Search engine"), L.T("Dipakai saat kamu mencari di web dari Start.", "Used when you search the web from Start."),
                new[] { ("Google", "Google"), ("Bing", "Bing"), ("DuckDuckGo", "DuckDuckGo") },
                () => Settings.Current.SearchEngine, v => Settings.Current.SearchEngine = v),
            ToggleRow(L.T("Sapaan di Start", "Greeting in Start"), L.T("Ucapan selamat pagi, cuaca, dan pengingat berikutnya di atas Start.", "Good morning, the weather and your next reminder at the top of Start."),
                () => Settings.Current.ShowGreeting, v => Settings.Current.ShowGreeting = v),
            ToggleRow(L.T("Hari libur di kalender", "Holidays in the calendar"), L.T("Tanggal merah yang tetap setiap tahun, misalnya 17 Agustus dan 25 Desember. Libur keagamaan yang tanggalnya berganti belum ikut.", "Fixed-date national holidays like 17 August and 25 December. Holidays whose date moves each year aren't included yet."),
                () => Settings.Current.ShowHolidays, v => Settings.Current.ShowHolidays = v),
            ToggleRow(L.T("Nomor minggu di kalender", "Week numbers in the calendar"), L.T("Kolom kecil di kiri kalender dengan nomor minggu dalam tahun.", "A small column on the left with the week of the year."),
                () => Settings.Current.ShowWeekNumbers, v => Settings.Current.ShowWeekNumbers = v),
            ToggleRow(L.T("Minggu dimulai hari Senin", "Weeks start on Monday"), L.T("Kalender memakai Senin sebagai hari pertama, bukan Minggu.", "The calendar uses Monday as the first day instead of Sunday."),
                () => Settings.Current.WeekStartsMonday, v => Settings.Current.WeekStartsMonday = v),
            ToggleRow(L.T("Tanggal Hijriah", "Hijri date"), L.T("Tampil di kalender dan saat kursor diam di atas jam. Ini perkiraan, penetapan resmi bisa beda sehari.", "Shows in the calendar and the clock's tooltip. It's an estimate, the official date can differ by a day."),
                () => Settings.Current.ShowHijri, v => Settings.Current.ShowHijri = v),
            ToggleRow(L.T("Weton dan fase bulan", "Javanese day and moon phase"), L.T("Keterangan di bawah kalender menyebut pasaran Jawa (Legi, Pahing, Pon, Wage, Kliwon) dan fase bulan.", "The line under the calendar shows the Javanese market day and the moon phase."),
                () => Settings.Current.ShowJavanese, v => Settings.Current.ShowJavanese = v),
            ChoiceRow(L.T("Format tanggal di bar", "Date format on the bar"), L.T("Cara tanggal ditulis di bawah jam.", "How the date under the clock is written."),
                new[] { ("Pendek", L.T("Kam 25 Des", "Thu 25 Dec")), ("Angka", "25/12/2026"), ("Lengkap", L.T("25 Des 2026", "25 Dec 2026")) },
                () => Settings.Current.DateFormat, v => Settings.Current.DateFormat = v),
            ToggleRow(L.T("Jam 12 jam", "12-hour clock"), L.T("Jam di bar dan kalender memakai AM dan PM, misalnya 3:30 PM.", "The clock on the bar and in the calendar uses AM and PM, like 3:30 PM."),
                () => Settings.Current.Clock12, v => Settings.Current.Clock12 = v)));

        p.Children.Add(Section(L.T("Pengingat", "Reminders")));
        p.Children.Add(Card(
            ChoiceRow(L.T("Jam pengingat tanpa jam", "Time for reminders without a time"), L.T("Dipakai untuk \"ingatkan besok bayar listrik\" dan tombol Tunda sampai besok.", "Used for \"remind me tomorrow to pay the bill\" and Snooze until tomorrow."),
                new[] { ("7", "07.00"), ("8", "08.00"), ("9", "09.00"), ("10", "10.00") },
                () => Settings.Current.ReminderHour.ToString(), v => Settings.Current.ReminderHour = int.Parse(v)),
            ToggleRow(L.T("Bunyi pengingat", "Reminder sound"), L.T("Bunyi singkat saat kartu pengingat muncul.", "A short sound when a reminder pops up."),
                () => Settings.Current.ReminderSound, v => Settings.Current.ReminderSound = v),
            ChoiceRow(L.T("Suara pengingat", "Reminder tone"), L.T("Suara sistem Windows yang dipakai. Terdengar sekali saat dipilih.", "Which Windows system sound to use. It plays once when you pick it."),
                new[] { ("Lonceng", L.T("Lonceng", "Chime")), ("Ding", "Ding"), ("Peringatan", L.T("Peringatan", "Alert")), ("Pelan", L.T("Pelan", "Soft")) },
                () => Settings.Current.ReminderTone, v => { Settings.Current.ReminderTone = v; Services.Sounds.Reminder(force: true); })));

        p.Children.Add(Section("Byte"));
        p.Children.Add(Card(
            ToggleRow(L.T("Tersambung dengan Byte", "Connect with Byte"), L.T("Kalau Byte terpasang, waktu Fokus dan pengingat ikut tampil di pulau Byte, dan yang sedang berjalan di Byte tampil di Pusat cepat. Hanya lewat file di komputer ini.", "If Byte is installed, Focus and reminders also show on the Byte island, and what's running in Byte shows in Quick settings. Only through files on this computer."),
                () => Settings.Current.ByteLink, v => Settings.Current.ByteLink = v),
            ToggleRow(L.T("Ikuti warna Byte", "Match Byte's colors"), Services.ByteLink.Theme() != null
                    ? L.T("Warna aksen dan warna dasar bar ikut gaya pulau Byte, dan berganti saat gaya Byte berganti.", "The accent and base color follow the Byte island's style, and change when Byte's style changes.")
                    : L.T("Belum ada gaya yang dibagikan Byte di komputer ini. Nyalakan Berbagi dengan Byte Bar di Pengaturan Byte.", "Byte hasn't shared a style on this computer yet. Turn on Share with Byte Bar in Byte's settings."),
                () => Settings.Current.FollowByteTheme, v => { Settings.Current.FollowByteTheme = v; if (!v) Settings.Current.BarTint = ""; })));

        p.Children.Add(Section(L.T("Cuaca", "Weather")));
        p.Children.Add(Card(
            ToggleRow(L.T("Cuaca di bar", "Weather on the bar"), L.T("Suhu tampil di samping jam, dan perkiraan beberapa hari ada di kalender. Data dari Open-Meteo, tanpa akun.", "The temperature shows next to the clock, and the forecast is in the calendar. Data from Open-Meteo, no account needed."),
                () => Settings.Current.WeatherOn, v => Settings.Current.WeatherOn = v),
            CityRow(),
            ChoiceRow(L.T("Satuan suhu", "Temperature unit"), L.T("Otomatis memakai Fahrenheit hanya di Amerika Serikat.", "Automatic uses Fahrenheit only in the United States."),
                new[] { ("Otomatis", L.T("Otomatis", "Automatic")), ("C", "°C"), ("F", "°F") },
                () => Settings.Current.WeatherUnit, v => { Settings.Current.WeatherUnit = v; Avalonia.Threading.Dispatcher.UIThread.Post(() => _ = Services.Weather.Refresh()); })));

        p.Children.Add(Section(L.T("Gerak dan sistem", "Motion and system")));
        p.Children.Add(Card(
            ChoiceRow(L.T("Gaya gerak", "Motion"), L.T("Seberapa cepat ikon dan panel bergerak.", "How fast icons and panels move."),
                new[] { ("Lembut", L.T("Lembut", "Gentle")), ("Normal", "Normal"), ("Cepat", L.T("Cepat", "Quick")), ("Mati", L.T("Tanpa gerak", "Off")) },
                () => Settings.Current.Motion, v => Settings.Current.Motion = v),
            ToggleRow(L.T("Mulai bersama Windows", "Start with Windows"), L.T("Byte Bar langsung aktif setiap kali komputer menyala.", "Byte Bar is ready every time your PC turns on."),
                () => StartupManager.IsEnabled, v => StartupManager.Set(v), StartupManager.Supported)));
    }

    private static string CityDesc()
    {
        var w = Services.Weather.Current;
        if (w != null) return string.IsNullOrWhiteSpace(Settings.Current.WeatherCity)
            ? L.T($"Sekarang {w.Place}, ditebak dari zona waktu Windows. Ketik kota lain kalau kurang tepat.", $"Now {w.Place}, guessed from your Windows time zone. Type another city if that's wrong.")
            : L.T($"Sekarang {w.Place}. Kosongkan untuk menebak dari zona waktu Windows.", $"Now {w.Place}. Leave it empty to guess from your Windows time zone.");
        return Services.Weather.Note.Length > 0 ? Services.Weather.Note : L.T("Ketik nama kotamu, lalu tekan Enter.", "Type your city, then press Enter.");
    }

    private Control CityRow()
    {
        var box = new TextBox { Text = Settings.Current.WeatherCity, Watermark = L.T("Nama kota", "City name"), Width = 170, FontSize = 13.5, Classes = { "search" } };
        var frame = new Border { Background = Brushes.Black, BorderBrush = new SolidColorBrush(Color.Parse("#34343A")), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(9), Padding = new Thickness(8, 0), Height = 36, Child = box, VerticalAlignment = VerticalAlignment.Center };
        box.VerticalAlignment = VerticalAlignment.Center;
        box.GotFocus += (_, _) => frame.BorderBrush = new SolidColorBrush(Color.Parse("#8C8C87"));
        box.LostFocus += (_, _) => frame.BorderBrush = new SolidColorBrush(Color.Parse("#34343A"));
        var use = new Button { Content = L.T("Pakai", "Use"), Margin = new Thickness(8, 0, 0, 0) };
        use.Classes.Add("ghost");
        var right = new StackPanel { Orientation = Orientation.Horizontal };
        right.Children.Add(frame); right.Children.Add(use);
        var row = (Grid)Row(L.T("Kota", "City"), CityDesc(), right);
        var desc = (TextBlock)((StackPanel)row.Children[0]).Children[1];
        async void Apply()
        {
            use.IsEnabled = false;
            desc.Text = L.T("Mencari kota...", "Looking up the city...");
            try
            {
                var found = await Services.Weather.SetCity(box.Text ?? "");
                desc.Text = found == null ? (Services.Weather.Note.Length > 0 ? Services.Weather.Note : CityDesc()) : CityDesc();
            }
            catch { desc.Text = L.T("Kota belum bisa dicari. Periksa internet lalu coba lagi.", "Couldn't look up the city. Check your internet and try again."); }
            finally { use.IsEnabled = true; }
        }
        use.Click += (_, _) => Apply();
        box.KeyDown += (_, e) => { if (e.Key == Avalonia.Input.Key.Enter) { e.Handled = true; Apply(); } };
        return row;
    }

    private Control LanguageRow() =>
        ChoiceRow(L.T("Bahasa tampilan", "Display language"), L.T("Otomatis mengikuti bahasa Windows. Byte Bar dibuka ulang sebentar saat bahasa diganti.", "Automatic follows your Windows language. Byte Bar restarts for a moment when you switch."),
            new[] { (L.Auto, L.T("Otomatis", "Automatic")), (L.Id, "Indonesia"), (L.En, "English") },
            () => Settings.Current.Language, v =>
            {
                bool was = L.English;
                Settings.Current.Language = v;
                if (L.English != was) Avalonia.Threading.Dispatcher.UIThread.Post(() => Restart?.Invoke(_page), Avalonia.Threading.DispatcherPriority.Background);
            });

    private bool _resetArmed;

    private void BuildAbout(StackPanel p)
    {
        var top = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 16, Margin = new Thickness(0, 4, 0, 4) };
        top.Children.Add(new Image { Source = new Avalonia.Media.Imaging.Bitmap(Avalonia.Platform.AssetLoader.Open(new Uri("avares://ByteBar/Assets/icon.png"))), Width = 64, Height = 64 });
        var t = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Spacing = 3 };
        t.Children.Add(new TextBlock { Text = "Byte Bar", FontSize = 26, FontWeight = FontWeight.Bold });
        t.Children.Add(new TextBlock { Text = L.T("Versi " + Version + " untuk Windows 10 dan 11", "Version " + Version + " for Windows 10 and 11"), Classes = { "muted" }, FontSize = 13 });
        top.Children.Add(t);
        p.Children.Add(top);

        p.Children.Add(Section(L.T("Versi baru", "Updates")));
        p.Children.Add(Card(UpdateRow(),
            ToggleRow(L.T("Cek versi baru otomatis", "Check for updates automatically"), L.T("Sehari sekali Byte Bar melihat halaman rilis di GitHub. Tidak ada yang diunduh tanpa kamu.", "Once a day Byte Bar looks at its releases page on GitHub. Nothing downloads without you."),
                () => Settings.Current.CheckUpdates, v => Settings.Current.CheckUpdates = v)));

        p.Children.Add(Section(L.T("Pintasan", "Shortcuts")));
        p.Children.Add(Card(
            ChoiceRow(L.T("Buka Start", "Open Start"), L.T("Bisa dipakai dari aplikasi apa pun. Kalau pilihanmu sudah dipakai aplikasi lain, Byte Bar memberi tahu di sini.", "Works from any app. If another app already uses your pick, Byte Bar says so here.") + (Services.Hotkey.Registered || !OperatingSystem.IsWindows() ? "" : L.T(" Pintasan ini sedang dipakai aplikasi lain.", " This shortcut is taken by another app.")),
                Services.Hotkey.Choices.Select(c => (c, Services.Hotkey.Label(c))).ToArray(),
                () => Settings.Current.StartHotkey, v => Settings.Current.StartHotkey = v),
            Row(L.T("Buka jendela baru", "Open a new window"), L.T("Klik tengah, atau tahan Shift lalu klik ikon aplikasi.", "Middle-click, or hold Shift and click an app icon."), Key(L.T("Shift + klik", "Shift + click"))),
            Row(L.T("Buka file di aplikasi", "Open a file in an app"), L.T("Seret file ke ikon aplikasi lalu lepas. Tahan sebentar untuk memunculkan jendelanya.", "Drop a file on an app icon. Hold it there a moment to bring up its window."), Key(L.T("Seret", "Drag"))),
            Row(L.T("Sematkan aplikasi", "Pin an app"), L.T("Seret file .exe atau pintasan ke bagian kosong bar.", "Drop an .exe or shortcut on an empty part of the bar."), Key(L.T("Seret", "Drag"))),
            Row(L.T("Titip file di Saku", "Keep a file on the Shelf"), L.T("Seret file lain ke bagian kosong bar atau ke ikon Saku.", "Drop any other file on an empty part of the bar or on the Shelf icon."), Key(L.T("Seret", "Drag"))),
            Row(L.T("Jeda atau ganti lagu", "Pause or skip a song"), L.T("Arahkan kursor ke lagu di bar, lalu klik tombol putar, sebelumnya, atau berikutnya.", "Hover the song on the bar, then click play, previous or next."), Key(L.T("Arahkan kursor", "Hover"))),
            Row(L.T("Mulai fokus", "Start a focus session"), L.T("Klik kanan jam, atau buka kalender lalu pilih lama fokus.", "Right-click the clock, or open the calendar and pick a length."), Key(L.T("Klik kanan jam", "Right-click the clock"))),
            Row(L.T("Pasang pengingat", "Set a reminder"), L.T("Di Start, ketik ingatkan lalu waktu dan isinya, misalnya \"ingatkan jam 3 rapat\" atau \"timer 5 menit\". Batalkan lewat kalender atau klik kanan jam.", "In Start, type remind me, a time and what it's for, like \"remind me at 3pm meeting\" or \"timer 5 min\". Cancel it in the calendar or by right-clicking the clock."), Key(L.T("Ketik di Start", "Type in Start"))),
            Row(L.T("Catat sesuatu", "Jot something down"), L.T("Di Start, ketik catat lalu isinya, misalnya \"catat beli kado ibu\". Catatan tampil di kalender.", "In Start, type note and what to remember, like \"note buy mom a gift\". Notes show in the calendar."), Key(L.T("Ketik di Start", "Type in Start"))),
            Row(L.T("Jam kota lain di kalender", "Another city's time in the calendar"), L.T("Di Start, ketik \"jam tokyo\" lalu Enter. Ulangi untuk melepasnya. Paling banyak tiga kota.", "In Start, type \"time in tokyo\" and press Enter. Do it again to remove it. Up to three cities."), Key(L.T("Ketik di Start", "Type in Start"))),
            Row(L.T("Pengingat berulang", "Repeating reminders"), L.T("Di Start, ketik \"ingatkan setiap hari jam 7 minum obat\", \"tiap senin jam 8 rapat\", atau \"tiap tanggal 25 bayar kos\".", "In Start, type \"remind me every day at 7am take medicine\" or \"every monday at 8am standup\"."), Key(L.T("Ketik di Start", "Type in Start"))),
            Row(L.T("Hitung hari", "Count days"), L.T("Ketik \"berapa hari lagi 17 agustus\", \"100 hari lagi\", atau \"hari apa 1 mei 2027\".", "Type \"days until 17 august\" or \"100 days from now\"."), Key(L.T("Ketik di Start", "Type in Start"))),
            Row(L.T("Sandi acak", "Random password"), L.T("Ketik sandi lalu Enter. Sandi disalin, tidak masuk riwayat salinan, dan papan klip dikosongkan lagi setelah semenit.", "Type password and press Enter. It's copied, kept out of copy history, and cleared from the clipboard after a minute."), Key(L.T("Ketik sandi", "Type password"))),
            Row(L.T("Cari di situs tertentu", "Search a specific site"), L.T("Awali dengan yt untuk YouTube, w untuk Wikipedia, maps untuk peta, atau terjemah. Alamat situs atau folder juga bisa langsung dibuka.", "Start with yt for YouTube, w for Wikipedia, maps, or translate. Website addresses and folders open directly too."), Key("yt, w, maps")),
            Row(L.T("Perintah komputer", "PC commands"), L.T("Ketik kunci, tidur, mulai ulang, atau matikan. Yang bisa menutup aplikasi minta Enter dua kali.", "Type lock, sleep, restart or shut down. The ones that close your apps need Enter twice."), Key(L.T("Ketik di Start", "Type in Start"))),
            Row(L.T("Atur komputer dari Start", "Control your PC from Start"), L.T("Ketik \"volume 30\", \"kecerahan 70\", \"bisu\", \"mode gelap\", \"fokus 40\", \"unduhan\", atau \"cuaca\".", "Type \"volume 30\", \"brightness 70\", \"mute\", \"dark mode\", \"focus 40\" or \"weather\"."), Key(L.T("Ketik di Start", "Type in Start"))),
            Row(L.T("Alat teks dan angka", "Text and number tools"), L.T("\"terbilang 1500000\", \"romawi 2026\", \"diskon 30% 250000\", \"bagi 150000 ke 4 orang\", \"base64 halo\", \"rata-rata 7 8 9\", \"umur 17 agustus 1995\".", "\"in words 1500\", \"roman 2026\", \"split 150 between 4\", \"base64 hello\", \"average 7 8 9\"."), Key(L.T("Ketik di Start", "Type in Start"))),
            Row(L.T("Daftar pengingat", "All reminders"), L.T("Ketik pengingat di Start untuk melihat semuanya. Enter dua kali membatalkan yang dipilih.", "Type reminders in Start to see them all. Enter twice cancels the one selected."), Key(L.T("Ketik pengingat", "Type reminders"))),
            Row(L.T("Ubah pengaturan dari Start", "Change settings from Start"), L.T("Ketik \"sembunyi otomatis\", \"jam detik\", \"12 jam\", \"aksen biru\", \"ikon besar\", \"gaya penuh\", atau \"bahasa inggris\", lalu Enter.", "Type \"auto hide\", \"show seconds\", \"12 hour\", \"accent blue\", \"large icons\" or \"full bar\", then Enter."), Key(L.T("Ketik di Start", "Type in Start"))),
            Row(L.T("Pengingat berkala", "Recurring reminders"), L.T("\"ingatkan setiap 2 jam minum air\", \"tiap akhir pekan jam 8 olahraga\", atau \"setiap tahun 17 agustus\".", "\"remind me every 2 hours drink water\" or \"every weekend at 8am run\"."), Key(L.T("Ketik di Start", "Type in Start"))),
            Row(L.T("Klik tengah jam", "Middle-click the clock"), L.T("Menyalin jam dan tanggal sekarang. Klik tengah tombol Start membuka daftar yang bisa diketik.", "Copies the time and date. Middle-click Start to see what you can type."), Key(L.T("Klik tengah", "Middle-click"))),
            Row(L.T("Kalender dengan keyboard", "Calendar by keyboard"), L.T("Panah kiri dan kanan mengganti bulan, atas dan bawah mengganti tahun, Home kembali ke hari ini. Shift + roda mouse juga melompat setahun.", "Left and right change the month, up and down the year, Home goes back to today. Shift + scroll also jumps a year."), Key("← → Home")),
            Row(L.T("Pengingat dari kalender", "Reminder from the calendar"), L.T("Klik kanan sebuah tanggal di kalender lalu pilih Pasang pengingat. Klik tanggal untuk melihat berapa hari lagi.", "Right-click a date in the calendar and pick Set a reminder. Click a date to see how far away it is."), Key(L.T("Klik kanan", "Right-click"))),
            Row(L.T("Buka file yang tadi", "Open a recent file"), L.T("Di Start, ketik sebagian nama file yang baru kamu buka.", "In Start, type part of the name of a file you opened recently."), Key(L.T("Ketik di Start", "Type in Start"))),
            Row(L.T("Salin lagi yang tadi", "Copy something again"), L.T("Buka Start: teks yang baru disalin ada di sana. Ketik salin untuk melihat semuanya.", "Open Start: recent copies are there. Type clip to see them all."), Key(L.T("Ketik salin", "Type clip"))),
            Row(L.T("Ubah volume", "Change volume"), L.T("Putar roda mouse di atas ikon status.", "Scroll over the status icons."), Key(L.T("Roda mouse", "Scroll wheel"))),
            Row(L.T("Pilih hasil pencarian", "Pick a search result"), L.T("Di Start, pindah dengan panah lalu tekan Enter.", "In Start, move with the arrow keys and press Enter."), Key("↑ ↓ Enter"))));

        p.Children.Add(Section(L.T("Taskbar Windows", "Windows taskbar")));
        p.Children.Add(Card(
            Row(L.T("Kalau taskbar Windows tidak muncul lagi", "If the Windows taskbar doesn't come back"), L.T("Jalankan Byte Bar sekali lalu keluar lewat klik kanan > Keluar. Atau buka Pengaturan Windows > Personalisasi > Taskbar dan matikan sembunyi otomatis.", "Run Byte Bar once and quit with right-click > Quit. Or open Windows Settings > Personalization > Taskbar and turn off auto-hide."),
                Ghost(L.T("Buka", "Open"), () => Launch("ms-settings:taskbar")))));

        p.Children.Add(Section(L.T("Data", "Data")));
        var reset = new Button { Content = L.T("Kembalikan", "Reset") };
        reset.Classes.Add("ghost");
        reset.Click += (_, _) =>
        {
            if (!_resetArmed) { _resetArmed = true; reset.Content = L.T("Klik lagi untuk yakin", "Click again to confirm"); return; }
            _resetArmed = false;
            Settings.Reset();
            Settings.Save();
            reset.Content = L.T("Sudah dikembalikan", "Reset done");
        };
        p.Children.Add(Card(
            Row(L.T("Pengaturan dan catatan", "Settings and logs"), L.T("Tersimpan di folder ByteBar di AppData milikmu.", "Saved in the ByteBar folder in your AppData."), Ghost(L.T("Buka folder", "Open folder"), OpenDataFolder)),
            Row(L.T("Cadangkan pengaturan", "Back up settings"), L.T("Simpan semua pilihan, aplikasi yang disematkan, pengingat, dan catatan ke satu file, misalnya untuk dipindah ke komputer lain.", "Save every option, pinned app, reminder and note to one file, for example to move to another PC."), Ghost(L.T("Simpan file", "Save file"), () => _ = BackupAsync())),
            Row(L.T("Pulihkan dari cadangan", "Restore from backup"), L.T("Pakai lagi pengaturan dari file cadangan Byte Bar.", "Use the settings from a Byte Bar backup file."), Ghost(L.T("Pilih file", "Choose file"), () => _ = RestoreAsync())),
            Row(L.T("Kembalikan pengaturan awal", "Reset settings"), L.T("Semua pilihan kembali seperti semula. Aplikasi yang disematkan tetap ada.", "Every option goes back to the default. Your pinned apps stay."), reset)));
        _dataNote = new TextBlock { Classes = { "muted" }, Margin = new Thickness(4, 8, 0, 0), TextWrapping = TextWrapping.Wrap, IsVisible = false };
        p.Children.Add(_dataNote);
    }

    private TextBlock? _dataNote;

    private void Toast(string text)
    {
        if (_dataNote == null) return;
        _dataNote.Text = text;
        _dataNote.IsVisible = true;
    }

    private async System.Threading.Tasks.Task BackupAsync()
    {
        try
        {
            string? path = null;
            if (StorageProvider.CanSave)
            {
                var f = await StorageProvider.SaveFilePickerAsync(new Avalonia.Platform.Storage.FilePickerSaveOptions
                {
                    Title = L.T("Simpan cadangan Byte Bar", "Save Byte Bar backup"),
                    SuggestedFileName = "Byte Bar cadangan.json", DefaultExtension = "json",
                    FileTypeChoices = new[] { new Avalonia.Platform.Storage.FilePickerFileType("JSON") { Patterns = new[] { "*.json" } } },
                });
                if (f == null) return;
                path = Avalonia.Platform.Storage.StorageProviderExtensions.TryGetLocalPath(f);
            }
            path ??= Settings.BackupFileDefault;
            Settings.Export(path);
            Toast(L.T("Cadangan disimpan di " + path, "Backup saved to " + path));
        }
        catch (Exception ex) { Services.CrashLog.Write("Menyimpan cadangan", ex); Toast(L.T("Cadangan belum bisa disimpan di situ. Coba folder lain.", "Couldn't save the backup there. Try another folder.")); }
    }

    private async System.Threading.Tasks.Task RestoreAsync()
    {
        try
        {
            string? path = null;
            if (StorageProvider.CanOpen)
            {
                var fs = await StorageProvider.OpenFilePickerAsync(new Avalonia.Platform.Storage.FilePickerOpenOptions
                {
                    Title = L.T("Pilih cadangan Byte Bar", "Choose a Byte Bar backup"), AllowMultiple = false,
                    FileTypeFilter = new[] { new Avalonia.Platform.Storage.FilePickerFileType("JSON") { Patterns = new[] { "*.json" } } },
                });
                if (fs.Count == 0) return;
                path = Avalonia.Platform.Storage.StorageProviderExtensions.TryGetLocalPath(fs[0]);
            }
            path ??= Settings.BackupFileDefault;
            if (!Settings.Import(path)) { Toast(L.T("File itu bukan cadangan Byte Bar.", "That file isn't a Byte Bar backup.")); return; }
            ShowPage("about");
            Toast(L.T("Pengaturan dari cadangan sudah dipakai.", "Settings restored from the backup."));
        }
        catch (Exception ex) { Services.CrashLog.Write("Memulihkan cadangan", ex); Toast(L.T("Cadangan belum bisa dibaca.", "Couldn't read the backup.")); }
    }

    private Control UpdateRow()
    {
        var g = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
        var t = new StackPanel { Spacing = 3, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 16, 0) };
        var title = new TextBlock { FontSize = 14, FontWeight = FontWeight.SemiBold };
        var desc = new TextBlock { Classes = { "muted" }, TextWrapping = TextWrapping.Wrap };
        t.Children.Add(title);
        t.Children.Add(desc);
        g.Children.Add(t);
        var btn = new Button { VerticalAlignment = VerticalAlignment.Center };
        Grid.SetColumn(btn, 1);
        g.Children.Add(btn);
        bool busy = false;

        // Catatan rilis dan bilah unduhan muncul di bawah baris ini saat ada versi baru.
        var notes = Ui.Text("", 12, null, Tone.Ash);
        notes.TextWrapping = TextWrapping.Wrap;
        notes.Margin = new Thickness(0, 6, 0, 0);
        var bar = new ProgressBar { Minimum = 0, Maximum = 1, Height = 4, Margin = new Thickness(0, 8, 0, 0), IsVisible = false };
        t.Children.Add(bar);
        t.Children.Add(notes);
        var page = new Button { VerticalAlignment = VerticalAlignment.Center, Content = L.T("Halaman rilis", "Release page"), Margin = new Thickness(0, 0, 8, 0), IsVisible = false };
        page.Classes.Add("ghost");
        page.Click += (_, _) => Launch(Services.Updates.Page);
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        g.Children.Remove(btn);
        buttons.Children.Add(page);
        buttons.Children.Add(btn);
        Grid.SetColumn(buttons, 1);
        g.Children.Add(buttons);

        void Fill()
        {
            var nv = Services.Updates.NewVersion;
            btn.Classes.Clear();
            bool canInstall = nv != null && Services.Updates.Asset != null && OperatingSystem.IsWindows();
            var err = Services.Updates.InstallError;
            if (Services.Updates.Installing)
            {
                title.Text = L.T("Memasang Byte Bar " + nv, "Installing Byte Bar " + nv);
                desc.Text = Services.Updates.Progress >= 0.97 ? L.T("Sidik file cocok. Byte Bar dibuka ulang sebentar lagi.", "Fingerprint matches. Byte Bar restarts in a moment.")
                    : L.T($"Mengunduh {Services.Updates.Progress * 100:0}%", $"Downloading {Services.Updates.Progress * 100:0}%");
                bar.IsVisible = true;
                bar.Value = Math.Max(0, Services.Updates.Progress);
                btn.Classes.Add("ghost");
                btn.Content = L.T("Memasang", "Installing");
                btn.IsEnabled = false;
                page.IsVisible = false;
            }
            else if (nv != null)
            {
                title.Text = L.T("Byte Bar " + nv + " sudah ada", "Byte Bar " + nv + " is out");
                desc.Text = err ?? (canInstall
                    ? L.T("Pasang langsung dari sini. Byte Bar mengunduh, memeriksa sidik file dari GitHub, lalu dibuka ulang. Pengaturanmu tetap, dan versi ini kembali sendiri kalau yang baru gagal menyala.", "Install it from here. Byte Bar downloads it, checks GitHub's fingerprint, then restarts. Your settings stay, and this version comes back by itself if the new one fails to start.")
                    : L.T("Unduh dari halaman rilis, tutup Byte Bar, lalu ganti ByteBar.exe yang lama. Pengaturanmu tetap.", "Download it from the releases page, quit Byte Bar, then replace the old ByteBar.exe. Your settings stay."));
                notes.Text = Services.Updates.Notes;
                notes.IsVisible = notes.Text.Length > 0;
                bar.IsVisible = false;
                btn.Classes.Add("primary");
                btn.Content = canInstall ? L.T("Pasang sekarang", "Install now") : L.T("Buka halaman unduhan", "Open download page");
                btn.IsEnabled = true;
                page.IsVisible = canInstall;
            }
            else
            {
                btn.Classes.Add("ghost");
                bar.IsVisible = false;
                notes.IsVisible = false;
                page.IsVisible = false;
                title.Text = busy ? L.T("Sedang mengecek", "Checking") : L.T("Versi " + Version, "Version " + Version);
                desc.Text = busy ? L.T("Melihat halaman rilis di GitHub.", "Looking at the releases page on GitHub.")
                    : err != null ? err
                    : Services.Updates.Failed ? L.T("Belum bisa mengecek. Periksa internet lalu coba lagi.", "Couldn't check. Check your internet and try again.")
                    : Services.Updates.CheckedAt is DateTime at ? L.T("Ini versi terbaru. Dicek pukul " + at.ToString("HH:mm") + ".", "You're up to date. Checked at " + at.ToString("t") + ".")
                    : L.T("Belum dicek hari ini.", "Not checked yet today.");
                btn.Content = L.T("Cek sekarang", "Check now");
                btn.IsEnabled = !busy;
            }
        }
        btn.Click += async (_, _) =>
        {
            if (Services.Updates.NewVersion != null)
            {
                if (Services.Updates.Asset != null && OperatingSystem.IsWindows()) await Services.Updates.Install();
                else Launch(Services.Updates.Page);
                return;
            }
            busy = true; Fill();
            await Services.Updates.Check();
            busy = false; Fill();
        };
        void OnChanged() => Fill();
        Services.Updates.Changed += OnChanged;
        g.DetachedFromVisualTree += (_, _) => Services.Updates.Changed -= OnChanged;
        Fill();
        return g;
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
        // Pilihan yang panjang (misalnya tombol pintas) diletakkan di bawah judul, supaya judul tidak terjepit jadi satu huruf per baris.
        if (items.Sum(i => i.label.Length) + items.Length * 3 > 34)
        {
            var col = new StackPanel { Spacing = 10 };
            col.Children.Add(new TextBlock { Text = title, FontSize = 14, FontWeight = FontWeight.SemiBold });
            col.Children[0].Margin = new Thickness(0, 0, 0, -7);
            col.Children.Add(new TextBlock { Text = desc, Classes = { "muted" }, TextWrapping = TextWrapping.Wrap });
            box.HorizontalAlignment = HorizontalAlignment.Left;
            col.Children.Add(box);
            return col;
        }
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
