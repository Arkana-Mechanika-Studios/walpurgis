using System.Text.Json.Nodes;
using Darklands.Simulation.Mods;

namespace Darklands.Workshop.CardEditor;

/// <content>
/// When the ships sail to a map (docs/MODS.md "Passages that open"): mod.json's list <c>passages</c>. A map with no entry has its ships from
/// the first day; with several, one that holds is enough. An entry always has a condition, so taking its last one out takes out the entry.
/// And the game's own quests a map leaves out (<c>gameQuests</c> of the map's entry).
/// </content>
// Not in the original: the Workshop's page of maps.
internal static partial class StoryWays
{
    /// <summary>The passages to map <paramref name="map"/> of mod <paramref name="mod"/>, each with its place in the list.</summary>
    public static IReadOnlyList<(int Index, JsonObject Passage)> PassagesTo(JsonObject story, string map, string mod) =>
        [.. (story["passages"] as JsonArray ?? []).Select((e, i) => (Index: i, Passage: e as JsonObject))
            .Where(p => p.Passage is not null && CardPhrases.Str(p.Passage["to"]) is { } to && (to == map || to == $"{mod}:{map}")).Select(p => (p.Index, p.Passage!))];

    /// <summary>
    /// The ships to <paramref name="map"/> sail also once <paramref name="condition"/> holds; the first such entry closes the way until then.
    /// </summary>
    public static StoryEdit AddPassage(JsonObject story, string map, JsonNode condition) =>
        (story["passages"] as JsonArray)?.Count >= ModFolder.MaxPassages
            ? StoryEdit.No($"A mod has at most {N(ModFolder.MaxPassages)} conditions for its ships.")
            : Changed(story, "When the ships sail", s => List(s, "passages").Add(new JsonObject { ["to"] = map, ["if"] = condition.DeepClone() }));

    /// <summary>The condition of passage <paramref name="index"/>; null takes the passage out.</summary>
    public static StoryEdit SetPassage(JsonObject story, int index, JsonNode? condition) =>
        (story["passages"] as JsonArray)?.ElementAtOrDefault(index) is not JsonObject ? StoryEdit.No("The passage is not there any more.")
            : Changed(story, "When the ships sail", s =>
            {
                var all = (JsonArray)s["passages"]!;
                if (condition is not null)
                {
                    ((JsonObject)all[index]!)["if"] = condition.DeepClone();
                    return;
                }
                all.RemoveAt(index);
                if (all.Count == 0)
                {
                    s.Remove("passages");
                }
            });

    /// <summary>
    /// Whether one of the game's own quests runs on map <paramref name="map"/>, by the word mod.json has for it (<c>dragons</c>). What runs
    /// is not written, as it is so without a word.
    /// </summary>
    public static StoryEdit SwitchQuest(JsonObject story, string map, string quest, bool on) =>
        (story["maps"] as JsonObject)?[map] is not JsonObject ? StoryEdit.No($"The mod has no map \"{map}\".")
            : Changed(story, "The game's quests on the map", s =>
            {
                var entry = (JsonObject)s["maps"]![map]!;
                if (entry["gameQuests"] is not JsonObject quests)
                {
                    if (on)
                    {
                        return;
                    }
                    entry["gameQuests"] = quests = [];
                }
                if (on)
                {
                    quests.Remove(quest);
                }
                else
                {
                    quests[quest] = false;
                }
                if (quests.Count == 0)
                {
                    entry.Remove("gameQuests");
                }
            });
}
