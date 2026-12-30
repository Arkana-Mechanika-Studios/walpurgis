using System.Buffers.Binary;
using System.Globalization;
using System.Text;
using Darklands.Content;
using Darklands.Content.Formats.World;
using Darklands.Content.Maps;
using Darklands.Core;
using Darklands.Core.Characters;
using Darklands.Core.Randomness;
using Darklands.Core.Time;
using Darklands.Core.World;

namespace Darklands.Cards.Tests;

/// <summary>
/// A small map for the tests of the mods' second map, and records in the form of the game's own files for it to copy from. Everything here is
/// made up: no name, number or picture of the land comes from the game.
/// <para>
/// Forty squares by sixty-four: a mainland with two cities and one place of each kind, the sea to the east, and in it an island with a third
/// city, to which ships sail.
/// </para>
/// </summary>
internal static class MadeUpMap
{
    public const string Mod = "test-land", Id = "northland", FullName = Mod + ":" + Id;

    public const int Columns = 40, Rows = 64;

    /// <summary>The cities by their numbers.</summary>
    public const int Harbour = 0, Hill = 1, Isle = 2;

    /// <summary>The city of the game each of them is like.</summary>
    private static readonly int[] Like = [12, 12, 50];

    /// <summary>The land as the author draws it, a row at a time.</summary>
    public static string[] Land()
    {
        var land = Enumerable.Range(0, Rows).Select(_ => (new string('_', 30) + "~~~~~~~~~~").ToCharArray()).ToArray();
        void Fill(int column, int row, int columns, int rows, char letter)
        {
            for (var r = row; r < row + rows; r++)
            {
                Array.Fill(land[r], letter, column, columns);
            }
        }
        // the island
        Fill(33, 24, 6, 16, '.');
        // a little of every other kind of land, off the ways
        "=-m%gl.;,:sStTwWrRcCaA+fH".CopyTo(0, land[60], 2, 25);
        foreach (var (column, row, exitRow) in new[] { (20, 12, 15), (12, 40, 43), (35, 30, 33) })
        {
            Fill(column - 1, row - 1, 3, 3, '*');
            land[exitRow][column] = '+';
        }
        return [.. land.Select(r => new string(r))];
    }

    /// <summary>
    /// The places: one of each kind, on three rows in the middle of the mainland, five squares apart: a step into a village looks four
    /// squares around, as one into a city does, and enters the place with the lowest number there.
    /// </summary>
    public static IEnumerable<(MapPlaceKind Kind, int X, int Y)> Places =>
        MapPlaceKind.All.Where(k => !StoryOnly.Contains(k.Word)).Select((kind, i) => (kind, 9 + i % 5 * 5, 20 + i / 5 * 6));

    /// <summary>The kinds the map has only for the main story (<see cref="StoryWorld"/>).</summary>
    private static readonly string[] StoryOnly = ["templar-fortress", "last-castle"];

    /// <summary>
    /// The map with all the game's main story needs, further south: the fortress (number 107), the castle (108), a second devil's stone (109)
    /// and a second place for the sabbat (110); the first of each is at 95 and 106.
    /// </summary>
    public static string StoryWorld(params string[] without)
    {
        string[] more =
        [
            """{ "id": "fortress", "name": "The Fortress", "kind": "templar-fortress", "x": 9, "y": 50 }""",
            """{ "id": "castle", "name": "The Castle", "kind": "last-castle", "x": 15, "y": 50 }""",
            """{ "id": "stone", "name": "The Second Stone", "kind": "devils-stone", "x": 21, "y": 50 }""",
            """{ "id": "field", "name": "The Second Field", "kind": "sabbat-site", "x": 27, "y": 50 }""",
        ];
        var kept = more.Where(place => !without.Any(kind => place.Contains($"\"{kind}\"", StringComparison.Ordinal))).ToList();
        var places = World(without);
        var end = places.LastIndexOf(']');
        return kept.Count == 0 ? places : places[..end].TrimEnd() + ",\n    " + string.Join(",\n    ", kept) + "\n  " + places[end..];
    }

