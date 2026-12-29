using System.Text.Json.Nodes;
using Darklands.Core;
using Darklands.Core.Characters;
using Darklands.Core.Events;
using Darklands.Core.Randomness;
using Darklands.Core.Time;
using Darklands.Core.World;

namespace Darklands.Persistence.Tests;

/// <summary>
/// The quest journal in the companion file (decisions QUESTS-2, QUESTS-Q11): its JSON round trip and limits, a newer version ignored, a
/// journal-only file written for a game without mods and never marked as modded, deleted with its save, copied by the rules copy,
/// removed when a later save of that name has neither; the groups following the game's own records (QUESTS-Q15).
/// </summary>
public sealed class QuestJournalSaveTests
{
    private static GameState Game()
    {
        var state = new GameState(new MscRandom(99)) { Party = DefaultParty.Create(5, QuickstartTestNames.All), Date = new GameDate(9, 3, 4, 1401) };
        state.Roster.Reset(state.Party);
        for (var i = 0; i < 4; i++)
        {
            state.Locations.Add(new Location { Index = i, Name = "Place" + i, X = 10 * i, Y = 20 });
        }
        state.CurrentLocation = 0;
        return state;
    }

    // a telling as the card screen records one (its words are made up: no game text in the tests' sources)
    private static QuestTelling Telling(string text, int hour = 100, string card = "$Raubi00", int block = 1) => new()
    {
        Hour = hour,
        At = 1,
        Card = card,
        Block = block,
        Text = text,
        Language = "",
        Conditions = [true, false],
        Values = new Dictionary<string, TellingValue>(StringComparer.Ordinal)
        {
            ["PlaceName"] = new("Place1", [new TellingPart("Place1", "loc:001.name")]),
            ["Direction"] = new("north", [new TellingPart("north", "exe:290E:0001"), new TellingPart(" of here")]),
        },
    };

    private static readonly QuestSubject Knight = new(3, 2, 1, 10, 5);

    [Fact]
    public void TheJournalComesBackFromItsJsonAsItWas()
    {
        var journal = new QuestJournal();
        var entry = journal.Heard(QuestKind.RobberKnight, Knight, Telling("first words"));
        journal.Heard(QuestKind.RobberKnight, Knight, Telling("place words", block: 14));
        entry.Until = 1234;
        var sabbat = journal.Heard(QuestKind.Sabbat, new QuestSubject(1, 3, Day: 145, Year: 1402), Telling("a night", card: "$Witch00", block: 3));
        sabbat.Group = QuestGroup.Done;
        var plain = journal.Heard(QuestKind.Errand, new QuestSubject(10, 2, 1, 6, 9), new QuestTelling { Hour = 5, At = 1, PlainItem = 0x89, PlainPlace = 1, Recovered = true });
        plain.Group = QuestGroup.RewardsWaiting;
        plain.Ending = QuestEnding.RewardLapsed;
        var notes = new List<string>();
        var back = QuestJournalSaves.FromJson(JsonNode.Parse(QuestJournalSaves.ToJson(journal).ToJsonString()), notes)!;
        Assert.Empty(notes);
        Assert.Equal(3, back.Entries.Count);
        var knight = back.Entries[0];
        Assert.Equal(QuestKind.RobberKnight, knight.Kind);
        Assert.Equal(Knight, knight.Subject);
        Assert.Equal(1234, knight.Until);
        Assert.Equal(["first words", "place words"], knight.Tellings.Select(t => t.Text));
        var first = knight.Tellings[0];
        Assert.Equal(("$Raubi00", 1, 1, 100), (first.Card, first.Block, first.At, first.Hour));
        Assert.Equal([true, false], first.Conditions);
        Assert.Equal("Place1", first.Values["PlaceName"].Shown);
        Assert.Equal([new TellingPart("north", "exe:290E:0001"), new TellingPart(" of here")], first.Values["Direction"].Parts);
        Assert.Equal(new QuestSubject(1, 3, Day: 145, Year: 1402), back.Entries[1].Subject);
        Assert.Equal(QuestGroup.Done, back.Entries[1].Group);
        var recovered = back.Entries[2].Tellings.Single();
        Assert.True(recovered.IsPlain);
        Assert.True(recovered.Recovered);
        Assert.Equal((0x89, 1), (recovered.PlainItem, recovered.PlainPlace));
        Assert.Equal((QuestGroup.RewardsWaiting, QuestEnding.RewardLapsed), (back.Entries[2].Group, back.Entries[2].Ending));
    }

