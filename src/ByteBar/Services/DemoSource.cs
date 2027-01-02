using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using ByteBar.Views;

namespace ByteBar.Services;

/// <summary>Sumber contoh untuk uji dan pratinjau di luar Windows.</summary>
public sealed class DemoSource : ISystemSource
{
    public event Action<IReadOnlyList<WinInfo>>? WindowsChanged;
    public event Action<IntPtr>? ForegroundChanged;
    public event Action<SysStatus>? StatusChanged;
    public event Action<PixelPoint?>? FullscreenChanged;
    public event Action<string>? IconReady;

    private readonly List<WinInfo> _wins = new();
    private int _next = 100;
    public IReadOnlyList<WinInfo> Windows => _wins;
    public IntPtr Foreground { get; private set; }
    public SysStatus Status { get; private set; } = new(0.62, false, true, 76, false, 200, NetKind.Wifi, true);
    public int? Brightness { get; private set; } = 70;
    public bool DarkMode { get; private set; } = true;
    public string UserName => "Rain";

    public static (string name, string exe)[] Apps { get; } = new[]
    {
        ("File Explorer", "explorer.exe"), ("Google Chrome", "chrome.exe"), ("Visual Studio Code", "code.exe"),
        ("Spotify", "spotify.exe"), (L.T("Pengaturan", "Settings"), "settings"), ("Discord", "discord.exe"), ("Notepad", "notepad.exe"),
        (L.T("Kalkulator", "Calculator"), "calc"), ("Microsoft Edge", "msedge.exe"), ("Paint", "mspaint.exe"), ("Steam", "steam.exe"),
        ("OBS Studio", "obs64.exe"), ("Roblox Studio", "robloxstudio.exe"), ("Blender", "blender.exe"), ("Terminal", "wt.exe"),
        ("WhatsApp", "whatsapp.exe"), ("Word", "winword.exe"), ("Excel", "excel.exe"), ("PowerPoint", "powerpnt.exe"),
        (L.T("Foto", "Photos"), "photos"), (L.T("Jam", "Clock"), "clock"), ("Microsoft Store", "store"), ("Capture", "snip"), ("VLC media player", "vlc.exe"),
        ("Figma", "figma.exe"), ("Zoom", "zoom.exe"), ("Telegram", "telegram.exe"),
    };

    private static string Exe(string name) => "C:\\Apps\\" + Apps.First(a => a.name == name).exe;

    public static List<PinnedApp> DefaultPins() => new[] { "File Explorer", "Google Chrome", "Visual Studio Code", "Spotify", L.T("Pengaturan", "Settings") }
        .Select(n => new PinnedApp { Name = n, Path = "demo:" + n, Exe = Exe(n) }).ToList();

    public DemoSource()
    {
        Add("Google Chrome", "Byte Bar - GitHub");
        Add("Google Chrome", L.T("YouTube - Musik santai", "YouTube - Chill music"));
        Add("Visual Studio Code", "BarView.cs - ByteBar");
        Add("File Explorer", L.T("Unduhan", "Downloads"));
        Add("Spotify", "Senja di Dermaga");
        Add("Discord", L.T("#umum - Aetheria", "#general - Aetheria"));
        Foreground = _wins[2].Handle;
    }

    private WinInfo Add(string app, string title)
    {
        var w = new WinInfo(new IntPtr(_next++), title, Exe(app), null, app, false, new PixelPoint(0, 0), "demo:" + app);
        _wins.Add(w);
        return w;
    }

    public void Start() { DrainForTest(); }
    public void AddOwnWindow(IntPtr h) { }

    private void Changed() { WindowsChanged?.Invoke(_wins); }

    public void Activate(IntPtr h)
    {
        int i = _wins.FindIndex(w => w.Handle == h);
        if (i >= 0 && _wins[i].Minimized) { _wins[i] = _wins[i] with { Minimized = false }; Changed(); }
        Foreground = h;
        ForegroundChanged?.Invoke(h);
    }

    public void Minimize(IntPtr h)
    {
        int i = _wins.FindIndex(w => w.Handle == h);
        if (i < 0) return;
        _wins[i] = _wins[i] with { Minimized = true };
        Foreground = IntPtr.Zero;
        Changed();
        ForegroundChanged?.Invoke(Foreground);
    }

