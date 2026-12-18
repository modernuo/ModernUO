using System.Text.Json;
using Server.Json;
using Xunit;

namespace Server.Tests.Json;

public class Rectangle2DConverterTests
{
    private static Rectangle2D Read(string json) =>
        JsonSerializer.Deserialize<Rectangle2D>(json, JsonConfig.DefaultOptions);

    private static readonly Rectangle2D Expected = new(new Point2D(1, 2), new Point2D(11, 22));

    [Fact]
    public void Array_IsPositionAndSize() => Assert.Equal(Expected, Read("[1, 2, 10, 20]"));

    [Fact]
    public void Object_PositionAndSize() =>
        Assert.Equal(Expected, Read("""{ "x": 1, "y": 2, "w": 10, "h": 20 }"""));

    [Fact]
    public void Object_LongSizeNames() =>
        Assert.Equal(Expected, Read("""{ "x": 1, "y": 2, "width": 10, "height": 20 }"""));

    [Fact]
    public void Object_EndPoints() =>
        Assert.Equal(Expected, Read("""{ "x1": 1, "y1": 2, "x2": 11, "y2": 22 }"""));

    [Fact]
    public void Object_StartEnd() => Assert.Equal(Expected, Read("""{ "start": [1, 2], "end": [11, 22] }"""));

    [Fact]
    public void String_IsStartPlusEnd() => Assert.Equal(Expected, Read("\"(1, 2)+(11, 22)\""));

    [Theory]
    [InlineData("[1, 2, 10]")]
    [InlineData("[1, 2, 10, 20, 30]")]
    [InlineData("""{ "x": 1, "y": 2, "x2": 11, "y2": 22 }""")]
    [InlineData("""{ "start": [1, 2], "w": 10, "h": 20 }""")]
    [InlineData("""{ "x": 1, "y": 2, "depth": 3 }""")]
    [InlineData("true")]
    public void Malformed_Throws(string json) => Assert.Throws<JsonException>(() => Read(json));

    [Fact]
    public void RoundTrips() =>
        Assert.Equal(Expected, Read(JsonSerializer.Serialize(Expected, JsonConfig.DefaultOptions)));

    [Fact]
    public void Writes_EndPoints() =>
        Assert.Equal(
            """{"x1":1,"y1":2,"x2":11,"y2":22}""",
            JsonSerializer.Serialize(
                Expected,
                new JsonSerializerOptions(JsonConfig.DefaultOptions) { WriteIndented = false }
            )
        );
}
