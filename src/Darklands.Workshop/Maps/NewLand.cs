using Darklands.Content.Maps;
using Darklands.Core.World;
using Darklands.Simulation.Maps;
using Darklands.Simulation.Overland;

namespace Darklands.Workshop.Maps;

/// <summary>What a new land is to begin with.</summary>
internal enum NewLandShape
{
    /// <summary>Nothing but sea: the author paints the land on it.</summary>
    Sea,

    /// <summary>Open grassland with the sea along the map's edges: the author paints on it, and cuts his coast out of it.</summary>
    Grass,

    /// <summary>An island with much sea round it.</summary>
    Island,

    /// <summary>Land nearly to the edges of the map, with a coast all round.</summary>
    Coast,
}

/// <summary>
/// A land made from nothing: a coast, some woods, heath and rock, and the squares of two towns, one of them a harbour, with the road between
/// them. All of it is worked out by a fixed rule from the size, the shape and a number (the seed): the same three always give the same land.
/// It knows no other map: nothing of the game's own is read here, and nothing of it can come into the file.
/// </summary>
/// <remarks>
/// The land is the height of soft noise less its distance from the middle, and everything above nought is dry. Bays and woods grow with the
/// map, so that no row changes its land too often for the game (<see cref="LandRoom"/>), and the edges are always sea. An empty land
/// (<see cref="IsEmpty"/>) is one letter but for those edges, without a town or a road.
/// </remarks>
// Not in the original: the Workshop's page of maps.
internal sealed class NewLand
{
    /// <summary>The smallest and the largest map made here. A wider one, made elsewhere, has hardly any room for a coast.</summary>
    public const int LeastColumns = MapTerrain.LeastColumns, LeastRows = MapTerrain.LeastRows, MostColumns = 1200, MostRows = ClosedPlace.LargestMap;

    /// <summary>The letters it is made of besides the sea, the road and the towns' ground.</summary>
    private const char Plain = '_', LightWoods = 's', Woods = 't', Heath = 'g', Rock = 'r', Mountains = 'a';

    // the land has this many tries, each with the next seed; the first is almost always good
    private const int Tries = 40;

    // a stretch of land or water smaller than this is a speck, and goes
    private const int SmallestIsland = 14, SmallestLake = 20;

    // the sea along the edges, in squares: the party never comes to the outermost ones
    private const int EdgeColumns = 2, EdgeRows = 8;

    // the way between the towns, as the game counts a walk: pixels across, or twice those down; about a day off the road
    private const int LeastWay = 104, BestWay = 140, MostWay = 200;

    // a harbour has water within so many columns, as the page's check wants it (LandReach)
    private const int HarbourReach = 3;

    // a new town's ground from its square, in half squares and rows (MapStand), and the free land it needs about it
    private static readonly (int Half, int Row)[] TownGround = [(0, 0), (2, 0), (-1, 1), (1, 1)];
    private const int FreeHalves = 4, FreeAbove = 2, FreeBelow = 6;

    // the gate stands two rows below the town, and the party comes out a row further down
    private const int GateBelow = 2;

    // How much longer a step beside the sea counts for the road: it goes round a bay a square inland, and along the water only where there is
    // no other way of a fair length. A party that follows the road is not stopped by the water then
    private const double BesideTheSea = 12;

    // the road comes to a gate from below, and keeps this far from the town's square elsewhere, in half squares and rows: beside the ground a
    // party that strays from it by a square would stand before the gate again
    private const int ClearWest = 4, ClearEast = 5, ClearAbove = 4;

    private readonly int _columns, _rows;
    private readonly uint _seed;
    private readonly NewLandShape _shape;
    private readonly char[] _letters;

    private NewLand(int columns, int rows, NewLandShape shape, uint seed)
    {
        (_columns, _rows, _shape, _seed, _letters) = (columns, rows, shape, seed, new char[columns * rows]);
        Parallel.For(0, rows, row =>
        {
            for (var column = 0; column < columns; column++)
            {
                _letters[row * columns + column] = LetterAt(column, row);
            }
        });
    }

