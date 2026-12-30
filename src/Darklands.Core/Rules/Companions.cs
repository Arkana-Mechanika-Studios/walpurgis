using Darklands.Core.Characters;
using Darklands.Core.Events;

namespace Darklands.Core.Rules;

/// <summary>
/// Somebody who joins the party for a time (docs/MODS.md "Companions"): who it is, and the abilities that differ from those of the
/// game's own hired members.
/// </summary>
/// <param name="Name">The full name, as the character sheet shows it (<see cref="Companions.MaxName"/> letters).</param>
/// <param name="ShortName">The short name of the party's list and the cards (<see cref="Companions.MaxShortName"/> letters).</param>
public sealed record Companion(string Name, string ShortName)
{
    public bool IsFemale { get; init; }

    /// <summary>The figure he or she is drawn with, one of <see cref="Companions.Figures"/>.</summary>
    public string Figure { get; init; } = Companions.Man;

    /// <summary>The age in years; 25, a hired member's, when nobody says.</summary>
    public int Age { get; init; } = Companions.DefaultAge;

    /// <summary>The attributes that are not a hired member's, by their number (<see cref="Characters.Attribute"/>): the value and its maximum.</summary>
    public IReadOnlyDictionary<int, int> Attributes { get; init; } = new Dictionary<int, int>();

    /// <summary>The skills that are not a hired member's, by their number (<see cref="Skill"/>).</summary>
    public IReadOnlyDictionary<int, int> Skills { get; init; } = new Dictionary<int, int>();
}

/// <summary>
/// The people a mod's cards let join the party for a time. They are the game's own hired members: the village headman, the merchants' man and the
/// rival knight join by the same rule (<see cref="PartyRules.AddMember"/>), and leave by the same card (241) when their time is up.
/// </summary>
/// <remarks>
/// Not in the original: the 1.3 mods' companions. The .SAV holds one as it holds any hired member: the character, and the event that ends the time.
/// What tells a mod's companion from another's is the event's value, the "mark": the game writes 7 (the merchants' and the knight) and 9 (the
/// headman), by which the guild recalls its own men, and a mod's companions take marks from <see cref="FirstMark"/> up, each its own. Which
/// companion has which mark is remembered beside the game (<see cref="ModState.Companions"/>). The goodbye keeps the mark in a word the game leaves at 0.
/// </remarks>
public static class Companions
{
    /// <summary>The first mark of a mod's companion.</summary>
    public const int FirstMark = 100;

    /// <summary>The most letters of a name and of a short name: what the member's record holds.</summary>
    public const int MaxName = 24, MaxShortName = 10;

    /// <summary>The figures of the game a member of the party can have: a man, a woman, a scholar and a cleric.</summary>
    public const string Man = "F01", Woman = "F60", Scholar = "A00", Cleric = "C00";

    /// <summary>All of them, in the order the inn shows them.</summary>
    public static readonly IReadOnlyList<string> Figures = [Man, Woman, Scholar, Cleric];

    /// <summary>The age of the game's own hired members, and the youngest and the oldest a mod may give.</summary>
    public const int DefaultAge = 25, LeastAge = 15, MostAge = 90;

