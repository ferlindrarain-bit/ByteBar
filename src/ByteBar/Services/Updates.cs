using System;
using System.Net.Http;
using System.Text.Json;
using System.Threading.Tasks;
using Avalonia.Threading;

namespace ByteBar.Services;

/// <summary>
/// Cek sehari sekali apakah ada rilis Byte Bar yang lebih baru di GitHub. Tidak mengunduh apa pun sendiri:
/// hanya memberi tahu, lalu pemakai yang memutuskan.
/// </summary>
public static class Updates
{
    public const string Repo = "ferlindrarain-bit/ByteBar";
    public const string ReleasesPage = "https://github.com/" + Repo + "/releases/latest";

    public static string? NewVersion { get; private set; }
    public static string Page { get; private set; } = ReleasesPage;
    public static DateTime? CheckedAt { get; private set; }
    public static bool Failed { get; private set; }
    public static event Action? Changed;

    private static DispatcherTimer? _timer;

    public static void Start()
    {
        _timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(45) };
        _timer.Tick += (_, _) =>
        {
            _timer.Interval = TimeSpan.FromHours(24);
            if (Settings.Current.CheckUpdates) _ = Check();
        };
        _timer.Start();
    }

    public static async Task Check()
    {
        try
        {
            using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(12) };
            http.DefaultRequestHeaders.UserAgent.ParseAdd("ByteBar/" + SettingsWindow.Version);
            http.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");
            using var doc = JsonDocument.Parse(await http.GetStringAsync($"https://api.github.com/repos/{Repo}/releases/latest"));
            var tag = doc.RootElement.GetProperty("tag_name").GetString() ?? "";
            var url = doc.RootElement.TryGetProperty("html_url", out var u) ? u.GetString() : null;
            NewVersion = IsNewer(tag, SettingsWindow.Version) ? tag.TrimStart('v', 'V') : null;
            if (url != null && url.StartsWith("https://github.com/" + Repo + "/", StringComparison.OrdinalIgnoreCase)) Page = url;
            Failed = false;
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException)
        {
            // Tanpa internet, atau GitHub sedang membatasi permintaan: bukan kerusakan, jadi tidak dicatat di log.
            Failed = true;
        }
        catch (Exception e)
        {
            Failed = true;
            CrashLog.Write("cek versi", e);
        }
        CheckedAt = DateTime.Now;
        Dispatcher.UIThread.Post(() => Changed?.Invoke());
    }

    /// <summary>Bandingkan "v1.9.0" dengan "1.8.1".</summary>
    public static bool IsNewer(string tag, string current)
    {
        static Version? P(string s)
        {
            s = s.Trim().TrimStart('v', 'V');
            int dash = s.IndexOfAny(new[] { '-', '+', ' ' });
            if (dash > 0) s = s[..dash];
            return Version.TryParse(s.Contains('.') ? s : s + ".0", out var v) ? v : null;
        }
        var a = P(tag); var b = P(current);
        return a != null && b != null && a > b;
    }
}
