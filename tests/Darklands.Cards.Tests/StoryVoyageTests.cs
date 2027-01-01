using Darklands.Cards.Scripts;
using Darklands.Content;
using Darklands.Core;
using Darklands.Core.Economy;
using Darklands.Core.Lands;
using Darklands.Core.Time;
using Darklands.Core.World;
using Darklands.Persistence;
using Darklands.Simulation;
using Darklands.Simulation.Maps;
using Darklands.Simulation.Mods;
using Darklands.Simulation.Overland;

namespace Darklands.Cards.Tests;

/// <summary>
/// The sea as a story uses it (docs/MODS.md "Arrivals", "Passages" and "sail"): a voyage a card orders, a passage closed until a story opens it, and
/// the cards shown on coming to a place of the made-up map (<see cref="MadeUpMap"/>). Played on the player's own copy of the game, whose
/// lands are home.
/// </summary>
public sealed class StoryVoyageTests
{
    /// <summary>Docks with one free line for a passage only (Hamburg), and a town without docks (Nördlingen).</summary>
    private const int Quay = 9, SecondQuay = 0, Inland = 61, Gate = 0x5A, Map = 0x0C;

    private static readonly OriginalBehaviour Fixed = OriginalBehaviour.Of(RulePreset.Fixed);

    private static readonly GameFiles? Files =
        Darklands.Platform.LocalPaths.Get("game", "DARKLANDS_DIR") is { } folder && GameFiles.IsGameFolder(folder) ? new GameFiles(folder) : null;

    private const string State = """ "state": { "open": { "kind": "flag" } }, """;

    // the made-up map in a mod whose card 366 does this, 367 is another, 368 goes to the place's own card
    private static string Folder(string sail, string more = "", string ways = "", bool crossing = true, string map = "{ }", string second = "")
    {
        var folder = MadeUpMap.Write(MadeUpMap.World().Replace("\"places\": [", (crossing ? $$""" "crossings": [{ "city": "harbour", "homeCity": {{Quay}} }{{second}}], """ : "") + "\"places\": [", StringComparison.Ordinal),
            manifest: MadeUpMap.Manifest(map, $$"""
                {{State}} {{more}}
                "cards": [
                  { "number": 366, "savesAs": 12, "pages": [{ "id": "a", "text": "A.", "options": [{ "text": "...sail.", "do": {{sail}} {{ways}} }] }] },
                  { "number": 367, "savesAs": 12, "pages": [{ "id": "a", "text": "B.", "next": 12 }] },
                  { "number": 368, "savesAs": 12, "pages": [{ "id": "a", "text": "C.", "next": "arrival" }] }],
                """).Replace("\"kinds\": [\"world\"]", "\"kinds\": [\"cards\", \"world\"]", StringComparison.Ordinal));
        return folder;
    }

    private static (GameData Data, ModSet Set) Played(params string[] folders)
    {
        var set = ModSet.Load(folders.Select(f => ModFolders.Read(f)), game: GameData.For(Files!));
        Assert.True(set.Played.Count == folders.Length, string.Join("\n", set.Log));
        return (GameData.With(Files!, set.Records), set);
    }

    private static GameState AtHome(int city, OriginalBehaviour? rules = null)
    {
        var state = NewGame.Quickstart(GameData.For(Files!).Original.World, 5);
        state.Data = GameData.For(Files!).Original.World;
        state.Behaviour = rules ?? Fixed;
        (state.CurrentLocation, state.PreviousCard, state.CurrentCard) = (city, 6, 366);
        state.MapPosition = state.Locations[city].Position;
        state.City = state.Data.LoadCity(city);
        state.Date = state.Date with { Hour = 9 };
        state.Party.Purse = Money.From(50, 0, 0);
        return state;
    }

    // wired as DarklandsGame wires a game
    private static CardContext Context(GameState state, GameData data, ModSet set, ICardScreen? screen = null, Func<int, int, int>? rolls = null)
    {
        var c = new CardContext(state, (WorldData)state.Data, screen ?? new ScriptedScreen(0))
        {
            PersonalNames = CardHarness.PersonalNames, OwnWords = text => Darklands.Content.Formats.Text.Strings.OriginalMessageText.OwnWords(text)!,
        };
        c.Rolls = rolls;
        c.Crossings = () => Crossings.At(state, data, null, map => ModArrivals.IsOpen(set.Passages, c, map));
        c.Voyage = (map, town) => Crossings.Voyage(state, data, map, town);
        c.ArrivalInstead = set.Arrivals.Count > 0 ? new ModArrivals(set.Arrivals, c).At : null;
        var original = GameData.For(Files!).Original.World;
        c.CityStatesHere = () => ModCityStates.Of(state, set.CityStates, ((WorldData)state.Data).CreateLocations(), state.Data.Map is null ? original.CreateLocations() : []);
        return c;
    }

