using Darklands.Cards;
using Darklands.Content;
using Darklands.Core;
using Darklands.Core.Lands;
using Darklands.Core.World;
using Darklands.Simulation.Mods;
using Darklands.Simulation.Overland;

namespace Darklands.Simulation.Maps;

/// <summary>One of the two squares of a border, and what the player is asked who steps onto it.</summary>
/// <param name="Land">The land it is in: a mod's map by its full name, or null, the game's own lands.</param>
/// <param name="Column">Its column.</param>
/// <param name="Row">Its row.</param>
/// <param name="Card">What its author wrote of the card shown there.</param>
/// <param name="Key">What a translation calls the card's texts: <c>mod:my-mod/map-northland-border-40-31</c>.</param>
public sealed record BorderSide(string? Land, int Column, int Row, BorderCard Card, string Key);

/// <summary>The card that asks whether the party crosses, as its author wrote it; null for what the program says itself.</summary>
/// <param name="Text">The words before the two lines.</param>
/// <param name="Cross">The line that crosses.</param>
/// <param name="Stay">The line that stays.</param>
/// <param name="Picture">The name of the picture, the game's or the mod's own.</param>
public sealed record BorderCard(string? Text, string? Cross, string? Stay, string? Picture)
{
    /// <summary>The mod's own picture, or null.</summary>
    public ModPicture? PictureFile { get; init; }
}

/// <summary>A border between two lands (docs/MODS.md "Borders between the lands"), as the file of one of them has it.</summary>
/// <param name="Mod">The mod's id.</param>
/// <param name="Here">Its square on the map whose file has it.</param>
/// <param name="There">Its square in the other land.</param>
/// <param name="Mark">Whether the travel map marks both squares.</param>
public sealed record LandBorder(string Mod, BorderSide Here, BorderSide There, bool Mark)
{
    /// <summary>The mod's own picture that marks it, or null: the red pennant.</summary>
    public ModPicture? MarkPicture { get; init; }

    /// <summary>Which one of its map's file it is, counted from 1.</summary>
    public int Number { get; init; }

    /// <summary>The ways over it: from either side to the other.</summary>
    public IEnumerable<BorderWay> Ways => [new(this, Here, There), new(this, There, Here)];
}

/// <summary>A way over a border, from the square the party steps onto to the one it comes out beside.</summary>
public sealed record BorderWay(LandBorder Border, BorderSide From, BorderSide To);

/// <summary>
/// The borders of the land the party is in: which square leads to which other land, now, and where the party comes out there. The travel map
/// asks at each step on land (<see cref="OverlandTravel.Step"/>), after the events there and before the game's own dangers. Made for one
/// land; nothing is drawn by chance, and nothing saved.
/// </summary>
/// <remarks>
/// A border asks when the party steps onto its square from another one. A party that stands there already, a game loaded there or a card just
/// closed, is not asked; nor is one that stayed, until it has left the square or gone further from it than the squares beside it. Each border
/// keeps that for itself: who stays at one may be asked at the next one, and has then still stayed at the first.
/// </remarks>
/// <param name="borders">The borders of all the played mods, in play order: of two on one square the first has it while it is open.</param>
/// <param name="state">The game.</param>
/// <param name="data">The game's data with the played mods.</param>
/// <param name="open">Whether the mods' <c>passages</c> let the party go to a map; null: to all. It is not asked for a map the party has been
/// to, nor for the way home, as with ships (<see cref="Crossings.At"/>).</param>
/// <param name="failed">Hears once of a land that cannot be made, by its name: no border leads there.</param>
// Not in the original: the 1.3 mods' borders between lands.
public sealed class LandBorders(IReadOnlyList<LandBorder> borders, GameState state, GameData data, Func<string, bool>? open = null, Action<string, Exception>? failed = null)
{
    /// <summary>How far from the border's square the party may come out, in steps.</summary>
    public const int MostSteps = 3;

    private Dictionary<(int Column, int Row), List<BorderWay>>? _ways;

    // the ways that proved to lead nowhere: their squares are plain land
    private readonly HashSet<BorderWay> _shut = [];

    // the squares that ask no more until the party has left them, and whether it stands on them
    private readonly Dictionary<(int Column, int Row), bool> _resting = [];

    // the ways from this land by their squares, those of the mod played first before the others; none with the Original rules, whose game
    //   knows one world
    private Dictionary<(int Column, int Row), List<BorderWay>> Ways => _ways ??= !LandChange.AllowedWith(state.Behaviour) ? []
        : borders.SelectMany(b => b.Ways).Where(w => w.From.Land == state.Data.Map?.FullName && IsPlayed(w.To.Land))
            .GroupBy(w => (w.From.Column, w.From.Row)).ToDictionary(g => g.Key, g => g.ToList());

    private bool IsPlayed(string? land) => land is null || data.ModMaps.Any(m => m.FullName == land);

    /// <summary>The party stands on this square as the travel map opens: a border there asks only once the party has left it.</summary>
    public void Begin(int column, int row)
    {
        _resting.Clear();
        if (Ways.ContainsKey((column, row)))
        {
            _resting[(column, row)] = true;
        }
    }

    /// <summary>The player has chosen to stay on this side: the party stands beside the square, which it may now walk over.</summary>
    public void Stay(BorderWay way)
    {
        ArgumentNullException.ThrowIfNull(way);
        _resting[(way.From.Column, way.From.Row)] = false;
    }

