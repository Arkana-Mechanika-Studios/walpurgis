using System.Globalization;
using System.Text.Json.Nodes;
using Darklands.Simulation.Mods;

namespace Darklands.Workshop.CardEditor;

/// <summary>What one edit of the mod's story parts did: the new parts, or why it was refused, and its name in the undo history.</summary>
internal sealed record StoryEdit(JsonObject? Story, string? Refused, string Label)
{
    public static StoryEdit No(string why) => new(null, why, "");
}

/// <summary>
/// The parts of mod.json around the cards that the card editor changes (WORKSHOP-1 step 4, CARDS-1): the lines a card adds to the
/// game's menus (<c>attachments</c>), its encounters on the road (<c>encounters</c>), its events at spots of the map (<c>mapEvents</c>) and on a date (<c>events</c>, StoryWays.Events.cs),
/// the states of cities (<c>cityStates</c>, StoryWays.CityStates.cs), the people who may join the party (<c>companions</c>,
/// only read by the editor), and the mod's declared <c>state</c> and
/// <c>quests</c> a phrase may name. They are held as one JSON object with those keys (only those mod.json has, or the editor added),
/// never changed once held: an edit makes a new one, so the undo history keeps the old. Save writes them back into mod.json with the
/// rest of the file kept as written (<see cref="ModCards.Write"/>).
/// </summary>
// Not in the original: the Workshop's card editor.
internal static partial class StoryWays
{
    /// <summary>The keys of mod.json the story parts hold.</summary>
    public static readonly IReadOnlyList<string> Keys = ["places", "attachments", "encounters", "mapEvents", "events", "state", "quests", "cityStates", "companions", "maps", "arrivals", "passages"];

    /// <summary>The terrains an encounter may name by word, in words (docs/MODS.md "Encounters").</summary>
    public static readonly IReadOnlyList<(string Word, string Words)> Terrains =
    [
        ("road", "roads"), ("woods", "woods"), ("plains", "plains"), ("marsh", "marsh"), ("tidalMarsh", "tidal marsh"), ("geest", "geest"), ("lightGeest", "light geest"),
    ];

    /// <summary>The story parts of a mod.json (its root object), copied.</summary>
    public static JsonObject Of(JsonObject? manifest)
    {
        var story = new JsonObject();
        foreach (var key in Keys.Where(k => manifest?.ContainsKey(k) == true))
        {
            story[key] = manifest![key]?.DeepClone();
        }
        return story;
    }

    /// <summary>The lines on the game's menus that lead to card <paramref name="card"/>, each with its place in the list.</summary>
    public static IReadOnlyList<(int Index, JsonObject Line)> Lines(JsonObject story, int card) => Of(story, "attachments", card);

    /// <summary>The encounters on the road that start card <paramref name="card"/>, each with its place in the list.</summary>
    public static IReadOnlyList<(int Index, JsonObject Encounter)> Encounters(JsonObject story, int card) => Of(story, "encounters", card);

    /// <summary>The events at spots of the travel map that start card <paramref name="card"/>, each with its place in the list.</summary>
    public static IReadOnlyList<(int Index, JsonObject Event)> MapEvents(JsonObject story, int card) => Of(story, "mapEvents", card);

    private static List<(int, JsonObject)> Of(JsonObject story, string key, int card) =>
        [.. (story[key] as JsonArray ?? []).Select((e, i) => (i, e as JsonObject)).Where(p => p.Item2 is not null && CardPhrases.Int(p.Item2["card"]) == card).Select(p => (p.i, p.Item2!))];

    /// <summary>The words a new line on a game's menu starts with, until the modder writes theirs (Check names a line still holding them).</summary>
    public const string PlaceholderLine = "...write the line here.";

