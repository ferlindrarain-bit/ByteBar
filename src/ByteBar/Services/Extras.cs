using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using Avalonia.Threading;

namespace ByteBar.Services;

/// <summary>
/// Riwayat teks yang baru disalin, untuk ditempel lagi dari Start. Hanya disimpan di memori selama Byte Bar
/// berjalan, tidak pernah ke disk, dan isi yang ditandai rahasia oleh pengelola kata sandi dilewati.
/// </summary>
public static class Clips
{
    public const int Max = 15;
    private const int MaxChars = 4000;
    private static readonly List<string> _items = new();
#if WINDOWS
    private static DispatcherTimer? _timer;
    private static uint _seq;
#endif

    public static event Action? Changed;
    public static IReadOnlyList<string> Items => _items;

    public static void Start()
    {
#if WINDOWS
        _seq = Native.GetClipboardSequenceNumber();
        _timer ??= new DispatcherTimer(TimeSpan.FromMilliseconds(800), DispatcherPriority.Background, (_, _) => Poll());
        if (Settings.Current.ClipHistory) _timer.Start();
        Settings.Changed += () => { if (Settings.Current.ClipHistory) _timer.Start(); else { _timer.Stop(); Clear(); } };
#else
        // Data contoh supaya Start bisa dicoba di luar Windows.
        if (Environment.GetEnvironmentVariable("BYTEBAR_TEST_CURSOR") != null)
        {
            Add("Jl. Merdeka No. 17, Bandung 40115");
            Add("https://github.com/ferlindrarain-bit/ByteBar");
            Add("Rapat tim dipindah ke Kamis jam 10, ruang Cendana.");
        }
#endif
    }

    public static void Add(string? text)
    {
        if (!Settings.Current.ClipHistory || string.IsNullOrWhiteSpace(text)) return;
        if (text.Length > MaxChars) text = text[..MaxChars];
        int i = _items.IndexOf(text);
        if (i == 0) return;
        if (i > 0) _items.RemoveAt(i);
        _items.Insert(0, text);
        while (_items.Count > Max) _items.RemoveAt(_items.Count - 1);
        Changed?.Invoke();
    }

    public static void Remove(string text) { if (_items.Remove(text)) Changed?.Invoke(); }

    public static void Clear() { if (_items.Count == 0) return; _items.Clear(); Changed?.Invoke(); }

    /// <summary>Satu baris pendek untuk ditampilkan.</summary>
    public static string Preview(string text, int max = 70)
    {
        var s = Regex.Replace(text, @"\s+", " ").Trim();
        return s.Length > max ? s[..(max - 1)].TrimEnd() + "…" : s;
    }

#if WINDOWS
    private static uint _fmtExclude, _fmtHistory, _fmtIgnore;

    private static void Poll()
    {
        uint seq = Native.GetClipboardSequenceNumber();
        if (seq == _seq) return;
        _seq = seq;
        try
        {
            if (_fmtExclude == 0)
            {
                _fmtExclude = Native.RegisterClipboardFormat("ExcludeClipboardContentFromMonitorProcessing");
                _fmtHistory = Native.RegisterClipboardFormat("CanIncludeInClipboardHistory");
                _fmtIgnore = Native.RegisterClipboardFormat("Clipboard Viewer Ignore");
            }
            // Pengelola kata sandi menandai salinan rahasia; yang begitu tidak disimpan.
            if (Native.IsClipboardFormatAvailable(_fmtExclude) || Native.IsClipboardFormatAvailable(_fmtIgnore)) return;
            if (!Native.IsClipboardFormatAvailable(13)) return;
            if (!Native.OpenClipboard(IntPtr.Zero)) return;
            string? text = null;
            try
            {
                if (Native.IsClipboardFormatAvailable(_fmtHistory))
                {
                    var hh = Native.GetClipboardData(_fmtHistory);
                    if (hh != IntPtr.Zero)
                    {
                        var p = Native.GlobalLock(hh);
                        try { if (p != IntPtr.Zero && Marshal.ReadInt32(p) == 0) return; }
                        finally { Native.GlobalUnlock(hh); }
                    }
                }
                var h = Native.GetClipboardData(13);
                if (h != IntPtr.Zero)
                {
                    var p = Native.GlobalLock(h);
                    try
                    {
                        if (p != IntPtr.Zero)
                        {
                            long size = (long)Native.GlobalSize(h);
                            int chars = (int)Math.Min(size / 2, MaxChars + 1);
                            text = Marshal.PtrToStringUni(p, chars);
                            int z = text.IndexOf('\0');
                            if (z >= 0) text = text[..z];
                        }
                    }
                    finally { Native.GlobalUnlock(h); }
                }
            }
            finally { Native.CloseClipboard(); }
            if (text != null) Add(text);
        }
        catch (Exception e) { CrashLog.Write("Riwayat salinan", e); }
    }
#endif
}

/// <summary>Satu catatan cepat.</summary>
public sealed class Note
{
    public string Text { get; set; } = "";
    public DateTime Made { get; set; }
}

