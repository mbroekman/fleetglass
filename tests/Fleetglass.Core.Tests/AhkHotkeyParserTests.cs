using Fleetglass.Core;

namespace Fleetglass.Core.Tests;

public class AhkHotkeyParserTests
{
    [Theory]
    [InlineData("1", KeyModifiers.None, "1", null)]
    [InlineData("f5", KeyModifiers.None, "F5", null)]
    [InlineData("^!p", KeyModifiers.Ctrl | KeyModifiers.Alt, "P", null)]
    [InlineData("+#Numpad1", KeyModifiers.Shift | KeyModifiers.Win, "Numpad1", null)]
    [InlineData("~*$F2", KeyModifiers.None, "F2", null)]
    [InlineData("ctrl & 1", KeyModifiers.Ctrl, "1", null)]
    [InlineData("LAlt & Tab", KeyModifiers.Alt, "Tab", null)]
    [InlineData("Xbutton1 & 1", KeyModifiers.None, "1", "XButton1")]
    [InlineData("^XButton1 & 1", KeyModifiers.Ctrl, "1", "XButton1")]
    [InlineData("XButton2", KeyModifiers.None, "XButton2", null)]
    [InlineData("^-", KeyModifiers.Ctrl, "-", null)]
    [InlineData("Esc", KeyModifiers.None, "Escape", null)]
    public void Parses(string text, KeyModifiers mods, string key, string? prefix)
    {
        var hk = AhkHotkeyParser.Parse(text, out var error);
        Assert.Null(error);
        Assert.Equal(new Hotkey(mods, key, prefix), hk);
    }

    [Theory]
    [InlineData("")]
    [InlineData("nosuchkey")]
    [InlineData("F1 Up")]
    [InlineData("Bogus & 1")]
    public void Rejects(string text)
    {
        Assert.Null(AhkHotkeyParser.Parse(text, out var error));
        Assert.NotNull(error);
    }

    [Theory]
    [InlineData("^!P")]
    [InlineData("^XButton1 & 1")]
    [InlineData("XButton2")]
    [InlineData("+#Numpad1")]
    public void AhkStringRoundTrips(string text) =>
        Assert.Equal(text, AhkHotkeyParser.Parse(text, out _)!.ToAhkString());

    [Fact]
    public void DisplayString() =>
        Assert.Equal("Ctrl+XButton1+1", new Hotkey(KeyModifiers.Ctrl, "1", "XButton1").ToString());
}
