using System; using System.IO; using System.Linq;
using ByteBar; using ByteBar.Services;
// Teks yang diuji berbahasa Indonesia.
Environment.SetEnvironmentVariable("BYTEBAR_LANG", "id");
int fail = 0;
void Check(string n, bool ok) { if (!ok) { fail++; Console.WriteLine("GAGAL " + n); } }
double r;
Check("1+2", Calc.TryEval("1+2", out r) && r == 3);
Check("50%", Calc.TryEval("200*50%", out r) && r == 100);
Check("deep", !Calc.TryEval(new string('(', 5000) + "1" + new string(')', 5000), out r));
Check("minus", !Calc.TryEval(new string('-', 100000) + "1", out r));
Check("pow", !Calc.TryEval(string.Join("^", Enumerable.Repeat("2", 5000)), out r));
Check("div0", !Calc.TryEval("1/0", out r));
Check("arabic", !Calc.TryEval("١+٢", out r));
Check("empty parens", !Calc.TryEval("()", out r));
Check("bad", !Calc.TryEval("1++", out r));
Check("unbalanced", !Calc.TryEval("(1+2", out r));
Check("upd newer", Updates.IsNewer("v1.10.0", "1.9.0"));
Check("upd same", !Updates.IsNewer("v1.9.0", "1.9.0"));
Check("upd older", !Updates.IsNewer("v1.3.0", "1.9.0"));
Check("upd junk", !Updates.IsNewer("latest", "1.9.0"));
Check("upd beta", !Updates.IsNewer("v1.9.0-beta", "1.9.0"));
// Settings rusak
var dir = Path.Combine(Path.GetTempPath(), "bytebar-checks-" + Environment.ProcessId);
Environment.SetEnvironmentVariable("BYTEBAR_CONFIG_DIR", dir);
Directory.CreateDirectory(Settings.Folder);
var f = Path.Combine(Settings.Folder, "settings.json");
Settings.Load(); Settings.Current.Pinned.Add(new PinnedApp { Name = "A", Path = "/a" }); Settings.Save(false);
Settings.Load(); // membuat .bak
File.WriteAllText(f, "{ rusak");
Settings.Load();
Check("bak restore", Settings.Current.Pinned.Count == 1);
File.WriteAllText(f, "{\"Style\":null,\"Pinned\":null,\"Shelf\":null}");
Settings.Load();
Check("nulls", Settings.Current.Style == "Mengambang" && Settings.Current.Pinned != null && Settings.Current.Shelf != null);
File.WriteAllText(f, "");
Settings.Load();
Check("empty file uses bak", Settings.Current != null);
// Geocode / forecast parse
var g = Weather.ParseGeocode(System.Text.Json.JsonDocument.Parse("{\"results\":[]}").RootElement);
Check("geo empty", g == null);
var g2 = Weather.ParseGeocode(System.Text.Json.JsonDocument.Parse("{}").RootElement);
Check("geo none", g2 == null);
try { var fc = Weather.ParseForecast(System.Text.Json.JsonDocument.Parse("{\"current\":{}}").RootElement, "X"); Console.WriteLine("fc partial: " + (fc == null ? "null" : "ok")); }
catch (Exception e) { fail++; Console.WriteLine("GAGAL forecast partial: " + e.GetType().Name); }
try { var fc = Weather.ParseForecast(System.Text.Json.JsonDocument.Parse("{\"current\":{\"temperature_2m\":null,\"weather_code\":2},\"daily\":{\"time\":[\"2026-12-18\"],\"weather_code\":[1],\"temperature_2m_max\":[null],\"temperature_2m_min\":[20]}}").RootElement, "X"); Console.WriteLine("fc nulls: " + (fc == null ? "null" : "ok")); }
catch (Exception e) { fail++; Console.WriteLine("GAGAL forecast nulls: " + e.GetType().Name); }
foreach (var id in new[]{"", "a!", ".exe", "x!.exe", "Spotify.exe", "!"}) { try { ByteBar.Views.MediaCard.AppLabel(id); } catch (Exception e) { fail++; Console.WriteLine("GAGAL label " + id + " " + e.GetType().Name); } }
Check("label spotify", ByteBar.Views.MediaCard.AppLabel("SpotifyAB.Spotify!Spotify") == "Spotify");
Check("score empty", ByteBar.Views.LauncherView.Score("", "", "a") >= 0);

{
var now = new DateTime(2026,12,20,16,25,0);
void R(string q, string? exp, string? txt=null) {
  bool ok = ReminderParser.TryParse(q, now, out var w, out var t, out var tm);
  var got = ok ? w.ToString("yyyy-MM-dd HH:mm") : null;
  if (got != exp || (txt != null && t != txt)) { fail++; Console.WriteLine($"GAGAL R '{q}' -> {got} '{t}' (mau {exp} '{txt}')"); }
}
R("ingatkan 10 menit lagi angkat jemuran", "2026-12-20 16:35", "Angkat jemuran");
R("ingatkan aku 1 jam 30 menit lagi untuk telpon ibu", "2026-12-20 17:55", "Telpon ibu");
R("ingatkan jam 15.30 rapat", "2026-12-21 15:30", "Rapat");
R("ingatkan jam 5 jemput adik", "2026-12-20 17:00", "Jemput adik");
R("ingatkan jam 7 pagi olahraga", "2026-12-21 07:00", "Olahraga");
R("ingatkan besok jam 7 bayar listrik", "2026-12-21 07:00", "Bayar listrik");
R("ingatkan besok bayar listrik", "2026-12-21 09:00", "Bayar listrik");
R("ingatkan minum obat 2 jam lagi", "2026-12-20 18:25", "Minum obat");
R("ingetin 30m masak nasi", "2026-12-20 16:55", "Masak nasi");
R("timer 5 menit", "2026-12-20 16:30", "");
R("remind me in 20 min to call mom", "2026-12-20 16:45", "Call mom");
R("remind me at 9pm to stretch", "2026-12-20 21:00", "Stretch");
R("ingatkan pukul 20.00 nonton bola", "2026-12-20 20:00", "Nonton bola");
R("ingatkan jam 10 malam tidur", "2026-12-20 22:00", "Tidur");
R("ingatkan 0 menit", null);
R("ingatkan beli susu", null);
R("ingatkan 99 hari lagi", null);
R("jam tokyo", null);
R("chrome", null);
void C(string q, string? exp) { bool ok = Units.TryConvert(q, out var r, out _); var got = ok ? r : null; if (got != exp) { fail++; Console.WriteLine($"GAGAL C '{q}' -> {got} (mau {exp})"); } }
C("5 km ke mil", "3,107 mil");
C("100 f to c", "37,778 °C");
C("30 c ke f", "86 °F");
C("2 kg ke lb", "4,409 lb");
C("1,5 jam ke menit", "90 menit");
C("1 gb ke mb", "1.024 MB");
C("12 inch ke cm", "30,48 cm");
C("100 km/jam ke mph", "62,137 mph");
C("1 hektar ke m2", "10.000 m²");
C("5 ons ke gram", "500 g");
C("5 km ke kg", null);
C("5 ke km", null);
C("hello to world", null);
void W(string q, bool exp) { bool ok = WorldClock.TryAnswer(q, DateTime.UtcNow, out var l, out var t, out var d); if (ok != exp) { fail++; Console.WriteLine($"GAGAL W '{q}' -> {ok}"); } else if (ok) Console.WriteLine($"W {q}: {t} di {l}, {d}"); }
W("jam tokyo", true); W("waktu di london", true); W("time in new york", true); W("jam berapa di mekah", true); W("tokyo time", true); W("jam 15", false); W("jam atlantis", false); W("jam", false);
Console.WriteLine("ingat: " + Reminders.InText(TimeSpan.FromMinutes(95)) + " | " + Reminders.WhenText(now.AddDays(1).AddHours(-9), now) + " | " + Reminders.WhenText(now.AddDays(3), now));
}

