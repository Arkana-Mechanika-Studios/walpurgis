using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Darklands.Workshop.Cards;
using Darklands.Workshop.CardEditor;
using Darklands.Workshop.Shell;
using static Darklands.Workshop.CardsPage.CardsUi;

namespace Darklands.Workshop.CardsPage;

/// <summary>
/// The game's cards in plain words, to copy from (WSUI-7): a list of the game's cards with a search, and the card chosen: what it
/// is, where the game shows it and where it leads, its text blocks and options as the player's own game has them (read from their
/// files and shown here only), and "Copy into my mod", which adds a new card of the mod with the card's shape and placeholder words
/// (<see cref="GameCardCopy"/>). The research details (hex numbers, text file names, source places, statuses) show in developer
/// mode only.
/// </summary>
// Not in the original: the Workshop's card editor.
internal sealed class CopyFromPage
{
    private readonly CardsContext _ctx;
    private readonly Func<bool> _developer;
    private readonly StackPanel _rows = new() { Spacing = 1 };
    private readonly ContentControl _detail = new();
    private readonly TextBox _search = new() { Watermark = "Search: a number, or words (gate, church, robbers)" };
    private int? _shown;

    /// <param name="ctx">The game's card database and its renderer.</param>
    /// <param name="developer">Whether developer mode is on.</param>
    /// <param name="copyInto">Copies a game card into the mod open, returning what it did or why not; null: no mod is open.</param>
    public CopyFromPage(CardsContext ctx, Func<bool> developer, Func<CardRow, (bool Done, string Said)>? copyInto)
    {
        _ctx = ctx;
        _developer = developer;
        CopyInto = copyInto;
        ToolTip.SetTip(_search, "Type a card's number or words of what it is about, to narrow the list.");
        _search.TextChanged += (_, _) => List();
        var left = new DockPanel { Width = 330, Margin = new Thickness(12, 12, 0, 12) };
        DockPanel.SetDock(_search, Dock.Top);
        _search.Margin = new Thickness(0, 0, 8, 8);
        left.Children.Add(_search);
        left.Children.Add(new ScrollViewer { Content = _rows });
        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*") };
        var right = new ScrollViewer { Content = new Border { Padding = new Thickness(22, 16), Child = _detail } };
        Grid.SetColumn(right, 1);
        grid.Children.Add(left);
        grid.Children.Add(right);
        View = grid;
        List();
        Show(ctx.Db.Cards.FirstOrDefault(c => c.Number == 2)?.Number ?? ctx.Db.Cards.FirstOrDefault()?.Number ?? 0);
    }

    /// <summary>The page.</summary>
    public Control View { get; }

    /// <summary>Copies a game card into the mod open; null: no mod is open (the button is greyed and says why).</summary>
    public Func<CardRow, (bool Done, string Said)>? CopyInto { get; set; }

    /// <summary>The card shown (the tests).</summary>
    internal int? Shown => _shown;

    /// <summary>What the last copy said (the tests and the page).</summary>
    internal string? Said { get; private set; }

    /// <summary>Shows the game's card <paramref name="number"/>.</summary>
    public void Show(int number)
    {
        _shown = number;
        _detail.Content = _ctx.Db.Card(number) is { } card ? Detail(card) : None("The game has no card of that number.");
        List();
    }

    /// <summary>"Copy into my mod" on the card shown (the tests); returns what it said.</summary>
    internal string Copy()
    {
        if (CopyInto is null || _shown is not int n || _ctx.Db.Card(n) is not { } card)
        {
            return Said = "Open or make a mod first: a copy goes into the mod open.";
        }
        var (_, said) = CopyInto(card);
        Said = said;
        Show(n);
        return said;
    }

