using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Media;
using Tabler.Avalonia.Internal;

namespace Tabler.Avalonia;

/// <summary>
/// Base control for rendering Tabler vector icons from indexed binary artwork on demand.
/// </summary>
public abstract class TablerIconBase : Control
{
    /// <summary>
    /// Identifies the <see cref="Size"/> dependency property.
    /// </summary>
    public static readonly StyledProperty<double> SizeProperty =
        AvaloniaProperty.Register<TablerIconBase, double>(nameof(Size), 24d);

    /// <summary>
    /// Identifies the <see cref="Foreground"/> dependency property.
    /// </summary>
    public static readonly StyledProperty<IBrush?> ForegroundProperty =
        TextElement.ForegroundProperty.AddOwner<TablerIconBase>();

    /// <summary>
    /// Identifies the <see cref="StrokeWidth"/> dependency property.
    /// </summary>
    public static readonly StyledProperty<double> StrokeWidthProperty =
        AvaloniaProperty.Register<TablerIconBase, double>(nameof(StrokeWidth), 1.8d);

    /// <summary>
    /// Gets or sets the desired square size of the icon in device-independent pixels.
    /// </summary>
    public double Size
    {
        get => GetValue(SizeProperty);
        set => SetValue(SizeProperty, value);
    }

    /// <summary>
    /// Gets or sets the brush used to stroke or fill the icon.
    /// </summary>
    public IBrush? Foreground
    {
        get => GetValue(ForegroundProperty);
        set => SetValue(ForegroundProperty, value);
    }

    /// <summary>
    /// Gets or sets the stroke thickness in the icon's 24x24 viewBox coordinate space.
    /// </summary>
    public double StrokeWidth
    {
        get => GetValue(StrokeWidthProperty);
        set => SetValue(StrokeWidthProperty, value);
    }

    /// <summary>
    /// Gets the unified icon kind to render, or <see langword="null"/> to render nothing.
    /// </summary>
    protected abstract TablerIconKind? CoreKind { get; }

    /// <summary>
    /// Gets a value indicating whether the filled variant should be rendered.
    /// </summary>
    protected abstract bool CoreIsFilled { get; }

    /// <summary>
    /// Gets a value indicating whether rendering may fall back to outline artwork when filled artwork is unavailable.
    /// </summary>
    protected virtual bool CoreCanFallbackToOutline => false;

    private const double RawIconSize = 24d;
    private Pen? _strokePen;

    static TablerIconBase()
    {
        AffectsMeasure<TablerIconBase>(SizeProperty);
        AffectsRender<TablerIconBase>(SizeProperty, ForegroundProperty, StrokeWidthProperty);
    }

    /// <inheritdoc />
    protected override Size MeasureOverride(Size availableSize) => GetIconSize();

    /// <inheritdoc />
    protected override Size ArrangeOverride(Size finalSize) => GetIconSize();

    /// <inheritdoc />
    public override void Render(DrawingContext context)
    {
        if (CoreKind is not { } kind ||
            Foreground is not { } foreground ||
            Size is not (> 0 and var size) ||
            !double.IsFinite(size))
        {
            return;
        }

        var artwork = TablerIconData.GetArtwork(kind, CoreIsFilled, CoreCanFallbackToOutline);
        if (artwork is null)
        {
            return;
        }

        // Draw transparent hit-test area matching LucideIcon pointer behavior.
        context.DrawRectangle(Brushes.Transparent, null, new Rect(0, 0, Bounds.Width, Bounds.Height));

        Pen? pen = null;
        if (artwork.RequiresPen)
        {
            var strokeWidth = StrokeWidth;
            if (strokeWidth > 0 && double.IsFinite(strokeWidth))
            {
                if (_strokePen is null)
                {
                    _strokePen = new Pen(foreground, strokeWidth, null, PenLineCap.Round, PenLineJoin.Round);
                }
                else
                {
                    _strokePen.Brush = foreground;
                    _strokePen.Thickness = strokeWidth;
                }

                pen = _strokePen;
            }
        }

        var scale = size / RawIconSize;
        if (Math.Abs(scale - 1d) > 1e-6)
        {
            using (context.PushTransform(Matrix.CreateScale(scale, scale)))
            {
                artwork.Draw(context, foreground, pen);
            }
        }
        else
        {
            artwork.Draw(context, foreground, pen);
        }
    }

    private Size GetIconSize()
    {
        var size = Size;
        return double.IsFinite(size) && size > 0 ? new Size(size, size) : default;
    }
}
