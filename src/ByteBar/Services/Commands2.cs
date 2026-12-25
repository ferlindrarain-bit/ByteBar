using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Numerics;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace ByteBar.Services;

/// <summary>Alat kecil tambahan di Start (2.1): teks, angka, uang, waktu, tanggal, dan iseng.</summary>
public static partial class Commands
{
    private const string N = @"-?\d+(?:[.,]\d+)*";

    private static bool Num(string s, out double v) => Units.TryNumber(s.Trim(), out v);

    private static List<double>? Nums(string s)
    {
        // Angka dipisah spasi, titik koma, atau koma yang diikuti spasi (koma tanpa spasi adalah desimal).
        var parts = Regex.Split(s.Trim(), @"\s*;\s*|,\s+|\s+(?:dan|and)\s+|\s+");
        var res = new List<double>();
        foreach (var p in parts)
        {
            if (p.Length == 0) continue;
            if (!Num(p, out var v)) return null;
            res.Add(v);
        }
        return res.Count >= 2 && res.Count <= 200 ? res : null;
    }

    private static LaunchItem Res(string name, string sub, string copy, string glyph = "calc") =>
        new() { Name = name, Subtitle = sub + " " + Copy, Kind = "info", Path = copy, Glyph = glyph };

    private static string F(double v) => Calc.Format(Math.Round(v, 2));

    private static Match M(string pattern, string s) => Regex.Match(s, pattern, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Singleline);

    private static void More(string s, string lq, DateTime now, List<LaunchItem> list)
    {
        if (TextTools(s, lq, list)) return;
        if (NumberTools(s, lq, list)) return;
        if (MoneyTools(lq, list)) return;
        if (TimeTools(lq, now, list)) return;
        if (DateTools(lq, now, list)) return;
        FunTools(lq, now, list);
    }

    // ---------- Teks ----------
    private static bool TextTools(string s, string lq, List<LaunchItem> list)
    {
        Match m;
        string? Body(string pattern) { var mm = M(pattern, s); return mm.Success ? mm.Groups["t"].Value : null; }
        string? t;
        if ((t = Body(@"^(?:dari\s+base64|decode\s+base64|base64\s+decode)\s+(?<t>.+)$")) != null)
        {
            try
            {
                var txt = new UTF8Encoding(false, true).GetString(Convert.FromBase64String(t.Trim()));
                list.Add(Res(Clips.Preview(txt, 60), L.T("Isi teks base64 itu.", "The decoded text."), txt, "code"));
            }
            catch { list.Add(Info(L.T("Bukan base64 yang sah", "Not valid base64"), L.T("Periksa lagi teksnya.", "Check the text again."), "", "code")); }
            return true;
        }
        if ((t = Body(@"^(?:base64|encode\s+base64|ke\s+base64)\s+(?<t>.+)$")) != null)
        {
            var b = Convert.ToBase64String(Encoding.UTF8.GetBytes(t));
            list.Add(Res(Clips.Preview(b, 60), L.T("Teks dalam base64.", "The text in base64."), b, "code"));
            return true;
        }
        if ((t = Body(@"^(?:url\s+decode|decode\s+url)\s+(?<t>.+)$")) != null)
        {
            var d = Uri.UnescapeDataString(t.Trim());
            list.Add(Res(Clips.Preview(d, 60), L.T("Alamat yang sudah diuraikan.", "The decoded text."), d, "globe"));
            return true;
        }
        if ((t = Body(@"^(?:url\s+encode|encode\s+url)\s+(?<t>.+)$")) != null)
        {
            var e = Uri.EscapeDataString(t.Trim());
            list.Add(Res(Clips.Preview(e, 60), L.T("Aman dipakai di alamat web.", "Safe to use in a web address."), e, "globe"));
            return true;
        }
        if ((m = M(@"^(?<h>sha256|sha1|md5)\s+(?<t>.+)$", s)).Success)
        {
            var bytes = Encoding.UTF8.GetBytes(m.Groups["t"].Value);
            var algo = m.Groups["h"].Value.ToLowerInvariant();
            var hash = algo switch { "md5" => MD5.HashData(bytes), "sha1" => SHA1.HashData(bytes), _ => SHA256.HashData(bytes) };
            var hex = Convert.ToHexString(hash).ToLowerInvariant();
            list.Add(Res(Clips.Preview(hex, 44), L.T($"Sidik {algo.ToUpperInvariant()} dari teks itu.", $"{algo.ToUpperInvariant()} hash of the text."), hex, "code"));
            return true;
        }
        if ((t = Body(@"^(?:huruf\s+besar|kapital|uppercase|upper\s*case)\s+(?<t>.+)$")) != null) { var r = t.ToUpper(L.Culture); list.Add(Res(Clips.Preview(r, 60), L.T("Semua huruf besar.", "All upper case."), r, "doc")); return true; }
        if ((t = Body(@"^(?:huruf\s+kecil|lowercase|lower\s*case)\s+(?<t>.+)$")) != null) { var r = t.ToLower(L.Culture); list.Add(Res(Clips.Preview(r, 60), L.T("Semua huruf kecil.", "All lower case."), r, "doc")); return true; }
        if ((t = Body(@"^(?:huruf\s+judul|judul|title\s*case)\s+(?<t>.+)$")) != null) { var r = L.Culture.TextInfo.ToTitleCase(t.ToLower(L.Culture)); list.Add(Res(Clips.Preview(r, 60), L.T("Setiap kata diawali huruf besar.", "Each word capitalised."), r, "doc")); return true; }
        if ((t = Body(@"^(?:balik|balikkan|reverse)\s+(?<t>.+)$")) != null)
        {
            var r = string.Concat(Elements(t).Reverse());
            list.Add(Res(Clips.Preview(r, 60), L.T("Teksnya dibalik.", "The text reversed."), r, "doc"));
            return true;
        }
        if (lq is "lorem" or "lorem ipsum")
        {
            const string lorem = "Lorem ipsum dolor sit amet, consectetur adipiscing elit, sed do eiusmod tempor incididunt ut labore et dolore magna aliqua. Ut enim ad minim veniam, quis nostrud exercitation ullamco laboris nisi ut aliquip ex ea commodo consequat.";
            list.Add(Res("Lorem ipsum dolor sit amet…", L.T("Teks contoh untuk desain, 2 kalimat.", "Placeholder text, 2 sentences."), lorem, "doc"));
            return true;
        }
        return false;
    }

