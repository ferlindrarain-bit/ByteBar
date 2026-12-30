using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace ByteBar.Services;

/// <summary>Alat kecil tambahan di Start (2.2): teks lanjutan, uang, perjalanan, waktu, tanggal Jawa, jaringan.</summary>
public static partial class Commands
{
    private static void More2(string s, string lq, DateTime now, List<LaunchItem> list)
    {
        if (TextTools2(s, lq, list)) return;
        if (MoneyTools2(lq, list)) return;
        if (TripTools(lq, list)) return;
        if (TimeTools2(lq, now, list)) return;
        if (DateTools2(lq, now, list)) return;
        TechTools(s, lq, list);
    }

    // ---------- Teks lanjutan ----------
    private static readonly Dictionary<char, string> MorseMap = new()
    {
        ['a'] = ".-", ['b'] = "-...", ['c'] = "-.-.", ['d'] = "-..", ['e'] = ".", ['f'] = "..-.", ['g'] = "--.", ['h'] = "....", ['i'] = "..", ['j'] = ".---",
        ['k'] = "-.-", ['l'] = ".-..", ['m'] = "--", ['n'] = "-.", ['o'] = "---", ['p'] = ".--.", ['q'] = "--.-", ['r'] = ".-.", ['s'] = "...", ['t'] = "-",
        ['u'] = "..-", ['v'] = "...-", ['w'] = ".--", ['x'] = "-..-", ['y'] = "-.--", ['z'] = "--..", ['0'] = "-----", ['1'] = ".----", ['2'] = "..---",
        ['3'] = "...--", ['4'] = "....-", ['5'] = ".....", ['6'] = "-....", ['7'] = "--...", ['8'] = "---..", ['9'] = "----.", ['.'] = ".-.-.-", [','] = "--..--", ['?'] = "..--..",
    };

    private static readonly string[] WordsForPass =
    {
        "apel", "bambu", "cahaya", "danau", "elang", "fajar", "gunung", "hujan", "intan", "jeruk", "kopi", "lautan", "mangga", "nanas", "ombak", "pelangi",
        "rambutan", "samudra", "tebu", "udara", "vanili", "wortel", "zaitun", "awan", "bintang", "cemara", "duku", "embun", "gelombang", "harimau", "jambu",
        "kelapa", "lumut", "melati", "nangka", "padi", "rusa", "salak", "tupai", "ubi", "waru", "bayam", "cendana", "durian", "garam", "hutan", "jati", "kancil",
        "lontar", "merak", "nila", "pala", "rotan", "sawah", "teratai", "angsa", "batik", "candi", "delima", "gajah", "kenari", "kunyit", "lada", "manggis",
    };

