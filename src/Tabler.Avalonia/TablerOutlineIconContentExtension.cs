using Avalonia.Markup.Xaml;

namespace Tabler.Avalonia;

/// <summary>
/// XAML markup extension that constructs a <see cref="TablerOutlineIcon"/> instance.
/// </summary>
public class TablerOutlineIconContentExtension : MarkupExtension
{
    /// <summary>
    /// Gets or sets the outline icon kind.
    /// </summary>
    public TablerOutlineIconKind Kind { get; set; }

    /// <summary>
    /// Gets or sets the optional icon size.
    /// </summary>
    public double? Size { get; set; }

    /// <summary>
    /// Gets or sets the optional stroke width.
    /// </summary>
    public double? StrokeWidth { get; set; }

    /// <summary>
    /// Initializes a new instance of the <see cref="TablerOutlineIconContentExtension"/> class.
    /// </summary>
    public TablerOutlineIconContentExtension()
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="TablerOutlineIconContentExtension"/> class with the specified kind.
    /// </summary>
    public TablerOutlineIconContentExtension(TablerOutlineIconKind kind) => Kind = kind;

    /// <summary>
    /// Initializes a new instance of the <see cref="TablerOutlineIconContentExtension"/> class with the specified kind and size.
    /// </summary>
    public TablerOutlineIconContentExtension(TablerOutlineIconKind kind, double size)
    {
        Kind = kind;
        Size = size;
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="TablerOutlineIconContentExtension"/> class with the specified kind, size, and stroke width.
    /// </summary>
    public TablerOutlineIconContentExtension(TablerOutlineIconKind kind, double size, double strokeWidth)
    {
        Kind = kind;
        Size = size;
        StrokeWidth = strokeWidth;
    }

    /// <inheritdoc />
    public override object ProvideValue(IServiceProvider serviceProvider)
    {
        var icon = new TablerOutlineIcon
        {
            Kind = Kind
        };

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
