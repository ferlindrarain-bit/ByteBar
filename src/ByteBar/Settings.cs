using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;

namespace ByteBar;

/// <summary>Aplikasi yang disematkan di bar.</summary>
public sealed class PinnedApp
{
    public string Name { get; set; } = "";
    /// <summary>Yang dijalankan: file .lnk, .exe, atau shell:AppsFolder\ID.</summary>
    public string Path { get; set; } = "";
    /// <summary>File .exe tujuan (untuk mencocokkan jendela yang sedang terbuka).</summary>
    public string Exe { get; set; } = "";
    /// <summary>ID aplikasi Windows (untuk aplikasi dari Microsoft Store).</summary>
    public string Aumid { get; set; } = "";
}

/// <summary>Satu widget desktop: jenisnya, letaknya (piksel layar), dan besarnya.</summary>
public sealed class WidgetSpec
{
    public string Kind { get; set; } = "";
    public int X { get; set; }
    public int Y { get; set; }
    public double Scale { get; set; } = 1;
}

/// <summary>Pengaturan yang disimpan di %APPDATA%\ByteBar\settings.json.</summary>
public sealed class Settings
{
    /// <summary>"Mengambang" (pil di tengah) atau "Penuh" (selebar layar).</summary>
    public string Style { get; set; } = "Mengambang";
    /// <summary>Tepi layar tempat bar duduk: "Bawah", "Atas", "Kiri", atau "Kanan".</summary>
    public string Edge { get; set; } = "Bawah";
    /// <summary>Sudut bar mengambang, widget, dan panel: "Bulat", "Sedang", atau "Kotak".</summary>
    public string Corners { get; set; } = "Bulat";
    /// <summary>Kepekatan latar bar, 40 sampai 100 persen.</summary>
    public int BarOpacity { get; set; } = 100;
    /// <summary>Warna dasar bar dan widget (hex). Kosong = hitam.</summary>
    public string BarTint { get; set; } = "";
    /// <summary>Profil tersimpan: nama dan salinan pengaturannya (JSON).</summary>
    public Dictionary<string, string> Profiles { get; set; } = new();
    /// <summary>Ikon aplikasi membesar di bawah kursor, seperti dock. 0 = mati, 1 sampai 3 = kecil, sedang, besar.</summary>
    public int Magnify { get; set; }
    /// <summary>Letak ikon: "Tengah" atau "Kiri" (hanya untuk gaya Penuh).</summary>
    public string Align { get; set; } = "Tengah";
    /// <summary>Ukuran ikon: "Kecil", "Normal" atau "Besar".</summary>
    public string IconSize { get; set; } = "Normal";
    /// <summary>Warna aksen: Violet, Biru, Mint, Jingga, Merah muda.</summary>
    public string Accent { get; set; } = Tone.FollowWindows;
    /// <summary>Gaya gerak: "Lembut", "Normal", "Cepat" atau "Mati".</summary>
    public string Motion { get; set; } = "Lembut";
    /// <summary>Bahasa tampilan: "Otomatis" (ikut Windows), "Indonesia" atau "English".</summary>
    public string Language { get; set; } = L.Auto;
    public bool AutoHide { get; set; }
    public bool AllMonitors { get; set; } = true;
    public bool OnlyThisMonitor { get; set; }
    public bool HideWindowsTaskbar { get; set; } = true;
    public bool LivePreview { get; set; } = true;
    /// <summary>Tombol panah untuk memunculkan taskbar Windows sebentar (ikon tray).</summary>
    public bool TrayButton { get; set; }
    /// <summary>Tampilkan ikon tray aplikasi lain di Byte Bar.</summary>
    public bool TrayIcons { get; set; } = true;
    /// <summary>Pilihan per aplikasi (nama berkas .exe): true = ikonnya di bar, false = di daftar panah.</summary>
    public Dictionary<string, bool> TrayShow { get; set; } = new();
    /// <summary>Saku: file yang dititipkan di bar (alamat lengkap).</summary>
    public List<string> Shelf { get; set; } = new();
    /// <summary>Saku muncul saat file diseret ke bar.</summary>
    public bool ShelfOn { get; set; } = true;
    /// <summary>Lagu yang sedang diputar tampil langsung di bar.</summary>
    public bool MediaPill { get; set; } = true;
    public bool ActiveLabel { get; set; } = true;
    public bool ShowSeconds { get; set; }
    public bool ShowDate { get; set; } = true;
    public bool WheelVolume { get; set; } = true;
    public bool Glass { get; set; } = true;
    /// <summary>Cuaca di bar dan kalender.</summary>
    public bool WeatherOn { get; set; } = true;
    /// <summary>Kota yang diketik di Pengaturan. Kosong: ditebak dari zona waktu.</summary>
    public string WeatherCity { get; set; } = "";
    public string WeatherPlace { get; set; } = "";
    public double? WeatherLat { get; set; }
    public double? WeatherLon { get; set; }
    /// <summary>"Otomatis", "C", atau "F".</summary>
    public string WeatherUnit { get; set; } = "Otomatis";
    /// <summary>Cek sehari sekali apakah ada versi baru di GitHub.</summary>
    public List<Services.Reminder> Reminders { get; set; } = new();
    public List<Services.Note> Notes { get; set; } = new();
    /// <summary>Riwayat salinan di Start (hanya di memori).</summary>
    public bool ClipHistory { get; set; } = true;
    public bool ShowSysMeter { get; set; } = true;
    public bool ShowRecentFiles { get; set; } = true;
    public bool BatteryAlerts { get; set; } = true;
    /// <summary>Kota yang jamnya tampil di kalender.</summary>
    public List<string> WorldClocks { get; set; } = new();
    /// <summary>Mesin cari untuk Start: "Google", "Bing" atau "DuckDuckGo".</summary>
    public string SearchEngine { get; set; } = "Google";
    /// <summary>Sapaan dan ringkasan hari di atas Start.</summary>
    public bool ShowGreeting { get; set; } = true;
    /// <summary>Tandai hari libur nasional di kalender.</summary>
    public bool ShowHolidays { get; set; } = true;
    /// <summary>Nomor minggu di kalender.</summary>
    public bool ShowWeekNumbers { get; set; }
    /// <summary>Jam pengingat yang tidak menyebut jam ("ingatkan besok bayar listrik").</summary>
    public int ReminderHour { get; set; } = 9;
    /// <summary>Bunyi saat pengingat tiba.</summary>
    public bool ReminderSound { get; set; } = true;
    /// <summary>Jam 12 jam (3.30 PM) di bar dan kalender.</summary>
    public bool Clock12 { get; set; }
    /// <summary>Kalender dimulai hari Senin.</summary>
    public bool WeekStartsMonday { get; set; }
    /// <summary>Tanggal Hijriah di kalender dan petunjuk jam.</summary>
    public bool ShowHijri { get; set; }
    /// <summary>Weton (pasaran Jawa) dan fase bulan di keterangan tanggal kalender.</summary>
    public bool ShowJavanese { get; set; }
    /// <summary>Format tanggal di bar: "Pendek" (Kam 25 Des), "Angka" (25/12), atau "Lengkap" (25 Des 2026).</summary>
    public string DateFormat { get; set; } = "Pendek";
    public bool CheckUpdates { get; set; } = true;
    /// <summary>Versi baru terakhir yang sudah diberitahukan lewat tip di bar.</summary>
    public string UpdateTold { get; set; } = "";
    public bool FirstRunDone { get; set; }
    public bool PinsImported { get; set; }
    public List<PinnedApp> Pinned { get; set; } = new();
    /// <summary>Pencarian terakhir di Start (yang terbaru di depan).</summary>
    public List<string> SearchHistory { get; set; } = new();
    /// <summary>Start mengingat pencarian terakhir.</summary>
    public bool RememberSearches { get; set; } = true;
    /// <summary>Berbagi dengan Byte lewat file: Fokus dan pengingat tampil di pulau, aktivitas Byte tampil di Pusat cepat.</summary>
    public bool ByteLink { get; set; } = true;
    /// <summary>Warna aksen dan warna dasar bar ikut gaya pulau Byte.</summary>
    public bool FollowByteTheme { get; set; }
    /// <summary>Warna aksen terakhir dari Byte (dipakai saat mengikuti Byte).</summary>
    public string ByteAccent { get; set; } = "";
    /// <summary>Pintasan untuk membuka Start.</summary>
    public string StartHotkey { get; set; } = "CtrlAltSpace";
    /// <summary>Suara pengingat: "Lonceng", "Ding", "Peringatan", atau "Pelan".</summary>
    public string ReminderTone { get; set; } = "Lonceng";
    /// <summary>Widget yang tampil di desktop.</summary>
    public List<WidgetSpec> Widgets { get; set; } = new();
    /// <summary>Berapa kali tiap aplikasi dibuka dari Start (kunci: path huruf kecil), untuk "Sering dipakai".</summary>
    public Dictionary<string, int> Launches { get; set; } = new();

