using System;
using System.Collections.Generic;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using ByteBar.Services;

namespace ByteBar.Views;

/// <summary>
/// Panel Start: cari aplikasi, hitung cepat, buka pengaturan Windows, cari di web,
/// aplikasi yang disematkan, semua aplikasi, folder cepat, dan tombol daya.
/// </summary>
public sealed class LauncherView : Grid
{
    private readonly ISystemSource _src;
    private readonly TextBox _box;
    private readonly StackPanel _body = new() { Spacing = 2 };
    private readonly ScrollViewer _scroll;
    private readonly Border _searchBorder;
    private readonly StackPanel _powerRow;
    private List<LaunchItem> _apps = new();
    private readonly List<(Border row, LaunchItem item)> _results = new();
    private int _sel;
    private bool? _wasHome;
    private string? _armed;
    /// <summary>Perintah daya dari kotak cari yang sudah ditekan Enter sekali.</summary>
    private string? _armedCmd;

    public Action? Close { get; set; }
    public Action? OpenSettings { get; set; }
    /// <summary>Membuka Pengaturan Byte Bar di halaman tertentu.</summary>
    public Action<string>? OpenSettingsAt { get; set; }

    public static (string name, string uri, string keys)[] WinSettings => new[]
    {
        ("Wi-Fi", "ms-settings:network-wifi", "wifi wi-fi internet jaringan network"),
        (L.T("Bluetooth dan perangkat", "Bluetooth and devices"), "ms-settings:bluetooth", "bluetooth perangkat device headset mouse"),
        (L.T("Layar", "Display"), "ms-settings:display", "layar display monitor resolusi skala hdr"),
        (L.T("Suara", "Sound"), "ms-settings:sound", "suara sound speaker mikrofon audio"),
        (L.T("Baterai dan daya", "Power and battery"), "ms-settings:powersleep", "baterai daya power sleep tidur hemat"),
        (L.T("Wallpaper dan latar", "Background"), "ms-settings:personalization-background", "wallpaper latar background personalisasi"),
        (L.T("Warna dan mode gelap", "Colors and dark mode"), "ms-settings:colors", "warna mode gelap dark light terang tema"),
        (L.T("Aplikasi terpasang", "Installed apps"), "ms-settings:appsfeatures", "aplikasi uninstall hapus program apps"),
        (L.T("Aplikasi saat mulai", "Startup apps"), "ms-settings:startupapps", "startup mulai otomatis aplikasi"),
        ("Windows Update", "ms-settings:windowsupdate", "update pembaruan windows"),
        (L.T("Jaringan dan internet", "Network and internet"), "ms-settings:network", "jaringan internet ethernet vpn proxy"),
        (L.T("Akun", "Accounts"), "ms-settings:yourinfo", "akun account profil"),
        (L.T("Tanggal dan waktu", "Date and time"), "ms-settings:dateandtime", "tanggal waktu jam zona time"),
        (L.T("Penyimpanan", "Storage"), "ms-settings:storagesense", "penyimpanan storage disk ruang"),
        (L.T("Pengelola Tugas", "Task Manager"), "taskmgr.exe", "task manager pengelola tugas proses"),
        (L.T("Panel Kontrol", "Control Panel"), "control.exe", "control panel kontrol"),
        (L.T("Pengaturan Windows", "Windows settings"), "ms-settings:", "pengaturan settings setelan"),
        (L.T("Pemberitahuan", "Notifications"), "ms-settings:notifications", "pemberitahuan notifikasi notification jangan ganggu"),
        (L.T("Lampu malam", "Night light"), "ms-settings:nightlight", "lampu malam night light mata hangat"),
        (L.T("Mouse", "Mouse"), "ms-settings:mousetouchpad", "mouse kursor scroll gulir"),
        (L.T("Touchpad", "Touchpad"), "ms-settings:devices-touchpad", "touchpad gestur gesture laptop"),
        (L.T("Keyboard dan bahasa", "Language and keyboard"), "ms-settings:regionlanguage", "bahasa keyboard papan ketik language region wilayah"),
        (L.T("Printer", "Printers"), "ms-settings:printers", "printer cetak scanner pindai"),
        (L.T("Aplikasi default", "Default apps"), "ms-settings:defaultapps", "default bawaan browser pembuka"),
        (L.T("Privasi", "Privacy"), "ms-settings:privacy", "privasi privacy izin kamera mikrofon lokasi"),
        (L.T("Kamera", "Camera"), "ms-settings:privacy-webcam", "kamera webcam camera"),
        (L.T("Mikrofon", "Microphone"), "ms-settings:privacy-microphone", "mikrofon microphone mic"),
        (L.T("Lokasi", "Location"), "ms-settings:privacy-location", "lokasi location gps"),
        (L.T("Layar kunci", "Lock screen"), "ms-settings:lockscreen", "layar kunci lock screen"),
        (L.T("Tema", "Themes"), "ms-settings:themes", "tema theme ikon kursor"),
        (L.T("Font", "Fonts"), "ms-settings:fonts", "font huruf typeface"),
        ("VPN", "ms-settings:network-vpn", "vpn jaringan pribadi"),
        (L.T("Hotspot seluler", "Mobile hotspot"), "ms-settings:network-mobilehotspot", "hotspot tethering berbagi internet"),
        (L.T("Mode pesawat", "Airplane mode"), "ms-settings:network-airplanemode", "pesawat airplane flight"),
        (L.T("Papan klip Windows", "Clipboard"), "ms-settings:clipboard", "papan klip clipboard riwayat win v"),
        (L.T("Masuk dengan sidik jari atau PIN", "Sign-in options"), "ms-settings:signinoptions", "sidik jari fingerprint pin wajah face hello masuk"),
        (L.T("Pemulihan", "Recovery"), "ms-settings:recovery", "pemulihan recovery reset ulang"),
        (L.T("Tentang komputer ini", "About this PC"), "ms-settings:about", "tentang spesifikasi spek ram prosesor nama komputer about"),
        (L.T("Aksesibilitas", "Accessibility"), "ms-settings:easeofaccess", "aksesibilitas teks besar kontras narator accessibility"),
        (L.T("Mode game", "Game mode"), "ms-settings:gaming-gamemode", "game mode permainan gaming"),
    };

    public LauncherView(ISystemSource src)
    {
        _src = src;
        Width = 600;
        Height = 560;
        Margin = new Thickness(18, 18, 18, 14);
        RowDefinitions = new RowDefinitions("Auto,*,Auto,Auto");

        _box = new TextBox { Watermark = L.T("Cari aplikasi dan file, hitung, atau pasang pengingat", "Search apps and files, do math, or set a reminder"), Classes = { "search" } };
        _box.PropertyChanged += (_, e) => { if (e.Property == TextBox.TextProperty) { _armedCmd = null; Refresh(); } };
        _box.AddHandler(KeyDownEvent, OnBoxKey, Avalonia.Interactivity.RoutingStrategies.Tunnel);
        var sg = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*") };
        sg.Children.Add(new GlyphIcon("search", 18, Color.Parse("#8C8C87")) { Margin = new Thickness(14, 0, 6, 0) });
        Grid.SetColumn(_box, 1);
        sg.Children.Add(_box);
        _searchBorder = new Border
        {
            Background = new SolidColorBrush(Color.Parse("#1C1C1E")), CornerRadius = new CornerRadius(12), Child = sg,
            BorderThickness = new Thickness(1.5), BorderBrush = new SolidColorBrush(Color.FromArgb(0, 0, 0, 0)),
            Margin = new Thickness(0, 0, 0, 14),
        };
        _box.GotFocus += (_, _) => _searchBorder.BorderBrush = new SolidColorBrush(Tone.WithAlpha(Tone.Accent, 0.9));
        _box.LostFocus += (_, _) => _searchBorder.BorderBrush = new SolidColorBrush(Colors.Transparent);
        Children.Add(_searchBorder);

        _scroll = new ScrollViewer { Content = _body, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, Padding = new Thickness(0, 0, 6, 0) };
        Grid.SetRow(_scroll, 1);
        Children.Add(_scroll);

        // Baris tombol daya (muncul saat tombol daya diklik).
        _powerRow = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 4, HorizontalAlignment = HorizontalAlignment.Right, IsVisible = false, Margin = new Thickness(0, 8, 0, 0) };
        Grid.SetRow(_powerRow, 2);
        Children.Add(_powerRow);

