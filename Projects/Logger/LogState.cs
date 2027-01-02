/*************************************************************************
 * ModernUO                                                              *
 * Copyright 2019-2026 - ModernUO Development Team                       *
 * Email: hi@modernuo.com                                                *
 * File: LogState.cs                                                     *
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
using System.Collections.Generic;
using System.Text;
using System.Text.Json;
using ZLogger;

namespace Server.Logging;

/// <summary>The arguments of a log call, held by type so that none is boxed.</summary>
internal interface ILogArgs
{
    int Count { get; }
    object Get(int index);
    Type GetType(int index);
    void Write(int index, IBufferWriter<byte> output, string format);
    void WriteJson(int index, Utf8JsonWriter json);
}

internal readonly struct NoLogArgs : ILogArgs
{
    public int Count => 0;
    public object Get(int index) => null;
    public Type GetType(int index) => typeof(string);
    public void Write(int index, IBufferWriter<byte> output, string format)
    {
    }

    public void WriteJson(int index, Utf8JsonWriter json) => json.WriteNullValue();
}

/// <summary>One argument followed by the rest.</summary>
internal readonly struct LogArgs<T, TRest> : ILogArgs where TRest : struct, ILogArgs
{
    private readonly LogValue<T> _first;
    private readonly TRest _rest;

    public LogArgs(LogValue<T> first, TRest rest)
    {
        _first = first;
        _rest = rest;
    }

    public int Count => 1 + _rest.Count;

    public object Get(int index) => index == 0 ? _first.Boxed : _rest.Get(index - 1);

    public Type GetType(int index) => index == 0 ? _first.Type : _rest.GetType(index - 1);

    public void Write(int index, IBufferWriter<byte> output, string format)
    {
        if (index == 0)
        {
            _first.Write(output, format);
        }
        else
        {
            _rest.Write(index - 1, output, format);
        }
    }

    public void WriteJson(int index, Utf8JsonWriter json)
    {
        if (index == 0)
        {
            _first.WriteJson(json);
        }
        else
        {
            _rest.WriteJson(index - 1, json);
        }
    }
}

/// <summary>For calls with more arguments than <see cref="ILogger"/> has overloads for.</summary>
internal readonly struct LogArgArray : ILogArgs
{
    private readonly object[] _values;

    public LogArgArray(object[] args, LogTemplate template)
    {
        _values = new object[args.Length];
        for (var i = 0; i < args.Length; i++)
        {
            _values[i] = LogValue.Capture(args[i], i < template.Holes.Length ? template.Holes[i].Format : null);
        }
    }

    public int Count => _values.Length;

    public object Get(int index) => _values[index];

    public Type GetType(int index) => _values[index]?.GetType() ?? typeof(string);

    public void Write(int index, IBufferWriter<byte> output, string format) =>
        LogValue.WriteCaptured(output, _values[index], format);

    public void WriteJson(int index, Utf8JsonWriter json) => LogValue.WriteJsonCaptured(json, _values[index]);
}

/// <summary>
/// What <see cref="ModernUOLogger"/> hands to the providers. ZLogger formats it without boxing; any other
/// provider reads the named values and the template the way it reads those of Microsoft's own extensions.
/// </summary>
internal readonly struct LogState<TArgs> : IZLoggerFormattable, IReadOnlyList<KeyValuePair<string, object>>
    where TArgs : struct, ILogArgs
{
    public static readonly Func<LogState<TArgs>, Exception, string> Formatter = static (state, _) => state.ToString();

    private readonly string _message;

    // Null for a message without arguments, which is not parsed
    private readonly LogTemplate _template;
    private readonly TArgs _args;

    public LogState(string message, LogTemplate template, TArgs args)
    {
        _message = message;
        _template = template;
        _args = args;
    }

    public int ParameterCount => _template == null ? 0 : Math.Min(_template.Holes.Length, _args.Count);

    public bool IsSupportUtf8ParameterKey => true;

    public IZLoggerEntry CreateEntry(in LogInfo info) => ZLoggerEntry<LogState<TArgs>>.Create(info, this);

    public override string ToString()
    {
        if (_template == null)
        {
            return _message;
        }

        var output = new ArrayBufferWriter<byte>(256);
        ToString(output);
        return Encoding.UTF8.GetString(output.WrittenSpan);
    }

    public void ToString(IBufferWriter<byte> output)
    {
        if (_template == null)
        {
            LogValue.WriteText(output, _message);
            return;
        }

        var holes = _template.Holes;
        var literals = _template.Literals;
        for (var i = 0; i < holes.Length; i++)
        {
            output.Write(literals[i]);
            if (i < _args.Count)
            {
                _args.Write(i, output, holes[i].Format);
            }
            else
            {
                output.Write(holes[i].Raw);
            }
        }

        output.Write(literals[^1]);
    }

    public string GetOriginalFormat() => _message;

    public void WriteOriginalFormat(IBufferWriter<byte> output) => LogValue.WriteText(output, _message);

    public void WriteJsonParameterKeyValues(
        Utf8JsonWriter json, JsonSerializerOptions options, IKeyNameMutator keyNameMutator = null
    )
    {
        for (var i = 0; i < ParameterCount; i++)
        {
            var hole = _template.Holes[i];
            if (keyNameMutator == null)
            {
                json.WritePropertyName(hole.JsonName);
            }
            else
            {
                WriteMutatedName(json, hole.Name, keyNameMutator);
            }

            _args.WriteJson(i, json);
        }
    }

    private static void WriteMutatedName(Utf8JsonWriter json, string name, IKeyNameMutator mutator)
    {
        if (mutator.IsSupportSlice)
        {
            json.WritePropertyName(mutator.Slice(name));
            return;
        }

        Span<char> buffer = stackalloc char[128];
        json.WritePropertyName(mutator.TryMutate(name, buffer, out var written) ? buffer[..written] : name);
    }

    public ReadOnlySpan<byte> GetParameterKey(int index) => _template.Holes[index].Utf8Name;

    public string GetParameterKeyAsString(int index) => _template.Holes[index].Name;

    public object GetParameterValue(int index) => _args.Get(index);

    public T GetParameterValue<T>(int index) => (T)_args.Get(index);

    public Type GetParameterType(int index) => _args.GetType(index);

    // The named values, then the template under the key Microsoft's extensions use
    int IReadOnlyCollection<KeyValuePair<string, object>>.Count => ParameterCount + 1;

    KeyValuePair<string, object> IReadOnlyList<KeyValuePair<string, object>>.this[int index] => At(index);

    private KeyValuePair<string, object> At(int index) =>
        index == ParameterCount
            ? new KeyValuePair<string, object>("{OriginalFormat}", _message)
            : new KeyValuePair<string, object>(_template.Holes[index].Name, _args.Get(index));

    IEnumerator<KeyValuePair<string, object>> IEnumerable<KeyValuePair<string, object>>.GetEnumerator()
    {
        for (var i = 0; i <= ParameterCount; i++)
        {
            yield return At(i);
        }
    }

    IEnumerator IEnumerable.GetEnumerator() => ((IEnumerable<KeyValuePair<string, object>>)this).GetEnumerator();
}
