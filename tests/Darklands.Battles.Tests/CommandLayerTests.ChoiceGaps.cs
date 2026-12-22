using Darklands.Cards;
using Darklands.Content;
using Darklands.Platform;
using Darklands.Presentation;
using Darklands.Simulation;
using Darklands.Simulation.Mods;

namespace Darklands.Battles.Tests;

// The room between a mod card's choices as the card screen draws them (docs/MODS.md; the marks themselves: ChoiceGapsTests).
public sealed partial class CommandLayerTests
{
    [Fact]
    public void AModCardsChoicesAreDrawnApartAndAFullCardAsBefore()
    {
        if (GameFolder.Files is not { } files)
        {
            return;
        }
        var line = ChoicePoints(files, "One line.", "Yes.", "No.", "Perhaps.");
        // each choice is a line high and two pixels from the next
        Assert.Equal(3, line.Count);
        Assert.Equal(line[1].Y - line[0].Y, line[2].Y - line[1].Y);
        var full = ChoicePoints(files, string.Join("\\n", Enumerable.Repeat("One line.", LinesOfAFullCard(files))), "Yes.", "No.", "Perhaps.");
        Assert.Equal(2, line[1].Y - line[0].Y - (full[1].Y - full[0].Y));
    }

    // the most lines of text with which the three choices still fit the window without room between them
    private static int LinesOfAFullCard(GameFiles files)
    {
        var one = ChoicePoints(files, "One line.", "Yes.", "No.", "Perhaps.");
        var apart = one[1].Y - one[0].Y;
        for (var n = 1; ; n++)
        {
            var areas = ChoicePoints(files, string.Join("\\n", Enumerable.Repeat("One line.", n)), "Yes.", "No.", "Perhaps.");
            if (areas[1].Y - areas[0].Y < apart)
            {
                return n;
            }
            Assert.True(n < 40, "the choices never close up");
        }
    }

    // where the card screen drew the choices of a mod card with this text
    private static List<(int X, int Y)> ChoicePoints(GameFiles files, string text, params string[] choices)
    {
        var options = string.Join(",", choices.Select(c => $$"""{ "text": "{{c}}", "next": 2 }"""));
        var root = Path.Combine(Path.GetTempPath(), "dl-choice-gaps-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        File.WriteAllText(Path.Combine(root, ModFolder.ManifestName), $$"""{ "cards": [ { "number": 366, "savesAs": 2, "name": "$Test00", "picture": 34, "pages": [ { "id": "p", "text": "{{text}}", "options": [ {{options}} ] } ] } ] }""");
        var set = ModSet.Load([ModFolders.Read(root)]);
        Directory.Delete(root, recursive: true);
        Assert.True(set.Cards.HasModCards, string.Join("\n", set.Log));
        var off = new MouseState(5, 5, MouseButtons.None);
        List<(int X, int Y)>? seen = null;
        GameUi? ui = null;
        (int, MouseState) At(int n, MouseButtons buttons) => CardScreen.OptionPoint(n) is var (x, y) ? (0, new MouseState(x, y, buttons)) : (0, off);
        var host = new ScriptHost(() => (0, off), () => (Keys.Enter, off),
            () =>
            {
                if (ui?.CommandTargets is null)
                {
                    return null;
                }
                seen = [];
                while (CardScreen.OptionPoint(seen.Count) is { } point)
                {
                    seen.Add(point);
                }
                return At(0, MouseButtons.None);
            },
            () => At(0, MouseButtons.Left), () => At(0, MouseButtons.None));
        ui = new GameUi(host, new GameAssets(files));
        foreach (var texts in set.Texts)
        {
            ui.Assets.AddMessages(texts);
        }
        var world = WorldData.Load(files);
        var state = NewGame.Quickstart(world, 1, () => 1);
        state.Data = world;
        CardContext? context = null;
        var screen = new CardScreen(ui, () => context!, new PartyPanel(ui.Assets));
        context = new CardContext(state, world, screen);
        screen.Show("$Test00", PictureNames.Of(34));
        screen.Choose(0, Enumerable.Repeat(OptionState.Enabled, choices.Length).ToList());
        return seen!;
    }
}
