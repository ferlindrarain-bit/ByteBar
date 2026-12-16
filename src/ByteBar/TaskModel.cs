using System;
using System.Collections.Generic;
using System.Linq;
using ByteBar.Services;

namespace ByteBar;

/// <summary>
/// Menggabungkan aplikasi yang disematkan dengan jendela yang sedang terbuka menjadi daftar tombol.
/// Urutan tetap: yang disematkan dulu, lalu aplikasi lain sesuai urutan dibuka.
/// </summary>
public sealed class TaskModel
{
    private readonly ISystemSource _src;
    private readonly List<string> _order = new();
    public List<AppGroup> Groups { get; private set; } = new();
    public IntPtr Foreground => _src.Foreground;
    public event Action? Changed;
    /// <summary>Jendela terakhir yang aktif per kelompok, untuk berpindah antar jendela.</summary>
    private readonly Dictionary<string, int> _cycle = new();

    public TaskModel(ISystemSource src)
    {
        _src = src;
        src.WindowsChanged += _ => Rebuild();
        src.ForegroundChanged += _ => Changed?.Invoke();
        Settings.Changed += Rebuild;
        Rebuild();
    }

    public static bool Matches(PinnedApp p, WinInfo w)
    {
        if (p.Aumid.Length > 0 && w.Aumid != null && string.Equals(p.Aumid, w.Aumid, StringComparison.OrdinalIgnoreCase)) return true;
        if (ExeEquals(p.Exe, w.ExePath))
            return p.Aumid.Length == 0 || w.Aumid == null;
        return false;
    }

    /// <summary>Sama persis, atau pin hanya menyimpan nama file (misalnya aplikasi yang dibuka lewat Update.exe).</summary>
    public static bool ExeEquals(string pinExe, string winExe)
    {
        if (pinExe.Length == 0 || winExe.Length == 0) return false;
        if (string.Equals(pinExe, winExe, StringComparison.OrdinalIgnoreCase)) return true;
        if (pinExe.IndexOfAny(new[] { '\\', '/' }) < 0)
            return string.Equals(pinExe, winExe[(winExe.LastIndexOfAny(new[] { '\\', '/' }) + 1)..], StringComparison.OrdinalIgnoreCase);
        return false;
    }

    public static string KeyOf(WinInfo w) => w.Aumid is { Length: > 0 } a ? "id:" + a.ToLowerInvariant() : "exe:" + w.ExePath.ToLowerInvariant();

    public void Rebuild()
    {
        var pins = Settings.Current.Pinned;
        var groups = new List<AppGroup>();
        var byPin = new Dictionary<PinnedApp, AppGroup>();
        foreach (var p in pins)
        {
            var g = new AppGroup { Key = "pin:" + p.Path.ToLowerInvariant(), Name = p.Name, Pin = p, IconSource = p.Path };
            byPin[p] = g;
            groups.Add(g);
        }
        var loose = new Dictionary<string, AppGroup>();
        foreach (var w in _src.Windows)
        {
            var pin = pins.FirstOrDefault(p => Matches(p, w));
            if (pin != null) { byPin[pin].Windows.Add(w); continue; }
            var key = KeyOf(w);
            if (!loose.TryGetValue(key, out var g))
            {
                g = new AppGroup { Key = key, Name = w.AppName, IconSource = w.IconSource };
                loose[key] = g;
            }
            g.Windows.Add(w);
        }
        foreach (var k in loose.Keys) if (!_order.Contains(k)) _order.Add(k);
        _order.RemoveAll(k => !loose.ContainsKey(k));
        foreach (var k in _order) groups.Add(loose[k]);
        Groups = groups;
        Changed?.Invoke();
    }

    /// <summary>Klik kiri pada tombol aplikasi.</summary>
    public void Click(AppGroup g, Func<WinInfo, bool> visibleHere)
    {
        var wins = g.Windows.Where(visibleHere).ToList();
        if (wins.Count == 0) wins = g.Windows;
        if (wins.Count == 0)
        {
            if (g.Pin != null) _src.Launch(g.Pin.Path);
            return;
        }
        var fg = _src.Foreground;
        int idx = wins.FindIndex(w => w.Handle == fg);
        if (wins.Count == 1)
        {
            if (idx == 0 && !wins[0].Minimized) _src.Minimize(wins[0].Handle);
            else _src.Activate(wins[0].Handle);
            return;
        }
        // Beberapa jendela: kalau salah satunya sedang aktif, pindah ke berikutnya.
        var next = idx >= 0 ? wins[(idx + 1) % wins.Count] : wins[0];
        _src.Activate(next.Handle);
    }

