using System;
using System.Collections.Generic;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using ByteBar.Services;

namespace ByteBar.Views;

/// <summary>
/// Isi bar: tombol Start, aplikasi, status, jam. Setiap tombol bergeser dengan pegas ke tempatnya,
/// jadi saat aplikasi dibuka, ditutup, atau diseret, semuanya bergerak halus.
/// </summary>
public sealed class BarView : Panel
{
    private readonly ISystemSource _src;
    private readonly TaskModel _model;
    /// <summary>Titik kiri atas layar tempat bar ini (untuk pilihan "hanya jendela di layar ini").</summary>
    public PixelPoint Monitor { get; set; }

    private readonly BarSurface _backdrop = new();
    private readonly Spring _plL = new(0) { Epsilon = 0.05 }, _plR = new(0) { Epsilon = 0.05 }, _plA = new(0) { Epsilon = 0.003 };
    private bool _plPlaced;
    private readonly Dictionary<Control, Spring> _w = new();
    private readonly Border _sep1 = new() { Width = 1 }, _sep2 = new() { Width = 1 };
    public StartButton Start { get; } = new();
    public GlyphButton Chevron { get; } = new() { Glyph = "chevron-up", GlyphSize = 16, Tip = L.T("Ikon tray Windows", "Windows tray icons") };
    public StatusPill Status { get; } = new();
    public ClockButton Clock { get; } = new();
    public WeatherButton Weather { get; } = new();
    /// <summary>Saku: tempat menitipkan file sebentar.</summary>
    public ShelfButton Shelf { get; } = new();
    /// <summary>Lagu yang sedang diputar, dengan tombol putar saat disentuh.</summary>
    public NowPlayingButton NowPlaying { get; } = new();
    private readonly DesktopSliver _sliver = new();
    private readonly Dictionary<string, TaskButton> _tasks = new();
    private readonly List<TaskButton> _leaving = new();
    private readonly Dictionary<Control, Spring> _x = new();
    private readonly Spring _pillL = new(0) { Epsilon = 0.05 }, _pillR = new(0) { Epsilon = 0.05 };
    private bool _firstLayout = true;

    public event Action<TaskButton, MouseButton>? TaskClicked;
    public event Action<TaskButton, bool>? TaskHover;
    public event Action<BarButton, MouseButton>? ButtonClicked;
    public event Action<BarButton, bool>? ButtonHover;
    public event Action<double>? VolumeWheel;
    public event Action<TrayButton, MouseButton>? TrayClicked;
    /// <summary>Kotak pil yang terlihat berubah (untuk area klik jendela).</summary>
    public event Action? PillChanged;

    public double BarH => Settings.Current.BarHeight;
    public bool Floating => Settings.Current.Floating;
    public const double FloatGap = 8, FloatTop = 4;
    /// <summary>Sisi pil yang menghadap tengah layar ada di bagian bawah tampilan (bar di atas atau di kanan).</summary>
    public static bool AtTop => Settings.Current.FlipSide;
    /// <summary>Bar tegak: seluruh tampilan diputar 90 derajat, dan isi tiap tombol diputar balik supaya tetap tegak.</summary>
    public static bool Vertical => Settings.Current.Vertical;
    /// <summary>Ruang kosong untuk ikon yang membesar (DIP). Ruang ini tembus klik kecuali saat ikon sedang membesar.</summary>
    public static double Room
    {
        get
        {
            var c = Settings.Current;
            double max = c.MagnifyMax;
            if (max <= 1.001) return 0;
            double over = max * c.IconPx - (c.BarHeight / 2 - 1 + c.IconPx / 2);
            return Math.Ceiling(Math.Max(0, over)) + 6;
        }
    }
    /// <summary>Jarak dari tepi atas jendela ke tepi atas pil.</summary>
    public static double PillTop => AtTop ? (Settings.Current.Floating ? FloatGap : 0) : Room + (Settings.Current.Floating ? FloatTop : 0);
    /// <summary>Tinggi seluruh jendela bar (DIP).</summary>
    public static double TotalH => Settings.Current.BarHeight + (Settings.Current.Floating ? FloatGap + FloatTop : 0) + Room;
    /// <summary>Ada ikon yang sedang membesar di bawah kursor.</summary>
    public bool Magnifying { get; private set; }

