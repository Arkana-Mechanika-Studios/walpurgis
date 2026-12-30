using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Darklands.Content;
using Darklands.Simulation.Mods;
using Darklands.Workshop.Text;

namespace Darklands.Workshop.CardEditor;

/// <summary>
/// A mod's cards as they stand in its mod.json (docs/MODS.md "mod.json", "A card"): read as JSON values the editor changes, and
/// written back with everything else of the file kept as written (<see cref="KeptJson"/>: the comments, the layout, the other
/// keys). Also what the editor needs around the cards: a free card number for a new card, where the game shows a card (the mod's
/// encounters and lines on the game's menus), and the game's own check of the cards as they are being edited.
/// </summary>
// Not in the original: the Workshop's card editor (WORKSHOP-1).
internal static partial class ModCards
{
    /// <summary>
    /// The cards of the mod.json in <paramref name="folder"/>, in order (empty when it has none, or cannot be read), each card of the mod
    /// they name by its name written as its number (<see cref="CardNames"/>).
    /// </summary>
    public static IReadOnlyList<JsonObject> Read(string folder)
    {
        try
        {
            return KeptJson.Parse(ManifestText.Read(folder, out _)) is JsonObject root ? Of(root) : [];
        }
        catch (Exception e) when (e is JsonException or ArgumentException or IOException or UnauthorizedAccessException)
        {
            // (ArgumentException: a word written twice between the same braces)
            return [];
        }
    }

    /// <summary>The cards of a mod.json read already (<see cref="Read"/>).</summary>
    public static List<JsonObject> Of(JsonObject root)
    {
        var cards = CardNames.CardsOf(root).ToList();
        var names = CardNames.Of(cards);
        return [.. cards.Select(c => CardNames.CardInNumbers(c, names))];
    }

    /// <summary>
    /// Writes <paramref name="cards"/> as the mod's "cards" (a mod with none leaves the key out, or empty when it had one) and the story
    /// parts around them when given, keeping the rest of mod.json as it is on disk now (its About may have been written since the cards
    /// were read) and the text of every card, page and option that did not change; a card its author named by its name keeps the name
    /// while the link leads to that card and the card has that name (<see cref="CardNames"/>). Nothing is written when the file would stay the same.
    /// What stands among the cards and is none (a word its author left there) stays behind the card it follows. Returns the file's text.
    /// </summary>
    /// <param name="folder">The mod's folder.</param>
    /// <param name="cards">The cards as the editor holds them.</param>
    /// <param name="story">The story parts as the editor holds them (StoryWays): each key it has is written, each it lacks taken out; null leaves them as on disk.</param>
    /// <param name="taken">What was taken out of the file since it was opened (<see cref="KeptJson.TakenOut"/>).</param>
    public static string Write(string folder, IReadOnlyList<JsonObject> cards, JsonObject? story = null, KeptJson.TakenOut? taken = null)
    {
        var text = ManifestText.Read(folder, out var mark);
        if (KeptJson.Parse(text) is not JsonObject root)
        {
            throw new InvalidDataException($"{ModFolders.ManifestName} is not an object: open it in a text editor to mend it first");
        }
        var updated = CardNames.InNumbers(root, CardNames.Of(CardNames.CardsOf(root)));
        if (updated["cards"] is { } other and not JsonArray && (cards.Count == 0 || other is not JsonObject { Count: 0 }))
        {
            // (no list, and nothing to write: left to its author)
            if (cards.Count > 0)
            {
                throw new InvalidDataException($"\"cards\" in {ModFolders.ManifestName} is not a list: open it in a text editor to mend it first");
            }
        }
        else if (cards.Count > 0 || updated.ContainsKey("cards"))
        {
            updated["cards"] = WithTheOthers(cards, updated["cards"] as JsonArray ?? []);
        }
        foreach (var key in story is null ? [] : StoryWays.Keys)
        {
            if (story!.ContainsKey(key))
            {
                updated[key] = story[key]?.DeepClone();
            }
            else
            {
                updated.Remove(key);
            }
        }
        // (a spec-1 mod.json's "kinds" gains "cards" afterwards, with the other kinds the mod holds: ModManifestKinds.Sync)
        // the file as it was, its names read with the cards as they are now: a name that still means the same card is no change
        var names = CardNames.Of(cards.Count > 0 ? cards : CardNames.CardsOf(root));
        var written = KeptJson.Write(text, updated, CardNames.InNumbers(root, names), taken);
        if (written != text)
        {
            ManifestText.Write(folder, written, mark);
        }
        return written;
    }

