using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Darklands.Cards;
using Darklands.Workshop.RecordsPage;
using Darklands.Workshop.Shell;
using static Darklands.Workshop.CardsPage.CardsUi;

namespace Darklands.Workshop.CardEditor;

/// <summary>
/// The card editor, the mod's Story › Cards, as a storyboard (CARDS-6). The board fills the work area: the mod's cards are tabs
/// along the top (with "+ New card", "Card settings" and "Try this card"), each page of the card shown is a box with its whole text
/// and a labelled row, with its own handle, for every way out, and an arrow from a handle to the box it leads to (<see cref="StoryBoardView"/>).
/// A click on a box opens a drawer at the right to change that page (<see cref="PageDrawer"/>); "Card settings" opens the card's own
/// choices there (<see cref="SettingsDrawer"/>); nothing selected, the board has the full width. A guide strip explains the board
/// the first time. Every change is one step of the mod's undo history (Ctrl+Z) and is written into mod.json by Save, the rest of the
/// file kept as written; the boxes moved are kept beside it (EditorLayout). The game's own check of the cards runs as they change:
/// its problems are marked on the tab and on the page's box.
/// </summary>
// Not in the original: the Workshop's card editor.
internal sealed partial class CardEditorView : UserControl
{
    private readonly RecordsProject _project;
    private readonly Func<bool> _developer;
    private readonly WorkshopSettings? _store;
    private readonly CardPreview _preview;
    private readonly ContentControl _tabs = new();
    private readonly ContentControl _guide = new();
    private readonly ContentControl _notice = new();
    private readonly ContentControl _board = new();
    private readonly Border _drawer = new();
    private readonly ScrollViewer _drawerScroll = new() { HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled };
    // (its margin, not the scroll's padding: a padding left the form wider than the drawer, its right edge cut)
    private readonly ContentControl _form = new() { Margin = new Thickness(18, 16) };
    private readonly Dictionary<int, BoardViewState> _views = [];
    // what the editor shows. Before it shows something else, the box the modder types in hands in its words (OpenBoxes): they belong to
    //   the card and page shown until then
    private int? _card
    {
        get;
        set => Showing(ref field, value);
    }

    private string? _page
    {
        get;
        set => Showing(ref field, value);
    }

    private bool _settings
    {
        get;
        set => Showing(ref field, value);
    }

    private void Showing<T>(ref T shown, T value)
    {
        if (!EqualityComparer<T>.Default.Equals(shown, value))
        {
            OpenBoxes.HandIn(this);
            shown = value;
        }
    }

    private string? _refused;
    private IReadOnlyList<CardProblem> _problems = [];

    /// <summary>The width of the drawer at the right of the board.</summary>
    public const double DrawerWidth = 460;

    /// <summary>The editor of <paramref name="project"/>'s cards; <paramref name="developer"/> says whether developer mode is on.</summary>
    /// <param name="project">The mod.</param>
    /// <param name="gameFolder">The game's folder (the page drawn as the game draws it).</param>
    /// <param name="developer">Whether developer mode is on.</param>
    /// <param name="settings">What the Workshop remembers (the first-time guide's "Got it"), or null (the tests).</param>
    public CardEditorView(RecordsProject project, string gameFolder, Func<bool> developer, WorkshopSettings? settings = null)
    {
        _project = project;
        _developer = developer;
        _store = settings;
        _preview = new CardPreview(gameFolder);
        _drawerScroll.Content = _form;
        _drawer.Child = _drawerScroll;
        _drawer.Width = DrawerWidth;
        _drawer.Background = B(WorkshopTheme.Surface);
        _drawer.BorderBrush = B(WorkshopTheme.Line2);
        _drawer.BorderThickness = new Thickness(1, 0, 0, 0);
        var work = new DockPanel();
        DockPanel.SetDock(_drawer, Dock.Right);
        work.Children.Add(_drawer);
        work.Children.Add(_board);
        var all = new DockPanel();
        foreach (var strip in new Control[] { _tabs, _guide, _notice })
        {
            DockPanel.SetDock(strip, Dock.Top);
            all.Children.Add(strip);
        }
        all.Children.Add(work);
        Content = all;
        _clicks = new ClickWatch(this, () =>
        {
            if (_drawerWaits)
            {
                Refresh();
            }
            else
            {
                RefreshAround();
            }
        });
        project.Changing += () => OpenBoxes.HandIn(this);
        _card = project.ModCardList.FirstOrDefault()?.Number;
        Refresh();
    }

