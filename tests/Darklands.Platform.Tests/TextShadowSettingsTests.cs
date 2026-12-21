namespace Darklands.Platform.Tests;

/// <summary>
/// text.shadow (GitHub issue 20, point 5): the drop shadow under a font pack's letters. Unset by default (null: as the font's slots ask,
/// the packs we ship ask for none); true or false in the file; the template written on the first run has it unset ("").
/// </summary>
public sealed class TextShadowSettingsTests
{
    [Fact]
    public void UnsetByDefault()
    {
        var resolved = ResolvedSettings.Resolve(new CommandLineOptions(), _ => null, new GameSettings());
        Assert.Null(resolved.TextShadow);
        Assert.Null(SettingsFile.Parse("{}").Settings.TextShadow);
    }

    [Theory]
    [InlineData("true", true)]
    [InlineData("false", false)]
    [InlineData("null", null)]
    [InlineData("\"\"", null)]
    public void TheFileSetsIt(string value, bool? expected)
    {
        var load = SettingsFile.Parse($$"""{ "text": { "shadow": {{value}} } }""");
        Assert.Empty(load.Problems);
        Assert.Equal(expected, load.Settings.TextShadow);
        Assert.Equal(expected, ResolvedSettings.Resolve(new CommandLineOptions(), _ => null, load.Settings).TextShadow);
    }

    [Fact]
    public void AWordIsReportedAndIgnored()
    {
        var load = SettingsFile.Parse("""{ "text": { "shadow": "yes" } }""");
        Assert.Contains(load.Problems, p => p.Contains("text.shadow", StringComparison.Ordinal));
        Assert.Null(load.Settings.TextShadow);
    }

    [Fact]
    public void TheTemplateHasItUnset()
    {
        Assert.Contains("\"shadow\": \"\"", SettingsFile.Template, StringComparison.Ordinal);
        var load = SettingsFile.Parse(SettingsFile.Template);
        Assert.Empty(load.Problems);
        Assert.Null(load.Settings.TextShadow);
    }
}
