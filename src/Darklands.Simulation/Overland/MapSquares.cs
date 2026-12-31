using Darklands.Content;
using Darklands.Content.Formats.Maps;
using Darklands.Core.World;

namespace Darklands.Simulation.Overland;

/// <summary>What a square of the travel map is, for something put on it: free land, or why it is not.</summary>
public enum SquareKind
{
    /// <summary>Free land: nothing of the game's stands on it or takes the party in there.</summary>
    Land,

    /// <summary>Past the last square the party's figure can stand on: the map's rim.</summary>
    Rim,

    /// <summary>The sea.</summary>
    Sea,

    /// <summary>A great river, which stops the party as the sea does.</summary>
    GreatRiver,

    /// <summary>A small river, which the party wades.</summary>
    SmallRiver,

    /// <summary>A ford or a bridge.</summary>
    Crossing,

    /// <summary>A city's own ground, or a place's own square.</summary>
    Place,

    /// <summary>Beside a city or a place, within the reach in which the party enters it.</summary>
    BesidePlace,
}

/// <summary>How the party can come to a square.</summary>
public enum SquareWay
{
    /// <summary>On foot, from the main land (<see cref="MapSquares.MainLand"/>).</summary>
    OnFoot,

    /// <summary>On an island with a city: by a ship to that city, then on foot.</summary>
    ByShip,

    /// <summary>Not at all: deep water, an island without a city, a place's own square, the map's rim.</summary>
    None,
}

/// <summary>What a check says of a square: refused (<see cref="Problem"/>), or allowed with something to know (<see cref="Warning"/>), or neither.</summary>
public sealed record SquareCheck(string? Problem, string? Warning)
{
    /// <summary>Nothing to say.</summary>
    public static readonly SquareCheck Good = new(null, null);
}

/// <summary>
/// The squares of the travel map: which of them can hold something of a mod's, and whether the party can walk there. The one check
/// for the Workshop's map picker, the mods' map events, a quest's random spot and new places (RANDOM-SPOT-1).
/// <list type="bullet">
/// <item><b>Fit</b> (<see cref="IsFit"/>): free land (<see cref="SquareKind.Land"/>: no sea, no river great or small, no ford or bridge, no
/// place's square nor its reach of arrival) that the party can walk to from a given square.</item>
/// <item><b>A map event</b> (<see cref="ForEvent"/>), put by hand, may ask for less: it is refused only where it could never come up.</item>
/// </list>
/// Nothing is drawn by chance. The walk is worked out when it is first asked and kept with this object, so keep one object for one map
/// and its places; a map whose places have changed needs a new one.
/// </summary>
/// <remarks>
/// Not in the original. The walk follows the game's own step (<see cref="OverlandTravel.Step"/>), square by square: the figure moves a
/// pixel at a time to the squares left and right and to the two above and two below (the rows are staggered); deep water stops it; a
/// place's square takes it into the place, and it comes out where the game puts it (a city's exit, a place's own square, each one row
/// south: <c>OverlandScreen.PlaceParty</c>; it puts out a party a few columns further east at the west border, which joins the same land).
/// A party that starts on deep water (a few villages let it out onto a great river) goes on over it, as the step lets it; that trick is not
/// counted for one that only passes through such a village. A crossing of water by a saint's help is not counted either, and a ship only by <see cref="WayTo"/>: what is fit is fit on foot.
/// </remarks>
public sealed class MapSquares
{
    // the west border's view: up to column 8 it always starts at column 0, up to column 14 it may, and then the step reads the square one
    //   column east (WorldMap.BufferOffset; the view moves 8 columns at a time, OverlandScreen.Scroll)
    private const int AlwaysReadEast = 8, MayReadEast = 14;

    /// <summary>The rows at the top the figure never stands on (the marker stays 13 pixels below the view's edge, and the view shows row 1 first).</summary>
    private const int FirstRow = 6;

    private readonly WorldMap _map;
    private readonly IReadOnlyList<Location> _places;
    private readonly Func<int, (int X, int Y)> _cityExit;
    private readonly int[] _entered;
    private readonly bool[] _beside;
    private readonly Dictionary<(int Column, int Row), Walk> _walks = [];
    private readonly Dictionary<int, bool[]> _near = [];
    private readonly Lazy<IReadOnlyList<(int Column, int Row)>> _lands;