    public BarView(ISystemSource src, TaskModel model)
    {
        _src = src;
        _model = model;
        ClipToBounds = false;
        Children.Add(_backdrop);
        Children.Add(_sep1);
        Children.Add(_sep2);
        foreach (var b in new BarButton[] { Start, Shelf, Chevron, Status, Weather, Clock, _sliver })
        {
            Children.Add(b);
            b.Clicked += (s, m) => ButtonClicked?.Invoke(s, m);
            b.HoverChanged += (s, h) => ButtonHover?.Invoke(s, h);
        }
        Children.Add(NowPlaying);
        NowPlaying.HoverChanged += (s, h) => ButtonHover?.Invoke(s, h);
        NowPlaying.Clicked += (s, m) =>
        {
            // Tombol putar dijalankan di tempat. Sampulnya membuka Pusat cepat dengan kontrol lengkap.
            if (m == MouseButton.Left && NowPlaying.PressedCommand is { } cmd)
            {
                NowPlaying.Tap(cmd);
                _src.SendMedia(cmd);
            }
            else ButtonClicked?.Invoke(s, m);
        };
        Status.Wheel += (_, d) => VolumeWheel?.Invoke(d);
        Weather.Changed += () =>
        {
            bool show = WeatherShown;
            if (show == Weather.IsVisible) { InvalidateMeasure(); InvalidateArrange(); return; }
            Weather.IsVisible = show;
            if (!show) _x.Remove(Weather);
            InvalidateMeasure();
            InvalidateArrange();
        };
        _sliver.Clicked += (_, m) => { if (m == MouseButton.Left) _src.ShowDesktop(); };
        Status.SetStatus(src.Status);
        src.StatusChanged += OnStatus;
        src.MediaChanged += OnMedia;
        src.TrayChanged += SyncTray;
        _eqTimer = new DispatcherTimer(TimeSpan.FromMilliseconds(80), DispatcherPriority.Render, (_, _) =>
        {
            foreach (var t in _tasks.Values) if (t.Playing) t.InvalidateVisual();
        });
        model.Changed += Sync;
        Settings.Changed += OnSettings;
        PointerReleased += (_, e) =>
        {
            if (!e.Handled && e.InitialPressMouseButton == MouseButton.Right) { BackgroundMenu?.Invoke(); e.Handled = true; }
        };
        DragDrop.SetAllowDrop(this, true);
        AddHandler(PointerMovedEvent, (_, e) => MagnifyAt(e.GetPosition(this)), Avalonia.Interactivity.RoutingStrategies.Bubble, true);
        AddHandler(DragDrop.DragEnterEvent, OnFileDrag);
        AddHandler(DragDrop.DragOverEvent, OnFileDrag);
        AddHandler(DragDrop.DragLeaveEvent, (_, _) => EndFileDrag());
        AddHandler(DragDrop.DropEvent, OnFileDrop);
        ShellEvents.Flash += OnFlash;
        ShelfStore.Changed += OnShelf;
        _dragOff = new DispatcherTimer(TimeSpan.FromMilliseconds(220), DispatcherPriority.Background, (_, _) => { _dragOff!.Stop(); SetFileDrag(false); });
        FocusTimer.Changed += OnFocus;
        FocusTimer.Finished += OnFocusDone;
        _focusTick = new DispatcherTimer(TimeSpan.FromSeconds(1), DispatcherPriority.Background, (_, _) => UpdateFocusLine());
        ApplyStyle();
        Sync();
        SyncTray();
        OnFocus();
    }

    // ---------- Ikon tray ----------
    private readonly Dictionary<string, TrayButton> _trayBtns = new();
    private List<TrayButton> _trayOrder = new();
    /// <summary>Ikon tray yang tidak ditaruh di bar (tampil di panel tombol panah).</summary>
    public List<TrayIcon> TrayOverflow { get; private set; } = new();

    /// <summary>Apakah ikon ini ditaruh langsung di bar: pilihan pengguna dulu, lalu pilihan Windows 11.</summary>
    public static bool ShownOnBar(ISystemSource src, TrayIcon t) =>
        Settings.Current.TrayShow.TryGetValue(t.ExeName, out var v) ? v : src.TrayPromoted(t) ?? true;

    private void SyncTray()
    {
        var all = Settings.Current.TrayIcons && _src.TrayAvailable ? _src.Tray.Where(t => !t.Hidden).ToList() : new List<TrayIcon>();
        var inline = all.Where(t => ShownOnBar(_src, t)).ToList();
        TrayOverflow = all.Except(inline).ToList();
        var keep = new HashSet<string>(inline.Select(t => t.Key));
        foreach (var (k, b) in _trayBtns.ToList())
        {
            if (keep.Contains(k)) continue;
            _trayBtns.Remove(k);
            Children.Remove(b);
            _x.Remove(b);
        }
        _trayOrder = new List<TrayButton>();
        foreach (var t in inline)
        {
            if (!_trayBtns.TryGetValue(t.Key, out var b))
            {
                b = new TrayButton(t);
                b.Clicked += (s, m) => TrayClicked?.Invoke((TrayButton)s, m);
                b.HoverChanged += (s, h) => ButtonHover?.Invoke(s, h);
                _trayBtns[t.Key] = b;
                Children.Add(b);
            }
            else b.Update(t);
            _trayOrder.Add(b);
        }
        ApplyStyle();
    }

    private double TrayW => Math.Round(BarH * 0.6);

    // ---------- Seret file dari Explorer atau desktop ----------
    private TaskButton? _fileOver;
    private DateTime _fileOverSince;
    private bool _fileRaised;

    private static List<string> DraggedFiles(DragEventArgs e)
    {
        var list = new List<string>();
        foreach (var it in e.Data.GetFiles() ?? Array.Empty<IStorageItem>())
            if (it.TryGetLocalPath() is { Length: > 0 } p) list.Add(p);
        return list;
    }

