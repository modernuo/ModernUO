using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using Server.Json;
using Xunit;

namespace Server.Tests;

[Collection("Sequential Server Tests")]
public class ContentPacksTests : IDisposable
{
    private readonly string _dir;
    private readonly string _root;
    private readonly string _configPath;

    public ContentPacksTests()
    {
        _dir = Path.Combine(Path.GetTempPath(), $"muo-content-packs-{Guid.NewGuid():N}");
        _root = Path.Combine(_dir, "ContentPacks");
        _configPath = Path.Combine(_dir, "Configuration", "content-packs.json");
        Directory.CreateDirectory(_root);
        ContentPacks.RootDirectoryOverride = _root;
    }

    public void Dispose()
    {
        ContentPacks.Reset();
        Directory.Delete(_dir, true);
    }

    private string Write(string relativePath, string contents)
    {
        var path = Path.Combine(_root, relativePath);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, contents);
        return path;
    }

    private string WriteSelection(string contents)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(_configPath)!);
        File.WriteAllText(_configPath, contents);
        return contents;
    }

    private void Pack(string name, string min = null, string max = null)
    {
        var range = (min == null ? "" : $", \"minExpansion\": \"{min}\"") +
                    (max == null ? "" : $", \"maxExpansion\": \"{max}\"");
        Write(Path.Combine(name, "pack.json"), $"{{ \"name\": \"{name}\", \"title\": \"{name}\"{range} }}");
    }

    private static ContentPack[] Packs() =>
    [
        new ContentPack("base", "Base", ""),
        new ContentPack("old", "Old", "", Expansion.None, Expansion.SE)
    ];

    [Fact]
    public void Discover_MissingDirectory_ReturnsEmpty() =>
        Assert.Empty(ContentPacks.Discover(Path.Combine(_dir, "nope")));

    [Fact]
    public void Discover_FolderWithoutPackJson_IsIgnored()
    {
        Pack("base");
        Write(Path.Combine("notes", "readme.txt"), "");

        Assert.Equal(["base"], ContentPacks.Discover(_root).Select(p => p.Name));
    }

    [Fact]
    public void Discover_BaseFirstThenOrdinal()
    {
        Pack("zeta");
        Pack("base");
        Pack("Alpha");

        Assert.Equal(["base", "Alpha", "zeta"], ContentPacks.Discover(_root).Select(p => p.Name));
    }

    [Fact]
    public void Discover_ReadsRange()
    {
        Pack("old", "None", "SE");

        var pack = Assert.Single(ContentPacks.Discover(_root));
        Assert.Equal(Expansion.None, pack.MinExpansion);
        Assert.Equal(Expansion.SE, pack.MaxExpansion);
    }

    [Fact]
    public void Discover_NoRange_DefaultsToEveryExpansion()
    {
        Pack("base");

        var pack = Assert.Single(ContentPacks.Discover(_root));
        Assert.Equal(Expansion.None, pack.MinExpansion);
        Assert.Equal(Expansion.EJ, pack.MaxExpansion);
    }

    [Fact]
    public void Discover_NameDiffersFromFolder_Throws()
    {
        Write(Path.Combine("alpha", "pack.json"), """{ "name": "beta" }""");

        var ex = Assert.Throws<JsonException>(() => ContentPacks.Discover(_root));
        Assert.Contains("alpha", ex.Message);
        Assert.Contains("beta", ex.Message);
    }

    [Fact]
    public void Discover_MalformedPackJson_ThrowsWithPath()
    {
        Write(Path.Combine("base", "pack.json"), "{");

        var ex = Assert.Throws<JsonException>(() => ContentPacks.Discover(_root));
        Assert.Contains("pack.json", ex.Message);
    }

    [Theory]
    [InlineData(Expansion.None, true)]
    [InlineData(Expansion.SE, true)]
    [InlineData(Expansion.ML, false)]
    public void IsDefaultFor_RespectsInclusiveRange(Expansion expansion, bool expected) =>
        Assert.Equal(expected, new ContentPack("old", "", "", Expansion.None, Expansion.SE).IsDefaultFor(expansion));

    [Fact]
    public void IsDefaultFor_NoRange_AlwaysTrue() =>
        Assert.True(new ContentPack("base", "", "").IsDefaultFor(Expansion.EJ));

    [Fact]
    public void Resolve_EmptySelection_AddsDefaults()
    {
        var selection = new ContentPackSelection();

        ContentPacks.Resolve(Packs(), selection, Expansion.ML);

        Assert.True(selection.Packs["base"]);
        Assert.False(selection.Packs["old"]);
    }

    [Fact]
    public void Resolve_ExistingChoicesKept_EvenAgainstDefault()
    {
        var selection = new ContentPackSelection { Packs = { ["base"] = true, ["old"] = true } };

        ContentPacks.Resolve(Packs(), selection, Expansion.ML);

        Assert.True(selection.Packs["old"]);
    }

    [Fact]
    public void Resolve_NewPackOnDisk_AddedWithDefaultOthersKept()
    {
        var selection = new ContentPackSelection { Packs = { ["base"] = true } };

        ContentPacks.Resolve(Packs(), selection, Expansion.SE);

        Assert.True(selection.Packs["old"]);
        Assert.Equal(2, selection.Packs.Count);
    }

    [Fact]
    public void Load_UnknownPackInFile_NotSelectedAndFileUntouched()
    {
        Pack("base");
        var before = WriteSelection("""{ "packs": { "base": true, "gone": true } }""");

        ContentPacks.Load(_root, _configPath, Expansion.ML);

        Assert.Equal(["base"], ContentPacks.Selected);
        Assert.Equal(before, File.ReadAllText(_configPath));
    }

    [Fact]
    public void FindLegacyPaths_OldRegionAndLocationFiles_AreReported()
    {
        File.WriteAllText(Path.Combine(_dir, "regions.json"), "[]");
        Directory.CreateDirectory(Path.Combine(_dir, "Regions"));
        Directory.CreateDirectory(Path.Combine(_dir, "Locations"));

        var legacy = ContentPacks.FindLegacyPaths(_dir);

        Assert.Equal(
            [Path.Join(_dir, "regions.json"), Path.Join(_dir, "Regions"), Path.Join(_dir, "Locations")],
            legacy
        );
    }

    [Fact]
    public void FindLegacyPaths_NoneLeft_ReturnsEmpty() => Assert.Empty(ContentPacks.FindLegacyPaths(_dir));

    [Fact]
    public void ComparePackNames_BaseFirstThenOrdinal()
    {
        string[] names = ["a", "base", "B"];

        Array.Sort(names, ContentPacks.ComparePackNames);

        Assert.Equal(["base", "B", "a"], names);
    }

    [Fact]
    public void Load_NoFile_SelectsDefaultsWithoutWriting()
    {
        Pack("base");
        Pack("old", "None", "SE");
        Pack("new", "ML");

        ContentPacks.Load(_root, _configPath, Expansion.SE);

        Assert.Equal(["base", "old"], ContentPacks.Selected);
        Assert.True(ContentPacks.IsSelected("old"));
        Assert.False(ContentPacks.IsSelected("new"));
        Assert.False(File.Exists(_configPath));
    }

    [Fact]
    public void Load_FileMissingAPack_DefaultsItWithoutRewriting()
    {
        Pack("base");
        Pack("old", "None", "SE");
        var before = WriteSelection("""{ "packs": { "base": true } }""");

        ContentPacks.Load(_root, _configPath, Expansion.SE);

        Assert.Equal(["base", "old"], ContentPacks.Selected);
        Assert.Equal(before, File.ReadAllText(_configPath));
    }

    [Fact]
    public void Load_NoPacksInstalled_SelectsNothing()
    {
        ContentPacks.Load(_root, _configPath, Expansion.ML);

        Assert.Empty(ContentPacks.Selected);
        Assert.False(File.Exists(_configPath));
    }

    [Fact]
    public void Load_MalformedSelectionFile_ThrowsWithPath()
    {
        Pack("base");
        Directory.CreateDirectory(Path.GetDirectoryName(_configPath)!);
        File.WriteAllText(_configPath, "{");

        var ex = Assert.Throws<JsonException>(() => ContentPacks.Load(_root, _configPath, Expansion.ML));
        Assert.Contains("content-packs.json", ex.Message);
    }

    [Fact]
    public void Selected_WithoutLoad_UsesDefaultsForCurrentExpansion()
    {
        Pack("base");
        Pack("never", "None", "None");
        var previous = Core.Expansion;
        Core.Expansion = Expansion.ML;

        try
        {
            Assert.Equal(["base"], ContentPacks.Selected);
            Assert.False(File.Exists(_configPath));
        }
        finally
        {
            Core.Expansion = previous;
        }
    }

    [Fact]
    public void GetFiles_FolderPattern_PackOrderThenOrdinal()
    {
        Pack("base");
        Pack("zeta");
        var baseLower = Write(Path.Combine("base", "regions", "b.json"), "[]");
        var baseUpper = Write(Path.Combine("base", "regions", "A.json"), "[]");
        Write(Path.Combine("base", "regions", "x.txt"), "");
        var zeta = Write(Path.Combine("zeta", "regions", "a.json"), "[]");

        Assert.Equal([baseUpper, baseLower, zeta], ContentPacks.GetFiles("regions", "*.json"));
    }

    [Fact]
    public void GetFiles_FolderPattern_UnselectedPackIgnored()
    {
        var shops = Write(Path.Combine("base", "regions", "shops.json"), "[]");
        Write(Path.Combine("extra", "regions", "a.json"), "[]");

        Assert.Equal([shops], ContentPacks.GetFiles(_root, ["base"], "regions", "*.json"));
    }

    [Fact]
    public void GetFiles_FolderPattern_PackWithoutFolderSkipped()
    {
        var shops = Write(Path.Combine("base", "regions", "shops.json"), "[]");
        Pack("empty");

        Assert.Equal([shops], ContentPacks.GetFiles(_root, ["base", "empty"], "regions", "*.json"));
    }

    [Fact]
    public void GetFiles_RelativePath_OnlyPacksThatHaveIt()
    {
        Pack("base");
        Pack("zeta");
        var file = Write(Path.Combine("zeta", "locations", "felucca.json"), "{}");

        Assert.Equal([file], ContentPacks.GetFiles(Path.Combine("locations", "felucca.json")));
    }
}