    /// <summary>
    /// The card a saved game should record for card <paramref name="card"/> once its ways in are as <paramref name="story"/> says, or
    /// null to leave it as it is (trip 6 of the guide's writer: a card reached from the city gate was saved as the travel map, so a game
    /// saved there and loaded without the mod woke on the map). The way in the player finds the card by decides it: its first line on a
    /// menu gives that place's card (by night, the night card), an encounter on the road or a spot on the map gives the map, a city state that shows it
    /// on arrival gives the outskirts of the city. Only a place still at the
    /// editor's default (the map, or a place's card) follows; a card the modder pointed elsewhere, or reached both ways, stays.
    /// </summary>
    public static int? SavesAsFollowing(JsonObject story, int card, int? current)
    {
        var lines = Lines(story, card);
        var meetsOnRoad = MetOnMap(story, card);
        if (ArrivingAt(story, card).Any() && lines.Count == 0 && !meetsOnRoad)
        {
            return current is null or CardWords.TravelMap ? ModFolder.CityOutskirts : null;
        }
        // a card taken off a state's arrival again is still at the place that gave it
        var atDefault = current is null or CardWords.TravelMap or ModFolder.CityOutskirts || WayIn.All.Any(w => w.DayCard == current || w.NightCard == current);
        var reachedBothWaysOrNeither = (lines.Count > 0) == meetsOnRoad;
        if (!atDefault || reachedBothWaysOrNeither)
        {
            // pointed elsewhere by the modder, reached both ways, or not reached by either: leave it
            return null;
        }
        if (meetsOnRoad)
        {
            return current == CardWords.TravelMap ? null : CardWords.TravelMap;
        }
        var first = lines[0].Line;
        var way = WayIn.All.FirstOrDefault(w => w.Name == CardPhrases.Str(first["at"]));
        int? wanted = way is null ? null : CardPhrases.Str(first["when"]) == "night" && way.NightCard is { } night ? night : way.DayCard;
        return wanted == current ? null : wanted;
    }

    // the party comes to the card on the travel map: an encounter on the road, an event at a spot, the arrival at a new place or a map's
    // place; or, on a date, wherever it is, and the map is where a saved game can always wake
    private static bool MetOnMap(JsonObject story, int card) => Encounters(story, card).Count > 0 || MapEvents(story, card).Count > 0 || Events(story, card).Count > 0
        || PlacesOf(story, card).Count > 0 || Arrivals(story, card).Count > 0;

    /// <summary>The names of the mod's new places whose arrival card is <paramref name="card"/> (<see cref="PlaceEdits"/>).</summary>
    public static IReadOnlyList<string> PlacesOf(JsonObject? story, int card) =>
        [.. (story?["places"] as JsonObject ?? []).Select(p => p.Value).OfType<JsonObject>().Where(p => CardPhrases.Int(p["card"]) == card).Select(p => CardPhrases.Str(p["name"]) ?? "")];

    /// <summary>
    /// What the card settings say under "Saved games" about why the place is the one it is, in one sentence: it follows the card's line
    /// on a menu (the place the player came from) or its encounter (the map), or is the modder's own pick, or the card is not reached yet.
    /// </summary>
    public static string SavesFollowWords(JsonObject story, int card, int? savesAs)
    {
        if (ArrivingAt(story, card).Any() && Lines(story, card).Count == 0 && !MetOnMap(story, card) && savesAs == ModFolder.CityOutskirts)
        {
            return "It follows the card's way in: the party arrives before a city in one of the mod's city states. Pick another place with Change… if you want.";
        }
        if (SavesAsFollowing(story, card, savesAs) is not null || Lines(story, card).Count == 0 && !MetOnMap(story, card))
        {
            return "Once the card has a line on a menu, an encounter or a spot on the map, this follows it: the place the player came from.";
        }
        var way = Lines(story, card) is [var (_, line), ..] ? WayIn.All.FirstOrDefault(w => w.Name == CardPhrases.Str(line["at"])) : null;
        var cameFrom = way is { } w && (w.DayCard == savesAs || w.NightCard == savesAs);
        return cameFrom ? $"It follows the card's way in: the player comes from {CardWords.WayWords(way!.Name)}. Pick another place with Change… if you want."
            : savesAs == CardWords.TravelMap && Encounters(story, card).Count + MapEvents(story, card).Count + Arrivals(story, card).Count == 0 && MetOnMap(story, card)
                ? "It follows the card's date: the card starts wherever the party is, and a game saved in it and loaded without the mod wakes on the travel map there."
            : savesAs == CardWords.TravelMap && MetOnMap(story, card) ? "It follows the card's way in: the party is met on the travel map. Pick another place with Change… if you want."
            : "This place was picked by hand and stays when the card's ways in change.";
    }

