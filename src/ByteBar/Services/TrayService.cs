#if WINDOWS
using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Threading;

namespace ByteBar.Services;

/// <summary>
/// Menerima ikon area notifikasi (tray) dari aplikasi lain.
///
/// Aplikasi menaruh ikon tray dengan Shell_NotifyIcon, yang mengirim WM_COPYDATA ke jendela pertama
/// bernama kelas "Shell_TrayWnd". Byte Bar membuat jendela tersembunyi dengan nama kelas itu dan
/// menjaganya di urutan teratas, mencatat ikonnya, lalu meneruskan setiap pesan ke taskbar Windows
/// yang asli. Jadi Windows tetap tahu semua ikon, dan saat Byte Bar ditutup tidak ada yang hilang.
/// </summary>
internal sealed class TrayService : IDisposable
{
    public event Action? Changed;
    private readonly List<TrayIcon> _icons = new();
    public IReadOnlyList<TrayIcon> Icons => _icons;
    public bool Running => _hwnd != IntPtr.Zero;

    private IntPtr _hwnd, _notify;
    private readonly WndProc _proc;
    private DispatcherTimer? _timer;
    private static readonly uint TaskbarCreated = RegisterWindowMessage("TaskbarCreated");
    private DateTime _broadcastAt = DateTime.MinValue;
    private bool _changePosted;
    private IntPtr _explorer;

    public TrayService() { _proc = Proc; }

    public bool Start()
    {
        try
        {
            var inst = GetModuleHandle(null);
            foreach (var cls in new[] { "Shell_TrayWnd", "TrayNotifyWnd" })
            {
                var wc = new WNDCLASSEX
                {
                    cbSize = (uint)Marshal.SizeOf<WNDCLASSEX>(),
                    lpfnWndProc = Marshal.GetFunctionPointerForDelegate(_proc),
                    hInstance = inst,
                    lpszClassName = cls,
                };
                if (RegisterClassEx(ref wc) == 0 && Marshal.GetLastWin32Error() != 1410) return false; // 1410 = kelas sudah ada
            }
            _hwnd = CreateWindowEx(WS_EX_TOOLWINDOW | WS_EX_TOPMOST, "Shell_TrayWnd", "", WS_POPUP | WS_CLIPCHILDREN | WS_CLIPSIBLINGS,
                0, 0, 0, 0, IntPtr.Zero, IntPtr.Zero, inst, IntPtr.Zero);
            if (_hwnd == IntPtr.Zero) return false;
            // Beberapa aplikasi mencari jendela anak ini untuk tahu letak area notifikasi.
            _notify = CreateWindowEx(0, "TrayNotifyWnd", "", WS_CHILD, 0, 0, 0, 0, _hwnd, IntPtr.Zero, inst, IntPtr.Zero);
            ChangeWindowMessageFilterEx(_hwnd, WM_COPYDATA, 1, IntPtr.Zero);
            ChangeWindowMessageFilterEx(_hwnd, TaskbarCreated, 1, IntPtr.Zero);
            Raise();
            _timer = new DispatcherTimer(TimeSpan.FromSeconds(2), DispatcherPriority.Background, (_, _) => Tick());
            _timer.Start();
            // Minta semua aplikasi mendaftarkan ulang ikonnya, supaya yang sudah ada sejak tadi ikut tercatat.
            DispatcherTimer.RunOnce(Broadcast, TimeSpan.FromMilliseconds(400));
            return true;
        }
        catch (Exception ex)
        {
            CrashLog.Write("Tray", ex);
            Stop();
            return false;
        }
    }

    /// <summary>Taruh jendela tray di letak bar, supaya aplikasi yang menanyakan letak taskbar memakai bar ini.</summary>
    public void SetRect(PixelRect r)
    {
        if (_hwnd == IntPtr.Zero) return;
        SetWindowPos(_hwnd, Native.HWND_TOPMOST, r.X, r.Y, r.Width, r.Height, Native.SWP_NOACTIVATE);
        if (_notify != IntPtr.Zero) SetWindowPos(_notify, IntPtr.Zero, 0, 0, r.Width, r.Height, Native.SWP_NOACTIVATE | Native.SWP_NOZORDER);
    }

