using Darklands.Content.Maps;
using Darklands.Core.World;
using Darklands.Simulation.Overland;

namespace Darklands.Workshop.Maps;

/// <summary>What a brush of the page of maps does with the pointer.</summary>
internal enum PaintTool
{
    /// <summary>Paints under the pointer as it goes.</summary>
    Brush,

    /// <summary>Paints a straight line from a square to another.</summary>
    Line,

    /// <summary>Paints the whole stretch of one sort of land at once.</summary>
    Fill,
}

/// <summary>The brush in hand and how it is held; it stays from map to map while the page is open.</summary>
// Not in the original: the Workshop's page of maps.
internal sealed class BrushInHand
{
    /// <summary>The widest a brush can be, in squares.</summary>
    public const int MostSize = 7;

    /// <summary>The land it paints.</summary>
    public LandBrush Brush { get; set; } = LandBrush.All[0];

    /// <summary>What it does with the pointer.</summary>
    public PaintTool Tool { get; set; }

    /// <summary>How many squares it is wide; ways and single squares are always one.</summary>
    public int Size { get; set; } = 3;

    /// <summary>Its edge is uneven, as a coast or the edge of a wood is.</summary>
    public bool Natural { get; set; } = true;

    /// <summary>It goes round roads, rivers small and great, fords and bridges instead of over them.</summary>
    public bool SparesWays { get; set; }

    /// <summary>The town ground's brush takes the ground away instead of putting it down.</summary>
    public bool TakesAway { get; set; }

    /// <summary>The letters the author has chosen for a sort that has several, by the brush's key.</summary>
    public Dictionary<string, char> Always { get; } = [];

    /// <summary>The letter always painted for a sort, or null: the brush goes on with what is there.</summary>
    public char? AlwaysOf(LandBrush brush) => Always.TryGetValue(brush.Key, out var letter) ? letter : null;

    /// <summary>How wide it paints now.</summary>
    public int Wide => Brush.HasSize ? Size : 1;
}

/// <summary>
/// Painting on a map: the letters of the land changed by one stroke of a brush, one line or one fill, until the button is let go; then they
/// are one step of the undo (<see cref="Done"/>). The land's own rows are not touched before that. What must stay is gone round
/// (<see cref="LandKeep.Against"/>); <see cref="Kept"/> tells of it at once.
/// </summary>
// Not in the original: the Workshop's page of maps.
internal sealed class LandStroke
{
    private readonly OwnMap _map;
    private readonly LandText _land;
    private readonly LandKeep _keep;
    private readonly LandBrush _brush;
    private readonly BrushInHand _hand;
    private readonly int _columns, _rows;

    // the rows with a changed letter, whole and with their line ends; the letters that will be written there
    private readonly Dictionary<int, char[]> _letters = [];

    // what is gone round, by its square; the towns and places on which something was painted; the rows that could not take more, and what
    // would have been painted there
    private readonly Dictionary<(int Column, int Row), string> _kept = [];
    private readonly HashSet<string> _over = [];
    private readonly HashSet<int> _full = [];
    private readonly HashSet<(int Column, int Row)> _leftOut = [];

    // the letter painted, chosen where the stroke begins; the town ground it puts down here is ground for the next square
    private char _letter;
    private (int Column, int Row)? _at;

    // a ford off the river, town ground beside no town, and town ground too far from one to lead into it
    private bool _wrongPlace, _tooFar;

    /// <summary>A stroke not taken over because its map is another now, in words.</summary>
    public const string Elsewhere =
        "The land's file was changed in another program meanwhile, so this was not painted. Look at the map again, and paint it once more.";

    /// <summary>A stroke on <paramref name="map"/>, whose land can be read, with the brush as it is held now.</summary>
    public LandStroke(OwnMap map, LandKeep keep, BrushInHand hand)
    {
        (_map, _land, _keep, _hand, _brush) = (map, map.Draft.Land!, keep, hand, hand.Brush);
        (_columns, _rows) = (map.Land!.Columns, map.Land.Rows);
        _letter = _brush.Letters[0];
    }

    /// <summary>The squares it went round, each with what stays there, in words.</summary>
    public IReadOnlyDictionary<(int Column, int Row), string> Kept => _kept;

    /// <summary>The squares it did not paint because their row has no room for more changes of land.</summary>
    public IReadOnlyCollection<(int Column, int Row)> LeftOut => _leftOut;