    /// <summary>Raised after each change to the mod's cards (the shell's counts, marks and Undo follow).</summary>
    public event Action? Changed;

    /// <summary>Raised by "Copy the shape of one of the game's cards…" (the shell shows the game's cards with "Copy into my mod").</summary>
    public event Action? CopyFromGame;

    /// <summary>The mod whose cards these are.</summary>
    internal RecordsProject Project => _project;

    /// <summary>The card shown, or null (the tests).</summary>
    internal int? CardShown => _card;

    /// <summary>The page open in the drawer, or null when none is (the tests).</summary>
    internal string? PageShown => _settings || _picker ? null : _page;

    /// <summary>The drawer shows the card's settings (the tests).</summary>
    internal bool SettingsShown => _settings;

    /// <summary>The last edit refused, in words, or null (shown over the board).</summary>
    internal string? Refused => _refused;

    /// <summary>The game's check of the cards as they stand (the tests).</summary>
    internal IReadOnlyList<CardProblem> Problems => _problems;

    /// <summary>The way being picked for, or null (the tests: the picker of a way's target is open).</summary>
    internal (int Page, int? Option, string Field)? Picking { get; private set; }

    /// <summary>The first-time guide is shown over the board (the tests).</summary>
    internal bool GuideShown => _store is { CardGuideDismissed: false };

    // ---- what the tests and the shell do ----

    /// <summary>Shows card <paramref name="number"/>; with <paramref name="page"/>, that page open in the drawer too.</summary>
    internal void Show(int number, string? page = null)
    {
        if (_project.ModCardOf(number) is not { } card)
        {
            return;
        }
        _map = false;
        _card = number;
        _page = page is not null && card.Page(page) is not null ? page : null;
        _reveal = _page is not null;
        _settings = false;
        _picker = false;
        Picking = null;
        _refused = null;
        Refresh();
    }

    /// <summary>Opens page <paramref name="id"/> of the card shown in the drawer.</summary>
    internal void ShowPage(string id)
    {
        _map = false;
        // (words handed in first: a title typed may be what the page is called now)
        OpenBoxes.HandIn(this);
        _page = NameNow(id);
        _reveal = true;
        _settings = false;
        _picker = false;
        Picking = null;
        _refused = null;
        Refresh();
    }

    /// <summary>Closes the drawer: the board has the full width again.</summary>
    internal void CloseDrawer()
    {
        _page = null;
        _settings = false;
        _picker = false;
        _pickerFromSettings = false;
        Picking = null;
        Refresh();
    }

    /// <summary>Opens or closes the card's settings in the drawer.</summary>
    internal void ShowSettings(bool open)
    {
        _map &= !open;
        _settings = open;
        _picker = false;
        _pickerFromSettings = false;
        if (open)
        {
            _page = null;
        }
        Picking = null;
        Refresh();
    }

    /// <summary>Dismisses the first-time guide for good ("Got it": the Workshop remembers it in its own settings).</summary>
    internal void DismissGuide()
    {
        if (_store is { } store)
        {
            if (_map)
            {
                store.StoryMapGuideDismissed = true;
            }
            else
            {
                store.CardGuideDismissed = true;
            }
            store.Save();
        }
        Refresh();
    }

    /// <summary>Opens the target picker of a way out: page <paramref name="page"/>'s, or its option's, under <paramref name="field"/>.</summary>
    internal void Pick(int page, int? option, string field)
    {
        Picking = (page, option, field);
        Refresh();
    }

    /// <summary>Makes the way the picker is open for lead to <paramref name="target"/>; returns why it was refused, or null.</summary>
    internal string? Choose(PageTarget target)
    {
        if (Picking is not { } p)
        {
            return "No way is being picked.";
        }
        Picking = null;
        return Edit(c => CardEdits.SetTarget(c, p.Page, p.Option, p.Field, Now(target)));
    }

    // the pages renamed since the editor was opened, by their old names: a box or a list drawn before still says the old one
    private readonly Dictionary<(int Card, string Page), string> _renamed = [];

    // what a page of the card shown is called now
    private string NameNow(string page)
    {
        for (var renames = _renamed.Count; renames > 0 && Current is { } card && card.Page(page) is null && _renamed.TryGetValue((card.Number, page), out var now); renames--)
        {
            page = now;
        }
        return page;
    }