    /// <summary>A line added at a way in (<c>cityGate</c> …) that leads to card <paramref name="card"/>, its words a placeholder to write.</summary>
    public static StoryEdit AddLine(JsonObject story, int card, string at)
    {
        if (WayIn.All.All(w => w.Name != at))
        {
            return StoryEdit.No("That is not a place where the game's menus take a line.");
        }
        if (card < CardWords.FirstNewCard)
        {
            return StoryEdit.No("Only a new card of the mod (366 and up) can be reached by a line of its own.");
        }
        return Changed(story, $"Line added at {CardWords.WayWords(at)} to card {N(card)}", s =>
            List(s, "attachments").Add(new JsonObject { ["at"] = at, ["when"] = "day", ["card"] = card, ["text"] = PlaceholderLine }));
    }

    /// <summary>One field of line <paramref name="index"/> set: its way in, its time (<c>day</c>, <c>night</c>, <c>any</c>), its words.</summary>
    public static StoryEdit SetLine(JsonObject story, int index, string field, string value)
    {
        if ((story["attachments"] as JsonArray)?.ElementAtOrDefault(index) is not JsonObject)
        {
            return StoryEdit.No("There is no such line.");
        }
        switch (field)
        {
            case "at" when WayIn.All.All(w => w.Name != value):
                return StoryEdit.No("That is not a place where the game's menus take a line.");
            case "when" when value is not ("day" or "night" or "any"):
                return StoryEdit.No("A line is shown by day, by night or at any time.");
            case "when" when Line(story, index) is { } line && WayIn.Named(CardPhrases.Str(line["at"]) ?? "") is { } way && MenuPlaces.Times(way).All(t => t.When != value):
                return StoryEdit.No(way.Hours == WayHours.DayOnly ? $"{Capital(CardWords.WayWords(way.Name))} is shut at night: its line is shown by day."
                    : $"A line at {CardWords.WayWords(way.Name)} is shown by day and night; “Only if…” can ask for the hour.");
            case "text" when value.Length is 0 or > 120 || value.Any(ch => ch is < ' ' or > '~'):
                return StoryEdit.No("A line is one line of plain letters, digits and signs (printable ASCII), 1 to 120 characters.");
        }
        return Changed(story, field switch { "at" => "Line moved to " + CardWords.WayWords(value), "when" => "Time of a line", _ => "Words of a line" }, s =>
        {
            var line = (JsonObject)((JsonArray)s["attachments"]!)[index]!;
            line[field] = value;
            if (field == "at" && MenuPlaces.Times(WayIn.Named(value)).All(t => t.When != CardPhrases.Str(line["when"])))
            {
                line["when"] = "day";
            }
        });
    }

    /// <summary>Line <paramref name="index"/> taken out.</summary>
    public static StoryEdit RemoveLine(JsonObject story, int index) =>
        (story["attachments"] as JsonArray)?.ElementAtOrDefault(index) is JsonObject
            ? Changed(story, "Line taken out", s => ((JsonArray)s["attachments"]!).RemoveAt(index))
            : StoryEdit.No("There is no such line.");

    /// <summary>An encounter added that starts card <paramref name="card"/>: on roads, by day, weight 1.</summary>
    public static StoryEdit AddEncounter(JsonObject story, int card)
    {
        if (card < CardWords.FirstNewCard)
        {
            return StoryEdit.No("Only a new card of the mod (366 and up) can be met on the road.");
        }
        return Changed(story, $"Card {N(card)} met on the road", s =>
            List(s, "encounters").Add(new JsonObject { ["card"] = card, ["terrain"] = new JsonArray("road"), ["when"] = "day", ["weight"] = 1 }));
    }