    /// <summary>The square it has come to, or null: it has not begun.</summary>
    public (int Column, int Row)? At => _at;

    /// <summary>The letter of a square with what was painted.</summary>
    public char this[int column, int row] => _letters.TryGetValue(row, out var letters) ? letters[column] : _land[column, row];

    /// <summary>The code of a square that was painted, or null: the land there is as it was.</summary>
    public int? Painted(int column, int row) => _letters.TryGetValue(row, out var letters) && letters[column] is var letter && letter != _land[column, row]
        ? MapTerrain.CodeOf(letter) : null;

    /// <summary>How many more changes of land a row can take with what was painted, or null: nothing was painted in it.</summary>
    public int? RoomIn(int row) => _letters.TryGetValue(row, out var letters) ? LandRoom.LeftOf(letters.AsSpan(0, _columns)) : null;

    /// <summary>Every painted square.</summary>
    public IReadOnlyList<(int Column, int Row)> Squares => [.. _letters.SelectMany(row =>
        Enumerable.Range(0, _columns).Where(column => row.Value[column] != _land[column, row.Key]).Select(column => (column, row.Key)))];

    private bool Has((int Column, int Row) at) => at is { Column: >= 0, Row: >= 0 } && at.Column < _columns && at.Row < _rows;

    // ---- where the brush goes ----

    /// <summary>
    /// The brush put down on a square, or drawn on to it: every square between is painted too. Returns the squares whose land is another now.
    /// </summary>
    public IReadOnlyCollection<(int Column, int Row)> To((int Column, int Row) at)
    {
        if (_at == at)
        {
            return [];
        }
        if (_at is null)
        {
            Begin(at);
        }
        IEnumerable<(int, int)> way = _at is { } from ? Way(from, at, _brush, Has, s => this[s.Column, s.Row]).Skip(1) : [at];
        _at = at;
        var under = Along(way, _brush, _hand);
        return _brush.Kind == BrushKind.Ground && !_hand.TakesAway ? PutGround(under) : Put(under);
    }

    /// <summary>
    /// The squares a line from a square to another would paint on <paramref name="map"/>, or the brush on one square; some may lie off the
    /// map.
    /// </summary>
    public static HashSet<(int Column, int Row)> Shape((int Column, int Row)? from, (int Column, int Row) to, BrushInHand hand, OwnMap map) =>
        Along(from is { } start ? Way(start, to, hand.Brush, s => map.Land!.Has(s.Column, s.Row), s => map.Draft.Land![s.Column, s.Row]) : [to], hand.Brush, hand);

    // so many bridges a way makes before it looks for one with fewer: one that crosses a river aslant needs two
    private const int FewBridges = 2;

    // the way of the brush from a square to another. Every square a road and a small river share is a bridge, so a road along a river would
    // be a row of bridges: it goes beside the river instead, and a river beside the road
    private static IReadOnlyList<(int Column, int Row)> Way((int Column, int Row) from, (int Column, int Row) to, LandBrush brush, Func<(int Column, int Row), bool> has,
        Func<(int Column, int Row), char> land)
    {
        var way = LandShapes.Way(from, to);
        if (brush.Kind != BrushKind.Way)
        {
            return way;
        }
        var other = brush.Letters[0] == LandBrush.Road ? LandBrush.SmallRiver : LandBrush.Road;
        bool Shared((int Column, int Row) at) => has(at) && land(at) == other;
        return way.Count(Shared) <= FewBridges ? way : LandShapes.Beside(way, has, Shared);
    }

    // the squares under the brush on its way
    private static HashSet<(int Column, int Row)> Along(IEnumerable<(int Column, int Row)> way, LandBrush brush, BrushInHand hand) => !brush.HasSize || hand.Size == 1 ? [.. way]
        : [.. way.SelectMany(at => LandShapes.Round(at, hand.Size, hand.Natural && brush.Kind == BrushKind.Land))];

    // a sort with several letters goes on with the one it begins on or beside; only the same letters join on the map
    private void Begin((int Column, int Row) at)
    {
        if (_hand.AlwaysOf(_brush) is { } always)
        {
            _letter = always;
            return;
        }
        if (_brush.Letters.Length > 1)
        {
            var here = LandShapes.Round(at, _hand.Wide + 2, natural: false).Where(Has).Where(s => _brush.Letters.Contains(this[s.Column, s.Row], StringComparison.Ordinal));
            _letter = here.OrderBy(s => Math.Abs(LandShapes.Half(s) - LandShapes.Half(at)) * 2 + Math.Abs(s.Row - at.Row))
                .Select(s => (char?)this[s.Column, s.Row]).FirstOrDefault() ?? _brush.Letters[0];
        }
    }

