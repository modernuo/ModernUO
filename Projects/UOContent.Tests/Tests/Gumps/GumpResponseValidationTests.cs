using System.Buffers;
using Server.Gumps;
using Server.Network;
using Server.Tests.Network;
using Xunit;

namespace Server.Tests.Gumps;

// The client closes a gump when it sends a response, so a response that fails validation must not
// leave the server's copy open: assistants replaying a recorded button (issue #507) would leak it.
[Collection("Sequential UOContent Tests")]
public class GumpResponseValidationTests
{
    [Fact]
    public void MissingButton_ClosesGump()
    {
        using var ns = PacketTestUtilities.CreateTestNetState();
        var gump = new LegacyTestGump("pet");
        ns.SendGump(gump);

        SendResponse(ns, gump, 5, 0, 0);

        Assert.False(ns.HasGump<LegacyTestGump>());
    }

    [Fact]
    public void RepeatedInvalidResponse_FindsNoGump()
    {
        using var ns = PacketTestUtilities.CreateTestNetState();
        var gump = new LegacyTestGump("pet");
        ns.SendGump(gump);

        SendResponse(ns, gump, 5, 0, 0);
        SendResponse(ns, gump, 5, 0, 0);

        Assert.False(ns.HasGump<LegacyTestGump>());
    }

    [Fact]
    public void TextEntryTooLong_ClosesGump()
    {
        using var ns = PacketTestUtilities.CreateTestNetState();
        var gump = new LegacyTestGump("pet");
        ns.SendGump(gump);

        var writer = new SpanWriter(stackalloc byte[64]);
        writer.Write(gump.Serial);
        writer.Write(gump.TypeID);
        writer.Write(1);
        writer.Write(0);
        writer.Write(1);
        writer.Write((ushort)0);
        writer.Write((ushort)240);

        GumpSystem.DisplayGumpResponse(ns, new SpanReader(writer.Span));

        Assert.False(ns.HasGump<LegacyTestGump>());
    }

    [Fact]
    public void BadSwitchCount_ClosesGump()
    {
        using var ns = PacketTestUtilities.CreateTestNetState();
        var gump = new LegacyTestGump("pet");
        ns.SendGump(gump);

        SendResponse(ns, gump, 1, 99, 0);

        Assert.False(ns.HasGump<LegacyTestGump>());
    }

    [Fact]
    public void BadTextCount_ClosesGump()
    {
        using var ns = PacketTestUtilities.CreateTestNetState();
        var gump = new LegacyTestGump("pet");
        ns.SendGump(gump);

        SendResponse(ns, gump, 1, 0, 99);

        Assert.False(ns.HasGump<LegacyTestGump>());
    }

    private static void SendResponse(NetState ns, BaseGump gump, int buttonId, int switchCount, int textCount)
    {
        var writer = new SpanWriter(stackalloc byte[64]);
        writer.Write(gump.Serial);
        writer.Write(gump.TypeID);
        writer.Write(buttonId);
        writer.Write(switchCount);
        writer.Write(textCount);

        GumpSystem.DisplayGumpResponse(ns, new SpanReader(writer.Span));
    }
}
