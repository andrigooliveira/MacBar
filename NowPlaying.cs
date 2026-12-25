using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Media.Imaging;
using Windows.Media.Control;

namespace MacBar;

public record Track(string Title, string Artist, bool Playing, string Source = "");

/// <summary>O que esta tocando em qualquer app (Spotify, Chrome...), pela mesma API do painel do Windows.</summary>
public sealed class NowPlaying
{
    GlobalSystemMediaTransportControlsSessionManager? _manager;
    GlobalSystemMediaTransportControlsSession? _heard;

    /// <summary>Trocou a musica, o player ou o pausar. Chega fora da thread da tela.</summary>
    public event Action? Changed;

    async Task<GlobalSystemMediaTransportControlsSession?> Session()
    {
        if (_manager is null)
        {
            var manager = await GlobalSystemMediaTransportControlsSessionManager.RequestAsync();
            if (_manager is null)
            {
                _manager = manager;
                manager.CurrentSessionChanged += (_, _) => Listen();
                Listen();
            }
        }
        return _manager.GetCurrentSession();
    }

    void Listen()
    {
        try
        {
            if (_heard is { } old)
            {
                old.MediaPropertiesChanged -= OnMedia;
                old.PlaybackInfoChanged -= OnPlayback;
            }
        }
        catch (COMException) { } // o player antigo ja fechou
        _heard = null;
        try
        {
            if (_manager!.GetCurrentSession() is { } s)
            {
                s.MediaPropertiesChanged += OnMedia;
                s.PlaybackInfoChanged += OnPlayback;
                _heard = s;
            }
        }
        catch (COMException) { }
        Changed?.Invoke();
    }

    void OnMedia(GlobalSystemMediaTransportControlsSession s, MediaPropertiesChangedEventArgs e) => Changed?.Invoke();
    void OnPlayback(GlobalSystemMediaTransportControlsSession s, PlaybackInfoChangedEventArgs e) => Changed?.Invoke();

    public async Task<Track?> Get()
    {
        try
        {
            if (await Session() is not { } s) return null;
            var p = await s.TryGetMediaPropertiesAsync();
            if (p is null || string.IsNullOrWhiteSpace(p.Title)) return null;
            var playing = s.GetPlaybackInfo().PlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing;
            return new(p.Title, p.Artist ?? "", playing, s.SourceAppUserModelId ?? "");
        }
        catch (COMException) { return null; } // o app fechou no meio da consulta
    }

    public async Task<BitmapSource?> Cover()
    {
        try
        {
            if (await Session() is not { } s || (await s.TryGetMediaPropertiesAsync())?.Thumbnail is not { } thumb) return null;
            using var stream = (await thumb.OpenReadAsync()).AsStreamForRead();
            var memory = new MemoryStream();
            await stream.CopyToAsync(memory);
            memory.Position = 0;
            var img = new BitmapImage();
            img.BeginInit();
            img.CacheOption = BitmapCacheOption.OnLoad;
            img.StreamSource = memory;
            img.EndInit();
            img.Freeze();
            return img;
        }
        catch (Exception e) when (e is COMException or NotSupportedException or IOException) { return null; }
    }

    /// <summary>Em segundos. null quando o player nao informa a duracao.</summary>
    public async Task<(double Position, double Length, bool CanSeek)?> Time()
    {
        try
        {
            if (await Session() is not { } s || s.GetTimelineProperties() is not { } t || s.GetPlaybackInfo() is not { } info) return null;
            var length = (t.EndTime - t.StartTime).TotalSeconds;
            if (length < 1) return null;
            var position = (t.Position - t.StartTime).TotalSeconds;
            // O player so conta onde esta de vez em quando: o resto e o tempo que passou.
            var since = (DateTimeOffset.Now - t.LastUpdatedTime).TotalSeconds;
            if (info.PlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing && since > 0 && since < 86400) position += since * (info.PlaybackRate ?? 1);
            return (Math.Clamp(position, 0, length), length, info.Controls.IsPlaybackPositionEnabled);
        }
        catch (COMException) { return null; }
    }

    public Task Seek(double seconds) => Do(s => s.TryChangePlaybackPositionAsync((s.GetTimelineProperties().StartTime + TimeSpan.FromSeconds(seconds)).Ticks).AsTask());

    public Task PlayPause() => Do(s => s.TryTogglePlayPauseAsync().AsTask());
    public Task Next() => Do(s => s.TrySkipNextAsync().AsTask());
    public Task Previous() => Do(s => s.TrySkipPreviousAsync().AsTask());

    async Task Do(Func<GlobalSystemMediaTransportControlsSession, Task<bool>> action)
    {
        try { if (await Session() is { } s) await action(s); }
        catch (COMException) { }
    }
}
