using System;
using System.Collections.Generic;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Platform;
using Avalonia.Threading;
using ByteBar.Services;
using ByteBar.Views;

namespace ByteBar;

/// <summary>
/// Pengatur semua bar dan panel: siapa membuka apa, pratinjau saat kursor diam,
/// tooltip, sembunyi otomatis, layar penuh, dan banyak monitor.
/// </summary>
public sealed class Shell
{
    public ISystemSource Src { get; }
    public TaskModel Model { get; }
    public List<BarWindow> Bars { get; } = new();

    private readonly Window _probe = new() { Width = 1, Height = 1 };
    private readonly FlyoutWindow _launcherWin = new(true), _quickWin = new(true), _calWin = new(true), _menuWin = new(true), _trayWin = new(true), _shelfWin = new(true), _stackWin = new(true);
    private readonly TrayView _trayView = new();
    private ShelfView _shelfView = null!;
    private readonly FlyoutWindow _previewWin = new(false), _tipWin = new(false), _alertWin = new(false);
    public LauncherView Launcher { get; }
    public QuickView Quick { get; }
    public CalendarView Calendar { get; }
    private PreviewView? _preview;
    private TaskButton? _previewFor;
    private readonly DispatcherTimer _previewOpen = new() { Interval = TimeSpan.FromMilliseconds(380) };
    private readonly DispatcherTimer _previewClose = new() { Interval = TimeSpan.FromMilliseconds(300) };
    private readonly DispatcherTimer _tipTimer = new() { Interval = TimeSpan.FromMilliseconds(600) };
    private readonly DispatcherTimer _tipHide = new() { Interval = TimeSpan.FromMilliseconds(1300) };
    private readonly DispatcherTimer _slow = new() { Interval = TimeSpan.FromSeconds(2) };
    private readonly DispatcherTimer _edge = new() { Interval = TimeSpan.FromMilliseconds(70) };
    private TaskButton? _pendingPreview;
    // Menjaga pratinjau tetap terbuka selama kursor ada di ikonnya, di kartunya, atau di jalur di antara keduanya,
    // seperti taskbar Windows. Dibaca dari posisi kursor langsung, jadi tidak bergantung pada kejadian masuk/keluar.
    private readonly DispatcherTimer _previewKeep = new() { Interval = TimeSpan.FromMilliseconds(70) };
    private DateTime? _outsideSince;
    private (BarButton btn, BarWindow bar, string text)? _pendingTip;
    private string _screenSig = "";
    private readonly Dictionary<BarWindow, DateTime> _leftAt = new();

    public Action? OpenSettings { get; set; }
    /// <summary>Buka Pengaturan di halaman tertentu.</summary>
    public Action<string>? OpenSettingsAt { get; set; }
    public Action? Quit { get; set; }
    public FlyoutWindow[] Flyouts => new[] { _launcherWin, _quickWin, _calWin, _menuWin, _trayWin, _shelfWin, _stackWin, _previewWin, _tipWin, _alertWin };
    private StackView _stackView = null!;

