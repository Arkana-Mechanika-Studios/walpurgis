using System.Text.Json;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Darklands.Workshop.Shell;
using static Darklands.Workshop.CardsPage.CardsUi;

namespace Darklands.Workshop.CardEditor;

/// <summary>
/// The drawer at the right of the board that opens on a click on a box, to change that page: its kind and name, a line saying what
/// the kind of page is, what the player reads, what happens when the page opens (as phrases), then its choices as folded cards
/// (a number, a grip to reorder, the words; opened: "Shown only if", "When chosen", "Leads to" as phrases) or, for a page that asks,
/// what it asks and where each answer leads. Below: make it the first page, take it out, try the game from it, the page as the game
/// draws it, and in developer mode as written. The page's way to somewhere outside the card is picked here, in plain words.
/// </summary>
internal sealed partial class CardEditorView
{
    private Image? _previewImage;
    private TextBlock? _previewWords;

    // the choices opened in the drawer ("page:option"), and the pages already shown once (the first choice of a page starts open)
    private readonly HashSet<string> _openChoices = new(StringComparer.Ordinal);
    private readonly HashSet<string> _seenPages = new(StringComparer.Ordinal);

    /// <summary>The choice <paramref name="option"/> of the page shown is open (the tests).</summary>
    internal bool ChoiceOpen(string page, int option) => _openChoices.Contains(ChoiceKey(page, option));

    /// <summary>Opens choice <paramref name="option"/> of page <paramref name="page"/> in the drawer, as a click on its header does (the tests and the guide's pictures).</summary>
    internal void OpenChoice(string page, int option)
    {
        _openChoices.Add(ChoiceKey(page, option));
        ShowPage(page);
    }

    private static string ChoiceKey(string page, int option) => page + ":" + Num(option);

    // the drawer of the page shown
    private Control PageDrawer()
    {
        _previewImage = null;
        _previewWords = null;
        if (Current is not { } card || _page is null || card.Page(_page) is not { } page)
        {
            return ShellUi.Explained("No page chosen.", "Click a box on the board to change its text, its choices and where each leads.");
        }
        if (_seenPages.Add(page.Id) && page.Options.Count > 0)
        {
            _openChoices.Add(ChoiceKey(page.Id, 0));
        }
        var form = new StackPanel { Spacing = 14 };
        form.Children.Add(PageHead(page));
        form.Children.Add(Words(CardWords.Kind(page.Kind), 13, WorkshopTheme.Muted));
        foreach (var problem in _problems.Where(p => p.Card == card.Number && p.Page == page.Id))
        {
            form.Children.Add(ProblemLine(problem.Text, MessageLevel.Mistake));
        }
        foreach (var warning in Warnings(card, page))
        {
            form.Children.Add(ProblemLine(warning, MessageLevel.Warning));
        }
        form.Children.Add(NameField(page));
        if (page.ShowsText)
        {
            form.Children.Add(TextField(page));
            form.Children.Add(Section("When the page opens", EffectsEditor(page, null), "What the page does as it opens, in this order: money, time, items, the members, the mod's state, quests, a sound."));
        }
        else
        {
            form.Children.Add(Section(page.Kind == PageKind.Dungeon ? "The dungeon" : "What it asks", page.Kind switch
            {
                PageKind.Condition => ConditionEditor(page, null),
                PageKind.Test => TestEditor(page, null),
                PageKind.Chance => ChanceEditor(page),
                PageKind.PreviousCard => PreviousCardEditor(page),
                PageKind.Battle => BattleEditor(page),
                PageKind.Dungeon => DungeonEditor(page),
                _ => Words(CardWords.Question(page, _project.NameOf), 13.5),
            }));
        }
        if (page.Kind == PageKind.Options)
        {
            form.Children.Add(Choices(page));
        }
        else
        {
            form.Children.Add(WaysOut(page));
        }
        form.Children.Add(PageTools(card, page));
        if (_trying)
        {
            form.Children.Add(TryPanel(card, page));
        }
        if (page.ShowsText)
        {
            form.Children.Add(Section("The page as the game draws it", Preview()));
        }
        if (_developer())
        {
            form.Children.Add(Section("The page as written (developer mode)", AsWritten(page),
                "The page's JSON as mod.json will hold it. Change it and press Apply: the game's check judges it like any edit, and Ctrl+Z takes it back."));
        }
        RefreshPreview();
        return form;
    }

