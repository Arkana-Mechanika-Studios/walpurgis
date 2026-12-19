using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.VisualTree;
using Darklands.Workshop.Shell;
using static Darklands.Workshop.CardsPage.CardsUi;

namespace Darklands.Workshop.CardEditor;

/// <summary>What the graph asks of the card editor when the modder clicks, drags and drops in it (CARDS-3).</summary>
internal interface IGraphActions
{
    /// <summary>Opens a page in the form.</summary>
    void Open(string page);

    /// <summary>Makes a way out (a dot) lead to <paramref name="target"/>; returns why it was refused, or null.</summary>
    string? Link(GraphDot dot, PageTarget target);

    /// <summary>Makes a way out lead to a new page of text put at (x, y) in the graph; returns why it was refused, or null.</summary>
    string? LinkToNewPage(GraphDot dot, double x, double y);

    /// <summary>Asks for a game card's number, then makes the way out lead there (the "a game card by number…" box).</summary>
    void AskCardNumber(GraphDot dot, Control near);

    /// <summary>Puts a box where the modder dropped it (kept beside the mod).</summary>
    void MoveBox(string key, double x, double y);

    /// <summary>Adds a page of a kind (the palette), at (x, y) in the graph or, clicked, where the editor lays it out.</summary>
    string? AddPage(string kind, double? x, double? y);
}

/// <summary>
/// A box at the top of the graph that a way out can be dropped on (CARDS-3): the map, back where the party came from, the six places,
/// another card of the mod, the game's own card under an override; <see cref="Target"/> null asks for a game card's number.
/// </summary>
internal sealed record EdgeTarget(string Words, PageTarget? Target, string Tip);

/// <summary>
/// A card's graph drawn (WORKSHOP-1, the review's mock-up 06; CARDS-3 "visual building"): a box per page (its id, its first words or
/// what it asks, the mark of a problem) and per way out of the card (green), a line per way a page or an option leads with its words
/// on it, a line back up to an earlier page drawn round the right. Each page's ways out are dots on its foot: dragged to another
/// page, to one of the boxes above the graph (the map, back, the six places, the mod's other cards, a game card by number) or to
/// empty space (a new page there), the way leads there. Boxes are moved by dragging them, and pages are added from the palette above
/// (dragged into the graph, or clicked). A click on a page's box opens it in the page form.
/// </summary>
// Not in the original: the Workshop's card editor.
internal sealed class PageGraphView : UserControl
{
    private const double Pad = 24;

    // room beyond the boxes to drop a new page into
    private const double Room = 240;

    private const double DotSize = 12;

    private readonly PageGraphLayout _layout;
    private readonly IGraphActions _actions;
    private readonly Canvas _canvas;
    private readonly Canvas _overlay = new() { IsHitTestVisible = false };
    private readonly Lines _lines;

    // where each box is drawn now (a box being dragged moves; its lines follow)
    private readonly Dictionary<string, Point> _at = new(StringComparer.Ordinal);

    // what each box carries along when it moves: itself and its dots, with their place relative to it
    private readonly Dictionary<string, List<(Control Control, Point Offset)>> _parts = new(StringComparer.Ordinal);

    // the drag under way: a dot, a palette page, a box; null when none
    private Drag? _drag;

    private abstract record Drag(Point Start);

    private sealed record DotDrag(Point Start, GraphDot Dot) : Drag(Start);

    private sealed record PaletteDrag(Point Start, string Kind) : Drag(Start);

    private sealed record BoxDrag(Point Start, string Key, Point Origin) : Drag(Start)
    {
        public bool Moved { get; set; }
    }

