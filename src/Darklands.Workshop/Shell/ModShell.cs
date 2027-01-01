using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.LogicalTree;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using Darklands.Content.Records;
using Darklands.Workshop.CardsPage;
using Darklands.Workshop.Maps;
using Darklands.Workshop.MediaPage;
using Darklands.Workshop.RecordsPage;
using static Darklands.Workshop.CardsPage.CardsUi;

namespace Darklands.Workshop.Shell;

/// <summary>
/// The Workshop's mod shell (release 1.3; WSUI-1, WSUI-2, WSUI-6; the review's §4.1): one window for a mod. The header says where
/// one is (Mods › the mod › the part), how many changes are not saved, and holds the toolbar in three groups (File: Save, Undo ·
/// Check and Try: Check with its count, Try in the game ▾ · Share: Pack to share…, and "…" for the rest). The sidebar lists the
/// mod's parts with their counts and change marks; the page beside it is the part chosen (the Records, Pictures, Sounds and Cards
/// pages, the Overview). Under them the problems panel (the last check's mistakes, warnings and notes; a click goes there) and the
/// status bar (the last quiet message, the counts, the game folder). Without a mod the shell shows the game's records and cards,
/// read only. Ctrl+S saves, Ctrl+Z undoes, Ctrl+Y makes again, F8 opens the problems.
/// </summary>
// Not in the original: the Workshop's shell.
internal sealed partial class ModShell : UserControl
{
    private readonly string _gameFolder;
    private readonly WorkshopSettings _settings;
    private readonly Func<CardsOptions> _cardsOptions;
    private readonly StackPanel _sidebar = new() { Spacing = 1 };
    private readonly ContentControl _page = new();
    private readonly ProblemsPanel _problems = new();
    private readonly StackPanel _crumb = new() { Orientation = Orientation.Horizontal, Spacing = 6, VerticalAlignment = VerticalAlignment.Center };
    private readonly ContentControl _unsaved = new() { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(14, 0, 0, 0) };
    private readonly TextBlock _status = new() { FontSize = 13, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis };
    private readonly TextBlock _statusCounts = new() { FontSize = 13, VerticalAlignment = VerticalAlignment.Center };
    private readonly Button _save = WorkshopTheme.Ghost(new StackPanel());
    private readonly Button _undo = WorkshopTheme.Ghost(WorkshopTheme.IconText("undo", "Undo", 15));
    private readonly Button _check = WorkshopTheme.Ghost(new StackPanel());
    private readonly TextBlock _checkCount = new() { FontSize = 12, FontWeight = FontWeight.SemiBold, VerticalAlignment = VerticalAlignment.Center };
    private readonly Border _checkPill;
    private readonly Button _try = WorkshopTheme.Ghost(new StackPanel { Orientation = Orientation.Horizontal, Spacing = 4, Children = { WorkshopTheme.IconText("play", "Try in the game", 15), WorkshopIcons.Make("chevron-down", 13) } });
    private readonly Button _pack = WorkshopTheme.Primary(WorkshopTheme.IconText("package", "Pack to share…", 15));
    private readonly Button _more = WorkshopTheme.Ghost(WorkshopIcons.Make("more", 16), Tips.More);
    private readonly Control _toolbar;
    private readonly ContentControl _dialog = new() { HorizontalContentAlignment = HorizontalAlignment.Stretch, VerticalContentAlignment = VerticalAlignment.Stretch };
    private IReadOnlyList<ShellMessage> _found = [];
    private IReadOnlyList<string> _listing = [];
    private bool _checked;
    private MediaView? _pictures;
    private MediaView? _sounds;
    private CardsView? _cards;
    private CardEditor.CardEditorView? _editor;
    private MapsPage? _maps;

    /// <summary>The shell over the game in <paramref name="gameFolder"/>; <paramref name="cardsOptions"/> makes the Cards page's options when it is first shown.</summary>
    public ModShell(string gameFolder, WorkshopSettings settings, Func<CardsOptions> cardsOptions)
    {
        _gameFolder = gameFolder;
        _settings = settings;
        Tips.FileNames = settings.ShowFileNames;
        _cardsOptions = cardsOptions;
        FontFamily = WorkshopTheme.UiFont;
        FontSize = WorkshopTheme.BodyText;
        Background = B(WorkshopTheme.Bg);
        Foreground = B(WorkshopTheme.Text);
        Records = new RecordsView(gameFolder) { ShowFileNames = settings.ShowFileNames };
        Records.Said += report => Heard(report, wholeMod: true);
        Records.ModChanged += ModChanged;
        Records.NewThingShown += Buttons;
        Records.Navigate += key => Show(key);
        Records.OpenCardSettings += OpenCardSettings;
        // the new places' page: their conditions in the card editor's phrases, their arrival cards opened there
        Records.PlaceCondition = (key, after) => ModCardEditor().PlaceCondition(key, after);
        Records.OpenCard += card => GoTo(new ShellMessage("", MessageLevel.Note, new ProblemPlace(ShellPart.CardsKey, card)));
        Records.ShowOnMap += (map, place, square) => GoTo(new ShellMessage("", MessageLevel.Note, new ProblemPlace(ShellPart.MapsKey, place) { Map = map, Square = square }));
        _checkPill = new Border
        {
            CornerRadius = new CornerRadius(9),
            Padding = new Thickness(6, 0),
            Height = 18,
            Margin = new Thickness(6, 0, 0, 0),
            Child = _checkCount,
            IsVisible = false,
            VerticalAlignment = VerticalAlignment.Center,
        };
        _toolbar = Toolbar();
        Content = Build();
        _problems.GoTo += GoTo;
        _problems.CheckAgain += () => Check();
        AddHandler(KeyDownEvent, OnKey, Avalonia.Interactivity.RoutingStrategies.Bubble);
        WatchFiles();
        Refresh();
        Show(ShellPart.KindKey("item"));
    }

    /// <summary>The Records pages (one view: the game's records, the mod's new things, its state and its About).</summary>
    internal RecordsView Records { get; }

    /// <summary>The Pictures page, once shown.</summary>
    internal MediaView? Pictures => _pictures;

    /// <summary>The Sounds page, once shown.</summary>
    internal MediaView? Sounds => _sounds;

    /// <summary>The Cards page (the game's cards: a list to search, in developer mode their map too), once shown.</summary>
    internal CardsView? Cards => _cards;

    /// <summary>The card editor (Story › Cards), once shown for the mod open.</summary>
    internal CardEditor.CardEditorView? CardEditor => _editor;

    /// <summary>The page of the mod's own maps, once shown for the mod open.</summary>
    internal MapsPage? Maps => _maps;

    /// <summary>The mod open, or null (the game's records, read only).</summary>
    internal RecordsProject? Project => Records.Project;

