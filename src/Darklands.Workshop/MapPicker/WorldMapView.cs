using System.Globalization;
using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Darklands.Core.World;
using Darklands.Simulation.Overland;
using Darklands.Workshop.Maps;
using Location = Darklands.Core.World.Location;

namespace Darklands.Workshop.MapPicker;

/// <summary>A mark on the map: a square with a colour, filled or only outlined.</summary>
internal sealed record MapMark(int Column, int Row, Color Colour, bool Filled);

/// <summary>
/// The whole travel map, drawn as the game lays it out (every other row half a square to the right): far out each square a block of one
/// colour, close up the game's own tiles from the player's copy (<see cref="UseTiles"/>), and there a square is the diamond of its tile: drag
/// to move it, the wheel zooms about the pointer, a click picks a square. With the keyboard: the arrows move the square looked at (Shift: ten
/// at a time), Enter or Space picks it, + and − zoom, 0 shows the whole map, Home goes back to the picked square. Squares that cannot be
/// picked are shaded. <see cref="WorldMapPicker"/> puts the words, the search and the buttons around it; the page of a mod's own maps shows
/// its maps with a view made from this one (<see cref="MapView"/>).
/// </summary>
// Not in the original: the Workshop's map picker.
internal class WorldMapView : Control
{
    // the picture of the map: each square a run of four pixels, one row high, odd rows two pixels to the right; one of its pixels is four of the game's
    private const int SquarePixels = 4;
    private const int GamePixels = WorldMap.TileWidth / SquarePixels;

    /// <summary>The largest zoom: a game's pixel as this many of the screen's.</summary>
    private const double MostZoom = 3;

    /// <summary>The zoom from which the land is drawn in the game's tiles (1: the game's own size).</summary>
    public const double TilesFrom = 0.75;

    /// <summary>The zoom a square is gone to at: the game's own size, its tiles as sharp as in the game.</summary>
    public const double Near = 1;

    /// <summary>The zooms from which the cities', and every place's, names are written.</summary>
    private const double CityNamesFrom = 0.3, PlaceNamesFrom = 1.15;

    /// <summary>A land with no more towns than this has their names at every zoom, each where it covers no other.</summary>
    private const int FewTowns = 30;

    private readonly int _columns, _rows;
    private Func<int, int, int> _terrainAt;
    private readonly IReadOnlyList<Location> _places;
    private readonly WriteableBitmap _land;
    private WriteableBitmap? _shade;
    private bool[]? _refused;
    private Point _offset;
    private double _zoom;
    private Point? _dragFrom;
    private Point _dragOffset;
    private bool _dragged;

    /// <summary>The view of <paramref name="squares"/>, with the names of <paramref name="places"/>.</summary>
    public WorldMapView(MapSquares squares, IReadOnlyList<Location> places) : this(squares.Width, squares.Height, squares.Map.TerrainAt, places)
    {
    }

    /// <summary>
    /// The view of any land of <paramref name="columns"/> by <paramref name="rows"/> squares, <paramref name="terrainAt"/> giving each one's
    /// terrain.
    /// </summary>
    protected WorldMapView(int columns, int rows, Func<int, int, int> terrainAt, IReadOnlyList<Location> places)
    {
        (_columns, _rows, _terrainAt, _places) = (columns, rows, terrainAt, places);
        _land = Picture((column, row) => Colour(terrainAt(column, row)));
        ClipToBounds = true;
        Focusable = true;
        Cursor = new Cursor(StandardCursorType.Cross);
        RenderOptions.SetBitmapInterpolationMode(this, BitmapInterpolationMode.None);
    }

    /// <summary>
    /// The land in the game's tiles, or null: the player's files cannot be read, and the coloured squares stay at every zoom.
    /// </summary>
    public MapTiles? Tiles { get; private set; }

