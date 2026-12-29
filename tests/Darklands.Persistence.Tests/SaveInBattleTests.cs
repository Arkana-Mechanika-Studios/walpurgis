using System.Text.Json.Nodes;
using Darklands.Core;
using Darklands.Core.Battles;
using Darklands.Core.Characters;
using Darklands.Core.Events;
using Darklands.Core.Randomness;
using Darklands.Core.Time;
using Darklands.Core.World;

namespace Darklands.Persistence.Tests;

/// <summary>
/// The companion file of a game saved in a battle. While a battle runs the event table is the battle's own, and the game's events wait in
/// the work file (<see cref="EventLog.Shutdown"/>): whatever is written beside the .SAV has to be read from there, not from the empty table.
/// </summary>
public sealed class SaveInBattleTests
{
    private const string Place = "old-mill:mill", Potion = "old-mill:draught";

    // the first number after the game's formulae (NewPotions.FirstFormula), on the game's potion 95
    private static readonly SavedNewPotion Draught = new(Potion, 66, 95);

    private static readonly QuestSubject Knight = new(3, 2, 1, 10, 5), Errand = new(10, 3, 1, 6, 9), Dragon = new(5, 2), Mine = new(12, 3), Hunt = new(7, -1);

    // ---- the quest journal ----

    /// <summary>A save in a battle leaves every open quest open, in the file and in the game that goes on.</summary>
    [Fact]
    public void ASaveInABattleLeavesTheOpenQuestsOpen()
    {
        var state = WithQuests();
        var before = Groups(state);
        Assert.Equal([QuestGroup.Tasks, QuestGroup.RewardsWaiting, QuestGroup.Rumours, QuestGroup.Rumours, QuestGroup.Tasks], before);
        var folder = new SaveFolder(TempCopies.Create("battle-journal"));
        state.Events.Shutdown();

        var name = folder.Save(state, "in battle", true, true, NewBattle());

        Assert.Equal(before, Groups(state));
        var loaded = folder.Load(name, NoGameData.Instance);
        Assert.Null(loaded.Mods.Problem);
        Assert.Equal(before, Groups(loaded.State));
        // and the battle ends as ever
        state.Events.Reload();
        QuestJournals.Of(state).Follow(state);
        Assert.Equal(before, Groups(state));
    }

    /// <summary>The quest screen brings the groups up to the game's records (<see cref="QuestJournal.Follow"/>): in a battle too, by the records that wait.</summary>
    [Fact]
    public void TheQuestScreenInABattleLeavesTheOpenQuestsOpen()
    {
        var state = WithQuests();
        var before = Groups(state);
        state.Events.Shutdown();
        // an event of the battle's own, a prayer's
        state.Events.Create(0, -1, 0, EventKinds.AttributeBoost, 1, 5, 0, 24, 0, 0);
        QuestJournals.Of(state).Follow(state);
        Assert.Equal(before, Groups(state));
        Assert.Single(state.Events.All());
    }

    /// <summary>
    /// A game rc2 saved in a battle has every quest among the done ones. Loaded, the entries whose own record is still in the game are open
    /// again; those truly done stay done, though a like quest runs now: the party has not heard of that one.
    /// </summary>
    [Fact]
    public void QuestsAnEarlierVersionClosedInABattleAreOpenedAgain()
    {
        var state = WithQuests();
        var before = Groups(state);
        var journal = QuestJournals.Of(state);
        // truly done: another knight's task, and the trouble at a mine where new trouble began after the party was last told
        journal.Heard(QuestKind.RobberKnight, Knight with { Owner = 11 }, journal.Entries[0].Tellings[0]);
        journal.Heard(QuestKind.Mine, new QuestSubject(12, 0), journal.Entries[0].Tellings[0]);
        state.Events[state.Events.Create(-2, 0, 0, EventKinds.Quest, 0, 0, 0, 2000, 0, 12)]!.Created = Today.AddHours(30);
        journal.Entries.ForEach(e => e.Group = QuestGroup.Done);
        var folder = new SaveFolder(TempCopies.Create("battle-repair"));

        var loaded = folder.Load(folder.Save(state, "after rc2", true, true), NoGameData.Instance);

        Assert.Equal([.. before, QuestGroup.Done, QuestGroup.Done], Groups(loaded.State));
        Assert.Contains(loaded.Mods.Notes, n => n.Contains("5 quest(s)", StringComparison.Ordinal));
    }

    /// <summary>A reward that lapsed names no target, so it may have been another task's: nothing is opened for it.</summary>
    [Fact]
    public void ALapsedRewardOpensNothing()
    {
        var state = WithQuests();
        state.Events.All().Single(e => e.Event.Kind == EventKinds.ResolvedQuest).Event.Data2 = 0;
        var journal = QuestJournals.Of(state);
        journal.Entries[1].Group = QuestGroup.Done;
        Assert.Equal((0, QuestGroup.Done), (journal.Reopen(state), journal.Entries[1].Group));
    }

    // ---- the mods' new places and potions ----