    // what one walk reaches: the squares the party can stand on (row by row), and the places it can enter
    private sealed record Walk(bool[] Squares, IReadOnlySet<int> Places);

    /// <summary>How many walks are kept: a game that asks from many squares does not fill the memory with them.</summary>
    private const int WalksKept = 8;

    /// <summary>
    /// The squares of <paramref name="map"/> with <paramref name="places"/>, the places it was laid with, standing on it;
    /// <paramref name="cityExit"/> gives the square a city lets the party out at.
    /// </summary>
    public MapSquares(WorldMap map, IReadOnlyList<Location> places, Func<int, (int X, int Y)> cityExit)
    {
        ArgumentNullException.ThrowIfNull(map);
        ArgumentNullException.ThrowIfNull(places);
        ArgumentNullException.ThrowIfNull(cityExit);
        _map = map;
        _places = places;
        _cityExit = cityExit;
        (_entered, _beside) = LayPlaces();
        _lands = new(FindLands);
    }

    /// <summary>The squares of a game's data (with a mod's places when the data has them).</summary>
    public static MapSquares Of(GameData game)
    {
        ArgumentNullException.ThrowIfNull(game);
        return Of(game.World, game.FileBytes("DARKLAND.MAP"));
    }

    /// <summary>The squares of a mod's own map (<see cref="GameData.MapWorld"/>).</summary>
    public static MapSquares OfMap(WorldData world)
    {
        ArgumentNullException.ThrowIfNull(world);
        return Of(world, world.WorldMapFile() ?? throw new ArgumentException("the world has no map", nameof(world)));
    }

    private static MapSquares Of(WorldData world, byte[] map)
    {
        var places = world.CreateLocations();
        return new MapSquares(new WorldMap(WorldMapData.Decode(map), places), places, city => ExitOf(world, city));
    }

    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<GameData, MapSquares> Kept = [];

    /// <summary>The squares of <paramref name="game"/>'s map, worked out once and kept as long as the data is.</summary>
    public static MapSquares For(GameData game) => Kept.GetValue(game, Of);

    /// <summary>The square city <paramref name="city"/> lets the party out at (its record's exit).</summary>
    public static (int X, int Y) ExitOf(WorldData world, int city) => world.Cities.Find(city)?.Data is { } record ? (record.ExitX, record.ExitY) : default;

    /// <summary>The map's columns and rows.</summary>
    public int Width => _map.Width;

    /// <inheritdoc cref="Width"/>
    public int Height => _map.Height;

    /// <summary>The places standing on the map, by their numbers.</summary>
    public IReadOnlyList<Location> Places => _places;

    /// <summary>The map the squares are of, with the places' icons.</summary>
    public WorldMap Map => _map;

    // ---- one square ----

    /// <summary>What square (<paramref name="column"/>, <paramref name="row"/>) is.</summary>
    public SquareKind KindOf(int column, int row)
    {
        if (!InWalk(column, row))
        {
            return SquareKind.Rim;
        }
        return _map.TerrainAt(column, row) switch
        {
            Terrain.Ocean => SquareKind.Sea,
            Terrain.MajorRiver => SquareKind.GreatRiver,
            Terrain.MinorRiver => SquareKind.SmallRiver,
            Terrain.Ford or Terrain.Bridge => SquareKind.Crossing,
            var t when Terrain.CanEnterPlace(t) => SquareKind.Place,
            _ => _beside[At(column, row)] ? SquareKind.BesidePlace : SquareKind.Land,
        };
    }

    /// <summary>Whether the square is fit for something of a mod's: free land the party can walk to from <paramref name="from"/>.</summary>
    public bool IsFit(int column, int row, (int Column, int Row) from) => KindOf(column, row) == SquareKind.Land && CanWalkTo(column, row, from);

    /// <summary>Every fit square, row by row: what a random spot is drawn from (the caller draws).</summary>
    public IReadOnlyList<(int Column, int Row)> FitSquares((int Column, int Row) from)
    {
        var fit = new List<(int, int)>();
        var walk = KeptWalk(from);
        for (var row = 0; row < Height; row++)
        {
            for (var column = 0; column < Width; column++)
            {
                // IsFit, with the walk asked for once
                if (walk.Squares[At(column, row)] && KindOf(column, row) == SquareKind.Land)
                {
                    fit.Add((column, row));
                }
            }
        }
        return fit;
    }