    /// <summary>The sidebar's parts as the mod stands.</summary>
    internal IReadOnlyList<ShellPart> Parts { get; private set; } = [];

    /// <summary>The key of the part shown.</summary>
    internal string Current { get; private set; } = "";

    /// <summary>The problems panel (the tests).</summary>
    internal ProblemsPanel ProblemsPanel => _problems;

    /// <summary>The status bar's message (the tests).</summary>
    internal string StatusText => _status.Text ?? "";

    /// <summary>The header's "N changes not saved" pill, or "" when everything is saved (the tests).</summary>
    internal string UnsavedWords => Project is { Dirty: true } p ? $"{p.UnsavedChanges} change{(p.UnsavedChanges == 1 ? "" : "s")} not saved" : "";

    /// <summary>The header's breadcrumb in words: "Mods › The wayside shrine › Changes › Enemy types" (the tests).</summary>
    internal string Breadcrumb => string.Join(" › ", _crumb.Children.OfType<TextBlock>().Select(t => t.Text));

    /// <summary>The page shown (the tests).</summary>
    internal Control? Page => _page.Content as Control;

    /// <summary>Raised by "Back to the start page" in the "…" menu.</summary>
    internal event Action? Leave;

    /// <summary>Raised by "Report a problem…" in the "…" menu.</summary>
    internal event Action? ReportProblem;

    /// <summary>Raised when a mod is opened or made (the start page's recent mods follow).</summary>
    internal event Action<string>? ModOpened;

    // ---- building ----

    private Control Build()
    {
        var header = Header();
        var side = new Border
        {
            Background = B(WorkshopTheme.Side),
            BorderBrush = B(WorkshopTheme.Line),
            BorderThickness = new Thickness(0, 0, 1, 0),
            Child = new ScrollViewer { Content = _sidebar, Padding = new Thickness(10, 12) },
        };
        var body = new Grid { ColumnDefinitions = new ColumnDefinitions("260,*") };
        var page = new DockPanel();
        DockPanel.SetDock(_asks, Dock.Top);
        page.Children.Add(_asks);
        page.Children.Add(_page);
        Grid.SetColumn(page, 1);
        body.Children.Add(side);
        body.Children.Add(page);
        var status = StatusBar();
        var root = new DockPanel();
        DockPanel.SetDock(header, Dock.Top);
        DockPanel.SetDock(status, Dock.Bottom);
        DockPanel.SetDock(_problems, Dock.Bottom);
        root.Children.Add(header);
        root.Children.Add(status);
        root.Children.Add(_problems);
        root.Children.Add(body);
        // the dialog layer over everything (Pack's questions and result)
        _dialog.IsVisible = false;
        return new Grid { Children = { root, _dialog } };
    }

    /// <summary>What the header leaves out in a narrow window (the tests).</summary>
    internal HeaderFit? HeaderFit { get; private set; }

    // the words "Save" and "Check" beside their pictures
    private readonly List<Control> _saveAndCheckWords = [];

