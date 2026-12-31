using System.Globalization;
using Darklands.Content;
using Darklands.Core;
using Darklands.Core.Events;
using Darklands.Core.Lands;
using Darklands.Core.Randomness;
using Darklands.Core.Rules;
using Darklands.Core.World;
using Darklands.Persistence;
using Darklands.Simulation;
using Darklands.Simulation.Maps;
using Darklands.Simulation.Mods;

namespace Darklands.Cards.Tests;

/// <summary>
/// The game's dragon on a mod's map: it passes over the villages the mods' stories need and takes the others (docs/MODS.md "The game's quests
/// on your map"). In the game's own lands it takes the villages it always took. The map is the made-up one of <see cref="MadeUpMap"/>, with
/// villages of its own; the runs at home use the player's own copy of the game.
/// </summary>
public sealed class DragonSparesVillagesTests
{
    /// <summary>The cards of a burnt village and of the village the dragon has chosen.</summary>
    private const int Burnt = 0x88, Chosen = 0x9D;

    /// <summary>The card of a village a witch cult has taken.</summary>
    private const int Cult = 0x8A;

    /// <summary>The travel map, and the card of the blighted land round the lair.</summary>
    private const int Map = 0x0C, Blight = 0x97;

    private static readonly GameFiles? Files =
        Darklands.Platform.LocalPaths.Get("game", "DARKLANDS_DIR") is { } folder && GameFiles.IsGameFolder(folder) ? new GameFiles(folder) : null;

    internal static readonly RulePreset[] Presets = [RulePreset.Original, RulePreset.Fixed, RulePreset.Restored];

    // ---- a map with villages, and a mod with a story on it ----

    // the made-up map with the villages named and no other, all of them within the dragon's reach
    private static string World(params string[] villages)
    {
        var world = MadeUpMap.World("village");
        var end = world.LastIndexOf(']');
        return world[..end].TrimEnd() + string.Concat(villages.Select((id, i) =>
            string.Create(CultureInfo.InvariantCulture, $$""", { "id": "{{id}}", "name": "{{id}}", "kind": "village", "x": {{6 + 6 * i}}, "y": 50 }"""))) + "\n  " + world[end..];
    }

    private const string Page = """ "savesAs": 12, "pages": [ { "id": "a", "text": "A.", "next": 12 } ] """;

    // a card with a choice for one village only, by the village's full name
    private const string ACardThatAsks = """
        "savesAs": 12, "pages": [ { "id": "a", "text": "A.", "options": [
          { "text": "...go.", "if": "at(test-land:northland:eelwick)", "next": 12 }, { "text": "...stay.", "next": 12 } ] } ]
        """;

    // the folder of the map's mod, with these parts of mod.json and the cards 366 (another when given) and 367
    internal static string Folder(string[] villages, string parts = "", string? card = null) => MadeUpMap.Write(World(villages),
        manifest: MadeUpMap.Manifest(more: $$""" {{parts}} "cards": [ { "number": 366, {{card ?? Page}} }, { "number": 367, {{Page}} } ], """)
            .Replace("\"kinds\": [\"world\"]", "\"kinds\": [\"cards\", \"world\"]", StringComparison.Ordinal));

    // the finished map as a game with these mods has it
    internal static WorldData Played(params string[] folders)
    {
        var set = ModSet.Load(folders.Select(f => ModFolders.Read(f)));
        Assert.True(set.Played.Count == folders.Length, string.Join("\n", set.Log));
        return MadeUpMap.Finished(set.Records.SelectMany(r => r.Maps).Single());
    }

    // a game that came over the sea to the map and stands in that village
    internal static GameState AshoreIn(WorldData world, string village)
    {
        var s = MadeUpMap.Game(MadeUpMap.Home, 8);
        s.Behaviour = OriginalBehaviour.Of(RulePreset.Fixed);
        s.MapPosition = s.Here!.Position;
        Assert.True(new CardContext(s, (WorldData)s.Data, new ScriptedScreen(0)).SailTo(new(Crossing.NoLine, MapStart.FilesOf(world), MadeUpMap.Harbour, "Harbour Town")));
        s.CurrentLocation = Village(s, village).Index;
        s.MapPosition = Village(s, village).Position;
        return s;
    }

