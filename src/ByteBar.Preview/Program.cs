using System;
using System.IO;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using ByteBar;
using ByteBar.Services;
using ByteBar.Views;

// Merender setiap tampilan Byte Bar ke PNG, di atas wallpaper contoh.
var outDir = args.Length > 0 ? args[0] : "previews";
Directory.CreateDirectory(outDir);
AnimControl.AnimationsEnabled = false;

AppBuilder.Configure<App>()
    .UseSkia()
    .UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false })
    .WithInterFont()
    .SetupWithoutStarting();

Settings.Current.Pinned = DemoSource.DefaultPins();
ByteBar.Services.Weather.Demo = true;
ByteBar.Services.Weather.Refresh().Wait();
Settings.Current.FirstRunDone = true;

var wallBmp = new Avalonia.Media.Imaging.Bitmap(System.IO.Path.Combine(AppContext.BaseDirectory, "wallpaper.png"));
IBrush Wallpaper() => new ImageBrush(wallBmp) { Stretch = Stretch.UniformToFill };

void Pump(int n = 4)
{
    for (int i = 0; i < n; i++) { Dispatcher.UIThread.RunJobs(); AvaloniaHeadlessPlatform.ForceRenderTimerTick(); }
}

// Satu "desktop": wallpaper, bar di bawah, dan (kalau ada) panel di atas tombol tertentu.
void Scene(string name, Action? setSettings = null, Func<DemoSource, BarView, (Control body, Func<BarView, Control> anchor)?>? flyout = null,
           int w = 1280, int h = 720, Action<DemoSource, BarView>? after = null)
{
    var def = new Settings { Pinned = Settings.Current.Pinned, FirstRunDone = true };
    foreach (var p in typeof(Settings).GetProperties().Where(p => p.CanWrite && p.CanRead)) p.SetValue(Settings.Current, p.GetValue(def));
    setSettings?.Invoke();
    Settings.Save();
    var src = new DemoSource();
    var model = new TaskModel(src);
    var bar = new BarView(src, model);
    double barH = Settings.Current.Floating ? BarView.FloatTop + Settings.Current.BarHeight + BarView.FloatGap : Settings.Current.BarHeight;
    var canvas = new Canvas { Width = w, Height = h };
    bar.Width = w; bar.Height = barH;
    Canvas.SetLeft(bar, 0); Canvas.SetTop(bar, h - barH);
    canvas.Children.Add(bar);
    var root = new Grid { Background = Wallpaper(), Children = { canvas } };
    var win = new Window { Width = w, Height = h, Content = root };
    win.Show();
    Pump(6);
    win.UpdateLayout();
    Pump(6);
    after?.Invoke(src, bar);
    Pump(6);
    var f = flyout?.Invoke(src, bar);
    if (f is { } fl)
    {
        var card = FlyoutWindow.CreateCard();
        card.Opacity = 1;
        card.Child = fl.body;
        canvas.Children.Add(card);
        card.Measure(Size.Infinity);
        var a = fl.anchor(bar);
        var p = a.TranslatePoint(new Point(a.Bounds.Width / 2, 0), canvas) ?? new Point(w / 2.0, h - barH);
        double x = Math.Clamp(p.X - card.DesiredSize.Width / 2, 12, w - card.DesiredSize.Width - 12);
        double y = Math.Max(12, h - barH - 10 - card.DesiredSize.Height);
        Canvas.SetLeft(card, x); Canvas.SetTop(card, y);
        Pump(6);
        win.UpdateLayout();
        Pump(6);
    }
    win.CaptureRenderedFrame()?.Save(Path.Combine(outDir, name + ".png"));
    win.Close();
    bar.Detach();
    Console.WriteLine("ok " + name);
}

var demoApps = new DemoSource().LoadAppsAsync().Result;

Scene("01-mengambang");
Scene("02-penuh", () => Settings.Current.Style = "Penuh");
Scene("03-penuh-kiri-hijau", () => { Settings.Current.Style = "Penuh"; Settings.Current.Align = "Kiri"; Settings.Current.IconSize = "Kecil"; Settings.Current.Accent = "Hijau"; Settings.Current.ShowSeconds = true; });
Scene("04-start", setSettings: () =>
{
    // Contoh riwayat: aplikasi yang sering dibuka dari Start.
    foreach (var (n, c) in new[] { ("Discord", 9), ("Figma", 7), ("Notepad", 5), ("OBS Studio", 3), ("Blender", 2), ("Telegram", 2) })
    {
        var a = demoApps.FirstOrDefault(x => x.Name == n);
        if (a != null) Settings.Current.Launches[a.Path.ToLowerInvariant()] = c;
    }
}, flyout: (s, b) =>
{
    var v = new LauncherView(s); v.SetApps(demoApps); v.Reset();
    b.Start.SetOpen(true);
    return (v, bb => bb);
});
Scene("05-start-kalkulator", flyout: (s, b) =>
{
    var v = new LauncherView(s); v.SetApps(demoApps); v.SetQuery("12*8+4");
    return (v, bb => bb);
});
Scene("06-start-cari", flyout: (s, b) =>
{
    var v = new LauncherView(s); v.SetApps(demoApps); v.SetQuery("ka");
    return (v, bb => bb);
});
Scene("07-pusat-cepat", flyout: (s, b) => { var v = new QuickView(s); v.Refresh(); return (v, bb => bb.Status); });
Scene("08-kalender", flyout: (s, b) => { var v = new CalendarView(); v.Reset(); return (v, bb => bb.Clock); });
Scene("18-ikon-cuaca", flyout: (s, b) =>
{
    var g = new Avalonia.Controls.Primitives.UniformGrid { Columns = 5, Margin = new Avalonia.Thickness(16) };
    foreach (var day in new[] { true, false })
        foreach (var code in new[] { 0, 1, 2, 3, 45, 53, 63, 65, 73, 95 })
        { var i = new WeatherIcon(40) { Margin = new Avalonia.Thickness(8) }; i.Set(code, day); g.Children.Add(i); }
    return (g, bb => bb.Weather);
});
Scene("09-pratinjau", flyout: (s, b) =>
{
    var model = new TaskModel(s);
    var g = model.Groups.First(x => x.Windows.Count > 1);
    var v = new PreviewView(s, g, true, s.Foreground);
    return (v, bb => (Control?)bb.ButtonFor(g) ?? bb);
});
Scene("10-menu", flyout: (s, b) =>
{
    var model = new TaskModel(s);
    var g = model.Groups.First(x => x.Windows.Count > 1);
    var v = new MenuView(g.Name, new[]
    {
        new MenuView.Item("open", L.T("Buka jendela baru", "New window"), () => { }),
        new MenuView.Item("unpin", L.T("Lepas dari bar", "Unpin from bar"), () => { }),
        MenuView.Sep,
        new MenuView.Item("close", L.T("Tutup semua jendela (2)", "Close all windows (2)"), () => { }, Danger: true),
    });
    return (v, bb => (Control?)bb.ButtonFor(g) ?? bb);
});

