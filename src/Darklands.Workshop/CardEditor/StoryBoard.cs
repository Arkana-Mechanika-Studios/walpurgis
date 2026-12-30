using System.Globalization;
using Darklands.Simulation.Mods;

namespace Darklands.Workshop.CardEditor;

/// <summary>The sort of a page as its coloured tag on the board says it.</summary>
internal enum BoardKind
{
    /// <summary>A page of text that goes on ("Text").</summary>
    Text,

    /// <summary>A page of text with choices ("Choices").</summary>
    Choices,

    /// <summary>A page that asks something and goes one of two ways ("If…": a condition, or where the party came from).</summary>
    If,

    /// <summary>A skill or attribute test ("Skill test").</summary>
    Test,

    /// <summary>A roll of the dice ("Chance").</summary>
    Chance,

    /// <summary>A fight ("Battle").</summary>
    Battle,

    /// <summary>A castle or a mine to go through ("Dungeon").</summary>
    Dungeon,

    /// <summary>On the story map: a way in (a place of the game's menus, the road) that leads to cards of the mod.</summary>
    Entrance,

    /// <summary>On the story map: a card the mod adds.</summary>
    NewCard,

    /// <summary>On the story map: a card of the game the mod replaces.</summary>
    Replaces,
}

/// <summary>
/// One way out of a page as a row of its box on the storyboard: a choice with its condition in short grey words, "Yes" or "No",
/// "Passed" or "Failed", "Then", "Packs full". The row has its own handle on the box's right edge. Where it leads is either a page
/// of the card (<see cref="LinkTo"/>: the board draws an arrow from the handle to that box) or a way out of the card, which is
/// never drawn but written in the row as a small pill (<see cref="Pill"/>).
/// </summary>
/// <param name="Page">The page's index in the card.</param>
/// <param name="Option">The choice's index, or null for a way out of the page itself.</param>
/// <param name="Field">The key the way is written under in mod.json (<c>next</c>, <c>otherwise</c>, <c>won</c> …).</param>
/// <param name="Label">The row's words.</param>
/// <param name="Condition">A choice's condition in short words, or null.</param>
/// <param name="Target">Where the way leads now.</param>
/// <param name="LinkTo">The key of the box of this card it leads to, or null.</param>
/// <param name="Pill">The words of the pill for a way out of the card (or for a way that leads nowhere), or null.</param>
/// <param name="Broken">The way leads nowhere the game can go: not set yet, or to a page the card does not have.</param>
/// <param name="Implied">The way is not written, and the game takes another one in its place (a battle's "fled" is "beaten", a party with no room goes on as usual).</param>
/// <param name="Sub">The row is a second way out of a choice (its test failed, no room for an item), drawn indented under it.</param>
internal sealed record BoardRow(int Page, int? Option, string Field, string Label, string? Condition, PageTarget Target, string? LinkTo, string? Pill, bool Broken, bool Implied, bool Sub);

/// <summary>
/// A page as a box of the storyboard: its key (<c>page:shrine</c>, the key its place is kept under in the layout file), its tag, its
/// title and whole text, one row per way out, and where it is drawn, with the size the board reserves for it. On the story map a box
/// is a card or a way in, and <paramref name="Picture"/> is the card's small picture (a control the view draws), or null.
/// </summary>
internal sealed record BoardBox(string Key, string Id, int Page, BoardKind Kind, string Tag, string Title, string? Text, string? Question,
    IReadOnlyList<BoardRow> Rows, double X, double Y, double Width, double Height, bool Placed, object? Picture = null)
{
    /// <summary>The box where the card starts (its first page).</summary>
    public bool IsStart => Page == 0;
}

/// <summary>A card's storyboard laid out: its boxes, and what the green Start marker says.</summary>
/// <param name="Boxes">The boxes, the card's first page first.</param>
/// <param name="StartWords">The Start marker's words ("Start · from the city gate").</param>
internal sealed record StoryBoardLayout(IReadOnlyList<BoardBox> Boxes, string StartWords)
{
    /// <summary>The box of that key, or null.</summary>
    public BoardBox? Box(string key) => Boxes.FirstOrDefault(b => b.Key == key);

