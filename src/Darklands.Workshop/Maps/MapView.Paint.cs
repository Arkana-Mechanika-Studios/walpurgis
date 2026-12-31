using Avalonia;
using Avalonia.Input;
using Avalonia.Media;
using Darklands.Core.World;
using Darklands.Simulation.Overland;

namespace Darklands.Workshop.Maps;

/// <content>
/// Painting the land. With a brush in hand (<see cref="Hand"/>) the left button paints, a click of the right one takes up the land under it,
/// and a drag with the right or the middle one moves the map. With the keyboard: Enter, Space or B paint on the square looked at, Shift and
/// the arrows paint along, Esc ends a line and then the painting. What is painted is seen at once in the game's own tiles, joined to the land
/// around it, and becomes a change of the map when the button is let go (<see cref="Painted"/>).
/// </content>
// Not in the original: the Workshop's page of maps.
internal sealed partial class MapView
{
    // a line or a brush over so many squares is shown by its way alone before it is painted
    private const int MostShown = 3000;

    private BrushInHand? _hand;
    private LandKeep? _keep;
    private LandStroke? _stroke;

    // where the line being drawn begins; whether it goes on from click to click; and whether the stroke is the keyboard's
    private (int Column, int Row)? _lineFrom;
    private bool _lineGoesOn, _byKeys;

    // the squares the brush would paint now, and those of them where something stays
    private IReadOnlyCollection<(int Column, int Row)> _under = [];

    /// <summary>The brush in hand while the land is being painted, or null.</summary>
    public BrushInHand? Hand => _hand;

    /// <summary>The stroke being painted, or null.</summary>
    public LandStroke? Stroke => _stroke;

    /// <summary>A line has begun and waits for its end.</summary>
    public bool InLine => _lineFrom is not null;

    /// <summary>
    /// A stroke, a line or a fill is done: the page makes it a change of the map. It stays drawn until the map is shown again.
    /// </summary>
    public event Action<LandStroke>? Painted;

    /// <summary>The brush cannot fill where it was asked to, in words.</summary>
    public event Action<string>? CannotFill;

    /// <summary>The right button took up the land of a square: its letter.</summary>
    public event Action<char>? PickedUp;

    /// <summary>What the brush does or would do is another: the words under the map.</summary>
    public event Action? PaintChanged;

    /// <summary>Esc was pressed with no line begun: the painting ends.</summary>
    public event Action? PaintLeft;

    /// <summary>Takes a brush in hand, or lays it down (null). <paramref name="keep"/>: what the land must keep.</summary>
    public void Paint(BrushInHand? hand, LandKeep? keep)
    {
        DropStroke();
        (_hand, _keep, _lineFrom, _pressedAt) = (hand, keep, null, null);
        Cursor = new Cursor(StandardCursorType.Cross);
        BrushChanged();
    }

    /// <summary>
    /// The room the rows of the land have for more changes; the full rows are marked at the left edge of the view while a brush is in hand.
    /// </summary>
    public LandRoom? Room { get; set; }

    /// <summary>
    /// The changes of land the row under the brush can still take, with the stroke so far; null: as many as one likes, or no brush is there.
    /// </summary>
    public int? RoomHere => _hand is null || Room is not { } room || LandRoom.IsFree(room.Columns) || Looked is not var (_, row) ? null : RoomIn(room, row);

    private int RoomIn(LandRoom room, int row) => _stroke?.RoomIn(row) ?? room[row];

    // a mark at the left edge for each row that is full (red) or nearly (yellow), as wide as can be seen from the corner of an eye
    private void DrawRoom(DrawingContext context, Rect view)
    {
        if (Room is not { } room || LandRoom.IsFree(room.Columns))
        {
            return;
        }
        const double Wide = 7;
        var (full, few) = (WorkshopTheme.Brush(WorkshopTheme.Bad), WorkshopTheme.Brush(WorkshopTheme.Warn));
        var high = Math.Max(WorldMap.RowHeight * Zoom, 1.5);
        for (var row = 0; row < _map.Land!.Rows; row++)
        {
            var (y, left) = (PointOf(0, row).Y, RoomIn(room, row));
            if (left <= LandRoom.Few && y >= view.Top - high && y <= view.Bottom + high)
            {
                context.FillRectangle(left <= LandRoom.None ? full : few, new Rect(view.Left, y - high / 2, Wide, high));
            }
        }
    }