    /// <summary>
    /// Fills the stretch of one sort of land a square lies in. Returns why it cannot be, in words, or null: then <see cref="Squares"/> are
    /// filled.
    /// </summary>
    public string? Fill((int Column, int Row) at)
    {
        if (!_brush.CanFill)
        {
            return $"{_brush.Words} is not for filling. Choose a land or a water.";
        }
        if (LandBrush.Of(this[at.Column, at.Row]) is not { Kind: BrushKind.Land } sort)
        {
            return "Only a stretch of land or water can be filled, no road, small river or town ground.";
        }
        if (sort == _brush && _hand.AlwaysOf(_brush) is null)
        {
            return $"That is {_brush.Words.ToLowerInvariant()} already.";
        }
        _at = at;
        // from square to square over the corners, as the land goes on on the map; the letter of the same sort it comes to is gone on with
        var found = new bool[_columns * _rows];
        var open = new Stack<(int Column, int Row)>([at]);
        found[at.Row * _columns + at.Column] = true;
        char? beside = _hand.AlwaysOf(_brush);
        while (open.TryPop(out var square))
        {
            foreach (var next in LandShapes.Corners(square))
            {
                if (!Has(next) || found[next.Row * _columns + next.Column])
                {
                    continue;
                }
                var letter = _land[next.Column, next.Row];
                if (sort.Letters.Contains(letter, StringComparison.Ordinal))
                {
                    found[next.Row * _columns + next.Column] = true;
                    open.Push(next);
                }
                else if (beside is null && _brush.Letters.Contains(letter, StringComparison.Ordinal))
                {
                    beside = letter;
                }
            }
        }
        _letter = beside ?? _brush.Letters[0];
        for (var row = 0; row < _rows; row++)
        {
            for (var column = 0; column < _columns; column++)
            {
                if (found[row * _columns + column])
                {
                    PutOne((column, row));
                }
            }
            if (IsFull(row))
            {
                _letters.Clear();
                return $"Row {row} of the land would change from one land to another too often for the game's map. Fill a smaller stretch, or paint it.";
            }
        }
        return null;
    }

    // ---- what a square becomes ----

    // paints squares; the game's map has room for so many changes of land in a row, and a row that has no more stays as it is
    private List<(int Column, int Row)> Put(IEnumerable<(int Column, int Row)> squares)
    {
        var changed = new List<(int Column, int Row)>();
        foreach (var row in squares.Where(Has).GroupBy(s => s.Row))
        {
            var before = _letters.TryGetValue(row.Key, out var letters) ? (char[])letters.Clone() : null;
            var here = row.Where(PutOne).ToList();
            if (here.Count > 0 && IsFull(row.Key))
            {
                _full.Add(row.Key);
                _leftOut.UnionWith(here);
                if (before is null)
                {
                    _letters.Remove(row.Key);
                }
                else
                {
                    _letters[row.Key] = before;
                }
                continue;
            }
            changed.AddRange(here);
        }
        return changed;
    }

    // puts down town ground: what touches a town or its ground, then what touches that, and so on, so that it does not matter where in a wide
    // brush the town is. (Row by row it did: ground above a town was left out, ground below was not)
    private List<(int Column, int Row)> PutGround(HashSet<(int Column, int Row)> squares)
    {
        var (left, changed) = (squares.Where(Has).ToList(), new List<(int Column, int Row)>());
        _wrongPlace = false;
        while (left.Where(JoinsTown).ToList() is { Count: > 0 } joined)
        {
            left.RemoveAll(joined.Contains);
            foreach (var at in joined)
            {
                changed.AddRange(Put([at]));
            }
        }
        _wrongPlace = left.Any(at => GroundCan(at));
        return changed;
    }

    private bool IsFull(int row) => _letters.TryGetValue(row, out var letters) && MapTerrain.RowBytes(letters.AsSpan(0, _columns)) > MapTerrain.MostRowBytes;