    /// <summary>
    /// One field of encounter <paramref name="index"/> set: its time (<c>when</c>), its <c>weight</c> (1 to 30), its days before it is
    /// met again (<c>notAgainDays</c>, 0 takes it out), or a terrain put in or taken out (<c>~terrain</c>, at least one kept).
    /// </summary>
    public static StoryEdit SetEncounter(JsonObject story, int index, string field, JsonNode? value)
    {
        if ((story["encounters"] as JsonArray)?.ElementAtOrDefault(index) is not JsonObject encounter)
        {
            return StoryEdit.No("There is no such encounter.");
        }
        var word = CardPhrases.Str(value);
        var number = CardPhrases.Int(value);
        switch (field)
        {
            case "~terrain":
                var terrains = (encounter["terrain"] as JsonArray ?? []).Select(CardPhrases.Str).ToList();
                if (terrains.Contains(word) && terrains.Count == 1)
                {
                    return StoryEdit.No("An encounter is met on at least one terrain.");
                }
                return Changed(story, "Terrains of an encounter", s =>
                {
                    var list = (JsonArray)(((JsonObject)((JsonArray)s["encounters"]!)[index]!)["terrain"] ??= new JsonArray());
                    if (list.Select(CardPhrases.Str).ToList().IndexOf(word) is var at and >= 0)
                    {
                        list.RemoveAt(at);
                    }
                    else
                    {
                        list.Add(word);
                    }
                });
            case "when" when word is not ("day" or "night" or "any"):
                return StoryEdit.No("An encounter is met by day, by night or at any time.");
            case "weight" when number is not (>= 1 and <= 30):
                return StoryEdit.No("An encounter's weight is 1 to 30: how many entries of the terrain's own table it counts as.");
            case "notAgainDays" when number is not (>= 0 and <= 365):
                return StoryEdit.No("Not again for 1 to 365 days (0: it may be met again at once).");
        }
        return Changed(story, field switch { "when" => "Time of an encounter", "weight" => "Weight of an encounter", _ => "Days before an encounter is met again" }, s =>
        {
            var e = (JsonObject)((JsonArray)s["encounters"]!)[index]!;
            if (field == "notAgainDays" && number == 0)
            {
                e.Remove(field);
            }
            else
            {
                e[field] = value?.DeepClone();
            }
        });
    }

    /// <summary>
    /// The <c>if</c> of line, encounter, map event, dated event or arrival <paramref name="index"/> (<paramref name="key"/>: its list in
    /// mod.json) as the condition's phrases write it (CARDS-5); null takes it out, so the line shows, or the encounter is met, whatever
    /// holds.
    /// </summary>
    public static StoryEdit SetCondition(JsonObject story, string key, int index, JsonNode? condition)
    {
        var what = key switch { "encounters" => "encounter", "mapEvents" => "spot on the map", "events" => "date", "arrivals" => "card on coming to a place", _ => "line" };
        if (key is not ("attachments" or "encounters" or "mapEvents" or "events" or "arrivals") || (story[key] as JsonArray)?.ElementAtOrDefault(index) is not JsonObject)
        {
            return StoryEdit.No($"There is no such {what}.");
        }
        return Changed(story, $"Condition of {(what[0] == 'e' ? "an" : "a")} {what}", s =>
        {
            var held = (JsonObject)((JsonArray)s[key]!)[index]!;
            if (condition is null)
            {
                held.Remove("if");
            }
            else
            {
                held["if"] = condition.DeepClone();
            }
        });
    }

    /// <summary>Encounter <paramref name="index"/> taken out.</summary>
    public static StoryEdit RemoveEncounter(JsonObject story, int index) =>
        (story["encounters"] as JsonArray)?.ElementAtOrDefault(index) is JsonObject
            ? Changed(story, "Encounter taken out", s => ((JsonArray)s["encounters"]!).RemoveAt(index))
            : StoryEdit.No("There is no such encounter.");

