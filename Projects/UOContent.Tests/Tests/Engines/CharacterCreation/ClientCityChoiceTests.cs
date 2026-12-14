using Server;
using Xunit;

namespace UOContent.Tests.Engines.CharacterCreation;

public class ClientCityChoiceTests
{
    // Behavior measured from archived classic client builds.
    [Theory]
    [InlineData(null, 0, true)]
    [InlineData(null, 1, false)]
    [InlineData("5.0.9.1", 0, true)]
    [InlineData("5.0.9.1", 2, false)]
    [InlineData("7.0.0.4", 0, true)]
    [InlineData("7.0.0.4", 7, false)]
    [InlineData("7.0.1.1", 0, false)]
    [InlineData("7.0.12.1", 0, false)]
    [InlineData("7.0.12.1", 3, false)]
    [InlineData("7.0.13.0", 0, true)]
    [InlineData("7.0.15.1", 4, true)]
    [InlineData("7.0.16.0", 5, true)]
    public void ClientChoseCity_MatchesClientCitySelectionFlow(string version, int profession, bool expected)
    {
        var clientVersion = version == null ? null : new ClientVersion(version);

        Assert.Equal(
            expected,
            Server.Engines.CharacterCreation.CharacterCreation.ClientChoseCity(clientVersion, profession)
        );
    }
}