    private static int Run(GameState state, (GameData Data, ModSet Set) mods, int card = 366, ScriptedScreen? screen = null) =>
        mods.Set.Cards.Find(card)!.Run(Context(state, mods.Data, mods.Set, screen));

    // the river pirates' roll, one in five, made to bring them or not
    private static Func<int, int, int> Pirates(bool come) => (below, drawn) => below != 5 ? drawn : come ? 0 : 4;

    // ---- sail ----

    /// <summary>
    /// Out and home by a card: free, two to four days, to the crossing's town, and home as if the party had left from the crossing's harbour.
    /// </summary>
    [Theory]
    [InlineData(Quay)]
    [InlineData(Inland)]
    public void ACardTakesThePartyOverTheSeaAndBack(int city)
    {
        if (Files is null)
        {
            return;
        }
        var mods = Played(Folder("""{ "sail": "northland" }""", ways: """, "otherwise": 12"""));
        var s = AtHome(city);
        var (purse, day) = (s.Party.Purse, ModStates.HourNumber(s.Date));
        ModStates.SetInterrupted(s, new InterruptedMenu(6, 6));
        Assert.Equal(Gate, Run(s, mods));
        Assert.Equal((MadeUpMap.FullName, MadeUpMap.Harbour, purse), (s.Data.Map?.FullName, s.CurrentLocation, s.Party.Purse));
        Assert.InRange(ModStates.HourNumber(s.Date) - day, 48, 95);
        Assert.Null(ModStates.Interrupted(s));
        Assert.Equal((Quay, s.Lands.Home!.Places[Quay].Position), (s.Lands.Home.Place, s.Lands.Home.Square));

        var back = Played(Folder("""{ "sail": "home" }""", ways: """, "otherwise": 12"""));
        s.CurrentLocation = MadeUpMap.Hill;
        Assert.Equal(Gate, Run(s, back));
        Assert.Equal((null, Quay), (s.Data.Map, s.CurrentLocation));
        Assert.Equal(Quay, s.Lands.HarbourOf(MadeUpMap.FullName));
    }

    /// <summary>
    /// Home without a named town, with two crossings: from a town with a crossing where that leads, whatever harbour the party left from;
    /// from any other town to the harbour it left from, also once the game was saved and loaded; and in a game that began on the map to the
    /// harbour of the first crossing.
    /// </summary>
    [Theory]
    [InlineData(MadeUpMap.Hill, SecondQuay)]
    [InlineData(MadeUpMap.Harbour, Quay)]
    [InlineData(MadeUpMap.Isle, SecondQuay)]
    public void TheWayHomeWithTwoCrossings(int from, int to)
    {
        if (Files is null)
        {
            return;
        }
        var mods = Played(Folder("""{ "sail": "home" }""", ways: """, "otherwise": 12""", second: $$""", { "city": "isle", "homeCity": {{SecondQuay}} }"""));
        var s = AtHome(SecondQuay);
        // out by the ship the docks offer, not by a card
        Assert.True(Context(s, mods.Data, mods.Set).SailTo(Assert.Single(Context(s, mods.Data, mods.Set).Crossings!())));
        Assert.Equal((MadeUpMap.Isle, SecondQuay), (s.CurrentLocation, s.Lands.Home!.Place));
        s.CurrentLocation = from;
        var loaded = SavedAndLoaded(s, mods);
        foreach (var game in new[] { s, loaded })
        {
            Assert.Equal(Gate, Run(game, mods));
            Assert.Equal((null, to), (game.Data.Map, game.CurrentLocation));
        }

        var begun = AtHome(Inland);
        var map = mods.Data.ModMaps.Single();
        MapStart.Put(begun, mods.Data.MapWorld(map.FullName)!, from, map.Crossings[0].HomeCity);
        Run(begun, mods);
        Assert.Equal((null, from == MadeUpMap.Isle ? SecondQuay : Quay), (begun.Data.Map, begun.CurrentLocation));
    }

