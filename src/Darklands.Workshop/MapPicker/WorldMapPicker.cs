using System.Globalization;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Darklands.Content;
using Darklands.Core.World;
using Darklands.Simulation.Overland;
using Darklands.Workshop.CardEditor;
using Darklands.Workshop.Shell;
using static Darklands.Workshop.CardsPage.CardsUi;
using Location = Darklands.Core.World.Location;

namespace Darklands.Workshop.MapPicker;

/// <summary>
/// What a <see cref="WorldMapPicker"/> is asked to pick. Only <see cref="Check"/> and <see cref="OnPicked"/> are needed:
/// <code>
/// var ground = MapGround.Of(game);
/// var picker = new WorldMapPicker(ground, new MapPick
/// {
///     Picked = (152, 410),
///     Check = (column, row) => ground.Squares.ForSpot(column, row),
///     OnPicked = (column, row) => Set(column, row),
/// });
/// </code>
/// </summary>
// Not in the original: the Workshop's map picker.
internal sealed class MapPick
{
    /// <summary>The square picked now, or null while none is.</summary>
    public (int Column, int Row)? Picked { get; init; }

    /// <summary>The name of the place that stands on <see cref="Picked"/>, or null: that square is then said by it, not by another place on it.</summary>
    public string? Standing { get; init; }

    /// <summary>What is said of a square: a square with a problem is refused, a warning is shown with it. <see cref="MapSquares.ForSpot"/> for a new
    /// thing on the map, <see cref="MapSquares.ForEvent"/> for an event.</summary>
    public required Func<int, int, SquareCheck> Check { get; init; }

    /// <summary>The squares that cannot be picked are dark. Not for a pick of the few squares where the game has something: the map would be all dark.</summary>
    public bool Shaded { get; init; } = true;

    /// <summary>Called with the square the modder picks (never one with a problem). Null: the map only shows.</summary>
    public Action<int, int>? OnPicked { get; init; }

    /// <summary>How many squares round the picked one count too: drawn as a circle (null: none). <see cref="WorldMapPicker.SetWithin"/> changes it.</summary>
    public int? Within { get; init; }

    /// <summary>Other marks to draw, such as where the game has the place.</summary>
    public IReadOnlyList<MapMark> Marks { get; init; } = [];

    /// <summary>
    /// The place that stands on <see cref="Picked"/>, where the land has it not: the number of the game's icon it has, and the name of the
    /// mod's own picture (null: none). Close up it is drawn there (null: nothing is).
    /// </summary>
    public (int Icon, string? Picture)? Own { get; init; }

    /// <summary>A sentence over the map (null: how to use it).</summary>
    public string? Hint { get; init; }

    /// <summary>What stands under the map while no square is picked on it.</summary>
    public string NonePicked { get; init; } = "No square is picked yet.";

    /// <summary>The middle of the map as it is first shown and its zoom, such as a form kept from the map it draws anew (null: the picked square,
    /// or the whole map).</summary>
    public (int Column, int Row, double Zoom)? Looking { get; init; }

    /// <summary>The map's height on the screen.</summary>
    public double Height { get; init; } = 420;
}

/// <summary>
/// The Workshop's one map picker: the whole travel map to drag and zoom (<see cref="WorldMapView"/>), a search for a city or a place,
/// buttons to zoom, and under the map the picked square in words; below it, named as such, the square under the pointer or the click just
/// refused, with why it cannot be picked. Used wherever a mod puts
/// something on the map: a place, a map event, a quest's destination.
/// </summary>
// Not in the original: the Workshop's map picker.
internal sealed class WorldMapPicker : UserControl
{
    private const string HowTo = "Drag the map to move it, turn the mouse wheel to zoom, click a square to pick it. Dark squares cannot be picked.";
    private const string HowToLook = "Drag the map to move it, turn the mouse wheel to zoom.";

    private readonly MapGround _ground;
    private readonly MapPick _pick;
    private readonly TextBlock _where = Words("", 12.5);
    private readonly TextBlock _said = Words("", 12, WorkshopTheme.Warn);
    private readonly TextBlock _other = Words("", 12, WorkshopTheme.Muted);
    private int? _within;
    private (int Column, int Row)? _refused;

    /// <summary>
    /// The picker on <paramref name="game"/>'s map (its places where that data has them), for <paramref name="pick"/>;
    /// <paramref name="pictureFile"/> finds the mod's own pictures of places.
    /// </summary>
    public WorldMapPicker(GameData game, MapPick pick, Func<string, string?>? pictureFile = null) : this(MapGround.Of(game, pictureFile), pick)
    {
    }