    /// <summary>What happened at a mod's new place is in the companion file, and a brew of a mod's potion in the .SAV as its base's, in a battle as outside one.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void EventsAtNewPlacesAndBrewsOfNewPotionsAreKept(bool inBattle)
    {
        var state = Game(withPlace: true);
        var mill = state.Locations.Count - 1;
        state.Events.Put(2, Event(EventKinds.Hostile, 1));
        state.Events.Put(4, Event(EventKinds.Hostile, mill));
        state.Events.Put(5, Event(EventKinds.Brew, mill, type: 67));
        state.Events.Put(8, Event(EventKinds.Brew, 1, type: 68));
        var folder = new SaveFolder(TempCopies.Create("battle-places"))
        {
            Mods = new SaveMods { Active = [new ModMark("old-mill", "Old Mill", "1.0.0")], NewPotions = [Draught], NewPlaces = [Mill] },
        };
        if (inBattle)
        {
            state.Events.Shutdown();
        }

        var name = folder.Save(state, "at the mill", true, true, inBattle ? NewBattle() : null);

        // the .SAV: the game's own places only, and only formulae the 1992 game has
        var saved = SaveFile.Parse(File.ReadAllBytes(Path.Combine(folder.Path, name.ToUpperInvariant()))).Events.Select(r => EventRecords.Read(r)).Select(e => (e.Kind, e.Location, e.Type));
        Assert.Equal([(EventKinds.Hostile, 1, 0), (EventKinds.Brew, 1, 2)], saved);
        var file = JsonNode.Parse(File.ReadAllText(Path.Combine(folder.Path, ModdedSaves.CompanionOf(name))))!;
        Assert.Equal((1, Potion, 3), ((int)file["brews"]![0]!["event"]!, (string?)file["brews"]![0]!["potion"], (int)file["brews"]![0]!["grade"]!));
        var there = file["newPlaces"]!["places"]![Place]!;
        Assert.Equal([EventKinds.Hostile, EventKinds.Brew], there["events"]!.AsArray().Select(e => EventRecords.Read(Convert.FromHexString((string)e!)).Kind));
        Assert.Equal(Potion, (string?)there["brews"]![0]!["potion"]);
        // the game that goes on has its own numbers again
        if (inBattle)
        {
            Assert.Empty(state.Events.All());
            state.Events.Reload();
        }
        Assert.Equal([0, 0, 67, 68], state.Events.All().Select(e => e.Event.Type));
    }

    // ---- made-up games ----

    private static readonly NewPlace Mill = new(Place, "mill", "Old Mill", 12, 40, 50, 1, 100);

    private static List<QuestGroup> Groups(GameState state) => [.. QuestJournals.Of(state).Entries.Select(e => e.Group)];

    private static Battle NewBattle() => new(new CombatTables(new byte[CombatTables.Length], new byte[16]), new MscRandom(1));

    private static TimedEvent Event(int kind, int location, int type = 0) => new()
    {
        Kind = kind, Location = location, Type = type, Created = Today, Start = Today, End = Today.AddHours(240),
    };

    private static readonly GameDate Today = new(9, 3, 4, 1401);

    private static GameState Game(bool withPlace = false)
    {
        var state = new GameState(new MscRandom(99)) { Party = DefaultParty.Create(5, QuickstartTestNames.All), Date = Today };
        state.Roster.Reset(state.Party);
        for (var i = 0; i < (withPlace ? Location.GameCount : 4); i++)
        {
            state.Locations.Add(new Location { Index = i, Name = "Place" + i, X = 10 * i % 300, Y = 20 });
        }
        if (withPlace)
        {
            NewPlaces.LayOn(state.Locations, [Mill]);
        }
        state.CurrentLocation = 0;
        return state;
    }

    /// <summary>A game with an open quest of every kind the journal follows by its records: a task, a waiting reward, a dragon, a mine and the Wild Hunt.</summary>
    private static GameState WithQuests()
    {
        var state = Game();
        var log = state.Events;
        log.Create(10, 2, 0x5F, EventKinds.Quest, 5, 1, 0, 9998, 0, 3);
        log[log.Create(6, 1, 0x5F, EventKinds.ResolvedQuest, 0, 9, 0, EventLog.OneYear, 0, 10)]!.Data2 = 3;
        log.Create(-2, 2, 0, EventKinds.Quest, 0, 0, 0, EventLog.UntilEndOf1499, 0, 5);
        log.Create(-2, 3, 0, EventKinds.Quest, 0, 0, 0, 2000, 0, 12);
        log.Create(-2, 1, 0, EventKinds.Quest, 0, 0, 0, 500, 0, 7);
        var journal = QuestJournals.Of(state);
        foreach (var (kind, subject) in new[]
        {
            (QuestKind.RobberKnight, Knight), (QuestKind.Errand, Errand), (QuestKind.Dragon, Dragon), (QuestKind.Mine, Mine), (QuestKind.WildHunt, Hunt),
        })
        {
            journal.Heard(kind, subject, new QuestTelling { Hour = ModStates.HourNumber(Today), At = 1, Card = "$Test", Block = 1, Text = "Told." });
        }
        journal.Follow(state);
        return state;
    }
}
