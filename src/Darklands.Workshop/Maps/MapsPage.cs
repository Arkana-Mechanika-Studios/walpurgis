using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using Avalonia.VisualTree;
using Darklands.Content.Maps;
using Darklands.Simulation;
using Darklands.Simulation.Overland;
using Darklands.Workshop.CardEditor;
using Darklands.Workshop.MapPicker;
using Darklands.Workshop.RecordsPage;
using Darklands.Workshop.Shell;
using static Darklands.Workshop.CardsPage.CardsUi;

namespace Darklands.Workshop.Maps;

/// <summary>
/// The page of the mod's own maps (New in this mod › Maps; docs/MODS.md "A map of your own"): the map fills it, with a panel at the right
/// that tells of the town or place chosen, or of the map itself, and a Try that begins on the map. What it changes is in MapsPage.Edits.cs. A
/// map the mod has not yet is brought in with <see cref="BringInMap"/>. On a narrow page the panel lies over the map's right side while
/// something is chosen, and the kinds to show fold into one button.
/// </summary>
// Not in the original: the Workshop's page of maps.
internal sealed partial class MapsPage : UserControl
{
    /// <summary>The page's width below which the panel lies over the map.</summary>
    public const double Narrow = 900;

    private const double PanelWidth = 340;

    private readonly RecordsProject _project;
    private readonly Func<Func<GameScenario>, string> _tryer;
    private readonly Action<string> _say;
    private readonly Grid _body = new() { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
    private readonly Border _panel = new() { Background = B(WorkshopTheme.Surface), BorderBrush = B(WorkshopTheme.Line), BorderThickness = new Thickness(1, 0, 0, 0),
        Width = PanelWidth };
    private readonly ScrollViewer _panelScroll = new();
    private readonly TextBlock _looked = Words("", 12.5, WorkshopTheme.Muted);
    private readonly ContentControl _kinds = new();
    private readonly ContentControl _top = new();
    private Button? _aboutMap;

    // the map shown and the reading it was drawn from; the marks hidden and the time of a Try stay from map to map
    private string? _shown;
    private OwnMap? _drawn;
    private string _offered = "";
    private readonly HashSet<string> _hidden = new(StringComparer.Ordinal);
    private IReadOnlyList<MapFinding> _findings = [];
    private MapSquares? _squares;
    private bool _panelOpen;

    // the check of the map shown is done, and why it could not be made
    private bool _walked;
    private string? _notWalked;

    /// <summary>
    /// The page over <paramref name="project"/>; <paramref name="tryer"/> saves, checks and starts the game, <paramref name="say"/> writes to
    /// the status bar.
    /// </summary>
    public MapsPage(RecordsProject project, Func<Func<GameScenario>, string> tryer, Action<string> say)
    {
        (_project, _tryer, _say) = (project, tryer, say);
        _panel.Child = _panelScroll;
        SizeChanged += (_, _) =>
        {
            Fit();
            ShowStep();
        };
        // the files may have been changed in a text editor meanwhile: looked at again when the window is come back to
        AttachedToVisualTree += (_, _) =>
        {
            if (TopLevel.GetTopLevel(this) is Window window)
            {
                window.Activated += CameBack;
            }
        };
        DetachedFromVisualTree += (_, e) =>
        {
            if (e.Root is Window window)
            {
                window.Activated -= CameBack;
            }
        };
        KeyDown += OnKey;
        _panel.AddHandler(LostFocusEvent, PanelLeft, RoutingStrategies.Bubble);
        WatchClicks();
        // (the panel's boxes keep their words in a moment: here at once)
        project.Changing += KeepTyped;
    }

    // what is typed in a box of the panel is kept now: it belongs to what the panel shows until then
    private void KeepTyped()
    {
        OpenBoxes.HandIn(this);
        KeepNow();
    }

    /// <summary>The mod the page shows.</summary>
    public RecordsProject Project => _project;

    /// <summary>The map shown, or null: the mod has none, or one is being brought in.</summary>
    public OwnMap? Map => _drawn;

    /// <summary>The map's view, or null: no map, or its land cannot be read.</summary>
    public MapView? View { get; private set; }

    /// <summary>The town or place chosen, or null.</summary>
    public OwnSpot? Chosen => View?.ChosenSpot is { } number ? _drawn?.Spot(number) : null;

    /// <summary>The form that brings a map in, while it is open.</summary>
    public BringInMap? BringingIn { get; private set; }

    /// <summary>The form that makes a new map, while it is open.</summary>
    public NewMapForm? Making { get; private set; }

    // a form stands in the place of the map
    private bool InForm => BringingIn is not null || Making is not null || AskingWhere is not null;

    /// <summary>When a Try begins.</summary>
    public MapTryTime Time { get; set; } = new();

    /// <summary>What the check says of the map shown, as last heard.</summary>
    public IReadOnlyList<MapFinding> Findings => _findings;

    /// <summary>The game's walk over the map as it is now is done: <see cref="Findings"/> are all of this map.</summary>
    public bool IsChecked => _walked;

    /// <summary>The words of the square looked at, under the map.</summary>
    public string LookedWords => _looked.Text ?? "";

    /// <summary>The panel is in sight.</summary>
    public bool PanelShown => _panel.IsVisible;

    /// <summary>The page is too narrow for a map and a panel side by side.</summary>
    public bool IsNarrow => Bounds.Width is > 0 and < Narrow;

    /// <summary>Opens a file in the program the player's system has for it (the tests put their own in its place).</summary>
    internal static Func<TopLevel?, string, Task<bool>> OpenFile { get; set; } = async (top, file) =>
        top?.Launcher is { } launcher && await launcher.LaunchFileInfoAsync(new FileInfo(file)).ConfigureAwait(true);

    // ---- what is shown ----

    /// <summary>The page again as the mod and the maps' files stand; the view and the choice stay when the map is still the same.</summary>
    public void Refresh()
    {
        if (InForm)
        {
            return;
        }
        if (_project.TakeFromDisk() is var (taken, asked) && taken.Count + asked.Count > 0)
        {
            if (taken.Count > 0)
            {
                _say(ModShell.ReadAgain(taken));
            }
            // (the sidebar's count, the number of changes not saved, the bar that asks)
            Changed?.Invoke();
        }
        var maps = _project.Maps;
        var map = maps.FirstOrDefault(m => m.Id == _shown) ?? (maps.Count > 0 ? maps[0] : null);
        if (map is null)
        {
            (_shown, _drawn, View, Tiles, Painting) = (null, null, null, null, false);
            Content = Empty();
        }
        else
        {
            // what stands above the map: the maps not used, and a choice between two versions of this one
            var offered = string.Join('\n', _project.MapsNotNamed()) + "\n-" + string.Join('\n', _project.MapsTakenOut)
                + "\n!" + string.Join('\n', _project.MapsChangedElsewhere) + "\n?" + string.Join('\n', _project.MapsNotRead);
            // a stroke that is held is of the map as it was: it is not painted on another, and that is said
            var lost = !_taking && !ReferenceEquals(map, _drawn) && View?.TakeBackStroke() == true;
            if (_offered != offered || View is null && map.Land is not null || !ReferenceEquals(map, _drawn) && !Follow(map))
            {
                _offered = offered;
                Draw(maps, map);
            }
            if (lost)
            {
                _say(LandStroke.Elsewhere);
            }
        }
    }

    private void CameBack(object? sender, EventArgs e)
    {
        if (!InForm && _drawn is { } drawn && !ReferenceEquals(_project.Maps.FirstOrDefault(m => m.Id == drawn.Id), drawn))
        {
            // the files are others now, and the panel is made anew: a word being typed in it is kept first
            TopLevel.GetTopLevel(this)?.FocusManager?.ClearFocus();
            KeepNow();
        }
        Refresh();
    }

    /// <summary>Shows the map <paramref name="id"/>, and on it a town or place, or a square (a problem clicked).</summary>
    public void GoTo(string? id, int? number, (int Column, int Row)? square)
    {
        KeepTyped();
        if (id is not null && _project.MapIds.Contains(id))
        {
            if (InForm)
            {
                // the form stands where the map is to be: it goes, and the map is drawn anew
                (BringingIn, Making, AskingWhere, _drawn, View) = (null, null, null, null, null);
            }
            _shown = id;
        }
        CloseTiles();
        Paint(false);
        Refresh();
        if (number is { } n && _drawn?.Spot(n) is { } spot)
        {
            Choose(spot.Number, centre: true);
        }
        else if (square is var (column, row))
        {
            Choose(null, centre: false);
            View?.LookAt((column, row));
            WhenLaidOut(() => View?.Centre(column, row));
        }
    }

    private void Draw(IReadOnlyList<OwnMap> maps, OwnMap map)
    {
        // another map, or this one needs a choice first: the brush is laid down
        Painting &= _drawn?.Id == map.Id && map.Land is not null && WhyNoChange is null;
        // the same map read again: looked at where it was, the same thing chosen
        var (looking, chosen) = _drawn?.Id == map.Id && View is { } old ? (old.Looking, old.ChosenSpot) : (null, null);
        (_shown, _drawn, _squares, _findings) = (map.Id, map, null, map.Findings);
        _reads = _project.MapReads(map.Id);
        (_walked, _notWalked, _tryWaits) = (false, null, null);
        View = map.Land is null ? null : new MapView(map, _project.Game.Files) { Start = looking };
        Control middle;
        if (View is { } view)
        {
            view.Hidden.UnionWith(_hidden);
            view.ChosenSpot = chosen is { } was ? map.Spot(was)?.Number : null;
            view.SpotChosen += number => Choose(number, centre: false);
            view.LookedChanged += SayLooked;
            view.PanelAsked += ToPanel;
            Listen(view);
            ShowChanged();
            ListenToBrush(view);
            view.MenuAsked += at => SquareMenu(at).ShowAt(view, showAtPointer: true);
            AutomationProperties.SetName(view,
                $"The map {map.Name}. Arrows look at a square, Enter chooses what stands there, and pressed again goes to its panel; Tab goes to the next town or place, F finds one by name, M moves the chosen one.");
            middle = view;
        }
        else
        {
            middle = new Border
            {
                Padding = new Thickness(28),
                Child = Words("The land of this map cannot be drawn yet: the panel says what is wrong with its files. "
                    + "Mend them in a text editor and come back to this window: they are read again.", 14, WorkshopTheme.Muted),
            };
        }
        Free(_looked);
        // under the map and the panel, as wide as the page: its words are cut nowhere
        var under = new Border { Background = B(WorkshopTheme.Side), Padding = new Thickness(12, 5), Child = _looked };
        _body.Children.Clear();
        _body.Children.Add(middle);
        _body.Children.Add(_panel);
        _top.Content = Bars(maps, map);
        DockPanel.SetDock(_top, Dock.Top);
        Free(_top);
        Free(_body);
        var page = new DockPanel { Children = { _top } };
        foreach (var choice in new[] { Elsewhere(map), NotRead(map) }.OfType<Control>())
        {
            choice.Margin = new Thickness(12, 8, 12, 0);
            DockPanel.SetDock(choice, Dock.Top);
            page.Children.Add(choice);
        }
        // a map that lies in the mod's folder and is not used: its bringing in was undone, or it was put there by hand
        foreach (var offer in _project.MapsTakenOut.Select(TakenOut).Concat(_project.MapsNotNamed().Select(NotNamed)))
        {
            offer.Margin = new Thickness(12, 8, 12, 0);
            DockPanel.SetDock(offer, Dock.Top);
            page.Children.Add(offer);
        }
        var asks = page.Children.Count > 1;
        Free(_step);
        DockPanel.SetDock(_step, Dock.Top);
        page.Children.Add(_step);
        DockPanel.SetDock(under, Dock.Bottom);
        page.Children.Add(under);
        page.Children.Add(_body);
        ShowPage(page, map, asks);
        SayLooked();
        ShowPanel();
        Fit();
        _ = Walked(map, TimeSpan.Zero);
    }

    private static void Free(Control control)
    {
        if (control.Parent is Panel panel)
        {
            panel.Children.Remove(control);
        }
        else if (control.Parent is Decorator decorator)
        {
            decorator.Child = null;
        }
    }

    // the game's walk over the map takes its time on a large one: its marks come when it is done. After a change it begins a moment later,
    // and not at all when there was another change meanwhile
    private async Task Walked(OwnMap map, TimeSpan after)
    {
        IReadOnlyList<(string Map, MapFinding Finding)> found;
        try
        {
            if (after > TimeSpan.Zero)
            {
                await Task.Delay(after).ConfigureAwait(true);
                if (!ReferenceEquals(map, _drawn))
                {
                    return;
                }
            }
            found = await _project.MapFindingsNow().ConfigureAwait(true);
        }
        catch (Exception e) when (e is not OutOfMemoryException)
        {
            // whatever it is, nobody waits for this task: it is told here or never
            if (ReferenceEquals(map, _drawn))
            {
                (_walked, _notWalked) = (true, "The map could not be checked, so it cannot be tried: " + e.Message);
                _say(_notWalked);
                ShowPanel();
                Checked?.Invoke();
                GoOnWithTry();
            }
            return;
        }
        // (after a stroke of the brush it may have been waited for, and be shown already)
        if (ReferenceEquals(map, _drawn) && !_walked)
        {
            Found(map, [.. found.Where(f => f.Map == map.Id).Select(f => f.Finding), .. FoundBeyond(map.Id, found)]);
        }
    }

    // the check of the map shown is done
    private void Found(OwnMap map, IReadOnlyList<MapFinding> found)
    {
        _walked = true;
        _findings = [.. map.Findings, .. found];
        ShowTrouble();
        _known = (map, found);
        _ = Judge(found);
        Tiles?.Show(map, _findings);
        // a word half typed is not taken away, nor a list just opened: the panel is made again once that is done
        _panelWaits = true;
        if (!IsTyping)
        {
            ShowWhatWaits();
        }
        Checked?.Invoke();
        GoOnWithTry();
    }

    private void ShowTrouble()
    {
        if (View is not { } view)
        {
            return;
        }
        view.Troubled = _findings.Where(f => f.Place is not null).GroupBy(f => f.Place!.Value).ToDictionary(g => g.Key, g => g.Any(f => f.IsProblem));
        view.Marks = [.. _findings.Where(f => f is { Place: null, Square: not null })
            .Select(f => new MapMark(f.Square!.Value.Column, f.Square.Value.Row, f.IsProblem ? WorkshopTheme.Bad : WorkshopTheme.Warn, Filled: true))];
        view.InvalidateVisual();
    }

    // ---- without a map ----

    private Control Empty()
    {
        var bring = WorkshopTheme.Primary(WorkshopTheme.IconText("folder", "Bring in a map I have…", 15));
        Tips.Set(bring, "Asks for a map's world.json, shows the map, and copies it into the mod when you say so. You can also drop the map's folder on this page.");
        bring.Click += async (_, _) => await AskForMap().ConfigureAwait(true);
        var make = WorkshopTheme.Primary(WorkshopTheme.IconText("plus", "Make a new map…", 15));
        Tips.Set(make, "Begins a map of the size you choose: an empty sea or grassland you paint yourself, or a ready-made land with two towns and a road.");
        make.Click += (_, _) => MakeNew();
        var page = new StackPanel { Spacing = 14, Margin = new Thickness(28, 22), MaxWidth = 720, HorizontalAlignment = HorizontalAlignment.Left };
        page.Children.Add(new TextBlock { Text = "Maps", FontSize = 22, FontWeight = FontWeight.SemiBold });
        page.Children.Add(Words("A map of your own is a new land beside the game's: its towns, villages and castles, its roads and seas. "
            + "Ships sail there from the game's harbours, a border leads there on foot, or a new game begins there.", 14));
        page.Children.Add(new WrapPanel { ItemSpacing = 10, LineSpacing = 8, Children = { make, bring } });
        var words = new WrapPanel { Orientation = Orientation.Horizontal };
        words.Children.Add(Words("Its land is painted here with a brush, or drawn in a text editor, one letter for each square.", 13, WorkshopTheme.Muted, wrap: false));
        words.Children.Add(ShellUi.Link("How the files are written", () => _ = TopLevel.GetTopLevel(this)?.Launcher.LaunchUriAsync(new Uri(WorkshopLinks.MapsReference)),
            "Opens the format of a map's files (docs/MODS.md, \"A map of your own\") in your web browser."));
        page.Children.Add(words);
        page.Children.AddRange(_project.MapsTakenOut.Select(TakenOut).Concat(_project.MapsNotNamed().Select(NotNamed)));
        OwnMapPicture.TakeDrops(page, BringIn);
        page.Background = Brushes.Transparent;
        return new ScrollViewer { Content = page };
    }

    // a map just taken out, or made here and undone after a Save: where its files are
    private Control TakenOut(string id) => new Border
    {
        Background = B(WorkshopTheme.Surface), CornerRadius = new CornerRadius(8), Padding = new Thickness(12, 8),
        Child = Words($"The map \"{id}\" {(_project.IsUnmade(id) ? "is" : "was taken")} out of the mod. The next Save moves its files from world/{id} to the Workshop's put-aside folder; "
            + $"{(_project.IsUnmade(id) ? "Redo (Ctrl+Y)" : "Undo (Ctrl+Z)")} brings it back, before the Save and after it.", 13),
    };

    // a map in the world folder that mod.json does not name: put there by hand, or its bringing in was undone
    private Control NotNamed(string id)
    {
        var take = WorkshopTheme.Outline(new TextBlock { Text = "Use it", FontSize = 13 });
        Tips.Set(take, $"Writes the map into the mod's mod.json (maps); the files in world/{id} stay as they are.");
        take.Click += (_, _) => BringIn(Path.Combine(_project.Folder, ModMapReader.Folder, id));
        var row = new DockPanel { Margin = new Thickness(0, 2) };
        DockPanel.SetDock(take, Dock.Right);
        row.Children.Add(take);
        row.Children.Add(Words($"The map \"{id}\" lies in the mod's folder world/{id}, but the mod does not name it, so the game does not see it.", 13));
        return new Border { Background = B(WorkshopTheme.Surface), CornerRadius = new CornerRadius(8), Padding = new Thickness(12, 8), Child = row };
    }

    // ---- bringing a map in ----

    private async Task AskForMap()
    {
        if (TopLevel.GetTopLevel(this)?.StorageProvider is { } storage && await storage.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = "The map's world.json", AllowMultiple = false, FileTypeFilter = [new FilePickerFileType("A map (world.json)") { Patterns = ["*.json"] }],
        }).ConfigureAwait(true) is [var file, ..] && file.TryGetLocalPath() is { } path)
        {
            BringIn(path);
        }
    }

    /// <summary>
    /// Shows a map's world.json, or the folder it is in, with what bringing it in would do (the choice of a file, a drop, the tests).
    /// </summary>
    public void BringIn(string path)
    {
        Tiles = null;
        Making = null;
        BringingIn = new BringInMap(_project, path, done: id =>
        {
            CloseForm(id);
            _say($"Brought in the map {_project.Maps.FirstOrDefault(m => m.Id == id)?.Name ?? id}. Save writes it into mod.json.");
            Changed?.Invoke();
        }, cancel: () => CloseForm(null));
        Content = BringingIn;
    }

    // the form goes, and the map is shown that came of it, or the one from before
    private void CloseForm(string? taken)
    {
        (BringingIn, Making, _drawn, View) = (null, null, null, null);
        _shown = taken ?? _shown;
        Refresh();
    }

    /// <summary>Opens the form that makes a new map (the buttons, the tests).</summary>
    public void MakeNew()
    {
        Tiles = null;
        BringingIn = null;
        Making = new NewMapForm(_project, done: id =>
        {
            CloseForm(id);
            var made = $"Made the map {_drawn?.Name ?? id}.";
            if (NextStep is null)
            {
                _say($"{made} Try starts the game on it; Paint the land changes it. Save writes it into mod.json.");
            }
            else
            {
                PaintNew();
                _say($"{made} The brush is in your hand: hold the left button and draw. Save writes the map into mod.json.");
            }
            Changed?.Invoke();
        }, cancel: () => CloseForm(null));
        Content = Making;
    }

    /// <summary>Raised when the mod changed: a map was brought in.</summary>
    public event Action? Changed;

    /// <summary>Raised when the check of the map shown is done: a Try can now begin, or not.</summary>
    public event Action? Checked;

    // ---- the tools ----

    // the first row: the map's name, finding, the zoom, and what is put down new; the second: which kinds are shown
    private Control Bars(IReadOnlyList<OwnMap> maps, OwnMap map)
    {
        var tools = new WrapPanel { Orientation = Orientation.Horizontal, ItemSpacing = 6, LineSpacing = 6 };
        if (maps.Count > 1)
        {
            var choose = new ComboBox { FontSize = 14, ItemsSource = maps.Select(m => m.Name).ToList(), SelectedIndex = maps.Select(m => m.Id).ToList().IndexOf(map.Id) };
            Tips.Set(choose, "The mod's maps: choose the one to see.");
            choose.SelectionChanged += (_, _) =>
            {
                if (choose.SelectedIndex >= 0)
                {
                    GoTo(maps[choose.SelectedIndex].Id, null, null);
                }
            };
            tools.Children.Add(choose);
        }
        else
        {
            tools.Children.Add(new TextBlock
            {
                Text = map.Name, FontSize = 16, FontWeight = FontWeight.SemiBold, VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 8, 0), MaxWidth = 260, TextTrimming = TextTrimming.CharacterEllipsis,
            });
        }
        if (View is { } view)
        {
            Find = new SearchPick([.. map.Spots.Where(s => s.At is not null).Select(s =>
                new HelpOption(s.Number.ToString(System.Globalization.CultureInfo.InvariantCulture), $"{s.Name}, {MapWords.Kind(s.Kind)}"))],
                "", "Find a town or place…", value => Choose(int.Parse(value, System.Globalization.CultureInfo.InvariantCulture), centre: true), optional: true);
            Tips.Set(Find, "Type part of a name and choose it: the map goes there. (F, with the map in the keyboard's hands)");
            tools.Children.Add(Find);
            void Tool(string words, string tip, Action click)
            {
                var tool = WorkshopTheme.Outline(new TextBlock { Text = words, FontSize = 13 });
                tool.Padding = new Thickness(10, 4);
                tool.Click += (_, _) => click();
                tools.Children.Add(Tips.Set(tool, tip));
            }
            Tool("−", "Shows more of the map. (the wheel, or −)", () => view.ZoomBy(1 / 1.4));
            Tool("+", "Shows the middle of the map larger; close up, the land is drawn as the player sees it. (the wheel, or +)", () => view.ZoomBy(1.4));
            Tool("Whole map", "Shows the whole map. (0)", view.ShowWhole);
            if (WhyNoChange is null && Painting)
            {
                tools.Children.Add(PaintButton());
            }
            else if (WhyNoChange is null)
            {
                tools.Children.Add(NewTown());
                tools.Children.Add(NewPlace());
                tools.Children.Add(NewBorder());
                tools.Children.Add(PaintButton());
            }
        }
        _aboutMap = WorkshopTheme.Outline(new TextBlock { Text = "About the map", FontSize = 13 });
        _aboutMap.Padding = new Thickness(10, 4);
        // while the land is painted the map has the room: what is no use then is put away
        _aboutMap.IsVisible = !Painting;
        Tips.Set(_aboutMap, "Who can come here, the ships, the game's quests, the small map and the map's files.");
        _aboutMap.Click += (_, _) =>
        {
            Choose(null, centre: false);
            _panelOpen = true;
            ShowPanel();
        };
        tools.Children.Add(_aboutMap);
        _tools = tools;
        var another = WorkshopTheme.Ghost(WorkshopTheme.IconText("plus", "Another map…", 14), "Makes another map, or brings in one you have; a mod may have several.");
        another.VerticalAlignment = VerticalAlignment.Top;
        another.IsVisible = !Painting;
        var make = new MenuItem { Header = "Make a new map…" };
        make.Click += (_, _) => MakeNew();
        var bring = new MenuItem { Header = "Bring in a map I have…" };
        bring.Click += async (_, _) => await AskForMap().ConfigureAwait(true);
        another.Flyout = new MenuFlyout { Items = { make, bring } };
        DockPanel.SetDock(another, Dock.Right);
        _another = another;
        _first = new DockPanel { Children = { tools } };
        _rows = new StackPanel { Spacing = 6, Children = { _first } };
        PlaceKinds();
        return new Border
        {
            Background = B(WorkshopTheme.Side), BorderBrush = B(WorkshopTheme.Line), BorderThickness = new Thickness(0, 0, 0, 1), Padding = new Thickness(12, 8),
            Child = _rows,
        };
    }

    // the tools, the row they are in, and the rows it is the first of; and the button at that row's end
    private Panel? _tools, _first, _rows;
    private Control? _another;

    // the kinds to show have a row of their own and another map the end of the first; on a narrow page both are among the tools, the kinds in
    //   one button
    private void PlaceKinds()
    {
        if (_another is not { } another || _tools is null || _first is null || _rows is null)
        {
            return;
        }
        Free(_kinds);
        Free(another);
        if (IsNarrow)
        {
            _tools.Children.Add(_kinds);
            _tools.Children.Add(another);
        }
        else
        {
            _rows.Children.Add(_kinds);
            _first.Children.Insert(0, another);
        }
        PlaceBrushes(_rows);
    }

    /// <summary>The search by name on the row of tools, or null without a land.</summary>
    public SearchPick? Find { get; private set; }

    // "Show:" with a tick for each group of kinds the map has, which is the marks' legend too; in one button on a narrow page
    private void ShowKinds()
    {
        if (_drawn is not { } map || View is not { } view)
        {
            _kinds.Content = null;
            return;
        }
        var ticks = new WrapPanel { Orientation = Orientation.Horizontal, ItemSpacing = 8, LineSpacing = 2 };
        foreach (var group in MapWords.Groups)
        {
            var kinds = map.Spots.Where(s => MapWords.GroupOf(s.Kind) == group).GroupBy(s => s.Kind).ToDictionary(g => g.Key, g => g.Count());
            if (kinds.Count == 0)
            {
                continue;
            }
            var words = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 5 };
            foreach (var kind in group.Kinds.Where(k => kinds.ContainsKey(k.Kind)))
            {
                words.Children.Add(Sign(kind.Kind));
            }
            string Count(int number) => number.ToString(System.Globalization.CultureInfo.InvariantCulture);
            words.Children.Add(new TextBlock { Text = $"{group.Words} {Count(kinds.Values.Sum())}", FontSize = 12.5, VerticalAlignment = VerticalAlignment.Center });
            var tick = new CheckBox { Content = words, IsChecked = !_hidden.Contains(group.Key), MinHeight = 0, Padding = new Thickness(5, 0, 0, 0) };
            tick.IsCheckedChanged += (_, _) =>
            {
                _ = tick.IsChecked == true ? _hidden.Remove(group.Key) : _hidden.Add(group.Key);
                view.Hidden.Clear();
                view.Hidden.UnionWith(_hidden);
                view.InvalidateVisual();
            };
            ticks.Children.Add(Tips.Set(tick, string.Join("\n",
                group.Kinds.Where(k => kinds.ContainsKey(k.Kind)).Select(k => $"{k.Letter}  {k.Words}: {Count(kinds[k.Kind])}"))));
        }
        if (IsNarrow)
        {
            var fold = WorkshopTheme.Outline(WorkshopTheme.IconText("eye", _hidden.Count == 0 ? "Show: everything" : "Show: a choice", 14));
            fold.Padding = new Thickness(10, 4);
            fold.Flyout = new Flyout { Content = new Border { MaxWidth = 420, Padding = new Thickness(6), Child = ticks }, Placement = PlacementMode.BottomEdgeAlignedLeft };
            fold.Flyout.Closed += (_, _) => ShowKinds();
            _kinds.Content = Tips.Set(fold, "Which kinds of places have a mark on the map, and what the letters mean.");
        }
        else
        {
            var row = new DockPanel();
            var show = Words("Show:", 13, WorkshopTheme.Muted, wrap: false);
            show.Margin = new Thickness(0, 0, 10, 0);
            show.VerticalAlignment = VerticalAlignment.Center;
            DockPanel.SetDock(show, Dock.Left);
            row.Children.Add(show);
            row.Children.Add(ticks);
            _kinds.Content = row;
        }
    }

    /// <summary>A kind's mark as the map has it, for the legend and the panel.</summary>
    public static Control Sign(string kind) => new Border
    {
        Width = 17, Height = 17, CornerRadius = new CornerRadius(9), Background = B(MapWords.GroupOf(kind).Colour),
        BorderBrush = Brushes.White, BorderThickness = new Thickness(1.2), VerticalAlignment = VerticalAlignment.Center,
        Child = new TextBlock
        {
            Text = MapWords.LetterOf(kind), FontSize = 10, FontWeight = FontWeight.SemiBold, Foreground = Brushes.White,
            HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
        },
    };

    // ---- choosing ----

    /// <summary>
    /// Chooses a town or place (null: none), and brings it into the middle when <paramref name="centre"/> says so or it is out of sight.
    /// </summary>
    public void Choose(int? number, bool centre)
    {
        if (View is not { } view || _drawn is not { } map)
        {
            return;
        }
        KeepTyped();
        view.ChosenSpot = number;
        (view.ChosenBorder, view.ComesOut) = (null, null);
        _panelOpen = number is not null;
        CoverMap();
        if (number is { } n && map.Spot(n)?.At is var (column, row))
        {
            if (centre)
            {
                // gone to by its name or from a problem: the line under the map tells of its square, not of one looked at before
                view.LookAt((column, row));
            }
            WhenLaidOut(() =>
            {
                // on a narrow page the panel hides the right side of the map, which then moves aside (WorldMapView.Covered)
                var free = new Rect(0, 0, view.Bounds.Width - view.Covered, view.Bounds.Height);
                if (centre || !free.Deflate(24).Contains(view.PointOf(column, row)))
                {
                    view.Centre(column, row, centre ? MapPicker.WorldMapView.Near : 0);
                }
            });
        }
        ShowPanel();
    }

    // the part of the map the panel lies over
    private void CoverMap()
    {
        if (View is { } view)
        {
            view.Covered = IsNarrow && _panelOpen && !Painting ? PanelWidth : 0;
        }
    }

    // gives the keyboard to the panel of what is chosen; Esc gives it back
    private void ToPanel()
    {
        if (_panel.IsVisible)
        {
            _panelScroll.GetVisualDescendants().OfType<Button>().FirstOrDefault(b =>
                b is { IsEffectivelyVisible: true, IsEffectivelyEnabled: true, Focusable: true })?.Focus(NavigationMethod.Tab);
        }
    }

    // done once the view has its size: a page just made has none yet
    private void WhenLaidOut(Action act)
    {
        if (View is not { } view)
        {
            return;
        }
        if (view.Bounds.Width > 0)
        {
            act();
            return;
        }
        void Once(object? sender, EventArgs e)
        {
            if (view.Bounds.Width > 0)
            {
                view.LayoutUpdated -= Once;
                act();
            }
        }
        view.LayoutUpdated += Once;
    }

    private void SayLooked()
    {
        if (_drawn is not { Ground: { } ground } map || View is not { } view)
        {
            _looked.Text = "";
            return;
        }
        _looked.Text = Painting ? BrushWords(view) : view.Held is { } held ? HeldWords(held, view) : view.Looked is var (column, row)
            ? $"{SpotWords.Of(ground, map.Places, column, row)} {MapWords.Square((column, row))}"
            : ChosenBorder is { } border && view.CanChange ? $"Drag the border with {LandName(border.Beyond)} to move it. The yellow square is where the party comes out that crosses to here."
            : Chosen is { } spot && view.CanChange ? $"Drag {spot.Name} to move it. Beside the marks a drag moves the map; the right button tells what can be done on a square."
            : "Click a mark to read about it; drag to move, wheel to zoom, right button to start the game there.";
    }

    // ---- the panel ----

    private void ShowPanel()
    {
        if (_drawn is not { } map)
        {
            return;
        }
        ShowStep();
        if (_pressed)
        {
            _panelWaits = true;
            return;
        }
        if (Painting)
        {
            // it is made again when the brush is laid down
            _panelWaits = false;
            ShowOrHidePanel();
            CoverMap();
            SayLooked();
            return;
        }
        var panel = new MapPanel(this, map, _findings);
        // (made again after a change and when the check is done: the keyboard and the place in it stay)
        var keyboard = _panel.IsKeyboardFocusWithin;
        var stop = keyboard ? Stops.FindIndex(s => s.IsFocused) : -1;
        var named = stop >= 0 ? (Stops[stop].GetType(), AutomationProperties.GetName(Stops[stop])) : default;
        var of = (map.Id, Chosen?.Number, ChosenBorder is { } its ? (its.File, its.Index) : ((string, int)?)null);
        var place = _panelOf == of ? _panelScroll.Offset : default;
        _panelOf = of;
        _panelWaits = false;
        CoverMap();
        OpenBoxes.Close(_panelScroll);
        _panelScroll.Content = new Border { Padding = new Thickness(16, 14), Child = Chosen is { } spot ? panel.OfSpot(spot) : ChosenBorder is { } border ? panel.OfBorder(border) : panel.OfMap() };
        // beside the map while there is room; else over its right side, and only when asked for
        ShowOrHidePanel();
        Grid.SetColumn(_panel, IsNarrow ? 0 : 1);
        _panel.HorizontalAlignment = IsNarrow ? HorizontalAlignment.Right : HorizontalAlignment.Stretch;
        _aboutMap?.SetCurrentValue(IsVisibleProperty, IsNarrow || Chosen is not null || ChosenBorder is not null);
        _panelScroll.UpdateLayout();
        _panelScroll.Offset = place;
        if (keyboard && !_panelScroll.IsKeyboardFocusWithin)
        {
            // the field of the same name: a tick puts others into the panel before it or takes them out
            var stops = Stops;
            if (named.Item2 is { Length: > 0 } && stops.FindIndex(s => (s.GetType(), AutomationProperties.GetName(s)) == named) is >= 0 and var same)
            {
                stop = same;
            }
            if (stop >= 0 && stop < stops.Count)
            {
                stops[stop].Focus();
            }
            else
            {
                ToPanel();
            }
        }
        SayLooked();
    }

    // on a narrow page the panel lies over the map: only with something chosen, and not while a square of the map is looked for
    private void ShowOrHidePanel() => _panel.IsVisible = !Painting && (!IsNarrow || View is null || _panelOpen && View.Held is null);

    // the map and the town, place or border the panel was made for
    private (string Map, int? Number, (string File, int Index)? Border)? _panelOf;

    /// <summary>Closes the panel of what is chosen: the map's own shows again, or none on a narrow page (x, Esc).</summary>
    public void ClosePanel()
    {
        Choose(null, centre: false);
        View?.Focus();
    }

    /// <summary>Whether the panel shows a way to close it.</summary>
    public bool CanClosePanel => Chosen is not null || ChosenBorder is not null || IsNarrow;

    private bool? _wasNarrow;

    private void Fit()
    {
        if (Bounds.Width <= 0 || _drawn is null || (_wasNarrow == IsNarrow && _kinds.Content is not null))
        {
            return;
        }
        _wasNarrow = IsNarrow;
        KeepRoom();
        PlaceKinds();
        ShowKinds();
        ShowPanel();
    }

    // the longest words under the map take two lines on a narrow page, and while the land is painted: room for them is kept, so that the map
    // does not move with the words
    private void KeepRoom() => _looked.MinHeight = IsNarrow || Painting ? 34 : 0;

    private void OnKey(object? sender, KeyEventArgs e)
    {
        if (Painting && !e.Handled && !InForm && e.Source is not TextBox && TypedKey(e.KeySymbol, e.KeyModifiers))
        {
            e.Handled = true;
            return;
        }
        if (e.Handled || e.KeyModifiers != KeyModifiers.None || _drawn is null || InForm || e.Source is TextBox)
        {
            return;
        }
        if (Tiles is not null)
        {
            if (e.Key == Key.Escape)
            {
                CloseTiles();
                View?.Focus();
                e.Handled = true;
            }
            return;
        }
        if (Painting)
        {
            e.Handled = BrushKey(e.Key);
            return;
        }
        switch (e.Key)
        {
            case Key.P when WhyNoChange is null && View is not null:
                Paint(true);
                break;
            case Key.F when Find is { } find:
                find.Flyout?.ShowAt(find);
                break;
            // only with the map in the keyboard's hands: elsewhere on the page a letter must not save the mod and start the game
            case Key.T when View is { IsFocused: true } view && (Chosen is not null || ChosenBorder is not null || view.Looked is not null):
                _say(Chosen is { } spot ? TrySpot(spot, docks: false) : ChosenBorder is { } border ? TryBorder(border, beyond: false) : TrySquare(view.Looked!.Value));
                break;
            case Key.T when View is { IsFocused: true } && NextStep is { } next:
                _say(next);
                break;
            case Key.Escape when _panel.IsVisible && CanClosePanel:
                ClosePanel();
                break;
            default:
                return;
        }
        e.Handled = true;
    }

    /// <summary>Opens a file of the map in the system's own program for it; what cannot be opened is said.</summary>
    public async Task Open(string file)
    {
        if (!await OpenFile(TopLevel.GetTopLevel(this), file).ConfigureAwait(true))
        {
            _say($"No program opened {file}. Open it in a text editor.");
        }
    }

    // ---- trying ----

    /// <summary>Why no Try can begin on the map shown, or null: it can.</summary>
    public string? TryWhyNot => _drawn is null ? "Make or bring in a map first: Try then starts the game on it."
        : NextStep is { } next ? next
        : HasMistakes
            ? "The map has mistakes the game would refuse: mend them first, then Try starts the game on it."
        : !_walked ? "The map is being checked: a moment, then Try starts the game on it." : _notWalked;

    // the game would refuse the map shown
    private bool HasMistakes => _drawn is { } map && ((_walked ? _findings : map.Findings).Any(f => f.IsProblem) || map.Sound is null);

    /// <summary>The page's Try, as the toolbar shows it: the one of what is chosen, or how to choose; null when there is none.</summary>
    public Control? TryContent() => _drawn is not { } map || TryWhyNot is not null ? null
        : Panel("Try in the game", new MapPanel(this, map, _findings) is var panel && ChosenBorder is { } border ? panel.TryBorder(border) : panel.Try(Chosen));

    /// <summary>Starts the game at a town's gate or docks, or beside a place; returns what happened, in words.</summary>
    public string TrySpot(OwnSpot spot, bool docks)
    {
        // (as it is now: the click may be the one that ended the typing of its new name)
        OwnSpot Now() => _drawn?.Spot(spot.Number) is { } now && now.IsTown == spot.IsTown ? now : spot;
        return OnceChecked(() => TryWhyNot ?? _tryer(() => ScenarioOf(Now(), docks)));
    }

    // a Try chosen while the map is being checked, which a change just made began anew: it goes on when that is done. Another change ends it
    private Func<string>? _tryWaits;

    private string OnceChecked(Func<string> start)
    {
        if (_drawn is null || _walked || HasMistakes || NextStep is not null)
        {
            return start();
        }
        _tryWaits = start;
        const string waits = "The map is being checked: the game starts when that is done.";
        _say(waits);
        return waits;
    }

    // the map is checked: the Try that waited for it goes on
    private void GoOnWithTry()
    {
        if (_tryWaits is { } start)
        {
            _tryWaits = null;
            _say(start());
        }
    }

    /// <summary>Starts the game on a square of the map; returns what happened, or why not, in words.</summary>
    public string TrySquare((int Column, int Row) at) => OnceChecked(() => StartOn(at));

    private string StartOn((int Column, int Row) at)
    {
        if (TryWhyNot is { } why)
        {
            return why;
        }
        return RecordsTry.CannotStand(Squares, at.Column, at.Row) is { } cannot
            ? $"The party cannot start there: that square is {cannot}."
            : _tryer(() => RecordsTry.OnMapSquare(_drawn!, _project.MapWorld(_drawn!.Id)!, Squares, at, Time, _project.Id));
    }

    /// <summary>The scenario of a town or place (the tests read it too).</summary>
    internal GameScenario ScenarioOf(OwnSpot spot, bool docks)
    {
        var map = _drawn!;
        if (!spot.IsTown)
        {
            return RecordsTry.MapPlace(map, _project.MapWorld(map.Id)!, Squares, spot, Time, _project.Id);
        }
        var start = RecordsTry.MapTown(map, spot, docks, Time, _project.Id);
        return docks ? RecordsTry.WhenAShipSails(start, _project.GameWithMaps!, _project.MapStory.Passages) : start;
    }

    /// <summary>
    /// The day of the year on which a Try at the docks begins because a ship sails then, in words ("26 May"); null: the author chose a day,
    /// no ship sails, or nothing can be tried yet.
    /// </summary>
    /// <param name="docks">The Try's scenario.</param>
    public string? SailingDay(Func<GameScenario> docks) => TryWhyNot is null && Time.DayOfYear is null && docks().DayOfYear is { } day ? MapWords.Day(day) : null;

    // the squares of the map as the game makes it: only of a sound map
    private MapSquares Squares => _squares ??= MapSquares.OfMap(_project.MapWorld(_drawn!.Id)!);

    // the right button on a square
    private MenuFlyout SquareMenu((int Column, int Row) at)
    {
        // (the squares are of the world the check makes: a menu does not wait for it)
        var why = TryWhyNot ?? (!_project.MapsWalked ? "The map is being checked: a moment, then the game can start here."
            : RecordsTry.CannotStand(Squares, at.Column, at.Row) is { } cannot ? $"The party cannot stand there: that square is {cannot}." : null);
        var start = new MenuItem { Header = "Start the game here", InputGesture = new KeyGesture(Key.T), Icon = WorkshopIcons.Make("play", 15), IsEnabled = why is null };
        start.Click += (_, _) => _say(TrySquare(at));
        ToolTip.SetShowOnDisabled(start, true);
        Tips.Set(start, why ?? "Starts the game with the mod, the party on this square of the map. (T starts it on the square looked at)");
        var menu = new MenuFlyout();
        menu.Items.Add(new MenuItem { Header = _drawn is { Ground: { } ground } map ? SpotWords.Of(ground, map.Places, at.Column, at.Row) : "", IsEnabled = false });
        menu.Items.Add(start);
        AddChanges(menu, at);
        return menu;
    }
}
