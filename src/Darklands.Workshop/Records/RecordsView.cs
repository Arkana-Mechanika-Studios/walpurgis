using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Darklands.Content;
using Darklands.Content.Records;
using Darklands.Workshop.Shell;
using static Darklands.Workshop.CardsPage.CardsUi;

namespace Darklands.Workshop.RecordsPage;

/// <summary>The mod's own new things a list of the Records page can show (the shell's "New in this mod" parts).</summary>
internal enum NewThing
{
    /// <summary>The mod's new items.</summary>
    Items,

    /// <summary>The mod's new saints.</summary>
    Saints,

    /// <summary>The mod's new enemy types.</summary>
    EnemyTypes,

    /// <summary>The mod's new places on the travel map.</summary>
    Places,

    /// <summary>The mod's new potions.</summary>
    Potions,
}

/// <summary>
/// The Workshop's Records pages (release 1.3, beta), hosted in the shell (WSUI-2): every kind of the game's records (items, cities,
/// places, formulae, saints, enemy types and templates) as the data layer serves them, read from the player's own game folder, never
/// shipped; with a mod open, the fields a mod may change are edited here, each with its plain label, its help on hover and, once
/// changed, "was X · undo" (WSUI-4, WSUI-6). The page is a list (a search, All or Changed, "Change many…") and the chosen record's
/// page in tabs; or, for the mod's own new items, saints, enemy types and potions, a list of them and the chosen one's form
/// (RecordsView.NewItems.cs and its siblings). What the page says goes to the shell (<see cref="Said"/>): the status bar, the
/// problems panel, the Overview. The mod's state and quests and its About form are pages of their own (RecordsView.Quests.cs,
/// RecordsView.About.cs).
/// </summary>
// Not in the original: the Workshop's Records page.
internal sealed partial class RecordsView : UserControl
{
    private readonly GameData _data;
    private readonly string _gameFolder;
    private readonly ListBox _records = new() { Background = Brushes.Transparent };
    private readonly TextBox _search = new() { Watermark = "Search by name or number", Margin = new Thickness(0, 0, 0, 8) };
    private readonly StackPanel _listTools = new() { Spacing = 8, Margin = new Thickness(0, 0, 0, 8) };
    private readonly TextBlock _listNote = new() { FontSize = 13, Foreground = B(WorkshopTheme.Helper), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(4, 10, 4, 0) };
    private readonly Border _listColumn;

    // a page this wide or wider has room for its widest form beside the list's
    private const double NarrowPage = 900;
    private readonly ContentControl _detail = new();
    private readonly ScrollViewer _page;
    private RecordKind _kind
    {
        get;
        set
        {
            // (a number typed belongs to a record of the kind shown until now)
            OpenBoxes.HandIn(this);
            field = value;
        }
    } = RecordCatalogue.Kinds[0];
    private IReadOnlyList<RecordRow> _rows = [];
    private string _listedFor = "";
    private bool _onlyChanged;
    private IReadOnlyList<ShellMessage> _said = [];

    // the tab last chosen on a record's page, kept while other records of the kind are shown
    private string _tab = FieldLabels.MainTab;

    public RecordsView(string gameFolder)
    {
        _gameFolder = gameFolder;
        Tips.Set(_search, Tips.Search);
        _data = GameData.For(new GameFiles(gameFolder));
        FontFamily = WorkshopTheme.UiFont;
        FontSize = 13;
        Background = B(WorkshopTheme.Bg);
        Foreground = B(WorkshopTheme.Text);
        _listColumn = Column(new DockPanel { Children = { Top(_search), Top(_listTools), Bottom(_listNote), _records } }, WorkshopTheme.Side);
        // the page's spacing is the content's margin, not the scroll viewer's padding: the scroll viewer measures its content at
        //   its whole width and only arranges it inside the padding, so a page measured with the padding ran 36 pixels past the
        //   right edge (a wrapped paragraph and the panels' right borders cut off)
        _detail.Margin = new Thickness(24, 18);
        _page = new ScrollViewer { Content = _detail };
        Content = Build();
        _clicks = new ClickWatch(this, ShowAgain);
        ShowKind(_kind);
    }

    /// <summary>The mod being made, or null (the pages only read).</summary>
    internal RecordsProject? Project { get; private set; }

    /// <summary>What the page said last, as plain lines (the tests): the status bar's line, the problems and the listing, in order.</summary>
    internal IReadOnlyList<string> Status => [.. _said.Select(m => m.Text)];

    /// <summary>Raised with each thing the page says (the shell shows it: status bar, problems panel, Overview).</summary>
    internal event Action<ShellReport>? Said;

    /// <summary>Raised when the mod changes: a field, a new thing, its saved state (the shell's counts, marks and header follow).</summary>
    internal event Action? ModChanged;

    /// <summary>
    /// Raised once a page of the mod's new things shows another thing, none, or the form that adds one: what the toolbar's Try would
    /// try is another then (after an add, <see cref="ModChanged"/> comes before the new thing is shown).
    /// </summary>
    internal event Action? NewThingShown;

    /// <summary>
    /// The page asks the shell to show another part (by its key, "new:item"): a link of the page leads there (the empty "Changed" list's
    /// link to the mod's new records).
    /// </summary>
    internal event Action<string>? Navigate;

    /// <summary>The kind shown (the tests).</summary>
    internal RecordKind Kind => _kind;

    /// <summary>The mod's new things the list shows, or null when it lists the game's records of <see cref="Kind"/>.</summary>
    internal NewThing? ShownThing { get; private set; }

    /// <summary>The records listed after the search and the filter (the tests).</summary>
    internal IReadOnlyList<RecordRow> Listed { get; private set; } = [];

    /// <summary>The ids of the mod's new things listed, when the list shows them (the tests).</summary>
    internal IReadOnlyList<string> ListedNew { get; private set; } = [];

    /// <summary>The problems the shell's last check found, drawn as marks beside the records and fields they concern (WSUI-1).</summary>
    internal IReadOnlyList<ShellMessage> Problems
    {
        get => _problems;
        set
        {
            _problems = value;
            Refresh();
        }
    }

    private IReadOnlyList<ShellMessage> _problems = [];

    /// <summary>The game's file names shown under every label (WSUI-4's setting; otherwise on hover and under "All fields").</summary>
    internal bool ShowFileNames
    {
        get => _showFileNames;
        set
        {
            _showFileNames = value;
            ShowSelected();
        }
    }

    private bool _showFileNames;

    /// <summary>The shell part the page shows ("kind:item", "new:item"): the problems' places name it.</summary>
    internal string PartKey => ShownThing is { } thing ? "new:" + ShellPart.NewThings.First(n => n.Thing == thing).Word : ShellPart.KindKey(_kind.Word);

    /// <summary>Shows a kind of the game's records, its first record chosen (the tests and the shell's sidebar).</summary>
    internal void ShowKind(RecordKind kind)
    {
        _kind = kind;
        ShownThing = null;
        _rows = kind.Rows(_data);
        _search.Text = "";
        _listColumn.IsVisible = true;
        List();
    }

    /// <summary>Shows the mod's new things of one sort: their list, the first chosen (the shell's "New in this mod").</summary>
    internal void ShowNew(NewThing thing)
    {
        ShownThing = thing;
        _kind = RecordCatalogue.Kind(ShellPart.NewThings.First(n => n.Thing == thing).Word)!;
        _search.Text = "";
        _listColumn.IsVisible = true;
        List();
    }

    /// <summary>The record shown on the right, or null (the tests).</summary>
    internal RecordRow? Shown => ShownThing is null && _records.SelectedIndex >= 0 && _records.SelectedIndex < Listed.Count ? Listed[_records.SelectedIndex] : null;

    /// <summary>The id of the mod's new thing shown, or null (the tests).</summary>
    internal string? ShownNew => ShownThing is not null && _records.SelectedIndex >= 0 && _records.SelectedIndex < ListedNew.Count ? ListedNew[_records.SelectedIndex] : null;

    /// <summary>Shows one record of the kind shown (the tests, the records list and the problems panel).</summary>
    internal void ShowRecord(int index)
    {
        var at = Listed.ToList().FindIndex(r => r.Index == index);
        if (at >= 0)
        {
            _records.SelectedIndex = at;
        }
    }

    /// <summary>Shows one of the mod's new things by its id (the problems panel).</summary>
    internal void ShowNewThing(string id)
    {
        var at = ListedNew.ToList().IndexOf(id);
        if (at >= 0)
        {
            _records.SelectedIndex = at;
        }
    }

