using Darklands.Core.Characters;
using Darklands.Core.Events;
using Darklands.Core.Items;
using Darklands.Core.Lands;
using Darklands.Core.Randomness;
using Darklands.Core.Rules;
using Darklands.Core.Time;
using Darklands.Core.World;

namespace Darklands.Core.Tests;

/// <summary>
/// The party goes from one land to another and back (<see cref="LandChange"/>): what is a land's stays with it to the last field, what is
/// the party's comes along, and what ran out meanwhile is ended on the return (<see cref="CatchUp"/>).
/// </summary>
public sealed class LandChangeTests
{
    private const int HomeHarbour = 5, Haven = 0, Cave = 92;

    private static readonly MapInfo Map = new("a-mod:a-map", "A Map", 2, 40, 60);

    // a map with two cities and a cave; the other numbers are closed
    private static LandFiles Abroad(GameState s) => new(new TestDataOn(Map, s.Data), () =>
    [
        .. Enumerable.Range(0, Location.GameCount).Select(i => i is 0 or 1 or Cave
            ? new Location { Index = i, Name = $"far {i}", X = 10 + i, Y = 20, Icon = i == Cave ? 5 : 0 }
            : new Location { Index = i, X = ClosedPlace.X, Y = 0, Icon = ClosedPlace.Icon }),
    ]);

    private static LandFiles HomeOf(GameState s) => new(s.Lands.Home!.Data, () => throw new InvalidOperationException("home is read once"));

    private static GameState AtHome(uint seed = 1) => TestGame.Create(seed, HomeHarbour);

    private sealed class TestDataOn(MapInfo map, IGameData home) : IGameData
    {
        public IReadOnlyList<ItemDefinition> ItemDefinitions => home.ItemDefinitions;

        public MapInfo? Map => map;

        public CityRecord LoadCity(int city) => new(city, new byte[CityRecord.Size]);
    }

    private static TimedEvent Event(int kind, int location, int type = 0, int tag = 0, int owner = -2, int days = 100, int value = 0) => new()
    {
        Kind = kind, Location = location, Type = type, Tag = tag, Owner = owner, Value = value, Created = new(9, 10, 5, 1402), Start = new(9, 10, 5, 1402),
        End = new GameDate(9, 10, 5, 1402).AddHours(days * 24),
    };

    private static string Told(GameState s) => string.Join("\n",
    [
        $"{s.Data.Map?.FullName} at {s.CurrentLocation} {s.MapPosition} terrain {s.PartyTerrain} left {s.MapLeaveMode} castle {s.LastCastleFlags}",
        $"battle {s.Battlefield.LastLocation} {s.Battlefield.ClearedLevels} {s.Battlefield.BattlesFought} {s.BattleFile?.GetHashCode()} {s.CityStates?.GetHashCode()}",
        .. s.Locations.Select(p => $"{p.Index} {p.Name} {p.X},{p.Y} {p.Icon} {p.ArrivalCard} {p.EncounterCard} {p.NoticeRange} {p.Reputation} {p.Flags} {p.CacheHandle} "
            + $"{p.Mark} {string.Join('/', p.LocalValues)} {string.Join('/', p.Recorded)}"),
        .. s.Events.All().Select(e => $"{e.Slot}: {e.Event} {e.Event.Extra} {e.Event.Data1} {e.Event.Data2} {e.Event.Data3}"),
        Convert.ToHexString(s.ItemStores.File),
        .. ModStates.All(s).OrderBy(m => m.Key).SelectMany(m => m.Value.Places.SelectMany(p => p.Value.Select(v => $"{m.Key} {p.Key} {v.Key}={v.Value}"))
            .Concat(m.Value.Until.Select(u => $"{m.Key} {u.Key} until {u.Value}")).Order()),
    ]);