        var foot = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto"), Margin = new Thickness(0, 10, 0, 0) };
        var me = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10, VerticalAlignment = VerticalAlignment.Center };
        me.Children.Add(Ui.Avatar(src.UserName, 32));
        me.Children.Add(Ui.Text(src.UserName, 13.5, FontWeight.SemiBold));
        foot.Children.Add(me);
        var right = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 2 };
        right.Children.Add(Ui.Flat("folder", L.T("Dokumen", "Documents"), () => Open(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments))));
        right.Children.Add(Ui.Flat("download", L.T("Unduhan", "Downloads"), () => Open(System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads"))));
        right.Children.Add(Ui.Flat("image", L.T("Gambar", "Pictures"), () => Open(Environment.GetFolderPath(Environment.SpecialFolder.MyPictures))));
        right.Children.Add(Ui.Flat("gear", L.T("Pengaturan Byte Bar", "Byte Bar settings"), () => { Close?.Invoke(); OpenSettings?.Invoke(); }));
        right.Children.Add(Ui.Flat("power", L.T("Daya", "Power"), TogglePower));
        Grid.SetColumn(right, 2);
        foot.Children.Add(right);
        var footWrap = new StackPanel { Children = { Ui.Line(), foot }, Margin = new Thickness(-4, 10, -4, 0) };
        Grid.SetRow(footWrap, 3);
        Children.Add(footWrap);

        Refresh();
    }

    public void SetApps(List<LaunchItem> apps)
    {
        _apps = apps;
        Refresh();
    }

    /// <summary>Dipanggil setiap kali panel dibuka.</summary>
    public void Reset()
    {
        _wasHome = null;
        _box.Text = "";
        _powerRow.IsVisible = false;
        _armed = null;
        _scroll.Offset = default;
        Refresh();
        Avalonia.Threading.Dispatcher.UIThread.Post(() => _box.Focus(), Avalonia.Threading.DispatcherPriority.Input);
    }

    public void SetQuery(string q)
    {
        _box.Text = q;
        _box.CaretIndex = q.Length;
        Refresh();
        Avalonia.Threading.Dispatcher.UIThread.Post(() => { _box.Focus(); _box.CaretIndex = (_box.Text ?? "").Length; }, Avalonia.Threading.DispatcherPriority.Input);
    }

    private void Open(string path)
    {
        Close?.Invoke();
        _src.Launch(path);
    }

    // ---------------- Daftar ----------------

    private void Refresh()
    {
        _body.Children.Clear();
        _results.Clear();
        var q = (_box.Text ?? "").Trim();
        bool home = q.Length == 0;
        if (home) BuildHome();
        else if (q is "?" or "bantuan" or "help" or "tolong") BuildHelp();
        else BuildResults(q);
        // Saat beralih antara beranda dan hasil pencarian, isi baru naik pelan. Saat mengetik biasa tidak.
        if (_wasHome != null && _wasHome != home) Motion.Rise(_body, 6, 150);
        _wasHome = home;
        // Di beranda belum ada yang terpilih, supaya Enter di kotak kosong tidak membuka apa pun.
        _sel = q.Length == 0 ? -1 : 0;
        Highlight();
    }

    private void BuildHome()
    {
        if (Settings.Current.ShowGreeting) _body.Children.Add(Greeting());
        var pins = Settings.Current.Pinned;
        if (pins.Count > 0)
        {
            _body.Children.Add(Ui.Head(L.T("Disematkan", "Pinned")));
            var wrap = new WrapPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 16) };
            foreach (var p in pins)
            {
                var it = _apps.FirstOrDefault(a => string.Equals(a.Path, p.Path, StringComparison.OrdinalIgnoreCase))
                    ?? new LaunchItem { Name = p.Name, Path = p.Path, Exe = p.Exe, Aumid = p.Aumid, IconSource = p.Path };
                wrap.Children.Add(Tile(it));
            }
            _body.Children.Add(wrap);
        }
        if (Settings.Current.RememberSearches && Settings.Current.SearchHistory.Count > 0)
        {
            _body.Children.Add(Ui.Head(L.T("Pencarian terakhir", "Recent searches")));
            _body.Children.Add(HistoryChips());
        }
        var often = _apps.Where(a => Uses(a) > 0 && !TaskModel.IsPinned(a))
            .OrderByDescending(Uses).ThenBy(a => a.Name, StringComparer.OrdinalIgnoreCase).Take(6).ToList();
        if (often.Count > 0)
        {
            _body.Children.Add(Ui.Head(L.T("Sering dipakai", "Most used")));
            var wrap = new WrapPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 16) };
            foreach (var a in often) wrap.Children.Add(Tile(a));
            _body.Children.Add(wrap);
        }
        var recent = RecentFiles.Get();
        if (recent.Count > 0)
        {
            _body.Children.Add(Ui.Head(L.T("File terbaru", "Recent files")));
            var now = DateTime.Now;
            foreach (var f in recent.Take(4)) _body.Children.Add(Row(FileItem(f, now), true));
            _body.Children.Add(new Border { Height = 14 });
        }
        if (Clips.Items.Count > 0)
        {
            var h = Ui.Head(L.T("Baru disalin", "Recently copied"));
            _body.Children.Add(h);
            foreach (var c in Clips.Items.Take(3)) _body.Children.Add(Row(ClipItem(c), true));
            _body.Children.Add(new Border { Height = 14 });
        }
        _body.Children.Add(Ui.Head(_apps.Count == 0 ? L.T("Memuat aplikasi…", "Loading apps…") : L.T($"Semua aplikasi ({_apps.Count})", $"All apps ({_apps.Count})")));
        char last = '\0';
        foreach (var a in _apps)
        {
            char c = a.Name.Length > 0 ? char.ToUpperInvariant(a.Name[0]) : '#';
            if (!char.IsLetter(c)) c = '#';
            if (c != last)
            {
                last = c;
                _body.Children.Add(new TextBlock { Text = c.ToString(), FontSize = 12, FontWeight = FontWeight.SemiBold, Foreground = new SolidColorBrush(Tone.Ash), Margin = new Thickness(12, 8, 0, 2) });
            }
            _body.Children.Add(Row(a, true));
        }
        var tip = new TextBlock
        {
            Text = L.T("Ketik ? untuk melihat semua yang bisa kamu ketik di sini.", "Type ? to see everything you can type here."),
            FontSize = 11.5, Foreground = new SolidColorBrush(Tone.WithAlpha(Tone.Ash, 0.75)), Margin = new Thickness(12, 18, 0, 4), TextWrapping = TextWrapping.Wrap,
        };
        _body.Children.Add(tip);
    }

    /// <summary>Simpan kata yang baru dicari, supaya bisa dipakai lagi dari halaman awal Start.</summary>
    private static void Remember(string q, LaunchItem it)
    {
        if (!Settings.Current.RememberSearches || q.Length < 2 || q.Length > 80 || it.Kind is "example" or "secret") return;
        // Kata sandi acak dan rumus yang mengandung angka rahasia tidak diingat.
        var lq = q.ToLowerInvariant();
        if (lq.StartsWith("sandi") || lq.StartsWith("password") || lq.StartsWith("pin ")) return;
        var h = Settings.Current.SearchHistory;
        h.RemoveAll(x => string.Equals(x, q, StringComparison.OrdinalIgnoreCase));
        h.Insert(0, q);
        while (h.Count > 8) h.RemoveAt(h.Count - 1);
        Settings.Save(false);
    }

    private Control HistoryChips()
    {
        var wrap = new WrapPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(4, 0, 0, 14) };
        foreach (var q in Settings.Current.SearchHistory.Take(8))
        {
            var text = q;
            var chip = new Border
            {
                Background = new SolidColorBrush(Tone.Hair(0.06)), BorderBrush = new SolidColorBrush(Tone.Hair(0.08)), BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(14), Padding = new Thickness(11, 5), Margin = new Thickness(0, 0, 6, 6),
                Cursor = new Cursor(StandardCursorType.Hand),
                Child = new TextBlock { Text = q, FontSize = 12, Foreground = new SolidColorBrush(Tone.Bone), MaxWidth = 220, TextTrimming = TextTrimming.CharacterEllipsis },
            };
            ToolTip.SetTip(chip, L.T("Klik untuk mencari lagi, klik kanan untuk menghapus", "Click to search again, right-click to remove"));
            chip.PointerEntered += (_, _) => chip.Background = new SolidColorBrush(Tone.Hair(0.11));
            chip.PointerExited += (_, _) => chip.Background = new SolidColorBrush(Tone.Hair(0.06));
            chip.PointerReleased += (_, e) =>
            {
                if (e.InitialPressMouseButton == MouseButton.Right)
                {
                    Settings.Current.SearchHistory.Remove(text);
                    Settings.Save(false);
                    Refresh();
                }
                else if (e.InitialPressMouseButton == MouseButton.Left) { SetQuery(text); }
                e.Handled = true;
            };
            wrap.Children.Add(chip);
        }
        return wrap;
    }

    private static string UseKey(LaunchItem it) => (it.Path ?? "").ToLowerInvariant();
    public static int Uses(LaunchItem it) => Settings.Current.Launches.TryGetValue(UseKey(it), out var c) ? c : 0;

    private static void Count(LaunchItem it)
    {
        var d = Settings.Current.Launches;
        var k = UseKey(it);
        if (k.Length == 0) return;
        d[k] = (d.TryGetValue(k, out var c) ? c : 0) + 1;
        // Jaga ukurannya tetap kecil: buang yang paling jarang kalau sudah terlalu banyak.
        if (d.Count > 120)
            foreach (var old in d.OrderBy(x => x.Value).Take(d.Count - 100).Select(x => x.Key).ToList()) d.Remove(old);
        Settings.Save(false);
    }

    public static int Score(string name, string keys, string q)
    {
        var n = name.ToLowerInvariant();
        if (n == q) return 100;
        if (n.StartsWith(q)) return 85;
        var words = (n + " " + keys).Split(new[] { ' ', '-', '.', '_', '(', ')' }, StringSplitOptions.RemoveEmptyEntries);
        if (words.Any(w => w.StartsWith(q))) return 65;
        var initials = new string(n.Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(w => w[0]).ToArray());
        if (q.Length >= 2 && initials.StartsWith(q)) return 55;
        if (n.Contains(q)) return 45;
        if (keys.Contains(q)) return 35;
        // Huruf-huruf q muncul berurutan di nama.
        int i = 0;
        foreach (var ch in n) if (i < q.Length && ch == q[i]) i++;
        return i == q.Length && q.Length >= 3 ? 15 : 0;
    }

    private void BuildResults(string q)
    {
        var lq = q.ToLowerInvariant();
        var items = new List<(int score, LaunchItem item)>();
        var now = DateTime.Now;
        if (ReminderParser.TryParse(q, now, out var when, out var what, out var isTimer, out var repeat))
        {
            var label = what.Length > 0 ? what : (isTimer ? L.T("Waktunya habis", "Time's up") : L.T("Pengingat", "Reminder"));
            var rep = repeat.Length > 0 ? Reminders.RepeatText(new Reminder { When = when.ToUniversalTime(), Repeat = repeat }) : "";
            var first = repeat.Length > 0 ? L.T(", mulai ", ", starting ") + Reminders.WhenText(when, now) : "";
            items.Add((1000, new LaunchItem
            {
                Name = repeat.Length > 0
                    ? L.T($"Ingatkan {rep} pukul {when:HH.mm}", $"Remind me {rep} at {when:HH:mm}")
                    : L.T($"Ingatkan {Reminders.WhenText(when, now)}", $"Remind me {Reminders.WhenText(when, now)}"),
                Kind = "remind",
                Subtitle = L.T($"{label}{first}, {Reminders.InText(when - now)}. Tekan Enter untuk memasang.", $"{label}{first}, {Reminders.InText(when - now)}. Press Enter to set it."),
                Path = what, Data = (when, repeat),
            }));
        }
        else if (Notes.TryParse(q, out var noteText))
            items.Add((1000, new LaunchItem { Name = L.T("Catat: ", "Note: ") + noteText, Kind = "note", Subtitle = L.T("Tekan Enter untuk menyimpan. Catatan tampil di kalender.", "Press Enter to save it. Notes show in the calendar."), Path = noteText }));
        else if (Units.TryConvert(q, out var conv, out var convFrom))
            items.Add((1000, new LaunchItem { Name = "= " + conv, Kind = "convert", Subtitle = L.T($"{convFrom}. Tekan Enter untuk menyalin hasilnya.", $"{convFrom}. Press Enter to copy the result."), Path = conv }));
        else if (WorldClock.TryAnswer(q, DateTime.UtcNow, out var city, out var cityTime, out var cityDetail))
        {
            bool pinned = Settings.Current.WorldClocks.Contains(city, StringComparer.OrdinalIgnoreCase);
            var hint = pinned ? L.T(" Sudah ada di kalender, Enter untuk melepasnya.", " It's in the calendar, Enter removes it.") : L.T(" Enter untuk menampilkannya di kalender.", " Enter shows it in the calendar.");
            items.Add((1000, new LaunchItem { Name = L.T($"{cityTime} di {city}", $"{cityTime} in {city}"), Kind = "clock", Subtitle = cityDetail + "." + hint, Path = city }));
        }
        else if (Calc.TryEval(q, out var v))
            items.Add((1000, new LaunchItem { Name = "= " + Calc.Format(v), Kind = "calc", Subtitle = L.T("Tekan Enter untuk menyalin hasilnya", "Press Enter to copy the result"), Path = Calc.Format(v) }));
        if (items.Count == 0 && DeviceAnswer(q, lq) is { } dev) items.Add((1000, dev));
        if (items.Count == 0 && lq is "pengingat" or "reminders" or "daftar pengingat")
        {
            int ri = 0;
            foreach (var r in Reminders.All)
            {
                var rp = Reminders.RepeatText(r);
                var w = r.When.ToLocalTime();
                var armed = _armedCmd == "rem:" + r.GetHashCode();
                items.Add((990 - ri++, new LaunchItem
                {
                    Name = r.Text.Length > 0 ? r.Text : L.T("Pengingat", "Reminder"), Kind = "remitem", Data = r, Glyph = "bell", Path = "rem:" + r.GetHashCode(),
                    Subtitle = armed ? L.T("Tekan Enter sekali lagi untuk membatalkannya.", "Press Enter again to cancel it.")
                        : $"{Reminders.WhenText(w, now)}, {Reminders.InText(w - now)}" + (rp.Length > 0 ? $", {rp}" : "") + L.T(". Enter dua kali untuk membatalkan.", ". Enter twice to cancel."),
                }));
            }
            if (ri == 0) items.Add((990, new LaunchItem { Name = L.T("Belum ada pengingat", "No reminders yet"), Kind = "example", Path = L.T("ingatkan 10 menit lagi ", "remind me in 10 min "), Subtitle = L.T("Pilih untuk mencoba memasang satu.", "Pick this to try setting one.") }));
        }
        if (items.Count == 0)
        {
            int ai = 0;
            foreach (var a in Commands.Answer(q, now, Clips.Items.FirstOrDefault()))
            {
                var item = a;
                if (a.Kind == "power" && _armedCmd == a.Path)
                    item = new LaunchItem { Name = a.Name, Kind = a.Kind, Path = a.Path, Glyph = a.Glyph, Subtitle = L.T("Tekan Enter sekali lagi untuk melanjutkan, atau Esc untuk batal.", "Press Enter once more to go ahead, or Esc to cancel.") };
                items.Add((1000 - ai++, item));
            }
        }
        foreach (var a in _apps)
        {
            int s = Score(a.Name, "", lq);
            // Aplikasi yang sering dibuka naik sedikit, tapi tidak mengalahkan nama yang persis cocok.
            if (s > 0) items.Add((s + 10 + Math.Min(Uses(a), 12) * 2, a));
        }
        bool askClips = lq is "salin" or "salinan" or "clip" or "clipboard" or "papan klip" or "tempel" or "paste";
        int ci = 0;
        foreach (var c in Clips.Items)
        {
            ci++;
            if (askClips) items.Add((90 - ci, ClipItem(c)));
            else if (lq.Length >= 3 && c.Contains(q, StringComparison.OrdinalIgnoreCase)) items.Add((28 - ci, ClipItem(c)));
        }
        if (lq.Length >= 2)
        {
            var fnow = DateTime.Now;
            int fi = 0;
            foreach (var f in RecentFiles.Get())
            {
                fi++;
                int s = Score(System.IO.Path.GetFileNameWithoutExtension(f.Name), System.IO.Path.GetExtension(f.Name).TrimStart('.'), lq);
                // File yang lebih baru sedikit lebih atas, tapi aplikasi dengan nama yang sama tetap menang.
                if (s > 0) items.Add((s - 4 - Math.Min(fi, 20) / 5, FileItem(f, fnow)));
            }
        }
        bool askNotes = lq is "catatan" or "catat" or "notes" or "note";
        if (askNotes)
        {
            int ni = 0;
            foreach (var n in Notes.All) items.Add((90 - ++ni, new LaunchItem { Name = n.Text, Kind = "noteitem", Subtitle = L.T("Catatan. Enter untuk menyalin, klik kanan untuk menghapus.", "Note. Enter to copy, right-click to delete."), Path = n.Text, Data = n }));
        }
        foreach (var (name, uri, keys) in WinSettings)
        {
            int s = Score(name, keys, lq);
            if (s > 0) items.Add((s, new LaunchItem { Name = name, Path = uri, Kind = "setting", Subtitle = L.T("Pengaturan Windows", "Windows settings") }));
        }
        if (lq.Length >= 3)
            foreach (var (page, id, en, keys) in Commands.BarSettings)
            {
                // "byte bar" atau nama halamannya selalu cocok; kata lain harus cukup kuat supaya tidak berisik.
                int s = lq.Contains("byte") ? 70 : Score(L.T(id, en), keys, lq);
                if (s >= 35) items.Add((s - 6, new LaunchItem { Name = L.T($"Byte Bar: {id}", $"Byte Bar: {en}"), Path = page, Kind = "barsetting", Subtitle = L.T("Pengaturan Byte Bar", "Byte Bar settings") }));
            }
        // Kalau sudah ada yang cocok kuat, buang tebakan yang lemah supaya daftarnya tidak berisik.
        int best = items.Count == 0 ? 0 : items.Max(x => x.score);
        if (best >= 55) items.RemoveAll(x => x.score < 30);
        var top = items.OrderByDescending(x => x.score).ThenBy(x => x.item.Name, StringComparer.OrdinalIgnoreCase).Take(9).Select(x => x.item).ToList();
        if (top.Count > 0)
        {
            var firstHead = top[0].Kind switch { "calc" or "convert" or "info" or "secret" => L.T("Hasil", "Result"), "power" or "device" => L.T("Perintah", "Command"), "remitem" => L.T("Pengingat", "Reminders"), "web" or "open" => L.T("Buka", "Open"), "remind" => L.T("Pengingat", "Reminder"), "clock" => L.T("Jam dunia", "World clock"), "note" or "noteitem" => L.T("Catatan", "Notes"), "clip" when askClips => L.T("Baru disalin", "Recently copied"), _ => L.T("Paling cocok", "Best match") };
            _body.Children.Add(Ui.Head(firstHead));
            _body.Children.Add(Row(top[0], true));
            foreach (var grp in top.Skip(1).GroupBy(GroupName).OrderBy(g => g.Key == firstHead ? -1 : g.Key == L.T("Aplikasi", "Apps") ? 0 : 1))
            {
                if (grp.Key != firstHead)
                {
                    var h = Ui.Head(grp.Key); h.Margin = new Thickness(6, 12, 0, 6);
                    _body.Children.Add(h);
                }
                foreach (var it in grp) _body.Children.Add(Row(it, true));
            }
        }
        else _body.Children.Add(new TextBlock
        {
            Text = L.T($"Tidak ada aplikasi bernama \"{q}\". Coba cari di web, atau ketik ? untuk melihat yang bisa diketik.", $"No app called \"{q}\". Try the web, or type ? to see what you can type."), FontSize = 13, Foreground = new SolidColorBrush(Tone.Ash),
            Margin = new Thickness(12, 6, 0, 8), TextWrapping = TextWrapping.Wrap,
        });
        var web = new LaunchItem { Name = L.T($"Cari \"{q}\" di {Settings.Current.SearchEngine}", $"Search {Settings.Current.SearchEngine} for \"{q}\""), Kind = "web", Path = Commands.SearchUrl(q), Subtitle = L.T("Buka di browser", "Opens in your browser") };
        var wh = Ui.Head("Web"); wh.Margin = new Thickness(6, 12, 0, 6);
        _body.Children.Add(wh);
        _body.Children.Add(Row(web, true));
        _body.Children.Add(new TextBlock
        {
            Text = L.T("Panah atas dan bawah untuk memilih, Enter untuk membuka, Esc untuk menghapus pencarian.", "Up and down to pick, Enter to open, Esc to clear the search."),
            FontSize = 11.5, Foreground = new SolidColorBrush(Tone.WithAlpha(Tone.Ash, 0.75)), Margin = new Thickness(12, 18, 0, 0), TextWrapping = TextWrapping.Wrap,
        });
    }

    private static readonly System.Text.RegularExpressions.Regex VolRx = new(@"^(?:volume|vol|suara)\s+(?<n>\d{1,3})\s*%?$", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
    private static readonly System.Text.RegularExpressions.Regex BrightRx = new(@"^(?:kecerahan|terang layar|brightness)\s+(?<n>\d{1,3})\s*%?$", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
    private static readonly System.Text.RegularExpressions.Regex FocusRx = new(@"^(?:fokus|focus)\s+(?<n>\d{1,3})(?:\s*(?:menit|mnt|min|minutes?))?$", System.Text.RegularExpressions.RegexOptions.IgnoreCase);

    /// <summary>Jawaban yang memakai keadaan komputer: volume, kecerahan, tema, folder, fokus, cuaca, baterai.</summary>
    private LaunchItem? DeviceAnswer(string q, string lq)
    {
        LaunchItem Do(string name, string sub, string key, string glyph) => new() { Name = name, Subtitle = sub, Kind = "device", Path = key, Glyph = glyph };
        var m = VolRx.Match(lq);
        if (m.Success && int.Parse(m.Groups["n"].Value) is int v && v <= 100)
            return Do(L.T($"Atur volume ke {v}%", $"Set volume to {v}%"), L.T($"Sekarang {(int)Math.Round(_src.Status.Volume * 100)}%. Tekan Enter.", $"Now {(int)Math.Round(_src.Status.Volume * 100)}%. Press Enter."), "vol:" + v, "music");
        if (lq is "bisu" or "mute" or "bisukan" or "senyap")
            return Do(L.T("Bisukan suara", "Mute"), L.T("Tekan Enter. Ketik bunyikan untuk menyalakannya lagi.", "Press Enter. Type unmute to turn it back on."), "mute", "music");
        if (lq is "bunyikan" or "unmute" or "nyalakan suara")
            return Do(L.T("Nyalakan suara", "Unmute"), L.T("Tekan Enter.", "Press Enter."), "unmute", "music");
        m = BrightRx.Match(lq);
        if (m.Success && int.Parse(m.Groups["n"].Value) is int b && b <= 100)
            return _src.Brightness == null
                ? Do(L.T("Kecerahan tidak bisa diatur di sini", "Brightness can't be set here"), L.T("Layar ini tidak mengizinkan Windows mengatur kecerahannya. Pakai tombol di monitor.", "This screen doesn't let Windows change its brightness. Use the monitor's buttons."), "", "sun")
                : Do(L.T($"Atur kecerahan ke {b}%", $"Set brightness to {b}%"), L.T($"Sekarang {_src.Brightness}%. Tekan Enter.", $"Now {_src.Brightness}%. Press Enter."), "bright:" + b, "sun");
        if (lq is "mode gelap" or "dark mode" or "tema gelap")
            return Do(L.T("Pakai mode gelap", "Use dark mode"), L.T("Tema Windows jadi gelap. Tekan Enter.", "Windows switches to dark. Press Enter."), "dark", "moon");
        if (lq is "mode terang" or "light mode" or "tema terang")
            return Do(L.T("Pakai mode terang", "Use light mode"), L.T("Tema Windows jadi terang. Tekan Enter.", "Windows switches to light. Press Enter."), "light", "sun");
        if (lq is "tampilkan desktop" or "show desktop" or "sembunyikan jendela")
            return Do(L.T("Tampilkan desktop", "Show desktop"), L.T("Sembunyikan semua jendela. Tekan Enter.", "Hides every window. Press Enter."), "desktop", "desktop");
        if (lq is "tangkap layar" or "screenshot" or "snip" or "potong layar")
            return Do(L.T("Tangkap sebagian layar", "Snip part of the screen"), L.T("Pilih bagian layar, hasilnya tersalin. Tekan Enter.", "Pick part of the screen and it's copied. Press Enter."), "snip", "snip");
        (string folder, string id, string en)? f = lq switch
        {
            "unduhan" or "downloads" or "download" or "folder unduhan" => ("downloads", "Unduhan", "Downloads"),
            "dokumen" or "documents" or "folder dokumen" => ("documents", "Dokumen", "Documents"),
            "gambar" or "pictures" or "foto" or "folder gambar" => ("pictures", "Gambar", "Pictures"),
            "musik" or "music" or "folder musik" => ("music", "Musik", "Music"),
            "video" or "videos" or "folder video" => ("videos", "Video", "Videos"),
            "folder desktop" => ("desktopdir", "Desktop", "Desktop"),
            _ => null,
        };
        if (f is { } ff) return Do(L.T($"Buka folder {ff.id}", $"Open {ff.en}"), L.T("Folder di komputer ini", "A folder on this PC"), "folder:" + ff.folder, "folder");
        m = FocusRx.Match(lq);
        if (m.Success && int.Parse(m.Groups["n"].Value) is int fm && fm is >= 1 and <= 240)
            return Do(L.T($"Mulai fokus {fm} menit", $"Focus for {fm} minutes"), L.T("Jam di bar menghitung mundur dan aplikasi yang minta perhatian ditahan dulu. Tekan Enter.", "The clock counts down and apps asking for attention wait. Press Enter."), "focus:" + fm, "timer");
        if (lq is "berhenti fokus" or "stop fokus" or "stop focus" or "selesai fokus" && FocusTimer.Running)
            return Do(L.T("Hentikan fokus", "Stop focus"), L.T($"Sisa {FocusTimer.LeftText}. Tekan Enter.", $"{FocusTimer.LeftText} left. Press Enter."), "focusstop", "timer");
        if (lq is "cuaca" or "weather" or "cuaca hari ini" or "suhu")
        {
            var w = Weather.Current;
            if (w == null) return Do(L.T("Cuaca belum tersedia", "No weather yet"), Weather.Note.Length > 0 ? Weather.Note : L.T("Nyalakan cuaca di Pengaturan > Perilaku.", "Turn on weather in Settings > Behavior."), "", "cloud");
            return new LaunchItem { Name = $"{Weather.Deg(w.Temp)} {Weather.Label(w.Code).ToLower(L.Culture)}", Subtitle = Weather.Summary(w) + L.T(". Enter membuka kalender dan perkiraannya.", ". Enter opens the calendar and forecast."), Kind = "device", Path = "calendar", Glyph = "cloud" };
        }
        // Ganti pengaturan Byte Bar langsung dari Start.
        var cur = Settings.Current;
        LaunchItem Set(string name, string key) => Do(name, L.T("Pengaturan Byte Bar. Tekan Enter, dan bisa dikembalikan dengan cara yang sama.", "A Byte Bar setting. Press Enter; you can switch it back the same way."), "set:" + key, "gear");
        // "widget jam", "widget cuaca": tampilkan atau sembunyikan widget desktop.
        if (lq.StartsWith("widget ") || lq.StartsWith("widgets "))
        {
            var wk = lq[(lq.IndexOf(' ') + 1)..].Trim();
            var kind = DeskWidgets.Kinds.FirstOrDefault(k => k.Key == wk || k.Id.ToLowerInvariant() == wk || k.En.ToLowerInvariant() == wk);
            if (kind != null)
                return Set(DeskWidgets.Has(kind.Key) ? L.T("Tutup widget ", "Close the widget ") + DeskWidgets.Label(kind).ToLower(L.Culture) : L.T("Tampilkan widget ", "Show the widget ") + DeskWidgets.Label(kind).ToLower(L.Culture) + L.T(" di desktop", " on the desktop"), "widget=" + kind.Key);
        }
        if (lq is "widget" or "widgets" or "widget desktop")
            return Do(L.T("Atur widget desktop", "Manage desktop widgets"), L.T("Jam, kalender, cuaca, sistem, jaringan, koneksi, baterai, penyimpanan, lagu, volume, waktu nyala, pintasan, catatan.", "Clock, calendar, weather, system, network, connections, battery, storage, music, volume, uptime, shortcuts, notes."), "settings:widgets", "widgets");
        switch (lq)
        {
            case "bar di atas": case "bar atas": case "pindah bar ke atas": case "bar di bawah": case "bar bawah": case "pindah bar ke bawah": case "posisi bar": case "bar on top": case "bar at bottom":
                return Set(cur.Top ? L.T("Pindahkan bar ke bawah layar", "Move the bar to the bottom") : L.T("Pindahkan bar ke atas layar", "Move the bar to the top"), "edge");
            case "bar di kiri": case "bar kiri": case "pindah bar ke kiri": case "bar on the left":
                return Set(L.T("Pindahkan bar ke kiri layar", "Move the bar to the left"), "edge=Kiri");
            case "bar di kanan": case "bar kanan": case "pindah bar ke kanan": case "bar on the right":
                return Set(L.T("Pindahkan bar ke kanan layar", "Move the bar to the right"), "edge=Kanan");
            case "perbesar ikon": case "efek dock": case "dock": case "magnify": case "zoom ikon":
                return Set(cur.Magnify > 0 ? L.T("Matikan pembesaran ikon", "Turn off icon magnification") : L.T("Perbesar ikon di bawah kursor seperti dock", "Magnify icons under the pointer like a dock"), "magnify");
            case "bar transparan": case "transparan": case "transparent bar": case "bar pekat":
                return Set(cur.BarOpacity < 100 ? L.T("Buat bar pekat lagi", "Make the bar solid again") : L.T("Buat bar sedikit tembus pandang", "Make the bar see-through"), "opacity");
            case "sembunyi otomatis": case "auto hide": case "autohide":
                return Set(cur.AutoHide ? L.T("Matikan sembunyi otomatis", "Turn off auto-hide") : L.T("Nyalakan sembunyi otomatis", "Turn on auto-hide"), "autohide");
            case "jam detik": case "tampilkan detik": case "detik": case "show seconds":
                return Set(cur.ShowSeconds ? L.T("Sembunyikan detik di jam", "Hide seconds") : L.T("Tampilkan detik di jam", "Show seconds"), "seconds");
            case "jam 12 jam": case "12 jam": case "12 hour": case "jam 24 jam": case "24 jam": case "24 hour":
                return Set(cur.Clock12 ? L.T("Pakai jam 24 jam", "Use a 24-hour clock") : L.T("Pakai jam 12 jam", "Use a 12-hour clock"), "clock12");
            case "tanggal di bar": case "tampilkan tanggal": case "show date":
                return Set(cur.ShowDate ? L.T("Sembunyikan tanggal di bar", "Hide the date on the bar") : L.T("Tampilkan tanggal di bar", "Show the date on the bar"), "date");
            case "bahasa inggris": case "english": case "bahasa english":
                return Set(L.T("Ganti tampilan ke bahasa Inggris", "Use English"), "lang=" + L.En);
            case "bahasa indonesia": case "indonesian": case "indonesia":
                return Set(L.T("Pakai bahasa Indonesia", "Switch to Indonesian"), "lang=" + L.Id);
            case "gaya penuh": case "bar penuh": case "full bar":
                return Set(L.T("Bar selebar layar", "Full-width bar"), "style=Penuh");
            case "gaya mengambang": case "bar mengambang": case "floating bar":
                return Set(L.T("Bar mengambang di tengah", "Floating bar"), "style=Mengambang");
            case "ikon kecil": case "small icons": return Set(L.T("Ikon kecil di bar", "Small icons"), "icons=Kecil");
            case "ikon normal": case "normal icons": return Set(L.T("Ikon normal di bar", "Normal icons"), "icons=Normal");
            case "ikon besar": case "large icons": case "big icons": return Set(L.T("Ikon besar di bar", "Large icons"), "icons=Besar");
            case "tanpa gerak": case "matikan animasi": case "no animation": return Set(L.T("Matikan gerak", "Turn off motion"), "motion=Mati");
            case "gerak lembut": case "nyalakan animasi": return Set(L.T("Pakai gerak lembut", "Gentle motion"), "motion=Lembut");
            case "kosongkan papan klip": case "bersihkan papan klip": case "clear clipboard":
                return Do(L.T("Kosongkan papan klip", "Clear the clipboard"), L.T("Isi papan klip dan riwayat salinan Byte Bar dihapus. Tekan Enter.", "Empties the clipboard and Byte Bar's copy history. Press Enter."), "clearclip", "copy");
            case "hapus riwayat salinan": case "clear copy history":
                return Do(L.T("Hapus riwayat salinan", "Clear copy history"), L.T($"{Clips.Items.Count} salinan di Start dihapus. Tekan Enter.", $"Removes {Clips.Items.Count} copies from Start. Press Enter."), "clearhistory", "copy");
            case "pembersihan disk": case "bersihkan disk": case "disk cleanup": case "bersihkan sampah":
                return Do(L.T("Buka Pembersihan Disk", "Open Disk Cleanup"), L.T("Alat Windows untuk menghapus file sementara. Kamu memilih sendiri yang dihapus.", "Windows' tool for removing temporary files. You choose what goes."), "uri:cleanmgr.exe", "folder");
            case "pengaturan byte bar": case "byte bar settings": case "setelan byte bar":
                return Do(L.T("Buka Pengaturan Byte Bar", "Open Byte Bar settings"), L.T("Tekan Enter.", "Press Enter."), "settings", "gear");
        }
        var am = System.Text.RegularExpressions.Regex.Match(lq, @"^(?:aksen|warna aksen|accent)\s+(?<c>.+)$");
        if (am.Success)
        {
            var want = am.Groups["c"].Value.Trim();
            var hit = Tone.Accents.FirstOrDefault(a => string.Equals(a.name, want, StringComparison.OrdinalIgnoreCase) || string.Equals(Tone.AccentLabel(a.name), want, StringComparison.OrdinalIgnoreCase)
                || (want is "windows" or "ikut windows" or "otomatis" && a.name == Tone.FollowWindows));
            if (hit.name != null) return Set(L.T($"Warna aksen {Tone.AccentLabel(hit.name)}", $"{Tone.AccentLabel(hit.name)} accent"), "accent=" + hit.name);
        }
        if (lq is "baterai" or "battery" or "batre")
        {
            var st = _src.Status;
            if (!st.HasBattery) return Do(L.T("Tidak ada baterai", "No battery"), L.T("Komputer ini memakai listrik langsung.", "This PC runs on mains power."), "", "bolt");
            var left = st.BatteryMinutes > 0 && !st.Charging ? L.T($", sisa sekitar {Commands.Span(TimeSpan.FromMinutes(st.BatteryMinutes))}", $", about {Commands.Span(TimeSpan.FromMinutes(st.BatteryMinutes))} left") : "";
            return Do(L.T($"Baterai {st.Battery}%", $"Battery {st.Battery}%"), (st.Charging ? L.T("Sedang diisi", "Charging") : L.T("Tidak diisi", "Not charging")) + left + L.T(". Enter membuka pengaturan baterai.", ". Enter opens battery settings."), "uri:ms-settings:batterysaver", "bolt");
        }
        return null;
    }

    /// <summary>Sapaan dan ringkasan singkat hari ini di atas beranda Start.</summary>
    private Control Greeting()
    {
        var now = DateTime.Now;
        int h = now.Hour;
        var part = h is >= 4 and < 11 ? L.T("pagi", "morning") : h is >= 11 and < 15 ? L.T("siang", "afternoon") : h is >= 15 and < 18 ? L.T("sore", "afternoon") : L.T("malam", "evening");
        var name = (_src.UserName ?? "").Trim();
        int sp = name.IndexOf(' ');
        if (sp > 0) name = name[..sp];
        var hello = name.Length > 0 ? L.T($"Selamat {part}, {name}", $"Good {part}, {name}") : L.T($"Selamat {part}", $"Good {part}");
        // Ucapan khusus di hari besar.
        var wish = (now.Month, now.Day) switch
        {
            (12, 25) => L.T("Selamat Hari Natal", "Merry Christmas"),
            (1, 1) => L.T("Selamat Tahun Baru", "Happy New Year"),
            (8, 17) => L.T("Dirgahayu Indonesia", "Happy Independence Day"),
            _ => null,
        };
        if (wish != null && Settings.Current.ShowHolidays) hello = name.Length > 0 ? $"{wish}, {name}" : wish;
        var bits = new List<string>();
        var w = Weather.Current;
        if (w != null && Settings.Current.WeatherOn)
            bits.Add($"{Weather.Deg(w.Temp)} {Weather.Label(w.Code).ToLower(L.Culture)}" + (w.Place.Length > 0 ? L.T($" di {w.Place}", $" in {w.Place}") : ""));
        if (Settings.Current.ShowHolidays)
        {
            var hol = Holidays.On(now.Date);
            var holTomorrow = Holidays.On(now.Date.AddDays(1));
            if (hol != null) bits.Add(L.T($"hari ini {hol}", $"today is {hol}"));
            else if (holTomorrow != null) bits.Add(L.T($"besok {holTomorrow}", $"{holTomorrow} is tomorrow"));
        }
        var next = Reminders.All.FirstOrDefault();
        if (next != null)
            bits.Add(L.T($"pengingat berikutnya {Reminders.WhenText(next.When.ToLocalTime(), now)}", $"next reminder {Reminders.WhenText(next.When.ToLocalTime(), now)}") + (next.Text.Length > 0 ? ": " + next.Text : ""));
        else if (Notes.All.Count > 0)
            bits.Add(L.T($"{Notes.All.Count} catatan menunggu", $"{Notes.All.Count} notes waiting"));
        if (FocusTimer.Running) bits.Add(L.T($"fokus {FocusTimer.LeftText} lagi", $"focus, {FocusTimer.LeftText} left"));
        var sub = bits.Count == 0 ? now.ToString("dddd, d MMMM", L.Culture) : string.Join(L.T(", ", ", "), bits);
        if (sub.Length > 0) sub = char.ToUpper(sub[0], L.Culture) + sub[1..] + ".";
        var st = new StackPanel { Spacing = 2, Margin = new Thickness(6, 0, 0, 16) };
        st.Children.Add(Ui.Text(hello, 19, FontWeight.SemiBold));
        var subT = Ui.Text(sub, 12.5, null, Tone.Muted);
        subT.TextTrimming = TextTrimming.CharacterEllipsis;
        st.Children.Add(subT);
        return st;
    }

    private static readonly (string q, string id, string en)[] Examples =
    {
        ("ingatkan 10 menit lagi angkat jemuran", "Pengingat yang muncul di atas jam", "A reminder that pops up above the clock"),
        ("ingatkan setiap hari jam 7 minum obat", "Pengingat berulang, juga tiap Senin atau tiap tanggal 25", "A repeating reminder, also every Monday or monthly"),
        ("ingatkan 25 desember jam 9 telepon nenek", "Pengingat di tanggal tertentu", "A reminder on a set date"),
        ("timer 5 menit", "Hitung mundur singkat", "A short countdown"),
        ("catat beli kado ibu", "Catatan yang tampil di kalender", "A note that shows in the calendar"),
        ("berapa hari lagi 17 agustus", "Hitung hari, juga \"100 hari lagi\" dan \"hari apa 1 mei\"", "Count days, also \"100 days from now\""),
        ("5 km ke mil", "Ubah satuan, juga suhu, berat, tekanan, dan ukuran file", "Convert units, also temperature, weight, pressure and file size"),
        ("jam tokyo", "Jam di kota lain. Enter menyematkannya di kalender", "Another city's time. Enter pins it to the calendar"),
        ("15% dari 200", "Hitung, juga akar dan faktorial. Enter menyalin hasilnya", "Do math, also roots and factorials. Enter copies the answer"),
        ("#3d8bfd", "Lihat warna dari kode heksa atau rgb()", "Preview a hex or rgb() colour"),
        ("sandi", "Sandi acak yang kuat, tidak masuk riwayat salinan", "A strong random password, kept out of copy history"),
        ("yt lagu santai", "Cari di YouTube. Juga g, w (Wikipedia), maps, dan terjemah", "Search YouTube. Also g, w (Wikipedia), maps and translate"),
        ("salin", "Teks yang baru kamu salin", "Text you copied recently"),
        ("ip", "Alamat IP, juga \"menyala\" untuk lama komputer menyala", "Your IP address, also \"uptime\""),
        ("kunci", "Kunci, tidur, mulai ulang, atau matikan komputer", "Lock, sleep, restart or shut down"),
        ("volume 30", "Atur volume, kecerahan, mode gelap, atau mulai fokus 40 menit", "Set volume, brightness, dark mode, or focus for 40 minutes"),
        ("terbilang 1500000", "Angka jadi kata-kata, misalnya untuk kuitansi", "A number in words"),
        ("diskon 30% 250000", "Harga setelah diskon, juga pajak dan bagi rata", "Price after a discount, also tax and splitting a bill"),
        ("umur 17 agustus 1995", "Umur dan ulang tahun berikutnya", "Age and next birthday"),
        ("ingatkan nanti malam telepon ibu", "Pengingat dengan pagi, siang, sore, malam, atau minggu depan", "Reminders for this evening, tomorrow morning or next week"),
        ("pengingat", "Semua pengingat yang menunggu", "Every reminder that's waiting"),
        ("ingatkan setiap 2 jam minum air", "Pengingat berkala, juga tiap akhir pekan dan tiap tahun", "Recurring reminders, also every weekend or every year"),
        ("cicilan 12 juta 12 bulan 10%", "Cicilan per bulan, juga bunga, zakat, tip, dan biaya bensin", "Monthly loan payment, also interest, tips and fuel cost"),
        ("weton 17 agustus 1945", "Hari dan pasaran Jawa, juga fase bulan", "Javanese day, also the moon phase"),
        ("3 jam lagi", "Jam berapa nanti, dan berapa lama lagi sampai jam tertentu", "What time it will be, and how long until a time"),
        ("aksen biru", "Ubah pengaturan Byte Bar langsung dari Start", "Change Byte Bar settings right from Start"),
        ("bluetooth", "Langsung ke halaman Pengaturan Windows", "Jump to a Windows settings page"),
    };

    private void BuildHelp()
    {
        _body.Children.Add(Ui.Head(L.T("Yang bisa kamu ketik di Start", "What you can type in Start")));
        foreach (var (q, id, en) in Examples)
        {
            var it = new LaunchItem
            {
                Name = L.English ? EnglishExample(q) : q, Kind = "example", Subtitle = L.T(id, en),
                Path = L.English ? EnglishExample(q) : q,
            };
            _body.Children.Add(Row(it, true));
        }
        _body.Children.Add(new TextBlock
        {
            Text = L.T("Pilih salah satu untuk mencobanya. Nama aplikasi dan file juga bisa langsung diketik.", "Pick one to try it. You can also type any app or file name."),
            FontSize = 11.5, Foreground = new SolidColorBrush(Tone.WithAlpha(Tone.Ash, 0.75)), Margin = new Thickness(12, 18, 0, 0), TextWrapping = TextWrapping.Wrap,
        });
    }

    private static string EnglishExample(string q) => q switch
    {
        "ingatkan 10 menit lagi angkat jemuran" => "remind me in 10 min to bring in the laundry",
        "timer 5 menit" => "timer 5 min",
        "catat beli kado ibu" => "note buy mom a gift",
        "5 km ke mil" => "5 km to mi",
        "jam tokyo" => "time in tokyo",
        "salin" => "clip",
        "catatan" => "notes",
        "ingatkan setiap hari jam 7 minum obat" => "remind me every day at 7am take medicine",
        "ingatkan 25 desember jam 9 telepon nenek" => "remind me 25 december at 9am call grandma",
        "berapa hari lagi 17 agustus" => "days until 17 august",
        "15% dari 200" => "15% of 200",
        "sandi" => "password",
        "yt lagu santai" => "yt chill music",
        "kunci" => "lock",
        "terbilang 1500000" => "in words 1500000",
        "diskon 30% 250000" => "250000 off 30%",
        "umur 17 agustus 1995" => "age 17 august 1995",
        "ingatkan nanti malam telepon ibu" => "remind me tonight call mom",
        "pengingat" => "reminders",
        "ingatkan setiap 2 jam minum air" => "remind me every 2 hours drink water",
        "cicilan 12 juta 12 bulan 10%" => "loan 12000000 12 months 10%",
        "3 jam lagi" => "3 hours from now",
        "aksen biru" => "accent blue",
        _ => q,
    };

    private static string GroupName(LaunchItem x) => x.Kind switch
    {
        "setting" => L.T("Pengaturan", "Settings"),
        "clip" => L.T("Baru disalin", "Recently copied"),
        "noteitem" => L.T("Catatan", "Notes"),
        "file" => L.T("File terbaru", "Recent files"),
        "barsetting" => L.T("Pengaturan", "Settings"),
        "info" or "secret" or "calc" or "convert" => L.T("Hasil", "Result"),
        "web" or "open" => L.T("Buka", "Open"),
        "power" or "device" => L.T("Perintah", "Command"),
        "remitem" => L.T("Pengingat", "Reminders"),
        _ => L.T("Aplikasi", "Apps"),
    };

    private static LaunchItem FileItem(RecentFiles.Item f, DateTime now) => new()
    {
        Name = f.Name, Kind = "file", Path = f.Path,
        Subtitle = $"{RecentFiles.Kind(f.Name)}, {L.T("dibuka", "opened")} {RecentFiles.Ago(f.When, now)}",
    };

    private static LaunchItem ClipItem(string c) => new()
    {
        Name = Clips.Preview(c), Kind = "clip", Path = c,
        Subtitle = c.Length > 70 || c.Contains('\n') ? L.T($"{c.Length} karakter. Klik untuk menyalin lagi.", $"{c.Length} characters. Click to copy it again.") : L.T("Klik untuk menyalin lagi", "Click to copy it again"),
    };

    private Control Tile(LaunchItem it)
    {
        var sp = new StackPanel { Spacing = 7, HorizontalAlignment = HorizontalAlignment.Center };
        sp.Children.Add(new Image { Source = _src.GetIcon(it.IconSource), Width = 36, Height = 36, HorizontalAlignment = HorizontalAlignment.Center });
        sp.Children.Add(new TextBlock
        {
            Text = it.Name, FontSize = 11.5, TextAlignment = TextAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis,
            MaxWidth = 84, HorizontalAlignment = HorizontalAlignment.Center, Foreground = new SolidColorBrush(Color.Parse("#EDEDE8")),
        });
        var b = new Border { Classes = { "row" }, Width = 92, Height = 84, Padding = new Thickness(4, 12, 4, 6), Child = sp };
        Hook(b, it);
        return b;
    }

    private Border Row(LaunchItem it, bool selectable)
    {
        var g = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto") };
        Control icon = it.Kind switch
        {
            "calc" => Badge("calc"),
            "convert" => Badge("ruler"),
            "remind" => Badge("bell"),
            "clip" => Badge("copy"),
            "example" => Badge("sparkle"),
            "file" => Badge(RecentFiles.Kind(it.Name) == L.T("Gambar", "Image") ? "image" : "doc"),
            "note" or "noteitem" => Badge("doc"),
            "clock" => Badge("clock"),
            "setting" => Badge(it.Path.StartsWith("ms-settings") ? "gear" : "window"),
            "web" or "open" or "info" or "secret" or "power" when it.Glyph is { } gl && gl.StartsWith("color:") => Swatch(gl[6..]),
            "web" or "open" or "info" or "secret" or "power" or "device" or "remitem" when it.Glyph != null => Badge(it.Glyph!),
            "web" => Badge("globe"),
            "barsetting" => Badge("gear"),
            _ => new Image { Source = _src.GetIcon(it.IconSource), Width = 28, Height = 28 },
        };
        g.Children.Add(icon);
        var t = new StackPanel { Margin = new Thickness(12, 0, 8, 0), VerticalAlignment = VerticalAlignment.Center };
        bool big = it.Kind is "calc" or "convert" or "clock" or "remind" or "info" or "secret";
        t.Children.Add(Ui.Text(it.Name, big ? 17 : 13.5, big ? FontWeight.Bold : FontWeight.Medium));
        if (it.Subtitle != null) t.Children.Add(Ui.Text(it.Subtitle, 11.5, null, Tone.Muted));
        Grid.SetColumn(t, 1);
        g.Children.Add(t);
        if (selectable)
        {
            var hint = new Border
            {
                Background = new SolidColorBrush(Color.FromArgb(24, 255, 255, 255)), CornerRadius = new CornerRadius(6), Padding = new Thickness(7, 2),
                Child = Ui.Text("Enter", 11, FontWeight.Medium, Tone.Muted), VerticalAlignment = VerticalAlignment.Center, Opacity = 0,
            };
            Grid.SetColumn(hint, 2);
            g.Children.Add(hint);
        }
        var b = new Border { Classes = { "row" }, Padding = new Thickness(10, 7), Child = g };
        Hook(b, it);
        if (selectable)
        {
            int idx = _results.Count;
            _results.Add((b, it));
            b.PointerEntered += (_, _) => { _sel = idx; Highlight(); };
        }
        return b;
    }

    private static Control Swatch(string hex)
    {
        Color c;
        try { c = Color.Parse(hex); } catch { c = Colors.Gray; }
        return new Border { Width = 28, Height = 28, CornerRadius = new CornerRadius(8), Background = new SolidColorBrush(c), BorderBrush = new SolidColorBrush(Tone.Hair(0.18)), BorderThickness = new Thickness(1) };
    }

    private static Control Badge(string glyph) => new Border
    {
        Width = 28, Height = 28, CornerRadius = new CornerRadius(8), Background = new SolidColorBrush(Tone.Graphite),
        BorderBrush = new SolidColorBrush(Tone.Hair(0.08)), BorderThickness = new Thickness(1),
        Child = new GlyphIcon(glyph, 16, Tone.Bone),
    };

    private void Hook(Border b, LaunchItem it)
    {
        b.PointerReleased += (_, e) =>
        {
            if (e.InitialPressMouseButton == MouseButton.Left) Run(it);
        };
        MenuItem Item(string header, Action act)
        {
            var m = new MenuItem { Header = header };
            m.Click += (_, _) => act();
            return m;
        }
        var menu = new ContextMenu();
        switch (it.Kind)
        {
            case "app":
                b.ContextRequested += (_, _) =>
                {
                    bool pinned = TaskModel.IsPinned(it);
                    var list = new List<object>
                    {
                        Item(L.T("Buka", "Open"), () => Run(it)),
                        Item(pinned ? L.T("Lepas dari bar", "Unpin from bar") : L.T("Sematkan ke bar", "Pin to bar"), () => { if (pinned) TaskModel.UnpinItem(it); else TaskModel.PinItem(it); Refresh(); }),
                    };
                    // Aplikasi Store tidak punya file .exe atau pintasan yang bisa dibuka sebagai admin.
                    if (!it.Path.StartsWith("shell:", StringComparison.OrdinalIgnoreCase) && !it.Path.StartsWith("demo:"))
                    {
                        list.Add(new Separator());
                        list.Add(Item(L.T("Jalankan sebagai administrator", "Run as administrator"), () => { Close?.Invoke(); Count(it); _src.LaunchAdmin(it.Path); }));
                        list.Add(Item(L.T("Buka lokasi file", "Open file location"), () => { Close?.Invoke(); _src.Reveal(it.Path); }));
                    }
                    menu.ItemsSource = list;
                };
                break;
            case "file":
                menu.ItemsSource = new object[]
                {
                    Item(L.T("Buka", "Open"), () => Run(it)),
                    Item(L.T("Buka lokasi file", "Open file location"), () => { Close?.Invoke(); _src.Reveal(it.Path); }),
                    Item(L.T("Salin alamat file", "Copy file path"), () => { _src.CopyText(it.Path); Close?.Invoke(); }),
                };
                break;
            case "clip":
                menu.ItemsSource = new object[]
                {
                    Item(L.T("Salin lagi", "Copy again"), () => Run(it)),
                    Item(L.T("Hapus dari riwayat", "Remove from history"), () => { Clips.Remove(it.Path); Refresh(); }),
                    new Separator(),
                    Item(L.T("Hapus semua riwayat salinan", "Clear copy history"), () => { Clips.Clear(); Refresh(); }),
                };
                break;
            case "remitem":
                menu.ItemsSource = new object[]
                {
                    Item(L.T("Batalkan pengingat", "Cancel reminder"), () => { if (it.Data is Reminder rr) Reminders.Remove(rr); Refresh(); }),
                };
                break;
            case "noteitem":
                menu.ItemsSource = new object[]
                {
                    Item(L.T("Salin", "Copy"), () => Run(it)),
                    Item(L.T("Hapus catatan", "Delete note"), () => { if (it.Data is Note n) Notes.Remove(n); Refresh(); }),
                    Item(L.T("Salin semua catatan", "Copy all notes"), () => { _src.CopyText(string.Join(Environment.NewLine, Notes.All.Select(x => "- " + x.Text))); Close?.Invoke(); }),
                };
                break;
            default:
                return;
        }
        b.ContextMenu = menu;
    }

    private void Run(LaunchItem it)
    {
        Remember((_box.Text ?? "").Trim(), it);
        switch (it.Kind)
        {
            case "note":
                Close?.Invoke();
                Notes.Add(it.Path);
                Noted?.Invoke(it.Path);
                break;
            case "example":
                SetQuery(it.Path);
                _box.CaretIndex = it.Path.Length;
                _box.Focus();
                break;
            case "file":
                Close?.Invoke();
                _src.Launch(it.Path);
                break;
            case "clip":
            case "noteitem":
                _src.CopyText(it.Path);
                Close?.Invoke();
                break;
            case "remind":
                Close?.Invoke();
                if (it.Data is ValueTuple<DateTime, string> rd) Reminders.Add(rd.Item1, it.Path, rd.Item2);
                else if (it.Data is DateTime when) Reminders.Add(when, it.Path);
                break;
            case "info":
                if (it.Path.Length > 0) _src.CopyText(it.Path);
                Close?.Invoke();
                break;
            case "secret":
                _src.CopySecret(it.Path);
                Close?.Invoke();
                Copied?.Invoke(L.T("Sandi disalin. Papan klip dikosongkan lagi setelah 1 menit.", "Password copied. The clipboard clears itself after 1 minute."));
                break;
            case "open":
                Close?.Invoke();
                _src.Launch(it.Path);
                break;
            case "device":
                RunDevice(it.Path);
                break;
            case "remitem":
                if (_armedCmd != it.Path) { _armedCmd = it.Path; Refresh(); return; }
                if (it.Data is Reminder rr) Reminders.Remove(rr);
                _armedCmd = null;
                Refresh();
                break;
            case "barsetting":
                Close?.Invoke();
                OpenSettingsAt?.Invoke(it.Path);
                break;
            case "power":
                bool needs = it.Path is "restart" or "shutdown" or "signout";
                if (needs && _armedCmd != it.Path) { _armedCmd = it.Path; Refresh(); return; }
                Close?.Invoke();
                switch (it.Path)
                {
                    case "lock": _src.Lock(); break;
                    case "sleep": _src.Sleep(); break;
                    case "restart": _src.Restart(); break;
                    case "shutdown": _src.Shutdown(); break;
                    case "signout": _src.SignOut(); break;
                }
                break;
            case "clock":
                Close?.Invoke();
                WorldClockPins.Toggle(it.Path);
                break;
            case "convert":
            case "calc":
                _src.CopyText(it.Path);
                Close?.Invoke();
                break;
            case "setting":
            case "web":
                Close?.Invoke();
                if (it.Path.EndsWith(".exe")) _src.Launch(it.Path); else _src.OpenUri(it.Path);
                break;
            default:
                Close?.Invoke();
                Count(it);
                _src.Launch(it.Path);
                Launched?.Invoke(it);
                break;
        }
    }

    private void RunDevice(string key)
    {
        if (key.Length == 0) return;
        Close?.Invoke();
        var i = key.IndexOf(':');
        var (k, arg) = i > 0 ? (key[..i], key[(i + 1)..]) : (key, "");
        switch (k)
        {
            case "vol": _src.SetVolume(int.Parse(arg) / 100.0); break;
            case "mute": if (!_src.Status.Muted) _src.ToggleMute(); break;
            case "unmute": if (_src.Status.Muted) _src.ToggleMute(); break;
            case "bright": _src.SetBrightness(int.Parse(arg)); break;
            case "dark": _src.SetDarkMode(true); break;
            case "light": _src.SetDarkMode(false); break;
            case "desktop": _src.ShowDesktop(); break;
            case "snip": _src.OpenUri("ms-screenclip:"); break;
            case "uri": _src.OpenUri(arg); break;
            case "calendar": OpenCalendar?.Invoke(); break;
            case "focus": FocusTimer.Start(int.Parse(arg)); break;
            case "focusstop": FocusTimer.Stop(); break;
            case "clearclip": _src.ClearClipboard(); Clips.Clear(); break;
            case "clearhistory": Clips.Clear(); break;
            case "settings": if (arg.Length > 0) OpenSettingsAt?.Invoke(arg); else OpenSettings?.Invoke(); break;
            case "set": ApplySetting(arg); break;
            case "folder":
                var sf = arg switch
                {
                    "documents" => Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
                    "pictures" => Environment.GetFolderPath(Environment.SpecialFolder.MyPictures),
                    "music" => Environment.GetFolderPath(Environment.SpecialFolder.MyMusic),
                    "videos" => Environment.GetFolderPath(Environment.SpecialFolder.MyVideos),
                    "desktopdir" => Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),
                    _ => System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads"),
                };
                _src.Launch(sf);
                break;
        }
    }

    private static void ApplySetting(string arg)
    {
        var c = Settings.Current;
        var eq = arg.IndexOf('=');
        var (k, v) = eq > 0 ? (arg[..eq], arg[(eq + 1)..]) : (arg, "");
        switch (k)
        {
            case "autohide": c.AutoHide = !c.AutoHide; break;
            case "edge": c.Edge = v.Length > 0 ? v : c.Top ? "Bawah" : "Atas"; break;
            case "widget": DeskWidgets.Toggle(v); break;
            case "magnify": c.Magnify = c.Magnify > 0 ? 0 : 2; break;
            case "opacity": c.BarOpacity = c.BarOpacity < 100 ? 100 : 75; break;
            case "seconds": c.ShowSeconds = !c.ShowSeconds; break;
            case "clock12": c.Clock12 = !c.Clock12; break;
            case "date": c.ShowDate = !c.ShowDate; break;
            case "lang": c.Language = v; break;
            case "style": c.Style = v; break;
            case "icons": c.IconSize = v; break;
            case "motion": c.Motion = v; break;
            case "accent": c.Accent = v; break;
            default: return;
        }
        Settings.Save();
    }

    /// <summary>Membuka kalender (dari jawaban cuaca).</summary>
    public Action? OpenCalendar { get; set; }

    /// <summary>Aplikasi dijalankan dari panel (supaya tombolnya di bar bisa melompat).</summary>
    public event Action<LaunchItem>? Launched;
    /// <summary>Catatan baru disimpan dari Start.</summary>
    public event Action<string>? Noted;
    /// <summary>Sesuatu disalin dan perlu kabar singkat (misalnya sandi acak).</summary>
    public event Action<string>? Copied;

    private void Highlight()
    {
        for (int i = 0; i < _results.Count; i++)
        {
            var (row, _) = _results[i];
            bool on = i == _sel;
            row.Classes.Set("sel", on);
            if (row.Child is Grid g && g.Children.Count > 2) g.Children[2].Opacity = on ? 1 : 0;
        }
    }

    private void OnBoxKey(object? sender, KeyEventArgs e)
    {
        // Esc pertama menghapus pencarian, Esc kedua baru menutup Start.
        if (e.Key == Key.Escape && !string.IsNullOrEmpty(_box.Text)) { _box.Text = ""; e.Handled = true; return; }
        if (_results.Count == 0) return;
        if (e.Key == Key.Down) { _sel = _sel < 0 ? 0 : (_sel + 1) % _results.Count; Highlight(); _results[_sel].row.BringIntoView(); e.Handled = true; }
        else if (e.Key == Key.Up) { _sel = _sel <= 0 ? _results.Count - 1 : _sel - 1; Highlight(); _results[_sel].row.BringIntoView(); e.Handled = true; }
        else if (e.Key == Key.Enter && _sel >= 0 && _sel < _results.Count) { Run(_results[_sel].item); e.Handled = true; }
    }

    // ---------------- Daya ----------------

    private void TogglePower()
    {
        _powerRow.IsVisible = !_powerRow.IsVisible;
        _armed = null;
        BuildPower();
    }

    private void BuildPower()
    {
        _powerRow.Children.Clear();
        void Add(string glyph, string label, string key, Action act, bool confirm)
        {
            bool armed = _armed == key;
            var b = Ui.FlatText(glyph, armed ? L.T("Klik lagi untuk ", "Click again to ") + label.ToLowerInvariant() : label, () =>
            {
                if (confirm && _armed != key) { _armed = key; BuildPower(); return; }
                Close?.Invoke();
                act();
            });
            if (armed) b.Background = new SolidColorBrush(Tone.WithAlpha(Tone.Danger, 0.25));
            _powerRow.Children.Add(b);
        }
        Add("lock", L.T("Kunci", "Lock"), "lock", _src.Lock, false);
        Add("moon", L.T("Tidur", "Sleep"), "sleep", _src.Sleep, false);
        Add("signout", L.T("Keluar akun", "Sign out"), "signout", _src.SignOut, true);
        Add("restart", L.T("Mulai ulang", "Restart"), "restart", _src.Restart, true);
        Add("power", L.T("Matikan", "Shut down"), "shutdown", _src.Shutdown, true);
    }
}
