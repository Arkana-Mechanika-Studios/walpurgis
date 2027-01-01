using System.Text.Json.Nodes;
using Darklands.Content;
using Darklands.Core;
using Darklands.Core.Battles;
using Darklands.Core.Characters;
using Darklands.Core.Economy;
using Darklands.Core.Events;
using Darklands.Core.Items;
using Darklands.Core.Lands;
using Darklands.Core.Time;
using Darklands.Core.World;
using Darklands.Persistence;
using Darklands.Simulation.Maps;

namespace Darklands.Cards.Tests;

/// <summary>
/// Saved games and the mods' maps (docs/SAVES.md "A second map"): the .SAV has the party in the harbour it sailed from, the companion file
/// keeps the map; a game loaded is the game saved, and without the map, or with a map its author has changed, nothing of it is lost.
/// </summary>
public sealed class MapSaveTests
{
    /// <summary>The city at home the ship sailed from.</summary>
    private const int Quay = 8;

    private const string Comment = "on the map";

    private static readonly WorldData Northland = MadeUpMap.FinishedWithout();

    private static readonly ModMark Mark = new(MadeUpMap.Mod, "Test Land", "1.0.0");

    // ---- a game that has lived ----

    private static SaveMods Mods(WorldData? world) => new()
    {
        Active = [Mark],
        Maps = world is null ? new Dictionary<string, Func<LandFiles>>() : new Dictionary<string, Func<LandFiles>> { [MadeUpMap.FullName] = () => MapStart.FilesOf(world) },
        State = new Dictionary<string, IReadOnlyList<ModStateDeclaration>> { [MadeUpMap.Mod] = [new("met", "counter", true), new("chapter", "counter", false)] },
        Quests = new Dictionary<string, IReadOnlyList<ModQuestDeclaration>> { [MadeUpMap.Mod] = [new("errand", ["asked"])] },
    };

    private static TimedEvent Event(int kind, int location, int type = 0, int tag = 0, int days = 100, int value = 0, int data1 = 0, int data2 = 0) => new()
    {
        Kind = kind, Location = location, Type = type, Tag = tag, Value = value, Data1 = data1, Data2 = data2, Owner = -2,
        Created = new(9, 10, 5, 1402), Start = new(9, 10, 5, 1402), End = new GameDate(9, 10, 5, 1402).AddHours(days * 24),
    };

    private static int NumberOf(string kind) => Northland.Map!.Places.ToList().FindIndex(p => p.Kind == kind);

    private static Character Waiting(string name, int at, string? map) =>
        new() { Name = name, ShortName = name[..3], Status = CharacterStatus.Away, RosterLocation = at, RosterMap = map };

    /// <summary>A party at the quay at home, with something of every kind behind it.</summary>
    private static GameState AtHome()
    {
        var s = MadeUpMap.Game(MadeUpMap.Home, Quay);
        s.Behaviour = OriginalBehaviour.Of(RulePreset.Fixed);
        s.MapPosition = s.Here!.Position;
        s.CurrentCard = 0x1F;
        s.Roster.Reconcile(s.Party);
        s.Roster.Characters.Add(Waiting("Homebody", 20, null));
        s.Locations[7].Reputation = -40;
        s.ItemStores.Close(s.Locations[7], [new StoredItem(3, 20, 2)], null, s.Locations);
        s.Events.Put(3, Event(EventKinds.Hostile, 7));
        s.Events.Put(4, Event(EventKinds.Quest, 200, tag: 3, value: 5));
        s.Events.Put(9, Event(EventKinds.Brew, Quay));
        ModStates.Of(s, MadeUpMap.Mod).Write("met", 41, 5, null);
        ModStates.Of(s, MadeUpMap.Mod).Write("chapter", null, 2, null);
        return s;
    }

    /// <summary>The same party on the map, in Hill Town, with something of every kind there too.</summary>
    private static GameState OnTheMap(WorldData? map = null)
    {
        var s = AtHome();
        var journal = new QuestJournal();
        journal.Entries.Add(Entry(new QuestSubject(3, 200, 5, -2, 0), 10, null, 5));
        journal.Follow(s);
        QuestJournals.Set(s, journal);
        LandChange.Sail(s, MapStart.FilesOf(map ?? Northland), MadeUpMap.Harbour);
        s.Date = s.Date.AddHours(288);
        (s.CurrentLocation, s.MapPosition, s.CurrentCard) = (MadeUpMap.Hill, s.Locations[MadeUpMap.Hill].Position, 0x06);
        var village = s.Locations[NumberOf("village")];
        (village.Reputation, village.Flags, village.Icon, village.LocalValues[1]) = (33, 4, 9, 7);
        s.Locations[MadeUpMap.Isle].Reputation = -9;
        s.ItemStores.Close(s.Locations[MadeUpMap.Hill], [new StoredItem(5, 30, 4), new StoredItem(6, 10, 1)], null, s.Locations);
        s.Roster.Characters.Add(Waiting("Mapleft", MadeUpMap.Isle, MadeUpMap.FullName));
        // events of the map: slot 9 is the brew's, which came along; a task about the mine, given in the harbour; a friend left on the isle
        s.Events.Put(0, Event(EventKinds.Hostile, MadeUpMap.Isle));
        s.Events.Put(1, Event(EventKinds.Quest, NumberOf("mine"), tag: 3, value: MadeUpMap.Harbour));
        s.Events.Put(2, Event(EventKinds.JoinedAtInn, MadeUpMap.Isle, type: s.Roster.Characters.Count - 1));
        s.Events.Put(5, Event(EventKinds.ResolvedQuest, MadeUpMap.Harbour, tag: 3, data2: NumberOf("village")));
        s.Events.Put(20, Event(EventKinds.PotionBonus, -1));
        (s.Battlefield.LastLocation, s.Battlefield.ClearedLevels, s.LastCastleFlags, s.MapLeaveMode) = (NumberOf("mine"), 2, 0x11, 1);
        ModStates.Of(s, MadeUpMap.Mod).Write("met", MadeUpMap.Isle, 6, ModStates.HourNumber(s.Date) + 500);
        var quest = new ModQuest { Status = QuestStatus.Active, StartHour = 1, Details = new ModQuestDetails
        {
            Map = MadeUpMap.FullName, From = MadeUpMap.Harbour, Destination = new ModQuestTarget.OnAMap(MadeUpMap.FullName, Northland.Map!.IdOf(NumberOf("village"))!),
        } };
        quest.Reach("asked");
        ModStates.Of(s, MadeUpMap.Mod).Quests["errand"] = quest;
        journal.Entries.Add(Entry(new QuestSubject(3, NumberOf("mine"), MadeUpMap.Harbour, -2, 0, Land: MadeUpMap.FullName), 20, MadeUpMap.FullName, MadeUpMap.Harbour));
        journal.Follow(s);
        return s;
    }