    /// <summary>
    /// An event added that starts card <paramref name="card"/> when the party comes near square (<paramref name="column"/>,
    /// <paramref name="row"/>) of the travel map: within one square, at any time, once in a game. The editor gives it its id
    /// (<c>card366</c>, <c>card366-2</c>), which a saved game remembers it by; none of <paramref name="used"/>, those of events taken out.
    /// </summary>
    public static StoryEdit AddMapEvent(JsonObject story, int card, int column, int row, IEnumerable<string>? used = null)
    {
        if (card < CardWords.FirstNewCard)
        {
            return StoryEdit.No("Only a new card of the mod (366 and up) can come up at a spot on the map.");
        }
        var taken = (story["mapEvents"] as JsonArray ?? []).Select(e => CardPhrases.Str((e as JsonObject)?["id"])).ToHashSet(StringComparer.Ordinal);
        if (taken.Count >= ModFolder.MaxMapEvents)
        {
            return StoryEdit.No($"A mod has at most {N(ModFolder.MaxMapEvents)} spots on the map.");
        }
        var id = FreeId(card, taken, used);
        return Changed(story, $"Card {N(card)} at a spot on the map", s =>
            List(s, "mapEvents").Add(new JsonObject { ["id"] = id, ["at"] = new JsonArray(column, row), ["within"] = 1, ["card"] = card, ["when"] = "any", ["repeat"] = "once" }));
    }

    /// <summary>
    /// A square as an event's <c>at</c> or a quest's destination writes it: <c>[column, row]</c> at home, and on a map with its code.
    /// </summary>
    public static JsonNode SpotAt(string land, int column, int row) =>
        land == PlaceLand.Home ? new JsonArray(column, row) : new JsonObject { ["world"] = land, ["square"] = new JsonArray(column, row) };

    /// <summary>
    /// A town or place as an event's <c>at</c> writes it: one of a map by its word, a new place at home as <c>{ "place": ... }</c>.
    /// </summary>
    public static JsonNode SpotAtPlace(string place, IReadOnlyList<PlaceLand> maps) =>
        PlaceLand.Of(maps, place) is null ? new JsonObject { ["place"] = place } : JsonValue.Create(place);

    /// <summary>The land an event stands on: a map by its code, or the game's own (<see cref="PlaceLand.Home"/>).</summary>
    public static string LandOfSpot(JsonObject spot, IReadOnlyList<PlaceLand> maps)
    {
        var at = spot["at"] as JsonObject;
        if (CardPhrases.Str(at?["world"]) is { } world)
        {
            return maps.FirstOrDefault(m => world == $"{m.Mod}:{m.Id}")?.Id ?? world;
        }
        var place = CardPhrases.Str(at?["place"]) ?? CardPhrases.Str(spot["at"]);
        return place is not null && PlaceLand.Of(maps, place) is { } map ? map.Id : PlaceLand.Home;
    }

