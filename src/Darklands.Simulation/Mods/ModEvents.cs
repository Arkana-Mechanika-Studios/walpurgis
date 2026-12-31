using Darklands.Cards;
using Darklands.Core;
using Darklands.Core.Time;
using Darklands.Core.World;

namespace Darklands.Simulation.Mods;

/// <summary>A day of the year an event may be on (docs/MODS.md "Events on a date"): a fixed day, a saint's feast, or so many days from Easter.</summary>
public abstract record EventDay
{
    /// <summary>Its day of the year in <paramref name="year"/>, counted as the game counts them (1: 1 January, 365: 31 December).</summary>
    public abstract int Of(int year, IGameData data);

    /// <summary>The same day every year: <c>{ "day": 24, "month": 6 }</c>, the month 1 to 12.</summary>
    public sealed record Fixed(int Day, int Month) : EventDay
    {
        /// <inheritdoc/>
        public override int Of(int year, IGameData data) => new GameDate(0, (short)Day, (short)(Month - 1), 0).DayOfYear;
    }

    /// <summary>A saint's feast, <c>{ "feast": "saint:22" }</c>, as the game's own table has it (with a mod's changes to it).</summary>
    public sealed record Feast(int Saint) : EventDay
    {
        /// <inheritdoc/>
        public override int Of(int year, IGameData data) => data.Saint(Saint).FeastDay;
    }

    /// <summary>So many days after Easter Sunday (before it when below 0), <c>{ "easter": -2 }</c>.</summary>
    public sealed record AroundEaster(int Days) : EventDay
    {
        /// <summary>The furthest from Easter an event may be: from Septuagesima (63 days before) to past Corpus Christi (60 after).</summary>
        public const int Most = 70;

        /// <inheritdoc/>
        public override int Of(int year, IGameData data) => EasterOf(year) + Days;

        /// <summary>
        /// Easter Sunday's day of the year in the calendar of the time (the Julian one). The game's year always has 365 days, so its
        /// weekdays drift from the real ones and the day is right by its date only.
        /// </summary>
        public static int EasterOf(int year)
        {
            var moon = (19 * (year % 19) + 15) % 30;
            var sunday = (2 * (year % 4) + 4 * (year % 7) - moon + 34) % 7;
            var (month, day) = Math.DivRem(moon + sunday + 114, 31);
            return new GameDate(0, (short)(day + 1), (short)(month - 1), 0).DayOfYear;
        }
    }
}

/// <summary>What makes an event fall due.</summary>
public abstract record EventTrigger
{
    /// <summary>
    /// The hour (<see cref="ModStates.HourNumber"/>) it last fell due up to the hour <paramref name="by"/>, or null: not once.
    /// </summary>
    public abstract int? LastDue(GameState state, ModState memory, string id, int by);

    /// <summary>A day at an hour, in one <paramref name="Year"/> or every year (null).</summary>
    public sealed record OnDay(EventDay Day, int? Year, int Hour) : EventTrigger
    {
        /// <inheritdoc/>
        public override int? LastDue(GameState state, ModState memory, string id, int by)
        {
            // the days are counted from 1, so the last day of a year is a whole multiple of 365
            var last = (by / GameDate.HoursPerDay - 1) / GameDate.DaysPerYear;
            foreach (var year in Year is { } once ? [once] : new[] { last, last - 1 })
            {
                var due = (year * GameDate.DaysPerYear + Day.Of(year, state.Data)) * GameDate.HoursPerDay + Hour;
                if (due <= by)
                {
                    return due;
                }
            }
            return null;
        }
    }

    /// <summary>So many hours after a quest of the mod was started.</summary>
    public sealed record AfterQuest(string Quest, int Hours) : EventTrigger
    {
        /// <inheritdoc/>
        public override int? LastDue(GameState state, ModState memory, string id, int by) =>
            memory.Quests.TryGetValue(Quest, out var quest) && quest.StartHour + Hours is var due && due <= by ? due : null;
    }

    /// <summary>A quest's deadline passed while the quest was still under way.</summary>
    public sealed record Deadline(string Quest) : EventTrigger
    {
        /// <inheritdoc/>
        public override int? LastDue(GameState state, ModState memory, string id, int by) =>
            memory.Quests.TryGetValue(Quest, out var quest) && quest.StatusAt(by) == QuestStatus.Expired ? quest.DeadlineHour : null;
    }

