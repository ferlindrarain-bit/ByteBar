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
try { Directory.Delete(dir, true); } catch { }
Console.WriteLine(fail == 0 ? "SEMUA LULUS" : $"{fail} gagal");
return fail == 0 ? 0 : 1;