    private PageTarget Now(PageTarget target) => target.Page is { } page ? target with { Page = NameNow(page) } : target;

    // a page is called something else now: what the drawer keeps by its name goes with it
    private void Renamed(int card, string from, string to)
    {
        _renamed.Remove((card, to));
        _renamed[(card, from)] = to;
        foreach (var key in _openChoices.Where(k => k.StartsWith(from + ":", StringComparison.Ordinal)).ToList())
        {
            _openChoices.Remove(key);
            _openChoices.Add(to + key[from.Length..]);
        }
        if (_seenPages.Remove(from))
        {
            _seenPages.Add(to);
        }
    }

    // hands in what is typed in an open box before an edit; returns why the words were refused, to be said beside what the edit does
    private string? HandedIn()
    {
        _refused = null;
        OpenBoxes.HandIn(this);
        return _refused;
    }

    /// <summary>Applies an edit to the card shown (<see cref="CardEdits"/>): one step of the undo history. Returns why it was refused, or null.</summary>
    internal string? Edit(Func<System.Text.Json.Nodes.JsonObject, CardEdit> edit, bool quiet = false, Func<System.Text.Json.Nodes.JsonObject, (string Box, double X, double Y)?>? place = null)
    {
        if (_card is not int number)
        {
            return "No card is shown.";
        }
        var words = HandedIn();
        var pageIndex = Current?.Page(_page ?? "")?.Index;
        var pagesBefore = Current?.Pages.Count ?? 0;
        var refused = _project.EditCard(number, edit, place);
        _refused = refused ?? words;
        // a renamed or moved page stays the page open; one taken out closes the drawer
        if (refused is null && _project.ModCardOf(number) is { } card && _page is { } before && card.Page(before) is null)
        {
            var now = card.Pages.Count >= pagesBefore && pageIndex is int i && i < card.Pages.Count ? card.Pages[i].Id : null;
            if (now is not null)
            {
                Renamed(number, before, now);
            }
            _page = now;
        }
        Changed?.Invoke();
        if (quiet && refused is null)
        {
            // a text typed: the drawer stays as it is (the box keeps the focus), the rest follows
            RefreshAround();
        }
        else
        {
            Refresh();
        }
        return refused;
    }

    /// <summary>
    /// Adds a new card on the first free number of the mod: one page that leads back where the
    /// party came from, recorded in saved games as the travel map. Returns its number.
    /// </summary>
    internal int NewCard()
    {
        var number = _project.FreeCardNumber();
        _refused = _project.AddCard(CardEdits.NewCard(number, CardWords.TravelMap), $"New card {Num(number)}");
        Changed?.Invoke();
        Show(number);
        return number;
    }

    /// <summary>Adds a copy of one of the game's cards (its shape, the copy-from view) and shows it; returns why it was refused, or null.</summary>
    internal string? AddCopy(System.Text.Json.Nodes.JsonObject card, string label)
    {
        var refused = _project.AddCard(card, label);
        Changed?.Invoke();
        if (refused is null)
        {
            Show(ModCard.Of(card).Number);
        }
        else
        {
            _refused = refused;
            Refresh();
        }
        return refused;
    }

    /// <summary>Takes the card shown out of the mod; returns why it was refused, or null.</summary>
    internal string? RemoveCard()
    {
        if (_card is not int number)
        {
            return "No card is shown.";
        }
        _refused = _project.RemoveCard(number);
        if (_refused is null)
        {
            _card = _project.ModCardList.FirstOrDefault()?.Number;
            _page = null;
            _settings = false;
        }
        Changed?.Invoke();
        Refresh();
        return _refused;
    }

    // ---- drawing ----

    // the card shown, as the project holds it now
    private ModCard? Current => _card is int n ? _project.ModCardOf(n) : null;

    // while a mouse button is held down nothing is drawn again (ClickWatch); whether the drawer is among what waits
    private readonly ClickWatch _clicks;
    private bool _drawerWaits;