    /// <summary>Whether a beginning is empty: no coast, no woods and no towns are made, and the author makes all of it himself.</summary>
    public static bool IsEmpty(NewLandShape shape) => shape is NewLandShape.Sea or NewLandShape.Grass;

    /// <summary>The squares of its towns, the harbour first; none on an empty land.</summary>
    public IReadOnlyList<(int Column, int Row)> Towns => IsEmpty(_shape) ? [] : [Harbour, Town];

    /// <summary>The town by the sea; on an empty land it means nothing.</summary>
    public (int Column, int Row) Harbour { get; private set; }

    /// <summary>The town a walk from the harbour; on an empty land it means nothing.</summary>
    public (int Column, int Row) Town { get; private set; }

    /// <summary>The gate of a town that stands on a square.</summary>
    public static (int Column, int Row) GateOf((int Column, int Row) town) => (town.Column, town.Row + GateBelow);

    /// <summary>The land's file: a letter a square, a line a row.</summary>
    public string Text => string.Create((_columns + 1) * _rows, this, static (text, land) =>
    {
        for (var row = 0; row < land._rows; row++)
        {
            land._letters.AsSpan(row * land._columns, land._columns).CopyTo(text[(row * (land._columns + 1))..]);
            text[row * (land._columns + 1) + land._columns] = '\n';
        }
    });