    // the cards as a list, with what the list on the disk has among them that is no card
    private static JsonArray WithTheOthers(IReadOnlyList<JsonObject> cards, JsonArray old)
    {
        var list = new JsonArray([.. cards.Select(c => (JsonNode)c.DeepClone())]);
        for (var i = 0; i < old.Count; i++)
        {
            if (old[i] is JsonObject)
            {
                continue;
            }
            // behind the nearest before it that is still there: a card by its number, another of these by its place
            var at = 0;
            for (var b = i - 1; b >= 0 && at == 0; b--)
            {
                at = old[b] is JsonObject card
                    ? list.Select((e, n) => (e, n)).Where(e => e.e is JsonObject c && ModCard.Of(c).Number == ModCard.Of(card).Number).Select(e => e.n + 1).FirstOrDefault()
                    : list.Select((e, n) => (e, n)).Where(e => e.e is not JsonObject && JsonNode.DeepEquals(e.e, old[b])).Select(e => e.n + 1).LastOrDefault();
            }
            list.Insert(at, old[i]?.DeepClone());
        }
        return list;
    }

    /// <summary>
    /// The number a new card of the mod takes: the first from 366 up that no card of the mod has. Other mods may use the same
    /// numbers: a new card's number is its mod's own (docs/MODS.md "How cards are found").
    /// </summary>
    public static int FreeNumber(IEnumerable<int> own)
    {
        var used = new HashSet<int>(own);
        var number = CardWords.FirstNewCard;
        while (used.Contains(number) && number < CardWords.LastCardNumber)
        {
            number++;
        }
        return number;
    }

    /// <summary>
    /// Where the game shows card <paramref name="number"/> of the mod, in sentences: the game's card it replaces, its encounters on
    /// the road, its spots on the map, its lines on the game's menus, and the mod's other cards that lead to it. Empty: nothing leads to it yet.
    /// </summary>
    /// <param name="manifest">The mod.json as the editor holds it (its "encounters", "mapEvents" and "attachments").</param>
    /// <param name="cards">The mod's cards as the editor holds them.</param>
    /// <param name="number">The card.</param>
    public static IReadOnlyList<string> WhereShown(JsonObject? manifest, IReadOnlyList<ModCard> cards, int number)
    {
        var said = new List<string>();
        if (cards.FirstOrDefault(c => c.Number == number) is { Overrides: true })
        {
            said.Add($"It replaces the game's card {Num(number)}, {CardWords.GameCard(number)}, wherever the game shows that card.");
        }
        foreach (var e in (manifest?["encounters"] as JsonArray ?? []).OfType<JsonObject>().Where(e => Is(e["card"], number)))
        {
            var terrain = e["terrain"] is JsonArray t ? string.Join(", ", t.Select(CardWords.Plain)) : "the open country";
            var when = CardWords.Plain(e["when"]) switch { "day" => " by day", "night" => " by night", _ => "" };
            var again = e["notAgainDays"] is { } days ? $"; once met, not again for {CardWords.Plain(days)} days" : "";
            var condition = e["if"] is { } c ? $"; only {CardWords.Condition(c)}" : "";
            said.Add($"The party meets it on the travel map, on {terrain}{when} (an encounter, weight {CardWords.Plain(e["weight"])}){again}{condition}.");
        }
        foreach (var e in (manifest?["mapEvents"] as JsonArray ?? []).OfType<JsonObject>().Where(e => Is(e["card"], number)))
        {
            var when = CardWords.Plain(e["when"]) switch { "day" => " by day", "night" => " by night", _ => "" };
            var condition = e["if"] is { } c ? $"; only {CardWords.Condition(c)}" : "";
            said.Add($"It comes up at a spot on the travel map{when}{condition}.");
        }
        foreach (var (_, e) in StoryWays.Events(manifest ?? [], number))
        {
            var condition = e["if"] is { } c ? $"; only {CardWords.Condition(c)}" : "";
            said.Add($"It starts by itself {EventWords.When(e)}{EventWords.Where(e)}{condition}.");
        }
        foreach (var state in StoryWays.ArrivingAt(manifest ?? [], number))
        {
            said.Add($"It is what the party sees on arriving at a place while the state “{state.Title}” lasts there.");
        }
        said.AddRange(StoryWays.PlacesOf(manifest, number).Select(place => $"It opens when the party arrives at {place}, a new place of the mod."));
        foreach (var (_, arrival) in StoryWays.Arrivals(manifest ?? [], number))
        {
            var condition = arrival["if"] is { } c ? $"; only {CardWords.Condition(c)}" : "";
            said.Add($"The party sees it on coming to {CardWords.Plain(arrival["at"])}, a place of a map{condition}.");
        }
        foreach (var a in (manifest?["attachments"] as JsonArray ?? []).OfType<JsonObject>().Where(a => Is(a["card"], number)))
        {
            var at = CardWords.WayWords(CardWords.Plain(a["at"]));
            var when = CardWords.Plain(a["when"]) switch { "day" => " by day", "night" => " by night", _ => "" };
            var condition = a["if"] is { } c ? $" ({CardWords.Condition(c)})" : "";
            said.Add($"A line on the menu of {at}{when}: “{CardWords.Plain(a["text"])}”{condition}.");
        }
        foreach (var card in cards.Where(c => c.Number != number))
        {
            foreach (var page in card.Pages.Where(p => p.AllExits.Any(x => x.Target.Kind == TargetKind.Card && x.Target.Card == number)))
            {
                said.Add($"Card {Num(card.Number)} of this mod leads here, from its page “{page.Id}”.");
            }
        }
        return said;
    }

