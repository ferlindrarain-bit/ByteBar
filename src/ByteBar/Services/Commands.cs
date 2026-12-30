using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace ByteBar.Services;

/// <summary>Membaca tanggal yang ditulis biasa: "17 agustus", "25/12/2027", "natal", "besok", "senin depan".</summary>
public static class DatePhrase
{
    private const RegexOptions O = RegexOptions.IgnoreCase | RegexOptions.CultureInvariant;

    private static readonly (string[] names, int month)[] Months =
    {
        (new[] { "januari", "jan", "january" }, 1), (new[] { "februari", "feb", "pebruari", "february" }, 2),
        (new[] { "maret", "mar", "march" }, 3), (new[] { "april", "apr" }, 4), (new[] { "mei", "may" }, 5),
        (new[] { "juni", "jun", "june" }, 6), (new[] { "juli", "jul", "july" }, 7),
        (new[] { "agustus", "agu", "agt", "ags", "aug", "august" }, 8), (new[] { "september", "sep", "sept" }, 9),
        (new[] { "oktober", "okt", "oct", "october" }, 10), (new[] { "november", "nov", "nop", "nopember" }, 11),
        (new[] { "desember", "des", "dec", "december" }, 12),
    };

    private static readonly (string[] names, DayOfWeek day)[] Days =
    {
        (new[] { "senin", "monday", "mon" }, DayOfWeek.Monday), (new[] { "selasa", "tuesday", "tue" }, DayOfWeek.Tuesday),
        (new[] { "rabu", "wednesday", "wed" }, DayOfWeek.Wednesday), (new[] { "kamis", "thursday", "thu" }, DayOfWeek.Thursday),
        (new[] { "jumat", "jum'at", "friday", "fri" }, DayOfWeek.Friday), (new[] { "sabtu", "saturday", "sat" }, DayOfWeek.Saturday),
        (new[] { "minggu", "ahad", "sunday", "sun" }, DayOfWeek.Sunday),
    };

    public static int Month(string s) => Months.FirstOrDefault(m => m.names.Contains(s.ToLowerInvariant().TrimEnd('.'))).month;
    public static DayOfWeek? Weekday(string s)
    {
        var d = Days.FirstOrDefault(x => x.names.Contains(s.ToLowerInvariant()));
        return d.names == null ? null : d.day;
    }

    /// <summary>Hari tertentu berikutnya (hari ini dihitung kalau includeToday).</summary>
    public static DateTime Next(DayOfWeek d, DateTime today, bool includeToday)
    {
        int add = ((int)d - (int)today.DayOfWeek + 7) % 7;
        if (add == 0 && !includeToday) add = 7;
        return today.Date.AddDays(add);
    }

    private static readonly Regex DayMonth = new(@"^(?:tanggal\s+|tgl\.?\s*)?(?<d>\d{1,2})\s+(?<m>[a-z']+\.?)(?:\s+(?<y>\d{4}))?$", O);
    private static readonly Regex MonthDay = new(@"^(?<m>[a-z]+\.?)\s+(?<d>\d{1,2})(?:,?\s+(?<y>\d{4}))?$", O);
    private static readonly Regex Slash = new(@"^(?<d>\d{1,2})[/\-.](?<m>\d{1,2})(?:[/\-.](?<y>\d{2,4}))?$", O);
    private static readonly Regex DayOnly = new(@"^(?:tanggal|tgl\.?)\s*(?<d>\d{1,2})$", O);