    /// <summary>Draws the land close up in <paramref name="tiles"/> from now on.</summary>
    public void UseTiles(MapTiles? tiles)
    {
        Tiles = tiles;
        Tiles?.Shade(_refused is null ? null : IsRefused);
        InvalidateVisual();
    }

    /// <summary>The land is shown in tiles now: a square is a diamond, for the eye and for the pointer.</summary>
    protected bool Tiled => Tiles is not null && _zoom >= TilesFrom;

    /// <summary>The picked square, or null.</summary>
    public (int Column, int Row)? Picked { get; private set; }

    /// <summary>The square looked at: under the pointer, or where the arrow keys moved to.</summary>
    public (int Column, int Row)? Looked { get; private set; }

    /// <summary>The marks drawn on the map besides the picked square.</summary>
    public IReadOnlyList<MapMark> Marks { get; set; } = [];

    /// <summary>The circle drawn round the picked square, in squares (null: none).</summary>
    public int? Within { get; private set; }

    /// <summary>A pixel of the game's map as this many of the screen's.</summary>
    public double Zoom => _zoom;

    /// <summary>What the view shows: the square in its middle and the zoom, or null before it was ever drawn.</summary>
    public (int Column, int Row, double Zoom)? Looking =>
        Bounds.Width <= 0 ? null : SquareAt(new Point(Seen.Width / 2, Seen.Height / 2)) is var (column, row) ? (column, row, _zoom) : null;

    /// <summary>What to show first (<see cref="MapPick.Looking"/>); null: the picked square, or the whole map.</summary>
    public (int Column, int Row, double Zoom)? Start { get; init; }

    /// <summary>A square was clicked, or chosen with Enter; the owner says whether it is taken (<see cref="Show"/>).</summary>
    public event Action<int, int>? Chosen;

    /// <summary>Another square is looked at (null: none).</summary>
    public event Action? LookedChanged;

    /// <summary>Shows <paramref name="picked"/> as the picked square with a circle of <paramref name="within"/> squares.</summary>
    public void Show((int Column, int Row)? picked, int? within)
    {
        (Picked, Within) = (picked, within);
        InvalidateVisual();
    }

    /// <summary>Shades every square <paramref name="refused"/> says cannot be picked.</summary>
    public void Shade(Func<int, int, bool> refused)
    {
        var shaded = new bool[_columns * _rows];
        _shade = Picture((column, row) => (shaded[row * _columns + column] = refused(column, row)) ? MapTiles.ShadeColour : 0u);
        _refused = shaded;
        Tiles?.Shade(IsRefused);
        InvalidateVisual();
    }

    // (what is seen of the squares past the land's edge cannot be picked either)
    private bool IsRefused(int column, int row) => !OnMap((column, row)) || _refused![row * _columns + column];

    /// <summary>Another land of the same size, its changed squares told one by one (<see cref="LandChanged"/>).</summary>
    protected void UseLand(Func<int, int, int> terrainAt) => _terrainAt = terrainAt;

    /// <summary>Draws one square of the land anew: its terrain has changed.</summary>
    public void LandChanged(int column, int row) => LandChanged([(column, row)]);

    /// <summary>Draws squares of the land anew: their terrain has changed.</summary>
    public void LandChanged(IReadOnlyCollection<(int Column, int Row)> squares)
    {
        Tiles?.Changed(squares);
        if (squares.Count == 0)
        {
            return;
        }
        using (var frame = _land.Lock())
        {
            var run = new int[SquarePixels];
            foreach (var (column, row) in squares)
            {
                Array.Fill(run, unchecked((int)Colour(_terrainAt(column, row))));
                Marshal.Copy(run, 0, frame.Address + row * frame.RowBytes + (column * SquarePixels + row % 2 * (SquarePixels / 2)) * sizeof(int), SquarePixels);
            }
        }
        InvalidateVisual();
    }

    // ---- moving about ----

    private double _covered;

