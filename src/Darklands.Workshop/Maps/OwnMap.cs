using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Darklands.Content;
using Darklands.Content.Formats.Maps;
using Darklands.Content.Maps;
using Darklands.Core.World;
using Darklands.Simulation;
using Darklands.Simulation.Overland;
using Darklands.Workshop.CardEditor;
using Location = Darklands.Core.World.Location;

namespace Darklands.Workshop.Maps;

/// <summary>A town or place as a map's file has it, also when the game could not use it.</summary>
/// <param name="Number">Its number on the map: a town from 0, a place from 92, in the file's order.</param>
/// <param name="Id">The code stories and saved games know it by, or null.</param>
/// <param name="Name">Its name, or its code, or "town 3", whatever there is.</param>
/// <param name="Kind">"city", or the word of a <see cref="MapPlaceKind"/> (one that is written, known or not).</param>
/// <param name="At">Its square, or null: none is written.</param>
/// <param name="Exit">A town's gate, or null.</param>
/// <param name="Json">Its object in the file; never changed here.</param>
/// <param name="Text">The same as its author wrote it, comments and all.</param>
internal sealed record OwnSpot(int Number, string? Id, string Name, string Kind, (int Column, int Row)? At, (int Column, int Row)? Exit, JsonObject Json, string Text)
{
    /// <summary>The kind a town goes by here and in saved games.</summary>
    public const string Town = "city";

    /// <summary>A town, not a place.</summary>
    public bool IsTown => Number < Location.CityCount;
}

/// <summary>
/// A map of a mod's own as the page of maps shows it (docs/MODS.md "A map of your own"): what its two files hold, read with patience, so that
/// a map with mistakes in it is shown too and can be mended. What the game itself makes of the files is <see cref="Sound"/>, and what its
/// reader had to say <see cref="Findings"/>. Nothing here writes to the files.
/// </summary>
// Not in the original: the Workshop's page of maps.
internal sealed class OwnMap
{
    private OwnMap(string id, string folder) => (Id, Folder) = (id, folder);

    /// <summary>The map's code: its folder's name in the mod's world folder.</summary>
    public string Id { get; }

    /// <summary>The map's folder on the disk.</summary>
    public string Folder { get; }

    /// <summary>Its world.json.</summary>
    public string File => Path.Combine(Folder, ModMapReader.FileName);

    /// <summary>The file of the land world.json names, or null: it names none that is there.</summary>
    public string? LandFile { get; private init; }

    /// <summary>The land, or null when it cannot be read.</summary>
    public MapTerrain? Land { get; private init; }

    /// <summary>What the player reads as the map's name; its code while the file gives none.</summary>
    public string Name { get; private init; } = "";

    /// <summary>world.json's object, or null: it is no JSON a program can read.</summary>
    public JsonObject? Json { get; private init; }

    /// <summary>The towns and then the places, in the file's order, at most as many as the game has numbers for.</summary>
    public IReadOnlyList<OwnSpot> Spots { get; private init; } = [];

    /// <summary>The map as the game plays it, or null: it has mistakes the game would refuse.</summary>
    public ModMap? Sound { get; init; }

    /// <summary>What the game's reader has to say of the files and of the map's lines in mod.json.</summary>
    public IReadOnlyList<MapFinding> Findings { get; init; } = [];

    /// <summary>
    /// The 414 numbers of the game with this map's towns and places on them, those it has none for far off the map; empty without a land.
    /// </summary>
    public IReadOnlyList<Location> Places { get; private set; } = [];

    /// <summary>The land with the icons of the places over it, as the map screen has it; null without a land.</summary>
    public WorldMap? Ground { get; private set; }

    /// <summary>The town or place of a number, or null.</summary>
    public OwnSpot? Spot(int number) => Spots.FirstOrDefault(s => s.Number == number);

    /// <summary>
    /// Reads the map <paramref name="id"/> in <paramref name="folder"/> (the map's own), which must be in the mod's folder
    /// <paramref name="modFolder"/>. A file behind a link, or one too large for the game, is not read: the findings say so.
    /// </summary>
    public static OwnMap Read(string modFolder, string folder, string id, ModMap? sound, IReadOnlyList<MapFinding> findings)
    {
        string? TextOf(string file)
        {
            var path = Path.Combine(folder, file);
            var inMod = Path.GetRelativePath(modFolder, path).Replace('\\', '/');
            try
            {
                return System.IO.File.Exists(path) && ModLimits.LinkOnTheWay(modFolder, inMod) is null && ModLimits.TextFileProblem(path) is null ? System.IO.File.ReadAllText(path) : null;
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                return null;
            }
        }
        var text = TextOf(ModMapReader.FileName);
        var json = text is null ? null : ObjectOf(text);
        var landName = json is null ? null : CardPhrases.Str(json["map"]);
        // without a readable world.json the land may still be found: the one text file beside it
        landName ??= Directory.Exists(folder) && Directory.GetFiles(folder, "*.txt") is [var only] ? Path.GetFileName(only) : null;
        var landText = landName is { Length: > 0 } && landName == Path.GetFileName(landName) ? TextOf(landName) : null;
        var land = landText is null ? null : MapTerrain.Parse(landText, []);
        var map = new OwnMap(id, folder)
        {
            Json = json,
            Name = json is not null && CardPhrases.Str(json["name"]) is { Length: > 0 } name ? name : id,
            LandFile = landText is null ? null : Path.Combine(folder, landName!),
            Land = land,
            Spots = json is null ? [] : [.. SpotsOf(json, text!, "cities", 0, Location.CityCount), .. SpotsOf(json, text!, "places", Location.CityCount, Location.GameCount)],
            Sound = sound,
            Findings = json is null && text is not null && WrittenTwice(text) is { } twice ? [new MapFinding(twice, IsProblem: false), .. findings] : findings,
        };
        map.LayOut();
        return map;
    }

