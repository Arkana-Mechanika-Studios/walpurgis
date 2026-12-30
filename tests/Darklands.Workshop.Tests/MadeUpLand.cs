using System.Globalization;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using Darklands.Content.Maps;
using Darklands.Core.World;

namespace Darklands.Workshop.Tests;

/// <summary>
/// Lands made up for the tests of the Workshop's Maps page and for the pictures of its guide: a coast, hills, woods, rivers, towns with roads
/// between them and places of every kind, all worked out from a number (the seed). Nothing of it comes from the game or from anybody's map.
/// </summary>
internal sealed class MadeUpLand
{
    private const char Sea = '~', River = '-', Road = '+', Bridge = 'H', Ground = '*';

    private readonly int _columns, _rows;
    private readonly uint _seed;
    private readonly double _scale;
    private readonly char[][] _land;
    private readonly List<(int Column, int Row)> _taken = [];

    /// <summary>A town or a place made up: its name, what it is ("" for a town), and its square.</summary>
    public sealed record Spot(string Id, string Name, string Kind, int Column, int Row);

    private MadeUpLand(int columns, int rows, uint seed)
    {
        (_columns, _rows, _seed) = (columns, rows, seed);
        // the size of its bays and hills: larger on a large map, so that a row does not change its land too often for the game
        _scale = Math.Max(60, columns * 16 / 26.0);
        _land = [.. Enumerable.Range(0, rows).Select(row => Enumerable.Range(0, columns).Select(column => LetterAt(column, row)).ToArray())];
    }

    /// <summary>The towns, in the file's order.</summary>
    public List<Spot> Towns { get; } = [];

    /// <summary>The places, in the file's order.</summary>
    public List<Spot> Places { get; } = [];

    /// <summary>The land file's text, a letter a square.</summary>
    public string Land => string.Concat(_land.Select(r => new string(r) + "\n"));

    /// <summary>A land of <paramref name="columns"/> by <paramref name="rows"/> squares with so many towns and places.</summary>
    public static MadeUpLand Of(int columns, int rows, int towns, int places, uint seed = 7)
    {
        var land = new MadeUpLand(columns, rows, seed);
        land.Rivers(Math.Max(2, columns / 24));
        land.Settle(towns, places);
        return land;
    }

    // ---- the land ----

    // how high the land stands at a square, from about -1 (deep sea) to 1 (a peak); the edges are always sea
    private double Height(int column, int row)
    {
        var (x, y) = (column * 16.0 + row % 2 * 8, row * 4.0);
        var (dx, dy) = (x / (_columns * 16.0) * 2 - 1, y / (_rows * 4.0) * 2 - 1);
        var rim = Math.Pow(Math.Max(Math.Abs(dx), Math.Abs(dy)), 5) * 1.4;
        return Noise(x / _scale / 2.2, y / _scale / 2.2, 1) * 0.75 + Noise(x / _scale, y / _scale, 2) * 0.35 + 0.28 - rim;
    }

    private char LetterAt(int column, int row)
    {
        var height = Height(column, row);
        var (x, y) = (column * 16.0 + row % 2 * 8, row * 4.0);
        var wet = Noise(x / _scale / 1.1, y / _scale / 1.1, 3);
        var kind = Noise(x / _scale / 1.6, y / _scale / 1.6, 4);
        return height switch
        {
            < 0 => Sea,
            < 0.03 when wet > 0.1 => 'm',
            > 0.78 => 'a',
            > 0.62 => 'r',
            _ when wet > 0.22 => kind > 0 ? 's' : 't',
            _ when kind < -0.42 => 'g',
            _ when kind > 0.38 => '.',
            _ => '_',
        };
    }

    // smooth noise from -1 to 1: numbers at the whole points, drawn from the seed, and a soft curve between them
    private double Noise(double x, double y, uint layer)
    {
        var (left, top) = ((int)Math.Floor(x), (int)Math.Floor(y));
        double At(int cx, int cy)
        {
            var h = unchecked((uint)cx * 374761393u + (uint)cy * 668265263u + (_seed * 31 + layer) * 2246822519u);
            h = unchecked((h ^ h >> 13) * 1274126177u);
            return ((h ^ h >> 16) & 0xFFFF) / 32767.5 - 1;
        }
        static double Soft(double t) => t * t * (3 - 2 * t);
        var (u, v) = (Soft(x - left), Soft(y - top));
        var upper = At(left, top) * (1 - u) + At(left + 1, top) * u;
        var lower = At(left, top + 1) * (1 - u) + At(left + 1, top + 1) * u;
        return upper * (1 - v) + lower * v;
    }