    /// <summary>
    /// How much of the view's right side something lies over: the map can then be moved so far that its last column stands beside it, and what is
    /// brought into the middle comes into the middle of the rest.
    /// </summary>
    public double Covered
    {
        get => _covered;
        set
        {
            if (value != _covered)
            {
                _covered = value;
                if (_zoom > 0)
                {
                    Moved();
                }
            }
        }
    }

    // the part of the view that is seen
    private Size Seen => new(Math.Max(1, Bounds.Width - _covered), Bounds.Height);

    private double MapWidth => (_columns * SquarePixels + SquarePixels / 2) * GamePixels;

    // (the diamonds of the last row reach below it)
    private double MapHeight => _rows * WorldMap.RowHeight + (Tiled ? TileDiamond.HalfHeight : 0);

    /// <summary>Where the map's corner is in the view.</summary>
    protected Point Offset => _offset;

    /// <summary>The smallest zoom: the whole map in the view.</summary>
    private double WholeZoom => Bounds.Width <= 0 ? 0.1 : Math.Min(Bounds.Width / MapWidth, Bounds.Height / (_rows * WorldMap.RowHeight));

    /// <summary>Shows the whole map.</summary>
    public void ShowWhole()
    {
        _zoom = WholeZoom;
        _offset = default;
        Moved();
    }

    /// <summary>Puts a square in the middle, zoomed in to at least <paramref name="zoom"/>.</summary>
    public void Centre(int column, int row, double zoom = Near)
    {
        _zoom = Math.Clamp(Math.Max(_zoom, zoom), WholeZoom, MostZoom);
        var at = Middle(column, row);
        _offset = new Point(Seen.Width / 2 - at.X * _zoom, Seen.Height / 2 - at.Y * _zoom);
        Moved();
    }

    /// <summary>Zooms about the middle of the view.</summary>
    public void ZoomBy(double factor) => ZoomAt(new Point(Seen.Width / 2, Seen.Height / 2), factor);

    private void ZoomAt(Point at, double factor)
    {
        var world = (at - _offset) / _zoom;
        _zoom = Math.Clamp(_zoom * factor, WholeZoom, MostZoom);
        _offset = new Point(at.X - world.X * _zoom, at.Y - world.Y * _zoom);
        Moved();
    }

    /// <summary>Moves the map by so much of the view.</summary>
    protected void MoveBy(Vector by)
    {
        _offset += by;
        Moved();
    }

    // the map never leaves the view: its edge stops at the view's, and a map smaller than the view stands in the middle
    private void Moved()
    {
        static double Kept(double offset, double view, double map) => map <= view ? (view - map) / 2 : Math.Clamp(offset, view - map, 0);
        // (on whole pixels, so that what is marked lies on the tiles, which are drawn on them)
        _offset = new Point(Math.Round(Kept(_offset.X, Seen.Width, MapWidth * _zoom)), Math.Round(Kept(_offset.Y, Seen.Height, MapHeight * _zoom)));
        InvalidateVisual();
    }

    /// <summary>
    /// The map square at a point of the view (it may lie off the map): the one seen there, a diamond where the tiles are shown, else a block
    /// of one colour.
    /// </summary>
    public (int Column, int Row) SquareAt(Point at)
    {
        var x = (at.X - _offset.X) / _zoom;
        var y = (at.Y - _offset.Y) / _zoom;
        if (Tiled)
        {
            return TileDiamond.SquareAt(x, y);
        }
        var row = (int)Math.Floor(y / WorldMap.RowHeight);
        return ((int)Math.Floor((x - Shift(row)) / WorldMap.TileWidth), row);
    }

    /// <summary>The point of the view in the middle of a square (the tests click there).</summary>
    public Point PointOf(int column, int row) => Middle(column, row) * _zoom + _offset;

    private static double Shift(int row) => row % 2 == 1 ? WorldMap.TileWidth / 2 : 0;

