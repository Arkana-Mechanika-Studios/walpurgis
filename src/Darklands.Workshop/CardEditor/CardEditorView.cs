using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;
using Darklands.Cards;
using Darklands.Workshop.RecordsPage;
using Darklands.Workshop.Shell;
using static Darklands.Workshop.CardsPage.CardsUi;

namespace Darklands.Workshop.CardEditor;

/// <summary>
/// The card editor, the mod's Story › Cards (WORKSHOP-1 steps 1 and 2; the review's §4.4 and mock-up 06), in three columns: the
/// mod's cards (each with how the party comes to it and its first words; New card, Copy from the game's cards), the card chosen
/// (its name, picture, the card saved games record in its place said in a sentence, where the game shows it, and its pages as a
/// graph, as all their texts, or as written in mod.json), and the form of the page chosen (its text with the $-words explained and
/// the page drawn as the game draws it; its options; where each way leads, picked from a list or dragged in the graph; what it asks
/// and does as phrases: CARDS-1 to CARDS-3), and "Try from this page" (step 4). Every change is one step of the mod's undo history
/// (Ctrl+Z) and is written into mod.json by Save, the rest of the file kept as written; the boxes moved in the graph are kept
/// beside it (EditorLayout). The game's own check of the cards runs as they change: its problems are marked on the card, the page
/// and the graph.
/// </summary>
// Not in the original: the Workshop's card editor.
internal sealed partial class CardEditorView : UserControl
{
    private readonly RecordsProject _project;
    private readonly Func<bool> _developer;
    private readonly CardPreview _preview;
    private readonly ContentControl _list = new();
    private readonly ContentControl _middle = new();
    // (its margin, not the scroll's padding: a padding left the form 36 wider than the column, its right edge cut)
    private readonly ContentControl _form = new() { Margin = new Thickness(18, 16) };
    private int? _card;
    private string? _page;
    private string _mode = PagesMode;
    private string? _refused;
    private IReadOnlyList<CardProblem> _problems = [];

    /// <summary>The middle column's ways to show a card: its graph of pages, all its texts, or as written in mod.json.</summary>
    public const string PagesMode = "pages", TextsMode = "texts", JsonMode = "json";