    // developer mode: the page's JSON, to change by hand and apply (one step of the history)
    private Control AsWritten(ModPage page)
    {
        var box = new TextBox
        {
            Text = page.Json.ToJsonString(new JsonSerializerOptions { WriteIndented = true, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping }),
            AcceptsReturn = true,
            FontFamily = Mono,
            FontSize = 12,
            TextWrapping = TextWrapping.NoWrap,
            MinHeight = 120,
        };
        ToolTip.SetTip(box, "The page as written in mod.json. Apply keeps what you typed.");
        var index = page.Index;
        var apply = Small("Apply", "Puts the page as typed in place of the page (refused when it is not JSON). The game's check judges it; Ctrl+Z takes it back.",
            () => Edit(c => CardEdits.ReplacePage(c, index, box.Text ?? "")));
        apply.HorizontalAlignment = HorizontalAlignment.Left;
        return new StackPanel { Spacing = 4, Children = { box, apply } };
    }

    /// <summary>What may not be what the modder wants on the page (the game plays it all the same): unreached, words still to write.</summary>
    internal static IReadOnlyList<string> Warnings(ModCard card, ModPage page)
    {
        var said = new List<string>();
        if (card.Unreached().Any(p => p.Index == page.Index))
        {
            said.Add("Nothing leads to this page: the card never shows it. Drag a handle ● of another page onto its box, or remove it.");
        }
        if (page.Text is CardEdits.PlaceholderText || GameCardCopy.IsPlaceholder(page.Text)
            || page.Options.Any(o => o.Text == CardEdits.PlaceholderOption || GameCardCopy.IsPlaceholder(o.Text)))
        {
            said.Add("Some words are still the editor's placeholders: write your own.");
        }
        return said;
    }