    /// <summary>Tanggal dari kata-kata. Tanpa tahun, dipakai tanggal itu yang berikutnya (hari ini termasuk).</summary>
    public static bool TryParse(string s, DateTime today, out DateTime date)
    {
        date = default;
        today = today.Date;
        s = Regex.Replace((s ?? "").Trim().ToLowerInvariant(), @"\s+", " ").TrimEnd('?', '.', '!');
        if (s.Length == 0 || s.Length > 40) return false;
        switch (s)
        {
            case "hari ini": case "today": date = today; return true;
            case "besok": case "tomorrow": date = today.AddDays(1); return true;
            case "lusa": date = today.AddDays(2); return true;
            case "natal": case "christmas": return Yearly(12, 25, today, out date);
            case "tahun baru": case "new year": case "new year's day": return Yearly(1, 1, today, out date);
            case "17 agustusan": case "kemerdekaan": case "hut ri": return Yearly(8, 17, today, out date);
        }
        var parts = s.Split(' ');
        if (parts.Length <= 2 && Weekday(parts[0]) is DayOfWeek wd && (parts.Length == 1 || parts[1] is "depan" or "next" or "ini"))
        {
            date = Next(wd, today, parts.Length == 1 || parts[1] == "ini");
            if (parts.Length == 2 && parts[1] is "depan" or "next" && (date - today).TotalDays < 7) date = date.AddDays(date == today ? 7 : 0);
            return true;
        }
        int day, month, year = 0;
        Match m;
        if ((m = DayMonth.Match(s)).Success) { day = int.Parse(m.Groups["d"].Value); month = Month(m.Groups["m"].Value); }
        else if ((m = MonthDay.Match(s)).Success) { day = int.Parse(m.Groups["d"].Value); month = Month(m.Groups["m"].Value); }
        else if ((m = Slash.Match(s)).Success) { day = int.Parse(m.Groups["d"].Value); month = int.Parse(m.Groups["m"].Value); }
        else if ((m = DayOnly.Match(s)).Success)
        {
            day = int.Parse(m.Groups["d"].Value);
            var c = new DateTime(today.Year, today.Month, 1);
            for (int i = 0; i < 3; i++, c = c.AddMonths(1))
                if (day <= DateTime.DaysInMonth(c.Year, c.Month) && new DateTime(c.Year, c.Month, day) >= today) { date = new DateTime(c.Year, c.Month, day); return true; }
            return false;
        }
        else return false;
        if (month < 1 || month > 12 || day < 1) return false;
        if (m.Groups["y"].Success)
        {
            year = int.Parse(m.Groups["y"].Value);
            if (year < 100) year += 2000;
            if (year < 1900 || year > 2200 || day > DateTime.DaysInMonth(year, month)) return false;
            date = new DateTime(year, month, day);
            return true;
        }
        return Yearly(month, day, today, out date);
    }

    private static bool Yearly(int month, int day, DateTime today, out DateTime date)
    {
        date = default;
        for (int y = today.Year; y <= today.Year + 4; y++)
        {
            if (day > DateTime.DaysInMonth(y, month)) continue;
            var d = new DateTime(y, month, day);
            if (d >= today) { date = d; return true; }
        }
        return false;
    }

    public static string Long(DateTime d)
    {
        var s = d.ToString("dddd, d MMMM yyyy", L.Culture);
        return s.Length > 0 ? char.ToUpper(s[0], L.Culture) + s[1..] : s;
    }

    /// <summary>"hari ini", "besok", "3 hari lagi", "kemarin", "12 hari lalu".</summary>
    public static string Relative(DateTime d, DateTime today)
    {
        int n = (int)(d.Date - today.Date).TotalDays;
        return n switch
        {
            0 => L.T("hari ini", "today"),
            1 => L.T("besok", "tomorrow"),
            -1 => L.T("kemarin", "yesterday"),
            > 1 => L.T($"{n:N0} hari lagi", $"in {n:N0} days"),
            _ => L.T($"{-n:N0} hari lalu", $"{-n:N0} days ago"),
        };
    }

    public static int Week(DateTime d) => ISOWeek.GetWeekOfYear(d);
}

/// <summary>Hari libur nasional Indonesia yang tanggalnya tetap setiap tahun.</summary>
public static class Holidays
{
    private static readonly (int m, int d, string id, string en)[] Fixed =
    {
        (1, 1, "Tahun Baru Masehi", "New Year's Day"),
        (5, 1, "Hari Buruh", "Labour Day"),
        (6, 1, "Hari Lahir Pancasila", "Pancasila Day"),
        (8, 17, "Hari Kemerdekaan RI", "Indonesian Independence Day"),
        (12, 25, "Hari Raya Natal", "Christmas Day"),
    };

    public static string? On(DateTime d)
    {
        foreach (var h in Fixed) if (h.m == d.Month && h.d == d.Day) return L.T(h.id, h.en);
        return null;
    }

