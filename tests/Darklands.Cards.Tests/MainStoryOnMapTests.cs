using Darklands.Cards.Scripts;
using Darklands.Content;
using Darklands.Core;
using Darklands.Core.Events;
using Darklands.Core.Lands;
using Darklands.Core.Randomness;
using Darklands.Core.Rules;
using Darklands.Core.Time;
using Darklands.Core.World;
using Darklands.Persistence;
using Darklands.Simulation;
using Darklands.Simulation.Maps;
using Darklands.Simulation.Mods;

namespace Darklands.Cards.Tests;

/// <summary>
/// The game's main story, and its other quests as an author switches them (docs/MODS.md "The game's own quests"), on the made-up map with all
/// its places (<see cref="MadeUpMap.StoryWorld"/>). The rules are asked with made-up records; the cards of the story are played on the
/// player's own copy of the game.
/// </summary>
public sealed class MainStoryOnMapTests
{
    private const int Quay = 8, Closed = NewPlace.Closed;

    /// <summary>The story's places by their numbers: the sites of the sabbat, the devil's stones, the fortress and the castle.</summary>
    private const int Site = 106, SecondSite = 110, Stone = 95, SecondStone = 109, Fortress = 107, Castle = 108;

    private static readonly WorldData Told = MadeUpMap.Finished(MadeUpMap.Read(MadeUpMap.Write(MadeUpMap.StoryWorld())));

    private static readonly GameFiles? Files =
        Darklands.Platform.LocalPaths.Get("game", "DARKLANDS_DIR") is { } folder && GameFiles.IsGameFolder(folder) ? new GameFiles(folder) : null;

    private static WorldData WithSwitch(GameQuests off, params string[] without) =>
        MadeUpMap.Finished(MadeUpMap.Read(MadeUpMap.Write(MadeUpMap.StoryWorld(without))) with { SwitchedOff = off });

    private static uint Drawn(GameState s) => ((MscRandom)s.Random).State;

    private static TimedEvent? Planned(GameState s) =>
        s.Events.All().Select(e => e.Event).SingleOrDefault(e => e is { Kind: EventKinds.LocationFact, Type: 4, Tag: Quests.Sabbat });

    private static int[] Cards(GameState s, params int[] places) => [.. places.Select(p => s.Locations[p].ArrivalCard)];

    // ---- where it is told ----

    /// <summary>
    /// With all its places the story is there from the first day; without one of them, or switched off, its places are neither seen nor
    /// entered.
    /// </summary>
    [Fact]
    public void TheStoryNeedsItsThreeKindsOfPlace()
    {
        var s = MadeUpMap.Game(Told);
        Assert.True(MapQuests.CanStart(s, Quests.Sabbat));
        Assert.Equal([0x13D, 0x13D, 0x12A, 0x158, Closed, Closed], Cards(s, Site, SecondSite, Fortress, Castle, Stone, SecondStone));
        foreach (var world in MapInfo.StoryKinds.Select(kind => WithSwitch(GameQuests.None, kind)).Append(WithSwitch(GameQuests.Sabbat)))
        {
            Assert.False(world.Map!.HasMainStory);
            s = MadeUpMap.Game(world);
            Quests.StartSabbat(s);
            Assert.False(s.Events.QuestExists(Quests.Sabbat));
            Assert.All(s.Locations.Where(p => p.Icon is Icons.WitchSabbat or Icons.TemplarFortress or Icons.LastCastle or Icons.DevilsStone), p => Assert.Equal(Closed, p.ArrivalCard));
        }
    }

    /// <summary>
    /// Whatever the month, the first sabbat is on a day to come, within a year, at one of the map's sites; a year brings one after the other.
    /// </summary>
    [Fact]
    public void TheFirstSabbatIsAlwaysOnADayToCome()
    {
        for (var month = 0; month < 12; month++)
        {
            for (var seed = 1u; seed <= 12; seed++)
            {
                foreach (var day in new[] { 1, 28 })
                {
                    var s = MadeUpMap.Game(Told, MadeUpMap.Harbour, seed);
                    s.Date = new GameDate(9, (short)day, (short)month, 1402);
                    Quests.StartSabbat(s);
                    Assert.InRange(s.Date.DaysUntil(Planned(s)!.End), 1, 366);
                    Assert.Contains(Planned(s)!.Data1, new[] { Site, SecondSite });
                    Assert.Equal([0x13D, 0x13D], Cards(s, Site, SecondSite));
                }
            }
        }
    }

