using System;
using System.Runtime.InteropServices;
using System.Threading;

namespace ByteBar.Services;

/// <summary>
/// Tombol pintas global untuk membuka Start. Bisa dipilih di Pengaturan (Ctrl+Alt+Spasi, Alt+Spasi,
/// Ctrl+Spasi, atau Win+Alt+Spasi). Didengarkan di utas sendiri supaya tidak mengganggu tampilan.
/// </summary>
public static class Hotkey
{
    /// <summary>True kalau tombol pintas berhasil dipasang (tidak dipakai aplikasi lain).</summary>
    public static bool Registered { get; private set; }
    /// <summary>Pilihan yang sedang terpasang.</summary>
    public static string Active { get; private set; } = "";

    public static readonly string[] Choices = { "CtrlAltSpace", "AltSpace", "CtrlSpace", "WinAltSpace" };

    public static string Label(string combo) => combo switch
    {
        "AltSpace" => L.T("Alt + Spasi", "Alt + Space"),
        "CtrlSpace" => L.T("Ctrl + Spasi", "Ctrl + Space"),
        "WinAltSpace" => L.T("Win + Alt + Spasi", "Win + Alt + Space"),
        _ => L.T("Ctrl + Alt + Spasi", "Ctrl + Alt + Space"),
    };

    /// <summary>Label pintasan yang dipilih sekarang.</summary>
    public static string Current => Label(Settings.Current.StartHotkey);

#if WINDOWS
    private const uint MOD_ALT = 1, MOD_CONTROL = 2, MOD_WIN = 8, MOD_NOREPEAT = 0x4000, VK_SPACE = 0x20, WM_HOTKEY = 0x0312, WM_APP_REBIND = 0x8001;
    private static uint _thread;

    private static uint Mods(string combo) => combo switch
    {
        "AltSpace" => MOD_ALT,
        "CtrlSpace" => MOD_CONTROL,
        "WinAltSpace" => MOD_WIN | MOD_ALT,
        _ => MOD_CONTROL | MOD_ALT,
    };

    private static void Bind()
    {
        if (Registered) UnregisterHotKey(IntPtr.Zero, 1);
        var combo = Settings.Current.StartHotkey;
        Registered = RegisterHotKey(IntPtr.Zero, 1, Mods(combo) | MOD_NOREPEAT, VK_SPACE);
        Active = combo;
    }
#endif

    public static void Start(Action onPressed)
    {
#if WINDOWS
        var ready = new ManualResetEventSlim();
        var t = new Thread(() =>
        {
            _thread = GetCurrentThreadId();
            // Antrean pesan utas ini harus ada sebelum utas lain boleh mengirim pesan ke sini.
            PeekMessage(out _, IntPtr.Zero, 0, 0, 0);
            Bind();
            ready.Set();
            while (GetMessage(out var msg, IntPtr.Zero, 0, 0) > 0)
            {
                if (msg.message == WM_HOTKEY) onPressed();
                else if (msg.message == WM_APP_REBIND) Bind();
            }
        }) { IsBackground = true, Name = "ByteBar.Hotkey" };
        t.Start();
        ready.Wait(1000);
        Settings.Changed += () =>
        {
            if (Settings.Current.StartHotkey != Active && _thread != 0) PostThreadMessage(_thread, WM_APP_REBIND, UIntPtr.Zero, IntPtr.Zero);
        };
#endif
    }

#if WINDOWS
    [StructLayout(LayoutKind.Sequential)]
    private struct MSG
    {
        public IntPtr hwnd;
        public uint message;
        public UIntPtr wParam;
        public IntPtr lParam;
        public uint time;
        public int ptX, ptY;
    }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);

    [DllImport("user32.dll")]
    private static extern bool UnregisterHotKey(IntPtr hWnd, int id);

    [DllImport("user32.dll")]
    private static extern int GetMessage(out MSG lpMsg, IntPtr hWnd, uint wMsgFilterMin, uint wMsgFilterMax);

    [DllImport("user32.dll")]
    private static extern bool PeekMessage(out MSG lpMsg, IntPtr hWnd, uint wMsgFilterMin, uint wMsgFilterMax, uint wRemoveMsg);

    [DllImport("user32.dll")]
    private static extern bool PostThreadMessage(uint idThread, uint msg, UIntPtr wParam, IntPtr lParam);

    [DllImport("kernel32.dll")]
    private static extern uint GetCurrentThreadId();
#endif
}