{
void N(string q, string? exp) { bool ok = Notes.TryParse(q, out var t); var got = ok ? t : null; if (got != exp) { fail++; Console.WriteLine($"GAGAL N '{q}' -> {got}"); } }
N("catat beli telur", "Beli telur"); N("note buy eggs", "Buy eggs"); N("catatan: rapat jam 3", "Rapat jam 3"); N("catat", null); N("catatan", null); N("catat   ", null); N("chrome", null);
Settings.Current.ClipHistory = true;
for (int i = 0; i < 20; i++) Clips.Add("teks " + i);
Check("clip max", Clips.Items.Count == Clips.Max && Clips.Items[0] == "teks 19");
Clips.Add("teks 5"); Check("clip top", Clips.Items[0] == "teks 5" && Clips.Items.Count(x => x == "teks 5") == 1);
Clips.Add("   "); Check("clip blank", Clips.Items[0] == "teks 5");
Clips.Add(new string('a', 10000)); Check("clip long", Clips.Items[0].Length == 4000);
Check("preview", Clips.Preview("a\n\nb   c") == "a b c" && Clips.Preview(new string('x', 100)).Length == 70);
var sm = SysMeter.Read(); Check("meter", sm.Ram > 0 && sm.DiskTotalGb > 0);
}

{
SysStatus B(int pct, bool ch) => new SysStatus(0.5, false, true, pct, ch, 60, NetKind.Wifi, true);
void A(SysStatus? p, SysStatus c, BatteryAlert.Kind k) { var g = BatteryAlert.Check(p, c); if (g != k) { fail++; Console.WriteLine($"GAGAL bat {p?.Battery}->{c.Battery} {g} mau {k}"); } }
A(null, B(15, false), BatteryAlert.Kind.None);
A(B(21, false), B(20, false), BatteryAlert.Kind.Low);
A(B(20, false), B(19, false), BatteryAlert.Kind.None);
A(B(11, false), B(10, false), BatteryAlert.Kind.VeryLow);
A(B(10, false), B(9, false), BatteryAlert.Kind.None);
A(B(15, true), B(15, false), BatteryAlert.Kind.Low);
A(B(99, true), B(100, true), BatteryAlert.Kind.Full);
A(B(100, true), B(100, true), BatteryAlert.Kind.None);
A(B(50, false), B(5, false), BatteryAlert.Kind.VeryLow);
var now = new DateTime(2026,12,21,23,0,0);
Check("ago", RecentFiles.Ago(now.AddMinutes(-12), now) == "12 menit lalu" && RecentFiles.Ago(now.AddDays(-1), now) == "kemarin" && RecentFiles.Kind("a.PDF") == "PDF" && RecentFiles.Kind("x.xlsx") == "Lembar kerja");
Check("clock at", WorldClock.At("Tokyo", DateTime.UtcNow, out var tt, out _, out _) && tt.Length == 5 && !WorldClock.At("Atlantis", DateTime.UtcNow, out _, out _, out _));
}