    [Fact]
    public void ARepeatedBlockIsNotAddedAgainAndTheLimitsHold()
    {
        var journal = new QuestJournal();
        var entry = journal.Heard(QuestKind.RobberKnight, Knight, Telling("words"));
        journal.Heard(QuestKind.RobberKnight, Knight, Telling("words", hour: 101));
        Assert.Single(entry.Tellings);
        for (var i = 0; i < JournalEntry.MaxTellings + 5; i++)
        {
            journal.Heard(QuestKind.RobberKnight, Knight, Telling("words " + i));
        }
        Assert.Equal(JournalEntry.MaxTellings, entry.Tellings.Count);
        Assert.Equal("words " + (JournalEntry.MaxTellings + 4), entry.Tellings[^1].Text);
        // beyond the most entries the oldest Done goes first
        var done = journal.Heard(QuestKind.Politics, new QuestSubject(2, 0), Telling("unrest"));
        done.Group = QuestGroup.Done;
        // the knight's entry and the Done one, then as many as fill the journal
        for (var i = 0; i < QuestJournal.MaxEntries - 2; i++)
        {
            journal.Heard(QuestKind.Politics, new QuestSubject(2, 100 + i), Telling("unrest " + i));
        }
        Assert.Equal(QuestJournal.MaxEntries, journal.Entries.Count);
        Assert.Contains(done, journal.Entries);
        journal.Heard(QuestKind.Politics, new QuestSubject(2, 9999), Telling("one more"));
        Assert.Equal(QuestJournal.MaxEntries, journal.Entries.Count);
        Assert.DoesNotContain(done, journal.Entries);
        Assert.Contains(entry, journal.Entries);
    }

    [Fact]
    public void ANewerJournalIsIgnoredWithANote()
    {
        var notes = new List<string>();
        Assert.Null(QuestJournalSaves.FromJson(JsonNode.Parse("""{ "version": 99, "entries": [] }"""), notes));
        Assert.Contains(notes, n => n.Contains("newer version", StringComparison.Ordinal));
        notes.Clear();
        var journal = QuestJournalSaves.FromJson(JsonNode.Parse("""{ "version": 1, "entries": [ { "kind": "unknown" }, { "kind": "mine", "subject": { "tag": 12, "place": 2 } } ] }"""), notes)!;
        Assert.Single(journal.Entries);
        Assert.Single(notes);
    }

    [Fact]
    public void AGameWithoutModsButWithAJournalWritesACompanionFileTheLoadScreenDoesNotMark()
    {
        var path = TempCopies.Create("quest-journal");
        var folder = new SaveFolder(path);
        var state = Game();
        // no journal: no companion file, as before
        var plain = folder.Save(state, "plain", true, true);
        Assert.False(File.Exists(Path.Combine(path, ModdedSaves.CompanionOf(plain))));
        QuestJournals.Of(state).Heard(QuestKind.Mine, new QuestSubject(12, 2), Telling("trouble", card: "$Affai00", block: 17));
        var name = folder.Save(state, "with journal", true, true);
        var companion = Path.Combine(path, ModdedSaves.CompanionOf(name));
        Assert.True(File.Exists(companion));
        var file = (JsonObject)JsonNode.Parse(File.ReadAllText(companion))!;
        Assert.False((bool)file["modded"]!);
        Assert.Empty((JsonArray)file["mods"]!);
        Assert.Empty((JsonArray)file["playedWith"]!);
        Assert.NotNull(file["journal"]);
        Assert.False(folder.IsModded(name));
        // it loads back with the game
        var loaded = folder.Load(name, NoGameData.Instance);
        Assert.Null(loaded.Mods.Problem);
        Assert.Equal("trouble", QuestJournals.Find(loaded.State)!.Entries.Single().Tellings.Single().Text);
        // the rules copy holds it too
        var copy = folder.SaveCopy(state, "copy", true, true, new DateTime(2026, 12, 20, 10, 0, 0));
        Assert.True(File.Exists(Path.Combine(path, SaveFolder.CopiesFolder, ModdedSaves.CompanionOf(copy))));
        // deleted with its save
        Assert.True(folder.Delete(name, playing: null));
        Assert.False(File.Exists(companion));
    }