    private bool PutOne((int Column, int Row) at)
    {
        var here = this[at.Column, at.Row];
        if (LetterFor(at, here) is not { } letter || letter == here)
        {
            return false;
        }
        if (_keep.Standing(at) is { } standing)
        {
            _over.Add(standing);
        }
        if (!_letters.TryGetValue(at.Row, out var letters))
        {
            _letters[at.Row] = letters = _land.Row(at.Row).ToCharArray();
        }
        letters[at.Column] = letter;
        return true;
    }

    // the letter a square gets, or null: it stays
    private char? LetterFor((int Column, int Row) at, char here)
    {
        if (_brush.Kind == BrushKind.Ground)
        {
            return GroundFor(at, here);
        }
        var letter = Wanted(_hand, _letter, here);
        _wrongPlace |= letter is null && _brush.Kind == BrushKind.Square;
        if (letter is not { } wanted || wanted == here)
        {
            return null;
        }
        if (_keep.Against(at, wanted, here) is { } kept)
        {
            _kept[at] = kept;
            return null;
        }
        return wanted;
    }

    // what the brush makes of a square that has a letter, or null: nothing. Town ground is another matter (GroundFor)
    private static char? Wanted(BrushInHand hand, char letter, char here) => hand.Brush.Kind switch
    {
        // a road over water is a bridge, and one the sea stops; a river under a road too, and it flows into other water
        BrushKind.Way when letter == LandBrush.Road => here switch
        {
            LandBrush.Sea => (char?)null,
            LandBrush.GreatRiver or LandBrush.SmallRiver or LandBrush.Ford or LandBrush.Bridge => LandBrush.Bridge,
            _ => LandBrush.Road,
        },
        BrushKind.Way => here switch
        {
            LandBrush.Sea or LandBrush.GreatRiver or LandBrush.Ford or LandBrush.Bridge => null,
            LandBrush.Road => LandBrush.Bridge,
            _ => letter,
        },
        BrushKind.Square => here is LandBrush.GreatRiver or LandBrush.SmallRiver or LandBrush.Ford or LandBrush.Bridge ? letter : null,
        _ when hand.SparesWays && here is LandBrush.Road or LandBrush.GreatRiver or LandBrush.SmallRiver or LandBrush.Ford or LandBrush.Bridge => null,
        // two sorts of woods side by side are the author's own choice: only a sort chosen with "always" goes over them
        _ => hand.Brush.Letters.Contains(here, StringComparison.Ordinal) && hand.AlwaysOf(hand.Brush) is null ? null : letter,
    };

    /// <summary>What the brush in hand would go round on a square that has the letter <paramref name="here"/>, in words, or null.</summary>
    public static string? WouldKeep(LandKeep keep, BrushInHand hand, (int Column, int Row) at, char here) => hand switch
    {
        { Brush.Kind: BrushKind.Ground, TakesAway: true } => keep.IsTown(at) ? keep.Standing(at) : null,
        { Brush.Kind: BrushKind.Ground } => keep.Against(at, LandBrush.Ground, here),
        _ => Wanted(hand, hand.Brush.Letters[0], here) is { } wanted && wanted != here ? keep.Against(at, wanted, here) : null,
    };

    // a town's ground put down beside a town or its ground, or taken away
    private char? GroundFor((int Column, int Row) at, char here)
    {
        if (_hand.TakesAway)
        {
            if (here != LandBrush.Ground)
            {
                return null;
            }
            if (_keep.Standing(at) is { } town)
            {
                _kept[at] = town;
                return null;
            }
            return _map.Draft.Covered.TryGetValue(at, out var covered) ? covered : LandAround(at);
        }
        if (!GroundCan(at))
        {
            return null;
        }
        if (_keep.Against(at, LandBrush.Ground, here) is { } kept)
        {
            _kept[at] = kept;
            return null;
        }
        // (from ground far from its town a step leads nowhere: the check calls it idle)
        if (!_map.Spots.Any(s => s is { IsTown: true, At: { } town } && MapSquares.GroundLeads(town, at.Column, at.Row)))
        {
            _tooFar = true;
            return null;
        }
        return LandBrush.Ground;
    }

    // whether a square could be town ground, but for what is beside it
    private bool GroundCan((int Column, int Row) at) => this[at.Column, at.Row] is var here && here != LandBrush.Ground && !LandBrush.IsDeep(here);

    private bool JoinsTown((int Column, int Row) at) => _keep.IsTown(at) || Touching(at).Any(s => _keep.IsTown(s) || this[s.Column, s.Row] == LandBrush.Ground);

