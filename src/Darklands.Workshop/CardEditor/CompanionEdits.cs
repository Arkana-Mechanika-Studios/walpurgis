using System.Globalization;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Darklands.Core.Rules;
using Darklands.Simulation.Mods;

namespace Darklands.Workshop.CardEditor;

/// <summary>
/// The mod's companions (docs/MODS.md "Companions"): who may join the party, as the Quests and state page edits them. Each edit is one word of
/// the companion in mod.json, judged by the game's own reader, so the page refuses exactly what the game would refuse.
/// </summary>
// Not in the original: the Workshop's Quests and state page.
internal static class CompanionEdits
{
    /// <summary>The key of mod.json that holds them.</summary>
    public const string Key = "companions";

    // the words of a companion, in the order they are written
    private static readonly string[] Order = ["name", "shortName", "woman", "figure", "age", "attributes", "skills"];

    /// <summary>The companions the mod describes, by their ids, in the file's order.</summary>
    public static IReadOnlyList<(string Id, JsonObject Json)> All(JsonObject story) =>
        [.. (story[Key] as JsonObject ?? []).Where(c => c.Key != "//" && c.Value is JsonObject).Select(c => (c.Key, (JsonObject)c.Value!))];

    /// <summary>The full name of companion <paramref name="id"/>, or the id while it has none.</summary>
    public static string NameOf(string id, JsonObject json) => CardPhrases.Str(json["name"]) is { Length: > 0 } name ? name : id;

    /// <summary>The name the party's list shows: its own, or the first letters of the full one.</summary>
    public static string ShortNameOf(string id, JsonObject json) =>
        CardPhrases.Str(json["shortName"]) is { Length: > 0 } brief ? brief : ShortOf(NameOf(id, json));

    /// <summary>The short name the game makes of a full one.</summary>
    public static string ShortOf(string name) => name[..Math.Min(name.Length, Companions.MaxShortName)].TrimEnd();

    /// <summary>Whether the companion is a woman.</summary>
    public static bool IsWoman(JsonObject json) => json["woman"] is JsonValue woman && woman.TryGetValue<bool>(out var is_) && is_;

    /// <summary>The companion's figure in battle: the one given, or a man's or a woman's.</summary>
    public static string FigureOf(JsonObject json) => CardPhrases.Str(json["figure"]) ?? (IsWoman(json) ? Companions.Woman : Companions.Man);

    /// <summary>
    /// A new companion called <paramref name="name"/>, with the id its first word gives (<paramref name="id"/>). Everything else is the game's own
    /// until the author says more.
    /// </summary>
    public static StoryEdit Add(JsonObject story, string name, string? shortName, out string id)
    {
        name = name.Trim();
        id = IdFrom(story, name);
        var one = new JsonObject { ["name"] = name };
        if (shortName?.Trim() is { Length: > 0 } brief && brief != ShortOf(name))
        {
            one["shortName"] = brief;
        }
        if (name.Length == 0)
        {
            return StoryEdit.No("Write the companion's name first, as “Anna of the Mill”.");
        }
        if (All(story).Count >= ModFolder.MaxCompanions)
        {
            return StoryEdit.No($"A mod has at most {N(ModFolder.MaxCompanions)} companions.");
        }
        return Refusal(id, one) is { } why ? StoryEdit.No(why) : Put(story, id, one, $"New companion “{name}”");
    }

    /// <summary>Word <paramref name="key"/> of companion <paramref name="id"/> set, or taken out (null): the game's own then stands.</summary>
    public static StoryEdit Set(JsonObject story, string id, string key, JsonNode? value)
    {
        if (Of(story, id) is not { } companion)
        {
            return StoryEdit.No($"The mod has no companion “{id}”.");
        }
        var changed = With(companion, key, value, Order);
        return Refusal(id, changed) is { } why ? StoryEdit.No(why) : Put(story, id, changed, $"{LabelOf(key)} of companion “{NameOf(id, companion)}”");
    }

    /// <summary>
    /// Attribute or skill <paramref name="ability"/> (<paramref name="list"/>: <c>attributes</c> or <c>skills</c>) of a companion set, or taken out
    /// (null): the game's own number then stands. A list with nothing left in it goes.
    /// </summary>
    public static StoryEdit SetAbility(JsonObject story, string id, string list, string ability, int? value)
    {
        if (Of(story, id) is not { } companion)
        {
            return StoryEdit.No($"The mod has no companion “{id}”.");
        }
        var changed = With(companion[list] as JsonObject ?? [], ability, value is int n ? JsonValue.Create(n) : null, []);
        var done = Set(story, id, list, changed.Count == 0 ? null : changed);
        return done with { Label = done.Story is null ? "" : $"{RecordsPage.SaintHelpForm.Spaced(ability)} of companion “{NameOf(id, companion)}”" };
    }

    /// <summary>A companion taken out; refused while the mod's cards name it (<paramref name="cards"/>: their numbers, <see cref="NamedIn"/>).</summary>
    public static StoryEdit Remove(JsonObject story, string id, IReadOnlyList<int> cards)
    {
        if (Of(story, id) is not { } companion)
        {
            return StoryEdit.No($"The mod has no companion “{id}”.");
        }
        if (cards.Count > 0)
        {
            return StoryEdit.No($"The mod still names {NameOf(id, companion)}, in {string.Join(", ", cards.Select(c => $"card {N(c)}"))}. Change that first.");
        }
        var copy = (JsonObject)story.DeepClone();
        var all = (JsonObject)copy[Key]!;
        all.Remove(id);
        if (all.Count == 0)
        {
            copy.Remove(Key);
        }
        return new StoryEdit(copy, null, $"Companion “{NameOf(id, companion)}” taken out");
    }

