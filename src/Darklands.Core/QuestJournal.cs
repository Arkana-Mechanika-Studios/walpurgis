using System.Runtime.CompilerServices;
using Darklands.Core.Events;
using Darklands.Core.Time;

namespace Darklands.Core;

/// <summary>The kinds of the game's own quests the quest screen lists (docs/QUESTS.md).</summary>
public enum QuestKind
{
    /// <summary>A patron asked the party to end a robber knight (quest tag 3): a task.</summary>
    RobberKnight,

    /// <summary>A patron asked the party to find an object (quest tag 10): a task.</summary>
    Errand,

    /// <summary>A dragon ravages a region (quest tag 4): a rumour.</summary>
    Dragon,

    /// <summary>Trouble at a mine (quest tag 12): a rumour.</summary>
    Mine,

    /// <summary>A witches' sabbat, one planned night (quest tag 1): a rumour.</summary>
    Sabbat,

    /// <summary>Unrest in a city, as the travellers' news tells it (quest tag 2): a rumour.</summary>
    Politics,

    /// <summary>The Wild Hunt (quest tag 7): a task from its first scene.</summary>
    WildHunt,
}

/// <summary>The four groups of the quest screen (decision QUESTS-2).</summary>
public enum QuestGroup
{
    Tasks,
    Rumours,
    RewardsWaiting,
    Done,
}

/// <summary>How an entry came to Done when the game, not the party, ended it (decision QUESTS-Q15): the screen says so in plain words, never with a number.</summary>
public enum QuestEnding
{
    /// <summary>Done by the party (or the entry is not done).</summary>
    None,

    /// <summary>A task whose quest the game let lapse.</summary>
    TaskLapsed,

    /// <summary>A reward that was waiting and is no longer.</summary>
    RewardLapsed,

    /// <summary>A rumour whose quest the game let lapse.</summary>
    RumourLapsed,
}

/// <summary>
/// What one entry is about, as numbers the game's own records hold (never shown: a lair's or a mine's number is a key only). The robber
/// knight and the errand: the quest's tag, its target (the castle, the site), the giver's place, the giver kind (the quest's owner) and
/// the quest's type (the knight's name seed, the errand's sort). The sabbat: its site and the day and year of its night. The others: the
/// tag and the place. <paramref name="Land"/> says whose places the numbers are: a mod's map by its full name, or null, the game's own.
/// </summary>
public sealed record QuestSubject(int Tag, int Place, int Giver = -1, int Owner = -1, int Type = -1, int Day = -1, int Year = -1, string? Land = null);

/// <summary>
/// One piece of a $-word's value as the card showed it: plain words (<paramref name="Key"/> null), or words a language pack may
/// translate (<paramref name="Key"/> the text key the card asked the pack for; <paramref name="Text"/> the original's words, used when
/// the language drawn has none). A value is kept in pieces so a telling can be drawn again in another language (decision QUESTS-Q12).
/// </summary>
public sealed record TellingPart(string Text, string? Key = null);

/// <summary>A $-word's value in a telling: as it was shown, and in pieces for another language (<see cref="TellingPart"/>).</summary>
public sealed record TellingValue(string Shown, IReadOnlyList<TellingPart> Parts);

/// <summary>
/// One telling: a card block the party read about a quest (decision QUESTS-2: the card's own words), with where and when it was read.
/// Besides the text as read it keeps what is needed to draw it again in another language (QUESTS-Q12): the card's file and block, the
/// conditional passages shown and the values of its $-words. A plain telling (no card: <see cref="Card"/> empty) is a line in the
/// screen's own words for a recovered waiting reward whose offer cannot be rebuilt (QUESTS-Q14): the item and the giver's place.
/// </summary>
public sealed class QuestTelling
{
    /// <summary>The longest text kept; a longer one is cut.</summary>
    public const int MaxText = 4000;

    /// <summary>The hour it was read (<see cref="ModStates.HourNumber"/>), or recovered.</summary>
    public int Hour { get; init; }

    /// <summary>The place where the party stood (−1: on the road).</summary>
    public int At { get; init; } = GameState.Wilderness;

    /// <summary>The land <see cref="At"/> and <see cref="PlainPlace"/> are places of: a mod's map by its full name, or null, the game's own.</summary>
    public string? Land { get; init; }

