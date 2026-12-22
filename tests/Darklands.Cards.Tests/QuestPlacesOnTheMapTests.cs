using Darklands.Content.Formats.Maps;
using Darklands.Core;
using Darklands.Core.Rules;
using Darklands.Core.World;
using Darklands.Simulation;
using Darklands.Simulation.Mods;
using Darklands.Simulation.Overland;

namespace Darklands.Cards.Tests;

/// <summary>
/// The random destinations of the mods' quests on the game's real map (docs/MODS.md "Quest details"): which places cannot be walked
/// to, that none of them is ever drawn, and how many days of travel "near", "medium" and "far" mean. The map is the player's own;
/// without the game's files the tests pass empty.
/// </summary>
public sealed class QuestPlacesOnTheMapTests
{
    private const int Vordingborg = 2;
    private const int Naskskov = 3;
    private const int Wien = 84;

    // the five kinds a random destination may be
    private static readonly QuestDestination AnyPlace = new(null, [.. QuestDestination.KindIcons.Keys], "any");

    private static GameState At(int place)
    {
        var state = CardHarness.NewGame(location: place);
        state.Data = CardHarness.World!;
        return state;
    }

    private static WorldMap Map(GameState state) => new(WorldMapData.Decode(state.Data.WorldMapFile()!), state.Locations);

    [Fact]
    public void SevenPlacesOfTheFiveKindsCannotBeWalkedToFromTheMainland()
    {
        if (!CardHarness.Available)
        {
            return;
        }
        var state = At(Wien);
        var icons = QuestDestination.KindIcons.Values.ToHashSet();
        var walked = OnFoot.SquaresOf(state)!.PlacesFrom(OnFoot.StandingAt(state));
        // the two cities of the island, two villages cut off by water, and three villages a neighbour is always entered instead of
        //   (OverlandTravel.Step takes the first place in the table's order)
        Assert.Equal([Vordingborg, Naskskov, 149, 197, 199, 203, 297],
            state.Locations.Where(p => icons.Contains(p.Icon) && !walked.Contains(p.Index)).Select(p => p.Index));
    }

    /// <summary>
    /// The destinations did not change when the walk became the map picker's and the map events' (<see cref="MapSquares"/>): from every
    /// place of the game the destinations are those that the walk made for the quests alone gave (<see cref="PlacesByTheEarlierWalk"/>).
    /// </summary>
    [Fact]
    public void TheOneWalkReachesTheSamePlacesAsTheQuestsOwnWalkDid()
    {
        if (!CardHarness.Available)
        {
            return;
        }
        var state = At(Wien);
        // a closed place is entered from nowhere, in both
        state.Locations.First(p => p.Icon == 1).ArrivalCard = CardDispatcher.EndOfCards;
        var map = Map(state);
        var squares = OnFoot.SquaresOf(state)!;
        var (different, alone) = (new List<int>(), new List<int>());
        // every fifth place, those left onto a great river, and those with nowhere else to walk to (all the places were compared once: the same)
        foreach (var start in state.Locations.Where(p => p.Y + 1 < map.Height && p.X < map.Width).Select(p => p.Index)
                     .Where(p => p % 5 == 0 || p is Vordingborg or Naskskov or 199 or 203 or 249 or 349))
        {
            state.CurrentLocation = start;
            var before = PlacesByTheEarlierWalk(map, state.Locations, OnFoot.LeavingFrom(state));
            var now = squares.PlacesFrom(OnFoot.StandingAt(state));
            // nowhere else to walk to: the main land's places are taken, as QuestDetails always did (two islands with a city, a village cut
            //   off by water, and Dömitz, whose strip of land lies between the castle and the river)
            if (now.All(p => p == start))
            {
                now = squares.PlacesFrom(squares.MainLand);
                alone.Add(start);
            }
            if (before.All(p => p == start))
            {
                before = PlacesByTheEarlierWalk(map, state.Locations, state.Locations[Wien].Position);
            }
            before.Remove(start);
            now = now.Where(p => p != start).ToHashSet();
            if (!before.SetEquals(now))
            {
                different.Add(start);
            }
        }
        Assert.Empty(different);
        Assert.Equal([Vordingborg, Naskskov, 203, 250], alone);
    }