    /// <summary>The graph of <paramref name="layout"/>, <paramref name="selected"/> marked.</summary>
    /// <param name="layout">The laid-out graph.</param>
    /// <param name="selected">The key of the page shown in the form, or null.</param>
    /// <param name="marks">The level of the worst problem of each page, by its key.</param>
    /// <param name="actions">What clicks, drags and drops do.</param>
    /// <param name="edges">The boxes above the graph a way out can be dropped on.</param>
    public PageGraphView(PageGraphLayout layout, string? selected, IReadOnlyDictionary<string, MessageLevel> marks, IGraphActions actions, IReadOnlyList<EdgeTarget> edges)
    {
        _layout = layout;
        _actions = actions;
        var backs = layout.Lines.Count(l => l.Back);
        _canvas = new Canvas
        {
            Width = layout.Width + Pad * 2 + 40 + backs * 14 + Room,
            Height = layout.Height + Pad * 2 + Room / 2,
            Background = Brushes.Transparent,
        };
        foreach (var box in layout.Boxes)
        {
            _at[box.Key] = new Point(box.X, box.Y);
        }
        _lines = new Lines(layout, _at) { Width = _canvas.Width, Height = _canvas.Height };
        _canvas.Children.Add(_lines);
        foreach (var box in layout.Boxes)
        {
            var control = Box(box, box.Key == selected, marks.GetValueOrDefault(box.Key, MessageLevel.Quiet));
            Place(box.Key, control, new Point(0, 0));
        }
        // the lines' words, over the lines
        foreach (var (line, at) in Lines.WordsPlaces(layout))
        {
            var label = new Border
            {
                Background = B(WorkshopTheme.Bg),
                CornerRadius = new CornerRadius(4),
                Padding = new Thickness(5, 1),
                IsHitTestVisible = false,
                Child = new TextBlock { Text = line.Words, FontSize = 12.5, Foreground = B(WorkshopTheme.Muted) },
            };
            Canvas.SetLeft(label, at.X + Pad);
            Canvas.SetTop(label, at.Y + Pad - 9);
            _canvas.Children.Add(label);
        }
        // each page's ways out as dots on its foot, over everything
        foreach (var box in layout.Boxes.Where(b => b.Dots.Count > 0))
        {
            var step = Math.Min(DotSize + 5, (box.Width - 20) / box.Dots.Count);
            for (var i = 0; i < box.Dots.Count; i++)
            {
                Place(box.Key, Dot(box.Dots[i]), new Point(10 + i * step, box.Height - DotSize / 2));
            }
        }
        var scroll = new ScrollViewer
        {
            HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Auto,
            Content = _canvas,
        };
        // the boxes to drop on above, the palette at the left, the graph
        var grid = new Grid { RowDefinitions = new RowDefinitions("Auto,*"), ColumnDefinitions = new ColumnDefinitions("Auto,*") };
        var strip = Strip(edges);
        Grid.SetColumnSpan(strip, 2);
        grid.Children.Add(strip);
        var palette = Palette();
        Grid.SetRow(palette, 1);
        grid.Children.Add(palette);
        Grid.SetRow(scroll, 1);
        Grid.SetColumn(scroll, 1);
        grid.Children.Add(scroll);
        Grid.SetRowSpan(_overlay, 2);
        Grid.SetColumnSpan(_overlay, 2);
        grid.Children.Add(_overlay);
        Content = grid;
        // once laid out, the page shown (else the first) in view: a wide card's rows are centred, beyond the left of the view
        var focus = layout.Box(selected ?? "") ?? layout.Boxes.FirstOrDefault(b => b.Page == 0);
        void InView(object? sender, EventArgs e)
        {
            if (scroll.Viewport.Width <= 0 || focus is null)
            {
                return;
            }
            scroll.LayoutUpdated -= InView;
            scroll.Offset = new Vector(Math.Max(0, focus.CenterX + Pad - scroll.Viewport.Width / 2), Math.Max(0, focus.Y + Pad - scroll.Viewport.Height / 3));
        }
        scroll.LayoutUpdated += InView;
    }

    // a control of a box (the box itself, or one of its dots), placed on the canvas relative to the box, moving with it
    private void Place(string key, Control control, Point offset)
    {
        if (!_parts.TryGetValue(key, out var parts))
        {
            parts = [];
            _parts[key] = parts;
        }
        parts.Add((control, offset));
        var at = _at[key];
        Canvas.SetLeft(control, at.X + Pad + offset.X);
        Canvas.SetTop(control, at.Y + Pad + offset.Y);
        _canvas.Children.Add(control);
    }

