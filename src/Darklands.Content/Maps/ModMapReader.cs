using System.Text.Json;
using System.Text.RegularExpressions;
using Darklands.Core;
using Darklands.Core.Time;
using Darklands.Core.World;

namespace Darklands.Content.Maps;

/// <summary>
/// Reads a map of a mod: <c>world/&lt;id&gt;/world.json</c> and the terrain file it names (docs/MODS.md "A map of your own"). It checks what
/// the files alone can tell: that everything needed is there, in the right form and within the game's numbers. Whether the party can come to a
/// city or a place is asked afterwards, on the finished map (Simulation's <c>ModMapCheck</c>).
/// </summary>
/// <remarks>
/// A problem leaves the whole mod out; a warning tells the author something and changes nothing. Each is a sentence that follows
/// <c>my-mod: map "northland": </c>.
/// </remarks>
// Not in the original: the 1.3 mods' second map.
public sealed partial class ModMapReader
{
    /// <summary>The folder of a mod its maps are in, each in a folder of its own.</summary>
    public const string Folder = "world";

    /// <summary>The file that describes a map.</summary>
    public const string FileName = "world.json";

    /// <summary>How many cities a map has: the nearest one is always asked for, so one more than the city the party is in.</summary>
    public const int LeastCities = 2, MostCities = Location.CityCount;

    /// <summary>How many other places a map may have: the game's 414 less the 92 cities.</summary>
    public const int MostPlaces = Location.GameCount - Location.CityCount;

    /// <summary>The ports a city of the game may offer: its ships' and the passages to the game's own lands together.</summary>
    public const int MostPorts = 4;

    /// <summary>The most borders the file of a map may have.</summary>
    public const int MostBorders = 16;

    /// <summary>The game's sizes: a city's.</summary>
    public const int SmallestCity = 3, LargestSize = 8;

    // and of any other place, up to the same
    private const int SmallestPlace = 1;

    private static readonly string[] MapKeys = ["id", "number", "name", "about", "map", "smallMap", "tiles", "crossings", "borders", "cities", "places"];
    private static readonly string[] CityKeys =
        ["id", "name", "fullName", "like", "x", "y", "exit", "size", "rule", "fair", "buildings", "shops", "docks", "description", "names", "changesHands"];
    private static readonly string[] PlaceKeys = ["id", "name", "kind", "x", "y", "size"];

    /// <summary>The largest picture for the small map, a side: eight times the frame it is shown in.</summary>
    public const int MostSmallMapSide = 8 * SmallMapArea.FrameSide;

    // how far a picture's proportions may be from the land's before its author is told, as a part of one
    private const double ProportionTolerance = 0.05;

    private static readonly JsonDocumentOptions Loose = new() { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true };

    [GeneratedRegex("^[a-z0-9-]{1,40}$", RegexOptions.CultureInvariant)]
    private static partial Regex IdForm();

    // the mod's folder, and the map's in it ("world/northland")
    private readonly string _modFolder, _folder;
    private readonly MapFindings _found;
    private readonly IReadOnlyDictionary<string, string>? _unsaved;
    private readonly HashSet<string> _ids = new(StringComparer.Ordinal);

    private ModMapReader(string modFolder, string folder, MapFindings found, IReadOnlyDictionary<string, string>? unsaved) =>
        (_modFolder, _folder, _found, _unsaved) = (modFolder, folder, found, unsaved);

    /// <summary>Whether a text can be the id of a map, a city or a place: small letters, digits and <c>-</c>.</summary>
    public static bool IsValidId(string id) => IdForm().IsMatch(id);

    /// <summary>
    /// The map in the folder <c>world/<paramref name="id"/></c> of the mod <paramref name="modId"/> at <paramref name="modFolder"/>, or null when
    /// it cannot be used: <paramref name="problems"/> then say why.
    /// </summary>
    public static ModMap? Read(string modFolder, string modId, string id, List<string> problems, List<string> warnings)
    {
        ArgumentNullException.ThrowIfNull(problems);
        ArgumentNullException.ThrowIfNull(warnings);
        var found = new MapFindings();
        var map = Read(modFolder, modId, id, found);
        var (wrong, known) = found.Words();
        problems.AddRange(wrong);
        warnings.AddRange(known);
        return map;
    }

