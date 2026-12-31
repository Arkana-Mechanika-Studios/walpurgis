using System.Globalization;
using Darklands.Content.Maps;
using Darklands.Core.World;

namespace Darklands.Workshop.Maps;

/// <summary>How a brush puts its land down.</summary>
internal enum BrushKind
{
    /// <summary>A land in stretches, as wide as the brush is.</summary>
    Land,

    /// <summary>A way one square wide, each square joined to the one before: a road, a small river.</summary>
    Way,

    /// <summary>Single squares: a ford, a bridge.</summary>
    Square,

    /// <summary>A town's ground.</summary>
    Ground,
}

/// <summary>
/// A sort of land the page of maps paints with. The land's file has several letters for some of them (two sorts of fields, of woods, of
/// rock): the brush goes on with the one that is there already, as only the same letters join on the map, or keeps to one the author has
/// chosen.
/// </summary>
/// <param name="Key">Its name in the program.</param>
/// <param name="Words">What the page calls it.</param>
/// <param name="Letters">Its letters in the land's file; the first is the usual one.</param>
/// <param name="Kind">How it is put down.</param>
/// <param name="Mask">Which of its sixteen pictures stands for it among the brushes.</param>
/// <param name="Tip">What there is to know of it.</param>
// Not in the original: the Workshop's page of maps.
internal sealed record LandBrush(string Key, string Words, string Letters, BrushKind Kind, int Mask, string Tip)
{
    /// <summary>
    /// The sea's, the great river's, the small river's, the road's, the ford's, the bridge's and the town ground's letters.
    /// </summary>
    public const char Sea = '~', GreatRiver = '=', SmallRiver = '-', Road = '+', Ford = 'f', Bridge = 'H', Ground = '*';

    // all round; and a way that comes from below on the left and goes on above on the right
    private const int Whole = 15, Across = 6;

    /// <summary>The brushes in the page's order: the waters, the lands from the easiest to the hardest to cross, the ways.</summary>
    public static readonly IReadOnlyList<LandBrush> All =
    [
        new("sea", "Sea", "~", BrushKind.Land, Whole, "Sea or a lake: nobody walks there."),
        new("great-river", "Great river", "=", BrushKind.Land, Whole, "Nobody crosses it but at a ford or a bridge."),
        new("small-river", "Small river", "-", BrushKind.Way, Across, "The party wades through it. Where it meets a road there is a bridge."),
        new("plain", "Plain", "_", BrushKind.Land, Whole, "Open land, easy to cross."),
        new("fields", "Fields", ".;,:", BrushKind.Land, Whole, "Fields, and fields with woods among them."),
        new("heath", "Heath", "gl", BrushKind.Land, Whole, "Heath, and light heath."),
        new("marsh", "Marsh", "%m", BrushKind.Land, Whole, "Marsh, and tidal marsh by the sea."),
        new("light-woods", "Light woods", "sS", BrushKind.Land, Whole, "Light woods."),
        new("woods", "Woods", "tTwW", BrushKind.Land, Whole, "Woods: slow to cross, and robbers like them."),
        new("hills", "Rock", "rRcC", BrushKind.Land, Whole, "Rocky hills."),
        new("mountains", "Mountains", "aA", BrushKind.Land, Whole, "High mountains: the party is days in them."),
        new("road", "Road", "+", BrushKind.Way, Across, "The quickest way. Over a river it becomes a bridge by itself."),
        new("ford", "Ford", "f", BrushKind.Square, Whole, "A square of a river the party can cross on foot. There is none on the sea."),
        new("bridge", "Bridge", "H", BrushKind.Square, Whole, "A square of a river the party can cross. There is none on the sea."),
        new("ground", "Town ground", "*", BrushKind.Ground, Whole,
            "The squares by which the party comes into a town. It must touch the town's own, and leads in from no more than four squares and four rows away."),
    ];

    /// <summary>The brush of a letter, or null: it is none of the land's.</summary>
    public static LandBrush? Of(char letter) => All.FirstOrDefault(b => b.Letters.Contains(letter, StringComparison.Ordinal));

