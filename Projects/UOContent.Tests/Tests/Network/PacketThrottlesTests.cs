using System.Text.Json;
using Server.Network;
using Xunit;

namespace UOContent.Tests;

public class PacketThrottlesTests
{
    [Theory]
    [InlineData("25", 25, 1)]
    [InlineData("0", 0, 1)]
    [InlineData("""{ "delay": 500 }""", 500, 1)]
    [InlineData("""{ "delay": 25, "burst": 5 }""", 25, 5)]
    public void TryParseThrottle_Valid(string json, int expectedDelay, int expectedBurst)
    {
        Assert.True(PacketThrottles.TryParseThrottle(Parse(json), out var delay, out var burst));
        Assert.Equal(expectedDelay, delay);
        Assert.Equal(expectedBurst, burst);
    }

    [Theory]
    [InlineData("-1")]
    [InlineData("2.5")]
    [InlineData("null")]
    [InlineData("\"25\"")]
    [InlineData("{}")]
    [InlineData("""{ "delay": -1 }""")]
    [InlineData("""{ "delay": "25" }""")]
    [InlineData("""{ "delay": 25, "burst": 0 }""")]
    [InlineData("""{ "delay": 25, "burst": 101 }""")]
    [InlineData("""{ "delay": 25, "burst": "5" }""")]
    public void TryParseThrottle_Invalid(string json)
    {
        Assert.False(PacketThrottles.TryParseThrottle(Parse(json), out _, out _));
    }

    private static JsonElement Parse(string json)
    {
        using var document = JsonDocument.Parse(json);
        return document.RootElement.Clone();
    }
}
