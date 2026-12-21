using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using Avalonia.Threading;

namespace ByteBar.Services;

/// <summary>Satu pengingat yang dipasang dari Start. Waktunya disimpan dalam UTC.</summary>
public sealed class Reminder
{
    public DateTime When { get; set; }
    public string Text { get; set; } = "";
}

/// <summary>
/// Membaca kalimat pengingat dari kotak cari Start, misalnya "ingatkan 10 menit lagi angkat jemuran",
/// "ingatkan jam 15.30 rapat", "ingatkan besok jam 7 bayar listrik", "timer 5 menit" atau "remind me in 20 min to call mom".
/// </summary>
public static class ReminderParser
{
    private const RegexOptions O = RegexOptions.IgnoreCase | RegexOptions.CultureInvariant;

    private static readonly Regex Prefix = new(@"^\s*(?<p>ingatkan|ingetin|ingatin|pengingat|remind(?:\s+me)?|timer|alarm)(?=\s|$)(?:\s+(?:aku|saya|gue|me)(?=\s|$))?", O);
    private static readonly Regex Rel = new(@"(?:\b(?:dalam|in)\s+)?(?<n>\d+(?:[.,]\d+)?)\s*(?<u>detik|dtk|seconds?|secs?|menit|mnt|minutes?|mins?|jam|hours?|hrs?|hari|days?|d|h|m|s|j)\b(?:\s+lagi)?", O);
    private static readonly Regex Abs = new(@"(?:\b(?:jam|pukul|pkl|at)\s*|@\s*)(?<h>\d{1,2})(?:[.:](?<mi>\d{2}))?(?:\s*(?<ap>am|pm|pagi|siang|sore|malam))?\b", O);
    private static readonly Regex Bare = new(@"\b(?<h>\d{1,2})(?:(?:[.:](?<mi>\d{2}))(?:\s*(?<ap>am|pm|pagi|siang|sore|malam))?|\s*(?<ap>am|pm))\b", O);
    private static readonly Regex Tomorrow = new(@"\b(besok|tomorrow)\b", O);
    private static readonly Regex Lead = new(@"^(?:\s*(?:untuk|buat|utk|to|that|supaya|agar|biar|kalau|soal|tentang|about|lagi|[:,\-–]))+\s*", O);

    public const int MaxDays = 30;

    /// <summary>Kalau q adalah kalimat pengingat, beri waktunya (waktu lokal) dan isinya.</summary>
    public static bool TryParse(string q, DateTime now, out DateTime when, out string text, out bool isTimer)
    {
        when = default; text = ""; isTimer = false;
        if (string.IsNullOrWhiteSpace(q) || q.Length > 200) return false;
        var pm = Prefix.Match(q);
        if (!pm.Success) return false;
        isTimer = pm.Groups["p"].Value.ToLowerInvariant() is "timer" or "alarm";
        var rest = q[pm.Length..];

        bool tomorrow = Tomorrow.IsMatch(rest);
        rest = Tomorrow.Replace(rest, " ");

        var rels = Rel.Matches(rest);
        if (rels.Count > 0)
        {
            double secs = 0;
            foreach (Match m in rels)
            {
                if (!double.TryParse(m.Groups["n"].Value.Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out var n)) return false;
                secs += n * UnitSeconds(m.Groups["u"].Value.ToLowerInvariant());
            }
            if (secs < 1 || secs > MaxDays * 86400.0) return false;
            when = now.AddSeconds(Math.Round(secs));
            if (tomorrow) when = when.AddDays(1);
            rest = Rel.Replace(rest, " ");
        }
        else
        {
            var m = Abs.Match(rest);
            if (!m.Success) m = Bare.Match(rest);
            if (!m.Success)
            {
                // "ingatkan besok bayar listrik" tanpa jam: besok pukul 09.00.
                if (!tomorrow) return false;
                when = now.Date.AddDays(1).AddHours(9);
                return Finish(rest, out text);
            }
            int h = int.Parse(m.Groups["h"].Value, CultureInfo.InvariantCulture);
            int mi = m.Groups["mi"].Success ? int.Parse(m.Groups["mi"].Value, CultureInfo.InvariantCulture) : 0;
            var ap = m.Groups["ap"].Success ? m.Groups["ap"].Value.ToLowerInvariant() : "";
            if (mi > 59 || h > 24) return false;
            if (h == 24) h = 0;
            bool fixedHalf = ap.Length > 0;
            switch (ap)
            {
                case "am": case "pagi": if (h > 12) return false; if (h == 12) h = 0; break;
                case "pm": case "sore": if (h > 12) return false; if (h < 12) h += 12; break;
                case "siang": if (h > 12) return false; if (h < 11) h += 12; break;
                case "malam": if (h > 12) return false; if (h == 12) h = 0; else if (h >= 5) h += 12; break;
            }
            var day = now.Date.AddDays(tomorrow ? 1 : 0);
            var candidates = new List<DateTime> { day.AddHours(h).AddMinutes(mi) };
            // "jam 5" tanpa keterangan di sore hari berarti jam 17, bukan jam 5 besok pagi.
            if (!fixedHalf && h < 12 && !tomorrow) candidates.Add(day.AddHours(h + 12).AddMinutes(mi));
            if (!tomorrow) candidates.Add(day.AddDays(1).AddHours(h).AddMinutes(mi));
            var pick = candidates.Where(c => c > now).OrderBy(c => c).FirstOrDefault();
            if (pick == default) return false;
            when = pick;
            rest = rest.Remove(m.Index, m.Length).Insert(m.Index, " ");
        }

        return Finish(rest, out text);
    }

