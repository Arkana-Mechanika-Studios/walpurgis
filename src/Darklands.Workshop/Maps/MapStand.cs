using System.Collections.Immutable;
using Darklands.Content.Maps;
using Darklands.Core.World;
using Darklands.Simulation.Overland;

namespace Darklands.Workshop.Maps;

/// <summary>
/// Where a town or place of a map may stand: the quick questions asked while it is dragged, a town's ground and gate that go along with it,
/// and the letters of the land that change. The game's own long check, whether the party can walk there, comes after.
/// </summary>
/// <remarks>
/// Every other row of the map stands half a square further right, so a shape is moved by its place on the screen: counted in half squares, a
/// square is at <c>2 * column</c>, and one more in an odd row.
/// </remarks>
// Not in the original: the Workshop's page of maps.
internal sealed class MapStand
{
    /// <summary>
    /// The letters of the land asked about: a town's ground, the waters no one can stand in, and what a town is not left behind as.
    /// </summary>
    private const char Ground = '*', Sea = '~', GreatRiver = '=', Road = '+', Plain = '_';

    private const string NoGround = "*~=-+fH";

    // a small river, its fords and its bridges
    private const string SmallRiver = "-fH";

    // the rows the travel map keeps the party from, and how far around a step into a town or village looks for one (MapSquares)
    private const int FirstRow = 6, WideReach = 4;

    // a new town's ground, from its square: that square and the one right of it, and the two between them a row lower
    private static readonly (int Half, int Row)[] SmallTown = [(0, 0), (2, 0), (-1, 1), (1, 1)];

    private readonly OwnMap _map;
    private readonly LandText _letters;
    private readonly int _number;
    private readonly bool _town, _wide;
    private readonly (int Column, int Row)? _from, _exit;
    private readonly List<(int Column, int Row)> _ground = [];
    private readonly List<(int Half, int Row)> _shape;
    private readonly List<Standing> _others;
    private readonly Dictionary<int, List<(int Column, int Row)>> _grounds;

    // a town or place on the map and the squares by which the party comes into it
    private sealed record Standing(int Number, string Name, (int Column, int Row) At, bool Wide, IReadOnlyList<(int Column, int Row)> Steps);

    /// <summary>
    /// For moving the town or place <paramref name="spot"/> of <paramref name="map"/>, whose letters are <paramref name="letters"/>.
    /// </summary>
    public MapStand(OwnMap map, LandText letters, OwnSpot spot) : this(map, letters, spot.Kind, spot.Number, spot.At, spot.Exit)
    {
    }

    /// <summary>For a new one of <paramref name="kind"/>, which comes after all the others of its list.</summary>
    public MapStand(OwnMap map, LandText letters, string kind)
        : this(map, letters, kind, kind == OwnSpot.Town ? map.Spots.Count(s => s.IsTown) : Location.CityCount + map.Spots.Count(s => !s.IsTown), null, null)
    {
    }

    private MapStand(OwnMap map, LandText letters, string kind, int number, (int Column, int Row)? from, (int Column, int Row)? exit)
    {
        (_map, _letters, _number, _from, _exit) = (map, letters, number, from, exit);
        (_town, _wide) = (kind == OwnSpot.Town, IsWide(kind));
        _grounds = Grounds();
        _others = [.. map.Spots.Where(s => s.Number != number && s.At is var (c, r) && Has(c, r)).Select(s =>
            new Standing(s.Number, s.Name, s.At!.Value, IsWide(s.Kind), s.IsTown && GroundOf(s) is { Count: > 0 } ground ? ground : [s.At.Value]))];
        if (_town && from is var (column, row) && Has(column, row))
        {
            _ground = GroundOf(map.Spot(number)!);
        }
        _shape = _ground.Count > 0 ? [.. _ground.Select(s => (Half(s) - Half(from!.Value), s.Row - from.Value.Row))] : _town ? [.. SmallTown] : [];
    }

    private static bool IsWide(string kind) => kind is OwnSpot.Town or "village";

    private bool Has(int column, int row) => _map.Land!.Has(column, row);