    public void Arrange(IntPtr h, string how) => Console.WriteLine($"atur {h} {how}");
    private string _power = "seimbang";
    public string PowerMode => _power;
    public bool SetPowerMode(string mode) { _power = mode; Console.WriteLine("daya " + mode); return true; }
    public (int W, int H, int Hz)? Display => (2560, 1440, 144);

    public void CloseWindow(IntPtr h)
    {
        _wins.RemoveAll(w => w.Handle == h);
        if (Foreground == h) Foreground = IntPtr.Zero;
        Changed();
    }

    public void OpenWith(string app, IReadOnlyList<string> files)
    {
        LastOpenWith = (app, files);
        Launch(app);
    }
    /// <summary>Untuk uji: aplikasi dan file terakhir yang dibuka lewat seret.</summary>
    public (string app, IReadOnlyList<string> files)? LastOpenWith { get; private set; }

    public PinnedApp? PinFromFile(string path)
    {
        if (System.IO.Directory.Exists(path)) return new PinnedApp { Name = new System.IO.DirectoryInfo(path).Name, Path = path };
        var ext = System.IO.Path.GetExtension(path).ToLowerInvariant();
        if (ext is not (".exe" or ".lnk")) return null;
        var name = System.IO.Path.GetFileNameWithoutExtension(path);
        return new PinnedApp { Name = name, Path = path, Exe = ext == ".exe" ? path : "" };
    }

    // Ikon tray contoh: obrolan, game, penyimpanan awan, dan antivirus.
    private List<TrayIcon>? _tray;
    public IReadOnlyList<TrayIcon> Tray => _tray ??= new List<TrayIcon>
    {
        new() { Key = "demo:discord", Exe = "C:\\Apps\\discord.exe", Tip = "Discord", Icon = IconTile.Make("Discord", 32) },
        new() { Key = "demo:onedrive", Exe = "C:\\Apps\\OneDrive.exe", Tip = L.T("OneDrive\nSemua berkas sudah tersinkron", "OneDrive\nAll files are up to date"), Icon = GlyphBitmap("cloud", "#EDEDE8") },
        new() { Key = "demo:defender", Exe = "C:\\Windows\\SecurityHealthSystray.exe", Tip = L.T("Keamanan Windows\nTidak perlu tindakan", "Windows Security\nNo actions needed"), Icon = GlyphBitmap("shield", "#7DDC9A") },
        new() { Key = "demo:steam", Exe = "C:\\Apps\\steam.exe", Tip = "Steam", Icon = IconTile.Make("Steam", 32) },
        new() { Key = "demo:whatsapp", Exe = "C:\\Apps\\WhatsApp.exe", Tip = "WhatsApp", Icon = GlyphBitmap("chat", "#5BD48A") },
    };
    public event Action? TrayChanged;
    public bool TrayAvailable => true;
    /// <summary>Untuk uji: klik tray terakhir yang diteruskan.</summary>
    public (string key, TrayMouse kind)? LastTray { get; private set; }
    public void TrayInput(TrayIcon icon, TrayMouse kind, PixelPoint at)
    {
        LastTray = (icon.Key, kind);
        Console.WriteLine($"tray {icon.Key} {kind} {at.X},{at.Y}");
    }
    public bool? TrayPromoted(TrayIcon icon) => icon.Key is "demo:discord" or "demo:onedrive";
    public void RaiseTray() => TrayChanged?.Invoke();

    // ---------- Isi jendela contoh untuk pratinjau ----------
    private readonly Dictionary<string, Bitmap> _shots = new();

    public Bitmap? Snapshot(WinInfo w)
    {
        if (_shots.TryGetValue(w.Title, out var b)) return b;
        try { b = DrawShot(w); } catch { return null; }
        _shots[w.Title] = b;
        return b;
    }

    private static Bitmap? Asset(string name)
    {
        try { return new Bitmap(Avalonia.Platform.AssetLoader.Open(new Uri("avares://ByteBar/Assets/" + name))); } catch { return null; }
    }

