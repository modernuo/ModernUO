/*************************************************************************
 * ModernUO                                                              *
 * Copyright 2019-2026 - ModernUO Development Team                       *
 * Email: hi@modernuo.com                                                *
 * File: Rectangle2DConverter.cs                                         *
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
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Server.Json;

/// <summary>
/// Reads a <see cref="Rectangle2D"/> from <c>[x, y, w, h]</c>, a string, or an object with <c>x/y/w/h</c>,
/// <c>x1/y1/x2/y2</c> or <c>start/end</c> (end exclusive). Writes <c>x1/y1/x2/y2</c>.
/// </summary>
public class Rectangle2DConverter : JsonConverter<Rectangle2D>
{
    private static readonly Point2DConverter _pointConverter = new();

    private static Rectangle2D DeserializeArray(ref Utf8JsonReader reader)
    {
        Span<int> data = stackalloc int[4];
        var count = 0;

        while (reader.Read() && reader.TokenType != JsonTokenType.EndArray)
        {
            if (reader.TokenType != JsonTokenType.Number || count == 4)
            {
                throw new JsonException("Rectangle2D must be an array of x, y, w, h");
            }

            data[count++] = reader.GetInt32();
        }

        if (count != 4)
        {
            throw new JsonException("Rectangle2D must be an array of x, y, w, h");
        }

        return new Rectangle2D(data[0], data[1], data[2], data[3]);
    }

    private static Rectangle2D DeserializeObj(ref Utf8JsonReader reader, JsonSerializerOptions options)
    {
        Span<int> data = stackalloc int[4];
        data.Clear();

        // 0 - x/y/w/h, 1 - x1/y1/x2/y2, 2 - start/end
        var objType = -1;

        while (true)
        {
            reader.Read();
            if (reader.TokenType == JsonTokenType.EndObject)
            {
                break;
            }

            if (reader.TokenType != JsonTokenType.PropertyName)
            {
                throw new JsonException("Invalid json structure for Rectangle2D object");
            }

            var key = reader.GetString();
            reader.Read();

            var (type, index) = key switch
            {
                "x"      => (0, 0),
                "y"      => (0, 1),
                "w"      => (0, 2),
                "width"  => (0, 2),
                "h"      => (0, 3),
                "height" => (0, 3),
                "x1"     => (1, 0),
                "y1"     => (1, 1),
                "x2"     => (1, 2),
                "y2"     => (1, 3),
                "start"  => (2, 0),
                "end"    => (2, 2),
                _        => throw new JsonException($"Invalid property {key} for Rectangle2D")
            };

            if (objType > -1 && objType != type)
            {
                throw new JsonException("Rectangle2D must have one of x/y/w/h, x1/y1/x2/y2 or start/end.");
            }

            objType = type;

            if (type == 2)
            {
                var point = _pointConverter.Read(ref reader, typeof(Point2D), options);
                data[index] = point.X;
                data[index + 1] = point.Y;
            }
            else
            {
                data[index] = reader.GetInt32();
            }
        }

        return objType == 0
            ? new Rectangle2D(data[0], data[1], data[2], data[3])
            : new Rectangle2D(new Point2D(data[0], data[1]), new Point2D(data[2], data[3]));
    }

    public override Rectangle2D Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) =>
        reader.TokenType switch
        {
            JsonTokenType.String      => Rectangle2D.Parse(reader.GetString(), null),
            JsonTokenType.StartArray  => DeserializeArray(ref reader),
            JsonTokenType.StartObject => DeserializeObj(ref reader, options),
            _                         => throw new JsonException("Invalid Json for Rectangle2D")
        };

    public override void Write(Utf8JsonWriter writer, Rectangle2D value, JsonSerializerOptions options)
    {
        writer.WriteStartObject();
        writer.WriteNumber("x1", value.Start.X);
        writer.WriteNumber("y1", value.Start.Y);
        writer.WriteNumber("x2", value.End.X);
        writer.WriteNumber("y2", value.End.Y);
        writer.WriteEndObject();
    }
}