    /// <summary>Draws the board, the tabs and the drawer again for the cards as they stand (a change, an undo, a save).</summary>
    /// <remarks>While a mouse button is held down on the editor it waits until the click is done.</remarks>
    internal void Refresh()
    {
        OpenBoxes.HandIn(this);
        if (_clicks.Waits())
        {
            _drawerWaits = true;
            return;
        }
        _drawerWaits = false;
        if (Current is null)
        {
            _card = _project.ModCardList.FirstOrDefault()?.Number;
            _page = null;
            // a mod with no card shows the story map, empty, with its big "New card" (trip 3 of the guide's writer)
            _map |= _card is null;
        }
        if (Current is { } card && _page is { } gone && card.Page(gone) is null)
        {
            // (its title taken back or made again by an Undo or Redo: the page in its place is the one open)
            var now = _drawn is var (number, page, pages) && number == card.Number && pages == card.Pages.Count ? card.Pages[page].Id : null;
            if (now is not null)
            {
                Renamed(card.Number, gone, now);
            }
            _page = now;
        }
        if (Current is null)
        {
            _settings = false;
        }
        _problems = _project.CheckCards();
        _names = _project.PhraseNames();
        _saintsYear = null;
        RefreshAround();
        _drawer.IsVisible = !_map && (_settings || _picker || _page is not null);
        OpenBoxes.Redraw(_form, () =>
            _form.Content = _map ? null : _picker ? PictureDrawer() : _settings ? SettingsDrawer() : _page is not null ? PageDrawer() : null);
        _drawn = Current is { } shown && shown.Page(_page ?? "") is { } open ? (shown.Number, open.Index, shown.Pages.Count) : null;
    }

    // the page the drawer was drawn for last: its card, its place among the card's pages, and how many those were
    private (int Card, int Page, int Pages)? _drawn;

    // the tabs, the guide, the board: all but the drawer (a text being typed in it keeps its box)
    private void RefreshAround()
    {
        if (_clicks.Waits())
        {
            return;
        }
        _problems = _project.CheckCards();
        _tabs.Content = Tabs();
        _guide.Content = Guide();
        _notice.Content = Notice();
        _board.Content = _map ? (_project.ModCardList.Count == 0 ? EmptyMap() : MapBoard()) : Current is not { } card ? EmptyMap() : Board(card);
        if (_drawer.IsVisible)
        {
            RefreshPreview();
        }
    }

    /// <summary>The one line of guide on the empty story map of a mod with no card.</summary>
    internal const string EmptyMapWords = "The mod has no card yet. A card is one story event: press New card to start one, or copy the shape of one of the game's.";

    // the story map of a mod with no card: the empty board, and in the middle one line of guide and a big "New card" (a new, empty card
    //   opens at once as its storyboard; "Copy the shape…" shows the game's cards)
    /// <summary>The guide chapter "Show me how" opens now: the Story map's while the map is shown, else the card storyboard's.</summary>
    internal string GuideChapter => _map ? WorkshopLinks.StoryMapGuide : WorkshopLinks.StoryboardGuide;

    private Control EmptyMap()
    {
        var button = NewCardButton();
        button.Padding = new Thickness(26, 12);
        button.FontSize = 18;
        button.HorizontalAlignment = HorizontalAlignment.Center;
        button.Margin = new Thickness(0, 14, 0, 0);
        var centre = new StackPanel
        {
            VerticalAlignment = VerticalAlignment.Center,
            HorizontalAlignment = HorizontalAlignment.Center,
            MaxWidth = 460,
            Children = { Words(EmptyMapWords, 15, WorkshopTheme.Muted), button },
        };
        var map = new StoryBoardView(MapOf(), null, new Dictionary<string, MessageLevel>(), new MapActions(this), _mapView, map: true);
        return new Grid { Children = { map, centre } };
    }

    // ---- the tabs ----