    // the middle of a square as it is seen, in the game's pixels: of its tile's diamond, or of a block of one colour
    private Point Middle(int column, int row) =>
        new(column * WorldMap.TileWidth + Shift(row) + WorldMap.TileWidth / 2.0, row * WorldMap.RowHeight + (Tiled ? TileDiamond.Down : WorldMap.RowHeight / 2.0));

    /// <summary>Whether a square is one of the map's.</summary>
    protected bool OnMap((int Column, int Row) square) => square is { Column: >= 0, Row: >= 0 } && square.Column < _columns && square.Row < _rows;

    /// <summary>Another square is looked at, or none.</summary>
    internal void Look((int Column, int Row)? square)
    {
        if (square is { } s && !OnMap(s))
        {
            square = null;
        }
        if (square != Looked)
        {
            Looked = square;
            OnLooked();
            LookedChanged?.Invoke();
            InvalidateVisual();
        }
    }

    /// <summary>Another square is looked at, before <see cref="LookedChanged"/> says so.</summary>
    protected virtual void OnLooked()
    {
    }

    // ---- the pointer and the keys ----

    protected override void OnSizeChanged(SizeChangedEventArgs e)
    {
        base.OnSizeChanged(e);
        if (e.PreviousSize.Width > 0)
        {
            _zoom = Math.Max(_zoom, WholeZoom);
            Moved();
        }
        else if (Start is { } start)
        {
            Centre(start.Column, start.Row, start.Zoom);
        }
        else if (Picked is { } picked)
        {
            Centre(picked.Column, picked.Row);
        }
        else
        {
            ShowWhole();
        }
    }

    protected override void OnPointerWheelChanged(PointerWheelEventArgs e)
    {
        base.OnPointerWheelChanged(e);
        ZoomAt(e.GetPosition(this), e.Delta.Y > 0 ? 1.2 : 1 / 1.2);
        e.Handled = true;
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        Focus();
        _dragFrom = e.GetPosition(this);
        _dragOffset = _offset;
        _dragged = false;
        e.Pointer.Capture(this);
        e.Handled = true;
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        var at = e.GetPosition(this);
        if (_dragFrom is not { } from)
        {
            Look(SquareAt(at));
            return;
        }
        var moved = at - from;
        _dragged |= Math.Abs(moved.X) + Math.Abs(moved.Y) > 4;
        if (_dragged)
        {
            _offset = _dragOffset + moved;
            Moved();
        }
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        base.OnPointerReleased(e);
        if (_dragFrom is not null && !_dragged && SquareAt(e.GetPosition(this)) is var square && OnMap(square))
        {
            Look(square);
            Clicked(e.GetPosition(this), square, e.InitialPressMouseButton);
        }
        _dragFrom = null;
        e.Pointer.Capture(null);
    }

    /// <summary>A click, no drag, at a point of the view, on a square of the map.</summary>
    protected virtual void Clicked(Point at, (int Column, int Row) square, MouseButton button) => Choose(square);

    /// <summary>Tells the owner that a square was chosen.</summary>
    protected void Choose((int Column, int Row) square) => Chosen?.Invoke(square.Column, square.Row);

    protected override void OnPointerExited(PointerEventArgs e)
    {
        base.OnPointerExited(e);
        Look(null);
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        var far = e.KeyModifiers.HasFlag(KeyModifiers.Shift) ? 10 : 1;
        // + and - by what was typed: on a French keyboard - is the key of the 6
        if (Nearer(e.KeySymbol) is { } times)
        {
            ZoomBy(times);
            e.Handled = true;
            return;
        }
        switch (e.Key)
        {
            case Key.Left:
                Step(-far, 0);
                break;
            case Key.Right:
                Step(far, 0);
                break;
            case Key.Up:
                Step(0, -far);
                break;
            case Key.Down:
                Step(0, far);
                break;
            case Key.Enter or Key.Space when Looked is { } square:
                Chosen?.Invoke(square.Column, square.Row);
                break;
            case Key.Add or Key.OemPlus:
                ZoomBy(Closer);
                break;
            case Key.Subtract or Key.OemMinus:
                ZoomBy(1 / Closer);
                break;
            case Key.D0 or Key.NumPad0:
                ShowWhole();
                break;
            case Key.Home when Picked is { } picked:
                Centre(picked.Column, picked.Row);
                break;
            default:
                return;
        }
        e.Handled = true;
    }