    /// <summary>
    /// One field of map event <paramref name="index"/> set: where it is (<c>at</c>: a square of a land, a place, or the quest whose spot it
    /// stands at), <c>within</c> (0 to 10), <c>when</c>, <c>chance</c> (1 to 100; 100 is left out of the file), <c>repeat</c> ("once" or
    /// "days"), <c>days</c> (1 to 365) or <c>mark</c> (true or false; false is left out). Whether the party can come to the square is the map
    /// picker's to check.
    /// </summary>
    public static StoryEdit SetMapEvent(JsonObject story, int index, string field, JsonNode? value)
    {
        if ((story["mapEvents"] as JsonArray)?.ElementAtOrDefault(index) is not JsonObject)
        {
            return StoryEdit.No("There is no such spot on the map.");
        }
        var word = CardPhrases.Str(value);
        var number = CardPhrases.Int(value);
        switch (field)
        {
            case "within" when number is not (>= 0 and <= MapEventEntry.MaxWithin):
                return StoryEdit.No($"The party comes near within 0 (on the very square) to {N(MapEventEntry.MaxWithin)} squares.");
            case "when" when word is not ("day" or "night" or "any"):
                return StoryEdit.No("A spot on the map waits for the party by day, by night or at any time.");
            case "chance" when number is not (>= 1 and <= 100):
                return StoryEdit.No("The chance is 1 to 100 in 100 (100: always).");
            case "days" when number is not (>= 1 and <= MapEventEntry.MaxAgainDays):
                return StoryEdit.No($"Again after 1 to {N(MapEventEntry.MaxAgainDays)} days.");
        }
        return Changed(story, field switch
        {
            "at" => "Spot moved on the map",
            "within" => "How near a spot on the map",
            "when" => "Time of a spot on the map",
            "chance" => "Chance of a spot on the map",
            "mark" => "Mark of a spot on the map",
            _ => "How often a spot on the map comes up",
        }, s =>
        {
            var e = (JsonObject)((JsonArray)s["mapEvents"]!)[index]!;
            switch (field)
            {
                case "chance" when number == 100:
                case "mark" when value is JsonValue v && v.TryGetValue<bool>(out var on) && !on:
                    e.Remove(field);
                    break;
                case "repeat":
                    e["repeat"] = word == "days" ? new JsonObject { ["days"] = 30 } : "once";
                    break;
                case "days":
                    e["repeat"] = new JsonObject { ["days"] = number };
                    break;
                default:
                    e[field] = value?.DeepClone();
                    break;
            }
        });
    }

    /// <summary>Map event <paramref name="index"/> taken out.</summary>
    public static StoryEdit RemoveMapEvent(JsonObject story, int index) =>
        (story["mapEvents"] as JsonArray)?.ElementAtOrDefault(index) is JsonObject
            ? Changed(story, "Spot on the map taken out", s => ((JsonArray)s["mapEvents"]!).RemoveAt(index))
            : StoryEdit.No("There is no such spot on the map.");

    /// <summary>
    /// A value of the mod's own state declared (docs/MODS.md "Mod state"): a name (a letter, then letters and digits, at most 32), its
    /// kind (<c>flag</c>, <c>counter</c>, <c>date</c>) and whether it is kept per place.
    /// </summary>
    public static StoryEdit NewStateValue(JsonObject story, string name, string kind, bool perPlace)
    {
        name = name.Trim();
        if (name.Length is 0 or > 32 || !char.IsAsciiLetter(name[0]) || !name.All(char.IsAsciiLetterOrDigit))
        {
            return StoryEdit.No("A value's name is a letter, then letters and digits (at most 32), as visits or blessedHere.");
        }
        if (kind is not ("flag" or "counter" or "date"))
        {
            return StoryEdit.No("A value is a flag (yes or no), a counter or a date.");
        }
        if ((story["cityStates"] as JsonObject)?.Any(p => p.Key.Equals(name, StringComparison.OrdinalIgnoreCase)) == true)
        {
            return StoryEdit.No($"“{name}” is a city state of the mod: choose another name.");
        }
        if ((story["state"] as JsonObject)?.ContainsKey(name) == true)
        {
            return StoryEdit.No($"The mod already has a value “{name}”.");
        }
        if ((story["state"] as JsonObject)?.Count >= ModFolder.MaxStateValues)
        {
            return StoryEdit.No($"A mod declares at most {ModFolder.MaxStateValues} values.");
        }
        return Changed(story, $"New value “{name}”", s =>
        {
            if (s["state"] is not JsonObject state)
            {
                state = [];
                s["state"] = state;
            }
            var declared = new JsonObject { ["kind"] = kind };
            if (perPlace)
            {
                declared["scope"] = "place";
            }
            state[name] = declared;
        });
    }