    // the game saved on its map and loaded with the map as "read" has it (a mod changed or taken out meanwhile)
    internal static GameState SavedAndLoaded(GameState s, WorldData read)
    {
        static SaveMods Saves(WorldData world) => new()
        {
            Active = [new(MadeUpMap.Mod, "Test Land", "1.0.0")],
            Maps = new Dictionary<string, Func<LandFiles>> { [MadeUpMap.FullName] = () => MapStart.FilesOf(world) },
        };
        var path = Path.Combine(TempCopies.Create("rw-village-"), "SAVES");
        new SaveFolder(path) { Mods = Saves((WorldData)s.Data), RecordRules = true }.Save(s, "VILLAGE", true, true);
        var loaded = new SaveFolder(path) { Mods = Saves(read), RecordRules = true }.Load("DKSAVE0.SAV", MadeUpMap.Home).State;
        loaded.Behaviour = s.Behaviour;   // (the program sets the rules of a loaded game, the save folder only reads them)
        Assert.Equal((MadeUpMap.FullName, s.CurrentLocation, s.Date), (loaded.Data.Map?.FullName, loaded.CurrentLocation, loaded.Date));
        return loaded;
    }

    internal static Location Village(GameState s, string id) => s.Locations[s.Data.Map!.NumberOf(id)!.Value];

    // what the dragon, or a fire, changes of a place
    internal static (int, int, int) Look(Location place) => (place.ArrivalCard, place.Icon, place.Flags);

    private static readonly (int, int, int) Whole = Look(Village(MadeUpMap.Game(Played(Folder(["ashby"]))), "ashby"));

    internal static int Drawn(GameState s) => (int)((MscRandom)s.Random).State;

    private static bool IsTaken(Location place) => place.ArrivalCard == Chosen || place is { ArrivalCard: Burnt, Icon: Icons.RuinedVillage } && (place.Flags & 0x20) != 0;

    // ---- which villages are needed ----

    /// <summary>Every way in which a mod's story names a village, each alone; the village beside it is named by nothing.</summary>
    [Theory]
    [InlineData(""" "arrivals": [ { "at": "northland:eelwick", "card": 366 } ], """)]
    [InlineData(""" "quests": { "bell": { "title": "The bell", "destination": { "place": "northland:eelwick" }, "journal": { "asked": "Go." } } }, """)]
    [InlineData(""" "attachments": [ { "at": "villageSquare", "card": 366, "text": "...ask.", "if": "at(northland:eelwick)" } ], """)]
    [InlineData(""" "events": [ { "id": "may", "on": { "day": 2, "month": 6 }, "card": 366, "if": "at(northland:eelwick)" } ], """)]
    [InlineData(""" "cityStates": { "fair": { "title": "at the fair", "in": ["northland:eelwick"], "dates": [ { "from": { "day": 1, "month": 1 }, "days": 9 } ] } }, """)]
    [InlineData(""" "mapEvents": [ { "id": "bell", "at": "northland:eelwick", "within": 4, "card": 366 } ], """)]
    [InlineData("", ACardThatAsks)]
    public void AVillageTheStoryNamesIsNeeded(string parts, string? card = null)
    {
        var world = Played(Folder(["eelwick", "ashby"], parts, card));
        Assert.Equal(["eelwick"], world.Map!.NamedInStories);
        TheDragonSparesEelwick(world);
    }