    private static int Half((int Column, int Row) at) => 2 * at.Column + at.Row % 2;

    // how far apart two squares lie on the screen, squared
    private static int Far((int Column, int Row) a, (int Column, int Row) b)
    {
        var (x, y) = ((Half(a) - Half(b)) * WorldMap.TileWidth / 2, (a.Row - b.Row) * WorldMap.RowHeight);
        return x * x + y * y;
    }

    /// <summary>A town's ground: the <c>*</c> squares that touch it and each other, and are nearer to it than to any other town.</summary>
    public List<(int Column, int Row)> GroundOf(OwnSpot town) => _grounds.GetValueOrDefault(town.Number, []);

    // the ground of every town, by its number. Each square that is ground belongs to one: also one lying as near to two towns, and one that
    // is nearer to a town whose own ground does not reach it. Only ground that touches no town's is nobody's
    private Dictionary<int, List<(int Column, int Row)>> Grounds()
    {
        var towns = _map.Spots.Where(s => s.IsTown && s.At is not null).Select(s => (s.Number, At: s.At!.Value)).ToList();
        var grounds = new Dictionary<int, List<(int Column, int Row)>>();
        var owned = new HashSet<(int, int)>();
        bool IsGround((int Column, int Row) at) => Has(at.Column, at.Row) && _letters[at.Column, at.Row] == Ground;
        foreach (var (number, at) in towns)
        {
            var ground = grounds[number] = [];
            var open = new Queue<(int Column, int Row)>([at]);
            var seen = new HashSet<(int, int)> { at };
            while (open.TryDequeue(out var square))
            {
                if (IsGround(square) && towns.MinBy(t => (Far(square, t.At), t.At.Row, t.Number)).Number == number)
                {
                    ground.Add(square);
                    owned.Add(square);
                }
                else if (square != at)
                {
                    continue;
                }
                foreach (var next in Beside(square).Where(seen.Add))
                {
                    open.Enqueue(next);
                }
            }
        }
        // what is left over goes to the town whose ground it touches
        var more = new Queue<(int Number, (int Column, int Row) At)>(grounds.SelectMany(g => g.Value.Select(s => (g.Key, s))));
        while (more.TryDequeue(out var from))
        {
            foreach (var next in Beside(from.At).Where(s => IsGround(s) && owned.Add(s)))
            {
                grounds[from.Number].Add(next);
                more.Enqueue((from.Number, next));
            }
        }
        return grounds;
    }

    // the squares that touch one: left and right, two in each of the next rows, and the ones straight above and below, whose corners meet
    private static IEnumerable<(int Column, int Row)> Beside((int Column, int Row) at) =>
        MapSquares.Beside(at.Column, at.Row).Append((at.Column, at.Row - 2)).Append((at.Column, at.Row + 2));

    // the squares of the ground with the town at another place
    private List<(int Column, int Row)> GroundAt((int Column, int Row) at) =>
        [.. _shape.Select(s => (Row: at.Row + s.Row, Half: Half(at) + s.Half)).Select(s => ((s.Half - Math.Abs(s.Row % 2)) / 2, s.Row))];

    // ---- the quick questions ----

    /// <summary>Why it cannot stand on a square, as the end of "it cannot stand there: …", or null: it can.</summary>
    public string? WhyNot((int Column, int Row) at)
    {
        if (!Has(at.Column, at.Row))
        {
            return "that is off the map";
        }
        if (!InWalk(at))
        {
            return "that is the edge of the map, where the party never comes";
        }
        if (_letters[at.Column, at.Row] is Sea)
        {
            return "that is the sea";
        }
        if (_letters[at.Column, at.Row] is GreatRiver)
        {
            return "that is a great river";
        }
        if (_others.FirstOrDefault(o => o.At == at) is { } same)
        {
            return $"{same.Name} stands there";
        }
        var steps = _town ? [.. GroundAt(at).Where(CanLie)] : new List<(int Column, int Row)> { at };
        if (_others.FirstOrDefault(o => o.Steps.Any(steps.Contains)) is { } taken)
        {
            return $"{taken.Name} is too near";
        }
        // the game takes the party into the first town or place, in the file's order, within reach of its step
        var here = new Standing(_number, "", at, _wide, steps);
        var all = _others.Append(here).ToList();
        if (!Entered(here, all))
        {
            return $"{First(steps.Count > 0 ? steps[0] : at, _wide, all).Name} is too near: the party would come there instead";
        }
        var near = _others.Where(o => Math.Abs(o.At.Column - at.Column) <= 12 && Math.Abs(o.At.Row - at.Row) <= 16);
        if (near.FirstOrDefault(o => Entered(o, _others) && !Entered(o, all)) is { } blocked)
        {
            return $"{blocked.Name} is too near: the party could not come there any more";
        }
        return _town && GateFor(at) is null ? "there is no free land beside it for its gate" : null;
    }

