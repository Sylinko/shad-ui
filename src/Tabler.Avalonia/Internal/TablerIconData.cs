using System.Buffers.Binary;
using System.Collections.Concurrent;
using System.Runtime.CompilerServices;
using Avalonia;
using Avalonia.Media;

namespace Tabler.Avalonia.Internal;

/// <summary>
/// Provides O(1) indexed access and on-demand binary geometry decoding over <c>TablerIcons.bin</c>.
/// </summary>
internal static class TablerIconData
{
    private static readonly ConcurrentDictionary<uint, TablerArtwork> Cache = new();
    private static readonly Lazy<BinaryStore> Store = new(LoadStore, LazyThreadSafetyMode.ExecutionAndPublication);
    private static readonly Lazy<Dictionary<uint, TablerIconKind>> CanonicalByOutlineOffset =
        new(BuildCanonicalOutlineMap, LazyThreadSafetyMode.ExecutionAndPublication);

    public static bool HasOutline(TablerIconKind kind) => Store.Value.GetOffset((int)kind, isFilled: false) != 0;

    public static bool HasFilled(TablerIconKind kind) => Store.Value.GetOffset((int)kind, isFilled: true) != 0;

    public static TablerIconKind Normalize(TablerIconKind kind)
    {
        if (Enum.IsDefined(kind))
        {
            return kind;
        }

        var outlineOffset = Store.Value.GetOffset((int)kind, isFilled: false);
        if (outlineOffset == 0)
        {
            return kind;
        }

        return CanonicalByOutlineOffset.Value.GetValueOrDefault(outlineOffset, kind);
    }

    public static TablerArtwork? GetArtwork(TablerIconKind kind, bool isFilled, bool canFallbackToOutline = false)
    {
        var store = Store.Value;
        var offset = store.GetOffset((int)kind, isFilled);
        if (offset == 0 && isFilled && canFallbackToOutline)
        {
            offset = store.GetOffset((int)kind, isFilled: false);
        }

        if (offset == 0)
        {
            return null;
        }

        return Cache.GetOrAdd(offset, static (off, state) => state.DecodeArtwork(off), store);
    }

    private static Dictionary<uint, TablerIconKind> BuildCanonicalOutlineMap()
    {
        var store = Store.Value;
        var values = Enum.GetValues<TablerIconKind>();
        var map = new Dictionary<uint, TablerIconKind>(values.Length);
        foreach (var value in values)
        {
            var offset = store.GetOffset((int)value, isFilled: false);
            if (offset != 0)
            {
                map.TryAdd(offset, value);
            }
        }

        return map;
    }

    private static BinaryStore LoadStore()
    {
        var stream = typeof(TablerIconData).Assembly.GetManifestResourceStream("TablerIcons.bin")
            ?? throw new InvalidDataException("Missing embedded resource 'TablerIcons.bin'.");

        if (stream is UnmanagedMemoryStream unmanaged)
        {
            unsafe
            {
                if (unmanaged.PositionPointer is not null && unmanaged.Length <= int.MaxValue)
                {
                    return new BinaryStore(unmanaged, unmanaged.PositionPointer, (int)unmanaged.Length);
                }
            }
        }

        using (stream)
        {
            if (stream.Length > int.MaxValue)
            {
                throw new InvalidDataException("TablerIcons.bin exceeds supported size.");
            }

            var bytes = new byte[stream.Length];
            stream.ReadExactly(bytes);
            return new BinaryStore(bytes);
        }
    }

    private sealed unsafe class BinaryStore
    {
        // Retain the UnmanagedMemoryStream instance so its underlying assembly resource memory remains valid.
        private readonly UnmanagedMemoryStream? _unmanagedStream;
        private readonly byte* _unmanagedPointer;
        private readonly byte[]? _managedBuffer;
        private readonly int _length;
        private readonly int _slotCount;

        public BinaryStore(UnmanagedMemoryStream unmanagedStream, byte* pointer, int length)
        {
            _unmanagedStream = unmanagedStream;
            _unmanagedPointer = pointer;
            _length = length;
            _slotCount = ValidateHeader(GetSpan());
        }

        public BinaryStore(byte[] buffer)
        {
            _managedBuffer = buffer;
            _length = buffer.Length;
            _slotCount = ValidateHeader(GetSpan());
        }

        public uint GetOffset(int slot, bool isFilled)
        {
            if ((uint)slot >= (uint)_slotCount)
            {
                return 0;
            }

            var span = GetSpan();
            var entryOffset = TablerBinaryFormat.HeaderSize + slot * TablerBinaryFormat.SlotEntrySize + (isFilled ? 4 : 0);
            var offset = BinaryPrimitives.ReadUInt32LittleEndian(span.Slice(entryOffset, 4));
            GC.KeepAlive(_unmanagedStream);
            return offset;
        }