    // how much nearer a key brings the map
    private const double Closer = 1.4;

    /// <summary>How much larger the map is shown for the character typed, + or -; null: it is another one.</summary>
    internal static double? Nearer(string? typed) => typed switch { "+" => Closer, "-" => 1 / Closer, _ => null };

    // moves the square looked at, from the picked one or the middle of the view, and keeps it in sight
    protected void Step(int columns, int rows)
    {
        var from = Looked ?? Picked ?? SquareAt(new Point(Bounds.Width / 2, Bounds.Height / 2));
        var to = (Column: Math.Clamp(from.Column + columns, 0, _columns - 1), Row: Math.Clamp(from.Row + rows, 0, _rows - 1));
        Look(to);
        if (!new Rect(Seen).Deflate(20).Contains(PointOf(to.Column, to.Row)))
        {
            Centre(to.Column, to.Row, zoom: 0);
        }
    }

    protected override void OnGotFocus(GotFocusEventArgs e)
    {
        base.OnGotFocus(e);
        InvalidateVisual();
    }

    protected override void OnLostFocus(Avalonia.Interactivity.RoutedEventArgs e)
    {
        base.OnLostFocus(e);
        InvalidateVisual();
    }

    // ---- drawing ----

    public override void Render(DrawingContext context)
    {
        base.Render(context);
        var view = new Rect(Bounds.Size);
        context.FillRectangle(WorkshopTheme.Brush(WorkshopTheme.Bg), view);
        var whole = new Rect(_offset, new Size(MapWidth * _zoom, _rows * WorldMap.RowHeight * _zoom));
        // smaller than drawn, the picture is smoothed, or thin rivers and roads would break up
        using (context.PushRenderOptions(new RenderOptions { BitmapInterpolationMode = _zoom * GamePixels < 1 ? BitmapInterpolationMode.HighQuality : BitmapInterpolationMode.None }))
        {
            context.DrawImage(_land, whole);
            if (_shade is not null)
            {
                context.DrawImage(_shade, whole);
            }
        }
        DrawTiles(context, view);
        DrawPlaces(context, view);
        foreach (var mark in Marks)
        {
            DrawSquare(context, mark.Column, mark.Row, mark.Colour, mark.Filled);
        }
        if (Picked is { } picked)
        {
            if (Within is { } within)
            {
                var reach = (within + 0.5) * WorldMap.TileWidth * _zoom;
                context.DrawEllipse(new SolidColorBrush(WorkshopTheme.Accent, 0.18), new Pen(WorkshopTheme.Brush(WorkshopTheme.Accent), 2), PointOf(picked.Column, picked.Row), reach, reach);
            }
            // (a place seen there stays in sight: the pin stands on its picture, not before it)
            var pictured = Tiled && Tiles!.Shows(picked.Column, picked.Row);
            DrawSquare(context, picked.Column, picked.Row, WorkshopTheme.Accent, filled: !pictured);
            DrawPin(context, PointOf(picked.Column, picked.Row) - new Vector(0, pictured ? (TileDiamond.Down + WorldMap.RowHeight) * _zoom : 0));
        }
        if (Looked is { } looked)
        {
            DrawSquare(context, looked.Column, looked.Row, Colors.White, filled: false);
        }
        if (IsFocused)
        {
            context.DrawRectangle(new Pen(WorkshopTheme.Brush(WorkshopTheme.Accent), 2), view.Deflate(1));
        }
    }