    // the strip above the graph: the boxes a way out can be dropped on
    private static Control Strip(IReadOnlyList<EdgeTarget> edges)
    {
        var targets = new WrapPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 4) };
        targets.Children.Add(new TextBlock { Text = "Drop a dot on a page, or on:", FontSize = 12.5, Foreground = B(WorkshopTheme.Muted), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 8, 4) });
        foreach (var edge in edges)
        {
            var colour = edge.Target is null ? WorkshopTheme.Helper : WorkshopTheme.Ok;
            var chip = new Border
            {
                Tag = edge,
                CornerRadius = new CornerRadius(10),
                BorderThickness = new Thickness(1),
                BorderBrush = B(colour),
                Background = B(Color.FromArgb(0x1C, colour.R, colour.G, colour.B)),
                Padding = new Thickness(7, 1),
                Margin = new Thickness(0, 0, 4, 3),
                Child = new TextBlock { Text = edge.Words, FontSize = 12 },
            };
            ToolTip.SetTip(chip, edge.Tip);
            targets.Children.Add(chip);
        }
        return targets;
    }

    // the palette at the left of the graph: a page of each kind, dragged into the graph (or clicked) to add it
    private Control Palette()
    {
        var palette = new StackPanel { Spacing = 3, Margin = new Thickness(0, 0, 8, 0) };
        palette.Children.Add(new TextBlock { Text = "Add a page", FontSize = 12.5, FontWeight = FontWeight.SemiBold, Foreground = B(WorkshopTheme.Muted), Margin = new Thickness(0, 2, 0, 2) });
        foreach (var (kind, words, tip) in CardEdits.PageKinds)
        {
            var chip = new Border
            {
                CornerRadius = new CornerRadius(6),
                BorderThickness = new Thickness(1),
                BorderBrush = B(WorkshopTheme.Line2),
                Background = B(WorkshopTheme.Surface),
                Padding = new Thickness(9, 3),
                Cursor = new Cursor(StandardCursorType.Hand),
                Child = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 4, Children = { WorkshopIcons.Make("plus", 12), new TextBlock { Text = words, FontSize = 12.5 } } },
            };
            ToolTip.SetTip(chip, $"{tip} Drag it into the graph to put it there, or click to add it.");
            var chosen = kind;
            chip.PointerPressed += (_, e) =>
            {
                _drag = new PaletteDrag(e.GetPosition(this), chosen);
                e.Pointer.Capture(chip);
                e.Handled = true;
            };
            chip.PointerMoved += (_, e) => Follow(e);
            chip.PointerReleased += (_, e) => Drop(e);
            palette.Children.Add(chip);
        }
        palette.Children.Add(new TextBlock { Text = "drag into\nthe graph,\nor click", FontSize = 11.5, Foreground = B(WorkshopTheme.Helper), Margin = new Thickness(0, 2, 0, 0) });
        return palette;
    }

    // a way out's dot: dragged, a line follows the pointer to where it is let go
    private Control Dot(GraphDot dot)
    {
        var colour = dot.Target.Kind switch
        {
            TargetKind.Missing => WorkshopTheme.Bad,
            TargetKind.Page => WorkshopTheme.Accent,
            _ => WorkshopTheme.Ok,
        };
        var control = new Border
        {
            Width = DotSize,
            Height = DotSize,
            CornerRadius = new CornerRadius(DotSize / 2),
            Background = B(colour),
            BorderBrush = B(WorkshopTheme.Bg),
            BorderThickness = new Thickness(2),
            Cursor = new Cursor(StandardCursorType.Cross),
        };
        ToolTip.SetTip(control, $"{Capital(dot.Words)}: {CardWords.Target(dot.Target)} now. Drag it to a page, to one of the boxes above the graph, or to empty space for a new page there.");
        control.PointerPressed += (_, e) =>
        {
            _drag = new DotDrag(e.GetPosition(this), dot);
            e.Pointer.Capture(control);
            e.Handled = true;
        };
        control.PointerMoved += (_, e) => Follow(e);
        control.PointerReleased += (_, e) => Drop(e);
        return control;
    }

    private static string Capital(string words) => words.Length == 0 ? words : char.ToUpperInvariant(words[0]) + words[1..];

    // a page's box: a button that opens it, moved by dragging; a way out of the card: a green box that only says where, moved too
    private Control Box(GraphBox box, bool selected, MessageLevel mark)
    {
        var colour = box.Kind switch
        {
            BoxKind.Exit => WorkshopTheme.Ok,
            BoxKind.Missing => WorkshopTheme.Bad,
            BoxKind.Battle => WorkshopTheme.Bad,
            BoxKind.Question => WorkshopTheme.Info,
            _ => WorkshopTheme.Line2,
        };
        var title = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6 };
        title.Children.Add(new TextBlock { Text = box.Title, FontSize = 13.5, FontWeight = FontWeight.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis, MaxWidth = PageGraph.BoxWidth - 40 });
        if (mark is MessageLevel.Mistake or MessageLevel.Warning or MessageLevel.Note)
        {
            title.Children.Add(ShellUi.LevelMark(mark, 13));
        }
        var words = new StackPanel
        {
            Spacing = 2,
            Children =
            {
                title,
                new TextBlock { Text = box.Line, FontSize = 12.5, Foreground = B(WorkshopTheme.Muted), TextTrimming = TextTrimming.CharacterEllipsis },
            },
        };
        Control control;
        if (box.Page < 0)
        {
            var exit = new Border
            {
                Width = box.Width,
                Height = box.Height,
                CornerRadius = new CornerRadius(8),
                BorderThickness = new Thickness(1),
                BorderBrush = B(colour),
                Background = B(Color.FromArgb(0x1C, colour.R, colour.G, colour.B)),
                Padding = new Thickness(10, 7),
                Child = words,
                Tag = box.Kind == BoxKind.Exit ? ExitTarget(box.Key) : null,
                Cursor = new Cursor(StandardCursorType.SizeAll),
            };
            ToolTip.SetTip(exit, box.Kind == BoxKind.Missing
                ? $"A way leads to a page “{box.Title}” that the card does not have: the game refuses the card. Make it lead elsewhere, or add the page."
                : $"The card ends here and goes to {box.Line}. Drop a dot here to lead there too; drag the box to move it.");
            exit.PointerPressed += (_, e) =>
            {
                _drag = new BoxDrag(e.GetPosition(this), box.Key, _at[box.Key]);
                e.Pointer.Capture(exit);
                e.Handled = true;
            };
            exit.PointerMoved += (_, e) => Follow(e);
            exit.PointerReleased += (_, e) => Drop(e);
            control = exit;
        }
        else
        {
            var button = new Button
            {
                Width = box.Width,
                Height = box.Height,
                CornerRadius = new CornerRadius(8),
                BorderThickness = new Thickness(selected ? 2 : 1),
                BorderBrush = B(selected ? WorkshopTheme.Accent : colour),
                Background = B(selected ? WorkshopTheme.Raised : WorkshopTheme.Surface),
                Padding = new Thickness(10, 7),
                HorizontalContentAlignment = HorizontalAlignment.Stretch,
                VerticalContentAlignment = VerticalAlignment.Top,
                Content = words,
                Tag = new PageTarget(TargetKind.Page, box.Title),
            };
            var id = box.Title;
            button.Click += (_, _) =>
            {
                // a box let go after a move is not a click
                if (_drag is BoxDrag { Moved: true })
                {
                    _drag = null;
                    return;
                }
                _actions.Open(id);
            };
            // the button keeps its own press (a click); the move is followed as it passes
            button.AddHandler(PointerPressedEvent, (_, e) => _drag = new BoxDrag(e.GetPosition(this), box.Key, _at[box.Key]), RoutingStrategies.Tunnel, handledEventsToo: true);
            button.AddHandler(PointerMovedEvent, (_, e) => Follow(e), RoutingStrategies.Tunnel | RoutingStrategies.Bubble, handledEventsToo: true);
            button.AddHandler(PointerReleasedEvent, (_, e) => Drop(e, click: true), RoutingStrategies.Tunnel, handledEventsToo: true);
            control = Tips.Set(button, $"Opens page “{id}” in the form at the right: its text, its options and where each leads. Drag it to move it; drop a dot on it to lead here.");
        }
        return control;
    }

    // the target a way out's box stands for
    private PageTarget? ExitTarget(string key) =>
        _layout.Lines.FirstOrDefault(l => l.To == key) is { } line && _layout.Box(line.From) is { } from
            ? from.Dots.FirstOrDefault(d => PageGraph.ExitKey(d.Target) == key)?.Target : null;

    // the pointer moves with a drag under way: the dot's line follows it, a box follows it
    private void Follow(PointerEventArgs e)
    {
        if (_drag is null || !e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
        {
            return;
        }
        var now = e.GetPosition(this);
        switch (_drag)
        {
            case DotDrag or PaletteDrag:
                _overlay.Children.Clear();
                var start = _drag.Start;
                if (_drag is PaletteDrag)
                {
                    _overlay.Children.Add(Ghost(now));
                }
                else
                {
                    _overlay.Children.Add(new Line { StartPoint = start, EndPoint = now, Stroke = B(WorkshopTheme.Accent), StrokeThickness = 2, StrokeDashArray = [4, 3] });
                }
                break;
            case BoxDrag box:
                var moved = now - box.Start;
                if (!box.Moved && Math.Abs(moved.X) + Math.Abs(moved.Y) < 6)
                {
                    return;
                }
                box.Moved = true;
                var at = new Point(Math.Max(0, box.Origin.X + moved.X), Math.Max(0, box.Origin.Y + moved.Y));
                _at[box.Key] = at;
                foreach (var (control, offset) in _parts.GetValueOrDefault(box.Key) ?? [])
                {
                    Canvas.SetLeft(control, at.X + Pad + offset.X);
                    Canvas.SetTop(control, at.Y + Pad + offset.Y);
                }
                _lines.InvalidateVisual();
                break;
        }
    }

    // the page being dragged from the palette, under the pointer
    private static Control Ghost(Point at)
    {
        var ghost = new Border
        {
            Width = PageGraph.BoxWidth,
            Height = PageGraph.BoxHeight,
            CornerRadius = new CornerRadius(8),
            BorderThickness = new Thickness(1),
            BorderBrush = B(WorkshopTheme.Accent),
            Background = B(Color.FromArgb(0x30, WorkshopTheme.Accent.R, WorkshopTheme.Accent.G, WorkshopTheme.Accent.B)),
        };
        Canvas.SetLeft(ghost, at.X - PageGraph.BoxWidth / 2);
        Canvas.SetTop(ghost, at.Y - PageGraph.BoxHeight / 2);
        return ghost;
    }

    // the drag let go: a dot on a target, a palette page into the graph, a box where it is
    private void Drop(PointerReleasedEventArgs e, bool click = false)
    {
        var drag = _drag;
        _overlay.Children.Clear();
        e.Pointer.Capture(null);
        if (drag is BoxDrag box)
        {
            if (box.Moved)
            {
                // the click that follows is not one (the button's Click clears the drag)
                if (!click)
                {
                    _drag = null;
                }
                var at = _at[box.Key];
                Avalonia.Threading.Dispatcher.UIThread.Post(() => _actions.MoveBox(box.Key, at.X, at.Y));
            }
            else
            {
                _drag = null;
            }
            return;
        }
        _drag = null;
        if (drag is null)
        {
            return;
        }
        var point = e.GetPosition(this);
        var moved = point - drag.Start;
        var inGraph = this.InputHitTest(point) is Visual over && over.FindAncestorOfType<Canvas>(includeSelf: true) == _canvas;
        var place = e.GetPosition(_canvas) - new Point(Pad + PageGraph.BoxWidth / 2, Pad + PageGraph.BoxHeight / 2);
        switch (drag)
        {
            case PaletteDrag palette when Math.Abs(moved.X) + Math.Abs(moved.Y) < 6:
                Avalonia.Threading.Dispatcher.UIThread.Post(() => _actions.AddPage(palette.Kind, null, null));
                break;
            case PaletteDrag palette when inGraph:
                Avalonia.Threading.Dispatcher.UIThread.Post(() => _actions.AddPage(palette.Kind, Math.Max(0, place.X), Math.Max(0, place.Y)));
                break;
            case DotDrag dot when Math.Abs(moved.X) + Math.Abs(moved.Y) >= 6:
                var target = TargetAt(point);
                if (target is EdgeTarget { Target: null } edge && FindTagged(point) is { } near)
                {
                    Avalonia.Threading.Dispatcher.UIThread.Post(() => _actions.AskCardNumber(dot.Dot, near));
                }
                else if (target is EdgeTarget { Target: { } to })
                {
                    Avalonia.Threading.Dispatcher.UIThread.Post(() => _actions.Link(dot.Dot, to));
                }
                else if (target is PageTarget page)
                {
                    Avalonia.Threading.Dispatcher.UIThread.Post(() => _actions.Link(dot.Dot, page));
                }
                else if (inGraph)
                {
                    Avalonia.Threading.Dispatcher.UIThread.Post(() => _actions.LinkToNewPage(dot.Dot, Math.Max(0, place.X), Math.Max(0, place.Y)));
                }
                break;
        }
    }

    // what is under the pointer: a page's or a way out's box (its target), an edge target, or nothing
    private object? TargetAt(Point point) => FindTagged(point)?.Tag;

    private Control? FindTagged(Point point)
    {
        for (var visual = this.InputHitTest(point) as Visual; visual is not null && visual != this; visual = visual.GetVisualParent())
        {
            if (visual is Control { Tag: PageTarget or EdgeTarget } control)
            {
                return control;
            }
        }
        return null;
    }

    // the lines under the boxes: down from a page to the boxes it leads to, round the right side back up to an earlier page
    private sealed class Lines(PageGraphLayout layout, IReadOnlyDictionary<string, Point> at) : Control
    {
        public override void Render(DrawingContext context)
        {
            var pen = new Pen(B(WorkshopTheme.Line2), 1.5);
            var back = new Pen(B(WorkshopTheme.Helper), 1.2, dashStyle: new DashStyle([4, 3], 0));
            var right = at.Values.Select(p => p.X + PageGraph.BoxWidth).DefaultIfEmpty(0).Max() + 14;
            foreach (var line in layout.Lines)
            {
                if (!at.TryGetValue(line.From, out var from) || !at.TryGetValue(line.To, out var to))
                {
                    continue;
                }
                var (w, h) = (PageGraph.BoxWidth, PageGraph.BoxHeight);
                var geometry = new StreamGeometry();
                using (var g = geometry.Open())
                {
                    if (to.Y <= from.Y + h / 2)
                    {
                        var a = new Point(from.X + w + Pad, from.Y + h / 2 + Pad);
                        var b = new Point(to.X + w + Pad, to.Y + h / 2 + Pad);
                        right += 14;
                        g.BeginFigure(a, false);
                        g.LineTo(new Point(right + Pad, a.Y));
                        g.LineTo(new Point(right + Pad, b.Y));
                        g.LineTo(b);
                        g.EndFigure(false);
                        Arrow(context, b, new Point(-1, 0), back);
                    }
                    else
                    {
                        var a = new Point(from.X + w / 2 + Pad, from.Y + h + Pad);
                        var b = new Point(to.X + w / 2 + Pad, to.Y + Pad);
                        g.BeginFigure(a, false);
                        g.CubicBezierTo(new Point(a.X, a.Y + 34), new Point(b.X, b.Y - 34), b);
                        g.EndFigure(false);
                        Arrow(context, b, new Point(0, 1), pen);
                    }
                }
                context.DrawGeometry(null, to.Y <= from.Y + h / 2 ? back : pen, geometry);
            }
        }

        // a small arrow head at <paramref name="tip"/> pointing along <paramref name="along"/>
        private static void Arrow(DrawingContext context, Point tip, Point along, Pen pen)
        {
            var side = new Point(-along.Y, along.X);
            context.DrawLine(pen, tip, tip - along * 7 + side * 4);
            context.DrawLine(pen, tip, tip - along * 7 - side * 4);
        }

        /// <summary>Where each line's words go: a forward line's at its middle, a back line's beside its upright.</summary>
        public static IEnumerable<(GraphLine Line, Point At)> WordsPlaces(PageGraphLayout layout)
        {
            var right = layout.Boxes.Select(b => b.X + b.Width).DefaultIfEmpty(0).Max() + 14;
            // two lines' words at the same place are set apart
            var taken = new List<Point>();
            foreach (var line in layout.Lines)
            {
                if (layout.Box(line.From) is not { } from || layout.Box(line.To) is not { } to)
                {
                    continue;
                }
                Point at;
                if (line.Back)
                {
                    right += 14;
                    at = new Point(right + 4, (from.Y + to.Y) / 2 + from.Height / 2);
                }
                else
                {
                    at = new Point((from.CenterX + to.CenterX) / 2 - 24, (from.Y + from.Height + to.Y) / 2);
                }
                while (taken.Any(t => Math.Abs(t.X - at.X) < 70 && Math.Abs(t.Y - at.Y) < 16))
                {
                    at = new Point(at.X, at.Y + 17);
                }
                taken.Add(at);
                yield return (line, at);
            }
        }
    }
}
