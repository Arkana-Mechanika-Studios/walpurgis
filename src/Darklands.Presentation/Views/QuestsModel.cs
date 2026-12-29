using Darklands.Core;
using Darklands.Core.Rules;
using Darklands.Core.Time;
using Darklands.Simulation.Mods;

namespace Darklands.Presentation.Views;

/// <summary>The keys of the quest screen's own texts (new texts: the original has no such screen), translatable by a language pack.</summary>
public static class QuestsTexts
{
    public const string Title = "id:rw.quests.title";
    public const string MenuLine = "id:rw.quests.menu";
    public const string Close = "id:rw.quests.close";
    public const string Keys = "id:rw.quests.keys";
    public const string Empty = "id:rw.quests.empty";
    public const string Tasks = "id:rw.quests.group.tasks";
    public const string Rumours = "id:rw.quests.group.rumours";
    public const string Waiting = "id:rw.quests.group.waiting";
    public const string Done = "id:rw.quests.group.done";
    public const string Date = "id:rw.quests.date";
    public const string HeardIn = "id:rw.quests.heard-in";
    public const string HeardOnTheRoad = "id:rw.quests.heard-on-the-road";
    public const string Recovered = "id:rw.quests.recovered";
    public const string RobberKnight = "id:rw.quests.entry.robber-knight";
    public const string RobberKnightUnnamed = "id:rw.quests.entry.robber-knight-unnamed";
    public const string Errand = "id:rw.quests.entry.errand";
    public const string ErrandUnnamed = "id:rw.quests.entry.errand-unnamed";
    public const string Dragon = "id:rw.quests.entry.dragon";
    public const string Mine = "id:rw.quests.entry.mine";
    public const string Sabbat = "id:rw.quests.entry.sabbat";
    public const string Politics = "id:rw.quests.entry.politics";
    public const string PoliticsUnnamed = "id:rw.quests.entry.politics-unnamed";
    public const string WildHunt = "id:rw.quests.entry.wild-hunt";
    public const string ModEntry = "id:rw.quests.entry.mod";
    public const string Lapsed = "id:rw.quests.lapsed";
    public const string TaskLapsed = "id:rw.quests.lapsed.task";
    public const string RewardLapsed = "id:rw.quests.lapsed.reward";
    public const string RumourLapsed = "id:rw.quests.lapsed.rumour";
    public const string RewardWaits = "id:rw.quests.reward-waits";
    public const string DaysLeft = "id:rw.quests.mod.days-left";
    public const string LastDay = "id:rw.quests.mod.last-day";
    public const string ModDone = "id:rw.quests.mod.done";
    public const string ModFailed = "id:rw.quests.mod.failed";
    public const string ModExpired = "id:rw.quests.mod.expired";
    public const string GivenBy = "id:rw.quests.mod.given-by";
    public const string GivenByIn = "id:rw.quests.mod.given-by-in";
    public const string GivenByOn = "id:rw.quests.mod.given-by-on";
    public const string GivenIn = "id:rw.quests.mod.given-in";
    public const string GivenOn = "id:rw.quests.mod.given-on";
    public const string Destination = "id:rw.quests.mod.destination";
    public const string Reward = "id:rw.quests.mod.reward";
    public const string Paid = "id:rw.quests.mod.paid";

    /// <summary>The name of a group as the screen heads it.</summary>
    public static string Group(QuestGroup group) => group switch
    {
        QuestGroup.Tasks => Tasks,
        QuestGroup.Rumours => Rumours,
        QuestGroup.RewardsWaiting => Waiting,
        _ => Done,
    };
}

/// <summary>
/// A paragraph of an entry's page: a heading (where it was heard; null: none) and its date (null: none) over its words; a dim one is
/// older (a mod's earlier journal entry). The date is apart from the heading so the screen can set it smaller and softer.
/// </summary>
public sealed record QuestParagraph(string? Heading, string Text, bool Dim = false, string? Date = null);

/// <summary>
/// One quest of the quest screen's list: its group, its title, the page shown when it is chosen, and whether the game let it lapse
/// (decision QUESTS-Q15: in Done, its line greyed with the word "lapsed").
/// </summary>
public sealed record QuestRow(QuestGroup Group, string Title, IReadOnlyList<QuestParagraph> Page, bool Lapsed = false);