    /// <summary>What the land must keep after a change of the map; the brush stays in hand, and a line goes on.</summary>
    public void Keep(LandKeep keep)
    {
        _keep = keep;
        BrushChanged();
    }

    /// <summary>The brush in hand is another, or held another way.</summary>
    public void BrushChanged()
    {
        if (_hand is { Tool: not PaintTool.Line })
        {
            _lineFrom = null;
        }
        _under = _hand is null || Looked is not { } at ? []
            : _hand.Tool == PaintTool.Fill ? [at]
            : [.. LandStroke.Shape(_hand.Tool == PaintTool.Line ? _lineFrom : null, at, _hand, _map).Where(OnMap)];
        PaintChanged?.Invoke();
        InvalidateVisual();
    }

    /// <summary>What stays as it is under the brush where it is now, or under the stroke, in words; null: nothing.</summary>
    public string? Stays => _stroke is { Kept.Count: > 0 } stroke ? LandStroke.Some([.. stroke.Kept.Values.Distinct()])
        : _hand is null || _keep is null ? null
        : _under.Select(KeptAt).OfType<string>().Distinct().ToList() is { Count: > 0 } kept ? LandStroke.Some(kept) : null;

    // what on a square the brush would go round
    private string? KeptAt((int Column, int Row) at) =>
        LandStroke.WouldKeep(_keep!, _hand!, at, _stroke is { } stroke ? stroke[at.Column, at.Row] : _map.Draft.Land![at.Column, at.Row]);

    /// <summary>
    /// The squares the last stroke left as they were because their rows are full, marked red until the next one begins; the page sets them.
    /// </summary>
    public IReadOnlyCollection<(int Column, int Row)> LeftOut { get; set; } = [];

    /// <summary>
    /// Takes a stroke that is held as it is, as if the button were let go now: before a Save, or before the mod is left.
    /// </summary>
    public void KeepStroke()
    {
        if (_stroke is not null)
        {
            _pressedAt = null;
            EndStroke();
        }
    }

    /// <summary>Drops a stroke that is held; false: none is, or nothing is painted yet.</summary>
    public bool TakeBackStroke()
    {
        if (_stroke is not { Squares.Count: > 0 })
        {
            return false;
        }
        _pressedAt = null;
        DropStroke();
        BrushChanged();
        return true;
    }

    // ---- a stroke ----

    // what stands on a square now: what was painted, and over it the icon of a place
    private int TerrainNow(int column, int row) =>
        _stroke?.Painted(column, row) is { } painted && !_map.Ground!.HasIcon(column, row) ? painted : _map.Ground!.TerrainAt(column, row);

    // the brush comes to a square; the first one begins the stroke
    private void PaintTo((int Column, int Row) at)
    {
        if (_stroke is null)
        {
            LeftOut = [];
            _stroke = new LandStroke(_map, _keep!, _hand!);
            if (_tiles is not null)
            {
                _tiles.Painted = _stroke.Painted;
            }
        }
        LandChanged(_stroke.To(at));
        PaintChanged?.Invoke();
    }

    // the button is let go: the page takes the stroke over
    private void EndStroke()
    {
        if (_stroke is { } stroke)
        {
            _byKeys = false;
            Painted?.Invoke(stroke);
            // (what the page did not take is not there)
            DropStroke();
            BrushChanged();
        }
    }

    /// <summary>Lets go of a stroke not taken over: the land is drawn as it was.</summary>
    public void DropStroke()
    {
        if (_stroke is { } stroke)
        {
            var squares = stroke.Squares;
            ForgetStroke();
            LandChanged(squares);
        }
    }

    private void ForgetStroke()
    {
        (_stroke, _byKeys) = (null, false);
        if (_tiles is not null)
        {
            _tiles.Painted = null;
        }
    }

