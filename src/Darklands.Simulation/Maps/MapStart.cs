using Darklands.Content;
using Darklands.Content.Maps;
using Darklands.Core;
using Darklands.Core.Lands;
using Darklands.Simulation.Overland;

namespace Darklands.Simulation.Maps;

/// <summary>Where a new game begins on a mod's map: the map, and the number of the city, or any city of the map by chance (null).</summary>
public sealed record MapStartPlace(ModMap Map, int? City)
{
    /// <summary>
    /// The place a tester names: <c>my-mod:northland</c> or <c>my-mod:northland:harbour</c>, with <paramref name="maps"/> the played mods' maps.
    /// Without a city: the one the mod's <c>newGame</c> names, else any. Null when there is none, with the reason in <paramref name="problem"/>.
    /// </summary>
    public static MapStartPlace? Of(string named, IEnumerable<ModMap> maps, out string? problem)
    {
        ArgumentNullException.ThrowIfNull(named);
        ArgumentNullException.ThrowIfNull(maps);
        var parts = named.Split(':');
        var fullName = string.Join(':', parts.Take(2));
        var all = maps.ToList();
        problem = null;
        if (parts.Length is < 2 or > 3)
        {
            problem = $"\"{named}\" is no map; write <mod>:<map> or <mod>:<map>:<city>";
        }
        else if (all.FirstOrDefault(m => m.FullName == fullName) is not { } map)
        {
            problem = $"no played mod has the map \"{fullName}\"" + (all.Count > 0 ? $"; there is {string.Join(", ", all.Select(m => m.FullName))}" : "");
        }
        else if (parts.Length == 2)
        {
            return new(map, map.NewGame?.City);
        }
        else if (map.CityNumber(parts[2]) is >= 0 and var city)
        {
            return new(map, city);
        }
        else
        {
            problem = $"the map \"{fullName}\" has no city \"{parts[2]}\"";
        }
        return null;
    }
}

/// <summary>
/// Puts a new game onto a mod's map. The game is made as every new game is, with all the draws of the original, and put over to the map
/// before its first card: the party then gathers at an inn of one of the map's cities.
/// </summary>
/// <remarks>
/// The step itself is the one a ship makes (<see cref="LandChange"/>): the game's own lands wait as on the first day of the game.
/// Whoever begins a game asks <see cref="AllowedWith"/> first: a game with the Original rules never comes here.
/// </remarks>
// Not in the original: the 1.3 mods' second map.
public static class MapStart
{
    /// <summary>
    /// Whether a game with these rules may be on a mod's map (<see cref="LandChange.AllowedWith"/>). The rules of a game that is on a map
    /// cannot be changed: DarklandsGame.RulesOfThisGame refuses it, and so does the developer console's <c>rule</c>.
    /// </summary>
    public static bool AllowedWith(OriginalBehaviour rules) => LandChange.AllowedWith(rules);

    /// <summary>The files of the map <paramref name="world"/> (<see cref="GameData.MapWorld"/>), as a ship and a saved game ask for them.</summary>
    public static LandFiles FilesOf(WorldData world)
    {
        ArgumentNullException.ThrowIfNull(world);
        var squares = new Lazy<MapSquares>(() => MapSquares.OfMap(world));
        return new(world, world.CreateLocations)
        {
            // (the party stands on a place's own square when it has just left it, but never on the ground inside a city's walls)
            CanStand = (x, y) => squares.Value.KindOf(x, y) switch
            {
                SquareKind.Rim or SquareKind.Sea or SquareKind.GreatRiver => false,
                SquareKind.Place => world.CreateLocations().Any(p => p.X == x && p.Y == y),
                _ => true,
            },
        };
    }

    /// <summary>The files of every map of the played mods, by their full names; each is made when it is first asked for.</summary>
    public static IReadOnlyDictionary<string, Func<LandFiles>> FilesOf(GameData data)
    {
        ArgumentNullException.ThrowIfNull(data);
        return data.ModMaps.ToDictionary(m => m.FullName, m => (Func<LandFiles>)(() => FilesOf(data.MapWorld(m.FullName)!)), StringComparer.Ordinal);
    }

    /// <summary>What a tester is told who asks for a map with the Original rules.</summary>
    public const string NotWithTheseRules = "a game with the Original rules is never on a mod's map; choose the Fixed or the Restored rules";

    /// <summary>
    /// Puts <paramref name="state"/>, a new game, onto the map <paramref name="world"/> (<see cref="GameData.MapWorld"/>), into the city of number
    /// <paramref name="city"/>, or into one drawn with the game's own generator. The game's own lands are put away as they are on the first
    /// day, the party standing in <paramref name="homeCity"/>, the harbour the map's ships sail to; without one, in the city the new game
    /// would have begun in.
    /// </summary>
    public static void Put(GameState state, WorldData world, int? city, int? homeCity = null)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(world);
        var map = world.Map ?? throw new ArgumentException("the game's own world is no mod's map", nameof(world));
        if (city is < 0 || city >= map.CityCount)
        {
            throw new ArgumentOutOfRangeException(nameof(city), city, $"{map.FullName} has {map.CityCount} cities");
        }
        LandChange.Sail(state, FilesOf(world), city ?? state.Random.Below(map.CityCount));
        var home = state.Lands.Home!;
        home.Place = homeCity ?? home.Place;
        home.Square = home.Places[home.Place].Position;
    }
}
