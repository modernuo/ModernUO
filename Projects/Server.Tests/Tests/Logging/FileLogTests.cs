using System;
using System.IO;
using System.Linq;
using System.Threading;
using Server.Logging;
using Xunit;

namespace Server.Tests.Logging;

public sealed class FileLogTests : IDisposable
{
    private readonly string _directory = Path.Combine(Path.GetTempPath(), $"muo-filelog-{Guid.NewGuid():N}");

    public void Dispose()
    {
        if (Directory.Exists(_directory))
        {
            Directory.Delete(_directory, true);
        }
    }

    private string LogPath(string name = "test.log") => Path.Combine(_directory, name);

    private static string Entries(params string[] lines) =>
        string.Concat(lines.Select(line => line + Environment.NewLine + Environment.NewLine));

    private string[] FileNames() => [..Directory.GetFiles(_directory).Select(Path.GetFileName).Order(StringComparer.Ordinal)];

    [Fact]
    public void WritesPacketLogLayout()
    {
        using (var log = new FileLogWriter())
        {
            log.Write(
                LogPath(),
                "{Time:HH:mm:ss.ffff}: {Direction} 0x{PacketId:X2} (Length: {Length}){Dump}",
                [new DateTime(2026, 1, 2, 3, 4, 5, 678), "Client -> Server", (byte)0xAB, 2, new HexDump([0xAB, 0x01])]
            );
        }

        var nl = Environment.NewLine;
        var expected =
            "03:04:05.6780: Client -> Server 0xAB (Length: 2)" + nl +
            "        0  1  2  3  4  5  6  7  8  9  A  B  C  D  E  F" + nl +
            "       -- -- -- -- -- -- -- -- -- -- -- -- -- -- -- --" + nl +
            "0000   AB 01" + nl + nl + nl;

        Assert.Equal(expected, File.ReadAllText(LogPath()));
    }

    [Fact]
    public void ReleasesTheDumpBufferOnceWritten()
    {
        var dump = new HexDump([0xAB]);
        using (var log = new FileLogWriter())
        {
            log.Write(LogPath(), "{Dump}", [dump]);
        }

        Assert.DoesNotContain("AB", dump.ToString());
    }

    [Fact]
    public void TakesObjectsAsTheyAreAtTheCall()
    {
        var item = new Changing { Name = "before" };
        object[] args = [item, null];
        using (var log = new FileLogWriter { CanWrite = static () => false })
        {
            log.Write(LogPath(), "{Item} {Nothing} {Missing}", args);
            item.Name = "after";
        }

        Assert.Equal(Entries("before null {Missing}"), File.ReadAllText(LogPath()));
        Assert.Same(item, args[0]);
    }

    [Fact]
    public void RollsAtTheSizeLimitAndKeepsTheNewestFiles()
    {
        using (var log = new FileLogWriter(fileSizeLimit: 1, retainedFiles: 3))
        {
            for (var i = 0; i < 6; i++)
            {
                log.Write(LogPath(), "{Number}", [i]);
            }
        }

        Assert.Equal(["test_003.log", "test_004.log", "test_005.log"], FileNames());
        Assert.Equal(Entries("5"), File.ReadAllText(LogPath("test_005.log")));
    }

    [Fact]
    public void ARestartAppendsToTheNewestFileAndLeavesOtherFilesAlone()
    {
        Directory.CreateDirectory(_directory);
        string[] others = ["test_abc.log", "test_01.log", "testing.log", "test_009.txt"];
        foreach (var name in others.Append("test.log").Append("test_002.log").Append("test_1000.log"))
        {
            File.WriteAllText(LogPath(name), "old ");
        }

        using (var log = new FileLogWriter(retainedFiles: 1))
        {
            log.Write(LogPath(), "new", []);
        }

        Assert.Equal(others.Append("test_1000.log").Order(StringComparer.Ordinal), FileNames());
        Assert.Equal("old " + Entries("new"), File.ReadAllText(LogPath("test_1000.log")));
    }

    [Fact]
    public void MovesOnWhenTheFileIsHeldByAnotherProgram()
    {
        Directory.CreateDirectory(_directory);
        using (File.Open(LogPath(), FileMode.Create, FileAccess.Write, FileShare.None))
        {
            using var log = new FileLogWriter();
            log.Write(LogPath(), "entry", []);
        }

        Assert.Equal(Entries("entry"), File.ReadAllText(LogPath("test_001.log")));
    }

    [Fact]
    public void KeepsWritingWhenMoreFilesAreInUseThanMayBeOpen()
    {
        using (var log = new FileLogWriter(maxOpenFiles: 2))
        {
            for (var i = 0; i < 20; i++)
            {
                log.Write(LogPath($"{i % 5}.log"), "{Number}", [i]);
            }
        }

        for (var i = 0; i < 5; i++)
        {
            Assert.Equal(Entries($"{i}", $"{i + 5}", $"{i + 10}", $"{i + 15}"), File.ReadAllText(LogPath($"{i}.log")));
        }
    }

    [Fact]
    public void AFileThatCannotBeOpenedLosesOnlyItsOwnEntries()
    {
        // A file stands where the log needs a directory
        Directory.CreateDirectory(_directory);
        File.WriteAllText(LogPath("blocked"), "");

        using (var log = new FileLogWriter())
        {
            log.Write(Path.Combine(LogPath("blocked"), "a.log"), "lost", []);
            log.Write(LogPath(), "kept", []);
        }

        Assert.Equal(Entries("kept"), File.ReadAllText(LogPath()));
    }

    [Fact]
    public void WaitsForTheSaveThenDropsWhatDoesNotFit()
    {
        using var checkedGate = new ManualResetEventSlim();
        using (var log = new FileLogWriter(queueCapacity: 3))
        {
            log.CanWrite = () =>
            {
                checkedGate.Set();
                return false;
            };

            // The writer holds the first entry while the gate is closed, so the queue takes three more
            log.Write(LogPath(), "{Number}", [0]);
            Assert.True(checkedGate.Wait(TimeSpan.FromSeconds(10)));
            for (var i = 1; i < 10; i++)
            {
                log.Write(LogPath(), "{Number}", [i]);
            }

            Assert.False(File.Exists(LogPath()));
        }

        // Closing writes the queue even though the gate never opened
        Assert.Equal(Entries("0", "1", "2", "3"), File.ReadAllText(LogPath()));
    }

    [Fact]
    public void IgnoresEntriesAfterClosing()
    {
        var log = new FileLogWriter();
        log.Write(LogPath(), "before", []);
        log.Dispose();
        log.Write(LogPath(), "after", []);
        log.Dispose();

        Assert.Equal(Entries("before"), File.ReadAllText(LogPath()));
    }

    private sealed class Changing
    {
        public string Name { get; set; }

        public override string ToString() => Name;
    }
}
