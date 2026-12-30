using System.Text.Json.Nodes;

namespace Darklands.Workshop.CardEditor;

/// <summary>
/// The ids of a mod's parts that a saved game remembers them by, and that were given up: the editor gives them to nothing new. In the
/// layout's file (<see cref="EditorLayout"/>): <c>"used": { "events": [ "card366" ], "cards": [ "368" ] }</c>.
/// </summary>
/// <remarks>
/// An encounter on the road has no id of its own: a saved game remembers it by its card's number, which is among these.
/// </remarks>
// Not in the original: the Workshop's card editor.
internal sealed class UsedIds
{
    /// <summary>The kinds of part, by their key in mod.json.</summary>
    public const string Events = "events", MapEvents = "mapEvents", Places = "places", CityStates = "cityStates", Cards = "cards";

    /// <summary>The towns and places of the mod's own maps, each with its map's code before it: <c>northland:isle</c>.</summary>
    public const string OnMaps = "onMaps";

    /// <summary>All the kinds.</summary>
    public static readonly IReadOnlyList<string> Kinds = [Events, MapEvents, Places, CityStates, Cards, OnMaps];

    private readonly Dictionary<string, SortedSet<string>> _ids = Kinds.ToDictionary(k => k, _ => new SortedSet<string>(StringComparer.Ordinal), StringComparer.Ordinal);

    /// <summary>The ids given up of a kind.</summary>
    public IReadOnlySet<string> Of(string kind) => _ids[kind];

    /// <summary>Remembers an id; false when it was already.</summary>
    public bool Add(string kind, string id) => _ids[kind].Add(id);

    /// <summary>Remembers all of another's too; returns whether it had all that this one has.</summary>
    public bool AddAll(UsedIds other)
    {
        var all = Kinds.All(kind => _ids[kind].IsSubsetOf(other._ids[kind]));
        foreach (var kind in Kinds)
        {
            _ids[kind].UnionWith(other._ids[kind]);
        }
        return all;
    }

    /// <summary>The ids the parts of a mod.json have now: its events on a date and on the map, its places and its city states.</summary>
    public static IEnumerable<(string Kind, string Id)> In(JsonObject story)
    {
        foreach (var kind in new[] { Events, MapEvents })
        {
            foreach (var id in (story[kind] as JsonArray ?? []).OfType<JsonObject>().Select(e => CardPhrases.Str(e["id"])).OfType<string>())
            {
                yield return (kind, id);
            }
        }
        foreach (var kind in new[] { Places, CityStates })
        {
            foreach (var (id, _) in (story[kind] as JsonObject ?? []).Where(p => p.Key != "//"))
            {
                yield return (kind, id);
            }
        }
    }

    /// <summary>Reads them from the layout's file; what cannot be read is left out.</summary>
    public static UsedIds From(JsonObject layout)
    {
        var used = new UsedIds();
        foreach (var kind in Kinds)
        {
            foreach (var id in ((layout["used"] as JsonObject)?[kind] as JsonArray ?? []).Select(CardPhrases.Str).OfType<string>())
            {
                used.Add(kind, id);
            }
        }
        return used;
    }

    /// <summary>What the layout's file says of them, or null: none was given up.</summary>
    public JsonObject? ToJson()
    {
        var all = new JsonObject();
        foreach (var kind in Kinds.Where(k => _ids[k].Count > 0))
        {
            all[kind] = new JsonArray([.. _ids[kind].Select(id => (JsonNode)JsonValue.Create(id)!)]);
        }
        return all.Count > 0 ? all : null;
    }
}
