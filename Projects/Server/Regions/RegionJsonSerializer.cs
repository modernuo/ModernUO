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
    /// Parents are resolved once every file is read, so the order only decides which of two same-named regions a
    /// child's parent refers to: the first one loaded.
    /// </summary>
    internal static List<string> GetRegionFiles(string dataDirectory)
    {
        var files = new List<string>();

        // Pre6000 map shards get their own region set: regions whose area only exists on the
        // post-6.0.0 map rework (e.g. the New Haven family) do not apply there. The shared
        // regions must be kept in both files in sync.
        var rootFile = TileMatrix.Pre6000ClientSupport ? "regions-pre6000.json" : "regions.json";

        var root = Path.Join(dataDirectory, rootFile);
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

    private readonly record struct LoadedRegion(Region Region, string Path);

    /// <summary>Loads and registers the regions in one region file, returning how many are in the current expansion.</summary>
    internal static int LoadRegionFile(string path) => LoadRegionFiles([path]);

    /// <summary>
    /// Reads every file, then resolves each region's parent by name across all of them and registers parents before
    /// their children, so a file may name a parent from any file. Regions outside the current expansion are skipped.
    /// Nothing registers when a parent is missing or parents form a cycle. Returns how many regions registered.
    /// </summary>
    internal static int LoadRegionFiles(IEnumerable<string> paths)
    {
        var loaded = new List<LoadedRegion>();
        foreach (var path in paths)
        {
            ReadRegionFile(path, loaded);
        }

        // Two same-named regions: a child names the first one in load order.
        var byName = new Dictionary<(Map, string), Region>();
        foreach (var (region, _) in loaded)
        {
            if (region.Name != null)
            {
                byName.TryAdd((region.Map, region.Name), region);
            }
        }

        foreach (var (region, path) in loaded)
        {
            if (region.Parent is not RegionByNameConverter.UnresolvedRegion missing)
            {
                continue;
            }

            var parent = Region.Find(missing.Name, missing.Map) ?? byName.GetValueOrDefault((missing.Map, missing.Name));
            if (parent == null)
            {
                throw new JsonException(
                    $"Failed to load regions from {path}: parent region '{missing.Name}' on {missing.Map} of region '{region.Name}' was not found."
                );
            }

            region.ResolveParent(parent);
        }

        var order = new List<Region>(loaded.Count);
        var visiting = new HashSet<Region>(ReferenceEqualityComparer.Instance);
        var ordered = new HashSet<Region>(ReferenceEqualityComparer.Instance);
        foreach (var (region, path) in loaded)
        {
            AddParentsFirst(region, path, order, visiting, ordered);
        }

        foreach (var region in order)
        {
            region.ChildLevel = region.Parent == null ? 0 : region.Parent.ChildLevel + 1;
            region.Register();
        }

        return order.Count;
    }

    private static void ReadRegionFile(string path, List<LoadedRegion> loaded)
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

        foreach (var region in regions)
        {
            if (Core.Expansion >= region.MinExpansion && Core.Expansion <= region.MaxExpansion)
            {
                loaded.Add(new LoadedRegion(region, path));
            }
        }
    }

    private static void AddParentsFirst(
        Region region, string path, List<Region> order, HashSet<Region> visiting, HashSet<Region> ordered
    )
    {
        // A parent registered before this load, such as by code, is not part of the order.
        if (region.Registered || ordered.Contains(region))
        {
            return;
        }

        if (!visiting.Add(region))
        {
            throw new JsonException($"Failed to load regions from {path}: region '{region.Name}' on {region.Map} is its own ancestor.");
        }

        if (region.Parent != null)
        {
            AddParentsFirst(region.Parent, path, order, visiting, ordered);
        }

        visiting.Remove(region);
        ordered.Add(region);
        order.Add(region);
    }

    internal static void LoadRegions()
    {
        logger.Information("Loading regions");

        var stopwatch = Stopwatch.StartNew();

        var count = LoadRegionFiles(GetRegionFiles(Path.Join(Core.BaseDirectory, "Data")));

        stopwatch.Stop();

        logger.Information(
            "Loading regions {Status} ({Count} regions) ({Duration:F2} seconds)",
            "done",
            count,
            stopwatch.Elapsed.TotalSeconds
        );
    }
}
