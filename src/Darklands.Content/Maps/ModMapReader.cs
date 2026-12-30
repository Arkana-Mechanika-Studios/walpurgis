using System.Text.Json;
using System.Text.RegularExpressions;
using Darklands.Core;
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

    /// <summary>The game's sizes: a city's, and any place's.</summary>
    private const int SmallestCity = 3, SmallestPlace = 1, LargestSize = 8;

    private static readonly string[] MapKeys = ["id", "number", "name", "about", "map", "smallMap", "crossings", "cities", "places"];
    private static readonly string[] CityKeys =
        ["id", "name", "fullName", "like", "x", "y", "exit", "size", "docks", "description", "names", "changesHands"];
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
    private readonly List<string> _problems;
    private readonly List<string> _warnings;
    private readonly HashSet<string> _ids = new(StringComparer.Ordinal);

    private ModMapReader(string modFolder, string folder, List<string> problems, List<string> warnings) =>
        (_modFolder, _folder, _problems, _warnings) = (modFolder, folder, problems, warnings);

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
        var folder = Path.Combine(modFolder, Folder, id);
        var file = Path.Combine(folder, FileName);
        if (!File.Exists(file))
        {
            problems.Add($"there is no {Folder}/{id}/{FileName}");
            return null;
        }
        if (NotRead(modFolder, $"{Folder}/{id}/{FileName}") is { } why)
        {
            problems.Add(why);
            return null;
        }
        var before = problems.Count;
        try
        {
            using var document = JsonDocument.Parse(File.ReadAllText(file), Loose);
            var map = new ModMapReader(modFolder, $"{Folder}/{id}", problems, warnings).ReadMap(document.RootElement, modId, id);
            return problems.Count == before ? map : null;
        }
        catch (JsonException e)
        {
            problems.Add($"{FileName}, line {(e.LineNumber ?? 0) + 1}: this is not JSON the program can read ({e.Message.Split(" LineNumber:")[0]})");
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            problems.Add($"{FileName} cannot be read: {e.Message}");
        }
        return null;
    }

    // why a file of the map must not be read, or null: it is behind a link (the mod's content hash would not have it), or too large
    private static string? NotRead(string modFolder, string path) => ModLimits.LinkOnTheWay(modFolder, path) is { } link
        ? $"{link} is a link, and the game never follows one: put the files themselves into the mod"
        : ModLimits.TextFileProblem(Path.Combine(modFolder, path));

    private ModMap? ReadMap(JsonElement root, string modId, string id)
    {
        if (root.ValueKind != JsonValueKind.Object)
        {
            _problems.Add($"{FileName} must be an object, {{ \"id\": ... }}");
            return null;
        }
        WarnOfUnknown(root, MapKeys, FileName);
        var written = Text(root, "id", "");
        if (written is not null && written != id)
        {
            _problems.Add($"the folder is \"{id}\" but {FileName} says \"id\": \"{written}\"; make them the same");
        }
        var number = Number(root, "number", "", 1, int.MaxValue, "a whole number from 1") ?? 0;
        var name = Text(root, "name", "");
        if (name is not null)
        {
            CheckName(name, "", "name", ModMapBuilder.MostLongName);
        }
        var terrain = ReadTerrain(root);
        var cities = List(root, "cities");
        if (cities.Count is < LeastCities or > MostCities)
        {
            _problems.Add($"a map has {LeastCities} to {MostCities} cities; this one has {cities.Count}");
            return null;
        }
        var places = root.TryGetProperty("places", out _) ? List(root, "places") : [];
        if (places.Count > MostPlaces)
        {
            _problems.Add($"a map has at most {MostPlaces} places besides its cities; this one has {places.Count}");
            return null;
        }
        // the cities' ids first: docks and crossings name them, in any order
        var numbers = new Dictionary<string, int>(StringComparer.Ordinal);
        for (var i = 0; i < cities.Count; i++)
        {
            if (cities[i].ValueKind == JsonValueKind.Object && ReadId(cities[i], $"city {i + 1}") is { } cityId)
            {
                numbers[cityId] = i;
            }
        }
        var crossings = ReadCrossings(root, numbers);
        var readCities = cities.Select((c, i) => ReadCity(c, i, numbers, crossings)).ToList();
        var readPlaces = places.Select(ReadPlace).ToList();
        if (_problems.Count > 0 || terrain is null)
        {
            return null;
        }
        foreach (var city in readCities.Where(c => c!.ChangesHands && (c.Names[0] is null || c.Names[1] is null)))
        {
            _warnings.Add($"city \"{city!.Id}\" has \"changesHands\", but its \"names\" have no {(city.Names[0] is null ? "\"leader\"" : "\"ruler\"")}: the texts then say "
                + $"\"{CityNames.All[city.Names[0] is null ? 0 : 1].Plain}\"");
        }
        return new ModMap($"{modId}:{id}", id, number, name!, terrain, readCities!, readPlaces!, crossings) { SmallMap = ReadSmallMap(root, terrain) };
    }

    // ---- the land ----

    private MapTerrain? ReadTerrain(JsonElement root)
    {
        if (Text(root, "map", "") is not { } file)
        {
            return null;
        }
        // the file is one of the map's own folder: no path leads out of a mod
        if (file.Length == 0 || file != Path.GetFileName(file) || file is "." or ".." || !File.Exists(Path.Combine(_modFolder, _folder, file)))
        {
            _problems.Add($"the terrain file \"{file}\" is not in the map's folder");
            return null;
        }
        if (NotRead(_modFolder, $"{_folder}/{file}") is { } why)
        {
            _problems.Add(why);
            return null;
        }
        return MapTerrain.Parse(File.ReadAllText(Path.Combine(_modFolder, _folder, file)), _problems);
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

    // "smallMap": the author's own picture of the land for F6. Whatever is wrong with it is a warning: the program then draws the land itself.
    private string? ReadSmallMap(JsonElement root, MapTerrain terrain)
    {
        if (!root.TryGetProperty("smallMap", out var named))
        {
            return null;
        }
        string? Drawn(string why)
        {
            _warnings.Add($"{why}; the program draws the small map itself");
            return null;
        }
        // one of the map's own folder, as the terrain file is
        if (named.ValueKind != JsonValueKind.String || named.GetString() is not { Length: > 0 } file || file != Path.GetFileName(file) || file is "." or "..")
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
            _warnings.Add($"{said}; the land is shown {area.Width} dots wide and {area.Height} high, so it is {(proportion > 1 ? "squeezed" : "stretched")} sideways "
                + $"and the towns stand wrong on it unless you drew it so; {best} is a good size");
        }
        else if (width < area.Width || height < area.Height)
        {
            _warnings.Add($"{said}, smaller than it is shown ({area.Width}x{area.Height}); {best} is a good size");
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
        var like = Number(e, "like", where, 0, Location.CityCount - 1, "a number from 0 to 91, a city of the game") ?? 0;
        var (x, y) = Square(e, where);
        var (exitX, exitY) = Exit(e, where);
        var size = e.TryGetProperty("size", out _) ? Number(e, "size", where, SmallestCity, LargestSize, $"a whole number from {SmallestCity} to {LargestSize}") : null;
        var docks = ReadDocks(e, where, id, numbers);
        var passages = crossings.Count(c => c.City == index);
        if (docks.Count + passages > MostPorts)
        {
            _problems.Add($"{where} has {docks.Count} docks and {passages} crossings, and a harbour of the game has room for {MostPorts} together");
        }
        var description = e.TryGetProperty("description", out _) ? Text(e, "description", where) ?? "" : "";
        CheckName(description, where, "description", ModMapBuilder.MostDescription);
        return new ModMapCity(id, name, fullName, like, x, y, exitX, exitY, size, docks, description, ReadNames(e, where), Flag(e, "changesHands", where));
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
            _problems.Add($"{where}: \"docks\" must be a list of the ids of this map's cities");
            return docks;
        }
        foreach (var port in list.EnumerateArray().Select(d => d.GetString()!).Distinct(StringComparer.Ordinal))
        {
            if (!numbers.TryGetValue(port, out var number))
            {
                _problems.Add($"{where}: \"docks\" names \"{port}\", no city of this map");
            }
            else if (port == own)
            {
                _problems.Add($"{where}: a city cannot be its own port");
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
            _problems.Add($"{where}: \"names\" must be an object, {{ \"market\": \"Old Market\" }}");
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
                _problems.Add($"a crossing names \"{city}\", no city of this map");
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
            _problems.Add($"{where}: no kind \"{word}\"; it can be {string.Join(", ", MapPlaceKind.All.Select(k => k.Word))}");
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
            _problems.Add($"{where}: the id \"{id}\" may have small letters, digits and \"-\"");
            return null;
        }
        if (!_ids.Add(id))
        {
            _problems.Add($"the id \"{id}\" is used twice; cities and places share one list");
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
            _problems.Add($"{at}\"{field}\" has {text.Length} letters, the game has room for {most}");
        }
        // (the first such letter's place, not the letter: the letter may be the zero, which would end the name in the game's field)
        var strange = text.ToList().FindIndex(c => c == '$' || char.IsControl(c) || GameTextCodec.Decode(GameTextCodec.Encode(c.ToString())) != c.ToString());
        if (strange >= 0)
        {
            _problems.Add($"{at}\"{field}\": the game cannot show {(char.IsControl(text[strange]) ? "a line break, a tab or another control letter" : $"\"{text[strange]}\"")} in it");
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
        _problems.Add($"{where}: \"exit\" must be the square outside its gate, as [column, row]");
        return default;
    }

    private string? Text(JsonElement e, string key, string where)
    {
        if (e.TryGetProperty(key, out var value) && value.ValueKind == JsonValueKind.String && (value.GetString()!.Length > 0 || key == "description"))
        {
            return value.GetString();
        }
        _problems.Add($"{(where.Length > 0 ? where + ": " : "")}\"{key}\" is missing or is no text");
        return null;
    }

    private int? Number(JsonElement e, string key, string where, int least, int most, string what)
    {
        if (e.TryGetProperty(key, out var value) && Whole(value, out var number) && number >= least && number <= most)
        {
            return number;
        }
        _problems.Add($"{(where.Length > 0 ? where + ": " : "")}\"{key}\" must be {what}");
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
            _problems.Add($"{where}: \"{key}\" must be true or false");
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
        _problems.Add($"\"{key}\" is missing or is no list, [ ... ]");
        return [];
    }

    private bool IsObject(JsonElement e, string where)
    {
        if (e.ValueKind == JsonValueKind.Object)
        {
            return true;
        }
        _problems.Add($"{where} must be an object, {{ ... }}");
        return false;
    }

    private void WarnOfUnknown(JsonElement e, string[] known, string where)
    {
        foreach (var name in e.EnumerateObject().Select(p => p.Name).Where(n => n != "//" && !known.Contains(n)))
        {
            _warnings.Add($"{where} has \"{name}\", which this program does not read");
        }
    }
}
