using System.Globalization;
using System.Text.Json.Nodes;

namespace Darklands.Workshop.RecordsPage;

/// <summary>Where the party is in a game saved on a mod's map.</summary>
/// <param name="Map">The map's full name (<c>north-mod:northland</c>).</param>
/// <param name="Name">Its name as it was when the game was saved.</param>
/// <param name="Place">The name of the place the party is in, as it was then.</param>
/// <param name="At">Its code, or null: the party is on the road.</param>
/// <param name="Square">The square of the map it stands on, or null.</param>
internal sealed record SavedOnMap(string Map, string Name, string Place, string? At, (int Column, int Row)? Square);

/// <summary>A value of the mod kept at a town or place of a map.</summary>
/// <param name="Map">The map's full name.</param>
/// <param name="Place">The place's code.</param>
/// <param name="Name">The value's name.</param>
/// <param name="Value">Its number.</param>
/// <param name="Ahead">It was set before the party came to the map for the first time.</param>
internal sealed record SavedMapValue(string Map, string Place, string Name, int Value, bool Ahead);

/// <summary>
/// What a saved game's companion file remembers of the mods' maps (docs/SAVES.md "A second map"): where the party is, the values the mod
/// keeps at towns and places, and the codes of every place something is remembered of. It is only read.
/// </summary>
/// <param name="On">Where the party is, or null: in the game's own lands.</param>
/// <param name="Values">The mod's values, by map and place.</param>
/// <param name="Codes">For each map by its full name, the codes of the places the game remembers something of.</param>
// Not in the original: the Workshop's Records page.
internal sealed record SavedMaps(SavedOnMap? On, IReadOnlyList<SavedMapValue> Values, IReadOnlyDictionary<string, IReadOnlyList<string>> Codes)
{
    /// <summary>A game that has been to no map.</summary>
    public static readonly SavedMaps None = new(null, [], new Dictionary<string, IReadOnlyList<string>>());

    /// <summary>Whether it remembers anything of a map of mod <paramref name="mod"/>.</summary>
    public bool Knows(string mod) => Codes.Keys.Append(On?.Map).Any(m => m?.StartsWith(mod + ":", StringComparison.Ordinal) == true);

    /// <summary>
    /// Reads what the companion file <paramref name="file"/> remembers of the maps, the values those of mod <paramref name="mod"/>.
    /// </summary>
    public static SavedMaps Of(JsonObject file, string mod)
    {
        var maps = file["maps"] as JsonObject;
        var values = new List<SavedMapValue>();
        var codes = new SortedDictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal);
        // (a part of another shape than ours counts as not there)
        static JsonObject? In(JsonNode? node, string name) => (node as JsonObject)?[name] as JsonObject;
        void Take(string map, JsonNode? places, bool ahead)
        {
            foreach (var (place, names) in places as JsonObject ?? [])
            {
                values.AddRange((names as JsonObject ?? []).Select(n => (n.Key, Value: Number(n.Value))).Where(n => n.Value is not null)
                    .Select(n => new SavedMapValue(map, place, n.Key, n.Value!.Value, ahead)));
            }
        }
        foreach (var (map, node) in maps?["lands"] as JsonObject ?? [])
        {
            if (node is not JsonObject land)
            {
                continue;
            }
            var before = values.Count;
            Take(map, In(In(land, "values"), mod)?["places"], ahead: false);
            codes[map] = [.. new[] { Word(In(land, "party")?["at"]) }.OfType<string>().Concat((land["places"] as JsonObject ?? []).Select(p => p.Key))
                .Concat(values.Skip(before).Select(v => v.Place)).Distinct(StringComparer.Ordinal)];
        }
        foreach (var (map, set) in In(In(In(file, "state"), mod), "ahead") ?? [])
        {
            var before = values.Count;
            Take(map, In(set, "places"), ahead: true);
            codes[map] = [.. codes.GetValueOrDefault(map, []).Concat(values.Skip(before).Select(v => v.Place)).Distinct(StringComparer.Ordinal)];
        }
        return new SavedMaps(maps is null ? null : OnOf(maps), values, codes);
    }

    private static SavedOnMap? OnOf(JsonObject maps)
    {
        if (maps["on"] is not JsonObject on || Word(on["map"]) is not { } map)
        {
            return null;
        }
        var party = ((maps["lands"] as JsonObject)?[map] as JsonObject)?["party"] as JsonObject;
        (int, int)? square = party?["square"] is JsonArray { Count: 2 } at && Number(at[0]) is { } column && Number(at[1]) is { } row ? (column, row) : null;
        return new SavedOnMap(map, Word(on["name"]) ?? map, Word(on["place"]) ?? "", Word(party?["at"]), square);
    }

    private static string? Word(JsonNode? node) => (node as JsonValue)?.TryGetValue<string>(out var word) == true ? word : null;

    private static int? Number(JsonNode? node) => node is JsonValue value
        && int.TryParse(value.ToJsonString(), NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var number) ? number : null;
}