    public static IEnumerable<(DateTime date, string name)> Upcoming(DateTime today, int count)
    {
        var list = new List<(DateTime, string)>();
        for (int y = today.Year; y <= today.Year + 1; y++)
            foreach (var h in Fixed)
            {
                var d = new DateTime(y, h.m, h.d);
                if (d >= today.Date) list.Add((d, L.T(h.id, h.en)));
            }
        return list.OrderBy(x => x.Item1).Take(count);
    }
}

/// <summary>
/// Jawaban singkat untuk kotak cari Start yang bukan aplikasi: tanggal, warna, sandi acak, situs, folder,
/// perintah daya, info komputer, dan lainnya. Setiap jawaban berupa baris yang bisa dipilih.
/// </summary>
public static partial class Commands
{
    private const RegexOptions O = RegexOptions.IgnoreCase | RegexOptions.CultureInvariant;

    public static Func<int> RandomInt = () => RandomNumberGenerator.GetInt32(int.MaxValue);

    private static LaunchItem Info(string name, string sub, string copy, string glyph) =>
        new() { Name = name, Subtitle = sub, Kind = "info", Path = copy, Glyph = glyph };

    private static string Copy => L.T("Enter untuk menyalin.", "Enter to copy.");

    public static List<LaunchItem> Answer(string q, DateTime now, string? lastClip = null)
    {
        var list = new List<LaunchItem>();
        if (string.IsNullOrWhiteSpace(q) || q.Length > 300) return list;
        var s = q.Trim();
        var lq = s.ToLowerInvariant();
        try
        {
            Dates(s, lq, now, list);
            Color(s, list);
            Web(s, lq, list);
            Power(lq, list);
            Tools(s, lq, now, list, lastClip);
            MathExtra(s, lq, list);
            if (list.Count == 0) More(s, lq, now, list);
            if (list.Count == 0) More2(s, lq, now, list);
            if (list.Count == 0) More3(s, lq, now, list);
        }
        catch (Exception e) { CrashLog.Write("Jawaban Start", e); }
        return list;
    }

    // ---------- Tanggal ----------
    private static readonly Regex RelDate = new(@"^(?<n>\d{1,5})\s*(?<u>hari|minggu|pekan|bulan|tahun|days?|weeks?|months?|years?)\s*(?<dir>lagi|dari sekarang|ke depan|from now|later|yang lalu|lalu|ago|sebelumnya)$", O);
    private static readonly Regex Until = new(@"^(?:berapa\s+hari(?:\s+lagi)?(?:\s+(?:sampai|menuju|ke))?|hari\s+(?:sampai|menuju)|days?\s+(?:until|till|to)|how\s+many\s+days\s+(?:until|till|to))\s+(?<d>.+?)\??$", O);
    private static readonly Regex WhatDay = new(@"^(?:hari\s+apa|jatuh\s+hari\s+apa|what\s+day\s+is)\s+(?<d>.+?)\??$", O);
    private static readonly Regex WhatDay2 = new(@"^(?<d>.+?)\s+(?:hari\s+apa|jatuh\s+hari\s+apa)\??$", O);