    // the page's tag and name, and a button that closes the drawer
    private Control PageHead(ModPage page)
    {
        var (kind, tag) = StoryBoard.KindOf(page.Kind);
        var title = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10 };
        title.Children.Add(StoryBoardView.KindTag(tag, StoryBoardView.KindColour(kind)));
        title.Children.Add(new TextBlock { Text = StoryBoard.TitleOf(page.Id), FontSize = 18, FontWeight = FontWeight.SemiBold, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis });
        if (page.Index == 0)
        {
            title.Children.Add(ShellUi.Pill("the card starts here", WorkshopTheme.Ok));
        }
        var close = Small("✕", "Closes the drawer: the board takes the full width again.", CloseDrawer);
        return new DockPanel { Children = { Right(close), title } };
    }

    // what "Make it safe" does now (set while the title typed is one a text key cannot hold)
    private Action? _makeSafe;

    // the page's name: the title of its box, and the word the ways that lead here and the translations use
    private Control NameField(ModPage page)
    {
        var box = new TextBox { Text = page.Id, FontFamily = Mono, HorizontalAlignment = HorizontalAlignment.Stretch };
        ToolTip.SetTip(box, "The page's name: letters, digits, - and _. The board shows it as the box's title (no-room is shown as No room). The ways that lead here follow a new name, and a translation's keys are made from it. Press Enter.");
        var index = page.Index;
        void Rename()
        {
            if ((box.Text ?? "").Trim() is { Length: > 0 } id && id != Current?.Pages.ElementAtOrDefault(index)?.Id)
            {
                Edit(c => CardEdits.RenamePage(c, index, id));
            }
        }
        OpenBoxes.Keeps(box, Rename);
        // as you type: a space or a sign a translation's key cannot hold is said at once, with the title it can be (one click)
        var hint = new TextBlock { FontSize = 12, Foreground = B(WorkshopTheme.Warn), TextWrapping = TextWrapping.Wrap };
        var safe = Small("Make it safe", "Replaces the title with the nearest one a translation can use: letters, digits, - and _.", () => { });
        var hintRow = new StackPanel { Spacing = 4, IsVisible = false, Children = { hint, safe } };
        void Warn()
        {
            var typed = (box.Text ?? "").Trim();
            var unsafeTitle = typed.Length > 0 && !CardEdits.ValidId(typed);
            hintRow.IsVisible = unsafeTitle;
            if (unsafeTitle && _card is int number && _project.CardJson.FirstOrDefault(c => ModCard.Of(c).Number == number) is { } json)
            {
                var made = CardEdits.SafeId(json, typed);
                hint.Text = $"A space or a sign like this one cannot be translated: a translation's keys are made from the title. “{made}” can.";
                safe.Content = new TextBlock { Text = $"Make it safe: {made}" };
                _makeSafe = () =>
                {
                    box.Text = made;
                    OpenBoxes.KeepNow(box);
                };
            }
        }
        safe.Click += (_, _) => _makeSafe?.Invoke();
        box.PropertyChanged += (_, e) =>
        {
            if (e.Property == TextBox.TextProperty)
            {
                Warn();
            }
        };
        Warn();
        return Section("Title (for you only)", new StackPanel { Spacing = 4, Children = { box, hintRow } }, "The page's name in the card, shown as the title of its box. Only the Workshop shows it to you; the player never sees it. Letters, digits, - and _.");
    }

    // the page drawn as the game draws it (filled by RefreshPreview)
    private Control Preview()
    {
        _previewImage = new Image { Width = 416, Stretch = Stretch.Uniform, HorizontalAlignment = HorizontalAlignment.Left };
        RenderOptions.SetBitmapInterpolationMode(_previewImage, Avalonia.Media.Imaging.BitmapInterpolationMode.None);
        _previewWords = new TextBlock { FontSize = 12.5, Foreground = B(WorkshopTheme.Helper), TextWrapping = TextWrapping.Wrap };
        return new StackPanel { Spacing = 4, Children = { _previewImage, _previewWords } };
    }

    // the preview drawn again for the card as it stands
    private void RefreshPreview()
    {
        if (_previewImage is null || _previewWords is null || _card is not int number || _page is null)
        {
            return;
        }
        var (image, words) = _preview.Draw(_project.Folder, _project.Id, _project.Manifest(), _project.CardJson, number, _page, _names.Quests, _project.MapTexts());
        _previewImage.Source = image is null ? null : Bitmap(image);
        _previewImage.IsVisible = image is not null;
        _previewWords.Text = words;
    }

    // what the player reads: the box, the $-words it uses explained, the $-words to put in
    private Control TextField(ModPage page)
    {
        var index = page.Index;
        var box = new TextBox { Text = page.Text ?? "", AcceptsReturn = true, TextWrapping = TextWrapping.Wrap, MinHeight = 90, FontSize = 13.5 };
        ToolTip.SetTip(box, "What the party reads on this page. A line break starts a new line; the game breaks long lines itself. Your change is kept when you leave the box (Ctrl+Z takes it back).");
        void Keep()
        {
            var text = (box.Text ?? "").Replace("\r\n", "\n", StringComparison.Ordinal);
            if (Current?.Pages.ElementAtOrDefault(index)?.Text is { } before && before != text)
            {
                // refused (a letter the game cannot show): the box goes back to the text kept; the reason is over the board
                if (Edit(c => CardEdits.SetText(c, index, text), quiet: true) is not null)
                {
                    box.Text = before;
                }
            }
        }
        OpenBoxes.Keeps(box, Keep);
        var put = new WrapPanel { Orientation = Orientation.Horizontal };
        foreach (var (word, says, _) in CardWords.Variables)
        {
            put.Children.Add(WordChip(box, word, word, says, atOnce: true));
        }
        var words = new StackPanel { Spacing = 6, Children = { box, WordsUsed(box, page), Label("Put in a $-word (the game fills it in)"), put } };
        // the mod's quests: who gives one, where it leads … (docs/MODS.md "Quest details")
        words.Children.Add(QuestWordRows(box, atOnce: true));
        return Section("What the player reads", words);
    }

    // ---- the choices ----

    // the page's choices as folded cards, each moved by its grip, opened to change; "+ Add a choice"
    private Control Choices(ModPage page)
    {
        var list = new StackPanel { Spacing = 8 };
        var cards = new List<Border>();
        var index = page.Index;
        foreach (var option in page.Options)
        {
            var card = ChoiceCard(page, option, list, cards);
            cards.Add(card);
            list.Children.Add(card);
        }
        var add = Small("+ Add a choice", $"Adds a choice at the end of the list, leading back where the party came from, to change. A page has at most {Num(CardEdits.MostOptions)}.",
            () =>
            {
                var next = Current?.Pages.ElementAtOrDefault(index)?.Options.Count ?? 0;
                if (Edit(c => CardEdits.AddOption(c, index)) is null)
                {
                    // (the page as it is called now: its title may have been kept as the button was pressed)
                    _openChoices.Add(ChoiceKey(Current?.Pages.ElementAtOrDefault(index)?.Id ?? page.Id, next));
                    Refresh();
                }
            }, page.Options.Count < CardEdits.MostOptions);
        add.Foreground = B(WorkshopTheme.Accent);
        var head = new DockPanel { Children = { Right(add), new StackPanel { Orientation = Orientation.Horizontal, Spacing = 4, VerticalAlignment = VerticalAlignment.Center, Children = { Label($"Choices ({Num(page.Options.Count)})"), ShellUi.HelpMark("The lines the player picks from. Each leads somewhere; one with “shown only if” shows only when it holds, and at least one shows always.") } } } };
        return new StackPanel { Spacing = 6, Children = { head, list } };
    }

    // one choice: a header (grip, number, words, fold) and, opened, its words, condition, test, effects and where it leads
    private Border ChoiceCard(ModPage page, ModOption option, StackPanel list, List<Border> cards)
    {
        var o = option.Index;
        var index = page.Index;
        var key = ChoiceKey(page.Id, o);
        var open = _openChoices.Contains(key);

        var body = BuildChoiceBody(page, option);
        body.IsVisible = open;
        var chevron = new TextBlock { Text = open ? "▾" : "▸", FontSize = 12, Foreground = B(WorkshopTheme.Helper), VerticalAlignment = VerticalAlignment.Center };
        var number = new Border
        {
            Width = 22,
            Height = 22,
            CornerRadius = new CornerRadius(11),
            Background = B(WorkshopTheme.AccentSoft),
            VerticalAlignment = VerticalAlignment.Center,
            Child = new TextBlock { Text = Num(o + 1), FontSize = 11, FontWeight = FontWeight.Bold, Foreground = B(WorkshopTheme.Accent), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center },
        };
        var words = new TextBlock { Text = option.Text.Length == 0 ? "(no words yet)" : option.Text, FontSize = 13, FontWeight = FontWeight.Medium, TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(8, 0) };
        var header = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,Auto,*,Auto"), Background = Brushes.Transparent, Margin = new Thickness(8, 7, 12, 7) };
        var grip = Grip(list, cards, o, to => Reorder(index, PlaceAfter(o, to), c => CardEdits.MoveOptionTo(c, index, o, to)));
        header.Children.Add(grip);
        Grid.SetColumn(number, 1);
        header.Children.Add(number);
        Grid.SetColumn(words, 2);
        header.Children.Add(words);
        Grid.SetColumn(chevron, 3);
        header.Children.Add(chevron);
        header.PointerPressed += (_, e) =>
        {
            // the grip is its own; a press anywhere else on the header folds or opens the choice
            if (e.Source is Visual v && IsInside(v, grip) || !e.GetCurrentPoint(header).Properties.IsLeftButtonPressed)
            {
                return;
            }
            var show = !body.IsVisible;
            body.IsVisible = show;
            chevron.Text = show ? "▾" : "▸";
            if (show)
            {
                _openChoices.Add(key);
            }
            else
            {
                _openChoices.Remove(key);
            }
        };
        Tips.Set(header, $"Choice {Num(o + 1)}. Click to open it and change its words, when it is shown, what it does and where it leads; click again to fold it. Drag the grip to put it elsewhere in the list.");
        return new Border
        {
            Background = B(WorkshopTheme.Raised),
            BorderBrush = B(WorkshopTheme.Line2),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(9),
            Child = new StackPanel { Children = { header, body } },
        };
    }

    // where the choice in place i stands once choice `from` has gone to place `to`, and those between have made room
    private static Func<int, int?> PlaceAfter(int from, int to) =>
        i => i == from ? to : from < i && i <= to ? i - 1 : to <= i && i < from ? i + 1 : i;

    // an edit that puts the choices of a page in another order: the ones open stay open in their new places (null: the choice is gone)
    private string? Reorder(int page, Func<int, int?> placeOf, Func<System.Text.Json.Nodes.JsonObject, CardEdit> edit)
    {
        // (a title typed is kept first: the choices are known by the page's name)
        OpenBoxes.HandIn(this);
        if (Current?.Pages.ElementAtOrDefault(page) is not { } shown)
        {
            return "The card has no such page.";
        }
        var open = shown.Options.Select(o => o.Index).Where(o => _openChoices.Contains(ChoiceKey(shown.Id, o))).ToList();
        void Open(IEnumerable<int> choices)
        {
            _openChoices.RemoveWhere(k => k.StartsWith(shown.Id + ":", StringComparison.Ordinal));
            _openChoices.UnionWith(choices.Select(o => ChoiceKey(shown.Id, o)));
        }
        Open(open.Select(placeOf).OfType<int>());
        var refused = Edit(edit);
        if (refused is not null)
        {
            Open(open);
            Refresh();
        }
        return refused;
    }

    private static bool IsInside(Visual visual, Visual container)
    {
        for (var v = visual; v is not null; v = Avalonia.VisualTree.VisualExtensions.GetVisualParent(v))
        {
            if (v == container)
            {
                return true;
            }
        }
        return false;
    }

    // what an opened choice holds: its words, "Shown only if…", its test and "When chosen…", "Leads to…", and taking it out
    private StackPanel BuildChoiceBody(ModPage page, ModOption option)
    {
        var index = page.Index;
        var o = option.Index;
        var line = new TextBox { Text = option.Text, FontSize = 13.5 };
        ToolTip.SetTip(line, "The choice's line, as the player reads it in the list. One line. Kept when you leave the box.");
        void Keep()
        {
            if (line.Text is { } text && Current?.Pages.ElementAtOrDefault(index)?.Options.ElementAtOrDefault(o)?.Text is { } before && text != before)
            {
                if (Edit(c => CardEdits.SetOptionText(c, index, o, text), quiet: true) is not null)
                {
                    line.Text = before;
                }
            }
        }
        OpenBoxes.Keeps(line, Keep);
        var row = new StackPanel { Spacing = 6, Margin = new Thickness(14, 0, 12, 12), Children = { Label("The player reads"), line, WordsUsed(line, page) } };
        if (FoldedQuestWords(line, atOnce: true) is { } offered)
        {
            row.Children.Add(offered);
        }
        // what it asks, what it does, its test: each a phrase; what it has not yet, a button to add
        var adds = new WrapPanel { Orientation = Orientation.Horizontal };
        if (option.HasCondition)
        {
            row.Children.Add(Label("Shown only if"));
            row.Children.Add(ConditionEditor(page, o));
        }
        else
        {
            adds.Children.Add(Spaced(AddConditionButton(page, o, "Shown only if…")));
        }
        if (option.HasTest)
        {
            row.Children.Add(new DockPanel
            {
                Children =
                {
                    Right(Small("✕", "Takes the test out (and the way it leads when it fails).", () => Edit(c => CardEdits.SetOptionTest(c, index, o, false)))),
                    Label("A test when chosen: passed, it goes on; failed, the other way"),
                },
            });
            row.Children.Add(TestEditor(page, o));
        }
        else
        {
            adds.Children.Add(Spaced(Small("+ A test", "Adds a test when the choice is made (a skill or attribute of a member): passed it goes on, failed it goes another way.",
                () => Edit(c => CardEdits.SetOptionTest(c, index, o, true)))));
        }
        if (option.HasEffects)
        {
            row.Children.Add(Label("When chosen"));
            row.Children.Add(EffectsEditor(page, o));
        }
        else
        {
            adds.Children.Add(Spaced(AddEffectButton(page, o)));
            if (Declaring(page, o) is { } declare)
            {
                row.Children.Add(declare);
            }
        }
        // a choice that does nothing itself may still have the way for what its page gives
        if (!option.HasEffects && NoRoomWay(page, o) is { } noRoom)
        {
            row.Children.Add(noRoom);
        }
        foreach (var exit in WaysOfOption(option).Where(e => e.Field != "ifNoRoom"))
        {
            row.Children.Add(Way(index, o, exit, page.Kind));
        }
        if (adds.Children.Count > 0)
        {
            row.Children.Add(adds);
        }
        var tools = new StackPanel { Orientation = Orientation.Horizontal };
        tools.Children.Add(Small("↑ Up", "Moves the choice up: the order the player sees them in.", () => Reorder(index, PlaceAfter(o, o - 1), c => CardEdits.MoveOption(c, index, o, -1)), o > 0));
        tools.Children.Add(Small("↓ Down", "Moves the choice down: the order the player sees them in.", () => Reorder(index, PlaceAfter(o, o + 1), c => CardEdits.MoveOption(c, index, o, 1)), o < page.Options.Count - 1));
        tools.Children.Add(Small("Remove this choice", "Takes the choice out. The last one leaves a page of text that goes where it went. Ctrl+Z puts it back.", () => Reorder(index, i => i == o ? null : i > o ? i - 1 : i, c => CardEdits.RemoveOption(c, index, o))));
        row.Children.Add(tools);
        return row;
    }

    // a choice's ways out: those written, and always the one it goes on by (so a choice with none yet can be given one)
    private static IReadOnlyList<PageExit> WaysOfOption(ModOption option)
    {
        List<PageExit> ways = option.Exits.Any(e => e.Field == "next") ? [.. option.Exits] : [new PageExit("next", option.Index, new PageTarget(TargetKind.Missing)), .. option.Exits];
        AddNoShip(ways, option.Json["do"], option.Index);
        return ways;
    }

    // where the card goes on when no ship sails: asked for wherever the party sails, as the mod check does
    private static void AddNoShip(List<PageExit> ways, System.Text.Json.Nodes.JsonNode? effects, int? option)
    {
        if (CardPhrases.Sails(effects) && ways.All(e => e.Field != "otherwise"))
        {
            ways.Add(new PageExit("otherwise", option, new PageTarget(TargetKind.Missing)));
        }
    }

    /// <summary>
    /// The handle a choice is dragged by (drag to reorder): pressed, the choice follows the pointer up or down the list, the place it
    /// would go marked; let go, it moves there (one step of the history).
    /// </summary>
    private static Control Grip(StackPanel list, List<Border> cards, int option, Action<int> moveTo)
    {
        var grip = new Border
        {
            Background = Brushes.Transparent,
            Padding = new Thickness(2, 0, 8, 0),
            Cursor = new Avalonia.Input.Cursor(Avalonia.Input.StandardCursorType.SizeNorthSouth),
            Child = new TextBlock { Text = "⠿", FontSize = 16, Foreground = B(WorkshopTheme.Helper), VerticalAlignment = VerticalAlignment.Center },
        };
        ToolTip.SetTip(grip, "Drag up or down to move the choice: the order the player sees them in.");
        var dragging = false;
        // the choice the pointer is over (the list's cards are the choices')
        int At(Avalonia.Input.PointerEventArgs e)
        {
            var y = e.GetPosition(list).Y;
            for (var i = 0; i < cards.Count; i++)
            {
                if (y < cards[i].Bounds.Bottom)
                {
                    return i;
                }
            }
            return cards.Count - 1;
        }
        void Mark(int over)
        {
            for (var i = 0; i < cards.Count; i++)
            {
                cards[i].BorderBrush = B(i == over && over != option ? WorkshopTheme.Accent : WorkshopTheme.Line2);
                cards[i].BorderThickness = new Thickness(i == over && over != option ? 2 : 1);
            }
        }
        grip.PointerPressed += (_, e) =>
        {
            dragging = true;
            e.Pointer.Capture(grip);
            Mark(option);
            e.Handled = true;
        };
        grip.PointerMoved += (_, e) =>
        {
            if (dragging)
            {
                Mark(At(e));
            }
        };
        grip.PointerReleased += (_, e) =>
        {
            if (!dragging)
            {
                return;
            }
            dragging = false;
            e.Pointer.Capture(null);
            var to = At(e);
            Mark(-1);
            if (to != option)
            {
                Dispatch(() => moveTo(to));
            }
        };
        return grip;
    }

    // ---- where a page leads (a page that is not a menu) ----

    // where the page itself leads (not its choices): "Then goes to", "If passed, goes to" …
    private Control WaysOut(ModPage page)
    {
        var list = new StackPanel { Spacing = 6 };
        foreach (var exit in WaysOfPage(page).Where(e => e.Field != "ifNoRoom"))
        {
            list.Children.Add(Way(page.Index, null, exit, page.Kind));
        }
        if (page.Kind == PageKind.Text)
        {
            var add = Small("+ Add a choice", "Turns the page into a page with choices: its way on becomes the first choice's, to add more after it.", () =>
            {
                var index = page.Index;
                if (Edit(c => CardEdits.AddOption(c, index)) is null)
                {
                    _openChoices.Add(ChoiceKey(Current?.Pages.ElementAtOrDefault(index)?.Id ?? page.Id, 0));
                    Refresh();
                }
            });
            add.Foreground = B(WorkshopTheme.Accent);
            add.HorizontalAlignment = HorizontalAlignment.Left;
            list.Children.Add(add);
        }
        return Section("Where it leads", list);
    }

    // the ways a page has: those written, a text page's way on (and a battle's or a dungeon's four) even when not yet written
    private static IReadOnlyList<PageExit> WaysOfPage(ModPage page)
    {
        var ways = page.Exits.ToList();
        if (page.Kind == PageKind.Text && ways.All(e => e.Field != "next"))
        {
            ways.Insert(0, new PageExit("next", null, new PageTarget(TargetKind.Missing)));
        }
        AddNoShip(ways, page.Effects, null);
        if (page.Kind is PageKind.Battle or PageKind.Dungeon)
        {
            foreach (var field in new[] { "won", "fled", "beaten", "surrendered" })
            {
                if (ways.All(e => e.Field != field))
                {
                    ways.Add(new PageExit(field, null, new PageTarget(TargetKind.Missing)));
                }
            }
            ways = [.. ways.OrderBy(e => Array.IndexOf(["won", "fled", "beaten", "surrendered"], e.Field))];
        }
        return ways;
    }

    /// <summary>
    /// Under the effects of a page or a choice that gives an item (or pays a reward with one): where a party with no room for it
    /// goes, with a button that makes a page for it; null when nothing is given. Not set, the game goes on as if it had been given.
    /// </summary>
    private Control? NoRoomWay(ModPage page, int? option)
    {
        var index = page.Index;
        var exits = option is int o ? page.Options[o].Exits : page.Exits;
        var written = exits.FirstOrDefault(e => e.Field == "ifNoRoom");
        var gives = CardPhrases.NeedsRoom(PartOf(page, option, "do"), _names.Quests);
        if (written is null && !gives)
        {
            return null;
        }
        var way = Way(index, option, written ?? new PageExit("ifNoRoom", option, new PageTarget(TargetKind.Missing)), page.Kind);
        var row = new DockPanel();
        if (written is null)
        {
            row.Children.Add(Right(Small("+ Make a new page", "Makes a page for a party with every pack full, to say what happens to the item, and leads there.",
                () => LeadToNewPage(index, option, "ifNoRoom"))));
        }
        else
        {
            row.Children.Add(Right(Small("✕", "Takes this way out: with no room the item is not given, and the card goes on as usual. The page it led to stays.",
                () => SetPart(page, option, "ifNoRoom", null, "No way for a party with no room, "))));
        }
        row.Children.Add(way);
        // the reward's item taken out on the quest's form leaves the way behind, which the game refuses
        if (!gives && !(option is not null && CardPhrases.NeedsRoom(page.Effects, _names.Quests)))
        {
            return new StackPanel { Spacing = 2, Children = { row, Words("No item is given here any more, and nobody joins: take this way out with ✕, or the game refuses the card.", 12.5, WorkshopTheme.Warn) } };
        }
        return row;
    }

    // a place a way leads, in plain words: a page of this card by its title, else where it goes
    private string TargetWords(PageTarget target) => target.Kind == TargetKind.Page
        ? $"the page “{StoryBoard.TitleOf(target.Page)}”"
        : CardWords.Target(target, _project.ModCardList.Select(c => c.Number).ToList());

    // one way out: its words, a button with where it leads that opens the picker, the picker under it when open
    private Control Way(int page, int? option, PageExit exit, PageKind kind)
    {
        var unset = exit.Target.Kind == TargetKind.Missing;
        var sails = CardPhrases.Sails(option is int o ? Current?.Pages.ElementAtOrDefault(page)?.Options.ElementAtOrDefault(o)?.Json["do"] : Current?.Pages.ElementAtOrDefault(page)?.Effects);
        // a way that need not be written: what the game does instead
        var instead = !unset ? null
            : kind is PageKind.Battle or PageKind.Dungeon && exit.Field is "fled" or "surrendered" ? "same as beaten (change)"
            : exit.Field == "ifNoRoom" ? "go on as usual (change)"
            : exit.Field == "next" && sails ? "the harbour's wharf (change)" : null;
        var words = instead is not null && exit.Field == "ifNoRoom" ? "If the party has no room:"
            : sails && exit.Field == "next" ? "In the land it comes to, shows"
            : sails && exit.Field == "otherwise" ? "If no ship sails, leads to" : CardWords.Leads(exit, kind);
        var target = WorkshopTheme.Outline(new TextBlock { Text = instead ?? "→ " + TargetWords(exit.Target), FontSize = 13 });
        target.Padding = new Thickness(10, 3);
        if (unset && instead is null)
        {
            target.BorderBrush = B(WorkshopTheme.Bad);
        }
        target.Click += (_, _) => Pick(page, option, exit.Field);
        Tips.Set(target, "Where it leads now. Click to choose another: a page of this card, back where the party came from, the map, a place, another card of the mod or one of the game's.");
        var row = new StackPanel { Spacing = 4 };
        row.Children.Add(new WrapPanel
        {
            Orientation = Orientation.Horizontal,
            Children = { new TextBlock { Text = words, FontSize = 13, Foreground = B(WorkshopTheme.Muted), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 8, 4) }, target },
        });
        if (Picking == (page, option, exit.Field))
        {
            row.Children.Add(Picker(page));
        }
        return row;
    }

    /// <summary>The words of the picker's ready-made way into the city.</summary>
    internal const string IntoTheCityWords = "into the city (the gate, by day or at night)";

    /// <summary>Makes the way the picker is open for lead into the city (<see cref="CardEdits.LeadIntoTheCity"/>); returns why it was refused, or null.</summary>
    internal string? LeadIntoTheCity()
    {
        if (Picking is not { } p)
        {
            return "No way is being picked.";
        }
        Picking = null;
        return Edit(c => CardEdits.LeadIntoTheCity(c, p.Page, p.Option, p.Field));
    }

    // the list a way's target is picked from, in plain words: a page of this card, or out of the card
    private Control Picker(int from)
    {
        var card = Current!;
        var panel = new StackPanel { Spacing = 6 };
        panel.Children.Add(new TextBlock { Text = "Where should it lead?", FontSize = 13.5, FontWeight = FontWeight.SemiBold });
        WrapPanel Group(string title)
        {
            panel.Children.Add(Label(title));
            var wrap = new WrapPanel { Orientation = Orientation.Horizontal };
            panel.Children.Add(wrap);
            return wrap;
        }
        void Choice(WrapPanel wrap, string words, PageTarget target, string tip)
        {
            var button = WorkshopTheme.Ghost(new TextBlock { Text = words, FontSize = 13 });
            button.Padding = new Thickness(8, 3);
            button.Margin = new Thickness(0, 0, 4, 4);
            button.Background = B(WorkshopTheme.Surface);
            button.Click += (_, _) => Choose(target);
            wrap.Children.Add(Tips.Set(button, tip));
        }
        var pages = Group("A page of this card (or drag the handle on the board)");
        var fresh = WorkshopTheme.Ghost(new TextBlock { Text = "+ a new page", FontSize = 13, Foreground = B(WorkshopTheme.Accent) });
        fresh.Padding = new Thickness(8, 3);
        fresh.Margin = new Thickness(0, 0, 4, 4);
        fresh.Background = B(WorkshopTheme.Surface);
        fresh.Click += (_, _) =>
        {
            if (Picking is { } way)
            {
                LeadToNewPage(way.Page, way.Option, way.Field);
            }
        };
        pages.Children.Add(Tips.Set(fresh, "Makes a new page of text, leads there and opens it."));
        foreach (var page in card.Pages.Where(p => p.Index != from))
        {
            Choice(pages, $"“{StoryBoard.TitleOf(page.Id)}”", new PageTarget(TargetKind.Page, page.Id), $"Makes it lead to the page “{StoryBoard.TitleOf(page.Id)}” of this card.");
        }
        var leave = Group("Out of the card");
        // the usual end of a card shown on arrival; it takes an "if" page of its own, so it is no plain target
        var city = WorkshopTheme.Ghost(new TextBlock { Text = IntoTheCityWords, FontSize = 13 });
        city.Padding = new Thickness(8, 3);
        city.Margin = new Thickness(0, 0, 4, 4);
        city.Background = B(WorkshopTheme.Surface);
        city.Click += (_, _) => LeadIntoTheCity();
        leave.Children.Add(Tips.Set(city, "The party goes on into the city it stands before: the game's gate by day, its shut gate by night. Use it to end a card that is shown when the party arrives. It adds a small page that asks the hour, once for the whole card."));
        Choice(leave, "back where the party came from", PageTarget.Previous, "Makes it leave the card for the card or place the party came from.");
        Choice(leave, "the card the place itself shows", new PageTarget(TargetKind.Arrival),
            "Makes it go on to the card the place would have shown the party on arriving. Use it to end a card shown on coming to a place of a map.");
        foreach (var (number, words) in CardWords.KnownGameCards)
        {
            Choice(leave, $"{words} ({Num(number)})", new PageTarget(TargetKind.Card, Card: number), $"Makes it leave the card for the game's card {Num(number)}, {words}.");
        }
        if (card.Overrides)
        {
            Choice(leave, "the game's own card under this one", new PageTarget(TargetKind.Original), "Makes it go on as the game's own card this card replaces would.");
        }
        var others = _project.ModCardList.Where(c => c.Number != card.Number).ToList();
        if (others.Count > 0)
        {
            var mod = Group("Another card of this mod");
            foreach (var other in others)
            {
                Choice(mod, $"card {Num(other.Number)}, {other.Display(22)}", new PageTarget(TargetKind.Card, Card: other.Number), $"Makes it leave this card for card {Num(other.Number)} of the mod ({other.FirstWords(40)}).");
            }
        }
        panel.Children.Add(Label("Any of the game's cards, by number"));
        var byNumber = new NumericUpDown { Minimum = 0, Maximum = CardWords.FirstNewCard - 1, Increment = 1, FormatString = "0", Width = 100, ShowButtonSpinner = false, Watermark = "0 to 365" };
        ToolTip.SetTip(byNumber, "The number of one of the game's cards, 0 to 365 (the travel map is 12, the end of the game 98).");
        var go = WorkshopTheme.Ghost(new TextBlock { Text = "Lead there", FontSize = 13 });
        go.Click += (_, _) =>
        {
            if (byNumber.Value is decimal d)
            {
                Choose(new PageTarget(TargetKind.Card, Card: (int)d));
            }
        };
        Tips.Set(go, "Makes it lead to the game's card of the number in the box.");
        var cancel = WorkshopTheme.Ghost(new TextBlock { Text = "Cancel", FontSize = 13 });
        cancel.Click += (_, _) =>
        {
            Picking = null;
            Refresh();
        };
        Tips.Set(cancel, "Closes the list; where it leads stays as it was.");
        panel.Children.Add(new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6, Children = { byNumber, go, cancel } });
        return new Border
        {
            Background = B(WorkshopTheme.Surface),
            BorderBrush = B(WorkshopTheme.Accent),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(12, 10),
            Child = panel,
        };
    }

    // make it the first page, take it out, try the game from it
    private Control PageTools(ModCard card, ModPage page)
    {
        var index = page.Index;
        var start = Small(page.Index == 0 ? "The card starts here" : "Start the card here",
            page.Index == 0 ? "This is the card's first page: the party is shown it first."
                : "Makes this page the card's first: the party is shown it first, and the green Start marker moves to it. No way out of any page changes.",
            () => Edit(c => CardEdits.MakeFirst(c, index)), page.Index != 0);
        var remove = Small("Remove this page", "Takes the page out of the card. Refused while another page or choice leads to it. Ctrl+Z puts it back.",
            () => Edit(c => CardEdits.RemovePage(c, index)), card.Pages.Count > 1);
        var tryHere = WorkshopTheme.Outline(WorkshopTheme.IconText("play", _trying ? "Close the Try" : "Try from this page…", 14));
        tryHere.Click += (_, _) =>
        {
            _trying = !_trying;
            Refresh();
        };
        Tips.Set(tryHere, "Starts the game on this card at this page, with the mod's state, its quests, the place and what the party carries as you choose (the pages and cards before are skipped).");
        return new StackPanel
        {
            Spacing = 8,
            Children = { new WrapPanel { Orientation = Orientation.Horizontal, Children = { Spaced(start), Spaced(remove) } }, tryHere },
        };
    }
}