    public Shell(ISystemSource src)
    {
        Src = src;
        FocusTimer.Finished += OnFocusFinished;
        Services.Reminders.Added += OnReminderAdded;
        Services.Reminders.Due += OnReminderDue;
        Services.WorldClockPins.Toggled += (label, added) => ShortTip(added
            ? L.T($"Jam {label} kini tampil di kalender.", $"{label} time now shows in the calendar.")
            : L.T($"Jam {label} dilepas dari kalender.", $"{label} time removed from the calendar."));
        src.StatusChanged += st => Dispatcher.UIThread.Post(() => OnBattery(st));
        Services.Updates.Changed += OnUpdateFound;
        Model = new TaskModel(src);
        FlyoutWindow.OwnHandle = h => src.AddOwnWindow(h);

        Launcher = new LauncherView(src) { Close = () => _launcherWin.Dismiss(), OpenSettings = () => OpenSettings?.Invoke(), OpenSettingsAt = page => OpenSettingsAt?.Invoke(page) };
        Launcher.Copied += text => ShortTip(text);
        Launcher.OpenCalendar = () => Dispatcher.UIThread.Post(() => { var bw = PrimaryBar; if (bw != null) Toggle(_calWin, bw, bw.View.Clock, () => Calendar.Reset()); }, DispatcherPriority.Background);
        Launcher.Launched += it =>
        {
            // Tombol aplikasi yang disematkan ikut "melompat" saat dibuka dari Start.
            foreach (var bar in Bars)
            foreach (var g in Model.Groups.Where(g => g.Pin != null && string.Equals(g.Pin.Path, it.Path, StringComparison.OrdinalIgnoreCase)))
                bar.View.ButtonFor(g)?.Launched();
        };
        Launcher.Noted += _ =>
        {
            var bw = PrimaryBar;
            if (bw == null) return;
            _tipWin.Body = new TipView(L.T("Catatan disimpan. Lihat di kalender.", "Note saved. You'll find it in the calendar."));
            _tipWin.Owner2 = bw.View.Clock;
            _tipWin.ShowAbove(Anchor(bw, bw.View.Clock), 8);
            _tipHide.Stop();
            _tipHide.Interval = TimeSpan.FromSeconds(3);
            _tipHide.Start();
        };
        _launcherWin.Body = Launcher;
        Quick = new QuickView(src) { Close = () => _quickWin.Dismiss(), OpenSettings = () => OpenSettings?.Invoke(), OpenStart = q => Dispatcher.UIThread.Post(() => OpenLauncherWith(q), DispatcherPriority.Background) };
        // Pusat cepat juga bisa digulir di layar pendek atau dengan skala tampilan besar.
        _quickScroll = new ScrollViewer { Content = Quick, HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled, VerticalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Auto };
        _quickWin.Body = _quickScroll;
        Calendar = new CalendarView();
        Calendar.RemindOn += d =>
        {
            _calWin.Dismiss();
            var q = L.T($"ingatkan {d.Day} {d.ToString("MMMM", System.Globalization.CultureInfo.GetCultureInfo("id-ID")).ToLowerInvariant()} jam 9 ", $"remind me {d.Day} {d.ToString("MMMM", System.Globalization.CultureInfo.InvariantCulture).ToLowerInvariant()} at 9am ");
            Dispatcher.UIThread.Post(() => OpenLauncherWith(q), DispatcherPriority.Background);
        };
        // Di layar pendek (misalnya laptop 1366 x 768) kalender bisa lebih tinggi dari layar: isinya bisa digulir.
        _calScroll = new ScrollViewer { Content = Calendar, HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled, VerticalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Auto };
        _calWin.Body = _calScroll;

        _shelfView = new ShelfView(src) { Close = () => _shelfWin.Dismiss() };
        _shelfWin.Body = _shelfView;
        _stackView = new StackView(src) { Close = () => _stackWin.Dismiss() };
        _stackWin.Body = _stackView;
        ShelfStore.Changed += () => { if (_shelfWin.IsOpen && ShelfStore.Items.Count == 0) _shelfWin.Dismiss(); };

        _trayWin.Body = _trayView;
        _trayView.Input += (t, k, at) => { _trayWin.Dismiss(); Src.TrayInput(t, k, at); };
        _trayView.ManageClicked += () => { _trayWin.Dismiss(); OpenSettingsAt?.Invoke("look"); };
        _trayView.WindowsTaskbarClicked += () => { _trayWin.Dismiss(); Src.PeekWindowsTaskbar(); };
        src.TrayChanged += () =>
        {
            // Panel ikon tersembunyi ikut diperbarui kalau sedang terbuka, atau ditutup kalau isinya habis.
            if (!_trayWin.IsOpen) return;
            var bw = Bars.FirstOrDefault(b => b.View.Chevron == _trayWin.Owner2);
            if (bw == null || !bw.View.Chevron.IsVisible) { _trayWin.Dismiss(); return; }
            _trayView.SetIcons(bw.View.TrayOverflow);
        };

        foreach (var f in new[] { _launcherWin, _quickWin, _calWin, _menuWin, _trayWin, _shelfWin, _stackWin })
        {
            f.StartedClosing += () => Dispatcher.UIThread.Post(UpdateOpenMarks);
            f.Dismissed += Services.MemoryTrim.Schedule;
        }

        _previewWin.PointerEntered += (_, _) => _previewClose.Stop();
        _previewWin.PointerExited += (_, _) => { if (Cursor() == null) _previewClose.Start(); };
        _previewKeep.Tick += (_, _) => KeepPreview();
        _previewWin.Dismissed += () => { _previewKeep.Stop(); Services.MemoryTrim.Schedule(); };
        _previewWin.Shown += () => { if (Settings.Current.LivePreview) _preview?.AttachThumbs(_previewWin.Handle); };
        _previewWin.StartedClosing += () => { _preview?.DetachThumbs(); _previewFor = null; _previewKeep.Stop(); };
        _previewOpen.Tick += (_, _) => { _previewOpen.Stop(); if (_pendingPreview != null) ShowPreview(_pendingPreview); };
        _previewClose.Tick += (_, _) => { _previewClose.Stop(); _previewWin.Dismiss(); };
        _tipTimer.Tick += (_, _) => { _tipTimer.Stop(); if (_pendingTip is { } t) ShowTip(t.btn, t.bar, t.text); };
        _tipHide.Tick += (_, _) => { _tipHide.Stop(); _tipWin.Dismiss(); };
        BarButton.AnyDragStarted += () =>
        {
            _previewOpen.Stop();
            CancelTip();
            if (_previewWin.IsOpen) _previewWin.HideNow();
            if (_tipWin.IsOpen) _tipWin.HideNow();
        };

        src.IconReady += s => Dispatcher.UIThread.Post(() => { foreach (var b in Bars) b.View.IconReady(s); });
        src.FullscreenChanged += p => Dispatcher.UIThread.Post(() =>
        {
            foreach (var b in Bars) b.SetFullscreen(p is { } pt && pt == b.Screen.Bounds.Position);
        });
        Settings.Changed += () => Dispatcher.UIThread.Post(() => { CheckScreens(force: true); ApplyAutoHide(); Services.Themes.WriteShared(); });

        _slow.Tick += (_, _) => { CheckScreens(false); foreach (var b in Bars) b.KeepOnTop(); };
        _edge.Tick += (_, _) => EdgeTick();
    }

    public void Start()
    {
        CheckScreens(true);
        foreach (var b in Bars) b.Show();
        _slow.Start();
        ApplyAutoHide();
        _ = LoadApps();
        DeskWidgets.Request += OnWidgetRequest;
        // Hitung mundur dari widget selesai: kabari seperti pengingat, dengan kartu dan suara.
        Services.Countdown.Finished += len => Dispatcher.UIThread.Post(() =>
            OnReminderDue(new List<Services.Reminder> { new() { When = DateTime.UtcNow, Text = L.T($"Waktu {Services.Countdown.Format(len)} sudah habis", $"Your {Services.Countdown.Format(len)} is up") } }, false, true));
        Services.ByteLink.Start();
        DeskWidgets.Init(Src);
        Services.Themes.WriteShared();
    }

    /// <summary>Klik di widget desktop yang membuka panel bar.</summary>
    private void OnWidgetRequest(string what)
    {
        var bw = PrimaryBar;
        switch (what)
        {
            case "calendar": if (bw != null && !_calWin.IsOpen) Toggle(_calWin, bw, bw.View.Clock, () => Calendar.Reset()); break;
            case "quick": if (bw != null && !_quickWin.IsOpen) Toggle(_quickWin, bw, bw.View.Status, () => Quick.Refresh()); break;
            case "settings": OpenSettingsAt?.Invoke("widgets"); break;
            case "note": OpenLauncherWith(L.T("catat ", "note ")); break;
            case "remind": OpenLauncherWith(L.T("ingatkan ", "remind me ")); break;
        }
    }

    private async System.Threading.Tasks.Task LoadApps()
    {
        try { Launcher.SetApps(await Src.LoadAppsAsync()); }
        catch (Exception ex) { CrashLog.Write("Daftar aplikasi", ex); }
    }

    public async void ReloadApps() => await LoadApps();

    // ---------------- Layar ----------------

    private IReadOnlyList<Screen> WantedScreens()
    {
        var all = _probe.Screens.All;
        if (all.Count == 0) return all;
        if (Settings.Current.AllMonitors) return all;
        var p = _probe.Screens.Primary ?? all[0];
        return new[] { p };
    }