{
// ---------- 2.0: pengingat bertanggal dan berulang ----------
var now = new DateTime(2026,12,24,16,0,0); // Kamis
void RR(string q, string? exp, string rep = "", string? txt = null) {
  bool ok = ReminderParser.TryParse(q, now, out var w, out var t, out _, out var rp);
  var got = ok ? w.ToString("yyyy-MM-dd HH:mm") : null;
  if (got != exp || (ok && rp != rep) || (txt != null && t != txt)) { fail++; Console.WriteLine($"GAGAL RR '{q}' -> {got} '{t}' [{rp}] (mau {exp} [{rep}] '{txt}')"); }
}
RR("ingatkan 25 desember jam 9 telepon nenek", "2026-12-25 09:00", "", "Telepon nenek");
RR("ingatkan 1 januari bayar pajak", "2027-01-01 09:00", "", "Bayar pajak");
RR("ingatkan 24 desember jam 8 makan", "2026-12-24 20:00", "", "Makan");
RR("ingatkan 24 desember jam 8 pagi sarapan", null);
RR("ingatkan 24 desember jam 19 makan malam", "2026-12-24 19:00", "", "Makan malam");
RR("ingatkan tanggal 28 jam 10 servis motor", "2026-12-28 10:00", "", "Servis motor");
RR("ingatkan 30/12 jam 14.30 rapat", "2026-12-30 14:30", "", "Rapat");
RR("ingatkan senin jam 8 kirim laporan", "2026-12-28 08:00", "", "Kirim laporan");
RR("ingatkan kamis jam 9 pagi olahraga", "2026-12-31 09:00", "", "Olahraga");
RR("ingatkan lusa jam 7 pagi berangkat", "2026-12-26 07:00", "", "Berangkat");
RR("ingatkan setiap hari jam 7 minum obat", "2026-12-25 07:00", "daily", "Minum obat");
RR("ingatkan tiap hari jam 20 baca buku", "2026-12-24 20:00", "daily", "Baca buku");
RR("ingatkan tiap senin jam 8 rapat tim", "2026-12-28 08:00", "weekly", "Rapat tim");
RR("ingatkan setiap hari kerja jam 8 absen", "2026-12-25 08:00", "weekdays", "Absen");
RR("ingatkan tiap tanggal 25 jam 9 bayar kos", "2026-12-25 09:00", "monthly", "Bayar kos");
RR("ingatkan tiap tanggal 1 bayar listrik", "2027-01-01 09:00", "monthly", "Bayar listrik");
RR("ingatkan 2 minggu lagi perpanjang sim", "2027-01-07 16:00", "", "Perpanjang sim");
RR("ingatkan jam 5 telepon ibu soal acara minggu depan", "2026-12-24 17:00", "", "Telepon ibu soal acara minggu depan");
RR("remind me every day at 7am stretch", "2026-12-25 07:00", "daily", "Stretch");
RR("remind me 25 december at 9am call grandma", "2026-12-25 09:00", "", "Call grandma");
RR("ingatkan 31 februari", null);
RR("ingatkan 10 menit lagi angkat jemuran", "2026-12-24 16:10", "", "Angkat jemuran");
// Giliran berikutnya
Check("next daily", Reminders.NextAfter(new DateTime(2026,12,24,7,0,0), "daily", now) == new DateTime(2026,12,25,7,0,0));
Check("next weekday fri", Reminders.NextAfter(new DateTime(2026,12,25,8,0,0), "weekdays", new DateTime(2026,12,25,9,0,0)) == new DateTime(2026,12,28,8,0,0));
Check("next weekly", Reminders.NextAfter(new DateTime(2026,12,21,8,0,0), "weekly", now) == new DateTime(2026,12,28,8,0,0));
Check("next monthly 31", Reminders.NextAfter(new DateTime(2027,1,31,9,0,0), "monthly", new DateTime(2027,1,31,10,0,0)) == new DateTime(2027,3,31,9,0,0));
Check("repeat text", Reminders.RepeatText(new Reminder { When = new DateTime(2026,12,28,1,0,0, DateTimeKind.Utc), Repeat = "daily" }) == "tiap hari");

// ---------- 2.0: jawaban Start ----------
LaunchItem? A1(string q) => Commands.Answer(q, now).FirstOrDefault();
void C(string q, Func<LaunchItem?, bool> ok) { var a = A1(q); if (!ok(a)) { fail++; Console.WriteLine($"GAGAL C '{q}' -> {a?.Kind} '{a?.Name}' / {a?.Path}"); } }
C("100 hari lagi", a => a?.Name == "Sabtu, 3 April 2027");
C("3 minggu lagi", a => a?.Name == "Kamis, 14 Januari 2027");
C("10 hari yang lalu", a => a?.Name == "Senin, 14 Desember 2026");
C("berapa hari lagi 17 agustus", a => a?.Name == "236 hari lagi");
C("berapa hari lagi natal", a => a?.Name == "Besok");
C("hari apa 17 agustus 2045", a => a != null && a.Name.StartsWith("Kamis, 17 Agustus 2045"));
C("1 mei 2027 hari apa", a => a != null && a.Name.StartsWith("Sabtu") && a.Subtitle!.Contains("Hari Buruh"));
C("tanggal", a => a?.Name == "Kamis, 24 Desember 2026");
C("libur", a => a?.Name == "Hari Raya Natal");
C("#ff8800", a => a?.Path == "#FF8800" && a.Subtitle!.StartsWith("rgb(255, 136, 0), hsl(32, 100%, 50%)"));
C("#abc", a => a?.Path == "#AABBCC");
C("rgb(0, 128, 255)", a => a?.Path == "#0080FF");
C("123456", a => a == null);
C("rgb(300,0,0)", a => a == null);
C("yt lagu santai", a => a?.Kind == "web" && a.Path.Contains("youtube.com/results?search_query=lagu%20santai"));
C("w borobudur", a => a?.Kind == "web" && a.Path.StartsWith("https://id.wikipedia.org"));
C("github.com/ferlindrarain-bit", a => a?.Kind == "web" && a.Path == "https://github.com/ferlindrarain-bit");
C("https://example.org/a?b=1", a => a?.Path == "https://example.org/a?b=1");
C("laporan.pdf", a => a == null);
C("C:\\Users", a => a?.Kind == "open");
C("kunci", a => a?.Kind == "power" && a.Path == "lock");
C("matikan", a => a?.Kind == "power" && a.Path == "shutdown" && a.Subtitle!.Contains("dua kali"));
C("sandi", a => a?.Kind == "secret" && a.Path.Length == 16);
C("sandi 32", a => a?.Kind == "secret" && a.Path.Length == 32);
C("sandi 3", a => a?.Kind == "secret" && a.Path.Length == 8);
C("uuid", a => a != null && Guid.TryParse(a.Path, out _));
C("acak 1-6", a => a != null && int.TryParse(a.Path, out var n) && n >= 1 && n <= 6);
C("acak 10", a => a != null && int.TryParse(a.Path, out var n) && n >= 1 && n <= 10);
C("hitung kata halo dunia apa kabar", a => a?.Name == "4 kata, 20 karakter");
C("akar 144", a => a?.Path == "12");
C("5!", a => a?.Path == "120");
C("15% dari 200", a => a?.Path == "30");
C("lempar koin", a => a?.Path is "Gambar" or "Angka");
C("menyala", a => a != null && a.Name.StartsWith("Menyala"));
C("chrome", a => a == null);
var pw = Commands.Password(20);
Check("pw mix", pw.Any(char.IsLower) && pw.Any(char.IsUpper) && pw.Any(char.IsDigit) && pw.Any(c => !char.IsLetterOrDigit(c)) && !pw.Contains('0') && !pw.Contains('l'));
Check("pw differ", Commands.Password(16) != Commands.Password(16));
// Tidak boleh macet atau melempar galat untuk masukan aneh.
foreach (var q in new[] { "", " ", "#", "rgb(", "acak 5-", "acak -999999999 999999999", "99999 hari lagi", "999 tahun lagi", "berapa hari lagi", "hari apa", "g ", "171!", "akar -4", new string('a', 400), "tanggal 99", "sandi 999" })
  try { Commands.Answer(q, now); ReminderParser.TryParse("ingatkan " + q, now, out _, out _, out _, out _); } catch (Exception e) { fail++; Console.WriteLine($"GAGAL aneh '{q[..Math.Min(q.Length, 20)]}' {e.GetType().Name}"); }

// Tanggal dan hari libur
Check("date parse", DatePhrase.TryParse("17 agustus", now, out var d1) && d1 == new DateTime(2027,8,17));
Check("date slash", DatePhrase.TryParse("25/12/2030", now, out var d2) && d2 == new DateTime(2030,12,25));
Check("date senin depan", DatePhrase.TryParse("senin depan", now, out var d3) && d3 == new DateTime(2026,12,28));
Check("holiday", Holidays.On(new DateTime(2027,8,17)) == "Hari Kemerdekaan RI" && Holidays.On(new DateTime(2027,8,18)) == null);
Check("relative", DatePhrase.Relative(now.AddDays(3), now) == "3 hari lagi" && DatePhrase.Relative(now.AddDays(-1), now) == "kemarin");

// Satuan baru
Check("psi", Units.TryConvert("30 psi ke bar", out var u1, out _) && u1 == "2,068 bar");
Check("kkal", Units.TryConvert("500 kkal ke kj", out var u2, out _) && u2 == "2.092 kJ");
Check("hp", Units.TryConvert("100 hp ke kw", out var u3, out _) && u3.StartsWith("74,57"));
Check("deg", Units.TryConvert("180 derajat ke rad", out var u4, out _) && u4.StartsWith("3,142"));
Check("clock new city", WorldClock.At("Dili", DateTime.UtcNow, out _, out _, out _));

// Cadangan pengaturan
Settings.Load();
Settings.Current.SearchEngine = "Bing";
Settings.Current.Reminders.Add(new Reminder { When = DateTime.UtcNow.AddDays(1), Text = "uji", Repeat = "daily" });
var bk = Path.Combine(dir, "cadangan.json");
Settings.Export(bk);
Settings.Current.SearchEngine = "Google";
Check("import", Settings.Import(bk) && Settings.Current.SearchEngine == "Bing" && Settings.Current.Reminders.Any(x => x.Repeat == "daily"));
File.WriteAllText(bk, "bukan json");
Check("import junk", !Settings.Import(bk) && Settings.Current.SearchEngine == "Bing");
File.WriteAllText(f, "{\"SearchEngine\":\"Altavista\",\"Reminders\":[{\"Text\":\"x\",\"Repeat\":null}]}");
Settings.Load();
Check("engine fix", Settings.Current.SearchEngine == "Google" && Settings.Current.Reminders[0].Repeat == "");
}

