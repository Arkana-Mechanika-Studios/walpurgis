using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Darklands.Cards;
using Darklands.Simulation.Mods;

namespace Darklands.Workshop.CardEditor;

/// <summary>A city state the mod declares, as the phrases name it: its own name in mod.json and its title.</summary>
internal sealed record CityStateName(string Id, string Title);

/// <content>
/// The edits of mod.json's <c>cityStates</c>: what is different in a city or village while a state the mod's cards start lasts there
/// (docs/MODS.md "City states"). An edit that would leave a state the game cannot read is refused with the game's own reason.
/// </content>
internal static partial class StoryWays
{
    /// <summary>The city states the mod declares, in the file's order.</summary>
    public static IReadOnlyList<CityStateName> CityStates(JsonObject story) =>
        [.. (story["cityStates"] as JsonObject ?? []).Select(p => new CityStateName(p.Key, CardPhrases.Str(Of(p.Value, "title")) is { Length: > 0 } title ? title : p.Key))];

    /// <summary>What the mod.json says of city state <paramref name="id"/>, or null.</summary>
    public static JsonObject? CityState(JsonObject story, string id) => (story["cityStates"] as JsonObject)?[id] as JsonObject;

    /// <summary>The city states in which the party sees card <paramref name="card"/> on arriving at the place.</summary>
    public static IEnumerable<CityStateName> ArrivingAt(JsonObject story, int card) =>
        CityStates(story).Where(s => CardPhrases.Int(CityState(story, s.Id)?["arrival"]) == card);

    /// <summary>The name a new city state called <paramref name="title"/> gets in mod.json: "Under siege" is <c>underSiege</c>, one taken already, or given up (<paramref name="used"/>), gets a number.</summary>
    public static string CityStateId(JsonObject story, string title, IReadOnlySet<string>? used = null)
    {
        var words = new string([.. title.Select(c => char.IsAsciiLetterOrDigit(c) ? c : ' ')]).Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var name = string.Concat(words.Select((w, i) => i == 0 ? w.ToLowerInvariant() : char.ToUpperInvariant(w[0]) + w[1..].ToLowerInvariant()));
        name = name.Length == 0 || !char.IsAsciiLetter(name[0]) ? "state" + name : name;
        name = name[..Math.Min(name.Length, 28)];
        bool Taken(string id) => new[] { "cityStates", "state" }.Any(k => (story[k] as JsonObject)?.Any(p => p.Key.Equals(id, StringComparison.OrdinalIgnoreCase)) == true) || used?.Contains(id, StringComparer.OrdinalIgnoreCase) == true;
        var free = name;
        for (var n = 2; Taken(free); n++)
        {
            free = name + N(n);
        }
        return free;
    }

    /// <summary>A new city state called <paramref name="title"/>, which changes nothing yet.</summary>
    public static StoryEdit NewCityState(JsonObject story, string title, IReadOnlySet<string>? used = null)
    {
        title = title.Trim();
        if (title.Length == 0 || title.Contains('\n'))
        {
            return StoryEdit.No("Give the state a name first, as “Under siege” or “Plague”.");
        }
        if ((story["cityStates"] as JsonObject)?.Count >= ModFolder.MaxCityStates)
        {
            return StoryEdit.No($"A mod declares at most {N(ModFolder.MaxCityStates)} city states.");
        }
        var id = CityStateId(story, title, used);
        return Changed(story, $"New city state “{title}”", s =>
        {
            if (s["cityStates"] is not JsonObject states)
            {
                states = [];
                s["cityStates"] = states;
            }
            states[id] = new JsonObject { ["title"] = title };
        });
    }

    /// <summary>
    /// City state <paramref name="id"/> taken out. Refused while one of the mod's <paramref name="cards"/>, a way in to a card or the condition
    /// of a new place still names it (<see cref="CityStateUses"/>): the game would refuse them.
    /// </summary>
    public static StoryEdit RemoveCityState(JsonObject story, IReadOnlyList<ModCard> cards, string id)
    {
        if (CityStates(story).FirstOrDefault(s => s.Id == id) is not { } state)
        {
            return StoryEdit.No($"The mod has no city state “{id}”.");
        }
        var (_, named, byAWayIn) = CityStateUses(story, cards, id);
        if (named.Count > 0 || byAWayIn)
        {
            var by = named.Count > 0 ? (named.Count == 1 ? "card " : "cards ") + string.Join(", ", named.Select(N)) : "a card's “Where the player finds it”, or a new place";
            return StoryEdit.No($"“{state.Title}” is still named by {by}: take it out there first.");
        }
        return Changed(story, $"Removed city state “{id}”", s =>
        {
            var states = (JsonObject)s["cityStates"]!;
            states.Remove(id);
            if (states.Count == 0)
            {
                s.Remove("cityStates");
            }
        });
    }

    /// <summary>One key of a city state set (<c>title</c>, <c>arrival</c>), or taken out (null).</summary>
    public static StoryEdit SetCityState(JsonObject story, string id, string key, JsonNode? value) => EditCityState(story, id, state => Put(state, key, value, value is null));