    // the walk the quests had of their own at first: over every square but deep water, through the places' ground too
    private static HashSet<int> PlacesByTheEarlierWalk(WorldMap map, IReadOnlyList<Location> places, MapPosition start)
    {
        var reached = new HashSet<int>();
        var seen = new bool[map.Width, map.Height];
        var open = new Queue<(int Column, int Row)>();
        void Visit(int column, int row)
        {
            seen[column, row] = true;
            open.Enqueue((column, row));
            var terrain = map.TerrainAt(column, row);
            var reach = terrain == Terrain.City ? 4 : 1;
            if (Terrain.CanEnterPlace(terrain) && places.FirstOrDefault(p => p.X >= column - reach && p.X <= column + reach + 1
                    && p.Y >= row - reach && p.Y <= row + reach + 1 && p.ArrivalCard != CardDispatcher.EndOfCards) is { } place)
            {
                reached.Add(place.Index);
            }
        }
        Visit(start.X, start.Y + 1);
        while (open.TryDequeue(out var at))
        {
            var (column, row) = at;
            var onWater = Terrain.IsDeepWater(map.TerrainAt(column, row));
            var shift = row % 2;
            foreach (var (c, r) in new[]
                     {
                         (column - 1, row), (column + 1, row), (column - 1 + shift, row - 1), (column + shift, row - 1), (column - 1 + shift, row + 1), (column + shift, row + 1),
                     })
            {
                if (c >= 0 && r >= 0 && c < map.Width && r < map.Height && !seen[c, r] && (onWater || !Terrain.IsDeepWater(map.TerrainAt(c, r))))
                {
                    Visit(c, r);
                }
            }
        }
        return reached;
    }

    [Fact]
    public void ARandomDestinationIsNeverUnreachableClosedDestroyedOrWhereThePartyIsFromAnyCity()
    {
        if (!CardHarness.Available)
        {
            return;
        }
        for (var city = 0; city < Location.CityCount; city++)
        {
            var state = At(city);
            // one village destroyed and one castle closed
            var destroyed = state.Locations.First(p => p.Icon == 8 && p.Index != 149);
            destroyed.Flags |= Location.DestroyedFlag;
            var closed = state.Locations.First(p => p.Icon == 1);
            closed.ArrivalCard = CardDispatcher.EndOfCards;
            var places = QuestDetails.Candidates(state, AnyPlace);
            Assert.True(places.Count > 280, $"from city {city} only {places.Count} places");
            Assert.DoesNotContain(city, places);
            Assert.DoesNotContain(destroyed.Index, places);
            Assert.DoesNotContain(closed.Index, places);
            Assert.Empty(places.Intersect([Vordingborg, Naskskov, 149, 197, 199, 203, 297]));
        }
    }

    [Theory]
    [InlineData("near", 0, 60)]
    [InlineData("medium", 61, 150)]
    [InlineData("far", 151, 9999)]
    public void ARandomDestinationIsAtTheDistanceAskedForOrTheClosestToIt(string distance, int from, int to)
    {
        if (!CardHarness.Available)
        {
            return;
        }
        var state = At(Wien);
        var here = state.Locations[Wien];
        var places = QuestDetails.Candidates(state, new QuestDestination(null, ["city"], distance));
        Assert.NotEmpty(places);
        Assert.All(places, p => Assert.InRange(LocationRules.Distance(here.X, here.Y, state.Locations[p].X, state.Locations[p].Y), from, to));
        Assert.All(places, p => Assert.Equal(0, state.Locations[p].Icon));
        // no city left at that distance: the one closest to it is taken
        foreach (var p in places)
        {
            state.Locations[p].Flags |= Location.DestroyedFlag;
        }
        var closest = QuestDetails.Candidates(state, new QuestDestination(null, ["city"], distance));
        Assert.NotEmpty(closest);
        Assert.All(closest, p => Assert.DoesNotContain(p, places));
    }

