using System;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Animation;
using Avalonia.Animation.Easings;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Styling;

namespace ByteBar.Views;

/// <summary>
/// Gerak kecil yang dipakai di banyak tempat. Semuanya mengikuti gaya gerak pilihan pengguna,
/// dan tidak bergerak sama sekali kalau gerak dimatikan (di Pengaturan atau di Windows).
/// </summary>
public static class Motion
{
    public static bool On => AnimControl.AnimationsEnabled;

    private static TimeSpan Ms(double ms) => TimeSpan.FromMilliseconds(ms * Settings.Current.MotionScale);

    /// <summary>Muncul pelan dari sedikit di bawah (misalnya daftar hasil yang baru).</summary>
    public static void Rise(Control c, double dy = 8, double ms = 180)
    {
        if (!On) return;
        var t = new TranslateTransform(0, dy);
        c.RenderTransform = t;
        c.Opacity = 0;
        c.Transitions = new Transitions
        {
            new DoubleTransition { Property = Visual.OpacityProperty, Duration = Ms(ms), Easing = new CubicEaseOut() },
        };
        t.Transitions = new Transitions
        {
            new DoubleTransition { Property = TranslateTransform.YProperty, Duration = Ms(ms * 1.3), Easing = new CubicEaseOut() },
        };
        Avalonia.Threading.Dispatcher.UIThread.Post(() => { c.Opacity = 1; t.Y = 0; }, Avalonia.Threading.DispatcherPriority.Render);
    }

    /// <summary>Geser masuk dari samping (misalnya ganti bulan di kalender). dir = 1 dari kanan, -1 dari kiri.</summary>
    public static void SlideIn(Control c, int dir, double dx = 18, double ms = 220)
    {
        if (!On) return;
        var t = new TranslateTransform(dir * dx, 0);
        c.RenderTransform = t;
        c.Opacity = 0.2;
        c.Transitions = new Transitions
        {
            new DoubleTransition { Property = Visual.OpacityProperty, Duration = Ms(ms), Easing = new CubicEaseOut() },
        };
        t.Transitions = new Transitions
        {
            new DoubleTransition { Property = TranslateTransform.XProperty, Duration = Ms(ms * 1.2), Easing = new CubicEaseOut() },
        };
        Avalonia.Threading.Dispatcher.UIThread.Post(() => { c.Opacity = 1; t.X = 0; }, Avalonia.Threading.DispatcherPriority.Render);
    }

    /// <summary>Goyang kecil seperti lonceng berbunyi.</summary>
    public static async void Ring(Control c, int times = 2)
    {
        if (!On) return;
        c.RenderTransformOrigin = new RelativePoint(0.5, 0.15, RelativeUnit.Relative);
        c.RenderTransform = new RotateTransform(0);
        var a = new Animation
        {
            Duration = TimeSpan.FromMilliseconds(760),
            IterationCount = new IterationCount((ulong)Math.Max(1, times)),
            Easing = new SineEaseInOut(),
            Children =
            {
                Frame(0, 0), Frame(0.15, 16), Frame(0.3, -13), Frame(0.45, 9), Frame(0.6, -5), Frame(0.75, 2), Frame(1, 0),
            },
        };
        try { await a.RunAsync(c); } catch { }
    }

    private static KeyFrame Frame(double cue, double angle) => new()
    {
        Cue = new Cue(cue),
        Setters = { new Setter(RotateTransform.AngleProperty, angle) },
    };

    /// <summary>Lingkaran yang membesar lalu memudar di belakang ikon, sekali.</summary>
    public static async void Pulse(Border ring)
    {
        if (!On) return;
        ring.RenderTransformOrigin = RelativePoint.Center;
        ring.RenderTransform = new ScaleTransform(1, 1);
        var a = new Animation
        {
            Duration = TimeSpan.FromMilliseconds(1100),
            IterationCount = new IterationCount(2),
            Easing = new CubicEaseOut(),
            Children =
            {
                new KeyFrame { Cue = new Cue(0), Setters = { new Setter(ScaleTransform.ScaleXProperty, 1d), new Setter(ScaleTransform.ScaleYProperty, 1d), new Setter(Visual.OpacityProperty, 0.55) } },
                new KeyFrame { Cue = new Cue(1), Setters = { new Setter(ScaleTransform.ScaleXProperty, 1.9d), new Setter(ScaleTransform.ScaleYProperty, 1.9d), new Setter(Visual.OpacityProperty, 0d) } },
            },
        };
        try { await a.RunAsync(ring); } catch { }
        ring.Opacity = 0;
    }

    /// <summary>Pudar lalu mengecil tingginya, lalu jalankan done (misalnya catatan yang dicentang).</summary>
    public static async void FadeAway(Control c, Action done, double ms = 320)
    {
        if (!On) { done(); return; }
        var h = c.Bounds.Height;
        c.Transitions = new Transitions
        {
            new DoubleTransition { Property = Visual.OpacityProperty, Duration = Ms(ms * 0.7), Easing = new CubicEaseOut() },
            new DoubleTransition { Property = Layoutable.HeightProperty, Duration = Ms(ms), Easing = new CubicEaseInOut() },
        };
        c.Height = h;
        await Task.Delay(Ms(380));
        c.Opacity = 0;
        c.Height = 0;
        await Task.Delay(Ms(ms + 30));
        done();
    }

    /// <summary>Lebar yang berubah pelan (misalnya batang pemakaian prosesor).</summary>
    public static void SmoothWidth(Control c, double ms = 450)
    {
        if (!On || c.Transitions != null) return;
        c.Transitions = new Transitions { new DoubleTransition { Property = Layoutable.WidthProperty, Duration = Ms(ms), Easing = new CubicEaseOut() } };
    }
}
