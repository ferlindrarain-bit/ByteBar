using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net.Http;
using System.Text.Json;
using System.Threading.Tasks;
using Avalonia.Threading;

namespace ByteBar.Services;

public sealed record WeatherDay(DateTime Date, int Code, double Max, double Min);

public sealed class WeatherNow
{
    public string Place { get; init; } = "";
    public double Temp { get; init; }
    public int Code { get; init; }
    public bool IsDay { get; init; } = true;
    public List<WeatherDay> Days { get; init; } = new();
    public DateTime At { get; init; } = DateTime.Now;
}

/// <summary>
/// Cuaca dari Open-Meteo (gratis, tanpa akun). Kota diambil dari zona waktu Windows kalau belum dipilih,
/// dan bisa diganti di Pengaturan. Diperbarui setiap 30 menit selama Byte Bar berjalan.
/// </summary>
public static class Weather
{
    public static WeatherNow? Current { get; private set; }
    public static event Action? Changed;
    /// <summary>Data contoh untuk pratinjau dan pengujian di luar Windows.</summary>
    public static bool Demo { get; set; }
    /// <summary>Pesan terakhir untuk Pengaturan (misal kota tidak ditemukan).</summary>
    public static string Note { get; private set; } = "";

    private static readonly HttpClient Http = MakeClient();
    private static DispatcherTimer? _timer;
    private static DispatcherTimer? _retry;
    private static bool _busy, _again, _failing;

    private static HttpClient MakeClient()
    {
        var h = new HttpClient { Timeout = TimeSpan.FromSeconds(12) };
        h.DefaultRequestHeaders.UserAgent.ParseAdd("ByteBar/" + SettingsWindow.Version);
        return h;
    }

    public static bool On => Settings.Current.WeatherOn;
    public static bool Fahrenheit => Settings.Current.WeatherUnit switch
    {
        "F" => true,
        "C" => false,
        _ => SafeRegion() is "US" or "LR" or "BS" or "BZ" or "KY" or "PW",
    };

    private static string SafeRegion() { try { return RegionInfo.CurrentRegion.TwoLetterISORegionName; } catch { return ""; } }

    public static void Start()
    {
        _timer = new DispatcherTimer { Interval = TimeSpan.FromMinutes(30) };
        _timer.Tick += (_, _) => _ = Refresh();
        _timer.Start();
        Settings.Changed += () => Dispatcher.UIThread.Post(() =>
        {
            if (!On) { if (Current != null) { Current = null; Changed?.Invoke(); } return; }
            if (Current == null || Current.Place != Settings.Current.WeatherPlace) _ = Refresh();
        });
        _ = Refresh();
    }

    /// <summary>Ganti kota. Mengembalikan nama tempat yang ditemukan, atau null.</summary>
    public static async Task<string?> SetCity(string city)
    {
        city = city.Trim();
        var s = Settings.Current;
        if (city.Length == 0)
        {
            s.WeatherCity = ""; s.WeatherPlace = ""; s.WeatherLat = null; s.WeatherLon = null;
            Settings.Save(false);
            await Refresh();
            return Current?.Place;
        }
        var found = await Geocode(city);
        if (found == null) { Note = L.T($"Kota \"{city}\" tidak ditemukan.", $"Couldn't find \"{city}\"."); return null; }
        s.WeatherCity = city; s.WeatherPlace = found.Value.place; s.WeatherLat = found.Value.lat; s.WeatherLon = found.Value.lon;
        Settings.Save(false);
        await Refresh();
        return found.Value.place;
    }

    public static async Task Refresh()
    {
        // Sedang mengambil: ulangi sekali lagi setelah selesai, supaya kota atau satuan yang baru diganti ikut terpakai.
        if (_busy) { _again = true; return; }
        if (!On) { Current = null; Changed?.Invoke(); return; }
        _busy = true;
        try
        {
            if (Demo) { Current = DemoData(); Note = ""; Changed?.Invoke(); return; }
            var s = Settings.Current;
            if (s.WeatherLat == null || s.WeatherLon == null || string.IsNullOrEmpty(s.WeatherPlace))
            {
                var cityAtStart = s.WeatherCity;
                var guess = string.IsNullOrWhiteSpace(s.WeatherCity) ? GuessCity() : s.WeatherCity;
                if (guess == null) { Note = L.T("Pilih kotamu di bawah supaya cuaca bisa tampil.", "Pick your city below so the weather can show."); return; }
                var g = await Geocode(guess);
                if (g == null) { Note = L.T("Kota belum ditemukan. Ketik nama kotamu di bawah.", "Couldn't find your city. Type it below."); return; }
                // Kota diganti dari Pengaturan selagi menebak: pakai pilihan itu, jangan ditimpa tebakan.
                if (s.WeatherLat != null || s.WeatherCity != cityAtStart) { _again = true; return; }
                s.WeatherPlace = g.Value.place; s.WeatherLat = g.Value.lat; s.WeatherLon = g.Value.lon;
                Settings.Save(false);
            }
            var now = await Forecast(s.WeatherLat!.Value, s.WeatherLon!.Value, s.WeatherPlace);
            if (now != null) { Current = now; Note = ""; _failing = false; Changed?.Invoke(); }
            else RetrySoon();
        }
        catch (Exception e)
        {
            // Saat tidak ada internet, catat sekali saja, bukan setiap 5 menit.
            if (!_failing) CrashLog.Write("Cuaca", e);
            _failing = true;
            RetrySoon();
        }
        finally
        {
            _busy = false;
            if (_again) { _again = false; _ = Refresh(); }
        }
    }

