/*************************************************************************
 * ModernUO                                                              *
 * Copyright 2019-2026 - ModernUO Development Team                       *
 * Email: hi@modernuo.com                                                *
 * File: FileLogFormatter.cs                                             *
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
using System.Globalization;
using System.IO;
using Serilog.Events;
using Serilog.Formatting;
using Serilog.Parsing;

namespace Server.Logging;

/// <summary>
/// Renders a <see cref="FileLog"/> entry straight into the file's writer. Serilog's own rendering
/// turns every property into a string first (<c>IFormattable.ToString</c> or <c>ToString</c>);
/// this writes strings as-is, formats <see cref="ISpanFormattable"/> values into a stack buffer,
/// and streams a <see cref="HexDump"/> row by row, so formatting allocates nothing.
/// </summary>
public sealed class FileLogFormatter : ITextFormatter
{
    public static readonly FileLogFormatter Instance = new();

    public void Format(LogEvent logEvent, TextWriter output)
    {
        foreach (var token in logEvent.MessageTemplate.Tokens)
        {
            if (token is PropertyToken property && logEvent.Properties.TryGetValue(property.PropertyName, out var value))
            {
                WriteValue(value, property.Format, output);
            }
            else
            {
                token.Render(logEvent.Properties, output, CultureInfo.InvariantCulture);
            }
        }

        output.WriteLine();
        output.WriteLine();
    }

    private static void WriteValue(LogEventPropertyValue value, string format, TextWriter output)
    {
        switch (value)
        {
            case ScalarValue { Value: HexDump dump }:
                {
                    // An event is formatted once, by the one file it is routed to
                    try
                    {
                        dump.WriteTo(output);
                    }
                    finally
                    {
                        dump.Release();
                    }

                    return;
                }
            case ScalarValue { Value: string text }:
                {
                    output.Write(text);
                    return;
                }
            case ScalarValue { Value: ISpanFormattable formattable } when TryWrite(formattable, format, output):
                {
                    return;
                }
        }

        value.Render(output, format, CultureInfo.InvariantCulture);
    }

    private static bool TryWrite(ISpanFormattable value, string format, TextWriter output)
    {
        Span<char> buffer = stackalloc char[64];
        if (!value.TryFormat(buffer, out var written, format, CultureInfo.InvariantCulture))
        {
            return false;
        }

        output.Write(buffer[..written]);
        return true;
    }
}