    /// <summary>Another mod's story on this map counts as well, and only while that mod is played.</summary>
    [Fact]
    public void AVillageAnotherModsStoryNamesIsNeeded()
    {
        var other = Path.Combine(TempCopies.Create("rw-guest-"), "guest");
        Directory.CreateDirectory(other);
        File.WriteAllText(Path.Combine(other, "mod.json"), $$"""
            { "spec": 1, "id": "guest", "name": "A guest", "version": "1.0.0", "description": "A story on another mod's map.", "authors": ["a tester"], "licence": "CC0-1.0",
              "engine": ">=1.3", "kinds": ["cards"], "requires": { "test-land": ">=1.0" },
              "arrivals": [ { "at": "test-land:northland:eelwick", "card": 366 } ], "cards": [ { "number": 366, {{Page}} } ] }
            """);
        var map = Folder(["eelwick", "ashby"]);
        TheDragonSparesEelwick(Played(map, other));
        Assert.Empty(Played(map).Map!.NamedInStories);
    }

    // one needed village and one free, over many beginnings: the free one alone is taken
    private static void TheDragonSparesEelwick(WorldData world)
    {
        for (var seed = 1u; seed <= 40; seed++)
        {
            var s = MadeUpMap.Game(world, GameState.Wilderness, seed);
            Quests.StartDragon(s);
            Assert.True(s.Events.QuestExists(Quests.Dragon));
            Assert.Equal(Whole, Look(Village(s, "eelwick")));
            Assert.True(IsTaken(Village(s, "ashby")));
        }
    }

    // ---- the dragon over the months ----

    /// <summary>
    /// Sixty games of three years each, in every mode: dragons come, the needed village is as it was every month, the free one burns or is
    /// the dragon's own, and both happen.
    /// </summary>
    [Fact]
    public void OverManyMonthsTheDragonTakesOnlyTheFreeVillage()
    {
        var world = Played(Folder(["eelwick", "ashby"], """ "arrivals": [ { "at": "northland:eelwick", "card": 366 } ], """));
        var fates = new HashSet<int>();
        var came = 0;
        for (var seed = 1u; seed <= 60; seed++)
        {
            var s = MadeUpMap.Game(world, seed % 2 == 0 ? MadeUpMap.Harbour : GameState.Wilderness, seed);
            s.Behaviour = OriginalBehaviour.Of(Presets[seed % 3]);
            for (var month = 1; month <= 36; month++)
            {
                MonthlyUpdate.Run(s, month);
                Assert.Equal(Whole, Look(Village(s, "eelwick")));
                Assert.Equal(s.Events.QuestExists(Quests.Dragon), IsTaken(Village(s, "ashby")));
            }
            if (s.Events.QuestExists(Quests.Dragon))
            {
                came++;
                fates.Add(Village(s, "ashby").ArrivalCard);
            }
        }
        Assert.True(came >= 55, $"{came} dragons");
        Assert.Equal([Burnt, Chosen], fates.Order());
    }

    /// <summary>
    /// Every village is needed: the dragon does as the game's own where no village is near its lair. The quest begins at the lair with one of
    /// its four cards, no village changes, and of its four sorts the one with a village's maidens is drawn again: the same numbers as on a
    /// map without any village.
    /// </summary>
    [Fact]
    public void WithEveryVillageNeededTheDragonComesAsWhereThereIsNone()
    {
        var needed = Played(Folder(["eelwick", "ashby"], """ "arrivals": [ { "at": "northland:eelwick", "card": 366 }, { "at": "northland:ashby", "card": 367 } ], """));
        var none = Played(Folder([]));
        var sorts = new HashSet<int>();
        for (var seed = 1u; seed <= 80; seed++)
        {
            var (s, bare) = (MadeUpMap.Game(needed, GameState.Wilderness, seed), MadeUpMap.Game(none, GameState.Wilderness, seed));
            Quests.StartDragon(s);
            Quests.StartDragon(bare);
            Assert.All(["eelwick", "ashby"], id => Assert.Equal(Whole, Look(Village(s, id))));
            Assert.Equal((Drawn(bare), Quests.DragonSort(bare), Quests.DragonLair(bare), bare.Locations[Quests.DragonLair(bare)].ArrivalCard),
                (Drawn(s), Quests.DragonSort(s), Quests.DragonLair(s), s.Locations[Quests.DragonLair(s)].ArrivalCard));
            Assert.Contains(s.Locations[Quests.DragonLair(s)].ArrivalCard, new[] { 0x9B, 0x9C, 0x9D, 0x9E });
            sorts.Add(Quests.DragonSort(s));
        }
        Assert.Equal([1, 2, 3], sorts.Order());
    }

