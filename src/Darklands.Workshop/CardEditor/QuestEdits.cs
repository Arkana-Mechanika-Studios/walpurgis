using System.Globalization;
using System.Text.Json.Nodes;
using Darklands.Content.Formats.Text.Strings;
using Darklands.Core;
using Darklands.Simulation.Mods;

namespace Darklands.Workshop.CardEditor;

/// <summary>
/// One of a quest's own $-words (docs/MODS.md "Quest details") as the Workshop's buttons offer it: the word mod.json writes
/// (<c>$deliveryGiver</c>), its name on the button ("giver"), what it says, and an example for the previews.
/// </summary>
internal sealed record QuestWord(string Word, string Button, string Says, string Example);

/// <summary>
/// The details of a mod's quest as the Quests and state page edits them (docs/MODS.md "Quest details"): who gives it, where it leads,
/// what it promises, its deadline. Each edit is one key of the quest in mod.json, judged by the game's own reader, so the page
/// refuses exactly what the game would refuse. Beside them, the quest's $-words for the buttons and the previews.
/// </summary>
// Not in the original: the Workshop's Quests and state page.
internal static class QuestEdits
{
    // where a new key goes in the quest: the title first, the journal last, the details between them in this order
    private static readonly string[] Order = ["title", "giver", "destination", "reward", "expires", "journal"];

    /// <summary>The words each detail has on the page, for the history's labels ("Reward of quest “delivery”").</summary>
    private static string LabelOf(string key) => key switch
    {
        "giver" => "Giver",
        "destination" => "Destination",
        "reward" => "Reward",
        _ => "Deadline",
    };

    /// <summary>The quest <paramref name="id"/> as mod.json holds it, or null when the mod has none.</summary>
    public static JsonObject? Quest(JsonObject story, string id) => (story["quests"] as JsonObject)?[id] as JsonObject;

    /// <summary>
    /// Detail <paramref name="key"/> (<c>giver</c>, <c>destination</c>, <c>reward</c>, <c>expires</c>) of quest <paramref name="id"/>
    /// set, or taken out (null). Refused with the reason when the game would not read it.
    /// </summary>
    public static StoryEdit Set(JsonObject story, string id, string key, JsonNode? value)
    {
        if (Quest(story, id) is not { } quest)
        {
            return StoryEdit.No($"The mod has no quest “{id}”.");
        }
        var changed = new JsonObject();
        var pairs = quest.Where(p => p.Key != key).Select(p => (p.Key, Value: p.Value?.DeepClone())).ToList();
        if (value is not null)
        {
            // after the last key that comes before it (a key the Workshop does not know keeps its place)
            var before = Order.TakeWhile(k => k != key).ToHashSet(StringComparer.Ordinal);
            pairs.Insert(pairs.FindLastIndex(p => before.Contains(p.Key)) + 1, (key, value.DeepClone()));
        }
        foreach (var (name, kept) in pairs)
        {
            changed[name] = kept;
        }
        if (value is not null && Refusal(id, changed) is { } why)
        {
            return StoryEdit.No(why);
        }
        var copy = (JsonObject)story.DeepClone();
        ((JsonObject)copy["quests"]!)[id] = changed;
        return new StoryEdit(copy, null, $"{LabelOf(key)} of quest “{id}”");
    }

    /// <summary>One part of the quest's reward set, or taken out (null); a reward with nothing left in it goes.</summary>
    public static StoryEdit SetReward(JsonObject story, string id, string part, JsonNode? value)
    {
        var reward = Quest(story, id)?["reward"]?.DeepClone() as JsonObject ?? [];
        reward.Remove(part);
        if (value is not null)
        {
            reward[part] = value.DeepClone();
        }
        if (!reward.ContainsKey("item"))
        {
            reward.Remove("count");
        }
        return Set(story, id, "reward", reward.Any(p => p.Key is "florins" or "item" or "fame" or "reputation") ? reward : null);
    }

