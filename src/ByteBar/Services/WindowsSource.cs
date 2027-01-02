#if WINDOWS
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Management;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Media.Imaging;
using Avalonia.Threading;

namespace ByteBar.Services;

/// <summary>Membaca dan mengatur Windows yang asli: jendela, ikon, volume, baterai, jaringan.</summary>
public sealed class WindowsSource : ISystemSource
{
    public event Action<IReadOnlyList<WinInfo>>? WindowsChanged;
    public event Action<IntPtr>? ForegroundChanged;
    public event Action<SysStatus>? StatusChanged;
    public event Action<PixelPoint?>? FullscreenChanged;
    public event Action<string>? IconReady;

    public IReadOnlyList<WinInfo> Windows { get; private set; } = Array.Empty<WinInfo>();
    public IntPtr Foreground { get; private set; }
    public SysStatus Status { get; private set; }
    public int? Brightness { get; private set; }
    public string UserName { get; } = ReadUserName();

    private readonly CancellationTokenSource _cts = new();
    private readonly HashSet<IntPtr> _own = new();
    private readonly object _ownLock = new();
    private readonly IconLoader _icons = new();
    private readonly Dictionary<uint, string> _exeByPid = new();
    private readonly Dictionary<IntPtr, string?> _aumidByHwnd = new();
    private readonly Dictionary<string, string> _nameByExe = new(StringComparer.OrdinalIgnoreCase);
    private Dictionary<string, string> _nameByAumid = new(StringComparer.OrdinalIgnoreCase);
    private string _winSig = "";
    private PixelPoint? _fullscreen;
    private readonly object _volLock = new();
    private double _pendingDelta;
    private double? _pendingSet;
    private bool _pendingMuteToggle;
    private int? _pendingBrightness;
    private readonly AutoResetEvent _brightSignal = new(false);

    public WindowsSource()
    {
        _icons.Ready += s => IconReady?.Invoke(s);
        Status = new SysStatus(0, false, false, 0, false, -1, NetKind.None, true);
    }

    public void Start()
    {
        new Thread(WindowLoop) { IsBackground = true, Name = "ByteBar.Windows" }.Start();
        new Thread(PollLoop) { IsBackground = true, Name = "ByteBar.Poll" }.Start();
        new Thread(BrightnessLoop) { IsBackground = true, Name = "ByteBar.Brightness" }.Start();
        _media.Changed += m => MediaChanged?.Invoke(m);
        _media.Start();
        Post(() =>
        {
            _tray.Changed += () => TrayChanged?.Invoke();
            ApplyTraySetting();
            Settings.Changed += ApplyTraySetting;
        });
    }

    // ---------------- Tray ----------------
    private readonly TrayService _tray = new();
    public IReadOnlyList<TrayIcon> Tray => _tray.Icons;
    public event Action? TrayChanged;
    public bool TrayAvailable => _tray.Running;
    public void TrayInput(TrayIcon icon, TrayMouse kind, PixelPoint at) => _tray.Input(icon, kind, at);

    private void ApplyTraySetting()
    {
        bool want = Settings.Current.TrayIcons;
        if (want == _tray.Running) return;
        if (want) _tray.Start(); else _tray.Stop();
        TrayChanged?.Invoke();
    }

    /// <summary>Letak bar utama, dipakai jendela tray supaya aplikasi lain tahu letak taskbar.</summary>
    public void SetTrayRect(PixelRect r) => _tray.SetRect(r);

    private Dictionary<string, bool>? _promoted;
    private DateTime _promotedAt;