        public TablerArtwork DecodeArtwork(uint offset)
        {
            var span = GetSpan();
            if (offset == 0 || offset >= (uint)_length)
            {
                throw new InvalidDataException($"Invalid Tabler artwork offset: {offset}.");
            }

            var cursor = (int)offset;
            var layerMask = (TablerLayerFlags)span[cursor++];
            if ((layerMask & ~(TablerLayerFlags.Stroke | TablerLayerFlags.Fill | TablerLayerFlags.FillAndStroke | TablerLayerFlags.HalfOpacityStroke)) != 0 ||
                layerMask == TablerLayerFlags.None)
            {
                throw new InvalidDataException($"Invalid Tabler layer mask: 0x{(byte)layerMask:X2}.");
            }

            var stroke = (layerMask & TablerLayerFlags.Stroke) != 0 ? DecodeLayer(span, ref cursor) : null;
            var fill = (layerMask & TablerLayerFlags.Fill) != 0 ? DecodeLayer(span, ref cursor) : null;
            var fillAndStroke = (layerMask & TablerLayerFlags.FillAndStroke) != 0 ? DecodeLayer(span, ref cursor) : null;
            var halfOpacityStroke = (layerMask & TablerLayerFlags.HalfOpacityStroke) != 0 ? DecodeLayer(span, ref cursor) : null;

            GC.KeepAlive(_unmanagedStream);
            return new TablerArtwork(stroke, fill, fillAndStroke, halfOpacityStroke);
        }

        private ReadOnlySpan<byte> GetSpan() =>
            _managedBuffer is not null
                ? _managedBuffer
                : new ReadOnlySpan<byte>(_unmanagedPointer, _length);

        private static int ValidateHeader(ReadOnlySpan<byte> span)
        {
            if (span.Length < TablerBinaryFormat.HeaderSize)
            {
                throw new InvalidDataException("Truncated TablerIcons.bin header.");
            }

            var magic = BinaryPrimitives.ReadUInt32LittleEndian(span);
            if (magic != TablerBinaryFormat.Magic)
            {
                throw new InvalidDataException($"Unsupported TablerIcons.bin magic: 0x{magic:X8}.");
            }

            var slotCount = BinaryPrimitives.ReadInt32LittleEndian(span.Slice(4, 4));
            var iconCount = BinaryPrimitives.ReadInt32LittleEndian(span.Slice(8, 4));
            var tableEnd = TablerBinaryFormat.HeaderSize + (long)slotCount * TablerBinaryFormat.SlotEntrySize;
            if (slotCount < 0 || iconCount < 0 || tableEnd > span.Length)
            {
                throw new InvalidDataException("Corrupt TablerIcons.bin index table.");
            }

            return slotCount;
        }