    /// <summary>The numbers of the cards that name companion <paramref name="id"/>: who lets it join, sends it away, or asks for it.</summary>
    public static IReadOnlyList<int> NamedIn(IEnumerable<JsonObject> cards, string id)
    {
        var asks = new Regex($@"\bcompanion\(\s*{Regex.Escape(id)}\s*\)", RegexOptions.CultureInvariant);
        bool Names(JsonNode? node, string? key) => node switch
        {
            JsonObject o => o.Any(p => Names(p.Value, p.Key)),
            JsonArray a => a.Any(e => Names(e, key)),
            JsonValue v when v.TryGetValue<string>(out var text) => key is "joinParty" or "leaveParty" ? text == id : key != "text" && asks.IsMatch(text),
            _ => false,
        };
        return [.. cards.Where(c => Names(c, null)).Select(c => ModCard.Of(c).Number)];
    }

    /// <summary>
    /// A card in which somebody known by a full name alone (<paramref name="name"/>) is the companion <paramref name="id"/> from now on, wherever
    /// he joins or leaves; the card itself, unchanged, when it does not name him.
    /// </summary>
    public static JsonObject NamedById(JsonObject card, string name, string id)
    {
        var copy = (JsonObject)card.DeepClone();
        void Go(JsonNode? node)
        {
            switch (node)
            {
                case JsonArray list:
                    foreach (var one in list)
                    {
                        Go(one);
                    }
                    break;
                case JsonObject o:
                    if (CardPhrases.Str(o["joinParty"]) == name)
                    {
                        o["joinParty"] = id;
                        o.Remove("shortName");
                    }
                    if (CardPhrases.Str(o["leaveParty"]) == name)
                    {
                        o["leaveParty"] = id;
                    }
                    foreach (var part in o)
                    {
                        Go(part.Value);
                    }
                    break;
            }
        }
        Go(copy);
        return copy;
    }

    private static JsonObject? Of(JsonObject story, string id) => (story[Key] as JsonObject)?[id] as JsonObject;

    // the story with companion id as it is now, the others and their order kept
    private static StoryEdit Put(JsonObject story, string id, JsonObject companion, string label)
    {
        var copy = (JsonObject)story.DeepClone();
        if (copy[Key] is not JsonObject all)
        {
            all = [];
            copy[Key] = all;
        }
        all[id] = companion;
        return new StoryEdit(copy, null, label);
    }

    // an object with one word set or taken out; a new word goes after those that come before it in the order, else last
    private static JsonObject With(JsonObject o, string key, JsonNode? value, string[] order)
    {
        var pairs = o.Select(p => (p.Key, Value: p.Value?.DeepClone())).ToList();
        var at = pairs.FindIndex(p => p.Key == key);
        if (at >= 0)
        {
            pairs.RemoveAt(at);
        }
        if (value is not null)
        {
            var before = order.TakeWhile(k => k != key).ToHashSet(StringComparer.Ordinal);
            pairs.Insert(at >= 0 ? at : order.Contains(key) ? pairs.FindLastIndex(p => before.Contains(p.Key)) + 1 : pairs.Count, (key, value.DeepClone()));
        }
        var changed = new JsonObject();
        foreach (var (name, kept) in pairs)
        {
            changed[name] = kept;
        }
        return changed;
    }

    private static string LabelOf(string key) => key switch
    {
        "name" => "Name",
        "shortName" => "Short name",
        "woman" => "Woman or man",
        "figure" => "Figure",
        "age" => "Age",
        "attributes" => "Attributes",
        _ => "Skills",
    };

    // an id of the mod's own from a name: its first word in small letters ("anna"), with a number when another companion has it
    private static string IdFrom(JsonObject story, string name)
    {
        var word = new string([.. name.Split(' ')[0].Where(char.IsAsciiLetterOrDigit)]).ToLowerInvariant().TrimStart([.. "0123456789"]);
        word = word.Length == 0 ? "companion" : word[..Math.Min(word.Length, StateValue.MaxNameLength - 2)];
        var taken = (story[Key] as JsonObject ?? []).Select(c => c.Key).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var id = word;
        for (var i = 2; taken.Contains(id); i++)
        {
            id = word + N(i);
        }
        return id;
    }

    // what the game says of this companion alone (null: nothing to say)
    private static string? Refusal(string id, JsonObject companion)
    {
        var mod = ModFolder.Parse("", "mod", new JsonObject { ["version"] = "1.0", [Key] = new JsonObject { [id] = companion.DeepClone() } }.ToJsonString(), (_, _) => 0);
        var mark = $"companion \"{id}\"";
        return mod.Problems.FirstOrDefault(p => p.Contains(mark, StringComparison.Ordinal)) is not { } problem ? null
            : "The game would not read this: " + problem[(problem.IndexOf(mark, StringComparison.Ordinal) + mark.Length)..].TrimStart(':', ' ');
    }

    private static string N(int n) => n.ToString(CultureInfo.InvariantCulture);
}