/// <summary>A started quest of a mod loaded now, as the quest screen shows it: the mod's name, the quest's title and journal texts in the language played.</summary>
/// <param name="Entries">The journal entries' texts by entry name (an entry with no text: the name is shown).</param>
public sealed record ModQuestShown(string ModName, string Id, string Title, ModQuest Progress, IReadOnlyDictionary<string, string> Entries)
{
    /// <summary>Its giver, destination and reward in words, or null: it has none (docs/MODS.md "Quest details").</summary>
    public ModQuestDetailsShown? Details { get; init; }
}

/// <summary>The details of a mod's quest as its page names them, in the language played; a part the quest does not have is null.</summary>
/// <param name="Giver">Who gave it.</param>
/// <param name="From">Where: a place, or "the road near ..." when <paramref name="OnRoad"/>.</param>
/// <param name="Destination">Where it leads.</param>
/// <param name="Reward">What it promises.</param>
/// <param name="RewardHidden">The mod does not want the promised reward told; what was paid is told all the same.</param>
public sealed record ModQuestDetailsShown(string? Giver, string? From, bool OnRoad, string? Destination, string? Reward, bool RewardHidden)
{
    /// <summary>The details of a started quest, or null when it keeps none.</summary>
    public static ModQuestDetailsShown? Of(QuestDeclaration quest, ModQuest progress, QuestSpeech speech)
    {
        ArgumentNullException.ThrowIfNull(quest);
        ArgumentNullException.ThrowIfNull(progress);
        return progress.Details is not { } details ? null
            : new ModQuestDetailsShown(QuestWords.GiverName(quest, details, speech), QuestWords.FromName(details, speech),
                details.OnRoad, QuestWords.DestinationName(details, speech),
                QuestWords.RewardList(quest, details, speech), quest.Reward?.Hidden == true);
    }
}

/// <summary>What the quest screen's model reads: the game's journal, the mods' quests, and the words to name them with.</summary>
public sealed class QuestsSources
{
    /// <summary>The game's journal (null: none, nothing heard yet).</summary>
    public QuestJournal? Journal { get; init; }

    /// <summary>The game's hour now (<see cref="ModStates.HourNumber"/>): a mod quest's days left.</summary>
    public int Now { get; init; }

    /// <summary>The started quests of the mods loaded now (a mod not loaded now is not listed).</summary>
    public IReadOnlyList<ModQuestShown> ModQuests { get; init; } = [];

    /// <summary>A text's words by its key (a language pack's when one is loaded).</summary>
    public required Func<GameText, string> Words { get; init; }

    /// <summary>A place's name as the screens show it.</summary>
    public required Func<string?, int, string> PlaceName { get; init; }

    /// <summary>An item's name as the screens show it.</summary>
    public required Func<int, string> ItemName { get; init; }

    /// <summary>A month's name (0..11).</summary>
    public required Func<int, string> MonthName { get; init; }

    /// <summary>A card telling's words in the language played (the recorder's <c>Words</c>).</summary>
    public required Func<QuestTelling, string> TellingWords { get; init; }

    /// <summary>A $-word's value in the language played.</summary>
    public required Func<TellingValue, string> ValueWords { get; init; }
}

/// <summary>
/// The quest screen's model (docs/QUESTS.md): the list in its four groups (Tasks, Rumours, Rewards waiting, Done; decision QUESTS-2), the
/// game's quests and the mods' mixed with the mod's name on each line (QUESTS-Q9), newest first in each group, and each line's page: the
/// tellings newest first, each under where and when it was heard; a mod quest's status, current journal entry and older ones dimmed. It
/// reads the journal and the mods' quests and writes nothing.
/// </summary>
// Not in the original: the 1.3 quest screen.
public static class QuestsModel
{
    /// <summary>The rows of the list, in group order, newest first within a group.</summary>
    public static IReadOnlyList<QuestRow> Rows(QuestsSources sources)
    {
        ArgumentNullException.ThrowIfNull(sources);
        var rows = new List<(QuestRow Row, int Hour)>();
        foreach (var entry in sources.Journal?.Entries ?? [])
        {
            rows.Add((new QuestRow(entry.Group, Title(entry, sources), Page(entry, sources), entry.Ending != QuestEnding.None), entry.LastHour));
        }
        foreach (var quest in sources.ModQuests)
        {
            var status = quest.Progress.StatusAt(sources.Now);
            // done with its reward not collected: where the game's own waiting rewards are (not when the mod keeps the reward to itself)
            var waits = status == QuestStatus.Done && quest.Details is { Reward: not null, RewardHidden: false } && !quest.Progress.Details!.Paid;
            var group = status == QuestStatus.Active ? QuestGroup.Tasks : waits ? QuestGroup.RewardsWaiting : QuestGroup.Done;
            var title = sources.Words(GameText.Of(QuestsTexts.ModEntry, ("title", quest.Title), ("mod", quest.ModName)));
            rows.Add((new QuestRow(group, title, ModPage(quest, status, sources)), quest.Progress.StartHour));
        }
        return [.. rows.OrderBy(r => r.Row.Group).ThenByDescending(r => r.Hour).Select(r => r.Row)];
    }

