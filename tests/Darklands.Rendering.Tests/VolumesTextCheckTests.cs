using Darklands.Content;
using Darklands.Localization;
using Darklands.Presentation;
using Darklands.Presentation.Views;

namespace Darklands.Rendering.Tests;

/// <summary>
/// The translator's side of the settings screen's row Sound volumes and its page (1.3): the template has every text, its placeholders
/// ($music, $effects, $percent) written as Fluent variables and explained in its comment; the pack check (and, through the same boxes,
/// the Workshop's width bar) measures the one-line texts against their columns and the notes against the two lines of the page's foot.
/// </summary>
public sealed class VolumesTextCheckTests
{
    /// <summary>The ids of the row and its page.</summary>
    internal static readonly string[] Ids =
    [
        SettingsTexts.Volumes, SettingsTexts.VolumesValue, SettingsTexts.VolumesNote, SettingsTexts.Music, SettingsTexts.MusicNote, SettingsTexts.Effects,
        SettingsTexts.EffectsNote, SettingsTexts.Level, SettingsTexts.NoSoundNote, SettingsTexts.PageKeys, SettingsTexts.Back,
    ];

    private static IReadOnlyList<LanguagePackCheck.Finding> Check(string ftl)
    {
        var files = GameFolder.Files!;
        var template = TranslatorTemplate.Build(files, []);
        var folder = Path.Combine(Path.GetTempPath(), "dl-volumes-check-" + Guid.NewGuid().ToString("N"));
        try
        {
            Directory.CreateDirectory(Path.Combine(folder, "text", "de"));
            File.WriteAllText(Path.Combine(folder, "pack.json"), """{ "language": "de" }""");
            File.WriteAllText(Path.Combine(folder, "text", "de", "ui.ftl"), ftl);
            return LanguagePackCheck.Run(LanguagePack.Load(folder, out _)!, new GameAssets(files), template, []);
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    private static string Id(string id) => KeyMangling.ToFluentId(id);

    [Fact]
    public void TheTemplateHasEveryTextWithItsPlaceholdersExplained()
    {
        if (GameFolder.Files is not { } files)
        {
            return;
        }
        var template = TranslatorTemplate.Build(files, []).ToDictionary(m => m.Key, StringComparer.Ordinal);
        Assert.All(Ids, id => Assert.Contains(id, template.Keys));
        Assert.All(Ids, id => Assert.Equal([SettingsLayout.Screen], template[id].Screens));
        Assert.Equal(["effects", "music"], template[SettingsTexts.VolumesValue].Variables.Order(StringComparer.Ordinal));
        Assert.Equal(["percent"], template[SettingsTexts.Level].Variables);
        Assert.Contains("without the % sign", template[SettingsTexts.VolumesValue].Comments[0], StringComparison.Ordinal);
        Assert.Contains("$percent", template[SettingsTexts.Level].Comments[0], StringComparison.Ordinal);
        // the one-line texts carry their room in the comment, as the boxes give it
        Assert.Contains("px", template[SettingsTexts.Music].Comments[0], StringComparison.Ordinal);
    }

    [Fact]
    public void TheBoxesAreTheColumnsAndTheEnglishFitsThem()
    {
        if (GameFolder.Files is not { } files)
        {
            return;
        }
        var boxes = ColumnBoxes.For(new GameAssets(files)).Where(b => b.Screens.Contains(SettingsLayout.Screen)).ToDictionary(b => b.Key, StringComparer.Ordinal);
        Assert.Equal([SettingsTexts.Volumes, SettingsTexts.VolumesValue, SettingsTexts.Music, SettingsTexts.Effects, SettingsTexts.Level, SettingsTexts.PageKeys,
            SettingsTexts.Back], boxes.Keys);
        Assert.Equal(SettingsLayout.ValueColumn - 4, boxes[SettingsTexts.Music].Room);
        Assert.Equal(3, boxes[SettingsTexts.Music].Font);
        Assert.Equal(1, boxes[SettingsTexts.PageKeys].Font);
        Assert.Equal("100", boxes[SettingsTexts.Level].Arguments!["percent"]);
        Assert.All(boxes.Values, b => Assert.True(b.English <= b.Room, $"{b.Key}: {b.English} px of {b.Room}"));
    }

    [Fact]
    public void ATranslationTooWideForItsColumnOrANoteTooLongIsAnOverflowAndAFittingOneIsQuiet()
    {
        if (GameFolder.Files is null)
        {
            return;
        }
        var fitting = Check($"{Id(SettingsTexts.Music)} = Musik\n{Id(SettingsTexts.Effects)} = Geräusche\n{Id(SettingsTexts.Level)} = {{ $percent }} %\n" +
            $"{Id(SettingsTexts.MusicNote)} = Die Stücke des Spiels. Zu hören, wenn sich der Bildschirm schließt.\n{Id(SettingsTexts.Back)} = Zurück\n");
        Assert.DoesNotContain(fitting, f => f.Severity == LanguagePackCheck.Severity.Overflow);
        var wide = Check($"{Id(SettingsTexts.Effects)} = Toneffekte und Geräusche der Schlachten\n");
        var overflow = Assert.Single(wide, f => f.Id == Id(SettingsTexts.Effects));
        Assert.Equal(LanguagePackCheck.Severity.Overflow, overflow.Severity);
        Assert.Contains("cut at the window's edge", overflow.Message, StringComparison.Ordinal);
        var note = string.Concat(Enumerable.Repeat("Die Geräusche der Schlachten und die gesprochenen Worte. ", 4));
        var longNote = Assert.Single(Check($"{Id(SettingsTexts.EffectsNote)} = {note}\n"), f => f.Id == Id(SettingsTexts.EffectsNote));
        Assert.Equal(LanguagePackCheck.Severity.Overflow, longNote.Severity);
        Assert.Contains("lines at the page's foot", longNote.Message, StringComparison.Ordinal);
    }
}