    // the object of a file, or null: no JSON, or a word written twice in one object
    private static JsonObject? ObjectOf(string text)
    {
        try
        {
            var root = KeptJson.Parse(text) as JsonObject;
            LookInto(root);
            return root;
        }
        catch (Exception e) when (e is JsonException or ArgumentException or InvalidOperationException)
        {
            return null;
        }
    }

    /// <summary>
    /// The words on the first name a file has twice between the same braces, or null: none. The game takes the last of the two, so its reader has
    /// nothing to say; but nobody can tell which one the author means, so the page neither shows nor changes the map's towns.
    /// </summary>
    internal static string? WrittenTwice(string text)
    {
        try
        {
            using var file = JsonDocument.Parse(text, KeptJson.Reading);
            return Within(file.RootElement);
        }
        catch (Exception e) when (e is JsonException or InvalidOperationException)
        {
            return null;
        }

        static string? Within(JsonElement e)
        {
            if (e.ValueKind == JsonValueKind.Array)
            {
                return e.EnumerateArray().Select(Within).FirstOrDefault(w => w is not null);
            }
            if (e.ValueKind != JsonValueKind.Object)
            {
                return null;
            }
            if (e.EnumerateObject().GroupBy(p => p.Name).FirstOrDefault(g => g.Count() > 1) is { } twice)
            {
                var where = e.TryGetProperty("id", out var id) && id.ValueKind == JsonValueKind.String ? $" in \"{id.GetString()}\"" : "";
                return $"{ModMapReader.FileName} has \"{twice.Key}\" twice{where}: the game takes the last one, and the page shows no towns and places until one is taken out";
            }
            return e.EnumerateObject().Select(p => Within(p.Value)).FirstOrDefault(w => w is not null);
        }
    }

    // an object made from a text finds a word written twice, or a text with half a letter, only when it is looked into, and then throws: here,
    //   and never later
    private static void LookInto(JsonNode? node)
    {
        _ = (node as JsonValue)?.TryGetValue<string>(out _);
        foreach (var inside in node switch { JsonObject o => o.Select(p => p.Value), JsonArray a => a, _ => [] })
        {
            LookInto(inside);
        }
    }

    // the objects of one of the file's two lists, numbered from first
    private static IEnumerable<OwnSpot> SpotsOf(JsonObject root, string text, string list, int first, int end)
    {
        if (root[list] is not JsonArray entries)
        {
            yield break;
        }
        var texts = TextsOf(text, list);
        for (var i = 0; i < entries.Count && first + i < end; i++)
        {
            if (entries[i] is not JsonObject entry)
            {
                continue;
            }
            var id = CardPhrases.Str(entry["id"]);
            var name = CardPhrases.Str(entry["name"]) is { Length: > 0 } written ? written
                : id ?? (first == 0 ? "town " : "place ") + (i + 1).ToString(System.Globalization.CultureInfo.InvariantCulture);
            yield return new OwnSpot(first + i, id, name, first == 0 ? OwnSpot.Town : CardPhrases.Str(entry["kind"]) ?? "",
                CardPhrases.Int(entry["x"]) is int x && CardPhrases.Int(entry["y"]) is int y ? (x, y) : null,
                entry["exit"] is JsonArray { Count: 2 } exit && CardPhrases.Int(exit[0]) is int ex && CardPhrases.Int(exit[1]) is int ey ? (ex, ey) : null,
                entry, i < texts.Count ? texts[i] : entry.ToJsonString());
        }
    }

    // each entry of a list of the file as it is written there
    private static List<string> TextsOf(string text, string list)
    {
        var bytes = Encoding.UTF8.GetBytes(text);
        var reader = new Utf8JsonReader(bytes, new JsonReaderOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true });
        var texts = new List<string>();
        while (reader.Read())
        {
            if (reader.TokenType != JsonTokenType.PropertyName || reader.CurrentDepth != 1)
            {
                continue;
            }
            var here = reader.ValueTextEquals(list);
            reader.Read();
            if (!here || reader.TokenType != JsonTokenType.StartArray)
            {
                reader.Skip();
                continue;
            }
            while (reader.Read() && reader.TokenType != JsonTokenType.EndArray)
            {
                var start = (int)reader.TokenStartIndex;
                reader.Skip();
                texts.Add(Encoding.UTF8.GetString(bytes, start, (int)reader.BytesConsumed - start));
            }
        }
        return texts;
    }

    // the towns and places on their numbers, and the land with their icons
    private void LayOut()
    {
        if (Land is null)
        {
            return;
        }
        var places = new Location[Location.GameCount];
        for (var i = 0; i < places.Length; i++)
        {
            places[i] = Spot(i) is { At: var (column, row) } spot && Land.Has(column, row)
                ? new Location { Index = i, Name = spot.Name, X = column, Y = row, Icon = spot.IsTown ? 0 : MapPlaceKind.Of(spot.Kind)?.Icon ?? ClosedPlace.Icon }
                : new Location { Index = i, X = ClosedPlace.X, Y = 0, Icon = ClosedPlace.Icon, ArrivalCard = CardDispatcher.EndOfCards };
        }
        Places = places;
        Ground = new WorldMap(WorldMapData.Decode(Land.ToMapFile()), places.Where(p => p.Icon != ClosedPlace.Icon));
    }
}
