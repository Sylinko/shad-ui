using Avalonia.Markup.Xaml;

namespace Tabler.Avalonia;

/// <summary>
/// XAML markup extension that constructs a <see cref="TablerIcon"/> instance.
/// </summary>
public class TablerIconContentExtension : MarkupExtension
{
    /// <summary>
    /// Gets or sets the icon kind.
    /// </summary>
    public TablerIconKind Kind { get; set; }

    /// <summary>
    /// Gets or sets whether to render the filled variant.
    /// </summary>
    public bool IsFilled { get; set; }

    /// <summary>
    /// Gets or sets whether to fall back to the outline variant when filled artwork is unavailable.
    /// </summary>
    public bool? CanFallbackToOutline { get; set; }

    /// <summary>
    /// Gets or sets the optional icon size.
    /// </summary>
    public double? Size { get; set; }

    /// <summary>
    /// Gets or sets the optional stroke width.
    /// </summary>
    public double? StrokeWidth { get; set; }

    /// <summary>
    /// Initializes a new instance of the <see cref="TablerIconContentExtension"/> class.
    /// </summary>
    public TablerIconContentExtension()
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="TablerIconContentExtension"/> class with the specified kind.
    /// </summary>
    public TablerIconContentExtension(TablerIconKind kind) => Kind = kind;

    /// <summary>
    /// Initializes a new instance of the <see cref="TablerIconContentExtension"/> class with the specified kind and size.
    /// </summary>
    public TablerIconContentExtension(TablerIconKind kind, double size)
    {
        Kind = kind;
        Size = size;
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="TablerIconContentExtension"/> class with the specified kind, size, and stroke width.
    /// </summary>
    public TablerIconContentExtension(TablerIconKind kind, double size, double strokeWidth)
    {
        Kind = kind;
        Size = size;
        StrokeWidth = strokeWidth;
    }

    /// <inheritdoc />
    public override object ProvideValue(IServiceProvider serviceProvider)
    {
        var icon = new TablerIcon
        {
            Kind = Kind,
            IsFilled = IsFilled
        };

        if (CanFallbackToOutline.HasValue)
        {
            icon.CanFallbackToOutline = CanFallbackToOutline.Value;
        }

        if (Size.HasValue)
        {
            icon.Size = Size.Value;
        }

        if (StrokeWidth.HasValue)
        {
            icon.StrokeWidth = StrokeWidth.Value;
        }

        return icon;
    }
}