    private static bool Finish(string rest, out string text)
    {
        text = Regex.Replace(rest, @"\s+", " ").Trim();
        text = Lead.Replace(text, "");
        text = Regex.Replace(text, @"\s+(lagi)$", "", O).Trim().TrimEnd('.', ',', '!', ' ');
        if (text.Length > 80) text = text[..80].TrimEnd();
        if (text.Length > 0) text = char.ToUpper(text[0], CultureInfo.CurrentCulture) + text[1..];
        return true;
    }

    private static double UnitSeconds(string u) => u switch
    {
        "detik" or "dtk" or "second" or "seconds" or "sec" or "secs" or "s" => 1,
        "menit" or "mnt" or "minute" or "minutes" or "min" or "mins" or "m" => 60,
        "jam" or "hour" or "hours" or "hr" or "hrs" or "h" or "j" => 3600,
        _ => 86400,
    };
}

/// <summary>Pengingat yang sedang menunggu. Disimpan di pengaturan, jadi tetap ada setelah komputer dinyalakan ulang.</summary>
public static class Reminders
{
    public static event Action? Changed;
    /// <summary>Pengingat sampai waktunya. Kalau terlewat (komputer mati atau Byte Bar tertutup), Late bernilai true.</summary>
    public static event Action<IReadOnlyList<Reminder>, bool>? Due;
    public static event Action<Reminder>? Added;

    private static DispatcherTimer? _timer;

    public static IReadOnlyList<Reminder> All =>
        Settings.Current.Reminders.OrderBy(r => r.When).ToList();

    public static void Start()
    {
        // Yang sudah lewat lebih dari sehari dibuang diam-diam; sisanya diberi tahu sebagai terlewat.
        var list = Settings.Current.Reminders;
        int before = list.Count;
        list.RemoveAll(r => r == null || DateTime.UtcNow - r.When > TimeSpan.FromDays(1));
        if (list.Count != before) Settings.Save(false);
        Check();
        Arm();
    }

    public static Reminder Add(DateTime localWhen, string text)
    {
        var r = new Reminder { When = localWhen.ToUniversalTime(), Text = text };
        Settings.Current.Reminders.Add(r);
        // Batasi jumlahnya supaya file pengaturan tetap kecil.
        while (Settings.Current.Reminders.Count > 50) Settings.Current.Reminders.Remove(Settings.Current.Reminders.OrderBy(x => x.When).Last());
        Settings.Save(false);
        Arm();
        Changed?.Invoke();
        Added?.Invoke(r);
        return r;
    }

    public static void Remove(Reminder r)
    {
        if (!Settings.Current.Reminders.Remove(r)) return;
        Settings.Save(false);
        Arm();
        Changed?.Invoke();
    }

    private static void Arm()
    {
        _timer ??= new DispatcherTimer(TimeSpan.FromSeconds(1), DispatcherPriority.Background, (_, _) => Check());
        if (Settings.Current.Reminders.Count > 0) _timer.Start(); else _timer.Stop();
    }

