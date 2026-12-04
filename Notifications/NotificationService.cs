using System.Security.Cryptography;
using System.Text.Json;
using MacroDeck.Ui.Model.Resources;
using MacroDeck.Ui.Runtime;
using MacroDeck.Sdk.Ui;
using Serilog;

namespace WindowsMedia.Notifications;

/// <summary>One line of the notifications tile.</summary>
public sealed record NotificationItem(string Key, string Time, string App, string Title, string Body, UiResource? Image);

/// <summary>
/// Polls the Windows toast database, keeps a short history of its own (Windows drops a toast once the user
/// clears it) and publishes the newest entries, with their pictures, to the tile.
/// </summary>
public sealed class NotificationService : IDisposable
{
	public const int Visible = 5;

	private const int Keep = 30;
	private const long MaxImageBytes = 2_000_000;
	private static readonly TimeSpan Interval = TimeSpan.FromSeconds(3);

	private readonly ILogger _logger;
	private readonly string _historyPath;
	private readonly string _settingsPath;
	private readonly List<ToastRecord> _history = [];
	private readonly Dictionary<string, UiResource?> _images = [];
	private readonly CancellationTokenSource _stop = new();
	private IUiResourceRegistry? _resources;

	public NotificationService(ILogger logger)
	{
		_logger = logger.ForContext<NotificationService>();
		var directory = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "MacroDeck", "windows-media");
		Directory.CreateDirectory(directory);
		_historyPath = Path.Combine(directory, "notifications.json");
		_settingsPath = Path.Combine(directory, "settings.json");
		Items = new UiState<IReadOnlyList<NotificationItem>>([]);
		LoadHistory();
	}

	public UiState<IReadOnlyList<NotificationItem>> Items { get; }

	/// <summary>Text size multiplier, read from <c>settings.json</c> next to the history (<c>{"textScale": 0.8}</c>).</summary>
	public UiState<double> TextScale { get; } = new(1.0);

	public void Start(IUiResourceRegistry resources)
	{
		_resources = resources;
		_ = Task.Run(() => PollAsync(_stop.Token));
	}

	private async Task PollAsync(CancellationToken token)
	{
		using var timer = new PeriodicTimer(Interval);
		do
		{
			try
			{
				await RefreshAsync(token);
			}
			catch (Exception ex) when (ex is not OperationCanceledException)
			{
				_logger.Warning(ex, "Could not read Windows notifications.");
			}
		}
		while (await timer.WaitForNextTickAsync(token));
	}

	private async Task RefreshAsync(CancellationToken token)
	{
		ReadSettings();
		var seen = _history.Select(h => h.Key).ToHashSet();
		var fresh = ToastReader.Read().Where(t => !seen.Contains(t.Key)).ToList();
		if (fresh.Count > 0)
		{
			_history.AddRange(fresh);
			_history.Sort((a, b) => a.Arrival.CompareTo(b.Arrival));
			if (_history.Count > Keep)
			{
				_history.RemoveRange(0, _history.Count - Keep);
			}

			SaveHistory();
		}
		else if (Items.Peek().Count > 0)
		{
			return;
		}

		var items = new List<NotificationItem>();
		foreach (var toast in Enumerable.Reverse(_history).Take(Visible))
		{
			var image = await ImageAsync(toast, token);
			items.Add(new NotificationItem(toast.Key, toast.Arrival.ToLocalTime().ToString("HH:mm"), toast.App, toast.Title, toast.Body, image));
		}

		Items.Set(items);
	}

	private async Task<UiResource?> ImageAsync(ToastRecord toast, CancellationToken token)
	{
		if (_resources is null || toast.ImageSource is null)
		{
			return null;
		}

		if (_images.TryGetValue(toast.Key, out var cached))
		{
			return cached;
		}

		UiResource? resource = null;
		try
		{
			var path = LocalPath(toast.ImageSource);
			if (path is not null && File.Exists(path) && new FileInfo(path).Length <= MaxImageBytes)
			{
				var bytes = await File.ReadAllBytesAsync(path, token);
				var name = "notif-" + Convert.ToHexString(SHA1.HashData(bytes))[..12];
				resource = await _resources.RegisterAsync(name, bytes, MediaType(bytes), token);
			}
		}
		catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or UiResourceException)
		{
			_logger.Debug(ex, "Skipping image {Source}.", toast.ImageSource);
		}

		_images[toast.Key] = resource;
		return resource;
	}

	private static string? LocalPath(string source)
	{
		if (Uri.TryCreate(source, UriKind.Absolute, out var uri))
		{
			return uri.IsFile ? uri.LocalPath : null;
		}

		return Path.IsPathRooted(source) ? source : null;
	}

	private static string MediaType(byte[] bytes) => bytes switch
	{
		[0x89, 0x50, ..] => "image/png",
		[0xFF, 0xD8, ..] => "image/jpeg",
		[0x47, 0x49, 0x46, ..] => "image/gif",
		[0x52, 0x49, 0x46, 0x46, ..] => "image/webp",
		_ => "image/png",
	};

	private void ReadSettings()
	{
		try
		{
			var scale = 1.0;
			if (File.Exists(_settingsPath))
			{
				using var document = JsonDocument.Parse(File.ReadAllText(_settingsPath));
				if (document.RootElement.TryGetProperty("textScale", out var value) && value.TryGetDouble(out var parsed))
				{
					scale = Math.Clamp(parsed, 0.4, 2.5);
				}
			}

			if (Math.Abs(scale - TextScale.Peek()) > 0.001)
			{
				TextScale.Set(scale);
			}
		}
		catch (Exception ex) when (ex is IOException or JsonException)
		{
			_logger.Debug(ex, "settings.json could not be read; keeping the current scale.");
		}
	}

	private void LoadHistory()
	{
		try
		{
			if (File.Exists(_historyPath))
			{
				_history.AddRange(JsonSerializer.Deserialize<List<ToastRecord>>(File.ReadAllText(_historyPath)) ?? []);
			}
		}
		catch (Exception ex) when (ex is IOException or JsonException)
		{
			_logger.Warning(ex, "Notification history could not be read; starting empty.");
		}
	}

	private void SaveHistory()
	{
		try
		{
			File.WriteAllText(_historyPath, JsonSerializer.Serialize(_history));
		}
		catch (IOException ex)
		{
			_logger.Warning(ex, "Notification history could not be saved.");
		}
	}

	public void Dispose() => _stop.Cancel();
}