    /// <summary>The sabbats of two years: each opens its site for two days, and the next is planned.</summary>
    [Fact]
    public void TheSabbatsFollowOneAnother()
    {
        var s = MadeUpMap.Game(Told);
        Quests.StartSabbat(s);
        var nights = 0;
        var open = false;
        for (var day = 0; day < 730; day++)
        {
            TimePassage.Advance(s, 24);
            var now = Cards(s, Site, SecondSite).Contains(0x13E);
            nights += now && !open ? 1 : 0;
            open = now;
            Assert.NotNull(Planned(s));
        }
        Assert.InRange(nights, 2, 16);
    }

    /// <summary>A site its author has taken away with the sabbat planned there: the next month plans another.</summary>
    [Fact]
    public void ALostSabbatIsPlannedAnew()
    {
        var s = MadeUpMap.Game(Told);
        Quests.StartSabbat(s);
        s.Events.Remove(EventKinds.LocationFact, 4, -1, -1, Quests.Sabbat);
        Assert.Null(Planned(s));
        MonthlyUpdate.Run(s, 11);
        Assert.NotNull(Planned(s));
    }

    // ---- where the fortress and the castle go ----

    /// <summary>One of the stones is next; the place on whose square the party is comes not into it. With one stone nothing is drawn.</summary>
    [Fact]
    public void TheNextSiteIsOneOfTheDevilsStones()
    {
        var chosen = new HashSet<int>();
        for (var seed = 1u; seed <= 40; seed++)
        {
            chosen.Add(MapQuests.NextStorySite(MadeUpMap.Game(Told, Fortress, seed))!.Index);
        }
        Assert.Equal([Stone, SecondStone], chosen.Order());
        var s = MadeUpMap.Game(Told, Stone);
        var before = Drawn(s);
        Assert.Equal((SecondStone, before), (MapQuests.NextStorySite(s)!.Index, Drawn(s)));
        s.Locations[SecondStone].Icon = Icons.LastCastle;
        Assert.Null(MapQuests.NextStorySite(s));
    }

    // ---- the author's switches ----

    [Theory]
    [InlineData(GameQuests.Sabbat, Quests.Sabbat)]
    [InlineData(GameQuests.RobberKnights, Quests.RobberKnights)]
    [InlineData(GameQuests.Dragons, Quests.Dragon)]
    [InlineData(GameQuests.WildHunt, Quests.WildHunt)]
    [InlineData(GameQuests.Errands, Quests.Errand)]
    [InlineData(GameQuests.Mines, Quests.Mine)]
    public void ASwitchKeepsItsOwnQuestAwayAndNoOther(GameQuests off, int quest)
    {
        int[] all = [Quests.Sabbat, Quests.RobberKnights, Quests.Dragon, Quests.WildHunt, Quests.Errand, Quests.Mine];
        Assert.All(all, q => Assert.True(MapQuests.CanStart(MadeUpMap.Game(Told), q), $"quest {q}"));
        var s = MadeUpMap.Game(WithSwitch(off));
        Assert.All(all, q => Assert.Equal(q != quest, MapQuests.CanStart(s, q)));
        // and it is not begun by any of the ways it begins
        for (var month = 0; month < 14; month++)
        {
            TimePassage.AdvanceDays(s, 31);
        }
        Quests.StartQuest7(s);
        Assert.Equal(quest == Quests.WildHunt, !s.Events.QuestExists(Quests.WildHunt));
        Assert.False(quest is not (Quests.WildHunt or Quests.Errand or Quests.RobberKnights) && s.Events.QuestExists(quest));
    }