    private static JournalEntry Entry(QuestSubject subject, int hour, string? land, int at)
    {
        var entry = new JournalEntry(QuestKind.Errand, subject);
        entry.Add(new QuestTelling { Hour = hour, At = at, Land = land, Card = "$Test", Block = 1, Text = "A task." });
        return entry;
    }

    /// <summary>All a saved game keeps, one line each: the party, the land it is in and those it is not.</summary>
    private static List<string> Told(GameState s)
    {
        var numbers = s.Roster.Characters.Select((c, i) => $"{i} {c.Name} {c.Status} at {c.RosterLocation} on {c.RosterMap}");
        var journal = QuestJournals.Find(s)?.Entries.Select(e => $"journal {e.Kind} {e.Subject} {e.Group} {e.Until} "
            + string.Join(" + ", e.Tellings.Select(t => $"{t.Hour} {t.Land} {t.At} {t.Card} {t.PlainPlace}"))) ?? [];
        var quests = ModStates.All(s).SelectMany(m => m.Value.Quests.Select(q => $"quest {q.Key} {q.Value.Status} {q.Value.Details?.Map} {q.Value.Details?.From} {q.Value.Details?.Destination}"));
        return [
            $"{s.Date} card {s.CurrentCard} battle {s.ResumeBattle} purse {s.Party.Purse} leader {s.Party.LeaderIndex} party {string.Join(',', s.Party.Slots.Select(c => $"{c.Name} {c.Status}"))}",
            .. numbers, .. journal, .. quests,
            .. ModStates.All(s).SelectMany(m => m.Value.Game.Select(v => $"{m.Key} {v.Key}={v.Value}")),
            .. s.Lands.EventsWaiting.Select(e => $"waiting {e} {e.End}"),
            .. s.Events.All().Where(e => TravellingEvents.Travels(e.Event)).Select(e => $"party's {e.Event.Kind} {e.Event.Type} {e.Event.End}").Order(),
            .. Land(LandAway.Of(s), left: false), .. s.Lands.All.SelectMany(l => Land(l, left: true)),
        ];
    }

    private static IEnumerable<string> Land(LandAway land, bool left)
    {
        var stores = new ItemStores();
        stores.PutBack(land.Stores);
        yield return $"land {land.Map} party at {land.Place} {land.Square} left the map {land.OnTheMap.LeaveMode} "
            + (left ? $"on {land.LeftOn} " : "") + (left && land.Map is not null ? $"to {land.Harbour} " : "")
            + $"dungeon {land.Battlefield.LastLocation} {land.Battlefield.ClearedLevels} castle {land.LastCastleFlags} levels {land.BattleFile?.Levels.Count ?? 0}";
        foreach (var p in land.Places)
        {
            yield return $"{p.Index} {p.Name} {p.X},{p.Y} {p.Icon} {p.ArrivalCard} {p.EncounterCard} {p.NoticeRange} {p.Reputation} {p.Flags} {p.Mark} {string.Join('/', p.LocalValues)} "
                + $"{string.Join('/', p.Recorded)} has {(stores.HasStore(p) ? string.Join('+', stores.All[p.CacheHandle - 1]) : "nothing")}";
        }
        foreach (var (_, e) in land.Events)
        {
            yield return $"{e} {e.Data1} {e.Data2} {e.Data3} {e.End}";
        }
        foreach (var (mod, values) in land.ModValues)
        {
            foreach (var line in values.Places.SelectMany(p => p.Value.Select(v => $"{mod} {p.Key} {v.Key}={v.Value}")).Concat(values.Until.Select(u => $"{mod} {u.Key} until {u.Value}")))
            {
                yield return line;
            }
        }
    }

    // ---- saving and loading ----

    private static SaveFolder Folder(SaveMods? mods, string? path = null) =>
        new(path ?? Path.Combine(TempCopies.Create("rw-map-saves-"), "SAVES")) { Mods = mods, RecordRules = true };

