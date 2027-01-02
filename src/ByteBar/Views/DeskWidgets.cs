using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net.NetworkInformation;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Threading;
using ByteBar.Services;

namespace ByteBar.Views;

/// <summary>
/// Widget desktop: kartu hitam kecil yang duduk di desktop, di bawah jendela lain.
/// Bisa diseret ke mana saja, dibesar-kecilkan dengan Ctrl + roda tetikus, dan letaknya diingat.
/// Semua widget berbagi satu detak per detik, dan detak itu berhenti kalau tidak ada widget.
/// </summary>
public static class DeskWidgets
{
    public sealed record Kind(string Key, string Id, string En, string Glyph, double W, double H);

    public static readonly Kind[] Kinds =
    {
        new("jam", "Jam", "Clock", "clock", 260, 132),
        new("kalender", "Kalender", "Calendar", "calendar", 244, 236),
        new("cuaca", "Cuaca", "Weather", "cloud", 244, 128),
        new("sistem", "Sistem", "System", "cpu", 264, 0),
        new("jaringan", "Jaringan", "Network", "wifi", 264, 140),
        new("koneksi", "Koneksi", "Connections", "bluetooth", 264, 124),
        new("baterai", "Baterai", "Battery", "battery", 264, 118),
        new("penyimpanan", "Penyimpanan", "Storage", "drive", 264, 0),
        new("lagu", "Lagu", "Music", "music", 304, 112),
        new("volume", "Volume", "Volume", "volume", 264, 92),
        new("nyala", "Waktu nyala", "Uptime", "power", 228, 104),
        new("pintasan", "Pintasan", "Shortcuts", "apps", 264, 0),
        new("catatan", "Catatan", "Notes", "doc", 264, 0),
        new("pengingat", "Pengingat", "Reminders", "bell", 264, 0),
        new("fokus", "Fokus", "Focus", "timer", 264, 128),
        new("hitung", "Hitung mundur", "Countdown", "timer", 264, 184),
        new("stopwatch", "Stopwatch", "Stopwatch", "timer", 264, 150),
    };

    public static Kind? Find(string key) => Kinds.FirstOrDefault(k => k.Key == key);
    public static string Label(Kind k) => L.T(k.Id, k.En);

    private static ISystemSource? _src;
    private static readonly List<WidgetWindow> Open = new();
    private static DispatcherTimer? _tick;

    /// <summary>Widget minta sesuatu dari bar (misalnya membuka kalender atau Pusat cepat).</summary>
    public static event Action<string>? Request;
    internal static void Ask(string what) => Request?.Invoke(what);

    public static void Init(ISystemSource src)
    {
        _src = src;
        foreach (var spec in Settings.Current.Widgets.ToList()) Show(spec);
        src.MediaChanged += _ => Dispatcher.UIThread.Post(() => Redraw("lagu"));
        src.StatusChanged += _ => Dispatcher.UIThread.Post(() => { Redraw("baterai"); Redraw("volume"); });
        Weather.Changed += () => Dispatcher.UIThread.Post(() => Redraw("cuaca"));
        Bluetooth.Changed += () => Redraw("koneksi");
        FocusTimer.Changed += () => Dispatcher.UIThread.Post(() => Redraw("fokus"));
        Countdown.Changed += () => Dispatcher.UIThread.Post(() => Redraw("hitung"));
        Reminders.Changed += () => Dispatcher.UIThread.Post(() => { foreach (var w in Open) if (w.Spec.Kind == "pengingat") { w.Card.InvalidateMeasure(); w.Card.InvalidateVisual(); } });
        Notes.Changed += () => Dispatcher.UIThread.Post(() => { foreach (var w in Open) if (w.Spec.Kind == "catatan") { w.Card.InvalidateMeasure(); w.Card.InvalidateVisual(); } });
        src.StatusChanged += _ => Dispatcher.UIThread.Post(() => Redraw("koneksi"));
        Settings.Changed += () => Dispatcher.UIThread.Post(Sync);
    }

    public static bool Has(string key) => Settings.Current.Widgets.Any(w => w.Kind == key);

    public static void Toggle(string key)
    {
        if (Has(key)) { foreach (var w in Open.Where(w => w.Spec.Kind == key).ToList()) Remove(w); }
        else Add(key);
    }

    public static void Add(string key)
    {
        if (_src == null || Find(key) is not { } k) return;
        var spec = new WidgetSpec { Kind = key, Scale = 1 };
        var (x, y) = DefaultSpot(k, Settings.Current.Widgets.Count);
        spec.X = x; spec.Y = y;
        Settings.Current.Widgets.Add(spec);
        Settings.Save(false);
        Show(spec);
    }

    public static void Remove(WidgetWindow w)
    {
        Settings.Current.Widgets.Remove(w.Spec);
        Settings.Save(false);
        Open.Remove(w);
        w.Close();
        UpdateTick();
    }

    /// <summary>Susun semua widget rapi di sisi kanan layar utama, kolom demi kolom.</summary>
    public static void Tidy()
    {
        var first = Open.FirstOrDefault();
        var scr = first?.Screens.Primary;
        if (first == null || scr == null) return;
        var wa = scr.WorkingArea;
        double sc = scr.Scaling;
        int gap = (int)(8 * sc);
        int x = wa.Right - (int)(16 * sc), y = wa.Y + (int)(16 * sc), colW = 0;
        foreach (var w in Open)
        {
            int ww = (int)Math.Ceiling((w.Card.Width > 0 ? w.Card.Width : w.Card.DesiredSize.Width) * sc + WidgetWindow.Pad * 2 * sc);
            int wh = (int)Math.Ceiling(w.Card.DesiredSize.Height * sc + WidgetWindow.Pad * 2 * sc);
            if (y + wh > wa.Bottom && y > wa.Y + 20) { x -= colW + gap; y = wa.Y + (int)(16 * sc); colW = 0; }
            colW = Math.Max(colW, ww);
            w.Position = new PixelPoint(x - ww, y);
            w.Spec.X = x - ww; w.Spec.Y = y;
            y += wh - (int)(WidgetWindow.Pad * sc) + gap;
        }
        Settings.Save(false);
    }

    public static void CloseAll()
    {
        foreach (var w in Open.ToList()) w.Close();
        Open.Clear();
        _tick?.Stop();
    }

    /// <summary>Daftar di pengaturan berubah (misalnya setelah memulihkan cadangan atau memakai profil).</summary>
    private static void Sync()
    {
        if (_src == null) return;
        var want = Settings.Current.Widgets;
        foreach (var w in Open.Where(w => !want.Contains(w.Spec)).ToList()) { Open.Remove(w); w.Close(); }
        foreach (var s in want.Where(s => Open.All(w => w.Spec != s)).ToList()) Show(s);
        foreach (var w in Open) w.Card.InvalidateVisual();
        UpdateTick();
    }

    private static void Show(WidgetSpec spec)
    {
        if (_src == null || Find(spec.Kind) == null) return;
        var w = new WidgetWindow(_src, spec);
        Open.Add(w);
        w.Show();
        UpdateTick();
    }

    private static void Redraw(string key)
    {
        foreach (var w in Open) if (w.Spec.Kind == key) w.Card.InvalidateVisual();
    }

    private static void UpdateTick()
    {
        if (Open.Count == 0) { _tick?.Stop(); return; }
        _tick ??= new DispatcherTimer(TimeSpan.FromSeconds(1), DispatcherPriority.Background, (_, _) => Tick());
        if (!_tick.IsEnabled) _tick.Start();
    }

    private static void Tick()
    {
        bool net = Open.Any(w => w.Spec.Kind == "jaringan");
        bool sys = Open.Any(w => w.Spec.Kind == "sistem");
        if (net) NetMeter.Sample();
        if (sys) SysHistory.Sample();
        foreach (var w in Open) w.Card.Tick();
    }

    /// <summary>Letak awal: di sisi kanan layar utama, bertumpuk ke bawah.</summary>
    private static (int x, int y) DefaultSpot(Kind k, int index)
    {
        var app = Avalonia.Application.Current?.ApplicationLifetime as Avalonia.Controls.ApplicationLifetimes.IClassicDesktopStyleApplicationLifetime;
        var probe = app?.Windows.FirstOrDefault();
        var scr = probe?.Screens.Primary;
        if (scr == null) return (40 + index * 24, 60 + index * 24);
        var wa = scr.WorkingArea;
        double sc = scr.Scaling;
        int x = wa.Right - (int)((k.W + 24 + WidgetWindow.Pad * 2) * sc);
        int y = wa.Y + (int)((20 + (index % 6) * 36) * sc);
        return (x, y);
    }

