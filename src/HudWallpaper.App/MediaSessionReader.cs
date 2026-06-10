using System;
using System.Threading.Tasks;
using Windows.Media.Control;
using Windows.Storage.Streams;

namespace HudWallpaper.App;

internal sealed record MediaInfo(string Title, string Artist, string PlaybackState, string? AlbumArtDataUrl);

internal sealed class MediaSessionReader
{
    private GlobalSystemMediaTransportControlsSessionManager? _manager;
    private DateTimeOffset _lastErrorLog = DateTimeOffset.MinValue;

    public async Task<MediaInfo> ReadAsync(bool includeAlbumArt)
    {
        try
        {
            _manager ??= await GlobalSystemMediaTransportControlsSessionManager.RequestAsync();
            var session = _manager.GetCurrentSession();
            if (session is null)
            {
                return new MediaInfo("NO MEDIA SESSION", "UNKNOWN ARTIST", "IDLE", null);
            }

            var properties = await session.TryGetMediaPropertiesAsync();
            var playback = session.GetPlaybackInfo().PlaybackStatus.ToString();
            var albumArt = includeAlbumArt ? await ReadThumbnailAsync(properties.Thumbnail) : null;
            return new MediaInfo(
                string.IsNullOrWhiteSpace(properties.Title) ? "UNTITLED TRACK" : properties.Title,
                string.IsNullOrWhiteSpace(properties.Artist) ? "UNKNOWN ARTIST" : properties.Artist,
                playback,
                albumArt);
        }
        catch (Exception ex)
        {
            LogError(ex);
            _manager = null;
            return new MediaInfo("MEDIA ACCESS UNAVAILABLE", "UNKNOWN ARTIST", "OFFLINE", null);
        }
    }

    private void LogError(Exception ex)
    {
        var now = DateTimeOffset.UtcNow;
        if (now - _lastErrorLog < TimeSpan.FromMinutes(1))
        {
            return;
        }

        _lastErrorLog = now;
        AppLog.Error("Media session read failed", ex);
    }

    private static async Task<string?> ReadThumbnailAsync(IRandomAccessStreamReference? thumbnail)
    {
        if (thumbnail is null)
        {
            return null;
        }

        try
        {
            using var stream = await thumbnail.OpenReadAsync();
            if (stream.Size == 0 || stream.Size > 8 * 1024 * 1024)
            {
                return null;
            }

            var buffer = new byte[stream.Size];
            using var reader = new DataReader(stream);
            await reader.LoadAsync((uint)stream.Size);
            reader.ReadBytes(buffer);
            return $"data:image/jpeg;base64,{Convert.ToBase64String(buffer)}";
        }
        catch
        {
            return null;
        }
    }
}
