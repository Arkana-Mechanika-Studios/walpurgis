using System.Globalization;

namespace Darklands.Workshop.CardEditor;

/// <summary>What a box of a card's graph stands for.</summary>
internal enum BoxKind
{
    /// <summary>A page that shows text (with or without options).</summary>
    Text,

    /// <summary>A page that only chooses where to go (a condition, a test, a chance, where the party came from).</summary>
    Question,

    /// <summary>A battle page.</summary>
    Battle,

    /// <summary>A way out of the card: another card, the map, back where the party came from, the game's own card.</summary>
    Exit,

    /// <summary>A page that a way leads to and the card does not have (the game refuses the card).</summary>
    Missing,
}

/// <summary>
/// A box of a card's graph: its key (<c>page:shrine</c>, <c>exit:gift:previous</c>), its words (title and one line under it), its
/// kind, the page it stands for (-1 for a way out) and where it is drawn.
/// </summary>
internal sealed record GraphBox(string Key, string Title, string Line, BoxKind Kind, int Page, int Layer, double X, double Y)
{
    /// <summary>The ways out of a page's box, each a dot on its foot to drag to where it should lead (CARDS-3); none on a way out of the card.</summary>
    public IReadOnlyList<GraphDot> Dots { get; init; } = [];

    /// <summary>The modder placed the box (its place is kept beside the mod: EditorLayout).</summary>
    public bool Placed { get; init; }

    public double Width => PageGraph.BoxWidth;

    public double Height => PageGraph.BoxHeight;

    public double CenterX => X + Width / 2;
}

/// <summary>
/// A way out of a page drawn as a dot on its box (CARDS-3): the page, the option (null: the page's own), the key it is written under
/// (<c>next</c>, <c>otherwise</c>, <c>won</c> …), its words ("option 2", "if so") and where it leads now.
/// </summary>
internal sealed record GraphDot(int Page, int? Option, string Field, string Words, PageTarget Target);

/// <summary>
/// A line of a card's graph: from one box to another, its words ("goes on", "option 2", "won"), and whether it goes back up the
/// graph (to a page drawn above, as "again" leads back to "shrine").
/// </summary>
internal sealed record GraphLine(string From, string To, string Words, bool Back);

/// <summary>A card's graph laid out: its boxes and lines, and the size it takes.</summary>
internal sealed record PageGraphLayout(IReadOnlyList<GraphBox> Boxes, IReadOnlyList<GraphLine> Lines, double Width, double Height)
{
    /// <summary>The box of that key, or null.</summary>
    public GraphBox? Box(string key) => Boxes.FirstOrDefault(b => b.Key == key);
}

/// <summary>
/// The graph of one mod card's pages (WORKSHOP-1 step 1, the review's mock-up 06): a box per page and per way out of the card, a
/// line per way a page or an option leads, with its words. Laid out in rows from the first page down: each page below the pages
/// that lead to it (a line back up to an earlier page is drawn round the side), each way out below every page that takes it, and in
/// each row the boxes ordered after the boxes above them so lines cross little.
/// </summary>
// Not in the original: the Workshop's card editor.
internal static class PageGraph
{
    public const double BoxWidth = 176;
    public const double BoxHeight = 60;
    public const double ColumnGap = 26;
    public const double RowGap = 64;

    /// <summary>The key of a page's box.</summary>
    public static string PageKey(string id) => "page:" + id;

