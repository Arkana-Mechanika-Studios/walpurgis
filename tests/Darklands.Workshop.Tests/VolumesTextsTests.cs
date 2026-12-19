using Darklands.Presentation.Views;
using Darklands.Workshop.Text;

namespace Darklands.Workshop.Tests;

/// <summary>
/// The texts of the settings screen's row Sound volumes and its page (1.3) in the Workshop's translation editor: a new pack lists them
/// under the screen Settings with their room, the export carries them with their placeholders to keep, and the check measures a
/// translation of them (a label too wide for its column, a note too long for the page's foot).
/// </summary>
public sealed class VolumesTextsTests
{
    private static readonly string[] Ids =
    [
        SettingsTexts.Volumes, SettingsTexts.VolumesValue, SettingsTexts.VolumesNote, SettingsTexts.Music, SettingsTexts.MusicNote, SettingsTexts.Effects,
        SettingsTexts.EffectsNote, SettingsTexts.Level, SettingsTexts.NoSoundNote, SettingsTexts.PageKeys, SettingsTexts.Back,
    ];

    [Fact]
    public void ANewPackListsExportsAndChecksThem()
    {
        if (GameFolder.Files is null || Darklands.Platform.LocalPaths.Get("game", "DARKLANDS_DIR") is not { } game)
        {
            return;
        }
        var folder = Path.Combine(Path.GetTempPath(), "dl-volumes-texts-" + Guid.NewGuid().ToString("N"));
        try
        {
            var project = TextProject.Create(folder, "de", "Test", null, game);
            var entries = Ids.Select(id => project.Entries.Single(e => e.Key == id)).ToList();
            // listed under the screen Settings
            var settings = project.ByScreen().Single(s => s.Screen == SettingsLayout.Screen).Entries;
            Assert.All(entries, e => Assert.Contains(e, settings));
            Assert.Equal("{ $music }% / { $effects }%", entries[1].English);
            // exported with their box and the placeholders to keep
            var items = TextExport.Items(project, entries, Glossary.Load(folder));
            Assert.Equal(Ids, items.Select(i => i.Key));
            Assert.Contains("$music", items[1].Keep);
            Assert.Contains("$effects", items[1].Keep);
            // the box (a column cut at its end: "box 108 px") and what the placeholders stand for, in the note
            Assert.Contains("box 108 px", items.Single(i => i.Key == SettingsTexts.Music).Note, StringComparison.Ordinal);
            Assert.Contains("without the % sign", items[1].Note, StringComparison.Ordinal);
            // translated, saved and checked: a fitting label is quiet, one too wide for its column and a note too long are problems
            project.Set(entries[3], "Musik");
            project.Set(entries[5], "Toneffekte und Geräusche der Schlachten");
            project.Set(entries[6], string.Concat(Enumerable.Repeat("Die Geräusche der Schlachten und die gesprochenen Worte. ", 4)));
            project.Save();
            project.Check();
            Assert.Equal(TextState.Translated, entries[3].State);
            Assert.Equal(TextState.Problem, entries[5].State);
            Assert.Equal(TextState.Problem, entries[6].State);
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }
}
