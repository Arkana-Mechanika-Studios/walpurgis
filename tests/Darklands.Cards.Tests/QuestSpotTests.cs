using System.Text.Json.Nodes;
using Darklands.Content;
using Darklands.Content.Formats.Text.Strings;
using Darklands.Core;
using Darklands.Core.Randomness;
using Darklands.Core.Rules;
using Darklands.Core.World;
using Darklands.Persistence;
using Darklands.Simulation;
using Darklands.Simulation.Mods;
using Darklands.Simulation.Overland;

namespace Darklands.Cards.Tests;

/// <summary>
/// A mod's quest that leads to a spot on the travel map (docs/MODS.md "Quest details"): a random one is always empty land within a walk,
/// at the distance asked for; a fixed one is checked with the map; a quest without a spot draws what it always drew; the party is at the
/// spot when it is near it on the road; a map event stands where the quest leads; the spot's words; the companion file.
/// </summary>
public sealed class QuestSpotTests
{
    // Wittenberg, in the middle of the map
    private const int Start = 32;

    private static string Quest(string destination) =>
        $$""" "delivery": { "title": "To $deliveryDestination", "destination": {{destination}}, "journal": { "asked": "x" } } """;

    private const string Near = """{ "random": "spot", "distance": "near" }""";

    private const string Event = """{ "id": "meeting", "at": { "quest": "delivery" }, "card": 366, "within": 2, "mark": true }""";

    private static ModFolder Mod(string destination, string events = Event, string pages = """{ "id": "p", "text": "x", "next": 12 }""") =>
        ModFolder.Parse("x", "m", $$"""
            { "version": "1.0", "quests": { {{Quest(destination)}} }, "mapEvents": [ {{events}} ],
              "cards": [ { "number": 366, "savesAs": 12, "name": "$Test00", "pages": [ {{pages}} ] } ] }
            """);

    // the game's own generator, noting what each draw is asked below
    private sealed class Noting(uint seed) : IRandomSource
    {
        private readonly MscRandom _random = new(seed);

        public List<int> Asked { get; } = [];

        public int NextRaw() => _random.NextRaw();

        public int Below(int n)
        {
            Asked.Add(n);
            return _random.Below(n);
        }

        public int Scaled(int n) => _random.Scaled(n);

        public void Seed(uint seed) => _random.Seed(seed);
    }

    private static GameState Game(int place = Start, uint seed = 1)
    {
        var state = CardHarness.NewGame(seed, place);
        state.Data = CardHarness.World!;
        state.Date = new Core.Time.GameDate(8, 10, 3, 1488);
        return state;
    }

    private static CardContext Context(GameState state) =>
        new(state, CardHarness.World!, new ScriptedScreen(-1)) { PersonalNames = CardHarness.PersonalNames, OwnWords = text => OriginalMessageText.OwnWords(text)! };

    private static ModQuest Begin(GameState state, ModFolder mod)
    {
        new CardAction.StartQuest(mod.Quests[0], null, "asked").Apply(Context(state));
        return ModStates.All(state)["m"].Quests["delivery"];
    }

    private static (int Column, int Row) SpotOf(ModQuest quest) =>
        Assert.IsType<ModQuestTarget.Square>(quest.Details!.Destination) is var square ? (square.Column, square.Row) : default;

    // the party out on the road, at a square
    private static void Walk(GameState state, (int Column, int Row) to)
    {
        state.CurrentLocation = GameState.Wilderness;
        state.MapPosition = new MapPosition(to.Column, to.Row);
    }

    // ---- the draw ------------------------------------------------------------------------------------------------------------