    // as the game loads one: it goes on with the rules it was saved with
    private static LoadedGame Load(SaveFolder saves, SaveMods? mods, string name = "DKSAVE0.SAV")
    {
        var loaded = Folder(mods, saves.Path).Load(name, MadeUpMap.Home);
        loaded.State.Behaviour = loaded.Rules.Rules ?? OriginalBehaviour.Original;
        return loaded;
    }

    private static string CompanionOf(SaveFolder saves, string name) => Path.Combine(saves.Path, ModdedSaves.CompanionOf(name));

    private static JsonObject Companion(SaveFolder saves, string name) => JsonNode.Parse(File.ReadAllText(CompanionOf(saves, name)))!.AsObject();

    // the companion file but for the name and the check sum of its .SAV
    private static string Kept(SaveFolder saves, string name)
    {
        var file = Companion(saves, name);
        file.Remove("save");
        file.Remove("sha256");
        return file.ToJsonString(new() { WriteIndented = true });
    }

    private static byte[] Sav(SaveFolder saves, string name) => File.ReadAllBytes(Path.Combine(saves.Path, name.ToUpperInvariant()));

    /// <summary>Saves a game, loads it, and saves it again: the state is as it was all the while, and both files are the same twice.</summary>
    private static LoadedGame ThereAndBack(GameState s, SaveMods? mods = null, Battle? battle = null)
    {
        mods ??= Mods(Northland);
        var saves = Folder(mods);
        var before = Told(s);
        saves.Save(s, Comment, true, true, battle);
        Assert.Equal(before, Told(s));
        var loaded = Load(saves, mods);
        Assert.Null(loaded.Mods.Problem);
        Folder(mods, saves.Path).Save(loaded.State, Comment, true, true);
        if (battle is null)
        {
            Assert.Equal(Kept(saves, "DKSAVE0.SAV"), Kept(saves, "DKSAVE1.SAV"));
            Assert.Equal(Sav(saves, "DKSAVE0.SAV"), Sav(saves, "DKSAVE1.SAV"));
        }
        return loaded;
    }

    /// <summary>A game saved on a map goes on there, to the last field of every land.</summary>
    [Fact]
    public void AGameOnAMapComesBackAsItWas()
    {
        var s = OnTheMap();
        var before = Told(s);
        var loaded = ThereAndBack(s);
        Assert.Equal(before, Told(loaded.State));
        Assert.True(loaded.SavedOnAMap);
        Assert.Equal(new MapLoaded(null, MadeUpMap.FullName, "The Northland", Mark), loaded.Mods.Map);
    }

    /// <summary>
    /// What a card set for places of a map nobody has seen yet is saved by their names, waits while the map is not there, and is on the
    /// places when the party comes. A value the mod no longer has is dropped with a word in the log.
    /// </summary>
    [Fact]
    public void WhatIsSetForAMapNotSeenYetIsSaved()
    {
        var s = AtHome();
        var mod = ModStates.Of(s, MadeUpMap.Mod);
        var hour = ModStates.HourNumber(s.Date) + 100;
        mod.Ahead[new(MadeUpMap.FullName, "isle", "met")] = (5, null);
        mod.Ahead[new(MadeUpMap.FullName, "hill", "met")] = (3, hour);
        mod.Ahead[new(MadeUpMap.FullName, "hill", "gone")] = (3, null);
        mod.Ahead[new("other-mod:land", "town", "met")] = (1, null);
        var saves = Folder(Mods(Northland));
        saves.Save(s, Comment, true, true);
        foreach (var mods in new[] { Mods(Northland), Mods(null) })
        {
            var loaded = Load(saves, mods);
            Assert.Contains(loaded.Mods.Notes, n => n.Contains("\"gone\" for test-land:northland:hill is no longer one the mod declares", StringComparison.Ordinal));
            Assert.Equal([("hill", (3, hour)), ("isle", (5, null)), ("town", (1, null))],
                ModStates.Of(loaded.State, MadeUpMap.Mod).Ahead.Select(a => (a.Key.Place, a.Value)).OrderBy(a => a.Place).ToArray());
            LandChange.Sail(loaded.State, MapStart.FilesOf(Northland), MadeUpMap.Isle);
            var there = ModStates.Of(loaded.State, MadeUpMap.Mod);
            Assert.Equal((5, 3, 0), (there.Read("met", MadeUpMap.Isle, 0), there.Read("met", MadeUpMap.Hill, hour - 1), there.Read("met", MadeUpMap.Hill, hour)));
            Assert.Equal(["town"], there.Ahead.Keys.Select(a => a.Place));
        }
    }

    /// <summary>So does one saved at home after a voyage, with those left on the map and the map as it was left.</summary>
    [Fact]
    public void AGameBackHomeRemembersTheMap()
    {
        var s = OnTheMap();
        LandChange.Sail(s, new LandFiles(s.Lands.Home!.Data, () => throw new InvalidOperationException("home is read once")), 10);
        s.CurrentCard = 0x1F;
        var before = Told(s);
        var loaded = ThereAndBack(s);
        Assert.Equal(before, Told(loaded.State));
        Assert.Equal((false, null), (loaded.SavedOnAMap, loaded.Mods.Map));
        Assert.Equal(10, loaded.State.Lands.Of(MadeUpMap.FullName)!.Harbour);
    }

