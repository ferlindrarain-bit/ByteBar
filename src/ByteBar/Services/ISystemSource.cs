using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Media.Imaging;

namespace ByteBar.Services;

/// <summary>Semua yang dibaca dan diubah dari sistem. Di Windows: WindowsSource, di tempat lain: DemoSource.</summary>
public interface ISystemSource : IDisposable
{
    event Action<IReadOnlyList<WinInfo>>? WindowsChanged;
    event Action<IntPtr>? ForegroundChanged;
    event Action<SysStatus>? StatusChanged;
    /// <summary>Layar (titik kiri atas, piksel) yang sedang dipakai aplikasi layar penuh, atau null.</summary>
    event Action<PixelPoint?>? FullscreenChanged;

    IReadOnlyList<WinInfo> Windows { get; }
    IntPtr Foreground { get; }
    SysStatus Status { get; }
    /// <summary>Kecerahan layar 0-100, atau null kalau tidak bisa diatur (misal monitor luar).</summary>
    int? Brightness { get; }
    bool DarkMode { get; }
    string UserName { get; }

    void Start();
    /// <summary>Jendela milik Byte Bar sendiri yang tidak boleh dianggap aplikasi.</summary>
    void AddOwnWindow(IntPtr h);

    void Activate(IntPtr h);
    void Minimize(IntPtr h);
    void CloseWindow(IntPtr h);
    /// <summary>Atur letak jendela di layarnya: "kiri", "kanan", "penuh", atau "tengah".</summary>
    void Arrange(IntPtr h, string how) { }
    /// <summary>Mode daya Windows: "hemat", "seimbang", "performa", atau "" kalau tidak terbaca.</summary>
    string PowerMode => "";
    /// <summary>Ganti mode daya. False kalau Windows tidak mengizinkan.</summary>
    bool SetPowerMode(string mode) => false;
    /// <summary>Resolusi dan kecepatan segar layar utama, atau null.</summary>
    (int W, int H, int Hz)? Display => null;
    void Launch(string path);
    void OpenUri(string uri);

    void SetVolume(double v);
    void ChangeVolume(double delta);
    void ToggleMute();
    void SetBrightness(int value);
    void SetDarkMode(bool dark);

    void ShowDesktop();
    void Lock();
    void Sleep();
    void Restart();
    void Shutdown();
    void SignOut();

    /// <summary>Munculkan taskbar Windows sebentar (untuk ikon tray aplikasi lain).</summary>
    void PeekWindowsTaskbar();

    Task<List<LaunchItem>> LoadAppsAsync();
    /// <summary>Ikon aplikasi (48 piksel), dari cache. Null kalau belum siap; IconReady dipanggil saat siap.</summary>
    Bitmap? GetIcon(string source);
    event Action<string>? IconReady;
    Task<string?> WifiNameAsync();

    IThumb? CreateThumbnail(IntPtr destWindow, IntPtr source);
    /// <summary>Gambar diam isi jendela, dipakai kalau pratinjau langsung tidak tersedia.</summary>
    Bitmap? Snapshot(WinInfo w) => null;

    /// <summary>Media yang sedang diputar, atau null kalau tidak ada.</summary>
    MediaInfo? Media { get; }
    /// <summary>Media berubah. Bisa dipanggil dari utas mana saja.</summary>
    event Action<MediaInfo?>? MediaChanged;
    void SendMedia(MediaCmd cmd);
    void CopyText(string text);
    /// <summary>Menyalin teks rahasia (sandi): tidak masuk riwayat salinan, dan dihapus dari papan klip setelah satu menit.</summary>
    void CopySecret(string text) => CopyText(text);
    /// <summary>Menjalankan aplikasi sebagai administrator (Windows menanyakannya dulu).</summary>
    void LaunchAdmin(string path) => Launch(path);
    /// <summary>Membuka folder tempat file itu berada, dengan file itu terpilih.</summary>
    void Reveal(string path) { }
    /// <summary>Mengosongkan papan klip Windows.</summary>
    void ClearClipboard() { }

    /// <summary>Buka file-file dengan aplikasi tertentu (path .exe, pintasan .lnk, atau shell:AppsFolder\ID).</summary>
    void OpenWith(string app, IReadOnlyList<string> files);
    /// <summary>Buat entri sematan dari file .exe atau pintasan .lnk yang diseret ke bar. Null kalau bukan aplikasi.</summary>
    PinnedApp? PinFromFile(string path);

    /// <summary>Ikon area notifikasi yang terlihat Byte Bar. Kosong kalau tray belum tersedia.</summary>
    IReadOnlyList<TrayIcon> Tray { get; }
    /// <summary>Daftar ikon tray berubah. Dipanggil di utas UI.</summary>
    event Action? TrayChanged;
    /// <summary>Byte Bar sedang menerima ikon tray (kalau tidak, tombol panah memunculkan taskbar Windows).</summary>
    bool TrayAvailable { get; }
    /// <summary>Teruskan klik atau hover ke aplikasi pemilik ikon. at = titik tengah ikon di layar (piksel).</summary>
    void TrayInput(TrayIcon icon, TrayMouse kind, PixelPoint at);
    /// <summary>Windows sendiri menaruh ikon ini di taskbar (bukan di daftar tersembunyi). Null kalau tidak tahu.</summary>
    bool? TrayPromoted(TrayIcon icon);
}

/// <summary>Kejadian dari shell Windows yang diterima jendela bar.</summary>
public static class ShellEvents
{
    /// <summary>Jendela minta perhatian (berkedip di taskbar Windows). Dipanggil di utas UI.</summary>
    public static event Action<IntPtr>? Flash;
    public static void RaiseFlash(IntPtr h) => Flash?.Invoke(h);
}
