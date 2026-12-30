using System.Text.Json;
using Darklands.Content.Maps;

namespace Darklands.Simulation.Mods;

/// <content>The reading of a mod's <c>maps</c> (docs/MODS.md "A map of your own").</content>
public sealed partial class ModFolder
{
    /// <summary>The mod's own maps, in the order mod.json names them: those without a problem.</summary>
    public IReadOnlyList<ModMap> Maps { get; private init; } = [];

    private static readonly string[] MapKeys = ["newGame", "gameQuests"];

    /// <summary>The game's own quests by the words an author will switch them with. Read and checked; nothing is switched yet.</summary>
    private static readonly string[] GameQuestWords = ["sabbat", "robberKnights", "dragons", "wildHunt", "errands", "mines"];

    /// <summary>
    /// The mod's <c>maps</c>: <c>{ "northland": { "newGame": "harbour" } }</c>, each by its id, the name of its folder in <c>world/</c>. What
    /// belongs to this program stands here in mod.json; <c>world/northland/world.json</c> describes the map alone (<see cref="ModMapReader"/>).
    /// A problem line for each map that cannot be used. Whether the party can come to its towns is asked by <see cref="Simulation.Maps.ModMapCheck"/>.
    /// </summary>
    /// <param name="named">Receives the id of every map mod.json names, those with problems too.</param>
    private static List<ModMap> ReadMaps(JsonElement root, string id, string folder, HashSet<string> named, List<string> problems, List<string> warnings)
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
                problems.Add($"{where}it must be an object in \"maps\", {{ }} at the least");
                continue;
            }
            var (wrong, known) = (new List<string>(), new List<string>());
            var map = ModMapReader.Read(folder, id, entry.Name, wrong, known);
            known.AddRange(entry.Value.EnumerateObject().Select(p => p.Name).Where(n => n != "//" && !MapKeys.Contains(n))
                .Select(n => $"\"maps\" in {ManifestName} has \"{n}\" for it, which this program does not read"));
            ReadGameQuests(entry.Value, wrong, known);
            if (map is not null)
            {
                map = map with { NewGame = ReadNewGame(entry.Value, map, wrong) };
                if (maps.FirstOrDefault(m => m.Number == map.Number) is { } same)
                {
                    wrong.Add($"the map \"{same.Id}\" has the number {map.Number} too; give each map of the mod its own");
                }
            }
            problems.AddRange(wrong.Select(w => where + w));
            warnings.AddRange(known.Select(w => where + w));
            if (map is not null && wrong.Count == 0)
            {
                maps.Add(map);
            }
        }
        return maps;
    }

    // "newGame": the id of a city, or true for any city of the map; without it (or false) only a tester begins there
    private static ModMapStart? ReadNewGame(JsonElement e, ModMap map, List<string> problems)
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
            problems.Add("\"newGame\" must be the id of one of the map's cities, or true for any of them");
            return null;
        }
        var city = map.CityNumber(start.GetString()!);
        if (city < 0)
        {
            problems.Add($"\"newGame\" names \"{start.GetString()}\", no city of this map");
            return null;
        }
        return new(city);
    }

    private static void ReadGameQuests(JsonElement e, List<string> problems, List<string> warnings)
    {
        if (!e.TryGetProperty("gameQuests", out var quests))
        {
            return;
        }
        if (quests.ValueKind != JsonValueKind.Object || quests.EnumerateObject().Any(q => q.Name != "//" && q.Value.ValueKind is not (JsonValueKind.True or JsonValueKind.False)))
        {
            problems.Add("\"gameQuests\" must be an object of true or false, e.g. { \"dragons\": false }");
            return;
        }
        if (quests.EnumerateObject().Select(q => q.Name).FirstOrDefault(q => q != "//" && !GameQuestWords.Contains(q)) is { } unknown)
        {
            problems.Add($"\"gameQuests\" knows {string.Join(", ", GameQuestWords)}, not \"{unknown}\"");
            return;
        }
        warnings.Add("\"gameQuests\" is read, but not used yet: every quest of the game that finds its places runs here");
    }
}