{
// ---------- 2.1 ----------
var now = new DateTime(2026,12,25,15,40,0); // Jumat
LaunchItem? A2(string q) => Commands.Answer(q, now).FirstOrDefault();
void T(string q, Func<LaunchItem?, bool> ok) { var a = A2(q); if (!ok(a)) { fail++; Console.WriteLine($"GAGAL T '{q}' -> {a?.Kind} '{a?.Name}' / {a?.Path} / {a?.Subtitle}"); } }
T("base64 halo", a => a?.Path == "aGFsbw==");
T("dari base64 aGFsbw==", a => a?.Path == "halo");
T("dari base64 ###", a => a != null && a.Path == "");
T("url encode a b&c", a => a?.Path == "a%20b%26c");
T("url decode a%20b", a => a?.Path == "a b");
T("sha256 abc", a => a?.Path == "ba7816bf8f01cfea414140de5dae2223b00361a396177a9cb410ff61f20015ad");
T("md5 abc", a => a?.Path == "900150983cd24fb0d6963f7d28e17f72");
T("huruf besar halo dunia", a => a?.Path == "HALO DUNIA");
T("huruf kecil HALO", a => a?.Path == "halo");
T("judul halo dunia indah", a => a?.Path == "Halo Dunia Indah");
T("balik halo", a => a?.Path == "olah");
T("lorem", a => a != null && a.Path.StartsWith("Lorem ipsum"));
T("255 ke hex", a => a?.Name == "0xFF" && a.Path == "FF");
T("10 ke biner", a => a?.Name == "0b1010");
T("0xff", a => a?.Path == "255");
T("hex 4096", a => a?.Name == "0x1000");
T("0b1010 ke desimal", a => a?.Path == "10");
T("romawi 2026", a => a?.Path == "MMXXVI");
T("romawi xiv", a => a?.Path == "14");
T("romawi iiii", a => a == null);
T("romawi 4000", a => a == null);
T("terbilang 1500000", a => a?.Path == "satu juta lima ratus ribu");
T("terbilang 1111", a => a?.Path == "seribu seratus sebelas");
T("terbilang 2019", a => a?.Path == "dua ribu sembilan belas");
T("terbilang 0", a => a?.Path == "nol");
T("terbilang 1.000.000.000", a => a?.Path == "satu miliar");
T("rata-rata 7 8 9", a => a?.Path == "8");
T("jumlahkan 1,5 2,5", a => a?.Path == "4");
T("max 3; 9; 4", a => a?.Path == "9");
T("97 prima", a => a != null && a.Name == "97 bilangan prima");
T("prima 91", a => a != null && a.Name == "91 bukan bilangan prima" && a.Subtitle!.Contains("7"));
T("fpb 12 18", a => a?.Path == "6");
T("kpk 4 6", a => a?.Path == "12");
T("25 dari 80 berapa persen", a => a?.Path == "31,25%");
T("dari 80 ke 100", a => a?.Path == "+25%");
T("turun dari 200 ke 150", a => a?.Path == "-25%");
T("diskon 30% 250000", a => a?.Path == "175.000");
T("250000 diskon 30%", a => a?.Path == "175.000");
T("ppn 11% 100000", a => a?.Path == "111.000");
T("bagi 150000 ke 4 orang", a => a?.Path == "37.500");
T("100000 dibagi 3 orang", a => a?.Path == "33.333,34");
T("jam 9 sampai 17.30", a => a?.Path == "8 jam 30 menit");
T("22.00 - 06.00", a => a?.Path == "8 jam 0 menit");
T("15.00 wib ke wit", a => a?.Path == "17.00 WIT");
T("jam 1 wita ke wib", a => a?.Path == "00.00 WIB");
T("unix 0", a => a == null);
T("unix 1700000000", a => a != null && a.Subtitle!.Contains("2023-11-14 22:13:20"));
T("unix", a => a != null && long.TryParse(a.Path, out _));
T("hijriah", a => a != null && a.Path.EndsWith(" H") && a.Path.Contains("1448"));
T("umur 17 agustus 1995", a => a?.Path == "31 tahun");
T("umur 2000", a => a?.Path == "26 tahun");
T("umur 2099", a => a == null);
T("hari kerja sampai 31 desember", a => a?.Path == "4 hari kerja");
T("kabisat 2028", a => a != null && a.Name == "2028 tahun kabisat");
T("kabisat 2100", a => a != null && a.Name == "2100 bukan tahun kabisat");
T("berapa hari februari 2028", a => a?.Path == "29");
T("hari di april", a => a?.Path == "30");
T("zodiak 17 agustus", a => a?.Path == "Leo");
T("zodiak 1 januari", a => a?.Path == "Capricorn");
T("shio 2024", a => a?.Path == "Naga");
T("kertas a4", a => a?.Path == "210 x 297 mm");
T("f4", a => a?.Path == "215 x 330 mm");
T("pin", a => a?.Kind == "secret" && a.Path.Length == 6 && a.Path.All(char.IsDigit));
T("pin 8", a => a?.Path.Length == 8);
T("warna acak", a => a != null && a.Path.StartsWith("#") && a.Path.Length == 7);
T("pilih nasi, mie, bakso", a => a?.Path is "Nasi" or "Mie" or "Bakso");
T("pilih teh atau kopi", a => a?.Path is "Teh" or "Kopi");
T("pilih x", a => a == null);
T("chrome", a => a == null);
T("100", a => a == null);
foreach (var q in new[] { "base64 ", "romawi ", "terbilang 99999999999999999", "rata-rata", "fpb 0 0", "kpk 999999999999 999999999998 999999999997", "unix 99999999999999", "jam 25 sampai 3", "umur ", "hari kerja sampai 1 januari 2040", "zodiak 31 februari", "pilih " + string.Join(",", Enumerable.Range(0, 80)), "dari 0 ke 5", "25 dari 0 berapa persen", "prima 999999999999989" })
  try { Commands.Answer(q, now); } catch (Exception e) { fail++; Console.WriteLine($"GAGAL aneh2 '{q[..Math.Min(q.Length, 20)]}' {e.GetType().Name}"); }

// Pengingat 2.1
void R2(string q, string? exp, string? txt = null) {
  bool ok = ReminderParser.TryParse(q, now, out var w, out var t, out _, out _);
  var got = ok ? w.ToString("yyyy-MM-dd HH:mm") : null;
  if (got != exp || (txt != null && t != txt)) { fail++; Console.WriteLine($"GAGAL R2 '{q}' -> {got} '{t}' (mau {exp} '{txt}')"); }
}
R2("ingatkan nanti malam telepon ibu", "2026-12-25 19:00", "Telepon ibu");
R2("ingatkan nanti pagi olahraga", "2026-12-26 07:00", "Olahraga");
R2("ingatkan besok pagi lari", "2026-12-26 07:00", "Lari");
R2("ingatkan besok malam nonton", "2026-12-26 19:00", "Nonton");
R2("ingatkan minggu depan bayar asuransi", "2027-01-01 09:00", "Bayar asuransi");
R2("ingatkan bulan depan perpanjang domain", "2027-01-25 09:00", "Perpanjang domain");
R2("ingatkan akhir pekan cuci mobil", "2026-12-26 09:00", "Cuci mobil");
R2("ingatkan hari minggu depan jam 8 misa", "2026-12-27 08:00", "Misa");
R2("ingatkan jam 5 telepon ibu soal acara minggu depan", "2026-12-25 17:00", "Telepon ibu soal acara minggu depan");
R2("remind me tonight call mom", "2026-12-25 19:00", "Call mom");
R2("remind me next week renew passport", "2027-01-01 09:00", "Renew passport");
Settings.Current.ReminderHour = 7;
R2("ingatkan besok bayar listrik", "2026-12-26 07:00", "Bayar listrik");
Settings.Current.ReminderHour = 9;

// Satuan dan kota 2.1
void U(string q, string exp) { if (!Units.TryConvert(q, out var r, out _) || r != exp) { fail++; Console.WriteLine($"GAGAL U '{q}' -> {r} (mau {exp})"); } }
U("2 sdm ke ml", "30 ml");
U("1 cup ke sdt", "47,318 sdt");
U("100 mbps ke mb/s", "11,921 MB/s");
U("1 gbit ke mb", "119,209 MB");
U("2 kuintal ke kg", "200 kg");
U("1 mil laut ke km", "1,852 km");
U("1 dekade ke tahun", "10 tahun");
U("500 nm ke µm", "0,5 µm");
U("1 mach ke km/jam", "1.234,8 km/jam");
U("10 stone ke kg", "63,503 kg");
Check("kota baru", WorldClock.At("Kyiv", DateTime.UtcNow, out _, out _, out _) && WorldClock.TryAnswer("jam bogota", DateTime.UtcNow, out _, out _, out _));
Check("hijri func", Commands.Hijri(new DateTime(2026,12,25))?.StartsWith("6 Rajab 1448") == true || Commands.Hijri(new DateTime(2026,12,25))?.Contains("Rajab 1448") == true);
Check("roman roundtrip", Enumerable.Range(1, 3999).All(i => Commands.FromRoman(Commands.ToRoman(i)) == i));
Check("terbilang belas", Commands.Terbilang(12) == "dua belas" && Commands.Terbilang(10) == "sepuluh" && Commands.Terbilang(100) == "seratus" && Commands.Terbilang(1000) == "seribu" && Commands.Terbilang(21000) == "dua puluh satu ribu");
Check("words en", Commands.WordsEn(1512) == "one thousand five hundred twelve");
}