    private static void Dates(string s, string lq, DateTime now, List<LaunchItem> list)
    {
        var today = now.Date;
        if (lq is "tanggal" or "hari ini" or "tanggal berapa" or "today" or "date" or "tanggal hari ini")
        {
            var t = DatePhrase.Long(today);
            list.Add(Info(t, L.T($"Minggu ke-{DatePhrase.Week(today)}, hari ke-{today.DayOfYear} tahun ini. ", $"Week {DatePhrase.Week(today)}, day {today.DayOfYear} of the year. ") + Copy, t, "calendar"));
            return;
        }
        if (lq is "libur" or "hari libur" or "tanggal merah" or "holiday" or "holidays")
        {
            foreach (var (d, name) in Holidays.Upcoming(today, 3))
                list.Add(Info(name, $"{DatePhrase.Long(d)}, {DatePhrase.Relative(d, today)}. " + L.T("Libur bertanggal tetap; libur keagamaan lain mengikuti kalender pemerintah.", "Fixed-date holiday; other holidays follow the official calendar."), $"{name}: {DatePhrase.Long(d)}", "calendar"));
            return;
        }
        var m = RelDate.Match(lq);
        if (m.Success)
        {
            int n = int.Parse(m.Groups["n"].Value);
            var u = m.Groups["u"].Value;
            bool back = m.Groups["dir"].Value is "yang lalu" or "lalu" or "ago" or "sebelumnya";
            if (back) n = -n;
            DateTime d;
            try
            {
                d = u.StartsWith("hari") || u.StartsWith("day") ? today.AddDays(n)
                    : u.StartsWith("minggu") || u.StartsWith("pekan") || u.StartsWith("week") ? today.AddDays(7 * n)
                    : u.StartsWith("bulan") || u.StartsWith("month") ? today.AddMonths(n) : today.AddYears(n);
            }
            catch (ArgumentOutOfRangeException) { return; }
            var t = DatePhrase.Long(d);
            list.Add(Info(t, L.T($"{(back ? "Dihitung mundur" : "Dihitung")} dari hari ini. ", $"Counted {(back ? "back " : "")}from today. ") + Copy, t, "calendar"));
            return;
        }
        if ((m = Until.Match(lq)).Success && DatePhrase.TryParse(m.Groups["d"].Value, today, out var target))
        {
            int days = (int)(target - today).TotalDays;
            var name = days == 0 ? L.T("Hari ini", "Today") : days == 1 ? L.T("Besok", "Tomorrow") : L.T($"{days:N0} hari lagi", $"{days:N0} days to go");
            list.Add(Info(name, $"{DatePhrase.Long(target)}. " + Copy, name, "calendar"));
            return;
        }
        if (((m = WhatDay.Match(lq)).Success || (m = WhatDay2.Match(lq)).Success) && DatePhrase.TryParse(m.Groups["d"].Value, today, out var day))
        {
            var t = DatePhrase.Long(day);
            var h = Holidays.On(day);
            list.Add(Info(t, $"{char.ToUpper(DatePhrase.Relative(day, today)[0])}{DatePhrase.Relative(day, today)[1..]}" + (h != null ? $", {h}" : "") + ". " + Copy, t, "calendar"));
        }
    }

    // ---------- Warna ----------
    private static readonly Regex Hex = new(@"^#?(?<h>[0-9a-f]{3}|[0-9a-f]{6})$", O);
    private static readonly Regex Rgb = new(@"^rgb\s*\(\s*(?<r>\d{1,3})\s*,\s*(?<g>\d{1,3})\s*,\s*(?<b>\d{1,3})\s*\)$", O);

    private static void Color(string s, List<LaunchItem> list)
    {
        int r, g, b;
        var m = Hex.Match(s);
        // Tanpa tanda # hanya enam huruf heksa yang dianggap warna, supaya angka biasa tidak ikut.
        if (m.Success && (s.StartsWith('#') || (m.Groups["h"].Value.Length == 6 && m.Groups["h"].Value.Any(char.IsLetter))))
        {
            var h = m.Groups["h"].Value;
            if (h.Length == 3) h = string.Concat(h.Select(c => $"{c}{c}"));
            r = Convert.ToInt32(h[..2], 16); g = Convert.ToInt32(h[2..4], 16); b = Convert.ToInt32(h[4..], 16);
        }
        else if ((m = Rgb.Match(s)).Success)
        {
            r = int.Parse(m.Groups["r"].Value); g = int.Parse(m.Groups["g"].Value); b = int.Parse(m.Groups["b"].Value);
            if (r > 255 || g > 255 || b > 255) return;
        }
        else return;
        var hex = $"#{r:X2}{g:X2}{b:X2}";
        var (hh, ss, ll) = Hsl(r, g, b);
        list.Add(new LaunchItem
        {
            Name = hex, Kind = "info", Glyph = "color:" + hex, Path = hex,
            Subtitle = $"rgb({r}, {g}, {b}), hsl({hh}, {ss}%, {ll}%). " + L.T("Enter menyalin kodenya.", "Enter copies the code."),
        });
    }