    private static void Check()
    {
        var now = DateTime.UtcNow;
        var due = Settings.Current.Reminders.Where(r => r.When <= now).OrderBy(r => r.When).ToList();
        if (due.Count == 0) return;
        foreach (var r in due) Settings.Current.Reminders.Remove(r);
        Settings.Save(false);
        Arm();
        bool late = due.Any(r => now - r.When > TimeSpan.FromMinutes(2));
        Changed?.Invoke();
        Due?.Invoke(due, late);
    }

    /// <summary>"16.35", "besok 07.00", atau "Sen 22 Des 07.00".</summary>
    public static string WhenText(DateTime localWhen, DateTime now)
    {
        var t = localWhen.ToString("HH:mm", L.Culture);
        if (localWhen.Date == now.Date) return t;
        if (localWhen.Date == now.Date.AddDays(1)) return L.T("besok " + t, "tomorrow " + t);
        return localWhen.ToString("ddd d MMM", L.Culture) + " " + t;
    }

    /// <summary>"10 menit lagi", "2 jam 5 menit lagi".</summary>
    public static string InText(TimeSpan d)
    {
        if (d < TimeSpan.Zero) d = TimeSpan.Zero;
        int mins = (int)Math.Round(d.TotalMinutes);
        if (d.TotalSeconds < 60) { int s = Math.Max(1, (int)Math.Round(d.TotalSeconds)); return L.T($"{s} detik lagi", $"in {s} sec"); }
        if (mins < 60) return L.T($"{mins} menit lagi", $"in {mins} min");
        int h = mins / 60, m = mins % 60;
        if (h >= 48) return L.T($"{(int)Math.Round(d.TotalDays)} hari lagi", $"in {(int)Math.Round(d.TotalDays)} days");
        return m == 0 ? L.T($"{h} jam lagi", $"in {h} h") : L.T($"{h} jam {m} menit lagi", $"in {h} h {m} min");
    }
}

/// <summary>Ubah satuan di kotak cari Start, misalnya "5 km ke mil", "100 f to c", "2 kg ke lb", "1,5 jam ke menit".</summary>
public static class Units
{
    private sealed record U(string Cat, double F, string Sym);

    private static readonly Dictionary<string, U> Map = Build();

    private static Dictionary<string, U> Build()
    {
        var d = new Dictionary<string, U>(StringComparer.OrdinalIgnoreCase);
        void A(string cat, double f, string sym, params string[] names) { var u = new U(cat, f, sym); d[sym] = u; foreach (var n in names) d[n] = u; }
        // Panjang (meter)
        A("len", 0.001, "mm", "milimeter", "millimeter", "millimeters");
        A("len", 0.01, "cm", "sentimeter", "centimeter", "centimeters");
        A("len", 1, "m", "meter", "meters", "metre", "metres");
        A("len", 1000, "km", "kilometer", "kilometers", "kilo meter");
        A("len", 0.0254, "inci", "in", "inch", "inches", "\"");
        A("len", 0.3048, "kaki", "ft", "feet", "foot");
        A("len", 0.9144, "yard", "yd", "yards");
        A("len", 1609.344, "mil", "mi", "mile", "miles");
        // Berat (gram)
        A("mass", 0.001, "mg", "miligram", "milligram");
        A("mass", 1, "g", "gr", "gram", "grams");
        A("mass", 100, "ons");
        A("mass", 1000, "kg", "kilo", "kilogram", "kilograms");
        A("mass", 1e6, "ton", "tons", "tonne");
        A("mass", 28.349523125, "oz", "ounce", "ounces");
        A("mass", 453.59237, "lb", "lbs", "pound", "pounds");
        // Isi (liter)
        A("vol", 0.001, "ml", "mililiter", "milliliter", "cc");
        A("vol", 1, "liter", "l", "litre", "liters", "litres");
        A("vol", 3.785411784, "galon", "gal", "gallon", "gallons");
        A("vol", 0.2365882365, "cup", "cups", "gelas");
        // Waktu (detik)
        A("time", 1, "detik", "s", "sec", "secs", "second", "seconds", "dtk");
        A("time", 60, "menit", "min", "mins", "minute", "minutes", "mnt");
        A("time", 3600, "jam", "h", "hour", "hours", "hr", "hrs");
        A("time", 86400, "hari", "d", "day", "days");
        A("time", 604800, "minggu", "week", "weeks", "wk");
        A("time", 31536000, "tahun", "year", "years", "yr");
        // Data (byte, kelipatan 1024 seperti di Windows)
        A("data", 1, "B", "byte", "bytes");
        A("data", 1024, "KB", "kilobyte", "kilobytes", "kib");
        A("data", 1048576, "MB", "megabyte", "megabytes", "mib");
        A("data", 1073741824, "GB", "gigabyte", "gigabytes", "gib");
        A("data", 1099511627776, "TB", "terabyte", "terabytes", "tib");
        // Kecepatan (meter per detik)
        A("speed", 1, "m/s", "m/detik", "mps");
        A("speed", 1 / 3.6, "km/jam", "km/j", "km/h", "kmh", "kph", "kmj");
        A("speed", 0.44704, "mph");
        A("speed", 0.514444, "knot", "knots", "kn");
        // Luas (meter persegi)
        A("area", 1, "m²", "m2", "meter persegi");
        A("area", 1e-4, "cm²", "cm2");
        A("area", 1e6, "km²", "km2");
        A("area", 1e4, "hektar", "ha", "hectare", "hectares");
        A("area", 4046.8564224, "acre", "acres", "ekar");
        A("area", 0.09290304, "ft²", "ft2", "sqft");
        // Suhu: dihitung khusus
        A("temp", 0, "°C", "c", "celsius", "celcius", "°c", "derajat c");
        A("temp", 0, "°F", "f", "fahrenheit", "°f");
        A("temp", 0, "K", "k", "kelvin");
        return d;
    }