    private bool CanLie((int Column, int Row) at) => Has(at.Column, at.Row) && _letters[at.Column, at.Row] is not (Sea or GreatRiver);

    private bool InWalk((int Column, int Row) at) => at.Column >= 1 && at.Column <= _map.Land!.Columns - 2 && at.Row >= FirstRow && at.Row <= _map.Land.Rows - 2;

    private static bool Entered(Standing one, List<Standing> all) => one.Steps.Any(s => First(s, one.Wide, all).Number == one.Number);

    // the one a step onto a square leads into (MapSquares.LayPlaces); there is always one, whose square it is
    private static Standing First((int Column, int Row) step, bool wide, List<Standing> all)
    {
        var reach = wide ? WideReach : 1;
        return all.Where(o => o.At.Column >= step.Column - reach && o.At.Column <= step.Column + reach + 1 && o.At.Row >= step.Row - reach && o.At.Row <= step.Row + reach + 1)
            .MinBy(o => o.Number) ?? all.First(o => o.Steps.Contains(step));
    }

    // ---- a town's gate ----

    /// <summary>Why a town's gate cannot be on a square, as the end of "the gate cannot be there: …", or null: it can.</summary>
    public string? WhyNoGate((int Column, int Row) gate) => WhyNoGate(gate, _from is { } at ? Letters(at) : []);

    // letters: those that differ from the file's
    private string? WhyNoGate((int Column, int Row) gate, Dictionary<(int Column, int Row), char> letters)
    {
        var below = (gate.Column, Row: gate.Row + 1);
        if (!Has(gate.Column, gate.Row) || !Has(below.Column, below.Row) || !InWalk(below))
        {
            return "the party comes out a row below it, and that is off the map or at its edge";
        }
        return letters.GetValueOrDefault(below, _letters[below.Column, below.Row]) switch
        {
            Sea => "the party comes out a row below it, and that is the sea",
            GreatRiver => "the party comes out a row below it, and that is a great river",
            Ground => "the party comes out a row below it, and that is a town's ground: it would go in again",
            _ => _others.FirstOrDefault(o => o.At == below) is { } other ? $"the party comes out a row below it, and there stands {other.Name}" : null,
        };
    }

    /// <summary>
    /// The gate of the town once it stands on a square: where the old one was from it, or, when that is no free land and for a new town, two
    /// rows below it or the nearest square to that. Null: there is none near.
    /// </summary>
    public (int Column, int Row)? GateFor((int Column, int Row) at)
    {
        var letters = Letters(at);
        if (_exit is { } exit && _from is { } from)
        {
            var row = at.Row + exit.Row - from.Row;
            var moved = ((Half(at) + Half(exit) - Half(from) - Math.Abs(row % 2)) / 2, row);
            if (WhyNoGate(moved, letters) is null)
            {
                return moved;
            }
        }
        const int Columns = 4, Rows = 12;
        var best = (at.Column, Row: at.Row + 2);
        var free = Enumerable.Range(best.Row - Rows, 2 * Rows + 1).SelectMany(r => Enumerable.Range(best.Column - Columns, 2 * Columns + 1).Select(c => (Column: c, Row: r)))
            .Where(s => WhyNoGate(s, letters) is null).OrderBy(s => Far(s, best)).ThenByDescending(s => s.Row).ToList();
        return free.Count > 0 ? free[0] : null;
    }

