using Darklands.Cards;
using Darklands.Content;
using Darklands.Core;
using Darklands.Core.Characters;
using Darklands.Core.Randomness;
using Darklands.Core.Time;
using Darklands.Core.World;
using Darklands.Simulation;
using Darklands.Simulation.Mods;
using Darklands.Simulation.Overland;

namespace Darklands.Cards.Tests;

/// <summary>
/// The mods' events at spots of the travel map (docs/MODS.md "Map events"), on the map's own steps: without one nothing is asked or drawn;
/// a certain one draws nothing, so the game's later draws are the ones it would have made; the circle is round on the staggered rows; the
/// hour, the condition, the chance, once and again; no second start on the way back to the map; an arrival at a place comes first.
/// </summary>
public sealed class ModMapEventTests
{
    // the game's own generator, counting what is drawn
    private sealed class Counting(uint seed) : IRandomSource
    {
        private readonly MscRandom _random = new(seed);

        public List<(int Below, int Drawn)> Drawn { get; } = [];

        public int NextRaw() => _random.NextRaw();

        public int Below(int n)
        {
            var drawn = _random.Below(n);
            Drawn.Add((n, drawn));
            return drawn;
        }

        public int Scaled(int n) => _random.Scaled(n);

        public void Seed(uint seed) => _random.Seed(seed);
    }

    // "if": "state.asked", a flag of the mod (off until a test sets it)
    private static readonly CardCondition Asked = ModFolder.Parse("x", "m", """
        { "state": { "asked": { "kind": "flag" } }, "cards": [ { "number": 366, "savesAs": 12, "pages": [ { "text": "a", "next": 12 } ] } ],
          "mapEvents": [ { "id": "a", "at": [1, 2], "card": 366, "if": "state.asked" } ] }
        """).MapEvents[0].If!;

    // a party on a map of plains with one place far off, at noon
    private static (GameState State, OverlandTravel Travel, Counting Random, ModMapEvents? Events) Map(IReadOnlyList<MapEventEntry>? entries, int hour = 12, uint seed = 1)
    {
        var random = new Counting(seed);
        var state = new GameState(random)
        {
            Party = DefaultParty.Create(7, QuickstartTestNames.All),
            Date = new GameDate((short)hour, 10, 5, 1402),
        };
        for (var i = 0; i < 414; i++)
        {
            state.Locations.Add(new Location { Index = i, X = 900 + i, Y = 900, Icon = i < Location.CityCount ? 0 : 8, ArrivalCard = 100 + i });
        }
        var events = entries is null ? null : new ModMapEvents(entries, new CardContext(state, null!, new ScriptedScreen(0)));
        return (state, new OverlandTravel(state, OverlandTests.MapOf(60, 200, (_, _) => Terrain.Plains), _ => false) { ModMapEvents = events }, random, events);
    }

    private static MapEventEntry Event(string id = "hermit", int column = 30, int row = 100, int within = 1, int card = 366, EncounterTime when = EncounterTime.Any,
        int chance = 100, int? again = null, CardCondition? condition = null, bool mark = false) =>
        new("m", id, new MapSpot.Square(column, row), within, card, when, chance, again, condition, mark);

    // steps onto the middle of a square; the card of the mod's event that came up, or 0 (the game's own encounters count as none)
    private static int StepOn(OverlandTravel travel, int column, int row)
    {
        var result = travel.Step(column * WorldMap.TileWidth + (row % 2 == 1 ? 8 : 0), row * WorldMap.RowHeight - 6);
        return result.Card > CardRegistry.LastOriginalCard ? result.Card : 0;
    }

    // a walk east along row 100
    private static void Walk(OverlandTravel travel, int from, int to)
    {
        for (var x = from * WorldMap.TileWidth; x < to * WorldMap.TileWidth; x++)
        {
            travel.Step(x, 100 * WorldMap.RowHeight - 6);
        }
    }