/// <summary>Catatan cepat dari Start ("catat beli telur") yang tampil di kalender.</summary>
public static class Notes
{
    public const int Max = 30;
    public static event Action? Changed;
    public static IReadOnlyList<Note> All => Settings.Current.Notes.OrderByDescending(n => n.Made).ToList();

    private static readonly Regex Prefix = new(@"^\s*(?:catat|catatan:|note|jot)\s+(?<t>.+)$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    public static bool TryParse(string q, out string text)
    {
        text = "";
        var m = Prefix.Match(q ?? "");
        if (!m.Success) return false;
        text = Regex.Replace(m.Groups["t"].Value, @"\s+", " ").Trim().TrimStart(':', '-', ' ');
        if (text.Length == 0 || text.Length > 200) return false;
        text = char.ToUpper(text[0], CultureInfo.CurrentCulture) + text[1..];
        return true;
    }

    public static void Add(string text)
    {
        var list = Settings.Current.Notes;
        list.RemoveAll(n => string.Equals(n.Text, text, StringComparison.OrdinalIgnoreCase));
        list.Add(new Note { Text = text, Made = DateTime.UtcNow });
        while (list.Count > Max) list.Remove(list.OrderBy(n => n.Made).First());
        Settings.Save(false);
        Changed?.Invoke();
    }

    public static void Remove(Note n)
    {
        if (!Settings.Current.Notes.Remove(n)) return;
        Settings.Save(false);
        Changed?.Invoke();
    }
}

/// <summary>Pemakaian prosesor, memori, dan disk sistem, untuk Pusat cepat.</summary>
public static class SysMeter
{
    public readonly record struct Reading(double Cpu, double Ram, double RamUsedGb, double RamTotalGb, double DiskFreeGb, double DiskTotalGb, string Drive);

#if WINDOWS
    private static ulong _idle, _kernel, _user;
#else
    private static int _demo;
#endif

    private static Reading _last;
    private static DateTime _lastAt;

    /// <summary>Bacaan terbaru. Kalau ada yang baru membaca kurang dari sedetik lalu, hasil itu dipakai lagi supaya hitungan prosesor tetap benar.</summary>
    public static Reading Latest()
    {
        if ((DateTime.UtcNow - _lastAt).TotalMilliseconds < 900) return _last;
        return Read();
    }

    public static Reading Read()
    {
        _lastAt = DateTime.UtcNow;
        _last = ReadNow();
        return _last;
    }

    private static Reading ReadNow()
    {
        double cpu = 0, ram = 0, used = 0, total = 0;
#if WINDOWS
        if (Native.GetSystemTimes(out var idle, out var kernel, out var user))
        {
            ulong di = idle - _idle, dk = kernel - _kernel, du = user - _user;
            if (_kernel != 0 && dk + du > 0) cpu = Math.Clamp((double)(dk + du - di) / (dk + du) * 100, 0, 100);
            _idle = idle; _kernel = kernel; _user = user;
        }
        var ms = new Native.MEMORYSTATUSEX { dwLength = (uint)Marshal.SizeOf<Native.MEMORYSTATUSEX>() };
        if (Native.GlobalMemoryStatusEx(ref ms) && ms.ullTotalPhys > 0)
        {
            total = ms.ullTotalPhys / 1073741824.0;
            used = (ms.ullTotalPhys - ms.ullAvailPhys) / 1073741824.0;
            ram = used / total * 100;
        }
#else
        _demo++;
        cpu = 18 + 9 * Math.Sin(_demo * 0.7);
        total = 16; used = 9.4 + 0.2 * Math.Sin(_demo * 0.3); ram = used / total * 100;
#endif
        double free = 0, size = 0;
        string drive = "";
        try
        {
            var root = Path.GetPathRoot(Environment.GetFolderPath(Environment.SpecialFolder.System));
            if (string.IsNullOrEmpty(root)) root = Path.GetPathRoot(Environment.CurrentDirectory) ?? "/";
            var d = new DriveInfo(root);
            if (d.IsReady) { free = d.AvailableFreeSpace / 1073741824.0; size = d.TotalSize / 1073741824.0; }
            drive = root.TrimEnd('\\', '/');
        }
        catch { }
#if !WINDOWS
        size = 476; free = 128.4; drive = "C:";
#endif
        return new Reading(cpu, ram, used, total, free, size, drive.Length == 0 ? "C:" : drive);
    }
}

/// <summary>File yang baru dibuka di Windows (folder Recent), untuk dicari dari Start.</summary>
public static class RecentFiles
{
    public sealed record Item(string Name, string Path, DateTime When);

    private static List<Item> _cache = new();
    private static DateTime _read;

    public static IReadOnlyList<Item> Get()
    {
        if (!Settings.Current.ShowRecentFiles) return Array.Empty<Item>();
        if ((DateTime.UtcNow - _read).TotalSeconds < 5) return _cache;
        _read = DateTime.UtcNow;
        try { _cache = Read(); }
        catch (Exception e) { CrashLog.Write("File terbaru", e); _cache = new(); }
        return _cache;
    }