        private static StreamGeometry DecodeLayer(ReadOnlySpan<byte> span, ref int cursor)
        {
            if (cursor >= span.Length)
            {
                throw new EndOfStreamException("Unexpected end of Tabler layer header.");
            }

            var precision = span[cursor++];
            if (precision > TablerBinaryFormat.MaxDecimalPrecision && precision != TablerBinaryFormat.Float64Precision)
            {
                throw new InvalidDataException($"Unknown Tabler coordinate precision: {precision}.");
            }

            var payloadLength = Read7BitEncodedInt(span, ref cursor);
            if (payloadLength <= 0 || cursor + payloadLength > span.Length)
            {
                throw new InvalidDataException("Invalid Tabler layer payload length.");
            }

            var payload = span.Slice(cursor, payloadLength);
            cursor += payloadLength;

            var scale = precision == TablerBinaryFormat.Float64Precision ? 1d : Math.Pow(10d, precision);
            var geometry = new StreamGeometry();
            var localCursor = 0;
            var isFigureOpen = false;

            using (var output = geometry.Open())
            {
                while (localCursor < payload.Length)
                {
                    var op = (TablerPathOp)payload[localCursor++];
                    switch (op)
                    {
                        case TablerPathOp.FillRuleEvenOdd:
                            output.SetFillRule(FillRule.EvenOdd);
                            break;
                        case TablerPathOp.FillRuleNonZero:
                            output.SetFillRule(FillRule.NonZero);
                            break;
                        case TablerPathOp.BeginFilled:
                        case TablerPathOp.BeginUnfilled:
                            if (isFigureOpen)
                            {
                                throw new InvalidDataException("Nested Tabler figure.");
                            }

                            output.BeginFigure(ReadPoint(payload, ref localCursor, precision, scale), op == TablerPathOp.BeginFilled);
                            isFigureOpen = true;
                            break;
                        case TablerPathOp.LineStroked:
                        case TablerPathOp.LineUnstroked:
                            EnsureFigureOpen(isFigureOpen);
                            output.LineTo(ReadPoint(payload, ref localCursor, precision, scale), op == TablerPathOp.LineStroked);
                            break;
                        case TablerPathOp.QuadraticStroked:
                        case TablerPathOp.QuadraticUnstroked:
                            EnsureFigureOpen(isFigureOpen);
                            output.QuadraticBezierTo(
                                ReadPoint(payload, ref localCursor, precision, scale),
                                ReadPoint(payload, ref localCursor, precision, scale),
                                op == TablerPathOp.QuadraticStroked);
                            break;
                        case TablerPathOp.CubicStroked:
                        case TablerPathOp.CubicUnstroked:
                            EnsureFigureOpen(isFigureOpen);
                            output.CubicBezierTo(
                                ReadPoint(payload, ref localCursor, precision, scale),
                                ReadPoint(payload, ref localCursor, precision, scale),
                                ReadPoint(payload, ref localCursor, precision, scale),
                                op == TablerPathOp.CubicStroked);
                            break;
                        case >= TablerPathOp.ArcBase and <= TablerPathOp.ArcEnd:
                        {
                            EnsureFigureOpen(isFigureOpen);
                            var flags = op - TablerPathOp.ArcBase;
                            var isLargeArc = (flags & 1) != 0;
                            var sweepDirection = (flags & 2) != 0 ? SweepDirection.Clockwise : SweepDirection.CounterClockwise;
                            var isStroked = (flags & 4) != 0;
                            var endPoint = ReadPoint(payload, ref localCursor, precision, scale);
                            var size = new Size(
                                ReadNumber(payload, ref localCursor, precision, scale),
                                ReadNumber(payload, ref localCursor, precision, scale));
                            var rotationAngle = ReadNumber(payload, ref localCursor, precision, scale);
                            output.ArcTo(endPoint, size, rotationAngle, isLargeArc, sweepDirection, isStroked);
                            break;
                        }
                        case TablerPathOp.EndOpen:
                        case TablerPathOp.EndClosed:
                            EnsureFigureOpen(isFigureOpen);
                            output.EndFigure(op == TablerPathOp.EndClosed);
                            isFigureOpen = false;
                            break;
                        default:
                            throw new InvalidDataException($"Unknown Tabler path opcode: 0x{(byte)op:X2}.");
                    }
                }
            }

            if (isFigureOpen)
            {
                throw new InvalidDataException("Unclosed Tabler figure.");
            }

            return geometry;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static void EnsureFigureOpen(bool isFigureOpen)
        {
            if (!isFigureOpen)
            {
                throw new InvalidDataException("Tabler path command outside figure.");
            }
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static Point ReadPoint(ReadOnlySpan<byte> span, ref int cursor, byte precision, double scale) =>
            new(ReadNumber(span, ref cursor, precision, scale), ReadNumber(span, ref cursor, precision, scale));

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static double ReadNumber(ReadOnlySpan<byte> span, ref int cursor, byte precision, double scale)
        {
            if (precision == TablerBinaryFormat.Float64Precision)
            {
                if (cursor + 8 > span.Length)
                {
                    throw new EndOfStreamException("Truncated Float64 coordinate.");
                }

                var value = BinaryPrimitives.ReadDoubleLittleEndian(span.Slice(cursor, 8));
                cursor += 8;
                if (!double.IsFinite(value))
                {
                    throw new InvalidDataException("Non-finite Tabler coordinate.");
                }

                return value;
            }

            var encoded = Read7BitEncodedUInt64(span, ref cursor);
            var signed = (long)(encoded >> 1) ^ -((long)encoded & 1L);
            return signed / scale;
        }

        private static int Read7BitEncodedInt(ReadOnlySpan<byte> span, ref int cursor)
        {
            var result = 0;
            var shift = 0;
            while (shift < 35)
            {
                if (cursor >= span.Length)
                {
                    throw new EndOfStreamException("Truncated 7-bit integer.");
                }

                var b = span[cursor++];
                result |= (b & 0x7F) << shift;
                if ((b & 0x80) == 0)
                {
                    return result;
                }

                shift += 7;
            }

            throw new InvalidDataException("Invalid 7-bit integer.");
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static ulong Read7BitEncodedUInt64(ReadOnlySpan<byte> span, ref int cursor)
        {
            ulong result = 0;
            var shift = 0;
            while (shift < 70)
            {
                if (cursor >= span.Length)
                {
                    throw new EndOfStreamException("Truncated 7-bit UInt64.");
                }

                var b = span[cursor++];
                result |= (ulong)(b & 0x7F) << shift;
                if ((b & 0x80) == 0)
                {
                    return result;
                }

                shift += 7;
            }

            throw new InvalidDataException("Invalid 7-bit UInt64.");
        }
    }
}