    /// <summary>The map file, without the kinds in <paramref name="without"/>.</summary>
    public static string World(params string[] without) => $$"""
        {
          // a comment, and a comma too many: both are fine
          "id": "{{Id}}", "number": 3, "name": "The Northland", "about": "for the tests", "map": "terrain.txt",
          "cities": [
            { "id": "harbour", "name": "Harbour Town", "fullName": "The Harbour Town", "like": {{Like[0]}}, "x": 20, "y": 12, "exit": [20, 15],
              "size": 6, "docks": ["isle"], "description": "Ships lie here.", "names": { "market": "Fish Market", "inn": "Blue Whale" } },
            { "id": "hill", "name": "Hill Town", "like": {{Like[1]}}, "x": 12, "y": 40, "exit": [12, 43] },
            { "id": "isle", "name": "Isle Town", "like": {{Like[2]}}, "x": 35, "y": 30, "exit": [35, 33], "docks": ["harbour"] },
          ],
          "places": [
            {{string.Join(",\n    ", Places.Where(p => !without.Contains(p.Kind.Word)).Select(p =>
                string.Create(CultureInfo.InvariantCulture, $$"""{ "name": "The {{p.Kind.Word}}", "kind": "{{p.Kind.Word}}", "x": {{p.X}}, "y": {{p.Y}} }""")))}}
          ]
        }
        """;

    /// <summary>A mod.json with the map and nothing else.</summary>
    public static string Manifest(string map = "{ \"newGame\": \"harbour\" }", string more = "") => $$"""
        { "spec": 1, "id": "{{Mod}}", "name": "Test Land", "version": "1.0.0", "description": "A made-up land.", "authors": ["a tester"], "licence": "CC0-1.0", "engine": ">=1.3",
          "kinds": ["world"], {{more}} "maps": { "{{Id}}": {{map}} } }
        """;

    /// <summary>The mod in a folder of its own, deleted at the end of the run.</summary>
    public static string Write(string? world = null, string? land = null, string? manifest = null)
    {
        var folder = Path.Combine(TempCopies.Create("rw-map-"), Mod);
        var map = Directory.CreateDirectory(Path.Combine(folder, "world", Id)).FullName;
        File.WriteAllText(Path.Combine(folder, "mod.json"), manifest ?? Manifest());
        File.WriteAllText(Path.Combine(map, "world.json"), world ?? World());
        File.WriteAllText(Path.Combine(map, "terrain.txt"), land ?? string.Join("\n", Land()) + "\n");
        return folder;
    }

    /// <summary>The map of the mod in <paramref name="folder"/>, which must be without a fault.</summary>
    public static ModMap Read(string folder)
    {
        var problems = new List<string>();
        var map = ModMapReader.Read(folder, Mod, Id, problems, []);
        Assert.Empty(problems);
        return map!;
    }

    /// <summary>The finished world of <paramref name="map"/>, made from the made-up records.</summary>
    public static WorldData Finished(ModMap map) => GameData.MapWorldOf(Home, map, ModMapBuilder.Build(map, GameCities, GamePlaces));

    /// <summary>The finished world of the map without some kinds of places.</summary>
    public static WorldData FinishedWithout(params string[] kinds) => Finished(Read(Write(World(kinds))));

    /// <summary>A game on <paramref name="world"/>: four adventurers in a city, or on the road at a square (−1).</summary>
    public static GameState Game(WorldData world, int city = Harbour, uint seed = 1)
    {
        var state = new GameState(new MscRandom(seed))
        {
            Data = world, Party = DefaultParty.Create(7, QuickstartTestNames.All), Date = new GameDate(9, 10, 5, 1402), CurrentLocation = city,
        };
        state.Locations.AddRange(world.CreateLocations());
        state.MapPosition = new MapPosition(18, 30);
        return state;
    }

    // ---- made-up records in the form of the game's files ----

    private const int PlaceSize = 0x3A;

    /// <summary>The kinds the game keeps closed until a story opens them.</summary>
    private static readonly string[] Closed = ["dragon-lair", "devils-stone"];

