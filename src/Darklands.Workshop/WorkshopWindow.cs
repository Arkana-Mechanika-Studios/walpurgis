using System.Diagnostics;
using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using Darklands.Platform;
using Darklands.Presentation;
using Darklands.Workshop.Text;

namespace Darklands.Workshop;

/// <summary>
/// The Workshop's window (W-0): a compact toolbar (game folder, new pack, open pack, save, check, run the game with the pack, the
/// glossary and the variables), the editors as tabs, the game's check of the pack below once a check has results (each finding leads
/// to its text), and a status line with the game folder and the pack. With no pack open, a first-start page: find the game, then make
/// or open a pack.
/// </summary>
// Not in the original: the 1.1 Workshop.
internal sealed class WorkshopWindow : Window
{
    private readonly WorkshopSettings _settings;
    private readonly TextBlock _where = new() { VerticalAlignment = VerticalAlignment.Center, Foreground = WorkshopTheme.Brush(WorkshopTheme.ParchmentDim) };
    private readonly ContentControl _centre = new();

    // the window's own bars (the start page's and the translation editor's); hidden while the mod shell shows, which has its own
    private Border _top = new();
    private Border _bottom = new();

    // over the editor, for a pack outside the game's packs (opened from elsewhere): the launcher will not list it; Add to the game
    private readonly Border _outside = new() { IsVisible = false };

    // what another program changed in the pack's files and the translator here too, with the choice; empty when there is nothing to ask
    private readonly ContentControl _packAsks = new();
    private readonly TextBlock _outsideText = new() { VerticalAlignment = VerticalAlignment.Center, TextWrapping = TextWrapping.Wrap };
    // the line over the editor when the game's launcher plays another copy of the game than the Workshop's (LauncherGameFolder)
    private readonly Border _otherGame = new() { IsVisible = false };
    private readonly TextBlock _otherGameText = new() { VerticalAlignment = VerticalAlignment.Center, TextWrapping = TextWrapping.Wrap };
    private readonly ListBox _findings = new() { Height = 100 };
    private readonly Expander _checkPanel = new() { IsVisible = false, HorizontalAlignment = HorizontalAlignment.Stretch, Margin = new Thickness(8, 0, 8, 4) };
    private readonly TextBlock _status = new() { VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis, FontSize = 12 };
    private readonly Button _save = WorkshopTheme.Ghost(WorkshopTheme.IconText("save", "Save", 14), "Save the pack's files (Ctrl+S)");
    private readonly Button _check = WorkshopTheme.Ghost(new StackPanel(), "Save, then run the game's own check of the pack");
    private readonly TextBlock _checkCount = new() { FontSize = 11.5, FontWeight = FontWeight.Medium, VerticalAlignment = VerticalAlignment.Center };
    private readonly Border _checkPill;
    private readonly Button _run = WorkshopTheme.Primary(WorkshopTheme.IconText("play", "Play in game", 13));
    private readonly Button _runMenu = WorkshopTheme.Primary(WorkshopIcons.Make("chevron-down", 14));
    private readonly Button _glossaryButton = WorkshopTheme.Ghost(WorkshopTheme.IconText("book", "Glossary", 14), "The pack's terms and their translations");
    private readonly Button _more = WorkshopTheme.Ghost(WorkshopIcons.Make("more", 16), "More");
    private readonly ContentControl _crumb = new() { VerticalAlignment = VerticalAlignment.Center };
    private readonly StackPanel _packActions = new() { Orientation = Orientation.Horizontal, Spacing = 2, VerticalAlignment = VerticalAlignment.Center };
    private readonly Button _gameButton = WorkshopTheme.Ghost(new StackPanel(), "The folder of your Darklands");
    private readonly StackPanel _keys = new() { Orientation = Orientation.Horizontal, Spacing = 4, VerticalAlignment = VerticalAlignment.Center };
    private string? _game;
    private TextProject? _project;
    private TextEditorView? _editor;

    public WorkshopWindow(WorkshopSettings settings, string[] args)
    {
        _settings = settings;
        // the tips name files only with "Show file names" on (WSUI-4)
        Shell.Tips.FileNames = settings.ShowFileNames;
        _checkPill = new Border
        {
            CornerRadius = new CornerRadius(9),
            Padding = new Thickness(6, 0),
            Height = 18,
            Margin = new Thickness(4, 0, 0, 0),
            Background = WorkshopTheme.Brush(Color.FromArgb(0x26, 0xE0, 0x56, 0x4E)),
            Child = _checkCount,
            IsVisible = false,
        };
        _checkCount.Foreground = WorkshopTheme.Brush(Color.Parse("#ef8a83"));
        _check.Content = new StackPanel { Orientation = Orientation.Horizontal, Children = { WorkshopTheme.IconText("check-circle", "Check", 14), _checkPill } };
        FontFamily = WorkshopTheme.UiFont;
        FontSize = 13;
        Title = Darklands.Platform.ProgramNames.Workshop;
        Icon = WorkshopTheme.Icon();
        Width = 1280;
        Height = 800;
        // the header and a page beside the sidebar still have room (HeaderFit)
        (MinWidth, MinHeight) = (640, 420);
        Background = WorkshopTheme.Brush(WorkshopTheme.Bg);
        Foreground = WorkshopTheme.Brush(WorkshopTheme.Text);
        KeyDown += OnKey;
        // a blank argument ("" or "   ") is taken as not given, said in one line on the error output (StartArguments)
        args = StartArguments.WithoutBlankPaths(args, ValueFlags, Console.Error.WriteLine);
        var gameArg = Array.IndexOf(args, "--game") is var g and >= 0 && g + 1 < args.Length ? args[g + 1] : null;
        _game = gameArg is not null && Darklands.Content.GameFiles.IsGameFolder(gameArg) ? gameArg : settings.FindGame();
        Content = Build();
        UpdateState();
        var pack = args.Where((a, i) => !a.StartsWith("--", StringComparison.Ordinal) && (i == 0 || !ValueFlags.Contains(args[i - 1]))).LastOrDefault();
        if (pack is not null)
        {
            Opened += (_, _) => OpenGiven(pack);
        }
        _args = args;
        // the Cards page at the start (--cards)
        if (args.Contains(CardsFlag))
        {
            Opened += (_, _) => OpenCards();
        }
        // the Records page at the start (--records)
        if (args.Contains(RecordsFlag))
        {
            Opened += (_, _) => OpenRecords();
        }
        // the Pictures and Sounds pages at the start (--pictures, --sounds)
        if (args.Contains(PicturesFlag))
        {
            Opened += (_, _) => OpenPictures();
        }
        if (args.Contains(SoundsFlag))
        {
            Opened += (_, _) => OpenSounds();
        }
        Closing += (_, e) =>
        {
            if (!_mayClose && _editor?.Dirty == true && !SavePack())
            {
                // unsaved words are never lost: they are saved before the window goes, or it is asked first
                e.Cancel = true;
                _ = AskToLeavePack(() =>
                {
                    _mayClose = true;
                    Close();
                });
                return;
            }
            _settings.Save();
            if (!_mayClose && _shell?.HasUnsavedChanges() == true)
            {
                // a mod's changes are asked about: the window stays (and holds up the system's shutdown, when that closes it) and
                //   closes itself after the answer
                e.Cancel = true;
                if (WindowState == WindowState.Minimized)
                {
                    WindowState = WindowState.Normal;
                }
                Activate();
                LeaveMod(() =>
                {
                    _mayClose = true;
                    Close();
                });
            }
        };
    }