    /// <summary>
    /// Lets <paramref name="who"/> join the first free place of the party for <paramref name="hours"/> hours (null: until sent away, which the
    /// game counts to the end of 1499). Returns the slot, or −1 when nobody can join: the party is full, or the game cannot
    /// remember one event more.
    /// </summary>
    /// <remarks>It draws the numbers the game draws for a hired member, the shield's letter first, and no other.</remarks>
    public static int Join(GameState s, Companion who, int? hours, int mark)
    {
        ArgumentNullException.ThrowIfNull(s);
        ArgumentNullException.ThrowIfNull(who);
        var free = Enumerable.Range(0, Party.MaxMembers).FirstOrDefault(i => !s.Party.Slot(i).OccupiesSlot, -1);
        // (the original's rule would let a member in whose time never ends)
        if (free < 0 || s.Events.InUse == EventLog.Capacity)
        {
            return -1;
        }
        // the end of the time, or the goodbye, of somebody who had the place before and was left behind: it would send the new one away
        FreeEvents(s, e => e.Type == free && e.Kind is EventKinds.MemberTerm or EventKinds.MemberLeft);
        var slot = PartyRules.AddMember(s, who.Name, who.ShortName, who.Figure, hours ?? EventLog.UntilEndOf1499, mark);
        if (slot < 0)
        {
            return -1;
        }
        var member = s.Party.Slots[slot];
        member.IsFemale = who.IsFemale;
        member.Age = who.Age;
        foreach (var (attribute, value) in who.Attributes)
        {
            member.Attributes[attribute] = member.AttributeMaximums[attribute] = value;
        }
        foreach (var (skill, value) in who.Skills)
        {
            member.Skills[skill] = value;
        }
        // the game's own hired member wears the colours of whoever had the place before, none at all in a place never taken: a companion
        // wears those a member taken in at the inn begins with
        member.ImagePalette = [.. Characters.Creation.PortraitColours.InnStartPalette];
        s.Roster.KeepStored(member, member.Copy());
        return slot;
    }

    /// <summary>The slot of the companion with a mark whose time is not up, or −1.</summary>
    public static int SlotOf(GameState s, int mark)
    {
        ArgumentNullException.ThrowIfNull(s);
        return s.Events[TermOf(s, mark)] is { Type: var slot } && s.Party.OccupiedSlot(slot) is not null ? slot : -1;
    }

    /// <summary>
    /// Whether the companion with a mark is alive and with the party: not dead, not left behind on a battlefield, not gone, and the time not up.
    /// </summary>
    public static bool IsWithTheParty(GameState s, int mark) =>
        SlotOf(s, mark) is var slot and >= 0 && IsHere(s, slot);

    // able, or lying there: not dead, and not left behind
    private static bool IsHere(GameState s, int slot) => s.Party.OccupiedSlot(slot)?.Status is CharacterStatus.Able or CharacterStatus.Unconscious;

    /// <summary>Gives the companion with a mark <paramref name="hours"/> hours from now, instead of what was left of the time.</summary>
    public static void Stay(GameState s, int mark, int? hours)
    {
        var term = TermOf(s, mark);
        if (s.Events[term] is { Type: var slot })
        {
            s.Events.Free(term);
            Begin(s, slot, hours, mark);
        }
    }

    /// <summary>
    /// Whether the companion with a mark is still in the party with the time up, to say goodbye when the party next goes to the map: he or she stays after
    /// all, for <paramref name="hours"/> hours. Somebody of another name in the place is not <paramref name="who"/>.
    /// </summary>
    public static bool StayAfterAll(GameState s, Companion who, int mark, int? hours)
    {
        ArgumentNullException.ThrowIfNull(who);
        var goodbye = GoodbyeOf(s, mark);
        var slot = SlotToSayGoodbye(s, mark);
        if (slot < 0 || s.Party.Slots[slot].Name != who.Name)
        {
            return false;
        }
        s.Events.Free(goodbye);
        Begin(s, slot, hours, mark);
        return true;
    }

    /// <summary>
    /// What the event of a hired member's goodbye (<see cref="EventKinds.MemberLeft"/>) keeps in its spare word of who it is: a companion's mark, and 0,
    /// as the game writes it, for one of the game's own.
    /// </summary>
    public static int MarkForGoodbye(TimedEvent term)
    {
        ArgumentNullException.ThrowIfNull(term);
        return term.Value >= FirstMark ? term.Value : 0;
    }

    /// <summary>Whether the companion with a mark is still to say goodbye.</summary>
    public static bool IsToSayGoodbye(GameState s, int mark)
    {
        ArgumentNullException.ThrowIfNull(s);
        return GoodbyeOf(s, mark) >= 0;
    }