    /// <summary>Whether a letter is water the party cannot cross on foot.</summary>
    public static bool IsDeep(char letter) => letter is Sea or GreatRiver;

    /// <summary>The land is painted in stretches that may be filled at once.</summary>
    public bool CanFill => Kind == BrushKind.Land;

    /// <summary>The brush can be wider than a square.</summary>
    public bool HasSize => Kind is BrushKind.Land or BrushKind.Ground;

    /// <summary>The key that takes it, or "": the first nine have their numbers, the road its letter.</summary>
    public string Shortcut => All.ToList().IndexOf(this) is >= 0 and < 9 and var at ? (at + 1).ToString(CultureInfo.InvariantCulture) : Letters[0] == Road ? "R" : "";

    /// <summary>What one of its letters is, with how slowly the party crosses it.</summary>
    public static string LetterWords(char letter)
    {
        var code = MapTerrain.CodeOf(letter);
        var words = TileKind.Of(code)?.Words ?? "";
        if (Terrain.IsDeepWater(code))
        {
            return words;
        }
        var slow = (double)Terrain.MinutesPerStep(code) / Terrain.MinutesPerStep(Terrain.Plains);
        return words + (slow < 0.95 ? ": quicker to cross than the plain" : slow < 1.05 ? ": as quick to cross as the plain"
            : string.Create(CultureInfo.InvariantCulture, $": the party takes {slow:0.#} times as long as on the plain"));
    }
}

/// <summary>
/// The squares of the land as they lie on the screen, for the brushes: a square is 16 pixels wide and a row 4 high, every other row half a
/// square further right, and a land goes on from a square to the four whose corners touch it.
/// </summary>
// Not in the original: the Workshop's page of maps.
internal static class LandShapes
{
    /// <summary>A square's place across, in half squares.</summary>
    public static int Half((int Column, int Row) at) => 2 * at.Column + (at.Row & 1);

    private static (int Column, int Row) Square(int half, int row) => ((half - (row & 1)) / 2, row);

    /// <summary>The four squares a land goes on to.</summary>
    public static IEnumerable<(int Column, int Row)> Corners((int Column, int Row) at)
    {
        var shift = at.Row & 1;
        yield return (at.Column - 1 + shift, at.Row - 1);
        yield return (at.Column + shift, at.Row - 1);
        yield return (at.Column - 1 + shift, at.Row + 1);
        yield return (at.Column + shift, at.Row + 1);
    }

    /// <summary>
    /// The way from a square to another, both included, each square touching the next at a corner, so that a road or river laid on it has no
    /// gap: as straight as that goes.
    /// </summary>
    public static IReadOnlyList<(int Column, int Row)> Way((int Column, int Row) from, (int Column, int Row) to)
    {
        var (half, row) = (Half(from), from.Row);
        var (across, down) = (Half(to) - half, to.Row - row);
        var steps = Math.Max(Math.Abs(across), Math.Abs(down));
        var way = new List<(int, int)>(steps + 1) { from };
        // one of the two goes on by one in every step, the other goes to and fro about the straight line
        var wide = Math.Abs(across) >= Math.Abs(down);
        var (straight, other) = wide ? (across, down) : (down, across);
        var swing = 0;
        for (var i = 1; i <= steps; i++)
        {
            var line = (double)other * i / steps;
            swing += Math.Abs(swing + 1 - line) <= Math.Abs(swing - 1 - line) ? 1 : -1;
            var gone = Math.Sign(straight) * i;
            way.Add(wide ? Square(half + gone, row + swing) : Square(half + swing, row + gone));
        }
        return way;
    }

