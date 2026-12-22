using System;
using Avalonia.Controls;

namespace ByteBar.Views;

/// <summary>
/// Dasar kontrol yang bergerak dengan pegas. Bingkai diminta dari jendela hanya selama ada yang bergerak,
/// jadi saat diam tidak memakai tenaga.
/// </summary>
public abstract class AnimControl : Control
{
    private static bool _enabled = true;
    private static bool _winOff;
    private static DateTime _winAt;

    /// <summary>
    /// False untuk alat pratinjau, saat gerak dimatikan di Pengaturan Byte Bar, atau saat Windows diatur
    /// tanpa efek animasi (Aksesibilitas > Efek visual). Semua gerak lalu langsung sampai tujuan.
    /// </summary>
    public static bool AnimationsEnabled
    {
        get => _enabled && Settings.Current.Motion != "Mati" && !WindowsAnimationsOff();
        set => _enabled = value;
    }

    private static bool WindowsAnimationsOff()
    {
#if WINDOWS
        if ((DateTime.UtcNow - _winAt).TotalSeconds > 10)
        {
            _winAt = DateTime.UtcNow;
            try { _winOff = SystemParametersInfo(0x1042, 0, out int on, 0) && on == 0; } catch { _winOff = false; }
        }
#endif
        return _winOff;
    }

#if WINDOWS
    [System.Runtime.InteropServices.DllImport("user32.dll")]
    private static extern bool SystemParametersInfo(uint action, uint param, out int value, uint winIni);
#endif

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
