using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Darklands.Content.Maps;
using Darklands.Workshop.MapPicker;
using Darklands.Workshop.Shell;
using static Darklands.Workshop.CardsPage.CardsUi;

namespace Darklands.Workshop.Maps;

/// <summary>
/// The brushes of the page of maps, in a bar of two rows: how the brush in hand is held, and the lands as pictures, in the map's own tiles
/// where it has them and else in the game's. A sort of land with several letters has an arrow that keeps the brush to one of them.
/// </summary>
// Not in the original: the Workshop's page of maps.
internal sealed class BrushBar : UserControl
{
    // the pictures of the lands: a tile, a little smaller than it is made
    private const double PictureWidth = 48, PictureHeight = 36;

    private readonly BrushInHand _hand;
    private readonly TileLook? _look;
    private readonly Action _changed;
    private readonly WrapPanel _how = new() { Orientation = Orientation.Horizontal, ItemSpacing = 10, LineSpacing = 6 };
    private readonly WrapPanel _lands = new() { Orientation = Orientation.Horizontal, ItemSpacing = 2, LineSpacing = 4 };
    private readonly Dictionary<string, ToggleButton> _buttons = [];

    /// <summary>
    /// The bar for <paramref name="hand"/>; <paramref name="look"/>: the map's tiles, or null when the player's files cannot be read.
    /// <paramref name="changed"/> is called when the brush is another or held another way.
    /// </summary>
    public BrushBar(BrushInHand hand, TileLook? look, Action changed)
    {
        (_hand, _look, _changed) = (hand, look, changed);
        Content = new StackPanel { Spacing = 6, Children = { _how, _lands } };
        ShowLands();
        ShowHow();
        GiveKeyboardBack();
    }

    /// <summary>Takes a brush, or holds the one in hand another way, and shows it.</summary>
    public void Change(Action<BrushInHand> change)
    {
        var brush = _hand.Brush;
        change(_hand);
        if (_hand.Tool == PaintTool.Fill && !_hand.Brush.CanFill || _hand.Tool == PaintTool.Line && _hand.Brush.Kind is BrushKind.Square or BrushKind.Ground)
        {
            _hand.Tool = PaintTool.Brush;
        }
        foreach (var (key, button) in _buttons)
        {
            button.IsChecked = key == _hand.Brush.Key;
        }
        if (brush != _hand.Brush && _buttons[_hand.Brush.Key] is { } now)
        {
            now.BringIntoView();
        }
        ShowHow();
        _changed();
    }

    /// <summary>
    /// Takes up the very letter of a square, not only its sort: the brush keeps to that kind, as if it were chosen under the arrow.
    /// </summary>
    public void Take(char letter)
    {
        if (LandBrush.Of(letter) is not { } brush)
        {
            return;
        }
        if (brush.Letters.Length > 1 && _hand.AlwaysOf(brush) != letter)
        {
            _hand.Always[brush.Key] = letter;
            ShowLands();
        }
        Change(h => h.Brush = brush);
    }

    /// <summary>Something on the bar was chosen with the mouse: the keyboard is the map's again, where the arrows and B paint.</summary>
    public event Action? Chosen;

    // a button keeps the keyboard after a click, and the bar's buttons are made anew by some of them. (The list of kinds first: it closes
    // when the keyboard goes elsewhere)
    private void GiveKeyboardBack()
    {
        AddHandler(PointerReleasedEvent, (_, e) =>
        {
            if ((e.Source as Visual)?.FindAncestorOfType<Button>(includeSelf: true) is not { Flyout: not null })
            {
                Dispatcher.UIThread.Post(() => Chosen?.Invoke());
            }
        }, RoutingStrategies.Bubble, handledEventsToo: true);
    }

    /// <summary>The button of a brush (the tests).</summary>
    public ToggleButton ButtonOf(string key) => _buttons[key];

    // ---- how it is held ----