    private static IEnumerable<string> Elements(string t)
    {
        var e = StringInfo.GetTextElementEnumerator(t);
        while (e.MoveNext()) yield return (string)e.Current;
    }

    // ---------- Angka ----------
    private static bool NumberTools(string s, string lq, List<LaunchItem> list)
    {
        Match m;
        // Basis bilangan
        if ((m = M(@"^(?<n>0x[0-9a-f]+|0b[01]+|0o[0-7]+|\d+)\s+(?:ke|to|jadi|in)\s+(?<b>hex|heksa|heksadesimal|hexadecimal|biner|binary|bin|oktal|octal|desimal|decimal|des)$", lq)).Success
            || (m = M(@"^(?<b>hex|heksa|biner|binary|oktal|octal|desimal|decimal)\s+(?<n>0x[0-9a-f]+|0b[01]+|0o[0-7]+|\d+)$", lq)).Success
            || (m = M(@"^(?<n>0x[0-9a-f]+|0b[01]+|0o[0-7]+)$", lq)).Success)
        {
            if (!ParseBase(m.Groups["n"].Value, out var v)) return false;
            var b = m.Groups["b"].Success ? m.Groups["b"].Value : "desimal";
            string r = b switch
            {
                "hex" or "heksa" or "heksadesimal" or "hexadecimal" => "0x" + v.ToString("X"),
                "biner" or "binary" or "bin" => "0b" + ToBase(v, 2),
                "oktal" or "octal" => "0o" + ToBase(v, 8),
                _ => v.ToString(CultureInfo.InvariantCulture),
            };
            list.Add(Res(r, L.T($"Dari {m.Groups["n"].Value}.", $"From {m.Groups["n"].Value}."), r.StartsWith("0") && r.Length > 2 && !char.IsDigit(r[1]) ? r[2..] : r, "code"));
            return true;
        }
        // Romawi
        if ((m = M(@"^(?:romawi|roman|angka romawi)\s+(?<n>\d{1,4})$", lq)).Success)
        {
            int n = int.Parse(m.Groups["n"].Value);
            if (n < 1 || n > 3999) return false;
            var r = ToRoman(n);
            list.Add(Res(r, L.T($"{n} dalam angka Romawi.", $"{n} in Roman numerals."), r));
            return true;
        }
        if ((m = M(@"^(?:romawi|roman|dari romawi)\s+(?<r>[ivxlcdm]+)$", lq)).Success || (m = M(@"^(?<r>[ivxlcdm]+)\s+(?:ke angka|to number)$", lq)).Success)
        {
            var n = FromRoman(m.Groups["r"].Value.ToUpperInvariant());
            if (n <= 0) return false;
            list.Add(Res(n.ToString(CultureInfo.InvariantCulture), L.T($"{m.Groups["r"].Value.ToUpperInvariant()} dalam angka biasa.", $"{m.Groups["r"].Value.ToUpperInvariant()} as a number."), n.ToString(CultureInfo.InvariantCulture)));
            return true;
        }
        // Terbilang
        if ((m = M(@"^(?:terbilang|eja|ejaan|in words|spell)\s+(?<n>" + N + ")$", lq)).Success || (m = M(@"^(?<n>" + N + @")\s+(?:terbilang|dalam kata|in words)$", lq)).Success)
        {
            if (!Num(m.Groups["n"].Value, out var v) || Math.Abs(v) >= 1e15 || v != Math.Floor(v)) return false;
            var w = L.English ? WordsEn((long)v) : Terbilang((long)v);
            list.Add(Res(Clips.Preview(w, 64), L.T($"{Calc.Format(v)} dalam kata-kata, misalnya untuk kuitansi.", $"{Calc.Format(v)} in words."), w, "doc"));
            return true;
        }
        // Rata-rata dan jumlah
        if ((m = M(@"^(?<k>rata-rata|rata rata|rerata|average|avg|mean|jumlahkan|total|sum|tertinggi|terbesar|max|terendah|terkecil|min)\s+(?<l>.+)$", lq)).Success && Nums(m.Groups["l"].Value) is { } xs)
        {
            var k = m.Groups["k"].Value;
            (double v, string what) r = k switch
            {
                "jumlahkan" or "total" or "sum" => (xs.Sum(), L.T("Jumlah", "Sum")),
                "tertinggi" or "terbesar" or "max" => (xs.Max(), L.T("Terbesar", "Largest")),
                "terendah" or "terkecil" or "min" => (xs.Min(), L.T("Terkecil", "Smallest")),
                _ => (xs.Average(), L.T("Rata-rata", "Average")),
            };
            list.Add(new LaunchItem { Name = "= " + F(r.v), Kind = "calc", Path = F(r.v), Subtitle = L.T($"{r.what} dari {xs.Count} angka. Enter menyalin hasilnya.", $"{r.what} of {xs.Count} numbers. Enter copies it.") });
            return true;
        }
        // Prima
        if ((m = M(@"^(?:prima|apakah)\s+(?<n>\d{1,15})(?:\s+prima)?\??$", lq)).Success || (m = M(@"^(?<n>\d{1,15})\s+(?:prima|bilangan prima|prime)\??$", lq)).Success)
        {
            long n = long.Parse(m.Groups["n"].Value);
            if (!lq.Contains("prima") && !lq.Contains("prime")) return false;
            bool p = IsPrime(n, out var factor);
            var name = p ? L.T($"{n} bilangan prima", $"{n} is prime") : L.T($"{n} bukan bilangan prima", $"{n} isn't prime");
            var sub = p ? L.T("Hanya habis dibagi 1 dan dirinya sendiri.", "Only divisible by 1 and itself.") : n < 2 ? L.T("Bilangan prima dimulai dari 2.", "Primes start at 2.") : L.T($"Habis dibagi {factor}.", $"Divisible by {factor}.");
            list.Add(Info(name, sub, n.ToString(CultureInfo.InvariantCulture), "calc"));
            return true;
        }
        // FPB dan KPK
        if ((m = M(@"^(?<k>fpb|gcd|faktor persekutuan terbesar|kpk|lcm|kelipatan persekutuan terkecil)\s+(?<l>.+)$", lq)).Success && Nums(m.Groups["l"].Value) is { } ns && ns.All(x => x >= 1 && x == Math.Floor(x) && x < 1e12))
        {
            bool g = m.Groups["k"].Value is "fpb" or "gcd" or "faktor persekutuan terbesar";
            BigInteger acc = (BigInteger)ns[0];
            foreach (var x in ns.Skip(1))
            {
                var bx = (BigInteger)x;
                acc = g ? BigInteger.GreatestCommonDivisor(acc, bx) : acc / BigInteger.GreatestCommonDivisor(acc, bx) * bx;
            }
            var r = acc.ToString(CultureInfo.InvariantCulture);
            list.Add(new LaunchItem { Name = "= " + r, Kind = "calc", Path = r, Subtitle = (g ? L.T("FPB dari ", "GCD of ") : L.T("KPK dari ", "LCM of ")) + string.Join(", ", ns.Select(F)) + L.T(". Enter menyalin hasilnya.", ". Enter copies it.") });
            return true;
        }
        // Berapa persen
        if ((m = M(@"^(?<a>" + N + @")\s+(?:itu\s+)?(?:berapa\s+)?(?:persen|%)\s+dari\s+(?<b>" + N + @")\??$", lq)).Success
            || (m = M(@"^(?<a>" + N + @")\s+dari\s+(?<b>" + N + @")\s+(?:itu\s+)?berapa\s+(?:persen|%)\??$", lq)).Success
            || (m = M(@"^what\s+percent\s+(?:of\s+)?(?<b>" + N + @")\s+is\s+(?<a>" + N + @")\??$", lq)).Success)
        {
            if (!Num(m.Groups["a"].Value, out var a) || !Num(m.Groups["b"].Value, out var b) || b == 0) return false;
            var r = F(a / b * 100) + "%";
            list.Add(new LaunchItem { Name = "= " + r, Kind = "calc", Path = r, Subtitle = L.T($"{F(a)} adalah {r} dari {F(b)}. Enter menyalin hasilnya.", $"{F(a)} is {r} of {F(b)}. Enter copies it.") });
            return true;
        }
        // Naik atau turun berapa persen
        if ((m = M(@"^(?:naik\s+|turun\s+|berubah\s+)?(?:dari|from)\s+(?<a>" + N + @")\s+(?:ke|jadi|menjadi|to)\s+(?<b>" + N + @")$", lq)).Success)
        {
            if (!Num(m.Groups["a"].Value, out var a) || !Num(m.Groups["b"].Value, out var b) || a == 0) return false;
            double pct = (b - a) / Math.Abs(a) * 100;
            var r = (pct >= 0 ? "+" : "") + F(pct) + "%";
            list.Add(new LaunchItem { Name = "= " + r, Kind = "calc", Path = r, Subtitle = (pct >= 0 ? L.T($"Naik {F(b - a)} dari {F(a)}.", $"Up {F(b - a)} from {F(a)}.") : L.T($"Turun {F(a - b)} dari {F(a)}.", $"Down {F(a - b)} from {F(a)}.")) + L.T(" Enter menyalin hasilnya.", " Enter copies it.") });
            return true;
        }
        return false;
    }

