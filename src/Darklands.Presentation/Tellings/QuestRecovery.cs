using Darklands.Cards;
using Darklands.Cards.Scripts;
using Darklands.Content;
using Darklands.Content.Formats.Text.Strings;
using Darklands.Core;
using Darklands.Core.Events;
using Darklands.Persistence;
using Darklands.Simulation;

namespace Darklands.Presentation.Tellings;

/// <summary>
/// Fills the journal of a game saved before it had one (decision QUESTS-Q13/Q14): every task and waiting reward the game's own records
/// hold that the journal does not gets its offer told again, as the card first told it, on a second copy of the game read from its
/// saved form, and kept "recovered from the saved game". A reward whose offer cannot be rebuilt (the giver's name the reward no longer
/// holds) gets a plain line: the item found, the reward waiting at the giver's place. Rumours are not recovered: they come again when
/// heard again.
/// </summary>
/// <remarks>
/// New code (no original). The copy is the game written as a .SAV and read back with a generator of its own: the card scripts run on it
/// (their names are drawn from reseeded generators, RandomName, so they come out as the offer told them) and nothing of the game played
/// changes: not its state, its event log, its generator, its card variables or its messages.
/// </remarks>
public sealed class QuestRecovery(GameUi ui, WorldData world, TellingRecorder recorder, IPersonalNames personalNames)
{
    private const int RobberKnightTag = 3;
    private const int ErrandTag = 10;

    /// <summary>
    /// Recovers what the journal of <paramref name="state"/> lacks; the number of entries added. Each is the offer told again where it
    /// was given (the giver's place); a problem with one is reported and the others go on.
    /// </summary>
    public int FillGaps(GameState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        var missing = Missing(state).ToList();
        if (missing.Count == 0)
        {
            return 0;
        }
        var journal = QuestJournals.Of(state);
        var added = 0;
        foreach (var gap in missing)
        {
            try
            {
                if (Recover(state, gap) is { } heard)
                {
                    journal.Heard(heard.Kind, heard.Subject, heard.Telling);
                    added++;
                }
            }
            catch (Exception e) when (e is not OutOfMemoryException)
            {
                recorder.Report?.Invoke($"quest journal: recovering {gap.Event.Tag} at {gap.Event.Location}: {e.Message}");
            }
        }
        journal.Follow(state);
        return added;
    }

    /// <summary>A task or a waiting reward of the game's records the journal has no entry for: its quest event (a task) or its resolved one (a reward).</summary>
    public sealed record Gap(TimedEvent Event, bool Resolved);

    /// <summary>The tasks (robber knights, errands) and the waiting rewards of their kinds that the journal of <paramref name="state"/> lacks.</summary>
    public static IEnumerable<Gap> Missing(GameState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        var journal = QuestJournals.Find(state);
        var events = state.Events.All().Select(e => e.Event).ToList();
        bool Known(QuestKind kind, QuestSubject subject) => journal?.Find(kind, subject with { Land = state.Data.Map?.FullName }) is not null;
        foreach (var e in events)
        {
            if (e.Kind == EventKinds.Quest && e.Tag is RobberKnightTag or ErrandTag
                && !Known(KindOf(e.Tag), new QuestSubject(e.Tag, e.Location, e.Value, e.Owner, e.Type)))
            {
                yield return new Gap(e, false);
            }
            // a resolved task: its target in the second data word (one the expiry handler made has none, and no reward waits)
            else if (e.Kind == EventKinds.ResolvedQuest && e.Tag is RobberKnightTag or ErrandTag && e.Data2 > 0
                && !Known(KindOf(e.Tag), new QuestSubject(e.Tag, e.Data2, e.Location, e.Owner, e.Value)))
            {
                yield return new Gap(e, true);
            }
        }
    }

    private static QuestKind KindOf(int tag) => tag == RobberKnightTag ? QuestKind.RobberKnight : QuestKind.Errand;

