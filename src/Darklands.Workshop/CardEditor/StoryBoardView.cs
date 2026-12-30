using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Controls.Shapes;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.VisualTree;
using Darklands.Workshop.Shell;
using static Darklands.Workshop.CardsPage.CardsUi;

namespace Darklands.Workshop.CardEditor;

/// <summary>What the storyboard asks of the card editor when the modder clicks, drags and drops on it.</summary>
internal interface IBoardActions
{
    /// <summary>Opens a page in the drawer (a click on its box).</summary>
    void Open(string page);

    /// <summary>Closes the drawer (a click on the empty board).</summary>
    void Deselect();

    /// <summary>Makes a way out (a row's handle) lead to the page <paramref name="page"/> of the card; returns why it was refused, or null.</summary>
    string? Link(BoardRow row, string page);

    /// <summary>Makes a way out lead to a new page of text put at (x, y) on the board; returns why it was refused, or null.</summary>
    string? LinkToNewPage(BoardRow row, double x, double y);

    /// <summary>Puts a box where the modder dropped it (kept beside the mod).</summary>
    void MoveBox(string key, double x, double y);

    /// <summary>Adds a page of a kind (the bar at the foot of the board), at (x, y) on the board.</summary>
    string? AddPage(string kind, double x, double y);
}

/// <summary>Where the board is looking: its zoom and where its top left corner is, kept while the editor is open.</summary>
internal sealed class BoardViewState
{
    /// <summary>The zoom (1 is 100%).</summary>
    public double Scale { get; set; } = 1;

    /// <summary>Where the board's origin is on the screen.</summary>
    public Vector Offset { get; set; }

    /// <summary>The view was set (by the modder, or by Fit): else the board fits the card the first time it is shown.</summary>
    public bool Set { get; set; }
}

/// <summary>
/// A card's storyboard drawn (the card editor's board): a box per page with its coloured tag, title, whole text and one labelled row
/// per way out, each row with its own handle on the box's right edge. An arrow runs from a row's handle to the box it leads to; a way
/// out of the card is a pill in its row, never an arrow. Dragging a handle onto a box makes the row lead there, onto empty board
/// makes a new linked page (a blue dashed line follows the pointer, the box under it is lit, Esc cancels). Boxes are moved by
/// dragging them, the board is panned by dragging its empty part and zoomed with Ctrl and the wheel, − + and Fit; a small map shows
/// where the view is. Pages are added from the bar at the foot (dragged onto the board, or clicked). A click on a box opens it.
/// </summary>
// Not in the original: the Workshop's card editor.
internal sealed class StoryBoardView : UserControl
{
    private const double HandleSize = 14;
    private const double MinScale = 0.3, MaxScale = 1.6;

    private readonly StoryBoardLayout _layout;
    private readonly IBoardActions _actions;
    private readonly BoardViewState _view;
    private readonly string? _selected;

    // the board is the story map of the mod's cards: boxes are cards and ways in, a card opens by Open or a double click, no page is added
    private readonly bool _map;

    // the selected box is brought into view once the board has a size (a page opened from outside the board)
    private readonly bool _reveal;

    // the board's own coordinates: boxes and arrows are placed in them, the transform below is the zoom and pan
    private readonly Canvas _world = new() { Width = 100000, Height = 100000, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top, RenderTransformOrigin = RelativePoint.TopLeft };
    private readonly Border _frame = new() { ClipToBounds = true, Background = B(WorkshopTheme.Bg) };
    private readonly Grid _over = new();
    private readonly Canvas _ghost = new() { IsHitTestVisible = false };
    private readonly Arrows _arrows;
    private readonly TextBlock _percent = new() { FontSize = 12.5, Foreground = B(WorkshopTheme.Text), VerticalAlignment = VerticalAlignment.Center, MinWidth = 40, TextAlignment = TextAlignment.Center };
    private readonly Canvas _mini = new() { Width = MiniWidth, Height = MiniHeight };
    private const double MiniWidth = 170, MiniHeight = 104;

    // where each box is now (a box being dragged moves), the box controls, and what moves with each box (the box, its Start marker)
    private readonly Dictionary<string, Point> _at = new(StringComparer.Ordinal);
    private readonly Dictionary<string, Border> _boxes = new(StringComparer.Ordinal);
    private readonly Dictionary<string, List<(Control Control, Point Offset)>> _parts = new(StringComparer.Ordinal);
    // (by the row itself: on the story map two cards that lead to the same one have rows that say the same)
    private readonly Dictionary<BoardRow, (Border Handle, Border Row)> _rows = new(ReferenceEqualityComparer.Instance);

    // the drag under way: a handle, a palette page, a box, the board itself, the small map; null when none
    private Drag? _drag;
    private string? _lit;
    private IPointer? _captured;
    private Grid _root = new();

    // a control pinned at the top left of the board, over it (the card's picture tile); the boards starts to its right
    private readonly Control? _pinned;

    /// <summary>The room the pinned tile takes at the board's left (its width and margins), where the first view starts.</summary>
    private double Inset => _pinned is null ? 0 : 216;

    private abstract record Drag(Point Start);

    private sealed record HandleDrag(Point Start, BoardRow Row) : Drag(Start);

    private sealed record PaletteDrag(Point Start, string Kind) : Drag(Start);

    private sealed record BoxDrag(Point Start, string Key, Point Origin) : Drag(Start)
    {
        public bool Moved { get; set; }

        // on the story map: the press was on the box's Open button, or was the second press of a double click
        public bool Opens { get; init; }
    }

    private sealed record PanDrag(Point Start, Vector Origin) : Drag(Start)
    {
        public bool Moved { get; set; }
    }

    private sealed record MiniDrag(Point Start) : Drag(Start);