    /// <summary>
    /// That quest can be played to its end: from the lair, by the game's own cards, the party comes to the dragon and is rid of it, whichever
    /// of the four cards the lair has.
    /// </summary>
    [Fact]
    public void TheQuestIsFinishedWithEveryVillageSpared()
    {
        if (Files is null)
        {
            return;
        }
        var set = ModSet.Load([ModFolders.Read(Folder(["eelwick"], """ "arrivals": [ { "at": "northland:eelwick", "card": 366 } ], """))], game: GameData.For(Files));
        var world = GameData.With(Files, set.Records).MapWorld(MadeUpMap.FullName)!;
        var cards = new CardRegistry();
        var begun = new HashSet<int>();
        for (var seed = 1u; seed <= 24; seed++)
        {
            var s = MadeUpMap.Game(world, GameState.Wilderness, seed);
            var before = Look(Village(s, "eelwick"));
            Quests.StartDragon(s);
            var lair = Quests.DragonLair(s);
            begun.Add(s.Locations[lair].ArrivalCard);
            var choices = new Random((int)seed);
            // (some cards draw anew from the clock: a clock that stands still would bring the same day again and again)
            var clock = seed;
            s.ClockSeed = () => clock += 7;
            // to the lair and through the blighted land round it again and again, as a patient player would: a line of each card by chance,
            // and every roll against a member's skill a good one
            for (var visit = 0; visit < 400 && s.Events.QuestExists(Quests.Dragon); visit++)
            {
                (s.CurrentLocation, s.MapPosition) = (visit % 2 == 0 ? lair : GameState.Wilderness, s.Locations[lair].Position);
                var next = visit % 2 == 0 ? s.Locations[lair].ArrivalCard : Blight;
                for (var step = 0; step < 20 && next != Map && cards.Original.TryGetValue(next, out var card); step++)
                {
                    var c = new CardContext(s, world, new ScriptedScreen(choices.Next(4)))
                    {
                        PersonalNames = CardHarness.PersonalNames, Rolls = (below, drawn) => below >= 100 ? 0 : drawn,
                        OwnWords = text => Darklands.Content.Formats.Text.Strings.OriginalMessageText.OwnWords(text)!,
                    };
                    next = card.Run(c);
                    (s.PreviousCard, s.CurrentCard) = (card.Number, next);
                }
            }
            Assert.False(s.Events.QuestExists(Quests.Dragon), $"seed {seed}: the dragon lives");
            Assert.True(s.Events.ResolvedQuestExists(Quests.Dragon));
            Assert.Equal(0x62, s.Locations[lair].ArrivalCard);
            Assert.Equal(before, Look(Village(s, "eelwick")));
        }
        Assert.Equal(4, begun.Count);
    }

    // ---- quests that run ----