    private static Bitmap DrawShot(WinInfo w)
    {
        const int W = 440, H = 264;
        var rtb = new RenderTargetBitmap(new PixelSize(W, H), new Vector(96, 96));
        using var ctx = rtb.CreateDrawingContext();
        Avalonia.Media.IBrush B(string c) => new Avalonia.Media.SolidColorBrush(Avalonia.Media.Color.Parse(c));
        void Box(double x, double y, double ww, double hh, string c, double r = 3) => ctx.DrawRectangle(B(c), null, new Rect(x, y, ww, hh), r, r);
        void Img(Bitmap? bmp, Rect dst, double r)
        {
            if (bmp == null) { Box(dst.X, dst.Y, dst.Width, dst.Height, "#2A2A2C", r); return; }
            double s = Math.Max(dst.Width / bmp.Size.Width, dst.Height / bmp.Size.Height);
            double sw = dst.Width / s, sh = dst.Height / s;
            var src = new Rect((bmp.Size.Width - sw) / 2, (bmp.Size.Height - sh) / 2, sw, sh);
            using (ctx.PushClip(new RoundedRect(dst, r))) ctx.DrawImage(bmp, src, dst);
        }
        Box(0, 0, W, H, "#141416", 0);
        switch (w.AppName)
        {
            case "Google Chrome":
                Box(0, 0, W, 34, "#1E1F22", 0);
                Box(10, 8, 150, 20, "#2B2D31", 6);
                Box(18, 15, 90, 6, "#5E6066");
                Box(170, 9, 260, 18, "#26282C", 9);
                Box(182, 15, 120, 6, "#4A4D53");
                if (w.Title.StartsWith("YouTube"))
                {
                    Img(Asset("demo-cover.png"), new Rect(16, 46, 280, 158), 8);
                    Box(16, 198, 280, 3, "#3A3A3C", 1);
                    Box(16, 198, 120, 3, "#EDEDE8", 1);
                    Box(16, 214, 200, 9, "#DADAD5");
                    Box(16, 231, 120, 7, "#6B6B66");
                    for (int i = 0; i < 4; i++)
                    {
                        Img(Asset("hero.jpg"), new Rect(310, 46 + i * 52, 64, 42), 5);
                        Box(382, 50 + i * 52, 46, 6, "#BEBEB8");
                        Box(382, 62 + i * 52, 30, 5, "#5E5E5A");
                    }
                }
                else
                {
                    Box(24, 50, 22, 22, "#2B2D31", 11);
                    Box(54, 54, 150, 9, "#DADAD5");
                    Box(54, 67, 90, 6, "#6B6B66");
                    Box(330, 52, 86, 22, "#238636", 6);
                    Box(24, 88, 392, 1, "#2B2D31", 0);
                    Img(Asset("hero.jpg"), new Rect(24, 102, 250, 140), 8);
                    for (int i = 0; i < 7; i++) Box(290, 104 + i * 19, i % 3 == 2 ? 90 : 126, 7, i == 0 ? "#DADAD5" : "#55554F");
                }
                break;
            case "Visual Studio Code":
                Box(0, 0, 34, H, "#18181A", 0);
                for (int i = 0; i < 4; i++) Box(10, 14 + i * 30, 14, 14, i == 0 ? "#BEBEB8" : "#4A4A46", 3);
                Box(34, 0, 110, H, "#1B1B1E", 0);
                for (int i = 0; i < 9; i++) Box(46 + (i % 3 == 0 ? 0 : 10), 16 + i * 18, 60 + (i * 13) % 30, 6, i == 3 ? "#DADAD5" : "#55554F");
                Box(144, 0, W - 144, 26, "#1B1B1E", 0);
                Box(152, 6, 90, 20, "#141416", 4);
                string[] cols = { "#C586C0", "#9CDCFE", "#DCDCAA", "#4EC9B0", "#CE9178", "#6A9955" };
                for (int i = 0; i < 11; i++)
                {
                    Box(154, 38 + i * 19, 12, 5, "#3A3A38");
                    double x = 176 + (i % 4 == 0 ? 0 : i % 4 * 12);
                    int parts = 2 + i % 3;
                    for (int k = 0; k < parts; k++)
                    {
                        double ww = 22 + (i * 17 + k * 29) % 48;
                        Box(x, 38 + i * 19, ww, 6, cols[(i + k) % cols.Length]);
                        x += ww + 6;
                    }
                }
                break;
            case "Spotify":
                Img(Asset("demo-cover.png"), new Rect(20, 20, 150, 150), 8);
                Box(188, 60, 170, 14, "#EDEDE8");
                Box(188, 84, 90, 9, "#8C8C87");
                Box(188, 120, 40, 40, "#1DB954", 20);
                for (int i = 0; i < 3; i++) { Box(20, 190 + i * 22, 200, 7, "#BEBEB8"); Box(380, 190 + i * 22, 30, 7, "#5E5E5A"); }
                break;
            case "File Explorer":
                Box(0, 0, W, 34, "#1E1F22", 0);
                Box(120, 9, 300, 16, "#26282C", 8);
                Box(0, 34, 104, H - 34, "#18181A", 0);
                for (int i = 0; i < 6; i++) Box(14, 50 + i * 24, 70, 7, i == 1 ? "#DADAD5" : "#55554F");
                string[] fc = { "#FF7A6B", "#F5C84B", "#5BD48A", "#6FA8FF", "#F5C84B", "#FF7A6B", "#6FA8FF" };
                for (int i = 0; i < 7; i++)
                {
                    Box(120, 48 + i * 30, 18, 18, fc[i], 4);
                    Box(148, 53 + i * 30, 120 + (i * 31) % 70, 7, "#BEBEB8");
                    Box(360, 53 + i * 30, 50, 7, "#55554F");
                }
                break;
            default:
                Box(0, 0, 70, H, "#1B1B1E", 0);
                for (int i = 0; i < 6; i++) Box(18, 16 + i * 40, 34, 34, "#2B2D31", 17);
                for (int i = 0; i < 5; i++)
                {
                    Box(86, 24 + i * 46, 28, 28, i % 2 == 0 ? "#5865F2" : "#3BA55C", 14);
                    Box(124, 26 + i * 46, 60, 7, "#DADAD5");
                    Box(124, 40 + i * 46, 160 + (i * 41) % 120, 7, "#6B6B66");
                }
                Box(86, H - 34, W - 100, 22, "#26282C", 8);
                break;
        }
        return rtb;
    }