    private void ShowHow()
    {
        _how.Children.Clear();
        var brush = _hand.Brush;
        if (brush.Kind is BrushKind.Land or BrushKind.Way)
        {
            var tools = new List<(string, string)> { ("Brush", "Brush"), ("Line", "Line") };
            if (brush.CanFill)
            {
                tools.Add(("Fill", "Fill"));
            }
            _how.Children.Add(Tips.Set(Segmented(tools, _hand.Tool.ToString(), key => Change(h => h.Tool = Enum.Parse<PaintTool>(key)), out _),
                "Brush: paints as you drag. (B)\nLine: drag from one end to the other, or click from bend to bend; Esc ends it. (L)\n"
                + "Fill: a click fills the whole stretch of one land. (F)"));
        }
        if (brush.Kind == BrushKind.Ground)
        {
            _how.Children.Add(Tips.Set(Segmented([("down", "Put down"), ("away", "Take away")], _hand.TakesAway ? "away" : "down", key => Change(h => h.TakesAway = key == "away"), out _),
                "Puts town ground down beside a town, or takes it away: the land it was laid over comes back."));
        }
        if (brush.HasSize && _hand.Tool != PaintTool.Fill)
        {
            var sizes = Enumerable.Range(1, BrushInHand.MostSize).Select(n => n.ToString(System.Globalization.CultureInfo.InvariantCulture)).ToList();
            var wide = Words("Squares wide:", 12.5, WorkshopTheme.Muted, wrap: false);
            wide.VerticalAlignment = VerticalAlignment.Center;
            _how.Children.Add(Tips.Set(new StackPanel
            {
                Orientation = Orientation.Horizontal, Spacing = 6,
                Children = { wide, Segmented([.. sizes.Select(s => (s, s))], sizes[_hand.Size - 1], key => Change(h => h.Size = sizes.IndexOf(key) + 1), out _) },
            }, "How wide the brush is; the map shows the very squares it will paint. (N narrower, W wider; [ and ] too)"));
        }
        if (brush.Kind == BrushKind.Land && _hand.Tool != PaintTool.Fill && _hand.Size > 2)
        {
            Tick("Natural edge", _hand.Natural, on => Change(h => h.Natural = on),
                "The edge of what you paint has bays and points, as a coast or a wood has. Without it the brush is round.");
        }
        if (brush.Kind == BrushKind.Land && _hand.Tool != PaintTool.Fill)
        {
            Tick("Leave roads and rivers", _hand.SparesWays, on => Change(h => h.SparesWays = on),
                "The brush goes round roads, rivers small and great, fords and bridges. Without it it paints over them.");
        }

        void Tick(string words, bool on, Action<bool> set, string tip)
        {
            var tick = new CheckBox { Content = Words(words, 12.5, wrap: false), IsChecked = on, MinHeight = 0, Padding = new Thickness(5, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
            tick.IsCheckedChanged += (_, _) => set(tick.IsChecked == true);
            _how.Children.Add(Tips.Set(tick, tip));
        }
    }

    // ---- the lands ----

    private void ShowLands()
    {
        _lands.Children.Clear();
        _buttons.Clear();
        for (var i = 0; i < LandBrush.All.Count; i++)
        {
            var brush = LandBrush.All[i];
            var always = _hand.AlwaysOf(brush);
            var button = new ToggleButton
            {
                Content = new StackPanel
                {
                    Spacing = 1, Width = 62,
                    Children =
                    {
                        Picture(always ?? brush.Letters[0], brush.Mask),
                        new TextBlock { Text = brush.Words, FontSize = 10, HorizontalAlignment = HorizontalAlignment.Center },
                    },
                },
                IsChecked = brush == _hand.Brush, Padding = new Thickness(1, 3), CornerRadius = new CornerRadius(6), BorderThickness = new Thickness(0),
            };
            AutomationProperties.SetName(button, brush.Words);
            button.Click += (_, _) => Change(h => h.Brush = brush);
            Tips.Set(button, brush.Tip + (brush.Shortcut.Length > 0 ? $" ({brush.Shortcut})" : ""));
            _buttons[brush.Key] = button;
            _lands.Children.Add(brush.Letters.Length == 1 ? button : new Panel { Children = { button, Arrow(brush, always) } });
        }
    }

    // under the arrow in a brush's corner: go on with the letter that is there, or always the one chosen
    private Button Arrow(LandBrush brush, char? always)
    {
        var arrow = WorkshopTheme.Ghost(WorkshopIcons.Make("chevron-down", 11), $"{brush.Words} come in {brush.Letters.Length} kinds. The brush goes on with the kind it begins on or beside; "
            + "here you can keep it to one.");
        AutomationProperties.SetName(arrow, $"The kinds of {brush.Words}");
        (arrow.Padding, arrow.Margin, arrow.Background) = (new Thickness(2), new Thickness(0, 3, 6, 0), new SolidColorBrush(Colors.Black, 0.6));
        (arrow.HorizontalAlignment, arrow.VerticalAlignment, arrow.CornerRadius) = (HorizontalAlignment.Right, VerticalAlignment.Top, new CornerRadius(3));
        var menu = new MenuFlyout();
        void Item(char? letter, string words)
        {
            var item = new MenuItem
            {
                Header = words, ToggleType = MenuItemToggleType.Radio, IsChecked = letter == always,
                Icon = letter is { } shown ? Picture(shown, brush.Mask, 24, 18) : null,
            };
            item.Click += (_, _) =>
            {
                if (letter is { } chosen)
                {
                    _hand.Always[brush.Key] = chosen;
                }
                else
                {
                    _hand.Always.Remove(brush.Key);
                }
                ShowLands();
                Change(h => h.Brush = brush);
            };
            menu.Items.Add(item);
        }
        Item(null, "Go on with the kind that is there");
        foreach (var letter in brush.Letters)
        {
            Item(letter, "Always " + LandBrush.LetterWords(letter));
        }
        menu.Closed += (_, _) => Chosen?.Invoke();
        arrow.Flyout = menu;
        return arrow;
    }

    // a land as the map draws it; its colour where the player's files cannot be read
    private Control Picture(char letter, int mask, double width = PictureWidth, double height = PictureHeight)
    {
        var code = MapTerrain.CodeOf(letter);
        if (_look is null)
        {
            return new Border { Width = width, Height = height, CornerRadius = new CornerRadius(3), Background = B(Color.FromUInt32(WorldMapView.Colour(code))) };
        }
        var picture = new Image { Source = Bitmap(_look.On(code, mask, pale: false)), Width = width, Height = height, Stretch = Stretch.Fill };
        RenderOptions.SetBitmapInterpolationMode(picture, Avalonia.Media.Imaging.BitmapInterpolationMode.HighQuality);
        return picture;
    }
}