    /// <summary>The editor of <paramref name="project"/>'s cards; <paramref name="developer"/> says whether developer mode is on.</summary>
    public CardEditorView(RecordsProject project, string gameFolder, Func<bool> developer)
    {
        _project = project;
        _developer = developer;
        _preview = new CardPreview(gameFolder);
        var left = new Border
        {
            Background = B(WorkshopTheme.Side),
            BorderBrush = B(WorkshopTheme.Line),
            BorderThickness = new Thickness(0, 0, 1, 0),
            Child = _list,
        };
        var right = new Border
        {
            BorderBrush = B(WorkshopTheme.Line),
            BorderThickness = new Thickness(1, 0, 0, 0),
            Child = new ScrollViewer { Content = _form },
        };
        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("290,*,470") };
        Grid.SetColumn(_middle, 1);
        Grid.SetColumn(right, 2);
        grid.Children.Add(left);
        grid.Children.Add(_middle);
        grid.Children.Add(right);
        Content = grid;
        _card = project.ModCardList.FirstOrDefault()?.Number;
        _page = _card is int n ? project.ModCardOf(n)?.Pages.FirstOrDefault()?.Id : null;
        Refresh();
    }

    /// <summary>Raised after each change to the mod's cards (the shell's counts, marks and Undo follow).</summary>
    public event Action? Changed;

    /// <summary>Raised by "Copy from the game's cards…" (the shell shows the game's cards with "Copy into my mod").</summary>
    public event Action? CopyFromGame;

    /// <summary>The mod whose cards these are.</summary>
    internal RecordsProject Project => _project;

    /// <summary>The card shown, or null (the tests).</summary>
    internal int? CardShown => _card;

    /// <summary>The page shown in the form, or null (the tests).</summary>
    internal string? PageShown => _page;

    /// <summary>The middle column's way of showing the card (the tests).</summary>
    internal string Mode => _mode;

    /// <summary>The last edit refused, in words, or null (shown over the form).</summary>
    internal string? Refused => _refused;

    /// <summary>The game's check of the cards as they stand (the tests).</summary>
    internal IReadOnlyList<CardProblem> Problems => _problems;

    /// <summary>The way being picked for, or null (the tests: the target picker is open).</summary>
    internal (int Page, int? Option, string Field)? Picking { get; private set; }

    // ---- what the tests and the shell do ----

    /// <summary>Shows card <paramref name="number"/> (its first page, or <paramref name="page"/>).</summary>
    internal void Show(int number, string? page = null)
    {
        if (_project.ModCardOf(number) is not { } card)
        {
            return;
        }
        _card = number;
        _page = page is not null && card.Page(page) is not null ? page : card.Pages.FirstOrDefault()?.Id;
        Picking = null;
        _refused = null;
        Refresh();
    }

    /// <summary>Opens page <paramref name="id"/> of the card shown in the form.</summary>
    internal void ShowPage(string id)
    {
        _page = id;
        Picking = null;
        _refused = null;
        Refresh();
    }

    /// <summary>Shows the card as its graph of pages, all its texts, or as written (<see cref="PagesMode"/> …).</summary>
    internal void ShowMode(string mode)
    {
        _mode = mode;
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
        return Edit(c => CardEdits.SetTarget(c, p.Page, p.Option, p.Field, target));
    }

    /// <summary>Applies an edit to the card shown (<see cref="CardEdits"/>): one step of the undo history. Returns why it was refused, or null.</summary>
    internal string? Edit(Func<JsonObject, CardEdit> edit, bool quiet = false, Func<JsonObject, (string Box, double X, double Y)?>? place = null)
    {
        if (_card is not int number)
        {
            return "No card is shown.";
        }
        var pageIndex = Current?.Page(_page ?? "")?.Index;
        _refused = _project.EditCard(number, edit, place);
        // a renamed or moved page stays the page shown
        if (_refused is null && _project.ModCardOf(number) is { } card && (_page is null || card.Page(_page) is null))
        {
            _page = pageIndex is int i && i < card.Pages.Count ? card.Pages[i].Id : card.Pages.FirstOrDefault()?.Id;
        }
        Changed?.Invoke();
        if (quiet && _refused is null)
        {
            // a text typed: the form stays as it is (the box keeps the focus), the rest follows
            RefreshAround();
        }
        else
        {
            Refresh();
        }
        return _refused;
    }

    /// <summary>
    /// Adds a new card on the first free number (none of this mod's, nor of the mods beside it): one page that leads back where the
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
    internal string? AddCopy(JsonObject card, string label)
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
            _page = _card is int n ? _project.ModCardOf(n)?.Pages.FirstOrDefault()?.Id : null;
        }
        Changed?.Invoke();
        Refresh();
        return _refused;
    }

    // ---- drawing ----

    // the card shown, as the project holds it now
    private ModCard? Current => _card is int n ? _project.ModCardOf(n) : null;

    /// <summary>Draws the three columns again for the cards as they stand (a change, an undo, a save).</summary>
    internal void Refresh()
    {
        if (Current is null)
        {
            _card = _project.ModCardList.FirstOrDefault()?.Number;
            _page = null;
        }
        if (Current is { } card && (_page is null || card.Page(_page) is null))
        {
            _page = card.Pages.FirstOrDefault()?.Id;
        }
        _problems = _project.CheckCards();
        _names = _project.PhraseNames();
        _list.Content = CardList();
        _middle.Content = Middle();
        _form.Content = PageForm();
    }

    // the list and the middle again, the form as it is (a text being typed keeps its box)
    private void RefreshAround()
    {
        _problems = _project.CheckCards();
        _list.Content = CardList();
        _middle.Content = Middle();
        RefreshPreview();
    }

    // the mod's cards: each with its number and name, how the party comes to it, its first words and its worst problem
    private Control CardList()
    {
        var manifest = _project.Manifest();
        var cards = _project.ModCardList;
        var rows = new StackPanel { Spacing = 2 };
        foreach (var card in cards)
        {
            var shown = card.Number == _card;
            var head = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6 };
            head.Children.Add(new TextBlock { Text = "Card " + Num(card.Number), FontSize = 14, FontWeight = FontWeight.SemiBold });
            head.Children.Add(new TextBlock { Text = _developer() ? $"0x{card.Number:X} · {card.Name}" : card.Name, FontSize = 12.5, Foreground = B(WorkshopTheme.Helper), VerticalAlignment = VerticalAlignment.Center });
            if (_problems.Any(p => p.Card == card.Number))
            {
                head.Children.Add(ShellUi.LevelMark(MessageLevel.Mistake, 13));
            }
            var row = new Button
            {
                Background = shown ? B(WorkshopTheme.AccentSoft) : Brushes.Transparent,
                BorderThickness = new Thickness(0),
                CornerRadius = new CornerRadius(6),
                Padding = new Thickness(10, 7),
                HorizontalAlignment = HorizontalAlignment.Stretch,
                HorizontalContentAlignment = HorizontalAlignment.Stretch,
                Content = new StackPanel
                {
                    Spacing = 2,
                    Children =
                    {
                        head,
                        Words(ModCards.HowReached(manifest, cards, card.Number), 12.5, WorkshopTheme.Muted),
                        new TextBlock { Text = card.Display(42), FontSize = 12.5, Foreground = B(card.Title is null ? WorkshopTheme.Helper : WorkshopTheme.Text), TextTrimming = TextTrimming.CharacterEllipsis },
                    },
                },
            };
            var number = card.Number;
            row.Click += (_, _) => Show(number);
            rows.Children.Add(Tips.Set(row, $"Shows card {Num(number)}: its pages as a graph, and the form of the page you pick."));
        }
        if (cards.Count == 0)
        {
            rows.Children.Add(Words("The mod has no cards yet. A card is a story page the game shows: start a new one, or copy the shape of one of the game's.", 13, WorkshopTheme.Muted));
        }
        var add = WorkshopTheme.Primary(WorkshopTheme.IconText("plus", "New card", 14));
        add.Click += (_, _) => NewCard();
        Tips.Set(add, $"Adds a new card to the mod, number {Num(_project.FreeCardNumber())}: the first number from 366 up that neither this mod nor the mods beside it use (the game's own cards are 0 to 365). It starts with one page that leads back where the party came from.");
        var copy = WorkshopTheme.Outline(WorkshopTheme.IconText("cards", "Copy from the game's cards…", 14));
        copy.Click += (_, _) => CopyFromGame?.Invoke();
        Tips.Set(copy, "Shows the game's own cards, each in plain words, to copy the shape of one into the mod: its pages and options, with texts of your own to write. The game's texts are never copied.");
        return new DockPanel
        {
            Margin = new Thickness(12, 14),
            Children =
            {
                Top(new StackPanel
                {
                    Spacing = 8,
                    Margin = new Thickness(0, 0, 0, 12),
                    Children =
                    {
                        new TextBlock { Text = "Cards", FontSize = 20, FontWeight = FontWeight.SemiBold },
                        Words($"The story pages the mod adds: {Num(cards.Count)} card{(cards.Count == 1 ? "" : "s")}.", 13, WorkshopTheme.Muted),
                        add,
                        copy,
                    },
                }),
                new ScrollViewer { Content = rows },
            },
        };
    }

    private static Control Top(Control control)
    {
        DockPanel.SetDock(control, Dock.Top);
        return control;
    }

    // the card chosen: its head (name, picture, saved games, where the game shows it, its problems), the switch, its pages
    private Control Middle()
    {
        if (Current is not { } card)
        {
            return new Border
            {
                Margin = new Thickness(28),
                Child = ShellUi.Explained("No card chosen.", "Pick a card at the left, or start a new one with New card."),
            };
        }
        var head = new StackPanel { Spacing = 8, Margin = new Thickness(22, 16, 22, 10) };
        var title = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10 };
        title.Children.Add(new TextBlock { Text = "Card " + Num(card.Number), FontSize = 22, FontWeight = FontWeight.SemiBold });
        if (card.Overrides)
        {
            title.Children.Add(ShellUi.Pill("replaces the game's card", WorkshopTheme.Warn));
        }
        var remove = WorkshopTheme.Ghost(WorkshopTheme.IconText("x", "Remove this card", 14));
        remove.Click += (_, _) => RemoveCard();
        Tips.Set(remove, "Takes this card out of the mod. Refused while a line at a place, an encounter or another card leads to it. Ctrl+Z puts it back.");
        // the heading takes the room the button leaves, cut rather than drawn under it in a narrow window
        title.ClipToBounds = true;
        Grid.SetColumn(remove, 1);
        remove.VerticalAlignment = VerticalAlignment.Center;
        var titleRow = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), Children = { title, remove } };
        head.Children.Add(titleRow);
        head.Children.Add(TitleField(card));
        head.Children.Add(CardFields(card));
        head.Children.Add(Words(CardWords.SavesAsSentence(card.SavesAs), 13, WorkshopTheme.Muted));
        // where the game shows it: its lines on the menus and its encounters, each to change here (step 4), and the cards that lead to it
        head.Children.Add(WhereShown(card));
        // the card's own problems (those of a page are on its box and in its form)
        foreach (var problem in _problems.Where(p => p.Card == card.Number && p.Page is null))
        {
            head.Children.Add(ProblemLine(problem.Text, MessageLevel.Mistake));
        }
        head.Children.Add(ModeSwitch());
        var body = _mode switch
        {
            TextsMode => TextsView(card),
            JsonMode => JsonView(card),
            _ => Graph(card),
        };
        var dock = new DockPanel();
        DockPanel.SetDock(head, Dock.Top);
        dock.Children.Add(head);
        dock.Children.Add(new Border { Margin = new Thickness(22, 0, 22, 16), Child = body });
        return dock;
    }

    private static Control Right(Control control)
    {
        DockPanel.SetDock(control, Dock.Right);
        return control;
    }

    // the name, the picture and the card saved games record
    private Control CardFields(ModCard card)
    {
        var name = new TextBox { Text = card.NameWritten ? card.Name : "", Watermark = card.Name, Width = 130, FontFamily = Mono };
        ToolTip.SetTip(name, "The card's name in the game's texts and in saved games: 1 to 12 letters, digits or signs without spaces, none of the game's cards' names. Empty: " + card.Name + ". Press Enter.");
        void Rename()
        {
            var text = name.Text?.Trim() ?? "";
            if (text.Length > 0 && text != card.Name)
            {
                Edit(c => CardEdits.SetName(c, text));
            }
        }
        name.KeyDown += (_, e) =>
        {
            if (e.Key == Avalonia.Input.Key.Enter)
            {
                Rename();
            }
        };
        name.LostFocus += (_, _) => Rename();
        return new WrapPanel
        {
            Orientation = Orientation.Horizontal,
            Children =
            {
                Field("Name", name, "The name the game files the card's texts under."),
                Field("Picture", PictureChoice(card), "The picture behind the card's text: one of the game's, or one of the mod's own (Media › Pictures)."),
                Field("Saved games record it as", SavesAsChoice(card), CardWords.SavesAsWhy),
            },
        };
    }

    private static Control Field(string label, Control value, string help) => new StackPanel
    {
        Spacing = 3,
        Margin = new Thickness(0, 0, 18, 4),
        Children =
        {
            new StackPanel { Orientation = Orientation.Horizontal, Spacing = 4, Children = { Label(label), ShellUi.HelpMark(help) } },
            value,
        },
    };

    // the card's picture: none, the mod's own pictures, or a game picture by its number
    private Control PictureChoice(ModCard card)
    {
        var items = new List<(string Words, JsonNode? Value)> { ("none (a blank card)", null) };
        var pictures = Path.Combine(_project.Folder, "pictures");
        if (Directory.Exists(pictures))
        {
            foreach (var file in Directory.GetFiles(pictures, "*.png").Order(StringComparer.OrdinalIgnoreCase))
            {
                var name = Path.GetFileName(file);
                items.Add(($"the mod's {name}", JsonValue.Create($"mod:{_project.Id}/pictures/{name}")));
            }
        }
        var current = card.Json["picture"];
        if (current is JsonValue v && v.TryGetValue<int>(out var number))
        {
            items.Add((GamePictureWords(number), JsonValue.Create(number)));
        }
        else if (current is not null && !items.Any(i => JsonNode.DeepEquals(i.Value, current)))
        {
            items.Add((CardWords.Plain(current), current.DeepClone()));
        }
        var box = new ComboBox { Width = 230, ItemsSource = items.Select(i => i.Words).ToList() };
        box.SelectedIndex = Math.Max(0, items.FindIndex(i => JsonNode.DeepEquals(i.Value, current)));
        ToolTip.SetTip(box, "The picture behind the card's text. A game picture by its number is set in the box beside; a picture of the mod is one of its pictures folder.");
        box.SelectionChanged += (_, _) =>
        {
            if (box.SelectedIndex >= 0 && !JsonNode.DeepEquals(items[box.SelectedIndex].Value, current))
            {
                var chosen = items[box.SelectedIndex].Value;
                Dispatch(() => Edit(c => CardEdits.SetPicture(c, chosen?.DeepClone())));
            }
        };
        var game = new NumericUpDown { Minimum = 0, Maximum = PictureNames.All.Length - 1, Increment = 1, FormatString = "0", Width = 90, ShowButtonSpinner = false, Value = current is JsonValue g && g.TryGetValue<int>(out var n) ? n : null, Watermark = "number" };
        ToolTip.SetTip(game, $"One of the game's pictures by its number, 0 to {Num(PictureNames.All.Length - 1)} (the cards' own numbers). Press Enter.");
        game.KeyDown += (_, e) =>
        {
            if (e.Key == Avalonia.Input.Key.Enter && game.Value is decimal d && !JsonNode.DeepEquals(current, JsonValue.Create((int)d)))
            {
                Edit(c => CardEdits.SetPicture(c, JsonValue.Create((int)d)));
            }
        };
        return new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6, Children = { box, game } };
    }

    private string GamePictureWords(int number) => _developer() && number >= 0 && number < PictureNames.All.Length
        ? $"the game's picture {Num(number)} ({PictureNames.All[number]})"
        : $"the game's picture {Num(number)}";

    // the card saved games record: the travel map, the places' cards, or any of the game's by number
    private Control SavesAsChoice(ModCard card)
    {
        var known = CardWords.KnownGameCards.ToList();
        if (card.SavesAs is int s && known.All(k => k.Card != s))
        {
            known.Add((s, CardWords.GameCard(s)));
        }
        var box = new ComboBox { Width = 250, ItemsSource = known.Select(k => $"{Num(k.Card)} · {k.Words}").ToList() };
        box.SelectedIndex = known.FindIndex(k => k.Card == card.SavesAs);
        ToolTip.SetTip(box, "The game's card a saved game names in this card's place. " + CardWords.SavesAsWhy);
        box.SelectionChanged += (_, _) =>
        {
            if (box.SelectedIndex >= 0 && known[box.SelectedIndex].Card != card.SavesAs)
            {
                var chosen = known[box.SelectedIndex].Card;
                Dispatch(() => Edit(c => CardEdits.SetSavesAs(c, chosen)));
            }
        };
        var other = new NumericUpDown { Minimum = 0, Maximum = CardWords.FirstNewCard - 1, Increment = 1, FormatString = "0", Width = 90, ShowButtonSpinner = false, Watermark = "number" };
        ToolTip.SetTip(other, "Any other of the game's cards by its number, 0 to 365 (not 98, the end of the game). Press Enter.");
        other.KeyDown += (_, e) =>
        {
            if (e.Key == Avalonia.Input.Key.Enter && other.Value is decimal d)
            {
                Edit(c => CardEdits.SetSavesAs(c, (int)d));
            }
        };
        return new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6, Children = { box, other } };
    }

    // a choice made in a list: the change after the list has closed (it is drawn again by the change)
    private static void Dispatch(Action action) => Avalonia.Threading.Dispatcher.UIThread.Post(action);

    // Pages · Texts · As written
    private Control ModeSwitch()
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 2, Margin = new Thickness(0, 6, 0, 0) };
        foreach (var (key, words, tip) in new[]
        {
            (PagesMode, "Pages", "Shows the card's pages as a graph: a box per page, a line per way it leads, with its words. Click a page to open it."),
            (TextsMode, "Texts", "Shows every text of the card in order, its pages' and its options', to read them as a whole."),
            (JsonMode, "As written", "Shows the card as it is written in mod.json (with the changes not saved yet), read only."),
        })
        {
            var button = new ToggleButton
            {
                Content = words,
                IsChecked = _mode == key,
                Padding = new Thickness(12, 4),
                CornerRadius = new CornerRadius(6),
                Background = _mode == key ? B(WorkshopTheme.AccentSoft) : Brushes.Transparent,
                BorderThickness = new Thickness(0),
            };
            var chosen = key;
            button.Click += (_, _) => ShowMode(chosen);
            row.Children.Add(Tips.Set(button, tip));
        }
        return row;
    }

    // every text of the card in order: each page's id, text and options
    private Control TextsView(ModCard card)
    {
        var list = new StackPanel { Spacing = 12 };
        foreach (var page in card.Pages)
        {
            var block = new StackPanel { Spacing = 3 };
            block.Children.Add(new TextBlock { Text = $"Page “{page.Id}” · {CardWords.KindShort(page.Kind)}", FontSize = 13, FontWeight = FontWeight.SemiBold, Foreground = B(WorkshopTheme.Accent) });
            if (page.Text is { } text)
            {
                block.Children.Add(Words(text, 13.5));
            }
            else
            {
                block.Children.Add(Words(CardWords.Question(page, _project.NameOf) is { Length: > 0 } q ? "(no text: " + q + ")" : "(no text)", 13, WorkshopTheme.Helper));
            }
            foreach (var option in page.Options)
            {
                block.Children.Add(Words($"  {Num(option.Index + 1)}. {option.Text}", 13.5));
            }
            list.Children.Add(block);
        }
        return new ScrollViewer { Content = list };
    }

    // the card as written in mod.json (the editor's changes in it), read only
    private static Control JsonView(ModCard card) => new TextBox
    {
        Text = card.Json.ToJsonString(new JsonSerializerOptions { WriteIndented = true, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping }),
        IsReadOnly = true,
        AcceptsReturn = true,
        FontFamily = Mono,
        FontSize = 12.5,
        TextWrapping = TextWrapping.NoWrap,
    };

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
}
