using Darklands.Content;
using Darklands.Core;
using Darklands.Core.Characters;
using Darklands.Core.Events;
using Darklands.Core.Randomness;
using Darklands.Core.Rules;
using Darklands.Core.World;
using Darklands.Simulation.Overland;

namespace Darklands.Cards.Tests;

/// <summary>
/// The two things that could break a game on a mod's map (docs/MODS.md "A map of your own"): a number without a place, which no search of the
/// game may find, and a quest of the game whose kind of place the map does not have, which must not start. On a small made-up map, without the
/// game's files.
/// </summary>
public sealed class ModMapQuestTests
{
    private static readonly WorldData Whole = MadeUpMap.FinishedWithout();

    private static uint Drawn(GameState state) => ((MscRandom)state.Random).State;

    // ---- the numbers without a place ----

    [Fact]
    public void NoSearchOfTheGameFindsANumberWithoutAPlace()
    {
        // two cities and nothing else: 90 numbers of cities and 322 of places are closed
        var world = MadeUpMap.FinishedWithout([.. MadeUpMap.Places.Select(p => p.Kind.Word)]);
        var cities = world.Map!.CityCount;
        foreach (var city in new[] { MadeUpMap.Harbour, MadeUpMap.Hill, GameState.Wilderness })
        {
            var state = MadeUpMap.Game(world, city);
            var context = new CardContext(state, world, new ScriptedScreen(-1));
            for (var x = 0; x < MadeUpMap.Columns; x += 3)
            {
                for (var y = 0; y < MadeUpMap.Rows; y += 3)
                {
                    Assert.InRange(LocationRules.NearestCity(state, x, y), 0, cities - 1);
                    Assert.InRange(context.NearestCityPassingOverOneHere(x, y), 0, cities - 1);
                    Assert.InRange(PartyStanding.NearestTown(state, x, y), -1, cities - 1);
                    for (var icon = 0; icon < 28; icon++)
                    {
                        // only cities stand here: a search for any other kind finds nothing, and never gives the town the party is in
                        var last = icon == Icons.City ? cities - 1 : -1;
                        Assert.InRange(LocationRules.NearestOfType(state, x, y, icon), -1, last);
                        Assert.InRange(LocationRules.FarOfType(state, x, y, icon), -1, last);
                    }
                }
            }
        }
    }

    [Fact]
    public void ANumberWithoutAPlaceTakesNobodyInAndIsNotDrawn()
    {
        var squares = MapSquares.OfMap(Whole);
        var open = MadeUpMap.Places.Count() + Location.CityCount;
        for (var row = 0; row < squares.Height; row++)
        {
            for (var column = 0; column < squares.Width; column++)
            {
                if (squares.PlaceEntered(column, row) is { } place)
                {
                    Assert.True(place < Whole.Map!.CityCount || (place >= Location.CityCount && place < open), $"[{column}, {row}] leads into number {place}");
                }
            }
        }
        // (12 of the 15 kinds are open and have an icon, a city's ground is its own)
        Assert.Equal(12, squares.Map.Icons.Count());
        Assert.All(squares.Places.Where(p => p.X == ClosedPlace.X), p => Assert.Equal((99, NewPlace.Closed, NewPlace.Closed, 0, 0, ""),
            (p.Icon, p.ArrivalCard, p.EncounterCard, p.NoticeRange, p.Danger, p.Name)));
    }

    // ---- the quests ----

    // the places' cards, icons and flags: what a quest gone wrong would have changed
    private static string PlacesOf(GameState state) => string.Join("|", state.Locations.Select(p => $"{p.ArrivalCard},{p.EncounterCard},{p.Icon},{p.Flags}"));

    [Theory]
    [InlineData(Quests.Dragon, "dragon-lair")]
    [InlineData(Quests.Mine, "mine")]
    [InlineData(Quests.Sabbat, "sabbat-site")]
    public void AQuestOfTheMonthDoesNotStartWithoutItsKindOfPlace(int quest, string kind)
    {
        var world = MadeUpMap.FinishedWithout(kind);
        foreach (var city in new[] { MadeUpMap.Harbour, GameState.Wilderness })
        {
            for (var seed = 1u; seed <= 20; seed++)
            {
                var state = MadeUpMap.Game(world, city, seed);
                var (before, drawn) = (PlacesOf(state), Drawn(state));
                Start(state, quest);
                Assert.False(state.Events.QuestExists(quest));
                Assert.Equal((before, drawn), (PlacesOf(state), Drawn(state)));
            }
        }
    }

    private static void Start(GameState state, int quest)
    {
        switch (quest)
        {
            case Quests.Dragon: Quests.StartDragon(state); break;
            case Quests.Mine: Quests.StartMine(state); break;
            case Quests.Sabbat: Quests.StartSabbat(state); break;
        }
    }

