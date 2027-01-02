using System;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text.Json;
using System.Threading.Tasks;
using Avalonia.Threading;

namespace ByteBar.Services;

/// <summary>
/// Cek sehari sekali apakah ada rilis Byte Bar yang lebih baru di GitHub. Tidak mengunduh apa pun sendiri:
/// hanya memberi tahu. Kalau pemakai menekan Pasang, <see cref="Install"/> mengunduh, memeriksa sidik file,
/// menukar ByteBar.exe, dan mengembalikan versi lama kalau versi baru gagal menyala.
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
    /// <summary>Catatan rilis dari GitHub (teks biasa, dipendekkan).</summary>
    public static string Notes { get; private set; } = "";
    /// <summary>Alamat zip Windows di rilis terbaru dan sidik SHA-256-nya.</summary>
    public static (string Url, string Sha256, long Size)? Asset { get; private set; }
    /// <summary>0..1 saat mengunduh, -1 saat tidak.</summary>
    public static double Progress { get; private set; } = -1;
    public static bool Installing { get; private set; }
    public static string? InstallError { get; private set; }
    /// <summary>Dipanggil setelah file tertukar: App menutup Byte Bar lama supaya yang baru bisa menyala.</summary>
    public static Action? Quit { get; set; }
    public const string AssetName = "ByteBar-windows-x64.zip";
    private static string DownloadPrefix => "https://github.com/" + Repo + "/releases/download/";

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
            Notes = doc.RootElement.TryGetProperty("body", out var b) && b.ValueKind == JsonValueKind.String ? CleanNotes(b.GetString() ?? "") : "";
            Asset = await FindAsset(http, doc.RootElement);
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

    /// <summary>Catatan rilis dari GitHub dijadikan teks polos pendek: tanpa tanda Markdown, paling banyak 14 baris.</summary>
    public static string CleanNotes(string md)
    {
        var lines = md.Replace("\r", "").Split('\n')
            .Select(l => l.Trim().TrimStart('#').Trim())
            .Select(l => l.StartsWith("- ") || l.StartsWith("* ") ? "• " + l[2..].Trim() : l)
            .Select(l => l.Replace("**", "").Replace("__", "").Replace("`", ""))
            .Where(l => l.Length > 0)
            .Take(14)
            .Select(l => l.Length > 160 ? l[..157] + "…" : l);
        return string.Join("\n", lines);
    }

    /// <summary>Zip Windows dari rilis, hanya dari alamat unduhan repo ini, dengan sidik SHA-256 dari GitHub.</summary>
    public static async Task<(string, string, long)?> FindAsset(HttpClient http, JsonElement rel)
    {
        if (!rel.TryGetProperty("assets", out var assets) || assets.ValueKind != JsonValueKind.Array) return null;
        string? url = null, sha = null, shaFile = null; long size = 0;
        foreach (var a in assets.EnumerateArray())
        {
            var name = a.TryGetProperty("name", out var n) ? n.GetString() : null;
            var u = a.TryGetProperty("browser_download_url", out var bu) ? bu.GetString() : null;
            if (u == null || !u.StartsWith(DownloadPrefix, StringComparison.Ordinal)) continue;
            if (name == AssetName)
            {
                url = u;
                size = a.TryGetProperty("size", out var sz) && sz.TryGetInt64(out var v) ? v : 0;
                var d = a.TryGetProperty("digest", out var dg) && dg.ValueKind == JsonValueKind.String ? dg.GetString() : null;
                if (d != null && d.StartsWith("sha256:")) sha = d[7..].ToLowerInvariant();
            }
            else if (name == AssetName + ".sha256") shaFile = u;
        }
        if (url == null || size <= 0 || size > 300_000_000) return null;
        if (sha == null && shaFile != null)
        {
            try { sha = (await http.GetStringAsync(shaFile)).Trim().Split(' ', '\t', '\n')[0].ToLowerInvariant(); }
            catch { sha = null; }
        }
        return sha is { Length: 64 } && sha.All(Uri.IsHexDigit) ? (url, sha, size) : null;
    }

    private static void Set(double progress, string? error = null)
    {
        Progress = progress;
        InstallError = error;
        Dispatcher.UIThread.Post(() => Changed?.Invoke());
    }

    /// <summary>
    /// Unduh rilis baru, cocokkan sidiknya, tukar ByteBar.exe, lalu buka versi baru. Versi lama disimpan sebagai
    /// ByteBar.old.exe dan menjaga pembaruan: kalau versi baru berhenti mendadak di menit pertama, versi lama dipasang lagi.
    /// Pengaturan tidak disentuh karena tersimpan di luar ByteBar.exe.
    /// </summary>
    public static async Task Install()
    {
        if (Installing || Asset is not { } asset) return;
        var exe = Environment.ProcessPath;
        if (!OperatingSystem.IsWindows() || string.IsNullOrEmpty(exe) || !Path.GetFileName(exe).Equals("ByteBar.exe", StringComparison.OrdinalIgnoreCase))
        { Set(-1, L.T("Pembaruan otomatis hanya untuk ByteBar.exe di Windows.", "Automatic updates only work for ByteBar.exe on Windows.")); return; }
        Installing = true;
        var work = Path.Combine(Path.GetTempPath(), "ByteBar-update-" + Environment.ProcessId);
        try
        {
            Set(0);
            if (Directory.Exists(work)) Directory.Delete(work, true);
            Directory.CreateDirectory(work);
            var zip = Path.Combine(work, AssetName);
            using (var http = new HttpClient { Timeout = TimeSpan.FromMinutes(10) })
            {
                http.DefaultRequestHeaders.UserAgent.ParseAdd("ByteBar/" + SettingsWindow.Version);
                using var resp = await http.GetAsync(asset.Url, HttpCompletionOption.ResponseHeadersRead);
                resp.EnsureSuccessStatusCode();
                await using var src = await resp.Content.ReadAsStreamAsync();
                await using var dst = File.Create(zip);
                var buf = new byte[81920];
                long got = 0; int n; var last = DateTime.MinValue;
                while ((n = await src.ReadAsync(buf)) > 0)
                {
                    await dst.WriteAsync(buf.AsMemory(0, n));
                    got += n;
                    if (got > asset.Size) throw new InvalidDataException("lebih besar dari yang disebut GitHub");
                    if ((DateTime.UtcNow - last).TotalMilliseconds > 150) { last = DateTime.UtcNow; Set(Math.Min(0.95, got / (double)asset.Size)); }
                }
            }
            var newExe = Prepare(zip, asset.Sha256, work);
            Set(0.97);
            Swap(exe, newExe);
            // Buka versi baru (menunggu yang lama menutup), lalu jalankan penjaga dari file lama.
            var next = Process.Start(new ProcessStartInfo(exe) { UseShellExecute = false, ArgumentList = { "--restart", "about", "--updated" } });
            if (next == null) throw new IOException("versi baru tidak bisa dibuka");
            try { Process.Start(new ProcessStartInfo(OldPath(exe)) { UseShellExecute = false, ArgumentList = { "--update-guard", next.Id.ToString() } }); }
            catch (Exception e) { CrashLog.Write("penjaga pembaruan", e); }
            Set(1);
            Dispatcher.UIThread.Post(() => Quit?.Invoke());
        }
        catch (Exception e)
        {
            Installing = false;
            string msg = e switch
            {
                UnauthorizedAccessException => L.T("Folder Byte Bar tidak bisa ditulis. Unduh manual dari halaman rilis.", "Byte Bar's folder isn't writable. Download it from the releases page instead."),
                InvalidDataException => L.T("File unduhan tidak cocok dengan sidik dari GitHub, jadi tidak dipasang.", "The download didn't match GitHub's fingerprint, so it wasn't installed."),
                HttpRequestException or TaskCanceledException => L.T("Unduhan terputus. Periksa internet lalu coba lagi.", "The download stopped. Check your internet and try again."),
                _ => L.T("Pembaruan gagal, Byte Bar tetap di versi ini.", "The update failed, Byte Bar stays on this version."),
            };
            if (e is not (HttpRequestException or TaskCanceledException)) CrashLog.Write("memasang pembaruan", e);
            Set(-1, msg);
        }
        finally { try { if (!Installing && Directory.Exists(work)) Directory.Delete(work, true); } catch { } }
    }

    public static string OldPath(string exe) => Path.Combine(Path.GetDirectoryName(exe)!, "ByteBar.old.exe");
    public static string OkMarker(string exe) => Path.Combine(Path.GetDirectoryName(exe)!, "ByteBar.update-ok");

    /// <summary>Cocokkan sidik zip, keluarkan ByteBar.exe, dan pastikan itu program Windows utuh. Mengembalikan jalur exe baru.</summary>
    public static string Prepare(string zip, string sha256, string work)
    {
        string actual;
        using (var f = File.OpenRead(zip)) actual = Convert.ToHexString(SHA256.HashData(f)).ToLowerInvariant();
        if (actual != sha256.ToLowerInvariant()) throw new InvalidDataException("sidik tidak cocok");
        var outDir = Path.Combine(work, "isi");
        Directory.CreateDirectory(outDir);
        using (var z = ZipFile.OpenRead(zip))
        {
            var entry = z.Entries.FirstOrDefault(e => e.FullName.Equals("ByteBar.exe", StringComparison.OrdinalIgnoreCase))
                ?? throw new InvalidDataException("ByteBar.exe tidak ada di zip");
            if (entry.Length < 1_000_000 || entry.Length > 400_000_000) throw new InvalidDataException("ukuran ByteBar.exe tidak wajar");
            entry.ExtractToFile(Path.Combine(outDir, "ByteBar.exe"), true);
        }
        var exe = Path.Combine(outDir, "ByteBar.exe");
        using (var f = File.OpenRead(exe))
            if (f.ReadByte() != 'M' || f.ReadByte() != 'Z') throw new InvalidDataException("bukan program Windows");
        return exe;
    }

    /// <summary>ByteBar.exe → ByteBar.old.exe, lalu exe baru masuk. Kalau gagal di tengah, yang lama dikembalikan.</summary>
    public static void Swap(string exe, string newExe)
    {
        var old = OldPath(exe);
        if (File.Exists(old)) File.Delete(old);
        try { File.Delete(OkMarker(exe)); } catch { }
        File.Move(exe, old);
        try { File.Copy(newExe, exe, false); }
        catch
        {
            try { if (File.Exists(exe)) File.Delete(exe); } catch { }
            File.Move(old, exe);
            throw;
        }
    }

    /// <summary>Kembalikan versi lama: hapus exe baru, ByteBar.old.exe jadi ByteBar.exe lagi.</summary>
    public static bool Rollback(string exe)
    {
        var old = OldPath(exe);
        if (!File.Exists(old)) return false;
        for (int i = 0; i < 20; i++)
        {
            try
            {
                if (File.Exists(exe)) File.Delete(exe);
                File.Copy(old, exe);
                return true;
            }
            catch (IOException) { System.Threading.Thread.Sleep(500); }
            catch (UnauthorizedAccessException) { System.Threading.Thread.Sleep(500); }
        }
        return false;
    }

    /// <summary>
    /// Dijalankan dari ByteBar.old.exe tanpa tampilan. Menunggu versi baru bertahan 30 detik (ditandai ByteBar.update-ok).
    /// Kalau versi baru berhenti dengan galat sebelum itu, versi lama dipasang dan dibuka lagi.
    /// </summary>
    public static int Guard(int pid)
    {
        var me = Environment.ProcessPath ?? "";
        var dir = Path.GetDirectoryName(me) ?? ".";
        var exe = Path.Combine(dir, "ByteBar.exe");
        try
        {
            Process? p = null;
            try
            {
                p = Process.GetProcessById(pid);
                // Pegang handle sekarang, supaya kode keluarnya masih bisa dibaca setelah proses itu selesai.
                _ = p.SafeHandle;
            }
            catch { p = null; }
            var until = DateTime.UtcNow.AddSeconds(120);
            while (DateTime.UtcNow < until)
            {
                if (File.Exists(OkMarker(exe))) return 0;
                bool gone = p == null || p.HasExited;
                if (gone)
                {
                    int code;
                    try { code = p?.ExitCode ?? -1; } catch { code = -1; }
                    if (code == 0) return 0;
                    if (Rollback(exe))
                    {
                        try { File.WriteAllText(Path.Combine(dir, "ByteBar.update-failed"), code.ToString()); } catch { }
                        try { Process.Start(new ProcessStartInfo(exe) { UseShellExecute = false, ArgumentList = { "--restart", "about" } }); } catch { }
                    }
                    return 1;
                }
                System.Threading.Thread.Sleep(500);
            }
            return 0;
        }
        catch (Exception e)
        {
            try { File.WriteAllText(Path.Combine(dir, "ByteBar.update-guard.txt"), e.ToString()); } catch { }
            return 2;
        }
    }

    /// <summary>Dipanggil versi baru setelah menyala: beri tanda aman ke penjaga, lalu bersihkan ByteBar.old.exe.</summary>
    public static void AfterStart(bool updated)
    {
        var exe = Environment.ProcessPath;
        if (string.IsNullOrEmpty(exe)) return;
        var failed = Path.Combine(Path.GetDirectoryName(exe)!, "ByteBar.update-failed");
        if (File.Exists(failed))
        {
            try { File.Delete(failed); } catch { }
            InstallError = L.T("Versi baru gagal menyala, jadi Byte Bar dikembalikan ke versi ini.", "The new version didn't start, so Byte Bar went back to this version.");
        }
        var t = new DispatcherTimer { Interval = TimeSpan.FromSeconds(updated ? 30 : 5) };
        t.Tick += (_, _) =>
        {
            t.Stop();
            try
            {
                if (updated) File.WriteAllText(OkMarker(exe), SettingsWindow.Version);
                // Penjaga sudah selesai atau tidak ada: buang file lama.
                Task.Delay(updated ? 3000 : 0).ContinueWith(_ =>
                {
                    try { if (File.Exists(OldPath(exe))) File.Delete(OldPath(exe)); } catch { }
                    try { if (File.Exists(OkMarker(exe))) File.Delete(OkMarker(exe)); } catch { }
                });
            }
            catch { }
        };
        t.Start();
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
