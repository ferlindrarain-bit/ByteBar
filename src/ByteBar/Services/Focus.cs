using System;
using Avalonia.Threading;

namespace ByteBar.Services;

/// <summary>
/// Waktu fokus. Selama berjalan, bar sendiri menjadi penghitung waktunya: jam menunjukkan sisa
/// waktu dan garis tipis di bawah bar terisi pelan-pelan. Aplikasi yang minta perhatian ditahan
/// dulu dan baru ditandai setelah waktu fokus selesai.
/// </summary>
public static class FocusTimer
{
    public static readonly int[] Choices = { 15, 25, 50 };

    /// <summary>Jam yang dipakai. Bisa diganti untuk pratinjau dan uji.</summary>
    public static Func<DateTime> Now { get; set; } = TestClock();

    // Hanya untuk uji: BYTEBAR_TEST_FOCUS_SPEED=120 membuat satu menit fokus selesai dalam setengah detik.
    private static Func<DateTime> TestClock()
    {
        if (!double.TryParse(Environment.GetEnvironmentVariable("BYTEBAR_TEST_FOCUS_SPEED"), System.Globalization.NumberStyles.Float,
                System.Globalization.CultureInfo.InvariantCulture, out var k) || k <= 1)
            return () => DateTime.UtcNow;
        var t0 = DateTime.UtcNow;
        return () => t0 + TimeSpan.FromTicks((long)((DateTime.UtcNow - t0).Ticks * k));
    }

    public static bool Running { get; private set; }
    public static DateTime Started { get; private set; }
    public static DateTime Ends { get; private set; }
    public static int Minutes { get; private set; }

    /// <summary>Mulai, berhenti, atau selesai.</summary>
    public static event Action? Changed;
    /// <summary>Waktu habis dengan sendirinya (bukan dihentikan).</summary>
    public static event Action<int>? Finished;

    private static DispatcherTimer? _timer;

    public static TimeSpan Left => Running ? (Ends - Now() < TimeSpan.Zero ? TimeSpan.Zero : Ends - Now()) : TimeSpan.Zero;

    /// <summary>Seberapa jauh waktu fokus sudah berjalan, 0 sampai 1.</summary>
    public static double Progress
    {
        get
        {
            if (!Running) return 0;
            double total = (Ends - Started).TotalSeconds;
            return total <= 0 ? 1 : Math.Clamp((Now() - Started).TotalSeconds / total, 0, 1);
        }
    }

    /// <summary>Sisa waktu untuk jam di bar, misalnya 24:07.</summary>
    public static string LeftText
    {
        get
        {
            var l = Left;
            int s = (int)Math.Ceiling(l.TotalSeconds);
            return $"{s / 60}:{s % 60:00}";
        }
    }

    public static void Start(int minutes)
    {
        Minutes = minutes;
        Started = Now();
        Ends = Started.AddMinutes(minutes);
        Running = true;
        _timer ??= new DispatcherTimer(TimeSpan.FromSeconds(1), DispatcherPriority.Background, (_, _) => Tick());
        _timer.Start();
        Changed?.Invoke();
    }

    /// <summary>Tambah waktu ke fokus yang sedang berjalan.</summary>
    public static void Extend(int minutes)
    {
        if (!Running) { Start(minutes); return; }
        Ends = Ends.AddMinutes(minutes);
        Minutes += minutes;
        Changed?.Invoke();
    }

    public static void Stop()
    {
        if (!Running) return;
        Running = false;
        _timer?.Stop();
        Changed?.Invoke();
    }

    /// <summary>Untuk pratinjau: anggap fokus sudah berjalan sekian menit.</summary>
    public static void Simulate(int minutes, double elapsedMinutes)
    {
        var now = Now();
        Minutes = minutes;
        Started = now.AddMinutes(-elapsedMinutes);
        Ends = Started.AddMinutes(minutes);
        Running = true;
        Changed?.Invoke();
    }

    private static void Tick()
    {
        if (!Running) return;
        if (Now() < Ends) return;
        int m = Minutes;
        Running = false;
        _timer?.Stop();
        Changed?.Invoke();
        Finished?.Invoke(m);
    }
}