    private Control Build()
    {
        _gameButton.Click += async (_, _) => await ChooseGame();
        _save.Click += (_, _) => SavePack();
        // the pack's files may have been changed in a text editor meanwhile: looked at again when the window is come back to
        Activated += (_, _) =>
        {
            if (!ShellShown && _editor?.LookOutside() is { } said)
            {
                _status.Text = said;
            }
        };
        _check.Click += (_, _) => RunCheck();
        _run.Click += (_, _) => RunGame(atText: true);
        ToolTip.SetTip(_run, "Save, then start the game with this pack at the text chosen (a Quick Start party; its saves stay in the pack's .workshop folder)");
        var runMenu = new MenuFlyout();
        var atText = new MenuItem { Header = "At this text", Icon = WorkshopIcons.Make("play", 15) };
        atText.Click += (_, _) => RunGame(atText: true);
        var fromStart = new MenuItem { Header = "From the start", Icon = WorkshopIcons.Make("gamepad", 15) };
        fromStart.Click += (_, _) => RunGame(atText: false);
        runMenu.Items.Add(atText);
        runMenu.Items.Add(fromStart);
        _runMenu.Flyout = runMenu;
        _runMenu.Padding = new Thickness(6, 0);
        ToolTip.SetTip(_runMenu, "Play at this text, or from the start");
        _glossaryButton.Click += async (_, _) =>
        {
            if (_editor is not null)
            {
                await new GlossaryWindow(_editor.Glossary).ShowDialog(this);
                _editor.Refresh();
            }
        };
        _more.Click += (_, _) => MoreMenu().ShowAt(_more);
        foreach (var c in new Control[] { _save, _check, _glossaryButton })
        {
            _packActions.Children.Add(c);
        }
        var brand = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 10,
            VerticalAlignment = VerticalAlignment.Center,
            Children =
            {
                new Border { Width = 22, Height = 22, CornerRadius = new CornerRadius(11), ClipToBounds = true, Child = new Image { Source = WorkshopTheme.Emblem, Stretch = Stretch.UniformToFill } },
                _crumb,
            },
        };
        var right = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 4, VerticalAlignment = VerticalAlignment.Center, Children = { _gameButton, _packActions, _more, _run, _runMenu } };
        _run.Margin = new Thickness(8, 0, 0, 0);
        _run.CornerRadius = new CornerRadius(6, 0, 0, 6);
        _runMenu.CornerRadius = new CornerRadius(0, 6, 6, 0);
        _runMenu.Margin = new Thickness(-3, 0, 0, 0);
        var topBar = new DockPanel { Height = 44, Margin = new Thickness(12, 0) };
        DockPanel.SetDock(right, Dock.Right);
        topBar.Children.Add(right);
        topBar.Children.Add(brand);
        var top = new Border { Child = topBar, Background = WorkshopTheme.Brush(WorkshopTheme.Side), BorderBrush = WorkshopTheme.Brush(WorkshopTheme.Line), BorderThickness = new Thickness(0, 0, 0, 1) };
        _top = top;

        _findings.Styles.Add(new Avalonia.Styling.Style(x => Avalonia.Styling.Selectors.OfType<ListBoxItem>(x))
        {
            Setters = { new Avalonia.Styling.Setter(ListBoxItem.PaddingProperty, new Thickness(8, 3)), new Avalonia.Styling.Setter(ListBoxItem.MinHeightProperty, 0.0) },
        });
        _findings.DoubleTapped += (_, _) =>
        {
            if (_findings.SelectedItem is LanguagePackCheck.Finding { Id.Length: > 0 } f)
            {
                _editor?.Select(f.Id);
            }
        };
        _checkPanel.Content = new StackPanel
        {
            Spacing = 4,
            Children =
            {
                new TextBlock { Text = "Double-click a finding to see its text.", Foreground = WorkshopTheme.Brush(WorkshopTheme.ParchmentDim), FontSize = 12 },
                _findings,
            },
        };

        // the status line, quiet: the message on the left; the shortcuts, the game folder and the pack on the right
        _status.Foreground = WorkshopTheme.Brush(WorkshopTheme.Faint);
        _where.FontSize = 12;
        _where.Foreground = WorkshopTheme.Brush(WorkshopTheme.Faint);
        // the game's and the pack's folders at most half the window's width, cut with "…" (whole in their tooltip): the message
        //   keeps its room (1.2: long folders left it a few letters)
        _where.TextTrimming = TextTrimming.CharacterEllipsis;
        SizeChanged += (_, e) => _where.MaxWidth = e.NewSize.Width / 2;
        _where.PropertyChanged += (_, e) =>
        {
            if (e.Property == TextBlock.TextProperty)
            {
                ToolTip.SetTip(_where, _where.Text);
            }
        };
        var statusRight = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 16, VerticalAlignment = VerticalAlignment.Center, Children = { _keys, _where } };
        var statusLine = new DockPanel { Height = 26, Margin = new Thickness(12, 0) };
        DockPanel.SetDock(statusRight, Dock.Right);
        statusLine.Children.Add(statusRight);
        // a gap before the shortcuts: a long message ends in "…" short of them (1.2: it ran into "Save Ctrl S"); the whole message
        //   in its tooltip
        _status.Margin = new Thickness(0, 0, 16, 0);
        _status.PropertyChanged += (_, e) =>
        {
            if (e.Property == TextBlock.TextProperty)
            {
                ToolTip.SetTip(_status, _status.Text);
            }
        };
        statusLine.Children.Add(_status);
        var bottom = new Border { Child = statusLine, Background = WorkshopTheme.Brush(WorkshopTheme.Side), BorderBrush = WorkshopTheme.Brush(WorkshopTheme.Line), BorderThickness = new Thickness(0, 1, 0, 0) };
        _bottom = bottom;

        var add = WorkshopTheme.Outline(WorkshopTheme.IconText("folder", "Add to the game", 13));
        add.Click += (_, _) => _ = AddToTheGame();
        ToolTip.SetTip(add, "Copies the pack into the game's packs\\languages folder (under a name you give; nothing is overwritten) and goes on with the copy");
        var outsideRow = new DockPanel { Margin = new Thickness(12, 6) };
        DockPanel.SetDock(add, Dock.Right);
        outsideRow.Children.Add(add);
        outsideRow.Children.Add(new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 8,
            VerticalAlignment = VerticalAlignment.Center,
            Children = { WorkshopIcons.Make("alert", 15, WorkshopTheme.Brush(WorkshopTheme.Warn)), _outsideText },
        });
        _outside.Child = outsideRow;
        _outside.Background = WorkshopTheme.Brush(Color.FromArgb(0x1A, 0xD9, 0xA0, 0x3F));
        _outside.BorderBrush = WorkshopTheme.Brush(Color.FromArgb(0x55, 0xD9, 0xA0, 0x3F));
        _outside.BorderThickness = new Thickness(0, 0, 0, 1);
        // the icon at the left, the words wrapping in the rest of the window's width (the folders' paths make them long)
        var otherGameIcon = WorkshopIcons.Make("alert", 15, WorkshopTheme.Brush(WorkshopTheme.Warn));
        otherGameIcon.Margin = new Thickness(0, 0, 8, 0);
        DockPanel.SetDock(otherGameIcon, Dock.Left);
        _otherGame.Child = new DockPanel { Margin = new Thickness(12, 6), Children = { otherGameIcon, _otherGameText } };
        _otherGame.Background = _outside.Background;
        _otherGame.BorderBrush = _outside.BorderBrush;
        _otherGame.BorderThickness = _outside.BorderThickness;

        var root = new DockPanel();
        DockPanel.SetDock(top, Dock.Top);
        DockPanel.SetDock(_outside, Dock.Top);
        DockPanel.SetDock(_otherGame, Dock.Top);
        DockPanel.SetDock(bottom, Dock.Bottom);
        DockPanel.SetDock(_checkPanel, Dock.Bottom);
        root.Children.Add(top);
        DockPanel.SetDock(_packAsks, Dock.Top);
        root.Children.Add(_packAsks);
        root.Children.Add(_outside);
        root.Children.Add(_otherGame);
        root.Children.Add(bottom);
        root.Children.Add(_checkPanel);
        root.Children.Add(_centre);
        return root;
    }

    // the start page: the banner, the packs found on this computer, the actions (StartPage)
    private Control BuildStart()
    {
        // the samples apart (listed under the packs, in their own order), never among your packs even once opened
        var packs = PackCatalog.Find(PackCatalog.PackFolders(WorkshopApp.GameProgramFolder, _game), _settings.RecentPacks)
            .Where(p => !WorkshopApp.IsSample(p.Folder)).ToList();
        var samples = PackCatalog.Find([WorkshopApp.SamplesFolder], [])
            .OrderBy(p => Array.IndexOf(SampleOrder, Path.GetFileName(p.Folder)) is var k and >= 0 ? k : SampleOrder.Length).ThenBy(p => p.Name, StringComparer.Ordinal).ToList();
        var mods = Shell.ModCatalog.Find(_settings.RecentMods, RecordsPage.RecordsView.DefaultModsFolder);
        var page = new StartPage(packs, TemplateCount(), _game, _settings.RecentPacks.FirstOrDefault(p => !WorkshopApp.IsSample(p)))
        {
            Samples = samples,
            PlaySample = PlaySample,
            StartFromSample = folder => _ = StartFromSample(folder),
            // (without the game no mod can be opened: it waits)
            PutAside = _game is null ? null : Shell.PutAsideCopy.Offer(),
            TakeBack = copy => ShowShell(shell => shell.LeaveFor(() => shell.OpenWith(copy))),
            NotNow = copy =>
            {
                copy.Settle();
                UpdateState();
            },
            ShowFolder = folder => _ = Launcher.LaunchDirectoryInfoAsync(new DirectoryInfo(folder)),
            Open = Open,
            NewPack = () => _ = NewPack(),
            OpenFolder = () => _ = OpenPack(),
            ChooseGame = () => _ = ChooseGame(),
            Link = address => _ = Launcher.LaunchUriAsync(new Uri(address)),
            OpenCards = OpenCards,
            DeveloperMode = _settings.DeveloperMode,
            OpenRecords = OpenRecords,
            Mods = mods,
            Examples = Shell.ModCatalog.Examples(WorkshopApp.ExamplesFolder),
            NewMod = () => ShowShell(shell => _ = shell.AskNewMod()),
            NewMap = () => ShowShell(shell => _ = shell.AskNewMod(withMap: true)),
            OpenModFolder = () => ShowShell(shell => _ = shell.AskOpenMod()),
            OpenMod = folder => ShowShell(shell => shell.LeaveFor(() => shell.OpenMod(folder))),
            OpenExample = example => ShowShell(shell => shell.LeaveFor(() => shell.OpenMod(Shell.ModCatalog.CopyOfExample(example, RecordsPage.RecordsView.DefaultModsFolder)))),
        };
        _startPacks = packs;
        _startPage = page;
        _status.Text = $"{mods.Count} mod{(mods.Count == 1 ? "" : "s")} and {packs.Count} language pack{(packs.Count == 1 ? "" : "s")} found"
            + " · looking in the game's mods and packs folders, the program's packs folder and the folders you opened";
        return page.Build();
    }

    /// <summary>
    /// Saves the language pack open, as closing the window does, when something went wrong. Returns what is to be said of it, or "": there
    /// was nothing to save.
    /// </summary>
    internal string SavePackAtFault()
    {
        try
        {
            if (_editor is not { Dirty: true } editor)
            {
                return "";
            }
            return editor.Save() is { } why ? $"Your last translations: {why}" : "Your translations were saved in the pack.";
        }
        catch (Exception e)
        {
            return $"Your last translations could not be saved in the pack ({e.Message.TrimEnd('.')}).";
        }
    }

    private IReadOnlyList<PackSummary> _startPacks = [];
    private StartPage? _startPage;

    /// <summary>The start page last built (the tests: its buttons).</summary>
    internal StartPage? StartPageForTests => _startPage;

    /// <summary>The packs the start page lists (the tests).</summary>
    internal IReadOnlyList<PackSummary> StartPacksForTests => _startPacks;

    // how many texts a pack can translate (the template's), for the packs' progress; 0 without a game
    private int TemplateCount()
    {
        if (_game is null)
        {
            return 0;
        }
        if (_templateCount.Game != _game)
        {
            try
            {
                _templateCount = (_game, TranslatorTemplate.Build(new Darklands.Content.GameFiles(_game), []).Count);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or InvalidDataException)
            {
                _templateCount = (_game, 0);
            }
        }
        return _templateCount.Count;
    }

    private (string? Game, int Count) _templateCount;

    // the menu of the actions that are not on the bar
    private MenuFlyout MoreMenu()
    {
        var menu = new MenuFlyout();
        MenuItem Item(string text, string icon, Action run, bool enabled = true, string? gesture = null)
        {
            var item = new MenuItem { Header = text, Icon = WorkshopIcons.Make(icon, 15), IsEnabled = enabled, InputGesture = gesture is null ? null : Avalonia.Input.KeyGesture.Parse(gesture) };
            item.Click += (_, _) => run();
            return item;
        }
        var pack = _project is not null;
        menu.Items.Add(Item("New pack…", "plus", () => _ = NewPack(), _game is not null, "Ctrl+N"));
        menu.Items.Add(Item("Open pack…", "folder", () => _ = OpenPack(), _game is not null, "Ctrl+O"));
        menu.Items.Add(Item("All packs", "chevron-right", ClosePack, pack));
        menu.Items.Add(new Separator());
        menu.Items.Add(Item("Pack variables…", "braces", () => _ = Variables(), pack));
        menu.Items.Add(Item("Font pack…", "type", () => _ = BuildFontPack(ask: false), pack));
        menu.Items.Add(Item("Decorated capitals…", "book", () => _ = Capitals(), pack));
        menu.Items.Add(Item("Notes for translators and AI…", "book", () => _ = Notes(), pack));
        menu.Items.Add(Item("Export texts…", "arrow-right", () => _ = Export(), pack, "Ctrl+E"));
        menu.Items.Add(Item("Import texts…", "folder", () => _ = Import(), pack, "Ctrl+I"));
        menu.Items.Add(new Separator());
        menu.Items.Add(Item("Copy for AI (this card or screen)", "chat", () => _ = CopyForAi(), pack));
        menu.Items.Add(Item("Paste result", "check", () => _ = PasteResult(), pack));
        menu.Items.Add(new Separator());
        menu.Items.Add(Item("Game folder…", "gamepad", () => _ = ChooseGame()));
        menu.Items.Add(Item("New mod…", "plus", () => ShowShell(shell => _ = shell.AskNewMod()), _game is not null));
        menu.Items.Add(Item("Open a mod…", "folder", () => ShowShell(shell => _ = shell.AskOpenMod()), _game is not null));
        menu.Items.Add(Item(Shell.Tips.GameCardsWords(_settings.DeveloperMode), "cards", OpenCards, _game is not null));
        menu.Items.Add(Item("The game's records (read only)", "sword", OpenRecords, _game is not null));
        menu.Items.Add(new Separator());
        menu.Items.Add(Item("Translator's guide", "book", () => _ = Launcher.LaunchUriAsync(new Uri(ProjectLinks.TranslatorGuide))));
        menu.Items.Add(Item("Report a problem…", "alert", ReportProblem));
        return menu;
    }

    /// <summary>The Workshop's flag that opens the Cards page at the start.</summary>
    internal const string CardsFlag = "--cards";

    // the options whose next argument is a value, not a pack folder
    private static readonly HashSet<string> ValueFlags = ["--game", CardsPage.CardsOptions.SourcesFlag, CardsPage.CardsOptions.StoreFlag, CardsPage.CardsOptions.CompareFlag, CardsPage.CardsOptions.LocalFlag];

    private readonly string[] _args = [];
    private Shell.ModShell? _shell;

    /// <summary>
    /// Shows the mod shell (WSUI-2: one window for a mod, its parts in a sidebar) in place of the start page, made the first time;
    /// then <paramref name="then"/> (a part to show, a mod to open). Without a game folder, nothing: the shell reads the player's game.
    /// </summary>
    private void ShowShell(Action<Shell.ModShell>? then = null)
    {
        if (_game is null)
        {
            return;
        }
        if (_shell is null)
        {
            _shell = new Shell.ModShell(_game, _settings, () => CardsPage.CardsOptions.From(_args, _game, Environment.GetEnvironmentVariable));
            _shell.Leave += LeaveShell;
            _shell.ReportProblem += ReportProblem;
            _shell.ModOpened += _ => _settings.Save();
        }
        _top.IsVisible = _bottom.IsVisible = false;
        _outside.IsVisible = _otherGame.IsVisible = _checkPanel.IsVisible = false;
        _centre.Content = _shell;
        Title = WorkshopVersion.Label + (WorkshopVersion.IsBeta ? " (Beta)" : "") + " — Mods";
        then?.Invoke(_shell);
    }

    // the question about a mod's changes is answered: the window closes without asking again
    private bool _mayClose;

    // leaves the mod open, its changes asked about first in the shell (Shell.ModShell.Leaving), for something that replaces it
    private void LeaveMod(Action then)
    {
        if (_shell is { } shell && shell.HasUnsavedChanges())
        {
            ShowShell();
            shell.Leaving(then);
        }
        else
        {
            then();
        }
    }

    // back to the start page (the shell's "…" menu): the window's bars again, the start page built anew (its recent mods)
    private void LeaveShell()
    {
        if (_shell?.Project is { Dirty: true })
        {
            // left without saving: the changes go with the shell, which is made anew when it is next shown
            _shell = null;
        }
        _top.IsVisible = _bottom.IsVisible = true;
        _centre.Content = null;
        UpdateState();
    }

    /// <summary>The mod shell, once shown (tests).</summary>
    internal Shell.ModShell? ShellForTests => _shell;

    /// <summary>The mod shell is the window's page (tests).</summary>
    internal bool ShellShown => _shell is not null && _centre.Content == _shell;

    // the game's cards (the card database: a list to search; in developer mode its graph, cards and world state too), a part of the shell
    private void OpenCards() => ShowShell(shell => shell.Show(Shell.ShellPart.CardsKey));

    /// <summary>The Cards page (tests).</summary>
    internal CardsPage.CardsView? CardsForTests => _shell?.Cards;

    /// <summary>The Workshop's flag that opens the Records page at the start.</summary>
    internal const string RecordsFlag = "--records";

    // the game's records (read only until a mod is opened), a part of the shell
    private void OpenRecords() => ShowShell(shell => shell.Show(Shell.ShellPart.KindKey(shell.Records.Kind.Word)));

    /// <summary>The Records pages (tests).</summary>
    internal RecordsPage.RecordsView? RecordsForTests => _shell?.Records;

    /// <summary>The Workshop's flags that open the Pictures and the Sounds page at the start.</summary>
    internal const string PicturesFlag = "--pictures", SoundsFlag = "--sounds";

    // a mod's pictures or sounds, parts of the shell; without a mod open the shell says where they come from
    private void OpenPictures() => OpenMedia(Shell.ShellPart.PicturesKey);

    private void OpenSounds() => OpenMedia(Shell.ShellPart.SoundsKey);

    private void OpenMedia(string part) => ShowShell(shell =>
    {
        if (shell.Project is null)
        {
            shell.Say("Pictures and sounds belong to a mod: open one or make one (the … menu), then choose Pictures or Sounds in the sidebar.", WorkshopTheme.Muted);
            return;
        }
        shell.Show(part);
    });

    /// <summary>The Pictures and Sounds pages, once shown (tests).</summary>
    internal MediaPage.MediaView? PicturesForTests => _shell?.Pictures;

    internal MediaPage.MediaView? SoundsForTests => _shell?.Sounds;

    // a problem report (WorkshopReport): the zip beside the program, its folder and the issue form opened; nothing is sent
    private void ReportProblem()
    {
        if (_editor?.Dirty == true)
        {
            SavePack();
        }
        var (result, url, message) = WorkshopReport.Make(_game, _project);
        _status.Text = message;
        if (result is not null && url is not null)
        {
            WorkshopReport.Present(result, url, say => _status.Text = say);
        }
    }

    // the pack's decorated capitals (CapitalsWindow): an imported one shows at once in the preview
    private async Task Capitals()
    {
        if (_editor is null)
        {
            return;
        }
        var window = new CapitalsWindow(_editor.Project);
        window.Changed += _editor.FontsChanged;
        await window.ShowDialog(this);
    }

    /// <summary>The capitals window, shown (tests).</summary>
    internal CapitalsWindow? ShowCapitalsForTests()
    {
        if (_editor is null)
        {
            return null;
        }
        var window = new CapitalsWindow(_editor.Project);
        window.Changed += _editor.FontsChanged;
        window.Show(this);
        return window;
    }

    // the pack's notes for translators and AI (pack.json "style")
    private async Task Notes()
    {
        if (_editor is not null && await new NotesDialog(_editor.Project).ShowDialog<bool>(this))
        {
            SavePack();
            UpdateState();
        }
    }

    // the whole-file export: the dialog, then where to write the file
    private async Task Export()
    {
        if (_editor is null || _project is null)
        {
            return;
        }
        if (await new ExportDialog(_editor.Project, _editor.Current).ShowDialog<ExportChoice?>(this) is not { } choice)
        {
            return;
        }
        var name = $"{_editor.Project.Language}-texts.{choice.Format}";
        var file = await StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            Title = "Export texts",
            SuggestedFileName = name,
            DefaultExtension = choice.Format,
        });
        if (file?.TryGetLocalPath() is not { } path)
        {
            return;
        }
        var count = WriteExport(_editor.Project, _editor.Glossary, choice, path);
        _status.Text = $"Exported {count:N0} texts to {path}.";
    }

    /// <summary>
    /// The request Copy for AI puts on the clipboard: the instruction header and the chosen text's group (its card, its screen) as the
    /// export's JSON, ready to paste into an AI chat; null without a chosen text.
    /// </summary>
    internal string? AiRequest()
    {
        if (_editor?.Current is not { } current)
        {
            return null;
        }
        var key = TextTitles.Group(current).Key;
        var group = _editor.Project.Entries.Where(e => TextTitles.Group(e).Key == key).ToList();
        var items = TextExport.Items(_editor.Project, group, _editor.Glossary);
        return "Please translate these texts as the instructions say, and answer with the same JSON, each \"translation\" filled in.\n\n```json\n"
            + TextExport.Json(_editor.Project, items) + "```\n";
    }

    // Copy for AI: the request on the clipboard (nothing is sent anywhere)
    private async Task CopyForAi()
    {
        if (AiRequest() is { } request && Clipboard is { } clipboard)
        {
            await clipboard.SetTextAsync(request);
            _status.Text = "Copied for AI: paste it into a chat, then copy the answer and choose Paste result.";
        }
    }

    // Paste result: the AI's answer from the clipboard, through the import
    private async Task PasteResult()
    {
        if (Clipboard is { } clipboard && await Avalonia.Input.Platform.ClipboardExtensions.TryGetTextAsync(clipboard) is { Length: > 0 } answer)
        {
            ImportText(answer, null, "the clipboard");
        }
        else
        {
            _status.Text = "The clipboard holds no text: copy the AI's answer first.";
        }
    }

    // the whole-file import: a file the export wrote (JSON, CSV), translated; then the check and the summary
    private async Task Import()
    {
        if (_editor is null)
        {
            return;
        }
        var files = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = "Import texts",
            AllowMultiple = false,
            FileTypeFilter = [new FilePickerFileType("Exported texts (JSON, CSV, XLIFF)") { Patterns = ["*.json", "*.csv", "*.xlf", "*.xliff", "*.txt"] }],
        });
        if (files.Count == 0 || files[0].TryGetLocalPath() is not { } path)
        {
            return;
        }
        ImportText(File.ReadAllText(path), Path.GetExtension(path), Path.GetFileName(path));
    }

    /// <summary>Imports <paramref name="text"/> (a file's or the clipboard's), runs the check and shows the summary (returned for the tests).</summary>
    internal ImportSummaryWindow? ImportText(string text, string? extension, string name)
    {
        if (_editor is null)
        {
            return null;
        }
        IReadOnlyList<ImportedText> read;
        try
        {
            read = TextImport.Read(text, extension);
        }
        catch (System.Text.Json.JsonException e)
        {
            _status.Text = $"{name}: not a file of texts the Workshop can read ({e.Message}).";
            return null;
        }
        var editor = _editor;
        var result = TextImport.Apply(editor.Project, editor.Marks, read);
        editor.Save();
        RunCheck();
        editor.Refresh();
        var summary = new ImportSummaryWindow(name, result, editor.Project.Entries, editor.ListTitle,
            key =>
            {
                editor.Select(key);
                Activate();
            },
            key =>
            {
                TextImport.Use(editor.Project, editor.Marks, result, key);
                editor.Save();
                RunCheck();
                editor.Refresh();
            },
            () =>
            {
                TextImport.Undo(editor.Project, editor.Marks, result);
                editor.Save();
                RunCheck();
                editor.Refresh();
                _status.Text = $"The import of {name} is undone.";
            });
        summary.Show(this);
        _status.Text = $"{name}: {result.Imported.Count:N0} texts imported, marked for review.";
        return summary;
    }

    /// <summary>Writes the export <paramref name="choice"/> of <paramref name="project"/> to <paramref name="path"/>; the number of entries written.</summary>
    internal static int WriteExport(TextProject project, Glossary glossary, ExportChoice choice, string path)
    {
        var items = TextExport.Items(project, choice.Entries, glossary, choice.Rows);
        var text = choice.Format switch
        {
            "csv" => TextExport.Csv(project, items),
            "xlf" => TextXliff.Write(project, items),
            _ => TextExport.Json(project, items),
        };
        File.WriteAllText(path, text, new System.Text.UTF8Encoding(false));
        return items.Count;
    }

    /// <summary>Opens the export dialog without waiting (the window's pictures in the tests).</summary>
    internal ExportDialog? ShowExportForTests()
    {
        if (_editor is null)
        {
            return null;
        }
        var dialog = new ExportDialog(_editor.Project, _editor.Current);
        dialog.Show(this);
        return dialog;
    }

    private async Task Variables()
    {
        if (_editor is not null)
        {
            await new VariablesWindow(_editor.Project).ShowDialog(this);
            _editor.Refresh();
        }
    }

    // saves the pack open; what could not be written is said in the status line. Returns whether all was
    private bool SavePack()
    {
        var why = _editor?.Save();
        if (why is not null)
        {
            _status.Text = why;
        }
        return why is null;
    }

    // the pack could not be saved whole: left all the same only when the translator says so
    private async Task AskToLeavePack(Action go)
    {
        if (await new QuestionDialog("Not all is saved", $"{_status.Text}\n\nLeave the pack without saving the rest? It is lost then.", "Leave", "Stay").ShowDialog<bool>(this))
        {
            go();
        }
    }

    // back to the start page (the pack saved)
    private void ClosePack()
    {
        if (_editor?.Dirty == true && !SavePack())
        {
            _ = AskToLeavePack(LeavePack);
            return;
        }
        LeavePack();
    }

    private void LeavePack()
    {
        _project = null;
        _editor = null;
        _checkPanel.IsVisible = false;
        _outside.IsVisible = false;
        UpdateState();
    }

    private void OnKey(object? sender, Avalonia.Input.KeyEventArgs e)
    {
        if (e.Handled)
        {
            return;
        }
        // the mod shell has its own keys (it handles them first, or here when nothing has the keyboard); the editor's and the start page's are not for it
        if (ShellShown)
        {
            _shell!.KeyFromWindow(e);
            return;
        }
        var ctrl = e.KeyModifiers.HasFlag(Avalonia.Input.KeyModifiers.Control);
        if (_project is not null && _editor is not null && _editor.Key(e))
        {
            e.Handled = true;
        }
        else if (ctrl && e.Key == Avalonia.Input.Key.I && _editor is not null)
        {
            _ = Import();
            e.Handled = true;
        }
        else if (ctrl && e.Key == Avalonia.Input.Key.E && _editor is not null)
        {
            _ = Export();
            e.Handled = true;
        }
        else if (ctrl && e.Key == Avalonia.Input.Key.S && _editor is not null)
        {
            if (SavePack())
            {
                _status.Text = "Saved " + DateTime.Now.ToString("HH:mm", System.Globalization.CultureInfo.InvariantCulture) + ".";
            }
            e.Handled = true;
        }
        else if (ctrl && e.Key == Avalonia.Input.Key.N && _game is not null)
        {
            _ = NewPack();
            e.Handled = true;
        }
        else if (ctrl && e.Key == Avalonia.Input.Key.O && _game is not null)
        {
            _ = OpenPack();
            e.Handled = true;
        }
        else if (e.Key == Avalonia.Input.Key.Enter && _project is null && _startPacks.Count > 0 && FocusManager?.GetFocusedElement() is not TextBox)
        {
            Open(_settings.RecentPacks.FirstOrDefault(Directory.Exists) ?? _startPacks[0].Folder);
            e.Handled = true;
        }
    }

    private void AskAboutPack()
    {
        var asked = ShellShown ? [] : _editor?.AskedAbout ?? [];
        var words = asked.Count == 0 ? "" : $"Another program changed the pack's files, and you changed the same here: {Shell.ModShell.InWords(asked)}. "
            + "The files keep their own until you choose.";
        if (words != (string?)_packAsks.Tag)
        {
            _packAsks.Tag = words;
            _packAsks.Content = words.Length == 0 ? null : Shell.ModShell.AskBar(words, asked, mine => _editor?.Settle(mine));
        }
    }

    private void UpdateState()
    {
        AskAboutPack();
        _where.Text = _project is null ? "" : $"Game {_game ?? "not found"} · Pack {_project.Folder}";
        _packActions.IsVisible = _run.IsVisible = _runMenu.IsVisible = _project is not null;
        _gameButton.IsVisible = _project is null;
        _gameButton.Content = WorkshopTheme.IconText("gamepad", _game ?? "Find the game…", 14);
        _gameButton.Foreground = WorkshopTheme.Brush(_game is null ? WorkshopTheme.Warn : WorkshopTheme.Muted);
        _crumb.Content = _project is null
            ? new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Spacing = 8,
                Children = { new TextBlock { Text = Darklands.Platform.ProgramNames.Workshop, FontWeight = FontWeight.SemiBold, VerticalAlignment = VerticalAlignment.Center }, WorkshopTheme.BetaBadge() },
            }
            : Crumb(_project);
        _keys.Children.Clear();
        if (_project is null)
        {
            _keys.Children.Add(new TextBlock { Text = "Open the last pack", VerticalAlignment = VerticalAlignment.Center });
            _keys.Children.Add(WorkshopTheme.Key("Enter"));
            _keys.Children.Add(new TextBlock { Text = "  New pack", VerticalAlignment = VerticalAlignment.Center });
            _keys.Children.Add(WorkshopTheme.Key("Ctrl"));
            _keys.Children.Add(WorkshopTheme.Key("N"));
        }
        else
        {
            _keys.Children.Add(new TextBlock { Text = "Save", VerticalAlignment = VerticalAlignment.Center });
            _keys.Children.Add(WorkshopTheme.Key("Ctrl"));
            _keys.Children.Add(WorkshopTheme.Key("S"));
        }
        foreach (var t in _keys.Children.OfType<TextBlock>())
        {
            t.FontSize = 12;
            t.Foreground = WorkshopTheme.Brush(WorkshopTheme.Faint);
        }
        if (ShellShown)
        {
            // the mod shell keeps the window until its "…" menu goes back to the start page
        }
        else if (_project is null)
        {
            _centre.Content = BuildStart();
        }
        else if (_editor is not null && _centre.Content != _editor.View)
        {
            _centre.Content = _editor.View;
        }
        // its version in the title bar, a beta said so (WorkshopVersion)
        Title = WorkshopVersion.Label + (WorkshopVersion.IsBeta ? " (Beta)" : "")
            + (_project is null ? "" : $" — {_project.Language} · {Path.GetFileName(_project.Folder)}{(_editor?.Dirty == true ? " (not saved)" : "")}");
    }

    // "Packs › Français fr": the way back to the start page and the pack's language
    private Control Crumb(TextProject project)
    {
        var back = WorkshopTheme.Ghost(new TextBlock { Text = "Packs", Foreground = WorkshopTheme.Brush(WorkshopTheme.Muted) }, "All packs");
        back.Padding = new Thickness(6, 3);
        back.Click += (_, _) => ClosePack();
        var language = Languages.Of(project.Language);
        return new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 6,
            Children =
            {
                back,
                WorkshopIcons.Make("chevron-right", 14, WorkshopTheme.Brush(WorkshopTheme.Faint)),
                new TextBlock { Text = language?.Native ?? project.Language, FontWeight = FontWeight.SemiBold, VerticalAlignment = VerticalAlignment.Center },
                new Border
                {
                    CornerRadius = new CornerRadius(9),
                    Padding = new Thickness(7, 0),
                    Height = 18,
                    Background = WorkshopTheme.Brush(WorkshopTheme.Raised),
                    VerticalAlignment = VerticalAlignment.Center,
                    Child = new TextBlock { Text = project.Language, FontSize = 11.5, Foreground = WorkshopTheme.Brush(WorkshopTheme.Muted), VerticalAlignment = VerticalAlignment.Center },
                },
                WorkshopTheme.BetaBadge(),
            },
        };
    }

    private async Task ChooseGame()
    {
        if (await PickFolder("The folder of your Darklands (it holds DARKLAND.EXE)") is { } folder)
        {
            UseGameFolder(folder);
        }
    }

    /// <summary>The game folder chosen (the tests; the top bar's button): the mod open is left first, as it was read over the other game.</summary>
    internal void UseGameFolder(string folder)
    {
        if (Darklands.Platform.GameFolderSearch.GameFolderIn(folder, Darklands.Content.GameFiles.IsGameFolder) is not { } game)
        {
            _status.Text = $"{folder} holds no DARKLAND.EXE.";
            UpdateState();
            return;
        }
        LeaveMod(() =>
        {
            if (_shell is not null)
            {
                LeaveShell();
                // the shell reads one game folder: another is made over the new one when it is next shown
                _shell = null;
            }
            _game = _settings.GameFolder = game;
            _settings.Save();
            _status.Text = "Game folder: " + game;
            SayOtherGameFolder();
            UpdateState();
        });
    }

    private async Task OpenPack()
    {
        if (await PickFolder("Open a translation pack (its folder holds pack.json)") is { } folder)
        {
            Open(folder);
        }
    }

    private async Task NewPack()
    {
        if (_game is null)
        {
            _status.Text = "Choose the game's folder first: the texts come from your own game files.";
            return;
        }
        var dialog = new NewPackDialog(_game, PackLayout.KindFolder(WorkshopApp.GameProgramFolder, PackLayout.Languages), _settings.Author);
        if (!await dialog.ShowDialog<bool>(this))
        {
            return;
        }
        try
        {
            _settings.Author = dialog.Author ?? _settings.Author;
            var project = TextProject.Create(dialog.Folder, dialog.LanguageTag, dialog.PackName, dialog.Author, _game);
            if (dialog.BuildFont)
            {
                var (game, folder, language) = (_game, dialog.Folder, dialog.LanguageTag);
                _status.Text = "Building the font…";
                await Task.Run(() => FontNeeds.Build(game, folder, language));
            }
            Show(project);
            // Chinese, Japanese, Korean: what their font needs, said as the pack is made (1.2: said nowhere until Font pack…)
            if (FontNeeds.IsCjk(dialog.LanguageTag))
            {
                await BuildFontPack(ask: true);
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            _status.Text = e.Message;
        }
    }

    // the samples' order on the start page (WorkshopApp.SamplesFolder's folders; others after them)
    private static readonly string[] SampleOrder = ["sample-fr", "sample-es", "sample-pl", "sample-ru", "sample-el", "sample-ja", "sample-ko", "sample-fr-layouts"];

    // the folder the Workshop was started with: a mod (it has a mod.json and is no pack), else a translation pack
    private void OpenGiven(string folder)
    {
        if (_game is not null && File.Exists(Path.Combine(folder, Darklands.Content.ModFolders.ManifestName)) && !File.Exists(Path.Combine(folder, "pack.json")))
        {
            var mod = Path.GetFullPath(folder);
            ShowShell(shell => shell.LeaveFor(() => shell.OpenMod(mod)));
            return;
        }
        Open(folder);
    }

    private void Open(string folder)
    {
        // a mod with changes not saved is asked about first; it is then left, and the pack takes the window
        if (_shell?.HasUnsavedChanges() == true)
        {
            LeaveMod(() =>
            {
                LeaveShell();
                Open(folder);
            });
            return;
        }
        // the samples' shelf is read-only: a sample is never opened for editing, a pack is started from a copy of it instead
        if (WorkshopApp.IsSample(folder))
        {
            _ = StartFromSample(folder);
            return;
        }
        OpenProject(folder);
    }

    private bool OpenProject(string folder)
    {
        if (_game is null)
        {
            _status.Text = "Choose the game's folder first: the texts come from your own game files.";
            return false;
        }
        try
        {
            Show(TextProject.Open(folder, _game));
            return true;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            _status.Text = $"{folder}: {e.Message}";
            return false;
        }
    }

    /// <summary>The game's language packs folder (packs/languages beside the game's program): where every pack a player makes lives.</summary>
    internal static string GameLanguages => PackLayout.KindFolder(WorkshopApp.GameProgramFolder, PackLayout.Languages);

    /// <summary>Is <paramref name="folder"/> a pack the game's launcher lists (in the game program's or the game folder's packs)?</summary>
    internal bool InTheGamesPacks(string folder)
    {
        var full = Path.TrimEndingDirectorySeparator(Path.GetFullPath(folder));
        return PackCatalog.PackFolders(WorkshopApp.GameProgramFolder, _game).SelectMany(PackLayout.PacksIn)
            .Any(p => string.Equals(Path.TrimEndingDirectorySeparator(Path.GetFullPath(p)), full, StringComparison.OrdinalIgnoreCase));
    }

    // a sample played from the start page, straight from the shelf (never opened, nothing written there): the game at the church, its
    //   test saves in the Workshop's own folder, with the game's HD fonts when the game's own fonts lack the sample's letters
    private void PlaySample(string folder)
    {
        if (_game is null)
        {
            _status.Text = "Choose the game's folder first: the texts come from your own game files.";
            return;
        }
        var language = Darklands.Localization.LanguagePack.Load(folder, out _)?.Language ?? "";
        var hd = Path.Combine(PackLayout.KindFolder(WorkshopApp.GameProgramFolder, "fonts"), "hd-fonts");
        var font = !FontNeeds.IsCjk(language) && !FontNeeds.HasFontPack(folder) && FontNeeds.LackedByTheGame(_game, language).Length > 0 && Directory.Exists(hd) ? hd : null;
        var saves = Path.Combine(WorkshopSettings.Folder, "sample-saves", Path.GetFileName(Path.TrimEndingDirectorySeparator(folder)));
        if (Launch(folder, SampleStart.Replace("msg:", "card:", StringComparison.Ordinal), saves, font))
        {
            _status.Text = $"The game starts with {Path.GetFileName(folder)} at the church{(font is null ? "" : ", in the game's HD fonts")} (its test saves apart, in the Workshop's own folder).";
        }
    }

    // "Start from this sample": a copy of the sample in the game's packs/languages under a name the player gives, opened; its font from
    //   the player's game offered when its letters need one (the CJK samples bring theirs)
    private async Task StartFromSample(string sample)
    {
        if (_game is null)
        {
            _status.Text = "Choose the game's folder first: the texts come from your own game files.";
            return;
        }
        var suggested = Path.GetFileName(Path.TrimEndingDirectorySeparator(sample)).Replace("sample-", "", StringComparison.Ordinal);
        var copy = await CopyIntoTheGame(sample, suggested, "Start from this sample",
            "Your pack starts as a copy of this sample, in the game's packs\\languages folder, where the launcher lists it. The sample itself stays as it is. Name your pack:");
        if (copy is null)
        {
            return;
        }
        // the copy is the player's: no longer named a sample
        PackNaming.DropSampleMark(copy);
        if (OpenProject(copy))
        {
            _status.Text = $"Your pack {Path.GetFileName(copy)} is in {GameLanguages}: a copy of the sample, yours to change.";
            if (_project is { } project && !FontNeeds.IsCjk(project.Language))
            {
                await BuildFontPack(ask: true);
            }
        }
    }

    // a pack opened from outside the game's packs, copied in ("Add to the game"); the copy opened, the original left as it was
    private async Task AddToTheGame()
    {
        if (_project is null)
        {
            return;
        }
        if (!SavePack())
        {
            return;
        }
        var from = _project.Folder;
        var copy = await CopyIntoTheGame(from, Path.GetFileName(Path.TrimEndingDirectorySeparator(from)), "Add to the game",
            "The pack is copied into the game's packs\\languages folder, where the launcher lists it, and the Workshop goes on with the copy. "
            + "The folder you opened stays as it was. Name the copy:");
        if (copy is not null && OpenProject(copy))
        {
            _status.Text = $"Copied into the game's packs: you are now editing {copy}. {from} stays as it was.";
            SayOtherGameFolder();
        }
    }

    /// <summary>
    /// Copies the pack in <paramref name="from"/> into the game's packs/languages under a name the player gives (asked, <paramref
    /// name="suggested"/> first); an existing pack of that name is never overwritten: the name is asked again. Its test saves
    /// (.workshop/saves) stay behind. The copy's folder, or null when the player cancels.
    /// </summary>
    private async Task<string?> CopyIntoTheGame(string from, string suggested, string title, string text)
    {
        var name = PackNaming.FreeName(GameLanguages, suggested);
        var note = "";
        while (true)
        {
            var asked = await new NameDialog(title, text + note, name).ShowDialog<string?>(this);
            if (asked is null)
            {
                return null;
            }
            if (PackNaming.Problem(GameLanguages, asked) is { } problem)
            {
                name = PackNaming.FreeName(GameLanguages, asked.Trim());
                note = "\n\n" + problem;
                continue;
            }
            var to = Path.Combine(GameLanguages, asked.Trim());
            try
            {
                PackNaming.Copy(from, to);
                return to;
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                _status.Text = $"Could not copy into {to}: {e.Message}";
                return null;
            }
        }
    }

    /// <summary>Where a sample plays from the start page: the church by day, the text every sample translates.</summary>
    internal const string SampleStart = "msg:$CITYC00#0";

    private void Show(TextProject project)
    {
        if (_editor?.Dirty == true && !SavePack())
        {
            // (why is said: the pack open stays)
            return;
        }
        _project = project;
        // a pack outside the game's packs plays and edits as any other, but the launcher will not list it: said, with the way in
        _outside.IsVisible = !InTheGamesPacks(project.Folder);
        _outsideText.Text = "Not in the game's packs: the launcher won't list it. Add to the game copies it into packs\\languages "
            + "(the folder you opened stays as it is).";
        _editor = new TextEditorView(project);
        _editor.Changed += UpdateState;
        _findings.ItemsSource = null;
        _checkPanel.IsVisible = false;
        _settings.Opened(project.Folder);
        _settings.Save();
        _status.Text = "Opened " + Path.GetFileName(project.Folder) + ".";
        SayOtherGameFolder();
        UpdateState();
    }

    // the font pack from the player's own fonts, for the pack's language: offered when a new pack's language has letters the game's
    // fonts lack (ask), built at once from the toolbar; the preview uses it at once, and the build's glyph charts are shown
    private async Task BuildFontPack(bool ask)
    {
        if (_project is null || _editor is null || _game is null)
        {
            return;
        }
        if (FontNeeds.IsCjk(_project.Language))
        {
            // Chinese, Japanese, Korean: a font of the pack's own, not the Workshop's pixel fonts (the guide says how); nothing is
            //   built. The advice in a dialog, from the menu and as a new pack is made alike (1.2: the status bar cut it off after a
            //   few words), with the guide a click away; the status bar keeps a short line pointing to it
            _status.Text = FontNeeds.CjkFontStatus;
            if (await new QuestionDialog("Fonts for Chinese, Japanese and Korean", FontNeeds.CjkFontHint, "Open the translator's guide", "Close").ShowDialog<bool>(this))
            {
                _ = Launcher.LaunchUriAsync(new Uri(ProjectLinks.TranslatorGuide));
            }
            return;
        }
        var lacking = FontNeeds.LackedByTheGame(_game, _project.Language);
        if (ask && (lacking.Length == 0 || FontNeeds.HasFontPack(_project.Folder)))
        {
            return;
        }
        if (ask)
        {
            var question = new QuestionDialog("A font for your language",
                $"The game's fonts have no {Sample(lacking)}. The Workshop can build them in the game's own pixel style from your game's fonts, "
                + "into your pack (its fonts folder); players get them with the pack. The preview uses them at once.",
                "Build the font pack", "Not now");
            if (!await question.ShowDialog<bool>(this))
            {
                _status.Text = "No font pack: letters the game's fonts lack are drawn as '?'. Font pack… builds it.";
                return;
            }
        }
        var (game, folder, language) = (_game, _project.Folder, _project.Language);
        _status.Text = "Building the font pack…";
        var counts = await Task.Run(() => FontNeeds.Build(game, folder, language));
        _editor.FontsChanged();
        _status.Text = $"Font pack built for {language} ({FontNeeds.Scripts(language)}): {string.Join(", ", counts.Select((n, i) => $"font {i + 1} {n} letters"))}.";
        if (FontNeeds.Charts(folder) is { Count: > 0 } charts)
        {
            await new ChartsWindow(charts).ShowDialog(this);
        }
    }

    private static string Sample(string letters) =>
        letters.Length <= 12 ? string.Join(" ", letters.Select(c => c.ToString())) : string.Join(" ", letters.Take(12).Select(c => c.ToString())) + " …";

    /// <summary>The text editor of the pack open (the tests; null: none).</summary>
    internal TextEditorView? Editor => _editor;

    /// <summary>Runs the check as its button does (the window's pictures in the tests).</summary>
    internal void RunCheckForTests() => RunCheck();

    /// <summary>Starts a pack from a sample as its start page row does (the name asked, the copy opened, its font offered).</summary>
    internal Task StartFromSampleForTests(string folder) => StartFromSample(folder);

    /// <summary>Plays a sample as its start page row does.</summary>
    internal void PlaySampleForTests(string folder) => PlaySample(folder);

    /// <summary>The open pack copied into the game's packs, as the Add to the game button does.</summary>
    internal Task AddToTheGameForTests() => AddToTheGame();

    /// <summary>Opens a pack as Open pack… does.</summary>
    internal void OpenForTests(string folder) => Open(folder);

    /// <summary>The open pack's folder.</summary>
    internal string? PackFolderForTests => _project?.Folder;

    /// <summary>The line over the editor for a pack outside the game's packs, when shown.</summary>
    internal string? OutsideNoticeForTests => _outside.IsVisible ? _outsideText.Text : null;

    /// <summary>Play in game (at the text, or from the start), as its buttons do; the status line after it.</summary>
    internal string PlayInGameForTests(bool atText)
    {
        RunGame(atText);
        return _status.Text ?? "";
    }

    private void RunCheck()
    {
        if (_editor is null)
        {
            return;
        }
        if (!SavePack())
        {
            return;
        }
        // the fonts and layouts the translator wrote by hand since the pack was opened (the preview shows the text the check measures);
        //   what is wrong with them is among the check's findings (the check reads the same files)
        if (ReadPackFilesAgain() is null)
        {
            return;
        }
        IReadOnlyList<LanguagePackCheck.Finding> findings;
        try
        {
            findings = _editor.Check();
        }
        catch (Exception e) when (IsPackFileProblem(e))
        {
            // a pack.json or a text file half written (the translator's editor saving it), or held by another program: said, not a crash
            _status.Text = "The check could not read the pack: " + e.Message;
            return;
        }
        _findings.ItemsSource = findings;
        var errors = findings.Count(f => f.Severity == LanguagePackCheck.Severity.Error);
        var overflows = findings.Count(f => f.Severity == LanguagePackCheck.Severity.Overflow);
        var notes = findings.Count - errors - overflows;
        var summary = findings.Count == 0
            ? "The game's check: no findings."
            : $"The game's check: {Count(errors, "error")} · {overflows.ToString("N0", CultureInfo.InvariantCulture)} too wide or too long · {Count(notes, "note")}";
        _checkPanel.Header = summary;
        _checkCount.Text = errors.ToString(System.Globalization.CultureInfo.InvariantCulture);
        _checkPill.IsVisible = errors > 0;
        _checkPanel.IsVisible = true;
        _checkPanel.IsExpanded = findings.Count > 0;
        _status.Text = summary;
        UpdateState();
    }

    private static string Count(int n, string what) => n.ToString("N0", CultureInfo.InvariantCulture) + " " + what + (n == 1 ? "" : "s");

    /// <summary>
    /// Where the game's translation test starts for <paramref name="entry"/> (Walpurgis --start-at): a card text's card and passage,
    /// a screen text's screen; null for a text with neither (names, texts no session showed).
    /// </summary>
    internal static string? StartTarget(TextEntry entry) =>
        entry.Key.StartsWith("msg:", StringComparison.Ordinal) ? "card:" + entry.Key[4..]
        // a screen text: the screen its box records (StartAt.Screens), none for a text whose screen was not seen
        : TextTitles.Section(entry) == "Screens" && entry.Screens.FirstOrDefault(StartAt.Screens.ContainsKey) is { } screen ? "screen:" + screen
        : null;

    // the game with the pack: at the text chosen (a translation test, --start-at), or from the start
    private void RunGame(bool atText)
    {
        if (_project is null || _editor is null)
        {
            return;
        }
        if (!SavePack())
        {
            return;
        }
        // the fonts and layouts the translator wrote by hand since the pack was opened: the preview shows what the game will draw
        if (ReadPackFilesAgain() is not { } problems)
        {
            return;
        }
        // a test game's saves go to the pack's own .workshop folder, never the player's SAVES (at a text and from the start alike)
        var target = atText && _editor.Current is { } current ? StartTarget(current) : null;
        if (!Launch(_project.Folder, target, Path.Combine(_project.Folder, ".workshop", "saves"), null))
        {
            return;
        }
        UpdateState();
        _status.Text = target is not null ? $"The game starts at {target[(target.IndexOf(':', StringComparison.Ordinal) + 1)..]} (a Quick Start party; saves go to the pack's .workshop folder)."
            : atText ? "This text is not on a card or a screen the game can open at: the game starts from the start."
            : "The game starts from the start (its saves go to the pack's .workshop folder).";
        // the game uses the game's fonts or the original layout for what it cannot read: said first, so the translator knows why
        if (problems.Count > 0)
        {
            _status.Text = $"The pack's own files have {Count(problems.Count, "problem")} (the check lists them): {problems[0]}";
        }
        SayOtherGameFolder();
    }

    /// <summary>
    /// The pack's fonts and layouts read again (TextEditorView.ReadPackFilesAgain) and what is wrong with them; null, said in the
    /// status line, when the files cannot be read at all (one held by another program), so the click goes no further.
    /// </summary>
    // Not in the original: the 1.2 Workshop (the translator's path: a hand-made file read again must never take the Workshop down).
    private IReadOnlyList<string>? ReadPackFilesAgain()
    {
        try
        {
            return _editor!.ReadPackFilesAgain();
        }
        catch (Exception e) when (IsPackFileProblem(e))
        {
            _status.Text = "The pack's fonts or layout could not be read: " + e.Message;
            return null;
        }
    }

    // a pack's file that cannot be read now: held by another program, half written, not what its kind of file must be
    private static bool IsPackFileProblem(Exception e) =>
        e is IOException or UnauthorizedAccessException or System.Text.Json.JsonException or InvalidDataException or FormatException;

    // the launcher set to another copy of the game than the Workshop's: said in a line over the editor (the test game is the
    //   Workshop's copy, a game started from the launcher the other); looked at again as a pack opens, the game folder changes and
    //   a test game starts (the launcher may have been changed meanwhile)
    private void SayOtherGameFolder()
    {
        var warning = _project is null ? null : LauncherGameFolder.Warning(_game, WorkshopApp.GameProgramFolder);
        _otherGame.IsVisible = warning is not null;
        _otherGameText.Text = warning ?? "";
    }

    /// <summary>The line over the editor about the launcher's other game folder, when shown (the tests).</summary>
    internal string? OtherGameNoticeForTests => _otherGame.IsVisible ? _otherGameText.Text : null;

    /// <summary>The program a test game is started with (the tests put a stand-in here); null: the game's own (WorkshopApp.GameProgram).</summary>
    internal static Func<ProcessStartInfo, bool>? StartProcessForTests { get; set; }

    // the game with a pack, as a translation test: at <paramref name="target"/> (Walpurgis --start-at) or from the start, its saves in
    //   <paramref name="saves"/>, a font pack if given; false (said in the status line, or a dialog for an older game) when it cannot start
    private bool Launch(string pack, string? target, string saves, string? fontPack)
    {
        var program = WorkshopApp.GameProgram;
        if (StartProcessForTests is null && !File.Exists(program))
        {
            _status.Text = $"The game's program is not in the folder above the Workshop's, nor beside it ({program}).";
            return false;
        }
        // a game older than the Workshop plays with (WorkshopVersion.NeedsGame, one version for all its play): said here, in a
        //   short line and in full in a dialog, instead of starting it
        if (WorkshopApp.OlderGame() is { } older && WorkshopApp.GameProgramVersion() is { } version)
        {
            _status.Text = WorkshopVersion.OlderGameLine(version);
            _ = SayOlderGame(older);
            return false;
        }
        var start = new ProcessStartInfo(program) { UseShellExecute = false };
        start.ArgumentList.Add("--language-pack");
        start.ArgumentList.Add(pack);
        Directory.CreateDirectory(saves);
        start.ArgumentList.Add("--saves");
        start.ArgumentList.Add(saves);
        if (fontPack is not null)
        {
            start.ArgumentList.Add("--font-pack");
            start.ArgumentList.Add(fontPack);
        }
        if (target is not null)
        {
            start.ArgumentList.Add("--start-at");
            start.ArgumentList.Add(target);
        }
        if (_game is not null)
        {
            start.ArgumentList.Add(_game);
        }
        if (StartProcessForTests is { } stand)
        {
            return stand(start);
        }
        Process.Start(start);
        return true;
    }

    private async Task SayOlderGame(string words)
    {
        if (await new QuestionDialog("The game is older than the Workshop", words, "Open the releases page", "Close").ShowDialog<bool>(this))
        {
            _ = Launcher.LaunchUriAsync(new Uri(ProjectLinks.Releases));
        }
    }

    private async Task<string?> PickFolder(string title)
    {
        var folders = await StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions { Title = title, AllowMultiple = false });
        return folders.Count > 0 ? folders[0].TryGetLocalPath() : null;
    }
}