    /// <summary>Widget bisa dipakai di layar ini: paling tidak sebagian kartunya terlihat.</summary>
    internal static bool Visible(Window w, int x, int y)
    {
        foreach (var s in w.Screens.All)
        {
            var b = s.Bounds;
            if (x + 60 > b.X && x < b.Right - 60 && y + 40 > b.Y && y < b.Bottom - 40) return true;
        }
        return false;
    }

    internal static ISystemSource? Src => _src;
}

/// <summary>Kecepatan unduh dan unggah dari hitungan byte kartu jaringan yang sedang aktif.</summary>
public static class NetMeter
{
    public static double Down { get; private set; }
    public static double Up { get; private set; }
    public static readonly Queue<(double down, double up)> History = new();
    private static long _rx = -1, _tx = -1;
    private static DateTime _at;

    public static void Sample()
    {
        long rx = 0, tx = 0;
        try
        {
            foreach (var n in NetworkInterface.GetAllNetworkInterfaces())
            {
                if (n.OperationalStatus != OperationalStatus.Up || n.NetworkInterfaceType is NetworkInterfaceType.Loopback or NetworkInterfaceType.Tunnel) continue;
                var st = n.GetIPStatistics();
                rx += st.BytesReceived;
                tx += st.BytesSent;
            }
        }
        catch { return; }
        var now = DateTime.UtcNow;
        if (_rx >= 0)
        {
            double dt = Math.Max(0.2, (now - _at).TotalSeconds);
            Down = Math.Max(0, (rx - _rx) / dt);
            Up = Math.Max(0, (tx - _tx) / dt);
            History.Enqueue((Down, Up));
            while (History.Count > 60) History.Dequeue();
        }
        _rx = rx; _tx = tx; _at = now;
    }

    /// <summary>Angka kecepatan yang mudah dibaca: 820 KB/d, 12,4 MB/d.</summary>
    public static string Rate(double bytesPerSec)
    {
        string per = L.T("/d", "/s");
        if (bytesPerSec < 1000) return Math.Round(bytesPerSec).ToString(L.Culture) + " B" + per;
        if (bytesPerSec < 1_000_000) return (bytesPerSec / 1000).ToString(bytesPerSec < 10_000 ? "0.0" : "0", L.Culture) + " KB" + per;
        return (bytesPerSec / 1_000_000).ToString(bytesPerSec < 10_000_000 ? "0.0" : "0", L.Culture) + " MB" + per;
    }
}

/// <summary>Riwayat prosesor dan memori untuk garis kecil di widget Sistem.</summary>
public static class SysHistory
{
    public static SysMeter.Reading Last { get; private set; }
    public static double Gpu { get; private set; } = double.NaN;
    public static readonly Queue<double> Cpu = new();

    public static void Sample()
    {
        Last = SysMeter.Latest();
        Gpu = GpuMeter.Read();
        Cpu.Enqueue(Last.Cpu);
        while (Cpu.Count > 60) Cpu.Dequeue();
    }
}

/// <summary>Jendela satu widget: tanpa bingkai, tidak tampil di taskbar, duduk di bawah jendela lain.</summary>
public sealed class WidgetWindow : Window
{
    public const double Pad = 12;
    public WidgetSpec Spec { get; }
    public WidgetCard Card { get; }
    private readonly ISystemSource _src;

    public WidgetWindow(ISystemSource src, WidgetSpec spec)
    {
        _src = src;
        Spec = spec;
        SystemDecorations = SystemDecorations.None;
        Background = Brushes.Transparent;
        TransparencyLevelHint = new[] { WindowTransparencyLevel.Transparent };
        Topmost = false;
        ShowInTaskbar = false;
        CanResize = false;
        ShowActivated = false;
        SizeToContent = SizeToContent.WidthAndHeight;
        WindowStartupLocation = WindowStartupLocation.Manual;
        Title = "Byte Bar widget";
        Card = new WidgetCard(src, this) { Margin = new Thickness(Pad) };
        Content = Card;
        Position = new PixelPoint(spec.X, spec.Y);
        Opened += (_, _) =>
        {
            if (!DeskWidgets.Visible(this, spec.X, spec.Y))
            {
                var wa = Screens.Primary?.WorkingArea ?? new PixelRect(0, 0, 1280, 720);
                spec.X = wa.Right - (int)((Card.Width + Pad * 2 + 24) * (Screens.Primary?.Scaling ?? 1));
                spec.Y = wa.Y + 24;
                Position = new PixelPoint(spec.X, spec.Y);
                Settings.Save(false);
            }
            Sink();
        };
        Activated += (_, _) => Sink();
    }

    /// <summary>Taruh di bawah semua jendela lain, dan jangan muncul di Alt+Tab.</summary>
    public void Sink()
    {
#if WINDOWS
        var h = TryGetPlatformHandle()?.Handle ?? IntPtr.Zero;
        if (h == IntPtr.Zero) return;
        long ex = Native.GetWindowLongPtr(h, Native.GWL_EXSTYLE).ToInt64();
        ex |= Native.WS_EX_TOOLWINDOW | Native.WS_EX_NOACTIVATE;
        ex &= ~Native.WS_EX_APPWINDOW;
        Native.SetWindowLongPtr(h, Native.GWL_EXSTYLE, new IntPtr(ex));
        Native.SetWindowPos(h, Native.HWND_BOTTOM, 0, 0, 0, 0, Native.SWP_NOMOVE | Native.SWP_NOSIZE | Native.SWP_NOACTIVATE);
#endif
    }

    public void SavePosition()
    {
        Spec.X = Position.X;
        Spec.Y = Position.Y;
        Settings.Save(false);
    }
}

/// <summary>Isi widget. Digambar sendiri supaya ringan dan tajam di semua skala.</summary>
public sealed class WidgetCard : Control
{
    private static readonly Typeface Bold = new("Inter", FontStyle.Normal, FontWeight.SemiBold);
    private static readonly Typeface Reg = new("Inter", FontStyle.Normal, FontWeight.Normal);
    private static readonly Typeface Light = new("Inter", FontStyle.Normal, FontWeight.Light);

    private readonly ISystemSource _src;
    private readonly WidgetWindow _win;
    private WidgetSpec Spec => _win.Spec;
    private DeskWidgets.Kind K => DeskWidgets.Find(Spec.Kind)!;
    private double S => Spec.Scale;

    // Tombol di dalam kartu (dalam ukuran dasar, sebelum skala).
    private readonly List<(Rect r, string action)> _hits = new();

    // Seret
    private PixelPoint? _pressScreen;
    private PixelPoint _pressWin;
    private bool _moved;
    private bool _volDrag;
    private string? _hover;

    public WidgetCard(ISystemSource src, WidgetWindow win)
    {
        _src = src;
        _win = win;
        ClipToBounds = false;
        Cursor = new Cursor(StandardCursorType.Arrow);
        ContextRequested += (_, e) => { ShowMenu(); e.Handled = true; };
    }

    private double BaseH => K.H > 0 ? K.H : Spec.Kind switch
    {
        "penyimpanan" => 52 + 40 * Math.Max(1, Drives().Count),
        "sistem" => GpuMeter.Available ? 191 : 156,
        "catatan" => 52 + 32 * Math.Min(6, Notes.All.Count) + 40,
        "pengingat" => 52 + 38 * Math.Max(1, Math.Min(4, UpcomingReminders().Count)) + 40,
        "pintasan" => 52 + 64 * Math.Max(1, (int)Math.Ceiling(Math.Min(8, Settings.Current.Pinned.Count) / 4.0)),
        _ => 120,
    };

    protected override Size MeasureOverride(Size availableSize) => new(K.W * S, BaseH * S);