    /// <summary>
    /// The same with what each sentence is about (the Workshop's page of maps): added to <paramref name="found"/>. A text of
    /// <paramref name="unsaved"/>, by its path in the mod, stands in for that file (<see cref="ModManifest.Unsaved"/>).
    /// </summary>
    public static ModMap? Read(string modFolder, string modId, string id, MapFindings found, IReadOnlyDictionary<string, string>? unsaved = null)
    {
        ArgumentNullException.ThrowIfNull(modFolder);
        return Read(modFolder, $"{Folder}/{id}", modId, id, found, unsaved);
    }

    /// <summary>
    /// The map in any <paramref name="folder"/>, read as it will be once it is in the mod <paramref name="modId"/> as <paramref name="id"/>
    /// (the Workshop, before it brings a map in).
    /// </summary>
    public static ModMap? ReadFolder(string folder, string modId, string id, MapFindings found)
    {
        var whole = Path.TrimEndingDirectorySeparator(Path.GetFullPath(folder));
        return Read(Path.GetDirectoryName(whole) ?? whole, Path.GetFileName(whole), modId, id, found, unsaved: null);
    }

    private static ModMap? Read(string modFolder, string folder, string modId, string id, MapFindings found, IReadOnlyDictionary<string, string>? unsaved)
    {
        ArgumentNullException.ThrowIfNull(found);
        var file = Path.Combine(modFolder, folder, FileName);
        var held = unsaved?.GetValueOrDefault($"{folder}/{FileName}");
        if (held is null && !File.Exists(file))
        {
            found.Problem($"there is no {folder}/{FileName}");
            return null;
        }
        if (held is null && NotRead(modFolder, $"{folder}/{FileName}") is { } why)
        {
            found.Problem(why);
            return null;
        }
        var before = found.Problems;
        var text = "";
        try
        {
            text = held ?? File.ReadAllText(file);
            using var document = JsonDocument.Parse(text, Loose);
            var map = new ModMapReader(modFolder, folder, found, unsaved).ReadMap(document.RootElement, modId, id);
            return found.Problems == before ? map : null;
        }
        catch (InvalidOperationException)
        {
            // (what was being read is the town or place it is about)
            found.Problem(HalfLetter(text) is var (line, written)
                ? $"{FileName}, line {line}: \"{written}\" is only half of a letter; write the letter itself, or both of its halves"
                : $"{FileName} has a text the program cannot read");
            found.About = null;
        }
        catch (JsonException e)
        {
            found.Problem($"{FileName}, line {(e.LineNumber ?? 0) + 1}: this is not JSON the program can read ({e.Message.Split(" LineNumber:")[0]})");
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            found.Problem($"{FileName} cannot be read: {e.Message}");
        }
        return null;
    }

    // the first "\ud83d" of a file that has not its other half beside it, and its line; null: there is none
    private static (int Line, string Written)? HalfLetter(string text)
    {
        // (what follows a backslash is taken with it: "\\ud83d" is a backslash and a word)
        foreach (var match in HalfForm().EnumerateMatches(text))
        {
            var written = text.Substring(match.Index, match.Length);
            if (written.Length == 6)
            {
                return (text.AsSpan(0, match.Index).Count('\n') + 1, written);
            }
        }
        return null;
    }

    // a whole letter in two halves, one half alone, or any other word that begins with a backslash
    [GeneratedRegex(@"\\u[dD][89abAB][0-9a-fA-F]{2}\\u[dD][c-fC-F][0-9a-fA-F]{2}|\\u[dD][89a-fA-F][0-9a-fA-F]{2}|\\.", RegexOptions.CultureInvariant)]
    private static partial Regex HalfForm();

    // why a file of the map must not be read, or null: it is behind a link (the mod's content hash would not have it), or too large
    private static string? NotRead(string modFolder, string path) => ModLimits.LinkOnTheWay(modFolder, path) is { } link
        ? $"{link} is a link, and the game never follows one: put the files themselves into the mod"
        : ModLimits.TextFileProblem(Path.Combine(modFolder, path));

