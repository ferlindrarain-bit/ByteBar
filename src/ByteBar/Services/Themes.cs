using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using ByteBar.Views;

namespace ByteBar.Services;

/// <summary>Satu tema: semua pilihan yang mengatur rupa bar, tanpa data pribadi.</summary>
public sealed class ThemeData
{
    /// <summary>Penanda file tema Byte Bar (versi format).</summary>
    public int ByteBarTheme { get; set; } = 1;
    public string Name { get; set; } = "";
    public string Style { get; set; } = "Mengambang";
    public string Edge { get; set; } = "Bawah";
    public string Align { get; set; } = "Tengah";
    public string IconSize { get; set; } = "Normal";
    public string Accent { get; set; } = Tone.FollowWindows;
    public string Motion { get; set; } = "Lembut";
    public string BarTint { get; set; } = "";
    public int BarOpacity { get; set; } = 100;
    public int Magnify { get; set; }
    public bool Glass { get; set; } = true;
    public bool ActiveLabel { get; set; } = true;
}

/// <summary>Tema siap pakai, tema buatan sendiri dari file, dan file tema bersama untuk aplikasi lain.</summary>
public static class Themes
{
    public static ThemeData[] Presets => new[]
    {
        new ThemeData { Name = "Byte", Style = "Mengambang", Accent = Tone.FollowWindows, BarTint = "", BarOpacity = 100, Magnify = 0, Motion = "Lembut" },
        new ThemeData { Name = "Dock", Style = "Mengambang", IconSize = "Besar", Accent = "Biru", BarTint = "", BarOpacity = 85, Magnify = 3, ActiveLabel = false, Motion = "Lembut" },
        new ThemeData { Name = L.T("Kaca", "Glass"), Style = "Penuh", Align = "Tengah", Accent = Tone.FollowWindows, Glass = true, BarOpacity = 70, Motion = "Normal" },
        new ThemeData { Name = L.T("Minimal", "Minimal"), Style = "Penuh", Align = "Kiri", IconSize = "Kecil", ActiveLabel = false, Accent = "Hijau", Motion = "Cepat" },
        new ThemeData { Name = L.T("Malam", "Midnight"), Style = "Mengambang", Accent = "Biru", BarTint = "#12151F", BarOpacity = 95, Magnify = 1 },
        new ThemeData { Name = L.T("Kopi", "Espresso"), Style = "Mengambang", Accent = "Koral", BarTint = "#1C1511", BarOpacity = 100, Magnify = 1 },
        new ThemeData { Name = L.T("Hutan", "Forest"), Style = "Mengambang", Accent = "Hijau", BarTint = "#0F1A15", BarOpacity = 95 },
        new ThemeData { Name = L.T("Anggur", "Plum"), Style = "Mengambang", Accent = "Ungu", BarTint = "#1A1022", BarOpacity = 92, Magnify = 2 },
        new ThemeData { Name = L.T("Atas", "Top bar"), Style = "Penuh", Edge = "Atas", Align = "Kiri", IconSize = "Kecil", Accent = "Kuning", BarTint = "#1B1B1F" },
    };

    public static ThemeData FromCurrent(string name = "")
    {
        var c = Settings.Current;
        return new ThemeData
        {
            Name = name, Style = c.Style, Edge = c.Edge, Align = c.Align, IconSize = c.IconSize, Accent = c.Accent, Motion = c.Motion,
            BarTint = c.BarTint, BarOpacity = c.BarOpacity, Magnify = c.Magnify, Glass = c.Glass, ActiveLabel = c.ActiveLabel,
        };
    }

    /// <summary>Tema ini sama persis dengan pilihan sekarang (untuk menandai tema yang sedang dipakai).</summary>
    public static bool IsCurrent(ThemeData t)
    {
        var c = FromCurrent();
        return t.Style == c.Style && t.Edge == c.Edge && t.IconSize == c.IconSize && t.Accent == c.Accent && (t.BarTint ?? "") == c.BarTint
            && t.BarOpacity == c.BarOpacity && t.Magnify == c.Magnify && (t.Style != "Penuh" || (t.Align == c.Align && t.Glass == c.Glass))
            && t.ActiveLabel == c.ActiveLabel;
    }

    public static void Apply(ThemeData t)
    {
        var c = Settings.Current;
        c.Style = t.Style; c.Edge = t.Edge; c.Align = t.Align; c.IconSize = t.IconSize; c.Accent = t.Accent; c.Motion = t.Motion;
        c.BarTint = t.BarTint ?? ""; c.BarOpacity = t.BarOpacity; c.Magnify = t.Magnify; c.Glass = t.Glass; c.ActiveLabel = t.ActiveLabel;
        Settings.Fix();
        Settings.Save();
    }

    private static readonly JsonSerializerOptions Pretty = new() { WriteIndented = true };

    public static void Export(string path, string name)
    {
        File.WriteAllText(path, JsonSerializer.Serialize(FromCurrent(name), Pretty));
    }

