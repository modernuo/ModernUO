using System;
using System.IO;
using Xunit;

namespace Server.Tests;

/// <summary>
/// The publish protocol: a complete snapshot is staged next to Saves/ before the previous
/// save is touched, and an interrupted publish is finished at the next boot or save.
/// </summary>
[Collection("Sequential Server Tests")]
public class StagedSavePublishTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), $"muo-staged-{Guid.NewGuid():N}");
    private readonly string _previousSavePath;
    private readonly string _previousTempSavePath;

    public StagedSavePublishTests()
    {
        Directory.CreateDirectory(_root);
        _previousSavePath = World.SavePath;
        _previousTempSavePath = World.TempSavePath;
        World.SetSavePathForTest(Path.Combine(_root, "Saves"));
        World.TempSavePath = Path.Combine(_root, "temp");
    }

    public void Dispose()
    {
        World.SetSavePathForTest(_previousSavePath);
        World.TempSavePath = _previousTempSavePath;

        try
        {
            Directory.Delete(_root, true);
        }
        catch
        {
            // best effort
        }
    }

    private static void WriteMarker(string dir, string name)
    {
        Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir, "marker.txt"), name);
    }

    private static string ReadMarker(string dir) => File.ReadAllText(Path.Combine(dir, "marker.txt"));

    private static readonly string[] SaveFiles =
    [
        "SerializedTypes.db",
        Path.Combine("Accounts", "Accounts.bin"),
        Path.Combine("Items", "Items.idx"),
        Path.Combine("Items", "Items.bin"),
        Path.Combine("Mobiles", "Mobiles.idx"),
        Path.Combine("Mobiles", "Mobiles.bin")
    ];

    private static void WriteSave(string dir, string tag)
    {
        foreach (var file in SaveFiles)
        {
            var path = Path.Combine(dir, file);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, tag);
        }
    }

    private static bool IsWholeSave(string dir, string tag) =>
        Directory.GetFiles(dir, "*", SearchOption.AllDirectories).Length == SaveFiles.Length &&
        Array.TrueForAll(SaveFiles, f => File.Exists(Path.Combine(dir, f)) && File.ReadAllText(Path.Combine(dir, f)) == tag);

    private static void StageCompleteSave(string tag)
    {
        WriteSave(World.StagedSavePath, tag);
        File.WriteAllBytes(World.StagedSaveCompletePath, []);
    }

    [Fact]
    public void NothingStaged_RecoveryIsANoOp()
    {
        WriteMarker(World.SavePath, "current");

        World.RecoverStagedSave();

        Assert.Equal("current", ReadMarker(World.SavePath));
        Assert.Single(Directory.GetDirectories(_root));
    }

    [Fact]
    public void StagedSave_ReplacesSaves_AndKeepsThePreviousOne()
    {
        WriteMarker(World.SavePath, "old");
        WriteMarker(World.StagedSavePath, "new");
        File.WriteAllBytes(World.StagedSaveCompletePath, []);

        World.RecoverStagedSave();

        Assert.Equal("new", ReadMarker(World.SavePath));
        Assert.False(Directory.Exists(World.StagedSavePath));
        Assert.False(File.Exists(World.StagedSaveCompletePath));

        var aside = Array.FindAll(Directory.GetDirectories(_root), d => d.Contains(".previous-"));
        Assert.Single(aside);
        Assert.Equal("old", ReadMarker(aside[0]));
    }

    [Fact]
    public void StagedSave_WithNoSaves_IsPublished()
    {
        WriteMarker(World.StagedSavePath, "new");
        File.WriteAllBytes(World.StagedSaveCompletePath, []);

        World.RecoverStagedSave();

        Assert.Equal("new", ReadMarker(World.SavePath));
        Assert.Single(Directory.GetDirectories(_root));
    }

    [Fact]
    public void UnmarkedStagedSave_IsSetAside_AndTheCurrentSaveIsKept()
    {
        // An interrupted cross-volume transfer: part of the snapshot, no completion marker.
        WriteSave(World.SavePath, "old");
        Directory.CreateDirectory(World.StagedSavePath);
        File.WriteAllText(Path.Combine(World.StagedSavePath, "SerializedTypes.db"), "new");

        World.RecoverStagedSave();

        Assert.True(IsWholeSave(World.SavePath, "old"));
        Assert.False(Directory.Exists(World.StagedSavePath));
        Assert.Single(Directory.GetDirectories(_root, "Saves.next.incomplete-*"));
    }

    [Fact]
    public void LeftoverMarker_DoesNotVouchForALaterStagingDirectory()
    {
        File.WriteAllBytes(World.StagedSaveCompletePath, []);
        WriteSave(World.SavePath, "old");

        World.RecoverStagedSave();

        Assert.False(File.Exists(World.StagedSaveCompletePath));

        Directory.CreateDirectory(World.StagedSavePath);
        World.RecoverStagedSave();

        Assert.True(IsWholeSave(World.SavePath, "old"));
    }

    [Fact]
    public void StagedSave_WithAFileHeldOpen_IsPublishedWhole()
    {
        WriteSave(World.SavePath, "old");
        StageCompleteSave("new");

        // On Windows the open handle stops the directory rename, forcing the copy path.
        using (new FileStream(Path.Combine(World.StagedSavePath, "Mobiles", "Mobiles.bin"), FileMode.Open, FileAccess.Read, FileShare.Read))
        {
            World.RecoverStagedSave();
        }

        Assert.True(IsWholeSave(World.SavePath, "new"));
        Assert.False(File.Exists(World.StagedSaveCompletePath));

        // Whatever the held file kept from being deleted is never published over the new save.
        World.RecoverStagedSave();

        Assert.True(IsWholeSave(World.SavePath, "new"));
        Assert.False(Directory.Exists(World.StagedSavePath));
    }

    [Fact]
    public void PreviousSave_WithAFileHeldOpen_IsKeptWhole_AndTheStagedSaveIsPublishedOnRetry()
    {
        WriteSave(World.SavePath, "old");
        StageCompleteSave("new");

        using (new FileStream(Path.Combine(World.SavePath, "Items", "Items.bin"), FileMode.Open, FileAccess.Read, FileShare.Read))
        {
            try
            {
                World.RecoverStagedSave();
            }
            catch (IOException)
            {
                // Windows: the held file can't be removed from Saves/; the staged save must survive.
                Assert.True(IsWholeSave(World.StagedSavePath, "new"));
                Assert.True(File.Exists(World.StagedSaveCompletePath));
            }
        }

        World.RecoverStagedSave();

        Assert.True(IsWholeSave(World.SavePath, "new"));
        Assert.False(Directory.Exists(World.StagedSavePath));
        Assert.Contains(Directory.GetDirectories(_root, "Saves.previous-*"), d => IsWholeSave(d, "old"));
    }

    [Fact]
    public void AbandonedSnapshots_AreDeleted_AndOtherTempDirectoriesAreKept()
    {
        var temp = World.TempSavePath;
        WriteSave(Path.Combine(temp, "snapshot-0123456789abcdef"), "abandoned");
        WriteMarker(Path.Combine(temp, "0123456789abcdef"), "archive extraction");

        World.DeleteAbandonedSnapshots();

        Assert.False(Directory.Exists(Path.Combine(temp, "snapshot-0123456789abcdef")));
        Assert.Equal("archive extraction", ReadMarker(Path.Combine(temp, "0123456789abcdef")));
    }

    [Fact]
    public void DiscardedStagedSave_IsNotPublishedOverARestoredSave()
    {
        // The previous run staged a complete save but stopped before publishing it.
        StageCompleteSave("staged");
        WriteSave(World.SavePath, "restored");

        Assert.True(World.HasStagedSave(World.SavePath));

        World.DiscardStagedSave(World.SavePath);
        World.RecoverStagedSave();

        Assert.False(World.HasStagedSave(World.SavePath));
        Assert.True(IsWholeSave(World.SavePath, "restored"));
        Assert.Contains(Directory.GetDirectories(_root, "Saves.next.superseded-*"), d => IsWholeSave(d, "staged"));
    }

    [Fact]
    public void UnmarkedStagedSave_IsNotSaveData()
    {
        WriteSave(World.StagedSavePath, "partial");

        Assert.False(World.HasStagedSave(World.SavePath));
    }
}
