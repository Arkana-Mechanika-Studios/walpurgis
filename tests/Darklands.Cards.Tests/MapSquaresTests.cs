using Darklands.Content;
using Darklands.Core;
using Darklands.Core.Characters;
using Darklands.Core.Randomness;
using Darklands.Core.Time;
using Darklands.Core.World;
using Darklands.Simulation;
using Darklands.Simulation.Overland;

namespace Darklands.Cards.Tests;

/// <summary>
/// The squares of the travel map (<see cref="MapSquares"/>, RANDOM-SPOT-1) on the game's own map: what each square is, which can be
/// walked to (checked against the game's own step over the whole map), and what a map event's square is refused or warned for.
/// They need the game's files.
/// </summary>
public sealed class MapSquaresTests
{
    private static readonly Lazy<(GameData Data, MapSquares Squares)?> Shared = new(() =>
    {
        var folder = Darklands.Platform.LocalPaths.Get("game", "DARKLANDS_DIR") ?? "";
        if (!GameFiles.IsGameFolder(folder))
        {
            return null;
        }
        var data = GameData.For(new GameFiles(folder));
        return (data, MapSquares.Of(data));
    });

    // the two Danish cities on islands, Vordingborg and Nakskov
    private static readonly int[] IslandCities = [2, 3];

    /// <summary>
    /// The whole walk against the game's step: a walk over the map that asks <see cref="OverlandTravel.Step"/> itself at every square
    /// reaches exactly the squares the check calls reachable (but for the west border's columns, where the check asks for more).
    /// </summary>
    [Fact]
    public void WhatCanBeWalkedToIsWhatTheGamesStepReaches()
    {
        if (Shared.Value is not var (data, squares))
        {
            return;
        }
        var state = new GameState(new MscRandom(1)) { Party = DefaultParty.Create(7, QuickstartTestNames.All), Date = new GameDate(12, 10, 5, 1402) };
        state.Locations.AddRange(data.World.CreateLocations());
        var target = 0;
        var travel = new OverlandTravel(state, squares.Map) { View = () => (target <= 8 ? 0 : 1, 1) };
        // each square with the terrain the game read there (at the west border the square's to the east), which its next step goes by
        var reached = new Dictionary<(int Column, int Row), int>();
        var open = new Queue<(int Column, int Row)>();
        var start = squares.MainLand;
        open.Enqueue(start);
        reached.Add(start, squares.Map.TerrainAt(start.Column, start.Row));
        while (open.TryDequeue(out var from))
        {
            foreach (var to in MapSquares.Beside(from.Column, from.Row))
            {
                // the rim: the marker's own borders in the view (0x0B..0xF7, 0x0D..0xB1)
                if (reached.ContainsKey(to) || to.Column < 1 || to.Row < 6 || to.Column > squares.Width - 2 || to.Row > squares.Height - 2)
                {
                    continue;
                }
                target = to.Column;
                state.PartyTerrain = reached[from];
                var (x, y) = PixelIn(to.Column, to.Row);
                Assert.Equal(to, WorldMap.CellAt(x, y));
                var result = travel.Step(x, y);
                if (result.Outcome == StepOutcome.Blocked)
                {
                    continue;
                }
                var (next, terrain) = (to, state.PartyTerrain);
                if (result.Outcome == StepOutcome.Arrived)
                {
                    next = squares.Outside(state.CurrentLocation);
                    terrain = squares.Map.TerrainAt(next.Column, next.Row);
                    if (Terrain.IsDeepWater(terrain))
                    {
                        continue;
                    }
                }
                if (reached.TryAdd(next, terrain))
                {
                    open.Enqueue(next);
                }
            }
        }
        for (var row = 0; row < squares.Height; row++)
        {
            for (var column = 0; column < squares.Width; column++)
            {
                var walks = squares.CanWalkTo(column, row, start);
                if (walks)
                {
                    Assert.True(reached.ContainsKey((column, row)), $"({column}, {row}) is called reachable; the game's step never comes there");
                }
                // a place's own square the party was let out on is no square to stay on: the next step enters the place again
                else if (column > 15 && reached.ContainsKey((column, row)))
                {
                    Assert.True(squares.KindOf(column, row) is SquareKind.Place, $"({column}, {row}), {squares.KindOf(column, row)}, is reached by the game's step and not by the check");
                }
            }
        }
        Assert.True(reached.Count > 200_000);
    }