    private static bool TextTools2(string s, string lq, List<LaunchItem> list)
    {
        Match m;
        string? Body(string pattern) { var mm = M(pattern, s); return mm.Success ? mm.Groups["t"].Value : null; }
        string? t;
        if ((t = Body(@"^(?:rapikan\s+json|format\s+json|json\s+rapi|pretty\s+json)\s+(?<t>.+)$")) != null || (t = Body(@"^(?:ringkas\s+json|minify\s+json|json\s+ringkas)\s+(?<t>.+)$")) != null)
        {
            bool pretty = !Regex.IsMatch(lq, @"^(?:ringkas|minify|json\s+ringkas)");
            try
            {
                using var doc = JsonDocument.Parse(t);
                var r = JsonSerializer.Serialize(doc.RootElement, new JsonSerializerOptions { WriteIndented = pretty, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping });
                list.Add(Res(Clips.Preview(r, 60), pretty ? L.T($"JSON dirapikan, {r.Split('\n').Length} baris.", $"Formatted JSON, {r.Split('\n').Length} lines.") : L.T("JSON diringkas jadi satu baris.", "JSON on one line."), r, "code"));
            }
            catch (JsonException e) { list.Add(Info(L.T("JSON belum sah", "Invalid JSON"), L.T($"Ada kesalahan di baris {e.LineNumber + 1}.", $"There's a mistake on line {e.LineNumber + 1}."), "", "code")); }
            return true;
        }
        if ((t = Body(@"^(?:slug)\s+(?<t>.+)$")) != null)
        {
            var r = Slug(t);
            if (r.Length == 0) return false;
            list.Add(Res(r, L.T("Cocok untuk alamat web atau nama file.", "Good for web addresses and file names."), r, "globe"));
            return true;
        }
        if ((m = M(@"^(?<k>snake|camel|kebab|pascal)(?:\s*case)?\s+(?<t>.+)$", s)).Success)
        {
            var words = Regex.Matches(m.Groups["t"].Value, @"[\p{L}\p{N}]+").Select(x => x.Value.ToLowerInvariant()).ToList();
            if (words.Count == 0) return false;
            string Cap(string w) => char.ToUpperInvariant(w[0]) + w[1..];
            var r = m.Groups["k"].Value.ToLowerInvariant() switch
            {
                "snake" => string.Join("_", words),
                "kebab" => string.Join("-", words),
                "pascal" => string.Concat(words.Select(Cap)),
                _ => words[0] + string.Concat(words.Skip(1).Select(Cap)),
            };
            list.Add(Res(r, L.T("Gaya penamaan untuk kode.", "A naming style for code."), r, "code"));
            return true;
        }
        if ((t = Body(@"^(?:rapikan\s+spasi|hapus\s+spasi\s+ganda|trim)\s+(?<t>.+)$")) != null)
        {
            var r = Regex.Replace(t, @"[ \t]+", " ").Trim();
            list.Add(Res(Clips.Preview(r, 60), L.T("Spasi ganda dirapikan.", "Extra spaces removed."), r, "doc"));
            return true;
        }
        if ((t = Body(@"^(?:kalimat|sentence\s*case)\s+(?<t>.+)$")) != null)
        {
            var lower = t.ToLower(L.Culture);
            var r = Regex.Replace(lower, @"(^\s*\p{L})|([.!?]\s+\p{L})", x => x.Value.ToUpper(L.Culture));
            list.Add(Res(Clips.Preview(r, 60), L.T("Huruf besar di awal setiap kalimat.", "Capital at the start of each sentence."), r, "doc"));
            return true;
        }
        if ((m = M(@"^(?:acak\s+urutan|kocok|shuffle)\s+(?<l>.+)$", lq)).Success)
        {
            var items = Regex.Split(m.Groups["l"].Value, @"\s*,\s*").Where(x => x.Length > 0).ToList();
            if (items.Count < 2 || items.Count > 100) return false;
            for (int i = items.Count - 1; i > 0; i--) { int j = RandomNumberGenerator.GetInt32(i + 1); (items[i], items[j]) = (items[j], items[i]); }
            var r = string.Join(", ", items);
            list.Add(Res(Clips.Preview(r, 60), L.T($"{items.Count} pilihan diacak urutannya. Ketik lagi untuk mengacak ulang.", $"{items.Count} items shuffled. Type again to reshuffle."), r, "sparkle"));
            return true;
        }
        if ((t = Body(@"^(?:dari\s+morse|morse\s+decode)\s+(?<t>[.\-/ ]+)$")) != null)
        {
            var rev = MorseMap.ToDictionary(x => x.Value, x => x.Key);
            var words = t.Trim().Split(new[] { " / ", "/", "   " }, StringSplitOptions.RemoveEmptyEntries);
            var r = string.Join(" ", words.Select(w => string.Concat(w.Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(c => rev.TryGetValue(c, out var ch) ? ch : '?'))));
            list.Add(Res(r.ToUpperInvariant(), L.T("Isi sandi Morse itu.", "The decoded Morse."), r, "doc"));
            return true;
        }
        if ((t = Body(@"^(?:morse|ke\s+morse)\s+(?<t>.+)$")) != null)
        {
            var r = string.Join(" / ", t.ToLowerInvariant().Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(w => string.Join(" ", w.Where(MorseMap.ContainsKey).Select(c => MorseMap[c]))));
            if (r.Trim(' ', '/').Length == 0) return false;
            list.Add(Res(Clips.Preview(r, 60), L.T("Dalam sandi Morse. Huruf dipisah spasi, kata dipisah garis miring.", "In Morse. Letters split by spaces, words by slashes."), r, "doc"));
            return true;
        }
        if ((t = Body(@"^rot13\s+(?<t>.+)$")) != null)
        {
            var r = new string(t.Select(c => c is >= 'a' and <= 'z' ? (char)('a' + (c - 'a' + 13) % 26) : c is >= 'A' and <= 'Z' ? (char)('A' + (c - 'A' + 13) % 26) : c).ToArray());
            list.Add(Res(Clips.Preview(r, 60), L.T("Diputar 13 huruf. Ketik lagi untuk mengembalikan.", "Shifted 13 letters. Do it again to undo."), r, "doc"));
            return true;
        }
        if ((m = M(@"^(?:ascii|kode)\s+(?<c>\S)$", s)).Success)
        {
            var rune = char.ConvertToUtf32(m.Groups["c"].Value, 0);
            var r = rune.ToString(CultureInfo.InvariantCulture);
            list.Add(Res(r, $"\"{m.Groups["c"].Value}\" = U+{rune:X4}.", r, "code"));
            return true;
        }
        if ((m = M(@"^(?:char|karakter)\s+(?<n>\d{1,6})$", lq)).Success && int.Parse(m.Groups["n"].Value) is int cp && cp is >= 32 and <= 0x10FFFF && !(cp >= 0xD800 && cp <= 0xDFFF))
        {
            var r = char.ConvertFromUtf32(cp);
            list.Add(Res(r, $"U+{cp:X4}.", r, "code"));
            return true;
        }
        if ((m = M(@"^(?:frasa\s+sandi|passphrase|sandi\s+kata)(?:\s+(?<n>\d{1,2}))?$", lq)).Success)
        {
            int n = m.Groups["n"].Success ? Math.Clamp(int.Parse(m.Groups["n"].Value), 3, 10) : 4;
            var words = Enumerable.Range(0, n).Select(_ => WordsForPass[RandomNumberGenerator.GetInt32(WordsForPass.Length)]).ToList();
            var r = string.Join("-", words) + "-" + RandomNumberGenerator.GetInt32(10, 100);
            list.Add(new LaunchItem { Name = r, Kind = "secret", Path = r, Glyph = "lock", Subtitle = L.T($"Frasa sandi {n} kata, mudah diingat. Enter menyalinnya, dan tidak masuk riwayat salinan.", $"A {n}-word passphrase, easy to remember. Enter copies it, kept out of copy history.") });
            return true;
        }
        if ((t = Body(@"^(?:waktu\s+baca|lama\s+baca|reading\s+time)\s+(?<t>.+)$")) != null)
        {
            int words = Regex.Matches(t, @"\S+").Count;
            var mins = Math.Max(1, (int)Math.Round(words / 200.0));
            var r = L.T($"Sekitar {mins} menit", $"About {mins} min");
            list.Add(Res(r, L.T($"{words:N0} kata, dengan kecepatan baca sekitar 200 kata per menit.", $"{words:N0} words at about 200 words a minute."), r, "doc"));
            return true;
        }
        if ((t = Body(@"^(?:hitung\s+baris|count\s+lines)\s+(?<t>.+)$")) != null)
        {
            int lines = t.Split('\n').Length;
            var r = L.T($"{lines} baris", $"{lines} lines");
            list.Add(Res(r, L.T("Jumlah baris di teks itu.", "Lines in the text."), lines.ToString(), "doc"));
            return true;
        }
        return false;
    }

