using Avalonia.Media;

namespace Tabler.Avalonia.Internal;

/// <summary>
/// Holds decoded Avalonia <see cref="Geometry"/> layers for a single Tabler icon variant.
/// </summary>
internal sealed class TablerArtwork(
    Geometry? stroke,
    Geometry? fill,
    Geometry? fillAndStroke,
    Geometry? halfOpacityStroke)
{
    public Geometry? Stroke { get; } = stroke;

    public Geometry? Fill { get; } = fill;

    public Geometry? FillAndStroke { get; } = fillAndStroke;

    public Geometry? HalfOpacityStroke { get; } = halfOpacityStroke;

    public bool RequiresPen => Stroke is not null || FillAndStroke is not null || HalfOpacityStroke is not null;

    public void Draw(DrawingContext context, IBrush foreground, Pen? pen)
    {
        if (Fill is not null)
        {
            context.DrawGeometry(foreground, null, Fill);
        }

        if (FillAndStroke is not null)
        {
            context.DrawGeometry(foreground, pen, FillAndStroke);
        }

        if (Stroke is not null && pen is not null)
        {
            context.DrawGeometry(null, pen, Stroke);
        }

        if (HalfOpacityStroke is not null && pen is not null)
        {
            using (context.PushOpacity(0.5))
            {
                context.DrawGeometry(null, pen, HalfOpacityStroke);
            }
        }
    }
}