    /// <summary>The card's message file ("$Raubi00"); empty for a plain telling.</summary>
    public string Card { get; init; } = "";

    /// <summary>The block of the card's file.</summary>
    public int Block { get; init; } = -1;

    /// <summary>The text as the party read it (conditional passages as shown, no option lines; line breaks as '\n').</summary>
    public string Text { get; init; } = "";

    /// <summary>The language it was read in: a pack's language code, or "" for the game's own words.</summary>
    public string Language { get; init; } = "";

    /// <summary>Which conditional passages were shown, in order of appearance.</summary>
    public IReadOnlyList<bool> Conditions { get; init; } = [];

    /// <summary>The values of the block's $-words, by name.</summary>
    public IReadOnlyDictionary<string, TellingValue> Values { get; init; } = new Dictionary<string, TellingValue>(StringComparer.Ordinal);

    /// <summary>Rebuilt from the saved game when it was loaded (an older save, or one saved by the original), not read in play.</summary>
    public bool Recovered { get; init; }

    /// <summary>A plain telling's item code (−1: none).</summary>
    public int PlainItem { get; init; } = -1;

    /// <summary>A plain telling's place: where the reward waits (−1: none).</summary>
    public int PlainPlace { get; init; } = -1;

    /// <summary>Whether it is a line in the screen's own words rather than a card's block.</summary>
    public bool IsPlain => Card.Length == 0;

    /// <summary>Whether it repeats <paramref name="other"/>: the same block with the same words (a page turn or a redraw draws a block again).</summary>
    public bool SameAs(QuestTelling other) =>
        other is not null && Card == other.Card && Block == other.Block && Text == other.Text && PlainItem == other.PlainItem && PlainPlace == other.PlainPlace;
}

/// <summary>One quest the party has heard of: its kind, what it is about, its group and how it ended, and its tellings (oldest first).</summary>
public sealed class JournalEntry(QuestKind kind, QuestSubject subject)
{
    /// <summary>The most tellings kept an entry: the oldest go first beyond it.</summary>
    public const int MaxTellings = 32;

    public QuestKind Kind { get; } = kind;

    public QuestSubject Subject { get; } = subject;

    /// <summary>The group it is listed in now.</summary>
    public QuestGroup Group { get; set; } = InitialGroup(kind);

    /// <summary>How it came to Done when the game ended it.</summary>
    public QuestEnding Ending { get; set; }

    /// <summary>
    /// The hour the game's record behind it ends (<see cref="ModStates.HourNumber"/>; the quest's or the waiting reward's), as last seen;
    /// −1 before it was seen. When the record is gone at or after that hour, the game let it lapse.
    /// </summary>
    public int Until { get; set; } = -1;

    /// <summary>The tellings, oldest first.</summary>
    public List<QuestTelling> Tellings { get; } = [];

    /// <summary>The hour of its newest telling (−1: none).</summary>
    public int LastHour => Tellings.Count > 0 ? Tellings[^1].Hour : -1;

    /// <summary>The group an entry of <paramref name="kind"/> starts in: rumours for the dragon, the mine, the sabbat and the city's unrest; tasks else.</summary>
    public static QuestGroup InitialGroup(QuestKind kind) =>
        kind is QuestKind.Dragon or QuestKind.Mine or QuestKind.Sabbat or QuestKind.Politics ? QuestGroup.Rumours : QuestGroup.Tasks;

    /// <summary>
    /// Adds a telling unless it repeats the newest one (<paramref name="anew"/>: also then, as it is of another quest); returns whether
    /// it was added.
    /// </summary>
    public bool Add(QuestTelling telling, bool anew = false)
    {
        ArgumentNullException.ThrowIfNull(telling);
        if (!anew && Tellings.Count > 0 && Tellings[^1].SameAs(telling))
        {
            return false;
        }
        Tellings.Add(telling);
        if (Tellings.Count > MaxTellings)
        {
            Tellings.RemoveAt(0);
        }
        return true;
    }
}

