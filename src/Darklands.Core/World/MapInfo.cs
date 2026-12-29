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
public sealed record MapInfo(string FullName, string Name, int CityCount, int Columns, int Rows);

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
