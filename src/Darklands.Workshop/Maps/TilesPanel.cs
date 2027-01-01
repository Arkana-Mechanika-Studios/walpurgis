using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform.Storage;
using Darklands.Content.Maps;
using Darklands.Workshop.Cards;
using Darklands.Workshop.MapPicker;
using Darklands.Workshop.RecordsPage;
using Darklands.Workshop.Shell;
using static Darklands.Workshop.CardsPage.CardsUi;

namespace Darklands.Workshop.Maps;

/// <summary>
/// The tiles of a map's own (docs/MODS.md "Tiles of your own"), in the place of the map: at the left the kinds of land with how many of their
/// pictures the author has drawn; beside them the kind chosen as it joins on a small land, and its sixteen pictures. A picture is dropped on
/// one of them, a whole sheet or a picture pack's folder anywhere. What the author has not drawn is shown pale, the game's own from the
/// player's copy; there is no way to save it.
/// </summary>
// Not in the original: the Workshop's page of a map's tiles.
internal sealed class TilesPanel : UserControl
{
    private const double KindsWidth = 232;

    private readonly RecordsProject _project;
    private readonly Action _close, _changed;
    private readonly Action<string> _say;
    private readonly StackPanel _kinds = new() { Spacing = 1 };
    private readonly StackPanel _middle = new() { Spacing = 12, Margin = new Thickness(16, 12) };
    private readonly ContentControl _bar = new();
    private readonly ScrollViewer _scroll = new();
    private readonly Dictionary<string, TileLook?> _looks = new(StringComparer.Ordinal);
    private readonly Dictionary<int, Button> _kindButtons = [];

    private OwnMap _map;
    private IReadOnlyList<MapFinding> _findings;
    private MapTileFiles? _files;
    private string _step = "";
    private bool _small;
    private string _signature = "";
    private TextBlock? _pointed;

    /// <summary>
    /// The tiles of <paramref name="map"/>; <paramref name="close"/> leads back to the map, <paramref name="changed"/> is told of each
    /// change.
    /// </summary>
    public TilesPanel(RecordsProject project, OwnMap map, IReadOnlyList<MapFinding> findings, Action close, Action changed, Action<string> say)
    {
        (_project, _map, _findings, _close, _changed, _say) = (project, map, findings, close, changed, say);
        var kinds = new Border
        {
            Width = KindsWidth, Background = B(WorkshopTheme.Side), BorderBrush = B(WorkshopTheme.Line), BorderThickness = new Thickness(0, 0, 1, 0),
            Child = new ScrollViewer { Content = new Border { Padding = new Thickness(8), Child = _kinds } },
        };
        _scroll.Content = _middle;
        DockPanel.SetDock(_bar, Dock.Top);
        DockPanel.SetDock(kinds, Dock.Left);
        var page = new DockPanel { Background = Brushes.Transparent, Children = { _bar, kinds, _scroll } };
        // (on one of the sixteen pictures the drop is that picture's, and does not come here)
        OwnMapPicture.TakeAllDrops(page, paths => BringAll(paths));
        Content = page;
        Kind = Used().FirstOrDefault() ?? TileKind.All[0];
        Show(map, findings);
    }

    /// <summary>The code of the map.</summary>
    public string Map => _map.Id;

    /// <summary>The kind of land shown.</summary>
    public TileKind Kind { get; private set; }

    /// <summary>Which of its sixteen pictures is chosen, or null.</summary>
    public int? Mask { get; private set; }

    /// <summary>The season shown, by the word in a file's name; "" the summer, and all the year without files for the seasons.</summary>
    public string Step => _step;

    /// <summary>The map's tiles as they stand, saved or not; null: it has none of its own.</summary>
    public MapTileFiles? Files => _files;

    /// <summary>What was said of the last change, or why there was none.</summary>
    public string Said { get; private set; } = "";

    /// <summary>
    /// The map and its tiles as they stand now, the same kind and picture chosen; made anew only when something is another.
    /// </summary>
    public void Show(OwnMap map, IReadOnlyList<MapFinding> findings)
    {
        (_map, _findings) = (map, findings);
        _files = map.Tiles;
        var signature = MapTiles.Signature(_files) + string.Join('\n', TileWords()) + "|" + string.Join(' ', Used().Select(k => k.Code));
        if (signature != _signature)
        {
            _signature = signature;
            _looks.Clear();
            Draw();
        }
    }

