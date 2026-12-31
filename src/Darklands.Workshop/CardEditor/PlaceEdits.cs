using System.Globalization;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Darklands.Core.World;
using Darklands.Simulation.Mods;

namespace Darklands.Workshop.CardEditor;

/// <summary>A new place of the mod as the Workshop holds it: its key in mod.json's <c>places</c>, what is written of it, and its id.</summary>
/// <param name="Id">What the story names it by: <c>old-mill:mill</c>.</param>
internal sealed record StoryPlace(string Key, string Id, JsonObject Json)
{
    public string Name => CardPhrases.Str(Json["name"]) ?? "";

    public NewPlaceKind Kind => NewPlaceKind.Of(CardPhrases.Str(Json["kind"]) ?? "") ?? NewPlaceKind.All[0];

    /// <summary>The mod's own picture of it on the map, by its name in mod.json, or null: one of the game's icons.</summary>
    public string? Picture => CardPhrases.Str(Json["icon"]) is { } name && ModFileNames.IsModName(name) ? name : null;

    /// <summary>The game's icon it is drawn with (also when <see cref="Picture"/> cannot be shown): the one chosen, else its kind's.</summary>
    public int Icon => CardPhrases.Int(Json["icon"]) ?? Kind.Icon;

    public (int Column, int Row)? Square =>
        Json["at"] is JsonArray { Count: 2 } at && CardPhrases.Int(at[0]) is { } column && CardPhrases.Int(at[1]) is { } row ? (column, row) : null;

    /// <summary>How near the party must be to read its name on the map (0, as when nothing is written: not named).</summary>
    public int Notice => CardPhrases.Int(Json["notice"]) ?? 0;

    /// <summary>The card shown on arrival, or null: the plain one.</summary>
    public int? Card => CardPhrases.Int(Json["card"]);
}

/// <summary>
/// The edits of the mod's new places (mod.json's <c>places</c>, docs/MODS.md "New places"): each makes a new story, as every edit of
/// <see cref="StoryWays"/>, and is one step of the undo history. A place's key is made from its first name and never changes after, as the
/// story and the players' saved games know the place by it.
/// </summary>
// Not in the original: the Workshop's page of new places.
internal static partial class PlaceEdits
{
    /// <summary>The mod's new places, in mod.json's order.</summary>
    public static IReadOnlyList<StoryPlace> Of(JsonObject story, string mod) =>
        [.. (story["places"] as JsonObject ?? []).Where(p => p.Key != "//" && p.Value is JsonObject).Select(p => new StoryPlace(p.Key, $"{mod}:{p.Key}", (JsonObject)p.Value!))];

    /// <summary>A new place called <paramref name="name"/> at a square; <paramref name="key"/> is the key it got, none of <paramref name="used"/>, those of places taken out.</summary>
    public static StoryEdit Add(JsonObject story, string name, string kind, int column, int row, out string key, IReadOnlySet<string>? used = null)
    {
        name = name.Trim();
        var taken = story["places"] as JsonObject ?? [];
        key = KeyOf(name, k => taken.ContainsKey(k) || used?.Contains(k) == true);
        if (NameRefusal(name) is { } refused)
        {
            return StoryEdit.No(refused);
        }
        if (NewPlaceKind.Of(kind) is null)
        {
            return StoryEdit.No("Choose what the place is.");
        }
        if (taken.Count(p => p.Key != "//") >= ModFolder.MaxPlaces)
        {
            return StoryEdit.No($"A mod adds at most {N(ModFolder.MaxPlaces)} places.");
        }
        var added = key;
        return Changed(story, $"New place {name}", places => places[added] = new JsonObject { ["name"] = name, ["kind"] = kind, ["at"] = new JsonArray(column, row) });
    }