    /// <summary>Every arrow the board draws: a row and the box it leads to.</summary>
    public IEnumerable<(BoardBox From, BoardRow Row, BoardBox To)> Links() =>
        from box in Boxes
        from row in box.Rows
        where row.LinkTo is not null
        let to = Box(row.LinkTo!)
        where to is not null
        select (box, row, to);

    /// <summary>The right and lower edges of the boxes, for the room the board needs.</summary>
    public (double Width, double Height) Extent => Boxes.Count == 0 ? (0, 0) : (Boxes.Max(b => b.X + b.Width), Boxes.Max(b => b.Y + b.Height));
}

/// <summary>Where a card is reached from, for the Start marker and the "back" pills: the words of each.</summary>
/// <param name="From">"from the city gate", "met on the road".</param>
/// <param name="Back">"the city gate", "the map": where "back" goes.</param>
internal sealed record Arrival(string From, string Back);

/// <summary>
/// The storyboard of one mod card (the card editor's board, CARDS-6): a box per page with its title and whole text, one labelled row
/// per way out, each with its own handle. A way to another page of the card is an arrow from the row's handle to the box (the
/// board draws it); a way out of the card is a pill in the row, never an arrow. Laid out in columns from the first page rightwards:
/// each page one column right of the pages that lead to it (an arrow back to an earlier page is left out of the count), the pages of
/// a column ordered after the pages that lead to them so arrows cross little. Boxes the modder moved are where they were put.
/// </summary>
// Not in the original: the Workshop's card editor.
internal static class StoryBoard
{
    /// <summary>The width of a box of choices (their lines are long).</summary>
    public const double ChoicesWidth = 340;

    /// <summary>The width of any other box.</summary>
    public const double BoxWidth = 262;

    /// <summary>The room left between two columns for the arrows.</summary>
    public const double ColumnGap = 84;

    /// <summary>The room left between two boxes of a column.</summary>
    public const double RowGap = 28;

    /// <summary>The room above the first row, for the Start marker.</summary>
    public const double Top = 64;

    /// <summary>The room left of the first column.</summary>
    public const double Left = 24;

    // the lines of text a box shows before its ellipsis
    public const int TextLines = 5;

    /// <summary>The key of a page's box (the key its place is kept under in workshop-layout.json).</summary>
    public static string PageKey(string id) => "page:" + id;

    /// <summary>The coloured tag a kind of page has on the board and in the drawer: "Text", "Choices", "If…", "Skill test", "Chance", "Battle", "Dungeon".</summary>
    public static (BoardKind Kind, string Tag) KindOf(PageKind kind) => kind switch
    {
        PageKind.Text => (BoardKind.Text, "Text"),
        PageKind.Options => (BoardKind.Choices, "Choices"),
        PageKind.Condition or PageKind.PreviousCard => (BoardKind.If, "If…"),
        PageKind.Test => (BoardKind.Test, "Skill test"),
        PageKind.Chance => (BoardKind.Chance, "Chance"),
        PageKind.Dungeon => (BoardKind.Dungeon, "Dungeon"),
        _ => (BoardKind.Battle, "Battle"),
    };

    /// <summary>A page's id as the board titles its box: "no-room" is "No room".</summary>
    public static string TitleOf(string id)
    {
        var words = id.Replace('-', ' ').Replace('_', ' ').Trim();
        return words.Length == 0 ? id : char.ToUpperInvariant(words[0]) + words[1..];
    }

    /// <summary>The storyboard of <paramref name="card"/>.</summary>
    /// <param name="card">The card.</param>
    /// <param name="ownCards">The mod's card numbers (named "card 367").</param>
    /// <param name="titles">What the Workshop calls each of the mod's cards (its title, else its first words), or null.</param>
    /// <param name="placed">Where the modder put boxes, by key (EditorLayout); the others are laid out in columns.</param>
    /// <param name="names">The names of the game's and the mod's items, saints and so on, for a choice's condition.</param>
    /// <param name="arrival">Where the card is reached from, or null when nothing leads to it yet.</param>
    /// <param name="quests">The mod's quests: paying a reward with an item has a way for a party with no room.</param>
    public static StoryBoardLayout Of(ModCard card, IReadOnlyCollection<int>? ownCards = null, Func<int, string?>? titles = null,
        IReadOnlyDictionary<string, (double X, double Y)>? placed = null, CardWords.Names? names = null, Arrival? arrival = null,
        IReadOnlyList<QuestName>? quests = null)
    {
        var ids = card.Pages.Select(p => p.Id).ToHashSet(StringComparer.Ordinal);
        // (two pages of one id, which the game refuses, are drawn as one)
        var pages = card.Pages.GroupBy(p => p.Id).Select(g => g.First()).ToList();
        var drafts = pages.Select(p => Draft(p, ids, ownCards, titles, names, arrival, quests)).ToList();
        return Arrange(drafts, placed, "Start" + (arrival is null ? "" : " · " + arrival.From));
    }