    [Fact]
    public void AnEmptiedJournalLeavesNoCompanionFileBehind()
    {
        var path = TempCopies.Create("quest-journal");
        var state = Game();
        QuestJournals.Of(state).Heard(QuestKind.Mine, new QuestSubject(12, 2), Telling("trouble"));
        var name = new SaveFolder(path).Save(state, "one", true, true);
        // the same slot written again by a game with no journal (a file left from an earlier game of that name): removed
        var other = Game();
        File.Delete(Path.Combine(path, name.ToUpperInvariant()));
        var again = new SaveFolder(path).Save(other, "two", true, true);
        Assert.Equal(name, again);
        Assert.False(File.Exists(Path.Combine(path, ModdedSaves.CompanionOf(again))));
    }

    [Fact]
    public void AJournalOfAnEarlierSaveOfThatNameIsIgnored()
    {
        var path = TempCopies.Create("quest-journal");
        var state = Game();
        QuestJournals.Of(state).Heard(QuestKind.Mine, new QuestSubject(12, 2), Telling("trouble"));
        var folder = new SaveFolder(path);
        var name = folder.Save(state, "one", true, true);
        // the original game saved over the .SAV: its SHA-256 no longer matches
        var sav = Path.Combine(path, name.ToUpperInvariant());
        var bytes = File.ReadAllBytes(sav);
        bytes[0x15] ^= 0x20;
        File.WriteAllBytes(sav, bytes);
        var loaded = folder.Load(name, NoGameData.Instance);
        Assert.NotNull(loaded.Mods.Problem);
        Assert.Null(QuestJournals.Find(loaded.State));
    }

    [Fact]
    public void EntriesFollowTheGamesOwnRecords()
    {
        var state = Game();
        var log = state.Events;
        // a robber-knight task given at place 1 about castle 2 (owner 10, name seed 5), as Quests.StartQuest3 makes it
        var slot = log.Create(10, 2, 0x5F, EventKinds.Quest, 5, 1, 0, 9998, 0, 3);
        var journal = QuestJournals.Of(state);
        var entry = journal.Heard(QuestKind.RobberKnight, Knight, Telling("asked"));
        journal.Follow(state);
        Assert.Equal(QuestGroup.Tasks, entry.Group);
        // the knight dies: the quest is resolved into a waiting reward at the giver's place (Quests.Resolve's fields)
        log.Put(slot, null);
        var resolved = log.Create(10, 1, 0x5F, EventKinds.ResolvedQuest, 10, 5, 0, EventLog.OneYear, 0, 3);
        log[resolved]!.Data2 = 2;
        journal.Follow(state);
        Assert.Equal(QuestGroup.RewardsWaiting, entry.Group);
        // paid before its end: Done, no lapse
        log.Put(resolved, null);
        journal.Follow(state);
        Assert.Equal((QuestGroup.Done, QuestEnding.None), (entry.Group, entry.Ending));
        // a second task that the game lets lapse: Done, lapsed
        var second = new QuestSubject(3, 3, 1, 9, 6);
        slot = log.Create(9, 3, 0x5F, EventKinds.Quest, 6, 1, 0, 24, 0, 3);
        var lapsing = journal.Heard(QuestKind.RobberKnight, second, Telling("asked again"));
        journal.Follow(state);
        Assert.Equal(QuestGroup.Tasks, lapsing.Group);
        state.Date = state.Date.AddHours(30);
        log.Put(slot, null);
        journal.Follow(state);
        Assert.Equal((QuestGroup.Done, QuestEnding.TaskLapsed), (lapsing.Group, lapsing.Ending));
    }

    [Fact]
    public void ASabbatMovesToDoneAfterItsToldNight()
    {
        var state = Game();
        var journal = QuestJournals.Of(state);
        var night = state.Date.AddHours(48);
        var entry = journal.Heard(QuestKind.Sabbat, new QuestSubject(1, 3, Day: night.DayOfYear, Year: night.Year), Telling("a night"));
        journal.Follow(state);
        Assert.Equal(QuestGroup.Rumours, entry.Group);
        state.Date = state.Date.AddHours(24 * 3);
        journal.Follow(state);
        Assert.Equal(QuestGroup.Done, entry.Group);
    }