    /// <summary>
    /// A saved game that names no city at home as the harbour the party left: the ship comes to the first crossing's, or to some city of the
    /// game.
    /// </summary>
    [Theory]
    [InlineData(-1, true)]
    [InlineData(200, true)]
    [InlineData(30000, true)]
    [InlineData(-1, false)]
    [InlineData(30000, false)]
    public void WithoutAHarbourToGoBackToTheShipStillComesHome(int damaged, bool crossing)
    {
        if (Files is null)
        {
            return;
        }
        var s = AtHome(SecondQuay);
        var mods = Played(Folder("""{ "sail": "northland", "to": "hill" }""", ways: """, "otherwise": 12""", crossing: crossing, map: """{ "newGame": "harbour" }"""));
        Run(s, mods);
        Assert.Equal(MadeUpMap.Hill, s.CurrentLocation);
        s.Lands.Home!.Place = damaged;
        Run(s, Played(Folder("""{ "sail": "home" }""", ways: """, "otherwise": 12""", crossing: crossing, map: """{ "newGame": "harbour" }""")));
        Assert.Null(s.Data.Map);
        Assert.InRange(s.CurrentLocation, crossing ? Quay : 0, crossing ? Quay : Location.CityCount - 1);
    }

    private static GameState SavedAndLoaded(GameState s, (GameData Data, ModSet Set) mods)
    {
        var saves = new SaveMods
        {
            Active = mods.Set.Marks,
            SavedCardOf = n => mods.Set.Cards.ModCards.TryGetValue(n, out var card) ? card.SavesAs : null,
            HasCard = mods.Set.Cards.Contains,
            CardId = mods.Set.Cards.IdOf,
            CardNumber = mods.Set.Cards.NumberOf,
            Maps = MapStart.FilesOf(mods.Data),
            State = mods.Set.State,
        };
        var folder = new SaveFolder(Path.Combine(TempCopies.Create("rw-voyage-"), "SAVES")) { Mods = saves, RecordRules = true };
        folder.Save(s, "VOYAGE", true, true);
        var loaded = folder.Load("DKSAVE0.SAV", mods.Data.World).State;
        loaded.Behaviour = s.Behaviour;
        Assert.Equal((s.Data.Map?.FullName, s.CurrentLocation), (loaded.Data.Map?.FullName, loaded.CurrentLocation));
        return loaded;
    }

    /// <summary>
    /// A town without docks that is besieged shows its siege to a party a card brings there, on the very first visit; so does one at home,
    /// also when the game was loaded abroad and has not seen home since.
    /// </summary>
    [Fact]
    public void ABesiegedTownShowsItsSiegeToThoseWhoComeByShip()
    {
        if (Files is null)
        {
            return;
        }
        const string Siege = """
            "cityStates": { "besieged": { "title": "besieged", "conditions": ["siege"], "arrival": 367, "in": ["northland:hill", "city:61"],
              "dates": [ { "from": { "day": 1, "month": 1 }, "days": 365 } ] } },
            """;
        var mods = Played(Folder("""{ "sail": "northland", "to": "hill" }""", Siege, """, "otherwise": 12"""));
        var s = AtHome(Quay);
        Assert.Null(s.CityStates);
        Assert.Equal(367, Run(s, mods));
        Assert.Equal((MadeUpMap.FullName, MadeUpMap.Hill), (s.Data.Map?.FullName, s.CurrentLocation));

        var back = Played(Folder($$"""{ "sail": "home", "to": "city:{{Inland}}" }""", Siege, """, "otherwise": 12"""));
        var loaded = SavedAndLoaded(s, back);
        Assert.Null(loaded.Lands.Home!.CityStates);
        Assert.Equal(367, Run(loaded, back));
        Assert.Equal((null, Inland), (loaded.Data.Map, loaded.CurrentLocation));
    }