    [Fact]
    public void WithoutAMapEventNothingIsAskedOrDrawnAndACertainOneChangesNoLaterDraw()
    {
        var plain = Map(null);
        Walk(plain.Travel, 2, 50);

        // no mod has one: the travel map has no events at all (DarklandsGame), and an empty list is the same
        var none = Map([]);
        Walk(none.Travel, 2, 50);
        Assert.Equal(plain.Random.Drawn, none.Random.Drawn);

        // one far from the way, and one on it whose condition does not hold: nothing drawn, nothing kept for a saved game
        var far = Map([Event(row: 160, chance: 30), Event("closed", chance: 30, condition: Asked)]);
        Walk(far.Travel, 2, 50);
        Assert.Equal(plain.Random.Drawn, far.Random.Drawn);
        Assert.True(ModStates.Of(far.State, "m").IsEmpty);

        // a certain one on the way: it takes the step it comes up at, without a draw; the walk's other steps draw as before, one step later
        var met = Map([Event()]);
        Walk(met.Travel, 2, 50);
        Assert.False(ModStates.Of(met.State, "m").IsEmpty);
        Assert.Equal(plain.Random.Drawn.Take(met.Random.Drawn.Count), met.Random.Drawn);
        Assert.InRange(plain.Random.Drawn.Count - met.Random.Drawn.Count, 1, 2);
    }

    [Theory]
    [InlineData(100)]
    [InlineData(101)]
    public void TheCircleIsRoundOnEvenAndOddRows(int row)
    {
        const int Within = 2;
        var entries = new[] { Event(row: row, within: Within) };
        for (var r = row - 10; r <= row + 10; r++)
        {
            for (var c = 26; c <= 34; c++)
            {
                Assert.Equal(MapSquares.Within(30, row, c, r, Within) ? 366 : 0, StepOn(Map(entries).Travel, c, r));
            }
        }
        // two squares east and west, eight rows north and south, no further
        Assert.Equal([366, 366, 366, 366, 0, 0, 0, 0],
            new[] { (32, row), (28, row), (30, row - 8), (30, row + 8), (33, row), (27, row), (30, row - 9), (30, row + 9) }.Select(s => StepOn(Map(entries).Travel, s.Item1, s.Item2)));
        // within 0: the very square
        Assert.Equal(366, StepOn(Map([Event(row: row, within: 0)]).Travel, 30, row));
        Assert.Equal(0, StepOn(Map([Event(row: row, within: 0)]).Travel, 30, row + 1));
    }

    [Fact]
    public void OnceIsOnceAndTheWayBackDoesNotStartItAgain()
    {
        var (state, travel, _, events) = Map([Event(mark: true)]);
        Assert.Equal([(30, 100)], events!.Marks());
        Assert.Equal(366, StepOn(travel, 29, 100));
        // the party stands where it met it, near no place, and leaving the cards for the map brings it back to the open country
        Assert.Equal((29, 100), (state.MapPosition.X, state.MapPosition.Y));
        Assert.True(ModStates.EncounterUnderWay(state));
        ModEncounters.AfterCard(state, CardDispatcher.OverlandMap);
        Assert.False(ModStates.EncounterUnderWay(state));
        Assert.Equal(GameState.Wilderness, state.CurrentLocation);
        // on the spot, out of the circle and back: never again, and no mark
        Assert.Equal(0, StepOn(travel, 30, 100));
        Assert.Equal(0, StepOn(travel, 40, 100));
        Assert.Equal(0, StepOn(travel, 30, 100));
        Assert.Empty(events.Marks());
    }

    [Fact]
    public void ARepeatedEventComesAgainAfterItsDaysOnceThePartyHasLeft()
    {
        var (state, travel, _, events) = Map([Event(again: 3, mark: true)]);
        Assert.Equal(366, StepOn(travel, 30, 100));
        // the days pass while the party stays: it does not come up under it
        state.Date = state.Date.AddHours(4 * GameDate.HoursPerDay);
        Assert.Equal(0, StepOn(travel, 30, 100));
        // left and back: again
        Assert.Equal(0, StepOn(travel, 40, 100));
        Assert.Equal(366, StepOn(travel, 30, 100));
        // left and back too soon: not yet, and no mark; waiting there until the days have passed: then
        Assert.Equal(0, StepOn(travel, 40, 100));
        state.Date = state.Date.AddHours(2 * GameDate.HoursPerDay);
        Assert.Equal(0, StepOn(travel, 30, 100));
        Assert.Empty(events!.Marks());
        state.Date = state.Date.AddHours(GameDate.HoursPerDay);
        Assert.Single(events.Marks());
        Assert.Equal(366, StepOn(travel, 30, 100));
    }