    // the quest event of each kind of quest that can come again, with the entry it is told in (as the cards make them)
    private static (QuestSubject Subject, Action<EventLog> Begin) OfKind(QuestKind kind) => kind switch
    {
        QuestKind.RobberKnight => (Knight, log => log.Create(10, 2, 0x5F, EventKinds.Quest, 5, 1, 0, 24, 0, 3)),
        QuestKind.Errand => (new QuestSubject(10, 3, 1, 6, 9), log => log.Create(6, 3, 0x5F, EventKinds.Quest, 9, 1, 0, 24, 0, 10)),
        QuestKind.Dragon => (new QuestSubject(5, 2), log => log.Create(-2, 2, 0, EventKinds.Quest, 0, 0, 0, 24, 0, 5)),
        QuestKind.Mine => (new QuestSubject(12, 3), log => log.Create(-2, 3, 0, EventKinds.Quest, 0, 0, 0, 24, 0, 12)),
        QuestKind.Politics => (new QuestSubject(2, 1), log => log.Create(-2, 1, 0, EventKinds.Quest, 0, 1, 0, 24, 0, 2)),
        QuestKind.WildHunt => (new QuestSubject(7, -1), log => log.Create(-2, -1, 0, EventKinds.Quest, 0, 0, 0, 24, 0, 7)),
        _ => throw new ArgumentOutOfRangeException(nameof(kind)),
    };

    /// <summary>
    /// The same quest a second time (the castle built anew and named by the same giver, a second dragon in the same lair): its entry is under
    /// Done with the old ending. It is opened when the party hears of the new one, not before, and closes with an ending of its own.
    /// </summary>
    [Theory]
    [InlineData(QuestKind.RobberKnight)]
    [InlineData(QuestKind.Errand)]
    [InlineData(QuestKind.Dragon)]
    [InlineData(QuestKind.Mine)]
    [InlineData(QuestKind.Politics)]
    [InlineData(QuestKind.WildHunt)]
    public void AQuestThatComesAgainIsOpenedWhenThePartyHearsOfIt(QuestKind kind)
    {
        var state = Game();
        var journal = QuestJournals.Of(state);
        var (subject, begin) = OfKind(kind);
        begin(state.Events);
        var entry = journal.HeardIn(state, kind, subject, Telling("news"));
        Assert.Equal(JournalEntry.InitialGroup(kind), entry.Group);
        // the game lets the first one lapse (the Wild Hunt's entry has no such ending)
        state.Date = state.Date.AddHours(30);
        state.Events.Clear();
        journal.Follow(state);
        var lapsed = kind switch
        {
            QuestKind.WildHunt => QuestEnding.None,
            QuestKind.RobberKnight or QuestKind.Errand => QuestEnding.TaskLapsed,
            _ => QuestEnding.RumourLapsed,
        };
        Assert.Equal((QuestGroup.Done, lapsed), (entry.Group, entry.Ending));

        // the second one begins: the party does not know of it yet
        state.Date = state.Date.AddHours(100);
        begin(state.Events);
        journal.Follow(state);
        Assert.Equal((QuestGroup.Done, lapsed), (entry.Group, entry.Ending));

        // it hears of it, in the very words of the first: one entry, open, with both tellings
        Assert.Same(entry, journal.HeardIn(state, kind, subject, Telling("news", hour: 230)));
        Assert.Equal((JournalEntry.InitialGroup(kind), QuestEnding.None), (entry.Group, entry.Ending));
        Assert.Equal([100, 230], entry.Tellings.Select(t => t.Hour));
        Assert.Single(journal.Entries);
        // the same page drawn again is no third telling
        journal.HeardIn(state, kind, subject, Telling("news", hour: 230));
        Assert.Equal(2, entry.Tellings.Count);

        // the party ends this one in time
        state.Events.Clear();
        journal.Follow(state);
        Assert.Equal((QuestGroup.Done, QuestEnding.None), (entry.Group, entry.Ending));
    }