    private ModMap? ReadMap(JsonElement root, string modId, string id)
    {
        if (root.ValueKind != JsonValueKind.Object)
        {
            _found.Problem($"{FileName} must be an object, {{ \"id\": ... }}");
            return null;
        }
        WarnOfUnknown(root, MapKeys, FileName);
        var written = Text(root, "id", "");
        if (written is not null && written != id)
        {
            _found.Problem($"the folder is \"{id}\" but {FileName} says \"id\": \"{written}\"; make them the same");
        }
        var number = Number(root, "number", "", 1, int.MaxValue, "a whole number from 1") ?? 0;
        var name = Text(root, "name", "");
        if (name is not null)
        {
            CheckName(name, "", "name", ModMapBuilder.MostLongName);
        }
        var terrain = ReadTerrain(root);
        // (before anything can end the reading: these are shown, and judged, for a map that is not finished too)
        _found.Pictures = new MapOwnPictures(terrain is null ? null : ReadSmallMap(root, terrain), ReadTiles(root));
        var cities = List(root, "cities");
        if (cities.Count < LeastCities)
        {
            // (read on: the author mends what else is wrong before he has all his towns)
            _found.Topic = MapTopic.Unfinished;
            _found.Problem($"it is not finished: it has {(cities.Count == 0 ? "no town" : "only one town")} yet, and a map needs at least two");
            _found.Topic = MapTopic.None;
        }
        else if (cities.Count > MostCities)
        {
            _found.Problem($"a map has {LeastCities} to {MostCities} cities; this one has {cities.Count}");
            return null;
        }
        var places = root.TryGetProperty("places", out _) ? List(root, "places") : [];
        if (places.Count > MostPlaces)
        {
            _found.Problem($"a map has at most {MostPlaces} places besides its cities; this one has {places.Count}");
            return null;
        }
        // the cities' ids first: docks and crossings name them, in any order
        var numbers = new Dictionary<string, int>(StringComparer.Ordinal);
        for (var i = 0; i < cities.Count; i++)
        {
            _found.About = i;
            if (cities[i].ValueKind == JsonValueKind.Object && ReadId(cities[i], $"city {i + 1}") is { } cityId)
            {
                numbers[cityId] = i;
            }
        }
        _found.About = null;
        var crossings = ReadCrossings(root, numbers);
        var borders = ReadBorders(root, modId, id, terrain);
        var readCities = cities.Select((c, i) => About(i, () => ReadCity(c, i, numbers, crossings))).ToList();
        var readPlaces = places.Select((p, i) => About(Location.CityCount + i, () => ReadPlace(p, i))).ToList();
        if (_found.Problems > 0 || terrain is null)
        {
            return null;
        }
        foreach (var (city, i) in readCities.Select((c, i) => (c!, i)).Where(c => c.Item1.ChangesHands && (c.Item1.Names[0] is null || c.Item1.Names[1] is null)))
        {
            _found.Warning($"city \"{city.Id}\" has \"changesHands\", but its \"names\" have no {(city.Names[0] is null ? "\"leader\"" : "\"ruler\"")}: the texts then say "
                + $"\"{CityNames.All[city.Names[0] is null ? 0 : 1].Plain}\"", i);
        }
        return new ModMap($"{modId}:{id}", id, number, name!, terrain, readCities!, readPlaces!, crossings)
        {
            SmallMap = _found.Pictures.SmallMap, Tiles = _found.Pictures.Tiles, Borders = borders,
        };
    }

    // reads one city or place: what is found meanwhile is about it
    private T About<T>(int number, Func<T> read)
    {
        _found.About = number;
        var done = read();
        _found.About = null;
        return done;
    }

    // ---- the land ----

    private MapTerrain? ReadTerrain(JsonElement root)
    {
        if (Text(root, "map", "") is not { } file)
        {
            return null;
        }
        var held = _unsaved?.GetValueOrDefault($"{_folder}/{file}");
        // the file is one of the map's own folder: no path leads out of a mod
        if (file.Length == 0 || file != Path.GetFileName(file) || file is "." or ".." || held is null && !File.Exists(Path.Combine(_modFolder, _folder, file)))
        {
            _found.Problem($"the terrain file \"{file}\" is not in the map's folder");
            return null;
        }
        if (held is null && NotRead(_modFolder, $"{_folder}/{file}") is { } why)
        {
            _found.Problem(why);
            return null;
        }
        var problems = new List<string>();
        var terrain = MapTerrain.Parse(held ?? File.ReadAllText(Path.Combine(_modFolder, _folder, file)), problems);
        problems.ForEach(p => _found.Problem(p));
        return terrain;
    }

    /// <summary>
    /// The size of a picture for the small map (F6) when it can be shown: a PNG of at most <see cref="MostSmallMapSide"/> a side; null with the
    /// reason in words otherwise. Reads only the first bytes.
    /// </summary>
    public static (int Width, int Height)? SmallMapSize(string path, out string? problem)
    {
        if (PngHeader.Size(path, out problem) is not var (width, height))
        {
            return null;
        }
        if (width < 1 || height < 1 || width > MostSmallMapSide || height > MostSmallMapSide)
        {
            problem = $"it is {width}x{height}; the most is {MostSmallMapSide}x{MostSmallMapSide}";
            return null;
        }
        return (width, height);
    }

    // "tiles": the author's own pictures for the land, seen on this map only. Whatever is wrong with them is a warning: the game's own stand
    // in.
    private MapTileFiles? ReadTiles(JsonElement root)
    {
        if (!root.TryGetProperty("tiles", out var named))
        {
            return null;
        }
        _found.Topic = MapTopic.Tiles;
        var files = MapTileReader.Read(_modFolder, _folder, named, _found, _unsaved);
        _found.Topic = MapTopic.None;
        return files;
    }

    // "smallMap": the author's own picture of the land for F6. Whatever is wrong with it is a warning: the program then draws the land itself.
    private string? ReadSmallMap(JsonElement root, MapTerrain terrain)
    {
        if (!root.TryGetProperty("smallMap", out var named))
        {
            return null;
        }
        _found.Topic = MapTopic.SmallMap;
        var path = SmallMapFile(named, terrain);
        _found.Topic = MapTopic.None;
        return path;
    }

    private string? SmallMapFile(JsonElement named, MapTerrain terrain)
    {
        string? Drawn(string why)
        {
            _found.Warning($"{why}; the program draws the small map itself");
            return null;
        }
        // one of the map's own folder, as the terrain file is
        if (ModLimits.TextOf(named) is not { } file || !ModLimits.IsName(file))
        {
            return Drawn("\"smallMap\" must be the name of a PNG picture in the map's folder");
        }
        var path = Path.Combine(_modFolder, _folder, file);
        if (ModLimits.LinkOnTheWay(_modFolder, $"{_folder}/{file}") is { } link)
        {
            return Drawn($"{link} is a link, and the game never follows one");
        }
        if (SmallMapSize(path, out var problem) is not var (width, height))
        {
            return Drawn($"the picture for the small map, \"{file}\", cannot be shown: {problem}");
        }
        var area = SmallMapArea.Of(terrain.Columns, terrain.Rows);
        var said = $"the picture for the small map, \"{file}\", is {width}x{height}";
        var best = $"{4 * area.Width}x{4 * area.Height}";
        var proportion = (double)width / height * area.Height / area.Width;
        if (Math.Abs(proportion - 1) > ProportionTolerance)
        {
            _found.Warning($"{said}; the land is shown {area.Width} dots wide and {area.Height} high, so it is {(proportion > 1 ? "squeezed" : "stretched")} sideways "
                + $"and the towns stand wrong on it unless you drew it so; {best} is a good size");
        }
        else if (width < area.Width || height < area.Height)
        {
            _found.Warning($"{said}, smaller than it is shown ({area.Width}x{area.Height}); {best} is a good size");
        }
        return path;
    }

    // ---- the cities ----

    private ModMapCity? ReadCity(JsonElement e, int index, Dictionary<string, int> numbers, List<ModMapCrossing> crossings)
    {
        if (!IsObject(e, $"city {index + 1}"))
        {
            return null;
        }
        var id = e.TryGetProperty("id", out var i) && i.ValueKind == JsonValueKind.String ? i.GetString()! : "";
        var where = id.Length > 0 ? $"city \"{id}\"" : $"city {index + 1}";
        WarnOfUnknown(e, CityKeys, where);
        var name = Text(e, "name", where) ?? "";
        CheckName(name, where, "name", ModMapBuilder.MostName);
        var fullName = e.TryGetProperty("fullName", out _) ? Text(e, "fullName", where) ?? "" : name;
        CheckName(fullName, where, "fullName", ModMapBuilder.MostLongName);
        int? like = e.TryGetProperty("like", out _) ? Number(e, "like", where, 0, Location.CityCount - 1, "a number from 0 to 91, a city of the game") : null;
        var (x, y) = Square(e, where);
        var (exitX, exitY) = Exit(e, where);
        var size = e.TryGetProperty("size", out _) ? Number(e, "size", where, SmallestCity, LargestSize, $"a whole number from {SmallestCity} to {LargestSize}") : null;
        var docks = ReadDocks(e, where, id, numbers);
        var passages = crossings.Count(c => c.City == index);
        if (docks.Count + passages > MostPorts)
        {
            _found.Problem($"{where} has {docks.Count} docks and {passages} crossings, and a harbour of the game has room for {MostPorts} together");
        }
        var description = e.TryGetProperty("description", out _) ? Text(e, "description", where) ?? "" : "";
        CheckName(description, where, "description", ModMapBuilder.MostDescription);
        var (own, changesHands) = (ReadTownSet(e, where), Flag(e, "changesHands", where));
        if (changesHands && own.Rule is not (null or TownRule.Named))
        {
            _found.Warning($"{where}: with \"changesHands\" the texts call its lord by the names you give, so its \"rule\" has no use");
        }
        return new ModMapCity(id, name, fullName, like, x, y, exitX, exitY, size, docks, description, ReadNames(e, where), changesHands, own);
    }

    // what the author says himself of its rule, its fair, its buildings and its shops
    private TownSet ReadTownSet(JsonElement e, string where)
    {
        TownRule? rule = null;
        if (e.TryGetProperty("rule", out _) && Text(e, "rule", where) is { } said)
        {
            rule = TownSet.RuleWords.Where(r => r.Word == said).Select(r => (TownRule?)r.Rule).FirstOrDefault();
            if (rule is null)
            {
                _found.Problem($"{where}: no \"rule\" is called \"{said}\"; it can be {string.Join(", ", TownSet.RuleWords.Select(r => r.Word))}");
            }
        }
        int? fair = e.TryGetProperty("fair", out _)
            ? Number(e, "fair", where, TownSet.NoFair, GameDate.MonthsPerYear, "the month of its fair, a whole number from 1 to 12, or 0 for a town without one") : null;
        return new(rule, fair, ReadBuildings(e, where), ReadShops(e, where));
    }

    private CityContents? ReadBuildings(JsonElement e, string where)
    {
        if (!e.TryGetProperty("buildings", out var list))
        {
            return null;
        }
        if (list.ValueKind != JsonValueKind.Array || list.EnumerateArray().Any(b => b.ValueKind != JsonValueKind.String))
        {
            _found.Problem($"{where}: \"buildings\" must be a list of words, [\"townHall\", \"university\"]");
            return null;
        }
        var (has, sound) = (default(CityContents), true);
        foreach (var word in list.EnumerateArray().Select(b => b.GetString()!))
        {
            if (TownSet.BuildingWords.FirstOrDefault(b => b.Word == word) is { Word: not null } known)
            {
                has |= known.Building;
            }
            else if (TownSet.Everywhere.Contains(word))
            {
                _found.Warning($"{where}: every town has a market, a square, a church and an inn, so \"buildings\" need not say \"{word}\"");
            }
            else if (word == "docks")
            {
                _found.Warning($"{where}: \"buildings\" says docks, but a town has them by its ships: with a city in its \"docks\", or a crossing from it");
            }
            else
            {
                sound = false;
                _found.Problem($"{where}: no building is called \"{word}\"; it can be {string.Join(", ", TownSet.BuildingWords.Select(b => b.Word))}");
            }
        }
        // (with a word wrong, what is missing may be the one meant)
        if (sound && TownSet.WhyNot(has) is { } why)
        {
            _found.Problem($"{where}: {why}");
        }
        return has;
    }

    private Dictionary<CityShop, int>? ReadShops(JsonElement e, string where)
    {
        if (!e.TryGetProperty("shops", out var given))
        {
            return null;
        }
        if (given.ValueKind != JsonValueKind.Object)
        {
            _found.Problem($"{where}: \"shops\" must be an object, {{ \"blacksmith\": {TownSet.UsualQuality} }}");
            return null;
        }
        var shops = new Dictionary<CityShop, int>();
        foreach (var word in given.EnumerateObject().Select(p => p.Name).Where(n => n != "//").Distinct(StringComparer.Ordinal))
        {
            if (TownSet.ShopWords.FirstOrDefault(s => s.Word == word) is { Word: not null } known)
            {
                if (Number(given, word, $"{where}, \"shops\"", TownSet.WorstShop, TownSet.BestShop,
                    $"how good it is, a whole number from {TownSet.WorstShop} to {TownSet.BestShop}" + (known.Always ? "" : "; for a town without one, leave it out")) is { } quality)
                {
                    shops[known.Shop] = quality;
                }
            }
            else if (word is "gunsmith" or "jeweller")
            {
                _found.Warning($"{where}: no menu of the game leads to a {word}, so \"shops\" need not say it");
            }
            else
            {
                _found.Problem($"{where}: no shop is called \"{word}\"; it can be {string.Join(", ", TownSet.ShopWords.Select(s => s.Word))}");
            }
        }
        return shops;
    }

    private List<int> ReadDocks(JsonElement e, string where, string own, Dictionary<string, int> numbers)
    {
        var docks = new List<int>();
        if (!e.TryGetProperty("docks", out var list))
        {
            return docks;
        }
        if (list.ValueKind != JsonValueKind.Array || list.EnumerateArray().Any(d => d.ValueKind != JsonValueKind.String))
        {
            _found.Problem($"{where}: \"docks\" must be a list of the ids of this map's cities");
            return docks;
        }
        foreach (var port in list.EnumerateArray().Select(d => d.GetString()!).Distinct(StringComparer.Ordinal))
        {
            if (!numbers.TryGetValue(port, out var number))
            {
                _found.Problem($"{where}: \"docks\" names \"{port}\", no city of this map");
            }
            else if (port == own)
            {
                _found.Problem($"{where}: a city cannot be its own port");
            }
            else
            {
                docks.Add(number);
            }
        }
        return docks;
    }

    private string?[] ReadNames(JsonElement e, string where)
    {
        var names = new string?[CityNames.All.Count];
        if (!e.TryGetProperty("names", out var given))
        {
            return names;
        }
        if (given.ValueKind != JsonValueKind.Object)
        {
            _found.Problem($"{where}: \"names\" must be an object, {{ \"market\": \"Old Market\" }}");
            return names;
        }
        WarnOfUnknown(given, [.. CityNames.All.Select(n => n.Word).OfType<string>()], $"{where}, \"names\"");
        for (var i = 0; i < names.Length; i++)
        {
            if (CityNames.All[i].Word is { } word && given.TryGetProperty(word, out _) && Text(given, word, where) is { } name)
            {
                CheckName(name, where, word, ModMapBuilder.MostLongName);
                names[i] = name;
            }
        }
        return names;
    }

    private List<ModMapCrossing> ReadCrossings(JsonElement root, Dictionary<string, int> numbers)
    {
        var crossings = new List<ModMapCrossing>();
        if (!root.TryGetProperty("crossings", out _))
        {
            return crossings;
        }
        foreach (var e in List(root, "crossings"))
        {
            if (!IsObject(e, "a crossing"))
            {
                continue;
            }
            var city = Text(e, "city", "a crossing");
            var homeCity = Number(e, "homeCity", "a crossing", 0, Location.CityCount - 1, "a number from 0 to 91, a city of the game");
            if (city is not null && !numbers.ContainsKey(city))
            {
                _found.Problem($"a crossing names \"{city}\", no city of this map");
            }
            else if (city is not null && homeCity is { } home && !crossings.Contains(new(numbers[city], home)))
            {
                crossings.Add(new(numbers[city], home));
            }
        }
        return crossings;
    }

    // ---- the places ----

    private ModMapPlace? ReadPlace(JsonElement e, int index)
    {
        if (!IsObject(e, $"place {index + 1}"))
        {
            return null;
        }
        var named = e.TryGetProperty("name", out var n) && n.ValueKind == JsonValueKind.String ? n.GetString()! : "";
        var where = named.Length > 0 ? $"place \"{named}\"" : $"place {index + 1}";
        WarnOfUnknown(e, PlaceKeys, where);
        var name = Text(e, "name", where) ?? "";
        CheckName(name, where, "name", ModMapBuilder.MostName);
        var id = e.TryGetProperty("id", out _) ? ReadId(e, where) : null;
        var word = Text(e, "kind", where);
        var kind = word is null ? null : MapPlaceKind.Of(word);
        if (word is not null && kind is null)
        {
            _found.Problem($"{where}: no kind \"{word}\"; it can be {string.Join(", ", MapPlaceKind.All.Select(k => k.Word))}");
        }
        var (x, y) = Square(e, where);
        var size = e.TryGetProperty("size", out _) ? Number(e, "size", where, SmallestPlace, LargestSize, $"a whole number from {SmallestPlace} to {LargestSize}") : null;
        return kind is null ? null : new ModMapPlace(id, name, kind, x, y, size);
    }

    // ---- fields ----

    // the ids of cities and places: one list, none twice
    private string? ReadId(JsonElement e, string where)
    {
        if (Text(e, "id", where) is not { } id)
        {
            return null;
        }
        if (!IsValidId(id))
        {
            _found.Problem($"{where}: the id \"{id}\" may have small letters, digits and \"-\"");
            return null;
        }
        if (!_ids.Add(id))
        {
            _found.Problem($"the id \"{id}\" is used twice; cities and places share one list");
            return null;
        }
        return id;
    }

    /// <summary>A name or a line of text goes into the game's own fields: they have so many letters, and only those the game's fonts show.</summary>
    private void CheckName(string text, string where, string field, int most)
    {
        var at = where.Length > 0 ? $"{where}: " : "";
        if (text.Length > most)
        {
            _found.Problem($"{at}\"{field}\" has {text.Length} letters, the game has room for {most}");
        }
        // (the first such letter's place, not the letter: the letter may be the zero, which would end the name in the game's field)
        var strange = text.ToList().FindIndex(c => c == '$' || char.IsControl(c) || GameTextCodec.Decode(GameTextCodec.Encode(c.ToString())) != c.ToString());
        if (strange >= 0)
        {
            _found.Problem($"{at}\"{field}\": the game cannot show {(char.IsControl(text[strange]) ? "a line break, a tab or another control letter" : $"\"{text[strange]}\"")} in it");
        }
    }

    private (int X, int Y) Square(JsonElement e, string where) =>
        (Number(e, "x", where, 0, ClosedPlace.LargestMap, "a whole number") ?? 0, Number(e, "y", where, 0, ClosedPlace.LargestMap, "a whole number") ?? 0);

    private (int X, int Y) Exit(JsonElement e, string where)
    {
        if (e.TryGetProperty("exit", out var exit) && exit.ValueKind == JsonValueKind.Array && exit.GetArrayLength() == 2
            && Whole(exit[0], out var x) && Whole(exit[1], out var y) && x is >= 0 and <= ClosedPlace.LargestMap && y is >= 0 and <= ClosedPlace.LargestMap)
        {
            return (x, y);
        }
        _found.Problem($"{where}: \"exit\" must be the square outside its gate, as [column, row]");
        return default;
    }

    private string? Text(JsonElement e, string key, string where)
    {
        if (e.TryGetProperty(key, out var value) && value.ValueKind == JsonValueKind.String && (value.GetString()!.Length > 0 || key == "description"))
        {
            return value.GetString();
        }
        _found.Problem($"{(where.Length > 0 ? where + ": " : "")}\"{key}\" is missing or is no text");
        return null;
    }

    private int? Number(JsonElement e, string key, string where, int least, int most, string what)
    {
        if (e.TryGetProperty(key, out var value) && Whole(value, out var number) && number >= least && number <= most)
        {
            return number;
        }
        _found.Problem($"{(where.Length > 0 ? where + ": " : "")}\"{key}\" must be {what}");
        return null;
    }

    private bool Flag(JsonElement e, string key, string where)
    {
        if (!e.TryGetProperty(key, out var value))
        {
            return false;
        }
        if (value.ValueKind is not (JsonValueKind.True or JsonValueKind.False))
        {
            _found.Problem($"{where}: \"{key}\" must be true or false");
        }
        return value.ValueKind == JsonValueKind.True;
    }

    private static bool Whole(JsonElement value, out int number)
    {
        number = 0;
        return value.ValueKind == JsonValueKind.Number && value.TryGetInt32(out number);
    }

    private List<JsonElement> List(JsonElement root, string key)
    {
        if (root.TryGetProperty(key, out var list) && list.ValueKind == JsonValueKind.Array)
        {
            return [.. list.EnumerateArray()];
        }
        _found.Problem($"\"{key}\" is missing or is no list, [ ... ]");
        return [];
    }

    private bool IsObject(JsonElement e, string where)
    {
        if (e.ValueKind == JsonValueKind.Object)
        {
            return true;
        }
        _found.Problem($"{where} must be an object, {{ ... }}");
        return false;
    }

    private void WarnOfUnknown(JsonElement e, string[] known, string where)
    {
        foreach (var name in e.EnumerateObject().Select(p => p.Name).Where(n => n != "//" && !known.Contains(n)))
        {
            _found.Warning($"{where} has \"{name}\", which this program does not read");
        }
    }
}
