using System.Globalization;
using Avalonia;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Darklands.Core.World;
using Darklands.Simulation.Overland;
using Darklands.Workshop.MapPicker;

namespace Darklands.Workshop.Maps;

/// <summary>
/// What of a map can be held: a town or place that stands on it, a town's gate, ships from a town to another, or something new.
/// </summary>
internal enum MapHoldKind
{
    Spot, Gate, Ships, New,
}

/// <summary>What is held over the map.</summary>
/// <param name="What">What of it.</param>
/// <param name="Kind">The kind of the town or place, for its mark.</param>
/// <param name="Number">Its number, or null for something new.</param>
internal sealed record MapHold(MapHoldKind What, string Kind, int? Number);

/// <summary>
/// A map of the mod's own on the page of maps: the picker's map (<see cref="WorldMapView"/>), and close up the game's own tiles; a mark with
/// a letter for each town and place, red or yellow edged where the check has something to say. A click on a mark chooses it, the right button
/// asks for the menu of the square. With the keyboard: the arrows move the square looked at, with Shift the map; Enter chooses what stands
/// there; Tab and Shift+Tab go to the next town or place and the one before; Esc lets go.
/// <para>
/// Only what is chosen can be taken hold of (<see cref="Held"/>), or every drag to move the map would begin on some mark: the chosen town or
/// place, its gate, and the anchor beside it from which a line to another town makes ships. Something new is held before it stands anywhere.
/// What is held follows the pointer or the arrows, green or red as the page says, and is put down with a click, by letting go, or with Enter.
/// </para>
/// </summary>
// Not in the original: the Workshop's page of maps.
internal sealed partial class MapView : WorldMapView
{
    /// <summary>The zoom from which the land is drawn in the game's tiles (1: the game's own size).</summary>
    public const double TilesFrom = 0.75;

    // the zooms from which towns' and places' names are written, and how near a click must come to a mark
    private const double TownNamesFrom = 0.3, PlaceNamesFrom = 0.95, Reach = 11;

    private OwnMap _map;
    private readonly MapTiles? _tiles;
    private readonly Dictionary<(string Name, bool Strong), FormattedText> _names = [];
    private int? _chosen;

    /// <summary>The view of <paramref name="map"/>, whose land could be read, with the tiles of the player's game.</summary>
    public MapView(OwnMap map, Content.GameFiles files) : base(map.Land!.Columns, map.Land.Rows, map.Ground!.TerrainAt, map.Places)
    {
        _map = map;
        _tiles = MapTiles.Of(map.Ground!, files);
        _tiles?.UseTiles(map.Id, map.Tiles);
        UseLand(TerrainNow);
    }

    /// <summary>The land in the game's tiles, or null: the player's files cannot be read (the tests).</summary>
    public MapTiles? Tiles => _tiles;

    /// <summary>The number of the town or place chosen, or null.</summary>
    public int? ChosenSpot
    {
        get => _chosen;
        set
        {
            _chosen = value;
            InvalidateVisual();
        }
    }

    /// <summary>The kinds whose marks are not shown, by their group's key; what is chosen shows all the same.</summary>
    public HashSet<string> Hidden { get; } = new(StringComparer.Ordinal);

    /// <summary>The towns and places the check has something to say about, and whether it keeps the mod from being played.</summary>
    public IReadOnlyDictionary<int, bool> Troubled { get; set; } = new Dictionary<int, bool>();

    /// <summary>Another town or place is chosen with the mouse or the keys (null: none any more).</summary>
    public event Action<int?>? SpotChosen;

    /// <summary>Enter was pressed on the town or place that is chosen already: the keyboard goes on to its panel.</summary>
    public event Action? PanelAsked;

    /// <summary>The right button was pressed on a square: its menu.</summary>
    public event Action<(int Column, int Row)>? MenuAsked;

    // ---- a change of the map ----

