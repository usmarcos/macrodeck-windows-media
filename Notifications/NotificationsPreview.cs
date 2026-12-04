using MacroDeck.Ui.Previews;
using MacroDeck.Ui.Runtime;

namespace WindowsMedia.Notifications;

/// <summary>Scenarios for <c>macrodeck-plugin preview render</c>.</summary>
public static class NotificationsPreview
{
	[UiPreview("notificacoes")]
	public static UiPreview Notifications() => UiPreview.Of(NotificationsView.Build(new UiState<IReadOnlyList<NotificationItem>>(
	[
		new("1", "17:42", "WhatsApp", "Maria", "Vamos almoçar hoje? Conheço um lugar novo perto do trabalho.", null),
		new("2", "17:40", "Edge", "Novo vídeo no canal", "A NILCE NÃO CONHECE SUPERBAD! - Qual o Filme?", null),
		new("3", "17:31", "Claude", "Global IA", "Uma ferramenta conectada tem uma pergunta para você.", null),
		new("4", "17:20", "Ferramenta de Captura", "Captura salva", "O texto foi copiado para a área de transferência.", null),
		new("5", "17:05", "Teams", "Reunião em 5 minutos", "Planejamento da sprint com o time de qualidade.", null),
	]), new UiState<double>(1.0)));
}
