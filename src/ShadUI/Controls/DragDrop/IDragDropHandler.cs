using Avalonia.Input;

// ReSharper disable once CheckNamespace
namespace ShadUI;

/// <summary>
/// Handles drag-and-drop evaluation and drop execution for a window-wide <see cref="DragDropHost"/>.
/// </summary>
public interface IDragDropHandler
{
    /// <summary>
    /// Evaluates the current drag payload and returns preview feedback,
    /// or <see langword="null"/> if this handler declines the drag payload.
    /// </summary>
    DragDropPreview? Evaluate(DragEventArgs e);

    /// <summary>
    /// Handles a dropped payload previously accepted by <see cref="Evaluate"/>.
    /// </summary>
    Task HandleDropAsync(DragEventArgs e, CancellationToken cancellationToken);
}
