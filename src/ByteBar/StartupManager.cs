using System;

namespace ByteBar;

/// <summary>Mengatur agar Byte Bar ikut berjalan saat Windows menyala (hanya untuk akun ini).</summary>
internal static class StartupManager
{
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string Name = "Byte Bar";

#if WINDOWS
    public static bool Supported => true;

    private static string Command => $"\"{Environment.ProcessPath}\"";

    public static bool IsEnabled
    {
        get
        {
            try
            {
                using var k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(RunKey);
                return k?.GetValue(Name) is string;
            }
            catch { return false; }
        }
    }

    public static void Set(bool on)
    {
        try
        {
            using var k = Microsoft.Win32.Registry.CurrentUser.CreateSubKey(RunKey);
            if (on) k.SetValue(Name, Command);
            else k.DeleteValue(Name, false);
        }
        catch { }
    }

    /// <summary>Kalau file .exe dipindah, perbarui lokasinya di daftar startup.</summary>
    public static void RefreshPathIfEnabled()
    {
        try
        {
            using var k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(RunKey, true);
            if (k == null) return;
            if (k.GetValue(Name) is string v && v != Command) k.SetValue(Name, Command);
        }
        catch { }
    }
#else
    public static bool Supported => false;
    public static bool IsEnabled => false;
    public static void Set(bool on) { }
    public static void RefreshPathIfEnabled() { }
#endif
}
