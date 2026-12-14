using System;
using System.IO;
using Serilog;
using Serilog.Events;
using Server.Logging;
using Xunit;

namespace Server.Tests.Logging;

public class FileLogFormatterTests
{
    private static LogEvent Bind(string template, params object[] args)
    {
        using var logger = new LoggerConfiguration().Destructure.AsScalar<HexDump>().CreateLogger();
        Assert.True(logger.BindMessageTemplate(template, args, out var parsed, out var properties));
        return new LogEvent(DateTimeOffset.Now, LogEventLevel.Information, null, parsed, properties);
    }

    // Reimplements Serilog's rendering, so pin the packet-log line: literal strings, formats applied
    [Fact]
    public void WritesPacketLogLayout()
    {
        var dump = new HexDump([0xAB, 0x01]);
        var logEvent = Bind(
            "{Time:HH:mm:ss.ffff}: {Direction} 0x{PacketId:X2} (Length: {Length}){Dump}",
            new DateTime(2026, 1, 2, 3, 4, 5, 678),
            "Client -> Server",
            (byte)0xAB,
            2,
            dump
        );

        var output = new StringWriter();
        FileLogFormatter.Instance.Format(logEvent, output);

        var nl = Environment.NewLine;
        var expected =
            "03:04:05.6780: Client -> Server 0xAB (Length: 2)" + nl +
            "        0  1  2  3  4  5  6  7  8  9  A  B  C  D  E  F" + nl +
            "       -- -- -- -- -- -- -- -- -- -- -- -- -- -- -- --" + nl +
            "0000   AB 01" + nl + nl + nl;

        Assert.Equal(expected, output.ToString());
    }

    [Fact]
    public void ReleasesTheDumpBufferOnceWritten()
    {
        var dump = new HexDump([0xAB]);
        FileLogFormatter.Instance.Format(Bind("{Dump}", dump), new StringWriter());

        Assert.DoesNotContain("AB", dump.ToString());
    }
}
