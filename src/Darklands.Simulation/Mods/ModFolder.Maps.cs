using System.Text.Json;
using Darklands.Content.Maps;

namespace Darklands.Simulation.Mods;

/// <content>The reading of a mod's <c>maps</c> (docs/MODS.md "A map of your own").</content>
public sealed partial class ModFolder
{
    /// <summary>The mod's own maps, in the order mod.json names them: those without a problem.</summary>
    public IReadOnlyList<ModMap> Maps { get; private init; } = [];

    /// <summary>
    /// The cities and places on maps, its own or another mod's, that any part of mod.json names, by their full names
    /// (<see cref="LandWords.PlacesNamed"/>).
    /// </summary>
    public IReadOnlySet<string> MapPlacesNamed { get; private init; } = new HashSet<string>();

    /// <summary>
    /// What the reading found of each map mod.json names, with what each sentence is about: the Workshop shows it on the map itself.
    /// </summary>
    public IReadOnlyList<(string Map, MapFinding Finding)> MapFindings { get; private init; } = [];

    /// <summary>
    /// The pictures of every map mod.json names, by its id, those of a map that cannot be used too (<see cref="MapOwnPictures"/>).
    /// </summary>
    public IReadOnlyDictionary<string, MapOwnPictures> PicturesOfMaps { get; private init; } = new Dictionary<string, MapOwnPictures>();

    private static readonly string[] MapKeys = ["newGame", "gameQuests"];

    /// <summary>The game's own quests by the words an author switches them with.</summary>
    private static readonly (string Word, Core.World.GameQuests Quest)[] GameQuestWords =
    [
        ("sabbat", Core.World.GameQuests.Sabbat), ("robberKnights", Core.World.GameQuests.RobberKnights), ("dragons", Core.World.GameQuests.Dragons),
        ("wildHunt", Core.World.GameQuests.WildHunt), ("errands", Core.World.GameQuests.Errands), ("mines", Core.World.GameQuests.Mines),
    ];

    /// <summary>
    /// The mod's <c>maps</c>: <c>{ "northland": { "newGame": "harbour" } }</c>, each by its id, the name of its folder in <c>world/</c>. What
    /// belongs to this program stands here in mod.json; <c>world/northland/world.json</c> describes the map alone (<see cref="ModMapReader"/>).
    /// A problem line for each map that cannot be used. Whether the party can come to its towns is asked by <see cref="Simulation.Maps.ModMapCheck"/>.
    /// </summary>
    /// <param name="unsaved">Texts in place of the maps' files (<see cref="Content.ModManifest.Unsaved"/>), or null.</param>
    /// <param name="named">Receives the id of every map mod.json names, those with problems too.</param>
    /// <param name="findings">Receives the same lines as the last two, each with its map and what it is about.</param>
    /// <param name="pictures">Receives each map's own pictures.</param>
    private static List<ModMap> ReadMaps(JsonElement root, string id, string folder, IReadOnlyDictionary<string, string>? unsaved, HashSet<string> named,
        List<(string Map, MapFinding Finding)> findings, Dictionary<string, MapOwnPictures> pictures, List<string> problems, List<string> warnings)
    {
        var maps = new List<ModMap>();
        if (!root.TryGetProperty("maps", out var all))
        {
            return maps;
        }
        if (all.ValueKind != JsonValueKind.Object)
        {
            problems.Add($"{id}: \"maps\" in {ManifestName} must be an object of maps by id, e.g. {{ \"northland\": {{ \"newGame\": true }} }}");
            return maps;
        }
        foreach (var entry in all.EnumerateObject().Where(p => p.Name != "//"))
        {
            var where = $"{id}: map \"{entry.Name}\": ";
            if (!ModMapReader.IsValidId(entry.Name))
            {
                problems.Add($"{where}a map's id has small letters, digits and \"-\", at most 40");
                continue;
            }
            // (what a card writes before a place is a map's id, or one of these words: "home:...", "city:12", "place:120")
            if (entry.Name is "home" or "city" or "place")
            {
                problems.Add($"{where}a map cannot be called \"home\", \"city\" or \"place\": the cards name the game's own land and places by these words");
                continue;
            }
            if (!named.Add(entry.Name))
            {
                problems.Add($"{where}it is written twice in \"maps\"");
                continue;
            }
            if (entry.Value.ValueKind != JsonValueKind.Object)
            {
                var no = new MapFinding($"it must be an object in \"maps\", {{ }} at the least", IsProblem: true);
                problems.Add(where + no.Words);
                findings.Add((entry.Name, no));
                // (its files are there all the same)
                var unread = new MapFindings();
                ModMapReader.Read(folder, id, entry.Name, unread, unsaved);
                pictures[entry.Name] = unread.Pictures;
                continue;
            }
            var found = new MapFindings();
            var map = ModMapReader.Read(folder, id, entry.Name, found, unsaved);
            foreach (var name in entry.Value.EnumerateObject().Select(p => p.Name).Where(n => n != "//" && !MapKeys.Contains(n)))
            {
                found.Warning($"\"maps\" in {ManifestName} has \"{name}\" for it, which this program does not read");
            }
            var switchedOff = ReadGameQuests(entry.Value, found);
            if (found.Pictures.SmallMap is { } picture && ModFigures.ReadPng is { } read)
            {
                // read once, as the game reads it: a broken file is told here rather than in play
                try
                {
                    read(picture);
                }
                catch (Exception e) when (e is IOException or InvalidDataException or UnauthorizedAccessException)
                {
                    found.Topic = MapTopic.SmallMap;
                    found.Warning($"the picture for the small map, \"{Path.GetFileName(picture)}\", cannot be read ({e.Message}); the program draws the small map itself");
                    found.Topic = MapTopic.None;
                    found.Pictures = found.Pictures with { SmallMap = null };
                    map = map is null ? null : map with { SmallMap = null };
                }
            }
            pictures[entry.Name] = found.Pictures;
            if (map is not null)
            {
                map = map with { NewGame = ReadNewGame(entry.Value, map, found), SwitchedOff = switchedOff };
                if (maps.FirstOrDefault(m => m.Number == map.Number) is { } same)
                {
                    found.Problem($"the map \"{same.Id}\" has the number {map.Number} too; give each map of the mod its own");
                }
            }
            var (wrong, known) = found.Words();
            problems.AddRange(wrong.Select(w => where + w));
            warnings.AddRange(known.Select(w => where + w));
            findings.AddRange(found.All.Select(f => (entry.Name, f)));
            if (map is not null && found.Problems == 0)
            {
                maps.Add(map);
            }
        }
        return maps;
    }