    // the squares that touch one: the four at its corners and the two beside it
    private IEnumerable<(int Column, int Row)> Touching((int Column, int Row) at) =>
        LandShapes.Corners(at).Append((at.Column - 1, at.Row)).Append((at.Column + 1, at.Row)).Where(Has);

    // the land most squares round one have, where nobody knows what the ground was laid over
    private char LandAround((int Column, int Row) at) => Touching(at).Select(s => this[s.Column, s.Row]).Where(l => LandBrush.Of(l) is { Kind: BrushKind.Land } && !LandBrush.IsDeep(l))
        .GroupBy(l => l).OrderByDescending(g => g.Count()).Select(g => (char?)g.Key).FirstOrDefault() ?? '_';

    // ---- the end ----

    /// <summary>
    /// The stroke as an edit of the map (<see cref="RecordsPage.RecordsProject.EditMap"/>), with what there is to say of it: what it went
    /// round, what is cut off by it, a harbour that lies dry.
    /// </summary>
    public MapEdit Done(OwnMap map)
    {
        if (!ReferenceEquals(map.Draft.Land, _land))
        {
            return MapEdit.No(Elsewhere);
        }
        var squares = Squares;
        var said = new List<string>();
        if (squares.Count > 0)
        {
            said.Add(_hand is { TakesAway: true, Brush.Kind: BrushKind.Ground } ? $"Took away {Counted.Of(squares.Count, "square")} of town ground."
                : $"Painted {Counted.Of(squares.Count, "square")}: {_brush.Words.ToLowerInvariant()}{Bridges(squares)}.");
        }
        else if (_wrongPlace && !_tooFar)
        {
            said.Add(_brush.Kind == BrushKind.Ground ? "Town ground must touch a town's square, or ground that belongs to it."
                : $"A {_brush.Words.ToLowerInvariant()} goes on a river: paint it over one. The sea has none.");
        }
        if (_tooFar)
        {
            said.Add("Town ground leads into its town from no more than four squares and four rows away: what lies further off was left as it is.");
        }
        if (_kept.Count > 0)
        {
            said.Add($"The brush went round {Some([.. _kept.Values.Distinct()])}.");
        }
        if (_over.Count > 0)
        {
            said.Add($"{Some([.. _over])} {(_over.Count == 1 ? "stands" : "stand")} there as before.");
        }
        if (_full.Count > 0)
        {
            said.Add($"{(_full.Count == 1 ? $"Row {_full.First()} was" : $"{Counted.Of(_full.Count, "row")} were")} left as before, "
                + "marked red: no more changes of land fit there.");
        }
        var words = string.Join(' ', said);
        if (squares.Count == 0)
        {
            return new MapEdit(map.Draft, null, "", words);
        }
        var covered = map.Draft.Covered;
        if (_brush.Kind == BrushKind.Ground)
        {
            covered = _hand.TakesAway ? covered.RemoveRange(squares) : covered.SetItems(squares.Select(s => KeyValuePair.Create(s, _land[s.Column, s.Row])));
        }
        return new MapEdit(map.Draft.WithLand(_land.WithRows(_letters), covered), null, $"Painted {_brush.Words.ToLowerInvariant()}", words);
    }

    // the bridges a road or a river made where the two meet, in words that go on after its name
    private string Bridges(IReadOnlyList<(int Column, int Row)> squares)
    {
        var made = _brush.Kind == BrushKind.Way ? squares.Where(s => this[s.Column, s.Row] == LandBrush.Bridge).ToList() : [];
        if (made.Count == 0)
        {
            return "";
        }
        var fords = made.Count(s => _land[s.Column, s.Row] == LandBrush.Ford);
        return $", with {Counted.Of(made.Count, "bridge")}{(fords == 0 ? "" : $" ({(fords == 1 ? "one was a ford" : $"{fords} were fords")})")}";
    }

    /// <summary>Whether land was painted over water nobody can cross: a harbour may lie dry now.</summary>
    public bool Dries() => Squares.Any(s => LandBrush.IsDeep(_land[s.Column, s.Row]) && !LandBrush.IsDeep(this[s.Column, s.Row]));

    /// <summary>Names in a sentence: the first ones, and how many more there are.</summary>
    internal static string Some(IReadOnlyList<string> names) => names.Count <= 3 ? MapWords.List(names) : $"{names[0]}, {names[1]} and {names.Count - 2} more";
}
