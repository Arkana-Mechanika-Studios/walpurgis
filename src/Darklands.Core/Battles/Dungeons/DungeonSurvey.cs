namespace Darklands.Core.Battles.Dungeons;

/// <summary>
/// Where a party can walk in a built dungeon, level by level, from where it starts: a flood over the cells that goes through open
/// doorways and shut doors, up and down the stairs, and into the rooms a door or a hidden wall uncovers. A mod's dungeon is checked with
/// it before anybody enters (docs/MODS.md "Dungeons"): the way out, the leader and the quest object must lie where the party can go
/// without finding a secret door.
/// </summary>
/// <remarks>
/// New code (no original); nothing of the game's own battles uses it. It errs on the safe side: a cell with furniture counts as blocked
/// (the party can often pass beside it), a room counts as shut until the thing that opens it is itself reached, and secret doors are
/// never used. It only reads the levels, as the builders made them (their wall lists not relocated yet: <c>PrepareLevels</c>).
/// </remarks>
public sealed class DungeonSurvey
{
    // the level's records the battle reads (TacticalBattle.Dungeon.cs has the same places)
    private const int TriggerCountAt = 0x2184, TriggersAt = 0x2186, ListCountAt = 0x2488, ListsAt = 0x248A, ListBase = 0x24C6;
    private const int ChestCountAt = 0x300C, ChestsAt = 0x300E, ZoneCountAt = 0x3326, ZonesAt = 0x3328, ExitsAt = 0x2FB8;
    private const int OpenWallsTrigger = 6;

    private readonly IReadOnlyList<BattlefieldLevel> _levels;
    private readonly bool _throughLocks;
    private readonly bool[][,] _reached;

    /// <summary>How many steps from the start each cell reached lies (a flight of stairs counts as <see cref="StairsSteps"/>).</summary>
    private readonly int[][,] _steps;

    private const int StairsSteps = 40;

    /// <summary>The wall groups (hidden rooms) uncovered so far on each level.</summary>
    private readonly HashSet<int>[] _uncovered;

    /// <summary>The groups each hidden cell belongs to, by level: it can be entered once all of them are uncovered.</summary>
    private readonly Dictionary<(int X, int Y), List<int>>[] _hiddenBy;

    /// <param name="levels">The levels, by number.</param>
    /// <param name="start">The level the party starts on.</param>
    /// <param name="throughLocks">Whether locked doors count as doors the party can open.</param>
    public DungeonSurvey(IReadOnlyList<BattlefieldLevel> levels, int start, bool throughLocks = false)
    {
        _levels = levels;
        _throughLocks = throughLocks;
        _reached = [.. levels.Select(_ => new bool[BattlefieldLevel.Size, BattlefieldLevel.Size])];
        _steps = [.. levels.Select(_ => new int[BattlefieldLevel.Size, BattlefieldLevel.Size])];
        _uncovered = [.. levels.Select(_ => new HashSet<int>())];
        _hiddenBy = [.. levels.Select(HiddenCells)];
        if (start >= 0 && start < levels.Count)
        {
            Uncover(start, levels[start].PartyRoom);
            Reach(start, levels[start].PartyStart);
            while (Spread())
            {
            }
            Measure(start);
        }
    }

    /// <summary>
    /// The shortest walk from the start to every cell reached, now that all is known: while the flood spreads, a cell may first be come to by
    /// a long way round.
    /// </summary>
    private void Measure(int start)
    {
        foreach (var steps in _steps)
        {
            for (var i = 0; i < steps.Length; i++)
            {
                steps[i / BattlefieldLevel.Size, i % BattlefieldLevel.Size] = int.MaxValue;
            }
        }
        var next = new PriorityQueue<(int Level, int X, int Y), int>();
        void Come(int l, int x, int y, int steps)
        {
            if (Reaches(l, x, y) && steps < _steps[l][x, y])
            {
                _steps[l][x, y] = steps;
                next.Enqueue((l, x, y), steps);
            }
        }
        Come(start, _levels[start].PartyStart.Column, _levels[start].PartyStart.Row, 0);
        while (next.TryDequeue(out var c, out var walked))
        {
            if (walked > _steps[c.Level][c.X, c.Y])
            {
                continue;
            }
            for (var side = 0; side < 4; side++)
            {
                var (nx, ny) = Next(c.X, c.Y, side);
                if (Reaches(c.Level, nx, ny) && IsPassable(c.Level, c.X, c.Y, side) && Stands(c.Level, nx, ny))
                {
                    Come(c.Level, nx, ny, walked + 1);
                }
            }
            for (var k = 0; k < _levels[c.Level].ExitCount && k < BattlefieldLevel.MaxExits; k++)
            {
                var at = ExitsAt + 14 * k;
                if (Covers(Box(c.Level, at), c.X, c.Y))
                {
                    var to = new MapPoint(_levels[c.Level].GetWord(at + 8), _levels[c.Level].GetWord(at + 10));
                    Come((sbyte)_levels[c.Level].GetByte(at + 6), to.Column, to.Row, walked + StairsSteps);
                }
            }
        }
    }