    public static string Slug(string t)
    {
        var norm = t.Normalize(NormalizationForm.FormD);
        var sb = new StringBuilder();
        foreach (var c in norm)
            if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark) sb.Append(c);
        var r = Regex.Replace(sb.ToString().ToLowerInvariant(), @"[^a-z0-9]+", "-").Trim('-');
        return r.Length > 80 ? r[..80].Trim('-') : r;
    }

    // ---------- Uang lanjutan ----------
    private static readonly Regex Big = new(@"^(?<n>-?\d+(?:[.,]\d+)*)\s*(?<u>ribu|rb|k|juta|jt|m|miliar|milyar|triliun)?$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    /// <summary>"12 juta", "1,5jt", "500rb", "250000".</summary>
    public static bool Money(string s, out double v)
    {
        v = 0;
        var m = Big.Match(s.Trim());
        if (!m.Success || !Num(m.Groups["n"].Value, out v)) return false;
        v *= m.Groups["u"].Value.ToLowerInvariant() switch
        {
            "ribu" or "rb" or "k" => 1e3, "juta" or "jt" or "m" => 1e6, "miliar" or "milyar" => 1e9, "triliun" => 1e12, _ => 1,
        };
        return v >= 0 && v < 1e15;
    }

    private const string MN = @"\d+(?:[.,]\d+)*\s*(?:ribu|rb|k|juta|jt|miliar|milyar|triliun)?";

    private static bool MoneyTools2(string lq, List<LaunchItem> list)
    {
        Match m;
        // Cicilan tetap (anuitas)
        if ((m = M(@"^(?:cicilan|kredit|angsuran|loan)\s+(?<n>" + MN + @")\s+(?<k>\d{1,3})\s*(?:bulan|bln|months?|x)\s+(?:bunga\s+)?(?<p>\d+(?:[.,]\d+)?)\s*%(?:\s*(?:per\s+tahun|setahun|/th|/tahun|a year))?$", lq)).Success)
        {
            if (!Money(m.Groups["n"].Value, out var n) || !Num(m.Groups["p"].Value, out var p)) return false;
            int k = int.Parse(m.Groups["k"].Value);
            if (k < 1 || p < 0 || p > 100) return false;
            double r = p / 100 / 12;
            double pay = r == 0 ? n / k : n * r / (1 - Math.Pow(1 + r, -k));
            list.Add(new LaunchItem { Name = "= " + F(pay), Kind = "calc", Path = F(pay), Subtitle = L.T($"Per bulan selama {k} bulan, bunga {F(p)}% per tahun. Total bayar {F(pay * k)}, bunganya {F(pay * k - n)}. Perkiraan, cek ke pemberi pinjaman. Enter menyalin.", $"Monthly for {k} months at {F(p)}% a year. Total {F(pay * k)}, interest {F(pay * k - n)}. An estimate. Enter copies it.") });
            return true;
        }
        // Bunga majemuk
        if ((m = M(@"^(?:bunga|tabungan|investasi|compound)\s+(?<n>" + MN + @")\s+(?<p>\d+(?:[.,]\d+)?)\s*%\s+(?<y>\d{1,3})\s*(?:tahun|th|years?)$", lq)).Success)
        {
            if (!Money(m.Groups["n"].Value, out var n) || !Num(m.Groups["p"].Value, out var p)) return false;
            int y = int.Parse(m.Groups["y"].Value);
            if (p < 0 || p > 100 || y < 1) return false;
            var end = n * Math.Pow(1 + p / 100, y);
            list.Add(new LaunchItem { Name = "= " + F(end), Kind = "calc", Path = F(end), Subtitle = L.T($"Setelah {y} tahun dengan bunga {F(p)}% per tahun yang ditambahkan tiap tahun. Naik {F(end - n)}. Enter menyalin.", $"After {y} years at {F(p)}% compounded yearly. Up {F(end - n)}. Enter copies it.") });
            return true;
        }
        // Zakat mal
        if ((m = M(@"^(?:zakat|zakat\s+mal|zakat\s+harta)\s+(?<n>" + MN + @")$", lq)).Success)
        {
            if (!Money(m.Groups["n"].Value, out var n)) return false;
            list.Add(new LaunchItem { Name = "= " + F(n * 0.025), Kind = "calc", Path = F(n * 0.025), Subtitle = L.T("2,5% dari harta itu. Zakat mal wajib bila sudah mencapai nisab dan tersimpan setahun. Enter menyalin.", "2.5% of that wealth. Enter copies it.") });
            return true;
        }
        // Tip
        if ((m = M(@"^tip\s+(?<p>\d+(?:[.,]\d+)?)\s*%\s+(?:dari\s+)?(?<n>" + MN + @")$", lq)).Success)
        {
            if (!Money(m.Groups["n"].Value, out var n) || !Num(m.Groups["p"].Value, out var p)) return false;
            var tip = n * p / 100;
            list.Add(new LaunchItem { Name = "= " + F(n + tip), Kind = "calc", Path = F(n + tip), Subtitle = L.T($"Termasuk tip {F(p)}% sebesar {F(tip)}. Enter menyalin.", $"Including a {F(p)}% tip of {F(tip)}. Enter copies it.") });
            return true;
        }
        // Angka dengan juta atau ribu: "1,5 juta" jadi 1.500.000
        if ((m = M(@"^(?<n>\d+(?:[.,]\d+)?)\s*(?<u>ribu|rb|juta|jt|miliar|milyar|triliun)$", lq)).Success && Money(lq, out var big))
        {
            list.Add(new LaunchItem { Name = "= " + Calc.Format(big), Kind = "calc", Path = Calc.Format(big), Subtitle = (L.English ? WordsEn((long)big) : Terbilang((long)big)) + L.T(". Enter menyalin angkanya.", ". Enter copies the number.") });
            return true;
        }
        return false;
    }

    // ---------- Perjalanan ----------
    private static bool TripTools(string lq, List<LaunchItem> list)
    {
        Match m;
        // Kecepatan rata-rata
        if ((m = M(@"^(?<d>" + N + @")\s*km\s+(?:dalam\s+|in\s+)?(?<h>" + N + @")\s*(?<u>jam|j|hours?|h|menit|mnt|min)$", lq)).Success)
        {
            if (!Num(m.Groups["d"].Value, out var d) || !Num(m.Groups["h"].Value, out var h) || h <= 0) return false;
            if (m.Groups["u"].Value.StartsWith("m")) h /= 60;
            var r = F(d / h) + " km/jam";
            list.Add(Res(r, L.T($"Kecepatan rata-rata untuk {F(d)} km.", $"Average speed over {F(d)} km."), r, "ruler"));
            return true;
        }
        // Waktu tempuh
        if ((m = M(@"^(?<d>" + N + @")\s*km\s+(?<v>" + N + @")\s*(?:km/jam|km/j|kmh|km/h|kpj)$", lq)).Success)
        {
            if (!Num(m.Groups["d"].Value, out var d) || !Num(m.Groups["v"].Value, out var v) || v <= 0) return false;
            var r = Span(TimeSpan.FromHours(d / v));
            list.Add(Res(r, L.T($"Waktu tempuh {F(d)} km pada {F(v)} km/jam, tanpa berhenti.", $"Travel time for {F(d)} km at {F(v)} km/h, without stops."), r, "clock"));
            return true;
        }
        // Irit bensin
        if ((m = M(@"^(?<d>" + N + @")\s*km\s+(?<l>" + N + @")\s*(?:liter|l|ltr)$", lq)).Success)
        {
            if (!Num(m.Groups["d"].Value, out var d) || !Num(m.Groups["l"].Value, out var l) || l <= 0 || d <= 0) return false;
            var r = F(d / l) + " km/liter";
            list.Add(Res(r, L.T($"Atau {F(l / d * 100)} liter per 100 km.", $"Or {F(l / d * 100)} litres per 100 km."), r, "ruler"));
            return true;
        }
        // Biaya bensin
        if ((m = M(@"^(?:bensin|bbm|fuel)\s+(?<d>" + N + @")\s*km\s+(?<e>" + N + @")\s*km/l(?:iter)?\s+(?<p>" + MN + @")(?:\s*/\s*l(?:iter)?)?$", lq)).Success)
        {
            if (!Num(m.Groups["d"].Value, out var d) || !Num(m.Groups["e"].Value, out var e) || e <= 0 || !Money(m.Groups["p"].Value, out var p)) return false;
            var cost = d / e * p;
            list.Add(new LaunchItem { Name = "= " + F(cost), Kind = "calc", Path = F(cost), Subtitle = L.T($"Bensin untuk {F(d)} km: {F(d / e)} liter. Enter menyalin.", $"Fuel for {F(d)} km: {F(d / e)} litres. Enter copies it.") });
            return true;
        }
        return false;
    }

    // ---------- Waktu lanjutan ----------
    private static bool TimeTools2(string lq, DateTime now, List<LaunchItem> list)
    {
        Match m;
        // "3 jam lagi jam berapa"
        if ((m = M(@"^(?:jam\s+berapa\s+)?(?<n>\d{1,4})\s*(?<u>menit|mnt|jam|hours?|minutes?|min)\s+(?:lagi|dari sekarang|from now)(?:\s+jam\s+berapa)?\??$", lq)).Success)
        {
            int n = int.Parse(m.Groups["n"].Value);
            var at = m.Groups["u"].Value.StartsWith("j") || m.Groups["u"].Value.StartsWith("h") ? now.AddHours(n) : now.AddMinutes(n);
            if ((at - now).TotalDays > 30) return false;
            var r = at.ToString(Settings.Current.Clock12 ? "h:mm tt" : "HH.mm", Settings.Current.Clock12 ? CultureInfo.InvariantCulture : L.Culture);
            var day = at.Date == now.Date ? L.T("hari ini", "today") : DatePhrase.Relative(at.Date, now.Date);
            list.Add(Res(r, L.T($"Pukul segitu {day}. Ketik \"ingatkan {n} {m.Groups["u"].Value} lagi\" untuk pengingat.", $"That's {day}."), r, "clock"));
            return true;
        }
        // "berapa lama lagi jam 17"
        if ((m = M(@"^(?:berapa\s+lama\s+lagi|tinggal\s+berapa\s+lama|how\s+long\s+until)\s+(?:jam\s+|pukul\s+)?(?<h>\d{1,2})(?:[.:](?<mi>\d{2}))?$", lq)).Success)
        {
            int h = int.Parse(m.Groups["h"].Value), mi = m.Groups["mi"].Success ? int.Parse(m.Groups["mi"].Value) : 0;
            if (h > 23 || mi > 59) return false;
            var at = now.Date.AddHours(h).AddMinutes(mi);
            if (at <= now) at = at.AddDays(1);
            var r = Span(at - now);
            list.Add(Res(r, L.T($"Sampai pukul {h:00}.{mi:00}" + (at.Date > now.Date ? " besok." : "."), $"Until {h:00}:{mi:00}" + (at.Date > now.Date ? " tomorrow." : ".")), r, "clock"));
            return true;
        }
        return false;
    }

    // ---------- Tanggal lanjutan ----------
    private static readonly string[] Pasaran = { "Legi", "Pahing", "Pon", "Wage", "Kliwon" };

    /// <summary>Nama pasaran Jawa (Legi, Pahing, Pon, Wage, Kliwon). 1 Januari 1900 jatuh pada Pahing.</summary>
    public static string PasaranOf(DateTime d)
    {
        int days = (int)(d.Date - new DateTime(1900, 1, 1)).TotalDays;
        return Pasaran[((days + 1) % 5 + 5) % 5];
    }

    /// <summary>Weton: hari dan pasaran, misalnya "Jumat Legi".</summary>
    public static string Weton(DateTime d)
    {
        var day = d.ToString("dddd", CultureInfo.GetCultureInfo("id-ID"));
        return char.ToUpper(day[0]) + day[1..] + " " + PasaranOf(d);
    }

    /// <summary>Fase bulan perkiraan: 0 = bulan baru, 0,5 = purnama.</summary>
    public static double MoonAge(DateTime d)
    {
        const double synodic = 29.530588853;
        var knownNew = new DateTime(2000, 1, 6, 18, 14, 0, DateTimeKind.Utc);
        var days = (d.ToUniversalTime() - knownNew).TotalDays;
        var age = days % synodic;
        if (age < 0) age += synodic;
        return age;
    }

    public static string MoonPhase(DateTime d)
    {
        var a = MoonAge(d.Date.AddHours(12));
        return a switch
        {
            < 1.85 => L.T("bulan baru", "new moon"),
            < 5.54 => L.T("bulan sabit awal", "waxing crescent"),
            < 9.23 => L.T("separuh awal", "first quarter"),
            < 12.92 => L.T("hampir purnama", "waxing gibbous"),
            < 16.61 => L.T("purnama", "full moon"),
            < 20.30 => L.T("purnama menyusut", "waning gibbous"),
            < 23.99 => L.T("separuh akhir", "last quarter"),
            < 27.68 => L.T("bulan sabit akhir", "waning crescent"),
            _ => L.T("bulan baru", "new moon"),
        };
    }

    private static bool DateTools2(string lq, DateTime now, List<LaunchItem> list)
    {
        Match m;
        var today = now.Date;
        if (lq is "weton" or "pasaran" or "weton hari ini")
        {
            var w = Weton(today);
            list.Add(Res(w, L.T("Weton hari ini menurut kalender Jawa.", "Today in the Javanese calendar."), w, "calendar"));
            return true;
        }
        if ((m = M(@"^(?:weton|pasaran)\s+(?<d>.+)$", lq)).Success && DatePhrase.TryParse(m.Groups["d"].Value, today, out var wd))
        {
            var w = Weton(wd);
            list.Add(Res(w, $"{DatePhrase.Long(wd)}. " + L.T("Hari dan pasaran Jawa.", "Javanese day and market day."), w, "calendar"));
            return true;
        }
        if (lq is "bulan" or "fase bulan" or "moon" or "moon phase" or "bulan malam ini")
        {
            var p = MoonPhase(now);
            var age = MoonAge(now);
            var nextFull = now.AddDays(((14.765 - age) % 29.53 + 29.53) % 29.53);
            var r = char.ToUpper(p[0]) + p[1..];
            list.Add(Res(r, L.T($"Umur bulan sekitar {age:0} hari. Purnama berikutnya sekitar {DatePhrase.Long(nextFull.Date)}.", $"About {age:0} days old. Next full moon around {DatePhrase.Long(nextFull.Date)}."), r, "moon"));
            return true;
        }
        // Selisih dua tanggal
        if ((m = M(@"^(?:dari\s+)?(?<a>.+?)\s+(?:sampai|hingga|s/d|ke|to|until)\s+(?<b>.+)$", lq)).Success && Regex.IsMatch(lq, @"[a-z]{3}") && !lq.Contains("jam") && !lq.Contains(" km")
            && DateExact(m.Groups["a"].Value, today, out var da) && DateExact(m.Groups["b"].Value, today, out var db))
        {
            if (db < da) (da, db) = (db, da);
            int days = (int)(db - da).TotalDays;
            var r = L.T($"{days:N0} hari", $"{days:N0} days");
            list.Add(Res(r, L.T($"Dari {DatePhrase.Long(da)} sampai {DatePhrase.Long(db)}, sekitar {days / 7} minggu {days % 7} hari.", $"From {DatePhrase.Long(da)} to {DatePhrase.Long(db)}, about {days / 7} weeks {days % 7} days."), days.ToString(), "calendar"));
            return true;
        }
        // "30 hari dari 1 januari"
        if ((m = M(@"^(?<n>\d{1,5})\s*(?<u>hari|minggu|bulan|days?|weeks?|months?)\s+(?:dari|setelah|sesudah|after|from)\s+(?<d>.+)$", lq)).Success && DateExact(m.Groups["d"].Value, today, out var from))
        {
            int n = int.Parse(m.Groups["n"].Value);
            var u = m.Groups["u"].Value;
            DateTime d;
            try { d = u.StartsWith("bulan") || u.StartsWith("month") ? from.AddMonths(n) : from.AddDays(u.StartsWith("minggu") || u.StartsWith("week") ? 7 * n : n); }
            catch { return false; }
            var r = DatePhrase.Long(d);
            list.Add(Res(r, L.T($"{n} {u} setelah {DatePhrase.Long(from)}.", $"{n} {u} after {DatePhrase.Long(from)}."), r, "calendar"));
            return true;
        }
        // Minggu ke-N
        if ((m = M(@"^(?:minggu\s+ke(?:-|\s)?|week\s+)(?<n>\d{1,2})(?:\s+(?<y>\d{4}))?$", lq)).Success)
        {
            int n = int.Parse(m.Groups["n"].Value), y = m.Groups["y"].Success ? int.Parse(m.Groups["y"].Value) : today.Year;
            if (n < 1 || n > ISOWeek.GetWeeksInYear(y)) return false;
            var mon = ISOWeek.ToDateTime(y, n, DayOfWeek.Monday);
            var r = $"{mon.ToString("d MMM", L.Culture)} - {mon.AddDays(6).ToString("d MMM yyyy", L.Culture)}";
            list.Add(Res(r, L.T($"Minggu ke-{n} tahun {y}, Senin sampai Minggu.", $"Week {n} of {y}, Monday to Sunday."), r, "calendar"));
            return true;
        }
        // Hari ke-N
        if ((m = M(@"^(?:hari\s+ke(?:-|\s)?|day\s+)(?<n>\d{1,3})(?:\s+(?<y>\d{4}))?$", lq)).Success)
        {
            int n = int.Parse(m.Groups["n"].Value), y = m.Groups["y"].Success ? int.Parse(m.Groups["y"].Value) : today.Year;
            if (n < 1 || n > (DateTime.IsLeapYear(y) ? 366 : 365)) return false;
            var d = new DateTime(y, 1, 1).AddDays(n - 1);
            var r = DatePhrase.Long(d);
            list.Add(Res(r, L.T($"Hari ke-{n} tahun {y}.", $"Day {n} of {y}."), r, "calendar"));
            return true;
        }
        // Kuartal dan progres tahun
        if (lq is "kuartal" or "triwulan" or "quarter")
        {
            int q = (today.Month - 1) / 3 + 1;
            var end = new DateTime(today.Year, q * 3, 1).AddMonths(1).AddDays(-1);
            var r = L.T($"Kuartal {q} {today.Year}", $"Q{q} {today.Year}");
            list.Add(Res(r, L.T($"Berakhir {DatePhrase.Long(end)}, {DatePhrase.Relative(end, today)}.", $"Ends {DatePhrase.Long(end)}, {DatePhrase.Relative(end, today)}."), $"Q{q}", "calendar"));
            return true;
        }
        if (lq is "progres tahun" or "sisa tahun" or "year progress" or "tahun ini")
        {
            var start = new DateTime(today.Year, 1, 1);
            double pct = (now - start).TotalDays / (DateTime.IsLeapYear(today.Year) ? 366 : 365) * 100;
            var r = $"{pct:0.0}%".Replace('.', L.English ? '.' : ',');
            list.Add(Res(r, L.T($"Tahun {today.Year} sudah berjalan sejauh ini. Sisa {(start.AddYears(1) - today).Days} hari.", $"Of {today.Year} has gone by. {(start.AddYears(1) - today).Days} days left."), r, "calendar"));
            return true;
        }
        return false;
    }

    /// <summary>Tanggal yang ditulis lengkap atau tanpa tahun; tanpa tahun dihitung tahun ini (boleh sudah lewat).</summary>
    private static bool DateExact(string s, DateTime today, out DateTime d)
    {
        s = s.Trim();
        if (Regex.IsMatch(s, @"\b\d{4}\b") || s is "hari ini" or "today" or "besok" or "tomorrow") return DatePhrase.TryParse(s, today, out d);
        if (!DatePhrase.TryParse(s, today, out d)) return false;
        // Tanpa tahun: pakai tahun ini walau sudah lewat.
        if (d.Year > today.Year && d.Month > 0)
        {
            try { d = new DateTime(today.Year, d.Month, d.Day); } catch { }
        }
        return true;
    }

    // ---------- Jaringan ----------
    private static bool TechTools(string s, string lq, List<LaunchItem> list)
    {
        var m = M(@"^(?:subnet\s+)?(?<ip>\d{1,3}(?:\.\d{1,3}){3})\s*/\s*(?<p>\d{1,2})$", lq);
        if (!m.Success || !IPAddress.TryParse(m.Groups["ip"].Value, out var ip) || ip.AddressFamily != System.Net.Sockets.AddressFamily.InterNetwork) return false;
        int p = int.Parse(m.Groups["p"].Value);
        if (p > 32) return false;
        var ab = ip.GetAddressBytes();
        uint addr = (uint)ab[0] << 24 | (uint)ab[1] << 16 | (uint)ab[2] << 8 | ab[3];
        uint mask = p == 0 ? 0 : uint.MaxValue << (32 - p);
        uint net = addr & mask, bc = net | ~mask;
        string Ip(uint v) => $"{v >> 24}.{(v >> 16) & 255}.{(v >> 8) & 255}.{v & 255}";
        long hosts = p >= 31 ? (p == 32 ? 1 : 2) : (long)(bc - net) - 1;
        var r = $"{Ip(net)} - {Ip(bc)}";
        list.Add(Res(r, L.T($"Netmask {Ip(mask)}, {hosts:N0} alamat untuk perangkat" + (p < 31 ? $", {Ip(net + 1)} sampai {Ip(bc - 1)}." : "."), $"Netmask {Ip(mask)}, {hosts:N0} usable addresses" + (p < 31 ? $", {Ip(net + 1)} to {Ip(bc - 1)}." : ".")), r, "wifi"));
        return true;
    }
}