    private static void RetrySoon()
    {
        Note = Current == null ? L.T("Cuaca belum bisa diambil. Byte Bar mencoba lagi sebentar lagi.", "Couldn't get the weather yet. Byte Bar will try again shortly.") : Note;
        // Satu penghitung saja, supaya percobaan ulang tidak menumpuk selama internet mati berjam-jam.
        if (_retry == null)
        {
            _retry = new DispatcherTimer { Interval = TimeSpan.FromMinutes(5) };
            _retry.Tick += (_, _) => { _retry.Stop(); _ = Refresh(); };
        }
        _retry.Stop();
        _retry.Start();
    }

    /// <summary>Tebak kota dari zona waktu Windows, misal SE Asia Standard Time di Indonesia jadi Jakarta.</summary>
    public static string? GuessCity()
    {
        try
        {
            var id = TimeZoneInfo.Local.Id;
            string? iana = id.Contains('/') ? id : null;
            if (iana == null && TimeZoneInfo.TryConvertWindowsIdToIanaId(id, SafeRegion(), out var x)) iana = x;
            if (iana == null && TimeZoneInfo.TryConvertWindowsIdToIanaId(id, out var y)) iana = y;
            if (iana == null || !iana.Contains('/') || iana.StartsWith("Etc/")) return null;
            return iana[(iana.LastIndexOf('/') + 1)..].Replace('_', ' ');
        }
        catch { return null; }
    }

    private static async Task<(string place, double lat, double lon)?> Geocode(string city)
    {
        var lang = L.English ? "en" : "id";
        var url = $"https://geocoding-api.open-meteo.com/v1/search?name={Uri.EscapeDataString(city)}&count=1&language={lang}&format=json";
        using var doc = JsonDocument.Parse(await Http.GetStringAsync(url));
        return ParseGeocode(doc.RootElement);
    }

    public static (string place, double lat, double lon)? ParseGeocode(JsonElement root)
    {
        if (!root.TryGetProperty("results", out var res) || res.ValueKind != JsonValueKind.Array || res.GetArrayLength() == 0) return null;
        var r = res[0];
        if (r.ValueKind != JsonValueKind.Object || Num(r, "latitude") is not double lat || Num(r, "longitude") is not double lon) return null;
        var name = r.TryGetProperty("name", out var nm) && nm.ValueKind == JsonValueKind.String ? nm.GetString() ?? "" : "";
        return (name, lat, lon);
    }

    private static async Task<WeatherNow?> Forecast(double lat, double lon, string place)
    {
        var inv = CultureInfo.InvariantCulture;
        var url = "https://api.open-meteo.com/v1/forecast?latitude=" + lat.ToString(inv) + "&longitude=" + lon.ToString(inv)
            + "&current=temperature_2m,weather_code,is_day&daily=weather_code,temperature_2m_max,temperature_2m_min&timezone=auto&forecast_days=4"
            + (Fahrenheit ? "&temperature_unit=fahrenheit" : "");
        using var doc = JsonDocument.Parse(await Http.GetStringAsync(url));
        return ParseForecast(doc.RootElement, place);
    }