    private void Raise()
    {
        if (_hwnd != IntPtr.Zero)
            SetWindowPos(_hwnd, Native.HWND_TOPMOST, 0, 0, 0, 0, Native.SWP_NOMOVE | Native.SWP_NOSIZE | Native.SWP_NOACTIVATE);
    }

    private void Broadcast()
    {
        if (_hwnd == IntPtr.Zero) return;
        Raise();
        _broadcastAt = DateTime.UtcNow;
        SendNotifyMessage(new IntPtr(0xFFFF), TaskbarCreated, IntPtr.Zero, IntPtr.Zero);
    }

    private void Tick()
    {
        Raise();
        // Buang ikon yang aplikasinya sudah tertutup tanpa pamit.
        if (_icons.RemoveAll(i => !IsWindow(i.Hwnd)) > 0) Notify();
    }

    /// <summary>Taskbar Windows yang asli (bukan jendela Byte Bar sendiri).</summary>
    private IntPtr Explorer()
    {
        if (_explorer != IntPtr.Zero && IsWindow(_explorer)) return _explorer;
        _explorer = Native.ExplorerTray();
        return _explorer;
    }

    private IntPtr Proc(IntPtr hwnd, uint msg, IntPtr w, IntPtr l)
    {
        if (hwnd != _hwnd || _hwnd == IntPtr.Zero) return DefWindowProc(hwnd, msg, w, l);
        try
        {
            if (msg == WM_COPYDATA)
            {
                var cds = Marshal.PtrToStructure<COPYDATASTRUCT>(l);
                if (cds.dwData == (IntPtr)1 && cds.lpData != IntPtr.Zero) Record(cds.lpData, cds.cbData);
                return Forward(msg, w, l);
            }
            if (msg == TaskbarCreated)
            {
                // Explorer dimulai ulang: taskbar baru ada di atas jendela ini. Naik lagi, lalu minta ikon didaftarkan ulang.
                if ((DateTime.UtcNow - _broadcastAt).TotalSeconds > 10)
                {
                    _explorer = IntPtr.Zero;
                    _icons.Clear();
                    Notify();
                    DispatcherTimer.RunOnce(Broadcast, TimeSpan.FromMilliseconds(1500));
                }
                return IntPtr.Zero;
            }
            // Pesan lain yang dikirim aplikasi ke taskbar (misalnya perintah "tampilkan desktop") diteruskan apa adanya.
            if (msg == WM_COMMAND || (msg >= WM_USER && msg < 0xC000)) return Forward(msg, w, l);
        }
        catch (Exception ex) { CrashLog.Write("Tray: pesan", ex); }
        return DefWindowProc(hwnd, msg, w, l);
    }

    private IntPtr Forward(uint msg, IntPtr w, IntPtr l)
    {
        var ex = Explorer();
        if (ex == IntPtr.Zero) return msg == WM_COPYDATA ? new IntPtr(1) : IntPtr.Zero;
        SendMessageTimeout(ex, msg, w, l, SMTO_ABORTIFHUNG, 4000, out var res);
        return res;
    }

    // ---------- Isi pesan Shell_NotifyIcon ----------
    // SHELLTRAYDATA: int tanda, uint perintah, lalu NOTIFYICONDATAW versi 32-bit (pegangan selalu 4 byte).
    private const int OffNid = 8;
    private const int NidHwnd = 4, NidId = 8, NidFlags = 12, NidCallback = 16, NidIcon = 20, NidTip = 24,
        NidState = 280, NidStateMask = 284, NidVersion = 800, NidGuid = 936;
    private const uint NIM_ADD = 0, NIM_MODIFY = 1, NIM_DELETE = 2, NIM_SETVERSION = 4;
    private const uint NIF_MESSAGE = 1, NIF_ICON = 2, NIF_TIP = 4, NIF_STATE = 8, NIF_GUID = 0x20;
    private const uint NIS_HIDDEN = 1;

