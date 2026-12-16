/*************************************************************************
 * ModernUO                                                              *
 * Copyright 2019-2026 - ModernUO Development Team                       *
 * Email: hi@modernuo.com                                                *
 * File: RegionJsonSerializer.cs                                         *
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
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;
using Server.Json;
using Server.Logging;

namespace Server;

public static class RegionJsonSerializer
{
    private static readonly ILogger logger = LogFactory.GetLogger(typeof(RegionJsonSerializer));

    private static JsonDerivedType[] _derivedTypes = { new(typeof(Region), nameof(Region)) };

    public static IJsonTypeInfoResolver RegionJsonTypeInfoResolver => new DefaultJsonTypeInfoResolver()
    {
        Modifiers =
        {
            static typeInfo =>
            {
                if (typeInfo.Type != typeof(Region))
                {
                    return;
                }

                typeInfo.PolymorphismOptions = new JsonPolymorphismOptions();
                for (var i = 0; i < _derivedTypes.Length; i++)
                {
                    typeInfo.PolymorphismOptions.DerivedTypes.Add(_derivedTypes[i]);
                }
            },
            static typeInfo =>
            {
                if (!typeInfo.Type.IsAssignableTo(typeof(Region)))
                {
                    return;
                }

                typeInfo.OnDeserialized = o =>
                {
                    if (o is Region region && Core.Expansion >= region.MinExpansion && Core.Expansion <= region.MaxExpansion)
                    {
                        if (region.Parent is RegionByNameConverter.UnresolvedRegion missing)
                        {
                            throw new JsonException(
                                $"Region '{missing.Name}' on {missing.Map} was not found. Parent regions must load first."
                            );
                        }

                        // Set the child level since it is not part of the JSON data, and our constructor skips setting parent.
                        if (region.Parent != null)
                        {
                            region.ChildLevel = region.Parent.ChildLevel + 1;
                        }
                        region.Register();
                    }
                };
            }
        }
    };

    private static JsonSerializerOptions _options = new(JsonConfig.DefaultOptions)
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingDefault,
        TypeInfoResolver = RegionJsonTypeInfoResolver,
    };

    public static void Register<TRegion>() where TRegion : Region
    {
        for (var i = 0; i < _derivedTypes.Length; i++)
        {
            if (_derivedTypes[i].DerivedType == typeof(TRegion))
            {
                throw new Exception(
                    $"Type '{typeof(TRegion)}' has already been registered for serialization with the region loader."
                );
            }
        }

        Array.Resize(ref _derivedTypes, _derivedTypes.Length + 1);
        _derivedTypes[^1] = new JsonDerivedType(typeof(TRegion), typeof(TRegion).Name);
    }

    /// <summary>
    /// Region files in load order: <c>regions.json</c>, then <c>Regions/*.json</c> by ordinal file name.
    /// Parents are resolved by name while loading, so a file may only reference regions from itself or earlier files.
    /// </summary>
    internal static List<string> GetRegionFiles(string dataDirectory)
    {
        var files = new List<string>();

        var root = Path.Join(dataDirectory, "regions.json");
        if (File.Exists(root))
        {
            files.Add(root);
        }

        var folder = Path.Join(dataDirectory, "Regions");
        if (Directory.Exists(folder))
        {
            var extra = Directory.GetFiles(folder, "*.json");
            Array.Sort(extra, StringComparer.Ordinal);
            files.AddRange(extra);
        }

        return files;
    }

    /// <summary>Loads and registers the regions in one region file, returning how many are in the current expansion.</summary>
    internal static int LoadRegionFile(string path)
    {
        List<Region> regions;
        try
        {
            regions = JsonConfig.Deserialize<List<Region>>(path, _options);
        }
        catch (JsonException e)
        {
            throw new JsonException($"Failed to load regions from {path} at {e.Path}: {e.Message}", e);
        }

        if (regions == null)
        {
            throw new JsonException($"Failed to deserialize {path}.");
        }

        var count = 0;
        foreach (var region in regions)
        {
            if (Core.Expansion >= region.MinExpansion && Core.Expansion <= region.MaxExpansion)
            {
                count++;
            }
        }

        return count;
    }

    internal static void LoadRegions()
    {
        logger.Information("Loading regions");

        var stopwatch = Stopwatch.StartNew();

        var count = 0;
        foreach (var path in GetRegionFiles(Path.Join(Core.BaseDirectory, "Data")))
        {
            count += LoadRegionFile(path);
        }

        stopwatch.Stop();

        logger.Information(
            "Loading regions {Status} ({Count} regions) ({Duration:F2} seconds)",
            "done",
            count,
            stopwatch.Elapsed.TotalSeconds
        );
    }
}