    /// <summary>An entry's line in the list, in the screen's words (a name from the cards' own values where a telling has one).</summary>
    public static string Title(JournalEntry entry, QuestsSources sources)
    {
        ArgumentNullException.ThrowIfNull(entry);
        ArgumentNullException.ThrowIfNull(sources);
        string W(string id, params (string, object)[] args) => sources.Words(GameText.Of(id, args));
        var giver = entry.Subject.Giver >= 0 ? sources.PlaceName(entry.Subject.Land, entry.Subject.Giver) : "";
        return entry.Kind switch
        {
            // the knight's name is the offer card's $NamedTwoName (the castle's own made-up name)
            QuestKind.RobberKnight => Value(entry, "NamedTwoName", sources) is { Length: > 0 } knight
                ? W(QuestsTexts.RobberKnight, ("name", knight), ("place", giver))
                : W(QuestsTexts.RobberKnightUnnamed, ("place", giver)),
            QuestKind.Errand => Value(entry, "ItemName", sources) is { Length: > 0 } item
                ? W(QuestsTexts.Errand, ("item", item))
                : W(QuestsTexts.ErrandUnnamed, ("place", giver)),
            QuestKind.Dragon => W(QuestsTexts.Dragon),
            QuestKind.Mine => W(QuestsTexts.Mine),
            QuestKind.Sabbat => W(QuestsTexts.Sabbat),
            QuestKind.Politics => Value(entry, "LocName", sources) is { Length: > 0 } city
                ? W(QuestsTexts.Politics, ("city", city))
                : W(QuestsTexts.PoliticsUnnamed),
            _ => W(QuestsTexts.WildHunt),
        };
    }

    // a $-word's value in the newest telling that has it, in the language played (null: none has it)
    private static string? Value(JournalEntry entry, string name, QuestsSources sources)
    {
        for (var i = entry.Tellings.Count - 1; i >= 0; i--)
        {
            if (entry.Tellings[i].Values.TryGetValue(name, out var value))
            {
                return sources.ValueWords(value);
            }
        }
        return null;
    }

    /// <summary>An entry's page: how the game ended it (when it did), then its tellings newest first under where and when each was heard.</summary>
    public static IReadOnlyList<QuestParagraph> Page(JournalEntry entry, QuestsSources sources)
    {
        ArgumentNullException.ThrowIfNull(entry);
        ArgumentNullException.ThrowIfNull(sources);
        var page = new List<QuestParagraph>();
        if (entry.Ending != QuestEnding.None)
        {
            page.Add(new QuestParagraph(null, sources.Words(GameText.Of(entry.Ending switch
            {
                QuestEnding.TaskLapsed => QuestsTexts.TaskLapsed,
                QuestEnding.RewardLapsed => QuestsTexts.RewardLapsed,
                _ => QuestsTexts.RumourLapsed,
            }))));
        }
        for (var i = entry.Tellings.Count - 1; i >= 0; i--)
        {
            var telling = entry.Tellings[i];
            var words = telling.IsPlain
                ? sources.Words(GameText.Of(QuestsTexts.RewardWaits, ("item", sources.ItemName(telling.PlainItem)), ("place", sources.PlaceName(telling.Land, telling.PlainPlace))))
                : sources.TellingWords(telling);
            page.Add(new QuestParagraph(Heading(telling, sources), words, Date: DateWords(telling.Hour, sources)));
        }
        return page;
    }