    // rivers from high ground down to the sea, always to the lowest square beside them
    private void Rivers(int count)
    {
        for (var i = 0; i < count; i++)
        {
            var (column, row) = Highest(i, count);
            var seen = new HashSet<(int, int)>();
            while (_land[row][column] is not (Sea or River) && seen.Add((column, row)))
            {
                _land[row][column] = River;
                (column, row) = Beside(column, row).Where(s => !seen.Contains(s)).DefaultIfEmpty((column, row)).MinBy(s => Height(s.Item1, s.Item2));
            }
        }
    }

    // the highest square of one of the strips the map is cut into
    private (int Column, int Row) Highest(int strip, int strips)
    {
        var (from, to) = (_columns * strip / strips, _columns * (strip + 1) / strips);
        return Enumerable.Range(from, to - from).SelectMany(c => Enumerable.Range(2, _rows - 4).Where(r => r % 5 == strip % 5).Select(r => (c, r))).MaxBy(s => Height(s.c, s.r));
    }

    private IEnumerable<(int Column, int Row)> Beside(int column, int row)
    {
        var shift = row % 2;
        (int, int)[] all = [(column - 1, row), (column + 1, row), (column - 1 + shift, row - 1), (column + shift, row - 1), (column - 1 + shift, row + 1), (column + shift, row + 1)];
        return all.Where(s => s.Item1 >= 1 && s.Item1 < _columns - 1 && s.Item2 >= 1 && s.Item2 < _rows - 1);
    }

    // ---- who lives there ----

    // towns first, spread over the land and joined by roads; then the places, each kind in turn, off the roads
    private void Settle(int towns, int places)
    {
        var free = Spread(towns * 60 + places * 40).Where(s => s.Column is > 10 && s.Column < _columns - 6 && s.Row is > 10 && s.Row < _rows - 12 && IsLand(s, 4)).ToList();
        var apart = Math.Sqrt((double)_columns * 16 * _rows * 4 / Math.Max(1, towns)) * 0.42;
        foreach (var square in free.Where(s => Far(s, apart)))
        {
            if (Towns.Count == towns)
            {
                break;
            }
            Towns.Add(new(IdOf(Towns.Count), NameOf(Towns.Count), "", square.Column, square.Row));
            _taken.Add(square);
        }
        for (var i = 1; i < Towns.Count; i++)
        {
            // to the nearest town before it, so that all of them hang together
            var near = Towns.Take(i).MinBy(t => Distance((t.Column, t.Row), (Towns[i].Column, Towns[i].Row)))!;
            LayRoad((Towns[i].Column, Towns[i].Row + 3), (near.Column, near.Row + 3));
        }
        foreach (var town in Towns)
        {
            LayGround(town.Column, town.Row);
        }
        foreach (var square in free.Where(s => Far(s, 40) && _land[s.Row][s.Column] is not (Road or Ground or Bridge or River)))
        {
            if (Places.Count == places)
            {
                break;
            }
            var kinds = MapPlaceKind.All;
            // villages and castles are the most, as in any land
            var kind = Places.Count % 5 is 0 or 1 ? "village" : Places.Count % 5 == 2 ? "castle" : kinds[Places.Count / 5 % kinds.Count].Word;
            Places.Add(new("p" + Places.Count.ToString(CultureInfo.InvariantCulture), NameOf(Towns.Count + Places.Count), kind, square.Column, square.Row));
            _taken.Add(square);
        }
    }

    // the town's ground: its own square, the two beside it below and one more, a small town's shape on the screen; the gate is below it
    private void LayGround(int column, int row)
    {
        var shift = row % 2;
        foreach (var (c, r) in new[] { (column, row), (column - 1 + shift, row + 1), (column + shift, row + 1), (column, row + 2) })
        {
            _land[r][c] = Ground;
        }
    }

    private void LayRoad((int Column, int Row) from, (int Column, int Row) to)
    {
        var at = from;
        for (var steps = 0; at != to && steps < _columns + _rows; steps++)
        {
            Pave(at);
            at = Beside(at.Column, at.Row).MinBy(s => Distance(s, to));
        }
        Pave(to);
        void Pave((int Column, int Row) s) =>
            _land[s.Row][s.Column] = _land[s.Row][s.Column] switch { River or Bridge => Bridge, Sea => Sea, _ => Road };
    }

