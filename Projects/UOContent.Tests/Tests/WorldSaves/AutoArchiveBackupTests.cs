using System;
using System.IO;
using Server.Saves;
using Xunit;

namespace Server.Tests;

[Collection("Sequential UOContent Tests")]
public class AutoArchiveBackupTests : IDisposable
{
    private static readonly string[] SaveFiles =
    [
        "SerializedTypes.db",
        Path.Combine("Items", "Items.idx"),
        Path.Combine("Items", "Items.bin"),
        Path.Combine("Mobiles", "Mobiles.idx"),
        Path.Combine("Mobiles", "Mobiles.bin")
    ];

    private readonly string _root = Path.Combine(Path.GetTempPath(), $"muo-backup-{Guid.NewGuid():N}");
    private readonly string _savePath;
    private readonly string _backupRoot;

    public AutoArchiveBackupTests()
    {
        _savePath = Path.Combine(_root, "Saves");
        _backupRoot = Path.Combine(_root, "Backups", "Automatic");

        foreach (var file in SaveFiles)
        {
            var path = Path.Combine(_savePath, file);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, "old");
        }
    }

    public void Dispose()
    {
        try
        {
            Directory.Delete(_root, true);
        }
        catch
        {
            // best effort
        }
    }

    private static void AssertWholeBackup(string backupPath)
    {
        Assert.True(File.Exists(Path.Combine(backupPath, AutoArchive.BackupCompleteMarker)));

        foreach (var file in SaveFiles)
        {
            Assert.Equal("old", File.ReadAllText(Path.Combine(backupPath, file)));
        }
    }

    [Fact]
    public void Backup_TakesTheWholeSave_AndMarksItComplete()
    {
        var backupPath = AutoArchive.BackUpSave(_savePath, _backupRoot);

        AssertWholeBackup(backupPath);
        Assert.True(!Directory.Exists(_savePath) || Directory.GetFileSystemEntries(_savePath).Length == 0);
    }

    [Fact]
    public void Backup_WithAFileHeldOpen_IsStillWholeAndMarked()
    {
        // On Windows the open handle stops the directory rename, forcing the copy path.
        using (new FileStream(Path.Combine(_savePath, "Items", "Items.bin"), FileMode.Open, FileAccess.Read, FileShare.Read))
        {
            var backupPath = AutoArchive.BackUpSave(_savePath, _backupRoot);
            AssertWholeBackup(backupPath);
        }
    }

    [Fact]
    public void Backup_OfAnEmptySave_IsSkipped()
    {
        Directory.Delete(_savePath, true);
        Directory.CreateDirectory(_savePath);

        Assert.Null(AutoArchive.BackUpSave(_savePath, _backupRoot));
        Assert.False(Directory.Exists(_backupRoot));
    }

    [Fact]
    public void IncompleteBackups_AreDeleted_AndCompleteOrUnrelatedDirectoriesAreKept()
    {
        var complete = Path.Combine(_backupRoot, "2026-01-01-00-00-00");
        var incomplete = Path.Combine(_backupRoot, "2026-01-01-01-00-00");
        var unrelated = Path.Combine(_backupRoot, "keep-me");

        Directory.CreateDirectory(complete);
        File.WriteAllBytes(Path.Combine(complete, AutoArchive.BackupCompleteMarker), []);
        Directory.CreateDirectory(incomplete);
        File.WriteAllText(Path.Combine(incomplete, "SerializedTypes.db"), "partial");
        Directory.CreateDirectory(unrelated);

        AutoArchive.DeleteIncompleteBackups(_backupRoot);

        Assert.True(Directory.Exists(complete));
        Assert.False(Directory.Exists(incomplete));
        Assert.True(Directory.Exists(unrelated));
    }

    [Fact]
    public void Backup_DeletesAnEarlierIncompleteBackup()
    {
        var incomplete = Path.Combine(_backupRoot, "2026-01-01-01-00-00");
        Directory.CreateDirectory(incomplete);

        var backupPath = AutoArchive.BackUpSave(_savePath, _backupRoot);

        AssertWholeBackup(backupPath);
        Assert.False(Directory.Exists(incomplete));
    }
}