    private void Record(IntPtr p, int size)
    {
        if (size < OffNid + NidTip) return;
        uint cmd = (uint)Marshal.ReadInt32(p, 4);
        var nid = p + OffNid;
        int avail = size - OffNid;
        var hwnd = new IntPtr((uint)Marshal.ReadInt32(nid, NidHwnd));
        uint id = (uint)Marshal.ReadInt32(nid, NidId);
        uint flags = (uint)Marshal.ReadInt32(nid, NidFlags);
        var guid = Guid.Empty;
        if ((flags & NIF_GUID) != 0 && avail >= NidGuid + 16)
        {
            var gb = new byte[16];
            Marshal.Copy(nid + NidGuid, gb, 0, 16);
            guid = new Guid(gb);
        }
        TrayIcon? Find() => guid != Guid.Empty
            ? _icons.FirstOrDefault(i => i.Guid == guid)
            : _icons.FirstOrDefault(i => i.Hwnd == hwnd && i.Id == id);

        var icon = Find();
        switch (cmd)
        {
            case NIM_ADD:
            case NIM_MODIFY:
                if (icon == null)
                {
                    // Aplikasi yang sudah terdaftar sebelum Byte Bar jalan kadang hanya mengirim "ubah".
                    // Ikon seperti itu tetap dicatat, asal pesannya membawa gambar.
                    if (cmd == NIM_MODIFY && (flags & NIF_ICON) == 0) return;
                    if (!IsWindow(hwnd)) return;
                    Native.GetWindowThreadProcessId(hwnd, out uint pid);
                    icon = new TrayIcon
                    {
                        Key = guid != Guid.Empty ? "g:" + guid : $"h:{hwnd.ToInt64():X}:{id}",
                        Hwnd = hwnd, Id = id, Guid = guid, Pid = pid, Exe = Native.ProcessPath(pid),
                    };
                    _icons.Add(icon);
                }
                else if (guid != Guid.Empty) { icon.Hwnd = hwnd; icon.Id = id; }
                if ((flags & NIF_MESSAGE) != 0) icon.Callback = (uint)Marshal.ReadInt32(nid, NidCallback);
                if ((flags & NIF_ICON) != 0)
                {
                    var hIcon = new IntPtr((uint)Marshal.ReadInt32(nid, NidIcon));
                    icon.Icon = hIcon == IntPtr.Zero ? null : IconFromHandle(hIcon, 32) ?? icon.Icon;
                }
                if ((flags & NIF_TIP) != 0) icon.Tip = (Marshal.PtrToStringUni(nid + NidTip, 128) ?? "").Split('\0')[0];
                if ((flags & NIF_STATE) != 0 && avail >= NidStateMask + 4)
                {
                    uint st = (uint)Marshal.ReadInt32(nid, NidState), mask = (uint)Marshal.ReadInt32(nid, NidStateMask);
                    if ((mask & NIS_HIDDEN) != 0) icon.Hidden = (st & NIS_HIDDEN) != 0;
                }
                Notify();
                break;
            case NIM_DELETE:
                if (icon != null) { _icons.Remove(icon); Notify(); }
                break;
            case NIM_SETVERSION:
                if (icon != null && avail >= NidVersion + 4) icon.Version = (uint)Marshal.ReadInt32(nid, NidVersion);
                break;
        }
    }

    private void Notify()
    {
        if (_changePosted) return;
        _changePosted = true;
        // Ditunda sedikit: aplikasi sering mengirim tambah, ubah ikon, dan ubah teks beruntun.
        DispatcherTimer.RunOnce(() => { _changePosted = false; Changed?.Invoke(); }, TimeSpan.FromMilliseconds(30));
    }

    // ---------- Meneruskan klik ke aplikasi ----------
    private const uint WM_MOUSEMOVE = 0x200, WM_LBUTTONDOWN = 0x201, WM_LBUTTONUP = 0x202, WM_LBUTTONDBLCLK = 0x203,
        WM_RBUTTONDOWN = 0x204, WM_RBUTTONUP = 0x205, WM_MBUTTONDOWN = 0x207, WM_MBUTTONUP = 0x208, WM_CONTEXTMENU = 0x7B,
        NIN_SELECT = 0x400;

