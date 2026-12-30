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
    /// <summary>Ulangan: "" (sekali), "daily", "weekdays", "weekly" atau "monthly".</summary>
    public string Repeat { get; set; } = "";
}

/// <summary>
/// Membaca kalimat pengingat dari kotak cari Start, misalnya "ingatkan 10 menit lagi angkat jemuran",
/// "ingatkan jam 15.30 rapat", "ingatkan besok jam 7 bayar listrik", "timer 5 menit" atau "remind me in 20 min to call mom".
/// </summary>
public static class ReminderParser
{
    private const RegexOptions O = RegexOptions.IgnoreCase | RegexOptions.CultureInvariant;

    private static readonly Regex Prefix = new(@"^\s*(?<p>ingatkan|ingetin|ingatin|pengingat|remind(?:\s+me)?|timer|alarm)(?=\s|$)(?:\s+(?:aku|saya|gue|me)(?=\s|$))?", O);
    private static readonly Regex Rel = new(@"(?:\b(?:dalam|in)\s+)?(?<n>\d+(?:[.,]\d+)?)\s*(?<u>detik|dtk|seconds?|secs?|menit|mnt|minutes?|mins?|jam|hours?|hrs?|hari|days?|minggu|pekan|weeks?|d|h|m|s|j)\b(?:\s+lagi)?", O);
    private static readonly Regex Abs = new(@"(?:\b(?:jam|pukul|pkl|at)\s*|@\s*)(?<h>\d{1,2})(?:[.:](?<mi>\d{2}))?(?:\s*(?<ap>am|pm|pagi|siang|sore|malam))?\b", O);
    private static readonly Regex Bare = new(@"\b(?<h>\d{1,2})(?:(?:[.:](?<mi>\d{2}))(?:\s*(?<ap>am|pm|pagi|siang|sore|malam))?|\s*(?<ap>am|pm))\b", O);
    private static readonly Regex Tomorrow = new(@"\b(besok|tomorrow)\b", O);
    private static readonly Regex Lead = new(@"^(?:\s*(?:untuk|buat|utk|to|that|supaya|agar|biar|kalau|soal|tentang|about|lagi|[:,\-–]))+\s*", O);

    public const int MaxDays = 30;

    private static readonly Regex RepeatRx = new(@"\b(?:setiap|tiap|every)\s+(?:(?<iv>\d{1,4})\s*(?<ivu>menit|mnt|minutes?|mins?|jam|hours?)|(?<we>akhir\s+pekan|akhir\s+minggu|weekends?)|(?<yr>tahun|year)|(?<wk>hari\s+kerja|weekdays?)|(?<dd>hari|day)(?!\s+(?:senin|selasa|rabu|kamis|jumat|jum'at|sabtu|minggu|ahad))|hari\s+(?<wd>senin|selasa|rabu|kamis|jumat|jum'at|sabtu|minggu|ahad)|(?<wd>senin|selasa|rabu|kamis|jumat|jum'at|sabtu|ahad|monday|tuesday|wednesday|thursday|friday|saturday|sunday)|(?<w>minggu|pekan|week)|(?<mo>bulan|month)(?:\s+(?:tanggal|tgl\.?)\s*(?<md>\d{1,2}))?|(?:tanggal|tgl\.?)\s*(?<md>\d{1,2}))\b|\b(?<dd>daily|harian)\b|\b(?<wk>weekdays)\b", O);
    private static readonly Regex DateRx = new(@"\b(?:(?:tanggal|tgl\.?)\s*)?(?<d>\d{1,2})\s+(?<m>januari|februari|pebruari|maret|april|mei|juni|juli|agustus|september|oktober|november|nopember|desember|jan|feb|mar|apr|jun|jul|agu|agt|ags|aug|sep|sept|okt|oct|nov|des|dec|january|february|march|may|june|july|august|october|december)\b(?:\s+(?<y>20\d\d))?|\b(?:tanggal|tgl\.?)\s*(?<d>\d{1,2})(?:[/\-](?<mn>\d{1,2}))?\b|\b(?<d>\d{1,2})/(?<mn>\d{1,2})(?:/(?<y>20\d\d))?\b", O);
    private static readonly Regex DayRx = new(@"(?<!\d\s{0,3})\b(?:hari\s+)?(?<wd>senin|selasa|rabu|kamis|jumat|jum'at|sabtu|minggu|ahad|monday|tuesday|wednesday|thursday|friday|saturday|sunday)\b(?:\s+(?<nx>depan|next))?|\b(?<lusa>lusa)\b", O);