    /// <summary>
    /// How the party comes to the card, in a few words for the card list ("a line at the city gate, by day", "met on the road",
    /// "from card 366", "replaces the game's card 40"), or "nothing leads here yet".
    /// </summary>
    public static string HowReached(JsonObject? manifest, IReadOnlyList<ModCard> cards, int number)
    {
        var ways = new List<string>();
        if (cards.FirstOrDefault(c => c.Number == number) is { Overrides: true })
        {
            ways.Add($"replaces the game's card {Num(number)}");
        }
        foreach (var a in (manifest?["attachments"] as JsonArray ?? []).OfType<JsonObject>().Where(a => Is(a["card"], number)))
        {
            var when = CardWords.Plain(a["when"]) switch { "day" => ", by day", "night" => ", by night", _ => "" };
            ways.Add($"a line at {CardWords.WayWords(CardWords.Plain(a["at"]))}{when}");
        }
        if ((manifest?["encounters"] as JsonArray ?? []).OfType<JsonObject>().Any(e => Is(e["card"], number)))
        {
            ways.Add("met on the road");
        }
        if ((manifest?["mapEvents"] as JsonArray ?? []).OfType<JsonObject>().Any(e => Is(e["card"], number)))
        {
            ways.Add("at a spot on the map");
        }
        ways.AddRange(StoryWays.Events(manifest ?? [], number).Select(e => EventWords.When(e.Event)));
        ways.AddRange(StoryWays.ArrivingAt(manifest ?? [], number).Select(s => $"arriving at a place while “{s.Title}” lasts"));
        ways.AddRange(StoryWays.PlacesOf(manifest, number).Select(place => $"arriving at {place}"));
        ways.AddRange(StoryWays.Arrivals(manifest ?? [], number).Select(a => $"on coming to {CardWords.Plain(a.Arrival["at"])}"));
        ways.AddRange(cards.Where(c => c.Number != number && c.Pages.Any(p => p.AllExits.Any(x => x.Target.Kind == TargetKind.Card && x.Target.Card == number)))
            .Select(c => $"from card {Num(c.Number)}"));
        return ways.Count == 0 ? "nothing leads here yet" : string.Join(" · ", ways.Distinct());
    }

    private static bool Is(JsonNode? value, int number) => value is JsonValue v && v.TryGetValue<int>(out var n) && n == number;

    private static string Num(int n) => n.ToString(CultureInfo.InvariantCulture);

    /// <summary>
    /// The game's own check of the cards as the editor holds them (ModFolder, as when the game starts with the mod): the mod.json
    /// read with these cards in place of those on disk. Each problem with the card it is about (null: the mod as a whole) and the
    /// page it names, if any.
    /// </summary>
    /// <param name="unsaved">The texts of the mod's maps not saved yet, by their paths (<see cref="Content.ModManifest.Unsaved"/>), or
    /// null.</param>
    public static IReadOnlyList<CardProblem> Check(string folder, string id, JsonObject? manifest, IReadOnlyList<JsonObject> cards, IReadOnlyDictionary<string, string>? unsaved = null)
    {
        var root = manifest is null ? new JsonObject { ["spec"] = 1, ["id"] = id, ["name"] = id, ["version"] = "1.0.0", ["engine"] = "*", ["kinds"] = new JsonArray("cards") } : (JsonObject)manifest.DeepClone();
        root["cards"] = new JsonArray([.. cards.Select(c => (JsonNode)c.DeepClone())]);
        var mod = ModFolder.Parse(folder, id, root.ToJsonString(), unsaved: unsaved);
        var problems = new List<CardProblem>();
        foreach (var line in mod.Problems)
        {
            var words = line.StartsWith(id + ": ", StringComparison.Ordinal) ? line[(id.Length + 2)..] : line;
            if (CardIn().Match(words) is { Success: true } m)
            {
                var card = int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture);
                var page = PageIn().Match(words) is { Success: true } p ? p.Groups[1].Value : null;
                problems.Add(new CardProblem(card, page, words));
            }
            else if (CardIndexIn().Match(words) is { Success: true } i && int.Parse(i.Groups[1].Value, CultureInfo.InvariantCulture) - 1 is var at
                && at >= 0 && at < cards.Count && ModCard.Of(cards[at]).Number is var n)
            {
                problems.Add(new CardProblem(n, null, words));
            }
        }
        return problems;
    }

    [GeneratedRegex(@"^card (\d+)\b")]
    private static partial Regex CardIn();

    [GeneratedRegex(@"^card #(\d+)\b")]
    private static partial Regex CardIndexIn();

    [GeneratedRegex("page \"([^\"]+)\"")]
    private static partial Regex PageIn();
}

/// <summary>A problem the game's check finds in a card: the card's number, the page it names (or null) and its words.</summary>
internal sealed record CardProblem(int Card, string? Page, string Text);