    [System.Text.Json.Serialization.JsonIgnore]
    public double IconPx => IconSize switch { "Kecil" => 24, "Besar" => 32, _ => 28 };
    /// <summary>Tinggi bar (tanpa jarak luar).</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public double BarHeight => IconSize switch { "Kecil" => 44, "Besar" => 58, _ => 50 };
    [System.Text.Json.Serialization.JsonIgnore]
    public bool Floating => Style != "Penuh";
    [System.Text.Json.Serialization.JsonIgnore]
    public bool Top => Edge == "Atas";
    /// <summary>Jari-jari sudut untuk bentuk setinggi h; full = jari-jari saat bulat penuh.</summary>
    public double Corner(double full) => Corners switch { "Sedang" => Math.Min(full, 12), "Kotak" => Math.Min(full, 4), _ => full };
    /// <summary>Bar tegak di kiri atau kanan layar.</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public bool Vertical => Edge is "Kiri" or "Kanan";
    /// <summary>Sisi pil yang menghadap tengah layar ada di bawah jendela bar (atas dan kanan), bukan di atas.</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public bool FlipSide => Edge is "Atas" or "Kanan";
    /// <summary>Seberapa besar ikon di bawah kursor (1 = tidak membesar).</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public double MagnifyMax => Magnify switch { 1 => 1.22, 2 => 1.4, 3 => 1.6, _ => 1.0 };
    /// <summary>Pengali lama gerak pegas.</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public double MotionScale => Motion switch { "Cepat" => 0.72, "Normal" => 0.86, _ => 1.0 };

