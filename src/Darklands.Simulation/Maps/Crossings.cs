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
    public static IReadOnlyList<Crossing> At(GameState s, GameData data, Action<string, Exception>? failed = null)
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
        foreach (var (line, (there, crossing)) in FreeLines(s.City).Zip(From(data.ModMaps, here)))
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