    /// <summary>The cards of the main story's places, which its rules know by their numbers.</summary>
    private static readonly Dictionary<string, int> StoryCards = new() { ["sabbat-site"] = 0x13D, ["templar-fortress"] = 0x12A, ["last-castle"] = 0x158 };

    /// <summary>A game of 92 cities without a map of its own: what stands behind the mod's map.</summary>
    public static WorldData Home { get; } = new(new DarklandCitiesDecoder().Decode(GameCities, "DARKLAND.CTY"),
        new DarklandLocationsDecoder().Decode(GamePlaces, "DARKLAND.LOC"), new DarklandList("DARKLAND.LST",
            [.. Enumerable.Range(0, 200).Select(code => new DarklandItemDefinition(code, $"item {code}", "", code, [0, 0, 0, 0, 0], 1, 20, 1, 0, 0, 1))], [], []),
        new DarklandDescriptions("DARKLAND.DSC", []), [], new(() => throw new NotSupportedException("no words of the game here")));

    /// <summary>Cities as DARKLAND.CTY has them: every name says which city and which field it is; even ones have a harbour.</summary>
    public static byte[] GameCities
    {
        get
        {
            var file = new byte[1 + Location.CityCount * CityRecord.Size];
            file[0] = Location.CityCount;
            for (var i = 0; i < Location.CityCount; i++)
            {
                var record = file.AsSpan(1 + i * CityRecord.Size, CityRecord.Size);
                Text(record, $"Home{i}");
                Text(record[0x20..], $"Home{i} the Long");
                BinaryPrimitives.WriteInt16LittleEndian(record[0x40..], (short)(3 + i % 6));
                for (var port = 0; port < 5; port++)
                {
                    BinaryPrimitives.WriteInt16LittleEndian(record[(0x4A + 2 * port)..], (short)(80 + port));
                }
                BinaryPrimitives.WriteInt16LittleEndian(record[0x56..], (short)i);
                BinaryPrimitives.WriteInt16LittleEndian(record[0x5E..], (short)(i % 2 == 0 ? (int)CityContents.Docks | 1 : 1));
                for (var name = 0; name < 16; name++)
                {
                    Text(record[(0x6E + 0x20 * name)..], $"Home{i} Field{name}");
                }
            }
            return file;
        }
    }

    /// <summary>
    /// Places as DARKLAND.LOC has them: 92 cities, then every kind in turn. The first of each kind is unlike the others: it opens card 90, and
    /// they open card 100 and their icon.
    /// </summary>
    public static byte[] GamePlaces
    {
        get
        {
            var file = new byte[2 + Location.GameCount * PlaceSize];
            BinaryPrimitives.WriteInt16LittleEndian(file, Location.GameCount);
            for (var i = 0; i < Location.GameCount; i++)
            {
                var record = file.AsSpan(2 + i * PlaceSize, PlaceSize);
                var kind = i < Location.CityCount ? null : MapPlaceKind.All[(i - Location.CityCount) % MapPlaceKind.All.Count];
                var first = kind is not null && i < Location.CityCount + MapPlaceKind.All.Count;
                void Word(Span<byte> r, int offset, int value) => BinaryPrimitives.WriteInt16LittleEndian(r[offset..], (short)value);
                Word(record, 0, kind?.Icon ?? 0);
                Word(record, 4, i);
                Word(record, 6, 2 * i);
                Word(record, 0x0A, first ? 1 : 3);
                Word(record, 0x0C, first ? 90 : kind is not null && Closed.Contains(kind.Word) ? NewPlace.Closed
                    : kind is not null && StoryCards.TryGetValue(kind.Word, out var card) ? card : 100 + (kind?.Icon ?? 0));
                Word(record, 0x0E, NewPlace.Closed);
                record[0x11] = 1;
                Word(record, 0x18, -1);
                Text(record[0x26..], $"Home{i}");
            }
            return file;
        }
    }

    private static void Text(Span<byte> field, string text) => Encoding.ASCII.GetBytes(text).CopyTo(field);
}
