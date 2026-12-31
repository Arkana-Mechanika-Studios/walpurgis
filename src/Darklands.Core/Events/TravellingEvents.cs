namespace Darklands.Core.Events;

/// <summary>
/// Which events go with the party when it sails to another land, and which stay with the land it leaves (docs/PLACES.md "Two lands").
/// The place an event names is no guide: a brew carries the city it was begun in and yet belongs to the alchemist. So it goes by kind, as
/// the cards and rules that read each kind ask for it. A test holds the table against every place in the code that makes an event.
/// </summary>
// Not in the original: the 1.3 mods' second map.
public static class TravellingEvents
{
    /// <summary>The Wild Hunt's quest tag: its quest and its facts hunt the party on every road, in whatever land.</summary>
    public const int WildHuntTag = 7;

    /// <summary>
    /// The party's own: a brew, a hireling's term, a member who has left, raised attributes and skills, potions and protections, the travel
    /// blessing, spared from ambush (0x4F), the caravan just met (0x57), a saint's hour (0x5D), the camp's three, the copy-protection note
    /// (0x63).
    /// </summary>
    private static readonly HashSet<int> OfTheParty =
    [
        EventKinds.Brew, EventKinds.MemberTerm, EventKinds.MemberLeft, EventKinds.AttributeBoost, EventKinds.SkillBoost, EventKinds.PotionBonus,
        EventKinds.TravelBlessing, 0x4F, 0x57, 0x5D, EventKinds.CampDiscovered, EventKinds.SafeCamping, EventKinds.CampRisk, 0x63,
    ];

    /// <summary>
    /// The land's: what a city, a village or a site remembers of the party (0x07 to 0x46: gates, watch, offers, teachers, squares,
    /// monasteries), the people the party left there (0x4C, 0x4D), its quests, their facts and rewards (0x08, 0x1C, 0x24; but see
    /// <see cref="WildHuntTag"/>), and what failed at one spot (0x4E, 0x50 to 0x56, 0x58 to 0x65).
    /// </summary>
    private static readonly HashSet<int> OfALand =
    [
        0x01, 0x02, 0x07, EventKinds.Quest, 0x0A, 0x0B, 0x0C, 0x0D, 0x0E, 0x0F, 0x10, EventKinds.Hostile, EventKinds.Expensive, EventKinds.Unrest,
        0x14, 0x17, 0x1A, EventKinds.LocationFact, 0x1E, 0x1F, 0x21, 0x22, 0x23, EventKinds.ResolvedQuest, 0x26, 0x27, EventKinds.Teacher, 0x2A,
        0x2B, 0x2E, 0x2F, 0x30, 0x31, 0x32, 0x33, 0x34, 0x35, 0x36, 0x37, 0x38, 0x39, 0x3A, EventKinds.FollowUp, 0x3C, EventKinds.VillageEvil, 0x3E,
        0x3F, 0x40, 0x41, 0x44, 0x45, 0x46, EventKinds.JoinedAtInn, EventKinds.MemberAway, 0x4E, 0x50, EventKinds.AlchemyMishap,
        EventKinds.RoustedSleepingRough, 0x53, 0x54, 0x55, 0x56, 0x58, 0x5A, 0x5B, 0x5C, 0x5E, 0x62, 0x64, 0x65,
    ];

    /// <summary>Whether the event goes with the party. One of a kind the table does not know stays with the land (<see cref="IsKnown"/>).</summary>
    public static bool Travels(TimedEvent e)
    {
        ArgumentNullException.ThrowIfNull(e);
        return OfTheParty.Contains(e.Kind)
            || (e.Tag == WildHuntTag && e.Kind is (EventKinds.Quest or EventKinds.LocationFact or EventKinds.ResolvedQuest));
    }

    /// <summary>Whether the table says anything of the kind.</summary>
    public static bool IsKnown(int kind) => OfTheParty.Contains(kind) || OfALand.Contains(kind);

    /// <summary>Whether the event's <see cref="TimedEvent.Type"/> is a number of the roster: a member taken in at an inn, a friend in prison or lost.</summary>
    public static bool NamesACharacter(TimedEvent e)
    {
        ArgumentNullException.ThrowIfNull(e);
        return e.Kind is EventKinds.JoinedAtInn or EventKinds.MemberAway;
    }
}