// File diseret ke ikon (kotak aksen), dan aplikasi lain yang minta perhatian (kapsul kuning).
Scene("11-seret-file", after: (s, b) =>
{
    var model = new TaskModel(s);
    var withWin = model.Groups.Where(x => x.Windows.Count > 0).ToList();
    var target = withWin.FirstOrDefault(x => x.Windows.All(w => w.Handle != s.Foreground)) ?? withWin.First();
    b.ButtonFor(target)!.DropTarget = true;
    var other = withWin.LastOrDefault(x => x != target && x.Windows.All(w => w.Handle != s.Foreground));
    if (other != null) ByteBar.Services.ShellEvents.RaiseFlash(other.Windows[0].Handle);
    for (int i = 0; i < 40; i++) Pump(1);
});

// Ikon tray aplikasi lain di bar, dan panel ikon yang tersembunyi.
Scene("12-ikon-tray", flyout: (s, b) =>
{
    var v = new TrayView(); v.SetIcons(b.TrayOverflow);
    return (v, bb => bb.Chevron);
});

// Saku: tiga file dititipkan di bar, panelnya terbuka.
var demoDir = Path.Combine(Path.GetTempPath(), "bytebar-demo");
string DemoFile(string folder, string name, long size)
{
    var d = Path.Combine(demoDir, folder);
    Directory.CreateDirectory(d);
    var f = Path.Combine(d, name);
    using (var fs = File.Create(f)) fs.SetLength(size);
    return f;
}
var shelfFiles = new[]
{
    DemoFile(L.T("Unduhan", "Downloads"), L.T("Proposal Klien Aetheria.pdf", "Aetheria client proposal.pdf"), 2_480_000),
    DemoFile(L.T("Gambar", "Pictures"), L.T("Foto tim di Bandung.jpg", "Team photo in Bandung.jpg"), 4_120_000),
    DemoFile(L.T("Dokumen", "Documents"), L.T("Anggaran 2027.xlsx", "Budget 2027.xlsx"), 86_000),
};
Scene("13-saku", setSettings: () => Settings.Current.Shelf = shelfFiles.ToList(), flyout: (s, b) =>
{
    var v = new ShelfView(s);
    return (v, bb => bb.Shelf);
});
// File sedang diseret ke Saku yang masih kosong.
Scene("14-saku-seret", after: (s, b) =>
{
    var set = typeof(BarView).GetMethod("SetFileDrag", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!;
    set.Invoke(b, new object[] { true });
    for (int i = 0; i < 20; i++) Pump(1);
    b.Shelf.DropTarget = true;
    for (int i = 0; i < 20; i++) Pump(1);
});
// Fokus berjalan: jam jadi hitung mundur, garis di bawah bar terisi, panel kalender menunjukkan sisanya.
FocusTimer.Simulate(25, 9.4);
Scene("15-fokus", flyout: (s, b) => { var v = new CalendarView(); v.Reset(); v.BuildFocus(); return (v, bb => bb.Clock); });
FocusTimer.Stop();
Scene("16-fokus-mulai", flyout: (s, b) => { var v = new CalendarView(); v.Reset(); v.BuildFocus(); return (v, bb => bb.Clock); });
// Lagu di bar saat kursor di atasnya: judul berganti jadi tombol putar.
Scene("17-lagu", after: (s, b) =>
{
    var f = typeof(NowPlayingButton).GetField("_ctl", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!;
    ((Spring)f.GetValue(b.NowPlaying)!).Snap(1);
    b.NowPlaying.InvalidateVisual();
    for (int i = 0; i < 10; i++) Pump(1);
});

SettingsWindow.Source = new DemoSource();
foreach (var page in new[] { "home", "look", "behavior", "about" })
{
    var def = new Settings { Pinned = Settings.Current.Pinned, FirstRunDone = true };
    foreach (var p in typeof(Settings).GetProperties().Where(p => p.CanWrite && p.CanRead)) p.SetValue(Settings.Current, p.GetValue(def));
    var sw = new SettingsWindow(page) { Width = 820, Height = 600 };
    sw.Show();
    Pump(6);
    sw.UpdateLayout();
    Pump(6);
    sw.CaptureRenderedFrame()?.Save(Path.Combine(outDir, "pengaturan-" + page + ".png"));
    sw.Close();
    Console.WriteLine("ok pengaturan-" + page);
}