    /// <summary>
    /// Shows the same map after a change: only the squares whose land or icon is another are drawn anew. False: its size is another, and it
    /// needs another view.
    /// </summary>
    public bool Show(OwnMap map)
    {
        if (map.Land is not { } land || land.Columns != _map.Land!.Columns || land.Rows != _map.Land.Rows || _map.Draft.Land!.DifferentFrom(map.Draft.Land!) is not { } letters)
        {
            return false;
        }
        static HashSet<(int Column, int Row, int Icon)> Icons(OwnMap of) => [.. of.Places.Where(p => of.Land!.Has(p.X, p.Y)).Select(p => (p.X, p.Y, p.Icon))];
        var changed = Icons(_map);
        changed.SymmetricExceptWith(Icons(map));
        // what was just painted is on the view already: only what became of it otherwise is drawn again
        var seen = _stroke is not { } stroke ? null : letters.Union(stroke.Squares).Select(s => (Square: s, Code: TerrainNow(s.Column, s.Row))).ToList();
        ForgetStroke();
        _map = map;
        _tiles?.Use(map.Ground!);
        _tiles?.UseTiles(map.Id, map.Tiles);
        LandChanged(seen is null ? letters : [.. seen.Where(s => TerrainNow(s.Square.Column, s.Square.Row) != s.Code).Select(s => s.Square)]);
        LandChanged([.. changed.Select(c => (c.Column, c.Row)).Distinct()]);
        InvalidateVisual();
        return true;
    }

    // ---- holding something ----

    private MapHold? _held;
    private Point? _pointer;

    // what was pressed with the mouse and may be dragged, and where; whether it was taken so
    private (MapHold What, Point From)? _grab;

    /// <summary>What is held over the map and not put down yet, or null.</summary>
    public MapHold? Held
    {
        get => _held;
        set
        {
            if (_held != value)
            {
                _held = value;
                if (value is null)
                {
                    // let go with the button still down (Esc, Enter): the drag is over, and the next step of the pointer takes nothing up
                    // again
                    _grab = null;
                }
                LookedOver();
                HeldChanged?.Invoke();
            }
        }
    }

    /// <summary>
    /// Lets go of what is held, or was only pressed: it is known by its number, and the map is another now (an Undo, a file read again).
    /// </summary>
    public void LetGo()
    {
        _grab = null;
        Held = null;
    }

    /// <summary>Looks at a square, as the pointer and the arrows do.</summary>
    public void LookAt((int Column, int Row) square)
    {
        if (OnMap(square))
        {
            Look(square);
        }
    }

    /// <summary>Why what is held cannot be put on a square, in words, or null: it can. Asked at every square it comes over.</summary>
    public Func<MapHold, (int Column, int Row), string?> WhyNot { get; set; } = (_, _) => null;

    /// <summary>Puts what is held on a square; false: it cannot be there.</summary>
    public Func<MapHold, (int Column, int Row), bool> PutDown { get; set; } = (_, _) => false;

    /// <summary>Something is held, or nothing any more.</summary>
    public event Action? HeldChanged;

    /// <summary>Delete was pressed with a town or place chosen.</summary>
    public event Action? TakeOutAsked;

    /// <summary>The harbours of the game's own lands that ships sail to from the map's towns.</summary>
    public IReadOnlyList<(int Town, string Harbour)> ShipsHome { get; set; } = [];

    /// <summary>The page may change the map: its marks can be taken hold of.</summary>
    public bool CanChange { get; set; }

    private string? _whyNot;

    // the square under what is held is another, or what is held
    private void LookedOver()
    {
        _whyNot = _held is { } held && Looked is { } looked ? WhyNot(held, looked) : null;
        Cursor = new Cursor(_held is not null ? StandardCursorType.SizeAll : StandardCursorType.Cross);
        InvalidateVisual();
    }

    /// <summary>Why what is held cannot be put on the square looked at, or null.</summary>
    public string? CannotStand => _held is null ? null : _whyNot;

    // what can be taken hold of at a point: the gate of the town chosen, its anchor, or the town or place itself
    private MapHold? HoldAt(Point at)
    {
        if (!CanChange || _chosen is not { } number || _map.Spot(number) is not { } spot)
        {
            return null;
        }
        // (the gate is close to the mark: the nearer of the two. Its sign stands apart)
        if (spot.Exit is { } exit && OnMap(exit) && GateSeen && Math.Min(Far(PointOf(exit.Column, exit.Row) - at), Far(GateSignOf(spot, exit) - at)) is var far && far <= Reach
            && (spot.At is not var (column, row) || far < Far(PointOf(column, row) - at)))
        {
            return new MapHold(MapHoldKind.Gate, spot.Kind, number);
        }
        if (AnchorOf(spot) is { } anchor && Far(anchor - at) <= Reach)
        {
            return new MapHold(MapHoldKind.Ships, spot.Kind, number);
        }
        return SpotAt(at)?.Number == number ? new MapHold(MapHoldKind.Spot, spot.Kind, number) : null;
    }