    /// <summary>
    /// The village a quest leads to by chance is needed while the quest runs, and no longer once it is done, failed or too late. The village
    /// where it was given is needed as long.
    /// </summary>
    [Theory]
    [InlineData(QuestStatus.Done)]
    [InlineData(QuestStatus.Failed)]
    [InlineData(QuestStatus.Expired)]
    public void ARandomGoalIsNeededWhileItsQuestRuns(QuestStatus end)
    {
        const string Quest = """
            "quests": { "hunt": { "title": "The hunt", "giver": { "name": "Old Tom" }, "destination": { "random": ["village"] }, "journal": { "asked": "Go." } } },
            """;
        var world = Played(Folder(["eelwick", "ashby", "holt", "mere"], Quest));
        var quest = ModSet.Load([ModFolders.Read(Folder(["eelwick", "ashby", "holt", "mere"], Quest))]).Played.Single().Quests.Single();
        Assert.Empty(world.Map!.NamedInStories);
        var goals = new HashSet<string>();
        for (var seed = 1u; seed <= 40; seed++)
        {
            var s = MadeUpMap.Game(world, world.Map.NumberOf("holt")!.Value, seed);
            s.MapPosition = Village(s, "holt").Position;
            var details = QuestDetails.Draw(s, s.Random.Below, quest)!;
            var goal = Assert.IsType<ModQuestTarget.OnAMap>(details.Destination).Id;
            goals.Add(goal);
            var hunt = new ModQuest { StartHour = ModStates.HourNumber(s.Date), Details = details };
            ModStates.Of(s, MadeUpMap.Mod).Quests["hunt"] = hunt;

            Quests.StartDragon(s);
            Assert.All(world.Map.Places.Where(p => p.Kind == "village").Select(p => p.Id), id => Assert.Equal(id != goal && id != "holt", IsTaken(Village(s, id))));

            // the quest is over, the dragon slain, and another comes
            if (end == QuestStatus.Expired)
            {
                hunt.DeadlineHour = ModStates.HourNumber(s.Date);
            }
            else
            {
                hunt.Status = end;
            }
            s.CurrentLocation = Quests.DragonLair(s);
            Quests.DragonSlain(s);
            Quests.StartDragon(s);
            Assert.True(IsTaken(Village(s, goal)));
            Assert.True(IsTaken(Village(s, "holt")));
        }
        Assert.Equal(["ashby", "eelwick", "mere"], goals.Order());
    }

    /// <summary>
    /// A quest done at its goal and paid where it was given: the giver's village is needed until the reward is fetched, the goal no longer.
    /// Once paid, or when nothing can be fetched any more, the dragon may have it.
    /// </summary>
    [Theory]
    [InlineData(QuestStatus.Done, false, true)]
    [InlineData(QuestStatus.Done, true, false)]
    [InlineData(QuestStatus.Failed, false, false)]
    [InlineData(QuestStatus.Expired, false, false)]
    public void TheGiversVillageIsNeededUntilTheRewardIsPaid(QuestStatus status, bool paid, bool needed)
    {
        const string Quest = """
            "quests": { "hunt": { "title": "The hunt", "destination": { "random": ["village"] }, "reward": { "florins": 5 }, "journal": { "asked": "Go." } } },
            """;
        var folder = Folder(["eelwick", "holt", "mere"], Quest);
        var world = Played(folder);
        var quest = ModSet.Load([ModFolders.Read(folder)]).Played.Single().Quests.Single();
        for (var seed = 1u; seed <= 40; seed++)
        {
            var s = MadeUpMap.Game(world, world.Map!.NumberOf("holt")!.Value, seed);
            s.MapPosition = Village(s, "holt").Position;
            var details = QuestDetails.Draw(s, s.Random.Below, quest)!;
            details.Paid = paid;
            var hunt = new ModQuest { StartHour = ModStates.HourNumber(s.Date), Details = details };
            if (status == QuestStatus.Expired)
            {
                hunt.DeadlineHour = ModStates.HourNumber(s.Date);
            }
            else
            {
                hunt.Status = status;
            }
            ModStates.Of(s, MadeUpMap.Mod).Quests["hunt"] = hunt;
            Quests.StartDragon(s);
            Assert.Equal(needed, !IsTaken(Village(s, "holt")));
            Assert.True(IsTaken(Village(s, ((ModQuestTarget.OnAMap)details.Destination!).Id)));
        }
    }

    // ---- where a random goal may be ----

    private static readonly QuestDestination AnyVillage = new(null, ["village"], "any");

