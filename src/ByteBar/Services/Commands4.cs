using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

namespace ByteBar.Services;

/// <summary>Alat kecil tambahan di Start (2.2, bagian kedua): daftar, statistik, pecahan, gajian, untung.</summary>
public static partial class Commands
{
    private static void More3(string s, string lq, DateTime now, List<LaunchItem> list)
    {
        if (ListTools(s, lq, list)) return;
        if (StatTools(lq, list)) return;
        if (PayTools(lq, now, list)) return;
        ProfitTools(lq, list);
    }

    private static bool ListTools(string s, string lq, List<LaunchItem> list)
    {
        Match m;
        if ((m = M(@"^(?<k>urutkan|sort|urut\s+terbalik|sort\s+desc)\s+(?<l>.+)$", s)).Success)
        {
            var items = Regex.Split(m.Groups["l"].Value, @"\s*,\s*|\n").Where(x => x.Length > 0).ToList();
            if (items.Count < 2) return false;
            var cmp = StringComparer.Create(L.Culture, true);
            items = items.Select(x => x.Trim()).OrderBy(x => double.TryParse(x.Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out var d) ? d : double.NaN).ThenBy(x => x, cmp).ToList();
            if (m.Groups["k"].Value.Contains("terbalik") || m.Groups["k"].Value.Contains("desc")) items.Reverse();
            var r = string.Join(", ", items);
            list.Add(Res(Clips.Preview(r, 60), L.T($"{items.Count} item diurutkan.", $"{items.Count} items sorted."), r, "doc"));
            return true;
        }
        if ((m = M(@"^(?:hapus\s+duplikat|unik|dedup|unique)\s+(?<l>.+)$", s)).Success)
        {
            var items = Regex.Split(m.Groups["l"].Value, @"\s*,\s*").Where(x => x.Length > 0).Select(x => x.Trim()).ToList();
            var uniq = items.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            if (items.Count < 2) return false;
            var r = string.Join(", ", uniq);
            list.Add(Res(Clips.Preview(r, 60), L.T($"{items.Count - uniq.Count} duplikat dihapus, sisa {uniq.Count}.", $"{items.Count - uniq.Count} duplicates removed, {uniq.Count} left."), r, "doc"));
            return true;
        }
        if ((m = M(@"^(?:hapus\s+baris\s+kosong|remove\s+empty\s+lines)\s+(?<t>.+)$", s)).Success)
        {
            var r = string.Join("\n", m.Groups["t"].Value.Split('\n').Where(x => x.Trim().Length > 0));
            list.Add(Res(Clips.Preview(r, 60), L.T("Baris kosong dihapus.", "Empty lines removed."), r, "doc"));
            return true;
        }
        if ((m = M(@"^(?:inisial|singkatan|initials)\s+(?<t>.+)$", s)).Success)
        {
            var r = string.Concat(Regex.Matches(m.Groups["t"].Value, @"\p{L}+").Select(x => char.ToUpper(x.Value[0], L.Culture)));
            if (r.Length == 0) return false;
            list.Add(Res(r, L.T("Huruf pertama setiap kata.", "First letter of each word."), r, "doc"));
            return true;
        }
        return false;
    }

