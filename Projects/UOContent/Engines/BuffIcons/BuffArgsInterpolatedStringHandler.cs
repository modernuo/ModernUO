using System;
using System.Runtime.CompilerServices;
using Server.Buffers;
using Server.Mobiles;

namespace Server.Engines.BuffIcons;

/// <summary>
/// Builds a buff icon's arguments only when the player will be shown the icon.
/// Otherwise the compiler skips every hole, so nothing is formatted or allocated.
/// </summary>
[InterpolatedStringHandler]
public ref struct BuffArgsInterpolatedStringHandler
{
    private RawInterpolatedStringHandler _handler;

    public BuffArgsInterpolatedStringHandler(
        int literalLength, int formattedCount, PlayerMobile player, BuffIcon icon, out bool shouldAppend
    )
    {
        ShouldAppend = shouldAppend = player.CanShowBuff(icon);
        _handler = shouldAppend ? new RawInterpolatedStringHandler(literalLength, formattedCount) : default;
    }

    public bool ShouldAppend { get; }

    public void AppendLiteral(string value) => _handler.AppendLiteral(value);

    public void AppendFormatted<T>(T value) => _handler.AppendFormatted(value);

    public void AppendFormatted<T>(T value, string format)
    {
        // '#' marks an integer argument as a cliloc ("#<value>"), as in property lists. Integers only: on a
        // float/double/decimal '#' stays the standard numeric format.
        if (format == "#" && value is int or uint or long or ulong or short or ushort or byte or sbyte)
        {
            _handler.AppendLiteral("#");
            _handler.AppendFormatted(value);
            return;
        }

        _handler.AppendFormatted(value, format);
    }

    public void AppendFormatted<T>(T value, int alignment) => _handler.AppendFormatted(value, alignment);

    public void AppendFormatted<T>(T value, int alignment, string format) =>
        _handler.AppendFormatted(value, alignment, format);

    public void AppendFormatted(ReadOnlySpan<char> value) => _handler.AppendFormatted(value);

    public void AppendFormatted(ReadOnlySpan<char> value, int alignment = 0, string format = null) =>
        _handler.AppendFormatted(value, alignment, format);

    public void AppendFormatted(string value) => _handler.AppendFormatted(value);

    public void AppendFormatted(string value, int alignment = 0, string format = null) =>
        _handler.AppendFormatted(value, alignment, format);

    public string ToStringAndClear()
    {
        var result = _handler.Text.ToString();
        _handler.Clear();
        return result;
    }
}