    /// <summary>The border the party steps onto now and may cross, or null.</summary>
    public BorderWay? At(int column, int row)
    {
        if (Ways.Count == 0)
        {
            return null;
        }
        var known = Ways.TryGetValue((column, row), out var ways);
        if (known && !_resting.ContainsKey((column, row)) && ways!.Find(w => IsOpen(w) && ComesOutAt(w) is not null) is { } way)
        {
            // (the party is asked first and has not left its square yet: what rests goes on resting)
            return way;
        }
        foreach (var (square, on) in _resting.ToList())
        {
            if (square != (column, row) && (on || !MapSquares.Beside(square.Column, square.Row).Contains((column, row))))
            {
                _resting.Remove(square);
            }
        }
        if (known)
        {
            // (one that opens while the party stands on it does not ask it either)
            _resting[(column, row)] = true;
        }
        return null;
    }

    /// <summary>Whether the way is open now: the story lets the party go there, and the other land can be made.</summary>
    private bool IsOpen(BorderWay way) => !_shut.Contains(way)
        && (way.To.Land is not { } land || (open is null || state.Lands.Of(land) is not null || open(land)) && FilesOf(way) is not null);

    /// <summary>The squares the travel map marks now, each with the name of the mod's own picture (null: the pennant).</summary>
    public IEnumerable<(int Column, int Row, string? Picture)> Marked() => Ways.Values.Select(ways => ways.Find(IsOpen)).OfType<BorderWay>().Where(w => w.Border.Mark)
        .Select(w => (w.From.Column, w.From.Row, w.Border.MarkPicture?.Name));

    /// <summary>
    /// The files of the land the way leads to, or null: it cannot be made, and the border is shut for this stay in the land.
    /// </summary>
    public LandFiles? FilesOf(BorderWay way)
    {
        ArgumentNullException.ThrowIfNull(way);
        try
        {
            return way.To.Land is { } land ? MapStart.FilesOf(data.MapWorld(land)!)
                : state.Lands.Home is { } home ? new LandFiles(home.Data, () => home.Places) : null;
        }
        catch (Exception e) when (e is not OutOfMemoryException)
        {
            Shut(way, e);
            return null;
        }
    }

    /// <summary>
    /// The square the party comes out on, as the land stands now; null: there is none, and the border is shut for this stay in the land.
    /// </summary>
    public (int Column, int Row)? ComesOutAt(BorderWay way)
    {
        ArgumentNullException.ThrowIfNull(way);
        if (FilesOf(way) is not { } there)
        {
            return null;
        }
        try
        {
            var places = state.Lands.Of(way.To.Land)?.Places ?? there.Places();
            if (OnFoot.SquaresOf(there.Data, places) is { } squares && ComesOut(squares, (way.To.Column, way.To.Row), SquaresIn(borders, way.To.Land)) is { } square)
            {
                return square;
            }
            Shut(way, new InvalidOperationException($"there is no free land to come out on beside [{way.To.Column}, {way.To.Row}]"));
        }
        catch (Exception e) when (e is not OutOfMemoryException)
        {
            Shut(way, e);
        }
        return null;
    }

    /// <summary>The way leads nowhere: its square is plain land from now on.</summary>
    public void Shut(BorderWay way, Exception why)
    {
        ArgumentNullException.ThrowIfNull(way);
        if (_shut.Add(way))
        {
            failed?.Invoke(way.To.Land ?? "home", why);
        }
    }

    /// <summary>Every border square in a land.</summary>
    public static IReadOnlySet<(int Column, int Row)> SquaresIn(IEnumerable<LandBorder> borders, string? land) =>
        borders.SelectMany(b => new[] { b.Here, b.There }).Where(s => s.Land == land).Select(s => (s.Column, s.Row)).ToHashSet();

    /// <summary>
    /// Where a party comes out that crosses to the border at <paramref name="border"/>: the nearest free land it could have walked there
    /// from, at most <see cref="MostSteps"/> steps away, a road before other land; null when there is none. Never another border, nor the
    /// square right above one: the game puts a party one row further down when the travel map opens again. A square with no footing below
    /// comes last.
    /// </summary>
    public static (int Column, int Row)? ComesOut(MapSquares squares, (int Column, int Row) border, IReadOnlySet<(int Column, int Row)> borders)
    {
        ArgumentNullException.ThrowIfNull(squares);
        ArgumentNullException.ThrowIfNull(borders);
        var seen = new HashSet<(int Column, int Row)> { border };
        List<(int Column, int Row)> ring = [border];
        for (var step = 1; step <= MostSteps; step++)
        {
            ring = [.. ring.SelectMany(s => MapSquares.Beside(s.Column, s.Row)).Where(s => squares.CanStand(s.Column, s.Row) && seen.Add(s))];
            var free = ring.Where(s => squares.KindOf(s.Column, s.Row) == SquareKind.Land && s != border && !borders.Contains(s) && (s.Column, s.Row + 1) != border
                && !borders.Contains((s.Column, s.Row + 1))).ToList();
            if (free.Count > 0)
            {
                return free.OrderBy(s => squares.CanStand(s.Column, s.Row + 1) ? 0 : 1).ThenBy(s => squares.Map.TerrainAt(s.Column, s.Row) == Terrain.Road ? 0 : 1)
                    .ThenBy(s => s.Row).ThenBy(s => s.Column).First();
            }
        }
        return null;
    }
}