/// <summary>
/// The quest journal of one game (decision QUESTS-2): the quests the party has heard of, each with the cards' own sentences about it.
/// It is kept beside the game (never in it: the .SAV and the 300-slot event log stay the original's) and written into the companion
/// file of each save (<c>DKSAVEn.MODS.JSON</c>). Its groups follow the game's own records (decision QUESTS-Q15): <see cref="Follow"/>
/// reads them and never writes anything.
/// </summary>
/// <remarks>New code (no original): the 1992 game has no quest screen. Nothing here reads the generator or writes the game state.</remarks>
public sealed class QuestJournal
{
    /// <summary>The most entries kept: beyond it the oldest Done entry goes first, then the oldest.</summary>
    public const int MaxEntries = 300;

    /// <summary>The entries, oldest first.</summary>
    public List<JournalEntry> Entries { get; } = [];

    /// <summary>The entry of that kind and subject, or null.</summary>
    public JournalEntry? Find(QuestKind kind, QuestSubject subject) => Entries.FirstOrDefault(e => e.Kind == kind && e.Subject == subject);

    /// <summary>
    /// The party hears of the quest of <paramref name="kind"/> and <paramref name="subject"/> in the game <paramref name="state"/>: the
    /// telling is recorded (<see cref="Heard"/>) and the entries are where the game's records have them (<see cref="Follow(GameState, bool)"/>).
    /// </summary>
    /// <remarks>
    /// The same quest can come again: the castle built anew and named by the same giver, a second dragon in the same lair, new trouble at
    /// the same mine. Its entry is under Done then, with the old ending. It is opened, the old telling before the new one, but only when the
    /// game has a record of the quest now: old news of something truly over (the peasants' words over the dead dragon) leaves the entry
    /// done and its ending as it was.
    /// </remarks>
    public JournalEntry HeardIn(GameState state, QuestKind kind, QuestSubject subject, QuestTelling telling)
    {
        ArgumentNullException.ThrowIfNull(state);
        // first what the records say: the old quest may have ended since anybody looked
        Follow(state);
        var again = Known(kind, subject) is { Group: QuestGroup.Done } done && HasRecord(done, [.. state.Events.OfTheGame, .. state.Lands.EventsWaiting]);
        var entry = Heard(kind, subject, telling, again);
        if (again)
        {
            (entry.Group, entry.Ending, entry.Until) = (JournalEntry.InitialGroup(kind), QuestEnding.None, -1);
        }
        Follow(state);
        return entry;
    }

    /// <summary>
    /// Records a telling about the quest of <paramref name="kind"/> and <paramref name="subject"/>: a new entry the first time, else
    /// the entry's next telling (not when it repeats the newest, unless it is of a new quest, <paramref name="anew"/>). It leaves the
    /// entry's group alone (<see cref="HeardIn"/> asks the game's records). Returns the entry.
    /// </summary>
    public JournalEntry Heard(QuestKind kind, QuestSubject subject, QuestTelling telling, bool anew = false)
    {
        var entry = Known(kind, subject);
        if (entry is null)
        {
            entry = new JournalEntry(kind, subject);
            Entries.Add(entry);
            KeepWithinLimit();
        }
        entry.Add(telling, anew);
        return entry;
    }

    // the entry a telling belongs to, or null: the Wild Hunt follows the party into another land and forgets on the way where it began, so
    //   its one open entry goes on
    private JournalEntry? Known(QuestKind kind, QuestSubject subject)
    {
        var entry = Find(kind, subject);
        return kind == QuestKind.WildHunt && subject.Place == GameState.Wilderness && entry is not { Group: not QuestGroup.Done }
            ? Entries.LastOrDefault(e => e.Kind == kind && e.Group != QuestGroup.Done) ?? entry
            : entry;
    }

    // beyond the limit: the oldest Done entry goes, else the oldest
    private void KeepWithinLimit()
    {
        while (Entries.Count > MaxEntries)
        {
            var done = Entries.FindIndex(e => e.Group == QuestGroup.Done);
            Entries.RemoveAt(done >= 0 ? done : 0);
        }
    }