    /// <summary>The .SAV alone, as the game of 1992 and this one without the mod read it: the party at the quay, today, with all it has.</summary>
    [Fact]
    public void TheSavedGameAloneIsAtHome()
    {
        var s = OnTheMap();
        s.Party.Purse = new Money(3, 2, 1);
        var saves = Folder(Mods(Northland));
        saves.Save(s, Comment, true, true);
        var (sav, bsv) = (Sav(saves, "DKSAVE0.SAV"), File.ReadAllBytes(Path.Combine(saves.Path, "DKSAVE0.BSV")));
        var plain = OriginalSaves.Read(sav, bsv, "DKSAVE0.SAV", MadeUpMap.Home).State;

        Assert.Equal((Quay, s.Locations.Count, false), (plain.CurrentLocation, plain.Locations.Count, plain.ResumeBattle));
        Assert.Equal((s.Date, s.Party.Purse, 0x1F), (plain.Date, plain.Party.Purse, plain.CurrentCard));
        Assert.Equal(plain.Locations[Quay].Position, plain.MapPosition);
        Assert.Equal(-40, plain.Locations[7].Reputation);
        Assert.Equal([EventKinds.Hostile, EventKinds.Quest, EventKinds.Brew, EventKinds.PotionBonus], plain.Events.All().Select(e => e.Event.Kind));
        // whoever was left on the map waits at the quay
        Assert.Equal([20, Quay], plain.Roster.Characters.TakeLast(2).Select(c => c.RosterLocation));
        // no word of the map in it
        Assert.DoesNotContain("Hill Town", System.Text.Encoding.Latin1.GetString(sav), StringComparison.Ordinal);
    }

    /// <summary>A game that has been to no map writes what it always wrote, whether a mod with a map is played or not.</summary>
    [Fact]
    public void AGameAtHomeIsSavedAsBefore()
    {
        var saves = Folder(Mods(Northland));
        saves.Save(AtHome(), Comment, true, true);
        Assert.Equal(1, (int)Companion(saves, "DKSAVE0.SAV")["format"]!);
        Assert.False(Companion(saves, "DKSAVE0.SAV").ContainsKey("maps"));
        var none = Folder(null);
        none.Save(AtHome(), Comment, true, true);
        Assert.False(File.Exists(CompanionOf(none, "DKSAVE0.SAV")));
        Assert.Equal(Sav(none, "DKSAVE0.SAV"), Sav(saves, "DKSAVE0.SAV"));
        Assert.False(Load(none, null).SavedOnAMap);
    }

    // ---- when the map cannot be taken up ----

    /// <summary>What can be wrong as a game saved on a map is loaded, and what the player is told of.</summary>
    [Theory]
    [InlineData("no file", LeftAbroad.NoFile)]
    [InlineData("not readable", LeftAbroad.FileNotRead)]
    [InlineData("damaged", LeftAbroad.FileNotRead)]
    [InlineData("newer", LeftAbroad.FileNewer)]
    [InlineData("another's", LeftAbroad.FileOfAnother)]
    [InlineData("no mod", LeftAbroad.ModNotPlayed)]
    [InlineData("other mod", LeftAbroad.ModNotPlayed)]
    [InlineData("no map", LeftAbroad.MapGone)]
    [InlineData("bad map", LeftAbroad.MapNotUsable)]
    [InlineData("rules", LeftAbroad.RulesNotRead)]
    public void WithoutTheMapThePartyIsInTheHarbour(string wrong, LeftAbroad why)
    {
        var saves = Folder(Mods(Northland));
        saves.Save(OnTheMap(), Comment, true, true);
        var (sav, file) = (Path.Combine(saves.Path, "DKSAVE0.SAV"), CompanionOf(saves, "DKSAVE0.SAV"));
        var mods = Mods(Northland);
        switch (wrong)
        {
            case "no file":
                File.Delete(file);
                break;
            case "not readable":
                File.WriteAllText(file, "{");
                break;
            case "damaged":
                File.WriteAllText(file, File.ReadAllText(file).Replace("\"leftTheMap\": 1", "\"leftTheMap\": \"one\"", StringComparison.Ordinal));
                break;
            case "newer":
                File.WriteAllText(file, File.ReadAllText(file).Replace("\"format\": 2", "\"format\": 3", StringComparison.Ordinal));
                break;
            case "another's":
                var changed = File.ReadAllBytes(sav);
                changed[0x20] ^= 1;
                File.WriteAllBytes(sav, changed);
                break;
            case "no mod":
                mods = null;
                break;
            case "other mod":
                mods = new SaveMods { Active = [new("another", "Another", "1")] };
                break;
            case "no map":
                mods = Mods(null);
                break;
            case "bad map":
                mods = new SaveMods { Active = [Mark], Maps = new Dictionary<string, Func<LandFiles>> { [MadeUpMap.FullName] = () => throw new InvalidDataException("a square too few") } };
                break;
            case "rules":
                var bytes = File.ReadAllBytes(sav);
                bytes[RulesRecord.At + 8] ^= 0x55;
                File.WriteAllBytes(sav, bytes);
                File.WriteAllText(file, System.Text.RegularExpressions.Regex.Replace(File.ReadAllText(file), "\"sha256\": \"\\w+\"",
                    $"\"sha256\": \"{Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(bytes))}\""));
                break;
        }
        var loaded = Load(saves, mods);
        Assert.Equal((why, loaded.Mods.Problem), (loaded.Mods.Map?.Why, why is LeftAbroad.FileNotRead or LeftAbroad.FileNewer or LeftAbroad.FileOfAnother ? loaded.Mods.Problem : null));
        // the player is sent to the log for the reason: it is there
        Assert.Equal(why == LeftAbroad.MapNotUsable, loaded.Mods.Notes.Any(n => n.Contains("a square too few", StringComparison.Ordinal)));
        var s = loaded.State;
        Assert.Equal((null, Quay, 0x1F), (s.Data.Map, s.CurrentLocation, s.CurrentCard));
        Assert.Equal(Quay, s.Roster.Characters[^1].RosterLocation);
        Assert.All(s.Roster.Characters, c => Assert.Null(c.RosterMap));
        Assert.Empty(s.Lands.All);

        // whatever the file still says of the map is in the next saved game too, and comes back with the mod
        if (why is LeftAbroad.ModNotPlayed or LeftAbroad.MapGone or LeftAbroad.MapNotUsable or LeftAbroad.RulesNotRead)
        {
            Assert.Equal((MadeUpMap.FullName, "The Northland"), (loaded.Mods.Map!.Map, loaded.Mods.Map.Name));
            s.Behaviour = OriginalBehaviour.Of(RulePreset.Fixed);
            Folder(mods, saves.Path).Save(s, "at home", true, true);
            var again = Load(saves, Mods(Northland), "DKSAVE1.SAV");
            Assert.False(again.SavedOnAMap);
            Assert.Null(again.Mods.Map);
            var land = again.State.Lands.Of(MadeUpMap.FullName)!;
            Assert.Equal((MadeUpMap.Hill, 33), (land.Place, land.Places[NumberOf("village")].Reputation));
            Assert.Equal((MadeUpMap.FullName, MadeUpMap.Isle), (again.State.Roster.Characters[^1].RosterMap, again.State.Roster.Characters[^1].RosterLocation));
        }
    }

