using System;
using System.Runtime.InteropServices;
using System.Threading;

namespace ByteBar.Services;

/// <summary>
/// Tombol pintas global (Ctrl+Alt+Spasi). Didengarkan di utas sendiri supaya tidak mengganggu tampilan.
/// </summary>
public static class Hotkey
{
    /// <summary>True kalau tombol pintas berhasil dipasang (tidak dipakai aplikasi lain).</summary>
    public static bool Registered { get; private set; }

    public static void Start(Action onPressed)
    {
#if WINDOWS
        var ready = new ManualResetEventSlim();
        var t = new Thread(() =>
        {
            const uint MOD_ALT = 1, MOD_CONTROL = 2, MOD_NOREPEAT = 0x4000, VK_SPACE = 0x20, WM_HOTKEY = 0x0312;
            Registered = RegisterHotKey(IntPtr.Zero, 1, MOD_CONTROL | MOD_ALT | MOD_NOREPEAT, VK_SPACE);
            ready.Set();
            if (!Registered) return;
            while (GetMessage(out var msg, IntPtr.Zero, 0, 0) > 0)
            {
                if (msg.message == WM_HOTKEY) onPressed();
            }
        }) { IsBackground = true, Name = "ByteBar.Hotkey" };
        t.Start();
        ready.Wait(1000);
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
    private static extern int GetMessage(out MSG lpMsg, IntPtr hWnd, uint wMsgFilterMin, uint wMsgFilterMax);
#endif
}