{
// ---------- 2.2 ----------
var now = new DateTime(2026,12,30,8,56,0); // Rabu
LaunchItem? A3(string q) => Commands.Answer(q, now).FirstOrDefault();
void X(string q, Func<LaunchItem?, bool> ok) { var a = A3(q); if (!ok(a)) { fail++; Console.WriteLine($"GAGAL X '{q}' -> {a?.Kind} '{a?.Name}' / {a?.Path} / {a?.Subtitle}"); } }
X("rapikan json {\"a\":1,\"b\":[1,2]}", a => a != null && a.Path.Contains("\n") && a.Path.Contains("\"a\": 1"));
X("ringkas json { \"a\" : 1 }", a => a?.Path == "{\"a\":1}");
X("rapikan json {rusak", a => a != null && a.Path == "");
X("slug Halo Dunia Café!", a => a?.Path == "halo-dunia-cafe");
X("snake Nama Lengkap Pengguna", a => a?.Path == "nama_lengkap_pengguna");
X("camel nama lengkap pengguna", a => a?.Path == "namaLengkapPengguna");
X("kebab Nama Lengkap", a => a?.Path == "nama-lengkap");
X("pascal nama lengkap", a => a?.Path == "NamaLengkap");
X("rapikan spasi a   b    c", a => a?.Path == "a b c");
X("kalimat HALO SEMUA. APA KABAR?", a => a?.Path == "Halo semua. Apa kabar?");
X("acak urutan a, b, c, d", a => a != null && a.Path.Split(", ").OrderBy(x => x).SequenceEqual(new[] { "a", "b", "c", "d" }));
X("morse sos", a => a?.Path == "... --- ...");
X("dari morse ... --- ...", a => a?.Path == "sos");
X("rot13 Halo", a => a?.Path == "Unyb");
X("ascii A", a => a?.Path == "65");
X("char 65", a => a?.Path == "A");
X("frasa sandi", a => a?.Kind == "secret" && a.Path.Split('-').Length == 5);
X("waktu baca " + string.Join(" ", Enumerable.Repeat("kata", 50)), a => a?.Path == "Sekitar 1 menit");
X("cicilan 12 juta 12 bulan 10%", a => a?.Path == "1.054.990,65");
X("cicilan 12000000 12 bulan 0%", a => a?.Path == "1.000.000");
X("bunga 10 juta 5% 3 tahun", a => a?.Path == "11.576.250");
X("zakat 100 juta", a => a?.Path == "2.500.000");
X("tip 10% 200rb", a => a?.Path == "220.000");
X("1,5 juta", a => a?.Path == "1.500.000" && a.Subtitle!.StartsWith("satu juta lima ratus ribu"));
X("120 km 2 jam", a => a?.Path == "60 km/jam");
X("90 km dalam 45 menit", a => a?.Path == "120 km/jam");
X("150 km 60 km/jam", a => a?.Path == "2 jam 30 menit");
X("300 km 20 liter", a => a?.Path == "15 km/liter");
X("bensin 300 km 15 km/l 10000", a => a?.Path == "200.000");
X("3 jam lagi", a => a?.Path == "11.56");
X("berapa lama lagi jam 17", a => a?.Path == "8 jam 4 menit");
X("weton 17 agustus 1945", a => a?.Path == "Jumat Legi");
X("weton", a => a != null && a.Path.StartsWith("Rabu "));
X("fase bulan", a => a != null && a.Path.Length > 0);
X("dari 1 januari sampai 17 agustus", a => a?.Path == "228");
X("30 hari dari 1 januari 2027", a => a?.Name == "Minggu, 31 Januari 2027");
X("minggu ke 1 2027", a => a?.Path == "4 Jan - 10 Jan 2027");
X("hari ke 100", a => a?.Name == "Jumat, 10 April 2026");
X("kuartal", a => a?.Path == "Q4");
X("progres tahun", a => a != null && a.Path.StartsWith("99,"));
X("192.168.1.10/24", a => a?.Path == "192.168.1.0 - 192.168.1.255" && a.Subtitle!.Contains("254"));
X("subnet 10.0.0.0/8", a => a?.Path == "10.0.0.0 - 10.255.255.255");
X("1.2.3.4/33", a => a == null);
foreach (var q in new[] { "rapikan json ", "slug !!!", "morse ###", "dari morse ......", "char 55296", "cicilan 0 0 bulan 5%", "bunga 1 0% 999 tahun", "0 km 0 jam", "3 jam lagi jam berapa", "berapa lama lagi jam 99", "weton 31 februari", "minggu ke 60", "hari ke 0", "dari a sampai b", "999999 hari dari 1 januari" })
  try { Commands.Answer(q, now); } catch (Exception e) { fail++; Console.WriteLine($"GAGAL aneh3 '{q}' {e.GetType().Name}"); }

void R3(string q, string? exp, string rep, string? txt = null) {
  bool ok = ReminderParser.TryParse(q, now, out var w, out var t, out _, out var rp);
  var got = ok ? w.ToString("yyyy-MM-dd HH:mm") : null;
  if (got != exp || (ok && rp != rep) || (txt != null && t != txt)) { fail++; Console.WriteLine($"GAGAL R3 '{q}' -> {got} '{t}' [{rp}] (mau {exp} [{rep}] '{txt}')"); }
}
R3("ingatkan setiap 2 jam minum air", "2026-12-30 10:56", "every:120", "Minum air");
R3("ingatkan tiap 30 menit peregangan", "2026-12-30 09:26", "every:30", "Peregangan");
R3("ingatkan tiap 1 menit", null, "");
R3("ingatkan tiap akhir pekan jam 8 olahraga", "2027-01-02 08:00", "weekends", "Olahraga");
R3("ingatkan setiap tahun 17 agustus upacara", "2027-08-17 09:00", "yearly", "Upacara");
Check("next every", Reminders.NextAfter(new DateTime(2026,12,30,9,0,0), "every:120", new DateTime(2026,12,30,12,0,0)) == new DateTime(2026,12,30,13,0,0));
Check("next weekend", Reminders.NextAfter(new DateTime(2027,1,2,8,0,0), "weekends", new DateTime(2027,1,2,9,0,0)) == new DateTime(2027,1,3,8,0,0)
  && Reminders.NextAfter(new DateTime(2027,1,3,8,0,0), "weekends", new DateTime(2027,1,3,9,0,0)) == new DateTime(2027,1,9,8,0,0));
Check("next yearly", Reminders.NextAfter(new DateTime(2026,8,17,9,0,0), "yearly", now) == new DateTime(2027,8,17,9,0,0));
Check("repeat every text", Reminders.RepeatText(new Reminder { When = DateTime.UtcNow, Repeat = "every:120" }) == "tiap 2 jam");

void U2(string q, string exp) { if (!Units.TryConvert(q, out var r, out _) || r != exp) { fail++; Console.WriteLine($"GAGAL U2 '{q}' -> {r} (mau {exp})"); } }
U2("10 tumbak ke m2", "140 m²");
U2("1 hektar ke are", "100 are");
U2("100 °C ke reamur", "80 °R");
U2("15 km/l ke l/100km", "6,667 l/100km");
U2("1 pb ke tb", "1.024 TB");
U2("1 kwh ke btu", "3.412,1 BTU");
Check("kota banyak", MoreCities.All.Length > 500 && WorldClock.TryAnswer("jam reykjavik", DateTime.UtcNow, out var lb, out _, out _) && lb == "Reykjavik");
Check("kota indonesia", WorldClock.TryAnswer("jam ternate", DateTime.UtcNow, out _, out _, out var dt) && WorldClock.TryAnswer("jam samarinda", DateTime.UtcNow, out _, out _, out _) && WorldClock.TryAnswer("jam purwokerto", DateTime.UtcNow, out _, out _, out _));
Check("kota pin", WorldClock.At("Reykjavik", DateTime.UtcNow, out _, out _, out _));
Check("pasaran", Commands.PasaranOf(new DateTime(1945,8,17)) == "Legi");
Check("slug", Commands.Slug("Ünïcödé  Tést") == "unicode-test");
Check("money", Commands.Money("1,5jt", out var mv) && mv == 1500000 && Commands.Money("500rb", out var mv2) && mv2 == 500000);
}

