using Fleetglass.Core;
using Xunit.Abstractions;

namespace Fleetglass.Core.Tests;

public class EveXPreviewImporterTests(ITestOutputHelper output)
{
    static EveXPreviewImporter.Result ImportFixture() =>
        EveXPreviewImporter.ImportFile(Path.Combine(AppContext.BaseDirectory, "Fixtures", "eve-x-preview.json"));

    [Fact]
    public void ImportsGlobalSettings()
    {
        var g = ImportFixture().Settings.Global;
        Assert.False(g.GlobalHotkeys);
        Assert.Equal("Eve", g.LastUsedProfile);
        Assert.Equal(10, g.ThumbnailSnapDistance); // stored as string "10"
        Assert.True(g.ThumbnailSnap);
        Assert.Equal(new Hotkey(KeyModifiers.Ctrl | KeyModifiers.Alt, "P"), g.SuspendHotkey);
        Assert.Equal(new Rect(20, 20, 250, 140), g.ThumbnailStartLocation);
    }

    [Fact]
    public void ImportsProfile()
    {
        var r = ImportFixture();
        Assert.Equal(["Default", "Eve"], r.Settings.Profiles.Keys.Order());
        var p = r.Settings.Profiles["eve"]; // case-insensitive

        Assert.Equal(new Hotkey(KeyModifiers.None, "F1"), p.Hotkeys["Pilot Alpha"]);
        Assert.Equal(new Hotkey(KeyModifiers.Ctrl, "1", "XButton1"), p.Hotkeys["Pilot Bravo"]);
        Assert.Equal(new Hotkey(KeyModifiers.None, "1", "XButton1"), p.Hotkeys["Pilot Charlie"]);
        Assert.Equal(new Hotkey(KeyModifiers.Ctrl, "1"), p.Hotkeys["Pilot Delta"]);
        Assert.False(p.Hotkeys.ContainsKey("Pilot Echo"));
        Assert.Single(r.Warnings, w => w.Contains("Pilot Echo") && w.Contains("nosuchkey"));

        var pvp = p.HotkeyGroups["pvp"];
        Assert.Equal(["Pilot Alpha", "Pilot Bravo", "Pilot Charlie"], pvp.Characters);
        Assert.Equal("1", pvp.Forwards!.Key);
        Assert.Equal("2", pvp.Backwards!.Key);
        Assert.Null(p.HotkeyGroups["empty"].Forwards);

        Assert.Equal(new Rect(909, 217, 218, 136), p.ThumbnailPositions["Pilot Alpha"]);
        Assert.True(p.ThumbnailPositions.ContainsKey("Frontier"));
        Assert.Equal(new ClientPlacement(-8, -8, 3456, 1408, true), p.ClientPositions["Pilot Alpha"]);
        Assert.Equal(["Pilot Charlie"], p.HiddenThumbnails);
        Assert.Equal(["Pilot Alpha", "Pilot Bravo"], p.Client.DontMinimizeClients);
        Assert.True(p.Client.AlwaysMaximize);
        Assert.True(p.Client.TrackClientPositions);
        Assert.Equal(70, p.Thumbnails.Opacity);

        Assert.True(p.CustomColorsActive);
        Assert.Equal(new CharacterColors("#ABCDEF", "#FF0000", "#112233"), p.CustomColors["Pilot Alpha"]);
        Assert.Equal(new CharacterColors(null, "#00FF00", null), p.CustomColors["Pilot Bravo"]);
    }

    [Fact]
    public void SkipsExamplePlaceholders()
    {
        var d = ImportFixture().Settings.Profiles["Default"];
        Assert.Empty(d.Hotkeys);
        Assert.Empty(d.CustomColors);
        Assert.Empty(d.Client.DontMinimizeClients);
    }

    [Fact]
    public void RoundTripsThroughStore()
    {
        var dir = Path.Combine(Path.GetTempPath(), "fleetglass-test-" + Guid.NewGuid());
        try
        {
            var store = new SettingsStore(dir);
            store.Save(ImportFixture().Settings);
            var loaded = store.Load();
            var p = loaded.Profiles["EVE"];
            Assert.Equal(new Hotkey(KeyModifiers.Ctrl, "1", "XButton1"), p.Hotkeys["pilot bravo"]);
            Assert.Contains("PILOT CHARLIE", p.HiddenThumbnails);
            Assert.Equal(FleetglassSettings.CurrentSchemaVersion, loaded.SchemaVersion);
        }
        finally { Directory.Delete(dir, true); }
    }

    /// <summary>Imports the developer's real file when present (never in CI) and prints the warnings.</summary>
    [Fact]
    public void ImportsRealFileWhenPresent()
    {
        var path = Environment.GetEnvironmentVariable("FLEETGLASS_REAL_EVEX_JSON");
        if (path is null || !File.Exists(path)) return;
        var r = EveXPreviewImporter.ImportFile(path);
        foreach (var (name, p) in r.Settings.Profiles)
            output.WriteLine($"{name}: {p.Hotkeys.Count} hotkeys, {p.HotkeyGroups.Count} groups, {p.ThumbnailPositions.Count} positions");
        foreach (var w in r.Warnings) output.WriteLine("WARN " + w);
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("{\"SchemaVersion\":1,\"Global\":{},\"Profiles\":{\"Default\":{}}}")]
    public void RejectsNonEveXPreviewJson(string json)
    {
        Assert.Throws<InvalidDataException>(() => EveXPreviewImporter.Import(json));
    }
}