    /// <summary>Home in a state no part of which is as it was at the start.</summary>
    private static GameState Lived()
    {
        var s = AtHome();
        s.MapPosition = s.Here!.Position;
        (s.PartyTerrain, s.MapLeaveMode, s.LastCastleFlags) = (7, 3, 0x15);
        (s.Battlefield.LastLocation, s.Battlefield.ClearedLevels, s.Battlefield.BattlesFought) = (200, 3, 9);
        s.Locations[7].Reputation = -40;
        s.Locations[200].Flags = 4;
        s.ItemStores.Close(s.Locations[7], [new StoredItem(3, 20, 2)], null, s.Locations);
        s.ItemStores.SetAbsent(s.Locations[7].CacheHandle, 0, new AbsentItems("a:b", 1));
        s.Events.Put(3, Event(EventKinds.Hostile, 7));
        s.Events.Put(4, Event(EventKinds.Quest, 200, tag: Quests.RobberKnights, value: 5));
        s.Events.Put(9, Event(EventKinds.Brew, HomeHarbour, owner: 1));
        s.Events.Put(250, Event(EventKinds.LocationFact, 30, tag: TravellingEvents.WildHuntTag));
        s.CityStates = new CityStates(s, [], (_, _) => false, _ => true);
        var mod = ModStates.Of(s, "a-mod");
        mod.Write("met", 41, 5, 123456);
        mod.Write("chapter", null, 2, 654321);
        return s;
    }

    /// <summary>Out and back on the same day: home is as it was in every part; only the party's own events have forgotten where they began.</summary>
    [Fact]
    public void OutAndBackLeavesHomeAsItWas()
    {
        var s = Lived();
        var before = Told(s);
        var draws = TestGame.Twin(s).State;
        LandChange.Sail(s, Abroad(s), Haven);

        Assert.Equal((Map.FullName, Haven, new MapPosition(10, 20)), (s.Data.Map?.FullName, s.CurrentLocation, s.MapPosition));
        Assert.Equal("far 0", s.Here!.Name);
        Assert.Equal((0, 0, 0), (s.PartyTerrain, s.MapLeaveMode, s.LastCastleFlags));
        Assert.Equal((0, 0, 0), (s.Battlefield.LastLocation, s.Battlefield.ClearedLevels, s.Battlefield.BattlesFought));
        Assert.Null(s.CityStates);
        Assert.Null(s.Events.AlsoSeen);
        Assert.Equal(new ItemStores().File, s.ItemStores.File);
        // the brew and the Wild Hunt came along, each in its slot; the rest stayed
        Assert.Equal([9, 250], s.Events.All().Select(e => e.Slot));
        Assert.All(s.Events.All(), e => Assert.Equal(GameState.Wilderness, e.Event.Location));
        // a value per place stays, one of the whole game comes along
        Assert.Empty(ModStates.Of(s, "a-mod").Places);
        Assert.Equal(["game/chapter"], ModStates.Of(s, "a-mod").Until.Keys);

        LandChange.Sail(s, HomeOf(s), HomeHarbour);
        Assert.Equal(before.Replace($"loc {HomeHarbour} value 0 tag 0 ", "loc -1 value 0 tag 0 ", StringComparison.Ordinal)
            .Replace("loc 30 value", "loc -1 value", StringComparison.Ordinal), Told(s));
        Assert.Equal(1, s.ItemStores.All[0][0].Absent?.Count);
        Assert.Equal(draws, ((MscRandom)s.Random).State);
        Assert.Equal([Map.FullName], s.Lands.All.Select(l => l.Map));
    }

    /// <summary>A map is as the party left it, too, and comes from memory: its files are read at the first visit only.</summary>
    [Fact]
    public void AMapIsFoundAsItWasLeft()
    {
        var s = Lived();
        var files = Abroad(s);
        LandChange.Sail(s, files, Haven);
        s.Locations[Cave].Flags = 4;
        s.Events.CreateHere(EventKinds.Hostile, 2000);
        LandChange.Sail(s, HomeOf(s), HomeHarbour);
        Assert.DoesNotContain(s.Events.All(), e => e.Event.Kind == EventKinds.Hostile && e.Event.Location == Haven);
        LandChange.Sail(s, files with { Places = () => throw new InvalidOperationException("read twice") }, 1);
        Assert.Equal(4, s.Locations[Cave].Flags);
        Assert.True(s.Events.At(EventKinds.Hostile, Haven));
        Assert.Equal(1, s.CurrentLocation);
        Assert.Null(s.Lands.Of(Map.FullName));
        Assert.Equal(HomeHarbour, s.Lands.Home!.Place);
    }