    private static bool ParseBase(string s, out long v)
    {
        v = 0;
        try
        {
            if (s.StartsWith("0x")) v = Convert.ToInt64(s[2..], 16);
            else if (s.StartsWith("0b")) v = Convert.ToInt64(s[2..], 2);
            else if (s.StartsWith("0o")) v = Convert.ToInt64(s[2..], 8);
            else v = long.Parse(s, CultureInfo.InvariantCulture);
            return v >= 0;
        }
        catch { return false; }
    }

    private static string ToBase(long v, int b) => v == 0 ? "0" : Convert.ToString(v, b);

    public static string ToRoman(int n)
    {
        var vals = new[] { (1000, "M"), (900, "CM"), (500, "D"), (400, "CD"), (100, "C"), (90, "XC"), (50, "L"), (40, "XL"), (10, "X"), (9, "IX"), (5, "V"), (4, "IV"), (1, "I") };
        var sb = new StringBuilder();
        foreach (var (v, r) in vals) while (n >= v) { sb.Append(r); n -= v; }
        return sb.ToString();
    }

    public static int FromRoman(string r)
    {
        int Val(char c) => c switch { 'I' => 1, 'V' => 5, 'X' => 10, 'L' => 50, 'C' => 100, 'D' => 500, 'M' => 1000, _ => 0 };
        int total = 0;
        for (int i = 0; i < r.Length; i++)
        {
            int v = Val(r[i]);
            if (i + 1 < r.Length && v < Val(r[i + 1])) total -= v; else total += v;
        }
        // Hanya bentuk baku yang diterima (misalnya IIII ditolak).
        return total is > 0 and < 4000 && ToRoman(total) == r ? total : 0;
    }

