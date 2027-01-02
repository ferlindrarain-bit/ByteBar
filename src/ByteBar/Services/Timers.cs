using System;
using System.Collections.Generic;
using Avalonia.Threading;

namespace ByteBar.Services;

/// <summary>Stopwatch (StopClock) untuk widget: mulai, jeda, putaran, ulang. Hanya di memori selama Byte Bar berjalan.</summary>
public static class StopClock
{
    private static DateTime _since;
    private static TimeSpan _before;
    public static bool Running { get; private set; }
    public static readonly List<TimeSpan> Laps = new();
    public static Func<DateTime> Now { get; set; } = () => DateTime.UtcNow;

    public static TimeSpan Elapsed => Running ? _before + (Now() - _since) : _before;

    public static void Toggle()
    {
        if (Running) { _before += Now() - _since; Running = false; }
        else { _since = Now(); Running = true; }
    }

    public static void Lap()
    {
        if (!Running) return;
        Laps.Insert(0, Elapsed);
        if (Laps.Count > 20) Laps.RemoveAt(Laps.Count - 1);
    }

    public static void Reset()
    {
        Running = false;
        _before = TimeSpan.Zero;
        Laps.Clear();
    }

    /// <summary>12:05,3 atau 1:02:05,3 (tanpa jam kalau belum sejam).</summary>
    public static string Format(TimeSpan t, bool tenths = true)
    {
        var s = t.TotalHours >= 1 ? $"{(int)t.TotalHours}:{t.Minutes:00}:{t.Seconds:00}" : $"{t.Minutes:00}:{t.Seconds:00}";
        return tenths ? s + L.Culture.NumberFormat.NumberDecimalSeparator + (t.Milliseconds / 100) : s;
    }
}

/// <summary>Hitung mundur untuk widget. Saat habis, Byte Bar memberi tahu seperti pengingat.</summary>
public static class Countdown
{
    public static bool Running { get; private set; }
    public static TimeSpan Length { get; private set; } = TimeSpan.FromMinutes(5);
    private static DateTime _ends;
    private static TimeSpan _paused;
    public static bool Paused => !Running && _paused > TimeSpan.Zero;
    public static Func<DateTime> Now { get; set; } = () => DateTime.UtcNow;
    /// <summary>Waktunya habis.</summary>
    public static event Action<TimeSpan>? Finished;
    public static event Action? Changed;
    private static DispatcherTimer? _timer;

    public static TimeSpan Left => Running ? (_ends - Now() > TimeSpan.Zero ? _ends - Now() : TimeSpan.Zero) : Paused ? _paused : Length;
    public static double Progress => Length.TotalSeconds <= 0 ? 0 : 1 - Left.TotalSeconds / Length.TotalSeconds;

    public static void Set(TimeSpan length)
    {
        if (length <= TimeSpan.Zero || length > TimeSpan.FromHours(24)) return;
        Length = length;
        Running = false;
        _paused = TimeSpan.Zero;
        Changed?.Invoke();
    }

    public static void Toggle()
    {
        if (Running) { _paused = Left; Running = false; _timer?.Stop(); }
        else
        {
            _ends = Now() + (Paused ? _paused : Length);
            _paused = TimeSpan.Zero;
            Running = true;
            Watch();
        }
        Changed?.Invoke();
    }

    public static void Reset()
    {
        Running = false;
        _paused = TimeSpan.Zero;
        _timer?.Stop();
        Changed?.Invoke();
    }

    /// <summary>Dipanggil tiap detik selama berjalan; juga bisa dipanggil uji.</summary>
    public static void Check()
    {
        if (!Running || Now() < _ends) return;
        Running = false;
        _timer?.Stop();
        Changed?.Invoke();
        Finished?.Invoke(Length);
    }

    private static void Watch()
    {
        try
        {
            _timer ??= new DispatcherTimer(TimeSpan.FromMilliseconds(500), DispatcherPriority.Background, (_, _) => Check());
            _timer.Start();
        }
        catch { /* tanpa dispatcher (uji): Check dipanggil manual */ }
    }

    public static string Format(TimeSpan t)
    {
        int s = (int)Math.Ceiling(t.TotalSeconds);
        return s >= 3600 ? $"{s / 3600}:{s / 60 % 60:00}:{s % 60:00}" : $"{s / 60:00}:{s % 60:00}";
    }
}