    public const int MaxDateDays = 366;

    private static readonly Regex NextRx = new(@"(?<!hari\s)\b(?:(?:minggu|pekan)\s+depan|next\s+week|(?<mo>bulan\s+depan|next\s+month)|(?<we>akhir\s+pekan|akhir\s+minggu|(?:this\s+)?weekend))\b", O);
    private static readonly Regex PartRx = new(@"\b(?:nanti\s+|this\s+|in\s+the\s+)?(?<p>pagi|siang|sore|malam|morning|afternoon|evening|tonight)\b", O);

    /// <summary>Kata waktu dihitung hanya di depan kalimat, atau tepat sebelum jamnya.</summary>
    private static bool Leading(string rest, Match m)
    {
        var before = Bare.Replace(Abs.Replace(rest[..m.Index], " "), " ");
        before = Regex.Replace(before, @"\b(?:pada|on|di|nanti|this)\b", " ", O).Trim();
        before = PartRx.Replace(before, " ").Trim();
        var after = rest[(m.Index + m.Length)..];
        return before.Length == 0 || Regex.IsMatch(after, @"^\s*(?:jam|pukul|pkl|at|@)\s*\d", O);
    }

    private static int PartHour(string p) => p.ToLowerInvariant() switch
    {
        "pagi" or "morning" => 7, "siang" => 12, "sore" or "afternoon" => 16, _ => 19,
    };

    /// <summary>Kalau q adalah kalimat pengingat, beri waktunya (waktu lokal) dan isinya.</summary>
    public static bool TryParse(string q, DateTime now, out DateTime when, out string text, out bool isTimer) =>
        TryParse(q, now, out when, out text, out isTimer, out _);