/// <summary>A question with two answers (true: the first).</summary>
internal sealed class QuestionDialog : Window
{
    public QuestionDialog(string title, string text, string yes, string no)
    {
        Title = title;
        Width = 480;
        SizeToContent = SizeToContent.Height;
        Background = WorkshopTheme.Brush(WorkshopTheme.Wood);
        var ok = new Button { Content = yes, IsDefault = true };
        ok.Click += (_, _) => Close(true);
        var cancel = new Button { Content = no, IsCancel = true };
        cancel.Click += (_, _) => Close(false);
        Content = new StackPanel
        {
            Spacing = 14,
            Margin = new Thickness(18),
            Children =
            {
                new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap },
                new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, HorizontalAlignment = HorizontalAlignment.Right, Children = { ok, cancel } },
            },
        };
    }
}

/// <summary>The font pack's glyph charts (the card texts' font, each script), drawn without smoothing.</summary>
internal sealed class ChartsWindow : Window
{
    public ChartsWindow(IReadOnlyList<string> charts)
    {
        Title = "The font pack's letters";
        Width = 900;
        Height = 640;
        Background = WorkshopTheme.Brush(WorkshopTheme.Wood);
        var panel = new StackPanel { Spacing = 8, Margin = new Thickness(14) };
        foreach (var chart in charts)
        {
            panel.Children.Add(new TextBlock { Text = Path.GetFileNameWithoutExtension(chart), FontWeight = FontWeight.SemiBold, Foreground = WorkshopTheme.Brush(WorkshopTheme.Gold) });
            var bitmap = new Avalonia.Media.Imaging.Bitmap(chart);
            var image = new Image { Source = bitmap, Width = bitmap.PixelSize.Width, Height = bitmap.PixelSize.Height, HorizontalAlignment = HorizontalAlignment.Left };
            RenderOptions.SetBitmapInterpolationMode(image, Avalonia.Media.Imaging.BitmapInterpolationMode.None);
            panel.Children.Add(image);
        }
        Content = new ScrollViewer { Content = panel, HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Auto };
    }
}