    /// <summary>Nothing by itself: a card asks for it with <c>later</c> (<see cref="CardAction.Later"/>).</summary>
    public sealed record WhenAsked : EventTrigger
    {
        /// <inheritdoc/>
        public override int? LastDue(GameState state, ModState memory, string id, int by) => null;
    }
}

/// <summary>Where the party must be for an event's card to start.</summary>
[Flags]
public enum EventGround
{
    /// <summary>Walking or resting on the travel map.</summary>
    Road = 1,

    /// <summary>At a menu of a city.</summary>
    City = 2,

    /// <summary>At a village's menu, or in a village or a town a mod adds.</summary>
    Village = 4,

    /// <summary>At the menu of a castle or a monastery in the country, or in any other place a mod adds.</summary>
    Elsewhere = 8,

    Anywhere = Road | City | Village | Elsewhere,
}

/// <summary>One entry of a mod's <c>events</c> (docs/MODS.md "Events on a date"): a mod card that starts by itself once its time has come.</summary>
/// <param name="Mod">The mod's id.</param>
/// <param name="Id">The event's own id: what a saved game remembers it by, and what <c>later</c> names.</param>
/// <param name="Card">The mod card it starts (one of the mod's own new cards).</param>
/// <param name="Where">Where the party must be.</param>
/// <param name="WithinHours">How long after its hour it may still start, or null: however late.</param>
/// <param name="If">What must hold (no random draw), or null. While it does not hold the event waits.</param>
public sealed record EventEntry(string Mod, string Id, int Card, EventTrigger Trigger, EventGround Where, int? WithinHours, CardCondition? If)
{
    /// <summary>The hour of a dated event that names none: six in the morning.</summary>
    public const int DefaultHour = 6;

    /// <summary>How long a yearly event the party missed still comes, when its author does not say (STORY-DEFAULTS-C): a week.</summary>
    public const int YearlyWithinDays = 7;

    /// <summary>The longest wait of a mod's event, in days: a year of the game.</summary>
    public const int MaxDays = GameDate.DaysPerYear;
}

/// <summary>
/// The played mods' events on a date: a card that starts by itself on a day of the year, some days after a choice or a quest's start, or
/// when a quest's deadline passes. Built only when a played mod has one; without one nothing is asked, drawn or remembered.
/// </summary>
/// <remarks>
/// New code (no original). Nothing hooks into the passing of time, which is halfway through the game's own rules when it happens. The
/// game asks at safe points only: before a place's menu card (in a mod's own place, the card shown on arriving) and between two of its rounds (<see cref="AtMenu"/>), after a step, an
/// hour's rest or a camp on the map (<see cref="OnTheRoad"/>), and while the party lodges, so that a long stay ends on the day
/// (<see cref="HoursTo"/>). Never in a battle, a dungeon, a shop, or in the middle of a card. Finding what is due draws no random number.
/// <para>
/// Of several due events the one that fell due first starts first, then the mods' play order, then the order written; one at each safe
/// point. An event is remembered as shown when it starts, so a card can never bring itself back.
/// </para>
/// </remarks>
public sealed class ModEvents
{
    private readonly IReadOnlyList<EventEntry> _entries;
    private readonly CardContext _context;

    /// <param name="entries">The events of all the played mods, in play order.</param>
    /// <param name="context">The game being played. Events new to it are noted now: what fell due before is past.</param>
    public ModEvents(IReadOnlyList<EventEntry> entries, CardContext context)
    {
        ArgumentNullException.ThrowIfNull(entries);
        ArgumentNullException.ThrowIfNull(context);
        (_entries, _context) = (entries, context);
        foreach (var mod in entries.GroupBy(e => e.Mod))
        {
            var memory = ModStates.Of(context.State, mod.Key).Events;
            // an update of the mod may have dropped an event, or made it wait for something else
            var dated = mod.Where(e => e.Trigger is not EventTrigger.WhenAsked).Select(e => e.Id).ToHashSet(StringComparer.Ordinal);
            var all = mod.Select(e => e.Id).ToHashSet(StringComparer.Ordinal);
            Keep(memory.Since, dated);
            Keep(memory.Shown, dated);
            Keep(memory.Due, all);
            foreach (var id in dated)
            {
                memory.Since.TryAdd(id, Now);
            }
        }
    }

    /// <summary>The events of all the played mods, in play order.</summary>
    public IReadOnlyList<EventEntry> Entries => _entries;

    // those that count in the land the party is in; the others wait until it is home, as for an "if" that does not hold
    private IEnumerable<EventEntry> Here => _entries.Where(e => CardCondition.CountsHere(e.If, State));

    private GameState State => _context.State;