    // the brush is used on a square with a click or a key
    private void Use((int Column, int Row) at)
    {
        switch (_hand!.Tool)
        {
            case PaintTool.Brush:
                PaintTo(at);
                break;
            case PaintTool.Fill:
                var fill = new LandStroke(_map, _keep!, _hand);
                if (fill.Fill(at) is { } why)
                {
                    CannotFill?.Invoke(why);
                }
                else
                {
                    Painted?.Invoke(fill);
                }
                break;
            case PaintTool.Line when _lineFrom is { } from && from != at:
                PaintLine(from, at);
                (_lineFrom, _lineGoesOn) = (at, true);
                BrushChanged();
                break;
            default:
                (_lineFrom, _lineGoesOn) = (at, false);
                BrushChanged();
                break;
        }
    }

    // a line is a stroke of its own
    private void PaintLine((int Column, int Row) from, (int Column, int Row) to)
    {
        PaintTo(from);
        PaintTo(to);
        EndStroke();
    }

    // ---- the pointer ----

    // true: the press is the brush's, and nothing else's
    private bool PaintPressed(PointerPressedEventArgs e)
    {
        if (_hand is null || !e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
        {
            return false;
        }
        Focus();
        e.Handled = true;
        if (SquareAt(e.GetPosition(this)) is var at && OnMap(at))
        {
            EndStroke();
            Look(at);
            _pressedAt = at;
            e.Pointer.Capture(this);
            Use(at);
        }
        return true;
    }

    // the square the left button went down on with a brush in hand
    private (int Column, int Row)? _pressedAt;

    private bool PaintMoved(PointerEventArgs e)
    {
        if (_hand is null || _pressedAt is null)
        {
            return false;
        }
        var at = SquareAt(e.GetPosition(this));
        Look(at);
        if (_hand.Tool == PaintTool.Brush)
        {
            // (off the map too: the brush comes back in where it comes back)
            PaintTo(at);
        }
        return true;
    }

    private bool PaintReleased(PointerReleasedEventArgs e)
    {
        if (_pressedAt is not { } pressed || e.InitialPressMouseButton != MouseButton.Left)
        {
            return _pressedAt is not null;
        }
        _pressedAt = null;
        e.Pointer.Capture(null);
        if (_hand is { Tool: PaintTool.Line } && _lineFrom is { } from && Looked is { } to && to != pressed)
        {
            // drawn from one end to the other: that is the whole line
            PaintLine(from, to);
            _lineFrom = null;
            BrushChanged();
        }
        EndStroke();
        return true;
    }

    // ---- the keys ----

    // true: the key was the brush's
    private bool PaintKey(KeyEventArgs e)
    {
        if (_hand is null)
        {
            return false;
        }
        var shift = e.KeyModifiers.HasFlag(KeyModifiers.Shift);
        var (across, down) = e.Key switch
        {
            Key.Left => (-1, 0),
            Key.Right => (1, 0),
            Key.Up => (0, -1),
            Key.Down => (0, 1),
            _ => (0, 0),
        };
        if (across != 0 || down != 0)
        {
            var from = Looked;
            Step(across, down);
            if (shift && _pressedAt is null && _hand.Tool == PaintTool.Brush && Looked is { } to)
            {
                _byKeys = true;
                if (_stroke is null && from is { } first)
                {
                    PaintTo(first);
                }
                PaintTo(to);
            }
            return true;
        }
        switch (e.Key)
        {
            // (with a line or a fill chosen B is the page's: it takes the brush again)
            case Key.B when _hand.Tool != PaintTool.Brush:
                return false;
            case Key.B or Key.Enter or Key.Space when (e.KeyModifiers & ~KeyModifiers.Shift) == 0 && Looked is { } at && _pressedAt is null:
                Use(at);
                if (_byKeys && shift)
                {
                    // the stroke along the arrows goes on
                    break;
                }
                EndStroke();
                break;
            case Key.I when e.KeyModifiers == KeyModifiers.None && Looked is var (column, row):
                PickedUp?.Invoke(_map.Draft.Land![column, row]);
                break;
            case Key.Escape when _stroke is not null:
                _pressedAt = null;
                DropStroke();
                BrushChanged();
                break;
            case Key.Escape when _lineFrom is not null:
                _lineFrom = null;
                BrushChanged();
                break;
            case Key.Escape:
                PaintLeft?.Invoke();
                break;
            default:
                return false;
        }
        return true;
    }

    /// <summary>Shift is let go: what was painted along the arrows is one stroke.</summary>
    protected override void OnKeyUp(KeyEventArgs e)
    {
        base.OnKeyUp(e);
        if (_byKeys && e.Key is Key.LeftShift or Key.RightShift)
        {
            EndStroke();
        }
    }

    /// <summary>The keyboard goes elsewhere: a stroke along the arrows ends there.</summary>
    protected override void OnLostFocus(Avalonia.Interactivity.RoutedEventArgs e)
    {
        base.OnLostFocus(e);
        if (_byKeys)
        {
            EndStroke();
        }
    }

    // ---- drawing ----

    // the squares the brush would paint, each with its four corners, and in red those where something stays; round a stroke only the latter
    private void DrawBrush(DrawingContext context, Rect view)
    {
        if (_hand is null || _keep is null)
        {
            return;
        }
        DrawRoom(context, view);
        var red = WorkshopTheme.Bad;
        foreach (var at in LeftOut)
        {
            Mark(at, new SolidColorBrush(red, 0.55), new Pen(WorkshopTheme.Brush(red), 1.2));
        }
        if (_stroke is { } stroke)
        {
            foreach (var at in stroke.Kept.Keys.Concat(stroke.LeftOut))
            {
                Mark(at, new SolidColorBrush(red, 0.55), new Pen(WorkshopTheme.Brush(red), 1.2));
            }
        }
        if (_stroke is null || _hand.Tool == PaintTool.Brush)
        {
            var under = _under.Count > MostShown && _lineFrom is { } from && Looked is { } to ? LandShapes.Way(from, to) : _under;
            var colour = Color.FromUInt32(Colour(Content.Maps.MapTerrain.CodeOf(_hand.AlwaysOf(_hand.Brush) ?? _hand.Brush.Letters[0])));
            var (fill, line) = (new SolidColorBrush(colour, _stroke is null ? 0.55 : 0), new Pen(new SolidColorBrush(Colors.White, _stroke is null ? 0.6 : 0.3), 1));
            var (kept, edge) = (new SolidColorBrush(red, 0.55), new Pen(WorkshopTheme.Brush(red), 1.2));
            foreach (var at in under)
            {
                var stays = KeptAt(at) is not null;
                Mark(at, stays ? kept : fill, stays ? edge : line);
            }
        }
        if (_lineFrom is { } start)
        {
            context.DrawEllipse(WorkshopTheme.Brush(WorkshopTheme.Accent), new Pen(Brushes.Black, 1), PointOf(start.Column, start.Row), 4, 4);
        }

        // a square as its tile lies: a lozenge as wide as the square and as high as two rows
        void Mark((int Column, int Row) at, IBrush fill, IPen line)
        {
            var middle = PointOf(at.Column, at.Row);
            if (!view.Inflate(20).Contains(middle))
            {
                return;
            }
            double wide = Math.Max(WorldMap.TileWidth * Zoom / 2, 2), high = Math.Max(WorldMap.RowHeight * Zoom, 1.5);
            if (wide < 4)
            {
                // too small for its corners to be seen
                context.FillRectangle(fill, new Rect(middle.X - wide, middle.Y - high / 2, wide * 2, high));
                return;
            }
            var shape = new StreamGeometry();
            using (var draw = shape.Open())
            {
                draw.BeginFigure(middle - new Vector(wide, 0), isFilled: true);
                draw.LineTo(middle - new Vector(0, high));
                draw.LineTo(middle + new Vector(wide, 0));
                draw.LineTo(middle + new Vector(0, high));
                draw.EndFigure(isClosed: true);
            }
            context.DrawGeometry(fill, line, shape);
        }
    }
}