    private void CheckScreens(bool force)
    {
        var want = WantedScreens();
        // Saat layar sedang padam atau berganti (misalnya kabel monitor dicabut), Windows bisa sesaat melaporkan
        // nol layar. Bar yang ada dibiarkan dulu, jangan ditutup semua.
        if (want.Count == 0) return;
        var sig = string.Join("|", want.Select(s => $"{s.Bounds}@{s.Scaling}")) + Settings.Current.AllMonitors;
        if (!force && sig == _screenSig) return;
        bool changed = sig != _screenSig;
        _screenSig = sig;
        if (!changed) return;
        // Panel yang terbuka menempel ke bar lama: tutup dulu supaya tidak melayang di tempat yang salah.
        if (Bars.Count > 0) CloseAll();

        // Pakai lagi bar yang ada sebisa mungkin, tambah atau tutup sisanya.
        for (int i = 0; i < want.Count; i++)
        {
            if (i < Bars.Count) Bars[i].SetScreen(want[i]);
            else
            {
                var bw = new BarWindow(Src, Model, want[i]);
                Hook(bw);
                Bars.Add(bw);
                if (_slow.IsEnabled) bw.Show();
            }
        }
        while (Bars.Count > want.Count)
        {
            var last = Bars[^1];
            Bars.RemoveAt(Bars.Count - 1);
            last.Close();
        }
    }

    public BarWindow? PrimaryBar
    {
        get
        {
            var p = _probe.Screens.Primary;
            return Bars.FirstOrDefault(b => p != null && b.Screen.Bounds == p.Bounds) ?? Bars.FirstOrDefault();
        }
    }

    /// <summary>Bar di layar tempat kursor berada.</summary>
    public BarWindow? BarUnderCursor()
    {
        var c = Cursor();
        if (c is { } p)
        {
            var b = Bars.FirstOrDefault(x => x.Screen.Bounds.Contains(p));
            if (b != null) return b;
        }
        return PrimaryBar;
    }