    /// <summary>The words of mod.json, and what the check says of a story that lacks something, has too much, or is switched off.</summary>
    [Fact]
    public void TheCheckTellsWhatTheStoryLacks()
    {
        IReadOnlyList<string> Said(string world, string more = "")
        {
            var mod = ModFolder.From(ModFolders.Read(MadeUpMap.Write(world, manifest: MadeUpMap.Manifest($$"""{ "newGame": "harbour"{{more}} }"""))));
            Assert.Empty(mod.Problems);
            var map = mod.Maps.Single();
            var (problems, warnings) = ModMapCheck.Check(map, MadeUpMap.Finished(map), MadeUpMap.Home);
            Assert.Empty(problems);
            return warnings;
        }
        Assert.DoesNotContain(Said(MadeUpMap.StoryWorld()), w => w.Contains("does not run", StringComparison.Ordinal));
        Assert.Contains("a devils-stone is not seen on the map until the main story moves its fortress or its castle there", Said(MadeUpMap.StoryWorld()));
        Assert.Contains("without a devils-stone, the templar-fortress and the last-castle do not come back once the party has been through them", Said(MadeUpMap.StoryWorld("devils-stone")));
        Assert.Contains("the game's main story does not run here: the map has no last-castle", Said(MadeUpMap.StoryWorld("last-castle")));
        Assert.Contains("the main story has one last-castle at a time, and the map has 2: the party may play through each of them",
            Said(MadeUpMap.StoryWorld().Replace("\"devils-stone\", \"x\": 21", "\"last-castle\", \"x\": 21", StringComparison.Ordinal)));
        var off = Said(MadeUpMap.StoryWorld(), """, "gameQuests": { "sabbat": false, "dragons": false, "mines": true }""");
        Assert.Contains("a last-castle stays hidden: \"gameQuests\" switches the game's main story off here", off);
        Assert.Contains("a dragon-lair stays hidden: \"gameQuests\" lets no dragon come here", off);
    }

    // ---- saved games ----

    private static SaveMods Saves(WorldData world) => new()
    {
        Active = [new(MadeUpMap.Mod, "Test Land", "1.0.0")],
        Maps = new Dictionary<string, Func<LandFiles>> { [MadeUpMap.FullName] = () => MapStart.FilesOf(world) },
    };

    private static GameState SavedAndLoaded(GameState s, WorldData written, WorldData read)
    {
        var path = Path.Combine(TempCopies.Create("rw-story-map-"), "SAVES");
        new SaveFolder(path) { Mods = Saves(written), RecordRules = true }.Save(s, "STORY", true, true);
        return new SaveFolder(path) { Mods = Saves(read), RecordRules = true }.Load("DKSAVE0.SAV", MadeUpMap.Home).State;
    }

    private static GameState Ashore(WorldData world)
    {
        var s = MadeUpMap.Game(MadeUpMap.Home, Quay);
        s.Behaviour = OriginalBehaviour.Of(RulePreset.Fixed);
        s.MapPosition = s.Here!.Position;
        Assert.True(new CardContext(s, (WorldData)s.Data, new ScriptedScreen(0)).SailTo(new(Crossing.NoLine, MapStart.FilesOf(world), MadeUpMap.Harbour, "Harbour Town")));
        return s;
    }

    /// <summary>
    /// The story begins at the first step ashore, and only there. A map that gets the missing kinds in a later version has the story from the
    /// next month on; one whose author switches it off lets what has begun go on.
    /// </summary>
    [Fact]
    public void ASavedStoryGoesOnAndANewVersionBringsOne()
    {
        var s = Ashore(Told);
        Assert.NotNull(Planned(s));
        var loaded = SavedAndLoaded(s, Told, WithSwitch(GameQuests.Sabbat));
        Assert.Equal((Planned(s)!.End, Planned(s)!.Data1), (Planned(loaded)!.End, Planned(loaded)!.Data1));
        Assert.Equal([0x13D, 0x13D, 0x12A, 0x158, Closed], Cards(loaded, Site, SecondSite, Fortress, Castle, Stone));

        var before = WithSwitch(GameQuests.None, "last-castle");
        s = Ashore(before);
        Assert.False(s.Events.QuestExists(Quests.Sabbat));
        Assert.Equal([Closed, Closed], Cards(s, Site, Fortress));
        loaded = SavedAndLoaded(s, before, Told);
        Assert.Equal([0x13D, 0x12A, 0x158], Cards(loaded, Site, Fortress, Castle));
        TimePassage.AdvanceDays(loaded, 31);
        Assert.True(loaded.Events.QuestExists(Quests.Sabbat));
    }