    /// <summary>Whatever goes wrong on the way, the party is where it was and nothing has changed.</summary>
    [Fact]
    public void AVoyageThatFailsLeavesThePartyWhereItWas()
    {
        var s = Lived();
        var before = Told(s);
        var good = Abroad(s);
        Assert.Throws<InvalidOperationException>(() => LandChange.Sail(s, good with { Places = () => throw new InvalidOperationException() }, Haven));
        Assert.Throws<ArgumentOutOfRangeException>(() => LandChange.Sail(s, good, 2));
        Assert.Throws<ArgumentException>(() => LandChange.Sail(s, new(s.Data, () => []), 3));
        Assert.Equal(before, Told(s));
        Assert.Empty(s.Lands.All);

        // an error while the land is caught up: the quest's giver is no place
        LandChange.Sail(s, good, Haven);
        s.Lands.Home!.Events.Add((60, new TimedEvent
        {
            Kind = 0x3A, Location = 9999, End = s.Date, ExpiryHandler = ExpiryHandler.SabbatEnds, Data1 = 9999, Flags = EventFlags.CallExpiryHandler,
        }));
        var abroad = Told(s);
        var today = s.Date;
        Assert.ThrowsAny<ArgumentException>(() => LandChange.Sail(s, HomeOf(s), HomeHarbour));
        Assert.Equal((abroad, today), (Told(s), s.Date));
        Assert.NotNull(s.Lands.Home);
    }

    /// <summary>
    /// The same when home was half caught up before the fault: a task there had run out and its place had changed, one of the party's events
    /// had found no room, the journal had been told. All of it is put back.
    /// </summary>
    [Fact]
    public void AVoyageThatFailsHalfWayUndoesWhatHadChanged()
    {
        var s = Lived();
        var journal = QuestJournals.Of(s);
        var subject = new QuestSubject(3, 200, 5, -2, 0);
        s.Events.Put(40, new TimedEvent { Kind = EventKinds.Quest, Location = 200, Tag = 3, Value = 5, Owner = -2, Created = s.Date, Start = s.Date, End = s.Date.AddHours(24) });
        journal.Entries.Add(new JournalEntry(QuestKind.RobberKnight, subject));
        journal.Follow(s);
        Assert.NotEqual(QuestGroup.Done, journal.Entries[^1].Group);
        LandChange.Sail(s, Abroad(s), Haven);
        s.Events.Put(41, Event(EventKinds.SkillBoost, 1, owner: 2));
        s.Lands.EventsWaiting.Add(Event(EventKinds.SkillBoost, 1, owner: 1));
        s.Date = s.Date.AddHours(100 * 24);
        s.Lands.Home!.Events.Add((60, new TimedEvent
        {
            Kind = 0x3A, Location = 9999, End = s.Date.AddHours(-1), ExpiryHandler = ExpiryHandler.SabbatEnds, Data1 = 9999, Flags = EventFlags.CallExpiryHandler,
        }));
        string Whole() => string.Join('\n', [.. Told(s).Select(l => l.ToString()!), $"waiting {s.Lands.EventsWaiting.Count}", .. journal.Entries.Select(e => $"{e.Subject} {e.Group} {e.Ending} {e.Until}"),
            .. s.Events.All().Select(e => $"{e.Slot} {e.Event} {e.Event.Location}"), .. s.Lands.Home!.Events.Select(e => $"home {e.Slot} {e.Event} {e.Event.Location}"),
            .. s.Lands.Home.Places.Select(p => $"{p.Index} {p.Icon} {p.Reputation} {p.Flags} {p.Mark} {string.Join('/', p.LocalValues)}")]);
        var before = Whole();
        Assert.ThrowsAny<ArgumentException>(() => LandChange.Sail(s, HomeOf(s), HomeHarbour));
        Assert.Equal(before, Whole());
    }