    /// <summary>
    /// A town first come to years after its siege began, and years before it ends, is besieged, also in a game loaded there.
    /// </summary>
    [Fact]
    public void ATownIsStillBesiegedForThoseWhoFirstComeYearsLater()
    {
        if (Files is null)
        {
            return;
        }
        const string Siege = """
            "cityStates": { "besieged": { "title": "besieged", "conditions": ["siege"], "arrival": 367, "in": ["northland:hill"],
              "dates": [ { "from": { "day": 1, "month": 9, "year": 1401 }, "until": { "day": 26, "month": 6, "year": 1406 } } ] } },
            """;

        var mods = Played(Folder("""{ "sail": "northland", "to": "hill" }""", Siege, """, "otherwise": 12"""));
        foreach (var (year, besieged) in new[] { (1400, false), (1403, true), (1407, false) })
        {
            var s = AtHome(Quay);
            s.Date = s.Date with { Year = (short)year };
            Assert.Equal(besieged, Run(s, mods) == 367);
            Assert.Equal((MadeUpMap.FullName, MadeUpMap.Hill), (s.Data.Map?.FullName, s.CurrentLocation));
            var loaded = SavedAndLoaded(s, mods);
            loaded.CityStates = Context(loaded, mods.Data, mods.Set).CityStatesHere!();
            Assert.Equal(besieged, loaded.CityStates!.At(MadeUpMap.Hill).Any());
        }
    }

    /// <summary>The card shown in the land arrived in, a named town, and what is done before the voyage.</summary>
    [Fact]
    public void TheNextCardIsShownInTheOtherLand()
    {
        if (Files is null)
        {
            return;
        }
        var mods = Played(Folder("""[{ "set": "open", "to": true }, { "sail": "northland", "to": "isle" }]""", ways: """, "next": 367, "otherwise": 12"""));
        var s = AtHome(Inland);
        Assert.Equal(367, Run(s, mods));
        Assert.Equal((MadeUpMap.FullName, MadeUpMap.Isle), (s.Data.Map?.FullName, s.CurrentLocation));
        Assert.Equal(1, ModStates.Of(s, MadeUpMap.Mod).Read("open", null, 0));
        var home = Played(Folder($$"""{ "sail": "home", "to": "city:{{Inland}}" }""", ways: """, "next": "arrival", "otherwise": 12"""));
        Assert.Equal(s.Lands.Home!.Places[Inland].ArrivalCard, Run(s, home));
        Assert.Equal((null, Inland), (s.Data.Map, s.CurrentLocation));
    }

    /// <summary>From the road to a map without a crossing: the nearest town at home is where the party left; a voyage home leads there.</summary>
    [Fact]
    public void FromTheRoadThePartyLeavesTheNearestTown()
    {
        if (Files is null)
        {
            return;
        }
        var mods = Played(Folder("""{ "sail": "northland", "to": "hill" }""", ways: """, "otherwise": 12""", crossing: false));
        Assert.Contains(mods.Set.Played[0].Warnings, w => w.Contains("nothing leads home again", StringComparison.Ordinal));
        var s = AtHome(Inland);
        s.MapPosition = new(s.Locations[Quay].X + 1, s.Locations[Quay].Y);
        // (an encounter: the game names the place nearest to the party, and it is in none)
        ModStates.SetEncounterUnderWay(s, true);
        // (a town without docks has no wharf: its gate)
        Assert.Equal(((WorldData)Played(Folder("""{ "hours": 1 }""", ways: """, "next": 12""")).Data.MapWorld(MadeUpMap.FullName)!).CreateLocations()[MadeUpMap.Hill].ArrivalCard, Run(s, mods));
        Assert.Equal((MadeUpMap.Hill, Quay), (s.CurrentLocation, s.Lands.Home!.Place));
        Assert.False(ModStates.EncounterUnderWay(s));
        Assert.Equal(Gate, Run(s, Played(Folder("""{ "sail": "home" }""", ways: """, "otherwise": 12""", crossing: false, map: """{ "newGame": "harbour" }"""))));
        Assert.Equal(Quay, s.CurrentLocation);
    }

