using System.Globalization;

namespace Darklands.Simulation.Mods;

/// <summary>
/// The text keys of a mod's cards (docs/modding/SPEC-DRAFT.md §7.2): every page with text and every option line gets one, derived
/// from the mod's id, the card's number and the page's id, so a translation follows the pages when they are moved about. A
/// translation's Fluent file writes them as ids: <c>mod:wayside-shrine/card-366-shrine</c> is
/// <c>mod-wayside-shrine-card-366-shrine</c>, its second option <c>mod-wayside-shrine-card-366-shrine-option-2</c>.
/// </summary>
/// <remarks>Not in the original: the 1.3 mods' own texts. The text written in mod.json stays the source; a key only names it.</remarks>
public static class ModTextKeys
{
    /// <summary>What every mod text key starts with.</summary>
    public const string Prefix = "mod:";

    /// <summary>The key of a page's text.</summary>
    public static string Page(string mod, int card, string page) =>
        string.Create(CultureInfo.InvariantCulture, $"{Prefix}{mod}/card-{card}-{page}");

    /// <summary>The key of a page's option line <paramref name="option"/> (from 1).</summary>
    public static string Option(string mod, int card, string page, int option) =>
        string.Create(CultureInfo.InvariantCulture, $"{Page(mod, card, page)}-option-{option}");

    /// <summary>The key of a quest's title (release 1.3 V6): <c>mod:wayside-shrine/quest-pilgrimage-title</c>.</summary>
    public static string QuestTitle(string mod, string quest) =>
        string.Create(CultureInfo.InvariantCulture, $"{Prefix}{mod}/quest-{quest}-title");

    /// <summary>The key of the name a mod gives a quest's giver: <c>mod:wayside-shrine/quest-pilgrimage-giver</c>.</summary>
    public static string QuestGiver(string mod, string quest) =>
        string.Create(CultureInfo.InvariantCulture, $"{Prefix}{mod}/quest-{quest}-giver");

    /// <summary>The key of a quest's journal entry: <c>mod:wayside-shrine/quest-pilgrimage-journal-asked</c>.</summary>
    public static string QuestEntry(string mod, string quest, string entry) =>
        string.Create(CultureInfo.InvariantCulture, $"{Prefix}{mod}/quest-{quest}-journal-{entry}");

    /// <summary>The key of a new place's name (<see cref="Core.World.NewPlace.NameKey"/>): <c>mod:old-mill/place-mill-name</c>.</summary>
    public static string PlaceName(Core.World.NewPlace place) => place.NameKey;

    /// <summary>The key of a map's name (<see cref="Content.Maps.ModMap.NameKey"/>): <c>mod:my-mod/map-northland-name</c>.</summary>
    public static string MapName(Content.Maps.ModMap map) => map.NameKey;

    /// <summary>
    /// The key of the card that asks at a border, by the square its map's file has it on: <c>mod:my-mod/map-northland-border-40-31</c>, on
    /// the other side <c>...-40-31-back</c>. Its two lines have the key with <c>-cross</c> and <c>-stay</c>.
    /// </summary>
    public static string Border(string mod, string map, int column, int row, bool back) =>
        string.Create(CultureInfo.InvariantCulture, $"{Prefix}{mod}/map-{map}-border-{column}-{row}{(back ? "-back" : "")}");

    /// <summary>The texts a mod's author wrote for the cards at its borders, each with its key, where it stands and the words.</summary>
    public static IEnumerable<(string Key, string Where, string Words)> OfBorders(IEnumerable<Maps.LandBorder> borders) =>
        from border in borders
        from way in border.Ways
        let side = way.From
        let spot = string.Create(CultureInfo.InvariantCulture, $"border at {side.Land ?? "home"} [{side.Column}, {side.Row}], ")
        from text in new[] { (Key: side.Key, Where: spot + "text", Words: side.Card.Text),
            (Key: side.Key + "-cross", Where: spot + "cross", Words: side.Card.Cross), (Key: side.Key + "-stay", Where: spot + "stay", Words: side.Card.Stay) }
        where text.Words is not null
        select (text.Key, text.Where, text.Words!);