    /// <summary>The rules of a program that records none (the headless one) do not matter to the map.</summary>
    [Fact]
    public void ATestersGameNeedsNoRulesRecord()
    {
        var saves = new SaveFolder(Path.Combine(TempCopies.Create("rw-map-saves-"), "SAVES")) { Mods = Mods(Northland) };
        saves.Save(OnTheMap(), Comment, true, true);
        Assert.Null(saves.Load("DKSAVE0.SAV", MadeUpMap.Home).Mods.Map!.Why);
    }

    // ---- when the author has changed the map ----

    /// <summary>
    /// The next version of the map has no village and another order of places: what is there goes on under its new numbers, what is not is
    /// kept, and is back with the version after.
    /// </summary>
    [Fact]
    public void AChangedMapKeepsWhatItStillHas()
    {
        var s = OnTheMap();
        var before = Told(s);
        var saves = Folder(Mods(Northland));
        saves.Save(s, Comment, true, true);
        var changed = MadeUpMap.FinishedWithout("village", "castle");
        Assert.NotEqual(NumberOf("mine"), changed.Map!.Places.ToList().FindIndex(p => p.Kind == "mine"));
        var loaded = Load(saves, Mods(changed));
        Assert.Null(loaded.Mods.Map!.Why);
        var mine = changed.Map.Places.ToList().FindIndex(p => p.Kind == "mine");
        Assert.Equal(mine, loaded.State.Battlefield.LastLocation);
        Assert.Equal([EventKinds.Hostile, EventKinds.Quest, EventKinds.JoinedAtInn], loaded.State.Events.All().Where(e => !TravellingEvents.Travels(e.Event)).Select(e => e.Event.Kind));
        Assert.Equal(mine, loaded.State.Events.All().Single(e => e.Event.Kind == EventKinds.Quest).Event.Location);
        Assert.Equal(mine, QuestJournals.Find(loaded.State)!.Entries[1].Subject.Place);
        Assert.Null(ModStates.Of(loaded.State, MadeUpMap.Mod).Quests["errand"].Details!.Destination);
        Assert.Contains(loaded.Mods.Notes, n => n.Contains("has no village", StringComparison.Ordinal));

        Folder(Mods(changed), saves.Path).Save(loaded.State, Comment, true, true);
        Assert.Equal(before.Order(), Told(Load(saves, Mods(Northland), "DKSAVE1.SAV").State).Order());
    }

    /// <summary>
    /// A game saved in a town goes on there when the author has given the town other buildings and shops since: it has what the map says now,
    /// with the party's standing and all else as it was. A town written with "like" before says it all itself now.
    /// </summary>
    [Theory]
    [InlineData("\"rule\": \"named\", \"fair\": 0, \"buildings\": [\"fortress\"], \"shops\": {},")]
    [InlineData("\"size\": 8, \"rule\": \"council\", \"fair\": 4, \"buildings\": [\"townHall\", \"university\"], \"shops\": { \"bowyer\": 51 },")]
    public void ATownWithAnotherSetKeepsItsGames(string fields)
    {
        var s = OnTheMap();
        s.Here!.Reputation = 27;
        var saves = Folder(Mods(Northland));
        saves.Save(s, Comment, true, true);
        var changed = MadeUpMap.Finished(MadeUpMap.Read(MadeUpMap.Write(MadeUpMap.World()
            .Replace("\"name\": \"Hill Town\", \"like\": 12,", "\"name\": \"Hill Town\", " + fields, StringComparison.Ordinal))));
        var loaded = Load(saves, Mods(changed));
        Assert.Null(loaded.Mods.Map!.Why);
        Assert.Empty(loaded.Mods.Notes);
        Assert.Equal((MadeUpMap.Hill, 27), (loaded.State.CurrentLocation, loaded.State.Here!.Reputation));
        Assert.Equal(changed.LoadCity(MadeUpMap.Hill).ToArray(), loaded.State.Data.LoadCity(MadeUpMap.Hill).ToArray());
        Assert.Equal(Told(s).Order(), Told(loaded.State).Order());
    }

