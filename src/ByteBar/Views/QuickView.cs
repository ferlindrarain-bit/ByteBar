using System;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.VisualTree;
using ByteBar.Services;

namespace ByteBar.Views;

/// <summary>Pusat cepat: jaringan, mode gelap, tangkap layar, volume, kecerahan, baterai.</summary>
public sealed class QuickView : StackPanel
{
    private readonly ISystemSource _src;
    private readonly Slider _vol = new() { Minimum = 0, Maximum = 100 };
    private readonly Slider _bright = new() { Minimum = 0, Maximum = 100 };
    private readonly TextBlock _volText = Ui.Text("", 12, FontWeight.Medium, Tone.Muted);
    private readonly TextBlock _brightText = Ui.Text("", 12, FontWeight.Medium, Tone.Muted);
    private readonly GlyphButtonLite _volIcon;
    private readonly Grid _brightRow;
    private readonly TextBlock _netLine = Ui.Text("", 12.5, null, Tone.Ash);
    private readonly TextBlock _battLine = Ui.Text("", 12.5, null, Tone.Ash);
    private readonly TextBlock _speedLine = Ui.Text("", 12.5, null, Tone.Ash);
    private readonly TextBlock _displayLine = Ui.Text("", 12.5, null, Tone.Ash);
    private Button _powerTile = null!;
    private readonly StackPanel _byteBox = new() { Spacing = 6 };
    private string _byteKey = "";
    private readonly TextBlock _upLine = Ui.Text("", 12.5, null, Tone.Ash);
    private readonly Button _darkTile;
    private readonly Button _btTile;
    private readonly Button _wifiTile;
    private bool _updating;
    private readonly MediaCard _media;

    public Action? Close { get; set; }
    public Action? OpenSettings { get; set; }
    /// <summary>Membuka Start dengan teks pencarian.</summary>
    public Action<string>? OpenStart { get; set; }