    private int Now => ModStates.HourNumber(State.Date);

    /// <summary>
    /// Asked before the game card <paramref name="card"/> runs and between two rounds of its menu: the card of the event that starts now, or
    /// null. Only a place's menu is asked (<see cref="WayIn"/>), or in a mod's own place the card shown on arriving, never a card in the middle
    /// of a story. The menu is remembered, so the event's cards may lead back to it (<see cref="AfterCard"/>).
    /// </summary>
    public int? AtMenu(int card)
    {
        var way = WayIn.OfCard(card);
        if ((way is null && !OpensAModsPlace(card)) || State.ResumeBattle || ModStates.EncounterUnderWay(State) || Next(GroundHere(way), Now) is not { } next)
        {
            return null;
        }
        ModStates.SetInterrupted(State, new InterruptedMenu(card, State.PreviousCard));
        return Start(next.Entry, next.Due);
    }

    /// <summary>
    /// Asked on the travel map after a step, an hour's rest or a camp in which the party went on: the card of the event that starts now, or
    /// null. Its cards run as an encounter's do: leading back to the map, the party is in the open country (<see cref="ModEncounters.AfterCard"/>).
    /// The caller has set the party's square and the place near it.
    /// </summary>
    public int? OnTheRoad()
    {
        if (Next(EventGround.Road, Now) is not { } next)
        {
            return null;
        }
        ModStates.SetEncounterUnderWay(State, true);
        return Start(next.Entry, next.Due);
    }

    /// <summary>Whether an event for the road has fallen due, before its <c>if</c> is asked: the map looks for the place near the party only then.</summary>
    public bool AnyForTheRoad => Here.Any(e => e.Where.HasFlag(EventGround.Road) && DueBy(e, Now) is not null);

    /// <summary>
    /// While the party lodges or camps: the hours from now to the first event that starts here within <paramref name="hours"/> (0: one is due
    /// now), or null. The stay then ends at that hour, and the menu the party goes back to starts the event.
    /// </summary>
    /// <param name="wild">A camp on the map; else the party lodges in a city or a village.</param>
    public int? HoursTo(int hours, bool wild)
    {
        if (ModStates.EncounterUnderWay(State))
        {
            return null;
        }
        var ground = wild ? EventGround.Road : State.InCity ? EventGround.City : GroundOf(State.Here?.ModPlace) ?? EventGround.Village;
        var (now, date) = (Now, State.Date);
        int? first = null;
        foreach (var entry in Here.Where(e => e.Where.HasFlag(ground)))
        {
            if (DueBy(entry, now + hours) is not { } due || first is { } found && Math.Max(due, now) - now >= found)
            {
                continue;
            }
            // its "if" as it will be at that hour (a condition may ask for the day or the night)
            var wait = Math.Max(due, now) - now;
            State.Date = date.AddHours(wait);
            try
            {
                if (entry.If is null || Holds(entry.If, wild))
                {
                    first = wait;
                }
            }
            finally
            {
                State.Date = date;
            }
        }
        return first;
    }

    /// <summary>
    /// After a card ran and the game moved on to <paramref name="next"/>: when an event's cards lead back to the menu it came before, the
    /// card before that menu is the one it had, and a place with a card of its own for the night shows it if night has fallen. Leading to
    /// any other game card, the event is over and the menu forgotten. Nothing without an event under way.
    /// </summary>
    public static void AfterCard(GameState state, int next)
    {
        if (next <= CardRegistry.LastOriginalCard)
        {
            // the cards of an arrival by ship are over (the wharf they lead to still knows that the ship lies at the quay)
            if (next != CardContext.Wharf)
            {
                ModStates.SetCameByShip(state, false);
            }
            // the pirates' card leads to the wharf, and the wharf to the arrival still to come
            if (next is not (CardContext.Wharf or CardContext.RiverPirates))
            {
                ModStates.SetArrivalToCome(state, false);
            }
        }
        // (the menu itself is a mod's card in a mod's own place)
        if (ModStates.Interrupted(state) is not { } menu || (next > CardRegistry.LastOriginalCard && next != menu.Card) || CardDispatcher.IsBattle(next))
        {
            return;
        }
        ModStates.SetInterrupted(state, null);
        if (next != menu.Card)
        {
            return;
        }
        state.PreviousCard = menu.Previous;
        if (WayIn.OfCard(next) is { NightCard: { } night } place)
        {
            state.CurrentCard = state.Date.IsDaylight ? place.DayCard : night;
        }
    }