    /// <summary>A party whose place is gone, or whose square is the sea now, is in the nearest city, in its main street.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void APartyWithoutItsPlaceIsInTheNearestCity(bool inAPlace)
    {
        var s = OnTheMap();
        var village = s.Locations[NumberOf("village")];
        (s.CurrentLocation, s.MapPosition, s.CurrentCard) = inAPlace ? (village.Index, village.Position, 0x40) : (GameState.Wilderness, new MapPosition(18, 30), OriginalSaves.MapCard);
        var saves = Folder(Mods(Northland));
        saves.Save(s, Comment, true, true);
        var land = MadeUpMap.Land();
        land[30] = new string('~', MadeUpMap.Columns);
        var changed = inAPlace ? MadeUpMap.FinishedWithout("village") : MadeUpMap.Finished(MadeUpMap.Read(MadeUpMap.Write(land: string.Join("\n", land) + "\n")));
        var loaded = Load(saves, Mods(changed));
        Assert.Null(loaded.Mods.Problem);
        var city = loaded.Mods.Map!.MovedTo!;
        Assert.Same(loaded.State.Here, city);
        Assert.True(city.Index < 3);
        Assert.Equal((city.Position, 0x06), (loaded.State.MapPosition, loaded.State.CurrentCard));
        // and on the map as it was, the party is where it was
        Assert.Null(Load(saves, Mods(Northland)).Mods.Map!.MovedTo);
        Assert.Equal(s.CurrentLocation, Load(saves, Mods(Northland)).State.CurrentLocation);
    }

    // ---- the edges ----

    /// <summary>With 300 events at home the party's own wait in the companion file; none is lost, and the .SAV holds no more than it can.</summary>
    [Fact]
    public void MoreEventsThanTheSavedGameHolds()
    {
        var s = OnTheMap();
        var home = s.Lands.Home!;
        for (var slot = 0; slot < EventLog.Capacity; slot++)
        {
            if (home.Events.All(e => e.Slot != slot) && slot != 20)
            {
                home.Events.Add((slot, Event(EventKinds.Expensive, slot % 90)));
            }
        }
        home.Events.Sort((a, b) => a.Slot.CompareTo(b.Slot));
        var before = Told(s);
        var loaded = ThereAndBack(s);
        Assert.Equal(before, Told(loaded.State));
        Assert.Equal(2, s.Events.All().Count(e => TravellingEvents.Travels(e.Event)));
    }

    /// <summary>A battle on the map goes on there; in the .SAV the party has got away from it, everybody on their feet.</summary>
    [Fact]
    public void ABattleOnAMapGoesOnThere()
    {
        var s = OnTheMap();
        s.BattleFile = new BattleFile();
        s.BattleFile.Levels.Add(new LevelFiles([0], [4], [1, 2, 3]));
        s.BattleFile.Variables[BattleVariables.LevelCount] = 1;
        s.BattleFile.Variables[BattleVariables.MarchingOrder] = 2;
        s.BattleFile.Variables[BattleVariables.ClearedLevels] = 2;
        s.BattleFile.Variables[BattleVariables.LastCastleFlags] = 0x11;
        var battle = new Battle(new CombatTables(new byte[CombatTables.Length], new byte[16]), s.Random) { Leader = 1 };
        for (var i = 0; i < 4; i++)
        {
            CombatantSetup.FromMember(battle[i], s.Party.Slots[i]);
            battle[i].Member = s.Party.Slots[i];
            battle[i].Position = new MapPoint(100 + i, 50);
        }
        battle[2].Status = CharacterStatus.Unconscious;
        battle[2].Attributes[(int)Core.Characters.Attribute.Endurance] = 0;
        // as a real battle has it: the game's events in the work file, the battle's own in the table
        var (events, tasks) = (EventsOf(s), GroupsOf(s));
        s.Events.Shutdown();
        s.Events.Put(12, Event(EventKinds.TravelBlessing, -1));
        var saves = Folder(Mods(Northland));
        // a problem report first (Ctrl-F12), which must leave the running game alone and have its events
        var report = ModdedSaves.OnAMapInMemory(s, Comment, true, true, Mods(Northland)).Maps;
        Assert.Equal(tasks, GroupsOf(s));
        saves.Save(s, Comment, true, true, battle);
        Assert.Equal(tasks, GroupsOf(s));
        Assert.Equal(12, Assert.Single(s.Events.All()).Slot);
        static string[] InFile(JsonNode? maps) => [.. maps!["lands"]![MadeUpMap.FullName]!["events"]!.AsArray().Select(e => (string)e!["record"]!)];
        Assert.Equal(3, InFile(JsonNode.Parse(report)).Length - 1);
        Assert.Equal(InFile(Companion(saves, "DKSAVE0.SAV")["maps"]), InFile(JsonNode.Parse(report)));
        var resumed = Load(saves, Mods(Northland)).State;
        Assert.Equal(events, EventsOf(resumed));
        Assert.Equal(tasks, GroupsOf(resumed));

        var there = Load(saves, Mods(Northland)).State;
        Assert.Equal((MadeUpMap.FullName, true, 1), (there.Data.Map?.FullName, there.ResumeBattle, there.Party.LeaderIndex));
        Assert.Equal((byte)2, there.MarchingOrder[0]);
        Assert.Equal([1, 2, 3], there.BattleFile!.Levels[0].Enemies);
        Assert.Equal(CharacterStatus.Unconscious, there.Party.Slots[2].Status);
        Assert.Equal(0, there.Party.Slots[2].Attributes[(int)Core.Characters.Attribute.Endurance]);
        var record = new Combatant(3);
        CombatantRecords.Read(there.Party.Slots[3].OriginalRecord, record);
        Assert.Equal(new MapPoint(103, 50), record.Position);

        var plain = Load(saves, null).State;
        Assert.Equal((false, Quay), (plain.ResumeBattle, plain.CurrentLocation));
        Assert.All(plain.Party.Slots, c => Assert.Equal(CharacterStatus.Able, c.Status));
        Assert.Equal(1, plain.Party.Slots[2].Attributes[(int)Core.Characters.Attribute.Endurance]);
        Assert.Equal(s.Party.Slots.Select(c => c.RosterLocation), plain.Party.Slots.Select(c => c.RosterLocation));
    }

