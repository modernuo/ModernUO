/*************************************************************************
 * ModernUO                                                              *
 * Copyright 2019-2026 - ModernUO Development Team                       *
 * Email: hi@modernuo.com                                                *
 * File: LogValue.cs                                                     *
 *                                                                       *
 * This program is free software: you can redistribute it and/or modify  *
 * it under the terms of the GNU General Public License as published by  *
 * the Free Software Foundation, either version 3 of the License, or     *
 * (at your option) any later version.                                   *
 *                                                                       *
 * You should have received a copy of the GNU General Public License     *
 * along with this program.  If not, see <http://www.gnu.org/licenses/>. *
 *************************************************************************/

using System;
using System.Buffers;
using System.Collections;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json;

namespace Server.Logging;

/// <summary>
/// One argument of a log call. A plain value is kept as it is and formatted by the writer. Anything that
/// holds a reference is turned into text right away: the game may change it before the writer runs.
/// </summary>
internal readonly struct LogValue<T>
{
    private readonly T _value;

    // A string, a boxed plain value, or null
    private readonly object _captured;

    private static bool IsPlain
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        get => typeof(T).IsValueType && !RuntimeHelpers.IsReferenceOrContainsReferences<T>();
    }

    public LogValue(T value, LogTemplate template, int index)
    {
        if (IsPlain)
        {
            _value = value;
        }
        else
        {
            _captured = value is string text
                ? text
                : LogValue.Capture(value, index < template.Holes.Length ? template.Holes[index].Format : null);
        }
    }

    public object Boxed => IsPlain ? _value : _captured;

    public Type Type => IsPlain ? typeof(T) : _captured?.GetType() ?? typeof(string);

    public void Write(IBufferWriter<byte> output, string format)
    {
        if (IsPlain)
        {
            LogValue.Write(output, _value, format);
        }
        else
        {
            LogValue.WriteCaptured(output, _captured, format);
        }
    }

    public void WriteJson(Utf8JsonWriter json)
    {
        if (!IsPlain)
        {
            LogValue.WriteJsonCaptured(json, _captured);
        }
        else if (typeof(T) == typeof(int))
        {
            json.WriteNumberValue((int)(object)_value);
        }
        else if (typeof(T) == typeof(long))
        {
            json.WriteNumberValue((long)(object)_value);
        }
        else if (typeof(T) == typeof(bool))
        {
            json.WriteBooleanValue((bool)(object)_value);
        }
        else
        {
            LogValue.WriteJsonCaptured(json, _value);
        }
    }
}

internal static class LogValue
{
    private const int MaxFormatBuffer = 4096;

    public static object Capture(object value, string format) =>
        value switch
        {
            null                                             => null,
            string                                           => value,
            ValueType and (IConvertible or ISpanFormattable) => value,
            IEnumerable items                                => Join(items),
            IFormattable formattable                         => formattable.ToString(format, CultureInfo.InvariantCulture),
            _                                                => value.ToString()
        };

    private static string Join(IEnumerable items)
    {
        var text = new StringBuilder("[");
        foreach (var item in items)
        {
            if (text.Length > 1)
            {
                text.Append(", ");
            }

            text.Append(CultureInfo.InvariantCulture, $"{item}");
        }

        return text.Append(']').ToString();
    }

    public static void WriteCaptured(IBufferWriter<byte> output, object value, string format)
    {
        if (value is null or string)
        {
            WriteText(output, (string)value ?? "null");
        }
        else
        {
            Write(output, value, format);
        }
    }

    public static void Write<T>(IBufferWriter<byte> output, T value, string format)
    {
        if (value is IUtf8SpanFormattable)
        {
            for (var size = 64; size <= MaxFormatBuffer; size *= 4)
            {
                if (((IUtf8SpanFormattable)value).TryFormat(output.GetSpan(size), out var written, format, CultureInfo.InvariantCulture))
                {
                    output.Advance(written);
                    return;
                }
            }
        }
        else if (value is ISpanFormattable)
        {
            Span<char> chars = stackalloc char[256];
            if (((ISpanFormattable)value).TryFormat(chars, out var written, format, CultureInfo.InvariantCulture))
            {
                WriteText(output, chars[..written]);
                return;
            }
        }

        WriteText(
            output,
            value is IFormattable ? ((IFormattable)value).ToString(format, CultureInfo.InvariantCulture) : value?.ToString() ?? "null"
        );
    }

    public static void WriteText(IBufferWriter<byte> output, ReadOnlySpan<char> text)
    {
        if (!text.IsEmpty)
        {
            Encoding.UTF8.GetBytes(text, output);
        }
    }

    public static void WriteJsonCaptured(Utf8JsonWriter json, object value)
    {
        switch (value)
        {
            case null:
                {
                    json.WriteNullValue();
                    break;
                }
            case string text:
                {
                    json.WriteStringValue(text);
                    break;
                }
            case bool flag:
                {
                    json.WriteBooleanValue(flag);
                    break;
                }
            case byte or sbyte or short or ushort or int or uint or long:
                {
                    json.WriteNumberValue(Convert.ToInt64(value));
                    break;
                }
            case ulong number:
                {
                    json.WriteNumberValue(number);
                    break;
                }
            case float number when float.IsFinite(number):
                {
                    json.WriteNumberValue(number);
                    break;
                }
            case double number when double.IsFinite(number):
                {
                    json.WriteNumberValue(number);
                    break;
                }
            case decimal number:
                {
                    json.WriteNumberValue(number);
                    break;
                }
            case DateTime or DateTimeOffset:
                {
                    json.WriteStringValue(((IFormattable)value).ToString("O", CultureInfo.InvariantCulture));
                    break;
                }
            case IFormattable formattable:
                {
                    json.WriteStringValue(formattable.ToString(null, CultureInfo.InvariantCulture));
                    break;
                }
            default:
                {
                    json.WriteStringValue(value.ToString());
                    break;
                }
        }
    }
}
