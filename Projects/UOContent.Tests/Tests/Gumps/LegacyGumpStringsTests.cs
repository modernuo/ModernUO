using System;
using System.Buffers;
using System.Buffers.Binary;
using Server.Gumps;
using Xunit;

namespace Server.Tests.Gumps;

[Collection("Sequential UOContent Tests")]
public class LegacyGumpStringsTests
{
    private static int CompileAndReadStringsCount(Gump gump)
    {
        var buffer = new byte[0xFFFF];
        var writer = new SpanWriter(buffer);
        gump.Compile(ref writer);

        // 0xDD, length, serial, type, x, y, then the packed layout section: (4 + packed) length and unpacked length.
        var layoutSectionLength = BinaryPrimitives.ReadInt32BigEndian(buffer.AsSpan(19));
        return BinaryPrimitives.ReadInt32BigEndian(buffer.AsSpan(19 + 4 + layoutSectionLength));
    }

    [Fact]
    public void GumpLargerThanSeedBuffersCompiles()
    {
        // Overflows both the layout and strings seed buffers (128 KB each).
        var oversized = new Gump(0, 0);
        oversized.AddPage(0);
        for (var i = 0; i < 6000; i++)
        {
            oversized.AddLabel(10, 10, 0, $"oversized-{i}");
        }

        // Both sections deflate well enough to fit in one packet.
        Assert.Equal(6000, CompileAndReadStringsCount(oversized));

        var small = new Gump(0, 0);
        small.AddPage(0);
        small.AddLabel(10, 10, 0, "only");

        Assert.Equal(1, CompileAndReadStringsCount(small));
    }
}
