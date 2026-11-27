using Avalonia;
using Avalonia.Controls;
using Avalonia.Threading;

// ReSharper disable once CheckNamespace
namespace ShadUI;

/// <summary>
/// Static router for registering visual-scoped <see cref="IDragDropHandler"/> instances
/// onto window-wide <see cref="DragDropHost"/> overlays.
/// </summary>
public static class DragDropManager
{
    private static readonly TopLevelHostRegistry<DragDropHost> Hosts = new();
    private static readonly Dictionary<TopLevel, List<IDragDropHandler>> TopLevelHandlers = [];

    /// <summary>
    /// Registers an attached <see cref="DragDropHost"/> and replays any handlers already registered for its <see cref="TopLevel"/>.
    /// </summary>
    internal static void Register(DragDropHost host)
    {
        Dispatcher.UIThread.CheckAccess();

        Hosts.Register(host);

        if (TopLevel.GetTopLevel(host) is { } topLevel && TopLevelHandlers.TryGetValue(topLevel, out var handlers))
        {
            foreach (var handler in handlers)
            {
                host.AddHandler(handler);
            }
        }
    }

    /// <summary>
    /// Unregisters a detached <see cref="DragDropHost"/>.
    /// </summary>
    internal static void Unregister(DragDropHost host)
    {
        Dispatcher.UIThread.CheckAccess();

        Hosts.Unregister(host);
    }

    /// <summary>
    /// Resolves the <see cref="DragDropHost"/> belonging to <paramref name="preferredTopLevel"/> when available,
    /// otherwise the active, visible, or first registered host in that order.
    /// </summary>
    public static DragDropHost? ResolveHost(TopLevel? preferredTopLevel = null) =>
        Hosts.Resolve(preferredTopLevel);

    /// <summary>
    /// Registers <paramref name="handler"/> for the <see cref="TopLevel"/> owning <paramref name="owner"/>.
    /// Disposing the returned handle immediately unregisters the handler without retaining references.
    /// </summary>
    public static IDisposable RegisterHandler(Visual owner, IDragDropHandler handler)
    {
        Dispatcher.UIThread.VerifyAccess();
        return new HandlerRegistration(owner, handler);
    }

    private static void AttachToTopLevel(TopLevel topLevel, IDragDropHandler handler)
    {
        if (!TopLevelHandlers.TryGetValue(topLevel, out var handlers))
        {
            handlers = [];
            TopLevelHandlers[topLevel] = handlers;
        }

        if (!handlers.Contains(handler))
        {
            handlers.Add(handler);
        }

        Hosts.Resolve(topLevel)?.AddHandler(handler);
    }

    private static void DetachFromTopLevel(TopLevel topLevel, IDragDropHandler handler)
    {
        if (TopLevelHandlers.TryGetValue(topLevel, out var handlers))
        {
            handlers.Remove(handler);
            if (handlers.Count == 0)
            {
                TopLevelHandlers.Remove(topLevel);
            }
        }

        Hosts.Resolve(topLevel)?.RemoveHandler(handler);
    }

    private sealed class HandlerRegistration : IDisposable
    {
        private readonly Visual _owner;
        private readonly IDragDropHandler _handler;
        private TopLevel? _boundTopLevel;
        private bool _isDisposed;

        public HandlerRegistration(Visual owner, IDragDropHandler handler)
        {
            _owner = owner;
            _handler = handler;

            if (owner is TopLevel directTopLevel)
            {
                _boundTopLevel = directTopLevel;
                AttachToTopLevel(directTopLevel, handler);
                return;
            }

            owner.AttachedToVisualTree += HandleAttachedToVisualTree;
            owner.DetachedFromVisualTree += HandleDetachedFromVisualTree;

            if (TopLevel.GetTopLevel(owner) is { } topLevel)
            {
                _boundTopLevel = topLevel;
                AttachToTopLevel(topLevel, handler);
            }
        }

        public void Dispose()
        {
            Dispatcher.UIThread.VerifyAccess();
            if (_isDisposed)
            {
                return;
            }

            _isDisposed = true;
            _owner.AttachedToVisualTree -= HandleAttachedToVisualTree;
            _owner.DetachedFromVisualTree -= HandleDetachedFromVisualTree;

            if (_boundTopLevel is { } topLevel)
            {
                DetachFromTopLevel(topLevel, _handler);
                _boundTopLevel = null;
            }
        }

        private void HandleAttachedToVisualTree(object? sender, VisualTreeAttachmentEventArgs e)
        {
            if (_isDisposed)
            {
                return;
            }

            if (TopLevel.GetTopLevel(_owner) is not { } topLevel)
            {
                return;
            }

            if (ReferenceEquals(_boundTopLevel, topLevel))
            {
                return;
            }

            if (_boundTopLevel is { } previous)
            {
                DetachFromTopLevel(previous, _handler);
            }

            _boundTopLevel = topLevel;
            AttachToTopLevel(topLevel, _handler);
        }

        private void HandleDetachedFromVisualTree(object? sender, VisualTreeAttachmentEventArgs e)
        {
            if (_boundTopLevel is { } topLevel)
            {
                DetachFromTopLevel(topLevel, _handler);
                _boundTopLevel = null;
            }
        }
    }
}