    /// <summary>Baca file tema. Null kalau file itu bukan tema Byte Bar.</summary>
    public static ThemeData? Read(string path)
    {
        try
        {
            var text = File.ReadAllText(path);
            var node = JsonNode.Parse(text) as JsonObject;
            if (node == null || node["ByteBarTheme"] == null) return null;
            var t = node.Deserialize<ThemeData>();
            if (t == null) return null;
            // Nilai yang tidak dikenal diganti yang aman, supaya file rusak tidak merusak bar.
            var d = new ThemeData();
            if (t.Style is not ("Mengambang" or "Penuh")) t.Style = d.Style;
            if (t.Edge is not ("Bawah" or "Atas" or "Kiri" or "Kanan")) t.Edge = d.Edge;
            if (t.Align is not ("Tengah" or "Kiri")) t.Align = d.Align;
            if (t.IconSize is not ("Kecil" or "Normal" or "Besar")) t.IconSize = d.IconSize;
            if (t.Motion is not ("Lembut" or "Normal" or "Cepat" or "Mati")) t.Motion = d.Motion;
            if (Tone.Accents.All(a => a.name != t.Accent)) t.Accent = d.Accent;
            t.BarTint ??= "";
            t.Name ??= "";
            return t;
        }
        catch { return null; }
    }

    public static bool Import(string path, out string name)
    {
        name = "";
        var t = Read(path);
        if (t == null) return false;
        name = t.Name;
        Apply(t);
        return true;
    }

    public static string ExportFileDefault =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments) is { Length: > 0 } d ? d : Settings.Folder, "Byte Bar tema.json");

    // ---------- Tema bersama ----------

    /// <summary>
    /// File kecil berisi warna dan gerak yang sedang dipakai, untuk aplikasi lain yang ingin tampil senada
    /// (misalnya Byte). Byte Bar hanya menulis file ini; tidak ada yang dibaca balik.
    /// </summary>
    public static string SharedFile => Path.Combine(Settings.Folder, "theme.json");

    private static string _lastShared = "";

    public static void WriteShared()
    {
        try
        {
            var c = Settings.Current;
            var a = Tone.Accent;
            var s = Tone.Surface;
            var o = new JsonObject
            {
                ["format"] = "bytebar-theme",
                ["version"] = 1,
                ["app"] = "Byte Bar",
                ["appVersion"] = SettingsWindow.Version,
                ["accent"] = $"#{a.R:X2}{a.G:X2}{a.B:X2}",
                ["surface"] = $"#{s.R:X2}{s.G:X2}{s.B:X2}",
                ["surfaceOpacity"] = Math.Round(c.BarOpacity / 100.0, 2),
                ["text"] = "#EDEDE8",
                ["textMuted"] = "#8C8C87",
                ["motionScale"] = c.Motion == "Mati" ? 0 : c.MotionScale,
                ["edge"] = c.Edge switch { "Atas" => "top", "Kiri" => "left", "Kanan" => "right", _ => "bottom" },
                ["style"] = c.Floating ? "floating" : "full",
                ["language"] = L.English ? "en" : "id",
            };
            var text = o.ToJsonString(Pretty);
            if (text == _lastShared) return;
            _lastShared = text;
            Directory.CreateDirectory(Settings.Folder);
            var tmp = SharedFile + ".tmp";
            File.WriteAllText(tmp, text);
            File.Move(tmp, SharedFile, true);
        }
        catch (Exception e) { CrashLog.Write("Tema bersama", e); }
    }
}

/// <summary>
/// Profil: salinan pengaturan yang diberi nama, misalnya "Kerja" dan "Rumah". Catatan, pengingat,
/// isi Saku, dan hitungan aplikasi tidak ikut, jadi pindah profil tidak menghapus apa pun.
/// </summary>
public static class Profiles
{
    private static readonly string[] Kept =
    {
        nameof(Settings.Reminders), nameof(Settings.Notes), nameof(Settings.Shelf), nameof(Settings.Launches),
        nameof(Settings.Profiles), nameof(Settings.SearchHistory), nameof(Settings.FirstRunDone), nameof(Settings.PinsImported), nameof(Settings.UpdateTold),
    };

    public static IReadOnlyList<string> Names => Settings.Current.Profiles.Keys.OrderBy(k => k, StringComparer.CurrentCultureIgnoreCase).ToList();

    public static void Save(string name)
    {
        name = name.Trim();
        if (name.Length == 0) return;
        var node = JsonSerializer.SerializeToNode(Settings.Current) as JsonObject;
        if (node == null) return;
        foreach (var k in Kept) node.Remove(k);
        Settings.Current.Profiles[name] = node.ToJsonString();
        Settings.Save(false);
    }

    public static bool Apply(string name)
    {
        if (!Settings.Current.Profiles.TryGetValue(name, out var json)) return false;
        try
        {
            var cur = JsonSerializer.SerializeToNode(Settings.Current) as JsonObject;
            var over = JsonNode.Parse(json) as JsonObject;
            if (cur == null || over == null) return false;
            foreach (var (k, v) in over.ToList())
            {
                if (Kept.Contains(k)) continue;
                cur[k] = v?.DeepClone();
            }
            var next = cur.Deserialize<Settings>();
            if (next == null) return false;
            Settings.Replace(next);
            return true;
        }
        catch (Exception e) { CrashLog.Write("Profil", e); return false; }
    }

    public static void Delete(string name)
    {
        if (Settings.Current.Profiles.Remove(name)) Settings.Save(false);
    }
}