    // the list of the game's cards, narrowed by the search
    private void List()
    {
        _rows.Children.Clear();
        var words = _search.Text?.Trim() ?? "";
        var number = int.TryParse(words, NumberStyles.None, CultureInfo.InvariantCulture, out var n) ? n : -1;
        foreach (var card in _ctx.Db.Cards.OrderBy(c => c.Number))
        {
            var name = CardGraph.Words(card.Class);
            if (words.Length > 0 && card.Number != number && !name.Contains(words, StringComparison.OrdinalIgnoreCase) && !card.Summary.Contains(words, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }
            var shown = card.Number == _shown;
            var row = new Button
            {
                Background = shown ? B(WorkshopTheme.AccentSoft) : Brushes.Transparent,
                BorderThickness = new Thickness(0),
                CornerRadius = new CornerRadius(6),
                Padding = new Thickness(8, 5),
                HorizontalAlignment = HorizontalAlignment.Stretch,
                HorizontalContentAlignment = HorizontalAlignment.Stretch,
                Content = new StackPanel
                {
                    Orientation = Orientation.Horizontal,
                    Spacing = 8,
                    Children =
                    {
                        new TextBlock { Text = _developer() ? $"0x{card.Number:X2}" : N(card.Number), Width = 40, FontWeight = FontWeight.SemiBold, FontSize = 13 },
                        new TextBlock { Text = name, FontSize = 13, TextTrimming = TextTrimming.CharacterEllipsis, MaxWidth = 250 },
                    },
                },
            };
            var number2 = card.Number;
            row.Click += (_, _) => Show(number2);
            _rows.Children.Add(Tips.Set(row, $"Shows the game's card {N(card.Number)}, {name.ToLowerInvariant()}, in plain words, to copy its shape into the mod."));
        }
    }

    // the card chosen in plain words
    private Control Detail(CardRow card)
    {
        var page = new StackPanel { Spacing = 12, MaxWidth = 900, HorizontalAlignment = HorizontalAlignment.Left };
        page.Children.Add(new TextBlock { Text = $"Card {N(card.Number)} · {CardGraph.Words(card.Class)}", FontSize = 22, FontWeight = FontWeight.SemiBold });
        if (card.Summary.Length > 0)
        {
            page.Children.Add(Words(card.Summary, 14));
        }
        page.Children.Add(CopyPanel());
        // where the game shows it, where it leads
        var into = _ctx.Db.Into(card.Number).ToList();
        var outOf = _ctx.Db.OutOf(card.Number).ToList();
        page.Children.Add(Panel("Where the game shows it", Lines(into.Count == 0
            ? ["No card leads here: the game starts it itself (from the map, a place or a timer)."]
            : into.Select(n => $"From card {N(n)}, {Name(n)}."))));
        page.Children.Add(Panel("Where it leads", Lines(outOf.Count == 0
            ? ["To no other card: it ends back where the party came from, or the game goes on by itself."]
            : outOf.Select(n => $"To card {N(n)}, {Name(n)}."))));
        // its texts, from the player's own game
        var blocks = _ctx.Db.BlocksOf(_ctx.Db.OwnFile(card)).OrderBy(b => b.Index).ToList();
        var texts = new StackPanel { Spacing = 10 };
        foreach (var block in blocks)
        {
            var one = new StackPanel { Spacing = 3 };
            one.Children.Add(new TextBlock { Text = $"Text block {N(block.Index)}" + (block.Options.Count > 0 ? $" · {N(block.Options.Count)} options" : ""), FontSize = 12.5, FontWeight = FontWeight.SemiBold, Foreground = B(WorkshopTheme.Accent) });
            one.Children.Add(Words(block.Text, 13.5));
            foreach (var (option, i) in block.Options.Select((o, i) => (o, i)))
            {
                one.Children.Add(Words($"  {N(i + 1)}. {option}", 13.5));
            }
            if (_developer())
            {
                one.Children.Add(Words($"status {block.Status}", 12.5, WorkshopTheme.Helper));
            }
            texts.Children.Add(one);
        }
        if (blocks.Count == 0)
        {
            texts.Children.Add(None("This card shows no text block of its own (it draws a screen of the game, or another card's texts)."));
        }
        page.Children.Add(Panel("Its texts, as your game has them", texts, "read from your game folder, shown here only"));
        if (_developer())
        {
            page.Children.Add(Panel("Research details (developer mode)", Lines(
            [
                $"{card.Label} · class {card.Class}",
                $"status: {CardStatus.Words(card.Status)}",
                $"source: {card.At}",
                $"text files: {string.Join(", ", card.Files)}",
                $"pictures: {string.Join(", ", card.Pictures)}",
            ])));
        }
        return page;
    }

    // "Copy into my mod", what it does, and what the last copy said
    private Control CopyPanel()
    {
        var copy = WorkshopTheme.Primary(WorkshopTheme.IconText("plus", "Copy into my mod", 14));
        copy.IsEnabled = CopyInto is not null;
        copy.Click += (_, _) => Copy();
        Tips.Set(copy, CopyInto is null
            ? "Copies this card's shape into a mod. Open or make a mod first."
            : "Adds a new card to the mod with this card's shape: a page per text block, its options, its picture, saved games recording it as this card. The game's words are not copied: you write your own.");
        var box = new StackPanel { Spacing = 6 };
        box.Children.Add(copy);
        box.Children.Add(Words("The copy takes the card's shape: a page for each of its text blocks, its options, its picture, and saved games record it as this card. Its texts "
            + "are not copied: every page and option starts with words for you to replace. They stay the game's, read from your own game folder, and are shown here only.", 13, WorkshopTheme.Muted));
        if (Said is { } said)
        {
            box.Children.Add(Words(said, 13, WorkshopTheme.Ok));
        }
        return new Border
        {
            BorderBrush = B(WorkshopTheme.Line2),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(14, 10),
            Child = box,
        };
    }

    // a game card's name in words: the editor's for the travel map and the places, else its class in words
    private string Name(int number)
    {
        var words = CardWords.GameCard(number);
        return words.StartsWith("the game's card", StringComparison.Ordinal) && _ctx.Db.Card(number) is { } c ? CardGraph.Words(c.Class).ToLowerInvariant() : words;
    }

    private static StackPanel Lines(IEnumerable<string> lines)
    {
        var panel = new StackPanel { Spacing = 2 };
        foreach (var line in lines)
        {
            panel.Children.Add(Words(line, 13));
        }
        return panel;
    }

    private static string N(int n) => n.ToString(CultureInfo.InvariantCulture);
}