    // a map pixel whose cell is the square (WorldMap.CellAt), its middle column
    private static (int X, int Y) PixelIn(int column, int row) => (column * WorldMap.TileWidth + (row % 2 == 1 ? 8 : 0), row * WorldMap.RowHeight - 6);

    /// <summary>Every fit square is free land of the main land; no water, river, crossing, place, place's edge or rim is fit.</summary>
    [Fact]
    public void FitSquaresAreFreeLandTheWholeMapOver()
    {
        if (Shared.Value is not var (data, squares))
        {
            return;
        }
        var places = data.World.CreateLocations();
        var fit = squares.FitSquares(squares.MainLand);
        Assert.True(fit.Count > 200_000);
        foreach (var (column, row) in fit)
        {
            var terrain = squares.Map.TerrainAt(column, row);
            Assert.False(terrain is Terrain.Ocean or Terrain.MajorRiver or Terrain.MinorRiver or Terrain.Ford or Terrain.Bridge || Terrain.CanEnterPlace(terrain));
            Assert.InRange(column, 1, squares.Width - 2);
            Assert.InRange(row, 6, squares.Height - 2);
        }
        var fitSet = fit.ToHashSet();
        foreach (var place in places)
        {
            Assert.DoesNotContain((place.X, place.Y), fitSet);
            Assert.DoesNotContain((place.X - 1, place.Y), fitSet);
            Assert.DoesNotContain((place.X + 1, place.Y), fitSet);
        }
    }

    /// <summary>The main land is one land for every city but the two on islands, which only a ship reaches.</summary>
    [Fact]
    public void OnlyTheIslandsAreCutOff()
    {
        if (Shared.Value is not var (data, squares))
        {
            return;
        }
        for (var city = 0; city < Location.CityCount; city++)
        {
            var (column, row) = squares.OutsideCity(city);
            // a few cities let the party out on their own ground, which it cannot come back to: then the squares beside
            var way = MapSquares.Beside(column, row).Append((column, row)).Min(s => squares.WayTo(s.Item1, s.Item2));
            Assert.Equal(IslandCities.Contains(city) ? SquareWay.ByShip : SquareWay.OnFoot, way);
        }
        // the game's ships do go to the two islands: from Flensburg to Nakskov, and on to Vordingborg
        Assert.Contains(3, data.World.Cities.Find(1)!.Data.DockDestinations);
        Assert.Contains(2, data.World.Cities.Find(3)!.Data.DockDestinations);
        // the places the main land's walk enters: all but the two cities, 199 and 203 behind water, a camp (373), and three whose neighbour is always entered first
        Assert.Equal([2, 3, 149, 197, 199, 203, 297, 373],
            data.World.CreateLocations().Where(p => p.ArrivalCard != CardDispatcher.EndOfCards).Select(p => p.Index).Except(squares.PlacesFrom(squares.MainLand)));

        // from an island's city the walk stays on the island
        var island = squares.OutsideCity(3);
        Assert.False(squares.IsFit(squares.MainLand.Column, squares.MainLand.Row, island));
        Assert.InRange(squares.FitSquares(island).Count, 1, 2000);
    }

