using System.Text.Json;
using System.Text.Json.Nodes;
using Darklands.Content;
using Darklands.Content.Formats.Maps;
using Darklands.Content.Maps;
using Darklands.Core.World;
using Darklands.Simulation;
using Darklands.Simulation.Overland;
using Darklands.Workshop.CardEditor;
using Darklands.Workshop.Text;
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
/// reader had to say <see cref="Findings"/>. It is never changed: an edit (<see cref="MapEdits"/>) makes another draft, and so another map.
/// </summary>
// Not in the original: the Workshop's page of maps.
internal sealed class OwnMap
{
    private OwnMap(string id, string folder) => (Id, Folder) = (id, folder);

    /// <summary>The map's code: its folder's name in the mod's world folder.</summary>
    public string Id { get; }

    /// <summary>The map's folder on the disk.</summary>
    public string Folder { get; }

    /// <summary>The texts of its files it was read from.</summary>
    public MapDraft Draft { get; private init; } = null!;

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

    /// <summary>
    /// The map's own picture for the small map and its own tiles, saved or not, those of a map the game would not play yet too.
    /// </summary>
    public MapOwnPictures Pictures { get; init; } = new(null, null);

    /// <summary>The map's own tiles; null: it has none.</summary>
    public MapTileFiles? Tiles => Pictures.Tiles;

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
    /// The map the texts of <paramref name="draft"/> hold; <paramref name="sound"/> and <paramref name="findings"/> are what the game's
    /// reader makes of the same, and <paramref name="pictures"/> the map's own ones it found.
    /// </summary>
    public static OwnMap Of(MapDraft draft, ModMap? sound, IReadOnlyList<MapFinding> findings, MapOwnPictures? pictures = null)
    {
        var json = draft.Json;
        var map = new OwnMap(draft.Id, draft.Folder)
        {
            Draft = draft,
            Json = json,
            Name = json is not null && CardPhrases.Str(json["name"]) is { Length: > 0 } name ? name : draft.Id,
            LandFile = draft.LandName is { } file ? Path.Combine(draft.Folder, file) : null,
            Land = draft.Land is { } land ? MapTerrain.Parse(land.Text, []) : null,
            Spots = json is null ? [] : [.. SpotsOf(json, draft.World!, "cities", 0, Location.CityCount),
                .. SpotsOf(json, draft.World!, "places", Location.CityCount, Location.GameCount)],
            Sound = sound,
            Pictures = pictures ?? new(null, null),
            Findings = json is null && draft.World is { } text && WrittenTwice(text) is { } twice ? [new MapFinding(twice, IsProblem: false), .. findings] : findings,
        };
        map.LayOut();
        return map;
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

    // the objects of one of the file's two lists, numbered from first
    private static IEnumerable<OwnSpot> SpotsOf(JsonObject root, string text, string list, int first, int end)
    {
        if (root[list] is not JsonArray entries)
        {
            yield break;
        }
        var texts = WorldText.Of(text, list);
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