    [Fact]
    public void ARandomSpotIsAlwaysEmptyLandWithinAWalkAtTheDistanceAskedForFromEveryCity()
    {
        if (!CardHarness.Available)
        {
            return;
        }
        var bands = new[] { "near", "medium", "far", "any" };
        var mods = bands.Select(b => Mod($$"""{ "random": "spot", "distance": "{{b}}" }""")).ToList();
        var drawn = new HashSet<(int, int)>();
        for (var city = 0; city < Location.CityCount; city++)
        {
            // each city with one distance in turn, the two on the island with all four
            for (var band = city is 2 or 3 ? 0 : city % 4; band < (city is 2 or 3 ? 4 : city % 4 + 1); band++)
            {
                var state = Game(city, (uint)(city * 7 + band + 1));
                var squares = OnFoot.SquaresOf(state)!;
                var from = OnFoot.StandingAt(state);
                var spots = QuestDetails.Spots(state, bands[band]);
                // every spot that could be drawn, not only the one that is
                Assert.DoesNotContain(spots.Select(s => squares.IsFit(s.Column, s.Row, from)), fit => !fit);
                var here = state.Locations[city];
                var spot = SpotOf(Begin(state, mods[band]));
                Assert.True(squares.IsFit(spot.Column, spot.Row, from));
                Assert.Equal(SquareKind.Land, squares.KindOf(spot.Column, spot.Row));
                var (least, most) = QuestDestination.Bands[bands[band]];
                var distance = LocationRules.Distance(here.X, here.Y, spot.Column, spot.Row);
                // the island's two cities have no land further off: the furthest of it, not nothing
                if (spots.Any(s => LocationRules.Distance(here.X, here.Y, s.Column, s.Row) is var d && d >= least && d <= most))
                {
                    Assert.InRange(distance, least, most);
                }
                else
                {
                    Assert.Contains(city, new[] { 2, 3 });
                }
                drawn.Add(spot);
            }
        }
        // chance, not one favourite: hardly two alike
        Assert.True(drawn.Count > Location.CityCount * 9 / 10, $"{drawn.Count} different spots");
    }

    [Fact]
    public void ManySeedsDrawSpotsOverTheWholeMap()
    {
        if (!CardHarness.Available)
        {
            return;
        }
        var mod = Mod("""{ "random": "spot" }""");
        var state = Game();
        var squares = OnFoot.SquaresOf(state)!;
        var spots = QuestDetails.Spots(state, "any");
        var place = new Dictionary<(int, int), int>();
        for (var i = 0; i < spots.Count; i++)
        {
            place[spots[i]] = i;
        }
        // more squares than one draw of the generator has numbers, and all of the list is used
        Assert.True(spots.Count > 0x8000);
        var tenths = new int[10];
        for (var seed = 1u; seed <= 100; seed++)
        {
            state.Random.Seed(seed * 7919);
            var spot = Assert.IsType<ModQuestTarget.Square>(QuestDetails.Draw(state, state.Random.Below, mod.Quests[0])!.Destination);
            Assert.True(squares.IsFit(spot.Column, spot.Row, OnFoot.StandingAt(state)));
            tenths[(int)(place[(spot.Column, spot.Row)] * 10L / spots.Count)]++;
        }
        Assert.All(tenths, n => Assert.InRange(n, 2, 25));
    }

    [Fact]
    public void ASpotTakesTwoDrawsAFixedOneNoneAndAQuestWithoutASpotDrawsWhatItAlwaysDid()
    {
        if (!CardHarness.Available)
        {
            return;
        }
        List<int> Asked(string destination)
        {
            var random = new Noting(5);
            QuestDetails.Draw(Game(), random.Below, Mod(destination, "").Quests[0]);
            return random.Asked;
        }
        Assert.Equal([0x8000, 0x8000], Asked(Near));
        Assert.Empty(Asked("""{ "square": [152, 410] }"""));
        Assert.Empty(Asked("""{ "place": "city:12" }"""));
        // one draw among the places, no more
        var cities = QuestDetails.Candidates(Game(), new QuestDestination(null, ["city"], "near")).Count;
        Assert.Equal([cities], Asked("""{ "random": ["city"], "distance": "near" }"""));
        // no details at all: nothing drawn, nothing kept
        var none = new Noting(5);
        Assert.Null(QuestDetails.Draw(Game(), none.Below, new QuestDeclaration("m", "ring", "t", [])));
        Assert.Empty(none.Asked);
    }

    [Fact]
    public void WithoutTheMapsFileARandomSpotLeadsNowhereAndDrawsNothing()
    {
        // the harness's own world without the game's files
        var state = new GameState(new Noting(1)) { Date = new Core.Time.GameDate(8, 10, 3, 1488), CurrentLocation = GameState.Wilderness };
        for (var i = 0; i < 414; i++)
        {
            state.Locations.Add(new Location { Index = i, X = i, Y = 10, Icon = i < Location.CityCount ? 0 : 8 });
        }
        state.Data = NoGameData.Instance;
        var details = QuestDetails.Draw(state, state.Random.Below, Mod(Near).Quests[0]);
        Assert.Null(details!.Destination);
        Assert.Empty(((Noting)state.Random).Asked);
        Assert.False(QuestDetails.AtDestination(state, new ModQuest { Details = details }));
    }

