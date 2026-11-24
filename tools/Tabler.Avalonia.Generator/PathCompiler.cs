using Avalonia;
using Avalonia.Media;
using Avalonia.Platform;
using Tabler.Avalonia.Internal;

namespace Tabler.Avalonia.Generator;

/// <summary>
/// Compiles SVG path markup strings into compact binary command payloads using Avalonia's managed parser.
/// </summary>
internal sealed class PathCompiler : IGeometryContext
{
    private readonly List<PathCommand> _commands = [];

    public static byte[] Compile(IEnumerable<string> pathDataList)
    {
        var recorder = new PathCompiler();
        var combined = string.Join(' ', pathDataList);
        using var parser = new PathMarkupParser(recorder);
        parser.Parse("F1 " + combined);
        return recorder.Encode();
    }

    public void SetFillRule(FillRule rule) =>
        _commands.Add(new PathCommand(rule == FillRule.EvenOdd ? TablerPathOp.FillRuleEvenOdd : TablerPathOp.FillRuleNonZero, []));

    public void BeginFigure(Point point, bool isFilled = true) =>
        _commands.Add(new PathCommand(isFilled ? TablerPathOp.BeginFilled : TablerPathOp.BeginUnfilled, [point.X, point.Y]));

    public void LineTo(Point point, bool isStroked = true) =>
        _commands.Add(new PathCommand(isStroked ? TablerPathOp.LineStroked : TablerPathOp.LineUnstroked, [point.X, point.Y]));

    public void QuadraticBezierTo(Point control, Point end, bool isStroked = true) =>
        _commands.Add(new PathCommand(
            isStroked ? TablerPathOp.QuadraticStroked : TablerPathOp.QuadraticUnstroked,
            [control.X, control.Y, end.X, end.Y]));

    public void CubicBezierTo(Point first, Point second, Point end, bool isStroked = true) =>
        _commands.Add(new PathCommand(
            isStroked ? TablerPathOp.CubicStroked : TablerPathOp.CubicUnstroked,
            [first.X, first.Y, second.X, second.Y, end.X, end.Y]));

    public void ArcTo(
        Point end,
        Size size,
        double rotationAngle,
        bool isLargeArc,
        SweepDirection sweepDirection,
        bool isStroked = true)
    {
        var flags = (isLargeArc ? 1 : 0) |
                    (sweepDirection == SweepDirection.Clockwise ? 2 : 0) |
                    (isStroked ? 4 : 0);
        _commands.Add(new PathCommand(
            (TablerPathOp)((byte)TablerPathOp.ArcBase + flags),
            [end.X, end.Y, size.Width, size.Height, rotationAngle]));
    }

    public void EndFigure(bool isClosed) =>
        _commands.Add(new PathCommand(isClosed ? TablerPathOp.EndClosed : TablerPathOp.EndOpen, []));

    public void Dispose()
    {
    }

    private byte[] Encode()
    {
        var hasFigure = false;
        var numbers = new List<double>();
        foreach (var command in _commands)
        {
            if (command.Op is TablerPathOp.BeginFilled or TablerPathOp.BeginUnfilled)
            {
                hasFigure = true;
            }

            foreach (var value in command.Values)
            {
                if (!double.IsFinite(value))
                {
                    throw new InvalidDataException("Non-finite coordinate in Tabler path.");
                }

                numbers.Add(value);
            }
        }

        if (!hasFigure)
        {
            throw new InvalidDataException("Tabler path produced no figures.");
        }

        var precision = TablerBinaryFormat.Float64Precision;
        for (byte exponent = 0; exponent <= TablerBinaryFormat.MaxDecimalPrecision; exponent++)
        {
            var scale = Math.Pow(10d, exponent);
            if (numbers.All(n =>
                    Math.Abs(n * scale) < 9e15 &&
                    Math.Abs(Math.Round(n * scale) / scale - n) <= 1e-9))
            {
                precision = exponent;
                break;
            }
        }

        using var payloadStream = new MemoryStream();
        using var payloadWriter = new BinaryWriter(payloadStream);
        var factor = precision == TablerBinaryFormat.Float64Precision ? 1d : Math.Pow(10d, precision);
        foreach (var command in _commands)
        {
            payloadWriter.Write((byte)command.Op);
            foreach (var value in command.Values)
            {
                if (precision == TablerBinaryFormat.Float64Precision)
                {
                    payloadWriter.Write(value);
                }
                else
                {
                    var integer = (long)Math.Round(value * factor);
                    var zigzag = (ulong)((integer << 1) ^ (integer >> 63));
                    Write7BitEncodedUInt64(payloadWriter, zigzag);
                }
            }
        }

        var payload = payloadStream.ToArray();
        using var layerStream = new MemoryStream(payload.Length + 8);
        using var layerWriter = new BinaryWriter(layerStream);
        layerWriter.Write(precision);
        layerWriter.Write7BitEncodedInt(payload.Length);
        layerWriter.Write(payload);
        return layerStream.ToArray();
    }

    private static void Write7BitEncodedUInt64(BinaryWriter writer, ulong value)
    {
        while (value >= 0x80)
        {
            writer.Write((byte)(value | 0x80));
            value >>= 7;
        }

        writer.Write((byte)value);
    }

    private sealed record PathCommand(TablerPathOp Op, double[] Values);
}