    /// <summary>The picker on a land, the game's own or a map of the mod, for <paramref name="pick"/>.</summary>
    public WorldMapPicker(MapGround ground, MapPick pick)
    {
        (_ground, _pick, _within) = (ground, pick, pick.Within);
        var places = ground.Shown;
        View = new WorldMapView(ground.Squares, places) { Marks = pick.Marks, Height = pick.Height, Start = pick.Looking };
        var tiles = ground.Tiles();
        if (pick is { Own: var (icon, own), Picked: var (column, row) })
        {
            tiles?.Stand(column, row, icon, own is null ? null : ground.PictureFile?.Invoke(own));
        }
        View.UseTiles(tiles);
        AutomationProperties.SetName(View, "The travel map. The arrow keys move over it, Enter picks the square, plus and minus zoom.");
        View.Show(pick.Picked, _within);
        View.Chosen += (c, r) => Choose(c, r);
        View.LookedChanged += Say;
        if (pick is { OnPicked: not null, Shaded: true })
        {
            View.Shade(Refused);
        }

        var find = new SearchPick([.. places.OrderBy(p => p.Name, StringComparer.CurrentCultureIgnoreCase).Select(p => new RecordsPage.HelpOption(p.Index.ToString(CultureInfo.InvariantCulture), p.Name))],
            "", "Go to a city or a place…", value =>
            {
                var place = places.First(p => p.Index == int.Parse(value, CultureInfo.InvariantCulture));
                View.Centre(place.X, place.Y);
            }, optional: true);
        ToolTip.SetTip(find, "Moves the map to a city or a place: type part of its name. It picks nothing.");
        Button Do(string words, string tip, Action click)
        {
            var button = WorkshopTheme.Ghost(new TextBlock { Text = words, FontSize = 13 });
            button.Padding = new Thickness(8, 2);
            button.Click += (_, _) => click();
            return Tips.Set(button, tip);
        }
        var buttons = new WrapPanel { Orientation = Orientation.Horizontal, Children = { find, Do("−", "Zooms the map out.", () => View.ZoomBy(1 / 1.4)), Do("+", "Zooms the map in.", () => View.ZoomBy(1.4)), Do("Whole map", "Shows the whole map.", View.ShowWhole) } };
        if (pick.Picked is not null || pick.OnPicked is not null)
        {
            buttons.Children.Add(Do("To the spot", "Moves the map back to the picked square.", () =>
            {
                if (View.Picked is { } picked)
                {
                    View.Centre(picked.Column, picked.Row);
                }
            }));
        }
        Content = new StackPanel
        {
            Spacing = 6,
            Children =
            {
                Words(pick.Hint ?? (pick.OnPicked is null ? HowToLook : HowTo), 11.5, WorkshopTheme.Muted),
                buttons,
                new Border { BorderBrush = B(WorkshopTheme.Line2), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(6), ClipToBounds = true, Child = View },
                _where,
                _said,
                // room for two lines, so that the form under the map does not jump as the pointer moves
                new Border { MinHeight = pick.OnPicked is null ? 0 : 34, Child = _other },
            },
        };
        Say();
    }

    /// <summary>The land it shows, by its code, for a form that is drawn anew; or null.</summary>
    public string? Land { get; init; }

    /// <summary>The map itself.</summary>
    public WorldMapView View { get; }

    /// <summary>The words under the map: the picked square with its warning, then the other square looked at or refused.</summary>
    public string Said => string.Join('\n', new[] { _where.Text, _said.Text, _other.Text }.Where(t => !string.IsNullOrEmpty(t)));

    /// <summary>Changes the circle round the picked square, and with it which squares may be picked.</summary>
    public void SetWithin(int within)
    {
        _within = within;
        View.Show(View.Picked, within);
        if (_pick is { OnPicked: not null, Shaded: true })
        {
            View.Shade(Refused);
        }
        Say();
    }

    /// <summary>Picks a square as a click on it does (the tests too): false, with the reason under the map, when it is refused.</summary>
    public bool Choose(int column, int row)
    {
        if (_pick.OnPicked is not { } picked)
        {
            return false;
        }
        var refused = _pick.Check(column, row).Problem is not null;
        _refused = refused ? (column, row) : null;
        if (!refused)
        {
            View.Show((column, row), _within);
            picked(column, row);
        }
        Say();
        return !refused;
    }

    private bool Refused(int column, int row) => _pick.Check(column, row).Problem is not null;

    // the picked square always stays named; any other square is said to be what it is: under the pointer (or the keys), or a refused click
    private void Say()
    {
        var picked = View.Picked;
        string Square((int Column, int Row) s) => $"{_ground.Words(s.Column, s.Row, s == _pick.Picked ? _pick.Standing : null)} (column {s.Column}, row {s.Row})";
        _where.Text = picked is { } p ? "Picked: " + Square(p) : _pick.OnPicked is null ? "" : _pick.NonePicked;
        _where.IsVisible = _where.Text.Length > 0;
        _said.Text = picked is { } at && _pick.OnPicked is not null && _pick.Check(at.Column, at.Row) is { } own
            ? own.Problem is { } wrong ? $"This square no longer fits: {wrong}." : own.Warning is { } known ? $"Know: {known}." : "" : "";
        // no empty line under the map when there is nothing to say
        _said.IsVisible = _said.Text.Length > 0;

        // the pointer resting on the square just clicked tells of the click
        var clicked = _refused is { } no && (View.Looked is not { } looked || looked == no);
        if ((clicked ? _refused : View.Looked) is not { } other || other == picked)
        {
            _other.Text = "";
            return;
        }
        var check = _pick.OnPicked is null ? SquareCheck.Good : _pick.Check(other.Column, other.Row);
        _other.Text = (clicked ? "Your click: " : "Under the pointer: ") + Square(other)
            + (check.Problem is { } problem ? $". Cannot be picked: {problem}.{(clicked && picked is not null ? " The place picked before stays." : "")}"
                : check.Warning is { } warning ? $". Know: {warning}." : "");
        _other.Foreground = B(clicked && check.Problem is not null ? WorkshopTheme.Bad : WorkshopTheme.Muted);
    }
}