    /// <summary>
    /// The Original rules, the land the party is in already, and a map that cannot be made: no hour passes, and the card goes on to its
    /// otherwise.
    /// </summary>
    [Fact]
    public void WhereNoShipSailsTheCardGoesOnOtherwise()
    {
        if (Files is null)
        {
            return;
        }
        var folder = Folder("""{ "sail": "northland" }""", ways: """, "next": 367, "otherwise": 6""");
        var mods = Played(folder);
        var old = AtHome(Quay, OriginalBehaviour.Original);
        var (date, draws) = (old.Date, ((Core.Randomness.MscRandom)old.Random).State);
        Assert.Equal(6, Run(old, mods));
        Assert.Equal((date, draws, null), (old.Date, ((Core.Randomness.MscRandom)old.Random).State, old.Data.Map));

        var s = AtHome(Quay);
        Run(s, mods);
        date = s.Date;
        Assert.Equal(6, Run(s, mods));
        Assert.Equal(date, s.Date);

        // a card without an otherwise ends where the party is
        var without = Played(Folder("""{ "sail": "northland" }""", ways: """, "next": 367"""));
        Assert.Contains(without.Set.Played[0].Warnings, w => w.Contains("\"sail\" needs an \"otherwise\"", StringComparison.Ordinal));
        old = AtHome(Quay, OriginalBehaviour.Original);
        Assert.Equal(old.Here!.ArrivalCard, Run(old, without));

        // a map that cannot be made: the player is told, by the town's name
        var broken = AtHome(Quay);
        var c = Context(broken, mods.Data, mods.Set, new ScriptedScreen(0));
        c.Voyage = (_, _) => new StoryVoyage("Harbour Town", null, new InvalidDataException("torn"));
        Exception? heard = null;
        c.NotSailed = e => heard = e;
        date = broken.Date;
        Assert.Equal(6, mods.Set.Cards.Find(366)!.Run(c));
        Assert.Equal((date, "torn", null), (broken.Date, heard?.Message, broken.Data.Map));
        Assert.Contains(((ScriptedScreen)c.Screen).Log, l => l.Contains("No ship sails to Harbour Town.", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("""{ "sail": "southland" }""", "", "the mod has no map \"southland\"")]
    [InlineData("""{ "sail": true }""", "", "a land is needed here")]
    [InlineData("""{ "sail": "northland", "to": "cave" }""", "", "has no city \"cave\"; it has harbour, hill, isle")]
    [InlineData("""{ "sail": "home", "to": "place:100" }""", "", "\"to\" is one of the game's towns")]
    [InlineData("""[{ "sail": "home" }, { "hours": 1 }]""", "", "a \"sail\" is the last thing a card does")]
    [InlineData("""{ "sail": "home" }""", """, "next": "a", "otherwise": 12""", "the card ends as the party sails")]
    [InlineData("""{ "sail": "home" }""", """, "next": "previous", "otherwise": 12""", "the card ends as the party sails")]
    [InlineData("""{ "sail": "home" }""", """, "test": { "skill": "Healing" }, "next": 12, "otherwise": 12""", "a choice that sails makes no test")]
    [InlineData("""{ "hours": 1, "to": "isle" }""", "", "\"to\" goes with")]
    public void AWrongVoyageIsSaid(string sail, string ways, string problem) =>
        Assert.Contains(problem, Assert.Single(ModFolder.From(ModFolders.Read(Folder(sail, ways: ways))).Problems), StringComparison.Ordinal);

    [Fact]
    public void AMapWithoutACrossingNeedsATown() => Assert.Contains("so \"sail\" needs a \"to\"",
        Assert.Single(ModFolder.From(ModFolders.Read(Folder("""{ "sail": "northland" }""", crossing: false))).Problems), StringComparison.Ordinal);

    /// <summary>A map nobody can come to is refused; a card of another mod that sails there is a way in.</summary>
    [Fact]
    public void AStoryIsAWayToAMap()
    {
        if (Files is null)
        {
            return;
        }
        var land = Folder("""{ "hours": 1 }""", ways: """, "next": 12""", crossing: false);
        ModSet Load(params ModManifest[] mods) => ModSet.Load(mods, game: GameData.For(Files!));
        Assert.Contains(Load(ModFolders.Read(land)).Mods[0].Problems.Concat(Load(ModFolders.Read(land)).Log), l => l.Contains("nobody can come here", StringComparison.Ordinal));
        var story = new ModManifest("x", "story", """
            { "name": "Story", "version": "1", "requires": { "test-land": "*" }, "cards": [{ "number": 366, "savesAs": 12, "pages": [
              { "id": "a", "text": "A.", "do": { "sail": "test-land:northland", "to": "isle" }, "otherwise": 12 }] }] }
            """, null);
        Assert.Equal(["test-land", "story"], Load(ModFolders.Read(land), story).Played.Select(m => m.Source.Id));
    }

    // ---- passages ----

    /// <summary>
    /// A closed passage is not on the docks' menu; it is once the story opens it, and stays after the party has used it, whatever the story
    /// says.
    /// </summary>
    [Theory]
    [InlineData(Quay)]
    public void APassageIsThereOnceTheStoryOpensIt(int city)
    {
        if (Files is null)
        {
            return;
        }
        var mods = Played(Folder("""{ "hours": 1 }""", """ "passages": [{ "to": "northland", "if": "state.open" }, { "to": "northland", "if": "fame >= 30000" }], """, """, "next": 12"""));
        Assert.Empty(mods.Set.Played[0].Problems);
        var s = AtHome(city);
        IReadOnlyList<Crossing> Lines() => Context(s, mods.Data, mods.Set).Crossings!();
        Assert.Empty(Lines());
        // the docks are the game's own then, draw for draw
        var (plain, closed) = (AtHome(city), AtHome(city));
        var (plainScreen, closedScreen) = (new ScriptedScreen(6), new ScriptedScreen(6));
        var game = Context(plain, mods.Data, mods.Set, plainScreen);
        game.Crossings = null;
        Assert.Equal(new Docks().Run(game), new Docks().Run(Context(closed, mods.Data, mods.Set, closedScreen)));
        Assert.Equal(plainScreen.Log, closedScreen.Log);
        Assert.Equal(((Core.Randomness.MscRandom)plain.Random).State, ((Core.Randomness.MscRandom)closed.Random).State);

        ModStates.Of(s, MadeUpMap.Mod).Write("open", null, 1, null);
        var passage = Assert.Single(Lines());
        Assert.True(Context(s, mods.Data, mods.Set).SailTo(passage));
        ModStates.Of(s, MadeUpMap.Mod).Write("open", null, 0, null);
        // home is never closed
        s.City = s.Data.LoadCity(s.CurrentLocation);
        Assert.True(Context(s, mods.Data, mods.Set).SailTo(Assert.Single(Lines())));
        s.City = s.Data.LoadCity(s.CurrentLocation);
        Assert.Single(Lines());
    }

    [Theory]
    [InlineData("""{ "to": "home", "if": "state.open" }""", "the way home is never closed")]
    [InlineData("""{ "to": "southland", "if": "state.open" }""", "the mod has no map \"southland\"")]
    [InlineData("""{ "to": "northland" }""", "needs an \"if\"")]
    [InlineData("""{ "to": "northland", "when": "day" }""", "knows to, if, not \"when\"")]
    public void AWrongPassageIsSaid(string passage, string problem) => Assert.Contains(problem,
        Assert.Single(ModFolder.From(ModFolders.Read(Folder("""{ "hours": 1 }""", $""" "passages": [{passage}], """, """, "next": 12"""))).Problems), StringComparison.Ordinal);

    // ---- arrivals ----

    private static readonly string Arrivals = $$"""
        "cityStates": { "besieged": { "title": "besieged", "conditions": ["siege"], "arrival": 367 } },
        "arrivals": [{ "at": "northland:harbour", "card": 368, "if": "state.open" }, { "at": "northland:harbour", "card": 366, "if": "fame >= 30000" }],
        """;

    /// <summary>From the weakest to the strongest: the place's own card, a city state's, an arrival, the game's own story.</summary>
    [Fact]
    public void WhichCardAnArrivalShows()
    {
        if (Files is null)
        {
            return;
        }
        var mods = Played(Folder("""{ "cityState": "besieged", "at": "northland:harbour" }""", Arrivals, """, "next": 12"""));
        var s = AtHome(Quay);
        Assert.True(Context(s, mods.Data, mods.Set).SailTo(Assert.Single(Context(s, mods.Data, mods.Set).Crossings!())));
        s.CityStates = ModCityStates.Of(s, mods.Set.CityStates, ((WorldData)s.Data).CreateLocations(), []);
        var c = Context(s, mods.Data, mods.Set, rolls: Pirates(false));
        var own = s.Here!.ArrivalCard;

        // walking into the harbour, a step onto the ground of the city
        var map = new WorldMap(Darklands.Content.Formats.Maps.WorldMapData.Decode(((WorldData)s.Data).WorldMapFile()!), s.Locations);
        int Arrived()
        {
            s.MapPosition = new(20, 15);
            var (x, y) = WorldMap.PixelOf(20, 13);
            var step = new OverlandTravel(s, map, _ => false) { ArrivalInstead = c.ArrivalInstead, CellUnderMarker = (_, _) => Terrain.City }.Step(x, y);
            Assert.Equal((StepOutcome.Arrived, MadeUpMap.Harbour), (step.Outcome, s.CurrentLocation));
            return step.Card;
        }
        Assert.Equal((own, Gate), (Arrived(), c.ComesByShip()));
        Run(s, mods);
        Assert.Equal((mods.Set.CityStates[0].Look.ArrivalCard, Gate), (Arrived(), c.ComesByShip()));
        ModStates.Of(s, MadeUpMap.Mod).Write("open", null, 1, null);
        var arrival = mods.Set.Arrivals[0].Card;
        Assert.Equal((arrival, arrival), (Arrived(), c.ComesByShip()));
        // the arrival's card leads on to what the place would have shown: by ship its wharf, until a card of the game's has run
        Assert.Equal(Gate, mods.Set.Cards.Find(arrival)!.Run(c));
        ModEvents.AfterCard(s, 5);
        Assert.Equal(mods.Set.CityStates[0].Look.ArrivalCard, mods.Set.Cards.Find(arrival)!.Run(c));
        s.Here.Flags |= Location.DestroyedFlag;
        Assert.Equal((own, Gate), (Arrived(), c.ComesByShip()));
    }

    /// <summary>A paid passage and a voyage of a card come to the arrival's card; at home no arrival is asked.</summary>
    [Fact]
    public void AnArrivalIsShownByShipToo()
    {
        if (Files is null)
        {
            return;
        }
        var mods = Played(Folder("""{ "sail": "northland" }""", Arrivals, """, "otherwise": 12"""));
        var s = AtHome(Quay);
        ModStates.Of(s, MadeUpMap.Mod).Write("open", null, 1, null);
        Assert.Null(new ModArrivals(mods.Set.Arrivals, Context(s, mods.Data, mods.Set)).At(MadeUpMap.Harbour));
        Assert.Equal(mods.Set.Arrivals[0].Card, mods.Set.Cards.Find(366)!.Run(Context(s, mods.Data, mods.Set, rolls: Pirates(false))));
    }

    /// <summary>
    /// The party looks at a town from the ship and sails on: the next town's arrival comes there too, and leads on to its wharf. Where none
    /// holds the menu of the wharf goes on with the next town, as ever. Pirates never come on this way.
    /// </summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AnArrivalIsShownWhereThePartySailsOnToo(bool open)
    {
        if (Files is null)
        {
            return;
        }
        var mods = Played(Folder("""{ "sail": "northland" }""", Arrivals, """, "otherwise": 12"""));
        var s = AtHome(Quay);
        Assert.True(Context(s, mods.Data, mods.Set).SailTo(Assert.Single(Context(s, mods.Data, mods.Set).Crossings!())));
        ModStates.Of(s, MadeUpMap.Mod).Write("open", null, open ? 1 : 0, null);
        (s.CurrentLocation, s.City, s.CurrentCard, s.PreviousCard) = (MadeUpMap.Isle, s.Data.LoadCity(MadeUpMap.Isle), Gate, Gate);
        // the ship lies at the first quay; the first of the wharf's lines "sail on", on a day a boat leaves for the harbour
        ModStates.SetCameByShip(s, true);
        while ((Darklands.Core.Rules.LocationRules.Query(s, MadeUpMap.Isle, 0x21) + s.Date.Day) % 3 != 0)
        {
            s.Date = s.Date with { Day = (short)(s.Date.Day + 1) };
        }
        var rolled = 0;
        CardContext C() => Context(s, mods.Data, mods.Set, new SailOnOnce(), (below, drawn) =>
        {
            rolled += below == 5 ? 1 : 0;
            return Pirates(true)(below, drawn);
        });
        if (!open)
        {
            Assert.Throws<AtTheMenuException>(() => new ArrivalByBoat().Run(C()));
        }
        else
        {
            var arrival = mods.Set.Arrivals[0].Card;
            Assert.Equal(arrival, new ArrivalByBoat().Run(C()));
            ModEvents.AfterCard(s, arrival);
            (s.PreviousCard, s.CurrentCard) = (Gate, arrival);
            Assert.Equal(Gate, mods.Set.Cards.Find(arrival)!.Run(C()));
        }
        Assert.Equal((MadeUpMap.Harbour, 0, open, false), (s.CurrentLocation, rolled, ModStates.CameByShip(s), ModStates.ArrivalToCome(s)));
    }

    // the wharf's first line "sail on", once
    private sealed class SailOnOnce : QuietScreen
    {
        private int _menus;

        protected override int Choose(IReadOnlyList<OptionState> options) => options.Count < 6 ? 0 : _menus++ == 0 ? 5 : throw new AtTheMenuException();
    }

    /// <summary>
    /// The river pirates find the boat at night, on its way: they come before the arrival's card, one time in five as ever, and the ship then
    /// comes in to the arrival and to its wharf, where nobody rolls for them again. So also in a game saved in between.
    /// </summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ThePiratesComeBeforeTheArrival(bool savedInBetween)
    {
        if (Files is null)
        {
            return;
        }
        const int PiratesAtNight = 0x11A;
        var mods = Played(Folder("""{ "sail": "northland" }""", Arrivals, """, "otherwise": 12"""));
        var s = AtHome(Quay);
        ModStates.Of(s, MadeUpMap.Mod).Write("open", null, 1, null);
        CardContext C() => Context(s, mods.Data, mods.Set, new StopAtTheMenu(), Pirates(true));
        void Next(int card)
        {
            ModEvents.AfterCard(s, card);
            (s.PreviousCard, s.CurrentCard) = (s.CurrentCard, card);
            s = savedInBetween ? SavedAndLoaded(s, mods) : s;
        }
        var arrival = mods.Set.Arrivals[0].Card;
        Assert.Equal(PiratesAtNight, mods.Set.Cards.Find(366)!.Run(C()));
        Next(PiratesAtNight);
        Assert.True(ModStates.ArrivalToCome(s));
        // their card ends at the wharf, which gives way to the arrival
        Next(Gate);
        Assert.Equal(arrival, new ArrivalByBoat().Run(C()));
        Next(arrival);
        // the arrival's card leads to the wharf, which shows itself now
        Assert.Equal(Gate, mods.Set.Cards.Find(arrival)!.Run(C()));
        Next(Gate);
        Assert.Throws<AtTheMenuException>(() => new ArrivalByBoat().Run(C()));
        // once the party has gone on, the wharf is the game's own again
        Next(5);
        Assert.Equal((false, false), (ModStates.CameByShip(s), ModStates.ArrivalToCome(s)));
        s.CurrentCard = Gate;
        Assert.Equal(PiratesAtNight, new ArrivalByBoat().Run(C()));
    }

    /// <summary>
    /// At home, and on a map where no arrival holds, nothing is rolled before the wharf: its card makes its own roll, as ever.
    /// </summary>
    [Fact]
    public void WithoutAnArrivalTheWharfRollsForThePiratesItself()
    {
        if (Files is null)
        {
            return;
        }
        var mods = Played(Folder("""{ "sail": "northland" }""", Arrivals, """, "otherwise": 12"""));
        var home = AtHome(Quay);
        var abroad = AtHome(Quay);
        Assert.True(Context(abroad, mods.Data, mods.Set).SailTo(Assert.Single(Context(abroad, mods.Data, mods.Set).Crossings!())));
        foreach (var s in new[] { home, abroad })
        {
            var before = ((Core.Randomness.MscRandom)s.Random).State;
            Assert.Equal(Gate, Context(s, mods.Data, mods.Set).ComesByShip());
            Assert.Equal(before, ((Core.Randomness.MscRandom)s.Random).State);
            Assert.Equal((false, false), (ModStates.CameByShip(s), ModStates.ArrivalToCome(s)));
            s.CurrentCard = Gate;
            Assert.Equal(CardContext.RiverPirates, new ArrivalByBoat().Run(Context(s, mods.Data, mods.Set, rolls: Pirates(true))));
        }
    }

    // a screen at which nobody chooses: the test sees that the card got as far as its menu
    private sealed class AtTheMenuException : Exception;

    private sealed class StopAtTheMenu : QuietScreen
    {
        protected override int Choose(IReadOnlyList<OptionState> options) => options.Count > 1 ? throw new AtTheMenuException() : 0;
    }

    [Theory]
    [InlineData("""{ "at": "city:3", "card": 367 }""", "\"at\" is a city or place of a map")]
    [InlineData("""{ "at": "northland:ile", "card": 367 }""", "did you mean \"isle\"?")]
    [InlineData("""{ "at": "northland:isle" }""", "needs a \"card\"")]
    [InlineData("""{ "at": "northland:isle", "card": 90 }""", "needs a \"card\"")]
    [InlineData("""{ "at": "northland:isle", "card": 367, "if": "state.nothing" }""", "nothing")]
    public void AWrongArrivalIsSaid(string arrival, string problem) => Assert.Contains(problem,
        Assert.Single(ModFolder.From(ModFolders.Read(Folder("""{ "hours": 1 }""", $""" "arrivals": [{arrival}], """, """, "next": 12"""))).Problems), StringComparison.Ordinal);
}
