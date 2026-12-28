using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Server;
using Server.Items;
using Xunit;

namespace UOContent.Tests.Doors;

[Collection("Sequential UOContent Tests")]
public class DoorDataFilesTests
{
    private static DoorFacetData Facet(string facet) =>
        DoorData.Load(Path.Join(DoorData.DataDirectory, $"{facet}.json"));

    private static bool Excluded(DoorFacetData data, int x, int y) => data.Exclude.Any(r => r.Contains(x, y));

    [Fact]
    public void StockFiles_NameTheirMaps()
    {
        Assert.Equal([Map.Trammel, Map.Felucca], Facet("britannia").Maps);
        Assert.Equal([Map.Felucca], Facet("felucca").Maps);
        Assert.Equal([Map.Trammel], Facet("trammel").Maps);
        Assert.Equal([Map.Ilshenar], Facet("ilshenar").Maps);
        Assert.Equal([Map.Malas], Facet("malas").Maps);
    }

    [Fact]
    public void Britannia_ScanMatchesFormerRectangles()
    {
        var scan = Facet("britannia").Scan;

        Assert.True(scan.Length >= 16);
        Assert.Equal(new Rectangle2D(new Point2D(250, 750), new Point2D(775, 1330)), scan[0]);
        Assert.Equal(new Rectangle2D(new Point2D(5120, 2300), new Point2D(6143, 4095)), scan[15]);
    }

    [Fact]
    public void Britannia_ExclusionsMatchFormerHardcodedSpots()
    {
        var data = Facet("britannia");

        ValueTuple<int, int>[] spots =
        [
            (1343, 1743), (1344, 1743), (1392, 1679), (1393, 1679),
            (1320, 1618), (1320, 1640), (1383, 1642), (1383, 1643)
        ];

        foreach (var (x, y) in spots)
        {
            Assert.True(Excluded(data, x, y), $"{x}, {y}");
        }

        Assert.False(Excluded(data, 1345, 1743));
        Assert.False(Excluded(data, 1320, 1641));
        Assert.False(Excluded(data, 985, 994));
    }

    [Fact]
    public void Ilshenar_RuinsAndPointExcluded()
    {
        var data = Facet("ilshenar");

        Assert.Equal([new Rectangle2D(new Point2D(0, 0), new Point2D(2304, 1600))], data.Scan);
        Assert.True(Excluded(data, 644, 925));
        Assert.True(Excluded(data, 670, 941));
        Assert.True(Excluded(data, 985, 994));
        Assert.False(Excluded(data, 671, 925));
    }

    [Fact]
    public void Malas_WholeMapScanned() =>
        Assert.Equal([new Rectangle2D(new Point2D(0, 0), new Point2D(2560, 2048))], Facet("malas").Scan);

    [Fact]
    public void Report_WritesOneLinePerPlannedAndSkippedDoor()
    {
        var path = Path.Combine(Path.GetTempPath(), $"muo-doorgen-{Guid.NewGuid():N}.txt");
        var placed = new PlannedDoor(
            typeof(DarkWoodDoor),
            DoorFacing.WestCW,
            0,
            new Point3D(1, 2, 3),
            PlannedDoorSource.Scan,
            0,
            3
        );
        var noRoom = placed with { Location = new Point3D(7, 8, 60) };
        var excluded = placed with { Location = new Point3D(4, 5, 6) };
        var standing = new DarkWoodDoor(DoorFacing.WestCW);
        standing.MoveToWorld(placed.Location, Map.Malas);

        try
        {
            DoorReport.Write([(Map.Malas, [placed, noRoom], [new SkippedDoor(excluded, DoorSkipReason.Excluded)])], path);

            var lines = File.ReadAllLines(path);
            Assert.Equal(3, lines.Length);
            Assert.Equal("Malas 1 2 3 DarkWoodDoor WestCW scan place", lines[0]);
            Assert.Equal("Malas 7 8 60 DarkWoodDoor WestCW scan no-room", lines[1]);
            Assert.Equal("Malas 4 5 6 DarkWoodDoor WestCW scan excluded", lines[2]);
        }
        finally
        {
            standing.Delete();
            File.Delete(path);
        }
    }

    [Theory]
    [InlineData(DoorFacing.WestCW, 0, "redundant-override")]
    [InlineData(DoorFacing.EastCCW, 0, "place")] // the scan finds another door there first
    [InlineData(DoorFacing.WestCW, 60, "place")] // the scanned door does not fit
    public void Report_Override_RedundantOnlyWhenTheScanWouldPlaceIt(DoorFacing firstFacing, int z, string reason)
    {
        var path = Path.Combine(Path.GetTempPath(), $"muo-doorgen-{Guid.NewGuid():N}.txt");
        var scanned = new PlannedDoor(
            typeof(DarkWoodDoor),
            DoorFacing.WestCW,
            0,
            new Point3D(1200, 1200, z),
            PlannedDoorSource.Scan,
            0,
            z
        );
        var first = scanned with { Facing = firstFacing };
        var over = scanned with { Source = PlannedDoorSource.Override };

        try
        {
            DoorReport.Write(
                [
                    (Map.Felucca, [over],
                    [new SkippedDoor(first, DoorSkipReason.Override), new SkippedDoor(scanned, DoorSkipReason.Override)])
                ],
                path
            );

            var lines = File.ReadAllLines(path);
            Assert.Equal($"Felucca 1200 1200 {z} DarkWoodDoor WestCW override {reason}", lines[0]);
            Assert.Contains($"Felucca 1200 1200 {z} DarkWoodDoor WestCW scan override", lines);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void Decoration_HasNoDoorGroupsOutsideRuinedMagincia()
    {
        var root = Path.Join(Core.BaseDirectory, "Data", "Decoration");
        List<string> found = [];

        foreach (var file in Directory.GetFiles(root, "*.cfg", SearchOption.AllDirectories))
        {
            var folder = Path.GetFileName(Path.GetDirectoryName(file));
            if (folder.StartsWith("RuinedMagincia", StringComparison.Ordinal))
            {
                continue;
            }

            var lines = File.ReadAllLines(file);
            for (var i = 0; i < lines.Length; i++)
            {
                var line = lines[i].Trim();
                if (line.Length == 0 || line[0] == '#' || char.IsDigit(line[0]))
                {
                    continue;
                }

                var typeName = line.Split(' ')[0];
                var type = AssemblyHandler.FindTypeByName(typeName);
                if (type?.IsSubclassOf(typeof(BaseDoor)) == true)
                {
                    found.Add($"{folder}/{Path.GetFileName(file)}:{i + 1} {typeName}");
                }
            }
        }

        Assert.Empty(found);
    }
}