    public void Tick()
    {
        // Yang tidak berubah tiap detik tidak digambar ulang tiap detik.
        switch (Spec.Kind)
        {
            case "kalender": if (DateTime.Now.Second == 0) InvalidateVisual(); break;
            case "sistem": InvalidateMeasure(); InvalidateVisual(); break;
            case "koneksi": if (DateTime.Now.Second % 5 == 0) InvalidateVisual(); break;
            case "penyimpanan": if (DateTime.Now.Second % 20 == 0) { InvalidateMeasure(); InvalidateVisual(); } break;
            case "pengingat": if (DateTime.Now.Second == 0) { InvalidateMeasure(); InvalidateVisual(); } break;
            case "stopwatch": FastTick(StopClock.Running); InvalidateVisual(); break;
            case "catatan": case "pintasan": case "cuaca": case "baterai": case "volume": break;
            case "nyala": if (DateTime.Now.Second == 0) InvalidateVisual(); break;
            default: InvalidateVisual(); break;
        }
    }

    // ---------------- Gambar ----------------

    public override void Render(DrawingContext ctx)
    {
        _hits.Clear();
        double w = K.W, h = BaseH;
        using var _ = ctx.PushTransform(Matrix.CreateScale(S, S));
        var card = new RoundedRect(new Rect(0, 0, w, h), Settings.Current.Corner(20));
        byte a = (byte)Math.Round(0xF2 * Math.Clamp(Settings.Current.BarOpacity / 100.0, 0.55, 1));
        var tint = Tone.Surface;
        ctx.DrawRectangle(new SolidColorBrush(Color.FromArgb(a, tint.R, tint.G, tint.B)), null, card,
            new BoxShadows(new BoxShadow { OffsetY = 6, Blur = 18, Spread = -4, Color = Color.FromArgb(120, 0, 0, 0) }));
        ctx.DrawRectangle(null, new Pen(new SolidColorBrush(Tone.Hair(0.12)), 1), card.Deflate(0.5, 0.5));
        using (ctx.PushClip(card))
        {
            switch (Spec.Kind)
            {
                case "jam": DrawClock(ctx, w, h); break;
                case "kalender": DrawCalendar(ctx, w, h); break;
                case "cuaca": DrawWeather(ctx, w, h); break;
                case "sistem": DrawSystem(ctx, w, h); break;
                case "jaringan": DrawNetwork(ctx, w, h); break;
                case "baterai": DrawBattery(ctx, w, h); break;
                case "koneksi": DrawConnections(ctx, w, h); break;
                case "penyimpanan": DrawStorage(ctx, w, h); break;
                case "lagu": DrawMusic(ctx, w, h); break;
                case "volume": DrawVolume(ctx, w, h); break;
                case "nyala": DrawUptime(ctx, w, h); break;
                case "pintasan": DrawShortcuts(ctx, w, h); break;
                case "catatan": DrawNotes(ctx, w, h); break;
                case "pengingat": DrawReminders(ctx, w, h); break;
                case "fokus": DrawFocus(ctx, w, h); break;
                case "hitung": DrawCountdown(ctx, w, h); break;
                case "stopwatch": DrawStopwatch(ctx, w, h); break;
            }
        }
    }

    private static FormattedText Ft(string s, double size, Typeface tf, Color c) =>
        new(s, L.Culture, FlowDirection.LeftToRight, tf, size, new SolidColorBrush(c));

    private static void Txt(DrawingContext ctx, string s, double size, Typeface tf, Color c, double x, double y, double maxW = 0, bool right = false)
    {
        var f = Ft(s, size, tf, c);
        if (maxW > 0) { f.MaxTextWidth = maxW; f.MaxLineCount = 1; f.Trimming = TextTrimming.CharacterEllipsis; }
        ctx.DrawText(f, new Point(right ? x - Math.Min(f.Width, maxW > 0 ? maxW : f.Width) : x, y));
    }

    private static void Label(DrawingContext ctx, string glyph, string text, double x, double y)
    {
        Glyphs.Draw(ctx, glyph, new Rect(x, y, 14, 14), Tone.Ash, 1.6);
        Txt(ctx, text, 11.5, Bold, Tone.Ash, x + 20, y - 0.5);
    }

    private static void Bar(DrawingContext ctx, Rect r, double pct, Color fill)
    {
        var track = new RoundedRect(r, r.Height / 2);
        ctx.DrawRectangle(new SolidColorBrush(Tone.Hair(0.09)), null, track);
        double fw = Math.Max(r.Height, r.Width * Math.Clamp(pct / 100, 0, 1));
        if (pct > 0.5) ctx.DrawRectangle(new SolidColorBrush(fill), null, new RoundedRect(new Rect(r.X, r.Y, fw, r.Height), r.Height / 2));
    }

