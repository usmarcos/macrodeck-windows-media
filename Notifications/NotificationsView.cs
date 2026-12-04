using MacroDeck.Ui.Components;
using MacroDeck.Ui.Dsl;
using MacroDeck.Ui.Model.Resources;
using MacroDeck.Ui.Runtime;

namespace WindowsMedia.Notifications;

/// <summary>
/// The notifications tile: one rounded card per notification, each with a round avatar (the notification's
/// picture, or the app's initial on a colour), "app time", a bold title and up to two lines of text.
/// Every size is a share of the tile times <paramref name="scale"/>, which the user can change in settings.json.
/// </summary>
public static class NotificationsView
{
	private const string TileBackground = "#16181d";
	private const string CardFrom = "#2c323c";
	private const string CardTo = "#23272f";
	private const string Primary = "#ffffff";
	private const string Muted = "#a9b1bd";

	private static readonly string[] AvatarColors = ["#2f81f7", "#a371f7", "#3fb950", "#f0883e", "#db61a2", "#2dd4bf"];

	/// <summary>Tall tiles stack more cards, wide tiles lay four out in two columns, anything else shows three.</summary>
	public static UiElement Build(UiState<IReadOnlyList<NotificationItem>> items, UiState<double> scale) =>
		new UiStack
		{
			Key = "notifications",
			Direction = UiComponentDirections.Vertical,
			Background = TileBackground,
			Children =
			[
				new UiResponsive
				{
					Key = "layout",
					Fill = true,
					Default = Cards("sq", items, scale, count: 3, columns: 1, bodyLines: 3),
					Variants =
					[
						new UiResponsiveVariant { MaxAspect = 0.75, Content = Cards("tall", items, scale, count: 5, columns: 1, bodyLines: 2) },
						new UiResponsiveVariant { MinAspect = 1.5, Content = Cards("wide", items, scale, count: 4, columns: 2, bodyLines: 2) },
					],
				},
			],
		};

	private static UiElement Cards(string prefix, UiState<IReadOnlyList<NotificationItem>> items, UiState<double> scale, int count, int columns, int bodyLines)
	{
		var cards = Enumerable.Range(0, count).Select(i => Card(prefix, items, scale, i, bodyLines)).ToList();
		return columns == 1
			? new UiStack
			{
				Key = prefix + "-list",
				Direction = UiComponentDirections.Vertical,
				Align = UiComponentAlignments.Stretch,
				Gap = 0.022,
				Padding = 0.03,
				Children = cards,
			}
			: new UiGrid
			{
				Key = prefix + "-grid",
				Columns = columns,
				Rows = (count + columns - 1) / columns,
				Gap = 0.022,
				Padding = 0.03,
				Children = cards,
			};
	}

	private static NotificationItem? At(UiState<IReadOnlyList<NotificationItem>> items, int index) =>
		index < items.Value.Count ? items.Value[index] : null;

	private static UiElement Card(string prefix, UiState<IReadOnlyList<NotificationItem>> items, UiState<double> scale, int index, int bodyLines) =>
		new UiModifier
		{
			Key = $"card-{index}",
			Fill = true,
			Background = UiBackgroundValue.From(() => At(items, index) is null
				? UiBackground.Solid(TileBackground)
				: UiBackground.Of(UiGradient.Linear(90,
				[
					new UiGradientStop { Offset = 0, Color = CardFrom },
					new UiGradientStop { Offset = 1, Color = CardTo },
				]))),
			Radius = UiSize.FromBasis(0.05),
			Padding = UiSize.FromBasis(0.03),
			Child = new UiStack
			{
				Key = $"card-body-{index}",
				Direction = UiComponentDirections.Horizontal,
				Align = UiComponentAlignments.Center,
				Gap = 0.03,
				Children =
				[
					Avatar(prefix, items, scale, index),
					new UiStack
					{
						Key = $"text-{index}",
						Direction = UiComponentDirections.Vertical,
						Align = UiComponentAlignments.Start,
						Justify = UiComponentJustify.Center,
						Fill = true,
						Children =
						[
							Line($"meta-{index}", scale, () => At(items, index) is { } n ? $"{n.App}  ·  {n.Time}" : "", 0.038, Muted, UiComponentTextWeights.Medium, 1),
							Line($"title-{index}", scale, () => At(items, index)?.Title ?? "", 0.054, Primary, UiComponentTextWeights.Bold, 2),
							Line($"body-{index}", scale, () => At(items, index)?.Body ?? "", 0.046, Primary, UiComponentTextWeights.Regular, bodyLines),
						],
					},
				],
			},
		};

	/// <summary>A circle: the app's initial on a colour, covered by the notification's picture when it has one.</summary>
	private static UiElement Avatar(string prefix, UiState<IReadOnlyList<NotificationItem>> items, UiState<double> scale, int index) =>
		new UiModifier
		{
			Key = $"avatar-{index}",
			Clip = UiComponentClips.Circle,
			Frame = UiValue.From(() => new UiFrame
			{
				Width = UiLength.OfBasis(0.13 * scale.Value),
				Height = UiLength.OfBasis(0.13 * scale.Value),
				AspectRatio = 1,
			}),
			Child = new UiLayer
			{
				Key = $"avatar-layer-{index}",
				Children =
				[
					new UiShape
					{
						Key = $"avatar-bg-{index}",
						Shape = UiComponentShapes.Circle,
						Color = UiValue.From(() => ColorOf(At(items, index)?.App)),
					},
					new UiStack
					{
						Key = $"avatar-initial-box-{index}",
						Direction = UiComponentDirections.Vertical,
						Justify = UiComponentJustify.Center,
						Align = UiComponentAlignments.Center,
						Children =
						[
							new UiTextRun
							{
								Key = $"avatar-initial-{index}",
								Text = UiText.From(() => At(items, index)?.App is { Length: > 0 } app ? app[..1].ToUpperInvariant() : ""),
								Size = UiSize.Optional(() => UiSize.FromBasis(0.06 * scale.Value)),
								Weight = UiComponentTextWeights.Bold,
								Color = Primary,
								Align = UiComponentAlignments.Center,
								MaxLines = 1,
							},
						],
					},
					new UiImage
					{
						Key = $"avatar-image-{index}",
						Source = UiValue.Optional(() => At(items, index)?.Image is { } image ? UiValue.Of(image) : UiValue.None<UiResource>()),
					},
				],
			},
		};

	private static string ColorOf(string? app)
	{
		var hash = 0;
		foreach (var c in app ?? "")
		{
			hash = (hash * 31 + c) & 0x7fffffff;
		}

		return AvatarColors[hash % AvatarColors.Length];
	}

	private static UiTextRun Line(string key, UiState<double> scale, Func<string> text, double size, string color, string weight, int lines) =>
		new()
		{
			Key = key,
			Text = UiText.From(text),
			Size = UiSize.Optional(() => UiSize.FromBasis(size * scale.Value)),
			MinSize = UiSize.Optional(() => UiSize.FromBasis(size * scale.Value * 0.9)),
			Color = color,
			Weight = weight,
			MaxLines = lines,
			Align = UiComponentAlignments.Start,
		};
}
