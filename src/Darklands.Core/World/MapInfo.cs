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
    public static string KeyOf(string fullName)
    {
        ArgumentNullException.ThrowIfNull(fullName);
        var colon = fullName.IndexOf(':', StringComparison.Ordinal);
        return $"mod:{fullName[..colon]}/map-{fullName[(colon + 1)..]}-name";
    }
}

/// <summary>What the author of a map calls a city or a place of it.</summary>
/// <param name="Id">Its <c>id</c>; a place without one goes by its kind and square, <c>mine@61,80</c>. Empty for a closed number.</param>
/// <param name="Kind">What it is, by the author's word: <c>city</c>, <c>mine</c>. Empty for a closed number.</param>
// Not in the original: the 1.3 mods' second map.
public readonly record struct MapPlaceName(string Id, string Kind);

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
