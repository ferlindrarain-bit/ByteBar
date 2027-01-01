using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using Avalonia.Threading;

namespace ByteBar.Services;

/// <summary>
/// Radio Bluetooth komputer lewat API Windows.Devices.Radios. Kalau komputer tidak punya Bluetooth,
/// atau Windows tidak mengizinkan, keadaannya dilaporkan apa adanya dan tombolnya tidak ditampilkan.
/// </summary>
public static class Bluetooth
{
    public enum State { Unknown, Missing, Denied, Off, On }

    public static State Current { get; private set; } = State.Unknown;
    public static event Action? Changed;
    public static bool Available => Current is State.On or State.Off;

    private static bool _started;
#if WINDOWS
    private static Windows.Devices.Radios.Radio? _radio;
#endif

    /// <summary>Baca keadaan radio sekali tanpa memasang pengamat (untuk uji di Windows).</summary>
    public static async Task<State> Probe()
    {
#if WINDOWS
        try
        {
            var access = await Windows.Devices.Radios.Radio.RequestAccessAsync();
            if (access != Windows.Devices.Radios.RadioAccessStatus.Allowed) return State.Denied;
            var radios = await Windows.Devices.Radios.Radio.GetRadiosAsync();
            var r = radios.FirstOrDefault(x => x.Kind == Windows.Devices.Radios.RadioKind.Bluetooth);
            return r == null ? State.Missing : Read(r);
        }
        catch { return State.Missing; }
#else
        await Task.Yield();
        return State.On;
#endif
    }

    public static void Start()
    {
        if (_started) return;
        _started = true;
        _ = InitAsync();
    }

    private static async Task InitAsync()
    {
#if WINDOWS
        try
        {
            var access = await Windows.Devices.Radios.Radio.RequestAccessAsync();
            if (access != Windows.Devices.Radios.RadioAccessStatus.Allowed) { Set(State.Denied); return; }
            var radios = await Windows.Devices.Radios.Radio.GetRadiosAsync();
            _radio = radios.FirstOrDefault(r => r.Kind == Windows.Devices.Radios.RadioKind.Bluetooth);
            if (_radio == null) { Set(State.Missing); return; }
            _radio.StateChanged += (r, _) => Set(Read(r));
            Set(Read(_radio));
        }
        catch (Exception e)
        {
            CrashLog.Write("Bluetooth", e);
            Set(State.Missing);
        }
#else
        await Task.Yield();
        // Di luar Windows (uji dan tangkapan layar) keadaannya contoh.
        Set(State.On);
#endif
    }

#if WINDOWS
    private static State Read(Windows.Devices.Radios.Radio r) => r.State switch
    {
        Windows.Devices.Radios.RadioState.On => State.On,
        Windows.Devices.Radios.RadioState.Off => State.Off,
        Windows.Devices.Radios.RadioState.Disabled => State.Off,
        _ => State.Unknown,
    };
#endif

    private static void Set(State s)
    {
        if (s == Current) return;
        Current = s;
        Dispatcher.UIThread.Post(() => Changed?.Invoke());
    }

    /// <summary>Nyalakan atau matikan Bluetooth. False kalau Windows menolak.</summary>
    public static async Task<bool> SetOn(bool on)
    {
#if WINDOWS
        if (_radio == null) return false;
        try
        {
            var r = await _radio.SetStateAsync(on ? Windows.Devices.Radios.RadioState.On : Windows.Devices.Radios.RadioState.Off);
            if (r != Windows.Devices.Radios.RadioAccessStatus.Allowed) return false;
            Set(Read(_radio));
            return true;
        }
        catch (Exception e) { CrashLog.Write("Bluetooth ganti", e); return false; }
#else
        await Task.Yield();
        Set(on ? State.On : State.Off);
        return true;
#endif
    }

    public static string Text => Current switch
    {
        State.On => L.T("Bluetooth menyala", "Bluetooth on"),
        State.Off => L.T("Bluetooth mati", "Bluetooth off"),
        State.Missing => L.T("Tidak ada Bluetooth", "No Bluetooth"),
        State.Denied => L.T("Bluetooth tidak diizinkan Windows", "Windows blocked Bluetooth access"),
        _ => L.T("Bluetooth belum terbaca", "Bluetooth not read yet"),
    };
}