    public static Settings Current { get; private set; } = new();
    public static event Action? Changed;
    /// <summary>Minta semua tampilan menggambar ulang tanpa menyimpan apa pun (misalnya warna aksen Windows berubah).</summary>
    public static void Notify() => Changed?.Invoke();

    // BYTEBAR_CONFIG_DIR hanya untuk uji, supaya pengaturan asli tidak tersentuh.
    public static string Folder =>
        Environment.GetEnvironmentVariable("BYTEBAR_CONFIG_DIR") is { Length: > 0 } test ? test :
        PortableFolder ??
        System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData, Environment.SpecialFolderOption.DoNotVerify), "ByteBar");
    /// <summary>
    /// Mode portabel: kalau di samping ByteBar.exe ada file "portable.txt", semua pengaturan disimpan
    /// di folder "ByteBar data" di sebelahnya, jadi Byte Bar bisa dibawa di flashdisk.
    /// </summary>
    public static string? PortableFolder
    {
        get
        {
            if (_portableChecked) return _portable;
            _portableChecked = true;
            try
            {
                var dir = AppContext.BaseDirectory;
                if (!string.IsNullOrEmpty(dir) && File.Exists(Path.Combine(dir, "portable.txt")))
                    _portable = Path.Combine(dir, "ByteBar data");
            }
            catch { }
            return _portable;
        }
    }
    private static bool _portableChecked;
    private static string? _portable;
    public static bool Portable => PortableFolder != null && Environment.GetEnvironmentVariable("BYTEBAR_CONFIG_DIR") is not { Length: > 0 };

    private static string FilePath => System.IO.Path.Combine(Folder, "settings.json");

    public static void Reset()
    {
        var pins = Current.Pinned;
        // Yang disematkan, isi Saku, dan riwayat Start tetap; hanya pilihan yang kembali ke awal.
        Current = new Settings { Pinned = pins, Launches = Current.Launches, Shelf = Current.Shelf, Reminders = Current.Reminders, Notes = Current.Notes, WorldClocks = Current.WorldClocks, PinsImported = true, FirstRunDone = true };
    }

    private static string BackupPath => FilePath + ".bak";

    public static void Load()
    {
        // File pengaturan bisa rusak kalau komputer mati saat menyimpan. Coba cadangan terakhir dulu
        // sebelum mulai dari awal, supaya aplikasi yang disematkan tidak hilang.
        var loaded = TryRead(FilePath);
        if (loaded != null)
        {
            try { File.Copy(FilePath, BackupPath, true); } catch { }
        }
        else
        {
            if (File.Exists(FilePath))
            {
                try { File.Copy(FilePath, FilePath + ".rusak", true); } catch { }
                Services.CrashLog.Write("Pengaturan rusak, memakai cadangan", null);
            }
            loaded = TryRead(BackupPath);
        }
        Current = loaded ?? new Settings();
        Fix();
    }

    /// <summary>Mengisi bagian yang kosong atau rusak di pengaturan yang dibaca dari file.</summary>
    internal static void Fix()
    {
        Current.Pinned ??= new();
        Current.Pinned.RemoveAll(p => p == null || string.IsNullOrWhiteSpace(p.Path));
        Current.Launches ??= new();
        Current.Shelf ??= new();
        Current.Shelf.RemoveAll(string.IsNullOrWhiteSpace);
        Current.TrayShow ??= new();
        Current.Reminders ??= new();
        Current.Reminders.RemoveAll(r => r == null);
        foreach (var r in Current.Reminders) { r.Text ??= ""; r.Repeat ??= ""; }
        Current.WorldClocks ??= new();
        Current.WorldClocks.RemoveAll(string.IsNullOrWhiteSpace);
        Current.Notes ??= new();
        Current.Notes.RemoveAll(n => n == null || string.IsNullOrWhiteSpace(n.Text));
        Current.WeatherCity ??= "";
        Current.WeatherPlace ??= "";
        Current.UpdateTold ??= "";
        var d = new Settings();
        Current.Style ??= d.Style; Current.Align ??= d.Align; Current.IconSize ??= d.IconSize; Current.Accent ??= d.Accent;
        Current.Motion ??= d.Motion; Current.Language ??= d.Language; Current.WeatherUnit ??= d.WeatherUnit;
        if (Current.ReminderHour is < 0 or > 23) Current.ReminderHour = 9;
        if (Current.Edge is not ("Bawah" or "Atas" or "Kiri" or "Kanan")) Current.Edge = "Bawah";
        if (Current.Corners is not ("Bulat" or "Sedang" or "Kotak")) Current.Corners = "Bulat";
        Current.Widgets ??= new();
        Current.Profiles ??= new();
        Current.ByteAccent ??= "";
        if (Current.StartHotkey is not ("CtrlAltSpace" or "AltSpace" or "CtrlSpace" or "WinAltSpace")) Current.StartHotkey = "CtrlAltSpace";
        if (Current.ReminderTone is not ("Lonceng" or "Ding" or "Peringatan" or "Pelan")) Current.ReminderTone = "Lonceng";
        Current.SearchHistory ??= new();
        Current.SearchHistory.RemoveAll(string.IsNullOrWhiteSpace);
        Current.BarTint ??= "";
        if (Current.BarTint.Length > 0 && !Avalonia.Media.Color.TryParse(Current.BarTint, out _)) Current.BarTint = "";
        Current.Widgets.RemoveAll(w => w == null || string.IsNullOrEmpty(w.Kind));
        foreach (var w in Current.Widgets) w.Scale = double.IsFinite(w.Scale) ? Math.Clamp(w.Scale <= 0 ? 1 : w.Scale, 0.7, 1.8) : 1;
        Current.BarOpacity = Math.Clamp(Current.BarOpacity == 0 ? 100 : Current.BarOpacity, 40, 100);
        Current.Magnify = Math.Clamp(Current.Magnify, 0, 3);
        if (Current.DateFormat is not ("Pendek" or "Angka" or "Lengkap")) Current.DateFormat = "Pendek";
        if (Current.SearchEngine is not ("Google" or "Bing" or "DuckDuckGo")) Current.SearchEngine = d.SearchEngine;
    }

    /// <summary>Ganti seluruh pengaturan (dipakai profil), lalu rapikan dan simpan.</summary>
    public static void Replace(Settings s)
    {
        Current = s;
        Fix();
        Save();
    }

    /// <summary>Menyimpan salinan pengaturan ke file pilihan (cadangan yang bisa dipindah ke komputer lain).</summary>
    public static void Export(string path)
    {
        var text = JsonSerializer.Serialize(Current, new JsonSerializerOptions { WriteIndented = true });
        File.WriteAllText(path, text);
    }

    /// <summary>Memakai pengaturan dari file cadangan. False kalau file itu bukan pengaturan Byte Bar.</summary>
    public static bool Import(string path)
    {
        var loaded = TryRead(path);
        if (loaded == null) return false;
        Current = loaded;
        Fix();
        Save();
        return true;
    }

    /// <summary>Nama file cadangan default di folder Dokumen.</summary>
    public static string BackupFileDefault =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments) is { Length: > 0 } d ? d : Folder, "Byte Bar cadangan.json");

    private static Settings? TryRead(string path)
    {
        try
        {
            if (!File.Exists(path)) return null;
            var text = File.ReadAllText(path);
            if (string.IsNullOrWhiteSpace(text)) return null;
            return JsonSerializer.Deserialize<Settings>(text);
        }
        catch { return null; }
    }

    public static void Save() => Save(true);

    /// <summary>Simpan ke disk. notify = false untuk data kecil (misalnya hitungan aplikasi) yang tidak perlu menggambar ulang bar.</summary>
    public static void Save(bool notify)
    {
        try
        {
            Directory.CreateDirectory(Folder);
            var tmp = FilePath + ".tmp";
            File.WriteAllText(tmp, JsonSerializer.Serialize(Current, new JsonSerializerOptions { WriteIndented = true }));
            File.Move(tmp, FilePath, true);
        }
        catch { }
        if (notify) Changed?.Invoke();
    }
}