    /// <summary>A word put into a state's list (<c>conditions</c>, <c>closedShops</c>) or taken out of it; an empty list goes.</summary>
    public static StoryEdit SetCityStateWord(JsonObject story, string id, string key, string word, bool on) => EditCityState(story, id, state => SetWord(state, key, word, on));

    /// <summary>What the shops ask (<c>buy</c>) or pay (<c>sell</c>) while the state lasts, in % of the game's price; 100 is the game's own.</summary>
    public static StoryEdit SetCityStatePrice(JsonObject story, string id, string key, int percent) => EditCityState(story, id, state =>
    {
        var prices = state["prices"] as JsonObject ?? [];
        prices.Remove(key);
        if (percent != 100)
        {
            prices[key] = percent;
        }
        state.Remove("prices");
        if (prices.Count > 0)
        {
            state["prices"] = prices;
        }
    });

    // ---- the menus a state changes ----

    /// <summary>What a state changes on the menu of <paramref name="at"/> at the hours <paramref name="when"/> (day, night or any), or null: nothing.</summary>
    public static JsonObject? CityMenu(JsonObject? state, string at, string when) =>
        (state?["menus"] as JsonArray ?? []).OfType<JsonObject>().FirstOrDefault(m => IsMenu(m, at, when));

    private static bool IsMenu(JsonObject menu, string at, string when) => CardPhrases.Str(menu["at"]) == at && (CardPhrases.Str(menu["when"]) ?? "any") == when;

    /// <summary>A line of a menu left out while the state lasts, or shown again.</summary>
    /// <param name="line">The line's name (<see cref="CityMenuLines"/>).</param>
    public static StoryEdit HideCityMenuLine(JsonObject story, string id, string at, string when, string line, bool hide) =>
        EditCityMenu(story, id, at, when, menu => SetWord(menu, "hide", line, hide));

    /// <summary>The words shown before a menu's lines while the state lasts; empty: the game's.</summary>
    public static StoryEdit SetCityMenuText(JsonObject story, string id, string at, string when, string text) =>
        EditCityMenu(story, id, at, when, menu => Put(menu, "text", text.Trim(), text.Trim().Length == 0));

    /// <summary>
    /// The picture behind a menu while the state lasts: a number of the game's, a picture of the mod (<c>mod:…</c>), or null, the game's own. A
    /// picture of the mod already shown by a card of <paramref name="cards"/> or another menu keeps the fallback, the small version and the
    /// text colour it has there, as the game wants them alike.
    /// </summary>
    public static StoryEdit SetCityMenuPicture(JsonObject story, string id, string at, string when, JsonNode? picture, IEnumerable<JsonObject> cards)
    {
        var elsewhere = (story["cityStates"] as JsonObject ?? []).SelectMany(s => (Of(s.Value, "menus") as JsonArray ?? []).OfType<JsonObject>());
        var same = CardPhrases.Str(picture) is { } name && name.StartsWith("mod:", StringComparison.Ordinal)
            ? cards.Concat(elsewhere).FirstOrDefault(o => string.Equals(CardPhrases.Str(o["picture"]), name, StringComparison.OrdinalIgnoreCase)) : null;
        return EditCityMenu(story, id, at, when, menu =>
        {
            Put(menu, "picture", picture, picture is null);
            foreach (var key in PictureKeys)
            {
                Put(menu, key, same?[key], same?[key] is null);
            }
        });
    }

    /// <summary>White words on the mod's own picture of a menu, or black: for every menu of the mod's states that shows the picture.</summary>
    public static StoryEdit SetCityMenuLight(JsonObject story, string picture, bool light) => Changed(story, light ? "White words on " + picture : "Black words on " + picture, s =>
    {
        foreach (var menu in (s["cityStates"] as JsonObject ?? []).SelectMany(p => (Of(p.Value, "menus") as JsonArray ?? []).OfType<JsonObject>())
            .Where(m => string.Equals(CardPhrases.Str(m["picture"]), picture, StringComparison.OrdinalIgnoreCase)))
        {
            Put(menu, "lightText", true, !light);
        }
    });

    // ---- where a state is named ----

    /// <summary>
    /// The cards that begin city state <paramref name="id"/> and all those that name it (begin it, end it, or ask whether it lasts), by number,
    /// and whether a way in to a card (a menu line, an encounter, a spot, a date) or the condition of a new place asks for it.
    /// </summary>
    public static (IReadOnlyList<int> Begin, IReadOnlyList<int> Named, bool ByAWayIn) CityStateUses(JsonObject story, IReadOnlyList<ModCard> cards, string id)
    {
        bool Begins(JsonNode? node) => Holds(node, (key, value) => key == "cityState" && value == id);
        bool Names(JsonNode? node) => Holds(node, (key, value) => key is "cityState" or "endCityState" or "state" && value == id
            || Regex.IsMatch(value, $@"\bstate\.{id}\b"));
        return ([.. cards.Where(c => Begins(c.Json)).Select(c => c.Number)], [.. cards.Where(c => Names(c.Json)).Select(c => c.Number)],
            new[] { "attachments", "encounters", "mapEvents", "events", "places", "arrivals", "passages" }.Any(k => Names(story[k])));
    }