{
var now = new DateTime(2026,12,30,8,56,0);
LaunchItem? A4(string q) => Commands.Answer(q, now).FirstOrDefault();
void Y(string q, Func<LaunchItem?, bool> ok) { var a = A4(q); if (!ok(a)) { fail++; Console.WriteLine($"GAGAL Y '{q}' -> {a?.Kind} '{a?.Name}' / {a?.Path} / {a?.Subtitle}"); } }
Y("urutkan pisang, apel, ceri", a => a?.Path == "apel, ceri, pisang");
Y("urutkan 10, 9, 100", a => a?.Path == "9, 10, 100");
Y("urut terbalik a, c, b", a => a?.Path == "c, b, a");
Y("hapus duplikat a, b, A, c", a => a?.Path == "a, b, c");
Y("inisial Budi Santoso Wijaya", a => a?.Path == "BSW");
Y("median 5 1 3 2", a => a?.Path == "2,5");
Y("modus 1 2 2 3", a => a?.Path == "2");
Y("modus 1 2 3", a => a != null && a.Name == "Tidak ada modus");
Y("stdev 2 4 4 4 5 5 7 9", a => a?.Path == "2,14");
Y("bulatkan 3,456 2 desimal", a => a?.Path == "3,46");
Y("bulatkan 2,5", a => a?.Path == "3");
Y("pecahan 0,75", a => a?.Path == "3/4");
Y("pecahan 0,333333333", a => a?.Path == "1/3");
Y("akar pangkat 3 27", a => a?.Path == "3");
Y("kuadrat 12", a => a?.Path == "144");
Y("faktor 360", a => a?.Path == "2^3 x 3^2 x 5");
Y("ganjil genap 7", a => a?.Name == "7 ganjil");
Y("gajian 25", a => a?.Path == "26");
Y("gajian 31", a => a?.Path == "1");
Y("akhir bulan", a => a?.Name == "Kamis, 31 Desember 2026");
Y("minggu ini", a => a?.Path == "28 Des - 3 Jan 2027");
Y("5 hari kerja lagi", a => a?.Name == "Kamis, 7 Januari 2027");
Y("untung 80000 120000", a => a?.Path == "40.000" && a.Subtitle!.Contains("33,33%"));
Y("harga satuan 120rb 12 pcs", a => a?.Path == "10.000");
Y("naik 5% dari 8 juta", a => a?.Path == "8.400.000");
Y("turun 10% 50000", a => a?.Path == "45.000");
foreach (var q in new[] { "urutkan a", "median", "pecahan 999999999", "faktor 1", "faktor 999999999989", "gajian 0", "untung 0 0", "harga satuan 1 0" })
  try { Commands.Answer(q, now); } catch (Exception e) { fail++; Console.WriteLine($"GAGAL aneh4 '{q}' {e.GetType().Name}"); }
}

// ---------- 3.0: posisi, pembesaran, widget, tema, profil ----------
{
File.WriteAllText(f, "{\"Edge\":\"Samping\",\"BarOpacity\":10,\"Magnify\":9,\"BarTint\":\"bukan warna\",\"Widgets\":[{\"Kind\":\"jam\",\"Scale\":9},{\"Kind\":null},null],\"Profiles\":null,\"SearchHistory\":[\"a\",\"\",null]}");
Settings.Load();
var c = Settings.Current;
Check("edge fix", c.Edge == "Bawah" && !c.Top);
Check("opacity clamp", c.BarOpacity == 40);
Check("magnify clamp", c.Magnify == 3 && Math.Abs(c.MagnifyMax - 1.6) < 1e-9);
Check("tint fix", c.BarTint == "");
Check("widgets fix", c.Widgets.Count == 1 && c.Widgets[0].Scale == 1.8);
Check("profiles null", c.Profiles != null && c.Profiles.Count == 0);
Check("history fix", c.SearchHistory.Count == 1);
File.WriteAllText(f, "{\"BarOpacity\":0}");
Settings.Load();
Check("opacity zero is full", Settings.Current.BarOpacity == 100 && Settings.Current.Magnify == 0);
Check("room off", ByteBar.Views.BarView.Room == 0);
Settings.Current.Magnify = 3;
Check("room on", ByteBar.Views.BarView.Room == 13 && ByteBar.Views.BarView.TotalH == 50 + 12 + 13);
Check("pill top bottom", ByteBar.Views.BarView.PillTop == 13 + 4);
Settings.Current.Edge = "Atas";
Check("pill top top", ByteBar.Views.BarView.PillTop == 8);
Settings.Current.Style = "Penuh"; Settings.Current.Magnify = 0;
Check("full total", ByteBar.Views.BarView.TotalH == 50 && ByteBar.Views.BarView.PillTop == 0);
// Tema
Settings.Current.Edge = "Bawah";
foreach (var t in Themes.Presets)
{
    Themes.Apply(t);
    Check("preset " + t.Name, Themes.IsCurrent(t));
}
var tp = Path.Combine(dir, "tema.json");
Themes.Apply(Themes.Presets[4]);
Themes.Export(tp, "Uji");
Themes.Apply(Themes.Presets[0]);
Check("theme import", Themes.Import(tp, out var tn) && tn == "Uji" && Settings.Current.BarTint == "#12151F" && Settings.Current.Accent == "Biru");
File.WriteAllText(tp, "{\"ByteBarTheme\":1,\"Style\":\"Aneh\",\"Edge\":\"Samping\",\"Accent\":\"Pelangi\",\"IconSize\":\"Raksasa\",\"Motion\":\"Kilat\",\"BarOpacity\":5,\"Magnify\":-4}");
Check("theme junk safe", Themes.Import(tp, out _) && Settings.Current.Style == "Mengambang" && Settings.Current.Edge == "Bawah" && Settings.Current.BarOpacity == 40 && Settings.Current.Magnify == 0);
File.WriteAllText(tp, "{\"Style\":\"Penuh\"}");
Check("not a theme", !Themes.Import(tp, out _));
File.WriteAllText(tp, "{ rusak");
Check("broken theme", !Themes.Import(tp, out _));
Themes.WriteShared();
var shared = System.Text.Json.JsonDocument.Parse(File.ReadAllText(Themes.SharedFile)).RootElement;
Check("shared theme", shared.GetProperty("format").GetString() == "bytebar-theme" && shared.GetProperty("accent").GetString()!.StartsWith("#"));
// Profil
Themes.Apply(Themes.Presets[1]);
Settings.Current.Widgets.Add(new WidgetSpec { Kind = "jam", X = 10, Y = 20 });
Profiles.Save("Kerja");
Themes.Apply(Themes.Presets[3]);
Settings.Current.Widgets.Clear();
Notes.Add("Beli kopi");
Check("profile apply", Profiles.Apply("Kerja") && Settings.Current.Magnify == 3 && Settings.Current.Widgets.Count == 1 && Settings.Current.Widgets[0].X == 10);
Check("profile keeps notes", Settings.Current.Notes.Any(n => n.Text == "Beli kopi") && Settings.Current.Profiles.ContainsKey("Kerja"));
Check("profile missing", !Profiles.Apply("Tidak ada"));
Profiles.Delete("Kerja");
Check("profile delete", Profiles.Names.Count == 0);
// Kecepatan jaringan
Check("rate B", ByteBar.Views.NetMeter.Rate(512) == "512 B/d");
Check("rate KB", ByteBar.Views.NetMeter.Rate(2500) == "2,5 KB/d");
Check("rate MB", ByteBar.Views.NetMeter.Rate(12_400_000) == "12 MB/d");
Check("rate MB small", ByteBar.Views.NetMeter.Rate(1_250_000) == "1,3 MB/d");
ByteBar.Views.NetMeter.Sample(); System.Threading.Thread.Sleep(250); ByteBar.Views.NetMeter.Sample();
Check("net sample", ByteBar.Views.NetMeter.Down >= 0 && ByteBar.Views.NetMeter.History.Count >= 1);
// Widget
Check("widget kinds", ByteBar.Views.DeskWidgets.Kinds.Length == 17 && ByteBar.Views.DeskWidgets.Kinds.Select(k => k.Key).Distinct().Count() == 17);
Check("sys latest cached", SysMeter.Latest().RamTotalGb == SysMeter.Latest().RamTotalGb);
}