    // the land in the game's tiles over the coloured one, which is seen until they are drawn
    private void DrawTiles(DrawingContext context, Rect view)
    {
        if (!Tiled)
        {
            return;
        }
        // the squares' own area: the tiles of the first and last rows reach over it, and odd rows half a square further right
        var land = new Rect(_offset, new Size(MapWidth * _zoom, MapHeight * _zoom)).Intersect(view);
        if (land.Width <= 0 || land.Height <= 0)
        {
            return;
        }
        using (context.PushRenderOptions(new RenderOptions { BitmapInterpolationMode = _zoom < 1 ? BitmapInterpolationMode.MediumQuality : BitmapInterpolationMode.None }))
        {
            Tiles!.Draw(context, _offset, _zoom, land);
        }
        if (Tiles.Unfinished)
        {
            Avalonia.Threading.Dispatcher.UIThread.Post(InvalidateVisual, Avalonia.Threading.DispatcherPriority.Background);
        }
    }

    /// <summary>
    /// The places as dark dots, the cities' red ground being on the map, or close up as the tiles show them; the names once there is room for
    /// them.
    /// </summary>
    protected virtual void DrawPlaces(DrawingContext context, Rect view)
    {
        var dot = Math.Clamp(3 * _zoom, 1.2, 5);
        var few = _places.Count(p => p.Index < Location.CityCount) <= FewTowns;
        var written = new List<Rect>();
        foreach (var place in _places)
        {
            var city = place.Index < Location.CityCount;
            var at = PointOf(place.X, place.Y);
            if (!view.Inflate(60).Contains(at) || (!city && _zoom < CityNamesFrom))
            {
                continue;
            }
            var pictured = Tiled && Tiles!.Shows(place.X, place.Y);
            var beside = pictured ? WorldMap.TileWidth / 2 * _zoom : dot + 5;
            if (!pictured)
            {
                context.DrawEllipse(WorkshopTheme.Brush(city ? Color.FromRgb(0xC8, 0x3A, 0x30) : Color.FromRgb(0x3A, 0x2A, 0x1A)), new Pen(Brushes.White, city ? 1 : 0.6), at, city ? dot + 1.5 : dot, city ? dot + 1.5 : dot);
            }
            var room = _zoom >= (city ? CityNamesFrom : PlaceNamesFrom);
            if (room || (city && few))
            {
                var name = new FormattedText(place.Name, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, new Typeface(WorkshopTheme.UiFont, weight: city ? FontWeight.SemiBold : FontWeight.Normal),
                    city ? 12 : 11, Brushes.White);
                var corner = new Point(at.X + beside, at.Y - name.Height / 2);
                var ground = new Rect(corner.X - 2, corner.Y, name.Width + 4, name.Height);
                if (!room && written.Any(w => w.Intersects(ground)))
                {
                    continue;
                }
                written.Add(ground);
                context.FillRectangle(new SolidColorBrush(Colors.Black, 0.55), ground, 3);
                context.DrawText(name, corner);
            }
        }
    }

    /// <summary>
    /// The outline of a square where it is seen: the diamond of its tile, or null where a square is a block of one colour.
    /// </summary>
    protected StreamGeometry? DiamondOf(int column, int row)
    {
        if (!Tiled)
        {
            return null;
        }
        var middle = PointOf(column, row);
        double wide = TileDiamond.HalfWidth * _zoom, high = TileDiamond.HalfHeight * _zoom;
        var shape = new StreamGeometry();
        using (var draw = shape.Open())
        {
            draw.BeginFigure(middle - new Vector(wide, 0), isFilled: true);
            draw.LineTo(middle - new Vector(0, high));
            draw.LineTo(middle + new Vector(wide, 0));
            draw.LineTo(middle + new Vector(0, high));
            draw.EndFigure(isClosed: true);
        }
        return shape;
    }

