using Darklands.Content;
using Darklands.Content.Maps;
using Darklands.Core;
using Darklands.Core.Events;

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
/// The game's own world is dropped here, for a game on a map cannot be saved yet. To sail between the two, it has to be put away instead.
/// Whoever begins a game asks <see cref="AllowedWith"/> first: a game with the Original rules never comes here.
/// </remarks>
// Not in the original: the 1.3 mods' second map.
public static class MapStart
{
    /// <summary>
    /// Whether a game with these rules may be on a mod's map: never with the Original rules, nor with a custom set made from them, nor as
    /// the testers' faithful game. Those are the game of 1992, and it knows one world. (The rules of a game that is on a map cannot be
    /// changed: DarklandsGame.RulesOfThisGame refuses it, and so does the developer console's <c>rule</c>.)
    /// </summary>
    public static bool AllowedWith(OriginalBehaviour rules)
    {
        ArgumentNullException.ThrowIfNull(rules);
        return rules.Preset is not (RulePreset.Original or RulePreset.Faithful);
    }

    /// <summary>What a tester is told who asks for a map with the Original rules.</summary>
    public const string NotWithTheseRules = "a game with the Original rules is never on a mod's map; choose the Fixed or the Restored rules";

    /// <summary>
    /// The kinds of events that belong to the party and not to a place: a brew, a hireling's term, a member who has left, raised attributes
    /// and skills, potions and saints' help, the camp's risk, the caravan just met, the copy-protection note. Everything else tells of a
    /// place of the world left, by a number that is another place on the map.
    /// </summary>
    private static readonly HashSet<int> OfTheParty =
    [
        EventKinds.Brew, EventKinds.MemberTerm, EventKinds.MemberLeft, EventKinds.AttributeBoost, EventKinds.SkillBoost, EventKinds.PotionBonus,
        EventKinds.TravelBlessing, SparedFromAmbush, CaravanMet, SaintsHour, EventKinds.CampDiscovered, EventKinds.SafeCamping, EventKinds.CampRisk,
        CopyProtectionPassed,
    ];

    // kinds without a name in EventKinds
    private const int SparedFromAmbush = 0x4F, CaravanMet = 0x57, SaintsHour = 0x5D, CopyProtectionPassed = 0x63;

    /// <summary>
    /// Puts <paramref name="state"/>, a new game, onto the map <paramref name="world"/> (<see cref="GameData.MapWorld"/>), into the city of number
    /// <paramref name="city"/>, or into one drawn with the game's own generator.
    /// </summary>
    public static void Put(GameState state, WorldData world, int? city)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(world);
        var map = world.Map ?? throw new ArgumentException("the game's own world is no mod's map", nameof(world));
        if (city is < 0 || city >= map.CityCount)
        {
            throw new ArgumentOutOfRangeException(nameof(city), city, $"{map.FullName} has {map.CityCount} cities");
        }
        state.Data = world;
        state.Locations.Clear();
        state.Locations.AddRange(world.CreateLocations());
        foreach (var (slot, _) in state.Events.All().Where(e => !OfTheParty.Contains(e.Event.Kind)).ToList())
        {
            state.Events.Put(slot, null);
        }
        state.CurrentLocation = city ?? state.Random.Below(map.CityCount);
    }
}