// ---------- 3.1: Byte, pintasan, suara, tumpukan folder ----------
{
var home = Path.Combine(dir, "appdata");
Environment.SetEnvironmentVariable("XDG_CONFIG_HOME", home);
Environment.SetEnvironmentVariable("APPDATA", home);
Check("byte none", ByteLink.Activities().Count == 0 && ByteLink.Theme() == null && !ByteLink.ByteInstalled);
Directory.CreateDirectory(ByteLink.SharedDir);
var la = Path.Combine(ByteLink.SharedDir, "live-activities.json");
var now = DateTimeOffset.Now;
File.WriteAllText(la, "{\"format\":1,\"updated\":\"" + now.ToString("o") + "\",\"activities\":[{\"id\":\"media\",\"title\":\"Lagu\",\"progress\":0.5,\"priority\":2},{\"id\":\"timer\",\"title\":\"" + new string('x', 200) + "\",\"progress\":40,\"color\":\"#FF9F0A\",\"priority\":3},{\"title\":\"\"},{\"id\":\"dl\",\"title\":\"Unduh\",\"progress\":null,\"color\":\"merah\"}]}");
var acts = ByteLink.Activities();
Check("byte acts", acts.Count == 3 && acts[0].Id == "timer" && acts[0].Title.Length == 60 && Math.Abs(acts[0].Progress!.Value - 0.4) < 1e-9 && acts[0].Color == "#FF9F0A");
Check("byte acts null progress", acts[2].Progress == null && acts[2].Color == "");
Check("byte stale", ByteLink.Activities(now.AddMinutes(2)).Count == 0);
File.WriteAllText(la, "{ rusak");
Check("byte broken", ByteLink.Activities().Count == 0);
File.WriteAllText(Path.Combine(ByteLink.SharedDir, "theme.json"), "{\"format\":1,\"theme\":\"pastel\",\"fill\":\"#F0E0FF\",\"accent\":\"#eb7041\",\"opacity\":3}");
var th = ByteLink.Theme();
Check("byte theme", th != null && th.Accent == "#EB7041" && th.Opacity == 1 && th.Theme == "pastel");
var dark = ByteLink.DarkFill(th!);
var dc = Avalonia.Media.Color.Parse(dark!);
Check("byte dark fill", (0.2126 * dc.R + 0.7152 * dc.G + 0.0722 * dc.B) / 255 <= 0.225);
Check("byte dark keeps dark", ByteLink.DarkFill(th! with { Fill = "#24262E" }) == "#24262E");
File.WriteAllText(Path.Combine(ByteLink.SharedDir, "theme.json"), "{\"fill\":\"javascript:\",\"accent\":\"#12\"}");
Check("byte theme junk", ByteLink.Theme() == null);
// Tombol pintas dan suara
Check("hotkey labels", Hotkey.Choices.Length == 4 && Hotkey.Choices.Select(Hotkey.Label).Distinct().Count() == 4 && Hotkey.Label("CtrlAltSpace") == "Ctrl + Alt + Spasi");
File.WriteAllText(f, "{\"StartHotkey\":\"Win+Q\",\"ReminderTone\":\"Gong\",\"ByteAccent\":null}");
Settings.Load();
Check("hotkey fix", Settings.Current.StartHotkey == "CtrlAltSpace" && Settings.Current.ReminderTone == "Lonceng" && Settings.Current.ByteAccent == "" && Settings.Current.ByteLink);
Check("sounds", Sounds.Code("Ding") == 0x40 && Sounds.Code("Peringatan") == 0x10 && Sounds.Code("apa") == 0x30);
Settings.Current.FollowByteTheme = true; Settings.Current.ByteAccent = "#EB7041";
Check("accent follows byte", ByteBar.Tone.Accent == Avalonia.Media.Color.Parse("#EB7041"));
Settings.Current.FollowByteTheme = false;
Check("accent own", ByteBar.Tone.Accent != Avalonia.Media.Color.Parse("#EB7041"));
// Tumpukan folder
var stack = Path.Combine(dir, "tumpuk");
Directory.CreateDirectory(stack);
File.WriteAllText(Path.Combine(stack, "lama.txt"), "a"); File.SetLastWriteTimeUtc(Path.Combine(stack, "lama.txt"), DateTime.UtcNow.AddDays(-3));
File.WriteAllText(Path.Combine(stack, "baru.txt"), "b");
File.WriteAllText(Path.Combine(stack, ".tersembunyi"), "c");
Directory.CreateDirectory(Path.Combine(stack, "sub")); Directory.SetLastWriteTimeUtc(Path.Combine(stack, "sub"), DateTime.UtcNow.AddDays(-1));
var en = ByteBar.Views.StackView.Entries(stack);
Check("stack order", en.Count == 3 && en[0].Name == "baru.txt" && en[1].Name == "sub" && en[2].Name == "lama.txt");
Check("stack missing", ByteBar.Views.StackView.Entries(Path.Combine(dir, "tidak-ada")).Count == 0);
Check("gpu reads", !double.IsInfinity(GpuMeter.Read()));
}

// ---------- 3.2: bar tegak ----------
{
File.WriteAllText(f, "{\"Edge\":\"Kiri\"}");
Settings.Load();
Check("edge left", Settings.Current.Vertical && !Settings.Current.FlipSide && !Settings.Current.Top);
Settings.Current.Edge = "Kanan";
Check("edge right", Settings.Current.Vertical && Settings.Current.FlipSide && ByteBar.Views.BarView.AtTop);
Settings.Current.Edge = "Atas";
Check("edge top", !Settings.Current.Vertical && Settings.Current.FlipSide);
File.WriteAllText(f, "{\"Edge\":\"Tengah\"}");
Settings.Load();
Check("edge junk", Settings.Current.Edge == "Bawah" && !Settings.Current.Vertical);
}