    /// <summary>
    /// The Wild Hunt rides wherever the party is. While a land is caught up without the party its events are not there, and the journal must
    /// not take the hunt for ended.
    /// </summary>
    [Fact]
    public void TheWildHuntIsNotOverBecauseALandIsCaughtUp()
    {
        var s = Lived();
        s.Events.Put(50, new TimedEvent { Kind = EventKinds.Quest, Tag = TravellingEvents.WildHuntTag, Location = -1, Owner = -2, Created = s.Date, Start = s.Date, End = s.Date.AddHours(300 * 24) });
        s.Events.Put(51, new TimedEvent { Kind = EventKinds.Hostile, Location = 7, Owner = -2, Created = s.Date, Start = s.Date, End = s.Date.AddHours(24) });
        var journal = QuestJournals.Of(s);
        var hunt = new JournalEntry(QuestKind.WildHunt, new QuestSubject(TravellingEvents.WildHuntTag, -1, -1, -2, 0));
        journal.Entries.Add(hunt);
        journal.Follow(s);
        var group = hunt.Group;
        Assert.NotEqual(QuestGroup.Done, group);
        LandChange.Sail(s, Abroad(s), Haven);
        s.Date = s.Date.AddHours(20 * 24);
        LandChange.Sail(s, HomeOf(s), HomeHarbour);
        Assert.Equal(group, hunt.Group);
        // and it is over when its event is
        s.Events.Free(s.Events.All().Single(e => e.Event.Kind == EventKinds.Quest && e.Event.Tag == TravellingEvents.WildHuntTag).Slot);
        journal.Follow(s);
        Assert.Equal(QuestGroup.Done, hunt.Group);
    }

    /// <summary>In a battle the game's events wait in the work file: the tasks stay open, and the battle's own table comes back.</summary>
    [Fact]
    public void ShownAsAtHomeInABattle()
    {
        var s = Lived();
        LandChange.Sail(s, Abroad(s), Haven);
        s.Events.Put(9, new TimedEvent { Kind = EventKinds.Quest, Location = 1, Tag = 3, Value = 0, Owner = -2, Created = s.Date, Start = s.Date, End = s.Date.AddHours(2400) });
        var journal = QuestJournals.Of(s);
        journal.Entries.Add(new JournalEntry(QuestKind.RobberKnight, new QuestSubject(3, 1, 0, -2, 0, Land: Map.FullName)));
        journal.Follow(s);
        s.Events.Shutdown();
        s.Events.Put(12, Event(EventKinds.PotionBonus, -1));
        var battle = s.Events.All().Select(e => $"{e.Slot} {e.Event}").ToList();
        using (var home = new AsAtHome(s))
        {
            Assert.Contains(home.Here.Events, e => e.Event.Kind == EventKinds.Quest && e.Event.Location == 1);
        }
        Assert.NotEqual(QuestGroup.Done, journal.Entries[^1].Group);
        Assert.True(s.Events.InBattle);
        Assert.Equal(battle, s.Events.All().Select(e => $"{e.Slot} {e.Event}"));
        s.Events.Reload(s.Behaviour);
        Assert.True(s.Events.At(EventKinds.Quest, 1));
    }

    /// <summary>If the home it shows cannot be brought in, the party is still on the map with all it had.</summary>
    [Fact]
    public void AFaultWhileShowingItAsAtHomeLeavesThePartyOnTheMap()
    {
        var s = Lived();
        LandChange.Sail(s, Abroad(s), Haven);
        var home = s.Lands.Home!;
        home.Events.Add((900, Event(EventKinds.Hostile, 7)));
        var before = Told(s);
        Assert.ThrowsAny<Exception>(() => new AsAtHome(s));
        Assert.Equal((Map.FullName, Haven), (s.Data.Map?.FullName, s.CurrentLocation));
        Assert.Equal(before, Told(s));
    }