    /// <summary>
    /// Moves each entry to the group the game's records give it now (decision QUESTS-Q15): a task while its quest is under way, a
    /// waiting reward while the resolved quest is, Done once neither is (lapsed when the record's end had come); a rumour while its
    /// quest is under way (a sabbat until its told night has passed), Done after. Reads the event log only through
    /// <see cref="EventLog.OfTheGame"/>, which changes nothing (not even the log's last-visited slot) and has the game's events in a battle too.
    /// What the party left behind in another land stays as it was heard: its records are there, not here. The Wild Hunt is wherever the party
    /// is; while a land is caught up without the party, its events are not there to ask (<paramref name="withoutTheParty"/>).
    /// </summary>
    public void Follow(GameState state, bool withoutTheParty = false)
    {
        ArgumentNullException.ThrowIfNull(state);
        var now = ModStates.HourNumber(state.Date);
        // (an event that waits for room in the log is one of the game's as well)
        var events = state.Events.OfTheGame.Concat(state.Lands.EventsWaiting).ToList();
        var land = state.Data.Map?.FullName;
        foreach (var entry in Entries.Where(e => e.Group != QuestGroup.Done && (e.Kind == QuestKind.WildHunt ? !withoutTheParty : e.Subject.Land == land)))
        {
            Follow(entry, events, state.Date, now);
        }
    }

    /// <summary>
    /// Opens again what a game saved or looked at in a battle by 1.3.0-rc2 has among the Done quests by mistake: that version looked
    /// for its record in the battle's own, empty table. An entry is only opened when the game's record of that very quest is still there, which
    /// a quest truly done never has; returns how many were.
    /// </summary>
    /// <remarks>
    /// It is called when a saved game's journal has been read and before the entries of its mods' maps are: those need no opening, as no
    /// version with the mistake had maps.
    /// </remarks>
    public int Reopen(GameState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        var events = state.Events.OfTheGame;
        var land = state.Data.Map?.FullName;
        var lost = Entries.Where(e => e.Group == QuestGroup.Done && e.Subject.Land == land && StillRuns(e, events)).ToList();
        foreach (var entry in lost)
        {
            (entry.Group, entry.Ending) = (JournalEntry.InitialGroup(entry.Kind), QuestEnding.None);
        }
        if (lost.Count > 0)
        {
            // a waiting reward finds its group by its record
            Follow(state);
        }
        return lost.Count;
    }

    private static bool StillRuns(JournalEntry entry, IReadOnlyList<TimedEvent> events)
    {
        var s = entry.Subject;
        return entry.Kind switch
        {
            // a task's record names its target, giver, owner and sort
            QuestKind.RobberKnight or QuestKind.Errand => HasRecord(entry, events),
            // the sabbat goes by its night, not by a record
            QuestKind.Sabbat => false,
            // a later dragon in the same lair is another one, of which the party has not heard: it began after the last telling
            _ => QuestRecords.Quest(events, s.Tag, s.Place) is { } quest && HourOf(quest.Created) <= entry.LastHour,
        };
    }

    // whether the game has a record of what the entry is about now, be it the quest the entry was made for or a later one
    private static bool HasRecord(JournalEntry entry, IReadOnlyList<TimedEvent> events)
    {
        var s = entry.Subject;
        return entry.Kind switch
        {
            // a reward's record without a target (one that lapsed) may be another task's
            QuestKind.RobberKnight or QuestKind.Errand => QuestRecords.Task(events, s) is not null || QuestRecords.Reward(events, s) is { } reward && reward.Data2 == s.Place,
            // its subject names its one night: once done it is past
            QuestKind.Sabbat => false,
            // the hunt goes with the party, wherever it began
            QuestKind.WildHunt => QuestRecords.Quest(events, s.Tag, -1) is not null,
            _ => QuestRecords.Quest(events, s.Tag, s.Place) is not null,
        };
    }

