using System;

namespace ByteBar;

/// <summary>
/// Pegas sederhana (massa 1) untuk animasi yang lembut. Kalau tujuannya berubah di tengah
/// jalan, kecepatan yang ada tetap dibawa, jadi gerakan tidak patah atau mulai dari nol lagi.
/// </summary>
public sealed class Spring
{
    public double Value, Velocity, Target;
    private double _k = 160, _c = 24;
    /// <summary>Batas dianggap diam (dalam satuan nilai).</summary>
    public double Epsilon { get; init; } = 0.02;
    /// <summary>Jeda sebelum mulai bergerak, dalam detik.</summary>
    public double Delay;

    public Spring(double v) { Value = Target = v; }

    /// <summary>
    /// Atur tujuan. response = kira-kira lama satu ayunan (detik); dampingRatio 1 = tanpa pantulan,
    /// di bawah 1 = sedikit memantul.
    /// </summary>
    public void Set(double target, double response, double dampingRatio, double delay = 0)
    {
        Target = target;
        double w = 2 * Math.PI / Math.Max(0.05, response);
        _k = w * w;
        _c = 2 * dampingRatio * w;
        Delay = delay;
    }

    public void Snap(double v) { Value = Target = v; Velocity = 0; Delay = 0; }

    public bool AtRest => Value == Target && Velocity == 0;

    /// <summary>Maju sejauh dt detik. Mengembalikan true kalau masih bergerak.</summary>
    public bool Step(double dt)
    {
        if (AtRest) return false;
        if (Delay > 0)
        {
            Delay -= dt;
            if (Delay > 0) return true;
            dt = -Delay;
            Delay = 0;
        }
        const double maxH = 1.0 / 240;
        int n = Math.Max(1, (int)Math.Ceiling(dt / maxH));
        double h = dt / n;
        for (int i = 0; i < n; i++)
        {
            double a = -_k * (Value - Target) - _c * Velocity;
            Velocity += a * h;
            Value += Velocity * h;
        }
        if (Math.Abs(Value - Target) < Epsilon && Math.Abs(Velocity) < Epsilon * 8)
        {
            Value = Target;
            Velocity = 0;
            return false;
        }
        return true;
    }
}