    // ---- at the destination ----------------------------------------------------------------------------------------------------

    [Fact]
    public void ThePartyIsAtTheSpotOnTheRoadWithinThreeSquaresOfIt()
    {
        if (!CardHarness.Available)
        {
            return;
        }
        var state = Game();
        var quest = Begin(state, Mod(Near));
        var (column, row) = SpotOf(quest);
        Assert.False(QuestDetails.AtDestination(state, quest));
        foreach (var (dc, dr, at) in new[] { (0, 0, true), (3, 0, true), (-3, 0, true), (0, 12, true), (0, -12, true), (4, 0, false), (0, 14, false) })
        {
            Walk(state, (column + dc, row + dr));
            Assert.Equal(at, QuestDetails.AtDestination(state, quest));
            Assert.Equal(at, MapSquares.Within(column, row, column + dc, row + dr, QuestDestination.SpotReach));
        }
        // in a place beside it the party is in that place, not at the spot
        (state.CurrentLocation, state.MapPosition) = (Start, new MapPosition(column, row));
        Assert.False(QuestDetails.AtDestination(state, quest));
    }

    // ---- a map event where the quest leads ---------------------------------------------------------------------------------------

    [Fact]
    public void AMapEventStandsWhereTheQuestLeadsWhileItIsActive()
    {
        if (!CardHarness.Available)
        {
            return;
        }
        var mod = Mod(Near);
        Assert.Empty(mod.Problems);
        Assert.DoesNotContain(mod.Warnings, w => w.Contains("map event", StringComparison.Ordinal));
        var state = Game();
        var events = new ModMapEvents(mod.MapEvents, Context(state));
        Assert.Empty(events.Marks());
        Assert.Null(events.At(100, 400));
        var quest = Begin(state, mod);
        var spot = SpotOf(quest);
        Assert.Equal([spot], events.Marks());
        Walk(state, spot);
        Assert.Null(events.At(spot.Column + 3, spot.Row));
        Assert.Equal("meeting", events.At(spot.Column + 2, spot.Row)!.Id);
        // met: no mark, not again
        Assert.Empty(events.Marks());
        Assert.Null(events.At(spot.Column + 9, spot.Row));
        Assert.Null(events.At(spot.Column, spot.Row));
        // forgotten and started anew two days later: another spot, and the event comes up there
        ModStates.All(state)["m"].Quests.Remove("delivery");
        state.Date = state.Date with { Day = (short)(state.Date.Day + 2) };
        var again = SpotOf(Begin(state, mod));
        Assert.Equal([again], events.Marks());
        Assert.NotNull(events.At(again.Column, again.Row));
        // over: the event is nowhere
        foreach (var status in new[] { QuestStatus.Done, QuestStatus.Failed })
        {
            ModStates.All(state)["m"].Quests["delivery"].Status = status;
            Assert.Null(mod.MapEvents[0].At.In(state));
        }
        // past its deadline too
        ModStates.All(state)["m"].Quests["delivery"] = new ModQuest { DeadlineHour = 0, Details = quest.Details };
        Assert.Null(mod.MapEvents[0].At.In(state));
    }

    [Fact]
    public void TheConditionOfAnEventReadsTheRoadNotThePlaceNearby()
    {
        if (!CardHarness.Available)
        {
            return;
        }
        var mod = Mod(Near, """{ "id": "meeting", "at": { "quest": "delivery" }, "card": 366, "if": "quest.delivery.atDestination and not quest.delivery.atGiver" }""");
        Assert.Empty(mod.Problems);
        var state = Game();
        var spot = SpotOf(Begin(state, mod));
        // as a step asks it: the place the game notices nearby is the one the quest was given in
        (state.CurrentLocation, state.MapPosition) = (Start, new MapPosition(spot.Column, spot.Row));
        Assert.NotNull(new ModMapEvents(mod.MapEvents, Context(state)).At(spot.Column, spot.Row));
        Assert.True(ModStates.EncounterUnderWay(state));
        // one that does not hold leaves no encounter under way
        var other = Mod(Near, """{ "id": "meeting", "at": { "quest": "delivery" }, "card": 366, "if": "quest.delivery.atGiver" }""");
        var plain = Game();
        spot = SpotOf(Begin(plain, other));
        (plain.CurrentLocation, plain.MapPosition) = (Start, new MapPosition(spot.Column, spot.Row));
        Assert.Null(new ModMapEvents(other.MapEvents, Context(plain)).At(spot.Column, spot.Row));
        Assert.False(ModStates.EncounterUnderWay(plain));
    }

