using Darklands.Content;
using Darklands.Localization;
using Darklands.Presentation.Graphics;

namespace Darklands.Presentation;

/// <summary>
/// The boxes of texts drawn in a column whose room the screens' code fixes, for the keys the recorded sessions never drew (so the
/// shipped boxes have none): the template's comments, the pack check and the Workshop measure a translation against them as against
/// the recorded ones. A box the shipped (or a pack's own) boxes have wins. Today: the formulae's short names in the alchemy screen's
/// batch list, the lines of the notices about a game's rules (one box a line, over the card window), and the one-line texts of the
/// settings screen's row Sound volumes and its page (1.3: each cut at its column's end).
/// </summary>
// Not in the original: the 1.2 translations (the untranslated-text audit, issue 5).
public static class ColumnBoxes
{
    // orig: R033 (the batch page, AlchemyScreen.DrawBatchPage): the short name at x 0xDE in font 1, the row's highlight band from x 0xC1
    //   (ListX + 1), 0x5A wide: 61 pixels to the band's end; the first row at y 0x2D
    private const int ShortNameX = 0xDE;
    private const int BandRight = 0xC0 + 1 + 0x5A;
    private const int FirstRow = 0x2D;

    /// <summary>The room of a formula's short name in the batch list (pixels).</summary>
    public const int FormulaShortRoom = BandRight - ShortNameX;

    // the notices a loaded game gives about its rules (DarklandsGame.KeepRecordedRules): each line is one framed box in the card window's
    //   font (slot 3), centred in the window (x 60..320, MessageBox), so a line may be 250 px wide (the box adds 5 px each side)
    private const int NoticeRoom = Canvas.Width - 60 - 10;
    private const int NoticeFont = 3;

    private static readonly (string Id, string? Argument)[] NoticeLines =
    [
        ("id:rw.save.rules-switch.1", "rules"), ("id:rw.save.rules-switch.2", "chosen"), ("id:rw.save.rules-switch.3", null),
        ("id:rw.save.rules-kept.1", null), ("id:rw.save.rules-kept.2", "rules"),
        ("id:rw.save.rules-unreadable.1", null), ("id:rw.save.rules-unreadable.2", "rules"),
        ("id:rw.save.rules-unknown.1", null), ("id:rw.save.rules-unknown.2", null), ("id:rw.save.rules-unknown.3", null),
        ("id:rw.save.on-a-map.1", null), ("id:rw.save.on-a-map.2", null),
        ("id:rw.new-game.original-rules.1", null), ("id:rw.new-game.original-rules.2", null), ("id:rw.new-game.original-rules.3", null),
    ];

    // the settings screen's texts of the row Sound volumes and its page (SettingsView.Draw, SettingsLayout): the labels in the card window's
    //   font (slot 3) up to 4 px before the value column; the row's value ("100% / 100%") from the value column to the list's end; a
    //   level ("100%") after its bar; the keys' line and the Back button in the menu bar's font (slot 1). The numbers are the widest (100).
    private const int SettingsList = Views.SettingsLayout.PageWidth - 24;
    private const int SettingsLabelRoom = Views.SettingsLayout.ValueColumn - 4;
    private const int SettingsValueRoom = SettingsList - Views.SettingsLayout.ValueColumn;
    private const int SettingsLevelRoom = SettingsValueRoom - Views.SettingsLayout.BarWidth - 6;
    // the Back button's label, centred in the Close button (44 px, its two frames 2 px a side)
    private const int SettingsButtonRoom = 44 - 4;

    private static readonly (string Id, int Room, int Font, (string Name, string Value)[] Arguments)[] SettingsLines =
    [
        (Views.SettingsTexts.Volumes, SettingsLabelRoom, 3, []),
        (Views.SettingsTexts.VolumesValue, SettingsValueRoom, 3, [("music", "100"), ("effects", "100")]),
        (Views.SettingsTexts.Music, SettingsLabelRoom, 3, []),
        (Views.SettingsTexts.Effects, SettingsLabelRoom, 3, []),
        (Views.SettingsTexts.Level, SettingsLevelRoom, 3, [("percent", "100")]),
        (Views.SettingsTexts.PageKeys, SettingsList, 1, []),
        (Views.SettingsTexts.Back, SettingsButtonRoom, 1, []),
    ];

    /// <summary>The boxes of the fixed columns for the game in <paramref name="assets"/> (the English measured in its own font).</summary>
    public static IReadOnlyList<TextBox> For(GameAssets assets)
    {
        ArgumentNullException.ThrowIfNull(assets);
        var font = new TextPainter(assets.Font(1));
        var formulae = GameData.For(assets.Files).World.Items.Formulae;
        var names = GameData.For(assets.Files).Names;
        var columns = formulae.Select(f => new TextBox(names.FormulaShort(f.Index), font.Measure(f.ShortName), FormulaShortRoom, true, 1, null)
        {
            Screens = ["AlchemyScreen"],
            X = ShortNameX,
            Y = FirstRow,
        });
        // the preset's name is as wide as the longest of the three in English ("Restored"); a translation is measured with its own word
        var notice = new TextPainter(assets.Font(NoticeFont));
        var notices = NoticeLines.Select(line =>
        {
            var arguments = line.Argument is { } name ? new Dictionary<string, string> { [name] = "Restored" } : null;
            var words = Darklands.Content.Formats.Text.Strings.OriginalMessageText.OwnWords(Darklands.Core.GameText.Of(line.Id, arguments?.Select(a => (a.Key, (object)a.Value)).ToArray() ?? []))!;
            return new TextBox(line.Id, notice.Measure(words), NoticeRoom, false, NoticeFont, arguments) { Screens = ["MessageBox"] };
        });
        var settings = SettingsLines.Select(line =>
        {
            var words = Darklands.Content.Formats.Text.Strings.OriginalMessageText.OwnWords(Darklands.Core.GameText.Of(line.Id, [.. line.Arguments.Select(a => (a.Name, (object)a.Value))]))!;
            var arguments = line.Arguments.Length == 0 ? null : line.Arguments.ToDictionary(a => a.Name, a => a.Value, StringComparer.Ordinal);
            return new TextBox(line.Id, new TextPainter(assets.Font(line.Font)).Measure(words), line.Room, true, line.Font, arguments) { Screens = [Views.SettingsLayout.Screen] };
        });
        return [.. columns, .. notices, .. settings];
    }

    /// <summary><paramref name="boxes"/> with the fixed columns' boxes for the keys it has none of.</summary>
    public static IReadOnlyList<TextBox> With(IReadOnlyList<TextBox> boxes, GameAssets assets)
    {
        ArgumentNullException.ThrowIfNull(boxes);
        var known = boxes.Select(b => b.Key).ToHashSet(StringComparer.Ordinal);
        return [.. boxes, .. For(assets).Where(b => !known.Contains(b.Key))];
    }
}