    /// <summary>Whether the party can stand in the cell of a point of the level.</summary>
    public bool Reaches(int level, MapPoint at) => Reaches(level, at.Column, at.Row);

    /// <summary>Whether the party can stand in cell (<paramref name="x"/>, <paramref name="y"/>) of the level.</summary>
    public bool Reaches(int level, int x, int y) =>
        level >= 0 && level < _levels.Count && x is >= 0 and < BattlefieldLevel.Size && y is >= 0 and < BattlefieldLevel.Size && _reached[level][x, y];

    /// <summary>About how far from the start a cell lies, in cells walked (the deepest rooms have the most); −1 out of reach.</summary>
    public int Steps(int level, MapPoint at) => Reaches(level, at) ? _steps[level][at.Column, at.Row] : -1;

    /// <summary>The cells the party can stand in on a level.</summary>
    public IEnumerable<(int X, int Y)> Cells(int level)
    {
        for (var x = 0; x < BattlefieldLevel.Size; x++)
        {
            for (var y = 0; y < BattlefieldLevel.Size; y++)
            {
                if (_reached[level][x, y])
                {
                    yield return (x, y);
                }
            }
        }
    }

    /// <summary>The numbers of a level's chests the party can stand at, with how far from the start each lies.</summary>
    public IReadOnlyList<(int Chest, int Steps)> Chests(int level) =>
        [.. Enumerable.Range(0, _levels[level].GetByte(ChestCountAt)).Select(k => (Chest: k, Steps: StepsAt(level, Box(level, ChestsAt + 0x2C * k))))
            .Where(c => c.Steps >= 0)];

    /// <summary>The cell a level's chest stands in (the Workshop's plan of a dungeon).</summary>
    public (int X, int Y) ChestCell(int level, int chest) => Cell(Box(level, ChestsAt + 0x2C * chest));

    /// <summary>The cells of a level's stairs and ladders the party can come to (the Workshop's plan of a dungeon).</summary>
    public IReadOnlyList<(int X, int Y)> Stairs(int level) =>
        [.. Enumerable.Range(0, Math.Min(_levels[level].ExitCount, BattlefieldLevel.MaxExits)).Select(k => Box(level, ExitsAt + 14 * k)).Where(b => Touches(level, b)).Select(Cell)];

    /// <summary>The doors of a level that are not secret: a cell and its side (0 north, 1 east, 2 south, 3 west), both halves of a wide one.</summary>
    public IEnumerable<((int X, int Y) Cell, int Side)> Doors(int level)
    {
        for (var k = 0; k < _levels[level].DoorCount && k < BattlefieldLevel.MaxDoors; k++)
        {
            var d = _levels[level].Door(k).ToArray();
            if (DoorSide(d) is >= 0 and var side)
            {
                yield return ((d[8] & 0x3F, d[9] & 0x3F), side);
                if ((d[10] & 0x3F) != 0)
                {
                    yield return ((d[10] & 0x3F, d[11] & 0x3F), side);
                }
            }
        }
    }

    /// <summary>Whether a wall or the rock closes a side of a cell.</summary>
    public bool IsWalled(int level, (int X, int Y) cell, int side)
    {
        var (x, y) = Next(cell.X, cell.Y, side);
        return x is < 0 or >= BattlefieldLevel.Size || y is < 0 or >= BattlefieldLevel.Size || _levels[level][x, y].IsVoid
            || Wall(_levels[level], cell.X, cell.Y, side) != 0;
    }

    // the side of its cell a door's record names (in the top bits of its bytes 8 and 9), −1 for none
    private static int DoorSide(ReadOnlySpan<byte> d) =>
        (d[8] & 0x80) != 0 ? 0 : (d[8] & 0x40) != 0 ? 1 : (d[9] & 0x80) != 0 ? 2 : (d[9] & 0x40) != 0 ? 3 : -1;

    // the cell in the middle of a box of map pixels
    private static (int X, int Y) Cell((int X, int Y, int W, int H) box) => ((box.X + box.W / 2) >> 5, (box.Y + box.H / 2) >> 4);