    public static string Terbilang(long n)
    {
        if (n == 0) return "nol";
        if (n < 0) return "minus " + Terbilang(-n);
        string[] satuan = { "", "satu", "dua", "tiga", "empat", "lima", "enam", "tujuh", "delapan", "sembilan", "sepuluh", "sebelas" };
        string Under1000(long x)
        {
            var parts = new List<string>();
            if (x >= 100) { parts.Add(x / 100 == 1 ? "seratus" : satuan[x / 100] + " ratus"); x %= 100; }
            if (x >= 20) { parts.Add(satuan[x / 10] + " puluh"); x %= 10; }
            else if (x >= 12) { parts.Add(satuan[x - 10] + " belas"); x = 0; }
            if (x > 0) parts.Add(satuan[x]);
            return string.Join(" ", parts);
        }
        var scales = new[] { (1_000_000_000_000L, "triliun"), (1_000_000_000L, "miliar"), (1_000_000L, "juta"), (1_000L, "ribu") };
        var res = new List<string>();
        foreach (var (v, name) in scales)
        {
            if (n < v) continue;
            long q = n / v;
            res.Add(v == 1000 && q == 1 ? "seribu" : Under1000(q) + " " + name);
            n %= v;
        }
        if (n > 0) res.Add(Under1000(n));
        return string.Join(" ", res);
    }

    public static string WordsEn(long n)
    {
        if (n == 0) return "zero";
        if (n < 0) return "minus " + WordsEn(-n);
        string[] ones = { "", "one", "two", "three", "four", "five", "six", "seven", "eight", "nine", "ten", "eleven", "twelve", "thirteen", "fourteen", "fifteen", "sixteen", "seventeen", "eighteen", "nineteen" };
        string[] tens = { "", "", "twenty", "thirty", "forty", "fifty", "sixty", "seventy", "eighty", "ninety" };
        string Under1000(long x)
        {
            var p = new List<string>();
            if (x >= 100) { p.Add(ones[x / 100] + " hundred"); x %= 100; }
            if (x >= 20) { p.Add(tens[x / 10] + (x % 10 > 0 ? "-" + ones[x % 10] : "")); x = 0; }
            if (x > 0) p.Add(ones[x]);
            return string.Join(" ", p);
        }
        var scales = new[] { (1_000_000_000_000L, "trillion"), (1_000_000_000L, "billion"), (1_000_000L, "million"), (1_000L, "thousand") };
        var res = new List<string>();
        foreach (var (v, name) in scales) { if (n < v) continue; res.Add(Under1000(n / v) + " " + name); n %= v; }
        if (n > 0) res.Add(Under1000(n));
        return string.Join(" ", res);
    }