    /// <summary>
    /// The days in the Workshop's help and in docs/MODS.md: from every city to every other, the quickest walk without a stop, by the
    /// minutes a step takes on each terrain. Eight in ten near cities are 2 to 6 days away, medium 7 to 15, far 15 to 30.
    /// </summary>
    [Fact]
    public void NearIsAboutTwoToSixDaysMediumSevenToFifteenFarFifteenToThirty()
    {
        if (!CardHarness.Available)
        {
            return;
        }
        var state = At(Wien);
        var map = Map(state);
        var days = new Dictionary<string, List<double>> { ["near"] = [], ["medium"] = [], ["far"] = [] };
        // every fourth city is enough: all of them give the same three ranges
        for (var start = 0; start < Location.CityCount; start += 4)
        {
            state.CurrentLocation = start;
            var minutes = MinutesFrom(map, OnFoot.LeavingFrom(state));
            foreach (var to in state.Locations.Where(p => p.IsCity && p.Index != start && p.Index is not (Vordingborg or Naskskov)))
            {
                var distance = LocationRules.Distance(state.Locations[start].X, state.Locations[start].Y, to.X, to.Y);
                // the party is in the city as soon as it steps on one of its squares
                var walk = (from column in Enumerable.Range(to.X - 4, 9)
                            from row in Enumerable.Range(to.Y - 4, 9)
                            where column >= 0 && row >= 0 && column < map.Width && row < map.Height && map.TerrainAt(column, row) == Terrain.City
                            select minutes[column, row]).DefaultIfEmpty(int.MaxValue).Min();
                if (walk != int.MaxValue)
                {
                    days[distance <= 60 ? "near" : distance <= 150 ? "medium" : "far"].Add(walk / 1440.0);
                }
            }
        }
        void InTenths(string word, double from, double to)
        {
            var sorted = days[word].Order().ToList();
            Assert.InRange(sorted[sorted.Count / 10], from - 1, from + 1);
            Assert.InRange(sorted[sorted.Count * 9 / 10], to - 1, to + 1);
        }
        InTenths("near", 2, 6);
        InTenths("medium", 7, 15);
        InTenths("far", 15, 30);
    }

    // the quickest walk to every square, in game minutes: a square is 16 steps across, and 8 to the middle of a row next to it (a step
    //   down takes two passes of the map, each paid: OverlandScreen.MoveOnce); half of each in the square left, half in the one entered
    private static int[,] MinutesFrom(WorldMap map, MapPosition start)
    {
        var minutes = new int[map.Width, map.Height];
        for (var i = 0; i < map.Width; i++)
        {
            for (var j = 0; j < map.Height; j++)
            {
                minutes[i, j] = int.MaxValue;
            }
        }
        var open = new PriorityQueue<(int Column, int Row), int>();
        minutes[start.X, start.Y + 1] = 0;
        open.Enqueue((start.X, start.Y + 1), 0);
        while (open.TryDequeue(out var at, out var spent))
        {
            var (column, row) = at;
            if (spent > minutes[column, row])
            {
                continue;
            }
            var here = map.TerrainAt(column, row);
            var shift = row % 2;
            foreach (var (c, r, half) in new[]
                     {
                         (column - 1, row, 8), (column + 1, row, 8), (column - 1 + shift, row - 1, 4), (column + shift, row - 1, 4),
                         (column - 1 + shift, row + 1, 4), (column + shift, row + 1, 4),
                     })
            {
                if (c < 0 || r < 0 || c >= map.Width || r >= map.Height
                    || Terrain.IsDeepWater(map.TerrainAt(c, r)) && !Terrain.IsDeepWater(here))
                {
                    continue;
                }
                var total = spent + half * (Terrain.MinutesPerStep(here) + Terrain.MinutesPerStep(map.TerrainAt(c, r)));
                if (total < minutes[c, r])
                {
                    minutes[c, r] = total;
                    open.Enqueue((c, r), total);
                }
            }
        }
        return minutes;
    }
}
