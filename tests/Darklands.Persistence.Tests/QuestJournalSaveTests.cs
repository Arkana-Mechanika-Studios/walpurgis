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
}