    /// <summary>
    /// The boxes <paramref name="drafts"/> (their places not yet set) laid out in columns, each one column right of the boxes that lead to
    /// it; those the modder moved are where they were put. The storyboard of a card and the story map of the mod both use it.
    /// </summary>
    internal static StoryBoardLayout Arrange(List<BoardBox> drafts, IReadOnlyDictionary<string, (double X, double Y)>? placed, string startWords)
    {
        var columns = Columns(drafts);
        var boxes = new List<BoardBox>();
        var x = Left;
        foreach (var column in columns)
        {
            var width = column.Max(b => b.Width);
            var y = Top;
            foreach (var box in column)
            {
                boxes.Add(placed?.TryGetValue(box.Key, out var at) == true ? box with { X = at.X, Y = at.Y, Placed = true } : box with { X = x, Y = y });
                y += box.Height + RowGap;
            }
            x += width + ColumnGap;
        }
        // the card's first page first
        boxes = [.. boxes.OrderBy(b => b.Page)];
        return new StoryBoardLayout(boxes, startWords);
    }

    // ---- one page as a box ----

    private static BoardBox Draft(ModPage page, HashSet<string> ids, IReadOnlyCollection<int>? ownCards, Func<int, string?>? titles, CardWords.Names? names, Arrival? arrival,
        IReadOnlyList<QuestName>? quests)
    {
        var (kind, tag) = KindOf(page.Kind);
        var rows = RowsOf(page, ids, ownCards, titles, names, arrival, quests);
        var question = page.ShowsText ? null : CardWords.Question(page, names) is { Length: > 0 } q ? q : null;
        var width = kind == BoardKind.Choices ? ChoicesWidth : BoxWidth;
        var text = page.ShowsText ? page.Text : null;
        return new BoardBox(PageKey(page.Id), page.Id, page.Index, kind, tag, TitleOf(page.Id), text, question, rows, 0, 0, width, HeightOf(width, text, question, rows), false);
    }