    // the header: the emblem, the program's name and one Beta mark (WSUI-8); the breadcrumb, the unsaved pill; the toolbar at the right
    private Control Header()
    {
        var name = new TextBlock { Text = Darklands.Platform.ProgramNames.Workshop, FontSize = 15, FontWeight = FontWeight.SemiBold, VerticalAlignment = VerticalAlignment.Center };
        var brand = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 10,
            VerticalAlignment = VerticalAlignment.Center,
            Children =
            {
                new Border { Width = 24, Height = 24, CornerRadius = new CornerRadius(12), ClipToBounds = true, Child = new Image { Source = WorkshopTheme.Emblem, Stretch = Stretch.UniformToFill } },
                name,
                WorkshopTheme.BetaBadge(),
            },
        };
        _crumb.Margin = new Thickness(20, 0, 0, 0);
        // a long breadcrumb is cut at the room left, so the unsaved pill after it never touches the toolbar (step 2's review)
        _crumb.ClipToBounds = true;
        _unsaved.Margin = new Thickness(14, 0, 16, 0);
        var left = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, Children = { brand, _crumb, _unsaved } };
        var bar = new DockPanel { Height = 52, Margin = new Thickness(14, 0) };
        DockPanel.SetDock(_toolbar, Dock.Right);
        bar.Children.Add(_toolbar);
        bar.Children.Add(left);
        // in a narrow window first the path goes, then "Ctrl S", the program's name, and the words beside the buttons' pictures
        static Control Words(object? content) => ((Panel)content!).Children[1];
        HeaderFit = new HeaderFit(bar, _crumb, [brand, _unsaved, _toolbar],
        [
            [Words(_save.Content)], [name], [Words(_undo.Content), .. _saveAndCheckWords], [Words(((Panel)_try.Content!).Children[0]), Words(_pack.Content)],
        ]);
        _crumb.SizeChanged += (_, _) => ToolTip.SetTip(_crumb, Breadcrumb);
        return new Border { Child = bar, Background = B(WorkshopTheme.Side), BorderBrush = B(WorkshopTheme.Line), BorderThickness = new Thickness(0, 0, 0, 1) };
    }

    // the toolbar in three groups, a thin line between them
    private Control Toolbar()
    {
        var (save, check) = ((Panel)WorkshopTheme.IconText("save", "Save", 15), (Panel)WorkshopTheme.IconText("check-circle", "Check", 15));
        _saveAndCheckWords.AddRange([save.Children[1], check.Children[1]]);
        _save.Content = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 6,
            Children = { save, new TextBlock { Text = "Ctrl S", FontSize = 12, Foreground = B(WorkshopTheme.Helper), VerticalAlignment = VerticalAlignment.Center } },
        };
        _check.Content = new StackPanel { Orientation = Orientation.Horizontal, Children = { check, _checkPill } };
        // (the names stay for those who listen to them, also when a narrow window leaves the words out)
        foreach (var (button, words) in new[] { (_save, "Save"), (_undo, "Undo"), (_check, "Check"), (_try, "Try in the game"), (_pack, "Pack to share"), (_more, "More") })
        {
            Avalonia.Automation.AutomationProperties.SetName(button, words);
        }
        _save.Click += (_, _) => Save();
        _undo.Click += (_, _) => Undo();
        _check.Click += (_, _) => Check();
        _pack.Click += (_, _) => Pack(ask: true);
        _more.Click += (_, _) => MoreMenu().ShowAt(_more);
        _try.Click += (_, _) => ShowTry();
        Control Line() => new Border { Width = 1, Height = 24, Background = B(WorkshopTheme.Line2), Margin = new Thickness(8, 0), VerticalAlignment = VerticalAlignment.Center };
        _pack.Margin = new Thickness(6, 0, 0, 0);
        return new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 2,
            VerticalAlignment = VerticalAlignment.Center,
            Children = { _save, _undo, Line(), _check, _try, Line(), _pack, _more },
        };
    }

    private Control StatusBar()
    {
        var game = new TextBlock { Text = "Game " + _gameFolder, FontSize = 13, Foreground = B(WorkshopTheme.Helper), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(20, 0, 0, 0) };
        Tips.Set(game, Tips.StatusGame);
        Tips.Set(_status, Tips.StatusMessage);
        // the counts and "Problems F8" open and fold the problems panel, as F8 does
        Button Opener(Control words, string tip)
        {
            var button = new Button { Content = words, Background = Brushes.Transparent, BorderThickness = new Thickness(0), Padding = new Thickness(4, 0), Cursor = new Cursor(StandardCursorType.Hand) };
            button.Click += (_, _) => _problems.Toggle();
            return Tips.Set(button, tip);
        }
        var problems = new TextBlock { Text = "Problems F8", FontSize = 13, Foreground = B(WorkshopTheme.Helper), VerticalAlignment = VerticalAlignment.Center };
        var opener = Opener(problems, Tips.StatusProblems);
        opener.Margin = new Thickness(10, 0, 0, 0);
        var right = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, Children = { Opener(_statusCounts, Tips.StatusCounts), opener, game } };
        var line = new DockPanel { Height = 30, Margin = new Thickness(14, 0) };
        DockPanel.SetDock(right, Dock.Right);
        line.Children.Add(right);
        _status.Margin = new Thickness(0, 0, 16, 0);
        line.Children.Add(_status);
        return new Border { Child = line, Background = B(WorkshopTheme.Side), BorderBrush = B(WorkshopTheme.Line), BorderThickness = new Thickness(0, 1, 0, 0) };
    }

    // the sidebar: each group's heading, its parts with their icons and counts; the part shown marked
    private void Sidebar()
    {
        _sidebar.Children.Clear();
        var group = (string?)null;
        foreach (var part in Parts)
        {
            if (part.Group != group)
            {
                group = part.Group;
                if (group.Length > 0)
                {
                    _sidebar.Children.Add(new TextBlock
                    {
                        Text = group.ToUpperInvariant(),
                        FontSize = 12.5,
                        FontWeight = FontWeight.SemiBold,
                        LetterSpacing = 0.8,
                        Foreground = B(WorkshopTheme.Helper),
                        Margin = new Thickness(10, _sidebar.Children.Count == 0 ? 0 : 16, 0, 6),
                    });
                }
            }
            _sidebar.Children.Add(PartButton(part));
        }
    }

    private Button PartButton(ShellPart part)
    {
        var shown = part.Key == Current;
        var count = new TextBlock
        {
            Text = part.Count,
            FontSize = 13,
            Foreground = B(part.Changed ? WorkshopTheme.Accent : WorkshopTheme.Helper),
            VerticalAlignment = VerticalAlignment.Center,
        };
        var row = new DockPanel { Children = { Right(count), Left(WorkshopIcons.Make(part.Icon, 16, B(shown ? WorkshopTheme.Text : WorkshopTheme.Muted))) } };
        var words = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Margin = new Thickness(12, 0, 0, 0) };
        words.Children.Add(new TextBlock { Text = part.Words, FontSize = 14.5, FontWeight = shown ? FontWeight.SemiBold : FontWeight.Normal, VerticalAlignment = VerticalAlignment.Center });
        if (_found.FirstOrDefault(p => p.Place?.Part == part.Key) is { } problem)
        {
            var mark = ShellUi.LevelMark(_found.Where(p => p.Place?.Part == part.Key).Max(p => p.Level), 13);
            ToolTip.SetTip(mark, problem.Text);
            words.Children.Add(mark);
        }
        row.Children.Add(words);
        var button = new Button
        {
            Content = row,
            Background = shown ? B(WorkshopTheme.AccentSoft) : Brushes.Transparent,
            BorderThickness = new Thickness(0),
            HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
            Padding = new Thickness(10, 7),
            CornerRadius = new CornerRadius(6),
        };
        button.Click += (_, _) => Show(part.Key);
        return Tips.Set(button, Tips.Part(part));
    }

    // ---- the parts ----

    /// <summary>Shows a part of the sidebar by its key (the sidebar, the problems, the Overview, the tests).</summary>
    internal void Show(string key)
    {
        if (key == "problems")
        {
            _problems.Open();
            return;
        }
        if (Parts.All(p => p.Key != key))
        {
            return;
        }
        Current = key;
        var part = Parts.First(p => p.Key == key);
        Control page;
        if (part.Thing is { } thing)
        {
            Records.ShowNew(thing);
            page = Records;
        }
        else if (part.Kind is { } kind)
        {
            if (Records.Kind != kind || Records.ShownThing is not null || !RecordsListShown)
            {
                Records.ShowKind(kind);
            }
            page = Records;
        }
        else
        {
            page = key switch
            {
                ShellPart.OverviewKey => Overview(),
                ShellPart.StateKey => StatePage(),
                ShellPart.RoadKey => RoadPage(),
                ShellPart.CitiesKey => CitiesPage(),
                ShellPart.MapsKey => ModMaps(),
                ShellPart.PicturesKey => Media(MediaKind.Pictures),
                ShellPart.SoundsKey => Media(MediaKind.Sounds),
                ShellPart.CardsKey when Project is not null => ModCardEditor(),
                _ => GameCards(),
            };
            // (come back to from another page: a list made before may name a thing as it was then, as a place that has got its code since)
            if (page is CardEditor.CardEditorView editor && _page.Content != page)
            {
                editor.Refresh();
            }
        }
        _page.Content = page;
        Sidebar();
        Crumb();
        Buttons();
    }

    // the Records view shows a list (not the state, road or About page)
    private bool RecordsListShown => !Records.StateShown && !Records.AboutShown;

    private Control Overview() => new ScrollViewer
    {
        Content = new Border
        {
            Margin = new Thickness(28, 22),
            Child = OverviewPage.Build(Project!, Records, Parts, _listing, _found, _checked, Show, () => Check()),
        },
    };

    private Control StatePage()
    {
        Records.ShowModState();
        return Records;
    }

    private Control RoadPage()
    {
        Records.ShowRoad();
        return Records;
    }

    private Control CitiesPage()
    {
        Records.ShowCityStates();
        return Records;
    }

    // the page of the mod's own maps (made again for another mod); shown again it looks whether their files have changed
    private MapsPage ModMaps()
    {
        if (_maps is null || _maps.Project != Project)
        {
            _maps = new MapsPage(Project!, scenario =>
            {
                KeepTyped();
                return Records.StartTry(scenario);
            }, said => _saidOfMaps = (_status.Text = said, Project!.StepsMade));
            _maps.Changed += ModChanged;
            _maps.ConditionOf = asked => ModCardEditor().ConditionOf(asked);
            _maps.OpenCard = card => GoTo(new ShellMessage("", MessageLevel.Note, new ProblemPlace(ShellPart.CardsKey, card)));
            _maps.Checked += Buttons;
        }
        _maps.Refresh();
        return _maps;
    }

    private MediaView Media(MediaKind kind)
    {
        ref var view = ref kind == MediaKind.Pictures ? ref _pictures : ref _sounds;
        if (view is null)
        {
            view = new MediaView(_gameFolder, kind);
            view.Said += report => Heard(report, wholeMod: false);
            view.ModChanged += ModChanged;
            view.Use(Project);
        }
        return view;
    }

    // the game's cards: in plain words to copy from first (WSUI-7), the research map in developer mode; "Copy into my mod" with a mod open
    private CardsView GameCards()
    {
        _cards ??= new CardsView(_cardsOptions() with { CopyFirst = true, DeveloperMode = _settings.DeveloperMode });
        _cards.CopyInto = Project is null ? null : CopyIntoMod;
        return _cards;
    }

    // "Copy into my mod": the game card's shape as a new card of the mod (never its words), shown in the card editor
    private (bool Done, string Said) CopyIntoMod(Darklands.Workshop.Cards.CardRow card)
    {
        if (Project is not { } project || _cards?.Database is not { } db)
        {
            return (false, "Open or make a mod first: a copy goes into the mod open.");
        }
        var (json, said) = Darklands.Workshop.CardEditor.GameCardCopy.Copy(db, card, project.FreeCardNumber());
        var refused = ModCardEditor().AddCopy(json, $"Copied the shape of the game's card {card.Number.ToString(System.Globalization.CultureInfo.InvariantCulture)}");
        if (refused is not null)
        {
            return (false, refused);
        }
        _status.Text = said;
        return (true, said + " It is open in Story › Cards.");
    }

    // "Add a line…" on the road page: the card editor on the card chosen, its settings open at "Where the player finds it"
    private void OpenCardSettings(int card)
    {
        Show(ShellPart.CardsKey);
        if (_editor is { } editor && Project?.ModCardOf(card) is not null)
        {
            editor.Show(card);
            editor.ShowWhere(true);
            editor.ShowSettings(true);
        }
    }

    // the card editor of the mod open (made again for another mod)
    private CardEditor.CardEditorView ModCardEditor()
    {
        if (_editor is null || _editor.Project != Project)
        {
            _editor = new CardEditor.CardEditorView(Project!, _gameFolder, () => _settings.DeveloperMode, _settings);
            _editor.Changed += ModChanged;
            // the "Open" links beside what a card picks: the thing's page (as a problem's place is gone to)
            _editor.OpenPlace += place => GoTo(new ShellMessage("", MessageLevel.Note, place));
            // "Try from this page": the Records page's Try (saved, checked, then the game started on the scenario)
            _editor.Tryer = Records.StartTry;
            _editor.CopyFromGame += () =>
            {
                _page.Content = GameCards();
                _crumb.Children.Add(WorkshopIcons.Make("chevron-right", 13, B(WorkshopTheme.Helper)));
                _crumb.Children.Add(new TextBlock { Text = "The game's cards", FontSize = 14.5, Foreground = B(WorkshopTheme.Muted), VerticalAlignment = VerticalAlignment.Center });
                HeaderFit?.Fit();
            };
        }
        return _editor;
    }

    // "Mods › The wayside shrine › Changes › Enemy types"; without a mod "The game › Items"
    private void Crumb()
    {
        _crumb.Children.Clear();
        void Add(string words, bool strong = false)
        {
            if (_crumb.Children.Count > 0)
            {
                _crumb.Children.Add(WorkshopIcons.Make("chevron-right", 13, B(WorkshopTheme.Helper)));
            }
            _crumb.Children.Add(new TextBlock { Text = words, FontSize = 14.5, FontWeight = strong ? FontWeight.SemiBold : FontWeight.Normal, Foreground = B(strong ? WorkshopTheme.Text : WorkshopTheme.Muted), VerticalAlignment = VerticalAlignment.Center });
        }
        var part = Parts.FirstOrDefault(p => p.Key == Current);
        if (Project is { } project)
        {
            Add("Mods");
            Add(project.About.Name, strong: true);
            if (part is { Key: not ShellPart.OverviewKey })
            {
                Add(part.Group switch { ShellPart.ChangesGroup => "Changes", ShellPart.NewGroup => "New", ShellPart.MediaGroup => "Media", _ => part.Group });
                Add(part.Words);
            }
        }
        else
        {
            Add("The game", strong: true);
            if (part is not null)
            {
                Add(part.Words);
            }
            Add("read only");
        }
        ToolTip.SetTip(_crumb, Breadcrumb);
        // the unsaved pill (WSUI-6: the changes not saved, as Ctrl+Z counts them)
        _unsaved.Content = UnsavedWords.Length > 0 ? ShellUi.Pill(UnsavedWords, WorkshopTheme.Warn) : null;
        HeaderFit?.Fit();
    }

    // the toolbar as the mod stands: a mod's buttons only with a mod; Undo names what it takes back; Check its count
    private void Buttons()
    {
        var mod = Project is not null;
        _save.IsEnabled = _check.IsEnabled = _pack.IsEnabled = mod;
        _undo.IsEnabled = Project?.UndoLabel is not null;
        var pageHasTry = _page.Content == Records ? Records.TryContent() is not null
            : _maps is not null && _page.Content == _maps ? _maps.TryWhyNot is null
            : _editor is not null && _page.Content == _editor && _editor.HasTry;
        // (on a map that is not finished it says what comes next)
        _try.IsEnabled = mod && (pageHasTry || _maps?.NextStep is not null && _page.Content == _maps);
        // each says what it does, or why it is greyed (the user's review of phase 1)
        Tips.Set(_save, Tips.Save(mod, Project?.Dirty == true));
        Tips.Set(_undo, Tips.Undo(mod, Project?.UndoLabel));
        Tips.Set(_check, Tips.Check(mod));
        Tips.Set(_try, Tips.Try(mod, pageHasTry, _page.Content == Records ? Records.TryWhyNot
            : _maps is not null && _page.Content == _maps ? _maps.TryWhyNot
            : _editor is not null && _page.Content == _editor ? _editor.TryWhyNot : null));
        Tips.Set(_pack, Tips.Pack(mod));
        // when Check last ran, and whether the mod changed since (WSUI-13)
        _problems.ShowCheckTime(Project?.CheckedAt, Project?.ChangedSinceCheck == true);
        var (m, w, _) = _problems.Counts;
        _checkPill.IsVisible = m + w > 0;
        _checkCount.Text = (m > 0 ? m : w).ToString(System.Globalization.CultureInfo.InvariantCulture);
        var colour = m > 0 ? WorkshopTheme.Bad : WorkshopTheme.Warn;
        _checkCount.Foreground = B(colour);
        _checkPill.Background = B(Color.FromArgb(0x26, colour.R, colour.G, colour.B));
        // the page of maps checks its map by itself: how many marks have a ring, beside "not checked yet"
        _problems.OnMap = _maps is not null && _page.Content == _maps
            ? _maps.Findings.Where(f => f.Place is not null).Select(f => f.Place).Distinct().Count() : 0;
        // (the short words alone here: the panel says the rest)
        _statusCounts.Text = _problems.CountWords is var said && said.IndexOf(';', StringComparison.Ordinal) is > 0 and var end ? said[..end] : said;
        _statusCounts.Foreground = B(m > 0 ? WorkshopTheme.Bad : w > 0 ? WorkshopTheme.Warn : WorkshopTheme.Helper);
    }

    /// <summary>The sidebar, the header and the toolbar again, as the mod stands (a change, an undo, a save).</summary>
    internal void Refresh()
    {
        Parts = ShellPart.Of(Project, Project is { } p ? ModContents.Of(p) : null);
        if (Parts.All(p => p.Key != Current) && Parts.Count > 0)
        {
            Current = Parts.FirstOrDefault(p => p.Key == ShellPart.KindKey(Records.Kind.Word))?.Key ?? Parts[0].Key;
        }
        Sidebar();
        Crumb();
        Buttons();
        Asks();
    }

    // ---- what the pages say ----

    // a page said something: the headline goes to the status bar, a listing to the Overview. A check's problems replace the
    //   panel's list: all of it for the Records' check (<paramref name="wholeMod"/>: the whole mod's), the page's own for a Pictures or
    //   Sounds check. Problems said outside a check (a refusal, a warning) join the list until the next check
    private void Heard(ShellReport report, bool wholeMod = false)
    {
        if (report.Headline is { } headline)
        {
            _status.Text = headline.Text;
            _status.Foreground = B(headline.Level is MessageLevel.Quiet or MessageLevel.Listing ? WorkshopTheme.Muted : ShellMessage.ColourOf(headline.Level));
            ToolTip.SetTip(_status, headline.Text);
        }
        if (report.Listing.Count > 0)
        {
            _listing = report.Listing;
        }
        if (report.IsCheck)
        {
            var parts = report.Messages.Select(m => m.Place?.Part).ToHashSet();
            _found = wholeMod ? report.Problems : [.. _found.Where(f => !parts.Contains(f.Place?.Part)), .. report.Problems];
            _checked = true;
            Project?.MarkChecked(DateTime.Now);
            Records.Problems = _found;
            _problems.Show(_found, _checked);
            if (_found.Any(p => p.Level is MessageLevel.Mistake or MessageLevel.Warning))
            {
                _problems.Open();
            }
        }
        else if (report.Problems.Count > 0)
        {
            _found = [.. _found, .. report.Problems.Where(p => p.Level != MessageLevel.Note)];
            _problems.Show(_found, _checked);
        }
        Buttons();
        Sidebar();
    }

    // the mod changed: the counts, the marks, the pill, the Undo; a new mod's pages follow it
    private void ModChanged()
    {
        if (_pictures is { } pictures && pictures.Project != Project)
        {
            pictures.Use(Project);
        }
        if (_sounds is { } sounds && sounds.Project != Project)
        {
            sounds.Use(Project);
        }
        // what the page of maps said of its last change stands no longer beside the next
        if (_saidOfMaps is var (words, steps) && Project is { } project && project.StepsMade != steps && _status.Text == words)
        {
            _status.Text = "";
        }
        Refresh();
    }

    // what the page of maps wrote to the status bar last, and how many steps had been made then
    private (string Words, int Steps)? _saidOfMaps;

    /// <summary>Goes to where a problem is, as a click on it in the problems panel does (the tests).</summary>
    internal void GoToProblem(ShellMessage problem) => GoTo(problem);

    // a problem clicked: its part, its record or new thing, the tab of its field
    private void GoTo(ShellMessage problem)
    {
        if (problem.Place is not { } place)
        {
            return;
        }
        Show(place.Part);
        if (place.Part == ShellPart.MapsKey)
        {
            _maps?.GoTo(place.Map, place.Record, place.Square);
            return;
        }
        if (place.Part == ShellPart.StateKey && place.Field is { } word && word.StartsWith(Darklands.Workshop.CardEditor.CardEditorView.CompanionWord, StringComparison.Ordinal))
        {
            Records.OpenCompanion(word[Darklands.Workshop.CardEditor.CardEditorView.CompanionWord.Length..]);
            return;
        }
        if (place.Part == ShellPart.CardsKey && place.Record is { } card && _editor is { } editor)
        {
            // the card editor: the card and the page named
            if (place.Field == Darklands.Workshop.CardEditor.Placeholders.WhereField)
            {
                // a line on a menu still a placeholder: the card's settings, at where the player finds it
                OpenCardSettings(card);
                return;
            }
            editor.Show(card, place.Field);
            return;
        }
        if (place.Record is { } record && Records.ShownThing is null)
        {
            Records.ShowRecord(record);
        }
        if (place.NewId is { } id)
        {
            Records.ShowNewThing(id);
        }
        if (place.NewId is not null && place.Field is { } newField && RecordsView.NewTabOf(newField) is { } newTab)
        {
            // a new thing's own page: the tab its field is on (a new saint's help, SAINTS-1)
            Records.ShowTab(newTab);
        }
        else if (place.Field is { } field && Records.Kind.Field(field) is { } f)
        {
            Records.ShowTab(FieldLabels.Of(Records.Kind, f).Tab);
        }
    }

    // ---- the actions ----

    /// <summary>Opens a mod folder (one with a mod.json) (the tests, the start page and Open a mod…); its Overview shown.</summary>
    internal void OpenMod(string folder)
    {
        Records.OpenMod(folder);
        Opened();
    }

    /// <summary>
    /// Opens a mod with what was put aside of it when something went wrong (the start page's offer): as a change not saved, which Undo takes
    /// back.
    /// </summary>
    internal void OpenWith(PutAsideCopy copy)
    {
        OpenMod(copy.Mod);
        if (Project is not { } project || !string.Equals(project.Folder, copy.Mod, StringComparison.OrdinalIgnoreCase))
        {
            return;
        }
        var (said, colour) = ("The mod says all that was put aside already: there is nothing to save.", WorkshopTheme.Muted);
        try
        {
            var (any, since) = project.TakeBack(copy.ModFolder, copy.AsReadFolder);
            if (any)
            {
                (said, colour) = ("Here is the mod with what was put aside. Look whether it is as you want it, then save. Undo takes it back.", WorkshopTheme.Ok);
            }
            if (since.Count > 0)
            {
                // (what was changed in both is asked about above the page)
                said += $" The mod's files were changed since then: {RecordsProject.InWords(since)}. That was kept.";
            }
            // (one that could not be read is offered again)
            copy.Settle();
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or InvalidDataException or System.Text.Json.JsonException or ArgumentException)
        {
            (said, colour) = ($"What was put aside cannot be read ({e.Message.TrimEnd('.')}). The copy is in {copy.Folder}.", WorkshopTheme.Bad);
        }
        ModChanged();
        RefreshPage();
        Say(said, colour);
    }

    /// <summary>Makes a new mod in a new or empty folder (the tests and New mod…); its Overview shown.</summary>
    internal void NewMod(string folder, string? name = null)
    {
        Records.NewMod(folder, name);
        Opened();
    }

    // a mod opened or made: no problems yet, the pages on the mod, its Overview
    private void Opened()
    {
        _found = [];
        _listing = [];
        _checked = false;
        _problems.Show([], false);
        ModChanged();
        if (Project is { } project)
        {
            _settings.OpenedMod(project.Folder);
            ModOpened?.Invoke(project.Folder);
        }
        Show(ShellPart.OverviewKey);
    }

    /// <summary>Saves the mod's files (Ctrl+S, Save).</summary>
    internal void Save()
    {
        KeepTyped();
        Records.Save();
        Refresh();
        RefreshPage();
    }

    // the words being typed are kept when their box is left: Ctrl+S leaves the keyboard in it, so it is left first, or they would miss the file
    internal void KeepTyped()
    {
        if (TopLevel.GetTopLevel(this)?.FocusManager is { } focus && focus.GetFocusedElement() is TextBox)
        {
            // (nothing has the keyboard then: the window hands the shell its keys, OnKey. The shell itself never takes it, or a click on a
            //   button made to leave the keyboard in a box, as the word buttons are, would take it out of the box)
            focus.ClearFocus();
        }
        MapsPage.KeepNow();
        // (so is a stroke of the brush whose button is still down)
        _maps?.KeepStroke();
    }

    /// <summary>Takes back the last change (Ctrl+Z, Undo); returns what was taken back, or null.</summary>
    internal string? Undo()
    {
        // a stroke of the brush that is still held is no step yet: it goes, and the step before it stays
        if (_maps?.TakeBackStroke() == true)
        {
            return null;
        }
        var label = Records.Undo();
        RefreshPage();
        return label;
    }

    /// <summary>Makes again the change last undone (Ctrl+Y); returns what was made again, or null.</summary>
    internal string? Redo()
    {
        _maps?.KeepStroke();
        var label = Records.Redo();
        RefreshPage();
        return label;
    }

    /// <summary>Saves, then checks the mod as the game will (Check): the problems panel lists what it found.</summary>
    internal IReadOnlyList<RecordFinding> Check()
    {
        if (Project is null)
        {
            return [];
        }
        KeepTyped();
        if (Records.Save() is not null)
        {
            // (why is said in the status bar: a check of the files as they were would say nothing of the mod as it is here)
            RefreshPage();
            return [];
        }
        var found = Records.RunCheck();
        RefreshPage();
        return found;
    }

    /// <summary>
    /// Packs the mod beside its folder (Pack to share…); returns the zip, or null when the check refused it. With
    /// <paramref name="ask"/> (the button), a mod whose texts are still the editor's placeholders is not packed at once: a dialog
    /// asks first (null returned; <see cref="PackAnyway"/> packs). A zip made is told in a dialog: its path and "Show in folder".
    /// </summary>
    internal string? Pack(bool ask = false)
    {
        if (Project is not { } project)
        {
            return null;
        }
        KeepTyped();
        if (Records.Save() is not null)
        {
            // (why is said in the status bar)
            RefreshPage();
            return null;
        }
        if (ask && project.PlaceholdersLeft() is { Count: > 0 } left)
        {
            AskAboutPlaceholders(left);
            return null;
        }
        return PackNow(project);
    }

    /// <summary>Packs although texts are still placeholders (the dialog's "Pack anyway", and the tests).</summary>
    internal string? PackAnyway() => Project is { } project ? PackNow(project) : null;

    // packs, and tells the result in a dialog (a refused pack is told in the problems and the status bar, as before)
    private string? PackNow(RecordsPage.RecordsProject project)
    {
        CloseDialog();
        var zip = Records.PackTo(Path.GetDirectoryName(Path.TrimEndingDirectorySeparator(project.Folder))!);
        RefreshPage();
        if (zip is not null)
        {
            ShowPackedDialog(zip);
        }
        return zip;
    }

    // ---- leaving the mod ----

    /// <summary>The mod open has changes its files do not have; words still being typed are taken into it first, so they count.</summary>
    internal bool HasUnsavedChanges()
    {
        KeepTyped();
        return Project is { Dirty: true };
    }

    /// <summary>
    /// Every way out of a mod comes through here (another mod, the start page, another game folder, a translation, the window's close,
    /// the system's shutdown): with nothing unsaved <paramref name="go"/> is done at once; else a dialog asks "Save the changes to …?"
    /// and does it after Save (once the files are written) or Don't save. Cancel and Esc stay; so does a save that fails, the dialog
    /// saying why. Asked again while the question is open, only the newest way out counts.
    /// </summary>
    internal void Leaving(Action go)
    {
        if (HasUnsavedChanges())
        {
            AskToSave(go, null);
        }
        else
        {
            go();
        }
    }

    // the mod's name as players see it; its folder's when the mod.json cannot be read now
    private static string NameOf(RecordsProject project)
    {
        try
        {
            return project.About.Name;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or InvalidDataException or System.Text.Json.JsonException)
        {
            return project.Id;
        }
    }

    // the question, with the reason the last answer "Save" did not work (null: not tried)
    private void AskToSave(Action go, string? notSaved)
    {
        var project = Project!;
        var changes = project.UnsavedChanges;
        var body = new StackPanel { Spacing = 6 };
        body.Children.Add(Words($"{changes.ToString(System.Globalization.CultureInfo.InvariantCulture)} change{(changes == 1 ? " is" : "s are")} not in the mod's files yet.", 13.5));
        if (notSaved is not null)
        {
            body.Children.Add(Words("Not saved: " + notSaved, 13.5, WorkshopTheme.Bad));
        }
        var save = DialogButton("Save", "Writes the changes to the mod's files, then goes on.", () =>
        {
            CloseDialog();
            if (Records.Save() is { } why)
            {
                AskToSave(go, why);
                return;
            }
            go();
        }, main: true);
        // Enter saves: the button has the keyboard as soon as it is shown
        save.AttachedToVisualTree += (_, _) => save.Focus();
        OpenDialog(ShellDialog.Make($"Save the changes to {NameOf(project)}?", body, save,
            DialogButton("Don't save", "Goes on without the changes: they are lost.", () =>
            {
                CloseDialog();
                project.LeaveUnsaved();
                go();
            }),
            DialogButton("Cancel", "Stays in the mod, nothing saved and nothing lost (Esc).", CloseDialog)));
    }

    // ---- the dialog layer ----

    /// <summary>The dialog over the shell is open (the tests).</summary>
    internal bool DialogShown => _dialog.IsVisible;

    /// <summary>The texts the dialog over the shell says (the tests), empty when none is open.</summary>
    internal IReadOnlyList<string> DialogTexts => _dialog.Content is Control dialog && _dialog.IsVisible ? ShellDialog.Texts(dialog) : [];

    /// <summary>The buttons of the dialog over the shell, by their words (the tests and the screenshots).</summary>
    internal IReadOnlyList<Button> DialogButtons => _dialog.Content is Control dialog && _dialog.IsVisible ? [.. dialog.GetLogicalDescendants().OfType<Button>()] : [];

    /// <summary>Closes the dialog over the shell.</summary>
    internal void CloseDialog()
    {
        _dialog.IsVisible = false;
        _dialog.Content = null;
    }

    private void OpenDialog(Control dialog)
    {
        _dialog.Content = dialog;
        _dialog.IsVisible = true;
    }

    private static Button DialogButton(string words, string tip, Action click, bool main = false)
    {
        var button = main ? WorkshopTheme.Primary(new TextBlock { Text = words }) : WorkshopTheme.Outline(new TextBlock { Text = words });
        button.Click += (_, _) => click();
        return Tips.Set(button, tip);
    }

    // "Some texts are still placeholders": what they are (the first few), then Show me / Pack anyway / Cancel
    private void AskAboutPlaceholders(IReadOnlyList<CardEditor.PlaceholderFound> left)
    {
        const int Shown = 6;
        var body = new StackPanel { Spacing = 4 };
        body.Children.Add(Words($"{Counted.Of(left.Count, "text of the mod is", "texts of the mod are")} still the words the editor put there to be replaced, and players would read them:", 13.5));
        foreach (var one in left.Take(Shown))
        {
            body.Children.Add(Words("• " + one.Words, 12.5, WorkshopTheme.Muted));
        }
        if (left.Count > Shown)
        {
            body.Children.Add(Words($"… and {(left.Count - Shown).ToString(System.Globalization.CultureInfo.InvariantCulture)} more.", 12.5, WorkshopTheme.Muted));
        }
        OpenDialog(ShellDialog.Make("Some texts are still placeholders", body,
            DialogButton("Show me", "Closes this and runs Check: each of these texts is listed in the problems panel, and a click goes to it.", () =>
            {
                CloseDialog();
                Check();
            }, main: true),
            DialogButton("Pack anyway", "Packs the mod as it is, placeholder words and all.", () => PackAnyway()),
            DialogButton("Cancel", "Closes this without packing.", CloseDialog)));
    }

    // "Packed": the zip's path (to select and copy) and "Show in folder"
    private void ShowPackedDialog(string zip)
    {
        var size = new FileInfo(zip).Length;
        var path = new TextBox { Text = zip, IsReadOnly = true, FontFamily = Mono, FontSize = 12.5, TextWrapping = TextWrapping.Wrap, MinHeight = 58 };
        var body = new StackPanel
        {
            Spacing = 8,
            Children =
            {
                Words($"The mod is in one zip file ({(size < 1024 * 1024 ? $"{Math.Max(1, size / 1024)} KB" : $"{size / (1024.0 * 1024):0.#} MB")}), ready to give to other players:", 13.5),
                path,
            },
        };
        OpenDialog(ShellDialog.Make("Packed", body,
            DialogButton("Show in folder", "Opens the folder the zip is in.", () => ShowInFolder(zip), main: true),
            DialogButton("Close", "Closes this.", CloseDialog)));
    }

    // opens the folder holding a file (the file manager of the player's system)
    private void ShowInFolder(string file)
    {
        if (Path.GetDirectoryName(file) is { } folder && TopLevel.GetTopLevel(this)?.Launcher is { } launcher)
        {
            _ = launcher.LaunchDirectoryInfoAsync(new DirectoryInfo(folder));
        }
    }

    // the page shown drawn again for the mod as it stands (the Overview's lists, a media page's files)
    private void RefreshPage()
    {
        if (Current == ShellPart.OverviewKey && Project is not null)
        {
            _page.Content = Overview();
        }
        else if (_page.Content is MediaView media)
        {
            media.Refresh();
        }
        else if (_page.Content is CardEditor.CardEditorView editor)
        {
            editor.Refresh();
        }
        else if (_page.Content is MapsPage maps)
        {
            maps.Refresh();
        }
        else if (_page.Content == Records)
        {
            Records.Redraw();
        }
        Refresh();
    }

    // Try in the game ▾: the page's Try (a shop, a battle, a prayer …) in a flyout under the button
    private void ShowTry()
    {
        if (CurrentTry() is not { } content)
        {
            _status.Text = _maps is not null && _page.Content == _maps ? _maps.TryWhyNot
                : "This page has no Try: choose a record (an item, a city, an enemy type …) or the new items.";
            return;
        }
        var flyout = new Flyout { Content = new Border { Padding = new Thickness(6), MaxWidth = 760, Child = content }, Placement = PlacementMode.BottomEdgeAlignedRight };
        flyout.ShowAt(_try);
    }

    /// <summary>The page's Try, as the toolbar's flyout shows it (the tests), or null.</summary>
    internal Control? TryContent => CurrentTry();

    // the Try of the page shown: the Records page's, or the card editor's "Try from this page" (WORKSHOP-1 step 4)
    private Control? CurrentTry() =>
        _page.Content == Records ? Records.TryContent()
        : _maps is not null && _page.Content == _maps ? _maps.TryContent()
        : _editor is not null && _page.Content == _editor ? _editor.TryContent()
        : null;

    // the "…" menu: the mod's other actions, the setting, the way out
    internal MenuFlyout MoreMenu()
    {
        var menu = new MenuFlyout();
        MenuItem Item(string text, string icon, Action run, string tip, bool enabled = true, string? gesture = null)
        {
            var item = new MenuItem { Header = text, Icon = WorkshopIcons.Make(icon, 15), IsEnabled = enabled, InputGesture = gesture is null ? null : KeyGesture.Parse(gesture) };
            item.Click += (_, _) => run();
            return Tips.Set(item, tip);
        }
        var mod = Project is not null;
        menu.Items.Add(Item("New mod…", "plus", () => _ = AskNewMod(), Tips.MenuNewMod));
        menu.Items.Add(Item("Open a mod…", "folder", () => _ = AskOpenMod(), Tips.MenuOpenMod));
        menu.Items.Add(Item("Redo", "redo", () => Redo(), Tips.MenuRedo(Project?.RedoLabel), Project?.RedoLabel is not null, "Ctrl+Y"));
        menu.Items.Add(new Separator());
        menu.Items.Add(Item("About this mod", "info", () => Show(ShellPart.OverviewKey), Tips.MenuAbout(mod), mod));
        menu.Items.Add(Item("Copy the cards' text keys", "chat", () => _ = Records.CopyKeys(), Tips.MenuCopyKeys(mod), mod));
        var names = new MenuItem { Header = "Show file names", ToggleType = MenuItemToggleType.CheckBox, IsChecked = _settings.ShowFileNames };
        names.Click += (_, _) => ShowFileNames(!_settings.ShowFileNames);
        menu.Items.Add(Tips.Set(names, Tips.MenuFileNames));
        var developer = new MenuItem { Header = "Developer mode", ToggleType = MenuItemToggleType.CheckBox, IsChecked = _settings.DeveloperMode };
        developer.Click += (_, _) => DeveloperMode(!_settings.DeveloperMode);
        menu.Items.Add(Tips.Set(developer, Tips.MenuDeveloper));
        menu.Items.Add(new Separator());
        menu.Items.Add(Item(Tips.GameCardsWords(_settings.DeveloperMode), "cards", () => _page.Content = GameCards(), Tips.MenuGameCards(_settings.DeveloperMode)));
        menu.Items.Add(Item("Modding guide", "book", () => _ = TopLevel.GetTopLevel(this)?.Launcher.LaunchUriAsync(new Uri(WorkshopLinks.Guide)), Tips.MenuGuide));
        menu.Items.Add(Item("Report a problem…", "alert", () => ReportProblem?.Invoke(), Tips.MenuReport));
        menu.Items.Add(Item("Back to the start page", "chevron-right", () => Leaving(() => Leave?.Invoke()), Tips.MenuStart));
        return menu;
    }

    /// <summary>The records' file names under every label, or not (WSUI-4's setting, kept in the settings).</summary>
    internal void ShowFileNames(bool show)
    {
        _settings.ShowFileNames = show;
        _settings.Save();
        Records.ShowFileNames = show;
        Tips.FileNames = show;
        Buttons();
    }

    /// <summary>
    /// Developer mode on or off (WSUI-7, kept in the settings): the game's cards show their research details and views, the card
    /// editor its numbers in hex and its pages as written. The pages shown are drawn again.
    /// </summary>
    internal void DeveloperMode(bool on)
    {
        _settings.DeveloperMode = on;
        _settings.Save();
        // the game's cards are made again with the views developer mode shows
        var cardsShown = _cards is not null && _page.Content == _cards;
        _cards = null;
        if (cardsShown)
        {
            _page.Content = GameCards();
        }
        _editor?.Refresh();
    }

    /// <summary>
    /// New mod…: the form (name, id, place), then the mod made where it says. With <paramref name="withMap"/> (the start page's New map…)
    /// the page that makes a map comes up in it; who leaves that page has the new mod, empty.
    /// </summary>
    internal async Task AskNewMod(bool withMap = false)
    {
        if (TopLevel.GetTopLevel(this) is not Window owner)
        {
            return;
        }
        var dialog = new NewModDialog(RecordsView.DefaultModsFolder);
        if (!await dialog.ShowDialog<bool>(owner))
        {
            return;
        }
        LeaveFor(() =>
        {
            NewMod(dialog.Folder, dialog.ModName);
            if (withMap)
            {
                Show(ShellPart.MapsKey);
                _maps?.MakeNew();
            }
        });
    }

    /// <summary>
    /// Leaves the mod open for another one (<paramref name="open"/> opens or makes it), its changes asked about first
    /// (<see cref="Leaving"/>); a folder that cannot be read or made is said in the status bar, and the mod open stays.
    /// </summary>
    internal void LeaveFor(Action open) => Leaving(() =>
    {
        try
        {
            open();
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            Say(e.Message, WorkshopTheme.Bad);
        }
    });

    /// <summary>Open a mod…: a folder with a mod.json.</summary>
    internal async Task AskOpenMod()
    {
        if (TopLevel.GetTopLevel(this)?.StorageProvider is not { } storage)
        {
            return;
        }
        var folders = await storage.OpenFolderPickerAsync(new FolderPickerOpenOptions { Title = "A mod folder (one with a mod.json)", AllowMultiple = false });
        if (folders.Count == 0 || folders[0].TryGetLocalPath() is not { } folder)
        {
            return;
        }
        if (!File.Exists(Path.Combine(folder, Darklands.Content.ModFolders.ManifestName)))
        {
            Say($"{folder} has no mod.json: New mod… makes one.", WorkshopTheme.Bad);
            return;
        }
        LeaveFor(() => OpenMod(folder));
    }

    /// <summary>A message in the status bar (the window's own: a report made, a refusal).</summary>
    internal void Say(string text, Color colour) => Heard(new ShellReport([new ShellMessage(text, ShellMessage.LevelOf(text, colour))]));

    /// <summary>A key nothing in the shell had the keyboard for (the window's): the shell's own keys work all the same.</summary>
    internal void KeyFromWindow(KeyEventArgs e) => OnKey(this, e);

    // Ctrl+S, Ctrl+Z, Ctrl+Y, F8 (a text box's own Ctrl+Z undoes its typing first: it handles the key)
    private void OnKey(object? sender, KeyEventArgs e)
    {
        if (e.Handled)
        {
            return;
        }
        if (DialogShown)
        {
            // a question over the page: Esc is its Cancel, and the page's keys wait for the answer
            if (e.Key == Key.Escape)
            {
                CloseDialog();
                e.Handled = true;
            }
            return;
        }
        var ctrl = e.KeyModifiers.HasFlag(KeyModifiers.Control);
        switch (e.Key)
        {
            case Key.S when ctrl:
                Save();
                break;
            case Key.Z when ctrl && e.KeyModifiers.HasFlag(KeyModifiers.Shift):
            case Key.Y when ctrl:
                Redo();
                break;
            case Key.Z when ctrl:
                Undo();
                break;
            case Key.F8:
                _problems.Toggle();
                break;
            default:
                return;
        }
        e.Handled = true;
    }

    private static T Left<T>(T c) where T : Control
    {
        DockPanel.SetDock(c, Dock.Left);
        return c;
    }

    private static T Right<T>(T c) where T : Control
    {
        DockPanel.SetDock(c, Dock.Right);
        return c;
    }
}
