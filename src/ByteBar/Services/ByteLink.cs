using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using Avalonia.Threading;

namespace ByteBar.Services;

/// <summary>
/// Sambungan pilihan dengan Byte (pulau di atas layar), lewat file JSON di folder pengguna saja:
/// tidak ada jaringan dan tidak ada kode yang dijalankan. Byte Bar tetap jalan penuh tanpa Byte.
///
/// Dari Byte: %APPDATA%\ByteShared\theme.json (gaya pulau) dan live-activities.json (yang sedang berjalan).
/// Ke Byte: %APPDATA%\Byte\activities\bytebar-*.json (Fokus) dan %APPDATA%\Byte\notices\ (pengingat).
/// </summary>
public static class ByteLink
{
    public sealed record Activity(string Id, string Title, string Subtitle, double? Progress, string Color, int Priority);
    public sealed record IslandTheme(string Theme, string Fill, string Accent, double Opacity);

    private static string AppData => Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData, Environment.SpecialFolderOption.DoNotVerify);
    public static string SharedDir => Path.Combine(AppData, "ByteShared");
    public static string ByteDir => Path.Combine(AppData, "Byte");
    private static string ActivitiesDir => Path.Combine(ByteDir, "activities");
    private static string NoticesDir => Path.Combine(ByteDir, "notices");
    private const string FocusFile = "bytebar-focus.json";

    /// <summary>Byte pernah dipasang di komputer ini (folder datanya ada).</summary>
    public static bool ByteInstalled => Directory.Exists(ByteDir);
    public static event Action? Changed;

    private static FileSystemWatcher? _watch;
    private static DispatcherTimer? _debounce;

    public static void Start()
    {
        FocusTimer.Changed += SyncFocus;
        Countdown.Changed += SyncCountdown;
        FocusTimer.Finished += _ => SyncFocus();
        Settings.Changed += () => { SyncFocus(); Watch(); };
        CleanOwn();
        SyncFocus();
        Watch();
    }

    // ---------- Dari Byte ----------

    /// <summary>Aktivitas yang sedang berjalan di Byte. Kosong kalau Byte tidak berjalan (file lebih tua dari 1 menit).</summary>
    public static IReadOnlyList<Activity> Activities(DateTimeOffset? now = null)
    {
        var node = ReadJson(Path.Combine(SharedDir, "live-activities.json"));
        if (node == null) return Array.Empty<Activity>();
        try
        {
            var updated = DateTimeOffset.TryParse((string?)node["updated"], CultureInfo.InvariantCulture, DateTimeStyles.None, out var u) ? u : DateTimeOffset.MinValue;
            if ((now ?? DateTimeOffset.Now) - updated > TimeSpan.FromMinutes(1)) return Array.Empty<Activity>();
            var list = new List<Activity>();
            if (node["activities"] is JsonArray arr)
                foreach (var a in arr.OfType<JsonObject>().Take(12))
                {
                    var title = Clip((string?)a["title"], 60);
                    if (title.Length == 0) continue;
                    double? p = a["progress"] is JsonValue pv && pv.TryGetValue<double>(out var pd) ? Math.Clamp(pd > 1 ? pd / 100 : pd, 0, 1) : null;
                    int pr = a["priority"] is JsonValue prv && prv.TryGetValue<int>(out var pi) ? pi : 0;
                    list.Add(new Activity(Clip((string?)a["id"], 40), title, Clip((string?)a["subtitle"], 90), p, Hex((string?)a["color"]) ?? "", pr));
                }
            return list.OrderByDescending(a => a.Priority).ToList();
        }
        catch { return Array.Empty<Activity>(); }
    }

    /// <summary>Gaya pulau Byte, atau null kalau Byte tidak membagikannya.</summary>
    public static IslandTheme? Theme()
    {
        var n = ReadJson(Path.Combine(SharedDir, "theme.json"));
        if (n == null) return null;
        try
        {
            var fill = Hex((string?)n["fill"]);
            var accent = Hex((string?)n["accent"]);
            if (fill == null || accent == null) return null;
            double op = n["opacity"] is JsonValue ov && ov.TryGetValue<double>(out var o) ? Math.Clamp(o, 0.4, 1) : 1;
            return new IslandTheme(Clip((string?)n["theme"], 20), fill, accent, op);
        }
        catch { return null; }
    }

    /// <summary>Warna dasar bar mengikuti isi pulau Byte, dibuat cukup gelap supaya tulisan tetap terbaca.</summary>
    public static string? DarkFill(IslandTheme t)
    {
        if (!Avalonia.Media.Color.TryParse(t.Fill, out var c)) return null;
        double lum = (0.2126 * c.R + 0.7152 * c.G + 0.0722 * c.B) / 255;
        if (lum > 0.22)
        {
            double k = 0.22 / lum;
            c = Avalonia.Media.Color.FromRgb((byte)(c.R * k), (byte)(c.G * k), (byte)(c.B * k));
        }
        return $"#{c.R:X2}{c.G:X2}{c.B:X2}";
    }

    private static void Watch()
    {
        bool want = Settings.Current.ByteLink && Directory.Exists(SharedDir);
        if (!want) { _watch?.Dispose(); _watch = null; return; }
        if (_watch != null) return;
        try
        {
            _watch = new FileSystemWatcher(SharedDir, "*.json") { NotifyFilter = NotifyFilters.LastWrite | NotifyFilters.FileName | NotifyFilters.Size };
            _watch.Changed += (_, _) => Poke();
            _watch.Created += (_, _) => Poke();
            _watch.Renamed += (_, _) => Poke();
            _watch.EnableRaisingEvents = true;
        }
        catch (Exception e) { CrashLog.Write("Byte: mengawasi folder", e); _watch = null; }
        Poke();
    }

    private static void Poke() => Dispatcher.UIThread.Post(() =>
    {
        _debounce ??= new DispatcherTimer(TimeSpan.FromMilliseconds(300), DispatcherPriority.Background, (s, _) =>
        {
            ((DispatcherTimer)s!).Stop();
            ApplyFollow();
            Changed?.Invoke();
        });
        _debounce.Stop();
        _debounce.Start();
    });

    /// <summary>Kalau dipilih, warna aksen dan warna dasar bar ikut gaya pulau Byte.</summary>
    private static void ApplyFollow()
    {
        var c = Settings.Current;
        if (!c.ByteLink || !c.FollowByteTheme || Theme() is not { } t) return;
        var tint = DarkFill(t) ?? "";
        if (c.BarTint == tint && c.ByteAccent == t.Accent) return;
        c.BarTint = tint;
        c.ByteAccent = t.Accent;
        Settings.Save();
    }

    // ---------- Ke Byte ----------

    /// <summary>Waktu Fokus tampil sebagai aktivitas di pulau Byte, dengan cincin sisa waktu.</summary>
    private static void SyncFocus()
    {
        var path = Path.Combine(ActivitiesDir, FocusFile);
        bool want = Settings.Current.ByteLink && ByteInstalled && FocusTimer.Running;
        if (!want) { TryDelete(path); return; }
        var o = new JsonObject
        {
            ["id"] = "bytebar-focus",
            ["title"] = L.T("Fokus", "Focus"),
            ["subtitle"] = L.T($"{FocusTimer.Minutes} menit dari Byte Bar", $"{FocusTimer.Minutes} minutes from Byte Bar"),
            ["started"] = new DateTimeOffset(FocusTimer.Started.ToUniversalTime(), TimeSpan.Zero).ToString("o", CultureInfo.InvariantCulture),
            ["expires"] = new DateTimeOffset(FocusTimer.Ends.ToUniversalTime(), TimeSpan.Zero).ToString("o", CultureInfo.InvariantCulture),
            ["icon"] = "timer",
            ["color"] = AccentHex(),
            ["priority"] = 1,
            ["source"] = "Byte Bar",
        };
        WriteAtomic(path, o.ToJsonString());
    }

    /// <summary>Hitung mundur dari widget juga tampil di pulau Byte selama berjalan.</summary>
    private static void SyncCountdown()
    {
        var path = Path.Combine(ActivitiesDir, "bytebar-timer.json");
        if (!(Settings.Current.ByteLink && ByteInstalled && Countdown.Running)) { TryDelete(path); return; }
        var ends = DateTime.UtcNow + Countdown.Left;
        var o = new JsonObject
        {
            ["id"] = "bytebar-timer",
            ["title"] = L.T("Hitung mundur", "Countdown"),
            ["subtitle"] = Countdown.Format(Countdown.Length) + L.T(" dari Byte Bar", " from Byte Bar"),
            ["started"] = new DateTimeOffset(ends - Countdown.Length, TimeSpan.Zero).ToString("o", CultureInfo.InvariantCulture),
            ["expires"] = new DateTimeOffset(ends, TimeSpan.Zero).ToString("o", CultureInfo.InvariantCulture),
            ["icon"] = "timer",
            ["color"] = AccentHex(),
            ["priority"] = 1,
            ["source"] = "Byte Bar",
        };
        WriteAtomic(path, o.ToJsonString());
    }

    /// <summary>Pengingat yang sampai waktunya juga muncul sebagai pemberitahuan di pulau Byte.</summary>
    public static void Notice(string title, string subtitle, string icon = "bell")
    {
        if (!Settings.Current.ByteLink || !ByteInstalled) return;
        var o = new JsonObject
        {
            ["title"] = Clip(title, 60),
            ["subtitle"] = Clip(subtitle, 90),
            ["icon"] = icon,
            ["color"] = AccentHex(),
            ["seconds"] = 8,
            ["priority"] = 1,
            ["source"] = "Byte Bar",
        };
        WriteAtomic(Path.Combine(NoticesDir, "bytebar-" + DateTime.UtcNow.Ticks + ".json"), o.ToJsonString());
    }

    /// <summary>Sisa file Byte Bar dari sesi yang berhenti mendadak dibersihkan saat mulai.</summary>
    private static void CleanOwn()
    {
        try
        {
            if (!Directory.Exists(ActivitiesDir)) return;
            foreach (var f in Directory.GetFiles(ActivitiesDir, "bytebar-*.json")) TryDelete(f);
        }
        catch { }
    }

    public static void Stop()
    {
        TryDelete(Path.Combine(ActivitiesDir, FocusFile));
        TryDelete(Path.Combine(ActivitiesDir, "bytebar-timer.json"));
    }

    // ---------- Bantuan ----------

    private static string AccentHex() { var a = Tone.Accent; return $"#{a.R:X2}{a.G:X2}{a.B:X2}"; }

    private static JsonObject? ReadJson(string path)
    {
        try
        {
            var fi = new FileInfo(path);
            if (!fi.Exists || fi.Length > 64 * 1024) return null;
            using var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            using var sr = new StreamReader(fs);
            return JsonNode.Parse(sr.ReadToEnd()) as JsonObject;
        }
        catch { return null; }
    }

    private static void WriteAtomic(string path, string text)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            var tmp = path + ".tmp";
            File.WriteAllText(tmp, text);
            File.Move(tmp, path, true);
        }
        catch (Exception e) { CrashLog.Write("Byte: menulis file", e); }
    }

    private static void TryDelete(string path) { try { if (File.Exists(path)) File.Delete(path); } catch { } }

    private static string Clip(string? s, int max)
    {
        s = (s ?? "").Replace('\n', ' ').Replace('\r', ' ').Trim();
        return s.Length > max ? s[..max] : s;
    }

    private static string? Hex(string? s) =>
        s is { Length: 7 } && s[0] == '#' && s.Skip(1).All(Uri.IsHexDigit) ? s.ToUpperInvariant() : null;
}
