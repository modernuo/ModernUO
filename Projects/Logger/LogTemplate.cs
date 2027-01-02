/*************************************************************************
 * ModernUO                                                              *
 * Copyright 2019-2026 - ModernUO Development Team                       *
 * Email: hi@modernuo.com                                                *
 * File: LogTemplate.cs                                                  *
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
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json;

namespace Server.Logging;

/// <summary>A <c>{Name:format}</c> placeholder of a <see cref="LogTemplate"/>.</summary>
internal sealed class LogHole
{
    public readonly string Name;
    public readonly string Format;
    public readonly byte[] Utf8Name;
    public readonly JsonEncodedText JsonName;
    public readonly string RawText;
    public readonly byte[] Raw;

    public LogHole(string name, string format, string raw)
    {
        Name = name;
        Format = format;
        Utf8Name = Encoding.UTF8.GetBytes(name);
        JsonName = JsonEncodedText.Encode(name);
        RawText = raw;
        Raw = Encoding.UTF8.GetBytes(raw);
    }
}

/// <summary>
/// A parsed message template. Placeholders take the arguments in order; one without an argument is
/// written as it stands.
/// </summary>
internal sealed class LogTemplate
{
    // Call sites pass literals, so the cache settles at one entry each; the cap covers built templates
    private const int MaxCached = 4096;

    private static readonly ConcurrentDictionary<string, LogTemplate> _cache = new(ReferenceComparer.Instance);
    private static int _cached;

    public readonly string Text;
    public readonly LogHole[] Holes;

    // Literals[i] comes before Holes[i]; the last one ends the message
    public readonly byte[][] Literals;
    public readonly string[] TextLiterals;

    private LogTemplate(string text)
    {
        Text = text;

        var holes = new List<LogHole>();
        var literals = new List<string>();
        var literal = new StringBuilder();

        for (var i = 0; i < text.Length; i++)
        {
            var c = text[i];
            if (c is '{' or '}' && i + 1 < text.Length && text[i + 1] == c)
            {
                literal.Append(c);
                i++;
            }
            else if (c == '{' && TryParseHole(text, i, out var hole, out var end))
            {
                literals.Add(literal.ToString());
                literal.Clear();
                holes.Add(hole);
                i = end;
            }
            else
            {
                literal.Append(c);
            }
        }

        literals.Add(literal.ToString());
        Holes = [..holes];
        TextLiterals = [..literals];
        Literals = Array.ConvertAll(TextLiterals, Encoding.UTF8.GetBytes);
    }

    public static LogTemplate Get(string text)
    {
        if (_cache.TryGetValue(text, out var template))
        {
            return template;
        }

        template = new LogTemplate(text);
        if (_cached < MaxCached && _cache.TryAdd(text, template))
        {
            _cached++;
        }

        return template;
    }

    private static bool TryParseHole(string text, int start, out LogHole hole, out int end)
    {
        hole = null;
        end = text.IndexOf('}', start);
        if (end < 0)
        {
            return false;
        }

        var body = text.AsSpan(start + 1, end - start - 1);
        string format = null;
        var colon = body.IndexOf(':');
        if (colon >= 0)
        {
            format = body[(colon + 1)..].ToString();
            body = body[..colon];
        }

        // Structured-logging hints (@ and $); every value is logged as a scalar here
        if (body.Length > 0 && (body[0] is '@' or '$'))
        {
            body = body[1..];
        }

        if (body.IsEmpty)
        {
            return false;
        }

        foreach (var c in body)
        {
            if (!char.IsLetterOrDigit(c) && c != '_')
            {
                return false;
            }
        }

        hole = new LogHole(body.ToString(), format, text.Substring(start, end - start + 1));
        return true;
    }

    private sealed class ReferenceComparer : IEqualityComparer<string>
    {
        public static readonly ReferenceComparer Instance = new();

        public bool Equals(string x, string y) => ReferenceEquals(x, y);

        public int GetHashCode(string obj) => RuntimeHelpers.GetHashCode(obj);
    }
}