    private static void Follow(JournalEntry entry, IReadOnlyList<TimedEvent> events, GameDate date, int now)
    {
        var s = entry.Subject;
        switch (entry.Kind)
        {
            case QuestKind.RobberKnight:
            case QuestKind.Errand:
                if (QuestRecords.Task(events, s) is { } task)
                {
                    (entry.Group, entry.Until) = (QuestGroup.Tasks, HourOf(task.End));
                }
                else if (QuestRecords.Reward(events, s) is { } reward)
                {
                    (entry.Group, entry.Until) = (QuestGroup.RewardsWaiting, HourOf(reward.End));
                }
                else
                {
                    var lapsed = entry.Until >= 0 && now >= entry.Until;
                    entry.Ending = !lapsed ? QuestEnding.None : entry.Group == QuestGroup.RewardsWaiting ? QuestEnding.RewardLapsed : QuestEnding.TaskLapsed;
                    entry.Group = QuestGroup.Done;
                }
                break;
            case QuestKind.Sabbat:
                if (date.Year > s.Year || date.Year == s.Year && date.DayOfYear > s.Day)
                {
                    entry.Group = QuestGroup.Done;
                }
                break;
            case QuestKind.WildHunt:
                if (QuestRecords.Quest(events, s.Tag, -1) is null)
                {
                    entry.Group = QuestGroup.Done;
                }
                break;
            default:
                // the dragon, the mine, the city's unrest: a rumour while its quest is under way
                if (QuestRecords.Quest(events, s.Tag, s.Place) is { } quest)
                {
                    entry.Until = HourOf(quest.End);
                }
                else
                {
                    entry.Ending = entry.Until >= 0 && now >= entry.Until ? QuestEnding.RumourLapsed : QuestEnding.None;
                    entry.Group = QuestGroup.Done;
                }
                break;
        }
    }

    private static int HourOf(GameDate date) => ModStates.HourNumber(date);
}

/// <summary>The game's records of a quest, found by reading the event log without changing it.</summary>
public static class QuestRecords
{
    /// <summary>The quest event of <paramref name="tag"/> at <paramref name="place"/> (−1: any place, or a politics quest naming the city in its value), or null.</summary>
    public static TimedEvent? Quest(IEnumerable<TimedEvent> events, int tag, int place) =>
        events.LastOrDefault(e => e.Kind == EventKinds.Quest && e.Tag == tag && (place == -1 || e.Location == place || tag == Rules.Quests.Politics && e.Value == place));

    /// <summary>The quest event a task entry is about (tags 3 and 10): its target, giver's place, owner and type all equal; null when gone.</summary>
    public static TimedEvent? Task(IEnumerable<TimedEvent> events, QuestSubject s) =>
        events.LastOrDefault(e => e.Kind == EventKinds.Quest && e.Tag == s.Tag && e.Location == s.Place && e.Value == s.Giver && e.Owner == s.Owner && e.Type == s.Type);

    /// <summary>
    /// The resolved quest a task became (<c>Quests.Resolve</c>: at the giver's place, its value the quest's type, its second data word the
    /// target; one the expiry handler made has no target, <c>Quests.ResolveAt</c>), or null when gone.
    /// </summary>
    public static TimedEvent? Reward(IEnumerable<TimedEvent> events, QuestSubject s) =>
        events.LastOrDefault(e => e.Kind == EventKinds.ResolvedQuest && e.Tag == s.Tag && e.Location == s.Giver && e.Owner == s.Owner && e.Value == s.Type
            && (e.Data2 == s.Place || e.Data2 == 0));

    /// <summary>The planned sabbat: its site and the date of its night (the fact whose end starts it), or null.</summary>
    public static (int Site, GameDate Night)? PlannedSabbat(IEnumerable<TimedEvent> events) =>
        events.FirstOrDefault(e => e.Kind == EventKinds.LocationFact && e.Type == 4 && e.Tag == Rules.Quests.Sabbat) is { } fact ? (fact.Data1, fact.End) : null;
}

/// <summary>
/// The quest journal of each game being played (<see cref="QuestJournal"/>), kept beside the game as the mods' state is
/// (<see cref="ModStates"/>). A game nobody recorded tellings for has none.
/// </summary>
/// <remarks>New code (no original).</remarks>
public static class QuestJournals
{
    private static readonly ConditionalWeakTable<GameState, QuestJournal> Journals = new();

    /// <summary>The journal of this game, made empty the first time it is asked for.</summary>
    public static QuestJournal Of(GameState state) => Journals.GetValue(state, _ => new QuestJournal());

    /// <summary>The journal of this game, or null when it has none.</summary>
    public static QuestJournal? Find(GameState state) => Journals.TryGetValue(state, out var journal) ? journal : null;

    /// <summary>Gives the game the journal read from its companion file.</summary>
    public static void Set(GameState state, QuestJournal journal) => Journals.AddOrUpdate(state, journal);
}