    private static bool IsPrime(long n, out long factor)
    {
        factor = 0;
        if (n < 2) return false;
        if (n % 2 == 0) { factor = 2; return n == 2; }
        long lim = (long)Math.Sqrt(n);
        for (long i = 3; i <= lim; i += 2) if (n % i == 0) { factor = i; return false; }
        return true;
    }

    // ---------- Uang ----------
    private static bool MoneyTools(string lq, List<LaunchItem> list)
    {
        Match m;
        // Diskon
        if ((m = M(@"^diskon\s+(?<p>" + N + @")\s*%\s+(?:dari\s+)?(?<n>" + N + @")$", lq)).Success || (m = M(@"^(?<n>" + N + @")\s+(?:diskon|potongan|off)\s+(?<p>" + N + @")\s*%$", lq)).Success || (m = M(@"^(?<p>" + N + @")\s*%\s+off\s+(?<n>" + N + @")$", lq)).Success)
        {
            if (!Num(m.Groups["n"].Value, out var n) || !Num(m.Groups["p"].Value, out var p) || p < 0 || p > 100) return false;
            var cut = n * p / 100;
            list.Add(new LaunchItem { Name = "= " + F(n - cut), Kind = "calc", Path = F(n - cut), Subtitle = L.T($"Harga setelah diskon {F(p)}%. Hemat {F(cut)}. Enter menyalin hasilnya.", $"Price after {F(p)}% off. You save {F(cut)}. Enter copies it.") });
            return true;
        }
        // Pajak
        if ((m = M(@"^(?<k>ppn|pajak|tax|vat)\s+(?<p>" + N + @")\s*%\s+(?:dari\s+)?(?<n>" + N + @")$", lq)).Success || (m = M(@"^(?<n>" + N + @")\s*\+\s*(?<k>ppn|pajak|tax|vat)\s+(?<p>" + N + @")\s*%$", lq)).Success)
        {
            if (!Num(m.Groups["n"].Value, out var n) || !Num(m.Groups["p"].Value, out var p) || p < 0 || p > 100) return false;
            var tax = n * p / 100;
            list.Add(new LaunchItem { Name = "= " + F(n + tax), Kind = "calc", Path = F(n + tax), Subtitle = L.T($"Termasuk pajak {F(p)}% sebesar {F(tax)}. Enter menyalin hasilnya.", $"Including {F(p)}% tax of {F(tax)}. Enter copies it.") });
            return true;
        }
        // Bagi rata
        if ((m = M(@"^(?:bagi|split)\s+(?<n>" + N + @")\s+(?:ke|untuk|jadi|by|between|for)\s+(?<k>\d{1,4})\s*(?:orang|people|ppl)?$", lq)).Success || (m = M(@"^(?<n>" + N + @")\s+(?:dibagi|bagi)\s+(?<k>\d{1,4})\s+(?:orang|people)$", lq)).Success)
        {
            if (!Num(m.Groups["n"].Value, out var n)) return false;
            int k = int.Parse(m.Groups["k"].Value);
            if (k < 2) return false;
            var each = Math.Ceiling(n / k * 100) / 100;
            list.Add(new LaunchItem { Name = "= " + F(each), Kind = "calc", Path = F(each), Subtitle = L.T($"Per orang, kalau {F(n)} dibagi rata ke {k} orang. Enter menyalin hasilnya.", $"Each, when {F(n)} is split between {k} people. Enter copies it.") });
            return true;
        }
        return false;
    }

    // ---------- Waktu ----------
    private static readonly Dictionary<string, int> Zones = new(StringComparer.OrdinalIgnoreCase) { ["wib"] = 7, ["wita"] = 8, ["wit"] = 9, ["utc"] = 0, ["gmt"] = 0 };