    /// <summary>The graph of <paramref name="card"/>.</summary>
    /// <param name="card">The card.</param>
    /// <param name="ownCards">The mod's card numbers (named "card 367 of this mod").</param>
    /// <param name="titles">What the Workshop calls each of the mod's cards (its title, else its first words: CARDS-2), or null.</param>
    /// <param name="placed">Where the modder put boxes, by key (EditorLayout); the others are laid out in rows.</param>
    public static PageGraphLayout Of(ModCard card, IReadOnlyCollection<int>? ownCards = null, Func<int, string?>? titles = null,
        IReadOnlyDictionary<string, (double X, double Y)>? placed = null)
    {
        var boxes = new List<(string Key, string Title, string Line, BoxKind Kind, int Page)>();
        var lines = new List<(string From, string To, string Words)>();
        // (two pages of one id, which the game refuses, are drawn as one)
        foreach (var page in card.Pages.GroupBy(p => p.Id).Select(g => g.First()))
        {
            boxes.Add((PageKey(page.Id), page.Id, LineOf(page), page.Kind switch
            {
                PageKind.Text or PageKind.Options => BoxKind.Text,
                PageKind.Battle => BoxKind.Battle,
                _ => BoxKind.Question,
            }, page.Index));
        }
        foreach (var page in card.Pages)
        {
            // the ways out, the same target's gathered on one line ("options 1, 3")
            foreach (var group in page.AllExits.GroupBy(e => e.Target.Key))
            {
                var target = group.First().Target;
                string to;
                if (target.Kind == TargetKind.Page)
                {
                    to = PageKey(target.Page);
                    if (card.Page(target.Page) is null && boxes.All(b => b.Key != to))
                    {
                        boxes.Add((to, target.Page, "no such page: the game refuses the card", BoxKind.Missing, -1));
                    }
                }
                else
                {
                    // a way out of the card: one box for each place it goes, the lines of every page that goes there meeting in it
                    to = ExitKey(target);
                    if (boxes.All(b => b.Key != to))
                    {
                        var line = target.Kind == TargetKind.Card && titles?.Invoke(target.Card) is { Length: > 0 } title ? title : CardWords.Target(target, ownCards);
                        boxes.Add((to, ExitTitle(target), line, BoxKind.Exit, -1));
                    }
                }
                lines.Add((PageKey(page.Id), to, Words(group.ToList(), page.Kind)));
            }
        }
        var laid = Layout(boxes, lines);
        // each page's ways out as dots, and the boxes the modder placed where they were put
        var dots = card.Pages.GroupBy(p => PageKey(p.Id)).ToDictionary(g => g.Key, g => DotsOf(g.First()));
        var moved = laid.Boxes.Select(b => (b with { Dots = dots.GetValueOrDefault(b.Key) ?? [] }) is var box && placed?.TryGetValue(b.Key, out var at) == true
            ? box with { X = at.X, Y = at.Y, Placed = true } : box).ToList();
        if (moved.All(b => !b.Placed))
        {
            return laid with { Boxes = moved };
        }
        // with boxes placed by hand, a line goes back up when it ends no lower than it starts
        var graphLines = laid.Lines.Select(l => moved.FirstOrDefault(b => b.Key == l.From) is { } from && moved.FirstOrDefault(b => b.Key == l.To) is { } to
            ? l with { Back = to.Y <= from.Y + BoxHeight / 2 } : l).ToList();
        return new PageGraphLayout(moved, graphLines, moved.Max(b => b.X + BoxWidth), moved.Max(b => b.Y + BoxHeight));
    }

    // the room kept free round a box a page is dropped beside
    private const double Gap = 16;

    /// <summary>
    /// Where a page dropped at (<paramref name="x"/>, <paramref name="y"/>) goes so it covers no other box of <paramref name="layout"/>
    /// (CARDS-5: nudged to free space): the place itself when free, else the nearest free place found going down, then right, in
    /// steps of a box and its gap. The box <paramref name="except"/> (the page itself) is not counted.
    /// </summary>
    public static (double X, double Y) FreeSpot(PageGraphLayout layout, string? except, double x, double y)
    {
        bool Free(double px, double py) => layout.Boxes.Where(b => b.Key != except).All(b =>
            px + BoxWidth + Gap <= b.X || b.X + b.Width + Gap <= px || py + BoxHeight + Gap <= b.Y || b.Y + b.Height + Gap <= py);
        // nearest first: rings of growing distance round the place dropped at
        for (var ring = 0; ring <= 12; ring++)
        {
            foreach (var (dx, dy) in Ring(ring))
            {
                var (px, py) = (Math.Max(0, x + dx * (BoxWidth + Gap)), Math.Max(0, y + dy * (BoxHeight + Gap)));
                if (Free(px, py))
                {
                    return (px, py);
                }
            }
        }
        // nothing free near: below every box
        return (x, layout.Boxes.Select(b => b.Y + b.Height + Gap).DefaultIfEmpty(0).Max());
    }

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

    /// <summary>The key of the box of a way out of the card.</summary>
    public static string ExitKey(PageTarget target) => "exit:" + target.Key;

    // a page's ways out, each a dot: its own (with the "goes on" a page of text still lacks), then each option's
    private static IReadOnlyList<GraphDot> DotsOf(ModPage page)
    {
        var dots = new List<GraphDot>();
        foreach (var exit in page.Exits)
        {
            dots.Add(new GraphDot(page.Index, null, exit.Field, CardWords.Exit(exit, page.Kind), exit.Target));
        }
        if (page.Kind == PageKind.Text && page.Exits.All(e => e.Field != "next"))
        {
            dots.Add(new GraphDot(page.Index, null, "next", "goes on", new PageTarget(TargetKind.Missing)));
        }
        foreach (var option in page.Options)
        {
            foreach (var exit in option.Exits)
            {
                dots.Add(new GraphDot(page.Index, option.Index, exit.Field, CardWords.Exit(exit, page.Kind), exit.Target));
            }
        }
        return dots;
    }

