using System.IO;
using Xunit;

namespace Server.Tests;

public class ClilocTableTests
{
    [Fact]
    public void ClilocTable_ClientFileKeepsTheLastDuplicateAndSorts()
    {
        var path = Path.GetTempFileName();
        try
        {
            using (var w = new BinaryWriter(File.Create(path)))
            {
                w.Write(2);
                w.Write((short)1);
                foreach (var (number, text) in new[] { (500, "five"), (100, "one"), (500, "FIVE"), (300, "thrée") })
                {
                    var bytes = System.Text.Encoding.UTF8.GetBytes(text);
                    w.Write(number);
                    w.Write((byte)0);
                    w.Write((ushort)bytes.Length);
                    w.Write(bytes);
                }
            }

            var table = ClilocTable.FromClientFile(path);
            Assert.Equal(3, table.Count);
            Assert.Equal(100, table.NumberAt(0));
            Assert.True(table.TryGetText(500, out var five));
            Assert.Equal("FIVE", five);
            Assert.True(table.TryGetText(300, out var three));
            Assert.Equal("thrée", three);
            Assert.False(table.TryGetText(200, out _));
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void ClilocTable_RejectsMalformedPayloads()
    {
        // count 2, blob 2, ids not ascending
        byte[] unsorted = [2, 0, 0, 0, 2, 0, 0, 0, 5, 0, 0, 0, 4, 0, 0, 0, 1, 0, 0, 0, 2, 0, 0, 0, (byte)'a', (byte)'b'];
        Assert.Null(ClilocTable.TryParse(unsorted));

        // ends past the blob
        byte[] longEnd = [1, 0, 0, 0, 1, 0, 0, 0, 5, 0, 0, 0, 2, 0, 0, 0, (byte)'a'];
        Assert.Null(ClilocTable.TryParse(longEnd));

        byte[] good = [1, 0, 0, 0, 1, 0, 0, 0, 5, 0, 0, 0, 1, 0, 0, 0, (byte)'a'];
        Assert.NotNull(ClilocTable.TryParse(good));
    }
}
