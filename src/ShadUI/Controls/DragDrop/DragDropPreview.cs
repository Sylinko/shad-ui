using Avalonia.Input;
using Tabler.Avalonia;

// ReSharper disable once CheckNamespace
namespace ShadUI;

/// <summary>
/// Describes the visual feedback and accepted drop effect returned by <see cref="IDragDropHandler.Evaluate"/>.
/// </summary>
public sealed record DragDropPreview(DragDropEffects Effects, TablerIconKind Icon, string Message);
