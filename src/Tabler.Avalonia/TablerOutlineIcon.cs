using Avalonia;

namespace Tabler.Avalonia;

/// <summary>
/// Displays an outline Tabler icon constrained to <see cref="TablerOutlineIconKind"/>.
/// </summary>
public class TablerOutlineIcon : TablerIconBase
{
    /// <summary>
    /// Identifies the <see cref="Kind"/> dependency property.
    /// </summary>
    public static readonly StyledProperty<TablerOutlineIconKind?> KindProperty =
        AvaloniaProperty.Register<TablerOutlineIcon, TablerOutlineIconKind?>(nameof(Kind));

    /// <summary>
    /// Gets or sets the outline icon kind to display.
    /// </summary>
    public TablerOutlineIconKind? Kind
    {
        get => GetValue(KindProperty);
        set => SetValue(KindProperty, value);
    }

    /// <inheritdoc />
    protected override TablerIconKind? CoreKind => Kind is { } kind ? (TablerIconKind)kind : null;

    /// <inheritdoc />
    protected override bool CoreIsFilled => false;

    static TablerOutlineIcon()
    {
        AffectsRender<TablerOutlineIcon>(KindProperty);
    }
}