    private static readonly Regex Q = new(@"^\s*(?<n>-?\d+(?:[.,]\d+)*)\s*(?<a>[^\d\s].*?)\s+(?:ke|to|in|into|jadi|dalam|=|->|→)\s+(?<b>[^\d].*?)\s*\??\s*$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    /// <summary>Kalau q berbentuk "angka satuan ke satuan", beri hasilnya, misalnya "3,11 mil".</summary>
    public static bool TryConvert(string q, out string result, out string from)
    {
        result = ""; from = "";
        if (string.IsNullOrWhiteSpace(q) || q.Length > 80) return false;
        var m = Q.Match(q);
        if (!m.Success) return false;
        if (!TryNumber(m.Groups["n"].Value, out var n)) return false;
        if (!Map.TryGetValue(Norm(m.Groups["a"].Value), out var a) || !Map.TryGetValue(Norm(m.Groups["b"].Value), out var b)) return false;
        if (a.Cat != b.Cat || a == b) return false;
        double v = a.Cat == "temp" ? Temp(n, a.Sym, b.Sym) : n * a.F / b.F;
        if (double.IsNaN(v) || double.IsInfinity(v)) return false;
        result = Short(v) + " " + b.Sym;
        from = Short(n) + " " + a.Sym;
        return true;
    }

    private static string Norm(string s)
    {
        s = s.Trim().TrimEnd('.', '?').Trim();
        s = Regex.Replace(s, @"\s+", " ");
        return s;
    }

    private static bool TryNumber(string s, out double n)
    {
        // "1.500" dan "1,5" gaya Indonesia, "1,500.5" gaya Inggris.
        if (s.Contains(',') && s.Contains('.'))
            s = s.LastIndexOf(',') > s.LastIndexOf('.') ? s.Replace(".", "").Replace(',', '.') : s.Replace(",", "");
        else if (s.Count(c => c == '.') > 1) s = s.Replace(".", "");
        else if (s.Count(c => c == ',') > 1) s = s.Replace(",", "");
        else s = s.Replace(',', '.');
        return double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out n) && Math.Abs(n) < 1e15;
    }

    private static double Temp(double n, string from, string to)
    {
        double c = from switch { "°F" => (n - 32) * 5 / 9, "K" => n - 273.15, _ => n };
        return to switch { "°F" => c * 9 / 5 + 32, "K" => c + 273.15, _ => c };
    }