    [Fact]
    public void ItWaitsForItsHourAndItsCondition()
    {
        var (state, travel, _, events) = Map([Event(when: EncounterTime.Night, condition: Asked, mark: true)]);
        // by day, and at night while the condition does not hold: nothing, but it stays ready for a party that camps there
        Assert.Equal(0, StepOn(travel, 30, 100));
        state.Date = state.Date with { Hour = 23 };
        Assert.Equal(0, StepOn(travel, 30, 100));
        // the mark follows the condition, not the hour
        Assert.Empty(events!.Marks());
        ModStates.Of(state, "m").Write("asked", null, 1, null);
        Assert.Single(events.Marks());
        Assert.Equal(366, StepOn(travel, 30, 100));
        Assert.Equal(0, StepOn(Map([Event(when: EncounterTime.Day)], hour: 23).Travel, 30, 100));
        Assert.Equal(366, StepOn(Map([Event(when: EncounterTime.Day)]).Travel, 30, 100));
    }

    /// <summary>"at(city:0)" asks for the city nearest to where the party stands now, not to where it set out; a step without an event leaves both as they were.</summary>
    [Fact]
    public void AConditionOnThePlaceReadsTheSpot()
    {
        var atCity = ModFolder.Parse("x", "m", """
            { "cards": [ { "number": 366, "savesAs": 12, "pages": [ { "text": "a", "next": 12 } ] } ],
              "mapEvents": [ { "id": "a", "at": [1, 2], "card": 366, "if": "at(city:0)" }, { "id": "b", "at": [1, 2], "card": 366, "if": "at(city:1)" } ] }
            """).MapEvents;
        foreach (var (condition, card) in new[] { (atCity[0].If!, 366), (atCity[1].If!, 0) })
        {
            var (state, travel, _, _) = Map([Event(condition: condition)]);
            state.Locations[0] = new Location { Index = 0, X = 45, Y = 100, Icon = 0, ArrivalCard = 100 };
            state.Locations[1] = new Location { Index = 1, X = 4, Y = 100, Icon = 0, ArrivalCard = 101 };
            state.MapPosition = new MapPosition(8, 100);
            Assert.Equal(card, StepOn(travel, 30, 100));
        }
        // a step that starts nothing: where the party set out stays kept, as in the original
        var (still, walk, _, _) = Map([Event(column: 50)]);
        still.MapPosition = new MapPosition(8, 100);
        walk.Step(20 * WorldMap.TileWidth, 100 * WorldMap.RowHeight - 6);
        Assert.Contains(still.MapPosition.X, new[] { 8, 20 });
    }

    [Fact]
    public void AChanceIsDrawnOnceEachTimeThePartyComesNear()
    {
        var met = 0;
        for (uint seed = 0; seed < 200; seed++)
        {
            var (_, travel, random, _) = Map([Event(chance: 30)], seed: seed);
            var first = StepOn(travel, 30, 100) != 0;
            Assert.Equal((100, first), (random.Drawn[0].Below, random.Drawn[0].Drawn < 30));
            met += first ? 1 : 0;
            // staying in the circle draws nothing more for it; leaving and coming back draws again, unless it was met
            var before = random.Drawn.Count(d => d.Below == 100);
            StepOn(travel, 29, 100);
            StepOn(travel, 30, 101);
            Assert.Equal(before, random.Drawn.Count(d => d.Below == 100));
            StepOn(travel, 40, 100);
            StepOn(travel, 30, 100);
            Assert.Equal(before + (first ? 0 : 1), random.Drawn.Count(d => d.Below == 100));
        }
        Assert.InRange(met, 40, 80);
    }

    [Fact]
    public void OfTwoEventsDueTheFirstWrittenComesFirstAndTheOtherNext()
    {
        var (_, travel, _, _) = Map([Event("a"), Event("b", card: 367)]);
        Assert.Equal([366, 367, 0], [StepOn(travel, 30, 100), StepOn(travel, 30, 100), StepOn(travel, 30, 100)]);
    }

