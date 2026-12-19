using System.Text.Json.Nodes;

namespace Darklands.Platform.Tests;

/// <summary>
/// The player's volumes in the settings file (sound.musicVolume, sound.effectsVolume; decision AUDIO-2): whole percentages from 0 to
/// 100, 100 when left out; anything else is reported and ignored; written by key (as the settings screen writes them) they read back the same.
/// </summary>
public sealed class VolumeSettingsTests
{
    [Fact]
    public void TheVolumesAreFullUnlessTheFileSaysOtherwise()
    {
        var none = ResolvedSettings.Resolve(new CommandLineOptions(), _ => null, new GameSettings());
        Assert.Equal((100, 100), (none.MusicVolume, none.EffectsVolume));
        var template = SettingsFile.Parse(SettingsFile.Template);
        Assert.Empty(template.Problems);
        Assert.Equal((100, 100), (template.Settings.MusicVolume, template.Settings.EffectsVolume));
        var load = SettingsFile.Parse("""{ "sound": { "musicVolume": 35, "effectsVolume": 0 } }""");
        Assert.Empty(load.Problems);
        var resolved = ResolvedSettings.Resolve(new CommandLineOptions(), _ => null, load.Settings);
        Assert.Equal((35, 0), (resolved.MusicVolume, resolved.EffectsVolume));
    }

    [Theory]
    [InlineData("""{ "sound": { "musicVolume": 101 } }""", "sound.musicVolume")]
    [InlineData("""{ "sound": { "effectsVolume": -5 } }""", "sound.effectsVolume")]
    [InlineData("""{ "sound": { "musicVolume": "loud" } }""", "sound.musicVolume")]
    [InlineData("""{ "sound": { "effectsVolume": 50.5 } }""", "sound.effectsVolume")]
    public void AVolumeOutsideZeroToAHundredIsReportedAndIgnored(string json, string key)
    {
        var load = SettingsFile.Parse(json);
        Assert.Contains(load.Problems, p => p.Contains(key, StringComparison.Ordinal));
        var resolved = ResolvedSettings.Resolve(new CommandLineOptions(), _ => null, load.Settings);
        Assert.Equal((100, 100), (resolved.MusicVolume, resolved.EffectsVolume));
    }

    [Fact]
    public void TheVolumesAreDocumentedInTheTemplate()
    {
        Assert.Contains("\"musicVolume\": 100", SettingsFile.Template);
        Assert.Contains("\"effectsVolume\": 100", SettingsFile.Template);
    }

    /// <summary>Written into the template file by key (the settings screen's way) and read back; a file without the keys gets them added.</summary>
    [Fact]
    public void TheVolumesRoundTripThroughTheFile()
    {
        using var scratch = new Scratch();
        var path = Path.Combine(scratch.Folder("out"), "walpurgis.settings.json");
        Assert.True(SettingsFile.TryWriteTemplate(path, out _));
        Assert.True(SettingsFileEdits.TrySet(path, new Dictionary<string, JsonNode?> { ["sound.musicVolume"] = 45, ["sound.effectsVolume"] = 80 }, out var message), message);
        var load = SettingsFile.Load(path);
        Assert.Empty(load.Problems);
        Assert.Equal((45, 80), (load.Settings.MusicVolume, load.Settings.EffectsVolume));

        // an older file, written before the volumes: the keys are added to its "sound" section
        var older = Path.Combine(scratch.Folder("older"), "walpurgis.settings.json");
        File.WriteAllText(older, """
            {
              // an older file
              "sound": {
                "card": "sb"
              }
            }
            """);
        Assert.True(SettingsFileEdits.TrySet(older, new Dictionary<string, JsonNode?> { ["sound.musicVolume"] = 0 }, out message), message);
        var read = SettingsFile.Load(older);
        Assert.Empty(read.Problems);
        Assert.Equal(("sb", 0, (int?)null), (read.Settings.SoundCard, read.Settings.MusicVolume, read.Settings.EffectsVolume));
    }
}