    [Theory]
    [InlineData(Quests.Dragon, "dragon-lair")]
    [InlineData(Quests.Mine, "mine")]
    public void AQuestOfTheMonthStartsAtItsKindOfPlaceWhereTheMapHasOne(int quest, string kind)
    {
        foreach (var city in new[] { MadeUpMap.Harbour, GameState.Wilderness })
        {
            for (var seed = 1u; seed <= 50; seed++)
            {
                var state = MadeUpMap.Game(Whole, city, seed);
                Start(state, quest);
                var site = state.Events.All().Single(e => e.Event.Kind == EventKinds.Quest && e.Event.Tag == quest).Event.Location;
                Assert.Equal($"The {kind}", state.Locations[site].Name);
            }
        }
    }

    // the whole map with one place moved onto the square of Harbour Town, which the search passes over from there
    private static WorldData OnTheTownsSquare(string kind, params string[] without)
    {
        var (_, x, y) = MadeUpMap.Places.Single(p => p.Kind.Word == kind);
        var (good, moved) = ($"\"kind\": \"{kind}\", \"x\": {x}, \"y\": {y}", $"\"kind\": \"{kind}\", \"x\": 20, \"y\": 12");
        var world = MadeUpMap.World(without);
        Assert.Contains(good, world, StringComparison.Ordinal);
        return MadeUpMap.Finished(MadeUpMap.Read(MadeUpMap.Write(world.Replace(good, moved, StringComparison.Ordinal))));
    }

    /// <summary>
    /// The only lair or mine stands on the very square of the town the party is in: the search finds none from there, and the town itself is
    /// not made into one. From the other town, and from the road, the place is found.
    /// </summary>
    [Theory]
    [InlineData(Quests.Dragon, "dragon-lair")]
    [InlineData(Quests.Mine, "mine")]
    public void APlaceOnTheTownsOwnSquareDoesNotTurnTheTownIntoIt(int quest, string kind)
    {
        var world = OnTheTownsSquare(kind);
        for (var seed = 1u; seed <= 20; seed++)
        {
            var state = MadeUpMap.Game(world, MadeUpMap.Harbour, seed);
            var (before, drawn) = (PlacesOf(state), Drawn(state));
            Start(state, quest);
            Assert.False(state.Events.QuestExists(quest));
            Assert.Equal((before, drawn), (PlacesOf(state), Drawn(state)));
            foreach (var elsewhere in new[] { MadeUpMap.Hill, GameState.Wilderness })
            {
                state = MadeUpMap.Game(world, elsewhere, seed);
                Start(state, quest);
                Assert.Equal($"The {kind}", state.Locations[state.Events.All().Single(e => e.Event.Kind == EventKinds.Quest).Event.Location].Name);
            }
        }
    }

    [Fact]
    public void NoGiverNamesHisOwnTownAsTheRobberKnightsCastle()
    {
        var world = OnTheTownsSquare("robber-castle");
        var state = MadeUpMap.Game(world);
        Assert.False(MapQuests.CanStart(state, Quests.RobberKnights));
        Assert.Equal(-1, LocationRules.NearestOfType(state, 20, 12, Icons.RaubritterCastle));
        // on the road at that very square too
        state.CurrentLocation = GameState.Wilderness;
        state.MapPosition = new MapPosition(20, 12);
        Assert.False(MapQuests.CanStart(state, Quests.RobberKnights));
        state.MapPosition = new MapPosition(18, 30);
        Assert.True(MapQuests.CanStart(state, Quests.RobberKnights));
        Assert.True(MapQuests.CanStart(MadeUpMap.Game(world, MadeUpMap.Hill), Quests.RobberKnights));
    }

    [Fact]
    public void AnErrandNeverLeadsToTheGiversOwnTown()
    {
        // of all places an errand may lead to, only a cave is there, on the giver's square
        var world = OnTheTownsSquare("cave", "spring", "lake", "tomb", "shrine", "hermit-cave", "pagan-altar");
        for (var region = 0; region < 11; region++)
        {
            for (var seed = 1u; seed <= 60; seed++)
            {
                var state = MadeUpMap.Game(world, MadeUpMap.Harbour, seed);
                Quests.StartQuest10(state, region, out var site);
                Assert.True(site is MadeUpMap.Hill or MadeUpMap.Isle, $"giver {region}, seed {seed}: number {site}");
            }
        }
    }

    /// <summary>
    /// The only village of a map falls under a lasting evil as rarely as one of the game's own does (one sum in ten, not one in three): the
    /// two searches its card compares both used to give the village itself.
    /// </summary>
    [Fact]
    public void TheOnlyVillageFallsUnderEvilNoMoreOftenThanTheGamesOwn()
    {
        const int VillageEvil = 0x3D;
        var number = Location.CityCount + MadeUpMap.Places.ToList().FindIndex(p => p.Kind.Word == "village");
        var village = Whole.CreateLocations()[number];
        for (var seed = 0; seed < 30; seed++)
        {
            var state = MadeUpMap.Game(Whole, number);
            state.MapPosition = new MapPosition(village.X, village.Y);
            state.Party.Seed = seed;
            new Scripts.HamletSquare().Run(new CardContext(state, Whole, new ScriptedScreen(-1)));
            Assert.Equal((village.X + village.Y + seed) % 10 == 0, state.Events.At(VillageEvil, number));
        }
    }