    private static Bitmap FileBitmap(string glyph, string color)
    {
        var c = Avalonia.Media.Color.Parse(color);
        var rtb = new Avalonia.Media.Imaging.RenderTargetBitmap(new PixelSize(64, 64), new Vector(96, 96));
        using (var ctx = rtb.CreateDrawingContext())
        {
            ctx.DrawRectangle(new Avalonia.Media.SolidColorBrush(Tone.WithAlpha(c, 0.18)), null, new Rect(2, 2, 60, 60), 16, 16);
            Glyphs.Draw(ctx, glyph, new Rect(15, 15, 34, 34), c, 3.4);
        }
        return rtb;
    }

    private static Bitmap GlyphBitmap(string glyph, string color)
    {
        var rtb = new Avalonia.Media.Imaging.RenderTargetBitmap(new PixelSize(32, 32), new Vector(96, 96));
        using (var ctx = rtb.CreateDrawingContext())
            Glyphs.Draw(ctx, glyph, new Rect(2, 2, 28, 28), Avalonia.Media.Color.Parse(color), 2.2);
        return rtb;
    }

    public void Launch(string path)
    {
        var name = path.StartsWith("demo:") ? path[5..] : System.IO.Path.GetFileNameWithoutExtension(path);
        if (!Apps.Any(a => a.name == name)) return;
        DispatcherTimer.RunOnce(() =>
        {
            var w = Add(name, name);
            Foreground = w.Handle;
            Changed();
            ForegroundChanged?.Invoke(Foreground);
        }, TimeSpan.FromMilliseconds(900));
    }

    public void OpenUri(string uri) => Console.WriteLine("buka " + uri);

    public void SetVolume(double v) { Status = Status with { Volume = Math.Clamp(v, 0, 1), Muted = false }; StatusChanged?.Invoke(Status); }
    public void ChangeVolume(double d) => SetVolume(Status.Volume + d);
    public void ToggleMute() { Status = Status with { Muted = !Status.Muted }; StatusChanged?.Invoke(Status); }
    public void SetBrightness(int v) => Brightness = Math.Clamp(v, 0, 100);
    public void SetDarkMode(bool dark) => DarkMode = dark;
    public void ShowDesktop() => Console.WriteLine("desktop");
    public void Lock() => Console.WriteLine("kunci");
    public void Sleep() => Console.WriteLine("tidur");
    public void Restart() => Console.WriteLine("mulai ulang");
    public void Shutdown() => Console.WriteLine("matikan");
    public void SignOut() => Console.WriteLine("keluar akun");
    public void PeekWindowsTaskbar() => Console.WriteLine("intip taskbar");
    public void CopyText(string text) { Console.WriteLine("salin " + text); Clips.Add(text); }
    public void CopySecret(string text) => Console.WriteLine("salin rahasia (" + text.Length + " karakter)");
    public void LaunchAdmin(string path) => Console.WriteLine("jalankan sebagai admin " + path);
    public void Reveal(string path) => Console.WriteLine("tampilkan di folder " + path);
    public void ClearClipboard() => Console.WriteLine("papan klip dikosongkan");