    /// <summary>The ids of the mod's own new places at which a card begins city state <paramref name="id"/>.</summary>
    public static IReadOnlyList<string> OwnPlacesOf(IReadOnlyList<ModCard> cards, string id) =>
        [.. cards.SelectMany(c => AllObjects(c.Json)).Where(o => CardPhrases.Str(o["cityState"]) == id)
            .SelectMany(o => o["at"] is JsonArray several ? several.Select(CardPhrases.Str) : [CardPhrases.Str(o["at"])]).OfType<string>()
            .Where(at => at.Contains(':', StringComparison.Ordinal) && !at.StartsWith("city:", StringComparison.Ordinal) && !at.StartsWith("place:", StringComparison.Ordinal)).Distinct()];

    // every object of a JSON tree
    private static IEnumerable<JsonObject> AllObjects(JsonNode? node) => node switch
    {
        JsonObject o => o.SelectMany(p => AllObjects(p.Value)).Prepend(o),
        JsonArray a => a.SelectMany(AllObjects),
        _ => [],
    };

    // whether a JSON tree holds a word for which `is` holds, given the key it is under
    private static bool Holds(JsonNode? node, Func<string, string, bool> found, string key = "") => node switch
    {
        JsonObject o => o.Any(p => Holds(p.Value, found, p.Key)),
        JsonArray a => a.Any(e => Holds(e, found, key)),
        _ => CardPhrases.Str(node) is { } word && found(key, word),
    };

    // what goes with a picture of the mod
    private static readonly string[] PictureKeys = ["pictureFallback", "smallPicture", "lightText"];

    // one menu of a state changed, made when it is not there yet and taken out when nothing is changed on it any more
    private static StoryEdit EditCityMenu(JsonObject story, string id, string at, string when, Action<JsonObject> change) => EditCityState(story, id, state =>
    {
        var menus = List(state, "menus");
        if (menus.OfType<JsonObject>().FirstOrDefault(m => IsMenu(m, at, when)) is not { } menu)
        {
            menu = new JsonObject { ["at"] = at };
            Put(menu, "when", when, when == "any");
            menus.Add(menu);
        }
        change(menu);
        if (!new[] { "hide", "text", "picture" }.Any(menu.ContainsKey))
        {
            menus.Remove(menu);
        }
        if (menus.Count == 0)
        {
            state.Remove("menus");
        }
    });

    // a state changed; refused with the game's reason when the game would not read it
    private static StoryEdit EditCityState(JsonObject story, string id, Action<JsonObject> change)
    {
        if (CityState(story, id) is not { } now)
        {
            return StoryEdit.No($"The mod has no city state “{id}”.");
        }
        var state = (JsonObject)now.DeepClone();
        change(state);
        return CityStateRefusal(id, state) is { } why ? StoryEdit.No(why)
            : Changed(story, $"City state “{CardPhrases.Str(state["title"]) ?? id}”", s => ((JsonObject)s["cityStates"]!)[id] = state);
    }

    // what the game says of this state alone (null: nothing); its arrival card, its pictures and the places of its days are chosen from
    // lists of real ones, and the mod's own places and maps are not read here
    private static string? CityStateRefusal(string id, JsonObject state)
    {
        var alone = (JsonObject)state.DeepClone();
        alone.Remove("arrival");
        if (CityStatePlaces(alone) is { Count: > 0 } places && !places.Contains("here"))
        {
            alone["in"] = "city:0";
        }
        foreach (var menu in (alone["menus"] as JsonArray ?? []).OfType<JsonObject>().Where(m => m.ContainsKey("picture")))
        {
            menu["picture"] = 0;
            Array.ForEach(PictureKeys, key => menu.Remove(key));
        }
        var mod = ModFolder.Parse("", "mod", new JsonObject { ["version"] = "1.0", ["cityStates"] = new JsonObject { [id] = alone } }.ToJsonString());
        var marker = $"city state \"{id}\"";
        var problem = mod.Problems.FirstOrDefault(p => p.Contains(marker, StringComparison.Ordinal));
        return problem is null ? null : "The game would not read this: " + problem[(problem.IndexOf(marker, StringComparison.Ordinal) + marker.Length)..].TrimStart(':', ',', ' ');
    }

    /// <summary>The words of a list a state or a menu holds (<c>conditions</c>, <c>closedShops</c>, <c>hide</c>); none when it has no such list.</summary>
    public static List<string> WordsOf(JsonObject o, string key) => [.. (o[key] as JsonArray ?? []).Select(CardPhrases.Str).OfType<string>()];

    // a word in a list of an object, or out of it; a list left empty goes
    private static void SetWord(JsonObject o, string key, string word, bool on)
    {
        var words = WordsOf(o, key).Where(w => w != word).ToList();
        if (on)
        {
            words.Add(word);
        }
        Put(o, key, new JsonArray([.. words.Select(w => JsonValue.Create(w))]), words.Count == 0);
    }
}
