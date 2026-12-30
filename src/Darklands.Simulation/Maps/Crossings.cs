using Darklands.Content;
using Darklands.Content.Maps;
using Darklands.Core;
using Darklands.Core.Lands;
using Darklands.Core.World;

namespace Darklands.Simulation.Maps;

/// <summary>
/// The passages between the game's own lands and the mods' maps (<c>crossings</c> in a map's file): which harbour offers which, and on
/// which line of its docks' card. Each is there both ways, at the docks by day.
/// </summary>
/// <remarks>
/// The card has four lines for ports, and a fifth with words of its own that the original never shows. A passage takes the first line free,
/// the fifth last; home's own ports keep theirs. Where two mods want one harbour, the mods' order decides.
/// </remarks>
// Not in the original: the 1.3 mods' second map.
public static class Crossings
{
    /// <summary>The city record's words of the four ports ships sail to; −1 is a free line.</summary>
    private static readonly int[] PortWords = [0x4A, 0x4C, 0x4E, 0x50];

    /// <summary>The fifth line. (The record's word for it is 0 or 1 in some of the game's cities, and names no port.)</summary>
    private const int FifthLine = 4;

    /// <summary>
    /// The passages from the city the party is in, by their lines; none without a map, none for a game whose rules know one world
    /// (<see cref="LandChange.AllowedWith"/>). A game begun without the mod has them too. No ship sails to a map that cannot be made:
    /// <paramref name="failed"/> hears its name and why.
    /// </summary>
    /// <param name="open">Whether ships sail to a map by the mods' <c>passages</c>; null: to all. It is not asked for a map the party has
    /// been to: a passage once used stays open. Nor for the way home, which is never closed. The line of a closed one is not there, and the
    /// next passage takes it.</param>
    public static IReadOnlyList<Crossing> At(GameState s, GameData data, Action<string, Exception>? failed = null, Func<string, bool>? open = null)
    {
        ArgumentNullException.ThrowIfNull(s);
        ArgumentNullException.ThrowIfNull(data);
        var here = s.CurrentLocation;
        if (data.ModMaps.Count == 0 || here is < 0 or >= Location.CityCount || !LandChange.AllowedWith(s.Behaviour))
        {
            return [];
        }
        if (s.Data.Map is { } map)
        {
            var home = s.Lands.Home!;
            var back = new LandFiles(home.Data, () => home.Places);
            return [.. FreeLines(s.City).Zip(data.ModMaps.Where(m => m.FullName == map.FullName).SelectMany(m => m.Crossings).Where(c => c.City == here),
                (line, c) => new Crossing(line, back, c.HomeCity, home.Places[c.HomeCity].Name))];
        }
        var passages = new List<Crossing>();
        var sailedTo = data.ModMaps.Where(m => open is null || s.Lands.Of(m.FullName) is not null || open(m.FullName)).ToList();
        foreach (var (line, (there, crossing)) in FreeLines(s.City).Zip(From(sailedTo, here)))
        {
            try
            {
                passages.Add(new(line, MapStart.FilesOf(data.MapWorld(there.FullName)!), crossing.City, there.Cities[crossing.City].Name));
            }
            catch (Exception e) when (e is not OutOfMemoryException)
            {
                failed?.Invoke(there.FullName, e);
            }
        }
        return passages;
    }

    /// <summary>
    /// The voyage a mod's card orders (<c>sail</c>) to the land <paramref name="map"/> (null: home), whatever the docks offer. It comes to
    /// <paramref name="town"/>, else to where the crossing leads that starts in the city the party is in. Without one from there it comes, on a
    /// map, to the town of the map's first crossing, or if it has none to the one a new game begins in; at home, to the harbour the party left
    /// from (a game begun on a map counts as having left from the harbour of its first crossing: <see cref="MapStart.Put"/>). A damaged saved
    /// game may name no city there: then it is the harbour of the first crossing, or a city drawn as a new game draws the one it begins in.
    /// Null: there is no voyage to make (the party is there, the game's rules know one world, or no played mod has the map).
    /// </summary>
    public static StoryVoyage? Voyage(GameState s, GameData data, string? map, LandPlace? town)
    {
        ArgumentNullException.ThrowIfNull(s);
        ArgumentNullException.ThrowIfNull(data);
        var from = s.Data.Map?.FullName;
        if (map == from || !LandChange.AllowedWith(s.Behaviour))
        {
            return null;
        }
        // (on the road the game names the nearest place: the party is not in it)
        int? here = s.InCity && !ModStates.EncounterUnderWay(s) ? s.CurrentLocation : null;
        if (map is null)
        {
            var home = s.Lands.Home!;
            var ways = data.ModMaps.FirstOrDefault(m => m.FullName == from)?.Crossings ?? [];
            var port = town?.Number ?? ways.FirstOrDefault(c => c.City == here)?.HomeCity
                ?? (home.Place is >= 0 and < Location.CityCount ? home.Place : ways.FirstOrDefault()?.HomeCity ?? s.Random.Below(NewGame.StartingCities));
            var name = home.Places[port].Name;
            return new(name, new(Crossing.NoLine, new LandFiles(home.Data, () => home.Places), port, name));
        }
        if (data.ModMaps.FirstOrDefault(m => m.FullName == map) is not { } there)
        {
            return null;
        }
        var named = town is { } asked ? there.CityNumber(asked.Id) : -1;
        var toTown = there.Crossings.Where(c => named < 0 || c.City == named).DefaultIfEmpty(there.Crossings.FirstOrDefault()).OfType<ModMapCrossing>().ToList();
        var crossing = toTown.FirstOrDefault(c => c.HomeCity == here) ?? toTown.FirstOrDefault();
        var city = named >= 0 ? named : crossing?.City ?? there.NewGame?.City ?? 0;
        try
        {
            return new(there.Cities[city].Name, new(Crossing.NoLine, MapStart.FilesOf(data.MapWorld(map)!), city, there.Cities[city].Name)
            {
                HomeHarbour = from is not null ? null : crossing?.HomeCity ?? here ?? Core.Rules.LocationRules.NearestCity(s, s.MapPosition.X, s.MapPosition.Y),
            });
        }
        catch (Exception e) when (e is not OutOfMemoryException)
        {
            return new(there.Cities[city].Name, null, e);
        }
    }

    /// <summary>The passages that find no line at their harbour at home, with the mods' maps in the order they are played: no ship sails there from home.</summary>
    public static IReadOnlyList<(ModMap Map, ModMapCrossing Crossing)> WithoutALine(WorldData home, IReadOnlyList<ModMap> maps)
    {
        ArgumentNullException.ThrowIfNull(home);
        ArgumentNullException.ThrowIfNull(maps);
        return [.. maps.SelectMany(m => m.Crossings).Select(c => c.HomeCity).Distinct()
            .SelectMany(city => From(maps, city).Skip(FreeLines(CityFile.Read(home, city, null)!).Count()))];
    }

    // the passages that start in a city at home, in the mods' order
    private static IEnumerable<(ModMap Map, ModMapCrossing Crossing)> From(IEnumerable<ModMap> maps, int homeCity) =>
        maps.SelectMany(m => m.Crossings.Where(c => c.HomeCity == homeCity).Select(c => (m, c)));

    private static IEnumerable<int> FreeLines(CityRecord city) => Enumerable.Range(0, PortWords.Length).Where(k => city.Word(PortWords[k]) == -1).Append(FifthLine);
}
