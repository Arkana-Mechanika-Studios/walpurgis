using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Darklands.Simulation.Maps;
using Darklands.Simulation.Overland;
using Darklands.Workshop.CardEditor;
using Darklands.Workshop.MapPicker;
using Darklands.Workshop.RecordsPage;
using Darklands.Workshop.Shell;
using static Darklands.Workshop.CardsPage.CardsUi;

namespace Darklands.Workshop.Maps;

/// <summary>
/// Asks where a border leads: the other land as a chip, where there are more than one, and its map, on which the square is clicked. It stands
/// in the place of the page's map while it is open.
/// </summary>
// Not in the original: the Workshop's page of maps.
internal sealed class BorderOtherSide : UserControl
{
    private readonly RecordsProject _project;
    private readonly string _from;
    private readonly OwnBorder? _border;
    private readonly ContentControl _map = new();
    private readonly Button _use = WorkshopTheme.Primary(new TextBlock { Text = "The border leads here" });
    private readonly WrapPanel _chips = new() { ItemSpacing = 6, LineSpacing = 6 };
    private (string Land, (int Column, int Row) At)? _picked;

    /// <summary>The form.</summary>
    /// <param name="project">The mod.</param>
    /// <param name="from">The map the border is on, by its code.</param>
    /// <param name="at">Its square in words: "woods, near Seaham".</param>
    /// <param name="border">The border that is to lead elsewhere, or null: it is a new one.</param>
    /// <param name="done">Gets the land and the square.</param>
    /// <param name="cancel">Nothing is to be changed.</param>
    public BorderOtherSide(RecordsProject project, string from, string at, OwnBorder? border, Action<string, (int Column, int Row)> done, Action cancel)
    {
        (_project, _from, _border) = (project, from, border);
        Lands = LandsBeyond(project, from);
        _use.Click += (_, _) =>
        {
            if (_picked is var (land, square))
            {
                done(land, square);
            }
        };
        var stop = WorkshopTheme.Outline(new TextBlock { Text = "Cancel" });
        Tips.Set(stop, "Goes back; nothing is changed. (Esc)");
        stop.Click += (_, _) => cancel();
        KeyDown += (_, e) =>
        {
            if (e.Key == Key.Escape && !e.Handled)
            {
                e.Handled = true;
                cancel();
            }
        };
        var words = new StackPanel
        {
            Spacing = 8,
            Children =
            {
                new TextBlock { Text = "Where does the border lead?", FontSize = 20, FontWeight = FontWeight.SemiBold },
                Words($"On this side it is {at}. Click the square on the other side: who crosses comes out beside it, and from there the party can cross back.",
                    13.5),
                _chips,
            },
        };
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Children = { _use, stop }, Margin = new Thickness(0, 10, 0, 0) };
        DockPanel.SetDock(words, Dock.Top);
        DockPanel.SetDock(buttons, Dock.Bottom);
        Content = new DockPanel { Margin = new Thickness(20, 16), Children = { words, buttons, _map } };
        // the map takes what room there is
        _map.SizeChanged += (_, _) => Fit();
        var first = border is not null && Lands.Any(l => l.Id == border.Beyond) ? border.Beyond : Lands[0].Id;
        ShowLand(first);
    }

    /// <summary>The lands it may lead to, by code and name: the game's own first.</summary>
    public IReadOnlyList<(string Id, string Name)> Lands { get; }

    /// <summary>The land whose map is shown.</summary>
    public string Land { get; private set; } = PlaceLand.Home;

    /// <summary>The map on which the square is picked, or null: the land cannot be read.</summary>
    public WorldMapPicker? Map { get; private set; }

    /// <summary>The button that takes the square picked (the tests press it).</summary>
    public Button Use => _use;

    /// <summary>The lands a border of a map may lead to: the game's own, and the mod's other maps whose land can be read.</summary>
    public static IReadOnlyList<(string Id, string Name)> LandsBeyond(RecordsProject project, string from) =>
        [(PlaceLand.Home, PlaceLand.HomeName), .. project.Maps.Where(m => m.Id != from && m.Ground is not null).Select(m => (m.Id, m.Name))];

    /// <summary>
    /// What is said of a square of <paramref name="ground"/> as one side of a border; <paramref name="others"/> are the other borders there.
    /// </summary>
    public static SquareCheck Check(MapGround ground, int column, int row, IReadOnlySet<(int Column, int Row)> others) =>
        others.Contains((column, row)) ? new("another border is there", null)
        : BorderSquare.WhyNot(ground.Squares, column, row, others) is { } why ? new("it is " + why, null)
        : ground.Squares.WayTo(column, row) switch
        {
            SquareWay.None => new(null, "no town can be reached on foot from there"),
            SquareWay.OnFoot => SquareCheck.Good,
            _ => new(null, "it is on an island, which the party leaves by ship only"),
        };

    /// <summary>Shows the map of another land (a click on its chip, and the tests).</summary>
    public void ShowLand(string land)
    {
        Land = land;
        _chips.Children.Clear();
        _chips.IsVisible = Lands.Count > 1;
        foreach (var (id, name) in Lands)
        {
            var chip = new ToggleButton
            {
                Content = name, IsChecked = id == land, Padding = new Thickness(10, 4), CornerRadius = new CornerRadius(10), FontSize = 13,
                Background = id == land ? B(WorkshopTheme.AccentSoft) : Brushes.Transparent,
            };
            chip.Click += (_, _) => ShowLand(id);
            _chips.Children.Add(Tips.Set(chip, id == PlaceLand.Home ? "The border leads into the game's own lands." : $"The border leads to {name}, another map of this mod."));
        }
        // (a square picked on another land is none on this one)
        _picked = _border is { BeyondAt: { } now } border && border.Beyond == land ? (land, now) : null;
        _use.IsEnabled = false;
        if (_project.GroundOf(land) is not { } ground)
        {
            Map = null;
            _map.Content = Words("This land cannot be shown: its files have mistakes.", 13.5, WorkshopTheme.Warn);
            return;
        }
        var others = OwnBorder.SquaresOn(_project.Maps, land, _project.Id, but: _border);
        Map = new WorldMapPicker(ground, new MapPick
        {
            Picked = _picked?.At,
            Check = (column, row) => Check(ground, column, row, others),
            OnPicked = (column, row) =>
            {
                _picked = (land, (column, row));
                _use.IsEnabled = true;
            },
            Marks = [.. others.Select(s => new MapMark(s.Column, s.Row, Colors.White, Filled: false))],
            Looking = _picked is var (_, at) ? (at.Column, at.Row, WorldMapView.Near) : null,
            Hint = "Drag the map to move it, turn the wheel to zoom, click the square. Dark squares cannot be picked." + (others.Count > 0 ? " Outlined in white: other borders." : ""),
        });
        AutomationProperties.SetName(Map.View, "The map of the land beyond. The arrow keys move over it, Enter picks the square, plus and minus zoom.");
        _map.Content = Map;
        Fit();
        Map.View.AttachedToVisualTree += (_, _) => Map?.View.Focus();
    }

    // the picker's own rows stand over and under its map
    private void Fit()
    {
        const double Rows = 150;
        if (Map is not null && _map.Bounds.Height > 0)
        {
            Map.View.Height = Math.Max(180, _map.Bounds.Height - Rows);
        }
    }
}
