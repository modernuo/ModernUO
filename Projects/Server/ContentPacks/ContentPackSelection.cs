/*************************************************************************
 * ModernUO                                                              *
 * Copyright 2019-2026 - ModernUO Development Team                       *
 * Email: hi@modernuo.com                                                *
 * File: ContentPackSelection.cs                                               *
 *                                                                       *
 * This program is free software: you can redistribute it and/or modify  *
 * it under the terms of the GNU General Public License as published by  *
 * the Free Software Foundation, either version 3 of the License, or     *
 * (at your option) any later version.                                   *
 *                                                                       *
 * You should have received a copy of the GNU General Public License     *
 * along with this program.  If not, see <http://www.gnu.org/licenses/>. *
 *************************************************************************/

using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace Server;

/// <summary>The shard's content pack choices, stored in <c>Configuration/content-packs.json</c>.</summary>
public sealed class ContentPackSelection
{
    [JsonPropertyName("packs")]
    public Dictionary<string, bool> Packs { get; set; } = [];

    /// <summary>The packs the world was populated with, or null if it has not been populated.</summary>
    [JsonPropertyName("generatedWith")]
    public string[] GeneratedWith { get; set; }
}