    public void Input(TrayIcon t, TrayMouse kind, PixelPoint at)
    {
        if (!IsWindow(t.Hwnd) || t.Callback == 0) return;
        if (kind != TrayMouse.Hover) AllowSetForegroundWindow(t.Pid);
        void Send(uint m)
        {
            if (t.Version >= 4)
                PostMessage(t.Hwnd, t.Callback, new IntPtr((at.X & 0xFFFF) | ((at.Y & 0xFFFF) << 16)), new IntPtr((int)((m & 0xFFFF) | ((t.Id & 0xFFFF) << 16))));
            else
                PostMessage(t.Hwnd, t.Callback, new IntPtr(t.Id), new IntPtr(m));
        }
        switch (kind)
        {
            case TrayMouse.Hover: Send(WM_MOUSEMOVE); break;
            case TrayMouse.Left:
                Send(WM_LBUTTONDOWN); Send(WM_LBUTTONUP);
                if (t.Version >= 4) Send(NIN_SELECT);
                break;
            case TrayMouse.Double:
                Send(WM_LBUTTONDBLCLK); Send(WM_LBUTTONUP);
                break;
            case TrayMouse.Right:
                Send(WM_RBUTTONDOWN); Send(WM_RBUTTONUP);
                if (t.Version >= 4) Send(WM_CONTEXTMENU);
                break;
            case TrayMouse.Middle:
                Send(WM_MBUTTONDOWN); Send(WM_MBUTTONUP);
                break;
        }
    }

    // ---------- Ikon dari HICON ----------
    /// <summary>
    /// Gambar ikon dua kali, di atas hitam dan di atas putih. Selisihnya memberi transparansi yang benar,
    /// baik untuk ikon modern (dengan alfa) maupun ikon lama (dengan topeng).
    /// </summary>
    public static Bitmap? IconFromHandle(IntPtr hIcon, int px)
    {
        var black = Render(hIcon, px, 0x000000);
        var white = Render(hIcon, px, 0xFFFFFF);
        if (black == null || white == null) return null;
        var outp = new byte[px * px * 4];
        bool any = false;
        for (int i = 0; i < outp.Length; i += 4)
        {
            int a = 255 - Math.Clamp(white[i + 1] - black[i + 1], 0, 255);
            outp[i] = black[i]; outp[i + 1] = black[i + 1]; outp[i + 2] = black[i + 2];
            outp[i + 3] = (byte)a;
            if (a > 0) any = true;
        }
        if (!any) return null;
        var wb = new WriteableBitmap(new PixelSize(px, px), new Vector(96, 96), PixelFormat.Bgra8888, AlphaFormat.Premul);
        using (var fb = wb.Lock())
            for (int y = 0; y < px; y++)
                Marshal.Copy(outp, y * px * 4, fb.Address + y * fb.RowBytes, px * 4);
        return wb;
    }

    private static byte[]? Render(IntPtr hIcon, int px, int bg)
    {
        var bi = new BITMAPINFOHEADER { biSize = Marshal.SizeOf<BITMAPINFOHEADER>(), biWidth = px, biHeight = -px, biPlanes = 1, biBitCount = 32 };
        var screen = GetDC(IntPtr.Zero);
        var dc = CreateCompatibleDC(screen);
        ReleaseDC(IntPtr.Zero, screen);
        var bmp = CreateDIBSection(dc, ref bi, 0, out var bits, IntPtr.Zero, 0);
        if (bmp == IntPtr.Zero) { DeleteDC(dc); return null; }
        var old = SelectObject(dc, bmp);
        try
        {
            var buf = new byte[px * px * 4];
            for (int i = 0; i < buf.Length; i += 4)
            {
                buf[i] = (byte)(bg & 0xFF); buf[i + 1] = (byte)((bg >> 8) & 0xFF); buf[i + 2] = (byte)((bg >> 16) & 0xFF); buf[i + 3] = 0;
            }
            Marshal.Copy(buf, 0, bits, buf.Length);
            if (!DrawIconEx(dc, 0, 0, hIcon, px, px, 0, IntPtr.Zero, 3)) return null; // 3 = DI_NORMAL
            GdiFlush();
            Marshal.Copy(bits, buf, 0, buf.Length);
            return buf;
        }
        finally
        {
            SelectObject(dc, old);
            Native.DeleteObject(bmp);
            DeleteDC(dc);
        }
    }

