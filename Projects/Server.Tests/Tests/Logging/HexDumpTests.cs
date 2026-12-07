using System;
using Server.Logging;
using Xunit;

namespace Server.Tests.Logging;

public class HexDumpTests
{
    // Packet logs are read by tooling and people who expect the offset/16-column layout
    [Fact]
    public void RendersOffsetRowsWithPartialLastRow()
    {
        var data = new byte[17];
        for (var i = 0; i < data.Length; i++)
        {
            data[i] = (byte)(i * 0x11);
        }

        var nl = Environment.NewLine;
        var expected =
            nl +
            "        0  1  2  3  4  5  6  7  8  9  A  B  C  D  E  F" + nl +
            "       -- -- -- -- -- -- -- -- -- -- -- -- -- -- -- --" + nl +
            "0000   00 11 22 33 44 55 66 77 88 99 AA BB CC DD EE FF" + nl +
            "0010   10" + nl;

        Assert.Equal(expected, new HexDump(data).ToString());
    }

    [Fact]
    public void OffsetsWidenPastFourDigits()
    {
        var dump = new HexDump(new byte[0x10010]).ToString();

        Assert.Contains($"{Environment.NewLine}FFF0   00", dump);
        Assert.Contains($"{Environment.NewLine}10000   00", dump);
    }
}