    // a page's rows: its own ways out, or one per choice (and a second per way a choice has besides)
    private static List<BoardRow> RowsOf(ModPage page, HashSet<string> ids, IReadOnlyCollection<int>? ownCards, Func<int, string?>? titles, CardWords.Names? names, Arrival? arrival,
        IReadOnlyList<QuestName>? quests)
    {
        var rows = new List<BoardRow>();
        PageTarget Where(string field, ModPage p) => p.Exits.FirstOrDefault(e => e.Field == field)?.Target ?? new PageTarget(TargetKind.Missing);
        void Add(int? option, string field, string label, string? condition, PageTarget target, bool sub = false, bool implied = false)
        {
            rows.Add(Row(page.Index, option, field, label, condition, target, ids, ownCards, titles, arrival, sub, implied));
        }
        switch (page.Kind)
        {
            case PageKind.Options:
                foreach (var option in page.Options)
                {
                    PageTarget Of(string field) => option.Exits.FirstOrDefault(e => e.Field == field)?.Target ?? new PageTarget(TargetKind.Missing);
                    var condition = option.HasCondition ? CardWords.ConditionShort(option.Json["if"], names) : null;
                    var words = option.Text.Length == 0 ? "(no words yet)" : option.Text;
                    var sails = CardPhrases.Sails(option.Json["do"]);
                    if (sails && Of("next").Kind == TargetKind.Missing)
                    {
                        AddWharf(option.Index, words, condition);
                    }
                    else
                    {
                        Add(option.Index, "next", words, condition, Of("next"));
                    }
                    if (option.HasTest || sails || option.Exits.Any(e => e.Field == "otherwise"))
                    {
                        Add(option.Index, "otherwise", sails ? "if no ship sails" : "if the test fails", null, Of("otherwise"), sub: true);
                    }
                    AddNoRoom(option.Index, option.Json["do"], option.Exits, sub: true);
                }
                AddNoRoom(null, page.Effects, page.Exits, sub: false);
                break;
            case PageKind.Condition or PageKind.PreviousCard:
                Add(null, "next", "Yes", null, Where("next", page));
                Add(null, "otherwise", "No", null, Where("otherwise", page));
                break;
            case PageKind.Test:
                Add(null, "next", "Passed", null, Where("next", page));
                Add(null, "otherwise", "Failed", null, Where("otherwise", page));
                break;
            case PageKind.Chance:
                Add(null, "next", ChanceWords(page), null, Where("next", page));
                Add(null, "otherwise", "Otherwise", null, Where("otherwise", page));
                break;
            case PageKind.Battle or PageKind.Dungeon:
                Add(null, "won", "Won", null, Where("won", page));
                AddBattle(page, "fled", page.Kind == PageKind.Dungeon ? "Left early" : "Fled");
                Add(null, "beaten", "Beaten", null, Where("beaten", page));
                AddBattle(page, "surrendered", "Gave up");
                break;
            case PageKind.Text when CardPhrases.Sails(page.Effects):
                if (Where("next", page).Kind == TargetKind.Missing)
                {
                    AddWharf(null, "Then", null);
                }
                else
                {
                    Add(null, "next", "Then", null, Where("next", page));
                }
                Add(null, "otherwise", "If no ship sails", null, Where("otherwise", page));
                AddNoRoom(null, page.Effects, page.Exits, sub: false);
                break;
            default:
                Add(null, "next", "Then", null, Where("next", page));
                AddNoRoom(null, page.Effects, page.Exits, sub: false);
                break;
        }
        return rows;

        // the way on of a voyage that names no card: the harbour's own wharf, which need not be written
        void AddWharf(int? option, string label, string? condition) =>
            rows.Add(new BoardRow(page.Index, option, "next", label, condition, new PageTarget(TargetKind.Missing), null, "the harbour's wharf", false, true, false));

        // the way for a party with no room for what is given: written, or offered where an item is given (the game then goes on as usual)
        void AddNoRoom(int? option, System.Text.Json.Nodes.JsonNode? effects, IReadOnlyList<PageExit> exits, bool sub)
        {
            var label = sub ? "if no room" : "No room";
            if (exits.FirstOrDefault(e => e.Field == "ifNoRoom") is { } written)
            {
                Add(option, "ifNoRoom", label, null, written.Target, sub);
            }
            else if (CardPhrases.NeedsRoom(effects, quests))
            {
                rows.Add(new BoardRow(page.Index, option, "ifNoRoom", label, null, new PageTarget(TargetKind.Missing), null, "goes on as usual", false, true, sub));
            }
        }

        // a battle's way a modder need not write: the game takes the other one, which the row says
        void AddBattle(ModPage p, string field, string label)
        {
            if (p.Exits.Any(e => e.Field == field))
            {
                Add(null, field, label, null, Where(field, p));
            }
            else
            {
                rows.Add(new BoardRow(p.Index, null, field, label, null, new PageTarget(TargetKind.Missing), null, "same as Beaten", false, true, false));
            }
        }
    }

    // "1 in 3" for a chance of a third, else "33 in 100"; a formula is "by chance"
    private static string ChanceWords(ModPage page)
    {
        if (page.Json["chance"] is not System.Text.Json.Nodes.JsonValue v || !v.TryGetValue<int>(out var percent) || percent is <= 0 or >= 100)
        {
            return page.Json["chance"] is null ? "By chance" : CardWords.Plain(page.Json["chance"]) + " in 100";
        }
        return 100 % percent == 0 ? $"1 in {(100 / percent).ToString(CultureInfo.InvariantCulture)}" : $"{percent.ToString(CultureInfo.InvariantCulture)} in 100";
    }

    private static BoardRow Row(int page, int? option, string field, string label, string? condition, PageTarget target, HashSet<string> ids,
        IReadOnlyCollection<int>? ownCards, Func<int, string?>? titles, Arrival? arrival, bool sub, bool implied)
    {
        if (target.Kind == TargetKind.Page && ids.Contains(target.Page))
        {
            return new BoardRow(page, option, field, label, condition, target, PageKey(target.Page), null, false, implied, sub);
        }
        var broken = target.Kind is TargetKind.Missing or TargetKind.Page;
        return new BoardRow(page, option, field, label, condition, target, null, PillOf(target, ownCards, titles, arrival), broken, implied, sub);
    }