    /// <summary>Old news of a quest truly over (the peasants' words over the dead dragon) are kept with it: it stays done, and its ending stays.</summary>
    [Theory]
    [InlineData(QuestKind.RobberKnight, true)]
    [InlineData(QuestKind.Errand, false)]
    [InlineData(QuestKind.Dragon, false)]
    [InlineData(QuestKind.Dragon, true)]
    [InlineData(QuestKind.Mine, true)]
    [InlineData(QuestKind.Politics, false)]
    [InlineData(QuestKind.WildHunt, false)]
    public void OldNewsOfAQuestTrulyOverDoesNotOpenIt(QuestKind kind, bool lapsed)
    {
        var state = Game();
        var journal = QuestJournals.Of(state);
        var (subject, begin) = OfKind(kind);
        begin(state.Events);
        var entry = journal.HeardIn(state, kind, subject, Telling("news"));
        state.Date = state.Date.AddHours(lapsed ? 30 : 10);
        state.Events.Clear();
        journal.Follow(state);
        var ended = (entry.Group, entry.Ending);
        Assert.Equal((QuestGroup.Done, lapsed), (ended.Group, ended.Ending != QuestEnding.None));

        // long after its record would have ended: it is not taken for lapsed now
        state.Date = state.Date.AddHours(500);
        Assert.Same(entry, journal.HeardIn(state, kind, subject, Telling("old news", hour: 600)));
        Assert.Equal((ended, 2), ((entry.Group, entry.Ending), entry.Tellings.Count));
    }

    /// <summary>A sabbat's entry is about its one night: another planned at the same site is another entry, and the old one stays done.</summary>
    [Fact]
    public void AnotherSabbatAtTheSameSiteIsAnotherEntry()
    {
        var state = Game();
        var journal = QuestJournals.Of(state);
        QuestSubject On(GameDate night) => new(1, 3, Day: night.DayOfYear, Year: night.Year);
        var first = On(state.Date.AddHours(48));
        var old = journal.HeardIn(state, QuestKind.Sabbat, first, Telling("a night"));
        state.Date = state.Date.AddHours(24 * 3);
        var next = journal.HeardIn(state, QuestKind.Sabbat, On(state.Date.AddHours(48)), Telling("another night"));
        journal.HeardIn(state, QuestKind.Sabbat, first, Telling("a night, told late"));
        Assert.Equal([(QuestGroup.Done, 2), (QuestGroup.Rumours, 1)], new[] { old, next }.Select(e => (e.Group, e.Tellings.Count)));
    }

    /// <summary>A quest whose record waits for room in the event log (after a voyage home, <see cref="Core.Lands.LandsAway.EventsWaiting"/>) runs as any other: its Done entry is opened.</summary>
    [Fact]
    public void AQuestWhoseRecordWaitsForRoomIsOpenedToo()
    {
        var state = Game();
        var journal = QuestJournals.Of(state);
        var (subject, begin) = OfKind(QuestKind.Dragon);
        var entry = journal.Heard(QuestKind.Dragon, subject, Telling("the first dragon"));
        entry.Group = QuestGroup.Done;
        begin(state.Events);
        state.Lands.EventsWaiting.AddRange(state.Events.OfTheGame);
        state.Events.Clear();
        journal.HeardIn(state, QuestKind.Dragon, subject, Telling("another dragon"));
        Assert.Equal(JournalEntry.InitialGroup(QuestKind.Dragon), entry.Group);
        state.Lands.EventsWaiting.Clear();
        journal.Follow(state);
        Assert.Equal(QuestGroup.Done, entry.Group);
    }

    /// <summary>The Wild Hunt in another land has forgotten where it began: what is told there goes to the hunt that runs, not to an older one that is over.</summary>
    [Fact]
    public void TheWildHuntsTellingsGoToTheHuntThatRuns()
    {
        var state = Game();
        var journal = QuestJournals.Of(state);
        var over = journal.Heard(QuestKind.WildHunt, new QuestSubject(7, -1), Telling("the first hunt"));
        over.Group = QuestGroup.Done;
        state.Events.Create(-2, -1, 0, EventKinds.Quest, 0, 0, 0, 500, 0, 7);
        var running = journal.Heard(QuestKind.WildHunt, new QuestSubject(7, 1), Telling("the second hunt"));
        Assert.Same(running, journal.HeardIn(state, QuestKind.WildHunt, new QuestSubject(7, -1), Telling("the second hunt goes on")));
        Assert.Equal((QuestGroup.Done, 1), (over.Group, over.Tellings.Count));
    }
}