    /// <summary>The storyboard of <paramref name="layout"/>, <paramref name="selected"/> marked.</summary>
    /// <param name="layout">The laid-out board.</param>
    /// <param name="selected">The key of the page open in the drawer, or null.</param>
    /// <param name="marks">The level of the worst problem of each page, by its key.</param>
    /// <param name="actions">What clicks, drags and drops do.</param>
    /// <param name="view">Where the board looks (kept by the editor between redraws).</param>
    /// <param name="reveal">Bring the selected box into view if it is not.</param>
    /// <param name="pinned">A control kept over the board's top left (the card's picture tile).</param>
    /// <param name="map">The story map: its boxes are the mod's cards (Open, double click), no page can be added and no way made.</param>
    public StoryBoardView(StoryBoardLayout layout, string? selected, IReadOnlyDictionary<string, MessageLevel> marks, IBoardActions actions, BoardViewState view, bool reveal = false, Control? pinned = null, bool map = false)
    {
        _map = map;
        _pinned = pinned;
        _reveal = reveal && selected is not null;
        _layout = layout;
        _actions = actions;
        _view = view;
        _selected = selected;
        Focusable = true;
        foreach (var box in layout.Boxes)
        {
            _at[box.Key] = new Point(box.X, box.Y);
        }
        _arrows = new Arrows(this) { Width = 30000, Height = 30000, IsHitTestVisible = false };
        _world.Children.Add(_arrows);
        foreach (var box in layout.Boxes)
        {
            Place(box.Key, Box(box, box.Key == selected, marks.GetValueOrDefault(box.Key, MessageLevel.Quiet)), new Point(0, 0));
        }
        if (layout.Boxes.FirstOrDefault(b => b.IsStart) is { } first)
        {
            Place(first.Key, Start(layout.StartWords), new Point(0, -42));
        }
        _frame.Child = _world;
        _root.Children.Add(_frame);
        _root.Children.Add(Overlays());
        _root.Children.Add(_ghost);
        Content = _root;

        // the pointer is followed at the board as a whole (a handle, a box, the bare board, the bar's chips)
        _root.PointerPressed += Pressed;
        _root.PointerMoved += Moved;
        _root.PointerReleased += Released;
        _root.PointerCaptureLost += (_, _) => Cancel();
        _root.PointerWheelChanged += Wheel;
        KeyDown += (_, e) =>
        {
            if (e.Key == Key.Escape && _drag is not null)
            {
                Cancel();
                e.Handled = true;
            }
        };
        _frame.SizeChanged += (_, _) => Sized();
        ApplyView();
    }

    /// <summary>The key of the box being lit as the place a dragged handle would lead to (the tests), or null.</summary>
    internal string? Lit => _lit;

    // ---- the pieces of the board ----

    // a control placed in the board's own coordinates, relative to a box, moving with it
    private void Place(string key, Control control, Point offset)
    {
        if (!_parts.TryGetValue(key, out var parts))
        {
            parts = [];
            _parts[key] = parts;
        }
        parts.Add((control, offset));
        var at = _at[key];
        Canvas.SetLeft(control, at.X + offset.X);
        Canvas.SetTop(control, at.Y + offset.Y);
        _world.Children.Add(control);
    }

    internal static Color KindColour(BoardKind kind) => kind switch
    {
        BoardKind.Text => WorkshopTheme.Info,
        BoardKind.Choices => WorkshopTheme.Accent,
        BoardKind.Entrance => WorkshopTheme.Ok,
        BoardKind.NewCard => WorkshopTheme.Info,
        BoardKind.Replaces => WorkshopTheme.Accent,
        BoardKind.If => Color.Parse("#a98be0"),
        BoardKind.Test => Color.Parse("#7cc493"),
        BoardKind.Chance => Color.Parse("#e0915a"),
        BoardKind.Dungeon => Color.Parse("#c98a6b"),
        _ => WorkshopTheme.Bad,
    };

    // the coloured tag of a kind of page
    internal static Border KindTag(string words, Color colour) => new()
    {
        Background = B(Color.FromArgb(0x29, colour.R, colour.G, colour.B)),
        CornerRadius = new CornerRadius(5),
        Padding = new Thickness(7, 1),
        VerticalAlignment = VerticalAlignment.Center,
        Child = new TextBlock { Text = words.ToUpperInvariant(), FontSize = 10.5, FontWeight = FontWeight.Bold, Foreground = B(colour) },
    };

    // the green marker over the card's first page
    private static Control Start(string words)
    {
        var marker = new Border
        {
            Background = B(Color.FromArgb(0x24, WorkshopTheme.Ok.R, WorkshopTheme.Ok.G, WorkshopTheme.Ok.B)),
            BorderBrush = B(Color.FromArgb(0x73, WorkshopTheme.Ok.R, WorkshopTheme.Ok.G, WorkshopTheme.Ok.B)),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(16),
            Padding = new Thickness(12, 5),
            Child = new TextBlock { Text = "▶ " + words, FontSize = 12.5, FontWeight = FontWeight.Medium, Foreground = B(Color.Parse("#9fd4ad")) },
        };
        return Tips.Set(marker, "Where the card starts: its first page. The party is shown this page first. Make another page the first from its drawer (\"Start the card here\").");
    }