    /// <summary>Sama seperti di atas, ditambah ulangan ("setiap hari jam 7", "tiap senin", "tiap tanggal 25").</summary>
    public static bool TryParse(string q, DateTime now, out DateTime when, out string text, out bool isTimer, out string repeat)
    {
        when = default; text = ""; isTimer = false; repeat = "";
        if (string.IsNullOrWhiteSpace(q) || q.Length > 200) return false;
        var pm = Prefix.Match(q);
        if (!pm.Success) return false;
        isTimer = pm.Groups["p"].Value.ToLowerInvariant() is "timer" or "alarm";
        var rest = q[pm.Length..];

        // Ulangan dulu, supaya "setiap senin" tidak dibaca sebagai "senin ini" saja.
        DateTime? day = null;
        bool dayIsWeekday = false, dayFromMonthDay = false;
        var rm = RepeatRx.Match(rest);
        if (rm.Success && rm.Groups["iv"].Success)
        {
            // "setiap 2 jam minum air": berbunyi berkala, mulai satu selang dari sekarang.
            int iv = int.Parse(rm.Groups["iv"].Value, CultureInfo.InvariantCulture);
            if (rm.Groups["ivu"].Value.StartsWith("j") || rm.Groups["ivu"].Value.StartsWith("h")) iv *= 60;
            if (iv < 5 || iv > 24 * 60) return false;
            repeat = "every:" + iv;
            when = now.AddMinutes(iv);
            rest = rest.Remove(rm.Index, rm.Length).Insert(rm.Index, " ");
            return Finish(rest, out text);
        }
        if (rm.Success)
        {
            if (rm.Groups["we"].Success) { repeat = "weekends"; day = DatePhrase.Next(DayOfWeek.Saturday, now, true); if (now.DayOfWeek == DayOfWeek.Sunday) day = now.Date; }
            else if (rm.Groups["yr"].Success) repeat = "yearly";
            else if (rm.Groups["wk"].Success) repeat = "weekdays";
            else if (rm.Groups["dd"].Success) repeat = "daily";
            else if (rm.Groups["wd"].Success && DatePhrase.Weekday(rm.Groups["wd"].Value.Replace("'", "")) is DayOfWeek wd)
            { repeat = "weekly"; day = DatePhrase.Next(wd, now, true); dayIsWeekday = true; }
            else if (rm.Groups["w"].Success) repeat = "weekly";
            else if (rm.Groups["mo"].Success || rm.Groups["md"].Success)
            {
                repeat = "monthly";
                if (rm.Groups["md"].Success)
                {
                    int md = int.Parse(rm.Groups["md"].Value, CultureInfo.InvariantCulture);
                    if (md < 1 || md > 31) return false;
                    day = NextMonthDay(md, now.Date); dayFromMonthDay = true;
                }
            }
            rest = rest.Remove(rm.Index, rm.Length).Insert(rm.Index, " ");
        }

        bool tomorrow = Tomorrow.IsMatch(rest);
        rest = Tomorrow.Replace(rest, " ");

        if (day == null)
        {
            var dm = DateRx.Match(rest);
            if (dm.Success)
            {
                int d = int.Parse(dm.Groups["d"].Value, CultureInfo.InvariantCulture);
                int mo = dm.Groups["m"].Success ? DatePhrase.Month(dm.Groups["m"].Value) : dm.Groups["mn"].Success ? int.Parse(dm.Groups["mn"].Value, CultureInfo.InvariantCulture) : 0;
                if (mo == 0)
                {
                    if (d < 1 || d > 31) return false;
                    day = NextMonthDay(d, now.Date); dayFromMonthDay = true;
                }
                else
                {
                    if (mo < 1 || mo > 12 || d < 1) return false;
                    int y = dm.Groups["y"].Success ? int.Parse(dm.Groups["y"].Value, CultureInfo.InvariantCulture) : now.Year;
                    if (d > DateTime.DaysInMonth(y, mo)) return false;
                    var c = new DateTime(y, mo, d);
                    if (!dm.Groups["y"].Success && c < now.Date) { if (d > DateTime.DaysInMonth(y + 1, mo)) return false; c = new DateTime(y + 1, mo, d); }
                    day = c;
                }
                rest = rest.Remove(dm.Index, dm.Length).Insert(dm.Index, " ");
            }
            else if (NextRx.Match(rest) is { Success: true } nm && Leading(rest, nm))
            {
                // "minggu depan", "bulan depan", "akhir pekan".
                day = nm.Groups["mo"].Success ? now.Date.AddMonths(1)
                    : nm.Groups["we"].Success ? DatePhrase.Next(DayOfWeek.Saturday, now, now.DayOfWeek != DayOfWeek.Saturday && now.DayOfWeek != DayOfWeek.Sunday)
                    : now.Date.AddDays(7);
                rest = rest.Remove(nm.Index, nm.Length).Insert(nm.Index, " ");
            }
            else
            {
                var wm = DayRx.Match(rest);
                // Nama hari dihitung hanya di depan kalimat atau tepat sebelum jamnya, supaya
                // "ingatkan jam 3 telepon ibu soal acara minggu depan" tetap jam 3 hari ini.
                if (wm.Success && !wm.Groups["lusa"].Success && !Leading(rest, wm)) wm = Match.Empty;
                if (wm.Success)
                {
                    if (wm.Groups["lusa"].Success) day = now.Date.AddDays(2);
                    else if (DatePhrase.Weekday(wm.Groups["wd"].Value.Replace("'", "")) is DayOfWeek wd2)
                    {
                        day = DatePhrase.Next(wd2, now, !wm.Groups["nx"].Success);
                        dayIsWeekday = !wm.Groups["nx"].Success;
                    }
                    rest = rest.Remove(wm.Index, wm.Length).Insert(wm.Index, " ");
                }
            }
        }
        if (day != null && tomorrow) return false;

        var rels = day == null && repeat.Length == 0 ? Rel.Matches(rest) : null;
        if (rels != null && rels.Count > 0)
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
            return Finish(rest, out text);
        }