    // the mod's cards along the top (each with its plain title and number), + New card, and at the right Card settings and Try this card
    private Control Tabs()
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6 };
        row.Children.Add(MapTab());
        foreach (var card in _project.ModCardList)
        {
            var shown = !_map && card.Number == _card;
            var label = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 7 };
            if (TabThumb(card) is { } thumb)
            {
                label.Children.Add(thumb);
            }
            label.Children.Add(new TextBlock { Text = card.Display(34), FontSize = 13.5, FontWeight = shown ? FontWeight.SemiBold : FontWeight.Medium, Foreground = B(shown ? WorkshopTheme.Text : WorkshopTheme.Muted), VerticalAlignment = VerticalAlignment.Center });
            label.Children.Add(new TextBlock { Text = _developer() ? $"0x{card.Number:X}" : (shown ? "card " : "") + Num(card.Number), FontSize = 12, Foreground = B(WorkshopTheme.Helper), VerticalAlignment = VerticalAlignment.Center });
            if (_problems.Any(p => p.Card == card.Number))
            {
                label.Children.Add(ShellUi.LevelMark(MessageLevel.Mistake, 13));
            }
            var tab = new Button
            {
                Content = label,
                Background = shown ? B(WorkshopTheme.Raised) : Brushes.Transparent,
                BorderBrush = shown ? B(WorkshopTheme.Line2) : Brushes.Transparent,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(7),
                Padding = new Thickness(12, 6),
            };
            var number = card.Number;
            tab.Tag = number;
            tab.Click += (_, _) => Show(number);
            row.Children.Add(Tips.Set(tab, $"Shows card {Num(number)} as its storyboard: {ModCards.HowReached(_project.Manifest(), _project.ModCardList, number)}."));
        }
        // outside the row that scrolls: with many cards it was past the right edge, out of sight
        var add = NewCardButton();
        add.Margin = new Thickness(8, 0, 12, 0);
        add.VerticalAlignment = VerticalAlignment.Center;
        var tabs = new ScrollViewer { HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Auto, VerticalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled, Content = row };
        MakeRoomForTheBar(tabs, row, _map ? row.Children[0] : row.Children.OfType<Button>().FirstOrDefault(b => b.Tag is int n && n == _card));

        var tools = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, VerticalAlignment = VerticalAlignment.Center };
        if (Current is not null && !_map)
        {
            var settings = WorkshopTheme.Outline(new TextBlock { Text = "⚙ Card settings", FontSize = 14 });
            settings.Padding = new Thickness(12, 5);
            settings.Background = _settings ? B(WorkshopTheme.AccentSoft) : Brushes.Transparent;
            settings.Click += (_, _) => ShowSettings(!_settings);
            Tips.Set(settings, "The card as a whole, in plain words: its name in the list, its picture, where the player finds it, what a saved game does with it. Most mods never need to change these.");
            var tryCard = WorkshopTheme.Outline(WorkshopTheme.IconText("play", "Try this card", 14));
            tryCard.Padding = new Thickness(12, 5);
            tryCard.Click += (_, _) => TryThisCard();
            Tips.Set(tryCard, "Starts the game on this card, at its first page, with the mod's state, the place and what the party carries as you choose in the drawer.");
            tools.Children.Add(settings);
            tools.Children.Add(tryCard);
        }
        var tabsAndNew = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), HorizontalAlignment = HorizontalAlignment.Left, Children = { tabs, add } };
        Grid.SetColumn(add, 1);
        var bar = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), Margin = new Thickness(16, 9) };
        bar.Children.Add(tabsAndNew);
        Grid.SetColumn(tools, 1);
        bar.Children.Add(tools);
        return new Border { Background = B(WorkshopTheme.Surface), BorderBrush = B(WorkshopTheme.Line), BorderThickness = new Thickness(0, 0, 0, 1), Child = bar };
    }

    // the height of the room kept under the tabs for their scroll bar
    private const double TabsBarRoom = 16;

    // how far the tabs are scrolled, and the tab they showed: kept as they are drawn again
    private double _tabsAt;
    private object? _tabsShown;

    // With more cards than fit, the tabs scroll, and the theme draws their scroll bar over the content's foot, where it took the clicks meant
    //   for the tabs: the row then keeps free room under the tabs for it. The tabs stay where they were scrolled to, and a card newly shown has
    //   its tab in view.
    private void MakeRoomForTheBar(ScrollViewer tabs, StackPanel row, Control? shown)
    {
        var ready = false;
        tabs.ScrollChanged += (_, _) =>
        {
            var scrolls = row.DesiredSize.Width > tabs.Viewport.Width + 0.5;
            row.Margin = new Thickness(0, 0, 0, scrolls ? TabsBarRoom : 0);
            if (ready)
            {
                _tabsAt = tabs.Offset.X;
            }
            else if (tabs.Viewport.Width > 0)
            {
                ready = true;
                tabs.Offset = new Vector(_tabsAt, 0);
                var key = shown?.Tag ?? "map";
                if (scrolls && shown is not null && !key.Equals(_tabsShown))
                {
                    Avalonia.Threading.Dispatcher.UIThread.Post(shown.BringIntoView);
                }
                _tabsShown = key;
            }
        };
    }

    // "Story map": the tab that brings the map of the whole mod back
    private Control MapTab()
    {
        var label = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 7 };
        label.Children.Add(new TextBlock { Text = "▦", FontSize = 14, Foreground = B(_map ? WorkshopTheme.Accent : WorkshopTheme.Muted), VerticalAlignment = VerticalAlignment.Center });
        label.Children.Add(new TextBlock { Text = "Story map", FontSize = 13.5, FontWeight = _map ? FontWeight.SemiBold : FontWeight.Medium, Foreground = B(_map ? WorkshopTheme.Text : WorkshopTheme.Muted), VerticalAlignment = VerticalAlignment.Center });
        var tab = new Button
        {
            Content = label,
            Background = _map ? B(WorkshopTheme.Raised) : Brushes.Transparent,
            BorderBrush = _map ? B(WorkshopTheme.Line2) : Brushes.Transparent,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(7),
            Padding = new Thickness(12, 6),
        };
        tab.Click += (_, _) => ShowMap();
        return Tips.Set(tab, "All the mod's cards on one board: the ways into them, each card with its picture, and an arrow for every way from one card to another. Open a card from here to build its pages.");
    }

    // "+ New card ▾": a new, empty card, or the shape of one of the game's cards
    private Button NewCardButton()
    {
        var button = AddMenuButton("New card", $"Adds a card to the mod, number {Num(_project.FreeCardNumber())} (the mod's own next free number; other mods may use the same): a new, empty one, or one that copies the shape of a card of the game.",
            [("", "new", "A new, empty card"), ("", "copy", "Copy the shape of one of the game's cards…")], kind =>
            {
                if (kind == "new")
                {
                    NewCard();
                }
                else
                {
                    CopyFromGame?.Invoke();
                }
            });
        button.Padding = new Thickness(10, 4);
        button.Margin = new Thickness(4, 0, 0, 0);
        return button;
    }

    // "Try this card": the card's first page opens in the drawer with the Try's choices
    private void TryThisCard()
    {
        if (Current is not { Pages.Count: > 0 } card)
        {
            return;
        }
        _page = card.Pages[0].Id;
        _settings = false;
        _trying = true;
        Refresh();
    }

    // ---- the guide, the notice ----

    // the first-time guide: one story event, pages as boxes, a line shows where a choice leads
    private Control? Guide()
    {
        if (_store is null || (_map ? _store.StoryMapGuideDismissed : _store.CardGuideDismissed) || Current is null)
        {
            return null;
        }
        var words = new TextBlock { TextWrapping = TextWrapping.Wrap, FontSize = 13.5, VerticalAlignment = VerticalAlignment.Center };
        if (_map)
        {
            words.Inlines!.AddRange(MapGuideWords());
        }
        else
        {
            words.Inlines!.Add(new Avalonia.Controls.Documents.Run("A card is one story event.") { FontWeight = FontWeight.SemiBold });
            words.Inlines.Add(new Avalonia.Controls.Documents.Run(" Each box is a "));
            words.Inlines.Add(new Avalonia.Controls.Documents.Run("page") { FontWeight = FontWeight.SemiBold });
            words.Inlines.Add(new Avalonia.Controls.Documents.Run(": one screen the player sees. A line shows where a choice leads — drag from a choice's "));
            words.Inlines.Add(new Avalonia.Controls.Documents.Run("●") { FontWeight = FontWeight.SemiBold });
            words.Inlines.Add(new Avalonia.Controls.Documents.Run(" to another box to change it."));
        }
        var icon = new Border
        {
            Width = 20,
            Height = 20,
            CornerRadius = new CornerRadius(10),
            Background = B(WorkshopTheme.Info),
            VerticalAlignment = VerticalAlignment.Center,
            Child = new TextBlock { Text = "i", FontSize = 12, FontWeight = FontWeight.Bold, Foreground = B(Color.Parse("#0d1622")), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center },
        };
        var how = Small("Show me how", "Opens the Workshop guide's chapter on what you are looking at (the Story map, or a card's storyboard) in your web browser.", () =>
            _ = TopLevel.GetTopLevel(this)?.Launcher.LaunchUriAsync(new Uri(GuideChapter)));
        how.BorderBrush = B(WorkshopTheme.Line2);
        how.BorderThickness = new Thickness(1);
        var got = Small("Got it", "Hides this guide for good. The Workshop remembers it.", DismissGuide);
        got.Background = B(WorkshopTheme.Raised);
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, VerticalAlignment = VerticalAlignment.Center, Children = { how, got } };
        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto"), Margin = new Thickness(16, 9) };
        icon.Margin = new Thickness(0, 0, 12, 0);
        grid.Children.Add(icon);
        Grid.SetColumn(words, 1);
        grid.Children.Add(words);
        Grid.SetColumn(buttons, 2);
        buttons.Margin = new Thickness(14, 0, 0, 0);
        grid.Children.Add(buttons);
        var tint = WorkshopTheme.Info;
        return new Border { Background = B(Color.FromArgb(0x17, tint.R, tint.G, tint.B)), BorderBrush = B(Color.FromArgb(0x40, tint.R, tint.G, tint.B)), BorderThickness = new Thickness(0, 0, 0, 1), Child = grid };
    }

    // what the last edit refused, and the card's own problems (those of a page are marked on its box and said in its drawer)
    private Control? Notice()
    {
        var lines = new StackPanel { Spacing = 2, Margin = new Thickness(16, 6) };
        if (_refused is { } refused)
        {
            lines.Children.Add(ProblemLine(refused, MessageLevel.Mistake));
        }
        if (Current is { } card && !_map)
        {
            foreach (var problem in _problems.Where(p => p.Card == card.Number && p.Page is null))
            {
                lines.Children.Add(ProblemLine(problem.Text, MessageLevel.Mistake));
            }
        }
        if (Current is { } reached && !_map && CardWords.FoundSentence(_project.Manifest(), _project.ModCardList, reached.Number).StartsWith("Nothing leads", StringComparison.Ordinal))
        {
            lines.Children.Add(ProblemLine(NothingLeadsHere, MessageLevel.Warning));
        }
        return lines.Children.Count == 0 ? null : new Border { Background = B(Color.FromArgb(0x14, WorkshopTheme.Bad.R, WorkshopTheme.Bad.G, WorkshopTheme.Bad.B)), Child = lines };
    }

    /// <summary>The warning of a card nothing leads to (the game would never show it); "Where the player finds it" in the settings says the same with the way out.</summary>
    internal const string NothingLeadsHere = "Nothing leads to this card yet: the game never shows it. Give it a line on a menu, meet it on the road, or lead to it from another card.";

    // ---- small pieces ----

    private static TextBlock Label(string text) => new() { Text = text, FontSize = 12.5, FontWeight = FontWeight.SemiBold, Foreground = B(WorkshopTheme.Muted) };

    private static Control ProblemLine(string text, MessageLevel level) => new DockPanel
    {
        Children =
        {
            new Border { Child = ShellUi.LevelMark(level, 14), Margin = new Thickness(0, 1, 6, 0), [DockPanel.DockProperty] = Dock.Left, VerticalAlignment = VerticalAlignment.Top },
            Words(text, 13, ShellMessage.ColourOf(level)),
        },
    };

    private static string Num(int n) => n.ToString(CultureInfo.InvariantCulture);

    private static string Capital(string words) => words.Length == 0 ? words : char.ToUpperInvariant(words[0]) + words[1..];

    private static Control Top(Control control)
    {
        DockPanel.SetDock(control, Dock.Top);
        return control;
    }

    private static Control Right(Control control)
    {
        DockPanel.SetDock(control, Dock.Right);
        return control;
    }

    // a choice made in a list: the change after the list has closed (it is drawn again by the change)
    internal static void Dispatch(Action action) => Avalonia.Threading.Dispatcher.UIThread.Post(action);

    // a small text button with its tip, greyed with the same tip when it cannot be used
    internal static Button Small(string words, string tip, Action click, bool enabled = true)
    {
        var button = WorkshopTheme.NoGroundWhenOff(WorkshopTheme.Ghost(new TextBlock { Text = words, FontSize = 13 }));
        button.Padding = new Thickness(8, 3);
        button.IsEnabled = enabled;
        button.Click += (_, _) => click();
        return Tips.Set(button, tip);
    }

    // a part of the drawer: its heading (and a help mark), then its content
    private static Control Section(string title, Control content, string? help = null)
    {
        var head = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 4, Children = { Label(title) } };
        if (help is not null)
        {
            head.Children.Add(ShellUi.HelpMark(help));
        }
        return new StackPanel { Spacing = 5, Children = { head, content } };
    }

    // a control with room after it in a row of buttons
    private static Control Spaced(Control control)
    {
        control.Margin = new Thickness(0, 0, 6, 4);
        return control;
    }
}