    /// <summary>Angka yang enak dibaca: paling banyak 4 angka di belakang koma.</summary>
    public static string Short(double v)
    {
        double a = Math.Abs(v);
        int dec = a >= 1000 ? 1 : a >= 1 ? 3 : a >= 0.01 ? 4 : 6;
        v = Math.Round(v, dec);
        return Calc.Format(v);
    }
}

/// <summary>Jam di kota lain: "jam tokyo", "waktu di london", "time in new york".</summary>
public static class WorldClock
{
    private static readonly (string[] names, string tz, string label)[] Cities =
    {
        (new[] { "jakarta", "wib", "bandung", "surabaya", "semarang", "yogyakarta", "jogja", "medan", "palembang", "pontianak" }, "Asia/Jakarta", "Jakarta"),
        (new[] { "makassar", "wita", "bali", "denpasar", "balikpapan", "manado", "mataram" }, "Asia/Makassar", "Makassar"),
        (new[] { "jayapura", "wit", "papua", "ambon", "sorong" }, "Asia/Jayapura", "Jayapura"),
        (new[] { "singapura", "singapore", "sg" }, "Asia/Singapore", "Singapura"),
        (new[] { "kuala lumpur", "kl", "malaysia" }, "Asia/Kuala_Lumpur", "Kuala Lumpur"),
        (new[] { "bangkok", "thailand" }, "Asia/Bangkok", "Bangkok"),
        (new[] { "manila", "filipina", "philippines" }, "Asia/Manila", "Manila"),
        (new[] { "hanoi", "vietnam", "ho chi minh", "saigon" }, "Asia/Ho_Chi_Minh", "Ho Chi Minh"),
        (new[] { "tokyo", "jepang", "japan", "osaka", "kyoto" }, "Asia/Tokyo", "Tokyo"),
        (new[] { "seoul", "korea", "korea selatan", "south korea" }, "Asia/Seoul", "Seoul"),
        (new[] { "beijing", "shanghai", "china", "cina", "tiongkok" }, "Asia/Shanghai", "Beijing"),
        (new[] { "hong kong", "hongkong" }, "Asia/Hong_Kong", "Hong Kong"),
        (new[] { "taipei", "taiwan" }, "Asia/Taipei", "Taipei"),
        (new[] { "delhi", "new delhi", "india", "mumbai" }, "Asia/Kolkata", "New Delhi"),
        (new[] { "dubai", "abu dhabi", "uae", "uni emirat arab" }, "Asia/Dubai", "Dubai"),
        (new[] { "mekah", "makkah", "mecca", "madinah", "medina", "riyadh", "jeddah", "arab saudi", "saudi" }, "Asia/Riyadh", "Mekah"),
        (new[] { "istanbul", "turki", "turkey" }, "Europe/Istanbul", "Istanbul"),
        (new[] { "kairo", "cairo", "mesir", "egypt" }, "Africa/Cairo", "Kairo"),
        (new[] { "moskow", "moscow", "rusia", "russia" }, "Europe/Moscow", "Moskow"),
        (new[] { "london", "inggris", "england", "uk" }, "Europe/London", "London"),
        (new[] { "paris", "prancis", "perancis", "france" }, "Europe/Paris", "Paris"),
        (new[] { "berlin", "jerman", "germany" }, "Europe/Berlin", "Berlin"),
        (new[] { "amsterdam", "belanda", "netherlands" }, "Europe/Amsterdam", "Amsterdam"),
        (new[] { "madrid", "spanyol", "spain", "barcelona" }, "Europe/Madrid", "Madrid"),
        (new[] { "roma", "rome", "italia", "italy", "milan" }, "Europe/Rome", "Roma"),
        (new[] { "new york", "ny", "nyc", "washington", "boston", "miami" }, "America/New_York", "New York"),
        (new[] { "chicago", "texas", "dallas" }, "America/Chicago", "Chicago"),
        (new[] { "los angeles", "la", "san francisco", "seattle", "california" }, "America/Los_Angeles", "Los Angeles"),
        (new[] { "toronto", "kanada", "canada" }, "America/Toronto", "Toronto"),
        (new[] { "sao paulo", "brasil", "brazil", "rio" }, "America/Sao_Paulo", "São Paulo"),
        (new[] { "sydney", "australia", "melbourne", "canberra" }, "Australia/Sydney", "Sydney"),
        (new[] { "perth" }, "Australia/Perth", "Perth"),
        (new[] { "auckland", "selandia baru", "new zealand" }, "Pacific/Auckland", "Auckland"),
    };

