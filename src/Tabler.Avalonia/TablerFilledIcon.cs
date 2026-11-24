using Avalonia;

namespace Tabler.Avalonia;

/// <summary>
/// Displays a filled Tabler icon constrained to <see cref="TablerFilledIconKind"/>.
/// </summary>
public class TablerFilledIcon : TablerIconBase
{
    /// <summary>
    /// Identifies the <see cref="Kind"/> dependency property.
    /// </summary>
    public static readonly StyledProperty<TablerFilledIconKind?> KindProperty =
        AvaloniaProperty.Register<TablerFilledIcon, TablerFilledIconKind?>(nameof(Kind));

    /// <summary>
    /// Gets or sets the filled icon kind to display.
    /// </summary>
    public TablerFilledIconKind? Kind
    {
        get => GetValue(KindProperty);
        set => SetValue(KindProperty, value);
    }

    /// <inheritdoc />
    protected override TablerIconKind? CoreKind => Kind is { } kind ? (TablerIconKind)kind : null;

    /// <inheritdoc />
    protected override bool CoreIsFilled => true;

    static TablerFilledIcon()
    {
        AffectsRender<TablerFilledIcon>(KindProperty);
    }
}