    // the first event to start here now, and the hour it fell due
    private (EventEntry Entry, int Due)? Next(EventGround ground, int by)
    {
        (EventEntry Entry, int Due)? first = null;
        foreach (var entry in Here)
        {
            if (entry.Where.HasFlag(ground) && DueBy(entry, by) is { } due && (first is not { } found || due < found.Due)
                && (entry.If is null || Holds(entry.If, ground == EventGround.Road)))
            {
                first = (entry, due);
            }
        }
        return first;
    }

    /// <summary>The hour the event fell due up to the hour <paramref name="by"/>, or null: not due, shown already, past when the game first knew it, or missed.</summary>
    internal int? DueBy(EventEntry entry, int by)
    {
        var mod = ModStates.Of(State, entry.Mod);
        // an hour set for it (a card's "later", or the Workshop's Try) comes before its own date
        if (mod.Events.Due.TryGetValue(entry.Id, out var asked))
        {
            return asked <= by && !Missed(asked) ? asked : null;
        }
        if (entry.Trigger.LastDue(State, mod, entry.Id, by) is not { } due
            || mod.Events.Since.TryGetValue(entry.Id, out var since) && due < since
            || mod.Events.Shown.TryGetValue(entry.Id, out var shown) && due <= shown
            || Missed(due))
        {
            return null;
        }
        return due;

        bool Missed(int hour) => entry.WithinHours is { } within && by >= hour + within;
    }

    private int Start(EventEntry entry, int due)
    {
        var memory = ModStates.Of(State, entry.Mod).Events;
        memory.Due.Remove(entry.Id);
        if (entry.Trigger is not EventTrigger.WhenAsked)
        {
            memory.Shown[entry.Id] = due;
        }
        return entry.Card;
    }

    // on the road the place the game names is only the nearest one, as in an encounter under way (QuestDetails.InAPlace)
    private bool Holds(CardCondition condition, bool onTheRoad)
    {
        var before = ModStates.EncounterUnderWay(State);
        ModStates.SetEncounterUnderWay(State, onTheRoad);
        try
        {
            return condition.Holds(_context);
        }
        finally
        {
            ModStates.SetEncounterUnderWay(State, before);
        }
    }

    // where the party is, at the menu of a way in or (null) on the card a mod's own place opens with
    private EventGround GroundHere(WayIn? way) =>
        State.InCity ? EventGround.City : GroundOf(State.Here?.ModPlace) ?? (way?.Hours == WayHours.Always ? EventGround.Village : EventGround.Elsewhere);

    // what a mod's own place counts as: a town made of cards is no city of the game's, so it goes with the villages. Null: not such a place
    private static EventGround? GroundOf(Core.World.NewPlace? own) =>
        own is null ? null : CountsAsVillage(own.Kind) ? EventGround.Village : EventGround.Elsewhere;

    /// <summary>Whether a mod's new place of that kind is a village for an event's <c>where</c>.</summary>
    public static bool CountsAsVillage(string kind) => kind is "village" or "miningVillage" or NewPlaceKind.Town;

    // the card is the one a mod's own place opens with (its own, or a city state's), and no event's cards run already
    private bool OpensAModsPlace(int card) => State.Here?.ModPlace is { } own && ModStates.Interrupted(State) is null
        && (card == own.ArrivalCard || card == State.CityStates?.ArrivalCard(State.CurrentLocation));

    private static void Keep(Dictionary<string, int> hours, IReadOnlySet<string> ids)
    {
        foreach (var id in hours.Keys.Where(id => !ids.Contains(id)).ToList())
        {
            hours.Remove(id);
        }
    }
}

public abstract partial record CardAction
{
    /// <summary>
    /// <c>later</c>: an event of the mod that waits for nothing by itself falls due <paramref name="InHours"/> hours from now; asked again
    /// before it came, it is moved to the new hour.
    /// </summary>
    public sealed record Later(string Mod, string Event, int InHours) : CardAction
    {
        public override bool Apply(CardContext c)
        {
            ArgumentNullException.ThrowIfNull(c);
            ModStates.Of(c.State, Mod).Events.Due[Event] = ModStates.HourNumber(c.State.Date) + InHours;
            return true;
        }
    }

    /// <summary><c>cancelLater</c>: an event a card asked for is called off (nothing when none is on its way).</summary>
    public sealed record CancelLater(string Mod, string Event) : CardAction
    {
        public override bool Apply(CardContext c)
        {
            ArgumentNullException.ThrowIfNull(c);
            ModStates.Of(c.State, Mod).Events.Due.Remove(Event);
            return true;
        }
    }
}