    /// <summary>
    /// The village that gives its maidens to the dragon keeps that card for good, and one of a witch cult the cult's: no goal is drawn there,
    /// nor in a burnt one. With no other village left the quest leads nowhere, as where the map has none.
    /// </summary>
    [Fact]
    public void NoGoalIsDrawnWhereTheGamesStoryKeepsThePartyOut()
    {
        var world = Played(Folder(["eelwick", "ashby", "holt"]));
        var chosen = 0;
        for (var seed = 1u; seed <= 60; seed++)
        {
            var s = MadeUpMap.Game(world, MadeUpMap.Harbour, seed);
            Assert.Equal(3, QuestDetails.Candidates(s, AnyVillage).Count);
            Quests.StartDragon(s);
            chosen += s.Locations.Count(p => p.Icon == Icons.Village && p.ArrivalCard == Chosen);
            Assert.Empty(QuestDetails.Candidates(s, AnyVillage));
        }
        Assert.InRange(chosen, 5, 55);

        var cult = MadeUpMap.Game(world);
        Village(cult, "holt").ArrivalCard = Cult;
        Assert.Equal(new[] { "eelwick", "ashby" }.Select(id => Village(cult, id).Index), QuestDetails.Candidates(cult, AnyVillage));
        var quest = ModSet.Load([ModFolders.Read(Folder(["eelwick"], """
            "quests": { "hunt": { "title": "The hunt", "destination": { "random": ["village"] }, "journal": { "asked": "Go." } } },
            """))]).Played.Single().Quests.Single();
        foreach (var id in new[] { "eelwick", "ashby" })
        {
            Village(cult, id).ArrivalCard = Chosen;
        }
        Assert.Null(QuestDetails.Draw(cult, _ => throw new InvalidOperationException("a draw from nothing"), quest)!.Destination);
    }

    /// <summary>
    /// The same in the game's own lands. A mod's own village is another matter: it has its card back each time the party is on the road, and
    /// the card may be one of these because its author chose it.
    /// </summary>
    [Fact]
    public void NoGoalIsDrawnThereAtHomeEither()
    {
        if (Files is null)
        {
            return;
        }
        var home = GameData.For(Files).Original.World;
        var s = NewGame.Quickstart(home, 3);
        s.Data = home;
        s.CurrentLocation = 9;
        var before = QuestDetails.Candidates(s, AnyVillage);
        Assert.True(before.Count > 50, $"{before.Count} villages");
        (s.Locations[before[0]].ArrivalCard, s.Locations[before[1]].ArrivalCard) = (Chosen, Cult);
        Assert.Equal(before.Skip(2), QuestDetails.Candidates(s, AnyVillage));

        var beside = s.Locations[before[2]];
        NewPlaces.LayOn(s.Locations, [new NewPlace("a:mill", "village", "Mill", Icons.Village, beside.X, beside.Y, 2, Cult)]);
        Assert.Contains(Location.GameCount, QuestDetails.Candidates(s, AnyVillage, "a"));
    }

    /// <summary>A village that was burnt before stays burnt, though a story needs it now, and the next dragon leaves it so.</summary>
    [Fact]
    public void AVillageBurntBeforeStaysBurnt()
    {
        var world = Played(Folder(["eelwick", "ashby"], """ "arrivals": [ { "at": "northland:eelwick", "card": 366 } ], """));
        for (var seed = 1u; seed <= 20; seed++)
        {
            var s = MadeUpMap.Game(world, GameState.Wilderness, seed);
            var eelwick = Village(s, "eelwick");
            (eelwick.ArrivalCard, eelwick.Icon) = (Burnt, Icons.RuinedVillage);
            eelwick.Flags |= 0x20;
            var before = Look(eelwick);
            for (var month = 1; month <= 24; month++)
            {
                MonthlyUpdate.Run(s, month);
                Assert.Equal(before, Look(eelwick));
            }
        }
    }

    // ---- at home ----