    // the offer told again on a copy of the game, as the giver's card shows it; null when it cannot be (then a plain line for a reward)
    private (QuestKind Kind, QuestSubject Subject, QuestTelling Telling)? Recover(GameState state, Gap gap)
    {
        var e = gap.Event;
        var (place, giver, type) = gap.Resolved ? (e.Data2, e.Location, e.Value) : (e.Location, e.Value, e.Type);
        var kind = KindOf(e.Tag);
        var subject = new QuestSubject(e.Tag, place, giver, e.Owner, type, Land: state.Data.Map?.FullName);
        if (giver < 0 || giver >= state.Locations.Count || place < 0 || place >= state.Locations.Count)
        {
            return null;
        }
        var copy = Copy(state);
        copy.CurrentLocation = giver;
        int slot;
        if (gap.Resolved)
        {
            // the quest as it was before its end: the resolved event keeps its owner, target, type, giver and (an errand) its item; an
            //   errand's owner word is gone (Quests.Resolve)
            // the tag written as a constant of its own kind (a knight's task or an errand), never the event's: the card map reads every
            //   write of a quest event in the source, and a tag it cannot read would count as a write of any quest (the politics quest's
            //   among them), on a copy of the game that nothing plays
            slot = e.Tag == RobberKnightTag
                ? copy.Events.Create(e.Owner, place, 0x5F, EventKinds.Quest, type, giver, 0, 9998, 0, RobberKnightTag)
                : copy.Events.Create(e.Owner, place, 0x5F, EventKinds.Quest, type, giver, 0, 9998, 0, ErrandTag);
            if (copy.Events[slot] is { } mirrored)
            {
                mirrored.Data3 = e.Data3;
            }
            if (e.Tag == ErrandTag && ErrandNeedsItsOwner(copy, type, place))
            {
                return (kind, subject, Plain(state, e.Data3, giver));
            }
        }
        else
        {
            slot = copy.Events.All().First(x => x.Event.Kind == EventKinds.Quest && x.Event.Tag == e.Tag && x.Event.Location == e.Location
                && x.Event.Value == e.Value && x.Event.Owner == e.Owner && x.Event.Type == e.Type).Slot;
        }
        var screen = new TellingCapture(ui, recorder, kind, subject);
        var context = new CardContext(copy, world, screen) { PersonalNames = personalNames };
        context.Translation = key => CardPackWords.Translation(ui.Language, key);
        context.PackVariable = (name, female) => CardPackWords.Variable(ui.Language, name, female);
        context.PackMoney = money => CardPackWords.Money(ui.Language, money);
        context.ShownMemberName = (member, shortName) => ui.MemberName(member, shortName);
        screen.Context = context;
        if (e.Tag == RobberKnightTag)
        {
            copy.SavedCard = GiverCard(e.Owner);
            copy.SavedCard2 = place;
            new RobberKnightTaskOffered().Run(context);
        }
        else
        {
            copy.SavedCard = slot;
            copy.SavedCard2 = giver;
            // the sort with two texts (7): the second, which also names the site (decision QUESTS-Q14)
            context.Rolls = (below, drawn) => below == 2 ? 1 : drawn;
            new CollectorsCommission().Run(context);
        }
        return screen.Told is { } told
            ? (kind, subject, told)
            : gap.Resolved ? (kind, subject, Plain(state, e.Data3, giver)) : null;
    }

    /// <summary>
    /// The card that gave a robber knight's task, by its owner (the card the offer goes back to, which chooses the offer's text): the
    /// market's merchants (0, 4, 5) and the city's merchants; the canon (3); the Medici (6), the Hanseatic League (7), the Fugger (8); the
    /// village Schulz (9); a lord (0x0A: the council hall, the fortress, proving one's worth; their cards share the default text).
    /// </summary>
    // C: card 0x90's switch on DS:SavedCard (S080 RobberKnightTaskOffered): 0x15/0x16, 0x32/0x33, 0x43, 0x45, 0x47, 0x59, 0x86, else
    public static int GiverCard(int owner) => owner switch
    {
        3 => 0x32,
        6 => 0x45,
        7 => 0x47,
        8 => 0x43,
        9 => 0x86,
        0x0A => 0x12,
        _ => 0x15,
    };

    // the errand sorts whose text names the item's owner (the quest's first data word, which the resolved event no longer holds)
    private static bool ErrandNeedsItsOwner(GameState copy, int sort, int site) =>
        sort is 6 or 9 or 10 or 11 || sort == 3 && site < copy.Locations.Count && copy.Locations[site].Icon == 0;

    // the plain line of a waiting reward whose offer cannot be told again
    private QuestTelling Plain(GameState state, int item, int giver) => new()
    {
        Hour = ModStates.HourNumber(state.Date),
        At = giver,
        Card = "",
        Block = -1,
        Text = "",
        Language = TellingText.LanguageOf(ui.Language),
        Recovered = true,
        PlainItem = item,
        PlainPlace = giver,
        Land = state.Data.Map?.FullName,
    };

    /// <summary>
    /// A second copy of <paramref name="state"/>: the game written as a .SAV and read back, with a generator of its own (never the game's)
    /// and its own messages.
    /// </summary>
    public static GameState Copy(GameState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        var (sav, bsv) = OriginalSaves.Write(state, staysInMemory: true);
        var copy = OriginalSaves.Read(sav, bsv, "RECOVERY.SAV", state.Data).State;
        copy.Behaviour = state.Behaviour;
        copy.Parameters = state.Parameters;
        return copy;
    }

    // a card screen that draws nothing: it keeps the first block that tells of the quest recovered, chooses the last option offered,
    //   and lets no time pass (the copy is thrown away)
    private sealed class TellingCapture(GameUi ui, TellingRecorder recorder, QuestKind kind, QuestSubject subject) : ICardScreen
    {
        private MessageFile? _messages;

        public CardContext? Context { get; set; }

        public QuestTelling? Told { get; private set; }

        public void Show(string cardName, string picture) => _messages = ui.Assets.Messages(cardName);

        public void ShowPicture(string picture)
        {
        }

        public void Text(int block, TextFrame frame = TextFrame.OnPicture)
        {
            if (Told is not null || _messages is null || Context is not { } c || block < 0 || block >= _messages.Blocks.Count)
            {
                return;
            }
            var original = GameTextCodec.Decode(_messages.Blocks[block].Text);
            if (QuestTellings.Classify(_messages.Name, block, original, c.State, c.Variables.Location) is var (k, s) && k == kind && s == subject)
            {
                Told = recorder.Telling(_messages, block, c, recovered: true);
            }
        }

        public int Choose(int block, IReadOnlyList<OptionState> options, Func<int, OptionHint>? hint = null)
        {
            for (var i = options.Count - 1; i >= 0; i--)
            {
                if (options[i] == OptionState.Enabled)
                {
                    return i;
                }
            }
            return 0;
        }

        public void Tell(GameText message, int member = OptionHint.WholeParty)
        {
        }

        public void Post(GameMessage message)
        {
        }

        public void PassTime(int hours)
        {
        }
    }
}