    // ---- the story's cards, on the player's own copy ----

    private static (GameState State, CardContext Context, ScriptedScreen Screen) OnTheRealMap(uint seed, int option, int place, string? world = null)
    {
        var set = ModSet.Load([ModFolders.Read(MadeUpMap.Write(world ?? MadeUpMap.StoryWorld()))], game: GameData.For(Files!));
        Assert.Single(set.Played);
        var data = GameData.With(Files!, set.Records);
        var s = NewGame.Quickstart(data.World, seed);
        s.Data = data.World;
        MapStart.Put(s, data.MapWorld(MadeUpMap.FullName)!, MadeUpMap.Harbour);
        s.CurrentLocation = place;
        s.MapPosition = s.Here?.Position ?? s.MapPosition;
        var screen = new ScriptedScreen(option);
        return (s, Context(s, screen), screen);
    }

    private static CardContext Context(GameState s, ScriptedScreen screen) => new(s, (WorldData)s.Data, screen)
    {
        PersonalNames = CardHarness.PersonalNames, OwnWords = text => Darklands.Content.Formats.Text.Strings.OriginalMessageText.OwnWords(text)!,
    };

    private static string Expanded(string text, CardContext c) => System.Text.Encoding.ASCII.GetString(TextVariables.Expand(System.Text.Encoding.ASCII.GetBytes(text), c));

    /// <summary>
    /// The night of the sabbat, played from its first card to its end by its cards alone, with many different choices: it comes back to the
    /// map or to a battle, and one of the ways goes through the summoning.
    /// </summary>
    [Fact]
    public void TheNightOfTheSabbatIsPlayedOnTheMap()
    {
        if (Files is null)
        {
            return;
        }
        var ends = new HashSet<int>();
        var seen = new HashSet<int>();
        for (var seed = 1u; seed <= 60; seed++)
        {
            var (s, _, _) = OnTheRealMap(seed, 0, GameState.Wilderness);
            Quests.StartSabbat(s);
            var site = Planned(s)!.Data1;
            while (s.Locations[site].ArrivalCard != 0x13E)
            {
                TimePassage.Advance(s, 24);
            }
            s.CurrentLocation = site;
            var card = 0x13E;
            for (var steps = 0; steps < 60 && card is > 0 and not 0x0C and < 366; steps++)
            {
                seen.Add(card);
                s.CurrentCard = card;
                card = new CardRegistry().Original[card].Run(Context(s, new ScriptedScreen((int)((seed + steps) % 6))));
            }
            ends.Add(card);
            Assert.True(card is 0x0C or -3 or -2 or -0x63, $"seed {seed} ended at {card}");
        }
        Assert.Contains(0x0C, ends);
        Assert.Contains(330, seen);   // the summoning, whose winning tells of the fortress
    }

    /// <summary>
    /// The demon prince of the fortress is beaten: the way to the castle is told, and the fortress stands elsewhere, where a stone was.
    /// </summary>
    [Theory]
    [InlineData(2)]
    [InlineData(1)]
    [InlineData(0)]
    public void TheFortressMovesToAStone(int stones)
    {
        if (Files is null)
        {
            return;
        }
        var (s, c, screen) = OnTheRealMap(5, 0, Fortress);
        Remove(s, stones);
        c.Events.Create(-2, Fortress, 0, 0x1C, 0x1D, 0, 0, 100, 0, 1);
        Assert.Equal(0x0C, new DemonPrinceAndTheSealedBook().Run(c));
        Assert.Contains("text 1", screen.Log);
        AssertMoved(s, Fortress, stones, Icons.TemplarFortress, 0x12A);
        // the castle beside it in the list is as it was, and the text knows the way there
        Assert.Equal((Icons.LastCastle, 0x158), (s.Locations[Castle].Icon, s.Locations[Castle].ArrivalCard));
        Assert.Contains("Town", Expanded("$LastCastleLocation.", c), StringComparison.Ordinal);
    }

