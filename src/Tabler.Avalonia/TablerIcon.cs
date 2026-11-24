using Avalonia;

namespace Tabler.Avalonia;

/// <summary>
/// Displays a Tabler icon in either outline or filled style.
/// When <see cref="IsFilled"/> is <see langword="true"/> and no filled variant exists,
/// <see cref="CanFallbackToOutline"/> falls back to the outline variant when enabled.
/// </summary>
public class TablerIcon : TablerIconBase
{
    /// <summary>
    /// Identifies the <see cref="Kind"/> dependency property.
    /// </summary>
    public static readonly StyledProperty<TablerIconKind?> KindProperty =
        AvaloniaProperty.Register<TablerIcon, TablerIconKind?>(nameof(Kind));

    /// <summary>
    /// Identifies the <see cref="IsFilled"/> dependency property.
    /// </summary>
    public static readonly StyledProperty<bool> IsFilledProperty =
        AvaloniaProperty.Register<TablerIcon, bool>(nameof(IsFilled));

    /// <summary>
    /// Identifies the <see cref="CanFallbackToOutline"/> dependency property.
    /// </summary>
    public static readonly StyledProperty<bool> CanFallbackToOutlineProperty =
        AvaloniaProperty.Register<TablerIcon, bool>(nameof(CanFallbackToOutline), defaultValue: true);

    /// <summary>
    /// Gets or sets the icon kind to display.
    /// </summary>
    public TablerIconKind? Kind
    {
        get => GetValue(KindProperty);
        set => SetValue(KindProperty, value);
    }

    /// <summary>
    /// Gets or sets a value indicating whether to render the filled variant when available.
    /// </summary>
    public bool IsFilled
    {
        get => GetValue(IsFilledProperty);
        set => SetValue(IsFilledProperty, value);
    }

    /// <summary>
    /// Gets or sets a value indicating whether to fall back to the outline variant when <see cref="IsFilled"/> is requested but unavailable.
    /// </summary>
    public bool CanFallbackToOutline
    {
        get => GetValue(CanFallbackToOutlineProperty);
        set => SetValue(CanFallbackToOutlineProperty, value);
    }

    /// <inheritdoc />
    protected override TablerIconKind? CoreKind => Kind;

    /// <inheritdoc />
    protected override bool CoreIsFilled => IsFilled;

    /// <inheritdoc />
    protected override bool CoreCanFallbackToOutline => CanFallbackToOutline;

    static TablerIcon()
    {
        AffectsRender<TablerIcon>(KindProperty, IsFilledProperty, CanFallbackToOutlineProperty);
    }
}