    private bool IsLand((int Column, int Row) at, int around)
    {
        for (var row = at.Row - around; row <= at.Row + around + 2; row++)
        {
            for (var column = at.Column - around / 2; column <= at.Column + around / 2; column++)
            {
                if (_land[row][column] is Sea or 'a')
                {
                    return false;
                }
            }
        }
        return true;
    }

    private bool Far((int Column, int Row) at, double pixels) => _taken.All(t => Distance(t, at) >= pixels);

    private static double Distance((int Column, int Row) a, (int Column, int Row) b)
    {
        var (dx, dy) = ((a.Column - b.Column) * 16.0 + (a.Row % 2 - b.Row % 2) * 8, (a.Row - b.Row) * 4.0);
        return Math.Sqrt(dx * dx + dy * dy);
    }

    // squares drawn from the seed, without order
    private IEnumerable<(int Column, int Row)> Spread(int count)
    {
        var random = new Random((int)_seed);
        for (var i = 0; i < Math.Max(4000, count); i++)
        {
            yield return (random.Next(_columns), random.Next(_rows));
        }
    }

    // ---- names ----

    private static readonly string[] First = ["Ash", "Birch", "Cold", "Drey", "Elder", "Fern", "Grey", "Hazel", "Iron", "Kestrel", "Long", "Marsh", "North", "Otter", "Pike", "Raven", "Salt", "Thorn", "Under", "Wolf"];
    private static readonly string[] Last = ["ham", "wick", "ford", "stead", "mouth", "fell", "mere", "brook", "holt", "combe", "barrow", "gate", "low", "ness", "thwaite", "hythe", "ley", "den", "worth", "by", "toft"];

    private static string NameOf(int number) => First[number % First.Length] + Last[number * 8 % Last.Length] + (number / 420 is > 0 and var again ? " " + (char)('A' + again) : "");

    private static string IdOf(int number) => NameOf(number).ToLowerInvariant().Replace(' ', '-');

    // ---- world.json ----

    /// <summary>
    /// The map's file as an author writes it by hand: comments, one town or place a line, the numbers as he likes them. Ships sail between the
    /// first two towns, and from the first to the game's town <paramref name="homeCity"/> (null: to none).
    /// </summary>
    public string World(string id = "northland", string name = "The Northland", int? homeCity = null, string more = "")
    {
        var text = new StringBuilder();
        void Line(FormattableString line) => text.Append(line.ToString(CultureInfo.InvariantCulture)).Append('\n');
        Line($"{{");
        Line($"  // made up for the tests");
        Line($"  \"id\": \"{id}\",");
        Line($"  \"number\": 1,  \"name\": {Quoted(name)},");
        Line($"  \"map\": \"land.txt\",{more}");
        if (homeCity is { } home)
        {
            Line($"  \"crossings\": [ {{ \"city\": \"{Towns[0].Id}\", \"homeCity\": {home} }} ],");
        }
        Line($"  \"cities\": [");
        for (var i = 0; i < Towns.Count; i++)
        {
            var town = Towns[i];
            if (i % 9 == 4)
            {
                Line($"    // {town.Name} and those after it");
            }
            var docks = i < 2 && Towns.Count > 1 ? $", \"docks\": [\"{Towns[1 - i].Id}\"]" : "";
            Line($"    {{ \"id\": \"{town.Id}\", \"name\": {Quoted(town.Name)}, \"like\": {i * 7 % 92}, \"x\": {town.Column}, \"y\": {town.Row}, \"exit\": [{town.Column}, {town.Row + 3}]{docks} }},");
        }
        Line($"  ],");
        Line($"  \"places\": [");
        for (var i = 0; i < Places.Count; i++)
        {
            var place = Places[i];
            // (half of them without an id, as the format allows)
            var own = i % 2 == 0 ? $"\"id\": \"{place.Id}\", " : "";
            Line($"    {{ {own}\"name\": {Quoted(place.Name)}, \"kind\": \"{place.Kind}\", \"x\": {place.Column}, \"y\": {place.Row} }}{(i + 1 < Places.Count ? "," : "")}{(i % 11 == 3 ? "  // " + place.Name : "")}");
        }
        Line($"  ]");
        Line($"}}");
        return text.ToString();
    }

    private static readonly JsonSerializerOptions Readable = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    private static string Quoted(string text) => JsonSerializer.Serialize(text, Readable);

    /// <summary>Writes the map's two files into <paramref name="folder"/> (made if missing); returns world.json's path.</summary>
    public string Write(string folder, string? world = null)
    {
        Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Combine(folder, "land.txt"), Land);
        var file = Path.Combine(folder, ModMapReader.FileName);
        File.WriteAllText(file, world ?? World());
        return file;
    }
}