    /// <summary>
    /// The check of a square something is to stand on (a quest's spot, a new place): refused when it is not fit, with the reason in
    /// words. <paramref name="from"/>: the square the party starts from, the main land when none is given.
    /// </summary>
    public SquareCheck ForSpot(int column, int row, (int Column, int Row)? from = null) => KindOf(column, row) switch
    {
        SquareKind.Land => CanWalkTo(column, row, from ?? MainLand) ? SquareCheck.Good : new(CutOff, null),
        var kind => new(Words(kind), null),
    };

    /// <summary>
    /// The check of a map event set by hand at a square, coming up when the party is within <paramref name="within"/> squares: refused
    /// when the party can come to no square of the circle, on foot or by ship (so the event could never come up), else allowed; a square
    /// that is no free land on foot itself is allowed with a word about it.
    /// </summary>
    public SquareCheck ForEvent(int column, int row, int within)
    {
        if (column < 0 || row < 0 || column >= Width || row >= Height)
        {
            return new($"off the map: columns 0 to {Width - 1}, rows 0 to {Height - 1}", null);
        }
        var kind = KindOf(column, row);
        if (!CanComeNear(column, row, within))
        {
            var why = kind == SquareKind.Land ? CutOff : Words(kind);
            return new(why + (within == 0 ? "" : $", and the party can come to no square within {within} of it"), null);
        }
        if (!Circle(column, row, within).Any(s => WayTo(s.Column, s.Row) == SquareWay.OnFoot))
        {
            return new(null, "on an island: the party comes there only by ship, to the island's city");
        }
        return kind switch
        {
            SquareKind.Land => WayTo(column, row) == SquareWay.OnFoot ? SquareCheck.Good : new(null, $"{CutOff}; it comes up on the squares around it"),
            SquareKind.SmallRiver or SquareKind.Crossing => new(null, $"{Words(kind)}: the party can stand on it, but the land beside it is easier to find"),
            SquareKind.BesidePlace => new(null, $"{Words(kind)}: arriving there comes first when the party steps onto the place"),
            _ => new(null, $"{Words(kind)}; it comes up on the squares around it"),
        };
    }

    private const string CutOff = "land the party cannot walk to (an island, or behind deep water)";

    /// <summary>What a kind of square is, in words that follow "the square is".</summary>
    public static string Words(SquareKind kind) => kind switch
    {
        SquareKind.Rim => "at the map's rim, where the party cannot go",
        SquareKind.Sea => "in the sea",
        SquareKind.GreatRiver => "in a great river, which the party cannot cross",
        SquareKind.SmallRiver => "in a small river",
        SquareKind.Crossing => "a ford or a bridge",
        SquareKind.Place => "a city's or a place's own ground",
        SquareKind.BesidePlace => "right beside a city or a place",
        _ => "free land",
    };

    // ---- distances ----

    /// <summary>
    /// Whether two squares are at most <paramref name="columns"/> squares apart as the map shows them: a square is 16 pixels wide and 4
    /// high, and every other row stands half a square to the right, so four rows are as far as one column.
    /// </summary>
    public static bool Within(int column, int row, int otherColumn, int otherRow, int columns)
    {
        var (x, y) = WorldMap.PixelOf(column, row);
        var (ox, oy) = WorldMap.PixelOf(otherColumn, otherRow);
        long dx = x - ox, dy = y - oy, reach = columns * (long)WorldMap.TileWidth;
        return dx * dx + dy * dy <= reach * reach;
    }

    /// <summary>The squares of the map within <paramref name="columns"/> squares of one (<see cref="Within"/>), itself included.</summary>
    public IEnumerable<(int Column, int Row)> Circle(int column, int row, int columns)
    {
        const int RowsPerColumn = WorldMap.TileWidth / WorldMap.RowHeight;
        for (var r = Math.Max(0, row - columns * RowsPerColumn); r <= Math.Min(Height - 1, row + columns * RowsPerColumn); r++)
        {
            for (var c = Math.Max(0, column - columns - 1); c <= Math.Min(Width - 1, column + columns + 1); c++)
            {
                if (Within(column, row, c, r, columns))
                {
                    yield return (c, r);
                }
            }
        }
    }

    // ---- the walk ----

