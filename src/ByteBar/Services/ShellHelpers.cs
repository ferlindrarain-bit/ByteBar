#if WINDOWS
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using System.Threading;
using Avalonia;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Threading;
using ByteBar.Views;

namespace ByteBar.Services;

/// <summary>Membaca pintasan .lnk.</summary>
internal static class Lnk
{
    public static (string target, string args) Resolve(string lnk)
    {
        try
        {
            var link = (IShellLinkW)new ShellLinkCom();
            try
            {
                if (((IPersistFile)link).Load(lnk, 0) != 0) return ("", "");
                var sb = new StringBuilder(1024);
                link.GetPath(sb, sb.Capacity, IntPtr.Zero, 0);
                var a = new StringBuilder(2048);
                link.GetArguments(a, a.Capacity);
                return (Environment.ExpandEnvironmentVariables(sb.ToString()), a.ToString());
            }
            finally { Marshal.ReleaseComObject(link); }
        }
        catch { return ("", ""); }
    }

    /// <summary>File .exe yang sebenarnya dijalankan pintasan (termasuk aplikasi yang lewat Update.exe).</summary>
    public static string ExeOf(string lnk)
    {
        var (t, args) = Resolve(lnk);
        if (t.EndsWith("Update.exe", StringComparison.OrdinalIgnoreCase))
        {
            var i = args.IndexOf("--processStart", StringComparison.OrdinalIgnoreCase);
            if (i >= 0)
            {
                var rest = args[(i + 14)..].Trim().Trim('"');
                var sp = rest.IndexOfAny(new[] { ' ', '"' });
                return sp > 0 ? rest[..sp] : rest;
            }
        }
        return t.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ? t : "";
    }
}

/// <summary>Daftar aplikasi untuk Start: pintasan di menu Start dan aplikasi Store.</summary>
internal static class AppCatalog
{
    private static readonly string[] Skip = { "uninstall", "hapus instal", "readme", "documentation", "help", "website", "release notes", "license", "manual" };

    public static List<LaunchItem> Load()
    {
        var items = new Dictionary<string, LaunchItem>(StringComparer.OrdinalIgnoreCase);
        foreach (var root in new[]
        {
            Environment.GetFolderPath(Environment.SpecialFolder.StartMenu),
            Environment.GetFolderPath(Environment.SpecialFolder.CommonStartMenu),
        })
        {
            if (string.IsNullOrEmpty(root) || !Directory.Exists(root)) continue;
            IEnumerable<string> files;
            try { files = Directory.EnumerateFiles(root, "*.lnk", SearchOption.AllDirectories).ToList(); }
            catch { continue; }
            foreach (var f in files)
            {
                var name = Path.GetFileNameWithoutExtension(f);
                var low = name.ToLowerInvariant();
                if (Skip.Any(low.Contains) || items.ContainsKey(name)) continue;
                items[name] = new LaunchItem { Name = name, Path = f, Exe = Lnk.ExeOf(f), IconSource = f };
            }
        }
        foreach (var (name, id) in StartApps())
        {
            if (items.ContainsKey(name) || name.Length == 0) continue;
            var low = name.ToLowerInvariant();
            if (Skip.Any(low.Contains)) continue;
            var path = "shell:AppsFolder\\" + id;
            bool store = id.Contains('!');
            items[name] = new LaunchItem
            {
                Name = name, Path = path, IconSource = path,
                Aumid = store || !id.Contains('\\') ? id : "",
                Exe = !store && id.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ? id : "",
            };
        }
        return items.Values.OrderBy(i => i.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
    }

    /// <summary>Daftar dari perintah Get-StartApps milik Windows (termasuk aplikasi Store).</summary>
    private static List<(string name, string id)> StartApps()
    {
        var list = new List<(string, string)>();
        try
        {
            var psi = new ProcessStartInfo("powershell.exe",
                "-NoProfile -NonInteractive -ExecutionPolicy Bypass -Command \"[Console]::OutputEncoding=[Text.Encoding]::UTF8; Get-StartApps | Select-Object Name,AppID | ConvertTo-Json -Compress\"")
            {
                UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, StandardOutputEncoding = Encoding.UTF8,
            };
            using var p = Process.Start(psi);
            if (p == null) return list;
            var json = p.StandardOutput.ReadToEnd();
            p.WaitForExit(15000);
            using var doc = JsonDocument.Parse(json);
            var arr = doc.RootElement.ValueKind == JsonValueKind.Array ? doc.RootElement.EnumerateArray().ToList() : new List<JsonElement> { doc.RootElement };
            foreach (var e in arr)
            {
                var n = e.TryGetProperty("Name", out var nv) ? nv.GetString() : null;
                var id = e.TryGetProperty("AppID", out var iv) ? iv.GetString() : null;
                if (!string.IsNullOrWhiteSpace(n) && !string.IsNullOrWhiteSpace(id)) list.Add((n!, id!));
            }
        }
        catch (Exception ex) { CrashLog.Write("Daftar aplikasi Store", ex); }
        return list;
    }
}

/// <summary>Mengambil aplikasi yang disematkan di taskbar Windows, sesuai urutannya.</summary>
internal static class PinImport
{
    public static List<PinnedApp> FromWindowsTaskbar()
    {
        var result = new List<PinnedApp>();
        try
        {
            var dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                @"Microsoft\Internet Explorer\Quick Launch\User Pinned\TaskBar");
            var files = Directory.Exists(dir) ? Directory.GetFiles(dir, "*.lnk").ToList() : new List<string>();
            // Urutan tersimpan di registri sebagai data biner yang berisi nama file pintasan.
            string order = "";
            try
            {
                using var k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Explorer\Taskband");
                if (k?.GetValue("Favorites") is byte[] b) order = Encoding.Unicode.GetString(b);
            }
            catch { }
            files = files.OrderBy(f =>
            {
                int i = order.IndexOf(Path.GetFileName(f), StringComparison.OrdinalIgnoreCase);
                return i < 0 ? int.MaxValue : i;
            }).ToList();
            foreach (var f in files)
            {
                var name = Path.GetFileNameWithoutExtension(f);
                result.Add(new PinnedApp { Name = name, Path = f, Exe = Lnk.ExeOf(f) });
            }
        }
        catch (Exception ex) { CrashLog.Write("Mengambil pin taskbar", ex); }
        var explorer = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe");
        if (!result.Any(p => TaskModel.ExeEquals(p.Exe, explorer)))
            result.Insert(0, new PinnedApp { Name = "File Explorer", Path = explorer, Exe = explorer });
        return result;
    }
}

