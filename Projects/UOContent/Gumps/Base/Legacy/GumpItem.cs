/*************************************************************************
 * ModernUO                                                              *
 * Copyright 2019-2026 - ModernUO Development Team                       *
 * Email: hi@modernuo.com                                                *
 * File: GumpItem.cs                                                     *
 *                                                                       *
 * This program is free software: you can redistribute it and/or modify  *
 * it under the terms of the GNU General Public License as published by  *
 * the Free Software Foundation, either version 3 of the License, or     *
 * (at your option) any later version.                                   *
 *                                                                       *
 * You should have received a copy of the GNU General Public License     *
 * along with this program.  If not, see <http://www.gnu.org/licenses/>. *
 *************************************************************************/

using System.Buffers;

namespace Server.Gumps;

public class GumpItem : GumpEntry
{
    public GumpItem(int x, int y, int itemID, int hue = 0)
    {
        X = x;
        Y = y;
        ItemID = itemID;
        Hue = hue;
    }

    public int X { get; set; }

    public int Y { get; set; }

    public int ItemID { get; set; }

    public int Hue { get; set; }

    public override void AppendTo(ref SpanWriter writer, ref GumpStringsWriter strings, ref int textEntries, ref int switches)
    {
        if (Hue == 0)
        {
            writer.WriteAscii($"{{ tilepic {X} {Y} {ItemID} }}");
        }
        else
        {
            writer.WriteAscii($"{{ tilepichue {X} {Y} {ItemID} {Hue} }}");
        }
    }
}