    /// <summary>
    /// A way with the ends of <paramref name="way"/> that keeps near it, and off the squares <paramref name="dear"/> tells of where it can: a
    /// straight way along a river goes a little beside it, and over it once. <paramref name="has"/>: the squares of the map.
    /// </summary>
    public static IReadOnlyList<(int Column, int Row)> Beside(IReadOnlyList<(int Column, int Row)> way, Func<(int Column, int Row), bool> has,
        Func<(int Column, int Row), bool> dear)
    {
        // how far off the way goes at the most; what a step costs, one on to a dear square, and each square it is off the straight way
        const int Far = 6, Step = 100, Dear = 800, Off = 1;
        var off = way.Distinct().ToDictionary(s => s, _ => 0);
        var open = new Queue<(int Column, int Row)>(off.Keys);
        while (open.TryDequeue(out var at))
        {
            foreach (var next in Corners(at).Where(n => off[at] < Far && has(n) && !off.ContainsKey(n)))
            {
                off[next] = off[at] + 1;
                open.Enqueue(next);
            }
        }
        // the cheapest way over those squares
        var (from, to) = (way[0], way[^1]);
        var cost = new Dictionary<(int Column, int Row), int> { [from] = 0 };
        var before = new Dictionary<(int Column, int Row), (int Column, int Row)>();
        var waiting = new PriorityQueue<(int Column, int Row), int>([(from, 0)]);
        while (waiting.TryDequeue(out var at, out var gone) && at != to)
        {
            if (gone > cost[at])
            {
                continue;
            }
            foreach (var next in Corners(at).Where(off.ContainsKey))
            {
                var all = gone + Step + Off * off[next] + (dear(next) ? Dear : 0);
                if (!cost.TryGetValue(next, out var known) || all < known)
                {
                    (cost[next], before[next]) = (all, at);
                    waiting.Enqueue(next, all);
                }
            }
        }
        var found = new List<(int, int)> { to };
        for (var at = to; at != from;)
        {
            found.Add(at = before[at]);
        }
        found.Reverse();
        return found;
    }

    /// <summary>
    /// The squares of a round brush <paramref name="size"/> squares wide about a square. With <paramref name="natural"/> its edge is uneven,
    /// in the same way wherever and however often it passes: a coast painted with it has bays and points of its own.
    /// </summary>
    public static IEnumerable<(int Column, int Row)> Round((int Column, int Row) at, int size, bool natural)
    {
        var reach = 8.0 * size - 1;
        var most = natural && size > 2 ? reach * (Least + Uneven) : reach;
        var half = Half(at);
        for (var row = at.Row - (int)(most / 4); row <= at.Row + (int)(most / 4); row++)
        {
            for (var h = half - (int)(most / 8); h <= half + (int)(most / 8); h++)
            {
                // (a row has only every other half)
                if ((h & 1) != (row & 1))
                {
                    continue;
                }
                var (x, y) = ((h - half) * 8.0, (row - at.Row) * 4.0);
                var far = Math.Sqrt(x * x + y * y);
                if (far <= (natural && size > 2 ? reach * (Least + Uneven * Noise(h * 8 / Bay, row * 4 / Bay)) : reach))
                {
                    yield return Square(h, row);
                }
            }
        }
    }

    // how near the middle the uneven edge comes, how much further out it goes, and how long its bays are, in pixels of the game
    private const double Least = 0.6, Uneven = 0.6, Bay = 34;

    /// <summary>
    /// Smooth noise from 0 to 1: numbers at the whole points, always the same for one <paramref name="seed"/>, and a soft curve between them.
    /// </summary>
    public static double Noise(double x, double y, uint seed = 1)
    {
        var (left, top) = ((int)Math.Floor(x), (int)Math.Floor(y));
        double At(int cx, int cy)
        {
            var h = unchecked((uint)cx * 374761393u + (uint)cy * 668265263u + seed * 2246822519u);
            h = unchecked((h ^ h >> 13) * 1274126177u);
            return ((h ^ h >> 16) & 0xFFFF) / 65535.0;
        }
        static double Soft(double t) => t * t * (3 - 2 * t);
        var (u, v) = (Soft(x - left), Soft(y - top));
        var upper = At(left, top) * (1 - u) + At(left + 1, top) * u;
        var lower = At(left, top + 1) * (1 - u) + At(left + 1, top + 1) * u;
        return upper * (1 - v) + lower * v;
    }
}