    public QuickView(ISystemSource src)
    {
        _src = src;
        Width = 360;
        Margin = new Thickness(16, 16, 16, 12);
        Spacing = 14;

        _media = new MediaCard(src);
        Children.Add(_media);
        // Yang sedang berjalan di Byte (pengatur waktu, unduhan, rapat), kalau Byte membagikannya.
        _byteBox.IsVisible = false;
        Children.Add(_byteBox);
        Services.ByteLink.Changed += () => { if (IsAttachedToVisualTree()) UpdateByte(); };

        var tiles = new UniformGrid { Columns = 3, Rows = 5 };
        _wifiTile = Tile("wifi", "Wi-Fi", L.T("Buka daftar jaringan", "Open network list"), () => Go("ms-availablenetworks:"));
        tiles.Children.Add(_wifiTile);
        // Bluetooth: kalau radionya terbaca, ubin ini menyalakan dan mematikannya langsung.
        // Kalau tidak (tidak ada Bluetooth atau Windows menolak), ubin membuka pengaturan Bluetooth.
        _btTile = Tile("bluetooth", "Bluetooth", L.T("Nyalakan atau matikan Bluetooth. Klik kanan untuk pengaturan.", "Turn Bluetooth on or off. Right-click for settings."), async () =>
        {
            if (!Services.Bluetooth.Available) { Go("ms-settings:bluetooth"); return; }
            if (!await Services.Bluetooth.SetOn(Services.Bluetooth.Current != Services.Bluetooth.State.On)) Go("ms-settings:bluetooth");
            Refresh();
        });
        _btTile.PointerReleased += (_, e) => { if (e.InitialPressMouseButton == Avalonia.Input.MouseButton.Right) Go("ms-settings:bluetooth"); };
        tiles.Children.Add(_btTile);
        Services.Bluetooth.Changed += () => { if (IsAttachedToVisualTree()) Refresh(); };
        _darkTile = Tile("moon", L.T("Mode gelap", "Dark mode"), L.T("Ganti tema Windows", "Switch Windows theme"), () => { _src.SetDarkMode(!_src.DarkMode); Refresh(); });
        tiles.Children.Add(_darkTile);
        // Mode daya: klik berpindah hemat, seimbang, performa. Kalau Windows menolak, buka pengaturan daya.
        _powerTile = Tile("leaf", L.T("Mode daya", "Power mode"), L.T("Klik untuk berpindah: hemat, seimbang, performa terbaik", "Click to switch: efficiency, balanced, best performance"), () =>
        {
            var now = _src.PowerMode;
            if (now.Length == 0 || !_src.SetPowerMode(now switch { "hemat" => "seimbang", "seimbang" => "performa", _ => "hemat" })) { Go("ms-settings:powersleep"); return; }
            Refresh();
        });
        tiles.Children.Add(_powerTile);
        tiles.Children.Add(Tile("snip", L.T("Tangkap layar", "Screenshot"), L.T("Pilih bagian layar untuk disalin", "Pick part of the screen to copy"), () => Go("ms-screenclip:")));
        tiles.Children.Add(Tile("desktop", "Desktop", L.T("Sembunyikan semua jendela", "Hide all windows"), () => { Close?.Invoke(); _src.ShowDesktop(); }));
        tiles.Children.Add(Tile("sun", L.T("Lampu malam", "Night light"), L.T("Warna layar lebih hangat di malam hari", "Warmer screen colours at night"), () => Go("ms-settings:nightlight")));
        tiles.Children.Add(Tile("window", L.T("Layar", "Display"), L.T("Layar kedua, resolusi, dan skala", "Second screen, resolution and scale"), () => Go("ms-settings:display")));
        tiles.Children.Add(Tile("lock", L.T("Kunci", "Lock"), L.T("Kunci komputer sekarang", "Lock this PC now"), () => { Close?.Invoke(); _src.Lock(); }));
        tiles.Children.Add(Tile("plane", L.T("Mode pesawat", "Airplane mode"), L.T("Matikan semua sambungan nirkabel", "Turn off all wireless connections"), () => Go("ms-settings:network-airplanemode")));
        tiles.Children.Add(Tile("music", L.T("Suara", "Sound"), L.T("Pilih speaker, headset, dan mikrofon", "Pick speakers, headset and microphone"), () => Go("ms-settings:sound")));
        tiles.Children.Add(Tile("bell", L.T("Pemberitahuan", "Notifications"), L.T("Atur pemberitahuan dan Jangan ganggu", "Notifications and Do not disturb"), () => Go("ms-settings:notifications")));
        tiles.Children.Add(Tile("copy", L.T("Riwayat salin", "Copy history"), L.T("Teks yang baru disalin, di Start", "Recently copied text, in Start"), () => { Close?.Invoke(); OpenStart?.Invoke(L.T("salin", "clip")); }));
        tiles.Children.Add(Tile("timer", L.T("Fokus 25", "Focus 25"), L.T("Mulai fokus 25 menit, jam di bar menghitung mundur", "Start 25 minutes of focus"), () => { Close?.Invoke(); if (FocusTimer.Running) FocusTimer.Stop(); else FocusTimer.Start(25); }));
        tiles.Children.Add(Tile("folder", L.T("Unduhan", "Downloads"), L.T("Buka folder Unduhan", "Open the Downloads folder"), () => { Close?.Invoke(); _src.Launch(System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads")); }));
        Children.Add(tiles);

        // Volume
        _volIcon = new GlyphButtonLite(() => { _src.ToggleMute(); Refresh(); }) { Tip = L.T("Bisukan / bunyikan", "Mute / unmute") };
        var sliders = new StackPanel { Spacing = 0 };
        Children.Add(sliders);
        sliders.Children.Add(SliderRow(_volIcon, _vol, _volText));
        _vol.PropertyChanged += (_, e) =>
        {
            if (e.Property != RangeBase.ValueProperty || _updating) return;
            _src.SetVolume(_vol.Value / 100.0);
            _volText.Text = $"{(int)Math.Round(_vol.Value)}%";
        };

        // Kecerahan
        _brightRow = SliderRow(new GlyphIcon("sun", 20, Color.Parse("#DCDCD6")), _bright, _brightText);
        sliders.Children.Add(_brightRow);
        _bright.PropertyChanged += (_, e) =>
        {
            if (e.Property != RangeBase.ValueProperty || _updating) return;
            _src.SetBrightness((int)Math.Round(_bright.Value));
            _brightText.Text = $"{(int)Math.Round(_bright.Value)}%";
        };

        Children.Add(_meters);
        _meterTick.Tick += (_, _) => { if (_meters.IsVisible) UpdateMeters(); UpdateSpeed(); UpdateByte(); };
        AttachedToVisualTree += (_, _) =>
        {
            BuildMeters();
            // Bluetooth baru dibaca saat dibutuhkan, supaya Byte Bar tidak memuat API radio kalau tidak dipakai.
            Services.Bluetooth.Start();
            Views.NetMeter.Sample();
            _byteKey = "-";
            UpdateByte();
            _speedLine.Text = L.T("Mengukur kecepatan jaringan…", "Measuring network speed…");
            if (_meters.IsVisible) { UpdateMeters(); Avalonia.Threading.DispatcherTimer.RunOnce(UpdateMeters, TimeSpan.FromMilliseconds(350)); }
            _meterTick.Start();
        };
        DetachedFromVisualTree += (_, _) => _meterTick.Stop();

        var info = new StackPanel { Spacing = 4, Margin = new Thickness(6, 0) };
        info.Children.Add(_netLine);
        info.Children.Add(_speedLine);
        info.Children.Add(_battLine);
        info.Children.Add(_upLine);
        info.Children.Add(_displayLine);
        // Klik baris jaringan untuk menyalin alamat IP komputer ini.
        _netLine.Cursor = new Avalonia.Input.Cursor(Avalonia.Input.StandardCursorType.Hand);
        _netLine.PointerReleased += (_, e) =>
        {
            if (e.InitialPressMouseButton != Avalonia.Input.MouseButton.Left) return;
            var ip = Services.Commands.Answer("ip", DateTime.Now).FirstOrDefault();
            if (ip != null && ip.Path.Length > 0) { _src.CopyText(ip.Path); _netLine.Text = L.T($"Alamat IP {ip.Path} disalin", $"IP address {ip.Path} copied"); }
        };
        Children.Add(info);

        Children.Add(Ui.Line());
        var foot = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto,Auto") };
        foot.Children.Add(Ui.Text(L.T("Pusat cepat", "Quick settings"), 12, FontWeight.Medium, Tone.Muted));
        var a = Ui.Flat("sliders", L.T("Pengaturan Windows", "Windows settings"), () => Go("ms-settings:"), 17);
        var b = Ui.Flat("gear", L.T("Pengaturan Byte Bar", "Byte Bar settings"), () => { Close?.Invoke(); OpenSettings?.Invoke(); }, 17);
        Grid.SetColumn(a, 1); Grid.SetColumn(b, 2);
        foot.Children.Add(a); foot.Children.Add(b);
        Children.Add(foot);

        _src.StatusChanged += _ => Avalonia.Threading.Dispatcher.UIThread.Post(Refresh);
        Refresh();
    }

    // ---------- Pemakaian sistem ----------
    private readonly Grid _meters = new() { ColumnDefinitions = new ColumnDefinitions("*,6,*,6,*") };
    private readonly System.Collections.Generic.Queue<double> _cpuHist = new();
    private readonly Avalonia.Threading.DispatcherTimer _meterTick = new() { Interval = TimeSpan.FromSeconds(1.5) };
    private (TextBlock val, TextBlock sub, Border fill, double width)[] _m = Array.Empty<(TextBlock, TextBlock, Border, double)>();

    private void BuildMeters()
    {
        _meters.IsVisible = Settings.Current.ShowSysMeter;
        if (!_meters.IsVisible || _m.Length > 0) return;
        var names = new[] { L.T("Prosesor", "CPU"), L.T("Memori", "Memory"), L.T("Disk", "Disk") };
        _m = new (TextBlock, TextBlock, Border, double)[3];
        for (int i = 0; i < 3; i++)
        {
            var sp = new StackPanel { Spacing = 3 };
            sp.Children.Add(Ui.Text(names[i], 11, FontWeight.Medium, Tone.Muted));
            var val = Ui.Text("0%", 15, FontWeight.SemiBold);
            sp.Children.Add(val);
            var track = new Border { Height = 4, CornerRadius = new CornerRadius(2), Background = new SolidColorBrush(Tone.Hair(0.1)), Margin = new Thickness(0, 2, 0, 0) };
            var fill = new Border { Height = 4, CornerRadius = new CornerRadius(2), Background = new SolidColorBrush(Tone.Accent), HorizontalAlignment = HorizontalAlignment.Left, Width = 0 };
            track.Child = fill;
            Motion.SmoothWidth(fill);
            sp.Children.Add(track);
            var sub = Ui.Text("", 10.5, null, Tone.Muted);
            sub.TextTrimming = TextTrimming.CharacterEllipsis;
            sp.Children.Add(sub);
            var b = new Border { Classes = { "row" }, Padding = new Thickness(10, 8), CornerRadius = new CornerRadius(10), Background = new SolidColorBrush(Tone.Hair(0.05)), Child = sp, Cursor = new Avalonia.Input.Cursor(Avalonia.Input.StandardCursorType.Hand) };
            ToolTip.SetTip(b, L.T("Buka Pengelola Tugas", "Open Task Manager"));
            b.PointerReleased += (_, e) => { if (e.InitialPressMouseButton == Avalonia.Input.MouseButton.Left) { Close?.Invoke(); _src.Launch("taskmgr.exe"); } };
            Grid.SetColumn(b, i * 2);
            _meters.Children.Add(b);
            _m[i] = (val, sub, fill, 0);
        }
        _meters.Margin = new Thickness(3, 2, 3, 2);
    }

    private void UpdateByte()
    {
        var list = Settings.Current.ByteLink ? Services.ByteLink.Activities() : Array.Empty<Services.ByteLink.Activity>();
        var key = string.Join("|", list.Select(a => a.Id + a.Title + a.Subtitle + (a.Progress.HasValue ? Math.Round(a.Progress.Value, 2).ToString() : "")));
        if (key == _byteKey) return;
        _byteKey = key;
        _byteBox.Children.Clear();
        _byteBox.IsVisible = list.Count > 0;
        if (list.Count == 0) return;
        var head = Ui.Text(L.T("Berjalan di Byte", "Running in Byte"), 12, FontWeight.SemiBold, Tone.Muted);
        head.Margin = new Thickness(6, 0, 0, 0);
        _byteBox.Children.Add(head);
        foreach (var a in list.Take(4))
        {
            var color = a.Color.Length == 7 ? Color.Parse(a.Color) : Tone.Accent;
            var g = new Grid { ColumnDefinitions = new ColumnDefinitions("10,*,Auto") };
            g.Children.Add(new Border { Width = 6, Height = 6, CornerRadius = new CornerRadius(3), Background = new SolidColorBrush(color), VerticalAlignment = VerticalAlignment.Center });
            var texts = new StackPanel { Spacing = 1, Margin = new Thickness(6, 0, 8, 0) };
            texts.Children.Add(Ui.Text(a.Title, 12.5, FontWeight.Medium));
            if (a.Subtitle.Length > 0) texts.Children.Add(Ui.Text(a.Subtitle, 11, null, Tone.Ash));
            Grid.SetColumn(texts, 1);
            g.Children.Add(texts);
            if (a.Progress is double p)
            {
                var pct = Ui.Text($"{Math.Round(p * 100)}%", 11.5, FontWeight.Medium, Tone.Ash);
                Grid.SetColumn(pct, 2);
                g.Children.Add(pct);
            }
            var row = new StackPanel { Spacing = 5 };
            row.Children.Add(g);
            if (a.Progress is double p2)
            {
                double f = Math.Clamp(p2, 0.01, 0.999);
                var track = new Grid { Height = 4, Margin = new Thickness(16, 0, 0, 0), ColumnDefinitions = new ColumnDefinitions($"{f.ToString(System.Globalization.CultureInfo.InvariantCulture)}*,{(1 - f).ToString(System.Globalization.CultureInfo.InvariantCulture)}*") };
                var back = new Border { CornerRadius = new CornerRadius(2), Background = new SolidColorBrush(Tone.Hair(0.09)) };
                Grid.SetColumnSpan(back, 2);
                track.Children.Add(back);
                track.Children.Add(new Border { CornerRadius = new CornerRadius(2), Background = new SolidColorBrush(color) });
                row.Children.Add(track);
            }
            _byteBox.Children.Add(new Border { Padding = new Thickness(10, 8), CornerRadius = new CornerRadius(10), Background = new SolidColorBrush(Tone.Hair(0.05)), Child = row });
        }
    }

    /// <summary>Kecepatan unduh dan unggah sekarang, dari hitungan byte kartu jaringan.</summary>
    private void UpdateSpeed()
    {
        Views.NetMeter.Sample();
        if (Views.NetMeter.History.Count == 0) return;
        _speedLine.Text = L.T($"Unduh {Views.NetMeter.Rate(Views.NetMeter.Down)}, unggah {Views.NetMeter.Rate(Views.NetMeter.Up)}", $"Down {Views.NetMeter.Rate(Views.NetMeter.Down)}, up {Views.NetMeter.Rate(Views.NetMeter.Up)}");
    }

    private void UpdateMeters()
    {
        if (_m.Length == 0) return;
        var r = Services.SysMeter.Latest();
        double diskUsed = r.DiskTotalGb > 0 ? (1 - r.DiskFreeGb / r.DiskTotalGb) * 100 : 0;
        _cpuHist.Enqueue(r.Cpu);
        while (_cpuHist.Count > 40) _cpuHist.Dequeue();
        double peak = _cpuHist.Max();
        double gpu = Services.GpuMeter.Read();
        string gpuText = double.IsNaN(gpu) ? "" : $", GPU {Math.Round(gpu)}%";
        Set(0, r.Cpu, (_cpuHist.Count >= 4 ? L.T($"puncak {Math.Round(peak)}%", $"peak {Math.Round(peak)}%") : L.T("sekarang", "now")) + gpuText);
        Set(1, r.Ram, r.RamTotalGb > 0 ? $"{Gb(r.RamUsedGb)} / {Gb(r.RamTotalGb)} GB" : "");
        Set(2, diskUsed, r.DiskTotalGb > 0 ? L.T($"{r.Drive} sisa {Gb(r.DiskFreeGb)} GB", $"{r.Drive} {Gb(r.DiskFreeGb)} GB free") : "");
    }

    private static string Gb(double v) => v >= 100 ? Math.Round(v).ToString(L.Culture) : v.ToString("0.0", L.Culture);

    private void Set(int i, double pct, string sub)
    {
        var (val, s, fill, _) = _m[i];
        pct = Math.Clamp(double.IsNaN(pct) ? 0 : pct, 0, 100);
        val.Text = $"{Math.Round(pct)}%";
        s.Text = sub;
        double w = (fill.Parent as Border)?.Bounds.Width ?? 0;
        fill.Width = Math.Max(3, w * pct / 100);
        fill.Background = new SolidColorBrush(pct >= 90 ? Color.Parse("#FF6B5E") : Tone.Accent);
    }

    private void Go(string uri)
    {
        Close?.Invoke();
        _src.OpenUri(uri);
    }

    private bool IsAttachedToVisualTree() => this.GetVisualRoot() != null;

    private static Button Tile(string glyph, string label, string tip, Action click)
    {
        var sp = new StackPanel { Spacing = 8, HorizontalAlignment = HorizontalAlignment.Left };
        sp.Children.Add(new GlyphIcon(glyph, 20, Color.Parse("#EDEDE8")) { HorizontalAlignment = HorizontalAlignment.Left });
        sp.Children.Add(Ui.Text(label, 12, FontWeight.Medium));
        var b = new Button { Content = sp, Height = 72, Margin = new Thickness(3), HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Left, Padding = new Thickness(12, 10) };
        b.Classes.Add("tile");
        ToolTip.SetTip(b, tip);
        b.Click += (_, _) => click();
        return b;
    }

    private static Grid SliderRow(Control icon, Slider s, TextBlock val)
    {
        var g = new Grid { ColumnDefinitions = new ColumnDefinitions("34,*,44"), Height = 40 };
        icon.HorizontalAlignment = HorizontalAlignment.Center;
        icon.VerticalAlignment = VerticalAlignment.Center;
        g.Children.Add(icon);
        s.Margin = new Thickness(8, 0);
        s.VerticalAlignment = VerticalAlignment.Center;
        Grid.SetColumn(s, 1);
        g.Children.Add(s);
        val.HorizontalAlignment = HorizontalAlignment.Right;
        val.VerticalAlignment = VerticalAlignment.Center;
        Grid.SetColumn(val, 2);
        g.Children.Add(val);
        return g;
    }

    public void Refresh()
    {
        _updating = true;
        var st = _src.Status;
        _vol.Value = Math.Round(st.Volume * 100);
        _volText.Text = st.Muted ? L.T("Bisu", "Muted") : $"{(int)_vol.Value}%";
        _volIcon.Level = st.Volume; _volIcon.Muted = st.Muted;
        var br = _src.Brightness;
        _brightRow.IsVisible = br != null;
        if (br is { } bv) { _bright.Value = bv; _brightText.Text = $"{bv}%"; }
        _darkTile.Classes.Set("on", _src.DarkMode);
        _btTile.Classes.Set("on", Services.Bluetooth.Current == Services.Bluetooth.State.On);
        var pm = _src.PowerMode;
        if (_powerTile.Content is StackPanel psp && psp.Children[1] is TextBlock ptb)
            ptb.Text = pm switch { "hemat" => L.T("Hemat daya", "Efficiency"), "performa" => L.T("Daya penuh", "Best performance"), "seimbang" => L.T("Daya seimbang", "Balanced"), _ => L.T("Mode daya", "Power mode") };
        _powerTile.Classes.Set("on", pm == "performa" || pm == "hemat");
        var d = _src.Display;
        double scale = TopLevel.GetTopLevel(this)?.RenderScaling ?? 1;
        _displayLine.Text = d is { } dv ? L.T($"Layar {dv.W} × {dv.H}, {dv.Hz} Hz, skala {scale * 100:0}%", $"Display {dv.W} × {dv.H}, {dv.Hz} Hz, {scale * 100:0}% scale") : "";
        _displayLine.IsVisible = d != null;
        ToolTip.SetTip(_btTile, Services.Bluetooth.Available ? Services.Bluetooth.Text + L.T(". Klik untuk mengganti, klik kanan untuk pengaturan.", ". Click to switch, right-click for settings.") : Services.Bluetooth.Text + L.T(". Klik untuk membuka pengaturan Bluetooth.", ". Click to open Bluetooth settings."));
        _wifiTile.Classes.Set("on", st.Net == NetKind.Wifi);
        _netLine.Text = st.Net switch
        {
            NetKind.None => L.T("Tidak tersambung ke jaringan", "Not connected"),
            NetKind.Ethernet => st.Internet ? L.T("Tersambung lewat kabel", "Connected by cable") : L.T("Kabel tersambung, tanpa internet", "Cable connected, no internet"),
            _ => st.Internet ? L.T("Tersambung ke Wi-Fi", "Connected to Wi-Fi") : L.T("Wi-Fi tersambung, tanpa internet", "Wi-Fi connected, no internet"),
        };
        if (st.Net == NetKind.Wifi) _ = FillWifi(st.Internet);
        _battLine.IsVisible = st.HasBattery;
        if (st.HasBattery)
        {
            var left = st.BatteryMinutes > 0 && !st.Charging ? L.T($", sisa sekitar {Services.Commands.Span(TimeSpan.FromMinutes(st.BatteryMinutes))}", $", about {Services.Commands.Span(TimeSpan.FromMinutes(st.BatteryMinutes))} left") : "";
            _battLine.Text = L.T($"Baterai {st.Battery}%{(st.Charging ? ", sedang diisi" : "")}{left}", $"Battery {st.Battery}%{(st.Charging ? ", charging" : "")}{left}");
        }
        var up = TimeSpan.FromMilliseconds(Environment.TickCount64);
        _upLine.Text = L.T($"Komputer menyala {Services.Commands.Span(up)}", $"PC on for {Services.Commands.Span(up)}");
        ToolTip.SetTip(_netLine, L.T("Klik untuk menyalin alamat IP", "Click to copy the IP address"));
        _updating = false;
    }

    private async System.Threading.Tasks.Task FillWifi(bool internet)
    {
        var name = await _src.WifiNameAsync();
        if (!string.IsNullOrEmpty(name))
            _netLine.Text = internet ? L.T($"Tersambung ke {name}", $"Connected to {name}") : L.T($"{name} tersambung, tanpa internet", $"{name} connected, no internet");
    }
}

/// <summary>Tombol ikon volume kecil (pakai gambar volume dengan gelombang).</summary>
public sealed class GlyphButtonLite : Button
{
    private readonly VolumeGlyph _g = new();
    public string Tip { set => ToolTip.SetTip(this, value); }
    public double Level { set => _g.Level = value; }
    public bool Muted { set => _g.Muted = value; }

    public GlyphButtonLite(Action click)
    {
        Content = _g;
        Classes.Add("flat");
        Click += (_, _) => click();
    }

    private sealed class VolumeGlyph : Control
    {
        private double _level = 0.5; private bool _muted;
        public double Level { get => _level; set { _level = value; InvalidateVisual(); } }
        public bool Muted { get => _muted; set { _muted = value; InvalidateVisual(); } }
        public VolumeGlyph() { Width = 20; Height = 20; }
        public override void Render(DrawingContext ctx) => Glyphs.Volume(ctx, new Rect(Bounds.Size), Color.Parse("#DCDCD6"), _level, _muted);
    }
}

/// <summary>Kartu lagu yang sedang diputar: sampul, judul, penyanyi, dan tombol mundur, putar/jeda, maju.</summary>
public sealed class MediaCard : Border
{
    private readonly ISystemSource _src;
    private readonly Border _art = new() { Width = 52, Height = 52, CornerRadius = new CornerRadius(10), ClipToBounds = true, Background = new SolidColorBrush(Tone.Graphite) };
    private readonly TextBlock _title = new() { FontSize = 13.5, FontWeight = FontWeight.SemiBold, Foreground = new SolidColorBrush(Tone.Bone), TextTrimming = TextTrimming.CharacterEllipsis, MaxLines = 1 };
    private readonly TextBlock _artist = new() { FontSize = 12, Foreground = new SolidColorBrush(Tone.Ash), TextTrimming = TextTrimming.CharacterEllipsis, MaxLines = 1 };
    private readonly Button _prev, _play, _next;
    private readonly GlyphIcon _playIcon = new("play", 18, Tone.Ink);

    public MediaCard(ISystemSource src)
    {
        _src = src;
        CornerRadius = new CornerRadius(14);
        Background = new SolidColorBrush(Tone.Graphite);
        BorderBrush = new SolidColorBrush(Tone.Hair(0.07));
        BorderThickness = new Thickness(1);
        Padding = new Thickness(8, 8, 10, 8);
        var g = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto") };
        g.Children.Add(_art);
        var text = new StackPanel { Spacing = 2, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(12, 0, 8, 0) };
        text.Children.Add(_title);
        text.Children.Add(_artist);
        Grid.SetColumn(text, 1);
        g.Children.Add(text);
        var ctl = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 2, VerticalAlignment = VerticalAlignment.Center };
        _prev = Ui.Flat("prev", L.T("Sebelumnya", "Previous"), () => _src.SendMedia(MediaCmd.Prev), 15);
        _next = Ui.Flat("next", L.T("Berikutnya", "Next"), () => _src.SendMedia(MediaCmd.Next), 15);
        _play = new Button
        {
            Content = _playIcon, Width = 36, Height = 36, CornerRadius = new CornerRadius(18), Padding = new Thickness(0),
            HorizontalContentAlignment = HorizontalAlignment.Center, VerticalContentAlignment = VerticalAlignment.Center,
            Background = new SolidColorBrush(Tone.Bone), BorderThickness = new Thickness(0), Cursor = new Avalonia.Input.Cursor(Avalonia.Input.StandardCursorType.Hand),
        };
        _play.Classes.Add("media");
        ToolTip.SetTip(_play, L.T("Putar / jeda", "Play / pause"));
        _play.Click += (_, _) => _src.SendMedia(MediaCmd.PlayPause);
        ctl.Children.Add(_prev); ctl.Children.Add(_play); ctl.Children.Add(_next);
        Grid.SetColumn(ctl, 2);
        g.Children.Add(ctl);
        Child = g;
        _src.MediaChanged += m => Avalonia.Threading.Dispatcher.UIThread.Post(() => Show(m));
        Show(_src.Media);
    }

    private void Show(MediaInfo? m)
    {
        IsVisible = m != null;
        if (m == null) return;
        _title.Text = m.Title;
        var app = AppLabel(m.SourceId);
        _artist.Text = m.Artist.Length > 0 ? (app.Length > 0 ? m.Artist + L.T(", di ", ", on ") + app : m.Artist) : app;
        _playIcon.Glyph = m.Playing ? "pause" : "play";
        _prev.IsEnabled = m.CanPrev; _next.IsEnabled = m.CanNext;
        _art.Child = m.Art != null
            ? new Image { Source = m.Art, Stretch = Stretch.UniformToFill, Width = 52, Height = 52 }
            : new GlyphIcon("music", 22, Tone.Ash) { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
    }

    /// <summary>Nama aplikasi yang enak dibaca dari ID aplikasi media, misalnya "Spotify.exe" jadi "Spotify".</summary>
    public static string AppLabel(string id)
    {
        if (string.IsNullOrWhiteSpace(id)) return "";
        var s = id;
        int bang = s.LastIndexOf('!');
        if (bang >= 0) s = s[(bang + 1)..];
        if (s.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) s = s[..^4];
        var l = s.ToLowerInvariant();
        if (l.Contains("chrome")) return "Chrome";
        if (l.Contains("msedge") || l == "edge") return "Edge";
        if (l.Contains("firefox") || l == "308046b0af4a39cb") return "Firefox";
        if (l.Contains("spotify")) return "Spotify";
        if (s.Length == 0 || s.Length > 20 || !char.IsLetter(s[0])) return "";
        return char.ToUpperInvariant(s[0]) + s[1..];
    }
}
