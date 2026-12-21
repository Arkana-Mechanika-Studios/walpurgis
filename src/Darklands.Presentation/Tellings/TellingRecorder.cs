using Darklands.Cards;
using Darklands.Content;
using Darklands.Content.Formats.Text.Strings;
using Darklands.Core;

namespace Darklands.Presentation.Tellings;

/// <summary>
/// Records the tellings of the game's quests into the game's quest journal (decisions QUESTS-2, QUESTS-Q11): the card screen tells it
/// of every block it draws, and the blocks that tell of a quest (<see cref="QuestTellings.Classify"/>) are kept in the words the party
/// read, with what is needed to draw them again in another language (QUESTS-Q12). It also draws a kept telling in the language played
/// now (<see cref="Words"/>).
/// </summary>
/// <remarks>
/// New code (no original). On in the player's game, Classic included; never in the test hosts (headless, the oracle, the replays, the
/// Workshop's previews), which never make one. It never draws, never touches the card's variables, the generator or the .SAV's state:
/// the $-words it asks again may move the event log's last-visited slot (a sabbat's word scans the log), which it puts back.
/// </remarks>
public sealed class TellingRecorder(GameUi ui)
{
    // the blocks' words in the language played, without reporting a pack's problem a second time (the card screen reports it)
    private readonly CardBlockText _blocks = new(ui, report: false);

    /// <summary>A problem the recorder met (it never stops the game for one); null: none reported.</summary>
    public Action<string>? Report { get; set; }

    /// <summary>
    /// The card screen drew block <paramref name="block"/> of <paramref name="messages"/> with the card <paramref name="c"/>: when it tells
    /// of a quest, the telling goes into the game's journal (not again when it repeats the entry's newest: a page turn, a redraw).
    /// </summary>
    public void Shown(MessageFile messages, int block, CardContext c)
    {
        ArgumentNullException.ThrowIfNull(messages);
        ArgumentNullException.ThrowIfNull(c);
        if (block < 0 || block >= messages.Blocks.Count)
        {
            return;
        }
        var state = c.State;
        var last = state.Events.Last;
        try
        {
            var original = GameTextCodec.Decode(messages.Blocks[block].Text);
            if (QuestTellings.Classify(messages.Name, block, original, state, c.Variables.Location) is not var (kind, subject))
            {
                return;
            }
            var telling = Telling(messages, block, c);
            if (telling.Text.Length == 0)
            {
                return;
            }
            var journal = QuestJournals.Of(state);
            journal.Follow(state);
            journal.Heard(kind, subject, telling);
            journal.Follow(state);
        }
        catch (Exception e) when (e is not OutOfMemoryException)
        {
            // the journal is a comfort: a telling that cannot be recorded is told in the log, and the game goes on
            Report?.Invoke($"quest journal: {messages.Name} block {block}: {e.Message}");
        }
        finally
        {
            state.Events.Last = last;
        }
    }

    /// <summary>
    /// The telling of block <paramref name="block"/> as the card <paramref name="c"/> fills it in now: its visible words in the language
    /// played, its conditions and the values of its $-words, dated now where the party stands.
    /// </summary>
    public QuestTelling Telling(MessageFile messages, int block, CardContext c, bool recovered = false)
    {
        ArgumentNullException.ThrowIfNull(messages);
        ArgumentNullException.ThrowIfNull(c);
        var codes = _blocks.Codes(messages, block);
        var values = new Dictionary<string, TellingValue>(StringComparer.Ordinal);
        foreach (var name in TellingText.Names(codes))
        {
            values[name] = TellingText.Capture(name, c);
        }
        var conditions = c.Variables.Conditions.ToArray();
        var text = TellingText.Visible(TextVariables.Expand(codes, c), conditions);
        return new QuestTelling
        {
            Hour = ModStates.HourNumber(c.State.Date),
            At = c.State.CurrentLocation,
            Card = messages.Name,
            Block = block,
            Text = text.Length > QuestTelling.MaxText ? text[..QuestTelling.MaxText] : text,
            Language = TellingText.LanguageOf(ui.Language),
            Conditions = conditions,
            Values = values,
            Recovered = recovered,
        };
    }

    /// <summary>
    /// A card telling's words in the language played now (decision QUESTS-Q12): as read when it was read in this language; else the
    /// block in this language with the conditions it was shown with and its $-words' values in this language. The words as read when
    /// that cannot be done (no such card or block now, or a $-word the block in this language uses that the telling has no value of).
    /// </summary>
    public string Words(QuestTelling telling)
    {
        ArgumentNullException.ThrowIfNull(telling);
        if (telling.IsPlain || telling.Language == TellingText.LanguageOf(ui.Language))
        {
            return telling.Text;
        }
        MessageFile messages;
        try
        {
            messages = ui.Assets.Messages(telling.Card);
        }
        catch (Exception e) when (e is IOException or KeyNotFoundException or InvalidDataException or ArgumentException or InvalidOperationException)
        {
            return telling.Text;
        }
        if (telling.Block < 0 || telling.Block >= messages.Blocks.Count)
        {
            return telling.Text;
        }
        var codes = _blocks.Codes(messages, telling.Block);
        var filled = TellingText.Substitute(codes, name => telling.Values.TryGetValue(name, out var value) ? TellingText.Resolve(value, ui.Language) : null);
        return filled is null ? telling.Text : TellingText.Visible(filled, telling.Conditions);
    }
}