    public static (int h, int s, int l) Hsl(int r, int g, int b)
    {
        double R = r / 255.0, G = g / 255.0, B = b / 255.0;
        double max = Math.Max(R, Math.Max(G, B)), min = Math.Min(R, Math.Min(G, B)), l = (max + min) / 2, h = 0, s = 0;
        if (max != min)
        {
            double d = max - min;
            s = l > 0.5 ? d / (2 - max - min) : d / (max + min);
            h = max == R ? (G - B) / d + (G < B ? 6 : 0) : max == G ? (B - R) / d + 2 : (R - G) / d + 4;
            h *= 60;
        }
        return ((int)Math.Round(h) % 360, (int)Math.Round(s * 100), (int)Math.Round(l * 100));
    }

    // ---------- Web, situs, folder ----------
    private static readonly Regex Url = new(@"^(?<p>https?://)?(?<host>[a-z0-9\-]+(?:\.[a-z0-9\-]+)*\.(?<tld>[a-z]{2,12}))(?<rest>[/?#]\S*)?$", O);
    private static readonly HashSet<string> FileExt = new(StringComparer.OrdinalIgnoreCase)
    { "txt", "pdf", "doc", "docx", "xls", "xlsx", "ppt", "pptx", "csv", "jpg", "jpeg", "png", "gif", "mp3", "mp4", "zip", "rar", "exe", "lnk", "md", "json", "cs", "py", "js", "html", "css", "ini", "log", "bat", "msi", "webp", "mkv", "avi", "mov", "wav", "7z", "iso" };

    public static string SearchUrl(string q) => Settings.Current.SearchEngine switch
    {
        "Bing" => "https://www.bing.com/search?q=" + Uri.EscapeDataString(q),
        "DuckDuckGo" => "https://duckduckgo.com/?q=" + Uri.EscapeDataString(q),
        _ => "https://www.google.com/search?q=" + Uri.EscapeDataString(q),
    };

    private static void Web(string s, string lq, List<LaunchItem> list)
    {
        var sp = s.IndexOf(' ');
        if (sp > 0 && sp < s.Length - 1)
        {
            var pre = lq[..sp];
            var rest = s[(sp + 1)..].Trim();
            (string label, string url)? w = pre switch
            {
                "g" or "google" => ("Google", "https://www.google.com/search?q=" + Uri.EscapeDataString(rest)),
                "yt" or "youtube" => ("YouTube", "https://www.youtube.com/results?search_query=" + Uri.EscapeDataString(rest)),
                "w" or "wiki" or "wikipedia" => ("Wikipedia", $"https://{(L.English ? "en" : "id")}.wikipedia.org/w/index.php?search=" + Uri.EscapeDataString(rest)),
                "maps" or "peta" or "map" => (L.T("Google Maps", "Google Maps"), "https://www.google.com/maps/search/" + Uri.EscapeDataString(rest)),
                "terjemah" or "translate" or "tr" => (L.T("Google Terjemahan", "Google Translate"), "https://translate.google.com/?sl=auto&tl=" + (L.English ? "en" : "id") + "&text=" + Uri.EscapeDataString(rest)),
                _ => null,
            };
            if (w is { } x)
            {
                list.Add(new LaunchItem { Name = L.T($"Cari \"{rest}\" di {x.label}", $"Search {x.label} for \"{rest}\""), Kind = "web", Path = x.url, Glyph = "globe", Subtitle = L.T("Buka di browser", "Opens in your browser") });
                return;
            }
        }
        if (s.Contains(' ')) return;
        var m = Url.Match(s);
        if (m.Success && !FileExt.Contains(m.Groups["tld"].Value) && (m.Groups["p"].Success || m.Groups["host"].Value.Contains('.')))
        {
            var url = m.Groups["p"].Success ? s : "https://" + s;
            list.Add(new LaunchItem { Name = L.T($"Buka {m.Groups["host"].Value}", $"Open {m.Groups["host"].Value}"), Kind = "web", Path = url, Glyph = "globe", Subtitle = url });
            return;
        }
        if (Regex.IsMatch(s, @"^(?:[a-zA-Z]:[\\/]|\\\\|%[a-z]+%|shell:)", O))
        {
            var p = Environment.ExpandEnvironmentVariables(s);
            list.Add(new LaunchItem { Name = L.T($"Buka {p}", $"Open {p}"), Kind = "open", Path = p, Glyph = "folder", Subtitle = L.T("Folder atau file di komputer ini", "A folder or file on this PC") });
        }
    }