    /// <summary>While the party is abroad a deadline at home runs out; on the return each has ended, in the order of the days.</summary>
    [Fact]
    public void WhatRanOutMeanwhileIsEndedInTheOrderOfTheDays()
    {
        var s = AtHome();
        var harbour = s.CurrentLocation;
        s.Events.Put(0, Event(EventKinds.Hostile, 7, days: 30));
        // a dragon's quest that resolves at its end, and its rows; the later slot ends first
        s.Events.Put(1, Event(EventKinds.Quest, 200, tag: Quests.Dragon, value: 6, days: 90));
        s.Events.Put(2, Event(EventKinds.LocationFact, 200, tag: Quests.Dragon, days: 1300));
        s.Events.Put(3, Event(EventKinds.Teacher, 7, days: 1300));
        // an appointment: the day after it is noted at its own place, and is over long since
        var appointment = Event(0x3A, 8, days: 20);
        (appointment.ExpiryHandler, appointment.Flags) = (ExpiryHandler.FollowUp, EventFlags.CallExpiryHandler);
        s.Events.Put(4, appointment);
        var late = Event(0x3A, 9, days: 200);
        (late.ExpiryHandler, late.Flags) = (ExpiryHandler.FollowUp, EventFlags.CallExpiryHandler);
        s.Events.Put(5, late);

        LandChange.Sail(s, Abroad(s), Haven);
        s.Date = new GameDate(9, 10, 5, 1402).AddHours(200 * 24 + 3);
        Assert.Empty(s.Events.All());
        Assert.Empty(LandChange.Sail(s, HomeOf(s), harbour));

        var left = s.Events.All().Select(e => e.Event).OrderBy(e => e.Kind).ToList();
        Assert.Equal([EventKinds.Teacher, EventKinds.FollowUp], left.Select(e => e.Kind));
        Assert.Equal((9, new GameDate(9, 10, 5, 1402).AddHours(201 * 24)), (left[1].Location, left[1].End));
        Assert.Equal(harbour, s.CurrentLocation);
    }

    /// <summary>A year's sabbats come and pass one after the other: the site is closed again and exactly one is planned, for a day to come.</summary>
    [Theory]
    [InlineData(1u)]
    [InlineData(77u)]
    [InlineData(4242u)]
    public void TheStoryIsNotLostByAYearAbroad(uint seed)
    {
        var s = AtHome(seed);
        foreach (var site in new[] { 300, 310 })
        {
            s.Locations[site].Icon = Icons.WitchSabbat;
        }
        Quests.StartSabbat(s);
        LandChange.Sail(s, Abroad(s), Haven);
        // the days pass as they do in play; the original's calendar takes at most some weeks at a time
        for (var day = 0; day < 400; day++)
        {
            TimePassage.Advance(s, 24);
        }
        var today = s.Date;
        var facts = s.Lands.Home!.Events.Count(e => e.Event.Tag == Quests.Sabbat);
        LandChange.Sail(s, HomeOf(s), HomeHarbour);
        Assert.Equal(today, s.Date);
        Assert.True(s.Events.QuestExists(Quests.Sabbat));
        var planned = Assert.Single(s.Events.All(), e => e.Event is { Kind: EventKinds.LocationFact, Type: 4, Tag: Quests.Sabbat }).Event;
        Assert.True(CatchUp.Compare(planned.End, today) > 0);
        Assert.Contains(planned.Data1, new[] { 300, 310 });
        var open = s.Events.All().Where(e => e.Event is { Kind: EventKinds.LocationFact, Type: 5, Tag: Quests.Sabbat }).Select(e => e.Event.Data1).ToList();
        Assert.All(new[] { 300, 310 }, site => Assert.Equal(open.Contains(site), s.Locations[site].ArrivalCard == 0x13E));
        Assert.Contains(new[] { 300, 310 }, site => s.Locations[site].ArrivalCard is 0x13D or 0x13E);
        Assert.InRange(s.Events.All().Count(e => e.Event.Tag == Quests.Sabbat), facts, facts + 1);
    }