    /// <summary>Whether the party can walk out of the dungeon: a way out on some level lies where it can go.</summary>
    public bool FindsAWayOut => Enumerable.Range(0, _levels.Count).Any(WayOut);

    /// <summary>Whether a way out lies within reach on this level.</summary>
    public bool WayOut(int level) => Enumerable.Range(0, _levels[level].GetByte(ZoneCountAt)).Any(k =>
    {
        var at = ZonesAt + 10 * k;
        var l = _levels[level];
        return Touches(level, (l.GetWord(at), l.GetWord(at + 2), l.GetWord(at + 4), l.GetWord(at + 6)));
    });

    /// <summary>The locked doors the party can stand at, by level and door number.</summary>
    public IReadOnlyList<(int Level, int Door)> LockedDoors()
    {
        var found = new List<(int, int)>();
        for (var l = 0; l < _levels.Count; l++)
        {
            for (var k = 0; k < _levels[l].DoorCount && k < BattlefieldLevel.MaxDoors; k++)
            {
                if (_levels[l].Door(k)[7] != 0 && Touches(l, Box(l, DoorAt(k))))
                {
                    found.Add((l, k));
                }
            }
        }
        return found;
    }

    /// <summary>One pass over every level: true while it still reaches something new.</summary>
    private bool Spread()
    {
        var more = false;
        for (var l = 0; l < _levels.Count; l++)
        {
            more |= Flood(l);
            more |= OpenWalls(l);
            more |= TakeStairs(l);
        }
        return more;
    }

    /// <summary>From every cell reached on the level to its neighbours, until no new one is found.</summary>
    private bool Flood(int l)
    {
        var any = false;
        var queue = new Queue<(int X, int Y)>(Cells(l));
        while (queue.TryDequeue(out var c))
        {
            for (var side = 0; side < 4; side++)
            {
                var (nx, ny) = Next(c.X, c.Y, side);
                if (nx is < 0 or >= BattlefieldLevel.Size || ny is < 0 or >= BattlefieldLevel.Size || _reached[l][nx, ny])
                {
                    continue;
                }
                if (IsPassable(l, c.X, c.Y, side) && Stands(l, nx, ny))
                {
                    _reached[l][nx, ny] = any = true;
                    queue.Enqueue((nx, ny));
                }
            }
        }
        return any;
    }

    /// <summary>Whether nothing closes that side of a cell but a door the party can use.</summary>
    private bool IsPassable(int l, int x, int y, int side) => Wall(_levels[l], x, y, side) is not (>= 1 and <= 11) || GoesThroughADoor(l, x, y, side);

    /// <summary>Whether a door the party can use from cell (x, y) is on that side of it; the room behind it is then uncovered.</summary>
    private bool GoesThroughADoor(int l, int x, int y, int side)
    {
        var level = _levels[l];
        var edge = Edge(x, y, side);
        for (var k = 0; k < level.DoorCount && k < BattlefieldLevel.MaxDoors; k++)
        {
            var d = level.Door(k);
            var doorSide = DoorSide(d);
            if (doorSide < 0 || !_throughLocks && d[7] != 0 || !Covers(Box(l, DoorAt(k)), x, y))
            {
                continue;
            }
            if (Edge(d[8] & 0x3F, d[9] & 0x3F, doorSide) == edge || (d[10] & 0x3F) != 0 && Edge(d[10] & 0x3F, d[11] & 0x3F, doorSide) == edge)
            {
                Uncover(l, (sbyte)d[6]);
                return true;
            }
        }
        return false;
    }

    /// <summary>The spots that uncover a hidden room when somebody steps on them.</summary>
    private bool OpenWalls(int l)
    {
        var level = _levels[l];
        var any = false;
        for (var k = 0; k < level.GetByte(TriggerCountAt); k++)
        {
            var at = TriggersAt + 14 * k;
            if (level.GetWord(at + 6) == OpenWallsTrigger && Touches(l, Box(l, at)))
            {
                any |= Uncover(l, level.GetWord(at + 10));
            }
        }
        return any;
    }

    /// <summary>The stairs and ladders the party can stand on lead to their spots on other levels.</summary>
    private bool TakeStairs(int l)
    {
        var level = _levels[l];
        var any = false;
        for (var k = 0; k < level.ExitCount && k < BattlefieldLevel.MaxExits; k++)
        {
            var at = ExitsAt + 14 * k;
            int to = (sbyte)level.GetByte(at + 6);
            if (to < 0 || to >= _levels.Count || !Touches(l, Box(l, at)))
            {
                continue;
            }
            any |= Uncover(to, (sbyte)level.GetByte(at + 7));
            any |= Reach(to, new MapPoint(level.GetWord(at + 8), level.GetWord(at + 10)));
        }
        return any;
    }

