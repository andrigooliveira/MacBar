using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Media.Imaging;
using Windows.Media.Control;

namespace MacBar;

public record Track(string Title, string Artist, bool Playing);

/// <summary>O que esta tocando em qualquer app (Spotify, Chrome...), pela mesma API do painel do Windows.</summary>
public sealed class NowPlaying
{
    GlobalSystemMediaTransportControlsSessionManager? _manager;

    async Task<GlobalSystemMediaTransportControlsSession?> Session()
    {
        _manager ??= await GlobalSystemMediaTransportControlsSessionManager.RequestAsync();
        return _manager.GetCurrentSession();
    }

    public async Task<Track?> Get()
    {
        try
        {
            if (await Session() is not { } s) return null;
            var p = await s.TryGetMediaPropertiesAsync();
            if (p is null || string.IsNullOrWhiteSpace(p.Title)) return null;
            var playing = s.GetPlaybackInfo().PlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing;
            return new(p.Title, p.Artist ?? "", playing);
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

    public Task PlayPause() => Do(s => s.TryTogglePlayPauseAsync().AsTask());
    public Task Next() => Do(s => s.TrySkipNextAsync().AsTask());
    public Task Previous() => Do(s => s.TrySkipPreviousAsync().AsTask());

    async Task Do(Func<GlobalSystemMediaTransportControlsSession, Task<bool>> action)
    {
        try { if (await Session() is { } s) await action(s); }
        catch (COMException) { }
    }
}
