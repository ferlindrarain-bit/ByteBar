using System;
using System.Collections.Generic;
using Avalonia;
using Avalonia.Media.Imaging;

namespace ByteBar;

/// <summary>Satu jendela aplikasi yang sedang terbuka.</summary>
public sealed record WinInfo(IntPtr Handle, string Title, string ExePath, string? Aumid, string AppName, bool Minimized, PixelPoint Monitor, string IconSource);

public enum NetKind { None, Ethernet, Wifi }

/// <summary>Keadaan sistem untuk ikon di sisi kanan bar.</summary>
public readonly record struct SysStatus(double Volume, bool Muted, bool HasBattery, int Battery, bool Charging, int BatteryMinutes, NetKind Net, bool Internet);

/// <summary>Lagu atau video yang sedang diputar (dari kontrol media Windows).</summary>
public sealed record MediaInfo(string Title, string Artist, string SourceId, bool Playing, Bitmap? Art, bool CanPrev, bool CanNext);

public enum MediaCmd { PlayPause, Next, Prev }

/// <summary>Satu entri di daftar aplikasi peluncur.</summary>
public sealed class LaunchItem
{
    public string Name { get; init; } = "";
    public string Path { get; init; } = "";
    public string Exe { get; init; } = "";
    public string Aumid { get; init; } = "";
    /// <summary>Sumber ikon (path atau shell:AppsFolder\ID).</summary>
    public string IconSource { get; init; } = "";
    /// <summary>Jenis: "app", "setting", "calc", "web".</summary>
    public string Kind { get; init; } = "app";
    public string? Subtitle { get; init; }
    /// <summary>Data tambahan untuk hasil khusus, misalnya waktu pengingat.</summary>
    public object? Data { get; init; }
    /// <summary>Ikon gambar untuk hasil tanpa ikon aplikasi, atau "color:#RRGGBB" untuk contoh warna.</summary>
    public string? Glyph { get; init; }

    public PinnedApp ToPin() => new() { Name = Name, Path = Path, Exe = Exe, Aumid = Aumid };
}

/// <summary>Satu tombol aplikasi di bar: aplikasi yang disematkan dan/atau jendelanya yang terbuka.</summary>
public sealed class AppGroup
{
    public string Key { get; init; } = "";
    public string Name { get; set; } = "";
    public PinnedApp? Pin { get; set; }
    public string IconSource { get; set; } = "";
    public List<WinInfo> Windows { get; } = new();
    public bool IsPinned => Pin != null;
}

/// <summary>Pratinjau langsung isi sebuah jendela (thumbnail DWM).</summary>
public interface IThumb : IDisposable
{
    PixelSize SourceSize { get; }
    void Update(PixelRect dest, byte opacity, bool visible);
}

/// <summary>Satu ikon di area notifikasi (tray) Windows, misalnya Discord, antivirus, atau OneDrive.</summary>
public sealed class TrayIcon
{
    /// <summary>Kunci tetap: GUID ikon kalau ada, kalau tidak gabungan jendela pemilik dan ID-nya.</summary>
    public string Key { get; init; } = "";
    public IntPtr Hwnd { get; set; }
    public uint Id { get; set; }
    public Guid Guid { get; set; }
    public uint Callback { get; set; }
    public uint Version { get; set; }
    public uint Pid { get; set; }
    public string Exe { get; set; } = "";
    public string Tip { get; set; } = "";
    public Bitmap? Icon { get; set; }
    public bool Hidden { get; set; }
    /// <summary>Nama berkas aplikasinya (huruf kecil), dipakai untuk mengingat pilihan tampil di bar.</summary>
    public string ExeName
    {
        get
        {
            var n = Exe.Replace('/', '\\');
            int i = n.LastIndexOf('\\');
            return (i >= 0 ? n[(i + 1)..] : n).ToLowerInvariant();
        }
    }
    /// <summary>Nama untuk ditampilkan: baris pertama teks petunjuknya, atau nama aplikasinya.</summary>
    public string Title
    {
        get
        {
            var t = Tip.Split('\n')[0].Trim();
            if (t.Length > 0) return t;
            var n = ExeName;
            return n.EndsWith(".exe") ? n[..^4] : n;
        }
    }
}

public enum TrayMouse { Left, Double, Right, Middle, Hover }
