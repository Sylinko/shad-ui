using Tabler.Avalonia.Internal;

namespace Tabler.Avalonia;

/// <summary>
/// Metadata helpers for <see cref="TablerIconKind"/>.
/// </summary>
public static class TablerIconExtensions
{
    /// <summary>
    /// Returns whether outline artwork is available for the specified icon kind.
    /// </summary>
    public static bool HasOutline(this TablerIconKind kind) => TablerIconData.HasOutline(kind);

    /// <summary>
    /// Returns whether filled artwork is available for the specified icon kind.
    /// </summary>
    public static bool HasFilled(this TablerIconKind kind) => TablerIconData.HasFilled(kind);

    /// <summary>
    /// Resolves a shared-offset legacy integer slot (for example a Lucide-era ID) to its canonical named <see cref="TablerIconKind"/>.
    /// Named values and unmapped slots are returned unchanged.
    /// </summary>
    public static TablerIconKind Normalize(this TablerIconKind kind) => TablerIconData.Normalize(kind);
}
