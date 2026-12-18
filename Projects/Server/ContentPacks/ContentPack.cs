/*************************************************************************
 * ModernUO                                                              *
 * Copyright 2019-2026 - ModernUO Development Team                       *
 * Email: hi@modernuo.com                                                *
 * File: ContentPack.cs                                                    *
 *                                                                       *
 * This program is free software: you can redistribute it and/or modify  *
 * it under the terms of the GNU General Public License as published by  *
 * the Free Software Foundation, either version 3 of the License, or     *
 * (at your option) any later version.                                   *
 *                                                                       *
 * You should have received a copy of the GNU General Public License     *
 * along with this program.  If not, see <http://www.gnu.org/licenses/>. *
 *************************************************************************/

using System.Text.Json.Serialization;

namespace Server;

/// <summary>
/// A folder of base-world content under <c>Data/ContentPacks</c>, described by its <c>pack.json</c>. The expansion
/// range only decides whether the pack is selected by default; a selected pack loads regardless of expansion.
/// </summary>
public sealed record ContentPack(
    [property: JsonPropertyName("name")] string Name,
    [property: JsonPropertyName("title")] string Title,
    [property: JsonPropertyName("description")] string Description,
    [property: JsonPropertyName("minExpansion")] Expansion? MinExpansion,
    [property: JsonPropertyName("maxExpansion")] Expansion? MaxExpansion
)
{
    public bool IsDefaultFor(Expansion expansion) =>
        (MinExpansion == null || expansion >= MinExpansion) && (MaxExpansion == null || expansion <= MaxExpansion);
}