    /// <summary>
    /// Whether the party, standing at <paramref name="from"/>, can walk to square (<paramref name="column"/>, <paramref name="row"/>) and stand
    /// there. The whole walk from a square is worked out at the first question and kept.
    /// </summary>
    public bool CanWalkTo(int column, int row, (int Column, int Row) from) => InWalk(column, row) && KeptWalk(from).Squares[At(column, row)];

    /// <summary>
    /// The places, by their numbers, that the party standing at <paramref name="from"/> can walk into: a place whose neighbour is always
    /// entered in its stead is not among them, nor is a closed one.
    /// </summary>
    public IReadOnlySet<int> PlacesFrom((int Column, int Row) from) => KeptWalk(from).Places;

    private Walk KeptWalk((int Column, int Row) from)
    {
        if (!_walks.TryGetValue(from, out var walk))
        {
            if (_walks.Count >= WalksKept)
            {
                _walks.Clear();
            }
            walk = WalkFrom(from);
            _walks[from] = walk;
        }
        return walk;
    }

    /// <summary>
    /// A square of the main land: outside the city from which the most squares can be walked to. The land the game is played on, all its
    /// cities but the two on the Danish islands.
    /// </summary>
    public (int Column, int Row) MainLand => _lands.Value[0];

    /// <summary>How the party can come to the square and stand there: on foot from the main land, by a ship to an island's city, or not at all.</summary>
    public SquareWay WayTo(int column, int row) => CanWalkTo(column, row, MainLand) ? SquareWay.OnFoot
        : _lands.Value.Skip(1).Any(land => CanWalkTo(column, row, land)) ? SquareWay.ByShip
        : SquareWay.None;

    /// <summary>
    /// Whether the party can come, on foot or by ship, to any square within <paramref name="columns"/> squares of this one. Worked out for the
    /// whole map at the first question with that distance and kept: a map picker asks it of every square to shade those refused.
    /// </summary>
    public bool CanComeNear(int column, int row, int columns)
    {
        if (!_near.TryGetValue(columns, out var near))
        {
            _near[columns] = near = FindNear(columns);
        }
        return near[At(column, row)];
    }

    // the squares with a square the party can stand on in their circle: each row of the circle is a run of squares, counted by running sums
    private bool[] FindNear(int columns)
    {
        // the squares the party can come to in each row, counted from the west: [row, column] is how many lie before the column
        var before = new int[Height, Width + 1];
        for (var r = 0; r < Height; r++)
        {
            for (var c = 0; c < Width; c++)
            {
                before[r, c + 1] = before[r, c] + (WayTo(c, r) != SquareWay.None ? 1 : 0);
            }
        }
        var near = new bool[Width * Height];
        var rows = columns * (WorldMap.TileWidth / WorldMap.RowHeight);
        foreach (var odd in new[] { 0, 1 })
        {
            // the run of columns, beside the middle's, that each row of a circle on an even or odd row covers
            const int Middle = 100;
            var runs = Enumerable.Range(-rows, 2 * rows + 1).Select(dr =>
            {
                var covered = Enumerable.Range(-columns - 1, 2 * columns + 3).Where(dc => Within(Middle, Middle + odd, Middle + dc, Middle + odd + dr, columns)).ToList();
                return (Row: dr, Covered: covered);
            }).Where(run => run.Covered.Count > 0).Select(run => (run.Row, West: run.Covered[0], East: run.Covered[^1])).ToList();
            for (var r = odd; r < Height; r += 2)
            {
                for (var c = 0; c < Width; c++)
                {
                    foreach (var (dr, west, east) in runs)
                    {
                        if (r + dr >= 0 && r + dr < Height && before[r + dr, Math.Clamp(c + east + 1, 0, Width)] > before[r + dr, Math.Clamp(c + west, 0, Width)])
                        {
                            near[At(c, r)] = true;
                            break;
                        }
                    }
                }
            }
        }
        return near;
    }

    // one square of each land that has a city, the largest land first
    private List<(int Column, int Row)> FindLands()
    {
        var lands = new List<((int Column, int Row) From, bool[] Squares)>();
        for (var city = 0; city < Location.CityCount && city < _places.Count; city++)
        {
            var (column, row) = Outside(city);
            if (InWalk(column, row) && !lands.Any(l => l.Squares[At(column, row)]))
            {
                lands.Add(((column, row), WalkFrom((column, row)).Squares));
            }
        }
        return lands.Count == 0 ? [(1, FirstRow)] : [.. lands.OrderByDescending(l => l.Squares.Count(reached => reached)).Select(l => l.From)];
    }