/// <summary>
/// Pemakaian GPU dari penghitung kinerja Windows "GPU Engine", sama dengan sumber Pengelola Tugas:
/// pemakaian tiap jenis mesin dijumlahkan, lalu diambil jenis yang paling sibuk.
/// </summary>
public static class GpuMeter
{
    /// <summary>GPU bisa dibaca di komputer ini.</summary>
    public static bool Available { get; private set; } = true;
    private static DateTime _at;
    private static double _last = double.NaN;

    /// <summary>Persen pemakaian GPU, atau NaN kalau belum atau tidak bisa dibaca.</summary>
    public static double Read()
    {
        if (!Available) return double.NaN;
        if ((DateTime.UtcNow - _at).TotalMilliseconds < 900) return _last;
        _at = DateTime.UtcNow;
#if WINDOWS
        try { _last = ReadPdh(); }
        catch (Exception e) { CrashLog.Write("GPU", e); Available = false; _last = double.NaN; }
#else
        _demo++;
        _last = 14 + 10 * Math.Sin(_demo * 0.45);
#endif
        return _last;
    }

#if !WINDOWS
    private static int _demo;
#else
    private static IntPtr _query, _counter;
    private static bool _opened;

    private const uint PDH_FMT_DOUBLE = 0x00000200, PDH_MORE_DATA = 0x800007D2;

    [StructLayout(LayoutKind.Explicit)]
    private struct FmtValue { [FieldOffset(0)] public uint CStatus; [FieldOffset(8)] public double Double; }
    [StructLayout(LayoutKind.Sequential)]
    private struct FmtItem { public IntPtr Name; public FmtValue Value; }

    [DllImport("pdh.dll", CharSet = CharSet.Unicode)] private static extern uint PdhOpenQueryW(string? src, IntPtr user, out IntPtr query);
    [DllImport("pdh.dll", CharSet = CharSet.Unicode)] private static extern uint PdhAddEnglishCounterW(IntPtr query, string path, IntPtr user, out IntPtr counter);
    [DllImport("pdh.dll")] private static extern uint PdhCollectQueryData(IntPtr query);
    [DllImport("pdh.dll", CharSet = CharSet.Unicode)] private static extern uint PdhGetFormattedCounterArrayW(IntPtr counter, uint fmt, ref uint size, out uint count, IntPtr buffer);

    private static double ReadPdh()
    {
        if (!_opened)
        {
            _opened = true;
            if (PdhOpenQueryW(null, IntPtr.Zero, out _query) != 0 ||
                PdhAddEnglishCounterW(_query, @"\GPU Engine(*)\Utilization Percentage", IntPtr.Zero, out _counter) != 0)
            {
                Available = false;
                return double.NaN;
            }
            PdhCollectQueryData(_query);
            return double.NaN; // penghitung laju perlu dua bacaan
        }
        if (PdhCollectQueryData(_query) != 0) return double.NaN;
        uint size = 0;
        uint r = PdhGetFormattedCounterArrayW(_counter, PDH_FMT_DOUBLE, ref size, out uint count, IntPtr.Zero);
        if (r != PDH_MORE_DATA || size == 0) return 0; // tidak ada mesin yang aktif
        var buf = Marshal.AllocHGlobal((int)size);
        try
        {
            if (PdhGetFormattedCounterArrayW(_counter, PDH_FMT_DOUBLE, ref size, out count, buf) != 0) return double.NaN;
            var sums = new Dictionary<string, double>();
            int step = Marshal.SizeOf<FmtItem>();
            for (int i = 0; i < count; i++)
            {
                var it = Marshal.PtrToStructure<FmtItem>(buf + i * step);
                if (it.Value.CStatus > 1) continue;
                var name = Marshal.PtrToStringUni(it.Name) ?? "";
                // Nama: pid_1234_luid_0x..._phys_0_eng_3_engtype_3D. Kunci: kartu grafis + jenis mesin.
                int l = name.IndexOf("luid_", StringComparison.Ordinal), p = name.IndexOf("_phys", StringComparison.Ordinal), t = name.IndexOf("engtype_", StringComparison.Ordinal);
                string key = (l >= 0 && p > l ? name[l..p] : "") + (t >= 0 ? name[t..] : name);
                sums[key] = sums.TryGetValue(key, out var v) ? v + it.Value.Double : it.Value.Double;
            }
            return sums.Count == 0 ? 0 : Math.Clamp(sums.Values.Max(), 0, 100);
        }
        finally { Marshal.FreeHGlobal(buf); }
    }
#endif
}