    /// <summary>
    /// Both ends of the story: the castle stands elsewhere, the party in a city of the map, and only its cities think better of the party.
    /// </summary>
    [Theory]
    [InlineData(0, 2)]
    [InlineData(1, 2)]
    [InlineData(0, 0)]
    [InlineData(1, 1)]
    public void TheEndOfTheStory(int answer, int stones)
    {
        if (Files is null)
        {
            return;
        }
        var (s, c, _) = OnTheRealMap(9, answer, Castle);
        Remove(s, stones);
        var next = new BaphometsPlagues().Run(c);
        Assert.Equal(answer == 0 ? 0x0C : 0x1D, next);
        AssertMoved(s, Castle, stones, Icons.LastCastle, 0x158);
        Assert.InRange(s.CurrentLocation, 0, 2);
        Assert.All(s.Locations.Take(3), city => Assert.True(city.Reputation > 0));
        Assert.All(s.Locations.Skip(3).Take(Location.CityCount - 3), closed => Assert.Equal((ClosedPlace.Icon, 0), (closed.Icon, closed.Reputation)));
        // home knows nothing of it: its castle stands where it stood, its cities think as they did
        Assert.Equal((Icons.LastCastle, 0x158), (s.Lands.Home!.Places[191].Icon, s.Lands.Home.Places[191].ArrivalCard));
        Assert.All(s.Lands.Home.Places.Take(Location.CityCount), city => Assert.Equal(0, city.Reputation));
    }