    [Fact]
    public void AScenarioStartsAtTheSpotOfAQuestGivenInTheNearestCity()
    {
        if (!CardHarness.Available)
        {
            return;
        }
        var state = Game();
        var here = state.Locations[Start];
        var quest = new ScenarioQuest { Mod = "m", Id = "delivery", Entries = ["asked"], DestinationSquare = [here.X, here.Y + 4] };
        var scenario = GameScenario.FromJson(new GameScenario { Card = 366, Place = Start, ModEncounter = true, ModQuests = [quest] }.ToJson(), out _)!;
        scenario.Apply(state, quests: Mod(Near).Quests);
        var started = ModStates.All(state)["m"].Quests["delivery"];
        Assert.Equal((here.X, here.Y + 4), SpotOf(started));
        Assert.True(QuestDetails.AtDestination(state, started));
        Assert.False(started.Details!.OnRoad);
        Assert.InRange(started.Details.From, 0, Location.CityCount - 1);
    }

    // ---- the words -------------------------------------------------------------------------------------------------------------

    [Fact]
    public void ASpotIsNamedByItsGroundAndItsWayFromTheNearestCity()
    {
        QuestSpeech Speech(SpotLook? look) => new()
        {
            Words = t => OriginalMessageText.OwnWords(t)!, Place = i => i == 7 ? "Ulm" : "?", Spot = (_, _) => look, Item = _ => "", Name = (_, _) => "", Money = _ => "", ModText = _ => null,
        };
        string? Name(SpotLook? look) => QuestWords.DestinationName(new ModQuestDetails { Destination = new ModQuestTarget.Square(1, 2) }, Speech(look));
        Assert.Equal("a spot in the forest, two days north of Ulm", Name(new SpotLook(SpotGround.Woods, 7, SpotWay.North, SpotWalk.Days, 2)));
        Assert.Equal("a spot on the road, a day south-west of Ulm", Name(new SpotLook(SpotGround.Road, 7, SpotWay.SouthWest, SpotWalk.Day, 0)));
        Assert.Equal("a spot in the open country, half a day east of Ulm", Name(new SpotLook(SpotGround.Open, 7, SpotWay.East, SpotWalk.HalfDay, 0)));
        Assert.Equal("a spot in the hills, a short walk north-west of Ulm", Name(new SpotLook(SpotGround.Hills, 7, SpotWay.NorthWest, SpotWalk.Short, 0)));
        Assert.Null(Name(null));
        foreach (var id in Enum.GetValues<SpotGround>().Select(QuestWordTexts.Ground).Concat(Enum.GetValues<SpotWay>().Select(QuestWordTexts.Way)))
        {
            Assert.NotNull(OriginalMessageText.OwnWords(GameText.Of(id)));
        }
    }

    // ---- the saved game ----------------------------------------------------------------------------------------------------------

