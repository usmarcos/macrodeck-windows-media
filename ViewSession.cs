using MacroDeck.Sdk.Ui;
using MacroDeck.Ui.Model.Events;
using MacroDeck.Ui.Model.Nodes;
using MacroDeck.Ui.Model.Patches;
using MacroDeck.Ui.Runtime;

namespace WindowsMedia;

/// <summary>The adapter between a <see cref="UiView"/> and the host's session contract (same shape as the SDK samples).</summary>
public sealed class ViewSession : IUiSession
{
	private readonly UiView _view;

	public ViewSession(UiView view)
	{
		_view = view;
		_view.Changed += OnViewChanged;
		_view.HandlerFaulted += OnHandlerFaulted;
	}

	public event EventHandler? Changed;

	public event EventHandler<UiSessionFaultedEventArgs>? Faulted;

	public UiTree BuildTree() => _view.Tree;

	public IReadOnlyList<UiPatch> DrainPatches() => _view.DrainPatches();

	public void Dispatch(UiEvent uiEvent) => _view.Dispatch(uiEvent);

	public ValueTask DisposeAsync()
	{
		_view.Changed -= OnViewChanged;
		_view.HandlerFaulted -= OnHandlerFaulted;
		_view.Dispose();
		return ValueTask.CompletedTask;
	}

	private void OnViewChanged(object? sender, EventArgs e) => Changed?.Invoke(this, EventArgs.Empty);

	private void OnHandlerFaulted(object? sender, UiHandlerFaultEventArgs fault) =>
		Faulted?.Invoke(this, new UiSessionFaultedEventArgs(fault.Exception.Message, fault.Exception));
}