    // the line under a page's id: its first words, its options' count, or what it asks
    private static string LineOf(ModPage page) => page.Kind switch
    {
        PageKind.Options => $"{Short(page.Text)} · {page.Options.Count.ToString(CultureInfo.InvariantCulture)} option{(page.Options.Count == 1 ? "" : "s")}",
        PageKind.Text => Short(page.Text),
        _ => Short(CardWords.Question(page)),
    };

    private static string Short(string? text)
    {
        var t = (text ?? "").Replace('\n', ' ');
        return t.Length <= 34 ? t : t[..33].TrimEnd() + "…";
    }

    private static string ExitTitle(PageTarget target) => target.Kind switch
    {
        TargetKind.Previous => "← back",
        TargetKind.Original => "← the game's card",
        TargetKind.Card when target.Card == CardWords.TravelMap => "→ the map",
        TargetKind.Card => "→ card " + target.Card.ToString(CultureInfo.InvariantCulture),
        _ => "nowhere",
    };

    // the words of a line: one way's ("option 2"), or several's ("options 1, 3", "won, fled")
    private static string Words(List<PageExit> exits, PageKind kind)
    {
        var options = exits.Where(e => e.Option is not null && e.Field == "next").Select(e => (e.Option!.Value + 1).ToString(CultureInfo.InvariantCulture)).ToList();
        var others = exits.Where(e => !(e.Option is not null && e.Field == "next")).Select(e => CardWords.Exit(e, kind)).ToList();
        var said = new List<string>();
        if (options.Count == 1)
        {
            said.Add("option " + options[0]);
        }
        else if (options.Count > 1)
        {
            said.Add("options " + string.Join(", ", options));
        }
        said.AddRange(others);
        return string.Join(", ", said);
    }

    // ---- the layout ----

    private static PageGraphLayout Layout(List<(string Key, string Title, string Line, BoxKind Kind, int Page)> boxes, List<(string From, string To, string Words)> lines)
    {
        var keys = boxes.Select(b => b.Key).ToList();
        var next = keys.ToDictionary(k => k, _ => new List<string>());
        foreach (var (from, to, _) in lines)
        {
            if (next.ContainsKey(from) && next.ContainsKey(to) && !next[from].Contains(to))
            {
                next[from].Add(to);
            }
        }
        // the lines back up: those to a box still being walked when met, walking from the first page, then from each box left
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
        // each box's row: one below the lowest box that leads to it (the lines back up left out)
        var row = keys.ToDictionary(k => k, _ => 0);
        var into = keys.ToDictionary(k => k, _ => new List<string>());
        foreach (var (from, tos) in next)
        {
            foreach (var to in tos.Where(t => !back.Contains((from, t))))
            {
                into[to].Add(from);
            }
        }
        foreach (var key in TopologicalOrder(keys, next, back))
        {
            row[key] = into[key].Count == 0 ? 0 : into[key].Max(f => row[f]) + 1;
        }
        // in each row, the boxes in the order of the boxes above them (twice down, the mean place of those that lead to each)
        var rows = keys.GroupBy(k => row[k]).OrderBy(g => g.Key).Select(g => g.ToList()).ToList();
        var place = new Dictionary<string, double>();
        for (var pass = 0; pass < 2; pass++)
        {
            foreach (var r in rows)
            {
                for (var i = 0; i < r.Count; i++)
                {
                    place.TryAdd(r[i], i);
                }
                var keyed = r.Select((k, i) => (k, at: into[k].Count > 0 && into[k].All(place.ContainsKey) ? into[k].Average(f => place[f]) : place[k] + 0.001 * i)).ToList();
                r.Clear();
                r.AddRange(keyed.OrderBy(x => x.at).Select(x => x.k));
                for (var i = 0; i < r.Count; i++)
                {
                    place[r[i]] = i;
                }
            }
        }
        var widest = rows.Count == 0 ? 0 : rows.Max(r => r.Count);
        var width = Math.Max(1, widest) * (BoxWidth + ColumnGap) - ColumnGap;
        var laid = new List<GraphBox>();
        for (var y = 0; y < rows.Count; y++)
        {
            var r = rows[y];
            var left = (width - (r.Count * (BoxWidth + ColumnGap) - ColumnGap)) / 2;
            for (var i = 0; i < r.Count; i++)
            {
                var b = boxes.First(x => x.Key == r[i]);
                laid.Add(new GraphBox(b.Key, b.Title, b.Line, b.Kind, b.Page, y, left + i * (BoxWidth + ColumnGap), y * (BoxHeight + RowGap)));
            }
        }
        var graphLines = lines.Select(l => new GraphLine(l.From, l.To, l.Words, back.Contains((l.From, l.To)) || row[l.To] <= row[l.From])).ToList();
        return new PageGraphLayout(laid, graphLines, width, rows.Count * (BoxHeight + RowGap) - RowGap);
    }

    // the boxes in an order where each comes after those that lead to it (the lines back up left out)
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
}