    // ---------- Daya ----------
    private static void Power(string lq, List<LaunchItem> list)
    {
        (string key, string name, string glyph, bool confirm)? p = lq switch
        {
            "kunci" or "kunci layar" or "lock" or "lock screen" => ("lock", L.T("Kunci komputer", "Lock this PC"), "lock", false),
            "tidur" or "sleep" or "mode tidur" => ("sleep", L.T("Tidurkan komputer", "Put this PC to sleep"), "moon", false),
            "mulai ulang" or "restart" or "reboot" or "nyalakan ulang" => ("restart", L.T("Mulai ulang komputer", "Restart this PC"), "restart", true),
            "matikan" or "shutdown" or "shut down" or "matikan komputer" => ("shutdown", L.T("Matikan komputer", "Shut down this PC"), "power", true),
            "keluar akun" or "sign out" or "log out" or "logout" or "keluar" => ("signout", L.T("Keluar dari akun Windows", "Sign out of Windows"), "signout", true),
            _ => null,
        };
        if (p is not { } x) return;
        list.Add(new LaunchItem
        {
            Name = x.name, Kind = "power", Path = x.key, Glyph = x.glyph,
            Subtitle = x.confirm ? L.T("Tekan Enter dua kali supaya tidak terpencet.", "Press Enter twice so it can't happen by accident.") : L.T("Tekan Enter.", "Press Enter."),
        });
    }

    // ---------- Alat kecil ----------
    private static readonly Regex Pass = new(@"^(?:buat\s+)?(?:kata\s+)?(?:sandi|password|passphrase|pw)(?:\s+(?:baru|acak|kuat))?(?:\s+(?<n>\d{1,3}))?$", O);
    private static readonly Regex Rand = new(@"^(?:acak|random|angka acak)\s*(?<a>-?\d{1,9})?\s*(?:-|sampai|to|\.\.|s/d)?\s*(?<b>-?\d{1,9})?$", O);
    private static readonly Regex Count = new(@"^(?:hitung\s+(?:kata|huruf|karakter)|count\s+(?:words|characters|chars)|jumlah\s+kata)(?:\s+(?<t>.+))?$", O | RegexOptions.Singleline);

