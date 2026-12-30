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
/// A map of the mod's own on the page of maps: the picker's map (<see cref="WorldMapView"/>), and close up the game's own tiles; a mark with
/// a letter for each town and place, red or yellow edged where the check has something to say. A click on a mark chooses it, the right button
/// asks for the menu of the square. With the keyboard: the arrows move the square looked at, with Shift the map; Enter chooses what stands
/// there; Tab and Shift+Tab go to the next town or place and the one before; Esc lets go.
/// </summary>
// Not in the original: the Workshop's page of maps.
internal sealed class MapView : WorldMapView
{
    /// <summary>The zoom from which the land is drawn in the game's tiles (1: the game's own size).</summary>
    public const double TilesFrom = 0.75;

    // the zooms from which towns' and places' names are written, and how near a click must come to a mark
    private const double TownNamesFrom = 0.3, PlaceNamesFrom = 0.95, Reach = 11;

    private readonly OwnMap _map;
    private readonly MapTiles? _tiles;
    private readonly Dictionary<(string Name, bool Strong), FormattedText> _names = [];
    private int? _chosen;

    /// <summary>The view of <paramref name="map"/>, whose land could be read, with the tiles of the player's game.</summary>
    public MapView(OwnMap map, Content.GameFiles files) : base(map.Land!.Columns, map.Land.Rows, map.Ground!.TerrainAt, map.Places)
    {
        _map = map;
        _tiles = MapTiles.Of(map.Ground!, files);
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

    // ---- choosing ----

    /// <summary>The town or place whose mark is at a point of the view, or null.</summary>
    public OwnSpot? SpotAt(Point at) => Shown.Select(s => (Spot: s, Distance: Far(PointOf(s.At!.Value.Column, s.At.Value.Row) - at)))
        .Where(s => s.Distance <= Reach).OrderBy(s => s.Spot.Number == _chosen ? -1 : s.Distance).Select(s => s.Spot).FirstOrDefault();

    // the towns and places with a mark on the land
    private IEnumerable<OwnSpot> Shown => _map.Spots.Where(s => s.At is var (column, row) && OnMap((column, row)) && (s.Number == _chosen || !Hidden.Contains(MapWords.GroupOf(s.Kind).Key)));

    private static double Far(Vector way) => Math.Sqrt(way.X * way.X + way.Y * way.Y);

    protected override void Clicked(Point at, (int Column, int Row) square, MouseButton button)
    {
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
        switch (e.Key)
        {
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

    // ---- drawing ----

    /// <inheritdoc/>
    public override void LandChanged(int column, int row)
    {
        _tiles?.Changed(column, row);
        base.LandChanged(column, row);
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
        if (_chosen is { } number && _map.Spot(number) is { Exit: { } exit } && OnMap(exit))
        {
            DrawGate(context, exit);
        }
        // the first on top
        foreach (var (spot, at, letter) in Enumerable.Reverse(marks))
        {
            DrawMark(context, spot, at, letter);
        }
        foreach (var (name, where) in Enumerable.Reverse(names))
        {
            context.FillRectangle(new SolidColorBrush(Colors.Black, 0.6), where, 3);
            context.DrawText(name, new Point(where.X + 3, where.Y));
        }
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
