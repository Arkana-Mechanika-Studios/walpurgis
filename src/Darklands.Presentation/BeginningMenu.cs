using Darklands.Cards;
using Darklands.Content;
using Darklands.Content.Maps;
using Darklands.Core;
using Darklands.Presentation.Graphics;
using Darklands.Simulation.Maps;
using Darklands.Simulation.Mods;

namespace Darklands.Presentation;

/// <summary>
/// "Where does the adventure begin?": asked once, after Quickstart and after the creation of the characters, when a mod being played has a
/// map on which its author lets new games begin (<c>newGame</c>, docs/MODS.md "A map of your own"). The game's own lands come first, then
/// each such map. It is a menu in the card window, with the new party beside it, so the keys, the mouse, the long lists and the
/// translations are those of every other menu of the game.
/// </summary>
// Not in the original: the 1.3 mods' second map. Without such a map nothing is asked, drawn or waited for.
public sealed class BeginningMenu(GameUi ui)
{
    /// <summary>The name its text is found by; no file of the game has it.</summary>
    private const string TextName = "$ModMaps";

    /// <summary>The picture behind it: the city street with which many of the game's own days begin.</summary>
    private const string Picture = "main-st";

    private const string Question = "id:rw.new-game.where";
    private const string Home = "id:rw.new-game.home";

    /// <summary>
    /// The maps a new game may begin on: those whose author allows it, and none at all with the Original rules, for that game is the one of
    /// 1992 (<see cref="MapStart.AllowedWith"/>).
    /// </summary>
    public static IReadOnlyList<ModMap> MapsToBeginOn(IEnumerable<ModMap> maps, OriginalBehaviour rules) =>
        MapStart.AllowedWith(rules) ? [.. maps.Where(m => m.NewGame is not null)] : [];

    /// <summary>
    /// Asks the player. <paramref name="state"/> is the game just made, still at home; it is only read, for the party's pictures.
    /// </summary>
    /// <returns>The place chosen on a map, or null: the game's own lands.</returns>
    public MapStartPlace? Ask(GameState state, WorldData home, IReadOnlyList<ModMap> maps)
    {
        ArgumentNullException.ThrowIfNull(maps);
        if (maps.Count == 0)
        {
            return null;
        }
        ui.Assets.AddMessages(new MessageFile(TextName,
            [new MessageBlock(ModFolder.DefaultX, ModFolder.DefaultY, ModFolder.DefaultWidth, TextPainter.Encode(English(Question)))]) { TextKeys = [[Question]] });
        CardContext? context = null;
        var screen = new CardScreen(ui, () => context!, new PartyPanel(ui));
        // each place is a line added to a menu that has none of its own, as the mods' lines are added to the game's menus
        context = new CardContext(state, home, screen)
        {
            AttachedLines =
            [
                new AttachedLine(TextPainter.Encode(English(Home)), Home, 0, OptionHint.Say("id:rw.new-game.home.hint")),
                .. maps.Select(m => new AttachedLine(TextPainter.Encode(NameOf(m, maps)), m.NameKey, 0, OptionHint.Say("id:rw.new-game.map.hint"))),
            ],
        };
        var lines = context.AttachedLines;
        screen.Show(TextName, Picture);
        var chosen = screen.Choose(0, [.. lines.Select(_ => OptionState.Enabled)], line => lines[line].Hint);
        return chosen == 0 ? null : new MapStartPlace(maps[chosen - 1], maps[chosen - 1].NewGame!.City);
    }

    // the program's own words, which a translation pack's take the place of when the menu is drawn (the lines' keys)
    private string English(string id) => ui.Assets.MessageText.Text(GameText.Of(id));

    // the map's name, with the mod's id when two mods give their maps the same one
    private static string NameOf(ModMap map, IReadOnlyList<ModMap> maps) =>
        maps.Count(m => m.Name == map.Name) > 1 ? $"{map.Name} ({map.FullName.Split(':')[0]})" : map.Name;
}