    /// <summary>Shows the tab <paramref name="key"/> of the record's page, when it has one (the tests and the problems panel).</summary>
    internal void ShowTab(string key)
    {
        _tab = key;
        ShowSelected();
    }

    /// <summary>The tabs of the record's page shown (the tests), empty for a page without tabs.</summary>
    internal IReadOnlyList<string> Tabs => _shownTabs?.Headings ?? [];

    /// <summary>The keys of the tabs of the record's page shown (the tests), in order.</summary>
    internal IReadOnlyList<string> TabKeys => _shownTabs?.Keys ?? [];

    private PageTabs? _shownTabs;

    /// <summary>The list and the page drawn again (after an undo, a check, a setting): the choice and the search are kept.</summary>
    internal void Refresh()
    {
        if (!_listColumn.IsVisible)
        {
            return;
        }
        var (record, added) = (Shown?.Index, ShownNew);
        List();
        if (record is { } index)
        {
            ShowRecord(index);
        }
        else if (added is not null)
        {
            ShowNewThing(added);
        }
    }

    private Control Build()
    {
        // the box raises TextChanged later, through the dispatcher: a list made since for the same words is kept (and its choice)
        _search.TextChanged += (_, _) =>
        {
            if ((_search.Text ?? "").Trim() != _listedFor)
            {
                List();
            }
        };
        // a selection the list's own rebuilding changes is not the user's: the rebuild shows the record it chooses itself
        _records.SelectionChanged += (_, _) =>
        {
            if (_relisting == 0)
            {
                ShowSelected();
            }
        };
        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("300,*") };
        Grid.SetColumn(_page, 1);
        grid.Children.Add(_listColumn);
        grid.Children.Add(_page);
        // a page without the list keeps its place beside the list's room, but takes that room too where the window is narrow
        void Share() => grid.ColumnDefinitions[0].Width = new GridLength(_listColumn.IsVisible || grid.Bounds.Width >= NarrowPage ? 300 : 0);
        grid.SizeChanged += (_, _) => Share();
        _listColumn.PropertyChanged += (_, change) =>
        {
            if (change.Property == IsVisibleProperty)
            {
                Share();
            }
        };
        return grid;
    }

    // the list's tools: for the game's records All / Changed and Change many… (a mod open); for the mod's new things "New …"
    private void ListTools()
    {
        _listTools.Children.Clear();
        if (ShownThing is { } thing)
        {
            var add = Tips.Set(WorkshopTheme.Outline(WorkshopTheme.IconText("plus", NewWords(thing).Add, 14)), Tips.New(NewWords(thing).Add));
            add.HorizontalAlignment = HorizontalAlignment.Stretch;
            add.Click += (_, _) => ShowAdder();
            _listTools.Children.Add(add);
            _searchWatermark(NewWords(thing).Search);
            return;
        }
        _searchWatermark($"Search {_kind.Title.ToLowerInvariant()} (a name or a number)");
        if (Project is not { } project || !_kind.CanPatch)
        {
            return;
        }
        var changed = _rows.Count(r => project.Changes(_kind, r.Index));
        var filter = Segmented([("all", $"All {_rows.Count}"), ("changed", $"Changed {changed}")], _onlyChanged ? "changed" : "all", key =>
        {
            _onlyChanged = key == "changed";
            List();
        }, out _);
        var many = WorkshopTheme.Ghost(new TextBlock { Text = "Change many…", FontSize = 13 }, Tips.ChangeMany(true));
        many.Padding = new Thickness(8, 4);
        many.Click += async (_, _) => await AskChangeMany();
        var row = new DockPanel { Children = { Right(many), filter } };
        _listTools.Children.Add(row);
    }

    private void _searchWatermark(string words) => _search.Watermark = words;

    // while above 0, the list is being rebuilt: its selection changes are not the user's
    private int _relisting;

    // runs a change of the list's items without showing each selection it passes through
    private void Relist(Action change)
    {
        _relisting++;
        try
        {
            change();
        }
        finally
        {
            _relisting--;
        }
    }

    // the records of the kind shown whose id, number or title holds the search (or the mod's new things of the sort shown)
    private void List()
    {
        var words = (_search.Text ?? "").Trim();
        _listedFor = words;
        ListTools();
        _marks.Clear();
        Relist(_records.Items.Clear);
        if (ShownThing is { } thing)
        {
            ListNew(thing, words);
            return;
        }
        Listed = words.Length == 0 ? _rows : [.. _rows.Where(r => r.Title.Contains(words, StringComparison.OrdinalIgnoreCase)
            || r.Id.Equals(words, StringComparison.OrdinalIgnoreCase) || r.Index.ToString(System.Globalization.CultureInfo.InvariantCulture) == words)];
        if (Project is { } project && _onlyChanged)
        {
            Listed = [.. Listed.Where(r => project.Changes(_kind, r.Index))];
        }
        ListedNew = [];
        foreach (var row in Listed)
        {
            _records.Items.Add(Tips.Set(new ListBoxItem
            {
                Content = new DockPanel
                {
                    Children =
                    {
                        Right(Mark(row.Index)),
                        Left(new TextBlock { Text = row.Index.ToString(System.Globalization.CultureInfo.InvariantCulture), Width = 40, FontFamily = Mono, FontSize = 12, Foreground = B(WorkshopTheme.Helper), VerticalAlignment = VerticalAlignment.Center }),
                        Words(row.Title.Length > 0 ? row.Title : "(no name)", 13.5, row.Title.Length > 0 ? null : WorkshopTheme.Helper, wrap: false),
                    },
                },
                Padding = new Thickness(8, 6),
            }, Tips.Row(row.Title.Length > 0 ? row.Title : $"no. {row.Index}", Project?.ChangedFields(_kind, row.Index) ?? 0)));
        }
        _listNote.Text = _onlyChanged && Project is not null ? $"Only the records this mod changes. All shows the {_rows.Count}." : "";
        Relist(() => _records.SelectedIndex = Listed.Count > 0 ? 0 : -1);
        ShowSelected();
    }

    // ---- a record of the game ----

    // the page at the right of the list. A page drawn anew closes the boxes of the one before (OpenBoxes), and is what a click waited for
    private Control? Detail
    {
        set
        {
            _clicks?.Drawn();
            OpenBoxes.Redraw(_detail, () => _detail.Content = value);
        }
    }

    // the page shown drawn again, because words typed in it were kept: after the click that took the keyboard out of their box
    private void ShowAgain()
    {
        if (_clicks.Waits())
        {
            return;
        }
        if (StateShown)
        {
            _redraw?.Invoke();
        }
        else
        {
            ShowSelected();
        }
    }

    // the record chosen: its heading, then its fields in tabs (WSUI-4: plain labels, the file names on demand)
    private void ShowSelected()
    {
        OpenBoxes.HandIn(this);
        StateShown = false;
        AboutShown = false;
        _adding = false;
        _shownTabs = null;
        if (ShownThing is { } thing)
        {
            ShowSelectedNew(thing);
            NewThingShown?.Invoke();
            return;
        }
        if (_records.SelectedIndex < 0 || _records.SelectedIndex >= Listed.Count)
        {
            Detail = new StackPanel { Children = { About(), _onlyChanged && (_search.Text ?? "").Trim().Length == 0 ? NoChangesPanel() : None(_onlyChanged ? "The mod changes none of these records that match the search: All lists them all." : "No record matches the search.") } };
            return;
        }
        var row = Listed[_records.SelectedIndex];
        _lastShown[_kind.Word] = row.Index;
        var tabs = new PageTabs(key => _tab = key);
        if (EnemiesShown)
        {
            tabs.Add(FieldLabels.MainTab, "Fighting numbers", FieldsTab(row.Index, FieldLabels.MainTab));
            tabs.Add(FieldLabels.WeaponsTab, "Weapons and armour", FieldsTab(row.Index, FieldLabels.WeaponsTab));
            tabs.Add("sheet", "The sheet in battle", EnemyPanel(row.Index));
            // the type's battle figures, which a mod may draw anew (release 1.3, battle seam Q2 and Q3)
            tabs.Add("figures", "Battle figures", FiguresPanel(row.Index));
            // the battles of the mod's cards (release 1.3 V5), which fight with what the form changes
            if (Project is not null && CardBattlesPanel(row.Index) is { } battles)
            {
                tabs.Add("cards", $"In the mod's cards ({Project.CardBattles().Count + Project.CardDungeons().Count})", battles);
            }
        }
        else
        {
            var main = FieldsTab(row.Index, FieldLabels.MainTab);
            // a place: the piece of the map around it, where a click puts it (release 1.3 step R6), above its fields
            if (PlacesShown)
            {
                main = new StackPanel { Children = { PlacePickerPanel(row.Index), main } };
            }
            tabs.Add(FieldLabels.MainTab, MainTabWords(), main);
            // a formula: its page as the alchemy screen draws it; a saint: its feast day and the prayer's chance (release 1.3 step R4)
            if (FormulaeShown)
            {
                tabs.Add("screen", "On the alchemy screen", FormulaPanel(row.Index));
            }
            if (SaintsShown)
            {
                tabs.Add("prayer", "Feast day and chance", SaintPanel(row.Index));
            }
        }
        tabs.Add("all", "All fields", AllFields(row));
        tabs.Show(_tab);
        _shownTabs = tabs;
        Detail = new StackPanel { Children = { RecordHeading(row), tabs } };
    }

    // the main tab's name: what the record is ("The item", "The city" …)
    private string MainTabWords() => _kind.Word switch
    {
        "item" => "The item",
        "city" => "The city",
        "place" => "The place",
        "formula" => "The formula",
        "saint" => "The saint",
        "enemy-template" => "The template",
        _ => _kind.Title,
    };

    // the record's name, its id (quiet), the mod's change count, the kind in a line (and when a change counts), and its Try
    private Control RecordHeading(RecordRow row)
    {
        var title = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 12, Children = { new TextBlock { Text = row.Title.Length > 0 ? row.Title : "(no name)", FontSize = 24, FontWeight = FontWeight.SemiBold } } };
        var id = new TextBlock { Text = row.Id, FontFamily = Mono, FontSize = 12.5, Foreground = B(WorkshopTheme.Helper), VerticalAlignment = VerticalAlignment.Center };
        ToolTip.SetTip(id, "The record's id in a mod's files");
        title.Children.Add(id);
        if (Project is { } project && project.ChangedFields(_kind, row.Index) is var fields and > 0)
        {
            title.Children.Add(ShellUi.Pill($"changed: {fields} field{(fields == 1 ? "" : "s")}", WorkshopTheme.Accent));
        }
        var heading = new DockPanel { Margin = new Thickness(0, 0, 0, 4) };
        if (Project is not null && _kind.CanPatch && TryWords() is { } tryWords)
        {
            var tryButton = WorkshopTheme.Outline(WorkshopTheme.IconText("play", tryWords, 13));
            tryButton.Flyout = new Flyout { Content = TryContent() ?? new Border(), Placement = PlacementMode.BottomEdgeAlignedRight };
            ToolTip.SetTip(tryButton, "Starts the game with the mod (saved first) where you choose; also under Try in the game on the toolbar");
            heading.Children.Add(Right(tryButton));
        }
        heading.Children.Add(title);
        return new StackPanel { Children = { heading, About() } };
    }

    // the obvious Try of the kind shown, in a few words for the page's button
    private string? TryWords() => _kind.Word switch
    {
        "enemy" => "Fight a band",
        "item" or "city" => "Visit a shop",
        "place" => "Start a game there",
        "formula" => "Brew it",
        "saint" => "Pray to it",
        _ => null,
    };

    /// <summary>
    /// The page's Try (the toolbar's "Try in the game ▾" and the record's own button): the form that starts the game with the mod
    /// where the page leads (a shop, a battle, a prayer …), or for the mod's new items the saved games of Try. Null: the page has none.
    /// </summary>
    internal Control? TryContent()
    {
        if (Project is null)
        {
            return null;
        }
        if (ShownThing == NewThing.Items)
        {
            // the item shown: the page's own "Carry it to …", then the saved games' Try (trip 12)
            return ShownNew is { } shownItem && Project.AddedItems.FirstOrDefault(i => i.Id == shownItem) is { } carried
                ? new StackPanel { Spacing = 12, Children = { Panel($"Carry {carried.Name}", NewItemTry(carried)), SavedGamesTry() } }
                : SavedGamesTry();
        }
        if (ShownThing == NewThing.Saints && ShownNew is { } saint)
        {
            return NewSaintTryPanel(saint);
        }
        if (ShownThing == NewThing.Places && Project.AddedPlaces.FirstOrDefault(p => p.Id == ShownNew) is { } place)
        {
            return Panel("Try in the game", NewPlaceTry(place));
        }
        // the Try row at the foot of the new type's or new potion's own page
        if (ShownThing == NewThing.EnemyTypes && Project.AddedEnemies.FirstOrDefault(e => e.Id == ShownNew) is { } enemy)
        {
            return Panel("Try in the game", NewEnemyTry(enemy));
        }
        if (ShownThing == NewThing.Potions && Project.AddedPotions.FirstOrDefault(p => p.Id == ShownNew) is { } potion)
        {
            return Panel("Try in the game", NewPotionTry(potion));
        }
        if (Shown is not { } row || !_kind.CanPatch || ShownThing is not null)
        {
            return null;
        }
        return EnemiesShown ? EnemyTryPanel(row.Index) : FormulaeShown ? FormulaTryPanel(row.Index) : SaintsShown ? SaintTryPanel(row.Index)
            : PlacesShown ? PlaceTryPanel(row.Index) : TryPanel(row.Index);
    }

    /// <summary>Why the toolbar's Try is grey on a page of the mod's new things that has none to try yet, or null (the general reason).</summary>
    internal string? TryWhyNot => ShownThing switch
    {
        NewThing.EnemyTypes => "The mod has no new enemy type to try yet: add one on this page, and Try starts a fight against it.",
        NewThing.Potions => "The mod has no new potion to try yet: add one on this page, and Try opens the alchemy bench with it.",
        _ => null,
    };

    // one tab of a record's fields, under their plain headings (FieldLabels)
    private Control FieldsTab(int index, string tab)
    {
        var groups = FieldLabels.Groups(_kind, tab);
        var page = new StackPanel();
        // an enemy: the types it shares its sheets with change too; said once, at the top, in a line
        if (EnemiesShown && tab == FieldLabels.MainTab && SharingNotice(index) is { } notice)
        {
            page.Children.Add(notice);
        }
        foreach (var (group, fields) in groups)
        {
            var rows = new Grid { ColumnDefinitions = new ColumnDefinitions("240,Auto,*"), RowSpacing = 6 };
            var line = 0;
            foreach (var field in fields)
            {
                AddFieldRow(rows, line++, index, field);
            }
            page.Children.Add(Panel(group, rows));
        }
        return page;
    }

    // "Bandits share their sheets with 7 other types: …. They change too." (the enemy panel has the whole of it)
    private Control? SharingNotice(int type)
    {
        var sharing = EnemySheets.Sharing(_data.Original.FileBytes("DARKLAND.ENM"), type);
        if (sharing.Count == 0)
        {
            return null;
        }
        var names = _data.Original.Enemies.Types;
        var words = Words($"{names[type].Name} shares its sheets with {sharing.Count} other type{(sharing.Count == 1 ? "" : "s")}: "
            + string.Join(", ", sharing.Select(t => names[t].Name)) + ". They change too.", 13.5);
        var sheet = ShellUi.Link("Which sheet…", () => ShowTab("sheet"), "The variant the record changes, and the sheet as the battle's information screen draws it");
        var row = new DockPanel { Children = { Right(sheet), Left(WorkshopIcons.Make("info", 16, B(WorkshopTheme.Info))), words } };
        words.Margin = new Thickness(10, 0);
        words.VerticalAlignment = VerticalAlignment.Center;
        return new Border
        {
            Background = B(Color.FromArgb(0x18, WorkshopTheme.Info.R, WorkshopTheme.Info.G, WorkshopTheme.Info.B)),
            BorderBrush = B(Color.FromArgb(0x60, WorkshopTheme.Info.R, WorkshopTheme.Info.G, WorkshopTheme.Info.B)),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(12, 10),
            Margin = new Thickness(0, 0, 0, 14),
            Child = row,
        };
    }

    // one field's row: its plain label and "?" (the file name under it with the setting), its value or editor, and beside it the
    //   mod's change ("was 16 · undo") or a problem the check found there
    private void AddFieldRow(Grid rows, int line, int index, RecordField field)
    {
        rows.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
        var placed = FieldLabels.Of(_kind, field);
        var (help, details) = FieldLabels.Help(_kind, field);
        var label = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        label.Children.Add(new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Children = { new TextBlock { Text = placed.Label, FontSize = 14, VerticalAlignment = VerticalAlignment.Center }, ShellUi.HelpMark(help, details) },
        });
        if (_showFileNames)
        {
            label.Children.Add(Code(field.Name));
        }
        Control value = Project is not null && _kind.CanPatch && field.CanPatch
            ? field.Spot!.IsItem ? ItemEditor(index, field) : IngredientField(field) ? ItemEditor(index, field, Ingredients) : Editor(index, field)
            : new TextBlock { Text = Listed.First(r => r.Index == index).Values[_kind.Fields.ToList().IndexOf(field)], FontSize = 14, VerticalAlignment = VerticalAlignment.Center };
        // an item's quality and rarity: what the number means, under its box
        if (_kind.Word == "item" && FieldLabels.ItemHint(field.Name) is { Length: > 0 } hint)
        {
            var words = Words(hint, 12.5, WorkshopTheme.Helper);
            words.MaxWidth = 640;
            words.HorizontalAlignment = HorizontalAlignment.Left;
            words.Margin = new Thickness(3, 0, 0, 0);
            value = new StackPanel { Spacing = 2, Children = { value, words } };
        }
        Grid.SetRow(label, line);
        Grid.SetRow(value, line);
        Grid.SetColumn(value, 1);
        value.Margin = new Thickness(0, 0, 14, 0);
        rows.Children.Add(label);
        rows.Children.Add(value);
        if (Project is null || !field.CanPatch || !_kind.CanPatch)
        {
            // read only: when a change would count, if not at once, beside the value
            var when = FieldLabels.When(field.Effect);
            if (when.Length > 0 && field.Effect != FieldEffect.Text)
            {
                var note = Words(when, 12.5, WorkshopTheme.Helper);
                note.VerticalAlignment = VerticalAlignment.Center;
                Grid.SetRow(note, line);
                Grid.SetColumn(note, 2);
                rows.Children.Add(note);
            }
        }
    }

    // a field's problem from the last check, if it has one (the mark and the sentence beside the field)
    private ShellMessage? ProblemAt(int? record, string? newId, string field) =>
        _problems.FirstOrDefault(p => p.Place is { } at && at.Part == PartKey && at.Field == field && (record is null || at.Record == record) && (newId is null || at.NewId == newId));

    // the record's every field as today's full grid (WSUI-4: the file names here): label and file name, the value (the mod's in
    //   gold), the range, when a change counts
    private Control AllFields(RecordRow row)
    {
        var fields = new Grid { ColumnDefinitions = new ColumnDefinitions("260,200,170,*") };
        void Cell(Control c, int column, int line)
        {
            Grid.SetColumn(c, column);
            Grid.SetRow(c, line);
            c.Margin = new Thickness(0, 4, 12, 4);
            fields.Children.Add(c);
        }
        fields.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
        Cell(Words("Field · file name", 12.5, WorkshopTheme.Helper), 0, 0);
        Cell(Words("Value", 12.5, WorkshopTheme.Helper), 1, 0);
        Cell(Words("Range", 12.5, WorkshopTheme.Helper), 2, 0);
        Cell(Words("A change counts", 12.5, WorkshopTheme.Helper), 3, 0);
        for (var f = 0; f < _kind.Fields.Count; f++)
        {
            var field = _kind.Fields[f];
            fields.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
            var name = new StackPanel { Children = { Words(FieldLabels.Of(_kind, field).Label, 13.5), Code(field.Name) } };
            if (field.Note.Length > 0)
            {
                ToolTip.SetTip(name, field.Note);
            }
            var mod = Project is { } project && _kind.CanPatch && field.CanPatch ? project.Value(_kind, row.Index, field) : null;
            var value = new TextBlock
            {
                Text = mod is { } v ? field.Spot!.Show(v) : row.Values[f],
                FontFamily = Mono,
                FontSize = 13,
                Foreground = B(mod is null ? WorkshopTheme.Text : WorkshopTheme.Accent),
                TextWrapping = TextWrapping.Wrap,
            };
            Cell(name, 0, f + 1);
            Cell(value, 1, f + 1);
            Cell(Words(field.Range, 12.5, WorkshopTheme.Muted), 2, f + 1);
            Cell(Words(EffectWords(field.Effect), 12.5, EffectColour(field.Effect)), 3, f + 1);
        }
        return Panel("All fields", fields, $"{_kind.Fields.Count} fields, as the mod's files name them");
    }

    // ---- the mod being made ----

    // the changed mark of each listed record ("● 8 fields" when the mod sets any of its fields), or a problem's mark
    private readonly Dictionary<int, ContentControl> _marks = [];

    private ContentControl Mark(int index)
    {
        var mark = new ContentControl { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(6, 0, 0, 0) };
        _marks[index] = mark;
        Remark(index);
        return mark;
    }

    private void Remark(int index)
    {
        if (!_marks.TryGetValue(index, out var mark))
        {
            return;
        }
        var problem = _problems.Where(p => p.Place is { } at && at.Part == PartKey && at.Record == index).OrderByDescending(p => p.Level).FirstOrDefault();
        var fields = Project is { } p && _kind.CanPatch ? p.ChangedFields(_kind, index) : 0;
        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6 };
        if (fields > 0)
        {
            row.Children.Add(new TextBlock { Text = $"● {fields} field{(fields == 1 ? "" : "s")}", FontSize = 12.5, Foreground = B(WorkshopTheme.Accent), VerticalAlignment = VerticalAlignment.Center });
        }
        if (problem is not null)
        {
            var level = ShellUi.LevelMark(problem.Level, 15);
            ToolTip.SetTip(level, problem.Text);
            row.Children.Add(level);
        }
        mark.Content = row;
    }

    /// <summary>Opens a mod folder (one with a mod.json) to edit its records (the tests and the shell's Open a mod…).</summary>
    internal void OpenMod(string folder) => Use(RecordsProject.Open(folder, _data));

    /// <summary>
    /// Makes a new mod in a new or empty folder, its id the folder's name, its name <paramref name="name"/> (the id when not given)
    /// (the tests, and New mod… once its form is filled in). A folder that holds a mod, mods or other files is refused
    /// (<see cref="RecordsProject.NewFolderProblem"/>).
    /// </summary>
    internal void NewMod(string folder, string? name = null)
    {
        var project = RecordsProject.Create(folder, name ?? Path.GetFileName(Path.TrimEndingDirectorySeparator(folder)), _data);
        Use(project);
        // the mod's own words are placeholders yet: said where they are changed (the Overview's About; the shell's "…" menu)
        Say([($"Made the mod {project.Id} in {project.Folder}. About, on the Overview, sets its description, authors and licence; the records you change are saved into it.", WorkshopTheme.Ok)]);
    }

    // a mod opened or made: the page as it was (rough spot 10 of the 1.3 dry run: the kind, the search and the record stay, so a
    //   modder stays on the enemy or item they were changing); a kind no mod can change gives way to the items
    private void Use(RecordsProject project)
    {
        Project = project;
        project.Changing += () => OpenBoxes.HandIn(this);
        _problems = [];
        ModHasChanged();
        Say(project.OpenFindings.Count == 0 ? [($"Opened {project.Folder}: {Counted.Of(project.Patches.Count, "field")} changed{NewItemWords(project)}.", WorkshopTheme.Muted)]
            : [($"Opened {project.Folder}. Some of its record files could not be read; saving writes what the page shows:", WorkshopTheme.Warn),
                .. project.OpenFindings.Select(f => (f.ToString(), WorkshopTheme.Bad))]);
        if (!_kind.CanPatch)
        {
            ShowKind(RecordCatalogue.Kind("item")!);
            return;
        }
        var shown = Shown?.Index;
        List();
        if (shown is { } index)
        {
            ShowRecord(index);
        }
    }

    /// <summary>
    /// The folder New mod… proposes: the game's mods folder, next to the game's program (the first place the game looks for mods,
    /// docs/MODS.md), which the launcher's Mods tab lists.
    /// </summary>
    internal static string DefaultModsFolder => Path.Combine(WorkshopApp.GameProgramFolder, "mods");

    // the shell is told the mod changed (its header, sidebar counts and marks follow)
    private void ModHasChanged() => ModChanged?.Invoke();

    // tells the shell lines in the pages' colours (green done, red refused, amber a warning or a "Note:", grey quiet)
    private void Say(IEnumerable<(string Text, Color Colour)> lines) =>
        Tell(new ShellReport([.. lines.Select(l => new ShellMessage(l.Text, ShellMessage.LevelOf(l.Text, l.Colour)))]));

    // tells the shell a report (the tests read its lines in Status)
    private void Tell(ShellReport report)
    {
        _said = report.Messages;
        Said?.Invoke(report);
    }

    /// <summary>
    /// Sets a field of the record shown to the value typed (a whole number, 0x… for bits; empty: back to the game's value) and shows
    /// the record again. Returns why it was refused, or null (the tests).
    /// </summary>
    internal string? SetField(string name, string text)
    {
        var refused = Set(name, text);
        ShowSelected();
        return refused;
    }

    // sets a field of the record shown (the field's box keeps its own controls up to date)
    private string? Set(string name, string text)
    {
        if (Project is not { } project || Shown is not { } row || _kind.Field(name) is not { CanPatch: true } field)
        {
            return "no mod open, or the field cannot be changed";
        }
        long? value = text.Trim().Length == 0 ? null : RecordsProject.Parse(text);
        var refused = text.Trim().Length > 0 && value is null ? $"{field.Label} must be a whole number{(field.Spot!.Bits ? " (or 0x… for bits)" : "")}"
            : project.Set(_kind, row.Index, field, value);
        Changed(row.Index);
        if (refused is null && value is not null && project.Value(_kind, row.Index, field) is { } now)
        {
            Say([($"{FieldLabels.Of(_kind, field).Label} {field.Spot!.Show(project.GameValue(_kind, row.Index, field))} → {field.Spot.Show(now)} (not saved)", WorkshopTheme.Muted)]);
        }
        return refused;
    }

    // a field the mod may change: the mod's value in a box (the game's when the mod leaves it), a gold edge once changed, and beside
    //   it "was 16 · undo" (WSUI-6: puts the field back to the game's value, one step of the history) or the check's problem there
    private Control Editor(int index, RecordField field)
    {
        var project = Project!;
        var spot = field.Spot!;
        var game = project.GameValue(_kind, index, field);
        var mod = project.Value(_kind, index, field);
        var box = new TextBox
        {
            Text = spot.Show(mod ?? game),
            Width = 160,
            FontFamily = Mono,
            FontSize = 14,
            Padding = new Thickness(8, 5),
            HorizontalAlignment = HorizontalAlignment.Left,
        };
        ToolTip.SetTip(box, $"Type a value from {spot.Show(spot.Min)} to {spot.Show(spot.Max)} and press Enter; empty: the game's value");
        var edge = new Border { CornerRadius = new CornerRadius(4), BorderThickness = new Thickness(3, 0, 0, 0), Child = box };
        var beside = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 4, VerticalAlignment = VerticalAlignment.Center };
        var why = Words("", 12.5, WorkshopTheme.Bad);
        why.IsVisible = false;
        void Draw(long? now)
        {
            edge.BorderBrush = B(now is null ? Colors.Transparent : WorkshopTheme.Accent);
            box.BorderBrush = B(now is null ? WorkshopTheme.Line2 : WorkshopTheme.Accent);
            beside.Children.Clear();
            if (now is not null)
            {
                beside.Children.Add(Words($"was {spot.Show(game)}", 13, WorkshopTheme.Muted));
                beside.Children.Add(ShellUi.Link("undo", () =>
                {
                    box.Text = "";
                    Apply();
                }, Tips.FieldUndo(spot.Show(game))));
            }
            if (ProblemAt(index, null, field.Name) is { } problem)
            {
                var mark = ShellUi.LevelMark(problem.Level);
                ToolTip.SetTip(mark, problem.Text);
                beside.Children.Add(mark);
                beside.Children.Add(Words(Short(problem.Text), 13, ShellMessage.ColourOf(problem.Level)));
            }
        }
        var cue = EnterCue.Attach(box, () => spot.Show(project.Value(_kind, index, field) ?? game));
        void Apply()
        {
            if (box.Text == spot.Show(project.Value(_kind, index, field) ?? game))
            {
                return;
            }
            if (Set(field.Name, box.Text ?? "") is { } refused)
            {
                why.Text = refused;
                why.IsVisible = true;
                box.BorderBrush = B(WorkshopTheme.Bad);
                return;
            }
            var now = project.Value(_kind, index, field);
            box.Text = spot.Show(now ?? game);
            why.IsVisible = false;
            Draw(now);
            cue();
        }
        Draw(mod);
        OpenBoxes.Keeps(box, Apply);
        return new StackPanel
        {
            Spacing = 2,
            Children = { new StackPanel { Orientation = Orientation.Horizontal, Spacing = 12, Children = { edge, beside } }, why },
        };
    }

    // a problem's sentence as short as the field's side has room for (the whole on hover)
    private static string Short(string text) => text.Length <= 80 ? text : text[..77] + "…";

    // after a change: the record's mark, the shell
    private void Changed(int index)
    {
        Remark(index);
        ModHasChanged();
    }

    /// <summary>
    /// Changes one field of every listed record by a percentage of the game's value (design note, question 4): each record gets its
    /// resulting value, rounded and kept within the field's range; one step of the undo history (WSUI-6). Returns how many records
    /// it changed (the tests and the Change many dialog, WSUI-5).
    /// </summary>
    internal int ChangeMany(string name, double percent)
    {
        if (Project is not { } project || _kind.Field(name) is not { CanPatch: true } field)
        {
            return 0;
        }
        var changed = project.ChangeBy(_kind, Listed.Select(r => r.Index), field, percent);
        LastMany = (name, percent);
        var also = ManyAlsoChanged();
        Say([($"{field.Label}: {changed} of {Counted.Of(Listed.Count, "listed record")} changed by {percent.ToString("+0.##;-0.##", System.Globalization.CultureInfo.InvariantCulture)}% of the game's value.", WorkshopTheme.Ok),
            .. also.Count == 0 ? Array.Empty<(string, Color)>() : [(AlsoChangedWords(also), WorkshopTheme.Warn)]]);
        ModHasChanged();
        Refresh();
        return changed;
    }

    /// <summary>The fields Change many offers for the kind shown: the numbers a mod may change (not bits, not items).</summary>
    internal IReadOnlyList<RecordField> ManyFields => [.. _kind.Fields.Where(f => f.CanPatch && !f.Spot!.Bits && !f.Spot.IsItem)];

    /// <summary>
    /// The preview of a Change many (WSUI-5): each listed record, its name, its value now and the value it would get. Null: no mod,
    /// or a field Change many does not offer.
    /// </summary>
    internal IReadOnlyList<(int Index, string Name, long Now, long New)>? PreviewMany(string name, double percent)
    {
        if (Project is not { } project || ManyFields.FirstOrDefault(f => f.Name == name) is not { } field)
        {
            return null;
        }
        var titles = Listed.ToDictionary(r => r.Index, r => r.Title);
        return [.. project.PreviewChangeBy(_kind, Listed.Select(r => r.Index), field, percent).Select(p => (p.Index, titles[p.Index], p.Now, p.New))];
    }

    /// <summary>
    /// The field and percentage Change many last applied on this page (null: none yet): the dialog opens on them again, so it shows
    /// what was done instead of its defaults (rough spot 11 of the 1.3 dry run).
    /// </summary>
    internal (string Field, double Percent)? LastMany { get; private set; }

    // Change many…: the dialog with its preview; Apply changes the listed records (one step of the undo history)
    private async Task AskChangeMany()
    {
        if (Project is null || TopLevel.GetTopLevel(this) is not Window owner)
        {
            return;
        }
        var dialog = new ChangeManyDialog(this);
        if (await dialog.ShowDialog<bool>(owner) && dialog.Choice is { } choice)
        {
            ChangeMany(choice.Field, choice.Percent);
        }
    }

    /// <summary>
    /// The enemy types Change many reaches without listing them (rough spot 8 of the 1.3 dry run): an enemy type's record changes the
    /// sheets of its kind, so every type that fights with the kind of a listed type changes too. Each such type, by number and name,
    /// with the listed type whose kind it shares; empty for other kinds of record (the tests and the dialog).
    /// </summary>
    internal IReadOnlyList<(int Type, string Name, int Through, string ThroughName)> ManyAlsoChanged()
    {
        if (!EnemiesShown || ShownThing is not null)
        {
            return [];
        }
        var enm = _data.Original.FileBytes("DARKLAND.ENM");
        var names = _data.Original.Enemies.Types;
        var listed = Listed.Select(r => r.Index).ToHashSet();
        var also = new List<(int, string, int, string)>();
        foreach (var type in Listed.Select(r => r.Index))
        {
            foreach (var other in EnemySheets.Sharing(enm, type).Where(t => !listed.Contains(t) && also.All(a => a.Item1 != t)))
            {
                also.Add((other, names[other].Name, type, names[type].Name));
            }
        }
        return also;
    }

    /// <summary>"Also changed: …" in words, each type with the listed type whose kind it fights with.</summary>
    internal static string AlsoChangedWords(IReadOnlyList<(int Type, string Name, int Through, string ThroughName)> also) =>
        $"Also changed: {Counted.Of(also.Count, "enemy type not in the list fights", "enemy types not in the list fight")} with the kind of a listed type, so Apply changes them too: "
        + string.Join(", ", also.Select(a => $"{a.Name} ({a.Type}, the kind of {a.ThroughName})"))
        + ". To leave them as they are, narrow the search so that the listed type whose kind they share is not in the list.";

    /// <summary>The cities of a Try panel by name (<see cref="CityBox"/>), <paramref name="chosen"/> (a city number) chosen first.</summary>
    internal static CityBox CityChoice(IReadOnlyList<RecordRow> cities, int chosen = 0) =>
        Tips.Set(new CityBox(cities.Select(c => (c.Index, c.Title)), chosen), Tips.TryCity);

    // the city and the shop last chosen in Try (kept while the page shows other records; null: the proposed ones)
    private int? _tryCity;
    // the sentence that said why a Try of an item (its number) started in the city the "Sold in" line proposed; kept while that city stays chosen
    private (int Item, int City, string Words)? _tryProposal;
    private int _tryShop = 1;

    // try the mod in the game: a city's shop, or arriving in it (the city shown, or chosen for an item). The cities are named; the
    //   shops listed are only those the chosen city has, with the mod's changes (rough spot 6 of the 1.3 dry run)
    private Control TryPanel(int index)
    {
        var game = Project!.Layered;
        var cities = RecordCatalogue.Kind("city")!.Rows(_data);
        var chosen = _kind.Word == "city" ? index : _tryCity ?? RecordsTry.ShopCity(game);
        // an item's page: the cities whose shops stock it in this game, and a start in one of them when the chosen city does not (ROUGH-4)
        var sold = _kind.Word == "item" ? RecordsTry.SoldIn(game, index) : null;
        string? said = null;
        if (sold is not null)
        {
            var (suggested, shopNumber, words) = RecordsTry.Suggest(game, sold, chosen, RecordsTry.Shops[_tryShop].Shop);
            _tryProposal = words is null ? _tryProposal : (index, suggested, words);
            (chosen, said) = (suggested, _tryProposal is { } p && p.Item == index && p.City == suggested ? p.Words : null);
            _tryShop = RecordsTry.Shops.ToList().FindIndex(s => s.Shop == shopNumber);
            _tryCity = chosen;
        }
        var city = CityChoice(cities, chosen);
        city.IsEnabled = _kind.Word != "city";
        var shop = new ComboBox { MinWidth = 220 };
        var offered = new List<(int Shop, int Card, string Words)>();
        // the shop list of the city chosen: the shop chosen before when the city has it, else the merchant (every city has one)
        void Shops()
        {
            var keep = offered.Count > 0 && shop.SelectedIndex >= 0 ? offered[shop.SelectedIndex].Shop : RecordsTry.Shops[_tryShop].Shop;
            offered = [.. RecordsTry.ShopsOf(game, city.City)];
            shop.ItemsSource = offered.Select(s => s.Words).ToList();
            shop.SelectedIndex = offered.FindIndex(s => s.Shop == keep) is >= 0 and var at ? at : Math.Max(0, offered.FindIndex(s => s.Shop == 1));
        }
        Shops();
        city.SelectionChanged += (_, _) =>
        {
            if (city.SelectedIndex >= 0 && _kind.Word != "city")
            {
                _tryCity = city.City;
                _tryProposal = _tryProposal is { } p && p.City == city.City ? p : null;
                Shops();
            }
        };
        shop.SelectionChanged += (_, _) =>
        {
            if (shop.SelectedIndex >= 0 && shop.SelectedIndex < offered.Count)
            {
                _tryShop = RecordsTry.Shops.ToList().FindIndex(s => s.Shop == offered[shop.SelectedIndex].Shop);
            }
        };
        var visit = WorkshopTheme.Outline(new TextBlock { Text = "Visit the shop" });
        var arrive = WorkshopTheme.Outline(new TextBlock { Text = "Arrive in the city" });
        visit.Click += (_, _) =>
        {
            if (shop.SelectedIndex >= 0 && shop.SelectedIndex < offered.Count)
            {
                TryShop(city.City, RecordsTry.Shops.ToList().FindIndex(s => s.Shop == offered[shop.SelectedIndex].Shop));
            }
        };
        arrive.Click += (_, _) => TryArrive(city.City);
        var body = new StackPanel
        {
            Spacing = 6,
            Children =
            {
                ShellUi.Explained("Starts the game with the mod (saved first) at a city's shop by day, or arriving in the city.",
                    "The shops listed are the ones the city has (a shop quality above 0, with the mod's changes). The Try's saved games go to the Workshop's own folder."),
                // rough spots 7 and A of the 1.3 dry run: the item changed was not on sale where it was tried
                Words(_kind.Word == "item"
                    ? "A shop's goods are drawn by the game's chance (by the city's size and the item's rarity), so this item may not be on sale there. "
                        + "In the Try the first member carries one: the shop's selling list shows its price as the mod makes it."
                    : "A shop's goods are drawn by the game's chance (by the city's size and each item's rarity), so a changed item may not be on sale there.",
                    12.5, WorkshopTheme.Helper),
                new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Children = { city, shop, visit, arrive } },
            },
        };
        if (sold is not null)
        {
            // a chip sets the city and the shop that sells it there; the city box's change re-lists the shops, then the shop is chosen
            body.Children.Add(SoldInLine(game, index, false, sold, said, (c, shopNumber) =>
            {
                _tryShop = RecordsTry.Shops.ToList().FindIndex(s => s.Shop == shopNumber);
                city.City = c;
                shop.SelectedIndex = Math.Max(0, offered.FindIndex(s => s.Shop == shopNumber));
            }));
        }
        return Panel("Try in the game", body);
    }

    /// <summary>
    /// Saves the mod, checks it, and starts the game at one of a city's shops (<paramref name="shop"/>: its place in
    /// <see cref="RecordsTry.Shops"/>) (the tests and Try). A shop the city does not have (with the mod's changes) is refused, with the
    /// city's name. Returns what happened.
    /// </summary>
    internal string TryShop(int city, int shop)
    {
        if (Project is not { } project)
        {
            return "";
        }
        var game = project.Layered;
        var wanted = RecordsTry.Shops[shop];
        if (RecordsTry.ShopQuality(game, city, wanted.Shop) <= 0)
        {
            var refused = $"Not started: {RecordsTry.CityWords(game, city)} has no {(wanted.Words.StartsWith("the ", StringComparison.Ordinal) ? wanted.Words[4..] : wanted.Words)} (its quality there is 0). Choose a shop the city has.";
            Say([(refused, WorkshopTheme.Bad)]);
            return refused;
        }
        // an item's page: the item shown is carried, so its price can be seen even when the shop's stock has none
        int? carried = _kind.Word == "item" && ShownThing is null && Shown is { } item ? item.Index : null;
        return Try(() => RecordsTry.Shop(city, wanted, game, project.Id, carried));
    }

    /// <summary>Saves the mod, checks it, and starts the game arriving in a city (the tests and Try). Returns what happened.</summary>
    internal string TryArrive(int city) => Try(() => RecordsTry.Arrive(city, _data, Project!.Id));

    /// <summary>
    /// Saves the mod, checks it and starts the game at <paramref name="scenario"/> (the card editor's "Try from this page", through
    /// the shell). Returns what happened, in words.
    /// </summary>
    internal string StartTry(Func<Darklands.Simulation.GameScenario> scenario) => Try(scenario);

    private string Try(Func<Darklands.Simulation.GameScenario> scenario)
    {
        if (Project is not { } project)
        {
            return "";
        }
        if (Save() is { } why)
        {
            // (else the game would start without what is on the page)
            return "Not started, as the mod could not be saved: " + why;
        }
        // the check is shown; only the game's own findings keep the game from playing the mod (a picture or sound that cannot be
        //   used gives the card's fallback, and is the Pictures and Sounds pages' concern)
        RunCheck();
        if (_notChecked is { } unread)
        {
            return "Not started. " + unread;
        }
        string said;
        try
        {
            if (project.Check() is { Count: > 0 } found)
            {
                return project.NotFinished(found) is { } unfinished ? $"Not started. {unfinished}" : "The check found mistakes: the game would not play the mod.";
            }
            said = RecordsTry.Start(scenario(), project.Folder, _gameFolder);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // (another program opened one of the files since)
            said = "Not started. " + NotRead(e);
        }
        Say([(said, said.StartsWith("The game starts", StringComparison.Ordinal) ? WorkshopTheme.Ok : WorkshopTheme.Bad)]);
        return said;
    }

    /// <summary>Writes the mod's files (the tests and Save); returns why they could not be written, or null when they were.</summary>
    internal string? Save()
    {
        if (Project is not { } project)
        {
            return null;
        }
        string? why = null;
        try
        {
            var (taken, _) = project.TakeFromDisk();
            project.Save();
            Shell.PutAsideCopy.Saved(project.Folder);
            var maps = project.MapFilesSaved.Count == 0 ? "" : " and " + Maps.MapWords.List(project.MapFilesSaved);
            var also = (taken.Count == 0 ? "" : " " + Shell.ModShell.ReadAgain(taken)) + string.Concat(project.MapsOutWords.Select(w => " " + w));
            // (a mod that changes no record has its cards and story in mod.json, and nothing in records/)
            Say([(project.Patches.Count == 0 && NewItemWords(project).Length == 0
                ? $"Saved: {ModFolders.ManifestName}{maps} in {project.Folder}.{also}"
                : $"Saved: {Counted.Of(project.Patches.Count, "field")}{NewItemWords(project)} in "
                    + $"{Path.Combine(project.Folder, RecordPatchFiles.Folder)}{maps}.{also}", WorkshopTheme.Muted)]);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or InvalidDataException or System.Text.Json.JsonException)
        {
            // (the last two: a mod.json changed by hand meanwhile into something that cannot be read)
            why = e.Message;
            Say([("Not saved: " + why, WorkshopTheme.Bad)]);
        }
        ModHasChanged();
        return why;
    }

    /// <summary>Takes back the mod's last change (Ctrl+Z, WSUI-6) and shows the page again; returns what was taken back, or null.</summary>
    internal string? Undo() => Step(Project?.Undo(), "Undone");

    /// <summary>Makes again the change last undone (Ctrl+Y) and shows the page again; returns what was made again, or null.</summary>
    internal string? Redo() => Step(Project?.Redo(), "Made again");

    private string? Step(string? label, string done)
    {
        if (label is null)
        {
            Say([(done == "Undone" ? "Nothing to undo." : "Nothing to make again.", WorkshopTheme.Muted)]);
            return null;
        }
        // (what was changed in the files and here too: the modder is told that he sees the files' now, as Redo then brings his own back over
        // it)
        var there = Project?.TakenByStep is { Count: > 0 } taken
            ? $" Another program had changed the same, and you see what the files say now: {RecordsProject.InWords(taken)}."
                + (done == "Undone" ? " Redo (Ctrl+Y) brings back yours, and Save then writes it over the files'." : "")
            : "";
        if (Project?.TwiceByStep is { Count: > 0 } twice)
        {
            there += $" What came back stands beside another version that was written into the files by hand: {RecordsProject.InWords(twice)}. "
                + "Both count now; take out the one you do not want.";
        }
        if (Project?.UnmadeByStep is { Length: > 0 } aside)
        {
            there += " " + aside;
        }
        Say([($"{done}: {label}.{there}", WorkshopTheme.Muted)]);
        ModHasChanged();
        Refresh();
        return label;
    }

    /// <summary>
    /// The game's check of the mod's files as saved on disk (what the game reads), told to the shell (the tests and Check, WSUI-1): the
    /// verdict for the status bar, every mistake, warning and note for the problems panel, each with where it is, and what the check
    /// read (the spec line, the cards' lines) for the Overview. When those files no longer hold what the page shows (changes not saved
    /// yet, or the files edited outside the Workshop), a warning says so first, so a finding is never mistaken for the value in a box.
    /// With changes not saved yet the verdict is never the green "the game plays the mod" (rough spot 5 of the 1.3 dry run). The
    /// mod's About placeholders are not problems: the Overview lists them as things to do before sharing. A mod that holds nothing
    /// yet is not warned about what it does not hold (the review: a new mod no longer warns about itself). Empty: the game plays
    /// the files as saved.
    /// </summary>
    internal IReadOnlyList<RecordFinding> RunCheck()
    {
        _notChecked = null;
        if (Project is not { } project)
        {
            return [];
        }
        try
        {
            return CheckFiles(project);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // a file of the mod is open in another program that lets nobody read it: said, and nothing said of the mod as if it were checked
            _notChecked = NotRead(e);
            Say([(_notChecked, WorkshopTheme.Bad)]);
            return [new RecordFinding("", "", _notChecked)];
        }
    }

    // why the last Check could not be made, or null: it was made
    private string? _notChecked;

    private static string NotRead(Exception e) =>
        $"The mod could not be checked, as one of its files cannot be read: {e.Message.TrimEnd('.')}. Close it in the other program and try again.";

    // the check itself, and its telling
    private IReadOnlyList<RecordFinding> CheckFiles(RecordsProject project)
    {
        // a mod that holds nothing yet is not told what it lacks: the Overview says to add something first
        var empty = ModContents.HoldsNothing(project);
        var findings = project.Check().Where(f => !(empty && f.Message == RecordsProject.HoldsNothing)).ToList();
        // texts still the editor's placeholders: the game plays them as they are, so each is a warning with a jump to it (trip 5)
        var placeholders = project.PlaceholdersLeft();
        var messages = new List<ShellMessage>();
        var unsaved = project.Dirty;
        if (unsaved)
        {
            messages.Add(new ShellMessage("The page has changes not saved yet: this check is of the files as last saved, without them. Save, then Check again.", MessageLevel.Warning, new ProblemPlace(ShellPart.OverviewKey)));
        }
        else if (!project.SavedFilesMatch())
        {
            messages.Add(new ShellMessage("The mod's files were changed outside the Workshop and no longer hold what the page shows: the check is of the files. "
                + "Come back to this window, or Save, to read them.", MessageLevel.Warning, new ProblemPlace(ShellPart.OverviewKey)));
        }
        messages.Add(findings.Count == 0
            ? empty ? new ShellMessage("The mod holds nothing yet: the game leaves it out until it has a card or changes a record (the Overview says how).", MessageLevel.Quiet)
            : unsaved ? new ShellMessage("The files as last saved pass the game's check; the changes not saved yet are not in them and were not checked.", MessageLevel.Quiet)
                : placeholders.Count > 0 ? new ShellMessage($"The check of the files as saved found no mistake, but {Counted.Of(placeholders.Count, "text is still the editor's placeholder", "texts are still the editor's placeholders")}: write your own before you share the mod.", MessageLevel.Quiet)
                : new ShellMessage("The check of the files as saved found nothing: the game plays the mod.", MessageLevel.Done)
            : new ShellMessage(project.NotFinished(findings)
                ?? $"The check of the files as saved found {Counted.Of(findings.Count(f => !Maps.MapSteps.IsUnfinished(f.OnMap)), "mistake")}: the game would not play the mod.", MessageLevel.Quiet));
        // (what a map still lacks is something to do, and no mistake)
        messages.AddRange(findings.Select(f => Maps.MapSteps.IsUnfinished(f.OnMap) ? Problem(f, MessageLevel.Warning, project.Id, "To do: ") : Problem(f, MessageLevel.Mistake, project.Id)));
        messages.AddRange(placeholders.Concat(project.UnchosenItems()).Concat(project.UnsafeTitles()).Select(p => new ShellMessage("Warning: " + p.Words, MessageLevel.Warning, p.Place)));
        // the mod's own pictures and sounds (the Pictures and Sounds pages check them the same way)
        var (media, notes) = project.CheckMedia();
        if (media.Count > 0)
        {
            messages.Add(new ShellMessage($"Its pictures and sounds: {Counted.Of(media.Count, "problem")}; the game shows a card's fallback picture or plays nothing for them, and Pack refuses them.", MessageLevel.Quiet));
        }
        messages.AddRange(media.Select(f => Problem(f, MessageLevel.Mistake, project.Id)));
        messages.AddRange(notes.Select(f => Problem(f, MessageLevel.Note, project.Id, "Note: ")));
        // what the game reads the mod as (mod spec §3.1, §8; the same lines as Walpurgis --check-mod), and its author's warnings;
        //   a mod that holds nothing yet is not told what it lacks
        var (spec, kinds, kind, hash, warnings) = project.Describe();
        foreach (var warning in warnings.Where(w => !empty || !AboutWhatItLacks(w)))
        {
            var words = PlainNotes.Of(warning.StartsWith(project.Id + ": ", StringComparison.Ordinal) ? warning[(project.Id.Length + 2)..] : warning);
            messages.Add(new ShellMessage("Note: " + words, MessageLevel.Note, new ProblemPlace(ShellPart.OverviewKey), ModFolders.ManifestName));
        }
        // what the check says of the mod's own maps: of a town or place a warning, of the map as a whole a note
        messages.AddRange(project.MapWarnings().Select(f => f.OnMap is { Place: null, Square: null }
            ? Problem(f, MessageLevel.Note, project.Id, "Note: ") : Problem(f, MessageLevel.Warning, project.Id, "Warning: ")));
        messages.AddRange(project.SpotWarnings().Select(f => Problem(f, MessageLevel.Warning, project.Id, "Warning: ")));
        // enemy types of one kind given different values for one field: only one can play (rough spot 8 of the 1.3 dry run)
        messages.AddRange(project.SharedKindClashes().Select(f => Problem(f, MessageLevel.Warning, project.Id, "Warning: ")));
        // the cards' items and saints, named from the player's files, and their notes (a take nothing guards, a translation's keys)
        // (the page ids a text key cannot hold are told above, with a jump to the page and the safe title)
        messages.AddRange(project.CardNotes().Where(f => !f.Message.Contains("its id holds a sign a text key cannot", StringComparison.Ordinal))
            .Select(f => Problem(f, MessageLevel.Note, project.Id, "Note: ")));
        // the notes on the new saints with help of their own (SAINTS-1: an empty help, a saint teaching itself, the protections the
        //   Original rules give otherwise), each at its saint's Help, where the page marks it
        messages.AddRange(project.SavedSaintNotes().Select(n => new ShellMessage($"Note: new saint {n.Saint}: {n.Note}.", MessageLevel.Note,
            new ProblemPlace(ShellPart.NewKeyOf("saint")!, NewId: n.Saint, Field: NewSaints.HelpField), NewSaints.HelpField)));
        messages.Add(new ShellMessage($"  spec {spec}; kinds: {(kinds.Count > 0 ? string.Join(", ", kinds) : "none")}; {kind}; content hash {hash[..12]}…", MessageLevel.Listing));
        messages.AddRange(project.CardUses().Select(u => new ShellMessage("  " + u, MessageLevel.Listing)));
        var report = new ShellReport(messages, IsCheck: true);
        _problems = report.Problems;
        Tell(report);
        Refresh();
        return [.. findings, .. media];
    }

    // a finding of the check as a problem: its words, its level, where it is (the shell goes there) and its source (the field or the file)
    private static ShellMessage Problem(RecordFinding finding, MessageLevel level, string modId, string prefix = "")
    {
        var place = ProblemPlace.Of(finding, modId);
        return new ShellMessage(prefix + finding, level, place, place.Field ?? (finding.Where.Length > 0 ? finding.Where : finding.File));
    }

    // a warning of the game's reading of a mod.json that only says the mod holds none of a kind it names (a new mod names "records"
    //   before it changes any): the review's "a new mod no longer warns about itself"
    private static bool AboutWhatItLacks(string warning) =>
        warning.Contains("holds none", StringComparison.OrdinalIgnoreCase) || warning.Contains("holds no ", StringComparison.OrdinalIgnoreCase);

    /// <summary>Puts the English template of the mod's text keys on the clipboard (the tests and Copy keys); returns it (null: no mod).</summary>
    internal async Task<string?> CopyKeys()
    {
        if (Project is not { } project)
        {
            return null;
        }
        var template = project.TextKeyTemplate();
        if (TopLevel.GetTopLevel(this)?.Clipboard is { } clipboard)
        {
            await clipboard.SetTextAsync(template);
        }
        var count = template.Split('\n').Count(l => l.Contains(" =", StringComparison.Ordinal) && !l.StartsWith('#'));
        Say([($"Copied {Counted.Of(count, "text key")} in English: paste them into {project.Id}/text/<language>/cards.ftl and translate the words after each \"=\".", WorkshopTheme.Ok)]);
        return template;
    }

    /// <summary>
    /// Packs the mod into a zip in <paramref name="into"/> (the tests and Pack to share…). Returns the zip, or null when the check
    /// refused it. What the zip holds (every change) goes to the Overview's listing; the About placeholders stay on its to-do list.
    /// </summary>
    internal string? PackTo(string into)
    {
        if (Project is not { } project)
        {
            return null;
        }
        if (Save() is not null)
        {
            return null;
        }
        string? zip;
        IReadOnlyList<RecordFinding> findings;
        try
        {
            (zip, findings) = project.Pack(into);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or InvalidDataException or System.Text.Json.JsonException)
        {
            // (a file of the mod or an older zip is open in another program, or there is no room)
            Say([($"Not packed: {e.Message.TrimEnd('.')}.", WorkshopTheme.Bad)]);
            return null;
        }
        Say(zip is not null ? [($"Packed: {zip}", WorkshopTheme.Ok), .. project.ChangeList().Select(l => ("  " + l, WorkshopTheme.Muted))]
            : project.NotFinished(findings) is { } unfinished ? [($"Not packed. {unfinished}", WorkshopTheme.Bad)]
            : [($"Not packed: the check found {Counted.Of(findings.Count(f => !Maps.MapSteps.IsUnfinished(f.OnMap)), "mistake")}.", WorkshopTheme.Bad),
                .. findings.Select(f => (f.ToString(), WorkshopTheme.Bad))]);
        ModHasChanged();
        return zip;
    }

    /// <summary>When a change to a field takes effect, in words (docs/modding/RECORDS.md uses the same words).</summary>
    internal static string EffectWords(FieldEffect effect) => effect switch
    {
        FieldEffect.RunningGame => "at once",
        FieldEffect.NextBattle => "next battle",
        FieldEffect.NewGamesOnly => "new games only",
        FieldEffect.SavedCopy => "at once; packs keep a copy",
        FieldEffect.Text => "words: a language pack",
        _ => "not known yet",
    };

    private static Color EffectColour(FieldEffect effect) => effect switch
    {
        FieldEffect.RunningGame => WorkshopTheme.Ok,
        FieldEffect.NewGamesOnly or FieldEffect.SavedCopy or FieldEffect.NextBattle => WorkshopTheme.Warn,
        FieldEffect.Text => WorkshopTheme.ChipOption,
        _ => WorkshopTheme.Helper,
    };

    // ", 2 new items, 1 new enemy type, 1 new saint, 1 new potion" after the fields a mod changes (nothing for what it adds none of)
    private static string NewItemWords(RecordsProject project) =>
        (project.AddedItems.Count == 0 ? "" : $", {Counted.Of(project.AddedItems.Count, "new item")}")
        + (project.AddedEnemies.Count == 0 ? "" : $", {Counted.Of(project.AddedEnemies.Count, "new enemy type")}")
        + (project.AddedSaints.Count == 0 ? "" : $", {Counted.Of(project.AddedSaints.Count, "new saint")}")
        + (project.AddedPotions.Count == 0 ? "" : $", {Counted.Of(project.AddedPotions.Count, "new potion")}");

    // ---- small layout helpers ----

    // the kind in a line: where it comes from and, when every field it lets a mod change counts at the same time, when that is
    //   (the whole of what a saved game keeps of it on hover)
    private Control About()
    {
        var effects = _kind.Fields.Where(f => f.CanPatch).Select(f => f.Effect).Distinct().ToList();
        var when = effects.Count == 1 && FieldLabels.When(effects[0]) is { Length: > 0 } w ? $" A change counts {w}." : "";
        return ShellUi.Explained($"From {_kind.Source}.{when}", $"In a saved game: {_kind.InTheSave}");
    }

    private static Border Column(Control content, Color background) => new()
    {
        Background = B(background),
        BorderBrush = B(WorkshopTheme.Line),
        BorderThickness = new Thickness(0, 0, 1, 0),
        Padding = new Thickness(10, 12),
        Child = content,
    };

    private static T Top<T>(T c) where T : Control
    {
        DockPanel.SetDock(c, Dock.Top);
        return c;
    }

    private static T Bottom<T>(T c) where T : Control
    {
        DockPanel.SetDock(c, Dock.Bottom);
        return c;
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