    /// <summary>
    /// A whole round: from home to the map, its sabbat, its fortress, its castle, home again and back once more, the game saved and loaded
    /// after each. Each land keeps its own story: home's sabbat is still to come when the map's story is won, and the map's places are where
    /// the party left them. (The story's cards alone: the fortress and the castle themselves are played in MainStoryPlayedOnAMapTests.)
    /// </summary>
    [Fact]
    public void AWholeRoundWithTheGameSavedAtEachStep()
    {
        if (Files is null)
        {
            return;
        }
        var set = ModSet.Load([ModFolders.Read(MadeUpMap.Write(MadeUpMap.StoryWorld()))], game: GameData.For(Files));
        var data = GameData.With(Files, set.Records);
        var map = data.MapWorld(MadeUpMap.FullName)!;
        var step = "";
        GameState Reloaded(GameState s)
        {
            // a loaded game writes the same files again, to the byte
            Dictionary<string, string> Written(GameState game, out GameState read)
            {
                var path = Path.Combine(TempCopies.Create("rw-round-"), "SAVES");
                new SaveFolder(path) { Mods = Saves(map), RecordRules = true }.Save(game, "ROUND", true, true);
                read = new SaveFolder(path) { Mods = Saves(map), RecordRules = true }.Load("DKSAVE0.SAV", data.World).State;
                return Directory.GetFiles(path).ToDictionary(f => Path.GetFileName(f), f => Convert.ToHexString(File.ReadAllBytes(f)));
            }
            var first = Written(s, out var loaded);
            loaded.Behaviour = s.Behaviour;   // (the program sets the rules of a loaded game, the save folder only reads them)
            var second = Written(loaded, out _);
            Assert.Equal(first.Keys.Order(), second.Keys.Order());
            string Diff(string a, string b) => a.Length != b.Length ? $"{a.Length / 2} and {b.Length / 2} bytes" : string.Join(" ", Enumerable.Range(0, a.Length / 2)
                .Where(i => a.Substring(2 * i, 2) != b.Substring(2 * i, 2)).Take(24).Select(i => $"{i:X}:{a.Substring(2 * i, 2)}>{b.Substring(2 * i, 2)}"));
            var differ = first.Where(f => second[f.Key] != f.Value).Select(f => $"{step}: {f.Key}: {Diff(f.Value, second[f.Key])}").ToList();
            Assert.True(differ.Count == 0, string.Join("\n", differ));
            Assert.Equal((s.Data.Map?.FullName, s.CurrentLocation, s.Date), (loaded.Data.Map?.FullName, loaded.CurrentLocation, loaded.Date));
            return loaded;
        }
        void Sail(GameState s, WorldData to, int town) =>
            Assert.True(Context(s, new ScriptedScreen(0)).SailTo(new(Crossing.NoLine, MapStart.FilesOf(to), town, "the other side")), step);

        step = "at home";
        var s = NewGame.Quickstart(data.World, 11);
        (s.Data, s.Behaviour, s.CurrentLocation) = (data.World, OriginalBehaviour.Of(RulePreset.Fixed), Quay);
        s.MapPosition = s.Here!.Position;
        Quests.StartSabbat(s);
        var (homeNight, homeSite) = (Planned(s)!.End, Planned(s)!.Data1);
        s = Reloaded(s);

        step = "ashore";
        Sail(s, map, MadeUpMap.Harbour);
        Assert.Contains(Planned(s)!.Data1, new[] { Site, SecondSite });
        s = Reloaded(s);

        step = "after the sabbat";
        var site = Planned(s)!.Data1;
        while (s.Locations[site].ArrivalCard != 0x13E)
        {
            TimePassage.Advance(s, 24);
        }
        s.CurrentLocation = site;
        var card = 0x13E;
        for (var steps = 0; steps < 60 && card is > 0 and not 0x0C; steps++)
        {
            s.CurrentCard = card;
            card = new CardRegistry().Original[card].Run(Context(s, new ScriptedScreen(steps % 6)));
        }
        Assert.True(card is 0x0C or < 0, $"the sabbat ended at {card}");
        (s.CurrentLocation, s.CurrentCard) = (site, 0x0C);
        s = Reloaded(s);

        step = "after the fortress";
        s.CurrentLocation = Fortress;
        var c = Context(s, new ScriptedScreen(0));
        c.Events.Create(-2, Fortress, 0, 0x1C, 0x1D, 0, 0, 100, 0, 1);
        Assert.Equal(0x0C, new DemonPrinceAndTheSealedBook().Run(c));
        AssertMoved(s, Fortress, 2, Icons.TemplarFortress, 0x12A);
        s = Reloaded(s);
        AssertMoved(s, Fortress, 2, Icons.TemplarFortress, 0x12A);

        step = "after the castle";
        s.CurrentLocation = Castle;
        _ = new BaphometsPlagues().Run(Context(s, new ScriptedScreen(0)));
        s = Reloaded(s);
        Assert.Equal((Icons.DevilsStone, Closed), (s.Locations[Castle].Icon, s.Locations[Castle].ArrivalCard));
        var left = s.Locations.Select(p => (p.Icon, p.ArrivalCard)).ToList();
        var standing = s.Locations.Take(3).Select(p => p.Reputation).ToList();
        Assert.All(standing, r => Assert.True(r > 0));

        step = "home again";
        s.CurrentLocation = MadeUpMap.Harbour;
        Sail(s, data.World, Quay);
        s = Reloaded(s);
        Assert.Null(s.Data.Map);
        Assert.True(s.Events.QuestExists(Quests.Sabbat));
        Assert.True(Planned(s) is { } night && (night.End, night.Data1) == (homeNight, homeSite) || s.Date.DaysUntil(homeNight) <= 0, "home's sabbat is its own");
        Assert.Equal((Icons.LastCastle, 0x158), (s.Locations[191].Icon, s.Locations[191].ArrivalCard));
        Assert.All(s.Locations.Take(Location.CityCount), city => Assert.Equal(0, city.Reputation));

        step = "on the map once more";
        Sail(s, map, MadeUpMap.Harbour);
        s = Reloaded(s);
        Assert.Equal(standing, s.Locations.Take(3).Select(p => p.Reputation));
        Assert.Equal(left.Where((_, i) => i is not (Site or SecondSite)), s.Locations.Select(p => (p.Icon, p.ArrivalCard)).Where((_, i) => i is not (Site or SecondSite)));
    }