    /// <summary>
    /// A way out of the card in the few words of its pill: "⟲ back to the city gate", "→ the travel map", "→ card 367, Robbers".
    /// A way that leads nowhere the game can go says so.
    /// </summary>
    public static string PillOf(PageTarget target, IReadOnlyCollection<int>? ownCards = null, Func<int, string?>? titles = null, Arrival? arrival = null)
    {
        switch (target.Kind)
        {
            case TargetKind.Previous:
                return "⟲ back " + (arrival is null ? "where the party came from" : "to " + arrival.Back);
            case TargetKind.Original:
                return "→ the game's own card";
            case TargetKind.Arrival:
                return "→ the place's own card";
            case TargetKind.OtherModsCard:
                return "→ " + target.Page;
            case TargetKind.Page:
                return $"no page “{target.Page}”";
            case TargetKind.Card:
                var n = target.Card.ToString(CultureInfo.InvariantCulture);
                if (ownCards?.Contains(target.Card) == true)
                {
                    var title = titles?.Invoke(target.Card);
                    return title is { Length: > 0 } ? $"→ card {n}, {(title.Length <= 22 ? title : title[..21].TrimEnd() + "…")}" : $"→ card {n}";
                }
                return "→ " + CardWords.GameCard(target.Card);
            default:
                return "nowhere yet";
        }
    }

    // ---- the size a box takes ----

    // the height the board reserves for a box: its head, its text (up to TextLines lines), what it asks, a row for each way out. The
    //   view draws the boxes at the sizes they come out at; this only keeps the columns clear of each other
    internal static double HeightOf(double width, string? text, string? question, IReadOnlyList<BoardRow> rows)
    {
        var height = 40.0;
        if (text is not null)
        {
            height += LinesOf(text, width - 26) * 18 + 10;
        }
        if (question is not null)
        {
            height += Math.Min(2, LinesOf(question, width - 26)) * 17 + 8;
        }
        return rows.Count == 0 ? height + 6 : height + 12 + rows.Count * 26;
    }

    // the lines a text takes in a box that wide (about 6.4 px a letter), at most TextLines
    private static int LinesOf(string text, double width)
    {
        var perLine = Math.Max(8, (int)(width / 6.4));
        var lines = text.Split('\n').Sum(paragraph => Math.Max(1, (int)Math.Ceiling(paragraph.Length / (double)perLine)));
        return Math.Min(TextLines, lines);
    }

    // ---- the columns ----

    // the boxes in columns: a page's column is one right of the furthest page that leads to it
    private static List<List<BoardBox>> Columns(List<BoardBox> boxes)
    {
        var keys = boxes.Select(b => b.Key).ToList();
        var next = keys.ToDictionary(k => k, _ => new List<string>());
        foreach (var box in boxes)
        {
            foreach (var to in box.Rows.Where(r => r.LinkTo is not null).Select(r => r.LinkTo!).Distinct())
            {
                next[box.Key].Add(to);
            }
        }
        // the arrows back: those to a box still being walked when met, walking from the first page, then from each box left
        var back = new HashSet<(string, string)>();
        var state = keys.ToDictionary(k => k, _ => 0);
        void Walk(string key)
        {
            state[key] = 1;
            foreach (var to in next[key])
            {
                if (state[to] == 1)
                {
                    back.Add((key, to));
                }
                else if (state[to] == 0)
                {
                    Walk(to);
                }
            }
            state[key] = 2;
        }
        foreach (var key in keys.Where(k => state[k] == 0))
        {
            Walk(key);
        }
        // each box's column: one right of the furthest box that leads to it (the arrows back left out)
        var into = keys.ToDictionary(k => k, _ => new List<string>());
        foreach (var (from, tos) in next)
        {
            foreach (var to in tos.Where(t => !back.Contains((from, t))))
            {
                into[to].Add(from);
            }
        }
        var column = keys.ToDictionary(k => k, _ => 0);
        foreach (var key in TopologicalOrder(keys, next, back))
        {
            column[key] = into[key].Count == 0 ? 0 : into[key].Max(f => column[f]) + 1;
        }
        // in each column, the boxes in the order of the boxes before them (twice over, the mean place of those that lead to each)
        var columns = keys.GroupBy(k => column[k]).OrderBy(g => g.Key).Select(g => g.ToList()).ToList();
        var place = new Dictionary<string, double>();
        for (var pass = 0; pass < 2; pass++)
        {
            foreach (var c in columns)
            {
                for (var i = 0; i < c.Count; i++)
                {
                    place.TryAdd(c[i], i);
                }
                var keyed = c.Select((k, i) => (k, at: into[k].Count > 0 && into[k].All(place.ContainsKey) ? into[k].Average(f => place[f]) : place[k] + 0.001 * i)).ToList();
                c.Clear();
                c.AddRange(keyed.OrderBy(x => x.at).Select(x => x.k));
                for (var i = 0; i < c.Count; i++)
                {
                    place[c[i]] = i;
                }
            }
        }
        var byKey = boxes.ToDictionary(b => b.Key);
        return [.. columns.Select(c => c.Select(k => byKey[k]).ToList())];
    }

