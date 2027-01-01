using Avalonia;
using Avalonia.Media;
using Darklands.Workshop.Shell;

namespace Darklands.Workshop.Maps;

/// <content>
/// The borders with other lands on the map: a square sign with the game's red pennant, so that none is taken for a town or place, and beside
/// it the name of the land beyond. The chosen one can be dragged, and shows where a party comes out that crosses to here.
/// </content>
// Not in the original: the Workshop's page of maps.
internal sealed partial class MapView
{
    private static readonly Color Pennant = Color.Parse("#d8281e");

    private OwnBorder? _chosenBorder;

    /// <summary>The borders of this land, each with the name of the land beyond.</summary>
    public IReadOnlyList<(OwnBorder Border, string Beyond)> Borders { get; set; } = [];

    /// <summary>The border chosen, or null. One is chosen instead of a town or place, never beside it.</summary>
    public OwnBorder? ChosenBorder
    {
        get => _chosenBorder;
        set
        {
            _chosenBorder = value;
            InvalidateVisual();
        }
    }

    /// <summary>The square a party comes out on that crosses to the chosen border; null: none is chosen, or there is none.</summary>
    public (int Column, int Row)? ComesOut { get; set; }

    /// <summary>A border is chosen with the mouse or the keys.</summary>
    public event Action<OwnBorder>? BorderChosen;

    /// <summary>The border whose sign is at a point of the view, or null. The chosen one goes before others.</summary>
    public OwnBorder? BorderAt(Point at) => Borders.Select(b => (b.Border, Distance: Far(PointOf(b.Border.At.Column, b.Border.At.Row) - at)))
        .Where(b => OnMap(b.Border.At) && b.Distance <= Reach).OrderBy(b => b.Border == _chosenBorder ? -1 : b.Distance).Select(b => b.Border).FirstOrDefault();

    // the border a click means: nearer than any town or place
    private OwnBorder? BorderBefore(Point at) => BorderAt(at) is { } border && (SpotAt(at) is not { At: var (column, row) }
        || Far(PointOf(border.At.Column, border.At.Row) - at) <= Far(PointOf(column, row) - at)) ? border : null;

    // the chosen border taken in hand
    private MapHold? HoldBorder => CanChange && _chosenBorder is not null ? new MapHold(MapHoldKind.Border, "", null) : null;

    /// <summary>Goes with Tab past the last town or place to the borders, and back. False: there is none on that side.</summary>
    private bool GoToBorder(bool back)
    {
        var shown = Borders.Select(b => b.Border).Where(b => OnMap(b.At)).ToList();
        var at = _chosenBorder is { } chosen ? shown.IndexOf(chosen) + (back ? -1 : 1) : back ? -1 : 0;
        if (at >= 0 && at < shown.Count)
        {
            BorderChosen?.Invoke(shown[at]);
            return true;
        }
        if (_chosenBorder is not null && back && Shown.LastOrDefault() is { } last)
        {
            SpotChosen?.Invoke(last.Number);
            return true;
        }
        return false;
    }

    // the signs of the borders under the towns' marks, with their names where there is room, the chosen one's always
    private void DrawBorders(DrawingContext context, Rect view, List<Rect> taken)
    {
        foreach (var (border, beyond) in Borders.Where(b => OnMap(b.Border.At)).OrderBy(b => b.Border == _chosenBorder ? 1 : 0))
        {
            var at = PointOf(border.At.Column, border.At.Row);
            if (!view.Inflate(60).Contains(at))
            {
                continue;
            }
            var chosen = border == _chosenBorder;
            if (chosen && ComesOut is var (column, row) && OnMap((column, row)))
            {
                DrawSquare(context, column, row, WorkshopTheme.Accent, filled: true);
            }
            DrawBorderSign(context, at, chosen, Marks.FirstOrDefault(m => (m.Column, m.Row) == border.At)?.Colour);
            taken.Add(new Rect(at.X - 9, at.Y - 9, 18, 18));
            var pointed = Looked == border.At;
            if (!chosen && !pointed && Zoom < TownNamesFrom)
            {
                continue;
            }
            var name = NameOf("to " + beyond, strong: chosen, size: 11.5);
            var left = at.X + 13 + name.Width + 4 > view.Right && at.X - 18 - name.Width > view.Left ? at.X - 18 - name.Width : at.X + 13;
            var where = new Rect(left, at.Y - name.Height / 2, name.Width + 6, name.Height);
            if (chosen || pointed || !taken.Any(t => t.Intersects(where)))
            {
                taken.Add(where);
                context.FillRectangle(new SolidColorBrush(Colors.Black, 0.6), where, 3);
                context.DrawText(name, new Point(where.X + 3, where.Y));
            }
        }
    }

    // a pennant on a square sign; a ring when it is chosen, an edge in the colour of what the check says
    private static void DrawBorderSign(DrawingContext context, Point at, bool chosen, Color? trouble)
    {
        var sign = new Rect(at.X - 8, at.Y - 8, 16, 16);
        if (chosen)
        {
            context.DrawRectangle(null, new Pen(Brushes.Black, 7), sign.Inflate(5), 6, 6);
            context.DrawRectangle(null, new Pen(Brushes.White, 4), sign.Inflate(5), 6, 6);
        }
        context.DrawRectangle(WorkshopTheme.Brush(WorkshopTheme.Surface), new Pen(trouble is { } edge ? WorkshopTheme.Brush(edge) : Brushes.White, trouble is null ? 1.2 : 2.5), sign, 3, 3);
        context.DrawLine(new Pen(Brushes.White, 1.5), at + new Vector(-4, -5), at + new Vector(-4, 6));
        var cloth = new StreamGeometry();
        using (var draw = cloth.Open())
        {
            draw.BeginFigure(at + new Vector(-3, -5), isFilled: true);
            draw.LineTo(at + new Vector(6, -1.5));
            draw.LineTo(at + new Vector(-3, 2));
            draw.EndFigure(isClosed: true);
        }
        context.DrawGeometry(WorkshopTheme.Brush(Pennant), null, cloth);
    }
}
