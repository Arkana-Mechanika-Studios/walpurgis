using Darklands.Core.World;
using Darklands.Simulation.Mods;

namespace Darklands.Workshop.Maps;

/// <summary>
/// The squares of a map a brush goes round, each with what it keeps: a town's ground, by which the party comes in; and every square the
/// check of the map would refuse, or warn of, with the land that is painted (<see cref="Against"/>).
/// </summary>
// Not in the original: the Workshop's page of maps.
internal sealed class LandKeep
{
    // a town's ground; what must stay out of deep water; the spots of the mod's stories; and those of its quests, which must be free land
    private readonly Dictionary<(int Column, int Row), string> _ground = [], _dry = [], _story = [], _free = [];
    private readonly HashSet<(int Column, int Row)> _gates = [], _towns = [];
    private readonly Dictionary<(int Column, int Row), string> _standing = [];

    /// <summary>What <paramref name="map"/> keeps, with the events and quests of the mod whose spots lie on it.</summary>
    public LandKeep(OwnMap map, ModFolder story)
    {
        if (map.Draft.Land is { } land)
        {
            var stand = new MapStand(map, land, OwnSpot.Town);
            foreach (var town in map.Spots.Where(s => s.IsTown))
            {
                foreach (var square in stand.GroundOf(town))
                {
                    _ground.TryAdd(square, $"the ground of {town.Name}");
                }
            }
        }
        // (the first said of a square is the one that counts: what stands there, before what else is there)
        foreach (var spot in map.Spots)
        {
            if (spot.At is { } at)
            {
                _dry.TryAdd(at, spot.Name);
                _standing.TryAdd(at, spot.Name);
                if (spot.IsTown)
                {
                    _towns.Add(at);
                }
            }
        }
        foreach (var town in map.Spots.Where(s => s.IsTown))
        {
            if (town.Exit is var (column, row))
            {
                _dry.TryAdd((column, row + 1), $"the gate of {town.Name}");
                _gates.Add((column, row + 1));
            }
        }
        foreach (var (words, at, quest) in StorySpots(map, story))
        {
            _dry.TryAdd(at, words);
            _story.TryAdd(at, words);
            if (quest)
            {
                _free.TryAdd(at, words);
            }
        }
    }

    /// <summary>The squares of a map that the mod's events and quests name, each in words, and whether it is a quest's.</summary>
    public static IEnumerable<(string Words, (int Column, int Row) At, bool IsQuest)> StorySpots(OwnMap map, ModFolder story)
    {
        var name = $"{story.Info.Id}:{map.Id}";
        foreach (var entry in story.MapEvents)
        {
            if (entry.At is MapSpot.Square { Map: { } on } spot && on == name)
            {
                yield return ($"the spot of the event \"{entry.Id}\"", (spot.Column, spot.Row), false);
            }
        }
        foreach (var quest in story.Quests)
        {
            if (quest.Destination is { Square: { } spot } to && to.SquareMap == name)
            {
                yield return ($"the spot of the quest \"{quest.Id}\"", spot, true);
            }
        }
    }

    /// <summary>
    /// What keeps the letter <paramref name="wanted"/> from a square that has <paramref name="here"/> now, in words, or null: it can be
    /// painted. The check refuses a town, place or event in deep water, warns of a place on a ford or bridge, and wants free land under a
    /// quest's spot: no river, crossing or town ground either.
    /// </summary>
    public string? Against((int Column, int Row) at, char wanted, char here) => wanted switch
    {
        LandBrush.Ground => Gate(at) ?? (IsTown(at) ? null : Standing(at)) ?? _story.GetValueOrDefault(at),
        _ when _ground.GetValueOrDefault(at) is { } ground => ground,
        LandBrush.Sea or LandBrush.GreatRiver => _dry.GetValueOrDefault(at),
        LandBrush.Ford or LandBrush.Bridge => Standing(at) ?? Free(at, here),
        LandBrush.SmallRiver => Free(at, here),
        _ => null,
    };

    // a quest's spot; one that stands in water already is not made worse
    private string? Free((int Column, int Row) at, char here) =>
        here is LandBrush.SmallRiver or LandBrush.Ford or LandBrush.Bridge or LandBrush.GreatRiver ? null : _free.GetValueOrDefault(at);

    /// <summary>Whether a town's own square is here.</summary>
    public bool IsTown((int Column, int Row) at) => _towns.Contains(at);

    /// <summary>The town or place whose own square this is, by its name, or null.</summary>
    public string? Standing((int Column, int Row) at) => _standing.GetValueOrDefault(at);

    /// <summary>The town whose gate lets the party out on this square, in words, or null.</summary>
    public string? Gate((int Column, int Row) at) => _gates.Contains(at) ? _dry[at] : null;
}
