using Fleetglass.Core;

namespace Fleetglass.Core.Tests;

public sealed class SettingsStoreTests : IDisposable
{
    readonly string _dir = Path.Combine(Path.GetTempPath(), "fleetglass-test-" + Guid.NewGuid());
    public void Dispose() { if (Directory.Exists(_dir)) Directory.Delete(_dir, true); }

    [Fact]
    public void MissingFileGivesDefaults()
    {
        var s = new SettingsStore(_dir).Load();
        Assert.Equal("Default", s.Global.LastUsedProfile);
        Assert.True(s.Profiles.ContainsKey("default"));
    }

    [Fact]
    public void MissingPropertiesGetDefaults()
    {
        Directory.CreateDirectory(_dir);
        File.WriteAllText(Path.Combine(_dir, "settings.json"), """{"SchemaVersion":1,"Global":{"ThumbnailSnapDistance":7}}""");
        var s = new SettingsStore(_dir).Load();
        Assert.Equal(7, s.Global.ThumbnailSnapDistance);
        Assert.Equal("#57504E", s.Global.ThumbnailBackgroundColor);
        Assert.Equal(80, s.ActiveProfile.Thumbnails.Opacity);
    }

    [Fact]
    public void RefusesNewerSchema()
    {
        Directory.CreateDirectory(_dir);
        File.WriteAllText(Path.Combine(_dir, "settings.json"), """{"SchemaVersion":999}""");
        Assert.Throws<InvalidDataException>(() => new SettingsStore(_dir).Load());
    }

    [Fact]
    public void KeepsOnlyTenBackups()
    {
        var store = new SettingsStore(_dir);
        store.Save(new FleetglassSettings());
        for (var i = 0; i < 13; i++) store.Backup($"t{i:00}");
        var files = Directory.GetFiles(store.BackupDirectory);
        Assert.Equal(SettingsStore.MaxBackups, files.Length);
        Assert.Contains(files, f => f.EndsWith("-t12.json"));
        Assert.DoesNotContain(files, f => f.EndsWith("-t00.json"));
    }
}