// ---------- 3.2: sudut, waktu, pembaruan ----------
{
File.WriteAllText(f, "{\"Corners\":\"Sedang\"}");
Settings.Load();
Check("corners mid", Settings.Current.Corner(20) == 12 && Settings.Current.Corner(8) == 8);
Settings.Current.Corners = "Kotak";
Check("corners square", Settings.Current.Corner(20) == 4);
File.WriteAllText(f, "{\"Corners\":\"Bintang\"}");
Settings.Load();
Check("corners junk", Settings.Current.Corners == "Bulat" && Settings.Current.Corner(20) == 20);

// Stopwatch dan hitung mundur dengan jam palsu
var clock = new DateTime(2027, 1, 2, 10, 0, 0, DateTimeKind.Utc);
StopClock.Now = () => clock;
StopClock.Reset();
StopClock.Toggle(); clock = clock.AddSeconds(65.3); StopClock.Lap(); clock = clock.AddSeconds(5); StopClock.Toggle();
Check("sw elapsed", Math.Abs(StopClock.Elapsed.TotalSeconds - 70.3) < 0.01 && StopClock.Laps.Count == 1);
clock = clock.AddSeconds(100);
Check("sw paused", Math.Abs(StopClock.Elapsed.TotalSeconds - 70.3) < 0.01);
Check("sw format", StopClock.Format(TimeSpan.FromSeconds(70.3), false) == "01:10" && StopClock.Format(TimeSpan.FromSeconds(3725), false) == "1:02:05");
StopClock.Lap();
Check("sw lap needs run", StopClock.Laps.Count == 1);
StopClock.Reset();
Check("sw reset", StopClock.Elapsed == TimeSpan.Zero && StopClock.Laps.Count == 0);

Countdown.Now = () => clock;
TimeSpan? done = null;
Countdown.Finished += l => done = l;
Countdown.Set(TimeSpan.FromMinutes(1));
Countdown.Toggle();
clock = clock.AddSeconds(20);
Check("cd left", Math.Abs(Countdown.Left.TotalSeconds - 40) < 0.01 && Countdown.Running);
Countdown.Toggle();
clock = clock.AddSeconds(30);
Check("cd paused", Countdown.Paused && Math.Abs(Countdown.Left.TotalSeconds - 40) < 0.01);
Countdown.Toggle();
clock = clock.AddSeconds(39); Countdown.Check();
Check("cd not yet", done == null);
clock = clock.AddSeconds(2); Countdown.Check();
Check("cd finished", done == TimeSpan.FromMinutes(1) && !Countdown.Running && !Countdown.Paused);
Countdown.Set(TimeSpan.FromHours(30));
Check("cd limit", Countdown.Length == TimeSpan.FromMinutes(1));
Check("cd format", Countdown.Format(TimeSpan.FromSeconds(59.2)) == "01:00" && Countdown.Format(TimeSpan.FromSeconds(3661)) == "1:01:01");

// Catatan rilis
var notes = Updates.CleanNotes("## Yang baru\r\n- **Bar** di kiri\n* `widget` baru\n\n" + new string('x', 200));
Check("notes clean", notes.StartsWith("Yang baru\n• Bar di kiri\n• widget baru\n") && notes.EndsWith("…") && !notes.Contains("**"));

// Aset rilis: hanya dari repo ini, harus bersidik
using (var http = new System.Net.Http.HttpClient())
{
    string sha = new string('a', 64);
    var good = System.Text.Json.JsonDocument.Parse("{\"assets\":[{\"name\":\"ByteBar-windows-x64.zip\",\"size\":5000000,\"digest\":\"sha256:" + sha + "\",\"browser_download_url\":\"https://github.com/ferlindrarain-bit/ByteBar/releases/download/v3.2.0/ByteBar-windows-x64.zip\"}]}");
    var a = Updates.FindAsset(http, good.RootElement).GetAwaiter().GetResult();
    Check("asset ok", a != null && a.Value.Item2 == sha && a.Value.Item3 == 5000000);
    var evil = System.Text.Json.JsonDocument.Parse("{\"assets\":[{\"name\":\"ByteBar-windows-x64.zip\",\"size\":5000000,\"digest\":\"sha256:" + sha + "\",\"browser_download_url\":\"https://example.com/ByteBar-windows-x64.zip\"}]}");
    Check("asset other host", Updates.FindAsset(http, evil.RootElement).GetAwaiter().GetResult() == null);
    var nodigest = System.Text.Json.JsonDocument.Parse("{\"assets\":[{\"name\":\"ByteBar-windows-x64.zip\",\"size\":5000000,\"browser_download_url\":\"https://github.com/ferlindrarain-bit/ByteBar/releases/download/v3.2.0/ByteBar-windows-x64.zip\"}]}");
    Check("asset no digest", Updates.FindAsset(http, nodigest.RootElement).GetAwaiter().GetResult() == null);
}

// Siapkan, tukar, kembalikan
var up = Path.Combine(dir, "pembaruan");
Directory.CreateDirectory(up);
var payload = new byte[1_200_000]; payload[0] = (byte)'M'; payload[1] = (byte)'Z'; payload[500] = 7;
var zipPath = Path.Combine(up, "rilis.zip");
using (var z = System.IO.Compression.ZipFile.Open(zipPath, System.IO.Compression.ZipArchiveMode.Create))
{
    using (var s1 = z.CreateEntry("ByteBar.exe").Open()) s1.Write(payload);
    using (var s2 = new StreamWriter(z.CreateEntry("PETUNJUK.md").Open())) s2.Write("x");
}
string zsha; using (var zf = File.OpenRead(zipPath)) zsha = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(zf)).ToLowerInvariant();
bool threw = false;
try { Updates.Prepare(zipPath, new string('0', 64), Path.Combine(up, "w1")); } catch (InvalidDataException) { threw = true; }
Check("prepare bad sha", threw);
var newExe = Updates.Prepare(zipPath, zsha, Path.Combine(up, "w2"));
Check("prepare ok", File.ReadAllBytes(newExe).Length == payload.Length);
var install = Path.Combine(up, "pasang");
Directory.CreateDirectory(install);
var cur = Path.Combine(install, "ByteBar.exe");
File.WriteAllText(cur, "lama");
Updates.Swap(cur, newExe);
Check("swap", File.ReadAllBytes(cur).Length == payload.Length && File.ReadAllText(Updates.OldPath(cur)) == "lama");
Check("rollback", Updates.Rollback(cur) && File.ReadAllText(cur) == "lama");
var notMz = Path.Combine(up, "bukan.zip");
using (var z = System.IO.Compression.ZipFile.Open(notMz, System.IO.Compression.ZipArchiveMode.Create))
    using (var s1 = z.CreateEntry("ByteBar.exe").Open()) s1.Write(new byte[1_200_000]);
string nsha; using (var zf = File.OpenRead(notMz)) nsha = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(zf)).ToLowerInvariant();
threw = false;
try { Updates.Prepare(notMz, nsha, Path.Combine(up, "w3")); } catch (InvalidDataException) { threw = true; }
Check("prepare not exe", threw);
}
try { Directory.Delete(dir, true); } catch { }
Console.WriteLine(fail == 0 ? "SEMUA LULUS" : $"{fail} gagal");
return fail == 0 ? 0 : 1;
