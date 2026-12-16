using System;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Avalonia.Media;
using Avalonia.Threading;
using ByteBar.Services;

namespace ByteBar;

public partial class App : Application
{
    public Shell? Shell { get; private set; }
    public ISystemSource? Source { get; private set; }
    private SettingsWindow? _settings;
    private IClassicDesktopStyleApplicationLifetime? _desk;
    private bool _quitting;

    public override void Initialize() => AvaloniaXamlLoader.Load(this);

    public override void OnFrameworkInitializationCompleted()
    {
        CrashLog.InstallUi();
        Settings.Load();
        ApplyAccent();
        Settings.Changed += () => Dispatcher.UIThread.Post(ApplyAccent);

        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desk)
        {
            _desk = desk;
            desk.ShutdownMode = ShutdownMode.OnExplicitShutdown;
#if WINDOWS
            var src = new WindowsSource();
#else
            var src = new DemoSource();
#endif
            Source = src;
            FirstRunPins(src);
            src.Start();
            SettingsWindow.Source = src;
            Shell = new Shell(src) { OpenSettings = () => OpenSettings(), OpenSettingsAt = p => OpenSettings(p), Quit = Quit };
            Shell.Start();
#if WINDOWS
            TaskbarHider.Apply(Settings.Current.HideWindowsTaskbar);
            Settings.Changed += () => Dispatcher.UIThread.Post(() => { if (!_quitting) TaskbarHider.Apply(Settings.Current.HideWindowsTaskbar); });
            StartupManager.RefreshPathIfEnabled();
#endif
            Hotkey.Start(() => Dispatcher.UIThread.Post(() => Shell?.ToggleLauncher()));
            desk.Exit += (_, _) => Cleanup();

            if (!Settings.Current.FirstRunDone)
            {
                Settings.Current.FirstRunDone = true;
                Settings.Save();
                Dispatcher.UIThread.Post(() => OpenSettings("home"), DispatcherPriority.Background);
            }
        }
        base.OnFrameworkInitializationCompleted();
    }

    /// <summary>Pertama kali dipakai: ambil aplikasi yang disematkan di taskbar Windows.</summary>
    private static void FirstRunPins(ISystemSource src)
    {
        var s = Settings.Current;
        if (s.PinsImported) return;
        s.PinsImported = true;
        if (s.Pinned.Count == 0)
        {
#if WINDOWS
            s.Pinned.AddRange(PinImport.FromWindowsTaskbar());
#else
            s.Pinned.AddRange(DemoSource.DefaultPins());
#endif
        }
        Settings.Save();
    }

    public void OpenSettings(string page = "home")
    {
        if (_settings == null)
        {
            _settings = new SettingsWindow(page) { OnTryStart = () => Shell?.ToggleLauncher(Shell.PrimaryBar) };
            _settings.Closed += (_, _) => _settings = null;
            _settings.Show();
        }
        else _settings.Go(page);
        _settings.Activate();
    }

    /// <summary>Warna aksen yang dipilih dipakai di semua jendela.</summary>
    private void ApplyAccent()
    {
        var a = Tone.Accent;
        var light = Tone.AccentLight;
        var hover = Tone.Mix(a, Colors.White, 0.15);
        var dark = Tone.Mix(a, Colors.Black, 0.12);
        var soft = Tone.Mix(a, Tone.Graphite, 0.8);
        var r = Resources;
        r["SystemAccentColor"] = a;
        r["SystemAccentColorLight1"] = hover;
        r["SystemAccentColorLight2"] = light;
        r["SystemAccentColorDark1"] = dark;
        void B(string key, Color c) => r[key] = new SolidColorBrush(c);
        B("AccentBrush", a); B("AccentLightBrush", light); B("AccentHoverBrush", hover); B("AccentDarkBrush", dark); B("AccentSoftBrush", soft); B("AccentSoftHoverBrush", Tone.Mix(a, Tone.Graphite, 0.7));
        B("ToggleSwitchFillOn", a); B("ToggleSwitchFillOnPointerOver", hover); B("ToggleSwitchFillOnPressed", dark);
        B("SliderTrackValueFill", a); B("SliderTrackValueFillPointerOver", hover); B("SliderTrackValueFillPressed", dark);
        B("SliderThumbBackground", light); B("SliderThumbBackgroundPointerOver", Tone.Mix(a, Colors.White, 0.5)); B("SliderThumbBackgroundPressed", hover);
    }

    public void Quit()
    {
        if (_quitting) return;
        _quitting = true;
        Cleanup();
        _desk?.Shutdown();
    }

    private void Cleanup()
    {
        try { Shell?.Shutdown(); } catch (Exception ex) { CrashLog.Write("Menutup bar", ex); }
#if WINDOWS
        TaskbarHider.Restore();
#endif
        try { Source?.Dispose(); } catch { }
    }
}