    /// <summary>
    /// A map with a place for the sabbat, but without the story's fortress and castle, has no main story (<see cref="MainStoryOnMapTests"/>
    /// has one that does).
    /// </summary>
    [Fact]
    public void TheMainStoryDoesNotStartWithoutItsPlaces()
    {
        var state = MadeUpMap.Game(Whole);
        Quests.StartSabbat(state);
        Assert.False(state.Events.QuestExists(Quests.Sabbat));
        Assert.True(MapQuests.CanStart(MadeUpMap.Game(MadeUpMap.Home), Quests.Sabbat));
    }

    [Fact]
    public void AnErrandLeadsOnlyToAPlaceTheMapHas()
    {
        // from the whole map down to one with cities only
        foreach (var world in new[] { Whole, MadeUpMap.FinishedWithout("spring", "lake", "cave"), MadeUpMap.FinishedWithout([.. MadeUpMap.Places.Select(p => p.Kind.Word)]) })
        {
            var last = Location.CityCount + world.CreateLocations().Skip(Location.CityCount).Count(p => p.X != ClosedPlace.X);
            for (var region = 0; region < 4; region++)
            {
                for (var seed = 1u; seed <= 100; seed++)
                {
                    var state = MadeUpMap.Game(world, MadeUpMap.Harbour, seed);
                    Quests.StartQuest10(state, region, out var site);
                    Assert.True(site is > 0 && (site < world.Map!.CityCount || (site >= Location.CityCount && site < last)), $"giver {region}, seed {seed}: number {site}");
                }
            }
        }
    }

    [Fact]
    public void FourteenMonthsPassWhateverKindIsMissing()
    {
        foreach (var kind in MadeUpMap.Places.Select(p => p.Kind.Word).Prepend(""))
        {
            var world = MadeUpMap.FinishedWithout(kind);
            foreach (var city in new[] { MadeUpMap.Harbour, GameState.Wilderness })
            {
                for (var seed = 1u; seed <= 4; seed++)
                {
                    var state = MadeUpMap.Game(world, city, seed);
                    for (var month = 0; month < 14; month++)
                    {
                        TimePassage.AdvanceDays(state, 31);
                    }
                    // no quest turned a city into its site
                    Assert.All(state.Locations.Take(world.Map!.CityCount), p => Assert.Equal((100, 0), (p.ArrivalCard, p.Icon)));
                    Assert.All(state.Locations.Where(p => p.X == ClosedPlace.X), p => Assert.Equal((99, NewPlace.Closed), (p.Icon, p.ArrivalCard)));
                }
            }
        }
    }

    // ---- at home nothing of this is asked ----

    [Fact]
    public void AtHomeEveryQuestMayStartAndNothingIsDrawnForTheQuestion()
    {
        var state = MadeUpMap.Game(MadeUpMap.Home);
        // without a single place: at home the places are not even looked at
        state.Locations.Clear();
        var before = Drawn(state);
        foreach (var quest in Enumerable.Range(0, 16))
        {
            Assert.True(MapQuests.CanStart(state, quest));
        }
        Assert.Equal(before, Drawn(state));
    }

    // ---- the game's cities by number: another town on a map ----

    /// <summary>Saints who raise the standing in certain cities of the game do so at home only: on a map that number is another town.</summary>
    [Fact]
    public void ASaintOfCertainCitiesDoesNotTakeATownOfTheMapForOne()
    {
        // whether the saint's help changes the standing in the city, with any of a few seeds; the same 92 cities at home and on the map
        static bool Changes(IGameData data, int saint, int city) => Enumerable.Range(1, 8).Any(seed =>
        {
            var state = MadeUpMap.Game(MadeUpMap.Home, city, (uint)seed);
            state.Data = data;
            SaintBook.Help(state, 0, saint);
            return state.Locations[city].Reputation != 0;
        });
        var ofCertainCities = 0;
        for (var saint = 0; saint < 136; saint++)
        {
            var helped = Enumerable.Range(0, Location.CityCount).Where(city => Changes(MadeUpMap.Home, saint, city)).ToList();
            if (helped.Count is 0 or Location.CityCount)
            {
                continue;
            }
            ofCertainCities++;
            Assert.All(helped, city => Assert.False(Changes(Whole, saint, city), $"saint {saint} in city {city}"));
        }
        Assert.True(ofCertainCities >= 6, $"{ofCertainCities} saints of certain cities");
    }

    [Fact]
    public void AStateReadsItsCityAnewWhenItIsPutOnAnotherMap()
    {
        var state = MadeUpMap.Game(MadeUpMap.Home, 2);
        var home = state.City.ToArray();
        state.Data = Whole;
        Assert.NotEqual(home, state.City.ToArray());
        Assert.Equal(Whole.LoadCity(2).ToArray(), state.City.ToArray());
        state.Data = MadeUpMap.Home;
        Assert.Equal(home, state.City.ToArray());
        // the same world set again keeps the working copy, as the game does
        var copy = state.City;
        state.Data = MadeUpMap.Home;
        Assert.Same(copy, state.City);
    }
}
