using Avalonia.Media;

namespace ByteBar;

/// <summary>
/// Warna Byte Bar. Arahnya: perangkat keras hitam ala Byte. Badan hitam pekat, garis rambut tipis,
/// teks putih tulang yang sedikit hangat. Warna aksen dipakai hemat, hanya untuk tanda "nyala",
/// dan secara bawaan mengikuti warna aksen Windows supaya terasa menyatu.
/// </summary>
public static class Tone
{
    /// <summary>Hitam badan bar dan panel.</summary>
    public static readonly Color Ink = Color.Parse("#000000");
    /// <summary>Pelat yang sedikit terangkat: aplikasi aktif, ubin, sorotan.</summary>
    public static readonly Color Graphite = Color.Parse("#1C1C1E");
    /// <summary>Putih tulang untuk teks dan ikon utama.</summary>
    public static readonly Color Bone = Color.Parse("#EDEDE8");
    /// <summary>Abu hangat untuk teks kedua.</summary>
    public static readonly Color Ash = Color.Parse("#8C8C87");

    public static readonly Color Mint = Color.Parse("#7DDC9A");
    public static readonly Color Text = Bone;
    public static readonly Color Muted = Ash;
    public static readonly Color Card = Graphite;
    public static readonly Color Panel = Ink;
    public static readonly Color Danger = Color.Parse("#FF6B6B");

    /// <summary>Garis rambut di atas hitam.</summary>
    public static Color Hair(double a = 0.1) => WithAlpha(Bone, a);

    public const string FollowWindows = "Ikuti Windows";

    public static readonly (string name, string hex)[] Accents =
    {
        (FollowWindows, ""), ("Biru", "#5AB2FF"), ("Hijau", "#7DDC9A"), ("Kuning", "#F5C84B"), ("Koral", "#FF8A73"), ("Ungu", "#B79CFF"),
    };

    /// <summary>Nama warna untuk ditampilkan, dalam bahasa yang dipilih.</summary>
    public static string AccentLabel(string name) => name switch
    {
        FollowWindows => L.T(FollowWindows, "Match Windows"),
        "Biru" => L.T("Biru", "Blue"),
        "Hijau" => L.T("Hijau", "Green"),
        "Kuning" => L.T("Kuning", "Yellow"),
        "Koral" => L.T("Koral", "Coral"),
        "Ungu" => L.T("Ungu", "Purple"),
        _ => name,
    };

    private static Color? _win;
    /// <summary>Warna aksen Windows, dibuat sedikit lebih terang supaya terbaca di atas hitam.</summary>
    public static Color WindowsAccent
    {
        get
        {
            if (_win is { } c) return c;
            Color v = Color.Parse("#5AB2FF");
#if WINDOWS
            try
            {
                using var k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\DWM");
                if (k?.GetValue("AccentColor") is int abgr)
                {
                    var raw = Color.FromRgb((byte)(abgr & 0xFF), (byte)((abgr >> 8) & 0xFF), (byte)((abgr >> 16) & 0xFF));
                    // Aksen Windows biasanya gelap (misalnya #0078D4). Terangkan sampai cukup kontras di atas hitam.
                    double lum = (0.2126 * raw.R + 0.7152 * raw.G + 0.0722 * raw.B) / 255;
                    v = lum < 0.5 ? Mix(raw, Colors.White, System.Math.Clamp(0.55 - lum, 0.15, 0.5)) : raw;
                }
            }
            catch { }
#endif
            _win = v;
            return v;
        }
    }

    /// <summary>Panggil saat Windows mengabarkan warna aksennya berubah.</summary>
    public static void ResetWindowsAccent() => _win = null;

    public static Color Accent
    {
        get
        {
            var cur = Settings.Current;
            if (cur.ByteLink && cur.FollowByteTheme && cur.ByteAccent.Length == 7 && Color.TryParse(cur.ByteAccent, out var fromByte)) return fromByte;
            var name = cur.Accent;
            foreach (var (n, h) in Accents)
                if (n == name) return h.Length == 0 ? WindowsAccent : Color.Parse(h);
            return WindowsAccent;
        }
    }

    /// <summary>Warna dasar bar dan widget: hitam, atau warna gelap dari tema.</summary>
    public static Color Surface
    {
        get
        {
            var t = Settings.Current.BarTint;
            if (string.IsNullOrEmpty(t) || !Color.TryParse(t, out var c)) return Ink;
            return Color.FromRgb(c.R, c.G, c.B);
        }
    }

    /// <summary>Pilihan warna dasar bar. Semuanya gelap supaya teks putih tulang tetap terbaca.</summary>
    public static readonly (string hex, string id, string en)[] Tints =
    {
        ("", "Hitam", "Black"), ("#12151F", "Malam", "Midnight"), ("#1B1B1F", "Grafit", "Graphite"),
        ("#1C1511", "Kopi", "Espresso"), ("#0F1A15", "Hutan", "Forest"), ("#1A1022", "Anggur", "Plum"),
    };

    /// <summary>Aksen yang lebih terang, untuk teks dan garis di atas latar gelap.</summary>
    public static Color AccentLight => Mix(Accent, Colors.White, 0.25);

    /// <summary>Teks yang terbaca di atas isian aksen.</summary>
    public static Color OnAccent => (0.2126 * Accent.R + 0.7152 * Accent.G + 0.0722 * Accent.B) / 255 > 0.55 ? Ink : Colors.White;

    public static Color Mix(Color a, Color b, double t) => Color.FromArgb(
        (byte)(a.A + (b.A - a.A) * t), (byte)(a.R + (b.R - a.R) * t), (byte)(a.G + (b.G - a.G) * t), (byte)(a.B + (b.B - a.B) * t));

    public static Color WithAlpha(Color c, double a) => Color.FromArgb((byte)System.Math.Clamp(a * 255, 0, 255), c.R, c.G, c.B);

    public static IBrush B(Color c) => new SolidColorBrush(c);
    public static IBrush B(string hex) => new SolidColorBrush(Color.Parse(hex));
}