    // what the game says of this quest alone (null: nothing to say); an id of the mod's own things is taken as good, as the page's
    //   lists offer only real ones
    private static string? Refusal(string id, JsonObject quest)
    {
        var alone = (JsonObject)quest.DeepClone();
        if (alone["destination"] is JsonObject leads && leads.ContainsKey("world"))
        {
            // (read alone, the mod has no map to look its land up in: another mod's is not looked up)
            leads["world"] = "other:land";
        }
        var mod = ModFolder.Parse("", "mod", new JsonObject { ["version"] = "1.0", ["quests"] = new JsonObject { [id] = alone } }.ToJsonString(), (_, _) => 0);
        var problem = mod.Problems.FirstOrDefault(p => p.Contains($"quest \"{id}\"", StringComparison.Ordinal));
        return problem is null ? null : "The game would not read this: " + problem[(problem.IndexOf($"quest \"{id}\"", StringComparison.Ordinal) + id.Length + 8)..].TrimStart(':', ' ');
    }

    /// <summary>
    /// The $-words a quest has (docs/MODS.md "Quest details"): one for each detail it declares, and always its days.
    /// <paramref name="nameOf"/> names a place or an item by its id for the examples.
    /// </summary>
    public static IReadOnlyList<QuestWord> Words(string id, JsonObject quest, Func<string, string?>? nameOf = null)
    {
        var words = new List<QuestWord>();
        void Add(string ending, string button, string says, string example) => words.Add(new QuestWord("$" + id + ending, button, says, example));
        if (quest["giver"] is JsonObject giver)
        {
            Add(QuestWords.Giver, "giver", "who gives the quest", CardPhrases.Str(giver["name"]) ?? DrawnGiver(CardPhrases.Str(giver["draw"])));
        }
        if (quest.ContainsKey("giver") || quest.ContainsKey("destination") || quest.ContainsKey("reward"))
        {
            Add(QuestWords.From, "where given", "the place where the quest was given", "Augsburg");
        }
        if (quest["destination"] is JsonObject destination)
        {
            var spot = SpotJson(destination);
            Add(QuestWords.Destination, "destination", spot ? "where the spot on the map is" : "the place the quest leads to",
                spot ? "a spot in the forest, two days north of Ulm" : CardPhrases.Str(destination["place"]) is { } place ? nameOf?.Invoke(place) ?? place : "Ulm");
        }
        if (quest["reward"] is JsonObject reward)
        {
            Add(QuestWords.Reward, "reward", "what the quest promises", RewardExample(reward, nameOf));
        }
        Add(QuestWords.Days, "days left", "how many days are left",
            CardPhrases.Int((quest["expires"] as JsonObject)?["days"]) is { } days ? N(days) : "30");
        return words;
    }

    // an example of the names the game draws, of the kind the quest's form asks for (QuestGiver.Lists): the family name only where it has one
    private static string DrawnGiver(string? kind) => kind switch
    {
        "manFirstName" => "Konrad",
        "womanFirstName" => "Klara",
        "woman" or "merchantWoman" => "Klara Weber",
        _ => "Konrad Weber",
    };

    /// <summary>
    /// The days quest <paramref name="id"/> gives the party: its own deadline, or, when it has none, the one the first card that starts it
    /// gives it (<c>startQuest</c> with <c>expires</c>); null: none. A deadline in hours counts as the days it takes, rounded up. A Try starts
    /// with them.
    /// </summary>
    public static int? DeadlineDays(JsonObject story, IEnumerable<ModCard> cards, string id)
    {
        static int? Days(JsonNode? expires) => expires is not JsonObject time ? null
            : CardPhrases.Int(time["days"]) ?? (CardPhrases.Int(time["hours"]) is { } hours ? (hours + 23) / 24 : null);
        // every "startQuest" of the card, on a page or a choice
        static IEnumerable<JsonObject> Starts(JsonNode? node, string id) => node switch
        {
            JsonObject o => o.SelectMany(p => Starts(p.Value, id)).Concat(CardPhrases.Str(o["startQuest"]) == id ? [o] : []),
            JsonArray list => list.SelectMany(n => Starts(n, id)),
            _ => [],
        };
        return Days(Quest(story, id)?["expires"]) ?? cards.SelectMany(c => Starts(c.Json, id)).Select(s => Days(s["expires"])).FirstOrDefault(d => d is not null);
    }