    /// <summary>
    /// In the game's own lands nothing changes, in any mode, though a mod's story names villages there and a quest of it leads to one: the
    /// rule as it was, kept below, takes the same villages with the same draws.
    /// </summary>
    [Fact]
    public void AtHomeTheDragonTakesWhatItAlwaysTook()
    {
        if (Files is null)
        {
            return;
        }
        var home = GameData.For(Files).Original.World;
        string[] villages = [.. home.CreateLocations().Where(p => p.Icon == Icons.Village).Select(p => $"place:{p.Index}")];
        var story = string.Join(", ", villages.Chunk(6).Take(30)
            .Select(some => $$"""{ "at": "villageSquare", "card": 366, "text": "...ask.", "if": "{{string.Join(" or ", some.Select(v => $"at({v})"))}}" }"""));
        var set = ModSet.Load([ModFolders.Read(Folder(["eelwick"], $$""" "attachments": [ {{story}} ], """))], game: GameData.For(Files));
        Assert.True(set.Played.Count == 1, string.Join("\n", set.Log));
        var world = GameData.With(Files, set.Records).World;
        var taken = 0;
        foreach (var preset in Presets)
        {
            for (var seed = 1u; seed <= 150; seed++)
            {
                GameState Game()
                {
                    var s = NewGame.Quickstart(world, seed);
                    (s.Data, s.Behaviour) = (world, OriginalBehaviour.Of(preset));
                    s.CurrentLocation = seed % 3 == 0 ? GameState.Wilderness : (int)seed % Location.CityCount;
                    var goal = s.Locations.FindIndex(p => p.Icon == Icons.Village);
                    ModStates.Of(s, MadeUpMap.Mod).Quests["hunt"] = new ModQuest
                    {
                        Details = new ModQuestDetails { From = goal + (int)seed, Destination = new ModQuestTarget.Place(goal) },
                    };
                    return s;
                }
                var (now, then) = (Game(), Game());
                Quests.StartDragon(now);
                AsItWas(then);
                Assert.Equal(Drawn(then), Drawn(now));
                Assert.Equal(Quests.DragonSort(then), Quests.DragonSort(now));
                Assert.Equal(then.Locations.Select(Look), now.Locations.Select(Look));
                taken += now.Locations.Count(IsTaken);
            }
        }
        Assert.True(taken > 1000, $"{taken} villages");
    }

    // Quests.StartDragon as it stood before the maps' villages were spared, for home alone
    private static void AsItWas(GameState s)
    {
        int lair;
        if (s.Here is { } here)
        {
            lair = LocationRules.NearestOfType(s, here.X, here.Y, Icons.DragonLair);
        }
        else
        {
            var y = s.Random.Below(900);
            lair = LocationRules.NearestOfType(s, s.Random.Below(300), y, Icons.DragonLair);
        }
        var place = s.Locations[lair];
        var sort = s.Random.Below(4);
        place.ArrivalCard = sort switch { 0 => 0x9D, 1 => 0x9B, 2 => 0x9E, _ => 0x9C };
        var quest = s.Events[s.Events.Create(-2, lair, 0x5F, EventKinds.Quest, sort, LocationRules.NearestCity(s, place.X, place.Y), 0, EventLog.OneYear, 0, Quests.Dragon)]!;
        (quest.Data1, quest.Data2, quest.Data3) = (s.Random.Below(20) + 30, 4, s.Random.Below(16));
        var n = 0;
        foreach (var v in s.Locations.Skip(Location.CityCount).Take(s.GamePlaceCount - Location.CityCount)
            .Where(v => place.X - 40 <= v.X && place.X + 40 > v.X && place.Y - 80 <= v.Y && place.Y + 80 > v.Y && v.Icon == Icons.Village))
        {
            if (n++ == 0 && sort == 0)
            {
                v.ArrivalCard = Chosen;
                continue;
            }
            (v.ArrivalCard, v.Icon) = (Burnt, Icons.RuinedVillage);
            v.Flags |= 0x20;
        }
        if (n == 0 && sort == 0)
        {
            quest.Type = s.Random.Below(3) + 1;
        }
    }
}
