using System;
using System.Buffers;
using Server.Gumps;
using Xunit;

namespace Server.Tests.Gumps;

[Collection("Sequential UOContent Tests")]
public class StaticGumpStringSlotTests
{
    // 0xDD, length, serial and type differ per gump; everything after them is the layout and strings.
    private const int HeaderLength = 11;

    private static byte[] Compile(BaseGump gump)
    {
        var buffer = new byte[0xFFFF];
        var writer = new SpanWriter(buffer);
        gump.Compile(ref writer);
        return writer.Span[HeaderLength..].ToArray();
    }

    [Fact]
    public void FailedBuildStringsDoesNotResolveAnotherGumpsSlots()
    {
        var clean = Compile(new UnsetSlotGumpA());

        Assert.Throws<InvalidOperationException>(() => Compile(new ThrowingBuildStringsGump()));

        Assert.Equal(clean, Compile(new UnsetSlotGumpB()));
    }

    private class ThrowingBuildStringsGump : StaticGump<ThrowingBuildStringsGump>
    {
        public ThrowingBuildStringsGump() : base(0, 0)
        {
        }

        protected override void BuildLayout(ref StaticGumpBuilder builder)
        {
            builder.AddPage();
            builder.AddLabelPlaceholder(10, 10, 0, "shared");
        }

        protected override void BuildStrings(ref GumpStringsBuilder builder)
        {
            builder.SetStringSlot("shared", "value");
            throw new InvalidOperationException();
        }
    }

    // Identical layouts with an unset slot, so their packets match apart from the header.
    private class UnsetSlotGumpA : StaticGump<UnsetSlotGumpA>
    {
        public UnsetSlotGumpA() : base(0, 0)
        {
        }

        protected override void BuildLayout(ref StaticGumpBuilder builder)
        {
            builder.AddPage();
            builder.AddLabel(10, 10, 0, "static");
            builder.AddLabelPlaceholder(10, 30, 0, "shared");
        }
    }

    private class UnsetSlotGumpB : StaticGump<UnsetSlotGumpB>
    {
        public UnsetSlotGumpB() : base(0, 0)
        {
        }

        protected override void BuildLayout(ref StaticGumpBuilder builder)
        {
            builder.AddPage();
            builder.AddLabel(10, 10, 0, "static");
            builder.AddLabelPlaceholder(10, 30, 0, "shared");
        }
    }
}
