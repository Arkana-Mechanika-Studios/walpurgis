using System.Text.Json.Nodes;
using Darklands.Simulation.Mods;

namespace Darklands.Workshop.CardEditor;

/// <content>
/// The cards on coming to a place of a map (docs/MODS.md "Arrivals"): mod.json's list <c>arrivals</c>. The first entry of a place whose
/// condition holds is shown, so their order counts; it is kept and changed among those of one place.
/// </content>
// Not in the original: the Workshop's card editor.
internal static partial class StoryWays
{
    /// <summary>The arrivals that show card <paramref name="card"/>, each with its place in the list.</summary>
    public static IReadOnlyList<(int Index, JsonObject Arrival)> Arrivals(JsonObject story, int card) => Of(story, "arrivals", card);

    /// <summary>The arrivals at one place of a map (<c>northland:isle</c>), in the order the game asks them.</summary>
    public static IReadOnlyList<(int Index, JsonObject Arrival)> ArrivalsAt(JsonObject story, string place, string mod) =>
        [.. (story["arrivals"] as JsonArray ?? []).Select((e, i) => (Index: i, Arrival: e as JsonObject))
            .Where(p => p.Arrival is not null && InTheMod(CardPhrases.Str(p.Arrival["at"]), mod) == InTheMod(place, mod)).Select(p => (p.Index, p.Arrival!))];

    // a place's word without the mod's own id before it: "north-mod:northland:isle" and "northland:isle" are one place
    private static string? InTheMod(string? place, string mod) => place?.StartsWith(mod + ":", StringComparison.Ordinal) == true && place.Count(c => c == ':') == 2 ? place[(mod.Length + 1)..] : place;

    /// <summary>Card <paramref name="card"/> shown on coming to <paramref name="place"/>, after those already there.</summary>
    public static StoryEdit AddArrival(JsonObject story, int card, string place)
    {
        if (card < CardWords.FirstNewCard)
        {
            return StoryEdit.No("Only a new card of the mod (366 and up) can be shown on coming to a place.");
        }
        if ((story["arrivals"] as JsonArray)?.Count >= ModFolder.MaxArrivals)
        {
            return StoryEdit.No($"A mod has at most {N(ModFolder.MaxArrivals)} cards on coming to a place.");
        }
        return Changed(story, $"Card {N(card)} on coming to a place", s => List(s, "arrivals").Add(new JsonObject { ["at"] = place, ["card"] = card }));
    }

    /// <summary>One field of arrival <paramref name="index"/> set: its place (<c>at</c>) or its <c>card</c>.</summary>
    public static StoryEdit SetArrival(JsonObject story, int index, string field, JsonNode value) =>
        (story["arrivals"] as JsonArray)?.ElementAtOrDefault(index) is JsonObject
            ? Changed(story, "Card on coming to a place", s => ((JsonObject)((JsonArray)s["arrivals"]!)[index]!)[field] = value.DeepClone())
            : StoryEdit.No(NoArrival);

    /// <summary>
    /// Arrival <paramref name="index"/> asked before (<paramref name="by"/> below 0) or after the next one of its place: the two change
    /// places in the list, and those of other places stay where they are.
    /// </summary>
    public static StoryEdit MoveArrival(JsonObject story, int index, int by, string mod)
    {
        if ((story["arrivals"] as JsonArray)?.ElementAtOrDefault(index) is not JsonObject moved)
        {
            return StoryEdit.No(NoArrival);
        }
        var here = ArrivalsAt(story, CardPhrases.Str(moved["at"]) ?? "", mod).Select(a => a.Index).ToList();
        var to = here.IndexOf(index) + Math.Sign(by);
        return to < 0 || to >= here.Count ? StoryEdit.No(by < 0 ? "It is the first one asked already." : "It is the last one asked already.")
            : Changed(story, "Order of the cards on coming to a place", s =>
            {
                var all = (JsonArray)s["arrivals"]!;
                var (one, other) = (all[index]!.DeepClone(), all[here[to]]!.DeepClone());
                (all[index], all[here[to]]) = (other, one);
            });
    }

    /// <summary>Arrival <paramref name="index"/> taken out.</summary>
    public static StoryEdit RemoveArrival(JsonObject story, int index) =>
        (story["arrivals"] as JsonArray)?.ElementAtOrDefault(index) is not JsonObject ? StoryEdit.No(NoArrival)
            : Changed(story, "Card on coming to a place taken out", s =>
            {
                var all = (JsonArray)s["arrivals"]!;
                all.RemoveAt(index);
                if (all.Count == 0)
                {
                    s.Remove("arrivals");
                }
            });

    private const string NoArrival = "There is no such card on coming to a place.";
}