    /// <summary>The slot of the companion with a mark whose time is up and who is still with the party, to say goodbye at the map, or −1.</summary>
    public static int SlotToSayGoodbye(GameState s, int mark)
    {
        ArgumentNullException.ThrowIfNull(s);
        return s.Events[GoodbyeOf(s, mark)] is { Type: var slot } && IsHere(s, slot) ? slot : -1;
    }

    /// <summary>
    /// Whether a mod's companion in a slot is still to say goodbye. The inn sends him or her away as one who is hired, though the time is up: retired, a companion would
    /// be on its list and could be taken back for good.
    /// </summary>
    public static bool IsLeaving(GameState s, int slot)
    {
        ArgumentNullException.ThrowIfNull(s);
        return s.Events.All().Any(e => e.Event.Kind == EventKinds.MemberLeft && e.Event.Type == slot && e.Event.Extra >= FirstMark);
    }

    /// <summary>
    /// A companion who leaves a place of the party by any other way than the goodbye (dead, left behind in a city, sent off at an inn) takes the end of the time along, so
    /// that it does not send away whoever has the place next. The events of the game's own hired members are left as the game leaves them.
    /// </summary>
    public static void LeavesPlace(GameState s, int slot)
    {
        ArgumentNullException.ThrowIfNull(s);
        FreeEvents(s, e => e.Type == slot && ((e.Kind == EventKinds.MemberTerm && e.Value >= FirstMark) || (e.Kind == EventKinds.MemberLeft && e.Extra >= FirstMark)));
    }

    private static void FreeEvents(GameState s, Func<TimedEvent, bool> which)
    {
        var gone = s.Events.All().Where(e => which(e.Event)).Select(e => e.Slot).ToList();
        foreach (var slot in gone)
        {
            s.Events.Free(slot);
        }
        if (gone.Count > 0)
        {
            s.HirelingCount = s.Events.Count(EventKinds.MemberTerm);
        }
    }

    private static void Begin(GameState s, int slot, int? hours, int mark)
    {
        s.Events.Create(-2, s.CurrentLocation, 0, EventKinds.MemberTerm, slot, mark, (int)ExpiryHandler.MemberTermEnds, hours ?? EventLog.UntilEndOf1499,
            (int)EventFlags.CallExpiryHandler, 0);
        s.HirelingCount = s.Events.Count(EventKinds.MemberTerm);
    }

    // the event that ends the time of the companion with a mark, or −1 (EventLog.All: the log's own searches move its "last found")
    private static int TermOf(GameState s, int mark) =>
        s.Events.All().Where(e => e.Event.Kind == EventKinds.MemberTerm && e.Event.Value == mark).Select(e => e.Slot).FirstOrDefault(-1);

    // the event that sends the companion with a mark off at the map, or −1
    private static int GoodbyeOf(GameState s, int mark) =>
        s.Events.All().Where(e => e.Event.Kind == EventKinds.MemberLeft && e.Event.Extra == mark && mark >= FirstMark).Select(e => e.Slot).FirstOrDefault(-1);

    /// <summary>
    /// A mark nobody has: neither somebody in the party nor a companion a mod remembers, <paramref name="remembered"/>. A mod that is not
    /// played now counts too, so that it never takes another's companion for its own when it comes back.
    /// </summary>
    public static int NewMark(GameState s, IEnumerable<int> remembered)
    {
        ArgumentNullException.ThrowIfNull(s);
        var taken = s.Events.All().Where(e => e.Event.Kind == EventKinds.MemberTerm).Select(e => e.Event.Value)
            .Concat(s.Events.All().Where(e => e.Event.Kind == EventKinds.MemberLeft).Select(e => e.Event.Extra)).Concat(remembered).ToHashSet();
        return Enumerable.Range(FirstMark, taken.Count + 1).First(mark => !taken.Contains(mark));
    }
}