    /// <summary>The square the party stands on after leaving city <paramref name="city"/>: the usual start of the walk.</summary>
    public (int Column, int Row) OutsideCity(int city) => Outside(city);

    /// <summary>Whether the party's figure can step onto the square and stay there: neither deep water nor a place that takes it in.</summary>
    internal bool CanStand(int column, int row) => InWalk(column, row) && !IsDeep(column, row) && PlaceEntered(column, row) is null;

    /// <summary>The place a step onto the square leads into, or null.</summary>
    internal int? PlaceEntered(int column, int row) => _entered[At(column, row)] is var place and >= 0 ? place : null;

    /// <summary>
    /// Where a step onto the ground of place <paramref name="number"/> leads while the closed place <paramref name="opened"/> (it may be the
    /// same) stands open too, as a dragon's lair does once a dragon has come: <paramref name="number"/> itself when any of its ground leads to
    /// it, else the place that takes the party in instead, or null when no ground leads there.
    /// </summary>
    internal int? PlaceEnteredFor(int number, int opened)
    {
        var place = _places[number];
        int? instead = null;
        foreach (var (column, row) in Around(place, 4))
        {
            if (ReachAt(column, row, _places[opened]) is not (> 0 and var reach) || !Reaches(place, column, row, reach))
            {
                continue;
            }
            // as LayPlaces has it: the first by number
            var first = Enumerable.Range(0, number + 1).First(i => (i == number || i == opened || _places[i].ArrivalCard != CardDispatcher.EndOfCards)
                && Reaches(_places[i], column, row, reach));
            if (first == number)
            {
                return number;
            }
            instead ??= first;
        }
        return instead;
    }

    /// <summary>The squares beside one, as the figure moves: left and right, and two in each of the rows above and below.</summary>
    public static IEnumerable<(int Column, int Row)> Beside(int column, int row)
    {
        var shift = row % 2;
        yield return (column - 1, row);
        yield return (column + 1, row);
        yield return (column - 1 + shift, row - 1);
        yield return (column + shift, row - 1);
        yield return (column - 1 + shift, row + 1);
        yield return (column + shift, row + 1);
    }

    /// <summary>The square the party stands on once it has left place <paramref name="place"/>, one row south of the place or of its city's exit.</summary>
    internal (int Column, int Row) Outside(int place)
    {
        var (x, y) = place < Location.CityCount ? _cityExit(place) : (_places[place].X, _places[place].Y);
        return (x, y + 1);
    }

    // every square the party can stand on, walking from one: a flood fill over the squares beside each other, through the places
    private Walk WalkFrom((int Column, int Row) from)
    {
        var reached = new bool[Width * Height];
        var seenPlaces = new HashSet<int>();
        var open = new Queue<(int Column, int Row)>();
        // a few villages stand on a great river and let the party out onto it: a party that starts on deep water may go on over it, as in the
        //   game, until it is ashore (the squares passed so, or null: it starts on land)
        var afloat = InWalk(from.Column, from.Row) && IsDeep(from.Column, from.Row) ? new bool[Width * Height] : null;
        void Reach((int Column, int Row) square, bool onWater)
        {
            if (!InWalk(square.Column, square.Row) || reached[At(square.Column, square.Row)])
            {
                return;
            }
            if (IsDeep(square.Column, square.Row))
            {
                if (onWater && !afloat![At(square.Column, square.Row)])
                {
                    afloat[At(square.Column, square.Row)] = true;
                    open.Enqueue(square);
                }
                return;
            }
            // a place takes the party in, and lets it out at its own square of exit
            if (PlaceEntered(square.Column, square.Row) is { } place)
            {
                if (seenPlaces.Add(place))
                {
                    LetOut(place);
                }
                return;
            }
            reached[At(square.Column, square.Row)] = true;
            open.Enqueue(square);
        }
        // out of a place the party stands on the square whatever it is, a place's too (the game asks only at the next step)
        void LetOut(int place)
        {
            var (column, row) = Outside(place);
            if (InWalk(column, row) && !IsDeep(column, row))
            {
                open.Enqueue((column, row));
                reached[At(column, row)] |= PlaceEntered(column, row) is null;
            }
        }
        if (InWalk(from.Column, from.Row) && PlaceEntered(from.Column, from.Row) is not null)
        {
            open.Enqueue(from);
        }
        Reach(from, onWater: afloat is not null);
        while (open.TryDequeue(out var square))
        {
            var onWater = afloat?[At(square.Column, square.Row)] == true;
            foreach (var next in Beside(square.Column, square.Row))
            {
                Reach(next, onWater);
            }
        }
        return new Walk(reached, seenPlaces);
    }

