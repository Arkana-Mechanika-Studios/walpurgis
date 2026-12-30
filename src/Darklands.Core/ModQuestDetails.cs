namespace Darklands.Core;

/// <summary>
/// What a started quest of a mod remembers of its details (docs/MODS.md "Quest details"): where it was given, the names drawn for its
/// giver, where it leads, the amounts promised, and whether they were paid. Drawn or noted once, when the quest starts.
/// </summary>
/// <remarks>
/// New code (no original). Everything is kept as numbers, never as words, so a translation names it all anew. A quest whose mod
/// declares no details has none of this (<see cref="ModQuest.Details"/> is null) and is saved exactly as before they existed.
/// </remarks>
public sealed class ModQuestDetails
{
    /// <summary>Where the quest was given: the place the party was in, or the city nearest to it on the road; −1 when that is not known.</summary>
    public int From { get; set; } = -1;

    /// <summary>
    /// The land the quest was given in: a mod's map by its full name, or null, the game's own. (Where it leads may be in another:
    /// <see cref="Destination"/>.)
    /// </summary>
    // Not in the original: the 1.3 mods' second map.
    public string? Map { get; set; }

    /// <summary>The party was on the road when the quest started: <see cref="From"/> is then only the nearest city.</summary>
    public bool OnRoad { get; set; }

    /// <summary>The giver drawn from the game's name lists, or null (a name the mod gives, or no giver).</summary>
    public ModQuestGiver? Giver { get; set; }

    /// <summary>Where the quest leads, or null (nowhere special).</summary>
    public ModQuestTarget? Destination { get; set; }

    /// <summary>The amounts promised, or null (no reward).</summary>
    public ModQuestReward? Reward { get; set; }

    /// <summary>The reward was paid: it is paid once.</summary>
    public bool Paid { get; set; }
}

/// <summary>A giver drawn from the game's name lists.</summary>
/// <param name="List">Which lists, by the word mod.json uses (<c>merchant</c>).</param>
/// <param name="Names">The entry of each list, first name first.</param>
public sealed record ModQuestGiver(string List, IReadOnlyList<int> Names);

/// <summary>
/// Where a quest leads: one of the game's places, or a spot on the travel map. Each kind has a key of its own in the companion file's
/// <c>destination</c> object, and a case where the destination is named and where "at the destination" is asked (<c>QuestDetails</c>
/// and <c>QuestWords</c> of Darklands.Simulation).
/// </summary>
public abstract record ModQuestTarget
{
    /// <summary>One of the places of the game's own lands, by its number.</summary>
    public sealed record Place(int Index) : ModQuestTarget;

    /// <summary>A city or place of a mod's map, by what its author calls it: the party may never have been there.</summary>
    // Not in the original: the 1.3 mods' second map.
    public sealed record OnAMap(string Map, string Id) : ModQuestTarget
    {
        /// <summary>The same as a mod's cards name a place.</summary>
        public Lands.LandPlace At => new(Map, Id, 0);
    }

    /// <summary>An empty spot on the travel map, by its square.</summary>
    public sealed record Square(int Column, int Row) : ModQuestTarget
    {
        /// <summary>The mod's map it is on, by its full name, or null: the game's own.</summary>
        // Not in the original: the 1.3 mods' second map.
        public string? Map { get; init; }
    }
}

/// <summary>
/// The amounts of a promised reward that a range left open, as drawn at the quest's start (0: none). The item and the fame are the
/// mod's own fixed words and are not kept here.
/// </summary>
public sealed record ModQuestReward(int Florins, int Reputation);
