using Xunit;

namespace Server.Tests;

[Collection("Sequential Server Tests")]
public class LocalizationEntryTests
{
    private const int FormatNumber = 500002;
    private const int ParameterNumber = 500003;

    [Fact]
    public void TestClilocAsParameter()
    {
        using var clilocs = new TestClilocFile(
            "zzz",
            (FormatNumber, "This tests ~1_NUMBER~ as parameters."),
            (ParameterNumber, "clilocs")
        );

        string numericFormatter = Localization.Format(FormatNumber, "zzz", $"{ParameterNumber:#}");
        string stringParam = Localization.Format(FormatNumber, "zzz", $"{"#500003"}");

        Assert.Equal("This tests clilocs as parameters.", numericFormatter);
        Assert.Equal("This tests clilocs as parameters.", stringParam);
    }
}