    [Fact]
    public void TheSpotAndTheEventsMetAreKeptInTheCompanionFile()
    {
        if (!CardHarness.Available)
        {
            return;
        }
        var set = ModSet.Load([new ModManifest("x", "m", $$"""
            { "version": "1.0", "quests": { {{Quest(Near)}} }, "mapEvents": [ {{Event}} ],
              "cards": [ { "number": 366, "savesAs": 12, "name": "$Test00", "pages": [ { "id": "p", "text": "x", "next": 12 } ] } ] }
            """, null)]);
        var state = Game();
        var quest = Begin(state, Mod(Near));
        var spot = SpotOf(quest);
        Assert.NotNull(new ModMapEvents(set.MapEvents, Context(state)).At(spot.Column, spot.Row));
        var (folder, name, quests) = QuestDetailsTests.Save(state, set);
        Assert.Equal($$"""{"square":[{{spot.Column}},{{spot.Row}}]}""", quests["delivery"]!["destination"]!.ToJsonString());
        Assert.NotNull(quests.Parent!["mapEvents"]!["meeting"]!["met"]);
        var back = folder.Load(name, CardHarness.World!);
        Assert.Empty(back.Mods.Notes);
        var read = ModStates.All(back.State)["m"];
        Assert.Equal(spot, SpotOf(read.Quests["delivery"]));
        Assert.NotNull(read.MapEvents["meeting"].MetHour);
    }

    // ---- mod.json ----------------------------------------------------------------------------------------------------------------

    [Fact]
    public void TheSpotsOfModJsonAreReadAndTheBadOnesNamed()
    {
        Assert.Equal((true, "near", null), Mod(Near).Quests[0].Destination is { } random ? (random.RandomSpot, random.Distance, random.Square) : default);
        Assert.Equal("any", Mod("""{ "random": "spot" }""").Quests[0].Destination!.Distance);
        Assert.Equal((152, 410), Mod("""{ "square": [152, 410] }""").Quests[0].Destination!.Square);
        foreach (var (bad, problem) in new[]
                 {
                     ("""{ "square": [152] }""", "\"square\" must be a square"), ("""{ "random": "place" }""", "\"destination\" must be"),
                     ("""{ "random": "spot", "distance": "close" }""", "\"distance\" must be one of"), ("""{ "square": [1, 2], "distance": "near" }""", "\"destination\" must be"),
                 })
        {
            Assert.Contains(Mod(bad).Problems, p => p.Contains(problem, StringComparison.Ordinal));
        }
        // an event at a quest that leads to a place
        Assert.Contains(Mod("""{ "place": "city:12" }""").Problems, p => p.Contains("does not lead to a spot on the map", StringComparison.Ordinal));
    }

    [Fact]
    public void AQuestThatLeadsToASpotWithoutAMapEventIsAWarning()
    {
        const string Nothing = "no map event is there";
        Assert.Contains(Mod(Near, "").Warnings, w => w.Contains(Nothing, StringComparison.Ordinal));
        Assert.Contains(ModFolder.Parse("x", "m", $$"""{ "quests": { {{Quest(Near)}} }, "cards": [] }""").Warnings, w => w.Contains(Nothing, StringComparison.Ordinal));
        const string Fixed = """{ "square": [152, 410] }""";
        Assert.Contains(Mod(Fixed, """{ "id": "far", "at": [100, 410], "card": 366 }""").Warnings, w => w.Contains(Nothing, StringComparison.Ordinal));
        Assert.DoesNotContain(Mod(Fixed, """{ "id": "there", "at": [151, 410], "within": 2, "card": 366 }""").Warnings, w => w.Contains(Nothing, StringComparison.Ordinal));
        Assert.DoesNotContain(Mod(Fixed).Warnings, w => w.Contains(Nothing, StringComparison.Ordinal));
        Assert.DoesNotContain(Mod("""{ "place": "city:12" }""", "").Warnings, w => w.Contains(Nothing, StringComparison.Ordinal));
    }

    [Fact]
    public void AFixedSpotInWaterOrInACityIsRefusedWithTheGamesMap()
    {
        if (!CardHarness.Available)
        {
            return;
        }
        var game = GameData.For(new GameFiles(Darklands.Platform.LocalPaths.Get("game", "DARKLANDS_DIR")!));
        var squares = MapSquares.For(game);
        var good = squares.FitSquares(squares.MainLand)[1000];
        var city = game.World.CreateLocations()[Start];
        IReadOnlyList<string> Problems(int column, int row)
        {
            var mod = Mod($$"""{ "square": [{{column}}, {{row}}] }""");
            return ModMapEvents.Check(mod.MapEvents, game, mod.Quests).Problems;
        }
        Assert.Empty(Problems(good.Column, good.Row));
        Assert.Contains("quest \"delivery\"", Assert.Single(Problems(city.X, city.Y)), StringComparison.Ordinal);
        Assert.Single(Problems(5000, 5000));
    }
}