    /// <summary>One square of each kind on the game's map, and what the check says of a spot and of an event there.</summary>
    [Fact]
    public void EachKindOfSquareIsNamed()
    {
        if (Shared.Value is not var (_, squares))
        {
            return;
        }
        (int Column, int Row) First(Func<int, int, bool> test)
        {
            for (var row = 6; row < squares.Height - 1; row++)
            {
                for (var column = 1; column < squares.Width - 1; column++)
                {
                    if (test(column, row))
                    {
                        return (column, row);
                    }
                }
            }
            throw new InvalidOperationException("no such square");
        }
        (int Column, int Row) Of(SquareKind kind) => First((c, r) => squares.KindOf(c, r) == kind && squares.WayTo(c, r) == SquareWay.OnFoot);

        // free land: fit for both, nothing to say
        var land = Of(SquareKind.Land);
        Assert.Equal(SquareCheck.Good, squares.ForSpot(land.Column, land.Row));
        Assert.Equal(SquareCheck.Good, squares.ForEvent(land.Column, land.Row, 0));

        // a small river, a ford or bridge, a place's edge: no spot; an event may come up there, with a word about it
        foreach (var kind in new[] { SquareKind.SmallRiver, SquareKind.Crossing, SquareKind.BesidePlace })
        {
            var (column, row) = Of(kind);
            Assert.StartsWith(MapSquares.Words(kind), squares.ForSpot(column, row).Problem, StringComparison.Ordinal);
            var check = squares.ForEvent(column, row, 0);
            Assert.Null(check.Problem);
            Assert.StartsWith(MapSquares.Words(kind), check.Warning, StringComparison.Ordinal);
        }

        // the open sea: refused, however near the party must come; at a coast the squares around it do
        var sea = First((c, r) => squares.Circle(c, r, 3).All(s => squares.KindOf(s.Column, s.Row) == SquareKind.Sea));
        Assert.Contains("in the sea", squares.ForEvent(sea.Column, sea.Row, 3).Problem);
        var coast = First((c, r) => squares.KindOf(c, r) == SquareKind.Sea && squares.Circle(c, r, 1).Any(s => squares.WayTo(s.Column, s.Row) == SquareWay.OnFoot));
        Assert.Contains("in the sea", squares.ForEvent(coast.Column, coast.Row, 0).Problem);
        Assert.Contains("in the sea", squares.ForEvent(coast.Column, coast.Row, 1).Warning);

        // the middle of a great river, a city's own ground, the rim, off the map
        var river = First((c, r) => squares.KindOf(c, r) == SquareKind.GreatRiver);
        Assert.Contains("great river", squares.ForEvent(river.Column, river.Row, 0).Problem);
        Assert.Contains("own ground", squares.ForEvent(Of1(SquareKind.Place).Column, Of1(SquareKind.Place).Row, 0).Problem);
        Assert.Contains("rim", squares.ForEvent(0, 400, 0).Problem);
        Assert.Contains("off the map", squares.ForEvent(squares.Width, 400, 5).Problem);

        // an island without a city is refused, Nakskov's is warned of
        var cut = First((c, r) => squares.KindOf(c, r) == SquareKind.Land && squares.WayTo(c, r) == SquareWay.None);
        Assert.Contains("cannot walk to", squares.ForEvent(cut.Column, cut.Row, 0).Problem);
        Assert.Contains("cannot walk to", squares.ForSpot(cut.Column, cut.Row).Problem);
        var island = squares.OutsideCity(3);
        Assert.Contains("only by ship", squares.ForEvent(island.Column, island.Row, 0).Warning);

        (int Column, int Row) Of1(SquareKind kind) => First((c, r) => squares.KindOf(c, r) == kind);
    }

    /// <summary>A distance is measured as the map shows it: four rows are one column, and the odd rows' half square counts.</summary>
    [Fact]
    public void ACircleIsRoundOnTheMap()
    {
        Assert.True(MapSquares.Within(100, 200, 102, 200, 2));
        Assert.False(MapSquares.Within(100, 200, 103, 200, 2));
        Assert.True(MapSquares.Within(100, 200, 100, 208, 2));
        Assert.False(MapSquares.Within(100, 200, 100, 209, 2));
        // from an even row the odd row's column 101 is a square and a half east, 99 half a square west
        Assert.False(MapSquares.Within(100, 200, 101, 201, 1));
        Assert.True(MapSquares.Within(100, 200, 99, 201, 1));
        // from an odd row the even row's column 101 is half a square east
        Assert.True(MapSquares.Within(100, 201, 101, 200, 1));
        Assert.False(MapSquares.Within(100, 201, 99, 200, 1));
        Assert.True(MapSquares.Within(100, 200, 100, 200, 0));
        Assert.False(MapSquares.Within(100, 200, 100, 201, 0));
    }

    /// <summary>The whole-map answer of <see cref="MapSquares.CanComeNear"/> is the plain question asked of each square of the circle.</summary>
    [Fact]
    public void WhereThePartyCanComeNearIsWhatItsCircleSays()
    {
        if (Darklands.Platform.LocalPaths.Get("game", "DARKLANDS_DIR") is not { } folder || !GameFiles.IsGameFolder(folder))
        {
            return;
        }
        var squares = MapSquares.For(GameData.For(new GameFiles(folder)));
        foreach (var within in new[] { 0, 1, 3 })
        {
            var seen = new HashSet<bool>();
            for (var i = 0; i < squares.Width * squares.Height; i += 37)
            {
                var (column, row) = (i % squares.Width, i / squares.Width);
                var near = squares.CanComeNear(column, row, within);
                Assert.Equal(squares.Circle(column, row, within).Any(s => squares.WayTo(s.Column, s.Row) != SquareWay.None), near);
                seen.Add(near);
            }
            Assert.Equal(2, seen.Count);
        }
    }
}
