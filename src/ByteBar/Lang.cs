using System.Globalization;

namespace ByteBar;

/// <summary>
/// Bahasa tampilan. Byte Bar ditulis dalam dua bahasa langsung di tempat teksnya dipakai:
/// L.T("Indonesia", "English"). Pilihan "Otomatis" mengikuti bahasa Windows.
/// </summary>
public static class L
{
    public const string Auto = "Otomatis";
    public const string Id = "Indonesia";
    public const string En = "English";

    /// <summary>True kalau tampilan memakai bahasa Inggris.</summary>
    public static bool English
    {
        get
        {
            var v = Settings.Current.Language;
            if (v == En) return true;
            if (v == Id) return false;
            return SystemIsEnglish;
        }
    }

    private static bool? _sys;
    /// <summary>Bahasa Windows bukan Indonesia (atau Melayu), jadi bahasa Inggris lebih cocok.</summary>
    public static bool SystemIsEnglish
    {
        get
        {
            if (_sys is { } s) return s;
            var env = System.Environment.GetEnvironmentVariable("BYTEBAR_LANG");
            if (env == "id") return (_sys = false).Value;
            if (env == "en") return (_sys = true).Value;
            var two = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName;
            _sys = two != "id" && two != "ms";
            return _sys.Value;
        }
    }

    public static string T(string id, string en) => English ? en : id;

    /// <summary>Budaya untuk nama hari dan bulan.</summary>
    public static CultureInfo Culture => English ? Get("en-US") : Get("id-ID");

    private static CultureInfo Get(string name)
    {
        try { return CultureInfo.GetCultureInfo(name); } catch { return CultureInfo.InvariantCulture; }
    }
}
