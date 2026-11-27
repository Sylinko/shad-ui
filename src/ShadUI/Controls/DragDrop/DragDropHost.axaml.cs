using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Tabler.Avalonia;

// ReSharper disable once CheckNamespace
namespace ShadUI;

/// <summary>
/// Hosts window-wide drag-and-drop overlay feedback for one <see cref="TopLevel"/>
/// and dispatches drag/drop events to registered <see cref="IDragDropHandler"/> instances.
/// </summary>
public sealed class DragDropHost : TemplatedControl
{
    /// <summary>
    /// Defines the <see cref="IsOverlayVisible"/> property.
    /// </summary>
    public static readonly StyledProperty<bool> IsOverlayVisibleProperty =
        AvaloniaProperty.Register<DragDropHost, bool>(nameof(IsOverlayVisible));

    /// <summary>
    /// Gets or sets whether the drag-and-drop overlay is currently visible.
    /// </summary>
    public bool IsOverlayVisible
    {
        get => GetValue(IsOverlayVisibleProperty);
        set => SetValue(IsOverlayVisibleProperty, value);
    }

    /// <summary>
    /// Defines the <see cref="OverlayIcon"/> property.
    /// </summary>
    public static readonly StyledProperty<TablerIconKind> OverlayIconProperty =
        AvaloniaProperty.Register<DragDropHost, TablerIconKind>(nameof(OverlayIcon), TablerIconKind.FileUpload);

    /// <summary>
    /// Gets or sets the icon rendered inside the active drag-and-drop overlay.
    /// </summary>
    public TablerIconKind OverlayIcon
    {
        get => GetValue(OverlayIconProperty);
        set => SetValue(OverlayIconProperty, value);
    }

    /// <summary>
    /// Defines the <see cref="OverlayMessage"/> property.
    /// </summary>
    public static readonly StyledProperty<string?> OverlayMessageProperty =
        AvaloniaProperty.Register<DragDropHost, string?>(nameof(OverlayMessage));

    /// <summary>
    /// Gets or sets the localized message rendered inside the active drag-and-drop overlay.
    /// </summary>
    public string? OverlayMessage
    {
        get => GetValue(OverlayMessageProperty);
        set => SetValue(OverlayMessageProperty, value);
    }

    private readonly List<IDragDropHandler> _handlers = [];
    private TopLevel? _attachedTopLevel;
    private IDragDropHandler? _activeHandler;

    /// <inheritdoc />
    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);

        _attachedTopLevel = TopLevel.GetTopLevel(this);
        if (_attachedTopLevel is not null)
        {
            _attachedTopLevel.AddHandler(DragDrop.DragEnterEvent, HandleDragEnterOrOver, RoutingStrategies.Bubble);
            _attachedTopLevel.AddHandler(DragDrop.DragOverEvent, HandleDragEnterOrOver, RoutingStrategies.Bubble);
            _attachedTopLevel.AddHandler(DragDrop.DragLeaveEvent, HandleDragLeave, RoutingStrategies.Bubble);
            _attachedTopLevel.AddHandler(DragDrop.DropEvent, HandleDrop, RoutingStrategies.Bubble);
        }

        DragDropManager.Register(this);
        SyncAllowDrop();
    }

    /// <inheritdoc />
    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        HideOverlay();
        _handlers.Clear();

        if (_attachedTopLevel is not null)
        {
            _attachedTopLevel.RemoveHandler(DragDrop.DragEnterEvent, HandleDragEnterOrOver);
            _attachedTopLevel.RemoveHandler(DragDrop.DragOverEvent, HandleDragEnterOrOver);
            _attachedTopLevel.RemoveHandler(DragDrop.DragLeaveEvent, HandleDragLeave);
            _attachedTopLevel.RemoveHandler(DragDrop.DropEvent, HandleDrop);
            DragDrop.SetAllowDrop(_attachedTopLevel, false);
            _attachedTopLevel = null;
        }

        DragDropManager.Unregister(this);
        base.OnDetachedFromVisualTree(e);
    }

    /// <summary>
    /// Registers an <see cref="IDragDropHandler"/> onto this host while preventing duplicate entries.
    /// </summary>
    internal void AddHandler(IDragDropHandler handler)
    {
        if (!_handlers.Contains(handler))
        {
            _handlers.Add(handler);
        }

        SyncAllowDrop();
    }

    /// <summary>
    /// Removes a previously added <see cref="IDragDropHandler"/> from this host.
    /// </summary>
    internal void RemoveHandler(IDragDropHandler handler)
    {
        _handlers.Remove(handler);
        if (ReferenceEquals(_activeHandler, handler))
        {
            HideOverlay();
        }

        SyncAllowDrop();
    }

    private void SyncAllowDrop()
    {
        if (_attachedTopLevel is not null)
        {
            DragDrop.SetAllowDrop(_attachedTopLevel, _handlers.Count > 0);
        }
    }

    private void HandleDragEnterOrOver(object? sender, DragEventArgs e)
    {
        if (_handlers.Count == 0 || e.Handled)
        {
            return;
        }

        if (_attachedTopLevel is not null && DialogManager.ResolveHost(_attachedTopLevel)?.IsDialogOpen == true)
        {
            e.DragEffects = DragDropEffects.None;
            HideOverlay();
            e.Handled = true;
            return;
        }

        for (var i = _handlers.Count - 1; i >= 0; i--)
        {
            var handler = _handlers[i];
            var preview = handler.Evaluate(e);
            if (preview is null)
            {
                continue;
            }

            e.DragEffects = preview.Effects;
            OverlayIcon = preview.Icon;
            OverlayMessage = preview.Message;
            IsOverlayVisible = true;
            _activeHandler = handler;
            e.Handled = true;
            return;
        }

        e.DragEffects = DragDropEffects.None;
        HideOverlay();
    }

    private void HandleDragLeave(object? sender, DragEventArgs e)
    {
        HideOverlay();
        e.Handled = true;
    }

    private async void HandleDrop(object? sender, DragEventArgs e)
    {
        HideOverlay();
        if (_handlers.Count == 0 || e.Handled)
        {
            return;
        }

        if (_attachedTopLevel is not null && DialogManager.ResolveHost(_attachedTopLevel)?.IsDialogOpen == true)
        {
            e.Handled = true;
            return;
        }

        IDragDropHandler? matchedHandler = null;
        for (var i = _handlers.Count - 1; i >= 0; i--)
        {
            var handler = _handlers[i];
            var preview = handler.Evaluate(e);
            if (preview is null)
            {
                continue;
            }

            if (preview.Effects != DragDropEffects.None)
            {
                matchedHandler = handler;
            }

            break;
        }

        if (matchedHandler is null)
        {
            return;
        }

        e.Handled = true;
        try
        {
            await matchedHandler.HandleDropAsync(e, CancellationToken.None);
        }
        catch (OperationCanceledException)
        {
        }
        catch (Exception exception)
        {
            ToastManager.ResolveHost(_attachedTopLevel)?
                .CreateToast("Drag and drop failed")
                .WithContent(exception.Message)
                .DismissOnClick()
                .ShowError();
        }
    }

    private void HideOverlay()
    {
        _activeHandler = null;
        IsOverlayVisible = false;
    }
}