    // the land's own events and the journal's groups, to compare
    private static List<string> EventsOf(GameState s) => [.. s.Events.All().Where(e => !TravellingEvents.Travels(e.Event)).Select(e => $"{e.Event} {e.Event.End}")];

    private static List<string> GroupsOf(GameState s) => [.. QuestJournals.Find(s)!.Entries.Select(e => $"{e.Subject} {e.Group} {e.Until}")];

    /// <summary>
    /// Saved on the map, played on at home without the mod and saved in another place there, then loaded with the mod: whoever was left on
    /// the map waits on it still, and the map knows the day and the harbour the party left it for.
    /// </summary>
    [Theory]
    [InlineData(30)]
    [InlineData(GameState.Wilderness)]
    public void WhoWasLeftOnTheMapWaitsThereWhereverThePartyGoesMeanwhile(int place)
    {
        var saves = Folder(Mods(Northland));
        var s = OnTheMap();
        saves.Save(s, Comment, true, true);
        var left = s.Date;
        var home = Load(saves, null).State;
        Assert.Equal(Quay, home.Roster.Characters[^1].RosterLocation);
        home.Date = home.Date.AddHours(400);
        (home.CurrentLocation, home.MapPosition, home.CurrentCard) = place < 0 ? (place, new MapPosition(100, 200), OriginalSaves.MapCard) : (place, home.Locations[place].Position, 0x06);
        Folder(null, saves.Path).Save(home, "elsewhere", true, true);

        var again = Load(saves, Mods(Northland), "DKSAVE1.SAV").State;
        Assert.Equal((null, place), (again.Data.Map, again.CurrentLocation));
        Assert.Equal((MadeUpMap.FullName, MadeUpMap.Isle), (again.Roster.Characters[^1].RosterMap, again.Roster.Characters[^1].RosterLocation));
        var land = again.Lands.Of(MadeUpMap.FullName)!;
        Assert.Equal((Quay, left), (land.Harbour, land.LeftOn));
    }

    /// <summary>
    /// The author makes a castle of the village, the party goes there, and then plays the older map again: what it did in each is kept, as
    /// often as they change places.
    /// </summary>
    [Fact]
    public void APlaceOfAnotherKindKeepsWhatWasThereBefore()
    {
        // (a place with an id of its own; one without is known by its kind and square, so another kind is another place)
        static WorldData With(string kind) => MadeUpMap.Finished(MadeUpMap.Read(MadeUpMap.Write(
            MadeUpMap.World().Replace("\"kind\": \"village\"", $"\"id\": \"old-place\", \"kind\": \"{kind}\"", StringComparison.Ordinal))));
        var (hamlet, castle) = (With("village"), With("castle"));
        var (village, there) = (hamlet.Map!.NumberOf("old-place")!.Value, castle.Map!.NumberOf("old-place")!.Value);
        Assert.Equal(NumberOf("village"), village);
        Assert.Equal("castle", castle.Map.Places[there].Kind);
        var s = OnTheMap(hamlet);
        s.ItemStores.Close(s.Locations[village], [new StoredItem(7, 25, 3)], null, s.Locations);
        var saves = Folder(Mods(hamlet));
        saves.Save(s, Comment, true, true);

        var changed = Load(saves, Mods(castle)).State;
        Assert.False(changed.ItemStores.HasStore(changed.Locations[there]));
        changed.Locations[there].Reputation = 12;
        changed.ItemStores.Close(changed.Locations[there], [new StoredItem(8, 40, 1)], null, changed.Locations);
        Folder(Mods(castle), saves.Path).Save(changed, Comment, true, true);

        var before = Load(saves, Mods(hamlet), "DKSAVE1.SAV").State;
        Assert.Equal((33, 3), (before.Locations[village].Reputation, before.ItemStores.All[before.Locations[village].CacheHandle - 1][0].Count));
        before.Locations[village].Reputation = 34;
        Folder(Mods(hamlet), saves.Path).Save(before, Comment, true, true);

        var after = Load(saves, Mods(castle), "DKSAVE2.SAV").State;
        Assert.Equal((12, 40), (after.Locations[there].Reputation, (int)after.ItemStores.All[after.Locations[there].CacheHandle - 1][0].Quality));
        Folder(Mods(castle), saves.Path).Save(after, Comment, true, true);
        Assert.Equal(34, Load(saves, Mods(hamlet), "DKSAVE3.SAV").State.Locations[village].Reputation);
    }

