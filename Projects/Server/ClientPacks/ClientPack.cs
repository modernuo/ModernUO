/*************************************************************************
 * ModernUO                                                              *
 * Copyright 2019-2026 - ModernUO Development Team                       *
 * Email: hi@modernuo.com                                                *
 * File: ClientPack.cs                                                   *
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
using System.IO;
using System.Text.Json;
using Server.Logging;

namespace Server.ClientPacks;

/// <summary>
/// A ModernUO client pack: the converted client data (<c>manifest.json</c> at its root). The first data directory
/// holding a pack manifest is the pack; loaders take a file from it when it has one and fall back to the MUL/UOP
/// files otherwise.
/// </summary>
public static class ClientPack
{
    public const string ManifestFile = "manifest.json";
    public const int MaxManifestVersion = 1;

    private static readonly ILogger logger = LogFactory.GetLogger(typeof(ClientPack));

    private static bool _discovered;
    private static string _root;
    private static Dictionary<int, PackFacet> _facets;
    private static (string Path, string Hash)[] _hashes;

    /// <summary>The pack's root directory, or null when no data directory holds a pack.</summary>
    public static string Root
    {
        get
        {
            Discover();
            return _root;
        }
    }

    public static bool IsAvailable => Root != null;

    /// <summary>The full path of <paramref name="relativePath"/> in the pack, or null when the pack doesn't have it.</summary>
    public static string GetFile(string relativePath)
    {
        var root = Root;
        if (root == null)
        {
            return null;
        }

        var path = Path.Combine(root, relativePath);
        return File.Exists(path) ? path : null;
    }

    /// <summary>
    /// The manifest's (path, lowercase hex SHA-256) entries whose '/' separated path starts with
    /// <paramref name="prefix"/>, ordered by path.
    /// </summary>
    public static ReadOnlySpan<(string Path, string Hash)> GetFileHashes(string prefix)
    {
        Discover();
        var hashes = _hashes;
        if (hashes == null)
        {
            return [];
        }

        // Sorted ordinally, so every path with the prefix sits in one run starting at the first path >= prefix.
        int lo = 0, hi = hashes.Length;
        while (lo < hi)
        {
            var mid = (lo + hi) >>> 1;
            if (string.CompareOrdinal(hashes[mid].Path, prefix) < 0)
            {
                lo = mid + 1;
            }
            else
            {
                hi = mid;
            }
        }

        var end = lo;
        while (end < hashes.Length && hashes[end].Path.StartsWith(prefix, StringComparison.Ordinal))
        {
            end++;
        }

        return hashes.AsSpan(lo, end - lo);
    }

    public static bool TryGetFacet(int index, out PackFacet facet)
    {
        Discover();
        facet = null;
        return _facets != null && _facets.TryGetValue(index, out facet);
    }

    /// <summary>Forgets the discovered pack; the next use looks again (tests swap data directories).</summary>
    internal static void Reset()
    {
        _discovered = false;
        _root = null;
        _facets = null;
        _hashes = null;
    }

    /// <summary>Uses <paramref name="root"/> as the pack (tests).</summary>
    internal static void Use(string root)
    {
        Reset();
        _discovered = true;
        if (!TryLoad(Path.Combine(root, ManifestFile)))
        {
            throw new InvalidDataException($"{root} is not a client pack");
        }
    }

    private static void Discover()
    {
        if (_discovered)
        {
            return;
        }

        _discovered = true;

        var manifest = Core.FindDataFile(ManifestFile, false);
        if (manifest != null && TryLoad(manifest))
        {
            logger.Information("Using client pack {Path}", _root);
        }
    }

    private static bool TryLoad(string manifestPath)
    {
        Dictionary<int, PackFacet> facets;
        (string Path, string Hash)[] hashes;

        try
        {
            using var doc = JsonDocument.Parse(File.ReadAllBytes(manifestPath));
            var json = doc.RootElement;

            // Another tool's manifest.json is not a pack; only a pack manifest has these.
            if (json.ValueKind != JsonValueKind.Object ||
                !json.TryGetProperty("version", out var version) || version.ValueKind != JsonValueKind.Number ||
                !json.TryGetProperty("files", out var files) || files.ValueKind != JsonValueKind.Array ||
                !json.TryGetProperty("facets", out var facetList) || facetList.ValueKind != JsonValueKind.Array)
            {
                return false;
            }

            if (version.GetInt32() > MaxManifestVersion)
            {
                logger.Warning(
                    "Client pack {Path} is version {Version}; this server reads up to {Max}. Using the MUL/UOP files.",
                    manifestPath,
                    version.GetInt32(),
                    MaxManifestVersion
                );
                return false;
            }

            hashes = new (string, string)[files.GetArrayLength()];
            var count = 0;
            foreach (var file in files.EnumerateArray())
            {
                if (file.ValueKind != JsonValueKind.Object ||
                    !file.TryGetProperty("path", out var p) || p.ValueKind != JsonValueKind.String ||
                    !file.TryGetProperty("sha256", out var h) || h.ValueKind != JsonValueKind.String)
                {
                    throw new InvalidDataException($"files[{count}] needs a path and a sha256 string");
                }

                hashes[count++] = (p.GetString(), h.GetString());
            }

            Array.Sort(hashes, (a, b) => string.CompareOrdinal(a.Path, b.Path));
            for (var i = 1; i < hashes.Length; i++)
            {
                if (hashes[i].Path == hashes[i - 1].Path)
                {
                    throw new InvalidDataException($"files lists {hashes[i].Path} twice");
                }
            }

            facets = [];
            foreach (var f in facetList.EnumerateArray())
            {
                var facet = PackFacet.FromJson(f);
                facets[facet.Index] = facet;
            }

            foreach (var facet in facets.Values)
            {
                var problem = facet.Validate(facets);
                if (problem != null)
                {
                    throw new InvalidDataException($"map facet {facet.Index}: {problem}");
                }
            }
        }
        catch (Exception e) when (e is JsonException or InvalidDataException or InvalidOperationException or FormatException)
        {
            logger.Error(e, "Client pack manifest {Path} is invalid; using the MUL/UOP files", manifestPath);
            return false;
        }

        _root = Path.GetDirectoryName(Path.GetFullPath(manifestPath));
        _facets = facets;
        _hashes = hashes;
        return true;
    }
}

/// <summary>A pack map facet (<c>manifest.json</c> facets[]): its size, region grid and overlay base.</summary>
public sealed class PackFacet
{
    public int Index { get; init; }
    public int Width { get; init; }
    public int Height { get; init; }
    public int BlocksX { get; init; }
    public int BlocksY { get; init; }
    public int RegionBlocks { get; init; }

    /// <summary>The facet whose blocks this overlay facet inherits, or -1 for a self-contained facet.</summary>
    public int Base { get; init; } = -1;

    /// <summary>Per region (ry * RegionsX + rx): wholly the base facet's, with no file of its own. Null when none.</summary>
    public bool[] Inherited { get; init; }

    public int RegionsX => (BlocksX + RegionBlocks - 1) / RegionBlocks;
    public int RegionsY => (BlocksY + RegionBlocks - 1) / RegionBlocks;

    public bool IsInherited(int rx, int ry) => Inherited?[ry * RegionsX + rx] == true;

    public string Directory => Path.Combine("map", Index.ToString(System.Globalization.CultureInfo.InvariantCulture));

    public string RegionPath(int rx, int ry) =>
        Path.Combine(Directory, $"r_{rx}_{ry}.bin");

    internal static PackFacet FromJson(JsonElement f)
    {
        var index = f.GetProperty("index").GetInt32();
        var regionBlocks = f.TryGetProperty("regionBlocks", out var rb) ? rb.GetInt32() : 64;
        var blocksX = f.GetProperty("blocksX").GetInt32();
        var blocksY = f.GetProperty("blocksY").GetInt32();
        if (regionBlocks <= 0 || regionBlocks > 256 || blocksX <= 0 || blocksY <= 0 || blocksX > 0x10000 || blocksY > 0x10000)
        {
            throw new InvalidDataException($"map facet {index}: bad block grid {blocksX}x{blocksY} ({regionBlocks}-block regions)");
        }

        var facetBase = -1;
        bool[] inherited = null;
        if (f.TryGetProperty("base", out var b) && b.ValueKind == JsonValueKind.Number)
        {
            facetBase = b.GetInt32();
            var regionsX = (blocksX + regionBlocks - 1) / regionBlocks;
            var regionsY = (blocksY + regionBlocks - 1) / regionBlocks;
            inherited = new bool[regionsX * regionsY];

            if (f.TryGetProperty("inheritedRegions", out var list) && list.ValueKind == JsonValueKind.Array)
            {
                foreach (var pair in list.EnumerateArray())
                {
                    if (pair.GetArrayLength() != 2)
                    {
                        throw new InvalidDataException($"map facet {index}: inheritedRegions holds a bad entry");
                    }

                    var rx = pair[0].GetInt32();
                    var ry = pair[1].GetInt32();
                    if ((uint)rx >= (uint)regionsX || (uint)ry >= (uint)regionsY)
                    {
                        throw new InvalidDataException($"map facet {index}: inheritedRegions holds an entry outside the facet");
                    }

                    inherited[ry * regionsX + rx] = true;
                }
            }
        }

        return new PackFacet
        {
            Index = index,
            Width = f.GetProperty("width").GetInt32(),
            Height = f.GetProperty("height").GetInt32(),
            BlocksX = blocksX,
            BlocksY = blocksY,
            RegionBlocks = regionBlocks,
            Base = facetBase,
            Inherited = inherited
        };
    }

    // The base rules of pack revision 1.7: the base is in the pack, is not this facet, has no base itself, same grid.
    internal string Validate(Dictionary<int, PackFacet> facets)
    {
        if (Base < 0)
        {
            return null;
        }

        if (Base == Index)
        {
            return "is its own base";
        }

        if (!facets.TryGetValue(Base, out var b))
        {
            return $"base facet {Base} is not in the pack";
        }

        if (b.Base >= 0)
        {
            return $"base facet {Base} has a base itself";
        }

        if (b.BlocksX != BlocksX || b.BlocksY != BlocksY || b.RegionBlocks != RegionBlocks)
        {
            return $"its block grid differs from base facet {Base}";
        }

        return null;
    }
}