    // deep water under the step, as the step reads it (near the west border the square to the east, or either)
    private bool IsDeep(int column, int row) =>
        (column > AlwaysReadEast && Terrain.IsDeepWater(_map.TerrainAt(column, row)))
        || (column <= MayReadEast && Terrain.IsDeepWater(_map.TerrainAt(column + 1, row)));

    private bool InWalk(int column, int row) => column >= 1 && column <= Width - 2 && row >= FirstRow && row <= Height - 2;

    private int At(int column, int row) => row * Width + column;

    // for each square: the place a step onto it leads into (-1: none), and whether it lies in the reach of one
    private (int[] Entered, bool[] Beside) LayPlaces()
    {
        var entered = new int[Width * Height];
        var beside = new bool[Width * Height];
        Array.Fill(entered, -1);
        for (var i = 0; i < _places.Count; i++)
        {
            var place = _places[i];
            if (i >= Location.GameCount)
            {
                // a mod's new place takes the party in on its own square only, before any other (OverlandTravel.NewPlaceAt)
                foreach (var (column, row) in Around(place, 1))
                {
                    beside[At(column, row)] = true;
                }
                if (place.ArrivalCard != CardDispatcher.EndOfCards)
                {
                    entered[At(place.X, place.Y)] = i;
                }
                continue;
            }
            var wide = i < Location.CityCount || Terrain.PlaceIconCode(place.Icon) == Terrain.City;
            foreach (var (column, row) in Around(place, wide ? 4 : 1))
            {
                beside[At(column, row)] = true;
            }
            // a place that is closed (a dragon's lair, a place the game opens later) takes nobody in, but its ground is not free
            if (place.ArrivalCard == CardDispatcher.EndOfCards)
            {
                continue;
            }
            // the step enters the first place by number whose reach holds the square, the reach being the square's own: 4 on a city's
            //   ground, 1 on another place's (OverlandTravel.PlaceAt)
            foreach (var (column, row) in Around(place, 4))
            {
                if (entered[At(column, row)] < 0 && ReachAt(column, row) is var reach and > 0 && Reaches(place, column, row, reach))
                {
                    entered[At(column, row)] = i;
                }
            }
        }
        return (entered, beside);
    }

    // the squares from which a step that looks so far around finds the place
    private IEnumerable<(int Column, int Row)> Around(Location place, int reach)
    {
        for (var row = Math.Max(0, place.Y - reach - 1); row <= Math.Min(Height - 1, place.Y + reach); row++)
        {
            for (var column = Math.Max(0, place.X - reach - 1); column <= Math.Min(Width - 1, place.X + reach); column++)
            {
                yield return (column, row);
            }
        }
    }

    // how far a step onto the square looks for a place: 4 on a city's ground, 1 on another place's, 0 when it looks for none. A closed place
    //   has no ground on the map; with opened, it has that of its icon
    private int ReachAt(int column, int row, Location? opened = null)
    {
        int Of(int c) => (opened is not null && (c, row) == (opened.X, opened.Y) ? Terrain.PlaceIconCode(opened.Icon) : _map.TerrainAt(c, row)) switch
        {
            Terrain.City => 4,
            var terrain => Terrain.CanEnterPlace(terrain) ? 1 : 0,
        };
        var here = column > AlwaysReadEast ? Of(column) : 0;
        var east = column <= MayReadEast ? Of(column + 1) : 0;
        return Math.Max(here, east);
    }

    /// <summary>
    /// Whether ground (<c>*</c>) on a square lets the party into a town that stands on <paramref name="town"/>: further off it leads nowhere.
    /// </summary>
    public static bool GroundLeads((int Column, int Row) town, int column, int row) => Reaches(new Location { X = town.Column, Y = town.Row }, column, row, 4);

    private static bool Reaches(Location place, int column, int row, int reach) =>
        place.X >= column - reach && place.X <= column + reach + 1 && place.Y >= row - reach && place.Y <= row + reach + 1;
}