    public Task<List<LaunchItem>> LoadAppsAsync() => Task.FromResult(Apps
        .Select(a => new LaunchItem { Name = a.name, Path = "demo:" + a.name, Exe = "C:\\Apps\\" + a.exe, IconSource = "demo:" + a.name })
        .OrderBy(a => a.Name, StringComparer.OrdinalIgnoreCase).ToList());

    private readonly Dictionary<string, Bitmap> _icons = new();
    public Bitmap? GetIcon(string source)
    {
        if (_icons.TryGetValue(source, out var b)) return b;
        // File biasa (untuk Saku): ikon jenis file.
        var ext = System.IO.Path.GetExtension(source).ToLowerInvariant();
        var kind = ext switch
        {
            ".pdf" => ("doc", "#FF7A6B"), ".docx" or ".doc" or ".txt" => ("doc", "#6FA8FF"), ".xlsx" or ".csv" => ("doc", "#5BD48A"),
            ".jpg" or ".jpeg" or ".png" or ".heic" => ("image", "#F5C84B"), ".zip" => ("folder", "#C8C8C2"), ".mp4" => ("play", "#C79BFF"),
            _ => ((string, string)?)null,
        };
        if (kind is { } k && !source.StartsWith("demo:"))
        {
            b = FileBitmap(k.Item1, k.Item2);
            _icons[source] = b;
            return b;
        }
        var name = source.StartsWith("demo:") ? source[5..] : System.IO.Path.GetFileNameWithoutExtension(source);
        b = IconTile.Make(name);
        _icons[source] = b;
        return b;
    }

    public Task<string?> WifiNameAsync() => Task.FromResult<string?>("Rumah 5G");
    public IThumb? CreateThumbnail(IntPtr destWindow, IntPtr source) => null;

    // Untuk uji: pura-pura ada aplikasi layar penuh / status berubah.
    public void RaiseFullscreen(PixelPoint? p) => FullscreenChanged?.Invoke(p);
    /// <summary>Hanya untuk uji: BYTEBAR_TEST_BATTERY=1 membuat baterai turun cepat sampai 9%, lalu diisi sampai penuh.</summary>
    private void DrainForTest()
    {
        if (Environment.GetEnvironmentVariable("BYTEBAR_TEST_BATTERY") != "1") return;
        Status = Status with { Battery = 23, Charging = false, BatteryMinutes = 48 };
        Avalonia.Threading.DispatcherTimer.Run(() =>
        {
            var st = Status;
            if (!st.Charging) st = st.Battery <= 9 ? st with { Charging = true } : st with { Battery = st.Battery - 1, BatteryMinutes = Math.Max(5, st.BatteryMinutes - 3) };
            else st = st with { Battery = Math.Min(100, st.Battery + 13) };
            RaiseStatus(st);
            return st.Battery < 100 || !st.Charging;
        }, TimeSpan.FromSeconds(1.5));
    }

    public void RaiseStatus(SysStatus s) { Status = s; StatusChanged?.Invoke(s); }

    public void Dispose() { }

    // Media contoh: lagu yang sedang diputar di Spotify.
    public MediaInfo? Media { get; private set; } = new("Senja di Dermaga", "Arunika", "Spotify.exe", true, DemoCover(), true, true);
    private static Avalonia.Media.Imaging.Bitmap? DemoCover()
    {
        try { return new Avalonia.Media.Imaging.Bitmap(Avalonia.Platform.AssetLoader.Open(new Uri("avares://ByteBar/Assets/demo-cover.png"))); }
        catch { return null; }
    }
    public event Action<MediaInfo?>? MediaChanged;
    public void SendMedia(MediaCmd cmd)
    {
        if (Media == null) return;
        Media = cmd switch
        {
            MediaCmd.PlayPause => Media with { Playing = !Media.Playing },
            MediaCmd.Next => Media with { Title = "Lampu Kota", Playing = true },
            _ => Media with { Title = "Senja di Dermaga", Playing = true },
        };
        MediaChanged?.Invoke(Media);
    }
}