    internal static PixelPoint? Cursor()
    {
#if WINDOWS
        if (Native.GetCursorPos(out var pt)) return new PixelPoint(pt.X, pt.Y);
#else
        // Hanya untuk uji di Linux: posisi kursor global lewat xdotool.
        if (Environment.GetEnvironmentVariable("BYTEBAR_TEST_CURSOR") == "xdotool")
        {
            try
            {
                using var p = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("xdotool", "getmouselocation --shell") { RedirectStandardOutput = true });
                var o = p!.StandardOutput.ReadToEnd();
                int Get(string k) => int.Parse(o.Split('\n').First(l => l.StartsWith(k + "="))[(k.Length + 1)..]);
                return new PixelPoint(Get("X"), Get("Y"));
            }
            catch { }
        }
#endif
        return null;
    }

    // ---------------- Kejadian bar ----------------

    private void Hook(BarWindow bw)
    {
        var v = bw.View;
        v.TaskClicked += (btn, m) => OnTaskClick(bw, btn, m);
        v.TaskHover += (btn, on) => OnTaskHover(bw, btn, on);
        v.ButtonClicked += (btn, m) => OnButtonClick(bw, btn, m);
        v.TrayClicked += (btn, m) =>
        {
            CloseAll();
            var c = btn.PointToScreen(new Point(btn.Bounds.Width / 2, btn.Bounds.Height / 2));
            Src.TrayInput(btn.Item, btn.Kind(m), c);
        };
        v.Settled += () => TrayRect(bw);
        v.ButtonHover += (btn, on) =>
        {
            if (on && btn.Tip != null) ScheduleTip(btn, bw, btn.Tip);
            else if (!on) CancelTip();
        };
        v.VolumeWheel += d =>
        {
            if (!Settings.Current.WheelVolume) return;
            Src.ChangeVolume(d > 0 ? 0.02 : -0.02);
            var st = Src.Status;
            ShowTip(v.Status, bw, st.Muted ? L.T("Volume dibisukan", "Muted") : $"Volume {(int)Math.Round(Src.Status.Volume * 100)}%", true);
        };
        v.BackgroundMenu += () => ShowBarMenu(bw, null);
        bw.PointerEntered += (_, _) => _leftAt.Remove(bw);
        bw.PointerExited += (_, _) => _leftAt[bw] = DateTime.UtcNow;
    }

    private void OnTaskClick(BarWindow bw, TaskButton btn, MouseButton m)
    {
        CancelTip();
        _previewOpen.Stop();
        var g = btn.Group;
        if (m == MouseButton.Right) { _previewWin.HideNow(); ShowTaskMenu(bw, btn); return; }
        // Seperti Windows: klik tengah atau Shift + klik membuka jendela baru.
        if (m == MouseButton.Middle || (m == MouseButton.Left && ShiftDown()))
        {
            _previewWin.Dismiss();
            Model.Launch(g);
            btn.Launched();
            return;
        }
        // Folder yang disematkan terbuka sebagai tumpukan isinya.
        if (m == MouseButton.Left && g.Pin is { } pin && g.Windows.Count == 0 && System.IO.Directory.Exists(pin.Path))
        {
            _previewWin.Dismiss();
            Toggle(_stackWin, bw, btn, () => _stackView.Show(pin.Path, g.Name));
            return;
        }
        var visible = g.Windows.Where(bw.View.VisibleFilter).ToList();
        if (visible.Count > 1 && !_previewWin.IsOpen)
        {
            // Banyak jendela: klik membuka daftar/pratinjau untuk dipilih.
            ShowPreview(btn);
            return;
        }
        _previewWin.Dismiss();
        if (visible.Count == 0) btn.Launched();
        Model.Click(g, bw.View.VisibleFilter);
    }

    private static bool ShiftDown()
    {
#if WINDOWS
        return (Services.Native.GetKeyState(0x10) & 0x8000) != 0;
#else
        return false;
#endif
    }

    private void OnTaskHover(BarWindow bw, TaskButton btn, bool on)
    {
        if (on && BarButton.AnyDragging) return;
        if (on)
        {
            _previewClose.Stop();
            var visible = btn.Group.Windows.Where(bw.View.VisibleFilter).Count();
            if (visible == 0)
            {
                if (_previewWin.IsOpen && Cursor() == null) _previewClose.Start();
                ScheduleTip(btn, bw, btn.Group.Name);
                return;
            }
            CancelTip();
            _pendingPreview = btn;
            _previewOpen.Interval = TimeSpan.FromMilliseconds(_previewWin.IsOpen ? 90 : 380);
            _previewOpen.Stop();
            _previewOpen.Start();
        }
        else
        {
            CancelTip();
            if (_pendingPreview == btn) { _previewOpen.Stop(); _pendingPreview = null; }
            if (_previewWin.IsOpen && Cursor() == null) _previewClose.Start();
        }
    }

    private void OnButtonClick(BarWindow bw, BarButton btn, MouseButton m)
    {
        CancelTip();
        var v = bw.View;
        if (m == MouseButton.Right)
        {
            ShowBarMenu(bw, btn);
            return;
        }
        // Klik tengah jam: salin jam dan tanggal sekarang. Klik tengah Start: buka Start dengan daftar ?.
        if (m == MouseButton.Middle && btn == v.Clock)
        {
            var n = DateTime.Now;
            var t = (Settings.Current.Clock12 ? n.ToString("h:mm tt", System.Globalization.CultureInfo.InvariantCulture) : n.ToString("HH.mm", L.Culture)) + ", " + Services.DatePhrase.Long(n.Date);
            Src.CopyText(t);
            ShortTip(L.T("Disalin: ", "Copied: ") + t);
            return;
        }
        if (m == MouseButton.Middle && btn == v.Start) { OpenLauncherWith("?"); return; }
        if (m != MouseButton.Left) return;
        if (btn == v.Start) ToggleLauncher(bw);
        else if (btn == v.Status) Toggle(_quickWin, bw, btn, () => Quick.Refresh());
        else if (btn == v.NowPlaying) Toggle(_quickWin, bw, btn, () => Quick.Refresh());
        else if (btn == v.Clock || btn == v.Weather) Toggle(_calWin, bw, btn, () => Calendar.Reset());
        else if (btn == v.Shelf) Toggle(_shelfWin, bw, btn, () => _shelfView.Refresh());
        else if (btn == v.Chevron)
        {
            if (Settings.Current.TrayIcons && Src.TrayAvailable) Toggle(_trayWin, bw, btn, () => _trayView.SetIcons(v.TrayOverflow));
            else { CloseAll(); Src.PeekWindowsTaskbar(); }
        }
    }

    // ---------------- Panel ----------------

    public void ToggleLauncher(BarWindow? bw = null)
    {
        bw ??= BarUnderCursor();
        if (bw == null) return;
        // Dari pintasan keyboard saat bar sedang turun (sembunyi otomatis): naikkan dulu barnya.
        if (bw.Hidden && !bw.FullscreenHere) bw.SetHidden(false);
        Toggle(_launcherWin, bw, bw.View.Start, () => Launcher.Reset());
    }

    /// <summary>Buka Start dengan teks pencarian (untuk pratinjau dan pengujian).</summary>
    public void OpenLauncherWith(string q)
    {
        var bw = PrimaryBar;
        if (bw == null) return;
        if (!_launcherWin.IsOpen) Toggle(_launcherWin, bw, bw.View.Start, () => Launcher.Reset());
        Launcher.SetQuery(q);
    }

    private PixelPoint Anchor(BarWindow bw, Control c, bool centerOnPill = false)
    {
        var v = bw.View;
        // Panel muncul dari tepi bar yang menghadap ke tengah layar.
        double topY = BarView.AtTop ? BarView.PillTop + v.BarH : BarView.PillTop;
        double x = c.Bounds.X + c.Bounds.Width / 2;
        if (centerOnPill && (v.Floating || Settings.Current.Align == "Tengah"))
        {
            var r = v.PillRect;
            x = v.Floating ? r.X + r.Width / 2 : v.Bounds.Width / 2;
        }
        var p = v.PointToScreen(new Point(x, topY));
        return p;
    }

    private ScrollViewer _calScroll = null!, _quickScroll = null!;

    private void Toggle(FlyoutWindow f, BarWindow bw, Control owner, Action prepare)
    {
        if (f == _calWin || f == _quickWin)
        {
            var wa = bw.Screen.WorkingArea;
            double sc = bw.Screen.Scaling <= 0 ? 1 : bw.Screen.Scaling;
            var sv = f == _calWin ? _calScroll : _quickScroll;
            sv.MaxHeight = Math.Max(360, wa.Height / sc - Settings.Current.BarHeight - 70);
            sv.Offset = default;
        }
        bool same = f.Owner2 == owner;
        if (f.IsOpen && same) { f.Dismiss(); return; }
        // Panel baru saja tertutup karena klik ke tombol yang sama: jangan buka lagi.
        if (same && (DateTime.UtcNow - f.ClosedAt).TotalMilliseconds < 260) return;
        CloseAll(except: f);
        prepare();
        f.Owner2 = owner;
        f.ShowAbove(Anchor(bw, owner, f == _launcherWin));
        UpdateOpenMarks();
    }

    private void UpdateOpenMarks()
    {
        foreach (var b in Bars) b.View.Start.SetOpen(_launcherWin.IsOpen && _launcherWin.Owner2 == b.View.Start);
    }

    public void CloseAll(FlyoutWindow? except = null)
    {
        _previewOpen.Stop();
        CancelTip();
        foreach (var f in Flyouts)
            if (f != except && f != _alertWin && f.IsOpen) f.Dismiss();
    }

    public bool AnyPanelOpen => _launcherWin.IsOpen || _quickWin.IsOpen || _calWin.IsOpen || _menuWin.IsOpen || _trayWin.IsOpen || _shelfWin.IsOpen || _stackWin.IsOpen;

    /// <summary>Beri tahu jendela tray letak bar utama, untuk aplikasi yang menanyakan letak taskbar.</summary>
    private void TrayRect(BarWindow bw)
    {
#if WINDOWS
        if (bw != PrimaryBar || Src is not Services.WindowsSource ws) return;
        var r = bw.View.PillRect;
        var a = bw.View.PointToScreen(r.TopLeft);
        var b = bw.View.PointToScreen(r.BottomRight);
        ws.SetTrayRect(Norm(a, b));
#endif
    }

    private void ShowPreview(TaskButton btn)
    {
        if (BarButton.AnyDragging) return;
        var bw = Bars.FirstOrDefault(b => b.View.ButtonFor(btn.Group) == btn);
        if (bw == null) return;
        var g = btn.Group;
        var wins = g.Windows.Where(bw.View.VisibleFilter).ToList();
        if (wins.Count == 0) return;
        if (_previewWin.IsOpen && _previewFor == btn) return;
        _tipWin.HideNow();
        _preview?.DetachThumbs();
        var shown = new AppGroup { Key = g.Key, Name = g.Name, IconSource = g.IconSource, Pin = g.Pin };
        shown.Windows.AddRange(wins);
        _preview = new PreviewView(Src, shown, Settings.Current.LivePreview && (OperatingSystem.IsWindows() || Src is Services.DemoSource), Src.Foreground)
        {
            Close = () => _previewWin.Dismiss(),
            Picked = w => Src.Activate(w.Handle),
        };
        _previewWin.Body = _preview;
        _previewFor = btn;
        _previewWin.Owner2 = btn;
        bool wasOpen = _previewWin.IsOpen;
        // Saat ikon membesar, pratinjau memberi jarak lebih supaya tidak menutupi ikonnya.
        _previewWin.ShowAbove(Anchor(bw, btn), 8 + (BarView.Room > 0 ? BarView.Room - 4 : 0));
        _outsideSince = null;
        _previewClose.Stop();
        _previewKeep.Start();
        if (wasOpen && Settings.Current.LivePreview)
            Dispatcher.UIThread.Post(() => _preview?.AttachThumbs(_previewWin.Handle), DispatcherPriority.Background);
    }

    private void KeepPreview()
    {
        if (!_previewWin.IsOpen) { _previewKeep.Stop(); return; }
        if (Cursor() is not { } c || _previewFor is not { } btn) return;
        var bw = Bars.FirstOrDefault(b => b.View.ButtonFor(btn.Group) == btn);
        var card = _previewWin.CardScreenRect();
        bool inside = false;
        if (bw != null && card is { } cr)
        {
            var tl = btn.PointToScreen(new Point(0, 0));
            var br = btn.PointToScreen(new Point(btn.Bounds.Width, btn.Bounds.Height));
            int pad = (int)(8 * bw.Screen.Scaling);
            var icon = Grow(Norm(tl, br), pad);
            // Jalur dari ikon ke kartu: selebar ikon, dari bawah kartu sampai bawah ikon.
            var bridge = Settings.Current.Edge switch
            {
                "Kiri" => new PixelRect(icon.X, icon.Y, Math.Max(1, cr.X - icon.X + pad), icon.Height),
                "Kanan" => new PixelRect(cr.Right - pad, icon.Y, Math.Max(1, icon.Right - cr.Right + pad), icon.Height),
                "Atas" => new PixelRect(icon.X, icon.Y, icon.Width, Math.Max(1, cr.Y - icon.Y + pad)),
                _ => new PixelRect(icon.X, cr.Bottom - pad, icon.Width, Math.Max(1, icon.Bottom - cr.Bottom + pad)),
            };
            inside = Contains(icon, c) || Contains(Grow(cr, pad), c) || Contains(bridge, c);
        }
        if (inside) { _outsideSince = null; _previewClose.Stop(); return; }
        _outsideSince ??= DateTime.UtcNow;
        // Ada jeda sebelum menutup, supaya geseran kursor yang sedikit meleset tidak langsung menutupnya.
        if ((DateTime.UtcNow - _outsideSince.Value).TotalMilliseconds > 420) _previewWin.Dismiss();
    }

    /// <summary>Kotak dari dua sudut yang bisa tertukar (bar tegak diputar 90 derajat).</summary>
    private static PixelRect Norm(PixelPoint a, PixelPoint b) =>
        new(Math.Min(a.X, b.X), Math.Min(a.Y, b.Y), Math.Abs(b.X - a.X), Math.Abs(b.Y - a.Y));

    private static PixelRect Grow(PixelRect r, int d) => new(r.X - d, r.Y - d, r.Width + 2 * d, r.Height + 2 * d);
    private static bool Contains(PixelRect r, PixelPoint p) => p.X >= r.X && p.X < r.Right && p.Y >= r.Y && p.Y < r.Bottom;

    private void ScheduleTip(BarButton btn, BarWindow bw, string text)
    {
        if (AnyPanelOpen) return;
        _pendingTip = (btn, bw, text);
        _tipTimer.Stop();
        if (_tipWin.IsOpen) ShowTip(btn, bw, text);
        else _tipTimer.Start();
    }

    private void CancelTip()
    {
        _tipTimer.Stop();
        _pendingTip = null;
        if (_tipWin.IsOpen && !_tipHide.IsEnabled) _tipWin.Dismiss();
    }

    private void ShowTip(BarButton btn, BarWindow bw, string text, bool autoHide = false)
    {
        if (BarButton.AnyDragging) return;
        if (_previewWin.IsOpen && !autoHide) return;
        _tipWin.Body = new TipView(text);
        _tipWin.Owner2 = btn;
        _tipWin.ShowAbove(Anchor(bw, btn), 8);
        _tipHide.Stop();
        _tipHide.Interval = TimeSpan.FromMilliseconds(1300);
        if (autoHide) _tipHide.Start();
    }

    /// <summary>Sekali saja per versi: tip pelan di atas tombol Start, lalu tetap ada di menu bar dan Tentang.</summary>
    private void OnUpdateFound()
    {
        var nv = Services.Updates.NewVersion;
        if (nv == null || Settings.Current.UpdateTold == nv || AnyPanelOpen) return;
        var bw = PrimaryBar;
        if (bw == null) return;
        Settings.Current.UpdateTold = nv;
        Settings.Save(false);
        _tipWin.Body = new TipView(L.T($"Byte Bar {nv} sudah ada. Klik kanan tombol ini untuk melihatnya.", $"Byte Bar {nv} is out. Right-click this button to see it."));
        _tipWin.Owner2 = bw.View.Start;
        _tipWin.ShowAbove(Anchor(bw, bw.View.Start), 8);
        _tipHide.Stop();
        _tipHide.Interval = TimeSpan.FromSeconds(7);
        _tipHide.Start();
    }

    private void OnReminderAdded(Services.Reminder r)
    {
        var bw = PrimaryBar;
        if (bw == null) return;
        var when = r.When.ToLocalTime();
        var rep = Services.Reminders.RepeatText(r);
        _tipWin.Body = new TipView(rep.Length > 0
            ? L.T($"Pengingat {rep} dipasang, mulai {Services.Reminders.WhenText(when, DateTime.Now)}.", $"Reminder set {rep}, starting {Services.Reminders.WhenText(when, DateTime.Now)}.")
            : L.T($"Pengingat dipasang untuk {Services.Reminders.WhenText(when, DateTime.Now)}, {Services.Reminders.InText(when - DateTime.Now)}.", $"Reminder set for {Services.Reminders.WhenText(when, DateTime.Now)}, {Services.Reminders.InText(when - DateTime.Now)}."));
        _tipWin.Owner2 = bw.View.Clock;
        _tipWin.ShowAbove(Anchor(bw, bw.View.Clock), 8);
        _tipHide.Stop();
        _tipHide.Interval = TimeSpan.FromSeconds(3.5);
        _tipHide.Start();
    }

    /// <summary>Tip singkat di atas jam yang hilang sendiri.</summary>
    private void ShortTip(string text, double seconds = 3.5)
    {
        var bw = PrimaryBar;
        if (bw == null) return;
        _tipWin.Body = new TipView(text);
        _tipWin.Owner2 = bw.View.Clock;
        _tipWin.ShowAbove(Anchor(bw, bw.View.Clock), 8);
        _tipHide.Stop();
        _tipHide.Interval = TimeSpan.FromSeconds(seconds);
        _tipHide.Start();
    }

    private static string Span(int minutes)
    {
        int h = minutes / 60, m = minutes % 60;
        if (h == 0) return L.T($"{m} menit", $"{m} min");
        return m == 0 ? L.T($"{h} jam", $"{h} h") : L.T($"{h} jam {m} menit", $"{h} h {m} min");
    }

    private SysStatus? _lastBattery;
    private BatteryAlert.Kind _batteryShown;

    private void OnBattery(SysStatus st)
    {
        var prev = _lastBattery;
        _lastBattery = st;
        // Kartu baterai lemah ditutup sendiri begitu charger dicolok.
        if (st.Charging && _batteryShown is BatteryAlert.Kind.Low or BatteryAlert.Kind.VeryLow && _alertWin.IsOpen) { _alertWin.Dismiss(); _batteryShown = BatteryAlert.Kind.None; }
        if (!Settings.Current.BatteryAlerts) return;
        var kind = BatteryAlert.Check(prev, st);
        if (kind == BatteryAlert.Kind.None) return;
        var bw = PrimaryBar;
        if (bw == null) return;
        string head, text;
        switch (kind)
        {
            case BatteryAlert.Kind.Full:
                head = L.T("Baterai penuh", "Battery full");
                text = L.T("Kamu bisa mencabut charger sekarang.", "You can unplug the charger now.");
                break;
            case BatteryAlert.Kind.VeryLow:
                head = L.T("Baterai hampir habis", "Battery almost empty");
                text = L.T($"Tinggal {st.Battery}%. Colokkan charger sekarang supaya pekerjaanmu tidak hilang.", $"{st.Battery}% left. Plug in now so you don't lose your work.");
                break;
            default:
                head = L.T("Baterai lemah", "Battery low");
                text = L.T($"Tinggal {st.Battery}%" + (st.BatteryMinutes > 0 ? $", cukup untuk sekitar {Span(st.BatteryMinutes)}." : ".") + " Saatnya mencari colokan.", $"{st.Battery}% left" + (st.BatteryMinutes > 0 ? $", enough for about {Span(st.BatteryMinutes)}." : ".") + " Time to find a charger.");
                break;
        }
#if WINDOWS
        Native.MessageBeep(0x30);
#endif
        if (bw.Hidden && !bw.FullscreenHere) bw.SetHidden(false);
        if (AnyPanelOpen) CloseAll();
        var view = new AlertView(head, text, snooze: false, glyph: "bolt");
        view.Done += () => _alertWin.Dismiss();
        _alertWin.Body = view;
        _alertWin.ShowAbove(Anchor(bw, bw.View.Status), 10);
        _batteryShown = kind;
    }

    private void OnReminderDue(IReadOnlyList<Services.Reminder> due, bool late) => OnReminderDue(due, late, false);

    private void OnReminderDue(IReadOnlyList<Services.Reminder> due, bool late, bool timer)
    {
        Services.Sounds.Reminder();
        foreach (var r in due.Take(3))
            Services.ByteLink.Notice(r.Text.Length > 0 ? r.Text : L.T("Waktunya habis", "Time's up"), L.T("Pengingat dari Byte Bar", "Reminder from Byte Bar"));
        var bw = PrimaryBar;
        if (bw == null) return;
        // Bar yang sedang tersembunyi dimunculkan supaya pengingatnya terlihat.
        if (bw.Hidden && !bw.FullscreenHere) bw.SetHidden(false);
        if (AnyPanelOpen) CloseAll();
        var parts = due.Select(r => r.Text.Length > 0 ? r.Text : L.T("Waktunya habis", "Time's up")).Distinct().ToList();
        var what = string.Join(L.T(", lalu ", ", then "), parts);
        var head = late
            ? L.T($"Pengingat yang terlewat, {Services.Reminders.WhenText(due[0].When.ToLocalTime(), DateTime.Now)}", $"Missed reminder, {Services.Reminders.WhenText(due[0].When.ToLocalTime(), DateTime.Now)}")
            : L.T("Pengingat", "Reminder");
        if (_tipWin.IsOpen) _tipWin.HideNow();
        var view = timer ? new AlertView(L.T("Hitung mundur", "Countdown"), what, false, "timer") : new AlertView(head, what);
        view.Snooze += mins =>
        {
            _alertWin.Dismiss();
            // -1 berarti besok, pada jam pengingat pilihanmu.
            var at = mins < 0 ? DateTime.Now.Date.AddDays(1).AddHours(Settings.Current.ReminderHour) : DateTime.Now.AddMinutes(mins);
            foreach (var r in due) Services.Reminders.Add(at, r.Text);
        };
        view.Done += () => _alertWin.Dismiss();
        _alertWin.Body = view;
        _alertWin.ShowAbove(Anchor(bw, bw.View.Clock), 10);
    }

    private void OnFocusFinished(int minutes)
    {
#if WINDOWS
        Native.MessageBeep(0x40);
#endif
        var bw = PrimaryBar;
        if (bw == null) return;
        _tipWin.Body = new TipView(L.T($"Fokus {minutes} menit selesai. Saatnya istirahat sebentar.", $"{minutes}-minute focus done. Time for a short break."));
        _tipWin.Owner2 = bw.View.Clock;
        _tipWin.ShowAbove(Anchor(bw, bw.View.Clock), 8);
        _tipHide.Stop();
        _tipHide.Interval = TimeSpan.FromSeconds(6);
        _tipHide.Start();
    }

    // ---------------- Menu ----------------

    private void ShowMenu(BarWindow bw, Control anchor, string? title, IEnumerable<MenuView.Item> items)
    {
        CloseAll();
        var m = new MenuView(title, items) { Close = () => _menuWin.Dismiss() };
        _menuWin.Body = m;
        _menuWin.Owner2 = anchor;
        _menuWin.ShowAbove(Anchor(bw, anchor), 8);
    }

    /// <summary>Semua jendela aplikasi lain dikecilkan, jendela aplikasi ini dibawa ke depan.</summary>
    private void MinimizeOthers(AppGroup keep)
    {
        var mine = keep.Windows.Select(w => w.Handle).ToHashSet();
        foreach (var g in Model.Groups)
            foreach (var w in g.Windows)
                if (!mine.Contains(w.Handle) && !w.Minimized) Src.Minimize(w.Handle);
        if (keep.Windows.FirstOrDefault() is { } first) Src.Activate(first.Handle);
    }

    private void ShowTaskMenu(BarWindow bw, TaskButton btn)
    {
        var g = btn.Group;
        var items = new List<MenuView.Item>
        {
            new("open", g.Windows.Count > 0 ? L.T("Buka jendela baru", "New window") : L.T("Buka ", "Open ") + g.Name, () => { Model.Launch(g); btn.Launched(); }),
            g.IsPinned
                ? new("unpin", L.T("Lepas dari bar", "Unpin from bar"), () => Model.Unpin(g))
                : new("pin", L.T("Sematkan ke bar", "Pin to bar"), () => Model.Pin(g)),
        };
        if (g.Windows.Count > 0)
        {
            // Atur jendela: jendela yang paling baru dipakai dari aplikasi ini.
            var w = g.Windows.FirstOrDefault(x => x.Handle == Model.Foreground) ?? g.Windows[0];
            items.Add(MenuView.Sep);
            items.Add(new("half-left", L.T("Taruh di kiri layar", "Snap to the left"), () => Src.Arrange(w.Handle, "kiri")));
            items.Add(new("half-right", L.T("Taruh di kanan layar", "Snap to the right"), () => Src.Arrange(w.Handle, "kanan")));
            items.Add(new("maximize", L.T("Perbesar penuh", "Maximize"), () => Src.Arrange(w.Handle, "penuh")));
            items.Add(new("minimize-others", L.T("Kecilkan jendela lain", "Minimize other windows"), () => MinimizeOthers(g)));
            if (g.Windows.Count > 1) items.Add(new("window", L.T($"Kecilkan semua ({g.Windows.Count})", $"Minimize all ({g.Windows.Count})"), () => { foreach (var x in g.Windows.ToList()) Src.Minimize(x.Handle); }));
        }
        if (g.Windows.Count == 1) { items.Add(MenuView.Sep); items.Add(new("close", L.T("Tutup jendela", "Close window"), () => Src.CloseWindow(g.Windows[0].Handle), true)); }
        else if (g.Windows.Count > 1) { items.Add(MenuView.Sep); items.Add(new("close", L.T($"Tutup semua jendela ({g.Windows.Count})", $"Close all windows ({g.Windows.Count})"), () => Model.CloseAll(g), true)); }
        ShowMenu(bw, btn, g.Name, items);
    }

    private void ShowBarMenu(BarWindow bw, BarButton? from)
    {
        var anchor = (Control?)from ?? bw.View.Start;
        if (from == bw.View.Shelf)
        {
            ShowMenu(bw, anchor, L.T("Saku", "Shelf"), new List<MenuView.Item>
            {
                new("tray", L.T("Buka Saku", "Open Shelf"), () => Toggle(_shelfWin, bw, bw.View.Shelf, () => _shelfView.Refresh())),
                new("close", L.T("Kosongkan Saku", "Clear Shelf"), ShelfStore.Clear, true),
            });
            return;
        }
        if (from == bw.View.NowPlaying)
        {
            ShowMenu(bw, anchor, L.T("Sedang diputar", "Now playing"), new List<MenuView.Item>
            {
                new("sliders", L.T("Buka Pusat cepat", "Open Quick settings"), () => Toggle(_quickWin, bw, bw.View.NowPlaying, () => Quick.Refresh())),
                new("close", L.T("Jangan tampilkan lagu di bar", "Hide music on the bar"), () => { Settings.Current.MediaPill = false; Settings.Save(); }),
            });
            return;
        }
        if (from == bw.View.Weather)
        {
            ShowMenu(bw, anchor, Services.Weather.Current?.Place ?? L.T("Cuaca", "Weather"), new List<MenuView.Item>
            {
                new("calendar", L.T("Lihat perkiraan cuaca", "See the forecast"), () => Toggle(_calWin, bw, bw.View.Weather, () => Calendar.Reset())),
                new("restart", L.T("Perbarui sekarang", "Refresh now"), () => _ = Services.Weather.Refresh()),
                new("globe", L.T("Ganti kota", "Change city"), () => OpenSettingsAt?.Invoke("behavior")),
                MenuView.Sep,
                new("close", L.T("Jangan tampilkan cuaca", "Hide the weather"), () => { Settings.Current.WeatherOn = false; Settings.Save(); }),
            });
            return;
        }
        if (from == bw.View.Clock)
        {
            // Klik kanan jam: mulai atau atur waktu fokus tanpa membuka kalender.
            var f = new List<MenuView.Item>();
            if (FocusTimer.Running)
            {
                f.Add(new("plus", L.T("Tambah 5 menit", "Add 5 minutes"), () => FocusTimer.Extend(5)));
                f.Add(new("close", L.T("Hentikan fokus", "Stop focus"), FocusTimer.Stop, true));
            }
            else foreach (var m in FocusTimer.Choices) { int mm = m; f.Add(new("timer", L.T($"Fokus {m} menit", $"Focus for {m} minutes"), () => FocusTimer.Start(mm))); }
            var rems = Services.Reminders.All;
            if (rems.Count > 0)
            {
                f.Add(MenuView.Sep);
                var now = DateTime.Now;
                foreach (var r in rems.Take(4))
                {
                    var rr = r;
                    var what = r.Text.Length > 0 ? r.Text : L.T("Pengingat", "Reminder");
                    if (what.Length > 28) what = what[..27].TrimEnd() + "…";
                    var rp = Services.Reminders.RepeatText(r);
                    var at = rp.Length > 0 ? rp : Services.Reminders.WhenText(r.When.ToLocalTime(), now);
                    f.Add(new("close", L.T($"Batalkan {at}: {what}", $"Cancel {at}: {what}"), () => Services.Reminders.Remove(rr), true));
                }
            }
            f.Add(MenuView.Sep);
            var nowc = DateTime.Now;
            f.Add(new("bell", L.T("Pasang pengingat", "Set a reminder"), () => OpenLauncherWith(L.T("ingatkan ", "remind me "))));
            f.Add(new("doc", L.T("Tulis catatan", "Write a note"), () => OpenLauncherWith(L.T("catat ", "note "))));
            f.Add(new("copy", L.T("Salin tanggal hari ini", "Copy today's date"), () => Src.CopyText(Services.DatePhrase.Long(nowc.Date))));
            f.Add(new("copy", L.T("Salin jam sekarang", "Copy the time"), () => Src.CopyText(Settings.Current.Clock12 ? DateTime.Now.ToString("h:mm tt", System.Globalization.CultureInfo.InvariantCulture) : DateTime.Now.ToString("HH.mm", L.Culture))));
            f.Add(new("calendar", L.T("Pengaturan tanggal dan waktu", "Date and time settings"), () => Src.OpenUri("ms-settings:dateandtime")));
            ShowMenu(bw, anchor, FocusTimer.Running ? L.T("Fokus " + FocusTimer.LeftText + " lagi", "Focus, " + FocusTimer.LeftText + " left") : L.T("Jam", "Clock"), f);
            return;
        }
        var items = new List<MenuView.Item>
        {
            new("gear", L.T("Pengaturan Byte Bar", "Byte Bar settings"), () => OpenSettings?.Invoke()),
            new("widgets", L.T("Widget desktop", "Desktop widgets"), () => OpenSettingsAt?.Invoke("widgets")),
            new("window", L.T("Pengelola Tugas", "Task Manager"), () => Src.Launch("taskmgr.exe")),
            new("sliders", L.T("Pengaturan taskbar Windows", "Windows taskbar settings"), () => Src.OpenUri("ms-settings:taskbar")),
            new("chevron-up", L.T("Tampilkan taskbar Windows sebentar", "Show Windows taskbar briefly"), () => Src.PeekWindowsTaskbar()),
            MenuView.Sep,
            new("close", L.T("Keluar dari Byte Bar", "Quit Byte Bar"), () => Quit?.Invoke(), true),
        };
        if (Services.Updates.NewVersion is string nv)
        {
            items.Insert(0, MenuView.Sep);
            items.Insert(0, new("download", L.T("Byte Bar " + nv + " sudah ada", "Byte Bar " + nv + " is out"), () => OpenSettingsAt?.Invoke("about")));
        }
        ShowMenu(bw, anchor, "Byte Bar", items);
    }

    // ---------------- Sembunyi otomatis ----------------

    private void ApplyAutoHide()
    {
        bool on = Settings.Current.AutoHide;
        foreach (var b in Bars) b.SetHidden(on && !AnyPanelOpen);
        if (on && OperatingSystem.IsWindows()) _edge.Start(); else _edge.Stop();
    }

    private void EdgeTick()
    {
        var c = Cursor();
        if (c is not { } p) return;
        foreach (var b in Bars)
        {
            if (b.FullscreenHere) continue;
            var sb = b.Screen.Bounds;
            int hPx = (int)Math.Ceiling(b.ReserveH * b.Screen.Scaling);
            string edge = Settings.Current.Edge;
            bool vert = edge is "Kiri" or "Kanan";
            bool inX = vert ? p.Y >= sb.Y && p.Y < sb.Bottom : p.X >= sb.X && p.X < sb.Right;
            if (b.Hidden)
            {
                bool atEdge = edge switch
                {
                    "Atas" => p.Y >= sb.Y - 1 && p.Y <= sb.Y + 2,
                    "Kiri" => p.X >= sb.X - 1 && p.X <= sb.X + 2,
                    "Kanan" => p.X >= sb.Right - 2 && p.X <= sb.Right + 1,
                    _ => p.Y >= sb.Bottom - 2 && p.Y <= sb.Bottom + 1,
                };
                if (inX && atEdge) b.SetHidden(false);
            }
            else
            {
                bool near = inX && edge switch
                {
                    "Atas" => p.Y <= sb.Y + hPx + 12,
                    "Kiri" => p.X <= sb.X + hPx + 12,
                    "Kanan" => p.X >= sb.Right - hPx - 12,
                    _ => p.Y >= sb.Bottom - hPx - 12,
                };
                bool panelHere = AnyPanelOpen || _previewWin.IsOpen;
                if (near || panelHere) { _leftAt.Remove(b); continue; }
                if (!_leftAt.TryGetValue(b, out var t)) { _leftAt[b] = DateTime.UtcNow; continue; }
                if ((DateTime.UtcNow - t).TotalMilliseconds > 650) { b.SetHidden(true); _leftAt.Remove(b); }
            }
        }
    }

    public void Shutdown()
    {
        _slow.Stop();
        _edge.Stop();
        DeskWidgets.CloseAll();
        Services.ByteLink.Stop();
        foreach (var f in Flyouts) f.Close();
        foreach (var b in Bars.ToList()) b.Close();
        Bars.Clear();
        _probe.Close();
    }
}
