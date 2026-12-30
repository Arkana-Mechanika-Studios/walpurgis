using System.Text.Json.Nodes;
using Darklands.Simulation.Mods;

namespace Darklands.Workshop.CardEditor;

/// <summary>
/// A mod's own cards named by their names instead of their numbers (docs/MODS.md "A card by its name": <c>"next": "$Shrin00"</c>). The
/// Workshop works with numbers everywhere, so the names in a mod.json written by hand are turned into numbers as it is read
/// (<see cref="InNumbers"/>); when it is written back, a link that still leads to the same card keeps the name its author wrote
/// (<see cref="ModCards.Write"/>). Another mod's card (<c>"other-mod:$Shrin00"</c>) stays as written: only the game, with both mods, knows it.
/// </summary>
// Not in the original: the Workshop's card editor.
internal static class CardNames
{
    /// <summary>The numbers of <paramref name="cards"/> by their names, capitals or not, as the game reads them (digits alone name no card).</summary>
    public static Dictionary<string, int> Of(IEnumerable<JsonObject> cards)
    {
        var names = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        foreach (var card in cards.Select(ModCard.Of).Where(c => c.Number > 0 && !c.Name.All(char.IsAsciiDigit)))
        {
            names.TryAdd(card.Name, card.Number);
        }
        return names;
    }

    /// <summary>The cards of a mod.json, as JSON objects.</summary>
    public static IEnumerable<JsonObject> CardsOf(JsonObject manifest) => (manifest["cards"] as JsonArray ?? []).OfType<JsonObject>();

    /// <summary>
    /// <paramref name="manifest"/>, or a part of it, with every card of <paramref name="names"/> named by its number: where the pages of its
    /// cards and their options lead, the cards asked for before, and the ways in. A page's title wins over a card's name, as in the game.
    /// </summary>
    public static JsonObject InNumbers(JsonObject manifest, IReadOnlyDictionary<string, int> names)
    {
        var read = (JsonObject)manifest.DeepClone();
        foreach (var card in CardsOf(read))
        {
            Card(card, names);
        }
        foreach (var way in new[] { "attachments", "encounters", "mapEvents", "events", "arrivals" }.SelectMany(key => (read[key] as JsonArray ?? []).OfType<JsonObject>()))
        {
            Number(way, "card", names);
        }
        foreach (var place in (read["places"] as JsonObject ?? []).Select(p => p.Value).OfType<JsonObject>())
        {
            Number(place, "card", names);
        }
        foreach (var state in (read["cityStates"] as JsonObject ?? []).Select(s => s.Value).OfType<JsonObject>())
        {
            Number(state, "arrival", names);
        }
        return read;
    }

    /// <summary>One card with the cards its pages name by number (<see cref="InNumbers"/>), as a new object.</summary>
    public static JsonObject CardInNumbers(JsonObject card, IReadOnlyDictionary<string, int> names)
    {
        var read = (JsonObject)card.DeepClone();
        Card(read, names);
        return read;
    }

    private static void Card(JsonObject card, IReadOnlyDictionary<string, int> names)
    {
        // (a page of the card is meant first; page titles differ by capitals, card names do not)
        var titles = ModCard.Of(card).Pages.Select(p => p.Id).ToHashSet(StringComparer.Ordinal);
        foreach (var page in (card["pages"] as JsonArray ?? []).OfType<JsonObject>())
        {
            foreach (var field in ModCard.PageExitFields)
            {
                Number(page, field, names, titles);
            }
            foreach (var option in (page["options"] as JsonArray ?? []).OfType<JsonObject>())
            {
                foreach (var field in ModCard.OptionExitFields)
                {
                    Number(option, field, names, titles);
                }
            }
            // (here only cards are named, so a page's title does not count)
            if (page["ifPreviousCard"] is JsonArray before)
            {
                for (var i = 0; i < before.Count; i++)
                {
                    if (NumberOf(before[i], names) is int number)
                    {
                        before[i] = number;
                    }
                }
            }
            else
            {
                Number(page, "ifPreviousCard", names);
            }
        }
    }

    // the word under a key made a number, unless it is one of the <paramref name="titles"/> of the card's pages
    private static void Number(JsonObject holder, string key, IReadOnlyDictionary<string, int> names, IReadOnlySet<string>? titles = null)
    {
        if (NumberOf(holder[key], names, titles) is int number)
        {
            holder[key] = number;
        }
    }

    // the number of the card a word names; "previous" and "original" are the game's own words
    private static int? NumberOf(JsonNode? value, IReadOnlyDictionary<string, int> names, IReadOnlySet<string>? titles = null) =>
        value is JsonValue v && v.TryGetValue<string>(out var word) && word is not ("previous" or "original") && titles?.Contains(word) != true
            && names.TryGetValue(word, out var number) ? number : null;
}