    // the gate's square is apart from the town's mark only close up
    private bool GateSeen => Zoom >= TilesFrom;

    /// <summary>Where the sign of the chosen town's gate stands on the view, or null: none is shown.</summary>
    public Point? GateSign => GateSeen && _chosen is { } number && _map.Spot(number) is { Exit: { } exit } town && OnMap(exit) ? GateSignOf(town, exit) : null;

    // where the sign of the chosen town's gate stands: under its square, and clear of the town's mark and the ring around it
    private Point GateSignOf(OwnSpot town, (int Column, int Row) exit)
    {
        const double Below = 15, Apart = 31;
        var gate = PointOf(exit.Column, exit.Row) + new Vector(0, Below);
        return town.At is var (column, row) && PointOf(column, row) is var at && Math.Abs(gate.X - at.X) < Apart && gate.Y - at.Y is > -Apart and < Apart
            ? new Point(gate.X, at.Y + Apart) : gate;
    }

    // where the chosen town's anchor is: at the left below its mark
    private Point? AnchorOf(OwnSpot spot) => CanChange && spot is { IsTown: true, Id: not null, At: var (column, row) } && spot.Number == _chosen && OnMap((column, row))
        ? PointOf(column, row) + new Vector(-24, 14) : null;

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        if (PaintPressed(e))
        {
            return;
        }
        var at = e.GetPosition(this);
        if (_hand is null && _held is null && e.GetCurrentPoint(this).Properties.IsLeftButtonPressed && HoldAt(at) is { } hold)
        {
            Focus();
            _grab = (hold, at);
            e.Pointer.Capture(this);
            e.Handled = true;
            return;
        }
        base.OnPointerPressed(e);
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        var at = e.GetPosition(this);
        _pointer = at;
        if (PaintMoved(e))
        {
            return;
        }
        if (_grab is not var (what, from))
        {
            base.OnPointerMoved(e);
            if (_hand is not null)
            {
                return;
            }
            if (_held is null)
            {
                Cursor = new Cursor(HoldAt(at) is not null ? StandardCursorType.Hand : StandardCursorType.Cross);
            }
            else
            {
                InvalidateVisual();
            }
            return;
        }
        if (_held is null && Math.Abs(at.X - from.X) + Math.Abs(at.Y - from.Y) > 4)
        {
            Held = what;
        }
        if (_held is not null)
        {
            Look(SquareAt(at));
            if (what.What == MapHoldKind.Ships)
            {
                // a line leads to a mark, not to a square: the pointer can leave the one without leaving the other
                LookedOver();
                HeldChanged?.Invoke();
            }
            InvalidateVisual();
        }
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        if (PaintReleased(e))
        {
            return;
        }
        if (_grab is null)
        {
            base.OnPointerReleased(e);
            return;
        }
        var at = e.GetPosition(this);
        _grab = null;
        e.Pointer.Capture(null);
        if (_held is { } held)
        {
            // let go where it cannot be: it stands where it stood, and the page says why
            Held = null;
            _ = PutDown(held, SquareAt(at));
        }
        else if (SquareAt(at) is var square && OnMap(square))
        {
            Look(square);
            Clicked(at, square, e.InitialPressMouseButton);
        }
    }

    /// <summary>The pointer was taken away in the middle of a drag (another window came in front): all stays where it stood.</summary>
    protected override void OnPointerCaptureLost(PointerCaptureLostEventArgs e)
    {
        base.OnPointerCaptureLost(e);
        if (_grab is not null)
        {
            _grab = null;
            Held = null;
        }
        if (_pressedAt is not null)
        {
            // what was painted so far is a stroke
            _pressedAt = null;
            EndStroke();
        }
    }

    /// <summary>Another square is looked at: what is held is over it now, or the brush.</summary>
    protected override void OnLooked()
    {
        if (_hand is not null)
        {
            BrushChanged();
            return;
        }
        LookedOver();
    }

    /// <summary>
    /// Takes hold of what is chosen, its gate, or a line for its ships, where it stands now; false: there is no such thing.
    /// </summary>
    public bool Take(MapHoldKind what)
    {
        if (!CanChange || _chosen is not { } number || _map.Spot(number) is not { } spot || !spot.IsTown && what != MapHoldKind.Spot)
        {
            return false;
        }
        if (((what == MapHoldKind.Gate ? spot.Exit : null) ?? spot.At) is { } stands && OnMap(stands))
        {
            Look(stands);
        }
        Held = new MapHold(what, spot.Kind, number);
        return true;
    }

    // what is held put on a square; held on when it cannot be there
    private void Put(MapHold held, (int Column, int Row) square)
    {
        if (PutDown(held, square))
        {
            Held = null;
        }
    }

    /// <summary>The number of the town whose mark is on a square or at the pointer over it, or null.</summary>
    public int? TownAt((int Column, int Row) square) => _map.Spots.Where(s => s.IsTown && s.At is not null)
        .Select(s => (s.Number, Distance: Far(PointOf(s.At!.Value.Column, s.At.Value.Row) - (_grab is not null && _pointer is { } at ? at : PointOf(square.Column, square.Row)))))
        .Where(s => s.Distance <= Reach).OrderBy(s => s.Distance).Select(s => (int?)s.Number).FirstOrDefault();

    // ---- choosing ----

    /// <summary>The town or place whose mark is at a point of the view, or null.</summary>
    public OwnSpot? SpotAt(Point at) => Shown.Select(s => (Spot: s, Distance: Far(PointOf(s.At!.Value.Column, s.At.Value.Row) - at)))
        .Where(s => s.Distance <= Reach).OrderBy(s => s.Spot.Number == _chosen ? -1 : s.Distance).Select(s => s.Spot).FirstOrDefault();

    // the towns and places with a mark on the land
    private IEnumerable<OwnSpot> Shown =>
        _map.Spots.Where(s => s.At is var (column, row) && OnMap((column, row)) && (s.Number == _chosen || !Hidden.Contains(MapWords.GroupOf(s.Kind).Key)));

    private static double Far(Vector way) => Math.Sqrt(way.X * way.X + way.Y * way.Y);

    protected override void Clicked(Point at, (int Column, int Row) square, MouseButton button)
    {
        if (_hand is not null)
        {
            if (button == MouseButton.Right && _lineFrom is not null)
            {
                _lineFrom = null;
                BrushChanged();
            }
            else if (button == MouseButton.Right)
            {
                PickedUp?.Invoke(_map.Draft.Land![square.Column, square.Row]);
            }
            return;
        }
        if (_held is { } held)
        {
            if (button == MouseButton.Right)
            {
                Held = null;
            }
            else
            {
                Put(held, square);
            }
            return;
        }
        if (button == MouseButton.Right)
        {
            MenuAsked?.Invoke(SpotAt(at)?.At ?? square);
            return;
        }
        SpotChosen?.Invoke(SpotAt(at)?.Number);
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        var shift = e.KeyModifiers.HasFlag(KeyModifiers.Shift);
        const double Push = 80;
        if (_hand is not null)
        {
            if (PaintKey(e))
            {
                e.Handled = true;
                return;
            }
            // (nearer and further, the whole map)
            base.OnKeyDown(e);
            return;
        }
        if (_held is { } held)
        {
            // the arrows go on moving the square looked at, ten at a time with Shift
            switch (e.Key)
            {
                case Key.Enter or Key.Space when Looked is { } on:
                    Put(held, on);
                    break;
                case Key.Escape:
                    Held = null;
                    break;
                case Key.Tab when held.What == MapHoldKind.Ships && NextTown(held.Number!.Value, shift) is { } town:
                    Look(_map.Spot(town)!.At);
                    break;
                default:
                    base.OnKeyDown(e);
                    return;
            }
            e.Handled = true;
            return;
        }
        switch (e.Key)
        {
            case Key.M or Key.G or Key.S when e.KeyModifiers == KeyModifiers.None
                && Take(e.Key == Key.M ? MapHoldKind.Spot : e.Key == Key.G ? MapHoldKind.Gate : MapHoldKind.Ships):
                break;
            case Key.Delete when CanChange && _chosen is not null:
                TakeOutAsked?.Invoke();
                break;
            case Key.Left when shift:
                MoveBy(new Vector(Push, 0));
                break;
            case Key.Right when shift:
                MoveBy(new Vector(-Push, 0));
                break;
            case Key.Up when shift:
                MoveBy(new Vector(0, Push));
                break;
            case Key.Down when shift:
                MoveBy(new Vector(0, -Push));
                break;
            case Key.Tab when (e.KeyModifiers & ~KeyModifiers.Shift) == 0 && Next(shift) is { } next:
                SpotChosen?.Invoke(next);
                break;
            case Key.Enter or Key.Space when Looked is { } square && Under(square) is var under && under != _chosen:
                SpotChosen?.Invoke(under);
                break;
            case Key.Enter or Key.Space when _chosen is not null:
                PanelAsked?.Invoke();
                break;
            case Key.Home when _chosen is { } number && _map.Spot(number)?.At is var (column, row):
                Centre(column, row);
                break;
            case Key.Escape when _chosen is not null:
                SpotChosen?.Invoke(null);
                break;
            default:
                base.OnKeyDown(e);
                return;
        }
        e.Handled = true;
    }

    // the town or place whose mark is on a square, or null
    private int? Under((int Column, int Row) square) => (SpotAt(PointOf(square.Column, square.Row)) ?? Shown.FirstOrDefault(s => s.At == square))?.Number;

    // the town or place after the chosen one in the file's order, or before it; null past the last: Tab then leaves the map, as on any page
    private int? Next(bool back)
    {
        var shown = Shown.Select(s => s.Number).ToList();
        if (_chosen is not { } chosen)
        {
            return shown.Count == 0 ? null : back ? null : shown[0];
        }
        var at = shown.IndexOf(chosen) + (back ? -1 : 1);
        return at >= 0 && at < shown.Count ? shown[at] : null;
    }

    // the next town ships could sail to, from the one looked at
    private int? NextTown(int from, bool back)
    {
        var towns = _map.Spots.Where(s => s.IsTown && s.Number != from && s.At is { } at && OnMap(at)).Select(s => s.Number).ToList();
        if (towns.Count == 0)
        {
            return null;
        }
        var at = towns.IndexOf(_map.Spots.FirstOrDefault(s => s.IsTown && s.At == Looked)?.Number ?? -1);
        return towns[at < 0 ? back ? towns.Count - 1 : 0 : (at + (back ? towns.Count - 1 : 1)) % towns.Count];
    }

    // ---- drawing ----

    /// <inheritdoc/>
    public override void LandChanged(IReadOnlyCollection<(int Column, int Row)> squares)
    {
        _tiles?.Changed(squares);
        base.LandChanged(squares);
    }

    protected override void DrawLand(DrawingContext context, Rect view)
    {
        if (_tiles is null || Zoom < TilesFrom)
        {
            return;
        }
        // the squares' own area: the tiles of the first and last rows reach over it, and odd rows half a square further right
        var land = new Rect(Offset, new Size((_map.Land!.Columns + 0.5) * WorldMap.TileWidth * Zoom, _map.Land.Rows * WorldMap.RowHeight * Zoom)).Intersect(view);
        if (land.Width <= 0 || land.Height <= 0)
        {
            return;
        }
        using (context.PushRenderOptions(new RenderOptions { BitmapInterpolationMode = Zoom < 1 ? BitmapInterpolationMode.MediumQuality : BitmapInterpolationMode.None }))
        {
            _tiles.Draw(context, Offset, Zoom, land);
        }
        if (_tiles.Unfinished)
        {
            Avalonia.Threading.Dispatcher.UIThread.Post(InvalidateVisual, Avalonia.Threading.DispatcherPriority.Background);
        }
    }

    // the marks and names, the chosen one's first, then those with trouble, the towns and the places in the file's order; what would lie on
    //   another is made a small dot, or its name left out until it is pointed at
    protected override void DrawPlaces(DrawingContext context, Rect view)
    {
        DrawShips(context, view);
        var taken = new List<Rect>();
        var pointed = Looked is { } looked ? SpotAt(PointOf(looked.Column, looked.Row))?.Number : null;
        var marks = new List<(OwnSpot Spot, Point At, bool Letter)>();
        var names = new List<(FormattedText Name, Rect Where)>();
        bool Free(Rect where) => !taken.Any(t => t.Intersects(where));
        var room = view.Inflate(60);
        foreach (var spot in Shown.Where(s => room.Contains(PointOf(s.At!.Value.Column, s.At.Value.Row)))
            .OrderBy(s => s.Number == _chosen ? 0 : s.Number == pointed ? 1 : Troubled.ContainsKey(s.Number) ? 2 : s.IsTown ? 3 : 4))
        {
            var at = PointOf(spot.At!.Value.Column, spot.At.Value.Row);
            var first = spot.Number == _chosen || spot.Number == pointed;
            var whole = new Rect(at.X - 8, at.Y - 8, 16, 16);
            var letter = first || Free(whole);
            marks.Add((spot, at, letter));
            taken.Add(letter ? whole : new Rect(at.X - 3, at.Y - 3, 6, 6));
        }
        foreach (var (spot, at, letter) in marks)
        {
            var first = spot.Number == _chosen || spot.Number == pointed;
            if (!first && (!letter || Zoom < (spot.IsTown ? TownNamesFrom : PlaceNamesFrom)))
            {
                continue;
            }
            var name = NameOf(spot, strong: spot.IsTown || spot.Number == _chosen);
            // beside the mark, on its other side at the edge of the view
            var left = at.X + 12 + name.Width + 4 > view.Right && at.X - 16 - name.Width > view.Left ? at.X - 16 - name.Width : at.X + 11;
            var where = new Rect(left, at.Y - name.Height / 2, name.Width + 6, name.Height);
            if (first || Free(where))
            {
                names.Add((name, where));
                taken.Add(where);
            }
        }
        // the first on top; close up the chosen town's gate over its mark, to be seen and taken hold of
        var gate = _chosen is { } number && _map.Spot(number) is { Exit: { } exit } && OnMap(exit) ? exit : ((int Column, int Row)?)null;
        if (gate is { } below && !GateSeen)
        {
            DrawGate(context, below);
        }
        foreach (var (spot, at, letter) in Enumerable.Reverse(marks))
        {
            DrawMark(context, spot, at, letter);
        }
        if (gate is { } over && GateSeen)
        {
            DrawGate(context, over);
            DrawGateSign(context, PointOf(over.Column, over.Row), GateSignOf(_map.Spot(_chosen!.Value)!, over));
        }
        foreach (var (name, where) in Enumerable.Reverse(names))
        {
            context.FillRectangle(new SolidColorBrush(Colors.Black, 0.6), where, 3);
            context.DrawText(name, new Point(where.X + 3, where.Y));
        }
        if (_chosen is { } anchored && _map.Spot(anchored) is { } town && AnchorOf(town) is { } anchor)
        {
            DrawAnchor(context, anchor);
        }
        DrawHeld(context);
        DrawBrush(context, view);
    }

    // the ways of the ships: between two towns, with an arrow when they sail one way only, and from a town to the edge of the map when they
    // sail to the game's own lands. The chosen town's are strong
    private void DrawShips(DrawingContext context, Rect view)
    {
        var towns = _map.Spots.Where(s => s is { IsTown: true, Id: not null, At: { } at } && OnMap(at)).GroupBy(s => s.Id!).ToDictionary(g => g.Key, g => g.First());
        var drawn = new HashSet<(int, int)>();
        foreach (var from in towns.Values)
        {
            foreach (var to in MapEdits.DocksOf(from).Select(towns.GetValueOrDefault).OfType<OwnSpot>())
            {
                var back = MapEdits.DocksOf(to).Contains(from.Id!);
                if (back && !drawn.Add((Math.Min(from.Number, to.Number), Math.Max(from.Number, to.Number))))
                {
                    continue;
                }
                var strong = from.Number == _chosen || to.Number == _chosen;
                Way(PointOf(from.At!.Value.Column, from.At.Value.Row), PointOf(to.At!.Value.Column, to.At.Value.Row), strong, arrow: !back);
            }
        }
        foreach (var (number, harbour) in ShipsHome)
        {
            if (_map.Spot(number) is not { At: var (column, row) } || !OnMap((column, row)))
            {
                continue;
            }
            // to the nearer side of the map
            var at = PointOf(column, row);
            var west = column < _map.Land!.Columns / 2;
            var end = new Point(west ? PointOf(0, row).X : PointOf(_map.Land.Columns - 1, row).X, at.Y - 24);
            var strong = number == _chosen;
            Way(at, end, strong, arrow: false);
            if (strong)
            {
                var name = NameOf("to " + harbour, strong: false, size: 11);
                var where = new Rect(west ? end.X + 4 : end.X - name.Width - 10, end.Y - 18, name.Width + 6, name.Height);
                context.FillRectangle(new SolidColorBrush(Colors.Black, 0.6), where, 3);
                context.DrawText(name, new Point(where.X + 3, where.Y));
            }
        }

        void Way(Point from, Point to, bool strong, bool arrow)
        {
            if (!view.Intersects(new Rect(from, to).Inflate(2)))
            {
                return;
            }
            var brush = new SolidColorBrush(Colors.White, strong ? 1 : 0.55);
            context.DrawLine(new Pen(new SolidColorBrush(Colors.Black, strong ? 0.8 : 0.35), strong ? 4 : 2.5), from, to);
            context.DrawLine(new Pen(brush, strong ? 2 : 1.2, new DashStyle([4, 3], 0)), from, to);
            if (arrow && Far(to - from) is > 30 and var length)
            {
                // just before the mark it leads to
                var along = (to - from) / length;
                var tip = to - along * 14;
                var side = new Vector(-along.Y, along.X);
                var head = new StreamGeometry();
                using (var draw = head.Open())
                {
                    draw.BeginFigure(tip, isFilled: true);
                    draw.LineTo(tip - along * 11 + side * 6);
                    draw.LineTo(tip - along * 11 - side * 6);
                    draw.EndFigure(isClosed: true);
                }
                context.DrawGeometry(brush, new Pen(Brushes.Black, 1), head);
            }
        }
    }

    // the sign beside the chosen town from which ships are drawn to another
    private static void DrawAnchor(DrawingContext context, Point at)
    {
        context.DrawEllipse(WorkshopTheme.Brush(WorkshopTheme.Surface), new Pen(Brushes.White, 1.2), at, 9.5, 9.5);
        var pen = new Pen(Brushes.White, 1.5);
        context.DrawEllipse(null, pen, at + new Vector(0, -4.6), 1.5, 1.5);
        context.DrawLine(pen, at + new Vector(0, -3), at + new Vector(0, 5.5));
        context.DrawLine(pen, at + new Vector(-2.8, -1), at + new Vector(2.8, -1));
        var arms = new StreamGeometry();
        using (var draw = arms.Open())
        {
            draw.BeginFigure(at + new Vector(-5, 1.8), isFilled: false);
            draw.ArcTo(at + new Vector(5, 1.8), new Size(5, 4.2), 0, isLargeArc: false, SweepDirection.CounterClockwise);
            draw.EndFigure(isClosed: false);
        }
        context.DrawGeometry(null, pen, arms);
    }

    // the sign of the chosen town's gate: an arched gateway in the yellow of its square, with a line to it. Under the town's ring the square
    // alone is easily missed
    private static void DrawGateSign(DrawingContext context, Point gate, Point at)
    {
        var yellow = WorkshopTheme.Brush(WorkshopTheme.Accent);
        context.DrawLine(new Pen(Brushes.Black, 4), gate, at);
        context.DrawLine(new Pen(yellow, 2), gate, at);
        context.DrawEllipse(WorkshopTheme.Brush(WorkshopTheme.Surface), new Pen(Brushes.Black, 4), at, 9.5, 9.5);
        context.DrawEllipse(WorkshopTheme.Brush(WorkshopTheme.Surface), new Pen(yellow, 1.8), at, 9.5, 9.5);
        var arch = new StreamGeometry();
        using (var draw = arch.Open())
        {
            draw.BeginFigure(at + new Vector(-4, 5), isFilled: true);
            draw.LineTo(at + new Vector(-4, -1));
            draw.ArcTo(at + new Vector(4, -1), new Size(4, 4), 0, isLargeArc: false, SweepDirection.Clockwise);
            draw.LineTo(at + new Vector(4, 5));
            draw.EndFigure(isClosed: true);
        }
        context.DrawGeometry(yellow, null, arch);
        context.DrawLine(new Pen(WorkshopTheme.Brush(WorkshopTheme.Surface), 1.5), at + new Vector(0, 0), at + new Vector(0, 5));
    }

    // what is held, over the square it would stand on: with a green ring, or a red one and a cross
    private void DrawHeld(DrawingContext context)
    {
        if (_held is not { } held || Looked is not { } looked)
        {
            return;
        }
        var at = PointOf(looked.Column, looked.Row);
        var colour = _whyNot is null ? WorkshopTheme.Ok : WorkshopTheme.Bad;
        if (held.What == MapHoldKind.Ships && _map.Spot(held.Number!.Value)?.At is var (column, row))
        {
            var to = TownAt(looked) is { } town && _map.Spot(town)!.At is var (c, r) ? PointOf(c, r) : _grab is not null && _pointer is { } pointer ? pointer : at;
            context.DrawLine(new Pen(Brushes.Black, 5), PointOf(column, row), to);
            context.DrawLine(new Pen(WorkshopTheme.Brush(colour), 3, new DashStyle([4, 3], 0)), PointOf(column, row), to);
            return;
        }
        DrawSquare(context, looked.Column, looked.Row, colour, filled: true);
        if (held.What == MapHoldKind.Gate)
        {
            if (OnMap((looked.Column, looked.Row + 1)))
            {
                DrawSquare(context, looked.Column, looked.Row + 1, WorkshopTheme.Accent, filled: true);
            }
            DrawGateSign(context, at, at + new Vector(0, 26));
            return;
        }
        context.DrawEllipse(null, new Pen(Brushes.Black, 6), at, 13, 13);
        if (_whyNot is not null)
        {
            // no place for it: a white cross on red, whatever it is
            context.DrawEllipse(WorkshopTheme.Brush(colour), new Pen(Brushes.White, 1.5), at, 14, 14);
            var pen = new Pen(Brushes.White, 3.5);
            context.DrawLine(pen, at + new Vector(-6, -6), at + new Vector(6, 6));
            context.DrawLine(pen, at + new Vector(-6, 6), at + new Vector(6, -6));
            return;
        }
        context.DrawEllipse(WorkshopTheme.Brush(MapWords.GroupOf(held.Kind).Colour), new Pen(WorkshopTheme.Brush(colour), 4), at, 14, 14);
        var sign = NameOf(MapWords.LetterOf(held.Kind), strong: true, size: 14);
        context.DrawText(sign, new Point(at.X - sign.Width / 2, at.Y - sign.Height / 2));
    }

    // a round mark in the colour of its kind with the kind's letter; an edge in the colour of what the check says
    private void DrawMark(DrawingContext context, OwnSpot spot, Point at, bool letter)
    {
        var chosen = spot.Number == _chosen;
        var trouble = Troubled.TryGetValue(spot.Number, out var stops) ? stops ? WorkshopTheme.Bad : WorkshopTheme.Warn : (Color?)null;
        if (chosen)
        {
            // white on black, thick: none of the rings of the check is like it, nor any land
            context.DrawEllipse(null, new Pen(Brushes.Black, 7), at, 14, 14);
            context.DrawEllipse(null, new Pen(Brushes.White, 4), at, 14, 14);
        }
        if (trouble is { } colour)
        {
            context.DrawEllipse(null, new Pen(Brushes.Black, 4.5), at, letter ? 9 : 4, letter ? 9 : 4);
            context.DrawEllipse(null, new Pen(WorkshopTheme.Brush(colour), 2.5), at, letter ? 9.5 : 4.5, letter ? 9.5 : 4.5);
        }
        var fill = WorkshopTheme.Brush(MapWords.GroupOf(spot.Kind).Colour);
        if (!letter)
        {
            context.DrawEllipse(fill, new Pen(Brushes.White, 0.8), at, 2.6, 2.6);
            return;
        }
        context.DrawEllipse(fill, new Pen(Brushes.White, 1.2), at, 7.5, 7.5);
        var sign = NameOf(MapWords.LetterOf(spot.Kind), strong: true, size: 10.5);
        context.DrawText(sign, new Point(at.X - sign.Width / 2, at.Y - sign.Height / 2));
        if (trouble is { } edge)
        {
            // and a sign of its own, for those who do not tell the colours apart
            var corner = new Point(at.X + 8, at.Y - 8);
            context.DrawEllipse(WorkshopTheme.Brush(edge), new Pen(Brushes.Black, 1), corner, 5, 5);
            var bang = NameOf("!", strong: true, size: 9);
            context.DrawText(bang, new Point(corner.X - bang.Width / 2, corner.Y - bang.Height / 2));
        }
    }

    // the chosen town's gate, and the square a row below it where the party comes out
    private void DrawGate(DrawingContext context, (int Column, int Row) exit)
    {
        DrawSquare(context, exit.Column, exit.Row, WorkshopTheme.Accent, filled: false);
        if (OnMap((exit.Column, exit.Row + 1)))
        {
            DrawSquare(context, exit.Column, exit.Row + 1, WorkshopTheme.Accent, filled: true);
        }
    }

    private FormattedText NameOf(OwnSpot spot, bool strong) => NameOf(spot.Name, strong, spot.IsTown ? 12 : 11);

    private FormattedText NameOf(string words, bool strong, double size)
    {
        if (!_names.TryGetValue((words + size.ToString(CultureInfo.InvariantCulture), strong), out var text))
        {
            _names[(words + size.ToString(CultureInfo.InvariantCulture), strong)] = text = new FormattedText(words, CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
                new Typeface(WorkshopTheme.UiFont, weight: strong ? FontWeight.SemiBold : FontWeight.Normal), size, Brushes.White);
        }
        return text;
    }
}
