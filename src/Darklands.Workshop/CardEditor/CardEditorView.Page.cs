using System.Text.Json;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Darklands.Workshop.Shell;
using static Darklands.Workshop.CardsPage.CardsUi;

namespace Darklands.Workshop.CardEditor;

/// <summary>
/// The card editor's page form (WORKSHOP-1 step 2; the review's §4.4): the page's id, kind and problems; the page drawn as the game
/// draws it; its text with the $-words it uses explained and a way to put one in; what happens when it shows, in words; its
/// options (each line, what it asks and does in words, where it leads, moved or taken out); where the page leads; pages added
/// after it. A way's target is picked from a list that opens under it: a page of the card, back where the party came from, the
/// map, a place's card, another card of the mod or any of the game's cards by number.
/// </summary>
internal sealed partial class CardEditorView
{
    private Image? _previewImage;
    private TextBlock? _previewWords;

    // the form of the page shown
    private Control PageForm()
    {
        _previewImage = null;
        _previewWords = null;
        if (Current is not { } card || _page is null || card.Page(_page) is not { } page)
        {
            return ShellUi.Explained("No page chosen.", "Pick a page in the graph to change its text, its options and where each leads.");
        }
        var form = new StackPanel { Spacing = 12 };
        if (_refused is { } refused)
        {
            form.Children.Add(ProblemLine(refused, MessageLevel.Mistake));
        }
        form.Children.Add(PageHead(card, page));
        form.Children.Add(Words(CardWords.Kind(page.Kind), 13, WorkshopTheme.Muted));
        foreach (var problem in _problems.Where(p => p.Card == card.Number && p.Page == page.Id))
        {
            form.Children.Add(ProblemLine(problem.Text, MessageLevel.Mistake));
        }
        foreach (var warning in Warnings(card, page))
        {
            form.Children.Add(ProblemLine(warning, MessageLevel.Warning));
        }
        var tryHere = WorkshopTheme.Outline(WorkshopTheme.IconText("play", _trying ? "Close the Try" : "Try from this page…", 14));
        tryHere.Click += (_, _) =>
        {
            _trying = !_trying;
            Refresh();
        };
        Tips.Set(tryHere, "Starts the game on this card at this page, with the mod's state, its quests, the place and what the party carries as you choose (the pages and cards before are skipped).");
        form.Children.Add(IdField(page));
        tryHere.HorizontalAlignment = HorizontalAlignment.Left;
        form.Children.Add(tryHere);
        if (_trying)
        {
            form.Children.Add(TryPanel(card, page));
        }
        if (page.ShowsText)
        {
            form.Children.Add(Preview());
            form.Children.Add(TextField(page));
            form.Children.Add(Section("When it shows", EffectsEditor(page, null), "What the page does as it shows, in this order: money, time, items, the members, the mod's state, quests, a sound."));
        }
        else
        {
            form.Children.Add(Section("What it asks", page.Kind switch
            {
                PageKind.Condition => ConditionEditor(page, null),
                PageKind.Test => TestEditor(page, null),
                PageKind.Chance => ChanceEditor(page),
                PageKind.PreviousCard => PreviousCardEditor(page),
                PageKind.Battle => BattleEditor(page),
                _ => Words(CardWords.Question(page, _project.NameOf), 13.5),
            }));
        }
        if (page.Kind == PageKind.Options)
        {
            form.Children.Add(Options(page));
        }
        form.Children.Add(WaysOut(page));
        form.Children.Add(AddPages(page));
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
            said.Add("Nothing leads to this page: the card never shows it. Make a page or an option lead here, or remove it.");
        }
        if (page.Text is CardEdits.PlaceholderText || GameCardCopy.IsPlaceholder(page.Text)
            || page.Options.Any(o => o.Text == CardEdits.PlaceholderOption || GameCardCopy.IsPlaceholder(o.Text)))
        {
            said.Add("Some words are still the editor's placeholders: write your own.");
        }
        return said;
    }

    // "Page “shrine”", its kind, and up, down, remove
    private Control PageHead(ModCard card, ModPage page)
    {
        var title = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        title.Children.Add(new TextBlock { Text = $"Page “{page.Id}”", FontSize = 18, FontWeight = FontWeight.SemiBold });
        title.Children.Add(ShellUi.Pill(CardWords.KindShort(page.Kind), WorkshopTheme.Info));
        if (page.Index == 0)
        {
            title.Children.Add(ShellUi.Pill("the card starts here", WorkshopTheme.Ok));
        }
        var tools = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 2 };
        var index = page.Index;
        tools.Children.Add(Small("↑", "Moves the page up. The first page is where the card starts.", () => Edit(c => CardEdits.MovePage(c, index, -1)), index > 0));
        tools.Children.Add(Small("↓", "Moves the page down. The first page is where the card starts.", () => Edit(c => CardEdits.MovePage(c, index, 1)), index < card.Pages.Count - 1));
        tools.Children.Add(Small("Remove", "Takes the page out of the card. Refused while another page or option leads to it. Ctrl+Z puts it back.", () => Edit(c => CardEdits.RemovePage(c, index)), card.Pages.Count > 1));
        return new DockPanel { Children = { Right(tools), title } };
    }

    // a small text button with its tip, greyed with the same tip when it cannot be used
    private static Button Small(string words, string tip, Action click, bool enabled = true)
    {
        var button = WorkshopTheme.Ghost(new TextBlock { Text = words, FontSize = 13 });
        button.Padding = new Thickness(8, 3);
        button.IsEnabled = enabled;
        button.Click += (_, _) => click();
        return Tips.Set(button, tip);
    }

    // the page's id: the name its ways and its translations use
    private Control IdField(ModPage page)
    {
        var box = new TextBox { Text = page.Id, Width = 220, FontFamily = Mono, HorizontalAlignment = HorizontalAlignment.Left };
        ToolTip.SetTip(box, "The page's id: letters, digits, - and _. The ways that lead here follow a new id, and a translation's keys are made from it. Press Enter.");
        var index = page.Index;
        box.KeyDown += (_, e) =>
        {
            if (e.Key == Avalonia.Input.Key.Enter && box.Text is { } id && id.Trim() != page.Id)
            {
                Edit(c => CardEdits.RenamePage(c, index, id));
            }
        };
        return Section("Id", box, "The page's name in the card: the ways that lead to it name it, and a translation keys its text by it.");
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
        var (image, words) = _preview.Draw(_project.Folder, _project.Id, _project.Manifest(), _project.CardJson, number, _page);
        _previewImage.Source = image is null ? null : Bitmap(image);
        _previewImage.IsVisible = image is not null;
        _previewWords.Text = words;
    }

    // the page's text: the box, the $-words it uses explained, the $-words to put in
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
                // refused (a letter the game cannot show): the box goes back to the text kept; the reason is over the form
                if (Edit(c => CardEdits.SetText(c, index, text), quiet: true) is not null)
                {
                    box.Text = before;
                }
            }
        }
        box.LostFocus += (_, _) => Keep();
        var used = new StackPanel { Spacing = 2 };
        foreach (var word in CardWords.UsedVariables(page.Text ?? ""))
        {
            used.Children.Add(Words(CardWords.Says(word) is { } says
                ? $"{word}: {says} (shown as “{CardWords.WithExamples(word)}” in the preview)."
                : $"{word}: not a word the editor knows; the game may still know it (docs/MODS.md, Texts), else it is shown as written.", 12.5, CardWords.Says(word) is null ? WorkshopTheme.Warn : WorkshopTheme.Muted));
        }
        var put = new WrapPanel { Orientation = Orientation.Horizontal };
        foreach (var (word, says, _) in CardWords.Variables)
        {
            var chip = WorkshopTheme.Ghost(new TextBlock { Text = word, FontFamily = Mono, FontSize = 12 });
            chip.Padding = new Thickness(6, 2);
            chip.Click += (_, _) =>
            {
                var at = Math.Clamp(box.CaretIndex, 0, (box.Text ?? "").Length);
                box.Text = (box.Text ?? "").Insert(at, word);
                box.CaretIndex = at + word.Length;
                Keep();
            };
            put.Children.Add(Tips.Set(chip, $"Puts {word} in the text where the cursor is: the game writes {says} in its place."));
        }
        return Section("Text", new StackPanel { Spacing = 6, Children = { box, used, Label("Put in a $-word (the game fills it in)"), put } });
    }

    // the page's options: each line, what it asks and does, where it leads; moved, taken out, added
    private Control Options(ModPage page)
    {
        var list = new StackPanel { Spacing = 10 };
        var cards = new List<Border>();
        var index = page.Index;
        foreach (var option in page.Options)
        {
            var o = option.Index;
            var line = new TextBox { Text = option.Text, FontSize = 13.5 };
            ToolTip.SetTip(line, "The option's line, as the player reads it in the list. One line. Kept when you leave the box.");
            line.LostFocus += (_, _) =>
            {
                if (line.Text is { } text && text != option.Text)
                {
                    if (Edit(c => CardEdits.SetOptionText(c, index, o, text), quiet: true) is not null)
                    {
                        line.Text = option.Text;
                    }
                }
            };
            var head = new DockPanel();
            var tools = new StackPanel { Orientation = Orientation.Horizontal };
            tools.Children.Add(Small("↑", "Moves the option up: the order the player sees them in.", () => Edit(c => CardEdits.MoveOption(c, index, o, -1)), o > 0));
            tools.Children.Add(Small("↓", "Moves the option down: the order the player sees them in.", () => Edit(c => CardEdits.MoveOption(c, index, o, 1)), o < page.Options.Count - 1));
            tools.Children.Add(Small("Remove", "Takes the option out. The last one leaves a page of text that goes where it went. Ctrl+Z puts it back.", () => Edit(c => CardEdits.RemoveOption(c, index, o))));
            DockPanel.SetDock(tools, Dock.Right);
            head.Children.Add(tools);
            var grip = Grip(list, cards, o, to => Edit(c => CardEdits.MoveOptionTo(c, index, o, to)));
            DockPanel.SetDock(grip, Dock.Left);
            head.Children.Add(grip);
            head.Children.Add(new TextBlock { Text = "Option " + Num(o + 1), FontSize = 13, FontWeight = FontWeight.SemiBold, VerticalAlignment = VerticalAlignment.Center });
            var row = new StackPanel { Spacing = 5, Children = { head, line } };
            // what it asks, what it does, its test: each a phrase (CARDS-1); what it has not yet, a button to add
            var adds = new WrapPanel { Orientation = Orientation.Horizontal };
            if (option.HasCondition)
            {
                row.Children.Add(Label("Shown only"));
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
                adds.Children.Add(Spaced(Small("+ A test", "Adds a test when the option is chosen (a skill or attribute of a member): passed it goes on, failed it goes another way.",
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
            foreach (var exit in option.Exits)
            {
                row.Children.Add(Way(index, o, exit, page.Kind));
            }
            if (adds.Children.Count > 0)
            {
                row.Children.Add(adds);
            }
            var card = new Border
            {
                BorderBrush = B(WorkshopTheme.Line),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(6),
                Padding = new Thickness(10, 8),
                Child = row,
            };
            cards.Add(card);
            list.Children.Add(card);
        }
        var add = WorkshopTheme.Outline(WorkshopTheme.IconText("plus", "Add an option", 14));
        add.Click += (_, _) => Edit(c => CardEdits.AddOption(c, index));
        add.IsEnabled = page.Options.Count < CardEdits.MostOptions;
        Tips.Set(add, $"Adds an option at the end of the list, leading back where the party came from, to change. A page has at most {Num(CardEdits.MostOptions)}.");
        list.Children.Add(add);
        return Section($"Options ({Num(page.Options.Count)})", list, "The lines the player picks from. Each leads somewhere; one with an “if” shows only when it holds, and at least one shows always.");
    }

    // a control with room after it in a row of buttons
    private static Control Spaced(Control control)
    {
        control.Margin = new Thickness(0, 0, 6, 4);
        return control;
    }

    /// <summary>
    /// The handle an option is dragged by (CARDS-3: drag to reorder): pressed, the option follows the pointer up or down the list,
    /// the place it would go marked; let go, it moves there (one step of the history).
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
        ToolTip.SetTip(grip, "Drag up or down to move the option: the order the player sees them in.");
        var dragging = false;
        // the option the pointer is over (the list's first cards are the options')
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
                cards[i].BorderBrush = B(i == over && over != option ? WorkshopTheme.Accent : i == option ? WorkshopTheme.Line2 : WorkshopTheme.Line);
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

    // where the page itself leads (not its options): "Then it goes to", "if so", "won" …
    private Control WaysOut(ModPage page)
    {
        var list = new StackPanel { Spacing = 6 };
        foreach (var exit in page.Exits)
        {
            list.Children.Add(Way(page.Index, null, exit, page.Kind));
        }
        if (page.Kind == PageKind.Text && page.Exits.All(e => e.Field != "next"))
        {
            list.Children.Add(Way(page.Index, null, new PageExit("next", null, new PageTarget(TargetKind.Missing)), page.Kind));
        }
        if (page.Kind == PageKind.Text)
        {
            var add = WorkshopTheme.Outline(WorkshopTheme.IconText("plus", "Add an option", 14));
            var index = page.Index;
            add.Click += (_, _) => Edit(c => CardEdits.AddOption(c, index));
            Tips.Set(add, "Turns the page into a page with options: its way on becomes the first option's, to add more after it.");
            list.Children.Add(add);
        }
        if (list.Children.Count == 0)
        {
            list.Children.Add(Words("The page's ways are its options'.", 13, WorkshopTheme.Helper));
        }
        return Section("Where it leads", list);
    }

    // one way out: its words, a button with where it leads that opens the picker, the picker under it when open
    private Control Way(int page, int? option, PageExit exit, PageKind kind)
    {
        var own = _project.ModCardList.Select(c => c.Number).ToList();
        var words = exit.Field == "next" && option is not null ? "leads to" : exit.Field == "next" && kind == PageKind.Text ? "Then it goes to" : CardWords.Exit(exit with { Option = null }, kind);
        var target = WorkshopTheme.Outline(new TextBlock { Text = "→ " + CardWords.Target(exit.Target, own), FontSize = 13 });
        target.Padding = new Thickness(10, 3);
        if (exit.Target.Kind == TargetKind.Missing)
        {
            target.BorderBrush = B(WorkshopTheme.Bad);
        }
        target.Click += (_, _) => Pick(page, option, exit.Field);
        Tips.Set(target, "Where it leads now. Click to choose another: a page of this card, back where the party came from, the map, a place, another card.");
        var row = new StackPanel { Spacing = 4 };
        row.Children.Add(new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 8,
            Children = { new TextBlock { Text = words, FontSize = 13, Foreground = B(WorkshopTheme.Muted), VerticalAlignment = VerticalAlignment.Center, MinWidth = 70 }, target },
        });
        if (Picking == (page, option, exit.Field))
        {
            row.Children.Add(Picker(page));
        }
        return row;
    }

    // the list a way's target is picked from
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
        var pages = Group("A page of this card");
        foreach (var page in card.Pages.Where(p => p.Index != from))
        {
            Choice(pages, $"“{page.Id}”", new PageTarget(TargetKind.Page, page.Id), $"Makes it lead to page “{page.Id}” of this card.");
        }
        var out_ = Group("Out of the card");
        Choice(out_, "back where the party came from", PageTarget.Previous, "Makes it leave the card for the card or place the party came from (\"previous\").");
        foreach (var (number, words) in CardWords.KnownGameCards)
        {
            Choice(out_, $"{words} ({Num(number)})", new PageTarget(TargetKind.Card, Card: number), $"Makes it leave the card for the game's card {Num(number)}, {words}.");
        }
        if (card.Overrides)
        {
            Choice(out_, "the game's own card under this one", new PageTarget(TargetKind.Original), "Makes it go on as the game's own card this card replaces would (\"original\").");
        }
        var others = _project.ModCardList.Where(c => c.Number != card.Number).ToList();
        if (others.Count > 0)
        {
            var mod = Group("Another card of this mod");
            foreach (var other in others)
            {
                Choice(mod, $"card {Num(other.Number)}", new PageTarget(TargetKind.Card, Card: other.Number), $"Makes it leave this card for card {Num(other.Number)} of the mod ({other.FirstWords(40)}).");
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
            Background = B(WorkshopTheme.Raised),
            BorderBrush = B(WorkshopTheme.Accent),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(12, 10),
            Child = panel,
        };
    }

    // pages added after this one
    private Control AddPages(ModPage page)
    {
        var index = page.Index;
        var text = WorkshopTheme.Outline(WorkshopTheme.IconText("plus", "Add a page of text", 14));
        text.Click += (_, _) => AddPage(index, withOptions: false);
        Tips.Set(text, "Adds a page of text after this one, leading back where the party came from. Make a page or an option lead to it.");
        var options = WorkshopTheme.Outline(WorkshopTheme.IconText("plus", "Add a page with options", 14));
        options.Click += (_, _) => AddPage(index, withOptions: true);
        Tips.Set(options, "Adds a page with one option after this one, to write and add more. Make a page or an option lead to it.");
        return new WrapPanel { Orientation = Orientation.Horizontal, Children = { text, new Border { Width = 8 }, options } };
    }

    /// <summary>Adds a page after page <paramref name="after"/> and opens it; returns why it was refused, or null.</summary>
    internal string? AddPage(int after, bool withOptions)
    {
        var refused = Edit(c => CardEdits.AddPage(c, after, withOptions));
        if (refused is null && Current is { } card && after + 1 < card.Pages.Count)
        {
            ShowPage(card.Pages[after + 1].Id);
        }
        return refused;
    }

    // a part of the form: its heading (and a help mark), then its content
    private static Control Section(string title, Control content, string? help = null)
    {
        var head = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 4, Children = { Label(title) } };
        if (help is not null)
        {
            head.Children.Add(ShellUi.HelpMark(help));
        }
        return new StackPanel { Spacing = 5, Children = { head, content } };
    }
}