    // a page's box
    private Border Box(BoardBox box, bool selected, MessageLevel mark)
    {
        var colour = KindColour(box.Kind);
        var head = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Margin = new Thickness(12, 8, 12, 4) };
        head.Children.Add(KindTag(box.Tag, colour));
        head.Children.Add(new TextBlock
        {
            Text = box.Title,
            FontSize = 13.5,
            FontWeight = FontWeight.SemiBold,
            TextTrimming = TextTrimming.CharacterEllipsis,
            MaxWidth = box.Width - 110,
            VerticalAlignment = VerticalAlignment.Center,
        });
        if (mark is MessageLevel.Mistake or MessageLevel.Warning or MessageLevel.Note)
        {
            head.Children.Add(ShellUi.LevelMark(mark, 13));
        }
        var body = new StackPanel { Children = { head } };
        if (box.Picture is Control picture)
        {
            body.Children.Add(new Border { Margin = new Thickness(12, 2, 12, 8), CornerRadius = new CornerRadius(4), ClipToBounds = true, HorizontalAlignment = HorizontalAlignment.Left, Child = picture });
        }
        if (box.Question is { } question)
        {
            body.Children.Add(new TextBlock
            {
                Text = question,
                FontSize = 12,
                Foreground = B(WorkshopTheme.Muted),
                TextWrapping = TextWrapping.Wrap,
                MaxLines = 2,
                TextTrimming = TextTrimming.CharacterEllipsis,
                Margin = new Thickness(12, 0, 12, 6),
            });
        }
        if (box.Text is { Length: > 0 } text)
        {
            body.Children.Add(new TextBlock
            {
                Text = text,
                FontSize = 12.5,
                LineHeight = 18,
                Foreground = B(Color.Parse("#cfd0d4")),
                TextWrapping = TextWrapping.Wrap,
                MaxLines = StoryBoard.TextLines,
                TextTrimming = TextTrimming.CharacterEllipsis,
                Margin = new Thickness(12, 2, 12, 8),
            });
        }
        if (box.Rows.Count > 0)
        {
            var rows = new StackPanel { Margin = new Thickness(0, 4) };
            foreach (var row in box.Rows)
            {
                rows.Children.Add(Row(box, row, selected));
            }
            body.Children.Add(new Border { BorderBrush = B(WorkshopTheme.Line), BorderThickness = new Thickness(0, 1, 0, 0), Child = rows });
        }
        if (_map && box.Picture is not null || _map && box.Kind is BoardKind.NewCard or BoardKind.Replaces)
        {
            body.Children.Add(OpenButton(box));
        }
        var border = new Border
        {
            Width = box.Width,
            Background = B(WorkshopTheme.Surface),
            BorderBrush = B(selected ? WorkshopTheme.Accent : WorkshopTheme.Line2),
            BorderThickness = new Thickness(selected ? 2 : 1),
            CornerRadius = new CornerRadius(10),
            BoxShadow = BoxShadows.Parse("0 4 14 0 #59000000"),
            Child = body,
            Tag = box.Key,
        };
        _boxes[box.Key] = border;
        if (_map)
        {
            return Tips.Set(border, box.Kind == BoardKind.Entrance
                ? "A way into the mod's cards: a place on the game's menus, the road or spots on the map. Each row is a line, an encounter or a spot; its arrow leads to the card it starts. Drag to move it."
                : $"Card {box.Id}: {box.Tag.ToLowerInvariant()}. Double-click it, or press Open, to see its pages as a storyboard. Drag to move it. An arrow leaves a row for each other card it leads to.");
        }
        return Tips.Set(border, $"The page “{box.Id}”: {box.Tag.ToLowerInvariant()}. Click to open it at the right and change it. Drag to move it. Let go of a handle ● on it to make that way lead here.");
    }

    // the "Open" button at the foot of a card's box on the story map (a press on it opens the card, the board sees it as a press on the box)
    private static Control OpenButton(BoardBox box)
    {
        var open = new Border
        {
            Background = B(Color.FromArgb(0x29, WorkshopTheme.Accent.R, WorkshopTheme.Accent.G, WorkshopTheme.Accent.B)),
            BorderBrush = B(WorkshopTheme.Accent),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(7),
            Padding = new Thickness(14, 3),
            Margin = new Thickness(12, 4, 12, 8),
            HorizontalAlignment = HorizontalAlignment.Right,
            Cursor = new Cursor(StandardCursorType.Hand),
            Tag = new OpenMark(box.Key),
            Child = new TextBlock { Text = "Open ▸", FontSize = 12.5, FontWeight = FontWeight.SemiBold, Foreground = B(WorkshopTheme.Accent) },
        };
        return Tips.Set(open, $"Opens card {box.Id} as its storyboard, with its pages. (A double click on the box does the same.)");
    }

    // one way out: its words (a choice's with its condition in short grey words), its pill when it leaves the card, its handle
    private Border Row(BoardBox box, BoardRow row, bool selected)
    {
        var label = new TextBlock
        {
            FontSize = 12.5,
            TextTrimming = TextTrimming.CharacterEllipsis,
            VerticalAlignment = VerticalAlignment.Center,
            Foreground = B(row.Sub ? WorkshopTheme.Helper : WorkshopTheme.Text),
        };
        // (its whole words, where the box cuts them off)
        ToolTip.SetTip(label, row.Label);
        label.Inlines!.Add(new Run(row.Label));
        if (row.Condition is { Length: > 0 } condition)
        {
            label.Inlines.Add(new Run("  " + condition) { FontSize = 11.5, Foreground = B(WorkshopTheme.Helper) });
        }
        var line = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), Margin = new Thickness(row.Sub ? 26 : 12, 0, 22, 0), MinHeight = 26 };
        line.Children.Add(label);
        if (row.Pill is { } pill)
        {
            var bad = row.Broken;
            var tint = bad ? WorkshopTheme.Bad : WorkshopTheme.Muted;
            var chip = new Border
            {
                Background = B(bad ? Color.FromArgb(0x24, WorkshopTheme.Bad.R, WorkshopTheme.Bad.G, WorkshopTheme.Bad.B) : WorkshopTheme.Raised),
                BorderBrush = B(bad ? WorkshopTheme.Bad : WorkshopTheme.Line2),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(10),
                Padding = new Thickness(8, 0),
                Margin = new Thickness(8, 0, 0, 0),
                VerticalAlignment = VerticalAlignment.Center,
                Child = new TextBlock { Text = pill, FontSize = 12, Foreground = B(tint) },
            };
            Grid.SetColumn(chip, 1);
            line.Children.Add(chip);
        }
        var linked = row.LinkTo is not null;
        var handle = new Border
        {
            Width = HandleSize,
            Height = HandleSize,
            CornerRadius = new CornerRadius(HandleSize / 2),
            Background = B(linked ? (selected ? WorkshopTheme.Accent : Color.Parse("#8b8e95")) : WorkshopTheme.Bg),
            BorderBrush = B(selected && linked ? WorkshopTheme.Accent : row.Broken ? WorkshopTheme.Bad : Color.Parse("#8b8e95")),
            BorderThickness = new Thickness(2),
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, -HandleSize / 2, 0),
            Cursor = new Cursor(StandardCursorType.Cross),
            Tag = row,
        };
        ToolTip.SetTip(handle, HandleTip(row));
        var holder = new Grid { Background = Brushes.Transparent, Children = { line, handle } };
        var wrap = new Border { Child = holder, CornerRadius = new CornerRadius(2) };
        _rows[row] = (handle, wrap);
        return wrap;
    }

    // what a handle says when hovered: which way it is, where it leads now, what dragging does
    private string HandleTip(BoardRow row)
    {
        if (_map)
        {
            return $"{(row.LinkTo is not null ? "This way leads to the card its arrow ends at" : "This way leaves the mod's cards")}. To change where it leads, open the card and its page.";
        }
        var way = row.Option is int o ? $"Choice {(o + 1).ToString(System.Globalization.CultureInfo.InvariantCulture)}{(row.Sub ? ", " + row.Label : "")}" : $"“{row.Label}”";
        var now = row.LinkTo is not null ? $"the page “{row.Target.Page}”" : row.Pill is { } pill && row.Implied ? pill : CardWords.Target(row.Target);
        return $"{way} leads to {now}. Drag from here onto a box to lead there, or onto the empty board to make a new page there. To leave the card instead, open the page and pick where it leads.";
    }

    // the controls over the board: the bar of pages to add (left), the small map and the zoom (right)
    private Control Overlays()
    {
        var bar = new WrapPanel { Orientation = Orientation.Horizontal };
        bar.Children.Add(new TextBlock { Text = "Add a page — drag onto the board:", FontSize = 12.5, Foreground = B(WorkshopTheme.Muted), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 10, 0) });
        foreach (var (kind, words, colour, tip) in PaletteKinds)
        {
            var chip = new Border
            {
                Background = B(WorkshopTheme.Raised),
                BorderBrush = B(WorkshopTheme.Line2),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(7),
                Padding = new Thickness(10, 0),
                Height = 28,
                Margin = new Thickness(0, 1, 6, 1),
                Cursor = new Cursor(StandardCursorType.Hand),
                Tag = new PaletteKind(kind),
                Child = new StackPanel
                {
                    Orientation = Orientation.Horizontal,
                    Spacing = 6,
                    Children =
                    {
                        new Border { Width = 9, Height = 9, CornerRadius = new CornerRadius(2), Background = B(colour), VerticalAlignment = VerticalAlignment.Center },
                        new TextBlock { Text = words, FontSize = 12.5, FontWeight = FontWeight.Medium, VerticalAlignment = VerticalAlignment.Center },
                    },
                },
            };
            ToolTip.SetTip(chip, $"{tip} Drag it onto the board to put it there, or click to add it.");
            bar.Children.Add(chip);
        }
        var palette = new Border
        {
            Background = B(WorkshopTheme.Surface),
            BorderBrush = B(WorkshopTheme.Line2),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(10),
            Padding = new Thickness(10, 7),
            Margin = new Thickness(14),
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Bottom,
            Child = bar,
            IsVisible = !_map,
        };

        Button Zoom(string words, string tip, Action click)
        {
            var button = WorkshopTheme.Ghost(new TextBlock { Text = words, FontSize = 13 });
            button.Padding = new Thickness(8, 2);
            button.Click += (_, _) => click();
            return Tips.Set(button, tip);
        }
        var zoom = new Border
        {
            Background = B(WorkshopTheme.Surface),
            BorderBrush = B(WorkshopTheme.Line2),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(9),
            Padding = new Thickness(4),
            Child = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Children =
                {
                    Zoom("−", "Zooms the board out. (Ctrl and the mouse wheel zoom too.)", () => ZoomBy(1 / 1.2)),
                    _percent,
                    Zoom("+", "Zooms the board in.", () => ZoomBy(1.2)),
                    Zoom("Fit", "Zooms and moves the board so the whole card is in view.", () => Fit()),
                },
            },
        };
        var mini = new Border
        {
            Background = B(Color.FromArgb(0xEB, WorkshopTheme.Surface.R, WorkshopTheme.Surface.G, WorkshopTheme.Surface.B)),
            BorderBrush = B(WorkshopTheme.Line2),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(8),
            Child = _mini,
            Cursor = new Cursor(StandardCursorType.Hand),
            Tag = new MiniMap(),
        };
        ToolTip.SetTip(mini, "The whole card, small. The gold frame is what you see now: click or drag here to move the view.");
        var right = new StackPanel { Spacing = 8, Margin = new Thickness(14), HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Bottom, Children = { mini, zoom } };
        // the bar takes what room the small map and the zoom leave (it wraps when the drawer narrows the board)
        _over.ColumnDefinitions = new ColumnDefinitions("*,Auto");
        Grid.SetColumn(right, 1);
        _over.Children.Add(palette);
        _over.Children.Add(right);
        if (_pinned is not null)
        {
            _pinned.HorizontalAlignment = HorizontalAlignment.Left;
            _pinned.VerticalAlignment = VerticalAlignment.Top;
            _pinned.Margin = new Thickness(16, 14, 0, 0);
            Grid.SetColumnSpan(_pinned, 2);
            _over.Children.Add(_pinned);
        }
        return _over;
    }

    private sealed record PaletteKind(string Kind);

    private sealed record MiniMap;

    // the Open button of a card's box on the story map
    private sealed record OpenMark(string Key);

    // the kinds of page the bar adds: its words, the colour of the square, what it is
    private static readonly (string Kind, string Words, Color Colour, string Tip)[] PaletteKinds =
    [
        ("text", "Text", WorkshopTheme.Info, "A page of text: the player reads it, then the card goes on."),
        ("options", "Choices", WorkshopTheme.Accent, "A page of text with choices the player picks from."),
        ("if", "If…", Color.Parse("#a98be0"), "A page that asks a condition, no text: one way if it holds, else the other."),
        ("test", "Skill test", Color.Parse("#7cc493"), "A skill or attribute test, no text: one way if it passes, else the other."),
        ("chance", "Chance", Color.Parse("#e0915a"), "A roll of the dice, no text: one way by chance, else the other."),
        ("battle", "Battle", WorkshopTheme.Bad, "A fight, then the page of its result: won, beaten."),
        ("dungeon", "Dungeon", Color.Parse("#c98a6b"), "A castle or a mine of several floors to go through, then the page of how the party came out."),
    ];

    // ---- zoom and pan ----

    // the board as the view says: the zoom and where the origin is, the percentage, the small map
    private void ApplyView()
    {
        _world.RenderTransform = new MatrixTransform(Matrix.CreateScale(_view.Scale, _view.Scale) * Matrix.CreateTranslation(_view.Offset.X, _view.Offset.Y));
        _percent.Text = ((int)Math.Round(_view.Scale * 100)).ToString(System.Globalization.CultureInfo.InvariantCulture) + "%";
        DrawMini();
    }

    // the first time the board has a size: the view of a card never looked at is Fit
    private void Sized()
    {
        if (_frame.Bounds.Width <= 0)
        {
            return;
        }
        if (!_view.Set)
        {
            // once the boxes have their sizes
            Avalonia.Threading.Dispatcher.UIThread.Post(() =>
            {
                Fit(whole: false);
                Reveal();
            }, Avalonia.Threading.DispatcherPriority.Loaded);
        }
        else
        {
            Avalonia.Threading.Dispatcher.UIThread.Post(ClearTile, Avalonia.Threading.DispatcherPriority.Loaded);
            if (_reveal)
            {
                Avalonia.Threading.Dispatcher.UIThread.Post(Reveal, Avalonia.Threading.DispatcherPriority.Loaded);
            }
            DrawMini();
        }
    }

    // the least move to the right (moved up or down by <moveY>) that keeps every box at the height of the picture tile off it;
    //   negative infinity when none is at that height
    private double TileFloor(double moveY)
    {
        if (PinnedArea is not { } tile)
        {
            return double.NegativeInfinity;
        }
        var band = BoxesInFrame().Values.Where(r => r.Top + moveY < tile.Bottom && r.Bottom + moveY > 0).ToList();
        return band.Count == 0 ? double.NegativeInfinity : tile.Right + 8 - band.Min(r => r.Left);
    }

    // a board shown with its view kept (the card was looked at before, or its saved layout puts a box where the tile is): the view
    //   is moved right once, just enough that no box is under the tile
    private void ClearTile()
    {
        if (TileFloor(0) is var shift and > 0)
        {
            _view.Offset += new Vector(shift, 0);
            _view.Set = true;
            ApplyView();
        }
    }

    // the selected box put in view: moved just enough that it is whole in the frame (as far as it fits)
    private void Reveal()
    {
        if (!_reveal || _selected is null || !_boxes.TryGetValue(_selected, out var box) || _frame.Bounds.Width <= 0)
        {
            return;
        }
        var at = _at[_selected];
        var size = box.Bounds.Width > 0 ? box.Bounds.Size : new Size(box.Width, _layout.Box(_selected)!.Height);
        var (vw, vh) = (_frame.Bounds.Width, _frame.Bounds.Height - 70);
        var (left, top) = (at.X * _view.Scale + _view.Offset.X, at.Y * _view.Scale + _view.Offset.Y);
        var (right, bottom) = (left + size.Width * _view.Scale, top + size.Height * _view.Scale);
        var moveY = top < 60 ? 60 - top : bottom > vh - 20 ? Math.Max(60 - top, vh - 20 - bottom) : 0;
        var moveX = left < 20 ? 20 - left : right > vw - 140 ? Math.Max(20 - left, vw - 140 - right) : 0;
        // no box at the height of the picture tile goes under it: the tile is pinned over the board, so a box moved under it is hidden
        //   (a new card's first page was, when another page was brought into view and the whole board moved left)
        moveX = Math.Max(moveX, TileFloor(moveY));
        var move = new Vector(moveX, moveY);
        if (move != default)
        {
            _view.Offset += move;
            _view.Set = true;
            ApplyView();
        }
    }

    /// <summary>
    /// Zooms and moves the board so the whole card is in view (never larger than 100%). A card too big to read when fitted (under 60%)
    /// is shown at 100% from its first page instead: <paramref name="whole"/> forces the whole card (the Fit button).
    /// </summary>
    internal void Fit(bool whole = true)
    {
        var (w, h) = Extent();
        var (vw, vh) = (_frame.Bounds.Width, _frame.Bounds.Height);
        if (vw <= 0 || vh <= 0 || w <= 0)
        {
            return;
        }
        // the foot of the board is under the bar of pages to add
        var fit = Math.Min((vw - 40 - Inset) / w, (vh - 110) / h);
        if (!whole && fit < 0.6)
        {
            _view.Scale = 1;
            _view.Offset = new Vector(16 + Inset, 8);
        }
        else
        {
            var scale = Math.Clamp(fit, MinScale, 1);
            _view.Scale = scale;
            _view.Offset = new Vector(Math.Max(20, Inset + (vw - Inset - w * scale) / 2), 16);
        }
        _view.Set = true;
        ApplyView();
    }

    /// <summary>Every box as drawn now, in the board frame's pixels (the view's zoom and move applied), by its key (the tests).</summary>
    internal IReadOnlyDictionary<string, Rect> BoxesInFrame() => _boxes.ToDictionary(
        b => b.Key,
        b => new Rect(_at[b.Key].X * _view.Scale + _view.Offset.X, _at[b.Key].Y * _view.Scale + _view.Offset.Y,
            (b.Value.Bounds.Width > 0 ? b.Value.Bounds.Width : b.Value.Width) * _view.Scale, (b.Value.Bounds.Height > 0 ? b.Value.Bounds.Height : _layout.Box(b.Key)!.Height) * _view.Scale));

    /// <summary>The space the card's picture tile takes over the board's top left, in the board frame's pixels, or null when there is no tile.</summary>
    internal Rect? PinnedArea => _pinned is null ? null : new Rect(0, 0, Inset, 14 + CardEditorView.TileWidth * 5 / 8 + 12);

    // the room the boxes take, as drawn
    private (double Width, double Height) Extent()
    {
        var right = 0.0;
        var bottom = 0.0;
        foreach (var (key, box) in _boxes)
        {
            var at = _at[key];
            right = Math.Max(right, at.X + (box.Bounds.Width > 0 ? box.Bounds.Width : box.Width));
            bottom = Math.Max(bottom, at.Y + (box.Bounds.Height > 0 ? box.Bounds.Height : _layout.Box(key)!.Height));
        }
        return (right + StoryBoard.Left, bottom + 20);
    }

    private void ZoomBy(double factor) => ZoomAt(new Point(_frame.Bounds.Width / 2, _frame.Bounds.Height / 2), factor);

    // zoom about a point of the board's frame, which stays where it is
    private void ZoomAt(Point at, double factor)
    {
        var scale = Math.Clamp(_view.Scale * factor, MinScale, MaxScale);
        var ratio = scale / _view.Scale;
        _view.Offset = new Vector(at.X - (at.X - _view.Offset.X) * ratio, at.Y - (at.Y - _view.Offset.Y) * ratio);
        _view.Scale = scale;
        _view.Set = true;
        ApplyView();
    }

    private void Wheel(object? sender, PointerWheelEventArgs e)
    {
        if (e.KeyModifiers.HasFlag(KeyModifiers.Control))
        {
            ZoomAt(e.GetPosition(_frame), e.Delta.Y > 0 ? 1.12 : 1 / 1.12);
        }
        else
        {
            var shift = e.KeyModifiers.HasFlag(KeyModifiers.Shift);
            _view.Offset += shift ? new Vector(e.Delta.Y * 60, 0) : new Vector(e.Delta.X * 60, e.Delta.Y * 60);
            _view.Set = true;
            ApplyView();
        }
        e.Handled = true;
    }

    // the small map: each box a small rectangle, the gold frame what the board shows now (never past the small map's own edges)
    private void DrawMini()
    {
        _mini.Children.Clear();
        _mini.IsVisible = _boxes.Count > 1;
        var (w, h) = Extent();
        if (w <= 0 || h <= 0)
        {
            return;
        }
        var k = Math.Min((MiniWidth - 12) / w, (MiniHeight - 12) / h);
        var (ox, oy) = (6.0, 6.0);
        foreach (var (key, box) in _boxes)
        {
            var at = _at[key];
            var rect = new Border
            {
                Width = Math.Max(3, box.Width * k),
                Height = Math.Max(2, (box.Bounds.Height > 0 ? box.Bounds.Height : _layout.Box(key)!.Height) * k),
                Background = B(key == _selected ? WorkshopTheme.Accent : Color.Parse("#3c3f46")),
                CornerRadius = new CornerRadius(2),
            };
            Canvas.SetLeft(rect, ox + at.X * k);
            Canvas.SetTop(rect, oy + at.Y * k);
            _mini.Children.Add(rect);
        }
        // the view: the part of the board in the frame
        var (vw, vh) = (_frame.Bounds.Width, _frame.Bounds.Height);
        var (left, width) = Inside(ox - _view.Offset.X / _view.Scale * k, vw / _view.Scale * k, MiniWidth);
        var (top, height) = Inside(oy - _view.Offset.Y / _view.Scale * k, vh / _view.Scale * k, MiniHeight);
        var view = new Border
        {
            Width = width,
            Height = height,
            BorderBrush = B(WorkshopTheme.Accent),
            BorderThickness = new Thickness(1.5),
            CornerRadius = new CornerRadius(3),
            IsHitTestVisible = false,
        };
        Canvas.SetLeft(view, left);
        Canvas.SetTop(view, top);
        MiniFrame = new Rect(left, top, width, height);
        _mini.Children.Add(view);
    }

    /// <summary>The gold frame of the small map as last drawn, in the small map's own points (the tests).</summary>
    internal Rect MiniFrame { get; private set; }

    /// <summary>Where the small map's top left corner is in <paramref name="window"/> (the tests).</summary>
    internal Point MiniOrigin(Visual window) => _mini.TranslatePoint(default, window) ?? default;

    /// <summary>The small map's own size.</summary>
    internal static Size MiniSize => new(MiniWidth, MiniHeight);

    // the part of a stretch (its start and length) that lies between 0 and the room, still a small mark when it lies outside
    private static (double Start, double Length) Inside(double start, double length, double room)
    {
        const double smallest = 6;
        var from = Math.Clamp(start, 0, room - smallest);
        var to = Math.Clamp(start + length, from + smallest, room);
        return (from, to - from);
    }

    // a point of the small map as the board's own point, to centre the view on
    private void CentreOn(Point inMini)
    {
        var (w, h) = Extent();
        var k = Math.Min((MiniWidth - 12) / w, (MiniHeight - 12) / h);
        var world = new Point((inMini.X - 6) / k, (inMini.Y - 6) / k);
        _view.Offset = new Vector(_frame.Bounds.Width / 2 - world.X * _view.Scale, _frame.Bounds.Height / 2 - world.Y * _view.Scale);
        _view.Set = true;
        ApplyView();
    }

    // ---- the pointer ----

    // the board's own place of a point of the board's frame
    private Point WorldOf(Point inFrame) => new((inFrame.X - _view.Offset.X) / _view.Scale, (inFrame.Y - _view.Offset.Y) / _view.Scale);

    // the first control up from what was hit that says what it is: a handle (BoardRow), a box (its key), a chip, the small map
    private static object? WhatIs(Visual? hit, Visual stop)
    {
        for (var visual = hit; visual is not null && visual != stop; visual = visual.GetVisualParent())
        {
            if (visual is Control { Tag: BoardRow or string or PaletteKind or MiniMap or OpenMark } control)
            {
                return control.Tag;
            }
        }
        return null;
    }

    private void Pressed(object? sender, PointerPressedEventArgs e)
    {
        var point = e.GetCurrentPoint(this);
        if (!point.Properties.IsLeftButtonPressed && !point.Properties.IsMiddleButtonPressed)
        {
            return;
        }
        Focus();
        var what = WhatIs(e.Source as Visual, this);
        var here = e.GetPosition(this);
        // the controls over the board (the zoom) take their own presses; the bar's chips and the small map are ours
        if (what is null && IsOver(e.Source as Visual, _over))
        {
            return;
        }
        switch (what)
        {
            case BoardRow row when point.Properties.IsLeftButtonPressed && _map:
                // no way is made on the story map: a handle moves its box
                _drag = new BoxDrag(here, BoxOf(row), _at[BoxOf(row)]);
                break;
            case BoardRow row when point.Properties.IsLeftButtonPressed:
                _drag = new HandleDrag(here, row);
                break;
            case OpenMark mark when point.Properties.IsLeftButtonPressed:
                _drag = new BoxDrag(here, mark.Key, _at[mark.Key]) { Opens = true };
                break;
            case string key when point.Properties.IsLeftButtonPressed && _at.ContainsKey(key):
                _drag = new BoxDrag(here, key, _at[key]) { Opens = e.ClickCount >= 2 };
                break;
            case PaletteKind kind when point.Properties.IsLeftButtonPressed:
                _drag = new PaletteDrag(here, kind.Kind);
                break;
            case MiniMap when point.Properties.IsLeftButtonPressed:
                _drag = new MiniDrag(here);
                CentreOn(e.GetPosition(_mini));
                break;
            default:
                _drag = new PanDrag(here, _view.Offset);
                break;
        }
        _captured = e.Pointer;
        e.Pointer.Capture(_root);
        e.Handled = true;
    }

    // a visual is inside the control (not the control itself)
    private static bool IsOver(Visual? visual, Visual container)
    {
        for (; visual is not null; visual = visual.GetVisualParent())
        {
            if (visual == container)
            {
                return true;
            }
        }
        return false;
    }

    private void Moved(object? sender, PointerEventArgs e)
    {
        if (_drag is null)
        {
            return;
        }
        var now = e.GetPosition(this);
        switch (_drag)
        {
            case HandleDrag handle:
                var world = WorldOf(e.GetPosition(_frame));
                _arrows.Dragging = (handle.Row, world);
                _arrows.InvalidateVisual();
                Light(BoxAt(e));
                Tip(now, IsMoved(handle.Start, now) ? "Let go on a page to lead there, or on empty board for a new page. Esc cancels." : null);
                break;
            case PaletteDrag palette when IsMoved(palette.Start, now):
                _ghost.Children.Clear();
                var ghost = new Border
                {
                    Width = StoryBoard.BoxWidth,
                    Height = 80,
                    CornerRadius = new CornerRadius(10),
                    BorderBrush = B(WorkshopTheme.Accent),
                    BorderThickness = new Thickness(1.5),
                    Background = B(Color.FromArgb(0x30, WorkshopTheme.Accent.R, WorkshopTheme.Accent.G, WorkshopTheme.Accent.B)),
                };
                Canvas.SetLeft(ghost, now.X - ghost.Width / 2);
                Canvas.SetTop(ghost, now.Y - 20);
                _ghost.Children.Add(ghost);
                break;
            case BoxDrag box:
                var moved = now - box.Start;
                if (!box.Moved && Math.Abs(moved.X) + Math.Abs(moved.Y) < 5)
                {
                    return;
                }
                box.Moved = true;
                var at = new Point(Math.Max(0, box.Origin.X + moved.X / _view.Scale), Math.Max(0, box.Origin.Y + moved.Y / _view.Scale));
                MoveTo(box.Key, at);
                break;
            case PanDrag pan:
                var delta = now - pan.Start;
                if (!pan.Moved && Math.Abs(delta.X) + Math.Abs(delta.Y) < 4)
                {
                    return;
                }
                pan.Moved = true;
                _view.Offset = pan.Origin + delta;
                _view.Set = true;
                ApplyView();
                break;
            case MiniDrag:
                CentreOn(e.GetPosition(_mini));
                break;
        }
    }

    private static bool IsMoved(Point from, Point to) => Math.Abs(to.X - from.X) + Math.Abs(to.Y - from.Y) >= 6;

    // a box and what moves with it put at a place of the board
    private void MoveTo(string key, Point at)
    {
        _at[key] = at;
        foreach (var (control, offset) in _parts.GetValueOrDefault(key) ?? [])
        {
            Canvas.SetLeft(control, at.X + offset.X);
            Canvas.SetTop(control, at.Y + offset.Y);
        }
        _arrows.InvalidateVisual();
        DrawMini();
    }

    private void Released(object? sender, PointerReleasedEventArgs e)
    {
        var drag = _drag;
        if (drag is null)
        {
            return;
        }
        var now = e.GetPosition(this);
        var over = BoxAt(e);
        var onBoard = OnBoard(e);
        var at = WorldOf(e.GetPosition(_frame));
        Finish();
        // (the editor draws the board again after each of these)
        switch (drag)
        {
            case HandleDrag handle when IsMoved(handle.Start, now):
                if (over is { } key)
                {
                    Post(() => _actions.Link(handle.Row, _layout.Box(key)!.Id));
                }
                else if (onBoard)
                {
                    Post(() => _actions.LinkToNewPage(handle.Row, Math.Max(0, at.X), Math.Max(0, at.Y - 17)));
                }
                break;
            case PaletteDrag palette:
                if (!IsMoved(palette.Start, now))
                {
                    // clicked: the page goes in the middle of what is in view
                    var middle = WorldOf(new Point(_frame.Bounds.Width / 2, _frame.Bounds.Height / 2));
                    Post(() => _actions.AddPage(palette.Kind, Math.Max(0, middle.X - StoryBoard.BoxWidth / 2), Math.Max(0, middle.Y - 70)));
                }
                else if (onBoard)
                {
                    Post(() => _actions.AddPage(palette.Kind, Math.Max(0, at.X - StoryBoard.BoxWidth / 2), Math.Max(0, at.Y - 20)));
                }
                break;
            case BoxDrag box:
                if (box.Moved)
                {
                    var place = _at[box.Key];
                    Post(() => _actions.MoveBox(box.Key, place.X, place.Y));
                }
                else if (!_map || box.Opens)
                {
                    // (on the story map only a card opens: by its Open button or a double click)
                    var id = _layout.Box(box.Key)!.Id;
                    if (!_map || _layout.Box(box.Key)!.Kind is BoardKind.NewCard or BoardKind.Replaces)
                    {
                        Post(() => _actions.Open(id));
                    }
                }
                break;
            case PanDrag { Moved: false }:
                Post(_actions.Deselect);
                break;
        }
    }

    private static void Post(Action action) => Avalonia.Threading.Dispatcher.UIThread.Post(action);

    // what is under the pointer (the pointer is captured, so e.Source is not it)
    private Visual? HitAt(PointerEventArgs e) => this.InputHitTest(e.GetPosition(this)) as Visual;

    // the pointer is over the board itself, not over the bar of pages, the small map or the zoom
    private bool OnBoard(PointerEventArgs e) => HitAt(e) is { } hit && IsOver(hit, _frame) && !IsOver(hit, _over);

    // the box under the pointer (its key), or null
    private string? BoxAt(PointerEventArgs e)
    {
        var hit = HitAt(e);
        for (; hit is not null && hit != this; hit = hit.GetVisualParent())
        {
            if (hit is Border { Tag: string key } && _boxes.ContainsKey(key))
            {
                return key;
            }
        }
        return null;
    }

    // a box lit as where a handle would lead, the one lit before put out
    private void Light(string? key)
    {
        if (key == _lit)
        {
            return;
        }
        if (_lit is not null && _boxes.TryGetValue(_lit, out var before))
        {
            before.BorderBrush = B(_lit == _selected ? WorkshopTheme.Accent : WorkshopTheme.Line2);
            before.BorderThickness = new Thickness(_lit == _selected ? 2 : 1);
        }
        _lit = key;
        if (key is not null && _boxes.TryGetValue(key, out var box))
        {
            box.BorderBrush = B(WorkshopTheme.Info);
            box.BorderThickness = new Thickness(3);
        }
    }

    // the tip beside the pointer during a drag
    private void Tip(Point at, string? words)
    {
        _ghost.Children.Clear();
        if (words is null)
        {
            return;
        }
        var tip = new Border
        {
            Background = B(Color.Parse("#2b2d32")),
            BorderBrush = B(WorkshopTheme.Info),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(11, 7),
            Child = new TextBlock { Text = words, FontSize = 12.5, TextWrapping = TextWrapping.Wrap, MaxWidth = 280 },
        };
        Canvas.SetLeft(tip, at.X + 16);
        Canvas.SetTop(tip, at.Y + 18);
        _ghost.Children.Add(tip);
    }

    // a drag over: its line, tip and lit box taken away
    private void Finish()
    {
        _drag = null;
        _arrows.Dragging = null;
        _arrows.InvalidateVisual();
        _ghost.Children.Clear();
        Light(null);
        _captured?.Capture(null);
        _captured = null;
    }

    // Esc, or the pointer lost: nothing is done, and a box being moved goes back
    private void Cancel()
    {
        if (_drag is { } drag)
        {
            Finish();
            if (drag is BoxDrag { Moved: true } box)
            {
                MoveTo(box.Key, box.Origin);
            }
        }
    }

    // ---- the arrows ----

    /// <summary>
    /// The arrows under the boxes: from each linked row's handle, a curve to the box it leads to (to its left side when it lies to the
    /// right, else round to its right side), the arrows of the open page in gold; the line a dragged handle draws, dashed and blue.
    /// </summary>
    private sealed class Arrows(StoryBoardView board) : Control
    {
        /// <summary>The row being dragged and the board's place under the pointer, or null.</summary>
        public (BoardRow Row, Point To)? Dragging { get; set; }

        public override void Render(DrawingContext context)
        {
            var grey = new Pen(B(Color.Parse("#7d8089")), 1.6);
            var gold = new Pen(B(WorkshopTheme.Accent), 2);
            foreach (var (from, row, to) in board._layout.Links())
            {
                if (ReferenceEquals(Dragging?.Row, row) || board.HandleAt(row) is not { } start)
                {
                    continue;
                }
                var selected = from.Key == board._selected;
                Draw(context, start, board.Landing(start, to), selected ? gold : grey, selected ? WorkshopTheme.Accent : Color.Parse("#7d8089"));
            }
            if (Dragging is { } drag && board.HandleAt(drag.Row) is { } origin)
            {
                var blue = new Pen(B(WorkshopTheme.Info), 2, dashStyle: new DashStyle([6, 5], 0));
                Draw(context, origin, (drag.To, true), blue, WorkshopTheme.Info);
            }
        }

        // a curve from a handle to a landing; a landing from the left side runs rightwards into the box, one round its right side leftwards
        private static void Draw(DrawingContext context, Point from, (Point At, bool FromLeft) landing, Pen pen, Color colour)
        {
            var geometry = new StreamGeometry();
            Point tip = landing.At, control;
            using (var g = geometry.Open())
            {
                g.BeginFigure(from, false);
                if (landing.FromLeft)
                {
                    var reach = Math.Max(50, Math.Abs(tip.X - from.X) * 0.45);
                    control = new Point(tip.X - reach, tip.Y);
                    g.CubicBezierTo(new Point(from.X + reach, from.Y), control, tip);
                }
                else
                {
                    control = new Point(tip.X + 90, tip.Y);
                    g.CubicBezierTo(new Point(from.X + 90, from.Y), control, tip);
                }
                g.EndFigure(false);
            }
            context.DrawGeometry(null, pen, geometry);
            // the arrow head along the curve's last stretch
            var along = tip - control;
            var length = Math.Sqrt(along.X * along.X + along.Y * along.Y);
            if (length < 0.01)
            {
                return;
            }
            var unit = new Point(along.X / length, along.Y / length);
            var side = new Point(-unit.Y, unit.X);
            var head = new StreamGeometry();
            using (var g = head.Open())
            {
                g.BeginFigure(tip, true);
                g.LineTo(tip - unit * 9 + side * 4.5);
                g.LineTo(tip - unit * 9 - side * 4.5);
                g.EndFigure(true);
            }
            context.DrawGeometry(B(colour), null, head);
        }
    }

    // where a row's handle is on the board (its centre): the box's place and the handle's place in the box
    private Point? HandleAt(BoardRow row)
    {
        if (!_rows.TryGetValue(row, out var parts) || !_at.TryGetValue(BoxOf(row), out var box))
        {
            return null;
        }
        var (handle, _) = parts;
        var inBox = _boxes.TryGetValue(BoxOf(row), out var border) ? handle.TranslatePoint(new Point(HandleSize / 2, HandleSize / 2), border) : null;
        return inBox is { } p ? new Point(box.X + p.X, box.Y + p.Y) : null;
    }

    /// <summary>The arrows drawn: from the box where each starts, as its handle stands now, to the box it leads to (the tests).</summary>
    internal IReadOnlyList<(string From, string To)> ArrowsFrom() =>
        [.. _layout.Links().Select(l => (Start: HandleAt(l.Row), l.To)).Where(l => l.Start is not null)
            .Select(l => (_boxes.Keys.FirstOrDefault(k => new Rect(_at[k], _boxes[k].Bounds.Size).Inflate(HandleSize).Contains(l.Start!.Value)) ?? "", l.To.Key))];

    // the key of the box a row belongs to
    private string BoxOf(BoardRow row) => _layout.Boxes.First(b => b.Rows.Any(r => ReferenceEquals(r, row))).Key;

    // where an arrow to a box lands: its left side by its head, when the box lies to the right of the handle, else its right side
    private (Point At, bool FromLeft) Landing(Point from, BoardBox to)
    {
        var at = _at[to.Key];
        var width = _boxes[to.Key].Bounds.Width > 0 ? _boxes[to.Key].Bounds.Width : to.Width;
        return at.X >= from.X + 24 ? (new Point(at.X - 2, at.Y + 17), true) : (new Point(at.X + width + 2, at.Y + 17), false);
    }
}