    private static void Tools(string s, string lq, DateTime now, List<LaunchItem> list, string? lastClip)
    {
        var m = Pass.Match(lq);
        if (m.Success)
        {
            int n = m.Groups["n"].Success ? Math.Clamp(int.Parse(m.Groups["n"].Value), 8, 64) : 16;
            var pw = Password(n);
            list.Add(new LaunchItem
            {
                Name = pw, Kind = "secret", Path = pw, Glyph = "lock",
                Subtitle = L.T($"Sandi acak {n} karakter. Enter menyalinnya, dan sandi ini tidak masuk riwayat salinan.", $"Random {n}-character password. Enter copies it, and it stays out of your copy history."),
            });
            return;
        }
        if (lq is "uuid" or "guid" or "buat uuid")
        {
            var g = Guid.NewGuid().ToString();
            list.Add(Info(g, L.T("UUID acak. ", "Random UUID. ") + Copy, g, "code"));
            return;
        }
        if (lq is "lempar koin" or "koin" or "flip coin" or "coin")
        {
            var side = RandomInt() % 2 == 0 ? L.T("Gambar", "Heads") : L.T("Angka", "Tails");
            list.Add(Info(side, L.T("Hasil lempar koin. Ketik lagi untuk melempar ulang.", "Coin flip. Type it again to flip again."), side, "sparkle"));
            return;
        }
        if (lq is "dadu" or "lempar dadu" or "dice" or "roll dice" or "roll")
        {
            var v = (RandomInt() % 6 + 1).ToString();
            list.Add(Info(v, L.T("Hasil dadu. Ketik lagi untuk melempar ulang.", "Dice roll. Type it again to roll again."), v, "sparkle"));
            return;
        }
        if ((m = Rand.Match(lq)).Success)
        {
            long a = 1, b = 100;
            if (m.Groups["a"].Success && m.Groups["b"].Success) { a = long.Parse(m.Groups["a"].Value); b = long.Parse(m.Groups["b"].Value); }
            else if (m.Groups["a"].Success) b = long.Parse(m.Groups["a"].Value);
            if (a > b) (a, b) = (b, a);
            if (b - a > int.MaxValue - 1) return;
            var v = (a + RandomInt() % (b - a + 1)).ToString(CultureInfo.InvariantCulture);
            list.Add(Info(v, L.T($"Angka acak dari {a} sampai {b}. ", $"Random number from {a} to {b}. ") + Copy, v, "sparkle"));
            return;
        }
        if ((m = Count.Match(s)).Success)
        {
            var t = m.Groups["t"].Success ? m.Groups["t"].Value : lastClip;
            if (string.IsNullOrWhiteSpace(t)) return;
            int words = Regex.Matches(t, @"\S+").Count, chars = t.Length, noSpace = t.Count(c => !char.IsWhiteSpace(c));
            var res = L.T($"{words:N0} kata, {chars:N0} karakter", $"{words:N0} words, {chars:N0} characters");
            var from = m.Groups["t"].Success ? "" : L.T("Dari teks yang terakhir kamu salin. ", "From the text you copied last. ");
            list.Add(Info(res, from + L.T($"{noSpace:N0} karakter tanpa spasi. ", $"{noSpace:N0} without spaces. ") + Copy, res, "doc"));
            return;
        }
        if (lq is "ip" or "alamat ip" or "ip saya" or "my ip" or "ip address")
        {
            var ips = LocalIps();
            if (ips.Count == 0) { list.Add(Info(L.T("Belum tersambung ke jaringan", "Not connected to a network"), L.T("Tidak ada alamat IP lokal.", "No local IP address."), "", "wifi")); return; }
            list.Add(Info(ips[0], (ips.Count > 1 ? L.T($"Alamat lain: {string.Join(", ", ips.Skip(1))}. ", $"Others: {string.Join(", ", ips.Skip(1))}. ") : "") + L.T("Alamat IP di jaringan lokal. ", "Your address on the local network. ") + Copy, ips[0], "wifi"));
            return;
        }
        if (lq is "uptime" or "menyala" or "lama menyala" or "sudah berapa lama menyala")
        {
            var up = TimeSpan.FromMilliseconds(Environment.TickCount64);
            var t = Span(up);
            list.Add(Info(L.T($"Menyala {t}", $"On for {t}"), L.T($"Sejak {DatePhrase.Long((now - up).Date)} pukul {(now - up):HH.mm}. ", $"Since {DatePhrase.Long((now - up).Date)} at {(now - up):HH:mm}. ") + L.T("Mulai ulang sesekali membuat Windows tetap segar.", "A restart now and then keeps Windows fresh."), t, "clock"));
        }
    }

    public static string Span(TimeSpan t)
    {
        if (t.TotalMinutes < 60) return L.T($"{(int)t.TotalMinutes} menit", $"{(int)t.TotalMinutes} min");
        if (t.TotalHours < 48) return L.T($"{(int)t.TotalHours} jam {t.Minutes} menit", $"{(int)t.TotalHours} h {t.Minutes} min");
        return L.T($"{(int)t.TotalDays} hari {t.Hours} jam", $"{(int)t.TotalDays} days {t.Hours} h");
    }

    public static string Password(int n)
    {
        // Tanpa huruf yang mirip (l, I, O, 0) supaya mudah dibaca dan diketik ulang.
        const string lower = "abcdefghijkmnopqrstuvwxyz", upper = "ABCDEFGHJKLMNPQRSTUVWXYZ", digits = "23456789", sym = "!@#$%&*?-_+=";
        var all = lower + upper + digits + sym;
        var c = new char[n];
        c[0] = lower[RandomNumberGenerator.GetInt32(lower.Length)];
        c[1] = upper[RandomNumberGenerator.GetInt32(upper.Length)];
        c[2] = digits[RandomNumberGenerator.GetInt32(digits.Length)];
        c[3] = sym[RandomNumberGenerator.GetInt32(sym.Length)];
        for (int i = 4; i < n; i++) c[i] = all[RandomNumberGenerator.GetInt32(all.Length)];
        // Acak urutannya supaya jenis huruf tidak selalu di depan.
        for (int i = n - 1; i > 0; i--) { int j = RandomNumberGenerator.GetInt32(i + 1); (c[i], c[j]) = (c[j], c[i]); }
        return new string(c);
    }