    public void Stop()
    {
        _timer?.Stop();
        if (_hwnd != IntPtr.Zero) DestroyWindow(_hwnd);
        _hwnd = _notify = IntPtr.Zero;
        _icons.Clear();
    }

    public void Dispose() => Stop();

    // ---------- Win32 ----------
    private delegate IntPtr WndProc(IntPtr hwnd, uint msg, IntPtr w, IntPtr l);
    private const uint WM_COPYDATA = 0x004A, WM_COMMAND = 0x0111, WM_USER = 0x0400, SMTO_ABORTIFHUNG = 2;
    private const uint WS_POPUP = 0x80000000, WS_CHILD = 0x40000000, WS_CLIPCHILDREN = 0x02000000, WS_CLIPSIBLINGS = 0x04000000;
    private const uint WS_EX_TOOLWINDOW = 0x80, WS_EX_TOPMOST = 0x8;

    [StructLayout(LayoutKind.Sequential)]
    private struct COPYDATASTRUCT { public IntPtr dwData; public int cbData; public IntPtr lpData; }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct WNDCLASSEX
    {
        public uint cbSize, style;
        public IntPtr lpfnWndProc;
        public int cbClsExtra, cbWndExtra;
        public IntPtr hInstance, hIcon, hCursor, hbrBackground;
        public string? lpszMenuName, lpszClassName;
        public IntPtr hIconSm;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct BITMAPINFOHEADER
    {
        public int biSize, biWidth, biHeight;
        public ushort biPlanes, biBitCount;
        public int biCompression, biSizeImage, biXPelsPerMeter, biYPelsPerMeter, biClrUsed, biClrImportant;
    }

    [DllImport("user32.dll", SetLastError = true, CharSet = CharSet.Unicode)] private static extern ushort RegisterClassEx(ref WNDCLASSEX wc);
    [DllImport("user32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern IntPtr CreateWindowEx(uint ex, string cls, string name, uint style, int x, int y, int w, int h, IntPtr parent, IntPtr menu, IntPtr inst, IntPtr param);
    [DllImport("user32.dll")] private static extern bool DestroyWindow(IntPtr h);
    [DllImport("user32.dll")] private static extern IntPtr DefWindowProc(IntPtr h, uint msg, IntPtr w, IntPtr l);
    [DllImport("user32.dll")] private static extern bool IsWindow(IntPtr h);
    [DllImport("user32.dll")] private static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int cx, int cy, uint flags);
    [DllImport("user32.dll")] private static extern bool PostMessage(IntPtr h, uint msg, IntPtr w, IntPtr l);
    [DllImport("user32.dll")] private static extern bool SendNotifyMessage(IntPtr h, uint msg, IntPtr w, IntPtr l);
    [DllImport("user32.dll")] private static extern IntPtr SendMessageTimeout(IntPtr h, uint msg, IntPtr w, IntPtr l, uint flags, uint timeout, out IntPtr result);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern uint RegisterWindowMessage(string s);
    [DllImport("user32.dll")] private static extern bool ChangeWindowMessageFilterEx(IntPtr h, uint msg, uint action, IntPtr info);
    [DllImport("user32.dll")] private static extern bool AllowSetForegroundWindow(uint pid);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] private static extern IntPtr GetModuleHandle(string? name);
    [DllImport("user32.dll")] private static extern IntPtr GetDC(IntPtr h);
    [DllImport("user32.dll")] private static extern int ReleaseDC(IntPtr h, IntPtr dc);
    [DllImport("gdi32.dll")] private static extern IntPtr CreateCompatibleDC(IntPtr dc);
    [DllImport("gdi32.dll")] private static extern bool DeleteDC(IntPtr dc);
    [DllImport("gdi32.dll")] private static extern IntPtr SelectObject(IntPtr dc, IntPtr o);
    [DllImport("gdi32.dll")] private static extern bool GdiFlush();
    [DllImport("gdi32.dll")] private static extern IntPtr CreateDIBSection(IntPtr dc, ref BITMAPINFOHEADER bi, uint usage, out IntPtr bits, IntPtr section, uint offset);
    [DllImport("user32.dll")] private static extern bool DrawIconEx(IntPtr dc, int x, int y, IntPtr icon, int cx, int cy, uint step, IntPtr brush, uint flags);
}
#endif