    private TaskButton? TaskAt(Point p) =>
        _tasks.Values.FirstOrDefault(t => !t.Leaving && t.Bounds.Contains(p));

    private static bool IsApp(string f) =>
        f.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) || f.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase) || System.IO.Directory.Exists(f);

    // ---------- Saku ----------
    private bool _fileDrag;
    private readonly DispatcherTimer _dragOff;

    private bool ShelfShown => Settings.Current.ShelfOn && (ShelfStore.Items.Count > 0 || _fileDrag);

    private void OnShelf()
    {
        Shelf.Count = ShelfStore.Items.Count;
        Shelf.InvalidateVisual();
        ApplyStyle();
    }

    /// <summary>File sedang diseret di atas bar: Saku muncul supaya bisa jadi tempat menitip.</summary>
    private void SetFileDrag(bool on)
    {
        if (_fileDrag == on) return;
        _fileDrag = on;
        if (!on) Shelf.DropTarget = false;
        ApplyStyle();
    }

    private bool OverShelf(Point p) => Shelf.IsVisible && Shelf.Bounds.Inflate(new Thickness(4, 8)).Contains(p);

    private void OnFileDrag(object? sender, DragEventArgs e)
    {
        if (!e.Data.Contains(DataFormats.Files)) { e.DragEffects = DragDropEffects.None; return; }
        _dragOff.Stop();
        SetFileDrag(true);
        var pos = e.GetPosition(this);
        bool shelf = OverShelf(pos);
        Shelf.DropTarget = shelf;
        if (shelf)
        {
            if (_fileOver != null) { _fileOver.DropTarget = false; _fileOver = null; }
            e.DragEffects = DragDropEffects.Copy;
            e.Handled = true;
            return;
        }
        var t = TaskAt(pos);
        if (t != _fileOver)
        {
            if (_fileOver != null) _fileOver.DropTarget = false;
            _fileOver = t;
            _fileOverSince = DateTime.UtcNow;
            _fileRaised = false;
            if (t != null) t.DropTarget = true;
        }
        if (t != null)
        {
            e.DragEffects = DragDropEffects.Copy;
            // Seperti Windows: tahan file di atas ikon sebentar, jendelanya maju supaya file bisa dijatuhkan ke dalamnya.
            if (!_fileRaised && (DateTime.UtcNow - _fileOverSince).TotalMilliseconds > 650)
            {
                _fileRaised = true;
                var w = t.Group.Windows.Where(VisibleHere).FirstOrDefault();
                if (w != null) _src.Activate(w.Handle);
            }
        }
        else
        {
            // Di bagian kosong: aplikasi dan pintasan disematkan, file lain masuk Saku.
            var fs = DraggedFiles(e);
            e.DragEffects = fs.Count == 0 ? DragDropEffects.None
                : fs.All(IsApp) ? DragDropEffects.Link
                : Settings.Current.ShelfOn ? DragDropEffects.Copy : DragDropEffects.None;
        }
        e.Handled = true;
    }

    private void EndFileDrag()
    {
        // Keluar dari satu tombol juga terhitung "keluar", jadi Saku baru disembunyikan kalau tidak ada seret lagi.
        _dragOff.Stop();
        _dragOff.Start();
        Shelf.DropTarget = false;
        if (_fileOver != null) _fileOver.DropTarget = false;
        _fileOver = null;
        _fileRaised = false;
    }

    private void OnFileDrop(object? sender, DragEventArgs e)
    {
        var files = DraggedFiles(e);
        var pos = e.GetPosition(this);
        bool shelf = OverShelf(pos);
        EndFileDrag();
        e.Handled = true;
        if (files.Count == 0) return;
        if (shelf)
        {
            ShelfStore.Add(files);
            Shelf.Bump();
            return;
        }
        if (TaskAt(pos) is { } t)
        {
            _model.OpenWith(t.Group, files);
            if (t.Group.Windows.Any(VisibleHere)) t.Bump(); else t.Launched();
            return;
        }
        // Hitung tempat sisip dari posisi jatuh, di antara aplikasi yang disematkan.
        int idx = 0;
        foreach (var k in _order)
        {
            if (!_tasks.TryGetValue(k, out var b) || !b.Group.IsPinned) continue;
            if (pos.X > b.Bounds.X + b.Bounds.Width / 2) idx = Settings.Current.Pinned.IndexOf(b.Group.Pin!) + 1;
        }
        _model.PinFiles(files.Where(IsApp).ToList(), idx);
        var rest = files.Where(f => !IsApp(f)).ToList();
        if (rest.Count > 0 && Settings.Current.ShelfOn) { ShelfStore.Add(rest); Shelf.Bump(); }
    }

    /// <summary>Jendela minta perhatian: tandai ikonnya sampai jendela itu dibuka.</summary>
    private void OnFlash(IntPtr h)
    {
        // Selama fokus, gangguan ditahan dulu dan baru ditandai saat waktunya selesai.
        if (FocusTimer.Running) { _heldFlash.Add(h); return; }
        foreach (var b in _tasks.Values)
            if (b.Group.Windows.Any(w => w.Handle == h) && h != _model.Foreground) b.Attention = true;
    }

    // ---------- Fokus ----------
    private readonly HashSet<IntPtr> _heldFlash = new();
    private readonly DispatcherTimer _focusTick;
    private DispatcherTimer? _doneAnim;

    private void OnFocus()
    {
        if (FocusTimer.Running) _focusTick.Start(); else _focusTick.Stop();
        UpdateFocusLine();
        Clock.InvalidateMeasure();
        Clock.InvalidateVisual();
        InvalidateMeasure();
        if (!FocusTimer.Running && _heldFlash.Count > 0)
        {
            var held = _heldFlash.ToList();
            _heldFlash.Clear();
            foreach (var h in held) OnFlash(h);
        }
    }

    private void UpdateFocusLine()
    {
        _backdrop.Progress = FocusTimer.Running ? FocusTimer.Progress : double.NaN;
        _backdrop.InvalidateVisual();
    }

    /// <summary>Waktu habis: garis menyala dua kali lalu memudar.</summary>
    private void OnFocusDone(int minutes)
    {
        var t0 = DateTime.UtcNow;
        _doneAnim?.Stop();
        _doneAnim = new DispatcherTimer(TimeSpan.FromMilliseconds(16), DispatcherPriority.Render, (_, _) =>
        {
            double s = (DateTime.UtcNow - t0).TotalSeconds;
            if (s > 2.2) { _backdrop.Done = 0; _backdrop.InvalidateVisual(); _doneAnim!.Stop(); return; }
            double pulse = 0.5 + 0.5 * Math.Cos(s * Math.PI * 2 / 0.7);
            _backdrop.Done = pulse * Math.Clamp(1 - (s - 1.4) / 0.8, 0, 1);
            _backdrop.InvalidateVisual();
        });
        _doneAnim.Start();
    }

    /// <summary>Klik kanan di bagian kosong bar.</summary>
    public event Action? BackgroundMenu;

    private void OnStatus(SysStatus s) => Status.SetStatus(s);

    private readonly DispatcherTimer _eqTimer;
    private MediaInfo? _mediaNow;
    private void OnMedia(MediaInfo? m) => Dispatcher.UIThread.Post(() =>
    {
        _mediaNow = m;
        MarkPlaying();
        NowPlaying.Set(m);
        bool show = MediaShown;
        if (show != NowPlaying.IsVisible)
        {
            NowPlaying.IsVisible = show;
            if (!show) { _w.Remove(NowPlaying); _x.Remove(NowPlaying); }
            InvalidateMeasure();
            InvalidateArrange();
        }
    });

    private bool WeatherShown => Settings.Current.WeatherOn && Weather.HasData;

    private bool MediaShown => Settings.Current.MediaPill && !Vertical && _mediaNow != null && !string.IsNullOrWhiteSpace(_mediaNow.Title);

    /// <summary>Cocokkan sumber media dengan tombol aplikasinya, lalu nyalakan equalizer kecil di sana.</summary>
    private void MarkPlaying()
    {
        var m = _mediaNow;
        bool any = false;
        foreach (var t in _tasks.Values)
        {
            bool p = m is { Playing: true } && MediaMatches(m.SourceId, t.Group);
            if (p != t.Playing) { t.Playing = p; t.InvalidateVisual(); }
            any |= p;
        }
        if (any) _eqTimer.Start(); else _eqTimer.Stop();
    }

    private static string BaseName(string p)
    {
        int i = p.LastIndexOfAny(new[] { '\\', '/' });
        if (i >= 0) p = p[(i + 1)..];
        return p.EndsWith(".exe") ? p[..^4] : p;
    }

    public static bool MediaMatches(string sourceId, AppGroup g)
    {
        if (string.IsNullOrWhiteSpace(sourceId)) return false;
        var id = sourceId.Trim().ToLowerInvariant();
        var idExe = BaseName(id);
        bool Same(string? aumid) => !string.IsNullOrEmpty(aumid) && string.Equals(aumid, sourceId, StringComparison.OrdinalIgnoreCase);
        bool Exe(string? path)
        {
            if (string.IsNullOrEmpty(path)) return false;
            var n = BaseName(path.ToLowerInvariant());
            return n.Length >= 3 && (n == idExe || id.Contains(n));
        }
        if (g.Pin is { } p && (Same(p.Aumid) || Exe(p.Exe))) return true;
        foreach (var w in g.Windows) if (Same(w.Aumid) || Exe(w.ExePath)) return true;
        return false;
    }
    private void OnSettings() { Sync(); SyncTray(); }

    public void Detach()
    {
        _model.Changed -= Sync;
        _src.StatusChanged -= OnStatus;
        _src.MediaChanged -= OnMedia;
        _src.TrayChanged -= SyncTray;
        _eqTimer.Stop();
        ShellEvents.Flash -= OnFlash;
        ShelfStore.Changed -= OnShelf;
        _dragOff.Stop();
        FocusTimer.Changed -= OnFocus;
        FocusTimer.Finished -= OnFocusDone;
        _focusTick.Stop();
        _doneAnim?.Stop();
        Settings.Changed -= OnSettings;
    }

    private bool VisibleHere(WinInfo w) => !Settings.Current.OnlyThisMonitor || w.Monitor == Monitor;
    public Func<WinInfo, bool> VisibleFilter => VisibleHere;

    private void ApplyStyle()
    {
        var set = Settings.Current;
        bool fl = set.Floating;
        _backdrop.Floating = fl;
        _backdrop.Glass = set.Glass;
        _backdrop.Top = set.FlipSide;
        _backdrop.Strength = set.BarOpacity / 100.0;
        _backdrop.Radius = set.Corner(BarH / 2);
        _backdrop.InvalidateVisual();
        _sep1.Background = Brushes.Transparent;
        _sep2.Background = Brushes.Transparent;
        _sliver.IsVisible = !fl;
        // Dengan ikon tray di bar, panah membuka ikon tersembunyi. Tanpanya, panah memunculkan taskbar Windows.
        Chevron.IsVisible = set.TrayIcons && _src.TrayAvailable
            ? TrayOverflow.Count > 0
            : set.TrayButton && (set.HideWindowsTaskbar || !OperatingSystem.IsWindows());
        Shelf.IsVisible = ShelfShown;
        Weather.IsVisible = WeatherShown;
        NowPlaying.BarH = BarH;
        NowPlaying.IsVisible = MediaShown;
        Shelf.Count = ShelfStore.Items.Count;
        Chevron.Tip = set.TrayIcons && _src.TrayAvailable ? L.T("Ikon tersembunyi", "Hidden icons") : L.T("Ikon tray Windows", "Windows tray icons");
        Start.IconPx = set.IconPx - 2;
        foreach (var t in _tasks.Values) { t.IconPx = set.IconPx; t.SlotW = TaskW; }
        foreach (var t in _trayBtns.Values) t.IconPx = Math.Clamp(Math.Round(set.IconPx * 0.64), 16, 22);
        InvalidateMeasure();
    }

    /// <summary>Samakan tombol dengan daftar aplikasi terbaru.</summary>
    private void Sync()
    {
        var groups = _model.Groups.Where(g => g.IsPinned || g.Windows.Any(VisibleHere)).ToList();
        var keep = new HashSet<string>(groups.Select(g => g.Key));
        foreach (var (k, b) in _tasks.ToList())
        {
            if (keep.Contains(k)) continue;
            _tasks.Remove(k);
            _leaving.Add(b);
            b.Leave();
        }
        var fg = _model.Foreground;
        foreach (var g in groups)
        {
            if (!_tasks.TryGetValue(g.Key, out var b))
            {
                b = new TaskButton(g) { IconPx = Settings.Current.IconPx, SlotW = TaskW };
                b.Icon = _src.GetIcon(g.IconSource);
                b.Clicked += (s, m) => TaskClicked?.Invoke((TaskButton)s, m);
                b.HoverChanged += (s, h) => TaskHover?.Invoke((TaskButton)s, h);
                b.Gone += OnGone;
                b.DragStarted += OnDragStart;
                b.DragMoved += OnDragMove;
                b.DragEnded += OnDragEnd;
                _tasks[g.Key] = b;
                Children.Add(b);
            }
            b.Group = g;
            b.CanDrag = g.IsPinned;
            b.Tip = g.Name;
            var vis = g.Windows.Where(VisibleHere).ToList();
            bool act = vis.Any(w => w.Handle == fg && !w.Minimized);
            b.SetState(vis.Count, act);
            if (act || vis.Count == 0) b.Attention = false;
        }
        _order = groups.Select(g => g.Key).ToList();
        _mediaNow ??= _src.Media;
        MarkPlaying();
        if (NowPlaying.Media == null && _mediaNow != null) NowPlaying.Set(_mediaNow);
        NowPlaying.IsVisible = MediaShown;
        InvalidateMeasure();
        InvalidateArrange();
    }

    /// <summary>Ikon yang baru selesai dimuat.</summary>
    public void IconReady(string source)
    {
        foreach (var b in _tasks.Values)
            if (b.Group.IconSource == source) { b.Icon = _src.GetIcon(source); b.InvalidateVisual(); }
    }

    public TaskButton? ButtonFor(AppGroup g) => _tasks.TryGetValue(g.Key, out var b) ? b : null;

    private void OnGone(TaskButton b)
    {
        _leaving.Remove(b);
        Children.Remove(b);
        _x.Remove(b);
        _w.Remove(b);
    }

    private List<string> _order = new();

    // ---------- Seret untuk mengubah urutan ----------
    private TaskButton? _drag;
    private double _dragX, _grab;
    private int _dragIndex;

    private void OnDragStart(BarButton b, double x)
    {
        _drag = (TaskButton)b;
        _grab = x - (_x.TryGetValue(b, out var s) ? s.Value : b.Bounds.X);
        _dragX = x - _grab;
        _dragIndex = Settings.Current.Pinned.IndexOf(_drag.Group.Pin!);
        _drag.ZIndex = 10;
        InvalidateArrange();
    }

    private void OnDragMove(BarButton b, double x)
    {
        if (_drag != b) return;
        _dragX = x - _grab;
        // Cari tempat sisip: berapa tombol sematan lain yang pusatnya di kiri tombol yang diseret.
        double w = TaskW;
        var pins = _order.Where(k => _tasks.TryGetValue(k, out var t) && t.Group.IsPinned && t != _drag).ToList();
        int idx = 0;
        foreach (var k in pins)
        {
            var t = _tasks[k];
            double cx = (_x.TryGetValue(t, out var s) ? s.Target : t.Bounds.X) + WidthOf(t) / 2;
            if (_dragX + w / 2 > cx) idx++;
        }
        if (idx != _dragIndex) { _dragIndex = idx; }
        InvalidateArrange();
    }

    private void OnDragEnd(BarButton b, double x)
    {
        if (_drag != b) return;
        var d = _drag;
        _drag = null;
        d.ZIndex = 0;
        if (_x.TryGetValue(d, out var s)) { s.Value = _dragX; s.Velocity = 0; }
        if (d.Group.Pin != null) _model.MovePin(d.Group.Pin, _dragIndex);
        InvalidateArrange();
    }

    // ---------- Tata letak ----------
    private double TaskW => BarH - 6;
    private double ShelfW => Math.Round(BarH * 0.92);
    private const double Pad = 5, Gap = 2, SepM = 6;

    /// <summary>Lebar tujuan tombol aplikasi: lebih lebar untuk aplikasi aktif yang memperlihatkan namanya.</summary>
    private double WidthOf(TaskButton t) =>
        TaskW + (Settings.Current.ActiveLabel && !Vertical && t.IsActive && !t.Leaving && t != _drag ? t.LabelW : 0);

    protected override Size MeasureOverride(Size availableSize)
    {
        foreach (var c in Children) c.Measure(new Size(double.PositiveInfinity, BarH));
        return new Size(double.IsInfinity(availableSize.Width) ? 800 : availableSize.Width, TotalH);
    }

    private readonly List<(Control c, double x, double w)> _plan = new();

    /// <summary>Hitung posisi tujuan setiap tombol.</summary>
    private (double pillL, double pillR) Plan(double width)
    {
        _plan.Clear();
        double tw = TaskW;
        var order = _order.Where(_tasks.ContainsKey).Select(k => _tasks[k]).ToList();
        if (_drag != null)
        {
            order.Remove(_drag);
            int pinned = order.Count(t => t.Group.IsPinned);
            order.Insert(Math.Clamp(_dragIndex, 0, pinned), _drag);
        }
        double startW = BarH - 4;
        double tasksW = order.Sum(WidthOf) + Math.Max(0, order.Count - 1) * Gap;
        double leftW = startW + (order.Count > 0 ? SepM + tasksW : 0);
        var right = new List<Control>();
        if (NowPlaying.IsVisible) right.Add(NowPlaying);
        if (Shelf.IsVisible) right.Add(Shelf);
        if (Chevron.IsVisible) right.Add(Chevron);
        right.AddRange(_trayOrder);
        right.Add(Status);
        if (Weather.IsVisible) right.Add(Weather);
        right.Add(Clock);
        double chevW = 30;
        double rightW = 0;
        double RW(Control c) => c == Chevron ? chevW : c == Shelf ? ShelfW : c == NowPlaying ? NowPlaying.FullW : c is TrayButton ? TrayW : c.DesiredSize.Width;
        foreach (var c in right) rightW += RW(c) + Gap;

        double x;
        double pillL, pillR;
        if (Floating)
        {
            double padR = Math.Round(BarH * 0.14) + 4;
            double total = Pad + leftW + SepM * 2 + 1 + rightW - Gap + padR;
            pillL = Math.Round((width - total) / 2);
            pillR = pillL + total;
            x = pillL + Pad;
        }
        else
        {
            pillL = 0; pillR = width;
            double rightStart = width - 14 - rightW;
            x = Settings.Current.Align == "Kiri" ? 8 : Math.Round((width - leftW) / 2);
            if (x + leftW > rightStart - 8) x = Math.Max(8, rightStart - 8 - leftW);
        }

        _plan.Add((Start, x, startW));
        x += startW;
        if (order.Count > 0)
        {
            x += SepM;
            foreach (var t in order)
            {
                double w = WidthOf(t);
                _plan.Add((t, x, w));
                x += w + Gap;
            }
            x -= Gap;
        }
        _sep1.IsVisible = false;

        if (Floating)
        {
            _plan.Add((_sep2, x + SepM, 1));
            x += SepM * 2 + 1;
            _sep2.IsVisible = true;
        }
        else
        {
            x = width - 14 - rightW;
            _sep2.IsVisible = false;
        }
        foreach (var c in right)
        {
            double w = RW(c);
            _plan.Add((c, x, w));
            x += w + Gap;
        }
        if (!Floating) _plan.Add((_sliver, width - 8, 8));
        return (pillL, pillR);
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        var (pl, pr) = Plan(finalSize.Width);
        double top = PillTop;
        bool moving = false;
        if (_firstLayout && finalSize.Width > 0)
        {
            _pillL.Snap(pl); _pillR.Snap(pr);
        }
        else
        {
            if (Math.Abs(_pillL.Target - pl) > 0.01) _pillL.Set(pl, T(0.5), 0.82);
            if (Math.Abs(_pillR.Target - pr) > 0.01) _pillR.Set(pr, T(0.5), 0.82);
        }
        moving |= !_pillL.AtRest || !_pillR.AtRest;
        _backdrop.Arrange(new Rect(_pillL.Value, top, Math.Max(0, _pillR.Value - _pillL.Value), BarH));

        foreach (var (c, x, w) in _plan)
        {
            if (!_x.TryGetValue(c, out var s))
            {
                s = new Spring(x) { Epsilon = 0.05 };
                _x[c] = s;
            }
            else if (_firstLayout) s.Snap(x);
            else if (Math.Abs(s.Target - x) > 0.01) s.Set(x, T(0.48), 0.8);
            double px = c == _drag ? _dragX : s.Value;
            double aw = w;
            if (c is TaskButton || c == NowPlaying)
            {
                // Lagu yang baru muncul melebar dari nol, jadi bar memberi tempat dengan halus.
                if (!_w.TryGetValue(c, out var ws)) { ws = new Spring(c == NowPlaying && !_firstLayout ? 0 : w) { Epsilon = 0.05 }; _w[c] = ws; }
                else if (_firstLayout) ws.Snap(w);
                else if (Math.Abs(ws.Target - w) > 0.01) ws.Set(w, T(0.48), 0.8);
                aw = c == NowPlaying ? Math.Max(0, ws.Value) : Math.Max(TaskW, ws.Value);
                moving |= !ws.AtRest;
            }
            if (c == _sep1 || c == _sep2)
                c.Arrange(new Rect(px, top + BarH * 0.28, 1, BarH * 0.44));
            else
                c.Arrange(new Rect(px, top, aw, BarH));
            moving |= !s.AtRest;
        }
        // Pelat di belakang aplikasi aktif: meluncur ke aplikasi yang baru dipakai.
        var active = _tasks.Values.FirstOrDefault(t => t.IsActive && !t.Leaving);
        if (active != null && _x.TryGetValue(active, out var asp))
        {
            double l = active == _drag ? _dragX : asp.Target;
            double rr = l + (active == _drag ? TaskW : WidthOf(active));
            if (!_plPlaced || _plA.Value < 0.02) { _plL.Snap(l); _plR.Snap(rr); _plPlaced = true; }
            else
            {
                // Tepi depan berangkat sedikit lebih cepat dari tepi belakang, jadi pelat merentang lalu menyusut.
                bool right = l > _plL.Target;
                if (Math.Abs(_plL.Target - l) > 0.01) _plL.Set(l, T(right ? 0.5 : 0.36), 0.82);
                if (Math.Abs(_plR.Target - rr) > 0.01) _plR.Set(rr, T(right ? 0.36 : 0.5), 0.82);
            }
            if (Math.Abs(_plA.Target - 1) > 0.001) _plA.Set(1, T(0.3), 1);
        }
        else if (Math.Abs(_plA.Target) > 0.001) _plA.Set(0, T(0.25), 1);
        if (_firstLayout) { _plA.Snap(_plA.Target); _plL.Snap(_plL.Target); _plR.Snap(_plR.Target); }
        moving |= !_plL.AtRest || !_plR.AtRest || !_plA.AtRest;
        double inset = Math.Round(BarH * 0.13);
        _backdrop.Plate = new Rect(_plL.Value - _pillL.Value, inset, Math.Max(0, _plR.Value - _plL.Value), BarH - inset * 2);
        _backdrop.PlateA = Math.Clamp(_plA.Value, 0, 1);
        double dl = double.MaxValue;
        foreach (var (c, x, w) in _plan)
            if (c == NowPlaying || c == Shelf || c == Chevron || c == Status || c == Weather || c == Clock || c is TrayButton) dl = Math.Min(dl, _x.TryGetValue(c, out var sp2) ? sp2.Value : x);
        _backdrop.DividerX = Floating && dl < double.MaxValue && _tasks.Count > 0 ? dl - SepM - _pillL.Value : double.NaN;
        _backdrop.InvalidateVisual();

        foreach (var b in _leaving)
        {
            var s = _x.TryGetValue(b, out var sp) ? sp.Value : b.Bounds.X;
            b.Arrange(new Rect(s, top, Math.Max(TaskW, _w.TryGetValue(b, out var ws) ? ws.Value : TaskW), BarH));
        }
        if (finalSize.Width > 0) _firstLayout = false;
        if (moving) StartLoop();
        PillChanged?.Invoke();
        return finalSize;
    }

    private bool _loop;
    private TimeSpan _last;
    private void StartLoop()
    {
        if (_loop) return;
        if (!AnimControl.AnimationsEnabled || TopLevel.GetTopLevel(this) is not { } tl)
        {
            for (int i = 0; i < 2000; i++)
            {
                bool m = _pillL.Step(1 / 60.0) | _pillR.Step(1 / 60.0) | _plL.Step(1 / 60.0) | _plR.Step(1 / 60.0) | _plA.Step(1 / 60.0);
                foreach (var s in _x.Values) m |= s.Step(1 / 60.0);
                foreach (var s in _w.Values) m |= s.Step(1 / 60.0);
                if (!m) break;
            }
            Avalonia.Threading.Dispatcher.UIThread.Post(InvalidateArrange);
            return;
        }
        _loop = true;
        _last = TimeSpan.Zero;
        tl.RequestAnimationFrame(Frame);
    }

    private void Frame(TimeSpan t)
    {
        double dt = _last == TimeSpan.Zero ? 1 / 60.0 : Math.Clamp((t - _last).TotalSeconds, 0.001, 0.05);
        _last = t;
        bool m = _pillL.Step(dt) | _pillR.Step(dt) | _plL.Step(dt) | _plR.Step(dt) | _plA.Step(dt);
        foreach (var s in _x.Values) m |= s.Step(dt);
        foreach (var s in _w.Values) m |= s.Step(dt);
        _loop = false;
        InvalidateArrange();
        if (m) { _loop = true; TopLevel.GetTopLevel(this)?.RequestAnimationFrame(Frame); }
        else Settled?.Invoke();
    }

    /// <summary>Semua tombol sudah berhenti bergerak.</summary>
    public event Action? Settled;

    private static double T(double s) => s * Settings.Current.MotionScale;

    /// <summary>Kotak pil sekarang dan tujuannya (DIP, dalam bar).</summary>
    public Rect PillRect => Floating
        ? new Rect(Math.Min(_pillL.Value, _pillL.Target) - 2, PillTop - 2, Math.Max(_pillR.Value, _pillR.Target) - Math.Min(_pillL.Value, _pillL.Target) + 4, BarH + 4)
        : new Rect(0, PillTop, Bounds.Width, BarH);

    /// <summary>Kotak yang harus bisa diklik sekarang: bar, ditambah ruang pembesaran saat ikon sedang membesar.</summary>
    public Rect HitRect
    {
        get
        {
            var r = PillRect;
            if (!Magnifying || Room <= 0) return r;
            return AtTop ? new Rect(r.X, r.Y, r.Width, r.Height + Room) : new Rect(r.X, r.Y - Room, r.Width, r.Height + Room);
        }
    }

    // ---------- Pembesaran ikon seperti dock ----------

    protected override void OnPointerExited(PointerEventArgs e)
    {
        base.OnPointerExited(e);
        MagnifyAt(null);
    }

    private void MagnifyAt(Point? p)
    {
        double max = Settings.Current.MagnifyMax;
        bool inside = p is { } q && max > 1.001 && _drag == null && !BarButton.AnyDragging
            && q.Y >= PillTop - 2 && q.Y <= PillTop + BarH + 2;
        bool any = false;
        double reach = TaskW * 2.4;
        foreach (var t in _tasks.Values)
        {
            double f = 0;
            if (inside && !t.Leaving)
            {
                double cx = t.Bounds.X + TaskW / 2;
                double d = Math.Abs(p!.Value.X - cx) / reach;
                if (d < 1) f = (Math.Cos(d * Math.PI) + 1) / 2;
            }
            t.SetMagnify(1 + (max - 1) * f);
            any |= f > 0.02;
        }
        if (any)
        {
            _magOff?.Stop();
            if (!Magnifying) { Magnifying = true; PillChanged?.Invoke(); }
            // Jaga-jaga: kalau kursor melompat keluar tanpa kabar "keluar", ikon tetap kembali ke ukuran biasa.
            _magGuard ??= new DispatcherTimer(TimeSpan.FromMilliseconds(300), DispatcherPriority.Background, (_, _) => GuardMagnify());
            _magGuard.Start();
        }
        else if (Magnifying)
        {
            // Area klik baru mengecil setelah ikon selesai mengecil, supaya ikon tidak terpotong.
            _magOff ??= new DispatcherTimer(TimeSpan.FromMilliseconds(420), DispatcherPriority.Background, (s, _) =>
            {
                ((DispatcherTimer)s!).Stop();
                Magnifying = false;
                PillChanged?.Invoke();
            });
            _magOff.Stop();
            _magOff.Start();
        }
    }
    private DispatcherTimer? _magOff, _magGuard;

    private void GuardMagnify()
    {
        if (!Magnifying) { _magGuard?.Stop(); return; }
        if (Shell.Cursor() is not { } c) return;
        var hr = HitRect;
        var tl = this.PointToScreen(hr.TopLeft);
        var br = this.PointToScreen(hr.BottomRight);
        // Bar tegak diputar, jadi sudut-sudutnya bisa tertukar: pakai yang terkecil dan terbesar.
        int x0 = Math.Min(tl.X, br.X), x1 = Math.Max(tl.X, br.X), y0 = Math.Min(tl.Y, br.Y), y1 = Math.Max(tl.Y, br.Y);
        if (c.X < x0 - 2 || c.X > x1 + 2 || c.Y < y0 - 2 || c.Y > y1 + 2) { MagnifyAt(null); _magGuard?.Stop(); }
    }
    public bool IsMoving => _loop;
}