    private static List<Item> Read()
    {
#if WINDOWS
        var dir = System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Microsoft", "Windows", "Recent");
        if (!Directory.Exists(dir)) return new();
        return new DirectoryInfo(dir).EnumerateFiles("*.lnk")
            .OrderByDescending(f => f.LastWriteTimeUtc).Take(150)
            .Select(f => new Item(System.IO.Path.GetFileNameWithoutExtension(f.Name), f.FullName, f.LastWriteTime))
            // Folder dan drive juga tercatat di Recent; yang dicari di sini file yang punya ekstensi.
            .Where(i => System.IO.Path.HasExtension(i.Name) && !i.Name.EndsWith(":", StringComparison.Ordinal))
            .ToList();
#else
        if (Environment.GetEnvironmentVariable("BYTEBAR_TEST_CURSOR") == null) return new();
        var now = DateTime.Now;
        return new List<Item>
        {
            new("Proposal Klien Aetheria.pdf", "/tmp/Proposal Klien Aetheria.pdf", now.AddMinutes(-12)),
            new("Anggaran 2027.xlsx", "/tmp/Anggaran 2027.xlsx", now.AddHours(-2)),
            new("Foto tim di Bandung.jpg", "/tmp/Foto tim di Bandung.jpg", now.AddHours(-5)),
            new("Catatan rapat Senin.docx", "/tmp/Catatan rapat Senin.docx", now.AddDays(-1)),
            new("Laporan bulanan November.pdf", "/tmp/Laporan bulanan November.pdf", now.AddDays(-3)),
        };
#endif
    }

    /// <summary>"12 menit lalu", "kemarin", "3 hari lalu".</summary>
    public static string Ago(DateTime when, DateTime now)
    {
        var d = now - when;
        if (d.TotalMinutes < 1) return L.T("baru saja", "just now");
        if (d.TotalMinutes < 60) return L.T($"{(int)d.TotalMinutes} menit lalu", $"{(int)d.TotalMinutes} min ago");
        if (when.Date == now.Date) return L.T($"{(int)d.TotalHours} jam lalu", $"{(int)d.TotalHours} h ago");
        if (when.Date == now.Date.AddDays(-1)) return L.T("kemarin", "yesterday");
        if (d.TotalDays < 7) return L.T($"{(int)Math.Ceiling(d.TotalDays)} hari lalu", $"{(int)Math.Ceiling(d.TotalDays)} days ago");
        return when.ToString("d MMM", L.Culture);
    }

    /// <summary>Jenis file dalam kata biasa, dari ekstensinya.</summary>
    public static string Kind(string name)
    {
        var e = System.IO.Path.GetExtension(name).ToLowerInvariant();
        return e switch
        {
            ".pdf" => "PDF",
            ".doc" or ".docx" or ".odt" or ".rtf" => L.T("Dokumen", "Document"),
            ".xls" or ".xlsx" or ".csv" or ".ods" => L.T("Lembar kerja", "Spreadsheet"),
            ".ppt" or ".pptx" or ".odp" => L.T("Presentasi", "Presentation"),
            ".jpg" or ".jpeg" or ".png" or ".gif" or ".webp" or ".heic" or ".bmp" => L.T("Gambar", "Image"),
            ".mp4" or ".mkv" or ".mov" or ".avi" => "Video",
            ".mp3" or ".wav" or ".flac" or ".m4a" => L.T("Audio", "Audio"),
            ".zip" or ".rar" or ".7z" => L.T("Arsip", "Archive"),
            ".txt" or ".md" => L.T("Teks", "Text"),
            _ => e.Length > 1 ? e[1..].ToUpperInvariant() : L.T("File", "File"),
        };
    }
}

/// <summary>Kapan memberi tahu soal baterai: sekali saat turun ke 20% dan 10%, dan sekali saat penuh sambil diisi.</summary>
public static class BatteryAlert
{
    public enum Kind { None, Low, VeryLow, Full }

    public static Kind Check(SysStatus? prev, SysStatus cur)
    {
        if (!cur.HasBattery || prev is not { HasBattery: true } p) return Kind.None;
        if (!cur.Charging)
        {
            if (cur.Battery <= 10 && (p.Battery > 10 || p.Charging)) return Kind.VeryLow;
            if (cur.Battery <= 20 && cur.Battery > 10 && (p.Battery > 20 || p.Charging)) return Kind.Low;
        }
        else if (cur.Battery >= 100 && p.Battery < 100) return Kind.Full;
        return Kind.None;
    }
}

/// <summary>Kota yang jamnya disematkan di kalender (paling banyak 3).</summary>
public static class WorldClockPins
{
    public const int Max = 3;
    public static event Action<string, bool>? Toggled;
    public static event Action? Changed;

    public static void Toggle(string label)
    {
        var list = Settings.Current.WorldClocks;
        int i = list.FindIndex(x => string.Equals(x, label, StringComparison.OrdinalIgnoreCase));
        bool added;
        if (i >= 0) { list.RemoveAt(i); added = false; }
        else
        {
            list.Add(label);
            while (list.Count > Max) list.RemoveAt(0);
            added = true;
        }
        Settings.Save(false);
        Changed?.Invoke();
        Toggled?.Invoke(label, added);
    }
}