    // "newGame": the id of a city, or true for any city of the map; without it (or false) only a tester begins there
    private static ModMapStart? ReadNewGame(JsonElement e, ModMap map, MapFindings found)
    {
        if (!e.TryGetProperty("newGame", out var start) || start.ValueKind == JsonValueKind.False)
        {
            return null;
        }
        if (start.ValueKind == JsonValueKind.True)
        {
            return new(null);
        }
        if (start.ValueKind != JsonValueKind.String)
        {
            found.Problem("\"newGame\" must be the id of one of the map's cities, or true for any of them");
            return null;
        }
        var city = map.CityNumber(start.GetString()!);
        if (city < 0)
        {
            found.Problem($"\"newGame\" names \"{start.GetString()}\", no city of this map");
            return null;
        }
        return new(city);
    }

    // "gameQuests": { "dragons": false }: those the author switches off; a quest that is not named may begin
    private static Core.World.GameQuests ReadGameQuests(JsonElement e, MapFindings found)
    {
        if (!e.TryGetProperty("gameQuests", out var quests))
        {
            return Core.World.GameQuests.None;
        }
        if (quests.ValueKind != JsonValueKind.Object || quests.EnumerateObject().Any(q => q.Name != "//" && q.Value.ValueKind is not (JsonValueKind.True or JsonValueKind.False)))
        {
            found.Problem("\"gameQuests\" must be an object of true or false, e.g. { \"dragons\": false }");
            return Core.World.GameQuests.None;
        }
        if (quests.EnumerateObject().Select(q => q.Name).FirstOrDefault(q => q != "//" && GameQuestWords.All(w => w.Word != q)) is { } unknown)
        {
            found.Problem($"\"gameQuests\" knows {string.Join(", ", GameQuestWords.Select(w => w.Word))}, not \"{unknown}\"");
            return Core.World.GameQuests.None;
        }
        return GameQuestWords.Where(w => quests.TryGetProperty(w.Word, out var on) && on.ValueKind == JsonValueKind.False)
            .Aggregate(Core.World.GameQuests.None, (off, w) => off | w.Quest);
    }
}