    /// <summary>
    /// The fortress first and the castle after it, three times, with none, one and two devil's stones of the author's, and with the game
    /// saved and loaded between the two. With a stone both are always there again; without one each is won once, and the place the one left
    /// is no stone for the other.
    /// </summary>
    [Theory]
    [InlineData(0, false)]
    [InlineData(1, false)]
    [InlineData(2, false)]
    [InlineData(0, true)]
    [InlineData(1, true)]
    [InlineData(2, true)]
    public void WonAgainAndAgainTheFortressAndTheCastleNeedAStone(int stones, bool saved)
    {
        if (Files is null)
        {
            return;
        }
        var story = stones == 0 ? MadeUpMap.StoryWorld("devils-stone") : MadeUpMap.StoryWorld();
        if (stones == 1)
        {
            // (the second stone is a cave)
            story = story.Replace("\"The Second Stone\", \"kind\": \"devils-stone\"", "\"The Second Stone\", \"kind\": \"cave\"", StringComparison.Ordinal);
        }
        var (s, _, _) = OnTheRealMap(7, 0, MadeUpMap.Harbour, story);
        s.Behaviour = OriginalBehaviour.Of(RulePreset.Fixed);
        var map = (WorldData)s.Data;
        Assert.Equal(stones, map.Map!.Places.Count(p => p.Kind == "devils-stone"));
        Location? Only(int icon) => s.Locations.Take(s.GamePlaceCount).SingleOrDefault(p => p.Icon == icon);
        void SaveAndLoad()
        {
            if (saved)
            {
                s = SavedAndLoaded(s, map, map);
                s.Behaviour = OriginalBehaviour.Of(RulePreset.Fixed);
                Assert.Equal(MadeUpMap.FullName, s.Data.Map?.FullName);
            }
        }
        for (var win = 1; win <= 3; win++)
        {
            var there = stones > 0 || win == 1;
            Assert.Equal((there, there), (Only(Icons.TemplarFortress) is not null, Only(Icons.LastCastle) is not null));
            if (!there)
            {
                break;
            }
            s.CurrentLocation = Only(Icons.TemplarFortress)!.Index;
            var c = Context(s, new ScriptedScreen(0));
            c.Events.Create(-2, s.CurrentLocation, 0, 0x1C, 0x1D, 0, 0, 100, 0, 1);
            Assert.Equal(0x0C, new DemonPrinceAndTheSealedBook().Run(c));
            Assert.Equal(stones > 0, Only(Icons.TemplarFortress) is not null);
            SaveAndLoad();
            s.CurrentLocation = Only(Icons.LastCastle)!.Index;
            _ = new BaphometsPlagues().Run(Context(s, new ScriptedScreen(0)));
            Assert.Equal((stones > 0, stones > 0), (Only(Icons.TemplarFortress) is not null, Only(Icons.LastCastle) is not null));
            SaveAndLoad();
        }
    }

    private static void Remove(GameState s, int left)
    {
        foreach (var number in new[] { SecondStone, Stone }.Skip(left))
        {
            s.Locations[number].Icon = 0x05;
        }
    }

    private static void AssertMoved(GameState s, int from, int stones, int icon, int card)
    {
        Assert.Equal((Icons.DevilsStone, Closed), (s.Locations[from].Icon, s.Locations[from].ArrivalCard));
        var now = s.Locations.Where(p => p.Icon == icon).ToList();
        Assert.Equal(stones == 0 ? 0 : 1, now.Count);
        Assert.All(now, p => Assert.Equal((card, true), (p.ArrivalCard, p.Index is Stone or SecondStone)));
    }

    /// <summary>Where no sabbat is to come, the cards that speak of one name no day and no place.</summary>
    [Fact]
    public void WithoutTheStoryNoDayAndNoPlaceIsNamed()
    {
        if (Files is null)
        {
            return;
        }
        var (_, c, _) = OnTheRealMap(3, 0, GameState.Wilderness, MadeUpMap.World());
        Assert.Equal("a night to come, far beyond the sea.", Expanded("$SabbatTime, $SabbatLocation.", c));
        Assert.InRange(c.SabbatLandmark(), 0, 2);
        var (s, told, _) = OnTheRealMap(3, 0, GameState.Wilderness);
        Quests.StartSabbat(s);
        Assert.Contains("Town", Expanded("$SabbatLocation.", told), StringComparison.Ordinal);
    }
}