    /// <summary>Shows another kind of land.</summary>
    public void Choose(int code, int? mask = null)
    {
        (Kind, Mask) = (TileKind.Of(code) ?? Kind, mask);
        Said = "";
        Draw();
    }

    /// <summary>Shows another season ("" the summer).</summary>
    public void ShowSeason(string step)
    {
        (_step, Said) = (step, "");
        Draw();
    }

    private TileLook? Look => _looks.TryGetValue($"{_step}|{_small}", out var look) ? look
        : _looks[$"{_step}|{_small}"] = TileLook.Of(_project.Game.Files, $"{_project.Id}:{_map.Id}", _files, _step, _small);

    // what the check says of the tiles
    private IEnumerable<string> TileWords() => _findings.Where(f => f.Topic == MapTopic.Tiles).Select(f => f.Words);

    // the kinds the map's land has
    private IEnumerable<TileKind> Used()
    {
        if (_map.Ground is not { } ground || _map.Land is not { } land)
        {
            return [];
        }
        var there = new HashSet<int>();
        for (var i = 0; i < land.Columns * land.Rows; i++)
        {
            there.Add(ground.Cell(i % land.Columns, i / land.Columns) is >= Core.World.Terrain.FirstPlaceIcon ? TileKind.Places : ground.Cell(i % land.Columns, i / land.Columns));
        }
        return TileKind.All.Where(k => there.Contains(k.Code));
    }

    // ---- changing ----

    /// <summary>
    /// Takes a picture, a whole sheet or a picture pack's folder into the map, dropped on the picture <paramref name="mask"/> of the kind
    /// shown or (null) beside them. Returns why it was refused, or null.
    /// </summary>
    public string? Bring(string path, int? mask) => Take(TileDrops.Bring(path, mask is { } on ? (Kind.Code, on) : null, Kind.Code, _step, _files));

    /// <summary>Takes several files at once, each what its name says, in one step. Returns why it was refused, or null.</summary>
    public string? BringAll(IReadOnlyList<string> paths) => paths.Count == 1 ? Bring(paths[0], null) : Take(TileDrops.BringAll(paths, Kind.Code, _step, _files));

    /// <summary>Takes the picture chosen out, or with null the whole sheet the kind is on, in the season shown.</summary>
    public string? TakeOut(int? mask) => Take(TileDrops.TakeOut(Kind.Code, mask, _step, _files));

    /// <summary>Takes out all the pictures of its own the kind shown has.</summary>
    public string? TakeOutKind() => Take(TileDrops.TakeOutKind(Kind, _files));

    private string? Take(TileTake take)
    {
        var refused = _map.Draft.Fixed ?? take.Refused ?? _project.ChangeTiles(_map.Id, take.Label, take.Files);
        Said = refused ?? take.Said;
        _say(Said);
        var drawn = _draws;
        if (refused is null)
        {
            _changed();
        }
        // (a change is mostly drawn by now: the page of the map told of the map as it is after it)
        if (_draws == drawn)
        {
            Draw();
        }
        return refused;
    }

    /// <summary>Writes the sheet to draw on for the kind shown. Returns why it could not be written, or null.</summary>
    public string? SaveSheet(string path)
    {
        try
        {
            Rendering.PngCodec.Write(TileSheet.Of(Kind.Code / MapTileFiles.Sheet), path);
            Said = $"Saved {Path.GetFileName(path)}. Draw on a layer of its own under the lines, hide the lines, and drop the picture here.";
            _say(Said);
            Draw();
            return null;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            Said = $"{Path.GetFileName(path)} cannot be written: {e.Message}";
            _say(Said);
            Draw();
            return e.Message;
        }
    }