/// <summary>Ikon aplikasi diambil dari Windows di utas tersendiri, lalu disimpan.</summary>
internal sealed class IconLoader : IDisposable
{
    private readonly Dictionary<string, Bitmap?> _cache = new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<string> _pending = new(StringComparer.OrdinalIgnoreCase);
    private readonly BlockingCollection<string> _queue = new();
    public event Action<string>? Ready;

    public IconLoader()
    {
        var t = new Thread(Run) { IsBackground = true, Name = "ByteBar.Icons" };
        t.SetApartmentState(ApartmentState.STA);
        t.Start();
    }

    public Bitmap? Get(string source)
    {
        if (string.IsNullOrEmpty(source)) return null;
        if (_cache.TryGetValue(source, out var b)) return b;
        if (_pending.Add(source)) _queue.Add(source);
        return null;
    }

    private void Run()
    {
        foreach (var s in _queue.GetConsumingEnumerable())
        {
            Bitmap? bmp = null;
            try { bmp = Load(s); } catch { }
            var src = s;
            var result = bmp;
            Dispatcher.UIThread.Post(() =>
            {
                _pending.Remove(src);
                _cache[src] = result ?? IconTile.Make(NameOf(src));
                Ready?.Invoke(src);
            });
        }
    }

    private static string NameOf(string s)
    {
        var n = s;
        int i = n.LastIndexOf('\\');
        if (i >= 0) n = n[(i + 1)..];
        if (n.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase) || n.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) n = n[..^4];
        return n;
    }

    private static Bitmap? Load(string source)
    {
        var path = source;
        if (path.StartsWith("shell:", StringComparison.OrdinalIgnoreCase) && !path.Contains("::"))
            path = "shell:" + path[6..];
        var iid = typeof(IShellItemImageFactory).GUID;
        if (Native.SHCreateItemFromParsingName(path, IntPtr.Zero, ref iid, out var f) != 0 || f == null) return null;
        IntPtr hbmp = IntPtr.Zero;
        try
        {
            // 0x1 = BIGGERSIZEOK, 0x4 = ICONONLY
            if (f.GetImage(new Native.SIZE { cx = 64, cy = 64 }, 0x1 | 0x4, out hbmp) != 0 || hbmp == IntPtr.Zero) return null;
            return FromHBitmap(hbmp);
        }
        finally
        {
            if (hbmp != IntPtr.Zero) Native.DeleteObject(hbmp);
            Marshal.ReleaseComObject(f);
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct BITMAPINFOHEADER
    {
        public int biSize, biWidth, biHeight;
        public ushort biPlanes, biBitCount;
        public int biCompression, biSizeImage, biXPelsPerMeter, biYPelsPerMeter, biClrUsed, biClrImportant;
    }

    [DllImport("gdi32.dll")] private static extern int GetDIBits(IntPtr hdc, IntPtr hbm, uint start, uint lines, byte[] bits, ref BITMAPINFOHEADER bmi, uint usage);
    [DllImport("user32.dll")] private static extern IntPtr GetDC(IntPtr hwnd);
    [DllImport("user32.dll")] private static extern int ReleaseDC(IntPtr hwnd, IntPtr hdc);

    private static Bitmap? FromHBitmap(IntPtr hbmp)
    {
        if (Native.GetObject(hbmp, Marshal.SizeOf<Native.BITMAP>(), out var bm) == 0) return null;
        int w = bm.bmWidth, h = Math.Abs(bm.bmHeight);
        if (w <= 0 || h <= 0) return null;
        // Minta salinan 32-bit yang urutannya pasti dari atas ke bawah, supaya ikon tidak terbalik.
        var bi = new BITMAPINFOHEADER { biSize = Marshal.SizeOf<BITMAPINFOHEADER>(), biWidth = w, biHeight = -h, biPlanes = 1, biBitCount = 32 };
        var data = new byte[w * h * 4];
        var dc = GetDC(IntPtr.Zero);
        int got;
        try { got = GetDIBits(dc, hbmp, 0, (uint)h, data, ref bi, 0); }
        finally { ReleaseDC(IntPtr.Zero, dc); }
        if (got == 0) return null;
        bool anyAlpha = false;
        for (int i = 3; i < data.Length; i += 4) if (data[i] != 0) { anyAlpha = true; break; }
        if (!anyAlpha) for (int i = 3; i < data.Length; i += 4) data[i] = 255;
        // Data yang sudah "premultiplied" tidak pernah punya warna lebih terang dari alfanya.
        bool premul = true;
        for (int i = 0; i + 3 < data.Length && premul; i += 4)
        {
            byte a = data[i + 3];
            if (data[i] > a || data[i + 1] > a || data[i + 2] > a) premul = false;
        }
        var wb = new WriteableBitmap(new PixelSize(w, h), new Vector(96, 96), PixelFormat.Bgra8888, premul ? AlphaFormat.Premul : AlphaFormat.Unpremul);
        using (var fb = wb.Lock())
        {
            for (int y = 0; y < h; y++)
                Marshal.Copy(data, y * w * 4, fb.Address + y * fb.RowBytes, w * 4);
        }
        return wb;
    }

    public void Dispose() => _queue.CompleteAdding();
}

/// <summary>Isi jendela langsung dari DWM.</summary>
internal sealed class DwmThumb : IThumb
{
    private IntPtr _t;

    private DwmThumb(IntPtr t) { _t = t; }

    public static DwmThumb? Create(IntPtr dest, IntPtr src)
    {
        if (Native.DwmRegisterThumbnail(dest, src, out var t) != 0 || t == IntPtr.Zero) return null;
        return new DwmThumb(t);
    }

    public PixelSize SourceSize
    {
        get
        {
            if (_t == IntPtr.Zero || Native.DwmQueryThumbnailSourceSize(_t, out var s) != 0) return default;
            return new PixelSize(s.cx, s.cy);
        }
    }

    public void Update(PixelRect dest, byte opacity, bool visible)
    {
        if (_t == IntPtr.Zero) return;
        var p = new Native.DWM_THUMBNAIL_PROPERTIES
        {
            dwFlags = Native.DWM_TNP_RECTDESTINATION | Native.DWM_TNP_OPACITY | Native.DWM_TNP_VISIBLE | Native.DWM_TNP_SOURCECLIENTAREAONLY,
            rcDestination = new Native.RECT { Left = dest.X, Top = dest.Y, Right = dest.Right, Bottom = dest.Bottom },
            opacity = opacity, fVisible = visible, fSourceClientAreaOnly = false,
        };
        Native.DwmUpdateThumbnailProperties(_t, ref p);
    }

    public void Dispose()
    {
        if (_t != IntPtr.Zero) Native.DwmUnregisterThumbnail(_t);
        _t = IntPtr.Zero;
    }
}
#endif

