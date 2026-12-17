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

    public static readonly (string name, string exe)[] Apps =
    {
        ("File Explorer", "explorer.exe"), ("Google Chrome", "chrome.exe"), ("Visual Studio Code", "code.exe"),
        ("Spotify", "spotify.exe"), ("Pengaturan", "settings"), ("Discord", "discord.exe"), ("Notepad", "notepad.exe"),
        ("Kalkulator", "calc"), ("Microsoft Edge", "msedge.exe"), ("Paint", "mspaint.exe"), ("Steam", "steam.exe"),
        ("OBS Studio", "obs64.exe"), ("Roblox Studio", "robloxstudio.exe"), ("Blender", "blender.exe"), ("Terminal", "wt.exe"),
        ("WhatsApp", "whatsapp.exe"), ("Word", "winword.exe"), ("Excel", "excel.exe"), ("PowerPoint", "powerpnt.exe"),
        ("Foto", "photos"), ("Jam", "clock"), ("Microsoft Store", "store"), ("Capture", "snip"), ("VLC media player", "vlc.exe"),
        ("Figma", "figma.exe"), ("Zoom", "zoom.exe"), ("Telegram", "telegram.exe"),
    };

    private static string Exe(string name) => "C:\\Apps\\" + Apps.First(a => a.name == name).exe;

    public static List<PinnedApp> DefaultPins() => new[] { "File Explorer", "Google Chrome", "Visual Studio Code", "Spotify", "Pengaturan" }
        .Select(n => new PinnedApp { Name = n, Path = "demo:" + n, Exe = Exe(n) }).ToList();

    public DemoSource()
    {
        Add("Google Chrome", "Byte Bar - GitHub");
        Add("Google Chrome", "YouTube - Musik santai");
        Add("Visual Studio Code", "BarView.cs - ByteBar");
        Add("File Explorer", "Unduhan");
        Add("Spotify", "Senja di Dermaga");
        Add("Discord", "#umum - Aetheria");
        Foreground = _wins[2].Handle;
    }

    private WinInfo Add(string app, string title)
    {
        var w = new WinInfo(new IntPtr(_next++), title, Exe(app), null, app, false, new PixelPoint(0, 0), "demo:" + app);
        _wins.Add(w);
        return w;
    }

    public void Start() { }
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
        new() { Key = "demo:onedrive", Exe = "C:\\Apps\\OneDrive.exe", Tip = "OneDrive\nSemua berkas sudah tersinkron", Icon = GlyphBitmap("cloud", "#EDEDE8") },
        new() { Key = "demo:defender", Exe = "C:\\Windows\\SecurityHealthSystray.exe", Tip = "Keamanan Windows\nTidak perlu tindakan", Icon = GlyphBitmap("shield", "#7DDC9A") },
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
    public void CopyText(string text) => Console.WriteLine("salin " + text);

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