    // asks for a file; what was chosen is brought in like one that is dropped
    private async Task Ask(int? mask)
    {
        if (TopLevel.GetTopLevel(this)?.StorageProvider is { } storage && await storage.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = mask is null ? "A whole sheet of tiles" : $"A picture for {Kind.Words}", AllowMultiple = false,
            FileTypeFilter = [new FilePickerFileType("Pictures (PNG)") { Patterns = ["*.png"] }],
        }).ConfigureAwait(true) is [var file, ..] && file.TryGetLocalPath() is { } path)
        {
            Bring(path, mask);
        }
    }

    private async Task AskSheet()
    {
        if (TopLevel.GetTopLevel(this)?.StorageProvider is { } storage && await storage.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            Title = "Where to save the sheet to draw on", SuggestedFileName = "tiles to draw on.png", DefaultExtension = "png",
        }).ConfigureAwait(true) is { } file && file.TryGetLocalPath() is { } path)
        {
            SaveSheet(path);
        }
    }

    // ---- drawing the page ----

    // how often the page was made anew
    private int _draws;

    // (what has the keyboard keeps it: the buttons are made anew)
    private void Draw()
    {
        _draws++;
        var focused = _kindButtons.Values.Any(b => b.IsFocused);
        var (place, held) = (_scroll.Offset, _middle.IsKeyboardFocusWithin ? Mask : null);
        _bar.Content = Bar();
        DrawKinds();
        DrawMiddle(held);
        if (focused)
        {
            _kindButtons[Kind.Code].Focus();
        }
        _scroll.UpdateLayout();
        _scroll.Offset = place;
    }

    private Control Bar()
    {
        var back = WorkshopTheme.Outline(new TextBlock { Text = "Back to the map", FontSize = 13 });
        back.Padding = new Thickness(10, 4);
        back.Click += (_, _) => _close();
        var tools = new WrapPanel { Orientation = Orientation.Horizontal, ItemSpacing = 10, LineSpacing = 6 };
        tools.Children.Add(Tips.Set(back, "Closes the tiles and shows the map again. (Esc)"));
        tools.Children.Add(new TextBlock
        {
            Text = $"The tiles of {_map.Name}", FontSize = 16, FontWeight = FontWeight.SemiBold, VerticalAlignment = VerticalAlignment.Center,
            MaxWidth = 320, TextTrimming = TextTrimming.CharacterEllipsis,
        });
        tools.Children.Add(Tips.Set(Segmented([.. TileLook.Seasons.Select(s => (s.Step.Length == 0 ? "summer" : s.Step, s.Words))],
            _step.Length == 0 ? "summer" : _step, key => ShowSeason(key == "summer" ? "" : key), out _),
            "The season shown. A picture dropped here is for this season; those of the summer are seen all the year where a season has none."));
        tools.Children.Add(Tips.Set(Segmented([("full", "Large"), ("small", "320x200")], _small ? "small" : "full", key =>
        {
            _small = key == "small";
            Draw();
        }, out _), "Large: as you made them. 320x200: as in the game's own small picture, in its colours."));
        return new Border
        {
            Background = B(WorkshopTheme.Side), BorderBrush = B(WorkshopTheme.Line), BorderThickness = new Thickness(0, 0, 0, 1), Padding = new Thickness(12, 8),
            Child = tools,
        };
    }

    // how many of a kind's pictures are the author's in the season shown
    private int Own(TileKind kind) => Look is { } look ? kind.Masks.Count(m => look.StepOf(kind.Code, m) is not null) : 0;

    private static string Count(int number) => number.ToString(System.Globalization.CultureInfo.InvariantCulture);

    // the kinds the map uses first, then the others
    private void DrawKinds()
    {
        _kinds.Children.Clear();
        _kindButtons.Clear();
        var used = Used().ToList();
        foreach (var (title, kinds) in new[] { ("On this map", used), ("Not on this map", TileKind.All.Except(used).ToList()) })
        {
            if (kinds.Count == 0)
            {
                continue;
            }
            var head = Words(title, 12, WorkshopTheme.Muted);
            head.Margin = new Thickness(6, _kinds.Children.Count == 0 ? 2 : 12, 0, 4);
            _kinds.Children.Add(head);
            foreach (var kind in kinds)
            {
                var button = KindButton(kind);
                _kindButtons[kind.Code] = button;
                _kinds.Children.Add(button);
            }
        }
    }

    private Button KindButton(TileKind kind)
    {
        var (own, all) = (Own(kind), kind.Masks.Count);
        var count = own == 0 ? "the game's" : $"{Count(own)} of {Count(all)}";
        var row = new DockPanel();
        if (Look is { } look)
        {
            var face = Face(look.On(kind.Code, kind.Code == TileKind.Places ? kind.Masks[0] : MapTileFiles.Sheet - 1, pale: false), 32, 24);
            face.Margin = new Thickness(0, 0, 8, 0);
            DockPanel.SetDock(face, Dock.Left);
            row.Children.Add(face);
        }
        if (Trouble(kind).Any())
        {
            var sign = ShellUi.LevelMark(MessageLevel.Warning, 14);
            DockPanel.SetDock(sign, Dock.Right);
            row.Children.Add(sign);
        }
        var words = Words(kind.Letter.Length > 0 ? $"{kind.Words}  {kind.Letter}" : kind.Words, 12.5);
        row.Children.Add(new StackPanel { Children = { words, Words(count, 11.5, own > 0 ? WorkshopTheme.Accent : WorkshopTheme.Helper) } });
        var button = WorkshopTheme.Ghost(row);
        button.HorizontalAlignment = HorizontalAlignment.Stretch;
        button.HorizontalContentAlignment = HorizontalAlignment.Stretch;
        button.Padding = new Thickness(6, 4);
        button.Background = kind == Kind ? B(WorkshopTheme.AccentSoft) : Brushes.Transparent;
        AutomationProperties.SetName(button, $"{kind.Words}: {count}");
        button.Click += (_, _) => Choose(kind.Code);
        return button;
    }

    // what the check says that names a picture of this kind
    private IEnumerable<string> Trouble(TileKind kind)
    {
        var name = Platform.MapIcons.Tile(kind.Code, 0).Replace('\\', '/');
        return TileWords().Where(w => w.Contains(name[..^1], StringComparison.OrdinalIgnoreCase));
    }

    private void DrawMiddle(int? keyboardOn)
    {
        _middle.Children.Clear();
        var title = Kind.Letter.Length > 0 ? $"{Kind.Words}, the letter {Kind.Letter}" : Kind.Words;
        _middle.Children.Add(new TextBlock { Text = title, FontSize = 18, FontWeight = FontWeight.SemiBold, TextWrapping = TextWrapping.Wrap });
        _middle.Children.Add(Words(StandWords(), 13));
        if (Said.Length > 0)
        {
            _middle.Children.Add(new Border
            {
                Background = B(WorkshopTheme.Surface), CornerRadius = new CornerRadius(8), Padding = new Thickness(12, 8), HorizontalAlignment = HorizontalAlignment.Left,
                Child = Words(Said, 13),
            });
        }
        foreach (var words in Trouble(Kind).Concat(TileWords().Where(w => !TileKind.All.Any(k => Trouble(k).Contains(w)))).Distinct())
        {
            var row = new DockPanel();
            var sign = ShellUi.LevelMark(MessageLevel.Warning);
            sign.Margin = new Thickness(0, 2, 8, 0);
            sign.VerticalAlignment = VerticalAlignment.Top;
            DockPanel.SetDock(sign, Dock.Left);
            row.Children.Add(sign);
            row.Children.Add(Words(char.ToUpperInvariant(words[0]) + words[1..] + ".", 13));
            _middle.Children.Add(row);
        }
        if (Look is not { } look)
        {
            _middle.Children.Add(Words("The game's own tiles cannot be read from your copy of the game, so none are shown here.", 13, WorkshopTheme.Warn));
            return;
        }
        var parts = new WrapPanel { Orientation = Orientation.Horizontal, ItemSpacing = 20, LineSpacing = 16 };
        parts.Children.Add(Sample(look));
        parts.Children.Add(Sixteen(look, keyboardOn));
        _middle.Children.Add(parts);
        _middle.Children.Add(Tools(look));
    }

    // "Woods has 12 of 16 pictures of yours; the game draws the rest." and what a season without a picture shows
    private string StandWords()
    {
        var (own, all) = (Own(Kind), Kind.Masks.Count);
        var words = own == 0 ? $"All {Count(all)} pictures are the game's own."
            : own == all ? $"All {Count(all)} pictures are yours." : $"{Count(own)} of {Count(all)} pictures are yours; the game draws the rest.";
        if (Kind.Code == 0)
        {
            words += own == 0 ? " The game draws no picture on the plain, only its colour." : "";
        }
        if (_step.Length > 0 && _files is { FollowsPalette: true })
        {
            return words + " They turn with the game's colours, so a season needs no pictures.";
        }
        if (_step.Length > 0 && own > 0 && Look is { } look)
        {
            var without = Kind.Masks.Count(m => look.StepOf(Kind.Code, m) is "");
            words += without == 0 ? "" : without == own ? $" None is for {Season}: those of all the year are shown."
                : $" {Count(without)} of them have none for {Season}: there the one of all the year is shown.";
        }
        return words;
    }

    private string Season => TileLook.Seasons.First(s => s.Step == _step).Words.ToLowerInvariant();

    // ---- the sample land ----

    // (at this size the land and the sixteen pictures stand beside each other in a window of 1280, and one alone fits into one of 900)
    private const double SampleScale = 0.5;

    // the land with every one of the pictures: the one under the pointer is marked in both, a click chooses it
    private Control Sample(TileLook look)
    {
        var land = SampleLand.Of(Kind.Code);
        var picture = Face(look.Land(land), TileLook.LandWidth * SampleScale, TileLook.LandHeight * SampleScale);
        AutomationProperties.SetName(picture, $"A made-up land with all the pictures of {Kind.Words}");
        var marks = new Canvas { Width = picture.Width, Height = picture.Height, Background = Brushes.Transparent };
        _pointed = Words("", 12.5, WorkshopTheme.Muted);
        _pointed.MinHeight = 18;
        void Mark(int? mask, bool chosen)
        {
            for (var row = 0; row < SampleLand.Rows && mask is not null; row++)
            {
                for (var column = 0; column < SampleLand.Columns; column++)
                {
                    if (land.Picture(column, row) == (Kind.Code, mask.Value) && TileLook.At(column, row) is var (x, y))
                    {
                        marks.Children.Add(Diamond(x * SampleScale, y * SampleScale, chosen ? WorkshopTheme.Accent : Colors.White));
                    }
                }
            }
        }
        int? pointed = null;
        void Point(int? mask)
        {
            if (mask == pointed && marks.Children.Count > 0)
            {
                return;
            }
            pointed = mask;
            marks.Children.Clear();
            Mark(mask == Mask ? null : mask, chosen: false);
            Mark(Mask, chosen: true);
            MarkInSixteen(mask);
            _pointed.Text = (mask ?? Mask) is { } now ? $"{Kind.Words}: {Kind.MaskWords(now)}." : "Point at a square to see which picture it has; click to choose it.";
        }
        int? At(PointerEventArgs e)
        {
            var at = e.GetPosition(marks);
            return TileLook.SquareAt(at.X / SampleScale, at.Y / SampleScale) is var (column, row) && land.Picture(column, row) is var (code, mask) && code == Kind.Code
                ? mask : null;
        }
        marks.PointerMoved += (_, e) => Point(At(e));
        marks.PointerExited += (_, _) => Point(null);
        marks.PointerPressed += (_, e) =>
        {
            if (At(e) is { } mask)
            {
                e.Handled = true;
                ChooseMask(mask);
            }
        };
        _pointMask = Point;
        Point(null);
        return new StackPanel { Spacing = 6, Width = picture.Width, Children = { new Panel { Children = { picture, marks } }, _pointed } };
    }

    private Action<int?> _pointMask = _ => { };

    private static Control Diamond(double x, double y, Color colour)
    {
        const double wide = TileLook.Width * SampleScale, half = TileDiamond.HalfHeight * TileLook.Scale * SampleScale;
        var middle = y + TileDiamond.DownInPicture * TileLook.Scale * SampleScale;
        Avalonia.Controls.Shapes.Polygon Line(Color of, double thick) => new()
        {
            Points = [new(x, middle), new(x + wide / 2, middle - half), new(x + wide, middle), new(x + wide / 2, middle + half)],
            Stroke = B(of), StrokeThickness = thick, IsHitTestVisible = false,
        };
        // (dark beneath, or it would not be seen on snow)
        return new Panel { IsHitTestVisible = false, Children = { Line(Colors.Black, 3.5), Line(colour, 1.5) } };
    }

    // ---- the sixteen pictures ----

    private const double PictureWidth = 88;

    private readonly Dictionary<int, Button> _sixteen = [];

    /// <summary>The buttons of the pictures of the kind shown, by which of the sixteen (the tests).</summary>
    internal IReadOnlyDictionary<int, Button> Pictures => _sixteen;

    // the pictures by how they join: across what goes on above, down what goes on below; the icons of places one after the other
    private Control Sixteen(TileLook look, int? keyboardOn)
    {
        _sixteen.Clear();
        var body = new StackPanel { Spacing = 6, Width = 4 * PictureWidth };
        body.Children.Add(Words(Kind.Code == TileKind.Places ? "An icon for each kind of place. Drop a picture on one of them, or click it."
            : "The sixteen pictures, by the corners at which the same land goes on. Drop a picture on one of them, or click it.", 12.5, WorkshopTheme.Muted));
        var grid = new WrapPanel { Orientation = Orientation.Horizontal };
        // (none, on the left, on the right, on both sides: above from column to column, below from row to row)
        foreach (var mask in Kind.Masks)
        {
            grid.Children.Add(_sixteen[mask] = PictureButton(look, mask));
        }
        body.Children.Add(grid);
        if (keyboardOn is { } on && _sixteen.TryGetValue(on, out var again))
        {
            again.AttachedToVisualTree += (_, _) => again.Focus();
        }
        MarkInSixteen(null);
        return body;
    }

    private Button PictureButton(TileLook look, int mask)
    {
        var step = look.StepOf(Kind.Code, mask);
        var picture = Face(look.On(Kind.Code, mask, pale: step is null), TileLook.Width, TileLook.Height);
        var shown = new Panel { Children = { picture } };
        if (Kind.Code != TileKind.Places)
        {
            shown.Children.Add(Sides(mask));
        }
        var whose = step is null ? "the game's" : step.Length == 0 && _step.Length > 0 ? "of all year" : "yours";
        var words = Words(whose, 11, step is null ? WorkshopTheme.Helper : WorkshopTheme.Accent, wrap: false);
        words.HorizontalAlignment = HorizontalAlignment.Center;
        var face = new StackPanel { Spacing = 3, HorizontalAlignment = HorizontalAlignment.Center, Children = { shown, words } };
        if (Kind.Code == TileKind.Places)
        {
            // what the icon is, to be read without pointing at it: a castle and a fortress look much alike
            face.Children.Insert(1, new TextBlock
            {
                Text = Capital(Kind.MaskWords(mask)), FontSize = 11, LineHeight = 13, TextWrapping = TextWrapping.Wrap,
                TextAlignment = TextAlignment.Center, MaxWidth = PictureWidth - 4,
            });
        }
        // (the frame is the button's content: a button under the pointer has its own colours)
        var frame = new Border
        {
            Width = PictureWidth, Padding = new Thickness(0, 5), CornerRadius = new CornerRadius(6), BorderThickness = new Thickness(1.5),
            Child = face,
        };
        var button = WorkshopTheme.Ghost(frame);
        (button.Padding, button.VerticalAlignment) = (new Thickness(0), VerticalAlignment.Top);
        var what = $"{Kind.Words}, {Kind.MaskWords(mask)}: {whose}";
        AutomationProperties.SetName(button, what);
        Tips.Set(button, $"{Capital(what)}. Drop a PNG here, or click to choose this one.");
        button.Click += (_, _) => ChooseMask(mask);
        button.PointerEntered += (_, _) => _pointMask(mask);
        button.PointerExited += (_, _) => _pointMask(null);
        // (several at once are for this one only by their names)
        OwnMapPicture.TakeAllDrops(button, paths => _ = paths.Count == 1 ? Bring(paths[0], mask) : BringAll(paths));
        return button;
    }

    private static string Capital(string words) => char.ToUpperInvariant(words[0]) + words[1..];

    // four small dots round a picture, bright where the same land goes on
    private static Control Sides(int mask)
    {
        var sides = new Canvas { Width = TileLook.Width, Height = TileLook.Height, IsHitTestVisible = false };
        for (var side = 0; side < 4; side++)
        {
            var on = (mask & 1 << side) != 0;
            var dot = new Avalonia.Controls.Shapes.Ellipse
            {
                Width = 7, Height = 7, Fill = on ? B(WorkshopTheme.Accent) : B(Color.FromArgb(0x90, 0, 0, 0)), Stroke = B(on ? Colors.Black : Color.FromArgb(0x90, 0xFF, 0xFF, 0xFF)),
                StrokeThickness = 0.8,
            };
            Canvas.SetLeft(dot, side % 2 == 0 ? 2 : TileLook.Width - 9);
            Canvas.SetTop(dot, side < 2 ? 2 : TileLook.Height - 9);
            sides.Children.Add(dot);
        }
        return sides;
    }

    private void MarkInSixteen(int? pointed)
    {
        foreach (var (mask, button) in _sixteen)
        {
            ((Border)button.Content!).BorderBrush = mask == Mask ? B(WorkshopTheme.Accent) : mask == pointed ? Brushes.White : Brushes.Transparent;
        }
    }

    private void ChooseMask(int mask)
    {
        Mask = Mask == mask ? null : mask;
        Draw();
    }

    // ---- what can be done ----

    private Control Tools(TileLook look)
    {
        var body = new StackPanel { Spacing = 10 };
        var row = new WrapPanel { Orientation = Orientation.Horizontal, ItemSpacing = 6, LineSpacing = 6 };
        void Tool(string words, string icon, Action click, string tip, bool on = true)
        {
            var tool = WorkshopTheme.Outline(WorkshopTheme.IconText(icon, words, 14));
            (tool.Padding, tool.IsEnabled) = (new Thickness(10, 4), on && _map.Draft.Fixed is null);
            ToolTip.SetShowOnDisabled(tool, true);
            tool.Click += (_, _) => click();
            row.Children.Add(Tips.Set(tool, _map.Draft.Fixed ?? tip));
        }
        if (Mask is { } mask)
        {
            var own = _files?.Singles.ContainsKey((Kind.Code, mask, _step)) == true;
            Tool("Choose a picture…", "image", () => _ = Ask(mask), $"A PNG for {Kind.Words}, {Kind.MaskWords(mask)}{(_step.Length > 0 ? $", in {Season}" : "")}. "
                + "Four wide to three high, as 64x48; see-through where the ground is to be seen.");
            Tool("Take this picture out", "x", () => TakeOut(mask), own ? "Its file goes to the Workshop's put-aside folder with the next Save; Ctrl+Z brings it back."
                : look.StepOf(Kind.Code, mask) is null ? "This one is the game's own." : "It is not a picture of its own in this season: it comes from the sheet, or from all the year.", own);
        }
        if (_files?.Singles.Keys.Any(k => k.Code == Kind.Code) == true)
        {
            Tool("Take all of this kind out", "x", () => TakeOutKind(), $"Takes out every picture of its own of {Kind.Words}, for all seasons. A sheet stays.");
        }
        var sheet = Kind.Code < MapTileFiles.Sheet ? "first" : "second";
        Tool("Choose a whole sheet…", "folder", () => _ = Ask(null), $"One PNG with sixteen by sixteen tiles, 256x192 or 2, 3 and up to 16 times as large. "
            + $"{Kind.Words} is on the {sheet} one.");
        if (_files?.Sheets.ContainsKey((Kind.Code / MapTileFiles.Sheet, _step)) == true)
        {
            Tool($"Take the {sheet} sheet out", "x", () => TakeOut(null), "Its file goes to the Workshop's put-aside folder with the next Save; Ctrl+Z brings it back.");
        }
        var draw = WorkshopTheme.Outline(WorkshopTheme.IconText("save", "A sheet to draw on…", 14));
        draw.Padding = new Thickness(10, 4);
        draw.Click += (_, _) => _ = AskSheet();
        row.Children.Add(Tips.Set(draw, $"Saves an empty picture with thin lines round each tile of the {sheet} sheet, and dots where the same land goes on. "
            + "Nothing of the game's is on it."));
        body.Children.Add(row);
        body.Children.Add(Words("You can also drop a whole sheet, or the folder of a picture pack, anywhere on this page. Pictures are copied into the map's folder "
            + "as they are, with the next Save. The tiles are seen on this map only.", 12.5, WorkshopTheme.Helper));
        return body;
    }

    private static Image Face(ArgbImage image, double width, double height)
    {
        var face = new Image { Source = Bitmap(image), Width = width, Height = height, Stretch = Stretch.Fill };
        RenderOptions.SetBitmapInterpolationMode(face, width < image.Width ? BitmapInterpolationMode.HighQuality : BitmapInterpolationMode.None);
        return face;
    }
}