    /// <summary>
    /// A quest of the mod declared (docs/MODS.md "Quests"): its id (a letter, then letters and digits, at most 32), a title and one
    /// journal entry, both placeholders for the modder's own words.
    /// </summary>
    public static StoryEdit NewQuest(JsonObject story, string id)
    {
        id = id.Trim();
        if (id.Length is 0 or > 32 || !char.IsAsciiLetter(id[0]) || !id.All(char.IsAsciiLetterOrDigit))
        {
            return StoryEdit.No("A quest's id is a letter, then letters and digits (at most 32), as pilgrimage.");
        }
        if ((story["quests"] as JsonObject)?.ContainsKey(id) == true)
        {
            return StoryEdit.No($"The mod already has a quest “{id}”.");
        }
        return Changed(story, $"New quest “{id}”", s =>
        {
            if (s["quests"] is not JsonObject quests)
            {
                quests = [];
                s["quests"] = quests;
            }
            quests[id] = new JsonObject
            {
                ["title"] = PlaceholderQuestTitle,
                ["journal"] = new JsonObject { ["start"] = PlaceholderJournal },
            };
        });
    }

    /// <summary>A new quest's title until its maker writes one (Check and Pack say so while it stays).</summary>
    public const string PlaceholderQuestTitle = "Write the quest's title.";

    /// <summary>A new journal entry's words until its maker writes them.</summary>
    public const string PlaceholderJournal = "Write what the journal says at this step.";

    /// <summary>The first journal entry's words, written when a quest is made (kept as the older text, still a placeholder).</summary>
    public const string PlaceholderJournalStart = "Write what the journal says when the quest starts.";

    /// <summary>One journal entry of a quest: its name (what the cards move the journal on to) and the words the player's journal shows.</summary>
    public sealed record JournalEntry(string Name, string Text);

    /// <summary>A quest with its title and journal in full, as the Quests and state page edits them.</summary>
    public sealed record QuestDetail(string Id, string Title, IReadOnlyList<JournalEntry> Entries);

    /// <summary>The quests the mod declares with their titles and journal entries' words, in the file's order.</summary>
    public static IReadOnlyList<QuestDetail> QuestDetails(JsonObject story) =>
        [.. (story["quests"] as JsonObject ?? []).Select(q => new QuestDetail(q.Key, CardPhrases.Str(Of(q.Value, "title")) ?? "",
            [.. (Of(q.Value, "journal") as JsonObject ?? []).Select(e => new JournalEntry(e.Key, CardPhrases.Str(e.Value) ?? ""))]))];

    /// <summary>Whether <paramref name="text"/> is one of the words a new quest and its journal start with.</summary>
    public static bool IsPlaceholderQuestText(string? text) =>
        text is PlaceholderQuestTitle or PlaceholderJournal or PlaceholderJournalStart;

    /// <summary>Quest <paramref name="id"/>'s title set to <paramref name="title"/> (one line, not empty).</summary>
    public static StoryEdit SetQuestTitle(JsonObject story, string id, string title)
    {
        title = title.Trim();
        if (title.Length == 0 || title.Contains('\n'))
        {
            return StoryEdit.No("A quest's title is a line of words: not empty, no line breaks.");
        }
        if (QuestOf(story, id) is null)
        {
            return StoryEdit.No($"The mod has no quest “{id}”.");
        }
        return Changed(story, $"Title of quest “{id}”", s => QuestOf(s, id)!["title"] = title);
    }

    /// <summary>The words of journal entry <paramref name="entry"/> of quest <paramref name="id"/> set to <paramref name="text"/> (not empty).</summary>
    public static StoryEdit SetJournalText(JsonObject story, string id, string entry, string text)
    {
        text = text.Trim();
        if (text.Length == 0)
        {
            return StoryEdit.No("A journal entry has words: write what the player's journal shows.");
        }
        if ((QuestOf(story, id)?["journal"] as JsonObject)?.ContainsKey(entry) != true)
        {
            return StoryEdit.No($"The quest “{id}” has no journal entry “{entry}”.");
        }
        return Changed(story, $"Journal entry “{entry}” of quest “{id}”", s => ((JsonObject)QuestOf(s, id)!["journal"]!)[entry] = text);
    }