    /// <summary>
    /// A file that cannot be written (here a folder has its name; on a full disk it is the same) leaves no saved game in the list when the
    /// companion file holds maps, for the .SAV comes last: on the map, and at home with the map waiting, with its mod or without. The
    /// running game is as it was, and the next save is whole.
    /// </summary>
    [Theory]
    [InlineData("on the map", ".SAV")]
    [InlineData("on the map", ".BSV")]
    [InlineData("on the map", ".MODS.JSON")]
    [InlineData("back home", ".SAV")]
    [InlineData("back home", ".BSV")]
    [InlineData("back home", ".MODS.JSON")]
    [InlineData("the mod off", ".BSV")]
    [InlineData("the mod off", ".MODS.JSON")]
    public void AFileThatCannotBeWrittenLeavesNoGameWithoutItsMaps(string where, string blocked)
    {
        var s = OnTheMap();
        var mods = Mods(Northland);
        if (where == "back home")
        {
            LandChange.Sail(s, new LandFiles(s.Lands.Home!.Data, () => []), 10);
            s.CurrentCard = 0x1F;
        }
        else if (where == "the mod off")
        {
            var first = Folder(mods);
            first.Save(s, Comment, true, true);
            (s, mods) = (Load(first, null).State, null);
        }
        var before = Told(s);
        var saves = Folder(mods);
        var inTheWay = Path.Combine(saves.Path, "DKSAVE0" + blocked);
        Directory.CreateDirectory(inTheWay);
        Assert.ThrowsAny<Exception>(() => saves.Save(s, Comment, true, true));
        Assert.Empty(saves.Names());
        Assert.Equal(before, Told(s));
        Directory.Delete(inTheWay);
        var name = saves.Save(s, Comment, true, true);
        Assert.True(Companion(saves, name).ContainsKey("maps"));
        Assert.Equal([name.ToUpperInvariant()], saves.Names().Select(n => n.ToUpperInvariant()));
    }

    /// <summary>A game without maps is written in the order it always was, the .SAV first.</summary>
    [Fact]
    public void AGameWithoutMapsIsWrittenInTheOldOrder()
    {
        var saves = Folder(Mods(Northland));
        Directory.CreateDirectory(Path.Combine(saves.Path, "DKSAVE0.MODS.JSON"));
        Assert.ThrowsAny<Exception>(() => saves.Save(AtHome(), Comment, true, true));
        Assert.Single(saves.Names());
    }

    /// <summary>A program that knows no maps refuses the file by the format's number; the .SAV's mark is outside the rules' record.</summary>
    [Fact]
    public void AnOlderProgramRefusesTheFile()
    {
        var saves = Folder(Mods(Northland));
        saves.Save(OnTheMap(), Comment, true, true);
        Assert.Equal(2, (int)Companion(saves, "DKSAVE0.SAV")["format"]!);
        var loaded = Load(saves, Mods(Northland));
        Assert.Equal(RulePreset.Fixed, loaded.Rules.Rules?.Preset);
        Assert.Null(loaded.Rules.Unreadable);
    }

    /// <summary>A character left on the map who has since joined the party at the harbour, or is gone, is not drawn back to it.</summary>
    [Fact]
    public void WhoHasLeftTheHarbourStaysAway()
    {
        var saves = Folder(Mods(Northland));
        saves.Save(OnTheMap(), Comment, true, true);
        var s = Load(saves, null).State;
        s.Roster.Characters[^1].RosterLocation = 30;
        Folder(null, saves.Path).Save(s, "elsewhere", true, true);
        var again = Load(saves, Mods(Northland), "DKSAVE1.SAV").State;
        Assert.Equal((null, 30), (again.Roster.Characters[^1].RosterMap, again.Roster.Characters[^1].RosterLocation));
    }

    /// <summary>Journeys of every kind, saved at every step: a game loaded is the game that was saved.</summary>
    [Fact]
    public void RandomJourneysAreSavedWhole()
    {
        var mods = Mods(Northland);
        var random = new Random(1402);
        for (var journey = 0; journey < 100; journey++)
        {
            var s = AtHome();
            for (var step = 0; step < 5; step++)
            {
                s.Date = s.Date.AddHours(random.Next(1, 900));
                if (random.Next(2) == 0)
                {
                    var away = s.Data.Map is not null;
                    LandChange.Sail(s, away ? new LandFiles(s.Lands.Home!.Data, () => []) : MapStart.FilesOf(Northland), random.Next(3));
                    s.CurrentCard = 0x06;
                }
                var cities = s.Data.Map?.CityCount ?? 92;
                s.Locations[random.Next(cities)].Reputation = random.Next(-90, 90);
                for (var n = random.Next(6); n > 0; n--)
                {
                    var free = Enumerable.Range(0, EventLog.Capacity).First(i => s.Events[i] is null);
                    var kind = random.Next(4) switch { 0 => EventKinds.Hostile, 1 => EventKinds.Expensive, 2 => EventKinds.PotionBonus, _ => EventKinds.TravelBlessing };
                    s.Events.Put(free, Event(kind, TravellingEvents.Travels(Event(kind, 0)) ? -1 : random.Next(cities), days: random.Next(400, 900)));
                }
                s.ItemStores.Close(s.Locations[random.Next(cities)], [new StoredItem(random.Next(100), 20, 1)], s.Behaviour, s.Locations);
                var (was, back) = (Told(s), Told(ThereAndBack(s, mods).State));
                Assert.True(was.SequenceEqual(back), $"journey {journey}, step {step}: {was.Zip(back).FirstOrDefault(p => p.First != p.Second)}");
            }
        }
    }
}