    private static bool StatTools(string lq, List<LaunchItem> list)
    {
        Match m;
        if ((m = M(@"^(?<k>median|nilai tengah|modus|mode|simpangan baku|standar deviasi|stdev|sd)\s+(?<l>.+)$", lq)).Success && Nums(m.Groups["l"].Value) is { } xs)
        {
            var k = m.Groups["k"].Value;
            string name, what;
            if (k is "median" or "nilai tengah")
            {
                var o = xs.OrderBy(x => x).ToList();
                double med = o.Count % 2 == 1 ? o[o.Count / 2] : (o[o.Count / 2 - 1] + o[o.Count / 2]) / 2;
                name = F(med); what = L.T("Median", "Median");
            }
            else if (k is "modus" or "mode")
            {
                var g = xs.GroupBy(x => x).OrderByDescending(x => x.Count()).ToList();
                if (g[0].Count() == 1) { list.Add(Info(L.T("Tidak ada modus", "No mode"), L.T("Setiap angka muncul sekali.", "Every number appears once."), "", "calc")); return true; }
                name = string.Join(", ", g.TakeWhile(x => x.Count() == g[0].Count()).Select(x => F(x.Key))); what = L.T($"Modus, muncul {g[0].Count()} kali", $"Mode, appears {g[0].Count()} times");
            }
            else
            {
                var avg = xs.Average();
                var sd = Math.Sqrt(xs.Sum(x => (x - avg) * (x - avg)) / (xs.Count - 1));
                name = F(sd); what = L.T("Simpangan baku sampel", "Sample standard deviation");
            }
            list.Add(new LaunchItem { Name = "= " + name, Kind = "calc", Path = name, Subtitle = L.T($"{what} dari {xs.Count} angka. Enter menyalin.", $"{what} of {xs.Count} numbers. Enter copies it.") });
            return true;
        }
        if ((m = M(@"^(?:bulatkan|round)\s+(?<n>" + N + @")(?:\s+(?<d>\d)\s*(?:desimal|angka|decimals?))?$", lq)).Success && Num(m.Groups["n"].Value, out var v))
        {
            int d = m.Groups["d"].Success ? int.Parse(m.Groups["d"].Value) : 0;
            var r = Calc.Format(Math.Round(v, d, MidpointRounding.AwayFromZero));
            list.Add(new LaunchItem { Name = "= " + r, Kind = "calc", Path = r, Subtitle = L.T($"Dibulatkan ke {d} angka di belakang koma. Enter menyalin.", $"Rounded to {d} decimals. Enter copies it.") });
            return true;
        }
        if ((m = M(@"^(?:pecahan|fraction)\s+(?<n>" + N + @")$", lq)).Success && Num(m.Groups["n"].Value, out var fv) && Math.Abs(fv) < 1e6)
        {
            var (a, b) = ToFraction(fv);
            var r = b == 1 ? a.ToString(CultureInfo.InvariantCulture) : $"{a}/{b}";
            list.Add(Res(r, L.T($"{Calc.Format(fv)} sebagai pecahan.", $"{Calc.Format(fv)} as a fraction."), r, "calc"));
            return true;
        }
        if ((m = M(@"^(?:akar\s+pangkat\s+3|akar\s+tiga|cbrt|cube\s+root)\s+(?<n>" + N + @")$", lq)).Success && Num(m.Groups["n"].Value, out var cv))
        {
            var r = Units.Short(Math.Cbrt(cv));
            list.Add(new LaunchItem { Name = "= " + r, Kind = "calc", Path = r, Subtitle = L.T($"Akar pangkat tiga dari {Calc.Format(cv)}. Enter menyalin.", $"Cube root of {Calc.Format(cv)}. Enter copies it.") });
            return true;
        }
        if ((m = M(@"^(?:kuadrat|square)\s+(?<n>" + N + @")$", lq)).Success && Num(m.Groups["n"].Value, out var sv) && Math.Abs(sv) < 1e7)
        {
            var r = Calc.Format(sv * sv);
            list.Add(new LaunchItem { Name = "= " + r, Kind = "calc", Path = r, Subtitle = L.T($"{Calc.Format(sv)} dikali dirinya sendiri. Enter menyalin.", $"{Calc.Format(sv)} squared. Enter copies it.") });
            return true;
        }
        if ((m = M(@"^(?:faktor|faktorisasi|faktor prima|factor|factors)\s+(?<n>\d{1,12})$", lq)).Success)
        {
            long n = long.Parse(m.Groups["n"].Value);
            if (n < 2) return false;
            var f = new List<long>();
            long x = n;
            for (long p = 2; p * p <= x; p++) while (x % p == 0) { f.Add(p); x /= p; }
            if (x > 1) f.Add(x);
            var r = string.Join(" x ", f.GroupBy(y => y).Select(g => g.Count() > 1 ? $"{g.Key}^{g.Count()}" : g.Key.ToString(CultureInfo.InvariantCulture)));
            list.Add(Res(r, L.T($"Faktor prima dari {n}.", $"Prime factors of {n}."), r, "calc"));
            return true;
        }
        if ((m = M(@"^(?:ganjil\s+genap|ganjil|genap|odd\s+or\s+even)\s+(?<n>-?\d{1,15})$", lq)).Success || (m = M(@"^(?<n>-?\d{1,15})\s+(?:ganjil\s+atau\s+genap|ganjil|genap)\??$", lq)).Success)
        {
            long n = long.Parse(m.Groups["n"].Value);
            var r = n % 2 == 0 ? L.T($"{n} genap", $"{n} is even") : L.T($"{n} ganjil", $"{n} is odd");
            list.Add(Info(r, n % 2 == 0 ? L.T("Habis dibagi 2.", "Divisible by 2.") : L.T("Bersisa 1 kalau dibagi 2.", "Leaves 1 when divided by 2."), n.ToString(), "calc"));
            return true;
        }
        return false;
    }

