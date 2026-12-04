using MacroDeck.Localization;
using MacroDeck.Plugin.Hosting;
using MacroDeck.Sdk;
using MacroDeck.Sdk.Actions;
using MacroDeck.Sdk.MusicPlayer;
using MacroDeck.Sdk.MusicPlayer.Actions;
using MacroDeck.Sdk.Ui;
using MacroDeck.Sdk.Widgets;
using MacroDeck.Ui.Model.Surfaces;
using MacroDeck.Ui.Runtime;
using MacroDeck.Ui.Widgets;
using Serilog;
using WindowsMedia.Notifications;

namespace WindowsMedia;

/// <summary>
/// Two things Windows knows about, shown on the deck: what is playing (a music player instance for the
/// native widget) and the latest notifications (a tile).
/// </summary>
public sealed class PluginIntegration : IPluginIntegration, IMusicPlayerProvider, IWidgetTypeProvider, IUiProvider
{
	public const string NotificationsWidgetId = "notifications";

	private const string InstanceId = "windows-media";

	private readonly ILogger _logger;
	private readonly PluginMetadata _metadata;
	private readonly NotificationService _notifications;
	private readonly WindowsMediaPlayer _player = new();
	private readonly IReadOnlyList<MusicPlayerInstance> _instances = [new(InstanceId, "Mídia do Windows")];
	private string? _notificationsWidgetType;

	public PluginIntegration(ILogger logger, PluginMetadata metadata, NotificationService notifications)
	{
		_logger = logger.ForContext<PluginIntegration>();
		_metadata = metadata;
		_notifications = notifications;
		Actions = MusicPlayerActions.Common(_ => _player, () => _instances);
	}

	public IReadOnlyList<IActionDefinition> Actions { get; }

	public string ProviderName => "Mídia do Windows";

	public Task InitializeAsync(IIntegrationContext context)
	{
		_notifications.Start(context.UiResources);
		_logger.Information("Initialized.");
		return Task.CompletedTask;
	}

	public Task ShutdownAsync()
	{
		_notifications.Dispose();
		return Task.CompletedTask;
	}

	// Music player provider
	public IReadOnlyList<MusicPlayerInstance> GetInstances() => _instances;

	public IMusicPlayer GetPlayer(string instanceId) => _player;

	public IMusicPlayer GetPlayerWithOptions(MusicPlayerOptionsRequest request) => _player;

	// Widget types
	public async Task InitializeAsync(IWidgetTypeProviderContext context, CancellationToken cancellationToken = default)
	{
		var registration = await context.RegisterWidgetTypeAsync(NotificationsDescriptor(), cancellationToken).ConfigureAwait(false);
		_notificationsWidgetType = registration.WidgetTypeId;
	}

	public IReadOnlyList<WidgetTypeDescriptor> GetWidgetTypes() => [];

	private static WidgetTypeDescriptor NotificationsDescriptor() =>
		new(
			NotificationsWidgetId,
			LocalizedText.FromLiteral("Notificações do Windows"),
			LocalizedText.FromLiteral("As últimas notificações do Windows, com imagem quando houver."),
			DefaultData: "{}",
			DataSchema: """{"$schema":"https://json-schema.org/draft/2020-12/schema","type":"object","additionalProperties":true}""",
			HasConfiguration: false)
		{
			SupportsFlows = false,
		};

	// UI sessions
	public IReadOnlyList<UiSurfaceDeclaration> Surfaces { get; } =
	[
		new UiSurfaceDeclaration { Kind = UiSurfaceKinds.Widget, SessionMode = UiSessionModes.Shared },
		new UiSurfaceDeclaration { Kind = UiSurfaceKinds.Preview, SessionMode = UiSessionModes.Shared },
	];

	public IReadOnlyList<UiPageDeclaration> Pages { get; } = [];

	public Task<IUiSession?> CreateSessionAsync(UiSessionRequest request, CancellationToken cancellationToken)
	{
		var surface = request.Surface;
		if (_notificationsWidgetType is null || !UiWidgetSurface.IsFor(surface, _notificationsWidgetType))
		{
			return Task.FromResult<IUiSession?>(null);
		}

		var view = new UiView(surface, NotificationsView.Build(_notifications.Items, _notifications.TextScale));
		return Task.FromResult<IUiSession?>(new ViewSession(view));
	}
}