    /// <summary>On the game's own map: stepping onto a village beside the event enters the village; the event comes up on the next free square.</summary>
    [Fact]
    public void AnArrivalAtAPlaceComesFirst()
    {
        if (Darklands.Platform.LocalPaths.Get("game", "DARKLANDS_DIR") is not { } folder || !GameFiles.IsGameFolder(folder))
        {
            return;
        }
        var data = GameData.For(new GameFiles(folder));
        var squares = MapSquares.For(data);
        var state = new GameState(new Counting(1)) { Party = DefaultParty.Create(7, QuickstartTestNames.All), Date = new GameDate(12, 10, 5, 1402) };
        state.Locations.AddRange(data.World.CreateLocations());
        var village = state.Locations[128];
        var events = new ModMapEvents([Event(column: village.X, row: village.Y)], new CardContext(state, null!, new ScriptedScreen(0)));
        var travel = new OverlandTravel(state, squares.Map, _ => false) { ModMapEvents = events };
        int Step(int column, int row) => travel.Step(column * WorldMap.TileWidth + (row % 2 == 1 ? 8 : 0), row * WorldMap.RowHeight - 6).Card;
        Assert.Equal(village.ArrivalCard, Step(village.X, village.Y));
        Assert.True(ModStates.Of(state, "m").IsEmpty);
        var beside = squares.Circle(village.X, village.Y, 1).First(s => squares.WayTo(s.Column, s.Row) == SquareWay.OnFoot);
        Assert.Equal(366, Step(beside.Column, beside.Row));
    }

    /// <summary>The check on the game's map: a square in the sea or on an island is refused, one beside a city or in a stream is warned of.</summary>
    [Fact]
    public void TheCheckRefusesWhatCanNeverComeUp()
    {
        if (Darklands.Platform.LocalPaths.Get("game", "DARKLANDS_DIR") is not { } folder || !GameFiles.IsGameFolder(folder))
        {
            return;
        }
        var data = GameData.For(new GameFiles(folder));
        var squares = MapSquares.For(data);
        var ulm = data.World.CreateLocations()[64];
        var land = squares.FitSquares(squares.MainLand)[5000];
        Assert.Equal(0, Said(land.Column, land.Row, 0).Problems + Said(land.Column, land.Row, 0).Warnings);
        Assert.Equal((1, 0), Said(2, 60, 3));
        Assert.Equal((1, 0), Said(ulm.X, ulm.Y, 0));
        Assert.Equal((0, 1), Said(ulm.X, ulm.Y, 6));

        (int Problems, int Warnings) Said(int column, int row, int within)
        {
            var (problems, warnings) = ModMapEvents.Check([Event(column: column, row: row, within: within)], data);
            Assert.All(problems, p => Assert.Contains($"map event \"hermit\": the square [{column}, {row}] is ", p));
            return (problems.Count, warnings.Count);
        }
    }

    /// <summary>The mods as the game loads them: one with an event out at sea is not played and says why; one on land is, and its events reach the map.</summary>
    [Fact]
    public void AModWithASpotNobodyReachesIsNotPlayed()
    {
        if (Darklands.Platform.LocalPaths.Get("game", "DARKLANDS_DIR") is not { } folder || !GameFiles.IsGameFolder(folder))
        {
            return;
        }
        var data = GameData.For(new GameFiles(folder));
        var squares = MapSquares.For(data);
        var land = squares.FitSquares(squares.MainLand)[5000];
        (IReadOnlyList<MapEventEntry> Events, List<string> Log) Load(int column, int row)
        {
            var log = new List<string>();
            var set = ModSet.Load([new ModManifest("x", "spot-mod", $$"""
                { "version": "1.0", "cards": [ { "number": 366, "savesAs": 12, "name": "$Spot00", "pages": [ { "text": "a", "next": 12 } ] } ],
                  "mapEvents": [ { "id": "hermit", "at": [{{column}}, {{row}}], "card": 366 } ] }
                """, null)], log.Add, game: data);
            return (set.MapEvents, log);
        }
        Assert.Equal("hermit", Assert.Single(Load(land.Column, land.Row).Events).Id);
        var (none, said) = Load(2, 60);
        Assert.Empty(none);
        Assert.Contains(said, line => line.Contains("the event could never come up", StringComparison.Ordinal));
    }