    public static WeatherNow? ParseForecast(JsonElement root, string place)
    {
        // Data dari internet dibaca dengan hati-hati: bagian yang hilang atau kosong dilewati, bukan membuat galat.
        if (root.ValueKind != JsonValueKind.Object || !root.TryGetProperty("current", out var cur) || cur.ValueKind != JsonValueKind.Object) return null;
        if (Num(cur, "temperature_2m") is not double temp || Num(cur, "weather_code") is not double code) return null;
        var days = new List<WeatherDay>();
        if (root.TryGetProperty("daily", out var d) && d.ValueKind == JsonValueKind.Object
            && Arr(d, "time") is { } t && Arr(d, "weather_code") is { } c && Arr(d, "temperature_2m_max") is { } mx && Arr(d, "temperature_2m_min") is { } mn)
        {
            int n = Math.Min(Math.Min(t.GetArrayLength(), c.GetArrayLength()), Math.Min(mx.GetArrayLength(), mn.GetArrayLength()));
            for (int i = 0; i < n; i++)
            {
                if (c[i].ValueKind != JsonValueKind.Number || mx[i].ValueKind != JsonValueKind.Number || mn[i].ValueKind != JsonValueKind.Number) continue;
                if (t[i].ValueKind != JsonValueKind.String || !DateTime.TryParse(t[i].GetString(), CultureInfo.InvariantCulture, DateTimeStyles.None, out var date)) continue;
                days.Add(new WeatherDay(date, (int)c[i].GetDouble(), mx[i].GetDouble(), mn[i].GetDouble()));
            }
        }
        return new WeatherNow
        {
            Place = place,
            Temp = temp,
            Code = (int)code,
            IsDay = Num(cur, "is_day") is not double day || day >= 0.5,
            Days = days,
            At = DateTime.Now,
        };
    }

    private static double? Num(JsonElement o, string name) =>
        o.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.Number ? v.GetDouble() : null;

    private static JsonElement? Arr(JsonElement o, string name) =>
        o.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.Array ? v : null;

    private static WeatherNow DemoData()
    {
        var today = DateTime.Today;
        return new WeatherNow
        {
            Place = string.IsNullOrEmpty(Settings.Current.WeatherPlace) ? "Jakarta" : Settings.Current.WeatherPlace,
            Temp = 29.4, Code = 2, IsDay = true,
            Days = new()
            {
                new(today, 2, 31.2, 24.6),
                new(today.AddDays(1), 63, 30.1, 24.2),
                new(today.AddDays(2), 95, 29.4, 23.9),
                new(today.AddDays(3), 1, 32.0, 24.8),
            },
        };
    }

    // ---------- Teks dan jenis cuaca ----------

    public enum Kind { Clear, MostlyClear, Cloudy, Overcast, Fog, Drizzle, Rain, HeavyRain, Snow, Storm }

    public static Kind KindOf(int code) => code switch
    {
        0 => Kind.Clear,
        1 => Kind.MostlyClear,
        2 => Kind.Cloudy,
        3 => Kind.Overcast,
        45 or 48 => Kind.Fog,
        >= 51 and <= 57 => Kind.Drizzle,
        65 or 67 or 82 => Kind.HeavyRain,
        >= 61 and <= 67 => Kind.Rain,
        >= 80 and <= 82 => Kind.Rain,
        >= 71 and <= 77 => Kind.Snow,
        85 or 86 => Kind.Snow,
        >= 95 => Kind.Storm,
        _ => Kind.Cloudy,
    };

    public static string Label(int code) => KindOf(code) switch
    {
        Kind.Clear => L.T("Cerah", "Clear"),
        Kind.MostlyClear => L.T("Cerah berawan", "Mostly clear"),
        Kind.Cloudy => L.T("Berawan", "Partly cloudy"),
        Kind.Overcast => L.T("Mendung", "Overcast"),
        Kind.Fog => L.T("Berkabut", "Foggy"),
        Kind.Drizzle => L.T("Gerimis", "Drizzle"),
        Kind.Rain => L.T("Hujan", "Rain"),
        Kind.HeavyRain => L.T("Hujan lebat", "Heavy rain"),
        Kind.Snow => L.T("Salju", "Snow"),
        _ => L.T("Badai petir", "Thunderstorm"),
    };

    public static string Deg(double v) => Math.Round(v).ToString("0", CultureInfo.InvariantCulture) + "°";

    /// <summary>Kalimat singkat untuk tooltip dan kalender.</summary>
    public static string Summary(WeatherNow w)
    {
        var s = L.T($"{Label(w.Code)} di {w.Place}, {Deg(w.Temp)}", $"{Label(w.Code)} in {w.Place}, {Deg(w.Temp)}");
        var rain = w.Days.Skip(1).FirstOrDefault(d => KindOf(d.Code) is Kind.Rain or Kind.HeavyRain or Kind.Storm or Kind.Drizzle);
        if (w.Days.Count > 0 && KindOf(w.Days[0].Code) is Kind.Rain or Kind.HeavyRain or Kind.Storm)
            s += L.T(". Hari ini kemungkinan hujan.", ". Rain is likely today.");
        else if (rain != null && (rain.Date - DateTime.Today).TotalDays <= 1.5)
            s += L.T(". Besok kemungkinan hujan.", ". Rain is likely tomorrow.");
        return s;
    }
}
