using System.Globalization;
using System.Text.Json.Nodes;
using Darklands.Content.Records;

namespace Darklands.Workshop.CardEditor;

/// <summary>
/// Where a mod names one of its own things (a companion, a place, a city state, a map or a town of it, a new item, enemy type, potion or
/// saint), in words: the one search for all of them, so that none can be taken out while something still asks for it. It goes through every
/// part of mod.json the game reads a story from, for a condition may stand in any of them, and the game's check would refuse the mod for
/// each.
/// </summary>
// Not in the original: the Workshop.
internal static class StoryNames
{
    /// <summary>The parts of mod.json beside its cards that can name something, each entry in words.</summary>
    public static readonly IReadOnlyDictionary<string, string> Parts = new Dictionary<string, string>
    {
        ["quests"] = "a quest", ["mapEvents"] = "a spot on the map", ["encounters"] = "a meeting on the road", ["attachments"] = "a line on a menu",
        ["events"] = "a card that comes on a date", ["places"] = "a new place", ["cityStates"] = "a city state", ["state"] = "a value the mod keeps",
        ["companions"] = "a companion", ["arrivals"] = "a card on coming to a place", ["passages"] = "a passage of the ships",
    };

    /// <summary>
    /// What names it: <c>card 366</c>, <c>a card on coming to a place (card 367)</c>, <c>a quest (The bell)</c>; empty when nothing does.
    /// </summary>
    /// <param name="story">The parts of mod.json as the Workshop holds them.</param>
    /// <param name="cards">The mod's cards.</param>
    /// <param name="names">Whether a text names it, by the key it stands under (<c>"if"</c>, <c>"joinParty"</c>).</param>
    /// <param name="holds">Whether an object names it by more than one text of its own; null: texts alone do.</param>
    /// <param name="but">A part that is not looked in, or null.</param>
    public static IReadOnlyList<string> Where(JsonObject story, IEnumerable<JsonObject> cards, Func<string, string, bool> names,
        Func<JsonObject, bool>? holds = null, string? but = null)
    {
        bool In(JsonNode? node, string key) => node switch
        {
            JsonObject o => holds?.Invoke(o) == true || o.Any(p => In(p.Value, p.Key)),
            JsonArray a => a.Any(e => In(e, key)),
            _ => CardPhrases.Str(node) is { } text && names(key, text),
        };
        var found = cards.Where(c => In(c, "")).Select(c => CardOf(c) ?? "card ?").ToList();
        foreach (var (part, words) in Parts.Where(p => p.Key != but))
        {
            // a list's entry is known by its card, an object's by its title or name
            found.AddRange(story[part] switch
            {
                JsonArray list => list.Where(e => In(e, part)).Select(e => (e as JsonObject) is { } o && CardOf(o, "card") is { } card ? $"{words} ({card})" : words),
                JsonObject all => all.Where(e => In(e.Value, e.Key) || holds?.Invoke(new JsonObject { [e.Key] = null }) == true).Select(e => $"{words} ({Called(e.Key, e.Value)})"),
                _ => [],
            });
        }
        return [.. found.Distinct()];
    }

    // the keys whose text is the id of one kind of thing: a new item, a new place and a map may have the same id ("place" is for both a place
    // and a map here). A text under any other key counts for all. These are all the keys under which the game's reader takes such an id
    // (ModFolder's ReadId, ReadFormula, ReadPlace and ReadSpot, LandWords' MapNamed and PlaceNamed)
    private static readonly IReadOnlyDictionary<string, string> KindOfKey = new Dictionary<string, string>
    {
        ["item"] = "item", ["giveItem"] = "item", ["takeItem"] = "item", ["has"] = "item", ["enemy"] = "enemy", ["teachFormula"] = "formula",
        ["knowsFormula"] = "formula", ["knows"] = "saint", ["teachSaint"] = "saint", ["saintHelps"] = "saint", ["teach"] = "saint", ["feast"] = "saint",
        ["at"] = "place", ["in"] = "place", ["place"] = "place", ["to"] = "place", ["sail"] = "place", ["world"] = "place",
    };

    /// <summary>
    /// Whether a text under <paramref name="key"/> can be the id of a thing of this kind (<c>item</c>, <c>enemy</c>, <c>formula</c>,
    /// <c>saint</c>, <c>place</c>): <c>"giveItem": "mill:token"</c> gives the item, and does not name the place with the same id.
    /// </summary>
    internal static bool CanName(string key, string kind) =>
        !KindOfKey.TryGetValue(key, out var other) || other == kind || kind == "formula" && other == "item";

    /// <summary>
    /// What names a new record of the mod, in words: the story (cards, a quest's reward, a condition, a feast), and among the mod's other new
    /// things the help of a saint that teaches it, <c>a new saint's help (St. Wayfarer)</c>. Nothing else among the records can name a new
    /// one: an enemy's gear, a potion's ingredients and what any of them is made from are the game's own, and a companion has no belongings
    /// to describe.
    /// </summary>
    /// <param name="kind">The word of its kind: <c>item</c>, <c>enemy</c>, <c>formula</c> (a potion, which is an item too) or
    /// <c>saint</c>.</param>
    /// <param name="id">Its id (<c>wayside-shrine:pilgrim-badge</c>).</param>
    /// <param name="story">The parts of mod.json as the Workshop holds them.</param>
    /// <param name="cards">The mod's cards.</param>
    /// <param name="saints">The saints the mod adds.</param>
    public static IReadOnlyList<string> OfRecord(string kind, string id, JsonObject story, IEnumerable<JsonObject> cards, IEnumerable<NewSaint> saints)
    {
        return
        [
            .. Where(story, cards, (key, text) => text == id && CanName(key, kind)),
            // (a saint's help may teach the saint itself: that goes with it)
            .. saints.Where(s => kind == "saint" && s.Id != id && s.Help is { } help && SaintHelpText.Taught(help).Contains(id)).Select(s => $"a new saint's help ({s.Name})"),
        ];
    }

    /// <summary>Those places as one phrase: "card 366, a quest (The bell) and a line on a menu (card 367)".</summary>
    public static string Listed(IReadOnlyList<string> named) => Maps.MapWords.List(named);

    private static string? CardOf(JsonObject o, string key = "number") =>
        CardPhrases.Int(o[key]) is { } n ? "card " + n.ToString(CultureInfo.InvariantCulture) : null;

    private static string Called(string key, JsonNode? entry) =>
        entry is JsonObject o && (CardPhrases.Str(o["title"]) ?? CardPhrases.Str(o["name"])) is { Length: > 0 } name ? name : key;
}
