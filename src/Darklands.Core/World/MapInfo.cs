using System.Collections.Frozen;

namespace Darklands.Core.World;

/// <summary>
/// A mod's second map, as far as the rules must know it (docs/MODS.md "A map of your own"). It hangs on the data a game reads
/// (<see cref="IGameData.Map"/>): a game whose data has one is played on that map, a game whose data has none is played in the game's own
/// lands ("home"). There is no second mark of it anywhere that could say something else.
/// </summary>
/// <param name="FullName">The map's name for good, "my-mod:northland": the mod's id and the map's own.</param>
/// <param name="Name">What the player reads, in the mod's own language.</param>
/// <param name="CityCount">How many of the 92 city numbers are cities here. They come first; the others are closed (<see cref="ClosedPlace"/>).</param>
/// <param name="Columns">How many squares the map is wide.</param>
/// <param name="Rows">How many rows its author drew. A low map has rows of sea below them (Content's <c>MapTerrain</c>).</param>
// Not in the original: the 1.3 mods' second map.
public sealed record MapInfo(string FullName, string Name, int CityCount, int Columns, int Rows)
{
    /// <summary>
    /// What its author calls each of its 414 numbers, for the saved games: a number may be another place's in the next version of the mod, the
    /// name for good is the same (<see cref="MapPlaceName"/>).
    /// </summary>
    public IReadOnlyList<MapPlaceName> Places { get; init; } = [];

    /// <summary>The game's own quests its author does not want there (<c>gameQuests</c> in mod.json): none of them begins on this map.</summary>
    public GameQuests SwitchedOff { get; init; }

    /// <summary>
    /// The places here that the story of a played mod names, by their ids: where a card is shown on coming, where a quest leads, where a line
    /// on a menu or an event waits. The game's dragon and an alchemist's accident destroy none of these villages
    /// (<see cref="Rules.MapQuests.PlacesOfTheStories"/>).
    /// </summary>
    public IReadOnlySet<string> NamedInStories { get; init; } = FrozenSet<string>.Empty;

    /// <summary>
    /// Whether the game's main story, the witches' sabbat and what follows it, can be played there: the map has a place for the sabbat, for the
    /// Templars' fortress and for the last castle, and its author has not switched the story off.
    /// </summary>
    public bool HasMainStory => TellsTheMainStory(SwitchedOff, Places.Select(p => p.Kind));

    /// <summary>
    /// Whether the map's author has put devil's stones there. The Templars' fortress and the last castle move from one to another, and what they
    /// leave is a stone too; without a stone of the author's, neither comes back.
    /// </summary>
    public bool HasStones => Places.Any(p => p.Kind == "devils-stone");

    /// <summary>The kinds of place the main story cannot do without, by the author's words.</summary>
    public static IReadOnlyList<string> StoryKinds { get; } = ["sabbat-site", "templar-fortress", "last-castle"];

    /// <summary>The same for a map that is not finished yet, by the kinds of its places.</summary>
    public static bool TellsTheMainStory(GameQuests switchedOff, IEnumerable<string> kinds) =>
        !switchedOff.HasFlag(GameQuests.Sabbat) && StoryKinds.All(kinds.ToHashSet(StringComparer.Ordinal).Contains);

    /// <summary>The name for good of place <paramref name="number"/>, or null: a closed number or none.</summary>
    public string? IdOf(int number) => number >= 0 && number < Places.Count && Places[number].Id.Length > 0 ? Places[number].Id : null;

    /// <summary>The number of the place with that name, or null: the map has none (any more).</summary>
    public int? NumberOf(string? id)
    {
        for (var i = 0; id is { Length: > 0 } && i < Places.Count; i++)
        {
            if (Places[i].Id == id)
            {
                return i;
            }
        }
        return null;
    }

    /// <summary>The key a translation names the map by: <c>mod:my-mod/map-northland-name</c>.</summary>
    public string NameKey => KeyOf(FullName);

    /// <summary>The key of the name of the map with that full name.</summary>
    public static string KeyOf(string fullName) => KeyOf(fullName, "name");

    /// <summary>
    /// The key a translation names a place of the map by, or something of it (<paramref name="what"/>): <c>mod:my-mod/map-northland-harbour-name</c>,
    /// <c>...-harbour-description</c>, <c>...-harbour-market</c>. A place without an id goes by its kind and square, <c>...-cave-120-44-name</c>.
    /// Null for a closed number.
    /// </summary>
    public string? PlaceKey(int number, string what = PlaceNameWord) => IdOf(number) is { } id ? PlaceKey(FullName, id, what) : null;

    /// <summary>The same for a place of the map <paramref name="fullName"/> by its name for good.</summary>
    public static string PlaceKey(string fullName, string id, string what)
    {
        ArgumentNullException.ThrowIfNull(id);
        return KeyOf(fullName, $"{id.Replace('@', '-').Replace(',', '-')}-{what}");
    }

    /// <summary>The last word of a place's key: its name, and a city's description on its first card.</summary>
    public const string PlaceNameWord = "name", DescriptionWord = "description";

    private static string KeyOf(string fullName, string what)
    {
        ArgumentNullException.ThrowIfNull(fullName);
        var colon = fullName.IndexOf(':', StringComparison.Ordinal);
        return $"mod:{fullName[..colon]}/map-{fullName[(colon + 1)..]}-{what}";
    }
}

/// <summary>The game's own quests as the author of a map can switch them, one by one.</summary>
// Not in the original: the 1.3 mods' second map.
[Flags]
public enum GameQuests
{
    None = 0,

    /// <summary>The main story: the witches' sabbat and what follows it.</summary>
    Sabbat = 1,

    /// <summary>The robber knights the towns want to be rid of.</summary>
    RobberKnights = 2,
    Dragons = 4,

    /// <summary>The Wild Hunt that a witch's curse or a sabbat brings upon the party.</summary>
    WildHunt = 8,

    /// <summary>What merchants, banks, lords and clergymen send the party to fetch.</summary>
    Errands = 16,

    /// <summary>The trouble in the mines.</summary>
    Mines = 32,
}

/// <summary>What the author of a map calls a city or a place of it.</summary>
/// <param name="Id">Its <c>id</c>; a place without one goes by its kind and square, <c>mine@61,80</c>. Empty for a closed number.</param>
/// <param name="Kind">What it is, by the author's word: <c>city</c>, <c>mine</c>. Empty for a closed number.</param>
// Not in the original: the 1.3 mods' second map.
public readonly record struct MapPlaceName(string Id, string Kind)
{
    /// <summary>Its name as its author wrote it, for one who has heard of it and never been there; null for a closed number.</summary>
    public string? Name { get; init; }
}

/// <summary>
/// A number a mod's map has no place for. The game always counts 92 cities and 414 places; a smaller map closes what is left over, so that
/// no search of the game, no walk and no drawing of the map ever comes upon it (docs/PLACES.md has the list of the searches).
/// </summary>
// Not in the original: the 1.3 mods' second map.
public static class ClosedPlace
{
    /// <summary>An icon no kind of place has: the searches ask for a kind by its icon, and a city is icon 0.</summary>
    public const int Icon = 99;

    /// <summary>
    /// A column far off every map. The search for the nearest city asks for no icon, only for less than 9999 squares
    /// (<see cref="Rules.LocationRules.NearestCity"/>): from here it is always more.
    /// </summary>
    public const int X = 30000;

    /// <summary>The largest map, across and down: with it, every place of a map is less than 9999 squares from every other, and a closed one is more.</summary>
    public const int LargestMap = 2000;
}
