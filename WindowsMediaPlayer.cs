using System.Security.Cryptography;
using System.Text;
using MacroDeck.Sdk.MusicPlayer;
using Windows.Media;
using Windows.Media.Control;
using Windows.Storage.Streams;
using Session = Windows.Media.Control.GlobalSystemMediaTransportControlsSession;
using Status = Windows.Media.Control.GlobalSystemMediaTransportControlsSessionPlaybackStatus;

namespace WindowsMedia;

/// <summary>
/// Reads Windows media sessions. The widget shows the first non-Spotify session (Spotify has its own
/// instance); the controls act on the session the user last used, so a tap pauses what they hear.
/// </summary>
public sealed class WindowsMediaPlayer : IMusicPlayer
{
	private GlobalSystemMediaTransportControlsSessionManager? _manager;
	private string? _artworkId;
	private MusicPlayerArtwork? _artwork;

	private async Task<GlobalSystemMediaTransportControlsSessionManager> ManagerAsync() =>
		_manager ??= await GlobalSystemMediaTransportControlsSessionManager.RequestAsync();

	private static bool IsSpotify(Session s) => s.SourceAppUserModelId.Contains("Spotify", StringComparison.OrdinalIgnoreCase);

	private static bool IsPlaying(Session s) => s.GetPlaybackInfo().PlaybackStatus == Status.Playing;

	private async Task<Session?> DisplaySessionAsync()
	{
		var manager = await ManagerAsync();
		var sessions = manager.GetSessions().Where(s => !IsSpotify(s)).ToList();
		var current = manager.GetCurrentSession();
		return sessions.FirstOrDefault(s => IsPlaying(s) && s.SourceAppUserModelId == current?.SourceAppUserModelId)
			?? sessions.FirstOrDefault(IsPlaying)
			?? sessions.FirstOrDefault(s => s.SourceAppUserModelId == current?.SourceAppUserModelId)
			?? sessions.FirstOrDefault();
	}

	private async Task<Session?> ControlSessionAsync()
	{
		var manager = await ManagerAsync();
		var sessions = manager.GetSessions();
		var current = manager.GetCurrentSession();
		return current is not null && IsPlaying(current) ? current
			: sessions.FirstOrDefault(IsPlaying) ?? current ?? sessions.FirstOrDefault();
	}

	private static string SourceName(string id) =>
		id.Contains("Edge", StringComparison.OrdinalIgnoreCase) ? "Edge"
		: id.Contains("Chrome", StringComparison.OrdinalIgnoreCase) ? "Chrome"
		: id.Contains("Firefox", StringComparison.OrdinalIgnoreCase) ? "Firefox"
		: id.Contains("Spotify", StringComparison.OrdinalIgnoreCase) ? "Spotify"
		: id.Split('!')[0].Replace(".exe", "", StringComparison.OrdinalIgnoreCase);

	public async Task<MusicPlayerState> GetStateAsync(CancellationToken cancellationToken)
	{
		var session = await DisplaySessionAsync();
		if (session is null)
		{
			return new MusicPlayerState { IsConnected = true, PlaybackState = PlaybackState.Stopped, StatusMessage = "Nenhuma mídia" };
		}

		var props = await session.TryGetMediaPropertiesAsync();
		var info = session.GetPlaybackInfo();
		var timeline = session.GetTimelineProperties();
		var playing = info.PlaybackStatus == Status.Playing;

		var duration = timeline.EndTime - timeline.StartTime;
		var position = timeline.Position;
		if (playing)
		{
			position += DateTimeOffset.UtcNow - timeline.LastUpdatedTime;
		}
		if (duration > TimeSpan.Zero && position > duration)
		{
			position = duration;
		}

		var artworkId = Convert.ToHexString(SHA1.HashData(Encoding.UTF8.GetBytes(
			$"{session.SourceAppUserModelId}|{props.Title}|{props.Artist}|{props.AlbumTitle}")))[..16];

		return new MusicPlayerState
		{
			IsConnected = true,
			PlaybackState = playing ? PlaybackState.Playing : info.PlaybackStatus == Status.Paused ? PlaybackState.Paused : PlaybackState.Stopped,
			TrackName = props.Title,
			Artists = string.IsNullOrWhiteSpace(props.Artist) ? [] : [props.Artist],
			AlbumName = string.IsNullOrWhiteSpace(props.AlbumTitle) ? null : props.AlbumTitle,
			ArtworkId = props.Thumbnail is null ? null : artworkId,
			Position = position < TimeSpan.Zero ? TimeSpan.Zero : position,
			Duration = duration > TimeSpan.Zero ? duration : null,
			DeviceName = SourceName(session.SourceAppUserModelId),
			DeviceType = "Computer",
		};
	}

	public async Task<MusicPlayerArtwork?> GetArtworkAsync(string artworkId, CancellationToken cancellationToken)
	{
		if (artworkId == _artworkId)
		{
			return _artwork;
		}

		var session = await DisplaySessionAsync();
		var thumbnail = session is null ? null : (await session.TryGetMediaPropertiesAsync()).Thumbnail;
		if (thumbnail is null)
		{
			return null;
		}

		using var stream = await thumbnail.OpenReadAsync();
		var bytes = new byte[stream.Size];
		using var reader = new DataReader(stream);
		await reader.LoadAsync((uint)stream.Size);
		reader.ReadBytes(bytes);

		var mime = !string.IsNullOrEmpty(stream.ContentType) ? stream.ContentType
			: bytes.Length > 1 && bytes[0] == 0x89 && bytes[1] == 0x50 ? "image/png" : "image/jpeg";
		_artworkId = artworkId;
		_artwork = new MusicPlayerArtwork(bytes, mime);
		return _artwork;
	}

	private async Task WithControlSessionAsync(Func<Session, Windows.Foundation.IAsyncOperation<bool>> command)
	{
		var session = await ControlSessionAsync();
		if (session is not null)
		{
			await command(session);
		}
	}

	public Task PlayAsync(CancellationToken cancellationToken) => WithControlSessionAsync(s => s.TryPlayAsync());

	public Task PauseAsync(CancellationToken cancellationToken) => WithControlSessionAsync(s => s.TryPauseAsync());

	public Task TogglePlayPauseAsync(CancellationToken cancellationToken) => WithControlSessionAsync(s => s.TryTogglePlayPauseAsync());

	public Task NextAsync(CancellationToken cancellationToken) => WithControlSessionAsync(s => s.TrySkipNextAsync());

	public Task PreviousAsync(CancellationToken cancellationToken) => WithControlSessionAsync(s => s.TrySkipPreviousAsync());

	public Task SeekAsync(TimeSpan position, CancellationToken cancellationToken) =>
		WithControlSessionAsync(s => s.TryChangePlaybackPositionAsync(position.Ticks));

	// Windows media sessions expose no volume; the system volume actions cover that.
	public Task SetVolumeAsync(int volumePercent, CancellationToken cancellationToken) => Task.CompletedTask;

	public Task SetShuffleAsync(bool enabled, CancellationToken cancellationToken) =>
		WithControlSessionAsync(s => s.TryChangeShuffleActiveAsync(enabled));

	public Task SetRepeatModeAsync(RepeatMode mode, CancellationToken cancellationToken) =>
		WithControlSessionAsync(s => s.TryChangeAutoRepeatModeAsync(mode switch
		{
			RepeatMode.Track => MediaPlaybackAutoRepeatMode.Track,
			RepeatMode.Context => MediaPlaybackAutoRepeatMode.List,
			_ => MediaPlaybackAutoRepeatMode.None,
		}));
}
