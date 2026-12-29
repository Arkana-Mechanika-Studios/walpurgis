using Darklands.Core.Events;

namespace Darklands.Core;

/// <summary>
/// Which card blocks tell the party of a quest, and of which one (docs/QUESTS.md; the build plan's section 1). Almost every block is
/// none: <see cref="Classify"/> answers null for it at once. The others:
/// <list type="bullet">
/// <item>the robber knight: the offer card's texts by giver (0..8) and the castle's place (14), <c>$Raubi00</c>;</item>
/// <item>the errand: the commission's text, <c>$McGuf12</c>;</item>
/// <item>the dragon: its tidings (0..8) and the texts after its death (11..15), <c>$Drago00</c>; the travellers' news, <c>$Affai00</c> 5;</item>
/// <item>the mine: the travellers' news, <c>$Affai00</c> 17, and the miners' story at the mine, <c>$MineS00</c>;</item>
/// <item>the city's unrest: the travellers' news only, <c>$Affai00</c> 4 (decision QUESTS-Q19);</item>
/// <item>the Wild Hunt: its scenes, <c>$WildH00</c>, <c>$WildH01</c>, <c>$Rando00</c>, once its quest exists (QUESTS-Q18);</item>
/// <item>the witches' sabbat: any block (a mod's too) that names the planned sabbat's place or night (<c>$SabbatLocation</c>, <c>$SabbatTime</c>).</item>
/// </list>
/// Town trouble is never a quest (QUESTS-Q7).
/// </summary>
/// <remarks>New code (no original). It reads the game state and the event log through <see cref="EventLog.All"/> only: nothing changes.</remarks>
public static class QuestTellings
{
    /// <summary>The robber knight's offer card, and its blocks that tell the task.</summary>
    public const string RobberKnightOffer = "$RAUBI00";

    /// <summary>The block of the offer card that says where the castle is.</summary>
    public const int RobberKnightPlaceBlock = 14;

    /// <summary>The errand's commission card.</summary>
    public const string ErrandOffer = "$MCGUF12";

    private const string DragonTidings = "$DRAGO00";
    private const string TravellersNews = "$AFFAI00";
    private const string MineStory = "$MINES00";

    // the travellers' news blocks: the city's unrest, the dragon, the mine
    private const int NewsOfUnrest = 4;
    private const int NewsOfDragon = 5;
    private const int NewsOfMine = 17;

    // the miners' shacks' menu block (option lines only)
    private const int MineMenuBlock = 5;

    private static readonly string[] WildHuntScenes = ["$WILDH00", "$WILDH01", "$RANDO00"];

    private const int WildHuntTag = 7;
    private const int RobberKnightTag = 3;
    private const int ErrandTag = 10;

    /// <summary>The two $-words that name the planned sabbat's place and night.</summary>
    private static readonly string[] SabbatWords = ["$SabbatLocation", "$SabbatTime"];

    /// <summary>
    /// The quest that block <paramref name="block"/> of card <paramref name="card"/> tells of, or null (almost every block).
    /// </summary>
    /// <param name="card">The card's message file name, as the screen loaded it ("$Raubi00"; any letter case).</param>
    /// <param name="block">The block's number.</param>
    /// <param name="original">The block's own words before its $-words are filled in (the file's bytes, read as text).</param>
    /// <param name="state">The game.</param>
    /// <param name="location">The card's place variable ($LocName): the castle, the errand's site, the city of the news.</param>
    public static (QuestKind Kind, QuestSubject Subject)? Classify(string card, int block, string original, GameState state, int location)
    {
        ArgumentNullException.ThrowIfNull(state);
        // the numbers are of the land the party is in
        return Told(card, block, original, state, location) is var (kind, subject) ? (kind, subject with { Land = state.Data.Map?.FullName }) : null;
    }

    private static (QuestKind Kind, QuestSubject Subject)? Told(string card, int block, string original, GameState state, int location)
    {
        var name = (card ?? "").ToUpperInvariant();
        var here = state.CurrentLocation;
        if (name == RobberKnightOffer && (block is >= 0 and <= 8 || block == RobberKnightPlaceBlock))
        {
            // the quest this offer started: about the castle, given here (the newest when the same giver asked twice)
            return Task(state, RobberKnightTag, location, here) is { } quest
                ? (QuestKind.RobberKnight, new QuestSubject(RobberKnightTag, location, here, quest.Owner, quest.Type))
                : null;
        }
        if (name == ErrandOffer)
        {
            return Task(state, ErrandTag, location, here) is { } quest
                ? (QuestKind.Errand, new QuestSubject(ErrandTag, location, here, quest.Owner, quest.Type))
                : null;
        }
        if (name == DragonTidings && (block is >= 0 and <= 8 || block is >= 11 and <= 15))
        {
            // after the dragon's death its quest is gone: the lair is where the party stands
            var lair = QuestRecords.Quest(Events(state), Rules.Quests.Dragon, -1)?.Location ?? here;
            return (QuestKind.Dragon, new QuestSubject(Rules.Quests.Dragon, lair));
        }
        if (name == TravellersNews)
        {
            switch (block)
            {
                case NewsOfUnrest:
                    return (QuestKind.Politics, new QuestSubject(Rules.Quests.Politics, location));
                case NewsOfDragon when QuestRecords.Quest(Events(state), Rules.Quests.Dragon, -1) is { } dragon:
                    return (QuestKind.Dragon, new QuestSubject(Rules.Quests.Dragon, dragon.Location));
                case NewsOfMine when QuestRecords.Quest(Events(state), Rules.Quests.Mine, -1) is { } mine:
                    return (QuestKind.Mine, new QuestSubject(Rules.Quests.Mine, mine.Location));
            }
        }
        if (name == MineStory && block != MineMenuBlock && QuestRecords.Quest(Events(state), Rules.Quests.Mine, here) is not null)
        {
            return (QuestKind.Mine, new QuestSubject(Rules.Quests.Mine, here));
        }
        if (WildHuntScenes.Contains(name) && QuestRecords.Quest(Events(state), WildHuntTag, -1) is { } hunt)
        {
            return (QuestKind.WildHunt, new QuestSubject(WildHuntTag, hunt.Location));
        }
        if (NamesTheSabbat(original) && QuestRecords.PlannedSabbat(Events(state)) is var (site, night))
        {
            return (QuestKind.Sabbat, new QuestSubject(Rules.Quests.Sabbat, site, Day: night.DayOfYear, Year: night.Year));
        }
        return null;
    }

    /// <summary>Whether a block's own words name the planned sabbat's place or night.</summary>
    public static bool NamesTheSabbat(string original) =>
        original is not null && SabbatWords.Any(w => original.Contains(w, StringComparison.Ordinal));

    // the newest quest of the tag about the target given at the giver's place (by its creation date; a slot freed earlier may be reused)
    private static TimedEvent? Task(GameState state, int tag, int target, int giver) =>
        Events(state).OrderBy(e => ModStates.HourNumber(e.Created))
            .LastOrDefault(e => e.Kind == EventKinds.Quest && e.Tag == tag && e.Location == target && e.Value == giver);

    private static IEnumerable<TimedEvent> Events(GameState state) => state.Events.All().Select(e => e.Event);
}
