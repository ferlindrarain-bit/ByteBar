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

    public Action? Close { get; set; }
    public Action? OpenSettings { get; set; }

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
    };

    public LauncherView(ISystemSource src)
    {
        _src = src;
        Width = 600;
        Height = 560;
        Margin = new Thickness(18, 18, 18, 14);
        RowDefinitions = new RowDefinitions("Auto,*,Auto,Auto");

        _box = new TextBox { Watermark = L.T("Cari aplikasi dan file, hitung, atau pasang pengingat", "Search apps and files, do math, or set a reminder"), Classes = { "search" } };
        _box.PropertyChanged += (_, e) => { if (e.Property == TextBox.TextProperty) Refresh(); };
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

    public void SetQuery(string q) { _box.Text = q; Refresh(); }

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
        _body.Children.Add(Greeting());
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
        if (ReminderParser.TryParse(q, now, out var when, out var what, out var isTimer))
        {
            var label = what.Length > 0 ? what : (isTimer ? L.T("Waktunya habis", "Time's up") : L.T("Pengingat", "Reminder"));
            items.Add((1000, new LaunchItem
            {
                Name = L.T($"Ingatkan {Reminders.WhenText(when, now)}", $"Remind me {Reminders.WhenText(when, now)}"),
                Kind = "remind",
                Subtitle = L.T($"{label}, {Reminders.InText(when - now)}. Tekan Enter untuk memasang.", $"{label}, {Reminders.InText(when - now)}. Press Enter to set it."),
                Path = what, Data = when,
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
            foreach (var n in Notes.All) items.Add((90 - ++ni, new LaunchItem { Name = n.Text, Kind = "noteitem", Subtitle = L.T("Catatan. Enter untuk menyalin.", "Note. Enter to copy."), Path = n.Text }));
        }
        foreach (var (name, uri, keys) in WinSettings)
        {
            int s = Score(name, keys, lq);
            if (s > 0) items.Add((s, new LaunchItem { Name = name, Path = uri, Kind = "setting", Subtitle = L.T("Pengaturan Windows", "Windows settings") }));
        }
        // Kalau sudah ada yang cocok kuat, buang tebakan yang lemah supaya daftarnya tidak berisik.
        int best = items.Count == 0 ? 0 : items.Max(x => x.score);
        if (best >= 55) items.RemoveAll(x => x.score < 30);
        var top = items.OrderByDescending(x => x.score).ThenBy(x => x.item.Name, StringComparer.OrdinalIgnoreCase).Take(9).Select(x => x.item).ToList();
        if (top.Count > 0)
        {
            var firstHead = top[0].Kind switch { "calc" or "convert" => L.T("Hasil", "Result"), "remind" => L.T("Pengingat", "Reminder"), "clock" => L.T("Jam dunia", "World clock"), "note" or "noteitem" => L.T("Catatan", "Notes"), "clip" when askClips => L.T("Baru disalin", "Recently copied"), _ => L.T("Paling cocok", "Best match") };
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
            Text = L.T($"Tidak ada aplikasi bernama \"{q}\". Coba cari di web.", $"No app called \"{q}\". Try the web."), FontSize = 13, Foreground = new SolidColorBrush(Tone.Ash),
            Margin = new Thickness(12, 6, 0, 8), TextWrapping = TextWrapping.Wrap,
        });
        var web = new LaunchItem { Name = L.T($"Cari \"{q}\" di web", $"Search the web for \"{q}\""), Kind = "web", Path = "https://www.google.com/search?q=" + Uri.EscapeDataString(q), Subtitle = L.T("Buka di browser", "Opens in your browser") };
        var wh = Ui.Head("Web"); wh.Margin = new Thickness(6, 12, 0, 6);
        _body.Children.Add(wh);
        _body.Children.Add(Row(web, true));
        _body.Children.Add(new TextBlock
        {
            Text = L.T("Panah atas dan bawah untuk memilih, Enter untuk membuka, Esc untuk menghapus pencarian.", "Up and down to pick, Enter to open, Esc to clear the search."),
            FontSize = 11.5, Foreground = new SolidColorBrush(Tone.WithAlpha(Tone.Ash, 0.75)), Margin = new Thickness(12, 18, 0, 0), TextWrapping = TextWrapping.Wrap,
        });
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
        var bits = new List<string>();
        var w = Weather.Current;
        if (w != null && Settings.Current.WeatherOn)
            bits.Add($"{Weather.Deg(w.Temp)} {Weather.Label(w.Code).ToLower(L.Culture)}" + (w.Place.Length > 0 ? L.T($" di {w.Place}", $" in {w.Place}") : ""));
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
        ("timer 5 menit", "Hitung mundur singkat", "A short countdown"),
        ("catat beli kado ibu", "Catatan yang tampil di kalender", "A note that shows in the calendar"),
        ("5 km ke mil", "Ubah satuan, juga suhu, berat, dan ukuran file", "Convert units, also temperature, weight and file size"),
        ("jam tokyo", "Jam di kota lain. Enter menyematkannya di kalender", "Another city's time. Enter pins it to the calendar"),
        ("15% * 200", "Hitung, lalu Enter untuk menyalin hasilnya", "Do math, then Enter copies the answer"),
        ("salin", "Teks yang baru kamu salin", "Text you copied recently"),
        ("catatan", "Semua catatanmu", "All your notes"),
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
        _ => q,
    };

    private static string GroupName(LaunchItem x) => x.Kind switch
    {
        "setting" => L.T("Pengaturan", "Settings"),
        "clip" => L.T("Baru disalin", "Recently copied"),
        "noteitem" => L.T("Catatan", "Notes"),
        "file" => L.T("File terbaru", "Recent files"),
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
            "web" => Badge("globe"),
            _ => new Image { Source = _src.GetIcon(it.IconSource), Width = 28, Height = 28 },
        };
        g.Children.Add(icon);
        var t = new StackPanel { Margin = new Thickness(12, 0, 8, 0), VerticalAlignment = VerticalAlignment.Center };
        bool big = it.Kind is "calc" or "convert" or "clock" or "remind";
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
        if (it.Kind != "app") return;
        var menu = new ContextMenu();
        b.ContextRequested += (_, _) =>
        {
            bool pinned = TaskModel.IsPinned(it);
            var pin = new MenuItem { Header = pinned ? L.T("Lepas dari bar", "Unpin from bar") : L.T("Sematkan ke bar", "Pin to bar") };
            pin.Click += (_, _) => { if (pinned) TaskModel.UnpinItem(it); else TaskModel.PinItem(it); Refresh(); };
            var open = new MenuItem { Header = L.T("Buka", "Open") };
            open.Click += (_, _) => Run(it);
            menu.ItemsSource = new[] { open, pin };
        };
        b.ContextMenu = menu;
    }

    private void Run(LaunchItem it)
    {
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
                if (it.Data is DateTime when) Reminders.Add(when, it.Path);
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

    /// <summary>Aplikasi dijalankan dari panel (supaya tombolnya di bar bisa melompat).</summary>
    public event Action<LaunchItem>? Launched;
    /// <summary>Catatan baru disimpan dari Start.</summary>
    public event Action<string>? Noted;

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