    /// <summary>
    /// Every text of a map a translation may give: its cities' names, descriptions and the names of their buildings, and its places' names, each
    /// with its key, where it stands and the author's words. A city's full name is not among them: no text of the game shows it.
    /// </summary>
    public static IEnumerable<(string Key, string Where, string Words)> OfMap(Content.Maps.ModMap map)
    {
        var names = map.PlaceNames();
        string Key(int number, string what) => Core.World.MapInfo.PlaceKey(map.FullName, names[number].Id, what);
        for (var i = 0; i < map.Cities.Count; i++)
        {
            var city = map.Cities[i];
            var where = $"map \"{map.Id}\", city \"{city.Id}\", ";
            yield return (Key(i, Core.World.MapInfo.PlaceNameWord), where + "name", city.Name);
            if (city.Description.Length > 0)
            {
                yield return (Key(i, Core.World.MapInfo.DescriptionWord), where + "description", city.Description);
            }
            for (var n = 0; n < Content.Maps.CityNames.All.Count; n++)
            {
                if (Content.Maps.CityNames.All[n].Word is { } word && city.Names[n] is { } given)
                {
                    yield return (Key(i, word), where + word, given);
                }
            }
        }
        for (var i = 0; i < map.Places.Count; i++)
        {
            yield return (Key(Core.World.Location.CityCount + i, Core.World.MapInfo.PlaceNameWord), $"map \"{map.Id}\", place \"{map.Places[i].Name}\", name", map.Places[i].Name);
        }
    }

    /// <summary>
    /// The key of an attached line (release 1.3 V8): <c>mod:wayside-shrine/attach-cityGate-366</c>, the second line of the mod at the
    /// same way in to the same card <c>...-366-2</c>; its hint's is the key with <c>-hint</c>.
    /// </summary>
    public static string Attachment(string mod, string at, int card, int nth) =>
        string.Create(CultureInfo.InvariantCulture, $"{Prefix}{mod}/attach-{at}-{card}{(nth > 1 ? $"-{nth}" : "")}");

    /// <summary>
    /// The key of the words a city state gives a menu (docs/MODS.md "City states"), the <paramref name="nth"/> of the state's menus:
    /// <c>mod:wayside-shrine/city-besieged-citySquare-1</c>.
    /// </summary>
    public static string CityMenu(string mod, string state, string at, int nth) =>
        string.Create(CultureInfo.InvariantCulture, $"{Prefix}{mod}/city-{state}-{at}-{nth}");

    /// <summary>The key of the name a city state gives a city's other lord: <c>mod:wayside-shrine/city-besieged-lord</c>.</summary>
    public static string CityLord(string mod, string state) =>
        string.Create(CultureInfo.InvariantCulture, $"{Prefix}{mod}/city-{state}-lord");

    /// <summary>The mod a key belongs to (<c>wayside-shrine</c> of <c>mod:wayside-shrine/card-366-shrine</c>), or null for a game key.</summary>
    public static string? ModOf(string key) =>
        key.StartsWith(Prefix, StringComparison.Ordinal) && key.IndexOf('/', Prefix.Length) is var slash and > 0 ? key[Prefix.Length..slash] : null;

    /// <summary>
    /// Whether a key can be written in a Fluent file: letters, digits, <c>-</c> and <c>_</c> in the mod's id and the page's id (the
    /// characters a Fluent id may hold; a page id with a space or another sign cannot be translated). Upper-case letters are folded
    /// to lower case in the Fluent id, so two page ids that differ only by case share one.
    /// </summary>
    public static bool CanBeTranslated(string mod, string page) => Plain(mod) && Plain(page) && mod.Length > 0 && char.IsAsciiLetter(mod[0]);

    private static bool Plain(string word) => word.Length > 0 && word.All(ch => char.IsAsciiLetterOrDigit(ch) || ch is '-' or '_');
}