    public static (long a, long b) ToFraction(double v)
    {
        // Pecahan terdekat dengan penyebut sampai 10000 (pecahan berlanjut).
        long sign = v < 0 ? -1 : 1;
        v = Math.Abs(v);
        long h1 = 1, h0 = 0, k1 = 0, k0 = 1;
        double x = v;
        for (int i = 0; i < 40; i++)
        {
            long a = (long)Math.Floor(x);
            long h2 = a * h1 + h0, k2 = a * k1 + k0;
            if (k2 > 10000) break;
            h0 = h1; h1 = h2; k0 = k1; k1 = k2;
            if (Math.Abs(v - (double)h1 / k1) < 1e-9) break;
            double frac = x - a;
            if (frac < 1e-12) break;
            x = 1 / frac;
        }
        return (sign * h1, k1);
    }

    private static bool PayTools(string lq, DateTime now, List<LaunchItem> list)
    {
        Match m;
        var today = now.Date;
        if ((m = M(@"^(?:gajian|gaji|payday)(?:\s+(?:tanggal|tgl\.?))?\s+(?<d>\d{1,2})$", lq)).Success)
        {
            int d = int.Parse(m.Groups["d"].Value);
            if (d < 1 || d > 31) return false;
            // Gajian jatuh di tanggal itu, atau di hari terakhir bulan yang lebih pendek.
            DateTime Pay(DateTime month) => new(month.Year, month.Month, Math.Min(d, DateTime.DaysInMonth(month.Year, month.Month)));
            var next = Pay(today);
            if (next < today) next = Pay(today.AddMonths(1));
            int days = (int)(next - today).TotalDays;
            var r = days == 0 ? L.T("Hari ini gajian", "Payday is today") : L.T($"{days} hari lagi", $"{days} days to go");
            list.Add(Res(r, L.T($"Gajian berikutnya {DatePhrase.Long(next)}.", $"Next payday {DatePhrase.Long(next)}."), days.ToString(), "calendar"));
            return true;
        }
        if (lq is "akhir bulan" or "end of month" or "sisa bulan")
        {
            var end = new DateTime(today.Year, today.Month, DateTime.DaysInMonth(today.Year, today.Month));
            var r = DatePhrase.Long(end);
            list.Add(Res(r, L.T($"Akhir bulan ini, {DatePhrase.Relative(end, today)}.", $"The end of this month, {DatePhrase.Relative(end, today)}."), r, "calendar"));
            return true;
        }
        if (lq is "minggu ini" or "this week" or "pekan ini")
        {
            int back = ((int)today.DayOfWeek + 6) % 7;
            var mon = today.AddDays(-back);
            var r = $"{mon.ToString("d MMM", L.Culture)} - {mon.AddDays(6).ToString("d MMM yyyy", L.Culture)}";
            list.Add(Res(r, L.T($"Senin sampai Minggu, minggu ke-{ISOWeek.GetWeekOfYear(today)}.", $"Monday to Sunday, week {ISOWeek.GetWeekOfYear(today)}."), r, "calendar"));
            return true;
        }
        if ((m = M(@"^(?<n>\d{1,3})\s+hari\s+kerja\s+(?:lagi|dari sekarang)$", lq)).Success || (m = M(@"^(?<n>\d{1,3})\s+(?:business|working)\s+days\s+from\s+now$", lq)).Success)
        {
            int n = int.Parse(m.Groups["n"].Value), c = 0;
            var d = today;
            while (c < n) { d = d.AddDays(1); if (d.DayOfWeek is not DayOfWeek.Saturday and not DayOfWeek.Sunday && Holidays.On(d) == null) c++; }
            var r = DatePhrase.Long(d);
            list.Add(Res(r, L.T($"{n} hari kerja dari hari ini, tanpa akhir pekan dan libur bertanggal tetap.", $"{n} workdays from today, skipping weekends and fixed holidays."), r, "calendar"));
            return true;
        }
        return false;
    }