        var tm = Abs.Match(rest);
        if (!tm.Success) tm = Bare.Match(rest);
        if (!tm.Success)
        {
            // Tanpa jam: jam pengingat pilihanmu (09.00) di hari yang disebut, atau pagi, siang, sore, malam.
            var pm2 = PartRx.Match(rest);
            int hour = pm2.Success ? PartHour(pm2.Groups["p"].Value) : Math.Clamp(Settings.Current.ReminderHour, 0, 23);
            bool partOnly = pm2.Success && day == null && !tomorrow && repeat.Length == 0;
            if (pm2.Success) rest = rest.Remove(pm2.Index, pm2.Length).Insert(pm2.Index, " ");
            if (day == null && !tomorrow)
            {
                if (repeat.Length == 0 && !pm2.Success) return false;
                day = now.Date;
            }
            var b = (day ?? now.Date.AddDays(1)).AddHours(hour);
            if (b <= now)
            {
                if (repeat.Length > 0) b = Reminders.NextAfter(b, repeat, now);
                else if (dayIsWeekday) b = b.AddDays(7);
                else if (partOnly) b = b.AddDays(1);
                else return false;
            }
            when = b;
            return Within(when, now) && Finish(rest, out text);
        }
        int h = int.Parse(tm.Groups["h"].Value, CultureInfo.InvariantCulture);
        int mi = tm.Groups["mi"].Success ? int.Parse(tm.Groups["mi"].Value, CultureInfo.InvariantCulture) : 0;
        var ap = tm.Groups["ap"].Success ? tm.Groups["ap"].Value.ToLowerInvariant() : "";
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
        rest = rest.Remove(tm.Index, tm.Length).Insert(tm.Index, " ");
        if (day != null || repeat.Length > 0)
        {
            var baseDay = day ?? now.Date;
            // Di hari lain, "jam 5" berarti jam 5 pagi kecuali ditulis sore atau malam.
            var at = baseDay.AddHours(h).AddMinutes(mi);
            if (!fixedHalf && h < 12 && baseDay == now.Date && at <= now && at.AddHours(12) > now && repeat.Length == 0) at = at.AddHours(12);
            if (at <= now)
            {
                if (repeat.Length > 0) at = Reminders.NextAfter(at, repeat, now);
                else if (dayIsWeekday) at = at.AddDays(7);
                else if (dayFromMonthDay) at = NextMonthDay(baseDay.Day, now.Date.AddDays(1)).AddHours(h).AddMinutes(mi);
                else return false;
            }
            when = at;
            return Within(when, now) && Finish(rest, out text);
        }
        var today = now.Date.AddDays(tomorrow ? 1 : 0);
        var candidates = new List<DateTime> { today.AddHours(h).AddMinutes(mi) };
        // "jam 5" tanpa keterangan di sore hari berarti jam 17, bukan jam 5 besok pagi.
        if (!fixedHalf && h < 12 && !tomorrow) candidates.Add(today.AddHours(h + 12).AddMinutes(mi));
        if (!tomorrow) candidates.Add(today.AddDays(1).AddHours(h).AddMinutes(mi));
        var pick = candidates.Where(c => c > now).OrderBy(c => c).FirstOrDefault();
        if (pick == default) return false;
        when = pick;
        return Finish(rest, out text);
    }

    private static bool Within(DateTime when, DateTime now) => when > now && (when - now).TotalDays <= MaxDateDays;

    /// <summary>Tanggal d berikutnya mulai dari 'from' (bulan yang tidak punya tanggal itu dilewati).</summary>
    public static DateTime NextMonthDay(int d, DateTime from)
    {
        var c = new DateTime(from.Year, from.Month, 1);
        for (int i = 0; i < 13; i++, c = c.AddMonths(1))
            if (d <= DateTime.DaysInMonth(c.Year, c.Month) && new DateTime(c.Year, c.Month, d) >= from) return new DateTime(c.Year, c.Month, d);
        return from;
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
        "minggu" or "pekan" or "week" or "weeks" => 604800,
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
        list.RemoveAll(r => r == null || (string.IsNullOrEmpty(r.Repeat) && DateTime.UtcNow - r.When > TimeSpan.FromDays(1)));
        // Pengingat berulang yang terlewat lama langsung dimajukan ke giliran berikutnya.
        foreach (var r in list.Where(r => !string.IsNullOrEmpty(r.Repeat) && DateTime.UtcNow - r.When > TimeSpan.FromDays(1)))
            r.When = NextAfter(r.When.ToLocalTime(), r.Repeat, DateTime.Now).ToUniversalTime();
        if (list.Count != before) Settings.Save(false);
        Check();
        Arm();
    }

    public static Reminder Add(DateTime localWhen, string text, string repeat = "")
    {
        var r = new Reminder { When = localWhen.ToUniversalTime(), Text = text, Repeat = repeat ?? "" };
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
        // Salinan dengan waktu aslinya, karena pengingat berulang dimajukan ke giliran berikutnya di bawah.
        var fired = due.Select(r => new Reminder { When = r.When, Text = r.Text, Repeat = r.Repeat }).ToList();
        foreach (var r in due)
        {
            if (string.IsNullOrEmpty(r.Repeat)) Settings.Current.Reminders.Remove(r);
            else r.When = NextAfter(r.When.ToLocalTime(), r.Repeat, DateTime.Now).ToUniversalTime();
        }
        Settings.Save(false);
        Arm();
        bool late = fired.Any(r => now - r.When > TimeSpan.FromMinutes(2));
        Changed?.Invoke();
        Due?.Invoke(fired, late);
    }

    /// <summary>Giliran berikutnya dari pengingat berulang yang jatuh setelah 'now' (waktu lokal).</summary>
    public static DateTime NextAfter(DateTime local, string repeat, DateTime now)
    {
        var t = local;
        for (int guard = 0; t <= now && guard < 4000; guard++)
        {
            t = repeat switch
            {
                "weekly" => t.AddDays(7),
                "yearly" => t.AddYears(1),
                "weekends" => t.AddDays(t.DayOfWeek switch { DayOfWeek.Saturday => 1, DayOfWeek.Sunday => 6, _ => DayOfWeek.Saturday - t.DayOfWeek }),
                _ when repeat.StartsWith("every:") && int.TryParse(repeat[6..], out var iv) && iv >= 5 => t.AddMinutes(iv),
                "monthly" => ReminderParser.NextMonthDay(local.Day, t.Date.AddDays(1)).Add(local.TimeOfDay),
                "weekdays" => t.AddDays(t.DayOfWeek == DayOfWeek.Friday ? 3 : t.DayOfWeek == DayOfWeek.Saturday ? 2 : 1),
                _ => t.AddDays(1),
            };
        }
        if (repeat == "weekdays")
            while (t.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday) t = t.AddDays(1);
        return t;
    }

    /// <summary>"tiap hari", "tiap hari kerja", "tiap Senin", "tiap tanggal 25".</summary>
    public static string RepeatText(Reminder r)
    {
        var l = r.When.ToLocalTime();
        return r.Repeat switch
        {
            "daily" => L.T("tiap hari", "every day"),
            "weekdays" => L.T("tiap hari kerja", "every weekday"),
            "weekly" => L.T("tiap ", "every ") + l.ToString("dddd", L.Culture),
            "monthly" => L.T($"tiap tanggal {l.Day}", $"monthly on the {l.Day}"),
            "yearly" => L.T("tiap tahun ", "every year on ") + l.ToString("d MMMM", L.Culture),
            "weekends" => L.T("tiap akhir pekan", "every weekend"),
            _ when r.Repeat.StartsWith("every:") && int.TryParse(r.Repeat[6..], out var iv) => iv % 60 == 0 ? L.T($"tiap {iv / 60} jam", $"every {iv / 60} h") : L.T($"tiap {iv} menit", $"every {iv} min"),
            _ => "",
        };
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
        A("len", 1852, "mil laut", "nmi", "nautical mile", "nautical miles");
        A("len", 1e-6, "µm", "mikrometer", "micrometer", "um", "mikron", "micron");
        A("len", 1e-9, "nm", "nanometer", "nanometre");
        // Berat (gram)
        A("mass", 0.001, "mg", "miligram", "milligram");
        A("mass", 1, "g", "gr", "gram", "grams");
        A("mass", 100, "ons");
        A("mass", 1000, "kg", "kilo", "kilogram", "kilograms");
        A("mass", 1e6, "ton", "tons", "tonne");
        A("mass", 1e5, "kuintal", "quintal");
        A("mass", 6350.29318, "stone", "st");
        A("mass", 28.349523125, "oz", "ounce", "ounces");
        A("mass", 453.59237, "lb", "lbs", "pound", "pounds");
        // Isi (liter)
        A("vol", 0.001, "ml", "mililiter", "milliliter", "cc");
        A("vol", 1, "liter", "l", "litre", "liters", "litres");
        A("vol", 3.785411784, "galon", "gal", "gallon", "gallons");
        A("vol", 0.2365882365, "cup", "cups", "gelas");
        A("vol", 0.015, "sdm", "sendok makan", "tbsp", "tablespoon", "tablespoons");
        A("vol", 0.005, "sdt", "sendok teh", "tsp", "teaspoon", "teaspoons");
        A("vol", 0.473176473, "pint", "pints", "pt");
        A("vol", 0.946352946, "quart", "quarts", "qt");
        A("vol", 0.0295735296, "fl oz", "floz", "fluid ounce", "fluid ounces");
        A("vol", 1000, "m³", "m3", "kubik", "meter kubik", "cubic meter");
        // Waktu (detik)
        A("time", 1, "detik", "s", "sec", "secs", "second", "seconds", "dtk");
        A("time", 60, "menit", "min", "mins", "minute", "minutes", "mnt");
        A("time", 3600, "jam", "h", "hour", "hours", "hr", "hrs");
        A("time", 86400, "hari", "d", "day", "days");
        A("time", 604800, "minggu", "week", "weeks", "wk");
        A("time", 31536000, "tahun", "year", "years", "yr");
        A("time", 0.001, "ms", "milidetik", "millisecond", "milliseconds");
        A("time", 2629746, "bulan", "month", "months");
        A("time", 315360000, "dekade", "decade", "decades", "dasawarsa");
        A("time", 3153600000, "abad", "century", "centuries");
        // Data (byte, kelipatan 1024 seperti di Windows)
        A("data", 1, "B", "byte", "bytes");
        A("data", 1024, "KB", "kilobyte", "kilobytes", "kib");
        A("data", 1048576, "MB", "megabyte", "megabytes", "mib");
        A("data", 1073741824, "GB", "gigabyte", "gigabytes", "gib");
        A("data", 1099511627776, "TB", "terabyte", "terabytes", "tib");
        A("data", 1125899906842624, "PB", "petabyte", "petabytes", "pib");
        A("data", 0.125, "bit", "bits");
        A("data", 125, "kbit", "kilobit", "kilobits");
        A("data", 125000, "Mbit", "megabit", "megabits");
        A("data", 125000000, "Gbit", "gigabit", "gigabits");
        // Kecepatan internet (byte per detik)
        A("rate", 125, "kbps");
        A("rate", 125000, "Mbps", "mbps");
        A("rate", 125000000, "Gbps", "gbps");
        A("rate", 1024, "KB/s", "kb/s", "kbs");
        A("rate", 1048576, "MB/s", "mb/s", "mbs");
        // Kecepatan (meter per detik)
        A("speed", 1, "m/s", "m/detik", "mps");
        A("speed", 1 / 3.6, "km/jam", "km/j", "km/h", "kmh", "kph", "kmj");
        A("speed", 0.44704, "mph");
        A("speed", 0.514444, "knot", "knots", "kn");
        A("speed", 343, "mach");
        // Luas (meter persegi)
        A("area", 1, "m²", "m2", "meter persegi");
        A("area", 1e-4, "cm²", "cm2");
        A("area", 1e6, "km²", "km2");
        A("area", 1e4, "hektar", "ha", "hectare", "hectares");
        A("area", 4046.8564224, "acre", "acres", "ekar");
        A("area", 0.09290304, "ft²", "ft2", "sqft");
        A("area", 100, "are", "ares");
        A("area", 14, "tumbak", "ru");
        A("area", 14.0625, "bata");
        A("area", 7096.5, "bau");
        // Suhu: dihitung khusus
        A("temp", 0, "°C", "c", "celsius", "celcius", "°c", "derajat c");
        A("temp", 0, "°F", "f", "fahrenheit", "°f");
        A("temp", 0, "K", "k", "kelvin");
        A("temp", 0, "°R", "r", "reamur", "réaumur", "reaumur");
        // Irit bahan bakar: dihitung khusus (berbanding terbalik)
        A("fuel", 0, "km/l", "km/liter", "kpl", "kmpl");
        A("fuel", 0, "l/100km", "liter/100km", "l/100 km");
        // Tekanan (pascal)
        A("press", 1, "Pa", "pascal", "pa");
        A("press", 1000, "kPa", "kilopascal", "kpa");
        A("press", 1e5, "bar", "bars");
        A("press", 101325, "atm", "atmosfer", "atmosphere");
        A("press", 6894.757293168, "psi");
        A("press", 133.322387415, "mmHg", "mmhg", "torr");
        A("press", 98066.5, "kgf/cm²", "kgf/cm2", "kg/cm2");
        // Energi (joule)
        A("energy", 1, "J", "joule", "joules", "j");
        A("energy", 1000, "kJ", "kilojoule", "kj");
        A("energy", 4.184, "kal", "kalori", "cal", "calorie", "calories");
        A("energy", 4184, "kkal", "kcal", "kilokalori", "kilocalorie", "kilocalories");
        A("energy", 3.6e6, "kWh", "kwh");
        A("energy", 1055.05585, "BTU", "btu");
        A("energy", 1.602176634e-19, "eV", "ev", "elektronvolt");
        // Daya (watt)
        A("power", 1, "W", "watt", "watts", "w");
        A("power", 1000, "kW", "kilowatt", "kw");
        A("power", 745.699872, "hp", "tenaga kuda", "horsepower", "pk", "dk");
        // Sudut (derajat)
        A("angle", 1, "°", "derajat", "deg", "degree", "degrees");
        A("angle", 180 / Math.PI, "rad", "radian", "radians");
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
        if (a.Cat == "fuel" && n == 0) return false;
        double v = a.Cat == "temp" ? Temp(n, a.Sym, b.Sym) : a.Cat == "fuel" ? 100 / n : n * a.F / b.F;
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

    public static bool TryNumber(string s, out double n)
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
        double c = from switch { "°F" => (n - 32) * 5 / 9, "K" => n - 273.15, "°R" => n * 1.25, _ => n };
        return to switch { "°F" => c * 9 / 5 + 32, "K" => c + 273.15, "°R" => c * 0.8, _ => c };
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
        (new[] { "dili", "timor leste", "timor-leste" }, "Asia/Dili", "Dili"),
        (new[] { "yangon", "myanmar" }, "Asia/Yangon", "Yangon"),
        (new[] { "phnom penh", "kamboja", "cambodia" }, "Asia/Phnom_Penh", "Phnom Penh"),
        (new[] { "dhaka", "bangladesh" }, "Asia/Dhaka", "Dhaka"),
        (new[] { "karachi", "pakistan", "islamabad" }, "Asia/Karachi", "Karachi"),
        (new[] { "doha", "qatar" }, "Asia/Qatar", "Doha"),
        (new[] { "tehran", "teheran", "iran" }, "Asia/Tehran", "Teheran"),
        (new[] { "kathmandu", "nepal" }, "Asia/Kathmandu", "Kathmandu"),
        (new[] { "nairobi", "kenya" }, "Africa/Nairobi", "Nairobi"),
        (new[] { "johannesburg", "afrika selatan", "south africa", "cape town" }, "Africa/Johannesburg", "Johannesburg"),
        (new[] { "lagos", "nigeria" }, "Africa/Lagos", "Lagos"),
        (new[] { "lisbon", "lisboa", "portugal" }, "Europe/Lisbon", "Lisbon"),
        (new[] { "athena", "athens", "yunani", "greece" }, "Europe/Athens", "Athena"),
        (new[] { "stockholm", "swedia", "sweden" }, "Europe/Stockholm", "Stockholm"),
        (new[] { "zurich", "swiss", "switzerland", "jenewa", "geneva" }, "Europe/Zurich", "Zurich"),
        (new[] { "denver", "colorado" }, "America/Denver", "Denver"),
        (new[] { "mexico city", "meksiko", "mexico" }, "America/Mexico_City", "Mexico City"),
        (new[] { "buenos aires", "argentina" }, "America/Argentina/Buenos_Aires", "Buenos Aires"),
        (new[] { "honolulu", "hawaii" }, "Pacific/Honolulu", "Honolulu"),
        (new[] { "baghdad", "bagdad", "irak", "iraq" }, "Asia/Baghdad", "Bagdad"),
        (new[] { "kyiv", "kiev", "ukraina", "ukraine" }, "Europe/Kyiv", "Kyiv"),
        (new[] { "warsawa", "warsaw", "polandia", "poland" }, "Europe/Warsaw", "Warsawa"),
        (new[] { "wina", "vienna", "austria" }, "Europe/Vienna", "Wina"),
        (new[] { "brussel", "brussels", "belgia", "belgium" }, "Europe/Brussels", "Brussel"),
        (new[] { "dublin", "irlandia", "ireland" }, "Europe/Dublin", "Dublin"),
        (new[] { "vancouver" }, "America/Vancouver", "Vancouver"),
        (new[] { "lima", "peru" }, "America/Lima", "Lima"),
        (new[] { "bogota", "kolombia", "colombia" }, "America/Bogota", "Bogota"),
        (new[] { "santiago", "chili", "chile" }, "America/Santiago", "Santiago"),
        (new[] { "casablanca", "maroko", "morocco" }, "Africa/Casablanca", "Casablanca"),
        (new[] { "brisbane" }, "Australia/Brisbane", "Brisbane"),
        (new[] { "adelaide" }, "Australia/Adelaide", "Adelaide"),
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
        if (city.tz == null)
        {
            // Ratusan kota lain dari daftar zona waktu dunia dan kota-kota di Indonesia.
            var more = MoreCities.All.FirstOrDefault(c => c.name == key);
            if (more.tz == null) return false;
            city = (new[] { more.name }, more.tz, more.label);
        }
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
        var tz = city.tz ?? MoreCities.All.FirstOrDefault(c => string.Equals(c.label, label, StringComparison.OrdinalIgnoreCase)).tz;
        return tz != null && Compute(tz, utcNow, out time, out day, out gap);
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