    /// <summary>
    /// The $-words the quest would have with the details it lacks: <see cref="QuestWord.Says"/> is what is missing ("has no giver yet"),
    /// for the editor to say instead of calling the word unknown. The game shows such a word as written.
    /// </summary>
    public static IReadOnlyList<QuestWord> Missing(string id, JsonObject quest)
    {
        var there = Words(id, quest).Select(w => w.Word).ToHashSet(StringComparer.Ordinal);
        return
        [
            .. new[]
            {
                (Ending: QuestWords.Giver, Button: "giver", Lacks: "has no giver yet"),
                (Ending: QuestWords.From, Button: "where given", Lacks: "does not remember where it was given yet: it does once it has a giver, a destination or a reward"),
                (Ending: QuestWords.Destination, Button: "destination", Lacks: "has no destination yet"),
                (Ending: QuestWords.Reward, Button: "reward", Lacks: "has no reward yet"),
            }.Select(w => new QuestWord("$" + id + w.Ending, w.Button, w.Lacks, "")).Where(w => !there.Contains(w.Word)),
        ];
    }

    /// <summary>Whether a destination as mod.json writes it is a spot on the map: a square, or a random spot.</summary>
    public static bool SpotJson(JsonObject? destination) => destination is not null && (destination.ContainsKey("square") || CardPhrases.Str(destination["random"]) == "spot");

    // "7 florins and a pilgrim's staff", in the game's own words: the money between its two amounts, the item by its name
    private static string RewardExample(JsonObject reward, Func<string, string?>? nameOf)
    {
        var parts = new List<string>();
        if (Range(reward["florins"]) is var (from, to))
        {
            parts.Add($"{N((from + to) / 2)} florins");
        }
        if (CardPhrases.Str(reward["item"]) is { Length: > 0 } item)
        {
            parts.Add(nameOf?.Invoke(item) is { } name ? QuestWords.ItemWords(name, CardPhrases.Int(reward["count"]) ?? 1, substance: false, Say) : item);
        }
        if (reward.ContainsKey("fame"))
        {
            parts.Add("fame");
        }
        if (reward.ContainsKey("reputation"))
        {
            parts.Add("a better name in Augsburg");
        }
        return QuestWords.Joined(parts, Say) ?? "";
    }

    private static string Say(GameText text) => OriginalMessageText.OwnWords(text) ?? text.Id;

    /// <summary>An amount of the reward: one number or two (<c>[5, 10]</c>), or null when it is not there.</summary>
    public static (int From, int To)? Range(JsonNode? value) => value switch
    {
        JsonArray { Count: 2 } a when CardPhrases.Int(a[0]) is { } from && CardPhrases.Int(a[1]) is { } to => (from, to),
        _ when CardPhrases.Int(value) is { } n => (n, n),
        _ => null,
    };

    /// <summary>An amount as mod.json writes it: one number when both are the same.</summary>
    public static JsonNode RangeJson(int from, int to) => from == to ? JsonValue.Create(from) : new JsonArray(Math.Min(from, to), Math.Max(from, to));

    /// <summary>
    /// A title as the lists show it: the quest's own words by their names, "A parcel for ‹destination›" for
    /// "A parcel for $deliveryDestination".
    /// </summary>
    public static string Readable(string title, IReadOnlyList<QuestWord> words) =>
        QuestWords.Fill(title, name => words.FirstOrDefault(w => w.Word == "$" + name) is { } word ? $"‹{word.Button}›" : null);

    private static string N(int n) => n.ToString(CultureInfo.InvariantCulture);
}
