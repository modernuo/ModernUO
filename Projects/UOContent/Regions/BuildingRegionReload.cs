using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Server.Collections;
using Server.Logging;

namespace Server.Regions;

/// <summary>
/// Swaps the building regions (shops and guild halls) for a fresh read of <c>Data/Regions</c>, so outlines can be
/// checked in game without a restart. Town regions stay registered, so the buildings' parents still resolve by name.
/// </summary>
public static class BuildingRegionReload
{
    private static readonly ILogger logger = LogFactory.GetLogger(typeof(BuildingRegionReload));

    public readonly record struct Result(int Unregistered, int Loaded, List<string> Rejected, List<string> Errors);

    public static void Configure()
    {
        CommandSystem.Register("ReloadBuildingRegions", AccessLevel.Administrator, ReloadBuildingRegions_OnCommand);
    }

    [Usage("ReloadBuildingRegions")]
    [Description("Unregisters every shop and guild hall region and loads them again from Data/Regions.")]
    private static void ReloadBuildingRegions_OnCommand(CommandEventArgs e)
    {
        var from = e.Mobile;
        var result = Reload(Path.Join(Core.BaseDirectory, "Data", "Regions"));

        from.SendMessage($"Building regions reloaded: {result.Unregistered} removed, {result.Loaded} loaded.");

        for (var i = 0; i < result.Rejected.Count; i++)
        {
            from.SendMessage(0x22, $"{result.Rejected[i]} is not a building region and was already loaded; it was skipped.");
        }

        for (var i = 0; i < result.Errors.Count; i++)
        {
            from.SendMessage(0x22, result.Errors[i]);
        }
    }

    public static Result Reload(string folder)
    {
        var regions = Region.Regions;

        using var removed = PooledRefQueue<Region>.Create();
        for (var i = 0; i < regions.Count; i++)
        {
            if (regions[i] is BuildingRegion)
            {
                removed.Enqueue(regions[i]);
            }
        }

        var unregistered = removed.Count;
        while (removed.Count > 0)
        {
            removed.Dequeue().Unregister();
        }

        var start = regions.Count;
        var loaded = 0;
        var errors = new List<string>();

        var files = Directory.Exists(folder) ? Directory.GetFiles(folder, "*.json") : [];
        Array.Sort(files, StringComparer.Ordinal);

        for (var i = 0; i < files.Length; i++)
        {
            try
            {
                loaded += RegionJsonSerializer.LoadRegionFile(files[i]);
            }
            catch (Exception ex) when (ex is JsonException or IOException)
            {
                errors.Add($"{Path.GetFileName(files[i])}: {ex.Message}");
            }
        }

        // Every other region in the folder loaded at startup and is still registered; a second copy would shadow it.
        var rejected = new List<string>();
        using var strays = PooledRefQueue<Region>.Create();
        for (var i = start; i < regions.Count; i++)
        {
            if (regions[i] is not BuildingRegion)
            {
                strays.Enqueue(regions[i]);
            }
        }

        while (strays.Count > 0)
        {
            var stray = strays.Dequeue();
            rejected.Add(stray.Name);
            stray.Unregister();
            loaded--;
        }

        logger.Information(
            "Reloaded building regions: {Unregistered} removed, {Loaded} loaded, {Rejected} skipped, {Errors} failed files",
            unregistered,
            loaded,
            rejected.Count,
            errors.Count
        );

        return new Result(unregistered, loaded, rejected, errors);
    }
}