    // the boxes in an order where each comes after those that lead to it (the arrows back left out)
    private static List<string> TopologicalOrder(List<string> keys, Dictionary<string, List<string>> next, HashSet<(string, string)> back)
    {
        var order = new List<string>();
        var seen = new HashSet<string>();
        void Visit(string key)
        {
            if (!seen.Add(key))
            {
                return;
            }
            foreach (var to in next[key].Where(t => !back.Contains((key, t))))
            {
                Visit(to);
            }
            order.Add(key);
        }
        foreach (var key in keys)
        {
            Visit(key);
        }
        order.Reverse();
        return order;
    }

    // ---- where a page dropped goes ----

    // the room kept free round a box a page is dropped beside
    private const double Gap = 20;

    /// <summary>
    /// Where a box dropped at (<paramref name="x"/>, <paramref name="y"/>) goes so it covers no other box of <paramref name="layout"/>
    /// (nudged to free space): the place itself when free, else the nearest free place found in rings round it, those below and to the
    /// right first. The box <paramref name="except"/> (the page itself) is not counted. A new page is <see cref="BoxWidth"/> wide and
    /// <see cref="NewPageHeight"/> high.
    /// </summary>
    public static (double X, double Y) FreeSpot(StoryBoardLayout layout, string? except, double x, double y)
    {
        bool Free(double px, double py) => layout.Boxes.Where(b => b.Key != except).All(b =>
            px + BoxWidth + Gap <= b.X || b.X + b.Width + Gap <= px || py + NewPageHeight + Gap <= b.Y || b.Y + b.Height + Gap <= py);
        for (var ring = 0; ring <= 14; ring++)
        {
            foreach (var (dx, dy) in Ring(ring))
            {
                var (px, py) = (Math.Max(0, x + dx * (BoxWidth + Gap)), Math.Max(0, y + dy * (NewPageHeight / 2 + Gap)));
                if (Free(px, py))
                {
                    return (px, py);
                }
            }
        }
        // nothing free near: below every box
        return (x, layout.Boxes.Select(b => b.Y + b.Height + Gap).DefaultIfEmpty(0).Max());
    }

    /// <summary>The height a new page of text is drawn at, for finding it a free place.</summary>
    public const double NewPageHeight = 140;

    // the steps of a ring round (0, 0), the ones below and to the right first (where a modder reads on)
    private static IEnumerable<(int Dx, int Dy)> Ring(int ring)
    {
        if (ring == 0)
        {
            yield return (0, 0);
            yield break;
        }
        var steps = new List<(int, int)>();
        for (var dx = -ring; dx <= ring; dx++)
        {
            for (var dy = -ring; dy <= ring; dy++)
            {
                if (Math.Max(Math.Abs(dx), Math.Abs(dy)) == ring)
                {
                    steps.Add((dx, dy));
                }
            }
        }
        foreach (var step in steps.OrderBy(s => s.Item2 < 0 ? 1 : 0).ThenBy(s => s.Item1 < 0 ? 1 : 0).ThenBy(s => Math.Abs(s.Item1) + Math.Abs(s.Item2)))
        {
            yield return step;
        }
    }
}