    private static readonly Regex Q1 = new(@"^\s*(?:jam|waktu|pukul|time|sekarang jam)(?:\s+(?:berapa|sekarang))?(?:\s+(?:di|in|at))?\s+(?<c>[^\d].*?)\s*\??\s*$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    private static readonly Regex Q2 = new(@"^\s*(?<c>[^\d].*?)\s+(?:time|now|sekarang)\s*\??\s*$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    /// <summary>Kalau q menanyakan jam di kota yang dikenal, beri jam di sana dan selisihnya dengan jam di komputer ini.</summary>
    public static bool TryAnswer(string q, DateTime utcNow, out string label, out string time, out string detail)
    {
        label = time = detail = "";
        if (string.IsNullOrWhiteSpace(q) || q.Length > 60) return false;
        var m = Q1.Match(q);
        if (!m.Success) m = Q2.Match(q);
        if (!m.Success) return false;
        var key = Regex.Replace(m.Groups["c"].Value.Trim().ToLowerInvariant(), @"\s+", " ");
        var city = Cities.FirstOrDefault(c => c.names.Contains(key));
        if (city.tz == null) return false;
        if (!Compute(city.tz, utcNow, out time, out var day, out var gap)) return false;
        label = city.label;
        detail = $"{day}, {gap}";
        return true;
    }

    /// <summary>Jam sekarang di kota yang sudah dikenal (nama seperti di daftar, misalnya "Tokyo").</summary>
    public static bool At(string label, DateTime utcNow, out string time, out string day, out string gap)
    {
        time = day = gap = "";
        var city = Cities.FirstOrDefault(c => string.Equals(c.label, label, StringComparison.OrdinalIgnoreCase));
        return city.tz != null && Compute(city.tz, utcNow, out time, out day, out gap);
    }

    private static bool Compute(string iana, DateTime utcNow, out string time, out string day, out string gap)
    {
        time = day = gap = "";
        var tz = Find(iana);
        if (tz == null) return false;
        var there = TimeZoneInfo.ConvertTimeFromUtc(utcNow, tz);
        var here = TimeZoneInfo.ConvertTimeFromUtc(utcNow, TimeZoneInfo.Local);
        time = there.ToString("HH:mm", L.Culture);
        day = there.ToString("dddd", L.Culture);
        day = day.Length > 0 ? char.ToUpper(day[0], L.Culture) + day[1..] : day;
        int mins = (int)Math.Round((there - here).TotalMinutes);
        if (mins == 0) gap = L.T("sama dengan di sini", "same as here");
        else
        {
            int a = Math.Abs(mins), h = a / 60, mi = a % 60;
            var span = mi == 0 ? L.T($"{h} jam", $"{h} h") : h == 0 ? L.T($"{mi} menit", $"{mi} min") : L.T($"{h} jam {mi} menit", $"{h} h {mi} min");
            gap = mins > 0 ? L.T($"{span} lebih cepat dari sini", $"{span} ahead of here") : L.T($"{span} lebih lambat dari sini", $"{span} behind here");
        }
        return true;
    }

    /// <summary>Selisih singkat untuk kalender, misalnya "+2 j" atau "-5 j 30 m".</summary>
    public static int OffsetMinutes(string label, DateTime utcNow)
    {
        var city = Cities.FirstOrDefault(c => string.Equals(c.label, label, StringComparison.OrdinalIgnoreCase));
        var tz = city.tz == null ? null : Find(city.tz);
        if (tz == null) return 0;
        return (int)Math.Round((TimeZoneInfo.ConvertTimeFromUtc(utcNow, tz) - TimeZoneInfo.ConvertTimeFromUtc(utcNow, TimeZoneInfo.Local)).TotalMinutes);
    }

    private static TimeZoneInfo? Find(string iana)
    {
        try { return TimeZoneInfo.FindSystemTimeZoneById(iana); }
        catch { }
        try
        {
            if (TimeZoneInfo.TryConvertIanaIdToWindowsId(iana, out var win) && win != null) return TimeZoneInfo.FindSystemTimeZoneById(win);
        }
        catch { }
        return null;
    }
}