    private static bool TimeTools(string lq, DateTime now, List<LaunchItem> list)
    {
        Match m;
        // Lama antara dua jam
        if ((m = M(@"^(?:dari\s+)?(?:jam\s+|pukul\s+)?(?<h1>\d{1,2})(?:[.:](?<m1>\d{2}))?\s*(?:sampai|s/d|sd|-|–|hingga|until|to)\s*(?:jam\s+|pukul\s+)?(?<h2>\d{1,2})(?:[.:](?<m2>\d{2}))?$", lq)).Success
            && (lq.Contains(':') || lq.Contains('.') || lq.Contains("jam") || lq.Contains("pukul")))
        {
            int h1 = int.Parse(m.Groups["h1"].Value), h2 = int.Parse(m.Groups["h2"].Value);
            int m1 = m.Groups["m1"].Success ? int.Parse(m.Groups["m1"].Value) : 0, m2 = m.Groups["m2"].Success ? int.Parse(m.Groups["m2"].Value) : 0;
            if (h1 > 24 || h2 > 24 || m1 > 59 || m2 > 59) return false;
            int mins = (h2 * 60 + m2) - (h1 * 60 + m1);
            if (mins <= 0) mins += 24 * 60;
            var r = Span(TimeSpan.FromMinutes(mins));
            list.Add(Res(r, L.T($"Dari {h1:00}.{m1:00} sampai {h2:00}.{m2:00}" + (mins > 0 && h2 * 60 + m2 < h1 * 60 + m1 ? " (lewat tengah malam)." : "."), $"From {h1:00}:{m1:00} to {h2:00}:{m2:00}."), r, "clock"));
            return true;
        }
        // WIB, WITA, WIT, UTC
        if ((m = M(@"^(?:jam\s+|pukul\s+)?(?<h>\d{1,2})(?:[.:](?<mi>\d{2}))?\s*(?<a>wib|wita|wit|utc|gmt)\s+(?:ke|to|di|jadi|in)\s+(?<b>wib|wita|wit|utc|gmt)$", lq)).Success)
        {
            int h = int.Parse(m.Groups["h"].Value), mi = m.Groups["mi"].Success ? int.Parse(m.Groups["mi"].Value) : 0;
            if (h > 24 || mi > 59) return false;
            int t = ((h * 60 + mi + (Zones[m.Groups["b"].Value] - Zones[m.Groups["a"].Value]) * 60) % 1440 + 1440) % 1440;
            var r = $"{t / 60:00}.{t % 60:00} {m.Groups["b"].Value.ToUpperInvariant()}";
            list.Add(Res(r, L.T($"Sama dengan {h:00}.{mi:00} {m.Groups["a"].Value.ToUpperInvariant()}.", $"Same as {h:00}:{mi:00} {m.Groups["a"].Value.ToUpperInvariant()}."), r, "clock"));
            return true;
        }
        // Waktu Unix
        if ((m = M(@"^(?:unix|epoch|timestamp)(?:\s+(?<n>\d{9,13}))?$", lq)).Success)
        {
            if (!m.Groups["n"].Success)
            {
                var ts = new DateTimeOffset(now).ToUnixTimeSeconds().ToString(CultureInfo.InvariantCulture);
                list.Add(Res(ts, L.T("Waktu Unix sekarang, dalam detik.", "The Unix time now, in seconds."), ts, "clock"));
                return true;
            }
            long n = long.Parse(m.Groups["n"].Value);
            var dto = m.Groups["n"].Value.Length >= 12 ? DateTimeOffset.FromUnixTimeMilliseconds(n) : DateTimeOffset.FromUnixTimeSeconds(n);
            var local = dto.ToLocalTime().DateTime;
            var r = DatePhrase.Long(local) + " " + local.ToString("HH.mm.ss", L.Culture);
            list.Add(Res(r, L.T($"Dalam waktu komputer ini. UTC: {dto.UtcDateTime:yyyy-MM-dd HH:mm:ss}.", $"In this PC's time. UTC: {dto.UtcDateTime:yyyy-MM-dd HH:mm:ss}."), r, "clock"));
            return true;
        }
        return false;
    }

    // ---------- Tanggal ----------
    private static readonly string[] HijriMonths = { "Muharram", "Safar", "Rabiul Awal", "Rabiul Akhir", "Jumadil Awal", "Jumadil Akhir", "Rajab", "Syaban", "Ramadan", "Syawal", "Zulkaidah", "Zulhijah" };

    /// <summary>Tanggal Hijriah perkiraan (kalender Umm al-Qura). Bisa beda sehari dengan penetapan pemerintah.</summary>
    public static string? Hijri(DateTime d)
    {
        try
        {
            var c = new UmAlQuraCalendar();
            if (d < c.MinSupportedDateTime || d > c.MaxSupportedDateTime) return null;
            return $"{c.GetDayOfMonth(d)} {HijriMonths[c.GetMonth(d) - 1]} {c.GetYear(d)} H";
        }
        catch { return null; }
    }