    /// <summary>
    /// A land of <paramref name="columns"/> by <paramref name="rows"/> squares, which must lie between the least and the most.
    /// </summary>
    public static NewLand Of(int columns, int rows, NewLandShape shape, uint seed)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(columns, LeastColumns);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(columns, MostColumns);
        ArgumentOutOfRangeException.ThrowIfLessThan(rows, LeastRows);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(rows, MostRows);
        if (IsEmpty(shape))
        {
            // (the same whatever the seed is)
            return new NewLand(columns, rows, shape, seed);
        }
        for (uint i = 0; i < Tries; i++)
        {
            // (far from the seeds "Another shape" gives next, which are to be other lands)
            var land = new NewLand(columns, rows, shape, seed + i * 7919);
            if (land.Clean() is { } parts && land.Settle(parts) && land.HasRoom())
            {
                return land;
            }
        }
        throw new InvalidOperationException($"No land of {columns} by {rows} squares could be made from {seed}.");
    }

    // ---- the lands ----

    private char LetterAt(int column, int row)
    {
        if (column < EdgeColumns || column >= _columns - EdgeColumns || row < EdgeRows || row >= _rows - EdgeRows)
        {
            return LandBrush.Sea;
        }
        if (IsEmpty(_shape))
        {
            return _shape == NewLandShape.Sea ? LandBrush.Sea : Plain;
        }
        // where the square lies on the screen, and between the edges, from -1 to 1
        var (x, y) = (LandShapes.Half((column, row)) * 8.0, row * 4.0);
        var (wide, high) = (_columns * 16.0, _rows * 4.0);
        var (across, down) = ((x * 2 - wide) / (wide - 2 * EdgeColumns * 16), (y * 2 - high) / (high - 2 * EdgeRows * 4));
        // (on a wide map as long as its rows want it, however low the map is)
        var bay = Math.Max(Math.Max(70, Math.Sqrt(wide * high) / 5), LandRoom.IsFree(_columns) ? 0 : wide / 10);
        // everything is bent a little, so that no wood or coast keeps to the straight lines of the noise. On a low map the bends follow each
        // other as fast as its height wants it: along a row they are as long as ever, and the row changes no more often for them
        var tall = Math.Min(bay, high / 2);
        double Bend(uint layer) => LandShapes.Noise(x / bay * 1.5, y / tall * 1.5, _seed * 16 + layer) - 0.5;
        var (bentX, bentY) = (x + Bend(10) * bay * 0.7, y + Bend(11) * tall * 0.7);
        double Noise(double size, uint layer) => LandShapes.Noise(bentX / size, bentY / size, _seed * 16 + layer) - 0.5;

        var uneven = Noise(bay, 1) + Noise(bay / 2.3, 2) * 0.5 + Noise(bay / 5, 3) * 0.25 + Noise(bay / 11, 4) * 0.12;
        var edge = Math.Max(Math.Abs(across), Math.Abs(down));
        // the wide land has round corners, and bays that reach far in between its capes
        var round = Math.Pow(Math.Pow(Math.Abs(across), 3) + Math.Pow(Math.Abs(down), 3), 1 / 3.0);
        double Broad(double parts, uint layer) => LandShapes.Noise(bentX / wide * parts, bentY / high * parts * 0.8, _seed * 16 + layer) - 0.5;
        var height = _shape == NewLandShape.Island
            ? 0.34 - Math.Pow(across * across + down * down, 1.2) * 0.9 + uneven * 0.75
            : 0.45 - Math.Pow(round, 3) * 0.66 + (Broad(4, 12) * 1.5 + Broad(8, 13) * 1.1 + uneven * 0.6) * (0.25 + round * 0.75);
        // whatever the noise says, the land comes to an end before the map does, and not along a straight line
        height -= Math.Max(0, edge - Math.Min(0.96, 0.86 + Broad(6, 14) * 0.3 + Noise(bay / 2.5, 9) * 0.15)) * 12;
        if (height < 0)
        {
            return LandBrush.Sea;
        }
        var wet = Noise(bay / 1.4, 5) + Noise(bay / 4, 6) * 0.3;
        var rough = Noise(bay / 1.2, 7) + Noise(bay / 4, 8) * 0.25 + Math.Min(height, 0.35) * 0.35;
        return rough > 0.5 ? Mountains : rough > 0.39 ? Rock
            : wet > 0.24 ? Woods : wet > 0.13 ? LightWoods : wet < -0.27 ? Heath : Plain;
    }

    // Takes the specks away: islands and lakes of a few squares. Gives the number of the stretch each square belongs to, with the largest
    // land's; null: there is no land.
    private (int[] Of, int Main)? Clean()
    {
        var parts = new int[_letters.Length];
        var sizes = new List<(int Size, bool Sea)> { default };
        var open = new List<int>();
        for (var at = 0; at < _letters.Length; at++)
        {
            if (parts[at] != 0)
            {
                continue;
            }
            var (number, sea) = (sizes.Count, _letters[at] == LandBrush.Sea);
            open.Clear();
            open.Add(at);
            parts[at] = number;
            for (var i = 0; i < open.Count; i++)
            {
                foreach (var next in LandShapes.Corners((open[i] % _columns, open[i] / _columns)).Where(Has))
                {
                    var there = Index(next);
                    if (parts[there] == 0 && _letters[there] == LandBrush.Sea == sea)
                    {
                        parts[there] = number;
                        open.Add(there);
                    }
                }
            }
            sizes.Add((open.Count, sea));
            if (open.Count < (sea ? SmallestLake : SmallestIsland) && at != 0)
            {
                open.ForEach(i => _letters[i] = sea ? Plain : LandBrush.Sea);
                open.ForEach(i => parts[i] = -1);
            }
        }
        var main = Enumerable.Range(1, sizes.Count - 1).Where(n => !sizes[n].Sea).OrderByDescending(n => sizes[n].Size).FirstOrDefault();
        return main == 0 ? null : (parts, main);
    }

    private bool Has((int Column, int Row) at) => at is { Column: >= 0, Row: >= 0 } && at.Column < _columns && at.Row < _rows;

    private int Index((int Column, int Row) at) => at.Row * _columns + at.Column;

    private static (int Column, int Row) Square(int half, int row) => ((half - (row & 1)) / 2, row);

    // each row can still take as much as half of what a row of one land could, so there is something left to paint
    private bool HasRoom() => LandRoom.IsFree(_columns)
        || Enumerable.Range(0, _rows).All(row => LandRoom.LeftOf(_letters.AsSpan(row * _columns, _columns)) >= LandRoom.Most(_columns) / 2);

    // ---- the towns ----

    // Finds the squares of the two towns, near the middle of the land, and lays their ground and the road between them
    private bool Settle((int[] Of, int Main) parts)
    {
        var free = new List<(int Column, int Row)>();
        double x = 0, y = 0, squares = 0;
        for (var at = 0; at < _letters.Length; at++)
        {
            if (parts.Of[at] == parts.Main)
            {
                var square = (at % _columns, at / _columns);
                (x, y, squares) = (x + LandShapes.Half(square) * 8, y + square.Item2 * 4, squares + 1);
                if (IsFree(square, parts))
                {
                    free.Add(square);
                }
            }
        }
        (x, y) = (x / squares, y / squares);
        // the harbours by how near the water and the middle they are, and not all of them: those side by side have the same land about them
        var harbours = free.Where(s => s.Row % 4 == 0).Select(s => (Square: s, Sea: ToTheSea(s, parts.Of))).Where(s => s.Sea is not null)
            .OrderBy(s => s.Sea!.Value * 8 + Math.Abs(LandShapes.Half(s.Square) * 8 - x) + Math.Abs(s.Square.Row * 4 - y)).Select(s => s.Square).Take(60);
        // the first two whose road keeps off the sea all the way; where there are none, those with the fewest squares of it beside the water
        ((int Column, int Row) Harbour, (int Column, int Row) Town, List<(int Column, int Row)> Road, int Beside)? best = null;
        foreach (var harbour in harbours)
        {
            var towns = free.Select(s => (Square: s, Way: Way(harbour, s))).Where(t => t.Way is >= LeastWay and <= MostWay)
                .OrderBy(t => Math.Abs(t.Way - BestWay) + (ToTheSea(t.Square, parts.Of) is null ? 0 : BestWay)).ThenBy(t => Index(t.Square)).Take(6);
            foreach (var (town, _) in towns)
            {
                if (Road(harbour, town) is { } road && road.Count(IsBesideTheSea) is var beside && beside < (best?.Beside ?? int.MaxValue))
                {
                    best = (harbour, town, road, beside);
                }
                if (best is { Beside: 0 })
                {
                    break;
                }
            }
            if (best is { Beside: 0 })
            {
                break;
            }
        }
        if (best is not { } found)
        {
            return false;
        }
        (Harbour, Town) = (found.Harbour, found.Town);
        found.Road.ForEach(s => _letters[Index(s)] = LandBrush.Road);
        foreach (var square in Ground(Harbour).Concat(Ground(Town)))
        {
            _letters[Index(square)] = LandBrush.Ground;
        }
        return true;
    }

    private static int Way((int Column, int Row) from, (int Column, int Row) to) =>
        Math.Max(Math.Abs(LandShapes.Half(from) - LandShapes.Half(to)) * 8, Math.Abs(from.Row - to.Row) * 8);

    private static IEnumerable<(int Column, int Row)> Ground((int Column, int Row) town) =>
        TownGround.Select(g => Square(LandShapes.Half(town) + g.Half, town.Row + g.Row));

    private static bool IsClearOf((int Column, int Row) town, (int Column, int Row) at)
    {
        var (east, down) = (LandShapes.Half(at) - LandShapes.Half(town), at.Row - town.Row);
        return east is < -ClearWest or > ClearEast || down is < -ClearAbove or > GateBelow;
    }

    // whether one of the eight squares about this one is water
    private bool IsBesideTheSea((int Column, int Row) at)
    {
        var half = LandShapes.Half(at);
        return new (int East, int Down)[] { (-1, -1), (1, -1), (-1, 1), (1, 1), (-2, 0), (2, 0), (0, -2), (0, 2) }
            .Select(o => Square(half + o.East, at.Row + o.Down)).Any(s => Has(s) && _letters[Index(s)] == LandBrush.Sea);
    }

    // easy land all about, where a town with its gate has room, and not so far west that the game puts the party out elsewhere
    private bool IsFree((int Column, int Row) at, (int[] Of, int Main) parts)
    {
        if (at.Column < ModMapCheck.WestEdge)
        {
            return false;
        }
        for (var row = at.Row - FreeAbove; row <= at.Row + FreeBelow; row++)
        {
            for (var half = LandShapes.Half(at) - FreeHalves; half <= LandShapes.Half(at) + FreeHalves; half++)
            {
                if ((half & 1) == (row & 1) && (Square(half, row) is var square && (!Has(square) || parts.Of[Index(square)] != parts.Main
                    || _letters[Index(square)] is Rock or Mountains)))
                {
                    return false;
                }
            }
        }
        return true;
    }

    // how far off the open sea is on the screen, in pixels: the stretch of water the map's corner belongs to, no lake; null: too far for a
    // harbour
    private double? ToTheSea((int Column, int Row) at, int[] parts)
    {
        double? nearest = null;
        const int Rows = HarbourReach * WorldMap.TileWidth / WorldMap.RowHeight;
        for (var row = at.Row - Rows; row <= at.Row + Rows; row++)
        {
            for (var column = at.Column - HarbourReach; column <= at.Column + HarbourReach; column++)
            {
                if (Has((column, row)) && parts[Index((column, row))] == parts[0] && MapSquares.Within(at.Column, at.Row, column, row, HarbourReach))
                {
                    var (x, y) = ((LandShapes.Half((column, row)) - LandShapes.Half(at)) * 8.0, (row - at.Row) * 4.0);
                    nearest = Math.Min(nearest ?? double.MaxValue, Math.Sqrt(x * x + y * y));
                }
            }
        }
        return nearest;
    }

    // The road from gate to gate: the way that is quickest for the party, bending a little as roads do; null: there is none without a long
    // way round.
    private List<(int Column, int Row)>? Road((int Column, int Row) harbour, (int Column, int Row) town)
    {
        var (from, to) = (GateOf(harbour), GateOf(town));
        // the party comes out below each gate: the road goes there first
        (int Column, int Row) first = (from.Column, from.Row + 1), last = (to.Column, to.Row + 1);
        var far = new Dictionary<(int Column, int Row), double> { [first] = 0 };
        var before = new Dictionary<(int Column, int Row), (int Column, int Row)>();
        var open = new PriorityQueue<(int Column, int Row), double>([(first, 0)]);
        var done = new HashSet<(int Column, int Row)>();
        while (open.TryDequeue(out var at, out _))
        {
            if (at == last)
            {
                var road = new List<(int Column, int Row)> { to, at };
                while (before.TryGetValue(at, out at))
                {
                    road.Add(at);
                }
                road.Add(from);
                // a row a step at the least: much longer than straight is no short walk
                return road.Count <= 3 * Way(harbour, town) / 8 ? road : null;
            }
            if (!done.Add(at))
            {
                continue;
            }
            foreach (var next in LandShapes.Corners(at).Where(s => Has(s) && IsClearOf(harbour, s) && IsClearOf(town, s)))
            {
                var letter = _letters[Index(next)];
                if (letter == LandBrush.Sea || Way(harbour, next) > 2 * MostWay)
                {
                    continue;
                }
                var bend = 1 + LandShapes.Noise(LandShapes.Half(next) / 4.0, next.Row / 6.0, _seed) * 0.8;
                var cost = far[at] + Terrain.MinutesPerStep(MapTerrain.CodeOf(letter)) * bend * (IsBesideTheSea(next) ? BesideTheSea : 1);
                if (cost < far.GetValueOrDefault(next, double.MaxValue))
                {
                    (far[next], before[next]) = (cost, at);
                    open.Enqueue(next, cost);
                }
            }
        }
        return null;
    }
}
