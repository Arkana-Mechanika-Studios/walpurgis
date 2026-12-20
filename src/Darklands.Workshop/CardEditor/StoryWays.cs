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
/// game's menus (<c>attachments</c>), its encounters on the road (<c>encounters</c>), and the mod's declared <c>state</c> and
/// <c>quests</c> a phrase may name. They are held as one JSON object with those keys (only those mod.json has, or the editor added),
/// never changed once held: an edit makes a new one, so the undo history keeps the old. Save writes them back into mod.json with the
/// rest of the file kept as written (<see cref="ModCards.Write"/>).
/// </summary>
// Not in the original: the Workshop's card editor.
internal static class StoryWays
{
    /// <summary>The keys of mod.json the story parts hold.</summary>
    public static readonly IReadOnlyList<string> Keys = ["attachments", "encounters", "state", "quests"];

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

    private static List<(int, JsonObject)> Of(JsonObject story, string key, int card) =>
        [.. (story[key] as JsonArray ?? []).Select((e, i) => (i, e as JsonObject)).Where(p => p.Item2 is not null && CardPhrases.Int(p.Item2["card"]) == card).Select(p => (p.i, p.Item2!))];

    /// <summary>The words a new line on a game's menu starts with, until the modder writes theirs (Check names a line still holding them).</summary>
    public const string PlaceholderLine = "...write the line here.";

    /// <summary>
    /// The card a saved game should record for card <paramref name="card"/> once its ways in are as <paramref name="story"/> says, or
    /// null to leave it as it is (trip 6 of the guide's writer: a card reached from the city gate was saved as the travel map, so a game
    /// saved there and loaded without the mod woke on the map). The way in the player finds the card by decides it: its first line on a
    /// menu gives that place's card (by night, the night card), an encounter on the road gives the map. Only a place still at the
    /// editor's default (the map, or a place's card) follows; a card the modder pointed elsewhere, or reached both ways, stays.
    /// </summary>
    public static int? SavesAsFollowing(JsonObject story, int card, int? current)
    {
        var lines = Lines(story, card);
        var meetsOnRoad = Encounters(story, card).Count > 0;
        var atDefault = current is null || current == CardWords.TravelMap || WayIn.All.Any(w => w.DayCard == current || w.NightCard == current);
        var reachedBothWaysOrNeither = (lines.Count > 0) == meetsOnRoad;
        if (!atDefault || reachedBothWaysOrNeither)
        {
            // pointed elsewhere by the modder, reached both ways, or not reached by either: leave it
            return null;
        }
        if (meetsOnRoad)
        {
            return CardWords.TravelMap;
        }
        var first = lines[0].Line;
        var way = WayIn.All.FirstOrDefault(w => w.Name == CardPhrases.Str(first["at"]));
        int? wanted = way is null ? null : CardPhrases.Str(first["when"]) == "night" && way.NightCard is { } night ? night : way.DayCard;
        return wanted == current ? null : wanted;
    }

    /// <summary>
    /// What the card settings say under "Saved games" about why the place is the one it is, in one sentence: it follows the card's line
    /// on a menu (the place the player came from) or its encounter (the map), or is the modder's own pick, or the card is not reached yet.
    /// </summary>
    public static string SavesFollowWords(JsonObject story, int card, int? savesAs)
    {
        if (SavesAsFollowing(story, card, savesAs) is not null || Lines(story, card).Count == 0 && Encounters(story, card).Count == 0)
        {
            return "Once the card has a line on a menu or an encounter, this follows it: the place the player came from.";
        }
        var way = Lines(story, card) is [var (_, line), ..] ? WayIn.All.FirstOrDefault(w => w.Name == CardPhrases.Str(line["at"])) : null;
        var cameFrom = way is { } w && (w.DayCard == savesAs || w.NightCard == savesAs);
        return cameFrom ? $"It follows the card's way in: the player comes from {CardWords.WayWords(way!.Name)}. Pick another place with Change… if you want."
            : savesAs == CardWords.TravelMap && Encounters(story, card).Count > 0 ? "It follows the card's way in: the party is met on the travel map. Pick another place with Change… if you want."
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
            case "when" when value != "day" && Line(story, index) is { } line && WayIn.All.FirstOrDefault(w => w.Name == CardPhrases.Str(line["at"]))?.NightCard is null:
                return StoryEdit.No("The village square has one card, by day and by night: its line is shown by day.");
            case "text" when value.Length is 0 or > 120 || value.Any(ch => ch is < ' ' or > '~'):
                return StoryEdit.No("A line is one line of plain letters, digits and signs (printable ASCII), 1 to 120 characters.");
        }
        return Changed(story, field switch { "at" => "Line moved to " + CardWords.WayWords(value), "when" => "Time of a line", _ => "Words of a line" }, s =>
        {
            var line = (JsonObject)((JsonArray)s["attachments"]!)[index]!;
            line[field] = value;
            if (field == "at" && WayIn.All.First(w => w.Name == value).NightCard is null)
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
    /// The <c>if</c> of line or encounter <paramref name="index"/> (<paramref name="key"/>: <c>attachments</c> or <c>encounters</c>) as
    /// the condition's phrases write it (CARDS-5); null takes it out, so the line shows, or the encounter is met, whatever holds.
    /// </summary>
    public static StoryEdit SetCondition(JsonObject story, string key, int index, JsonNode? condition)
    {
        if (key is not ("attachments" or "encounters") || (story[key] as JsonArray)?.ElementAtOrDefault(index) is not JsonObject)
        {
            return StoryEdit.No(key == "encounters" ? "There is no such encounter." : "There is no such line.");
        }
        return Changed(story, key == "encounters" ? "Condition of an encounter" : "Condition of a line", s =>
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
        if ((story["state"] as JsonObject)?.ContainsKey(name) == true)
        {
            return StoryEdit.No($"The mod already has a value “{name}”.");
        }
        if ((story["state"] as JsonObject)?.Count >= 64)
        {
            return StoryEdit.No("A mod declares at most 64 values.");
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
        [.. (story["quests"] as JsonObject ?? []).Select(q => new QuestDetail(q.Key, CardPhrases.Str(q.Value?["title"]) ?? "",
            [.. (q.Value?["journal"] as JsonObject ?? []).Select(e => new JournalEntry(e.Key, CardPhrases.Str(e.Value) ?? ""))]))];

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

    private static JsonObject? QuestOf(JsonObject story, string id) => (story["quests"] as JsonObject)?[id] as JsonObject;

    /// <summary>The values the mod declares, as the phrases name them.</summary>
    public static IReadOnlyList<StateName> State(JsonObject story) =>
        [.. (story["state"] as JsonObject ?? []).Select(p => new StateName(p.Key, CardPhrases.Str(p.Value?["kind"]) ?? "flag", CardPhrases.Str(p.Value?["scope"]) == "place"))];

    /// <summary>The quests the mod declares, as the phrases name them.</summary>
    public static IReadOnlyList<QuestName> Quests(JsonObject story) =>
        [.. (story["quests"] as JsonObject ?? []).Select(p => new QuestName(p.Key, CardPhrases.Str(p.Value?["title"]) ?? p.Key,
            [.. (p.Value?["journal"] as JsonObject ?? []).Select(e => e.Key)]))];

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

    private static string N(int n) => n.ToString(CultureInfo.InvariantCulture);
}