    /// <summary>Garis riwayat kecil dengan isian lembut di bawahnya.</summary>
    private static void Spark(DrawingContext ctx, Rect r, IReadOnlyList<double> values, double max, Color c)
    {
        if (values.Count < 2 || max <= 0) return;
        var g = new StreamGeometry();
        var fill = new StreamGeometry();
        int n = values.Count;
        Point P(int i) => new(r.X + r.Width * i / 59.0 + r.Width * (60 - n) / 59.0, r.Bottom - r.Height * Math.Clamp(values[i] / max, 0, 1));
        using (var gc = g.Open())
        {
            gc.BeginFigure(P(0), false);
            for (int i = 1; i < n; i++) gc.LineTo(P(i));
            gc.EndFigure(false);
        }
        using (var fc = fill.Open())
        {
            fc.BeginFigure(new Point(P(0).X, r.Bottom), true);
            for (int i = 0; i < n; i++) fc.LineTo(P(i));
            fc.LineTo(new Point(P(n - 1).X, r.Bottom));
            fc.EndFigure(true);
        }
        var grad = new LinearGradientBrush
        {
            StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative), EndPoint = new RelativePoint(0, 1, RelativeUnit.Relative),
            GradientStops = { new GradientStop(Tone.WithAlpha(c, 0.28), 0), new GradientStop(Tone.WithAlpha(c, 0), 1) },
        };
        ctx.DrawGeometry(grad, null, fill);
        ctx.DrawGeometry(null, new Pen(new SolidColorBrush(c), 1.5) { LineJoin = PenLineJoin.Round }, g);
    }

    private void DrawClock(DrawingContext ctx, double w, double h)
    {
        var now = DateTime.Now;
        var c = Settings.Current;
        string hm = c.Clock12 ? now.ToString("h:mm", CultureInfo.InvariantCulture) : now.ToString("HH.mm", L.Culture);
        var big = Ft(hm, 52, Light, Tone.Bone);
        ctx.DrawText(big, new Point(20, 14));
        string sec = now.ToString("ss", L.Culture) + (c.Clock12 ? " " + now.ToString("tt", CultureInfo.InvariantCulture) : "");
        Txt(ctx, sec, 15, Bold, Tone.Accent, 24 + big.Width, 24);
        Txt(ctx, now.ToString("dddd, d MMMM yyyy", L.Culture), 13, Bold, Tone.Bone, 20, 80, w - 40);
        string extra = Holidays.On(now.Date) is { } hol ? hol
            : L.English ? $"Week {DatePhrase.Week(now)}" : $"{Commands.Weton(now)}, minggu ke-{DatePhrase.Week(now)}";
        var next = Reminders.All.FirstOrDefault(r => r.When.ToLocalTime() > now && r.When.ToLocalTime().Date == now.Date);
        if (next != null) extra = L.T("Pengingat ", "Reminder ") + next.When.ToLocalTime().ToString(c.Clock12 ? "h:mm tt" : "HH.mm", L.Culture) + ": " + next.Text;
        Txt(ctx, extra, 11.5, Reg, Holidays.On(now.Date) != null ? Tone.Danger : Tone.Ash, 20, 101, w - 40);
        _hits.Add((new Rect(0, 0, w, h), "calendar"));
    }

    private void DrawCalendar(DrawingContext ctx, double w, double h)
    {
        var today = DateTime.Today;
        var first = new DateTime(today.Year, today.Month, 1);
        Txt(ctx, first.ToString("MMMM yyyy", L.Culture), 14, Bold, Tone.Bone, 18, 14);
        bool mon = Settings.Current.WeekStartsMonday;
        var names = Enumerable.Range(0, 7).Select(i => L.Culture.DateTimeFormat.AbbreviatedDayNames[(i + (mon ? 1 : 0)) % 7]).ToArray();
        double cw = (w - 28) / 7, top = 44;
        for (int i = 0; i < 7; i++)
        {
            bool sun = (i + (mon ? 1 : 0)) % 7 == 0;
            var f = Ft(names[i][..Math.Min(3, names[i].Length)], 10.5, Bold, sun ? Tone.Danger : Tone.Ash);
            ctx.DrawText(f, new Point(14 + cw * i + (cw - f.Width) / 2, top));
        }
        int offset = ((int)first.DayOfWeek - (mon ? 1 : 0) + 7) % 7;
        int days = DateTime.DaysInMonth(today.Year, today.Month);
        double rh = 28;
        for (int d = 1; d <= days; d++)
        {
            int cell = offset + d - 1;
            int col = cell % 7, row = cell / 7;
            var date = first.AddDays(d - 1);
            double cx = 14 + cw * col + cw / 2, cy = top + 30 + row * rh;
            bool isToday = date == today;
            if (isToday) ctx.DrawEllipse(new SolidColorBrush(Tone.Accent), null, new Point(cx, cy), 12, 12);
            bool red = date.DayOfWeek == DayOfWeek.Sunday || Holidays.On(date) != null;
            var f = Ft(d.ToString(L.Culture), 12, isToday ? Bold : Reg, isToday ? Tone.OnAccent : red ? Tone.Danger : Tone.Bone);
            ctx.DrawText(f, new Point(cx - f.Width / 2, cy - f.Height / 2));
        }
        _hits.Add((new Rect(0, 0, w, h), "calendar"));
    }

    private void DrawWeather(DrawingContext ctx, double w, double h)
    {
        var now = Weather.Current;
        if (now == null)
        {
            Label(ctx, "cloud", L.T("Cuaca", "Weather"), 18, 16);
            Txt(ctx, Weather.On ? L.T("Cuaca belum tersedia", "No weather yet") : L.T("Cuaca dimatikan di Pengaturan", "Weather is off in Settings"), 13, Bold, Tone.Bone, 18, 48, w - 36);
            Txt(ctx, Weather.Note.Length > 0 ? Weather.Note : L.T("Nanti muncul sendiri begitu tersambung.", "It shows up once connected."), 11.5, Reg, Tone.Ash, 18, 70, w - 36);
            return;
        }
        WeatherIcon.Draw(ctx, new Rect(18, 18, 52, 52), Weather.KindOf(now.Code), now.IsDay);
        Txt(ctx, Weather.Deg(now.Temp), 40, Light, Tone.Bone, 82, 16);
        Txt(ctx, Weather.Label(now.Code), 13, Bold, Tone.Bone, 18, 80, w - 36);
        var today = now.Days.FirstOrDefault();
        string sub = now.Place + (today != null ? $"  {Weather.Deg(today.Max)} / {Weather.Deg(today.Min)}" : "");
        Txt(ctx, sub, 11.5, Reg, Tone.Ash, 18, 100, w - 36);
        _hits.Add((new Rect(0, 0, w, h), "calendar"));
    }

    private void DrawSystem(DrawingContext ctx, double w, double h)
    {
        if (SysHistory.Cpu.Count == 0) SysHistory.Sample();
        var r = SysHistory.Last;
        Label(ctx, "cpu", L.T("Sistem", "System"), 18, 14);
        Spark(ctx, new Rect(w - 118, 12, 100, 22), SysHistory.Cpu.ToList(), 100, Tone.Accent);
        double diskUsed = r.DiskTotalGb > 0 ? (1 - r.DiskFreeGb / r.DiskTotalGb) * 100 : 0;
        var rows = new (string name, double pct, string sub)[]
        {
            (L.T("Prosesor", "CPU"), r.Cpu, ""),
            (L.T("Memori", "Memory"), r.Ram, r.RamTotalGb > 0 ? $"{r.RamUsedGb.ToString("0.0", L.Culture)} / {r.RamTotalGb.ToString("0", L.Culture)} GB" : ""),
            (L.T("Disk ", "Disk ") + r.Drive, diskUsed, r.DiskTotalGb > 0 ? L.T($"sisa {r.DiskFreeGb.ToString("0", L.Culture)} GB", $"{r.DiskFreeGb.ToString("0", L.Culture)} GB free") : ""),
        };
        double gpu = SysHistory.Gpu;
        if (GpuMeter.Available)
            rows = rows.Take(2).Append(("GPU", double.IsNaN(gpu) ? 0 : gpu, double.IsNaN(gpu) ? L.T("membaca…", "reading…") : "")).Append(rows[2]).ToArray();
        double y = 46;
        foreach (var (name, pct, sub) in rows)
        {
            Txt(ctx, name, 12, Bold, Tone.Bone, 18, y);
            Txt(ctx, sub.Length > 0 ? sub + "   " + Math.Round(pct) + "%" : Math.Round(pct) + "%", 11.5, Reg, Tone.Ash, w - 18, y + 0.5, 150, right: true);
            var fill = pct > 90 ? Tone.Danger : pct > 75 ? Color.Parse("#F5C84B") : Tone.Accent;
            Bar(ctx, new Rect(18, y + 20, w - 36, 5), pct, fill);
            y += 35;
        }
        _hits.Add((new Rect(0, 0, w, h), "taskmgr"));
    }

    private void DrawNetwork(DrawingContext ctx, double w, double h)
    {
        var st = _src.Status;
        string name = st.Net switch
        {
            NetKind.Wifi => "Wi-Fi" + (_wifi is { Length: > 0 } ? " " + _wifi : ""),
            NetKind.Ethernet => "Ethernet",
            _ => L.T("Tidak tersambung", "Not connected"),
        };
        if (st.Net == NetKind.Wifi && _wifiAt < DateTime.UtcNow.AddSeconds(-30)) LoadWifi();
        Label(ctx, st.Net == NetKind.Ethernet ? "ethernet" : "wifi", name, 18, 14);
        if (st.Net != NetKind.None && !st.Internet) Txt(ctx, L.T("tanpa internet", "no internet"), 11, Bold, Tone.Danger, w - 18, 14, 110, right: true);
        var hist = NetMeter.History.ToList();
        double max = Math.Max(64 * 1024, hist.Count > 0 ? hist.Max(x => Math.Max(x.down, x.up)) : 0) * 1.15;
        Spark(ctx, new Rect(18, 62, w - 36, 44), hist.Select(x => x.up).ToList(), max, Tone.Ash);
        Spark(ctx, new Rect(18, 62, w - 36, 44), hist.Select(x => x.down).ToList(), max, Tone.Accent);
        Glyphs.Draw(ctx, "download", new Rect(18, 38, 14, 14), Tone.Accent, 1.8);
        Txt(ctx, NetMeter.Rate(NetMeter.Down), 14, Bold, Tone.Bone, 36, 35);
        Glyphs.Draw(ctx, "chevron-up", new Rect(w / 2 + 6, 38, 14, 14), Tone.Ash, 2);
        Txt(ctx, NetMeter.Rate(NetMeter.Up), 14, Bold, Tone.Bone, w / 2 + 24, 35);
        Txt(ctx, L.T("Unduh dan unggah, 1 menit terakhir", "Download and upload, last minute"), 10.5, Reg, Tone.Ash, 18, h - 24, w - 36);
        _hits.Add((new Rect(0, 0, w, h), "quick"));
    }

    private string? _wifi;
    private DateTime _wifiAt;
    private async void LoadWifi()
    {
        _wifiAt = DateTime.UtcNow;
        try { _wifi = await _src.WifiNameAsync(); InvalidateVisual(); } catch { }
    }

    private void DrawConnections(DrawingContext ctx, double w, double h)
    {
        Bluetooth.Start();
        var st = _src.Status;
        if (st.Net == NetKind.Wifi && _wifiAt < DateTime.UtcNow.AddSeconds(-30)) LoadWifi();
        // Baris 1: jaringan
        var net = new Rect(14, 14, w - 28, 44);
        ctx.DrawRectangle(new SolidColorBrush(Tone.Hair(_hover == "netset" ? 0.09 : 0.05)), null, new RoundedRect(net, 12));
        Glyphs.Draw(ctx, st.Net == NetKind.Ethernet ? "ethernet" : "wifi", new Rect(net.X + 12, net.Y + 12, 20, 20), st.Net == NetKind.None ? Tone.Ash : Tone.Accent, 1.7);
        string name = st.Net switch
        {
            NetKind.Wifi => _wifi is { Length: > 0 } ? _wifi : "Wi-Fi",
            NetKind.Ethernet => "Ethernet",
            _ => L.T("Tidak tersambung", "Not connected"),
        };
        Txt(ctx, name, 12.5, Bold, Tone.Bone, net.X + 42, net.Y + 6, net.Width - 54);
        string sub = st.Net == NetKind.None ? L.T("Klik untuk memilih jaringan", "Click to pick a network") : st.Internet ? L.T("Tersambung ke internet", "Connected to the internet") : L.T("Tanpa internet", "No internet");
        Txt(ctx, sub, 11, Reg, st.Net != NetKind.None && !st.Internet ? Tone.Danger : Tone.Ash, net.X + 42, net.Y + 24, net.Width - 54);
        _hits.Add((net, "netset"));
        // Baris 2: Bluetooth, dengan sakelar kalau radionya terbaca.
        var bt = new Rect(14, 64, w - 28, 44);
        ctx.DrawRectangle(new SolidColorBrush(Tone.Hair(_hover == "bt" ? 0.09 : 0.05)), null, new RoundedRect(bt, 12));
        bool on = Bluetooth.Current == Bluetooth.State.On;
        Glyphs.Draw(ctx, "bluetooth", new Rect(bt.X + 12, bt.Y + 12, 20, 20), on ? Tone.Accent : Tone.Ash, 1.7);
        Txt(ctx, "Bluetooth", 12.5, Bold, Tone.Bone, bt.X + 42, bt.Y + 6, bt.Width - 100);
        Txt(ctx, Bluetooth.Text, 11, Reg, Tone.Ash, bt.X + 42, bt.Y + 24, bt.Width - 100);
        if (Bluetooth.Available)
        {
            var sw = new Rect(bt.Right - 50, bt.Y + 13, 38, 20);
            ctx.DrawRectangle(new SolidColorBrush(on ? Tone.Accent : Tone.Hair(0.18)), null, new RoundedRect(sw, 10));
            ctx.DrawEllipse(new SolidColorBrush(on ? Tone.OnAccent : Tone.Bone), null, new Point(on ? sw.Right - 10 : sw.X + 10, sw.Center.Y), 7, 7);
        }
        _hits.Add((bt, "bt"));
    }

    private void DrawBattery(DrawingContext ctx, double w, double h)
    {
        var st = _src.Status;
        var center = new Point(54, h / 2);
        double rad = 32;
        ctx.DrawEllipse(null, new Pen(new SolidColorBrush(Tone.Hair(0.1)), 6), center, rad, rad);
        if (!st.HasBattery)
        {
            Glyphs.Draw(ctx, "bolt", new Rect(center.X - 14, center.Y - 14, 28, 28), Tone.Bone, 1.8);
            Txt(ctx, L.T("Tanpa baterai", "No battery"), 13, Bold, Tone.Bone, 100, h / 2 - 18, w - 112);
            Txt(ctx, L.T("Memakai listrik langsung", "Running on AC power"), 11.5, Reg, Tone.Ash, 100, h / 2 + 2, w - 112);
            return;
        }
        double p = Math.Clamp(st.Battery / 100.0, 0, 1);
        var col = st.Charging ? Tone.Mint : st.Battery <= 20 ? Tone.Danger : Tone.Accent;
        var g = new StreamGeometry();
        using (var gc = g.Open())
        {
            double a0 = -Math.PI / 2, a1 = a0 + Math.PI * 2 * Math.Min(p, 0.9999);
            gc.BeginFigure(new Point(center.X + rad * Math.Cos(a0), center.Y + rad * Math.Sin(a0)), false);
            gc.ArcTo(new Point(center.X + rad * Math.Cos(a1), center.Y + rad * Math.Sin(a1)), new Size(rad, rad), 0, p > 0.5, SweepDirection.Clockwise);
            gc.EndFigure(false);
        }
        ctx.DrawGeometry(null, new Pen(new SolidColorBrush(col), 6) { LineCap = PenLineCap.Round }, g);
        var t = Ft(st.Battery + "%", 16, Bold, Tone.Bone);
        ctx.DrawText(t, new Point(center.X - t.Width / 2, center.Y - t.Height / 2));
        string state = st.Charging ? (st.Battery >= 100 ? L.T("Penuh", "Full") : L.T("Sedang diisi", "Charging")) : L.T("Memakai baterai", "On battery");
        Txt(ctx, state, 13, Bold, Tone.Bone, 100, h / 2 - 18, w - 112);
        string left = st.BatteryMinutes > 0 && !st.Charging ? L.T("sisa sekitar ", "about ") + Commands.Span(TimeSpan.FromMinutes(st.BatteryMinutes)) + L.T("", " left")
            : st.Battery <= 20 && !st.Charging ? L.T("Sebaiknya dicas", "Plug in soon") : L.T("Baterai", "Battery");
        Txt(ctx, left, 11.5, Reg, Tone.Ash, 100, h / 2 + 2, w - 112);
        _hits.Add((new Rect(0, 0, w, h), "battery"));
    }

    private static List<DriveInfo> Drives()
    {
        try
        {
            return DriveInfo.GetDrives()
                .Where(d => d.IsReady && d.DriveType is DriveType.Fixed or DriveType.Removable && d.TotalSize > 2L * 1024 * 1024 * 1024)
                .GroupBy(d => d.TotalSize).Select(g => g.First())
                .Take(4).ToList();
        }
        catch { return new List<DriveInfo>(); }
    }

    private void DrawStorage(DrawingContext ctx, double w, double h)
    {
        Label(ctx, "drive", L.T("Penyimpanan", "Storage"), 18, 14);
        double y = 44;
        var list = Drives();
        if (list.Count == 0) { Txt(ctx, L.T("Tidak ada disk yang terbaca", "No drives found"), 12, Reg, Tone.Ash, 18, y); return; }
        foreach (var d in list)
        {
            double total = d.TotalSize / 1073741824.0, free = d.AvailableFreeSpace / 1073741824.0;
            double pct = total > 0 ? (1 - free / total) * 100 : 0;
            string name = OperatingSystem.IsWindows() ? d.Name.TrimEnd('\\') + (d.VolumeLabel is { Length: > 0 } vl ? " " + vl : "") : d.Name;
            Txt(ctx, name, 12, Bold, Tone.Bone, 18, y, w - 150);
            Txt(ctx, L.T($"sisa {free.ToString("0", L.Culture)} dari {total.ToString("0", L.Culture)} GB", $"{free.ToString("0", L.Culture)} of {total.ToString("0", L.Culture)} GB free"), 11, Reg, Tone.Ash, w - 18, y + 0.5, 140, right: true);
            Bar(ctx, new Rect(18, y + 20, w - 36, 5), pct, pct > 90 ? Tone.Danger : Tone.Accent);
            y += 40;
        }
        _hits.Add((new Rect(0, 0, w, h), "explorer"));
    }

    private void DrawMusic(DrawingContext ctx, double w, double h)
    {
        var m = _src.Media;
        var art = new Rect(16, 16, h - 32, h - 32);
        var artR = new RoundedRect(art, 12);
        if (m?.Art is Bitmap bmp)
        {
            using (ctx.PushClip(artR))
            using (ctx.PushRenderOptions(new RenderOptions { BitmapInterpolationMode = BitmapInterpolationMode.HighQuality }))
                ctx.DrawImage(bmp, art);
        }
        else
        {
            ctx.DrawRectangle(new SolidColorBrush(Tone.Graphite), null, artR);
            Glyphs.Draw(ctx, "music", art.Deflate(art.Width * 0.3), Tone.Ash, 1.8);
        }
        double x = art.Right + 14, tw = w - x - 16;
        if (m == null)
        {
            Txt(ctx, L.T("Tidak ada yang diputar", "Nothing playing"), 13, Bold, Tone.Bone, x, 24, tw);
            Txt(ctx, L.T("Putar lagu di Spotify atau pemutar lain", "Play something in Spotify or another player"), 11.5, Reg, Tone.Ash, x, 44, tw);
            return;
        }
        Txt(ctx, m.Title, 13.5, Bold, Tone.Bone, x, 18, tw);
        Txt(ctx, m.Artist.Length > 0 ? m.Artist : L.T("Sedang diputar", "Now playing"), 11.5, Reg, Tone.Ash, x, 38, tw);
        double by = h - 36, bs = 30;
        var buttons = new (string glyph, string act, bool on)[] { ("prev", "media:prev", m.CanPrev), (m.Playing ? "pause" : "play", "media:play", true), ("next", "media:next", m.CanNext) };
        for (int i = 0; i < buttons.Length; i++)
        {
            var (glyph, act, on) = buttons[i];
            var r = new Rect(x - 6 + i * (bs + 6), by, bs, bs);
            bool mid = i == 1;
            if (mid) ctx.DrawEllipse(new SolidColorBrush(Tone.Bone), null, r.Center, bs / 2, bs / 2);
            else if (_hover == act) ctx.DrawEllipse(new SolidColorBrush(Tone.Hair(0.1)), null, r.Center, bs / 2, bs / 2);
            Glyphs.Draw(ctx, glyph, r.Deflate(8), mid ? Colors.Black : on ? Tone.Bone : Tone.Hair(0.3), 1.8);
            if (on) _hits.Add((r, act));
        }
        if (m.Playing)
        {
            // Tiga batang kecil yang naik turun: tanda lagu sedang berjalan.
            double t = DateTime.UtcNow.TimeOfDay.TotalSeconds;
            for (int i = 0; i < 3; i++)
            {
                double ph = t * (5.1 + i * 1.7) + i * 1.9;
                double bh = 3 + 8 * (0.5 + 0.5 * Math.Sin(ph));
                ctx.DrawRectangle(new SolidColorBrush(Tone.Accent), null, new RoundedRect(new Rect(w - 30 + i * 5, by + bs / 2 + 6 - bh, 3, bh), 1.5));
            }
        }
    }

    private void DrawVolume(DrawingContext ctx, double w, double h)
    {
        var st = _src.Status;
        double v = Math.Clamp(st.Volume, 0, 1);
        var mute = new Rect(14, h / 2 - 17, 34, 34);
        if (_hover == "mute") ctx.DrawEllipse(new SolidColorBrush(Tone.Hair(0.1)), null, mute.Center, 17, 17);
        Glyphs.Draw(ctx, "volume", mute.Deflate(7), st.Muted ? Tone.Danger : Tone.Bone, 1.8);
        _hits.Add((mute, "mute"));
        Txt(ctx, L.T("Volume", "Volume"), 11.5, Bold, Tone.Ash, 58, 18);
        Txt(ctx, st.Muted ? L.T("Bisu", "Muted") : Math.Round(v * 100) + "%", 12, Bold, st.Muted ? Tone.Danger : Tone.Bone, w - 18, 17.5, 80, right: true);
        var track = new Rect(58, h / 2 + 8, w - 76, 6);
        Bar(ctx, track, st.Muted ? 0 : v * 100, Tone.Accent);
        if (!st.Muted) ctx.DrawEllipse(new SolidColorBrush(Tone.Bone), null, new Point(track.X + track.Width * v, track.Center.Y), 7, 7);
        _hits.Add((track.Inflate(new Thickness(4, 12)), "vol"));
    }

    private void DrawUptime(DrawingContext ctx, double w, double h)
    {
        var up = TimeSpan.FromMilliseconds(Environment.TickCount64);
        Label(ctx, "power", L.T("Komputer menyala", "Computer on for"), 18, 16);
        string big = up.TotalDays >= 1 ? L.T($"{(int)up.TotalDays} hari {up.Hours} jam", $"{(int)up.TotalDays} d {up.Hours} h") : L.T($"{up.Hours} jam {up.Minutes} menit", $"{up.Hours} h {up.Minutes} min");
        Txt(ctx, big, 20, Bold, Tone.Bone, 18, 40, w - 36);
        var since = DateTime.Now - up;
        Txt(ctx, L.T("sejak ", "since ") + since.ToString(since.Date == DateTime.Today ? (Settings.Current.Clock12 ? "h:mm tt" : "HH.mm") : "ddd d MMM, HH.mm", L.Culture), 11.5, Reg, Tone.Ash, 18, 72, w - 36);
    }

    private readonly Dictionary<string, Bitmap?> _icons = new();
    private void DrawShortcuts(DrawingContext ctx, double w, double h)
    {
        Label(ctx, "apps", L.T("Pintasan", "Shortcuts"), 18, 14);
        var pins = Settings.Current.Pinned.Take(8).ToList();
        if (pins.Count == 0) { Txt(ctx, L.T("Sematkan aplikasi ke bar dulu", "Pin apps to the bar first"), 12, Reg, Tone.Ash, 18, 46, w - 36); return; }
        double cw = (w - 20) / 4;
        for (int i = 0; i < pins.Count; i++)
        {
            var p = pins[i];
            var cell = new Rect(10 + cw * (i % 4), 40 + 64 * (i / 4), cw, 60);
            string act = "pin:" + i;
            if (_hover == act) ctx.DrawRectangle(new SolidColorBrush(Tone.Hair(0.07)), null, new RoundedRect(cell.Deflate(2), 12));
            if (!_icons.TryGetValue(p.Path, out var bmp)) { bmp = _src.GetIcon(p.Path); _icons[p.Path] = bmp; }
            var ir = new Rect(cell.Center.X - 16, cell.Y + 6, 32, 32);
            if (bmp != null)
                using (ctx.PushRenderOptions(new RenderOptions { BitmapInterpolationMode = BitmapInterpolationMode.HighQuality }))
                    ctx.DrawImage(bmp, ir);
            else Glyphs.Draw(ctx, "apps", ir.Deflate(4), Tone.Bone, 1.6);
            var f = Ft(p.Name, 10.5, Reg, Tone.Bone);
            f.MaxTextWidth = cell.Width - 6; f.MaxLineCount = 1; f.Trimming = TextTrimming.CharacterEllipsis;
            ctx.DrawText(f, new Point(cell.X + 3 + Math.Max(0, (cell.Width - 6 - f.Width) / 2), cell.Y + 42));
            _hits.Add((cell, act));
        }
    }

    private void DrawNotes(DrawingContext ctx, double w, double h)
    {
        Label(ctx, "doc", L.T("Catatan", "Notes"), 18, 14);
        var list = Notes.All.Take(6).ToList();
        if (Notes.All.Count > 6) Txt(ctx, L.T($"+{Notes.All.Count - 6} lagi", $"+{Notes.All.Count - 6} more"), 11, Reg, Tone.Ash, w - 18, 14, 80, right: true);
        double y = 44;
        for (int i = 0; i < list.Count; i++)
        {
            var n = list[i];
            var box = new Rect(16, y + 4, 18, 18);
            string act = "done:" + i;
            ctx.DrawEllipse(_hover == act ? new SolidColorBrush(Tone.WithAlpha(Tone.Accent, 0.35)) : null, new Pen(new SolidColorBrush(_hover == act ? Tone.Accent : Tone.Hair(0.35)), 1.5), box.Center, 8, 8);
            if (_hover == act) Glyphs.Draw(ctx, "check", box.Deflate(3), Tone.Bone, 2);
            Txt(ctx, n.Text, 12.5, Reg, Tone.Bone, 42, y + 4, w - 58);
            _hits.Add((new Rect(10, y, 30, 28), act));
            y += 32;
        }
        if (list.Count == 0) { Txt(ctx, L.T("Belum ada catatan", "No notes yet"), 12, Reg, Tone.Ash, 18, y + 2); y += 32; }
        var add = new Rect(12, h - 42, w - 24, 30);
        ctx.DrawRectangle(new SolidColorBrush(Tone.Hair(_hover == "note" ? 0.1 : 0.05)), null, new RoundedRect(add, 10));
        Glyphs.Draw(ctx, "plus", new Rect(add.X + 10, add.Y + 8, 14, 14), Tone.Accent, 2);
        Txt(ctx, L.T("Tulis catatan", "Write a note"), 12, Bold, Tone.Bone, add.X + 32, add.Y + 7);
        _hits.Add((add, "note"));
    }

    // ---------------- Waktu: pengingat, fokus, hitung mundur, stopwatch ----------------

    private static List<Reminder> UpcomingReminders() =>
        Reminders.All.Where(r => r.When > DateTime.UtcNow.AddMinutes(-1)).Take(4).ToList();

    /// <summary>Tombol kapsul kecil di dalam kartu. Primary = isi aksen.</summary>
    private void Pill(DrawingContext ctx, Rect r, string text, string act, bool primary = false, bool on = true)
    {
        var fill = primary ? Tone.Accent : Tone.Hair(_hover == act ? 0.14 : 0.08);
        if (!on) fill = Tone.Hair(0.04);
        ctx.DrawRectangle(new SolidColorBrush(fill), null, new RoundedRect(r, r.Height / 2));
        var f = Ft(text, 12, Bold, primary ? Tone.OnAccent : on ? Tone.Bone : Tone.Hair(0.3));
        ctx.DrawText(f, new Point(r.X + (r.Width - f.Width) / 2, r.Y + (r.Height - f.Height) / 2));
        if (on) _hits.Add((r, act));
    }

    private static void Ring(DrawingContext ctx, Point c, double rad, double p, Color col, double thick = 5)
    {
        ctx.DrawEllipse(null, new Pen(new SolidColorBrush(Tone.Hair(0.1)), thick), c, rad, rad);
        p = Math.Clamp(p, 0, 1);
        if (p < 0.002) return;
        var g = new StreamGeometry();
        using (var gc = g.Open())
        {
            double a0 = -Math.PI / 2, a1 = a0 + Math.PI * 2 * Math.Min(p, 0.9999);
            gc.BeginFigure(new Point(c.X + rad * Math.Cos(a0), c.Y + rad * Math.Sin(a0)), false);
            gc.ArcTo(new Point(c.X + rad * Math.Cos(a1), c.Y + rad * Math.Sin(a1)), new Size(rad, rad), 0, p > 0.5, SweepDirection.Clockwise);
            gc.EndFigure(false);
        }
        ctx.DrawGeometry(null, new Pen(new SolidColorBrush(col), thick) { LineCap = PenLineCap.Round }, g);
    }

    private void DrawReminders(DrawingContext ctx, double w, double h)
    {
        Label(ctx, "bell", L.T("Pengingat", "Reminders"), 18, 14);
        var list = UpcomingReminders();
        double y = 44;
        var now = DateTime.Now;
        if (list.Count == 0) { Txt(ctx, L.T("Belum ada pengingat", "No reminders yet"), 12, Reg, Tone.Ash, 18, y + 6); }
        foreach (var r in list)
        {
            var local = r.When.ToLocalTime();
            Txt(ctx, r.Text.Length > 0 ? r.Text : L.T("Pengingat", "Reminder"), 12.5, Bold, Tone.Bone, 18, y, w - 36);
            string when = Reminders.WhenText(local, now) + (r.Repeat.Length > 0 ? L.T(", berulang", ", repeats") : "");
            Txt(ctx, when, 11, Reg, local - now < TimeSpan.FromHours(1) ? Tone.Accent : Tone.Ash, 18, y + 17, w - 36);
            y += 38;
        }
        var add = new Rect(12, h - 42, w - 24, 30);
        ctx.DrawRectangle(new SolidColorBrush(Tone.Hair(_hover == "remind" ? 0.1 : 0.05)), null, new RoundedRect(add, 10));
        Glyphs.Draw(ctx, "plus", new Rect(add.X + 10, add.Y + 8, 14, 14), Tone.Accent, 2);
        Txt(ctx, L.T("Pasang pengingat", "Set a reminder"), 12, Bold, Tone.Bone, add.X + 32, add.Y + 7);
        _hits.Add((add, "remind"));
    }

    private void DrawFocus(DrawingContext ctx, double w, double h)
    {
        var c = new Point(56, h / 2);
        bool run = FocusTimer.Running;
        Ring(ctx, c, 34, run ? FocusTimer.Progress : 0, Tone.Accent, 6);
        var t = Ft(run ? FocusTimer.LeftText : "25:00", 15, Bold, run ? Tone.Bone : Tone.Ash);
        ctx.DrawText(t, new Point(c.X - t.Width / 2, c.Y - t.Height / 2));
        double x = 108;
        Txt(ctx, run ? L.T("Sedang fokus", "Focusing") : L.T("Fokus", "Focus"), 13, Bold, Tone.Bone, x, 22, w - x - 14);
        Txt(ctx, run ? L.T($"Sesi {FocusTimer.Minutes} menit", $"{FocusTimer.Minutes} minute session") : L.T("Bar menghitung mundur", "The bar counts down"), 11, Reg, Tone.Ash, x, 41, w - x - 14);
        if (run)
        {
            Pill(ctx, new Rect(x, h - 48, 74, 28), L.T("+5 menit", "+5 min"), "focus:+5");
            Pill(ctx, new Rect(x + 80, h - 48, 66, 28), L.T("Berhenti", "Stop"), "focus:stop");
        }
        else
            for (int i = 0; i < FocusTimer.Choices.Length; i++)
                Pill(ctx, new Rect(x + i * 50, h - 48, 44, 28), FocusTimer.Choices[i].ToString(), "focus:" + FocusTimer.Choices[i], i == 1);
    }

    private static readonly int[] CountdownChoices = { 1, 5, 10, 25 };

    private void DrawCountdown(DrawingContext ctx, double w, double h)
    {
        Label(ctx, "timer", L.T("Hitung mundur", "Countdown"), 18, 14);
        var c = new Point(w - 46, 56);
        Ring(ctx, c, 26, Countdown.Running || Countdown.Paused ? Countdown.Progress : 0, Tone.Accent, 5);
        var big = Ft(Countdown.Format(Countdown.Left), 34, Light, Countdown.Running ? Tone.Bone : Tone.Ash);
        ctx.DrawText(big, new Point(16, 36));
        string state = Countdown.Running ? L.T("berjalan", "running") : Countdown.Paused ? L.T("dijeda", "paused") : L.T("pilih lama lalu mulai", "pick a length, then start");
        Txt(ctx, state, 11, Reg, Tone.Ash, 18, 80, w - 110);
        double y = h - 76;
        for (int i = 0; i < CountdownChoices.Length; i++)
        {
            int m = CountdownChoices[i];
            bool sel = Math.Abs(Countdown.Length.TotalMinutes - m) < 0.01;
            Pill(ctx, new Rect(14 + i * 60, y, 54, 26), m + L.T(" mnt", " min"), "cd:" + m, false, !Countdown.Running);
            if (sel && !Countdown.Running) ctx.DrawRectangle(null, new Pen(new SolidColorBrush(Tone.Accent), 1.5), new RoundedRect(new Rect(14 + i * 60, y, 54, 26), 13));
        }
        Pill(ctx, new Rect(14, h - 42, (w - 34) / 2, 30), Countdown.Running ? L.T("Jeda", "Pause") : Countdown.Paused ? L.T("Lanjut", "Resume") : L.T("Mulai", "Start"), "cd:toggle", true);
        Pill(ctx, new Rect(20 + (w - 34) / 2, h - 42, (w - 34) / 2, 30), L.T("Ulang", "Reset"), "cd:reset", false, Countdown.Running || Countdown.Paused);
    }

    private void DrawStopwatch(DrawingContext ctx, double w, double h)
    {
        Label(ctx, "timer", "Stopwatch", 18, 14);
        var big = Ft(StopClock.Format(StopClock.Elapsed), 34, Light, StopClock.Running ? Tone.Bone : Tone.Ash);
        ctx.DrawText(big, new Point(16, 34));
        for (int i = 0; i < Math.Min(2, StopClock.Laps.Count); i++)
            Txt(ctx, L.T($"Putaran {StopClock.Laps.Count - i}  ", $"Lap {StopClock.Laps.Count - i}  ") + StopClock.Format(StopClock.Laps[i]), 11, Reg, Tone.Ash, w - 16, 40 + i * 17, 150, right: true);
        double bw = (w - 40) / 3;
        Pill(ctx, new Rect(14, h - 42, bw, 30), StopClock.Running ? L.T("Jeda", "Pause") : StopClock.Elapsed > TimeSpan.Zero ? L.T("Lanjut", "Resume") : L.T("Mulai", "Start"), "sw:toggle", true);
        Pill(ctx, new Rect(20 + bw, h - 42, bw, 30), L.T("Putaran", "Lap"), "sw:lap", false, StopClock.Running);
        Pill(ctx, new Rect(26 + bw * 2, h - 42, bw, 30), L.T("Ulang", "Reset"), "sw:reset", false, StopClock.Elapsed > TimeSpan.Zero);
    }

    private DispatcherTimer? _fast;
    /// <summary>Stopwatch yang berjalan digambar ulang 10 kali sedetik; saat berhenti kembali ke detak biasa.</summary>
    private void FastTick(bool on)
    {
        if (on)
        {
            _fast ??= new DispatcherTimer(TimeSpan.FromMilliseconds(100), DispatcherPriority.Render, (_, _) => { if (!StopClock.Running) { _fast!.Stop(); return; } InvalidateVisual(); });
            if (!_fast.IsEnabled) _fast.Start();
        }
        else _fast?.Stop();
    }

    // ---------------- Masukan ----------------

    private string? HitAt(Point p)
    {
        var q = new Point(p.X / S, p.Y / S);
        // Tombol kecil di dalam kartu lebih dulu, baru kartu seluruhnya.
        foreach (var (r, act) in _hits) if (r.Contains(q) && r.Width < K.W - 1) return act;
        foreach (var (r, act) in _hits) if (r.Contains(q)) return act;
        return null;
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        var p = e.GetPosition(this);
        if (_volDrag) { SetVolumeAt(p); return; }
        if (_pressScreen is { } ps)
        {
            var now = _win.PointToScreen(e.GetPosition(_win));
            int dx = now.X - ps.X, dy = now.Y - ps.Y;
            if (!_moved && Math.Abs(dx) + Math.Abs(dy) > 4) _moved = true;
            if (_moved) _win.Position = new PixelPoint(_pressWin.X + dx, _pressWin.Y + dy);
            return;
        }
        var h = HitAt(p);
        string? hv = h != null && (h.StartsWith("media:") || h == "mute" || h.StartsWith("pin:") || h.StartsWith("done:") || h.StartsWith("focus:") || h.StartsWith("cd:") || h.StartsWith("sw:") || h is "bt" or "netset" or "note" or "remind") ? h : null;
        Cursor = new Cursor(h is not null and not ("calendar" or "taskmgr" or "quick" or "battery" or "explorer") ? StandardCursorType.Hand : StandardCursorType.Arrow);
        if (hv != _hover) { _hover = hv; InvalidateVisual(); }
    }

    protected override void OnPointerExited(PointerEventArgs e)
    {
        base.OnPointerExited(e);
        if (_hover != null) { _hover = null; InvalidateVisual(); }
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        var pt = e.GetCurrentPoint(this);
        if (!pt.Properties.IsLeftButtonPressed) return;
        e.Pointer.Capture(this);
        if (HitAt(pt.Position) == "vol") { _volDrag = true; SetVolumeAt(pt.Position); e.Handled = true; return; }
        _pressScreen = _win.PointToScreen(e.GetPosition(_win));
        _pressWin = _win.Position;
        _moved = false;
        e.Handled = true;
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        base.OnPointerReleased(e);
        // Baca keadaan dulu: melepas tangkapan kursor memicu OnPointerCaptureLost yang mengosongkannya.
        bool vol = _volDrag, pressed = _pressScreen != null, moved = _moved;
        _volDrag = false;
        _pressScreen = null;
        e.Pointer.Capture(null);
        if (vol || !pressed) return;
        if (moved) { _win.SavePosition(); _win.Sink(); return; }
        if (e.InitialPressMouseButton != MouseButton.Left) return;
        Run(HitAt(e.GetPosition(this)));
    }

    protected override void OnPointerCaptureLost(PointerCaptureLostEventArgs e)
    {
        base.OnPointerCaptureLost(e);
        if (_moved && _pressScreen != null) _win.SavePosition();
        _pressScreen = null;
        _volDrag = false;
    }

    protected override void OnPointerWheelChanged(PointerWheelEventArgs e)
    {
        base.OnPointerWheelChanged(e);
        if ((e.KeyModifiers & KeyModifiers.Control) != 0) { Resize(Spec.Scale + Math.Sign(e.Delta.Y) * 0.1); e.Handled = true; return; }
        if (Spec.Kind == "volume") { _src.ChangeVolume(Math.Sign(e.Delta.Y) * 0.02); e.Handled = true; }
    }

    private void SetVolumeAt(Point p)
    {
        double x = p.X / S;
        var track = new Rect(58, BaseH / 2 + 8, K.W - 76, 6);
        double v = Math.Clamp((x - track.X) / track.Width, 0, 1);
        if (_src.Status.Muted) _src.ToggleMute();
        _src.SetVolume(v);
        InvalidateVisual();
    }

    private void Run(string? act)
    {
        if (act == null) return;
        switch (act)
        {
            case "media:prev": _src.SendMedia(MediaCmd.Prev); break;
            case "media:play": _src.SendMedia(MediaCmd.PlayPause); break;
            case "media:next": _src.SendMedia(MediaCmd.Next); break;
            case "mute": _src.ToggleMute(); InvalidateVisual(); break;
            case "taskmgr": _src.Launch("taskmgr.exe"); break;
            case "explorer": _src.Launch(OperatingSystem.IsWindows() ? "explorer.exe" : "demo:files"); break;
            case "battery": _src.OpenUri("ms-settings:batterysaver"); break;
            case "netset": _src.OpenUri("ms-availablenetworks:"); break;
            case "focus:stop": FocusTimer.Stop(); break;
            case "focus:+5": FocusTimer.Extend(5); break;
            case "cd:toggle": Countdown.Toggle(); break;
            case "cd:reset": Countdown.Reset(); break;
            case "sw:toggle": StopClock.Toggle(); FastTick(StopClock.Running); break;
            case "sw:lap": StopClock.Lap(); break;
            case "sw:reset": StopClock.Reset(); break;
            case "bt":
                if (Bluetooth.Available) _ = ToggleBluetooth();
                else _src.OpenUri("ms-settings:bluetooth");
                break;
            default:
                if (act.StartsWith("pin:") && int.TryParse(act[4..], out var i) && i < Settings.Current.Pinned.Count)
                    _src.Launch(Settings.Current.Pinned[i].Path);
                else if (act.StartsWith("focus:") && int.TryParse(act[6..], out var fm)) FocusTimer.Start(fm);
                else if (act.StartsWith("cd:") && int.TryParse(act[3..], out var cm)) Countdown.Set(TimeSpan.FromMinutes(cm));
                else if (act.StartsWith("done:") && int.TryParse(act[5..], out var ni) && ni < Notes.All.Count)
                {
                    // Dicentang: catatan selesai dan hilang dari daftar, sama seperti di kalender.
                    Notes.Remove(Notes.All[ni]);
                    _hover = null;
                    InvalidateMeasure();
                    InvalidateVisual();
                }
                else DeskWidgets.Ask(act);
                break;
        }
    }

    private async System.Threading.Tasks.Task ToggleBluetooth()
    {
        if (!await Bluetooth.SetOn(Bluetooth.Current != Bluetooth.State.On)) _src.OpenUri("ms-settings:bluetooth");
        InvalidateVisual();
    }

    private void Resize(double scale)
    {
        Spec.Scale = Math.Round(Math.Clamp(scale, 0.7, 1.8), 2);
        InvalidateMeasure();
        InvalidateVisual();
        Settings.Save(false);
    }

    private void ShowMenu()
    {
        MenuItem Item(string text, Action act) { var m = new MenuItem { Header = text }; m.Click += (_, _) => act(); return m; }
        var menu = new ContextMenu
        {
            ItemsSource = new object[]
            {
                Item(L.T("Lebih besar", "Bigger"), () => Resize(Spec.Scale + 0.15)),
                Item(L.T("Lebih kecil", "Smaller"), () => Resize(Spec.Scale - 0.15)),
                Item(L.T("Ukuran awal", "Default size"), () => Resize(1)),
                new Separator(),
                Item(L.T("Atur widget", "Manage widgets"), () => DeskWidgets.Ask("settings")),
                Item(L.T("Tutup widget ini", "Close this widget"), () => DeskWidgets.Remove(_win)),
            },
        };
        menu.Open(this);
    }
}
