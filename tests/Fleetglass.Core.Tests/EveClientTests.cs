using Fleetglass.Core;

namespace Fleetglass.Core.Tests;

public class EveClientTests
{
    [Theory]
    [InlineData("EVE - IndustryOnly Broekman", "IndustryOnly Broekman")]
    [InlineData("EVE - A", "A")]
    [InlineData("EVE", null)]
    [InlineData("EVE - ", null)]
    [InlineData("Notepad", null)]
    [InlineData(null, null)]
    public void CharacterFromTitle(string? title, string? expected) =>
        Assert.Equal(expected, EveClient.CharacterFromTitle(title));
}