    /// <summary>Windows 11 mencatat ikon mana yang ditaruh di taskbar (IsPromoted) per aplikasi.</summary>
    public bool? TrayPromoted(TrayIcon icon)
    {
        if (_promoted == null || DateTime.UtcNow - _promotedAt > TimeSpan.FromSeconds(20))
        {
            _promotedAt = DateTime.UtcNow;
            var map = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);
            try
            {
                using var root = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Control Panel\NotifyIconSettings");
                if (root != null)
                    foreach (var n in root.GetSubKeyNames())
                    {
                        using var k = root.OpenSubKey(n);
                        if (k?.GetValue("ExecutablePath") is not string path) continue;
                        var file = path.Replace('/', '\\');
                        file = file[(file.LastIndexOf('\\') + 1)..].ToLowerInvariant();
                        bool on = k.GetValue("IsPromoted") is int v && v != 0;
                        map[file] = map.TryGetValue(file, out var prev) ? prev || on : on;
                    }
                _promoted = root == null ? null : map;
            }
            catch { _promoted = null; }
            if (_promoted == null) return null;
        }
        // Di Windows 11, ikon baru masuk daftar tersembunyi dulu, sama seperti di taskbar Windows.
        return _promoted.TryGetValue(icon.ExeName, out var p) && p;
    }

    private static void Post(Action a) => Dispatcher.UIThread.Post(a);

    public void AddOwnWindow(IntPtr h)
    {
        if (h == IntPtr.Zero) return;
        lock (_ownLock) _own.Add(h);
    }

    private bool IsOwn(IntPtr h) { lock (_ownLock) return _own.Contains(h); }

    // ---------------- Jendela ----------------

    private void WindowLoop()
    {
        int tick = 0;
        while (!_cts.IsCancellationRequested)
        {
            try
            {
                var fg = Native.GetForegroundWindow();
                if (fg != Foreground && !IsOwn(fg))
                {
                    Foreground = fg;
                    var f = fg;
                    Post(() => ForegroundChanged?.Invoke(f));
                }
                if (tick % 3 == 0)
                {
                    var list = Enumerate();
                    var sig = string.Join("|", list.Select(w => $"{w.Handle}:{w.Title}:{w.Minimized}:{w.Monitor}"));
                    if (sig != _winSig)
                    {
                        _winSig = sig;
                        Post(() => { Windows = list; WindowsChanged?.Invoke(list); });
                    }
                }
                if (tick % 5 == 0) CheckFullscreen();
            }
            catch (Exception ex) { CrashLog.Write("Membaca jendela", ex); }
            tick++;
            Thread.Sleep(100);
        }
    }

    private static readonly HashSet<string> SkipClasses = new()
    {
        "Progman", "WorkerW", "Shell_TrayWnd", "Shell_SecondaryTrayWnd", "Windows.UI.Core.CoreWindow",
        "NotifyIconOverflowWindow", "TopLevelWindowForOverflowXamlIsland", "XamlExplorerHostIslandWindow",
        "ForegroundStaging", "Xaml_WindowedPopupClass", "MultitaskingViewFrame", "TaskListThumbnailWnd",
    };

    private List<WinInfo> Enumerate()
    {
        var result = new List<WinInfo>();
        var alive = new HashSet<IntPtr>();
        var pids = new HashSet<uint>();
        uint me = (uint)Environment.ProcessId;
        Native.EnumWindows((h, _) =>
        {
            try
            {
                if (!Native.IsWindowVisible(h) || IsOwn(h)) return true;
                long ex = Native.GetWindowLongPtr(h, Native.GWL_EXSTYLE).ToInt64();
                if ((ex & Native.WS_EX_TOOLWINDOW) != 0) return true;
                var owner = Native.GetWindow(h, Native.GW_OWNER);
                if (owner != IntPtr.Zero && (ex & Native.WS_EX_APPWINDOW) == 0) return true;
                if (Native.IsCloaked(h)) return true;
                var title = Native.WindowText(h);
                if (title.Length == 0) return true;
                var cls = Native.ClassName(h);
                if (SkipClasses.Contains(cls)) return true;
                Native.GetWindowThreadProcessId(h, out uint pid);
                if (pid == me) return true;
                alive.Add(h);
                pids.Add(pid);
                var exe = ExeFor(pid);
                if (exe.EndsWith("ApplicationFrameHost.exe", StringComparison.OrdinalIgnoreCase))
                {
                    // Aplikasi Store: proses aslinya ada di jendela anak CoreWindow.
                    var core = Native.FindWindowEx(h, IntPtr.Zero, "Windows.UI.Core.CoreWindow", null);
                    if (core != IntPtr.Zero)
                    {
                        Native.GetWindowThreadProcessId(core, out uint cpid);
                        var cexe = ExeFor(cpid);
                        if (cexe.Length > 0) exe = cexe;
                    }
                }
                if (!_aumidByHwnd.TryGetValue(h, out var aumid))
                {
                    aumid = Native.WindowAumid(h);
                    _aumidByHwnd[h] = aumid;
                }
                bool store = exe.Contains("\\WindowsApps\\", StringComparison.OrdinalIgnoreCase) || exe.EndsWith("ApplicationFrameHost.exe", StringComparison.OrdinalIgnoreCase);
                var icon = store && aumid != null ? "shell:AppsFolder\\" + aumid : exe;
                var name = AppName(exe, aumid, title);
                var mon = Native.MonitorFromWindow(h, Native.MONITOR_DEFAULTTONEAREST);
                var mi = new Native.MONITORINFO { cbSize = Marshal.SizeOf<Native.MONITORINFO>() };
                var mp = Native.GetMonitorInfo(mon, ref mi) ? new PixelPoint(mi.rcMonitor.Left, mi.rcMonitor.Top) : default;
                result.Add(new WinInfo(h, title, exe, aumid, name, Native.IsIconic(h), mp, icon));
            }
            catch { }
            return true;
        }, IntPtr.Zero);
        foreach (var k in _aumidByHwnd.Keys.Where(k => !alive.Contains(k)).ToList()) _aumidByHwnd.Remove(k);
        // Nomor proses dipakai ulang Windows: buang yang sudah tidak punya jendela, supaya ikon dan nama tidak tertukar.
        foreach (var k in _exeByPid.Keys.Where(k => !pids.Contains(k)).ToList()) _exeByPid.Remove(k);
        return result;
    }

    private string ExeFor(uint pid)
    {
        if (_exeByPid.TryGetValue(pid, out var e)) return e;
        e = Native.ProcessPath(pid);
        _exeByPid[pid] = e;
        return e;
    }

    private string AppName(string exe, string? aumid, string title)
    {
        if (aumid != null && _nameByAumid.TryGetValue(aumid, out var n)) return n;
        if (exe.Length == 0) return title;
        if (_nameByExe.TryGetValue(exe, out n)) return n;
        try
        {
            var vi = FileVersionInfo.GetVersionInfo(exe);
            n = !string.IsNullOrWhiteSpace(vi.FileDescription) ? vi.FileDescription!.Trim() : !string.IsNullOrWhiteSpace(vi.ProductName) ? vi.ProductName!.Trim() : "";
        }
        catch { n = ""; }
        if (string.IsNullOrEmpty(n)) n = System.IO.Path.GetFileNameWithoutExtension(exe);
        _nameByExe[exe] = n;
        return n;
    }

    private void CheckFullscreen()
    {
        PixelPoint? now = null;
        var fg = Native.GetForegroundWindow();
        if (fg != IntPtr.Zero && !IsOwn(fg) && fg != Native.GetShellWindow() && fg != Native.GetDesktopWindow()
            && !SkipClasses.Contains(Native.ClassName(fg)) && !Native.IsIconic(fg) && Native.IsWindowVisible(fg)
            && Native.GetWindowRect(fg, out var r)
            // Jendela biasa yang dimaksimalkan (berbingkai) bukan layar penuh, walau ukurannya menutupi layar
            // saat bar disembunyikan otomatis. Tanpa ini bar tidak bisa dimunculkan lagi dari tepi bawah.
            && !(Native.IsZoomed(fg) && (Native.GetWindowLongPtr(fg, Native.GWL_STYLE).ToInt64() & 0x00C00000L) == 0x00C00000L))
        {
            Native.GetWindowThreadProcessId(fg, out uint pid);
            var mon = Native.MonitorFromWindow(fg, Native.MONITOR_DEFAULTTONEAREST);
            var mi = new Native.MONITORINFO { cbSize = Marshal.SizeOf<Native.MONITORINFO>() };
            if (pid != (uint)Environment.ProcessId && Native.GetMonitorInfo(mon, ref mi)
                && r.Left <= mi.rcMonitor.Left && r.Top <= mi.rcMonitor.Top && r.Right >= mi.rcMonitor.Right && r.Bottom >= mi.rcMonitor.Bottom)
                now = new PixelPoint(mi.rcMonitor.Left, mi.rcMonitor.Top);
        }
        if (now != _fullscreen)
        {
            _fullscreen = now;
            Post(() => FullscreenChanged?.Invoke(now));
        }
    }

    public void Activate(IntPtr h)
    {
        if (Native.IsIconic(h)) Native.ShowWindowAsync(h, Native.SW_RESTORE);
        if (Native.SetForegroundWindow(h)) return;
        // Cadangan saat Windows menahan perpindahan fokus.
        var fg = Native.GetForegroundWindow();
        uint fgThread = Native.GetWindowThreadProcessId(fg, out _);
        uint me = Native.GetCurrentThreadId();
        bool attached = fgThread != 0 && fgThread != me && Native.AttachThreadInput(me, fgThread, true);
        Native.BringWindowToTop(h);
        bool ok = Native.SetForegroundWindow(h);
        if (attached) Native.AttachThreadInput(me, fgThread, false);
        if (!ok) Native.SwitchToThisWindow(h, true);
    }

    public void Minimize(IntPtr h) => Native.ShowWindowAsync(h, Native.SW_MINIMIZE);

    // Skema mode daya Windows 10 dan 11 (slider daya).
    private static readonly Guid PowerSaver = new("961cc777-2547-4f9d-8174-7d86181b8a7a");
    private static readonly Guid PowerBest = new("ded574b5-45a0-4f42-8737-46345c09c238");

    public string PowerMode
    {
        get
        {
            try
            {
                if (Native.PowerGetEffectiveOverlayScheme(out var g) != 0) return "";
                return g == PowerSaver ? "hemat" : g == PowerBest ? "performa" : "seimbang";
            }
            catch { return ""; }
        }
    }

    public bool SetPowerMode(string mode)
    {
        try
        {
            var g = mode switch { "hemat" => PowerSaver, "performa" => PowerBest, _ => Guid.Empty };
            return Native.PowerSetActiveOverlayScheme(g) == 0 && PowerMode == mode;
        }
        catch { return false; }
    }

    public (int W, int H, int Hz)? Display
    {
        get
        {
            try
            {
                var dm = new Native.DEVMODE { dmSize = (short)Marshal.SizeOf<Native.DEVMODE>() };
                if (!Native.EnumDisplaySettings(null, Native.ENUM_CURRENT_SETTINGS, ref dm) || dm.dmPelsWidth <= 0) return null;
                return (dm.dmPelsWidth, dm.dmPelsHeight, dm.dmDisplayFrequency);
            }
            catch { return null; }
        }
    }

    public void Arrange(IntPtr h, string how)
    {
        try
        {
            var mon = Native.MonitorFromWindow(h, 2 /* MONITOR_DEFAULTTONEAREST */);
            var mi = new Native.MONITORINFO { cbSize = Marshal.SizeOf<Native.MONITORINFO>() };
            if (!Native.GetMonitorInfo(mon, ref mi)) return;
            var wa = mi.rcWork;
            if (how == "penuh") { Native.ShowWindowAsync(h, Native.SW_MAXIMIZE); Activate(h); return; }
            if (Native.IsZoomed(h) || Native.IsIconic(h)) Native.ShowWindow(h, Native.SW_RESTORE);
            int w = wa.Right - wa.Left, hgt = wa.Bottom - wa.Top;
            Native.RECT target = how switch
            {
                "kiri" => new Native.RECT { Left = wa.Left, Top = wa.Top, Right = wa.Left + w / 2, Bottom = wa.Bottom },
                "kanan" => new Native.RECT { Left = wa.Left + w / 2, Top = wa.Top, Right = wa.Right, Bottom = wa.Bottom },
                _ => new Native.RECT { Left = wa.Left + w / 6, Top = wa.Top + hgt / 8, Right = wa.Right - w / 6, Bottom = wa.Bottom - hgt / 8 },
            };
            // Jendela Windows 10 dan 11 punya bingkai tak terlihat. Perhitungkan supaya jendela benar-benar menempel.
            int l = 0, t = 0, r = 0, b = 0;
            if (Native.GetWindowRect(h, out var wr) && Native.DwmGetWindowAttribute(h, Native.DWMWA_EXTENDED_FRAME_BOUNDS, out Native.RECT fr, Marshal.SizeOf<Native.RECT>()) == 0)
            {
                l = fr.Left - wr.Left; t = fr.Top - wr.Top; r = wr.Right - fr.Right; b = wr.Bottom - fr.Bottom;
            }
            Native.SetWindowPos(h, IntPtr.Zero, target.Left - l, target.Top - t, target.Right - target.Left + l + r, target.Bottom - target.Top + t + b,
                Native.SWP_NOZORDER | Native.SWP_NOACTIVATE);
            Activate(h);
        }
        catch (Exception e) { CrashLog.Write("Mengatur jendela", e); }
    }
    public void CloseWindow(IntPtr h) => Native.PostMessage(h, Native.WM_CLOSE, IntPtr.Zero, IntPtr.Zero);

    public void Launch(string path)
    {
        try
        {
            if (path.StartsWith("shell:", StringComparison.OrdinalIgnoreCase))
                Process.Start(new ProcessStartInfo("explorer.exe", "\"" + path + "\"") { UseShellExecute = true });
            else
                Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
        }
        catch (Exception ex) { CrashLog.Write("Membuka " + path, ex); }
    }

    public void OpenUri(string uri) => Launch(uri);

    public void OpenWith(string app, IReadOnlyList<string> files)
    {
        if (files.Count == 0) { Launch(app); return; }
        try
        {
            if (app.StartsWith("shell:AppsFolder\\", StringComparison.OrdinalIgnoreCase))
            {
                // Aplikasi Store: minta Windows membuka file-filenya lewat aplikasi itu.
                var aumid = app["shell:AppsFolder\\".Length..];
                foreach (var f in files) StoreActivation.ActivateForFile(aumid, f);
                return;
            }
            string exe = app, baseArgs = "";
            if (app.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase))
            {
                var (t, a) = Lnk.Resolve(app);
                if (t.Length == 0) { Launch(app); return; }
                exe = t; baseArgs = a;
            }
            var args = string.Join(" ", files.Select(f => "\"" + f.Replace("\"", "") + "\""));
            if (baseArgs.Length > 0) args = baseArgs + " " + args;
            Process.Start(new ProcessStartInfo(exe, args) { UseShellExecute = true, WorkingDirectory = System.IO.Path.GetDirectoryName(exe) ?? "" });
        }
        catch (Exception ex) { CrashLog.Write("Membuka file dengan " + app, ex); }
    }

    public PinnedApp? PinFromFile(string path)
    {
        try
        {
            // Folder disematkan sebagai tumpukan: klik membuka isinya di atas bar.
            if (System.IO.Directory.Exists(path))
            {
                var dn = new System.IO.DirectoryInfo(path).Name;
                return new PinnedApp { Name = dn.Length > 0 ? dn : path, Path = path };
            }
            var ext = System.IO.Path.GetExtension(path).ToLowerInvariant();
            var name = System.IO.Path.GetFileNameWithoutExtension(path);
            if (ext == ".exe")
            {
                try { var d = FileVersionInfo.GetVersionInfo(path).FileDescription; if (!string.IsNullOrWhiteSpace(d)) name = d.Trim(); } catch { }
                return new PinnedApp { Name = name, Path = path, Exe = path };
            }
            if (ext == ".lnk")
            {
                var exe = Lnk.ExeOf(path);
                var (t, _) = Lnk.Resolve(path);
                // Pintasan ke folder atau dokumen juga boleh disematkan, cukup dibuka apa adanya.
                if (t.Length == 0 && exe.Length == 0) return null;
                return new PinnedApp { Name = name, Path = path, Exe = exe };
            }
        }
        catch (Exception ex) { CrashLog.Write("Menyematkan " + path, ex); }
        return null;
    }

    // ---------------- Volume, baterai, jaringan ----------------

    private void PollLoop()
    {
        IAudioEndpointVolume? vol = null;
        string? deviceId = null;
        int tick = 0;
        double level = 0; bool muted = false;
        var bat = ReadBattery();
        var net = (NetKind.None, true);
        INetworkListManager? nlm = null;
        while (!_cts.IsCancellationRequested)
        {
            bool changed = false;
            try
            {
                if (vol == null || tick % 60 == 0)
                {
                    var (v, id) = OpenDefaultVolume();
                    if (id != deviceId || vol == null)
                    {
                        Release(vol);
                        vol = v; deviceId = id;
                    }
                    else Release(v);
                }
                double delta; double? set; bool toggle;
                lock (_volLock)
                {
                    delta = _pendingDelta; _pendingDelta = 0;
                    set = _pendingSet; _pendingSet = null;
                    toggle = _pendingMuteToggle; _pendingMuteToggle = false;
                }
                if (vol != null)
                {
                    var ctx = Guid.Empty;
                    if (set is { } s)
                    {
                        vol.SetMasterVolumeLevelScalar((float)Math.Clamp(s, 0, 1), ref ctx);
                        if (s > 0 && vol.GetMute(out bool m0) == 0 && m0) vol.SetMute(false, ref ctx);
                    }
                    if (delta != 0 && vol.GetMasterVolumeLevelScalar(out float cur) == 0)
                    {
                        float nl = (float)Math.Clamp(Math.Round((cur + delta) * 50) / 50, 0, 1);
                        if (delta > 0 && vol.GetMute(out bool wm) == 0 && wm) vol.SetMute(false, ref ctx);
                        vol.SetMasterVolumeLevelScalar(nl, ref ctx);
                    }
                    if (toggle && vol.GetMute(out bool tm) == 0) vol.SetMute(!tm, ref ctx);
                    if (vol.GetMasterVolumeLevelScalar(out float lv) == 0 && vol.GetMute(out bool mu) == 0)
                    {
                        if (Math.Abs(lv - level) > 0.004 || mu != muted) { level = lv; muted = mu; changed = true; }
                    }
                }
            }
            catch { Release(vol); vol = null; }

            if (tick % 40 == 0)
            {
                try
                {
                    var b = ReadBattery();
                    if (b != bat) { bat = b; changed = true; }
                }
                catch { }
            }
            if (tick % 40 == 5 || tick == 0)
            {
                try
                {
                    nlm ??= (INetworkListManager)new NetworkListManagerCom();
                    bool internet = nlm.get_IsConnectedToInternet(out short on) != 0 || on != 0;
                    var n = (NetKindNow(), internet);
                    if (n != net) { net = n; changed = true; }
                }
                catch { nlm = null; }
            }
            if (changed || tick == 0)
            {
                var st = new SysStatus(level, muted, bat.has, bat.pct, bat.charging, bat.minutes, net.Item1, net.Item2);
                Post(() => { Status = st; StatusChanged?.Invoke(st); });
            }
            tick++;
            Thread.Sleep(50);
        }
    }

    private static NetKind NetKindNow()
    {
        var kind = NetKind.None;
        foreach (var ni in NetworkInterface.GetAllNetworkInterfaces())
        {
            if (ni.OperationalStatus != OperationalStatus.Up) continue;
            var d = (ni.Description + " " + ni.Name).ToLowerInvariant();
            if (d.Contains("virtual") || d.Contains("vmware") || d.Contains("hyper-v") || d.Contains("vethernet") || d.Contains("bluetooth") || d.Contains("tap-") || d.Contains("loopback")) continue;
            if (ni.NetworkInterfaceType == NetworkInterfaceType.Wireless80211) return NetKind.Wifi;
            if (ni.NetworkInterfaceType is NetworkInterfaceType.Ethernet or NetworkInterfaceType.GigabitEthernet) kind = NetKind.Ethernet;
        }
        return kind;
    }

    private static void Release(object? com)
    {
        try { if (com != null && Marshal.IsComObject(com)) Marshal.ReleaseComObject(com); } catch { }
    }

    private static (IAudioEndpointVolume?, string?) OpenDefaultVolume()
    {
        // Dibuka ulang setiap beberapa detik untuk mengikuti perangkat suara yang dipilih, jadi objek lama dilepas di sini.
        var en = (IMMDeviceEnumerator)new MMDeviceEnumeratorCom();
        IMMDevice? dev = null;
        try
        {
            if (en.GetDefaultAudioEndpoint(0, 1, out dev) != 0 || dev == null) return (null, null);
            dev.GetId(out var id);
            var iid = typeof(IAudioEndpointVolume).GUID;
            if (dev.Activate(ref iid, 23, IntPtr.Zero, out var o) != 0) return (null, id);
            return ((IAudioEndpointVolume)o, id);
        }
        finally { Release(dev); Release(en); }
    }

    private static (bool has, int pct, bool charging, int minutes) ReadBattery()
    {
        if (!Native.GetSystemPowerStatus(out var s)) return (false, 0, false, -1);
        bool has = s.BatteryFlag != 255 && (s.BatteryFlag & 128) == 0;
        int pct = s.BatteryLifePercent == 255 ? 0 : s.BatteryLifePercent;
        bool plugged = s.ACLineStatus == 1;
        bool charging = (s.BatteryFlag & 8) != 0 || (plugged && pct < 100);
        int min = !plugged && s.BatteryLifeTime > 0 ? (int)Math.Round(s.BatteryLifeTime / 300.0) * 5 : -1;
        return (has, pct, has && charging, min);
    }

    public void SetVolume(double v) { lock (_volLock) _pendingSet = v; }
    public void ChangeVolume(double d)
    {
        lock (_volLock) _pendingDelta += d;
        // Perkiraan langsung supaya angka di layar ikut berubah tanpa menunggu.
        var s = Status;
        Status = s with { Volume = Math.Clamp(Math.Round((s.Volume + d) * 50) / 50, 0, 1), Muted = d > 0 ? false : s.Muted };
    }
    public void ToggleMute() { lock (_volLock) _pendingMuteToggle = true; }

    // ---------------- Kecerahan ----------------

    private void BrightnessLoop()
    {
        try
        {
            using var q = new ManagementObjectSearcher(new ManagementScope(@"root\WMI"), new SelectQuery("SELECT CurrentBrightness FROM WmiMonitorBrightness"));
            foreach (ManagementObject o in q.Get())
            {
                int b = Convert.ToInt32(o["CurrentBrightness"]);
                Post(() => { Brightness = b; StatusChanged?.Invoke(Status); });
                break;
            }
        }
        catch { return; } // Monitor luar biasanya tidak mendukung. Tidak apa-apa.
        while (!_cts.IsCancellationRequested)
        {
            _brightSignal.WaitOne();
            int? v;
            lock (_volLock) { v = _pendingBrightness; _pendingBrightness = null; }
            if (v == null) continue;
            try
            {
                using var q = new ManagementObjectSearcher(new ManagementScope(@"root\WMI"), new SelectQuery("SELECT * FROM WmiMonitorBrightnessMethods"));
                foreach (ManagementObject o in q.Get())
                {
                    o.InvokeMethod("WmiSetBrightness", new object[] { (uint)1, (byte)v.Value });
                    break;
                }
            }
            catch (Exception ex) { CrashLog.Write("Kecerahan", ex); }
            Thread.Sleep(60);
        }
    }

    public void SetBrightness(int value)
    {
        Brightness = Math.Clamp(value, 0, 100);
        lock (_volLock) _pendingBrightness = Brightness;
        _brightSignal.Set();
    }

    // ---------------- Tema ----------------

    private const string PersonalizeKey = @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize";

    public bool DarkMode
    {
        get
        {
            try
            {
                using var k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(PersonalizeKey);
                return k?.GetValue("AppsUseLightTheme") is int v && v == 0;
            }
            catch { return false; }
        }
    }

    public void SetDarkMode(bool dark)
    {
        try
        {
            using var k = Microsoft.Win32.Registry.CurrentUser.CreateSubKey(PersonalizeKey);
            k.SetValue("AppsUseLightTheme", dark ? 0 : 1, Microsoft.Win32.RegistryValueKind.DWord);
            k.SetValue("SystemUsesLightTheme", dark ? 0 : 1, Microsoft.Win32.RegistryValueKind.DWord);
        }
        catch (Exception ex) { CrashLog.Write("Mode gelap", ex); return; }
        Task.Run(() => Native.SendMessageTimeout(new IntPtr(0xffff), Native.WM_SETTINGCHANGE, IntPtr.Zero, "ImmersiveColorSet", 2, 300, out _));
    }

    // ---------------- Sistem ----------------

    public void ShowDesktop()
    {
        try
        {
            var t = Type.GetTypeFromProgID("Shell.Application");
            if (t == null) return;
            var o = Activator.CreateInstance(t);
            t.InvokeMember("ToggleDesktop", System.Reflection.BindingFlags.InvokeMethod, null, o, null);
            if (o != null) Marshal.ReleaseComObject(o);
        }
        catch (Exception ex) { CrashLog.Write("Tampilkan desktop", ex); }
    }

    public void Lock() => Native.LockWorkStation();
    public void Sleep() => Task.Run(() => Native.SetSuspendState(false, false, false));
    public void Restart() => Run("shutdown.exe", "/r /t 0");
    public void Shutdown() => Run("shutdown.exe", "/s /t 0");
    public void SignOut() => Run("shutdown.exe", "/l");

    private static void Run(string exe, string args)
    {
        try { Process.Start(new ProcessStartInfo(exe, args) { UseShellExecute = false, CreateNoWindow = true }); }
        catch (Exception ex) { CrashLog.Write(exe, ex); }
    }

    public void PeekWindowsTaskbar()
    {
        if (TaskbarHider.Hidden) TaskbarHider.Peek();
        else
        {
            var tray = Native.ExplorerTray();
            if (tray != IntPtr.Zero) Native.SetForegroundWindow(tray);
        }
    }

    public async Task<List<LaunchItem>> LoadAppsAsync()
    {
        var list = await Task.Run(AppCatalog.Load);
        var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var it in list) if (it.Aumid.Length > 0) map[it.Aumid] = it.Name;
        _nameByAumid = map;
        return list;
    }

    public Bitmap? GetIcon(string source) => _icons.Get(source);

    public Task<string?> WifiNameAsync() => Task.Run<string?>(() =>
    {
        try
        {
            var psi = new ProcessStartInfo("netsh.exe", "wlan show interfaces") { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true };
            using var p = Process.Start(psi);
            if (p == null) return null;
            var text = p.StandardOutput.ReadToEnd();
            p.WaitForExit(3000);
            foreach (var line in text.Split('\n'))
            {
                var t = line.Trim();
                if (!t.StartsWith("SSID", StringComparison.OrdinalIgnoreCase) || t.StartsWith("BSSID", StringComparison.OrdinalIgnoreCase)) continue;
                int c = t.IndexOf(':');
                if (c > 0) { var name = t[(c + 1)..].Trim(); if (name.Length > 0) return name; }
            }
        }
        catch { }
        return null;
    });

    public IThumb? CreateThumbnail(IntPtr destWindow, IntPtr source) => DwmThumb.Create(destWindow, source);

    public void CopyText(string text) => PutText(text, false);

    public void CopySecret(string text)
    {
        if (!PutText(text, true)) return;
        uint seq = Native.GetClipboardSequenceNumber();
        // Hapus lagi setelah semenit, kecuali kamu sudah menyalin hal lain sesudahnya.
        Avalonia.Threading.DispatcherTimer.RunOnce(() =>
        {
            if (Native.GetClipboardSequenceNumber() != seq) return;
            try { if (Native.OpenClipboard(IntPtr.Zero)) { try { Native.EmptyClipboard(); } finally { Native.CloseClipboard(); } } } catch { }
        }, TimeSpan.FromSeconds(60));
    }

    private static bool PutText(string text, bool secret)
    {
        try
        {
            if (!Native.OpenClipboard(IntPtr.Zero)) return false;
            try
            {
                Native.EmptyClipboard();
                var bytes = Encoding.Unicode.GetBytes(text + "\0");
                var mem = Native.GlobalAlloc(2, (UIntPtr)bytes.Length);
                var ptr = Native.GlobalLock(mem);
                Marshal.Copy(bytes, 0, ptr, bytes.Length);
                Native.GlobalUnlock(mem);
                Native.SetClipboardData(13, mem);
                if (secret)
                {
                    // Tanda yang dipahami Windows dan pengelola papan klip: jangan simpan ke riwayat (Win+V) atau ke awan.
                    SetDword(Native.RegisterClipboardFormat("ExcludeClipboardContentFromMonitorProcessing"), 1);
                    SetDword(Native.RegisterClipboardFormat("CanIncludeInClipboardHistory"), 0);
                    SetDword(Native.RegisterClipboardFormat("CanUploadToCloudClipboard"), 0);
                }
            }
            finally { Native.CloseClipboard(); }
            return true;
        }
        catch { return false; }
    }

    private static void SetDword(uint fmt, int value)
    {
        if (fmt == 0) return;
        var mem = Native.GlobalAlloc(2, (UIntPtr)4);
        var ptr = Native.GlobalLock(mem);
        Marshal.WriteInt32(ptr, value);
        Native.GlobalUnlock(mem);
        Native.SetClipboardData(fmt, mem);
    }

    public void ClearClipboard()
    {
        try { if (Native.OpenClipboard(IntPtr.Zero)) { try { Native.EmptyClipboard(); } finally { Native.CloseClipboard(); } } } catch { }
    }

    public void LaunchAdmin(string path)
    {
        try
        {
            if (path.StartsWith("shell:", StringComparison.OrdinalIgnoreCase)) { Launch(path); return; }
            Process.Start(new ProcessStartInfo(path) { UseShellExecute = true, Verb = "runas" });
        }
        catch (System.ComponentModel.Win32Exception) { /* Kamu memilih Tidak di jendela izin Windows. */ }
        catch (Exception ex) { CrashLog.Write("Menjalankan sebagai admin " + path, ex); }
    }

    public void Reveal(string path)
    {
        try
        {
            if (path.StartsWith("shell:", StringComparison.OrdinalIgnoreCase) || !System.IO.File.Exists(path)) return;
            Process.Start(new ProcessStartInfo("explorer.exe", "/select,\"" + path + "\"") { UseShellExecute = true });
        }
        catch (Exception ex) { CrashLog.Write("Membuka lokasi " + path, ex); }
    }

    private static string ReadUserName()
    {
        try
        {
            var sb = new StringBuilder(256);
            uint n = (uint)sb.Capacity;
            if (GetUserNameEx(3, sb, ref n) && sb.Length > 0) return sb.ToString();
        }
        catch { }
        return Environment.UserName;
    }

    [DllImport("secur32.dll", CharSet = CharSet.Unicode)]
    private static extern bool GetUserNameEx(int format, StringBuilder name, ref uint size);

    private readonly MediaWatcher _media = new();
    public MediaInfo? Media => _media.Current;
    public event Action<MediaInfo?>? MediaChanged;
    public void SendMedia(MediaCmd cmd) => _media.Send(cmd);

    public void Dispose()
    {
        try { _tray.Dispose(); } catch { }
        try { _media.Dispose(); } catch { }
        _cts.Cancel();
        _brightSignal.Set();
        _icons.Dispose();
    }
}
#endif