    /// <summary>One field of a place set, or taken out (null: back to what the kind or the game gives).</summary>
    public static StoryEdit Set(JsonObject story, string key, string field, JsonNode? value)
    {
        if ((story["places"] as JsonObject)?[key] is not JsonObject)
        {
            return StoryEdit.No("There is no such place.");
        }
        switch (field)
        {
            case "name" when NameRefusal(CardPhrases.Str(value) ?? "") is { } refused:
                return StoryEdit.No(refused);
            case "kind" when NewPlaceKind.Of(CardPhrases.Str(value) ?? "") is null:
                return StoryEdit.No("Choose what the place is.");
            case "notice" when value is not null && CardPhrases.Int(value) is not (>= 0 and <= ModPlaceEntry.MaxNotice):
                return StoryEdit.No($"Its name shows from 0 (never) to {N(ModPlaceEntry.MaxNotice)} squares away.");
        }
        return Changed(story, field switch
        {
            "name" => "Name of a place",
            "kind" => "Kind of a place",
            "icon" => "Picture of a place on the map",
            "at" => "Place moved on the map",
            "notice" => "How near a place is named",
            "card" => "Card of a place",
            _ => "When a place is there",
        }, places =>
        {
            var place = (JsonObject)places[key]!;
            if (value is null)
            {
                place.Remove(field);
            }
            else
            {
                place[field] = value.DeepClone();
            }
            // another kind brings its own icon; a picture of the modder's own stays
            if (field == "kind" && !ModFileNames.IsModName(CardPhrases.Str(place["icon"])))
            {
                place.Remove("icon");
            }
        });
    }

    /// <summary>
    /// A place taken out. Refused while the story names it: <paramref name="named"/> says where ("a quest", "a card"), empty when nothing
    /// does (<see cref="Named"/>).
    /// </summary>
    public static StoryEdit Remove(JsonObject story, string key, IReadOnlyList<string> named) =>
        (story["places"] as JsonObject)?[key] is not JsonObject place ? StoryEdit.No("There is no such place.")
        : named.Count > 0 ? StoryEdit.No($"The story still names this place, in {string.Join(" and ", named)}. Change that first.")
        : Changed(story, $"Took out the place {CardPhrases.Str(place["name"])}", places => places.Remove(key));

    /// <summary>What of the mod names the place <paramref name="id"/>, in words.</summary>
    public static IReadOnlyList<string> Named(JsonObject story, IEnumerable<JsonObject> cards, string id)
    {
        // the id as a whole word: in a text of its own, or inside a condition written as a formula
        var word = new Regex($"(?<![\\w:-]){Regex.Escape(id)}(?![\\w-])", RegexOptions.CultureInvariant);
        bool In(JsonNode? node) => node switch
        {
            JsonObject o => o.Any(p => In(p.Value)),
            JsonArray a => a.Any(In),
            JsonValue v => v.TryGetValue<string>(out var text) && word.IsMatch(text),
            _ => false,
        };
        var named = cards.Where(In).Select(c => "card " + (CardPhrases.Int(c["number"]) is { } n ? N(n) : "?")).ToList();
        foreach (var (part, words) in new[]
        {
            ("quests", "a quest"), ("mapEvents", "a spot on the map"), ("arrivals", "a card on coming to a place"), ("passages", "a passage of the ships"),
            ("encounters", "a meeting on the road"), ("attachments", "a line on a menu"), ("events", "a card that comes on a date"), ("places", "the condition of a place"),
        })
        {
            if (In(story[part]))
            {
                named.Add(words);
            }
        }
        return named;
    }

    // why a name cannot be a place's, as the game reads it, or null
    private static string? NameRefusal(string name) =>
        name.Trim().Length == 0 ? "Give the place a name."
        : name.Trim().Length > ModPlaceEntry.MaxName ? $"A place's name has at most {N(ModPlaceEntry.MaxName)} letters, as the game's own."
        : name.Contains('$', StringComparison.Ordinal) || Core.GameTextCodec.Decode(Core.GameTextCodec.Encode(name)) != name ? "The game's fonts cannot show one of these letters."
        : null;

    // "Old Mill" → "old-mill", "old-mill-2" when there is one, or was; "Köln" → "koeln"
    internal static string KeyOf(string name, Func<string, bool> taken)
    {
        var plain = NotPlain().Replace(RecordsPage.PlainLetters.Of(name).Replace("'", "", StringComparison.Ordinal), "-").Trim('-');
        plain = plain.Length == 0 || !char.IsAsciiLetterLower(plain[0]) ? ("place-" + plain).TrimEnd('-') : plain;
        var key = plain;
        for (var n = 2; taken(key); n++)
        {
            key = $"{plain}-{N(n)}";
        }
        return key;
    }

    [GeneratedRegex("[^a-z0-9]+")]
    private static partial Regex NotPlain();

    private static StoryEdit Changed(JsonObject story, string label, Action<JsonObject> change)
    {
        var copy = (JsonObject)story.DeepClone();
        if (copy["places"] is not JsonObject places)
        {
            copy["places"] = places = [];
        }
        change(places);
        if (places.Count == 0)
        {
            copy.Remove("places");
        }
        return new StoryEdit(copy, null, label);
    }

    private static string N(int n) => n.ToString(CultureInfo.InvariantCulture);
}