    private static List<string> LocalIps()
    {
        var res = new List<string>();
        try
        {
            foreach (var ni in NetworkInterface.GetAllNetworkInterfaces())
            {
                if (ni.OperationalStatus != OperationalStatus.Up || ni.NetworkInterfaceType == NetworkInterfaceType.Loopback) continue;
                foreach (var a in ni.GetIPProperties().UnicastAddresses)
                    if (a.Address.AddressFamily == AddressFamily.InterNetwork) res.Add(a.Address.ToString());
            }
        }
        catch { }
        return res.Distinct().ToList();
    }

    // ---------- Hitungan tambahan ----------
    private static readonly Regex Sqrt = new(@"^(?:akar(?:\s+kuadrat)?(?:\s+dari)?|sqrt|√)\s*\(?\s*(?<n>\d+(?:[.,]\d+)?)\s*\)?$", O);
    private static readonly Regex Fact = new(@"^(?<n>\d{1,3})\s*!$", O);
    private static readonly Regex PctOf = new(@"^(?<p>\d+(?:[.,]\d+)?)\s*%\s*(?:dari|of)\s*(?<n>\d+(?:[.,]\d+)*)$", O);

    private static void MathExtra(string s, string lq, List<LaunchItem> list)
    {
        var m = Sqrt.Match(lq);
        if (m.Success && double.TryParse(m.Groups["n"].Value.Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out var n))
        {
            var r = Units.Short(Math.Sqrt(n));
            list.Add(new LaunchItem { Name = "= " + r, Kind = "calc", Path = r, Subtitle = L.T($"Akar kuadrat dari {Units.Short(n)}. Enter menyalin hasilnya.", $"Square root of {Units.Short(n)}. Enter copies it.") });
            return;
        }
        if ((m = Fact.Match(lq)).Success)
        {
            int k = int.Parse(m.Groups["n"].Value);
            if (k > 170) return;
            double f = 1;
            for (int i = 2; i <= k; i++) f *= i;
            var r = f < 1e15 ? Calc.Format(f) : f.ToString("0.###E+0", CultureInfo.InvariantCulture);
            list.Add(new LaunchItem { Name = "= " + r, Kind = "calc", Path = r, Subtitle = L.T($"Faktorial {k}. Enter menyalin hasilnya.", $"{k} factorial. Enter copies it.") });
            return;
        }
        if ((m = PctOf.Match(lq)).Success && Calc.TryEval($"{m.Groups["p"].Value}/100*{m.Groups["n"].Value}", out var v))
        {
            var r = Calc.Format(v);
            list.Add(new LaunchItem { Name = "= " + r, Kind = "calc", Path = r, Subtitle = L.T($"{m.Groups["p"].Value}% dari {m.Groups["n"].Value}. Enter menyalin hasilnya.", $"{m.Groups["p"].Value}% of {m.Groups["n"].Value}. Enter copies it.") });
        }
    }

    // ---------- Pengaturan Byte Bar ----------
    public static (string page, string id, string en, string keys)[] BarSettings => new[]
    {
        ("look", "Tampilan", "Appearance", "tampilan tema warna aksen gaya bar mengambang penuh ukuran ikon rata tengah kiri kaca transparan bahasa appearance theme accent color style icon size align glass language"),
        ("behavior", "Perilaku", "Behavior", "perilaku jam 12 am pm hijriah senin pengingat bunyi sembunyi otomatis auto hide gerak animasi cuaca kota saku lagu musik salinan baterai pratinjau volume startup mulai bersama windows behavior weather shelf clipboard battery preview motion"),
        ("about", "Tentang", "About", "tentang versi update pembaruan versi baru cadangan pulihkan log about version backup restore"),
        ("home", "Beranda", "Home", "beranda cara memakai bantuan panduan home help guide"),
    };
}
