using Avalonia.Markup.Xaml;

namespace Tabler.Avalonia;

/// <summary>
/// XAML markup extension that constructs a <see cref="TablerFilledIcon"/> instance.
/// </summary>
public class TablerFilledIconContentExtension : MarkupExtension
{
    /// <summary>
    /// Gets or sets the filled icon kind.
    /// </summary>
    public TablerFilledIconKind Kind { get; set; }

    /// <summary>
    /// Gets or sets the optional icon size.
    /// </summary>
    public double? Size { get; set; }

    /// <summary>
    /// Initializes a new instance of the <see cref="TablerFilledIconContentExtension"/> class.
    /// </summary>
    public TablerFilledIconContentExtension()
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="TablerFilledIconContentExtension"/> class with the specified kind.
    /// </summary>
    public TablerFilledIconContentExtension(TablerFilledIconKind kind) => Kind = kind;

    /// <summary>
    /// Initializes a new instance of the <see cref="TablerFilledIconContentExtension"/> class with the specified kind and size.
    /// </summary>
    public TablerFilledIconContentExtension(TablerFilledIconKind kind, double size)
    {
        Kind = kind;
        Size = size;
    }

    /// <inheritdoc />
    public override object ProvideValue(IServiceProvider serviceProvider)
    {
        var icon = new TablerFilledIcon
        {
            Kind = Kind
        };

        if (Size.HasValue)
        {
            icon.Size = Size.Value;
        }

        return icon;
    }
}
