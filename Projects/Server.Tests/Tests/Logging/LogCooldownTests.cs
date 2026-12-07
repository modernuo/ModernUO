using Server.Logging;
using Xunit;

namespace Server.Tests.Logging;

[Collection("Sequential Server Tests")]
public class LogCooldownTests
{
    private const long Cooldown = 300_000;

    [Theory]
    [InlineData(0L)]
    [InlineData(1_000_000L)]
    [InlineData(long.MaxValue - 100_000)]
    [InlineData(-4_000_000_000_000L)]
    public void TryEnter_PassesFirstThenOncePerCooldown(long startTicks)
    {
        var previousTicks = Core._tickCount;

        try
        {
            var cooldown = new LogCooldown();

            Core._tickCount = startTicks;
            Assert.True(cooldown.TryEnter(Cooldown));
            Assert.False(cooldown.TryEnter(Cooldown));

            Core._tickCount = unchecked(startTicks + Cooldown - 1);
            Assert.False(cooldown.TryEnter(Cooldown));

            Core._tickCount = unchecked(startTicks + Cooldown);
            Assert.True(cooldown.TryEnter(Cooldown));
            Assert.False(cooldown.TryEnter(Cooldown));
        }
        finally
        {
            Core._tickCount = previousTicks;
        }
    }
}
