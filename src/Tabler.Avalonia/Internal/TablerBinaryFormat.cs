namespace Tabler.Avalonia.Internal;

/// <summary>
/// Shared binary format constants and layer/opcode definitions for TablerIcons.bin.
/// </summary>
internal static class TablerBinaryFormat
{
    public const uint Magic = 0x01494254; // 'T', 'B', 'I', 1
    public const int HeaderSize = 12;     // uint Magic + int SlotCount + int IconCount
    public const int SlotEntrySize = 8;   // uint OutlineOffset + uint FilledOffset
    public const byte Float64Precision = 255;
    public const byte MaxDecimalPrecision = 6;
}

/// <summary>
/// Rendering layer bitmask stored at the start of each icon artwork record.
/// </summary>
[Flags]
internal enum TablerLayerFlags : byte
{
    None = 0,
    Stroke = 1 << 0,
    Fill = 1 << 1,
    FillAndStroke = 1 << 2,
    HalfOpacityStroke = 1 << 3
}

/// <summary>
/// Single-byte path opcodes encoding figure/segment flags directly without separate flag bytes.
/// </summary>
internal enum TablerPathOp : byte
{
    BeginFilled = 0x01,
    BeginUnfilled = 0x02,
    LineStroked = 0x03,
    LineUnstroked = 0x04,
    QuadraticStroked = 0x05,
    QuadraticUnstroked = 0x06,
    CubicStroked = 0x07,
    CubicUnstroked = 0x08,
    ArcBase = 0x09, // 0x09..0x10: bits [0]=isLargeArc, [1]=isClockwise, [2]=isStroked
    ArcEnd = 0x10,
    EndOpen = 0x11,
    EndClosed = 0x12,
    FillRuleEvenOdd = 0x13,
    FillRuleNonZero = 0x14
}