    [Fact]
    public void AModsMapEventsAreReadAndTheBadOnesNamed()
    {
        const string Cards = """[ { "number": 366, "savesAs": 12, "pages": [ { "text": "a", "next": 12 } ] }, { "number": 367, "savesAs": 2, "pages": [ { "text": "a", "next": 12 } ] } ]""";
        static string Mod(string events) => $$"""{ "state": { "asked": { "kind": "flag" } }, "cards": {{Cards}}, "mapEvents": {{events}} }""";
        var mod = ModFolder.Parse("x", "m", Mod("""
            [ { "id": "hermit", "at": [152, 410], "within": 2, "card": 366, "when": "day", "chance": 40, "repeat": { "days": 7 }, "if": "state.asked", "mark": true },
              { "id": "plain", "at": [10, 20], "card": 367, "repeat": "once" } ]
            """));
        Assert.Empty(mod.Problems);
        var hermit = mod.MapEvents[0];
        Assert.Equal(new MapSpot.Square(152, 410), hermit.At);
        Assert.Equal(("m", "hermit", 2, 366, EncounterTime.Day, 40, 7, true), (hermit.Mod, hermit.Id, hermit.Within, hermit.Card, hermit.When, hermit.Chance, hermit.AgainDays, hermit.Mark));
        Assert.NotNull(hermit.If);
        var plain = mod.MapEvents[1];
        Assert.Equal((1, EncounterTime.Any, 100, (int?)null, false), (plain.Within, plain.When, plain.Chance, plain.AgainDays, plain.Mark));
        Assert.Contains(mod.Warnings, w => w.Contains("map event \"plain\": card 367 saves as card 2", StringComparison.Ordinal));

        foreach (var (entry, problem) in new[]
        {
            ("""{ "at": [1, 2], "card": 366 }""", "needs an \"id\""),
            ("""{ "id": "a b", "at": [1, 2], "card": 366 }""", "needs an \"id\""),
            ("""{ "id": "a", "card": 366 }""", "needs an \"at\""),
            ("""{ "id": "a", "at": [1], "card": 366 }""", "needs an \"at\""),
            ("""{ "id": "a", "at": { "quest": "delivery" }, "card": 366 }""", "which is not in the mod's \"quests\""),
            ("""{ "id": "a", "at": { "quest": "delivery", "x": 1 }, "card": 366 }""", "needs an \"at\""),
            ("""{ "id": "a", "at": [1, 2] }""", "needs a \"card\""),
            ("""{ "id": "a", "at": [1, 2], "card": 2 }""", "needs a \"card\""),
            ("""{ "id": "a", "at": [1, 2], "card": 366, "within": 11 }""", "\"within\" is a whole number"),
            ("""{ "id": "a", "at": [1, 2], "card": 366, "when": "dusk" }""", "\"when\" is"),
            ("""{ "id": "a", "at": [1, 2], "card": 366, "chance": 0 }""", "\"chance\" is a whole number from 1 to 100"),
            ("""{ "id": "a", "at": [1, 2], "card": 366, "repeat": "daily" }""", "\"repeat\" is \"once\""),
            ("""{ "id": "a", "at": [1, 2], "card": 366, "repeat": { "days": 0 } }""", "\"repeat\" is \"once\""),
            ("""{ "id": "a", "at": [1, 2], "card": 366, "mark": 1 }""", "\"mark\" is true"),
            ("""{ "id": "a", "at": [1, 2], "card": 366, "if": "nothing" }""", "\"if\""),
            ("""{ "id": "a", "at": [1, 2], "card": 366, "terrain": ["road"] }""", "not \"terrain\""),
        })
        {
            Assert.Contains(ModFolder.Parse("x", "m", Mod($"[ {entry} ]")).Problems, p => p.Contains(problem, StringComparison.Ordinal));
        }
        Assert.Contains(ModFolder.Parse("x", "m", Mod("""[ { "id": "a", "at": [1, 2], "card": 366 }, { "id": "a", "at": [3, 4], "card": 366 } ]""")).Problems,
            p => p.Contains("written twice", StringComparison.Ordinal));
        Assert.Contains(ModFolder.Parse("x", "m", Mod("{}")).Problems, p => p.Contains("must be a list", StringComparison.Ordinal));
    }
}
