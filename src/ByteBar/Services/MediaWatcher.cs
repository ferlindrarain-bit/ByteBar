#if WINDOWS
using System;
using System.IO;
using System.Threading.Tasks;
using Avalonia.Media.Imaging;
using Windows.Media.Control;

namespace ByteBar.Services;

/// <summary>
/// Membaca lagu atau video yang sedang diputar lewat kontrol media Windows (yang juga dipakai
/// tombol media di keyboard), dan meneruskan tombol putar, jeda, maju, mundur.
/// </summary>
internal sealed class MediaWatcher : IDisposable
{
    private GlobalSystemMediaTransportControlsSessionManager? _mgr;
    private GlobalSystemMediaTransportControlsSession? _session;
    private readonly object _lock = new();
    private string _artKey = "";
    private Bitmap? _art;
    private bool _disposed;
    private int _version;

    public MediaInfo? Current { get; private set; }
    public event Action<MediaInfo?>? Changed;

    public async void Start()
    {
        try
        {
            _mgr = await GlobalSystemMediaTransportControlsSessionManager.RequestAsync();
            _mgr.CurrentSessionChanged += (_, _) => Attach();
            Attach();
        }
        catch (Exception ex) { CrashLog.Write("Kontrol media tidak tersedia", ex); }
    }

    private void Attach()
    {
        try
        {
            var s = _mgr?.GetCurrentSession();
            lock (_lock)
            {
                if (_session != null)
                {
                    _session.MediaPropertiesChanged -= OnProps;
                    _session.PlaybackInfoChanged -= OnPlayback;
                }
                _session = s;
                if (s != null)
                {
                    s.MediaPropertiesChanged += OnProps;
                    s.PlaybackInfoChanged += OnPlayback;
                }
            }
            _ = Refresh();
        }
        catch (Exception ex) { CrashLog.Write("Sesi media", ex); }
    }

    private void OnProps(GlobalSystemMediaTransportControlsSession s, MediaPropertiesChangedEventArgs e) => _ = Refresh();
    private void OnPlayback(GlobalSystemMediaTransportControlsSession s, PlaybackInfoChangedEventArgs e) => _ = Refresh();

    private async Task Refresh()
    {
        if (_disposed) return;
        // Kejadian media bisa datang beruntun dari beberapa utas. Hanya hasil pembacaan terakhir yang dipakai,
        // supaya lagu lama tidak muncul lagi setelah lagu baru.
        int ver = System.Threading.Interlocked.Increment(ref _version);
        GlobalSystemMediaTransportControlsSession? s;
        lock (_lock) s = _session;
        MediaInfo? info = null;
        try
        {
            if (s != null)
            {
                var props = await s.TryGetMediaPropertiesAsync();
                var pb = s.GetPlaybackInfo();
                string title = props?.Title ?? "";
                if (title.Length > 0)
                {
                    string artist = props!.Artist ?? props.AlbumArtist ?? "";
                    string key = s.SourceAppUserModelId + "|" + title + "|" + artist;
                    if (key != _artKey)
                    {
                        Bitmap? art = null;
                        if (props.Thumbnail != null)
                        {
                            try
                            {
                                using var ras = await props.Thumbnail.OpenReadAsync();
                                using var st = ras.AsStreamForRead();
                                using var ms = new MemoryStream();
                                await st.CopyToAsync(ms);
                                ms.Position = 0;
                                art = Bitmap.DecodeToWidth(ms, 128);
                            }
                            catch { art = null; }
                        }
                        if (ver != _version) return;
                        _artKey = key;
                        _art = art;
                    }
                    var c = pb?.Controls;
                    info = new MediaInfo(title, artist, s.SourceAppUserModelId ?? "",
                        pb?.PlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing,
                        _art, c?.IsPreviousEnabled ?? true, c?.IsNextEnabled ?? true);
                }
            }
        }
        catch (Exception ex) { CrashLog.Write("Membaca media", ex); }
        if (ver != _version || _disposed) return;
        if (Equals(info, Current)) return;
        Current = info;
        Changed?.Invoke(info);
    }

    public async void Send(MediaCmd cmd)
    {
        GlobalSystemMediaTransportControlsSession? s;
        lock (_lock) s = _session;
        if (s == null) return;
        try
        {
            _ = cmd switch
            {
                MediaCmd.Next => await s.TrySkipNextAsync(),
                MediaCmd.Prev => await s.TrySkipPreviousAsync(),
                _ => await s.TryTogglePlayPauseAsync(),
            };
        }
        catch (Exception ex) { CrashLog.Write("Tombol media", ex); }
    }

    public void Dispose()
    {
        _disposed = true;
        lock (_lock)
        {
            if (_session != null)
            {
                _session.MediaPropertiesChanged -= OnProps;
                _session.PlaybackInfoChanged -= OnPlayback;
                _session = null;
            }
        }
    }
}
#endif
