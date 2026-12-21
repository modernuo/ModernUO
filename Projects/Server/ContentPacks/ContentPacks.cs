/*************************************************************************
 * ModernUO                                                              *
 * Copyright 2019-2026 - ModernUO Development Team                       *
 * Email: hi@modernuo.com                                                *
 * File: ContentPacks.cs                                                   *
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
using Server.Collections;
using Server.Json;
using Server.Logging;

namespace Server;

/// <summary>
/// The shard's selected content packs: folders under <c>Data/ContentPacks</c> whose regions, Go locations and other
/// base-world content load. The selection is made once, at first boot, and read before regions load.
/// </summary>
public static class ContentPacks
{
    private static readonly ILogger logger = LogFactory.GetLogger(typeof(ContentPacks));

    public const string ConfigurationPath = "Configuration/content-packs.json";
    private const string BasePack = "base";

    private static string[] _selected;

    // ConfigurePrompts runs before logging starts; its messages are written in Configure.
    private static readonly List<Action> _pendingLogs = [];

    internal static string RootDirectoryOverride { get; set; }

    public static string RootDirectory =>
        RootDirectoryOverride ?? Path.Join(Core.BaseDirectory, "Data", "ContentPacks");

    /// <summary>
    /// Selected pack names, <c>base</c> first, then by name. Before <see cref="ConfigurePrompts"/> runs (tests, tools)
    /// this is the default selection for <see cref="Core.Expansion"/>, and nothing is written.
    /// </summary>
    public static IReadOnlyList<string> Selected => _selected ?? DefaultSelection();

    public static bool IsSelected(string name)
    {
        var selected = Selected;
        for (var i = 0; i < selected.Count; i++)
        {
            if (selected[i] == name)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>The file at <paramref name="relativePath"/> in each selected pack that has it, in pack order.</summary>
    public static IEnumerable<string> GetFiles(string relativePath)
    {
        var rootDirectory = RootDirectory;
        foreach (var pack in Selected)
        {
            var path = Path.Join(rootDirectory, pack, relativePath);
            if (File.Exists(path))
            {
                yield return path;
            }
        }
    }

    /// <summary>
    /// Files matching <paramref name="searchPattern"/> in <paramref name="relativeFolder"/> of each selected pack: pack
    /// order, then ordinal file name.
    /// </summary>
    public static IEnumerable<string> GetFiles(string relativeFolder, string searchPattern) =>
        GetFiles(RootDirectory, Selected, relativeFolder, searchPattern);

    internal static IEnumerable<string> GetFiles(
        string rootDirectory, IReadOnlyList<string> packs, string relativeFolder, string searchPattern
    )
    {
        for (var p = 0; p < packs.Count; p++)
        {
            var folder = Path.Join(rootDirectory, packs[p], relativeFolder);
            if (!Directory.Exists(folder))
            {
                continue;
            }

            var files = Directory.GetFiles(folder, searchPattern);
            Array.Sort(files, StringComparer.Ordinal);
            for (var i = 0; i < files.Length; i++)
            {
                yield return files[i];
            }
        }
    }

    /// <summary>
    /// Resolves the selection for <see cref="Core.Expansion"/>, which <see cref="ServerConfiguration.ConfigurePrompts"/>
    /// sets at priority 0, before content prompts and <c>Configure</c> read <see cref="Selected"/>.
    /// </summary>
    [CallPriority(1)]
    public static void ConfigurePrompts() =>
        Load(RootDirectory, Path.Join(Core.BaseDirectory, ConfigurationPath), Core.Expansion);

    /// <summary>
    /// Reads the selection from <paramref name="configurationPath"/>, adds any installed pack it does not name with
    /// that pack's default for <paramref name="expansion"/>, and saves it when anything was added. Names of packs that
    /// are not installed stay in the file, unselected, so the choice survives if the pack returns.
    /// </summary>
    internal static void Load(string rootDirectory, string configurationPath, Expansion expansion)
    {
        var packs = Discover(rootDirectory);
        if (packs.Count == 0)
        {
            _pendingLogs.Add(() => logger.Error("No content packs found in {Directory}", rootDirectory));
        }

        var legacy = FindLegacyPaths(Path.GetDirectoryName(rootDirectory));
        if (legacy.Count > 0)
        {
            _pendingLogs.Add(
                () => logger.Warning(
                    "These files are no longer loaded: {Paths}. " +
                    "Move them into a pack's regions/ or locations/ folder under {Directory}.",
                    legacy,
                    rootDirectory
                )
            );
        }

        var created = !File.Exists(configurationPath);
        var selection = created ? new ContentPackSelection() : Read<ContentPackSelection>(configurationPath);
        selection.Packs ??= [];

        List<string> added = null;
        for (var i = 0; i < packs.Count; i++)
        {
            if (!selection.Packs.ContainsKey(packs[i].Name))
            {
                (added ??= []).Add(packs[i].Name);
            }
        }

        if (Resolve(packs, selection, expansion))
        {
            JsonConfig.Serialize(configurationPath, selection);

            if (created)
            {
                var defaults = SelectedNames(packs, selection);
                _pendingLogs.Add(
                    () => logger.Information(
                        "Content pack selection created at {Path} with defaults: {Packs}",
                        configurationPath,
                        defaults
                    )
                );
            }
            else
            {
                _pendingLogs.Add(() => logger.Information("New content packs added with defaults: {Packs}", added));
            }
        }

        List<string> unknown = null;
        foreach (var name in selection.Packs.Keys)
        {
            if (!IsInstalled(packs, name))
            {
                (unknown ??= []).Add(name);
            }
        }

        if (unknown != null)
        {
            _pendingLogs.Add(
                () => logger.Warning("{Path} names packs that are not installed: {Packs}", configurationPath, unknown)
            );
        }

        var selected = SelectedNames(packs, selection);
        _selected = selected;

        if (packs.Count > 0 && Array.IndexOf(selected, BasePack) < 0)
        {
            _pendingLogs.Add(
                () => logger.Warning(
                    "The {Pack} pack is not selected in {Path}: the world has no base regions or Go locations.",
                    BasePack,
                    configurationPath
                )
            );
        }

        var generatedWith = selection.GeneratedWith;
        if (generatedWith != null && !new HashSet<string>(generatedWith).SetEquals(selected))
        {
            _pendingLogs.Add(
                () => logger.Warning(
                    "World was generated with packs {GeneratedWith}; selection is now {Selected}. " +
                    "Placed content does not follow the selection.",
                    generatedWith,
                    selected
                )
            );
        }
    }

    public static void Configure()
    {
        for (var i = 0; i < _pendingLogs.Count; i++)
        {
            _pendingLogs[i]();
        }

        _pendingLogs.Clear();
    }

    /// <summary>
    /// Region and Go location files in the pre-pack layout under <paramref name="dataDirectory"/>. Nothing reads them,
    /// so a shard that kept custom files there would silently lose those regions and Go entries.
    /// </summary>
    internal static List<string> FindLegacyPaths(string dataDirectory)
    {
        List<string> legacy = [];

        var regionsFile = Path.Join(dataDirectory, "regions.json");
        if (File.Exists(regionsFile))
        {
            legacy.Add(regionsFile);
        }

        var regionsFolder = Path.Join(dataDirectory, "Regions");
        if (Directory.Exists(regionsFolder))
        {
            legacy.Add(regionsFolder);
        }

        var locationsFolder = Path.Join(dataDirectory, "Locations");
        if (Directory.Exists(locationsFolder))
        {
            legacy.Add(locationsFolder);
        }

        return legacy;
    }

    /// <summary>Every subfolder of <paramref name="rootDirectory"/> with a <c>pack.json</c>, in pack order.</summary>
    internal static List<ContentPack> Discover(string rootDirectory)
    {
        List<ContentPack> packs = [];
        if (!Directory.Exists(rootDirectory))
        {
            return packs;
        }

        foreach (var folder in Directory.GetDirectories(rootDirectory))
        {
            var path = Path.Join(folder, "pack.json");
            if (!File.Exists(path))
            {
                continue;
            }

            var pack = Read<ContentPack>(path);
            var folderName = Path.GetFileName(folder);
            if (pack.Name != folderName)
            {
                throw new JsonException($"{path}: pack name '{pack.Name}' does not match its folder '{folderName}'.");
            }

            packs.Add(pack);
        }

        packs.Sort(static (a, b) => ComparePackNames(a.Name, b.Name));
        return packs;
    }

    /// <summary>
    /// Adds each pack missing from the selection with its default. Returns true when anything was added.
    /// </summary>
    internal static bool Resolve(IReadOnlyList<ContentPack> packs, ContentPackSelection selection, Expansion expansion)
    {
        selection.Packs ??= [];

        var changed = false;
        for (var i = 0; i < packs.Count; i++)
        {
            var pack = packs[i];
            if (selection.Packs.TryAdd(pack.Name, pack.IsDefaultFor(expansion)))
            {
                changed = true;
            }
        }

        return changed;
    }

    /// <summary><c>base</c> first, then ordinal by name.</summary>
    internal static int ComparePackNames(string a, string b) =>
        a == BasePack ? (b == BasePack ? 0 : -1) :
        b == BasePack ? 1 : string.CompareOrdinal(a, b);

    private static bool IsInstalled(List<ContentPack> packs, string name)
    {
        for (var i = 0; i < packs.Count; i++)
        {
            if (packs[i].Name == name)
            {
                return true;
            }
        }

        return false;
    }

    internal static void Reset()
    {
        _selected = null;
        _pendingLogs.Clear();
        RootDirectoryOverride = null;
    }

    private static string[] SelectedNames(List<ContentPack> packs, ContentPackSelection selection)
    {
        using var names = PooledRefQueue<string>.Create(packs.Count);
        for (var i = 0; i < packs.Count; i++)
        {
            if (selection.Packs.TryGetValue(packs[i].Name, out var selected) && selected)
            {
                names.Enqueue(packs[i].Name);
            }
        }

        return names.ToArray();
    }

    private static string[] DefaultSelection()
    {
        var packs = Discover(RootDirectory);
        var selection = new ContentPackSelection();
        Resolve(packs, selection, Core.Expansion);
        return SelectedNames(packs, selection);
    }

    private static T Read<T>(string path) where T : class
    {
        T value;
        try
        {
            value = JsonConfig.Deserialize<T>(path);
        }
        catch (JsonException e)
        {
            throw new JsonException($"Failed to read {path}: {e.Message}", e);
        }

        return value ?? throw new JsonException($"Failed to read {path}: the file is empty.");
    }
}
