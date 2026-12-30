using Darklands.Cards;
using Darklands.Content;
using Darklands.Core;
using Darklands.Core.Lands;
using Darklands.Core.World;
using Darklands.Simulation.Mods;

namespace Darklands.Simulation.Maps;

/// <summary>A card shown on coming to a place of a map, in place of the place's own (docs/MODS.md "Arrivals").</summary>
/// <param name="Mod">The mod's id.</param>
/// <param name="At">The city or place, on a mod's map.</param>
/// <param name="Card">The mod's own new card.</param>
/// <param name="If">When it is shown; null: always.</param>
public sealed record ArrivalEntry(string Mod, LandPlace At, int Card, CardCondition? If);

/// <summary>When ships sail from the game's own lands to a map (docs/MODS.md "Passages").</summary>
/// <param name="Mod">The mod's id.</param>
/// <param name="To">The map's full name.</param>
/// <param name="If">While it holds, they sail.</param>
public sealed record PassageEntry(string Mod, string To, CardCondition If);

/// <summary>
/// The played mods' <c>arrivals</c>: which card the party sees on coming to a place of a map, from the travel map or by ship. The first entry
/// that holds decides. The game's own story is stronger: a burnt village shows what the game shows there. An arrival is stronger than a city
/// state's. Nothing is saved, and nothing drawn.
/// </summary>
// Not in the original: the 1.3 mods' second map.
public sealed class ModArrivals(IReadOnlyList<ArrivalEntry> entries, CardContext context)
{
    // the places of the land the party is in as a game begins with them, to see which the game's story has changed since
    private (IGameData Land, List<Location> Places)? _began;

    /// <summary>The card shown on coming to that place of the land the party is in, or null: the place's own.</summary>
    public int? At(int place)
    {
        var s = context.State;
        // (at home no place has an entry)
        if (s.Data.Map is null || place < 0 || place >= s.Locations.Count)
        {
            return null;
        }
        var here = entries.Where(e => e.At.IsHere(s) && e.At.NumberIn(s.Data) == place).ToList();
        if (here.Count == 0 || StoryHolds(s, place))
        {
            return null;
        }
        return here.FirstOrDefault(e => e.If is null || e.If.Holds(context))?.Card;
    }

    private bool StoryHolds(GameState s, int place)
    {
        if (_began?.Land != s.Data)
        {
            _began = (s.Data, ((WorldData)s.Data).CreateLocations());
        }
        return CityStates.StoryHolds(s.Locations[place], p => _began.Value.Places[p.Index].ArrivalCard == p.ArrivalCard);
    }

    /// <summary>
    /// Whether ships sail from the game's own lands to <paramref name="map"/>: a map no entry speaks of is open, else one entry that holds is
    /// enough. (A map the party has been to is open whatever they say: <see cref="Crossings.At"/>.)
    /// </summary>
    public static bool IsOpen(IReadOnlyList<PassageEntry> passages, CardContext context, string map)
    {
        ArgumentNullException.ThrowIfNull(passages);
        var there = passages.Where(p => p.To == map).ToList();
        return there.Count == 0 || there.Any(p => p.If.Holds(context));
    }
}