    private const string MN2 = @"\d+(?:[.,]\d+)*\s*(?:ribu|rb|k|juta|jt|miliar|milyar)?";

    private static void ProfitTools(string lq, List<LaunchItem> list)
    {
        Match m;
        if ((m = M(@"^(?:untung|laba|margin|profit)\s+(?:modal\s+)?(?<a>" + MN2 + @")\s+(?:jual\s+)?(?<b>" + MN2 + @")$", lq)).Success && Money(m.Groups["a"].Value, out var a) && Money(m.Groups["b"].Value, out var b) && a > 0 && b > 0)
        {
            var p = b - a;
            list.Add(new LaunchItem { Name = "= " + F(p), Kind = "calc", Path = F(p), Subtitle = L.T($"{(p >= 0 ? "Untung" : "Rugi")} dari modal {F(a)} dan harga jual {F(b)}. Margin {F(p / b * 100)}%, naik {F(p / a * 100)}% dari modal. Enter menyalin.", $"{(p >= 0 ? "Profit" : "Loss")} from cost {F(a)} and price {F(b)}. Margin {F(p / b * 100)}%, markup {F(p / a * 100)}%. Enter copies it.") });
            return;
        }
        if ((m = M(@"^(?:harga\s+satuan|per\s+item|unit\s+price)\s+(?<a>" + MN2 + @")\s*(?:/|untuk|for)?\s*(?<n>\d{1,6})\s*(?:pcs|buah|biji|item|items|lusin)?$", lq)).Success && Money(m.Groups["a"].Value, out var total))
        {
            int n = int.Parse(m.Groups["n"].Value);
            if (n < 1) return;
            var each = total / n;
            list.Add(new LaunchItem { Name = "= " + F(each), Kind = "calc", Path = F(each), Subtitle = L.T($"Harga per item, dari {F(total)} untuk {n} item. Enter menyalin.", $"Price per item, from {F(total)} for {n}. Enter copies it.") });
            return;
        }
        if ((m = M(@"^(?<dir>naik|tambah|turun|kurang)\s+(?<p>\d+(?:[.,]\d+)?)\s*%\s+(?:dari\s+)?(?<n>" + MN2 + @")$", lq)).Success && Money(m.Groups["n"].Value, out var bn) && Num(m.Groups["p"].Value, out var pc))
        {
            bool up = m.Groups["dir"].Value is "naik" or "tambah";
            var r = bn * (1 + (up ? pc : -pc) / 100);
            list.Add(new LaunchItem { Name = "= " + F(r), Kind = "calc", Path = F(r), Subtitle = L.T($"{F(bn)} {(up ? "naik" : "turun")} {F(pc)}%, selisih {F(Math.Abs(r - bn))}. Enter menyalin.", $"{F(bn)} {(up ? "up" : "down")} {F(pc)}%, a change of {F(Math.Abs(r - bn))}. Enter copies it.") });
        }
    }
}