    /// <summary>The party stands at a point it was put on (the start, or where stairs lead), furniture or not.</summary>
    private bool Reach(int l, MapPoint at)
    {
        int x = at.Column, y = at.Row;
        if (x is < 0 or >= BattlefieldLevel.Size || y is < 0 or >= BattlefieldLevel.Size || _reached[l][x, y] || _levels[l][x, y].IsVoid)
        {
            return false;
        }
        return _reached[l][x, y] = true;
    }

    /// <summary>A cell somebody can walk into: part of the level, without furniture, and not in a room still hidden.</summary>
    private bool Stands(int l, int x, int y)
    {
        var cell = _levels[l][x, y];
        return !cell.IsVoid && cell.Furniture == 0
            && (!_hiddenBy[l].TryGetValue((x, y), out var groups) || groups.All(_uncovered[l].Contains));
    }

    private bool Uncover(int l, int group) => group >= 0 && _uncovered[l].Add(group);

    /// <summary>Whether a cell the party can stand in lies under the box (map pixels); a box switched off (x 0 or less) is none.</summary>
    private bool Touches(int l, (int X, int Y, int W, int H) box) => StepsAt(l, box) >= 0;

    /// <summary>The steps to the nearest cell within reach under the box, −1 when there is none.</summary>
    private int StepsAt(int l, (int X, int Y, int W, int H) box)
    {
        var nearest = -1;
        if (box.X <= 0)
        {
            return nearest;
        }
        for (var x = box.X >> 5; x <= (box.X + box.W - 1) >> 5; x++)
        {
            for (var y = box.Y >> 4; y <= (box.Y + box.H - 1) >> 4; y++)
            {
                if (Reaches(l, x, y) && (nearest < 0 || _steps[l][x, y] < nearest))
                {
                    nearest = _steps[l][x, y];
                }
            }
        }
        return nearest;
    }

    private static bool Covers((int X, int Y, int W, int H) box, int x, int y) =>
        box.X > 0 && box.X < (x + 1) << 5 && box.X + box.W > x << 5 && box.Y < (y + 1) << 4 && box.Y + box.H > y << 4;

    private (int X, int Y, int W, int H) Box(int l, int at) =>
        (_levels[l].GetWord(at), _levels[l].GetWord(at + 2), _levels[l].GetByte(at + 4), _levels[l].GetByte(at + 5));

    private static int DoorAt(int k) => 0x1F54 + 14 * k;

    // the sides as the door records number them: 0 north, 1 east, 2 south, 3 west
    private static (int X, int Y) Next(int x, int y, int side) => side switch { 0 => (x, y - 1), 1 => (x + 1, y), 2 => (x, y + 1), _ => (x - 1, y) };

    // one name for the edge between two cells, whichever of the two is asked
    private static (int X, int Y, bool Across) Edge(int x, int y, int side) =>
        side switch { 0 => (x, y, true), 2 => (x, y + 1, true), 3 => (x, y, false), _ => (x + 1, y, false) };

    /// <summary>The wall between a cell and its neighbour, as either of the two holds it (0 none).</summary>
    private static int Wall(BattlefieldLevel level, int x, int y, int side)
    {
        var (nx, ny) = Next(x, y, side);
        BattlefieldCell a = level[x, y], b = level[nx, ny];
        var (mine, theirs) = side switch
        {
            0 => (a.NorthWall, b.SouthWall),
            1 => (a.EastWall, b.WestWall),
            2 => (a.SouthWall, b.NorthWall),
            _ => (a.WestWall, b.EastWall),
        };
        return mine is >= 1 and <= 11 ? mine : theirs is >= 1 and <= 11 ? theirs : 0;
    }

    /// <summary>Which hidden rooms each cell of a level belongs to (its wall lists: a column and a row a word, −1 at the end).</summary>
    private static Dictionary<(int X, int Y), List<int>> HiddenCells(BattlefieldLevel level)
    {
        var cells = new Dictionary<(int, int), List<int>>();
        for (var n = 0; n < level.GetByte(ListCountAt); n++)
        {
            var at = (ushort)level.GetWord(ListsAt + 2 * n) + ListBase;
            for (; at + 1 < BattlefieldLevel.ImageSize && (ushort)level.GetWord(at) != 0xFFFF; at += 2)
            {
                var cell = (level.GetByte(at + 1), level.GetByte(at));
                if (!cells.TryGetValue(cell, out var groups))
                {
                    cells[cell] = groups = [];
                }
                groups.Add(n);
            }
        }
        return cells;
    }
}