    /// <summary>Home waits: no quest of a new month begins there, but robber knights take a ruined castle for each season's turn, four at most.</summary>
    [Theory]
    [InlineData(20, 0)]
    [InlineData(40, 1)]
    [InlineData(200, 2)]
    [InlineData(1000, 4)]
    public void RobberKnightsRebuildTheirCastles(int days, int rebuilt)
    {
        var s = AtHome();
        for (var i = 100; i < 106; i++)
        {
            s.Locations[i].Icon = Icons.RuinedRaubritterCastle;
        }
        s.Locations[120].Icon = Icons.DragonLair;
        LandChange.Sail(s, Abroad(s), Haven);
        // from the 10th of June 1402
        s.Date = GameDate.Create(1402, 5, 10, 9);
        for (var i = 0; i < days; i++)
        {
            s.Date = s.Date.AddHours(24);
        }
        LandChange.Sail(s, HomeOf(s), HomeHarbour);
        Assert.Equal(rebuilt, s.Locations.Count(p => p.Icon == Icons.RaubritterCastle));
        Assert.All(s.Locations.Where(p => p.Icon == Icons.RaubritterCastle), p => Assert.Equal((0x93, 0x92, 4, 0), (p.ArrivalCard, p.EncounterCard, p.NoticeRange, p.Flags)));
        Assert.False(s.Events.QuestExists(Quests.Dragon));
    }

    [Fact]
    public void TheMonthsThatRebuildACastleAreCountedAsTheGameCountsThem()
    {
        for (var start = 0; start < 14; start++)
        {
            var from = GameDate.Create(1402, start, 15, 0);
            var (date, turns) = (from, 0);
            for (var day = 0; day < 700; day++)
            {
                date = Calendar.AdvanceHours(date, 24, month => turns += month % 3 == 0 ? 1 : 0);
                Assert.Equal(turns, CatchUp.CastleMonths(from, date));
            }
        }
    }

    /// <summary>The numbers of the roster in a land's events follow when somebody leaves the roster for good while the party is elsewhere.</summary>
    [Fact]
    public void AFriendInPrisonAtHomeIsStillThatFriend()
    {
        var s = AtHome();
        s.Roster.Reset(s.Party);
        foreach (var name in new[] { "Anna", "Bert", "Cuno" })
        {
            InnRoster.AddNew(s, new Character { Name = name });
        }
        var bert = s.Roster.Characters.FindIndex(c => c.Name == "Bert");
        s.Events.CreateHere(EventKinds.MemberAway, bert, EventLog.OneYear);
        s.Events.CreateHere(EventKinds.JoinedAtInn, bert - 1, 5000);
        LandChange.Sail(s, Abroad(s), Haven);
        s.Roster.Forget(s.Roster.Characters.Single(c => c.Name == "Anna"));
        LandChange.Sail(s, HomeOf(s), HomeHarbour);
        var away = Assert.Single(s.Events.All()).Event;
        Assert.Equal((EventKinds.MemberAway, "Bert"), (away.Kind, s.Roster.Characters[away.Type].Name));
    }

    /// <summary>Who waits at an inn waits in one land: the same number is another town in the other.</summary>
    [Fact]
    public void ACharacterWaitsInOneLand()
    {
        var s = AtHome();
        s.Roster.Reset(s.Party);
        s.CurrentLocation = 1;
        InnRoster.AddNew(s, new Character { Name = "at home", Status = CharacterStatus.Empty });
        string[] Listed() => [.. InnRoster.List(s, new(), -1).Where(r => r.Record.Status == CharacterStatus.Empty).Select(r => r.Record.Name)];
        Assert.Equal(["at home"], Listed());
        LandChange.Sail(s, Abroad(s), 1);
        Assert.Empty(Listed());
        InnRoster.AddNew(s, new Character { Name = "abroad", Status = CharacterStatus.Empty });
        PartyRules.RemoveFromParty(s, 3);
        var left = s.Roster.Characters[3].Name;
        Assert.Equal(new[] { left, "abroad" }, Listed());
        LandChange.Sail(s, HomeOf(s), 1);
        Assert.Equal(["at home"], Listed());
    }