    private static bool DateTools(string lq, DateTime now, List<LaunchItem> list)
    {
        Match m;
        var today = now.Date;
        if (lq is "hijriah" or "hijri" or "tanggal hijriah" or "tanggal islam" or "islamic date")
        {
            var h = Hijri(today);
            if (h == null) return false;
            list.Add(Res(h, L.T("Perkiraan untuk hari ini. Penetapan resmi bisa beda sehari.", "An estimate for today. The official date can differ by a day."), h, "calendar"));
            return true;
        }
        if ((m = M(@"^(?:hijriah|hijri)\s+(?<d>.+)$", lq)).Success && DatePhrase.TryParse(m.Groups["d"].Value, today, out var hd) && Hijri(hd) is { } hs)
        {
            list.Add(Res(hs, $"{DatePhrase.Long(hd)}. " + L.T("Perkiraan, penetapan resmi bisa beda sehari.", "An estimate, the official date can differ by a day."), hs, "calendar"));
            return true;
        }
        // Umur
        if ((m = M(@"^(?:umur|usia|age)\s+(?:dari\s+|lahir\s+|born\s+)*(?<d>.+)$", lq)).Success)
        {
            var ds = m.Groups["d"].Value.Trim();
            DateTime born;
            if (Regex.IsMatch(ds, @"^\d{4}$")) born = new DateTime(int.Parse(ds), 1, 1);
            else if (!Regex.IsMatch(ds, @"\d{4}") || !DatePhrase.TryParse(ds, today, out born)) return false;
            if (born > today || born.Year < 1900) return false;
            int y = today.Year - born.Year - (today < born.AddYears(today.Year - born.Year) ? 1 : 0);
            var next = born.AddYears(y + 1);
            bool yearOnly = Regex.IsMatch(ds, @"^\d{4}$");
            var r = yearOnly ? L.T($"{today.Year - born.Year} tahun", $"{today.Year - born.Year} years") : L.T($"{y} tahun", $"{y} years old");
            var sub = yearOnly ? L.T($"Tahun ini genap {today.Year - born.Year} tahun.", $"Turns {today.Year - born.Year} this year.")
                : (L.T($"Ulang tahun berikutnya {DatePhrase.Long(next)}, {DatePhrase.Relative(next, today)}.", $"Next birthday {DatePhrase.Long(next)}, {DatePhrase.Relative(next, today)}."));
            if (!yearOnly && born.Month == today.Month && born.Day == today.Day) sub = L.T("Ulang tahunnya hari ini.", "It's their birthday today.");
            list.Add(Res(r, sub, r, "calendar"));
            return true;
        }
        // Hari kerja
        if ((m = M(@"^(?:hari\s+kerja|workdays?|business\s+days?)\s+(?:sampai|menuju|until|to|ke)\s+(?<d>.+)$", lq)).Success && DatePhrase.TryParse(m.Groups["d"].Value, today, out var end) && end >= today && (end - today).TotalDays <= 3660)
        {
            int n = 0;
            for (var d = today; d <= end; d = d.AddDays(1))
                if (d.DayOfWeek is not DayOfWeek.Saturday and not DayOfWeek.Sunday && Holidays.On(d) == null) n++;
            var r = L.T($"{n} hari kerja", $"{n} workdays");
            list.Add(Res(r, L.T($"Dari hari ini sampai {DatePhrase.Long(end)}, tanpa Sabtu, Minggu, dan libur bertanggal tetap.", $"From today to {DatePhrase.Long(end)}, without weekends and fixed holidays."), r, "calendar"));
            return true;
        }
        // Kabisat
        if ((m = M(@"^(?:kabisat|tahun kabisat|leap year|leap)\s+(?<y>\d{4})\??$", lq)).Success || (m = M(@"^(?<y>\d{4})\s+(?:kabisat|leap year)\??$", lq)).Success)
        {
            int y = int.Parse(m.Groups["y"].Value);
            if (y < 1) return false;
            bool leap = DateTime.IsLeapYear(y);
            var r = leap ? L.T($"{y} tahun kabisat", $"{y} is a leap year") : L.T($"{y} bukan tahun kabisat", $"{y} isn't a leap year");
            list.Add(Info(r, leap ? L.T("Februari punya 29 hari, setahun 366 hari.", "February has 29 days, the year 366.") : L.T("Februari punya 28 hari, setahun 365 hari.", "February has 28 days, the year 365."), y.ToString(), "calendar"));
            return true;
        }
        // Jumlah hari dalam bulan
        if ((m = M(@"^(?:berapa\s+)?(?:jumlah\s+)?hari\s+(?:di\s+|dalam\s+)?(?:bulan\s+)?(?<m>[a-z]+)(?:\s+(?<y>\d{4}))?\??$", lq)).Success && DatePhrase.Month(m.Groups["m"].Value) is int mo && mo > 0)
        {
            int y = m.Groups["y"].Success ? int.Parse(m.Groups["y"].Value) : today.Year;
            if (y < 1 || y > 9999) return false;
            int n = DateTime.DaysInMonth(y, mo);
            var name = new DateTime(y, mo, 1).ToString("MMMM yyyy", L.Culture);
            var r = L.T($"{n} hari", $"{n} days");
            list.Add(Info(r, L.T($"Jumlah hari di {name}.", $"Days in {name}."), n.ToString(), "calendar"));
            return true;
        }
        // Zodiak
        if ((m = M(@"^(?:zodiak|zodiac|bintang)\s+(?<d>.+)$", lq)).Success && DatePhrase.TryParse(m.Groups["d"].Value, today, out var zd))
        {
            var z = Zodiac(zd);
            list.Add(Info(z, L.T($"Zodiak untuk {zd.ToString("d MMMM", L.Culture)}.", $"Star sign for {zd.ToString("d MMMM", L.Culture)}."), z, "sparkle"));
            return true;
        }
        if ((m = M(@"^shio\s+(?<y>\d{4})$", lq)).Success)
        {
            int y = int.Parse(m.Groups["y"].Value);
            string[] shio = { "Tikus", "Kerbau", "Macan", "Kelinci", "Naga", "Ular", "Kuda", "Kambing", "Monyet", "Ayam", "Anjing", "Babi" };
            string[] en = { "Rat", "Ox", "Tiger", "Rabbit", "Dragon", "Snake", "Horse", "Goat", "Monkey", "Rooster", "Dog", "Pig" };
            int i = ((y - 1900) % 12 + 12) % 12;
            var r = L.T($"Shio {shio[i]}", en[i]);
            list.Add(Info(r, L.T($"Untuk tahun {y}. Yang lahir di Januari atau awal Februari bisa ikut shio tahun sebelumnya, tergantung tanggal Imlek.", $"For {y}. Births in January or early February may belong to the year before, depending on Lunar New Year."), shio[i], "sparkle"));
            return true;
        }
        return false;
    }

