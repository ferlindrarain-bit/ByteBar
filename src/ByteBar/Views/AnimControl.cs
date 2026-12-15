using System;
using Avalonia.Controls;

namespace ByteBar.Views;

/// <summary>
/// Dasar kontrol yang bergerak dengan pegas. Bingkai diminta dari jendela hanya selama ada yang bergerak,
/// jadi saat diam tidak memakai tenaga.
/// </summary>
public abstract class AnimControl : Control
{
    /// <summary>False untuk alat pratinjau: semua gerak langsung sampai tujuan.</summary>
    public static bool AnimationsEnabled { get; set; } = true;

    private bool _running;
    private TimeSpan _last;

    /// <summary>Mulai (atau lanjutkan) gerak.</summary>
    protected void Kick()
    {
        if (!AnimationsEnabled)
        {
            for (int i = 0; i < 2000 && Step(1 / 60.0); i++) { }
            OnFrameDone();
            InvalidateVisual();
            return;
        }
        if (_running) return;
        var tl = TopLevel.GetTopLevel(this);
        if (tl == null)
        {
            for (int i = 0; i < 2000 && Step(1 / 60.0); i++) { }
            OnFrameDone();
            InvalidateVisual();
            return;
        }
        _running = true;
        _last = TimeSpan.Zero;
        tl.RequestAnimationFrame(Frame);
    }

    private void Frame(TimeSpan t)
    {
        double dt = _last == TimeSpan.Zero ? 1 / 60.0 : Math.Clamp((t - _last).TotalSeconds, 0.001, 0.05);
        _last = t;
        bool more = Step(dt);
        OnFrameDone();
        InvalidateVisual();
        var tl = TopLevel.GetTopLevel(this);
        if (more && tl != null) tl.RequestAnimationFrame(Frame);
        else _running = false;
    }

    /// <summary>Maju satu langkah. Kembalikan true kalau masih ada yang bergerak.</summary>
    protected abstract bool Step(double dt);
    protected virtual void OnFrameDone() { }

    /// <summary>Lama gerak (detik) dikali gaya gerak pilihan pengguna.</summary>
    protected static double T(double seconds) => seconds * Settings.Current.MotionScale;
}