    /// <summary>A journal entry added at the end of quest <paramref name="id"/> (named step2, step3 …), with the words still to write.</summary>
    public static StoryEdit AddJournalEntry(JsonObject story, string id)
    {
        if (QuestOf(story, id) is not { } quest)
        {
            return StoryEdit.No($"The mod has no quest “{id}”.");
        }
        var journal = quest["journal"] as JsonObject ?? [];
        var number = journal.Count + 1;
        while (journal.ContainsKey("step" + N(number)))
        {
            number++;
        }
        var name = "step" + N(number);
        return Changed(story, $"Journal entry “{name}” added to quest “{id}”", s =>
        {
            var q = QuestOf(s, id)!;
            if (q["journal"] is not JsonObject list)
            {
                list = [];
                q["journal"] = list;
            }
            list[name] = PlaceholderJournal;
        });
    }

    // a word of a thing as it was written by hand: one that is no thing at all (a text in its place, which the check speaks of) has none
    private static JsonNode? Of(JsonNode? thing, string word) => (thing as JsonObject)?[word];

    private static JsonObject? QuestOf(JsonObject story, string id) => (story["quests"] as JsonObject)?[id] as JsonObject;

    /// <summary>The values the mod declares, as the phrases name them.</summary>
    public static IReadOnlyList<StateName> State(JsonObject story) =>
        [.. (story["state"] as JsonObject ?? []).Select(p => new StateName(p.Key, CardPhrases.Str(Of(p.Value, "kind")) ?? "flag", CardPhrases.Str(Of(p.Value, "scope")) == "place"))];

    /// <summary>The quests the mod declares, as the phrases name them.</summary>
    /// <param name="nameOf">Names a place or an item by its id, for the examples of the quests' $-words.</param>
    public static IReadOnlyList<QuestName> Quests(JsonObject story, Func<string, string?>? nameOf = null)
    {
        var all = (story["quests"] as JsonObject ?? []).Select(p => (Id: p.Key, Quest: p.Value as JsonObject ?? [], Words: QuestEdits.Words(p.Key, p.Value as JsonObject ?? [], nameOf))).ToList();
        // a title may name another quest's details too
        var known = all.SelectMany(q => q.Words).ToList();
        return [.. all.Select(p =>
        {
            var (id, quest, words) = p;
            return new QuestName(id, QuestEdits.Readable(CardPhrases.Str(quest["title"]) ?? id, known), [.. (quest["journal"] as JsonObject ?? []).Select(e => e.Key)])
            {
                Words = words,
                Missing = QuestEdits.Missing(id, quest),
                HasDestination = quest.ContainsKey("destination"),
                LeadsToSpot = QuestEdits.SpotJson(quest["destination"] as JsonObject),
                HasReward = quest.ContainsKey("reward"),
                RewardHasItem = (quest["reward"] as JsonObject)?.ContainsKey("item") == true,
                HasDetails = quest.ContainsKey("giver") || quest.ContainsKey("destination") || quest.ContainsKey("reward"),
                Deadline = quest["expires"] as JsonObject is { } time
                    ? CardPhrases.Int(time["days"]) is { } days ? $"{N(days)} days" : $"{CardPhrases.Str(time["hours"])} hours" : null,
            };
        })];
    }

    private static JsonObject? Line(JsonObject story, int index) => (story["attachments"] as JsonArray)?.ElementAtOrDefault(index) as JsonObject;

    private static JsonArray List(JsonObject story, string key)
    {
        if (story[key] is not JsonArray list)
        {
            list = [];
            story[key] = list;
        }
        return list;
    }

    private static StoryEdit Changed(JsonObject story, string label, Action<JsonObject> change)
    {
        var copy = (JsonObject)story.DeepClone();
        change(copy);
        return new StoryEdit(copy, null, label);
    }

    private static string Capital(string words) => char.ToUpperInvariant(words[0]) + words[1..];

    private static string N(int n) => n.ToString(CultureInfo.InvariantCulture);
}