    public static string Zodiac(DateTime d)
    {
        int md = d.Month * 100 + d.Day;
        var (id, en) = md switch
        {
            >= 321 and <= 419 => ("Aries", "Aries"), >= 420 and <= 520 => ("Taurus", "Taurus"), >= 521 and <= 620 => ("Gemini", "Gemini"),
            >= 621 and <= 722 => ("Cancer", "Cancer"), >= 723 and <= 822 => ("Leo", "Leo"), >= 823 and <= 922 => ("Virgo", "Virgo"),
            >= 923 and <= 1022 => ("Libra", "Libra"), >= 1023 and <= 1121 => ("Scorpio", "Scorpio"), >= 1122 and <= 1221 => ("Sagitarius", "Sagittarius"),
            >= 120 and <= 218 => ("Aquarius", "Aquarius"), >= 219 and <= 320 => ("Pisces", "Pisces"), _ => ("Capricorn", "Capricorn"),
        };
        return L.T(id, en);
    }

    // ---------- Iseng dan alat kecil ----------
    private static readonly (string[] names, int w, int h)[] Papers =
    {
        (new[] { "a0" }, 841, 1189), (new[] { "a1" }, 594, 841), (new[] { "a2" }, 420, 594), (new[] { "a3" }, 297, 420), (new[] { "a4" }, 210, 297),
        (new[] { "a5" }, 148, 210), (new[] { "a6" }, 105, 148), (new[] { "b5" }, 176, 250), (new[] { "f4", "folio" }, 215, 330),
        (new[] { "letter" }, 216, 279), (new[] { "legal" }, 216, 356),
    };

    private static void FunTools(string lq, DateTime now, List<LaunchItem> list)
    {
        Match m;
        if ((m = M(@"^(?:ukuran\s+)?(?:kertas\s+)?(?<p>a[0-6]|b5|f4|folio|letter|legal)(?:\s+(?:size|ukuran))?$", lq)).Success && (lq.Contains("kertas") || lq.Contains("ukuran") || lq.Contains("size") || lq is "f4" or "folio"))
        {
            var p = Papers.First(x => x.names.Contains(m.Groups["p"].Value));
            var r = $"{p.w} x {p.h} mm";
            list.Add(Res(r, L.T($"Kertas {m.Groups["p"].Value.ToUpperInvariant()}, atau {p.w / 25.4:0.##} x {p.h / 25.4:0.##} inci.", $"{m.Groups["p"].Value.ToUpperInvariant()} paper, or {p.w / 25.4:0.##} x {p.h / 25.4:0.##} in."), r, "doc"));
            return;
        }
        if ((m = M(@"^(?:pin|buat pin|pin acak|random pin)(?:\s+(?<n>\d{1,2}))?$", lq)).Success)
        {
            int n = m.Groups["n"].Success ? Math.Clamp(int.Parse(m.Groups["n"].Value), 4, 12) : 6;
            var pin = string.Concat(Enumerable.Range(0, n).Select(_ => (char)('0' + RandomNumberGenerator.GetInt32(10))));
            list.Add(new LaunchItem { Name = pin, Kind = "secret", Path = pin, Glyph = "lock", Subtitle = L.T($"PIN acak {n} angka. Enter menyalinnya, dan tidak masuk riwayat salinan.", $"Random {n}-digit PIN. Enter copies it, kept out of copy history.") });
            return;
        }
        if (lq is "warna acak" or "random color" or "random colour")
        {
            int r = RandomNumberGenerator.GetInt32(256), g = RandomNumberGenerator.GetInt32(256), b = RandomNumberGenerator.GetInt32(256);
            var hex = $"#{r:X2}{g:X2}{b:X2}";
            list.Add(new LaunchItem { Name = hex, Kind = "info", Glyph = "color:" + hex, Path = hex, Subtitle = L.T("Warna acak. Ketik lagi untuk yang lain. Enter menyalin kodenya.", "A random colour. Type again for another. Enter copies the code.") });
            return;
        }
        if ((m = M(@"^(?:pilih|pilihkan|pilih acak|pick|choose)\s+(?:antara\s+|between\s+|satu\s+)?(?<l>.+)$", lq)).Success)
        {
            var items = Regex.Split(m.Groups["l"].Value, @"\s*,\s*|\s+atau\s+|\s+or\s+|\s*/\s*").Where(x => x.Length > 0).Distinct().ToList();
            if (items.Count < 2 || items.Count > 50) return;
            var pick = items[RandomNumberGenerator.GetInt32(items.Count)];
            pick = char.ToUpper(pick[0], L.Culture) + pick[1..];
            list.Add(Info(pick, L.T($"Dipilih acak dari {items.Count} pilihan. Ketik lagi untuk mengundi ulang.", $"Picked at random from {items.Count}. Type again to redraw."), pick, "sparkle"));
        }
    }
}
