/*************************************************************************
 * ModernUO                                                              *
 * Copyright 2019-2026 - ModernUO Development Team                       *
 * Email: hi@modernuo.com                                                *
 * File: GumpTooltip.cs                                                  *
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

// Note, on OSI, the tooltip supports ONLY clilocs as far as I can figure out,
// and the tooltip ONLY works after the buttonTileArt (as far as I can tell from testing)
public class GumpTooltip : GumpEntry
{
    public GumpTooltip(int number, string args)
    {
        Number = number;
        Args = args;
    }

    public int Number { get; set; }

    public string Args { get; set; }

    public override bool IsVisual => false;

    public override void AppendTo(ref SpanWriter writer, ref GumpStringsWriter strings, ref int textEntries, ref int switches)
    {
        if (string.IsNullOrEmpty(Args))
        {
            writer.WriteAscii($"{{ tooltip {Number} }}");
        }
        else
        {
            writer.WriteCp1252($"{{ tooltip {Number} @{Args}@ }}");
        }
    }
}