    public void Launch(AppGroup g)
    {
        if (g.Pin != null) { _src.Launch(g.Pin.Path); return; }
        var w = g.Windows.FirstOrDefault();
        if (w == null) return;
        if (w.Aumid is { Length: > 0 }) _src.Launch("shell:AppsFolder\\" + w.Aumid);
        else _src.Launch(w.ExePath);
    }

    /// <summary>Buka file-file yang diseret ke ikon dengan aplikasi grup ini.</summary>
    public void OpenWith(AppGroup g, IReadOnlyList<string> files)
    {
        var w = g.Windows.FirstOrDefault();
        string app = "";
        if (g.Pin is { } pin)
            app = pin.Aumid is { Length: > 0 } pa ? "shell:AppsFolder\\" + pa : pin.Exe is { Length: > 0 } pe ? pe : pin.Path;
        else if (w != null)
            app = w.Aumid is { Length: > 0 } a ? "shell:AppsFolder\\" + a : w.ExePath;
        if (app.Length == 0) return;
        _src.OpenWith(app, files);
    }

    /// <summary>Sematkan .exe atau .lnk yang dijatuhkan di bar, di posisi tertentu. True kalau ada yang baru.</summary>
    public bool PinFiles(IReadOnlyList<string> files, int index)
    {
        bool any = false;
        var l = Settings.Current.Pinned;
        foreach (var f in files)
        {
            if (_src.PinFromFile(f) is not { } p) continue;
            if (l.Any(x => string.Equals(x.Path, p.Path, StringComparison.OrdinalIgnoreCase)
                || (p.Exe.Length > 0 && ExeEquals(x.Exe, p.Exe)))) continue;
            l.Insert(Math.Clamp(index++, 0, l.Count), p);
            any = true;
        }
        if (any) Settings.Save();
        return any;
    }

    public void Pin(AppGroup g)
    {
        if (g.Pin != null) return;
        var w = g.Windows.FirstOrDefault();
        if (w == null) return;
        var p = w.Aumid is { Length: > 0 } a
            ? new PinnedApp { Name = g.Name, Path = "shell:AppsFolder\\" + a, Aumid = a, Exe = w.ExePath }
            : new PinnedApp { Name = g.Name, Path = w.ExePath, Exe = w.ExePath };
        Settings.Current.Pinned.Add(p);
        Settings.Save();
    }

    public static void PinItem(LaunchItem it)
    {
        if (IsPinned(it)) return;
        Settings.Current.Pinned.Add(it.ToPin());
        Settings.Save();
    }

    public static bool IsPinned(LaunchItem it) => Settings.Current.Pinned.Any(p =>
        string.Equals(p.Path, it.Path, StringComparison.OrdinalIgnoreCase)
        || (it.Aumid.Length > 0 && string.Equals(p.Aumid, it.Aumid, StringComparison.OrdinalIgnoreCase)));

    public static void UnpinItem(LaunchItem it)
    {
        Settings.Current.Pinned.RemoveAll(p => string.Equals(p.Path, it.Path, StringComparison.OrdinalIgnoreCase)
            || (it.Aumid.Length > 0 && string.Equals(p.Aumid, it.Aumid, StringComparison.OrdinalIgnoreCase)));
        Settings.Save();
    }

    public void Unpin(AppGroup g)
    {
        if (g.Pin == null) return;
        Settings.Current.Pinned.Remove(g.Pin);
        Settings.Save();
    }

    /// <summary>Pindahkan aplikasi yang disematkan ke urutan baru (setelah diseret).</summary>
    public void MovePin(PinnedApp p, int newIndex)
    {
        var l = Settings.Current.Pinned;
        int old = l.IndexOf(p);
        if (old < 0) return;
        newIndex = Math.Clamp(newIndex, 0, l.Count - 1);
        if (old == newIndex) { Rebuild(); return; }
        l.RemoveAt(old);
        l.Insert(newIndex, p);
        Settings.Save();
    }

    public void CloseAll(AppGroup g)
    {
        foreach (var w in g.Windows) _src.CloseWindow(w.Handle);
    }
}