    /// <summary>Whether a road passes near the square below a gate.</summary>
    public bool HasRoad((int Column, int Row) gate)
    {
        const int Columns = 2, Rows = 5;
        for (var row = gate.Row - Rows; row <= gate.Row + Rows + 1; row++)
        {
            for (var column = gate.Column - Columns; column <= gate.Column + Columns; column++)
            {
                if (Has(column, row) && _letters[column, row] == Road)
                {
                    return true;
                }
            }
        }
        return false;
    }

    // ---- the letters ----

    /// <summary>
    /// The letters of the land once it stands on a square: a town's ground there, and where its ground was the land around it. Water it would
    /// lie on stays water.
    /// </summary>
    public Dictionary<(int Column, int Row), char> Letters((int Column, int Row) at)
    {
        if (!_town || at == _from && _ground.Count > 0)
        {
            return [];
        }
        var letters = Left();
        foreach (var square in GroundAt(at).Where(CanLie))
        {
            letters[square] = Ground;
        }
        return letters;
    }

    /// <summary>
    /// What towns cover once it stands on a square: as <see cref="MapDraft.Covered"/> before, but for the ground it leaves, and with the
    /// letters of the ground it takes.
    /// </summary>
    public ImmutableDictionary<(int Column, int Row), char> Covers((int Column, int Row) at)
    {
        var covered = _map.Draft.Covered;
        if (!_town || at == _from && _ground.Count > 0)
        {
            return covered;
        }
        var left = Left();
        return Uncovered().SetItems(GroundAt(at).Where(CanLie)
            .Select(s => KeyValuePair.Create(s, left.TryGetValue(s, out var land) ? land
                : _letters[s.Column, s.Row] == Ground ? covered.GetValueOrDefault(s, Plain) : _letters[s.Column, s.Row])));
    }

    /// <summary>What towns cover once this one is gone.</summary>
    public ImmutableDictionary<(int Column, int Row), char> Uncovered() => _map.Draft.Covered.RemoveRange(_ground);

    /// <summary>What of the land's lines a town on a square lies on, in words ("a road and a small river"), or "".</summary>
    public string LiesOn((int Column, int Row) at)
    {
        var covered = Covers(at);
        var letters = _town ? GroundAt(at).Where(CanLie).Select(s => covered.GetValueOrDefault(s, ' ')).ToHashSet() : [];
        return MapWords.List([.. new[] { (Is: letters.Contains(Road), Words: "a road"), (Is: letters.Overlaps(SmallRiver), Words: "a small river") }.Where(w => w.Is).Select(w => w.Words)]);
    }

    /// <summary>
    /// The land a town leaves behind: what its ground was laid over here, and where nobody knows what was there, the land most of the squares
    /// beside have.
    /// </summary>
    public Dictionary<(int Column, int Row), char> Left()
    {
        var left = _ground.Where(_map.Draft.Covered.ContainsKey).ToDictionary(s => s, s => _map.Draft.Covered[s]);
        var waiting = _ground.Where(s => !left.ContainsKey(s)).ToList();
        while (waiting.Count > 0)
        {
            // the squares at its edge first; what lies further in then has a neighbour with land
            var known = waiting.Select(s => (Square: s, Around: Beside(s).Take(6).Where(b => Has(b.Column, b.Row))
                .Select(b => left.TryGetValue(b, out var now) ? now : _letters[b.Column, b.Row]).Where(l => !NoGround.Contains(l, StringComparison.Ordinal)).ToList())).ToList();
            var edge = known.Where(k => k.Around.Count > 0).ToList();
            foreach (var (square, around) in edge.Count > 0 ? edge : known)
            {
                left[square] = around.Count == 0 ? Plain : around.GroupBy(l => l).OrderByDescending(g => g.Count()).First().Key;
            }
            waiting.RemoveAll(left.ContainsKey);
        }
        return left;
    }
}