    // where a telling was heard: "Heard in Erfurt", "Heard on the road", "Recovered from the saved game" (its date is a part of its own)
    private static string Heading(QuestTelling telling, QuestsSources sources)
    {
        if (telling.Recovered)
        {
            return sources.Words(GameText.Of(QuestsTexts.Recovered));
        }
        return telling.At >= 0
            ? sources.Words(GameText.Of(QuestsTexts.HeardIn, ("place", sources.PlaceName(telling.Land, telling.At))))
            : sources.Words(GameText.Of(QuestsTexts.HeardOnTheRoad));
    }

    /// <summary>An hour number's date in words: "12 March 1403" (the day of the month as the game counts it).</summary>
    public static string DateWords(int hour, QuestsSources sources)
    {
        ArgumentNullException.ThrowIfNull(sources);
        var day = hour / GameDate.HoursPerDay;
        var year = day / GameDate.DaysPerYear;
        var dayOfYear = day % GameDate.DaysPerYear;
        return sources.Words(GameText.Of(QuestsTexts.Date, ("day", Quests.DayOfMonth(dayOfYear)), ("month", sources.MonthName(Quests.MonthOf(dayOfYear))), ("year", year)));
    }

    // a mod quest's page: its days left or its end, its current journal entry, the older ones dimmed (newest first)
    private static List<QuestParagraph> ModPage(ModQuestShown quest, QuestStatus status, QuestsSources sources)
    {
        var page = new List<QuestParagraph>();
        string W(string id, params (string, object)[] args) => sources.Words(GameText.Of(id, args));
        var line = status switch
        {
            QuestStatus.Active when quest.Progress.DeadlineHour is { } deadline =>
                (deadline - sources.Now + GameDate.HoursPerDay - 1) / GameDate.HoursPerDay is var days and > 1
                    ? W(QuestsTexts.DaysLeft, ("count", days))
                    : W(QuestsTexts.LastDay),
            QuestStatus.Done => W(QuestsTexts.ModDone),
            QuestStatus.Failed => W(QuestsTexts.ModFailed),
            QuestStatus.Expired => W(QuestsTexts.ModExpired),
            _ => null,
        };
        AddDetails(page, quest, status, sources);
        if (line is not null)
        {
            page.Add(new QuestParagraph(null, line));
        }
        var entries = quest.Progress.Entries;
        for (var i = entries.Count - 1; i >= 0; i--)
        {
            page.Add(new QuestParagraph(null, quest.Entries.GetValueOrDefault(entries[i]) ?? entries[i], Dim: i < entries.Count - 1));
        }
        return page;
    }

    // who gave a mod's quest, where and when; then where it leads and what it promises, a line each. A quest without details has none
    //   of them, and its page is as it was before there were any
    private static void AddDetails(List<QuestParagraph> page, ModQuestShown quest, QuestStatus status, QuestsSources sources)
    {
        if (quest.Details is not { } details)
        {
            return;
        }
        string W(string id, params (string, object)[] args) => sources.Words(GameText.Of(id, args));
        var given = (details.Giver, details.From) switch
        {
            ({ } giver, { } place) => details.OnRoad ? W(QuestsTexts.GivenByOn, ("giver", giver), ("road", place)) : W(QuestsTexts.GivenByIn, ("giver", giver), ("place", place)),
            ({ } giver, null) => W(QuestsTexts.GivenBy, ("giver", giver)),
            (null, { } place) => details.OnRoad ? W(QuestsTexts.GivenOn, ("road", place)) : W(QuestsTexts.GivenIn, ("place", place)),
            _ => null,
        };
        var lines = new List<string>();
        if (details.Destination is { } destination)
        {
            lines.Add(W(QuestsTexts.Destination, ("place", destination)));
        }
        if (details.Reward is { } reward)
        {
            if (quest.Progress.Details is { Paid: true })
            {
                lines.Add(W(QuestsTexts.Paid, ("reward", reward)));
            }
            else if (!details.RewardHidden && status is (QuestStatus.Active or QuestStatus.Done))
            {
                // a failed or expired quest pays nothing: its promise is not told any more
                lines.Add(W(QuestsTexts.Reward, ("reward", reward)));
            }
        }
        if (given is not null)
        {
            page.Add(new QuestParagraph(given, "", Date: DateWords(quest.Progress.StartHour, sources)));
        }
        if (lines.Count > 0)
        {
            page.Add(new QuestParagraph(null, string.Join('\n', lines)));
        }
    }
}