    /// <summary>300 events at home and ten of the party's: the log is never overrun, none is lost, and what waited goes in when there is room.</summary>
    [Fact]
    public void AFullLogTakesThePartysEventsAsThereIsRoom()
    {
        var s = AtHome();
        for (var i = 0; i < EventLog.Capacity; i++)
        {
            s.Events.Put(i, Event(EventKinds.Hostile, i % 90, days: 1000 + i));
        }
        LandChange.Sail(s, Abroad(s), Haven);
        for (var i = 0; i < 10; i++)
        {
            s.Events.Put(i, Event(EventKinds.AttributeBoost, 0, type: i, days: 100 + i));
        }
        s.Lands.Home!.Events.RemoveAt(299);
        s.Lands.Home!.Events.RemoveAt(0);
        LandChange.Sail(s, HomeOf(s), HomeHarbour);
        Assert.Equal(EventLog.Capacity, s.Events.InUse);
        Assert.Equal(8, s.Lands.EventsWaiting.Count);
        // the two that last longest are in
        Assert.Equal([8, 9], s.Events.All().Where(e => e.Event.Kind == EventKinds.AttributeBoost).Select(e => e.Event.Type).Order());
        foreach (var slot in new[] { 20, 21, 22 })
        {
            s.Events.Free(slot);
        }
        EventExpiry.Run(s);
        Assert.Equal((EventLog.Capacity, 5), (s.Events.InUse, s.Lands.EventsWaiting.Count));
        for (var slot = 30; slot < 60; slot++)
        {
            s.Events.Free(slot);
        }
        EventExpiry.Run(s);
        Assert.Empty(s.Lands.EventsWaiting);
        Assert.Equal(Enumerable.Range(0, 10), s.Events.All().Where(e => e.Event.Kind == EventKinds.AttributeBoost).Select(e => e.Event.Type).Order());
    }

    /// <summary>As its saved file shows it, the game is at home in the harbour; afterwards every part of it is as it was.</summary>
    [Fact]
    public void ShownAsAtHomeAndBackAgain()
    {
        var s = Lived();
        s.Roster.Reset(s.Party);
        LandChange.Sail(s, Abroad(s), 1);
        s.Events.Put(9, Event(EventKinds.Hostile, 1));
        s.Events.Put(200, Event(EventKinds.SkillBoost, 1, owner: 2));
        s.Events.Last = 17;
        InnRoster.AddNew(s, new Character { Name = "abroad" });
        (s.CurrentCard, s.PreviousCard, s.CurrentLocation, s.MapPosition, s.ResumeBattle) = (12, 6, GameState.Wilderness, new(3, 4), true);
        var before = Told(s);
        var city = s.City;
        using (var home = new AsAtHome(s))
        {
            Assert.Null(s.Data.Map);
            Assert.Equal((HomeHarbour, 0x06, false), (s.CurrentLocation, s.CurrentCard, s.ResumeBattle));
            Assert.Equal(-40, s.Locations[7].Reputation);
            Assert.True(s.Events.OwnedBy(EventKinds.SkillBoost, 2));
            Assert.False(s.Events.At(EventKinds.Hostile, 1));
            Assert.Equal(HomeHarbour, s.Lands.HarbourOf(Map.FullName));
            Assert.Equal(Map.FullName, home.Here.Map);
            Assert.Empty(home.NotFitting);
        }
        Assert.Equal(before, Told(s));
        Assert.Same(city, s.City);
        Assert.Equal((12, 6, true, 17), (s.CurrentCard, s.PreviousCard, s.ResumeBattle, s.Events.Last));
        Assert.Equal((1, Map.FullName), (s.Roster.Characters[^1].RosterLocation, s.Roster.Characters[^1].RosterMap));
    }
}