    /// <summary>
    /// One square as it is seen: a diamond, its tile seen through it, or far out a block of colour never smaller than can be seen.
    /// </summary>
    protected void DrawSquare(DrawingContext context, int column, int row, Color colour, bool filled)
    {
        if (DiamondOf(column, row) is { } diamond)
        {
            // dark under the line: it is seen on snow as on woods
            context.DrawGeometry(null, new Pen(new SolidColorBrush(Colors.Black, 0.7), 3.5), diamond);
            context.DrawGeometry(filled ? new SolidColorBrush(colour, 0.5) : null, new Pen(WorkshopTheme.Brush(colour), 1.5), diamond);
            return;
        }
        var at = PointOf(column, row);
        var (width, height) = (Math.Max(WorldMap.TileWidth * _zoom, 4), Math.Max(WorldMap.RowHeight * _zoom, 3));
        var square = new Rect(at.X - width / 2, at.Y - height / 2, width, height);
        context.DrawRectangle(filled ? WorkshopTheme.Brush(colour) : null, new Pen(filled ? Brushes.Black : WorkshopTheme.Brush(colour), filled ? 0.8 : 1.5), square);
    }

    /// <summary>A pin over a square, so that it is found on the whole map too.</summary>
    protected static void DrawPin(DrawingContext context, Point at)
    {
        var pin = new StreamGeometry();
        using (var draw = pin.Open())
        {
            draw.BeginFigure(at, isFilled: true);
            draw.LineTo(new Point(at.X - 7, at.Y - 15));
            draw.ArcTo(new Point(at.X + 7, at.Y - 15), new Size(8, 8), 0, isLargeArc: true, SweepDirection.Clockwise);
            draw.EndFigure(isClosed: true);
        }
        context.DrawGeometry(WorkshopTheme.Brush(WorkshopTheme.Accent), new Pen(Brushes.Black, 1.2), pin);
        context.DrawEllipse(Brushes.Black, null, new Point(at.X, at.Y - 18), 2.5, 2.5);
    }

    // a picture with one colour (premultiplied ARGB) a square
    private WriteableBitmap Picture(Func<int, int, uint> colour)
    {
        var width = _columns * SquarePixels + SquarePixels / 2;
        var bitmap = new WriteableBitmap(new PixelSize(width, _rows), new Vector(96, 96), Avalonia.Platform.PixelFormat.Bgra8888, Avalonia.Platform.AlphaFormat.Premul);
        using var frame = bitmap.Lock();
        var line = new int[width];
        for (var row = 0; row < _rows; row++)
        {
            Array.Clear(line);
            for (var column = 0; column < _columns; column++)
            {
                Array.Fill(line, unchecked((int)colour(column, row)), column * SquarePixels + row % 2 * (SquarePixels / 2), SquarePixels);
            }
            Marshal.Copy(line, 0, frame.Address + row * frame.RowBytes, width);
        }
        return bitmap;
    }

    // a terrain's colour: water blue, marsh teal, woods green, hills brown, mountains grey, roads tan, a city red, other land pale green
    internal static uint Colour(int terrain) => terrain switch
    {
        Terrain.Ocean or Terrain.MajorRiver => 0xFF2A5A9Au,
        Terrain.MinorRiver or Terrain.Ford or Terrain.Bridge => 0xFF5A8ACAu,
        Terrain.TidalMarsh or Terrain.Marsh => 0xFF4A8A7Au,
        Terrain.Geest or Terrain.LightGeest => 0xFFA3AE74u,
        _ when Terrain.IsWoods(terrain) => 0xFF2E6A2Eu,
        >= 18 and <= 21 => 0xFF8F8468u,
        22 or 23 => 0xFFA8A49Eu,
        Terrain.Road => 0xFFC8A870u,
        Terrain.City => 0xFFC83A30u,
        _ => 0xFF8AB070u,
    };
}
