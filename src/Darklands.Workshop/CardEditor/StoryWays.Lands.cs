using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace Darklands.Workshop.CardEditor;

/// <summary>In which lands a line, an encounter or a dated event counts, read out of its condition.</summary>
/// <param name="Lands">Their codes, <see cref="PlaceLand.Home"/> for the game's own; empty: the condition says it in a way of its
/// own.</param>
/// <param name="Rest">What else the condition asks, or null.</param>
internal sealed record StoryLands(IReadOnlyList<string> Lands, JsonNode? Rest);

/// <content>
/// In which lands a line on a menu, an encounter or an event on a date counts (docs/MODS.md "Naming a land and a place"): one that asks for
/// no land counts in the game's own only, so the lands are a part of its condition, <c>world(northland)</c> or <c>(world(home) or
/// world(northland))</c>, which the editor shows as chips.
/// </content>
// Not in the original: the Workshop's card editor.
internal static partial class StoryWays
{
    /// <summary>The lands an entry with the condition <paramref name="condition"/> counts in.</summary>
    public static StoryLands LandsOf(JsonNode? condition, IReadOnlyList<PlaceLand> maps)
    {
        var clauses = CardPhrases.Clauses(condition);
        var asked = clauses.Where(c => CardPhrases.Str(c["kind"]) == CardPhrases.LandClause).ToList();
        if (clauses.Any(c => CardPhrases.Str(c["kind"]) == "expression" && AsksLand().IsMatch(CardPhrases.Str(c["text"]) ?? "")))
        {
            return new([], condition);
        }
        if (asked.Count == 0)
        {
            return new([PlaceLand.Home], condition);
        }
        var lands = CardPhrases.LandsOf(asked[0]).Select(l => l == PlaceLand.Home ? l : maps.FirstOrDefault(m => l == m.Id || l == $"{m.Mod}:{m.Id}")?.Id).ToList();
        // (a land of another mod, a land it must not be, two such clauses: said by the condition's own phrases)
        return asked.Count > 1 || asked[0]["negate"]?.GetValue<bool>() == true || lands.Contains(null) ? new([], condition)
            : new([.. lands.OfType<string>().Distinct()], CardPhrases.WriteCondition([.. clauses.Where(c => c != asked[0])]).Value);
    }

    /// <summary>
    /// The places a condition asks the party to be at that lie in none of the <paramref name="lands"/> it counts in, each with its land: it
    /// can never hold there. A place of another mod's map is left out, for its land is not one of the chips.
    /// </summary>
    public static IReadOnlyList<(string Place, string Land)> LandsMissing(JsonNode? condition, IReadOnlyList<string> lands, IReadOnlyList<PlaceLand> maps) =>
        [.. CardPhrases.Clauses(condition).Where(c => CardPhrases.Str(c["kind"]) == "place" && c["negate"]?.GetValue<bool>() != true)
            .Select(c => CardPhrases.Str(c["at"]) ?? "").Where(at => at.Contains(':', StringComparison.Ordinal))
            .Select(at => (Place: at, Land: PlaceLand.Of(maps, at)?.Id ?? (at.Count(l => l == ':') == 1 ? PlaceLand.Home : "")))
            .Where(p => p.Land.Length > 0 && !lands.Contains(p.Land)).DistinctBy(p => p.Land)];

    /// <summary>The condition <paramref name="rest"/> with the lands it is to count in; one that counts at home only names no land.</summary>
    public static PhraseChange WithLands(JsonNode? rest, IReadOnlyList<string> lands) =>
        CardPhrases.WriteCondition([.. lands is [PlaceLand.Home] ? [] : new[] { new JsonObject { ["kind"] = CardPhrases.LandClause, ["lands"] = string.Join(' ', lands), ["negate"] = false } },
            .. CardPhrases.Clauses(rest)]);

    /// <summary>
    /// Entry <paramref name="index"/> of <paramref name="key"/> (<c>attachments</c>, <c>encounters</c>, <c>events</c>) made to count in
    /// <paramref name="land"/> too, or no more; in one land at least it counts.
    /// </summary>
    public static StoryEdit SwitchLand(JsonObject story, string key, int index, string land, IReadOnlyList<PlaceLand> maps)
    {
        var condition = ((story[key] as JsonArray)?.ElementAtOrDefault(index) as JsonObject)?["if"];
        var (lands, rest) = LandsOf(condition, maps);
        var on = !lands.Contains(land);
        if (!on && lands.Count == 1)
        {
            return StoryEdit.No("It counts in one land at least: add another land before you take this one out.");
        }
        // in the order the chips have
        var written = WithLands(rest, [.. new[] { PlaceLand.Home }.Concat(maps.Select(m => m.Id)).Where(l => l == land ? on : lands.Contains(l))]);
        return written.Refused is { } why ? StoryEdit.No(why) : SetCondition(story, key, index, written.Value);
    }

    [GeneratedRegex(@"\bworld\s*\(")]
    private static partial Regex AsksLand();
}
