using System.Globalization;
using System.Text.Json.Nodes;
using Darklands.Workshop.Shell;

namespace Darklands.Workshop.CardEditor;

/// <summary>One text of the mod still holding the editor's placeholder words: what it is, in words, and where the shell goes to change it.</summary>
/// <param name="Words">The finding, as the problems panel says it ("card 366, page “start”: the text is still the editor's placeholder; write your own.").</param>
/// <param name="Place">Where it is: the card editor on the card and page, or the card's settings for a line on a menu.</param>
internal sealed record PlaceholderFound(string Words, ProblemPlace Place);

/// <summary>
/// The texts of a mod that are still the words the editor put there to be replaced (trip 5 of the guide's writer: a card with "Write
/// what the party sees here." shipped with no warning). A page's text, a choice's line and a line on a game's menu each start as
/// a placeholder; Check lists each one as a problem with a jump to it, and "Pack to share…" asks before packing while any remain.
/// Copies of the game's cards start with their own kind of placeholder, which counts the same.
/// </summary>
// Not in the original: the Workshop's card editor.
internal static class Placeholders
{
    /// <summary>The key a problem's place carries for "the card's settings, where the player finds it" (a line on a menu has no page).</summary>
    public const string WhereField = "@where";

    /// <summary>Whether <paramref name="text"/> is still a placeholder: the editor's own, or the one a copy of a game's card starts with.</summary>
    public static bool Is(string? text) =>
        text is CardEdits.PlaceholderText or CardEdits.PlaceholderOption or StoryWays.PlaceholderLine || GameCardCopy.IsPlaceholder(text);

    /// <summary>
    /// Every placeholder left in the mod's cards and in the lines it adds to the game's menus, in card order: a page's text, a
    /// choice's line, a line's words.
    /// </summary>
    /// <param name="cards">The mod's cards as the editor holds them.</param>
    /// <param name="story">The mod's story parts (its lines on the menus).</param>
    public static IReadOnlyList<PlaceholderFound> In(IReadOnlyList<ModCard> cards, JsonObject story)
    {
        var found = new List<PlaceholderFound>();
        found.AddRange(InStory(story));
        foreach (var card in cards)
        {
            foreach (var page in card.Pages)
            {
                var where = $"card {Num(card.Number)}, page “{page.Id}”";
                if (Is(page.Text))
                {
                    found.Add(new($"{where}: the text is still the editor's placeholder; write your own.", PlaceOf(card, page)));
                }
                foreach (var option in page.Options.Where(o => Is(o.Text)))
                {
                    found.Add(new($"{where}, choice {Num(option.Index + 1)}: the line is still the editor's placeholder; write your own.", PlaceOf(card, page)));
                }
            }
            foreach (var (_, line) in StoryWays.Lines(story, card.Number).Where(l => Is(CardPhrases.Str(l.Line["text"]))))
            {
                var at = CardWords.WayWords(CardPhrases.Str(line["at"]) ?? "");
                found.Add(new($"card {Num(card.Number)}: its line on the menu at {at} is still the editor's placeholder; write your own.",
                    new ProblemPlace(ShellPart.CardsKey, card.Number, Field: WhereField)));
            }
        }
        return found;
    }

    /// <summary>
    /// The placeholders of the mod's own story parts, besides the lines on the menus: a quest's title and journal entries still the
    /// words the editor wrote, and an encounter with no terrain chosen (a hand-edited file; the editor always keeps one).
    /// </summary>
    /// <param name="story">The mod's story parts.</param>
    public static IReadOnlyList<PlaceholderFound> InStory(JsonObject story)
    {
        var found = new List<PlaceholderFound>();
        var quests = new ProblemPlace(ShellPart.StateKey);
        foreach (var quest in StoryWays.QuestDetails(story))
        {
            if (StoryWays.IsPlaceholderQuestText(quest.Title))
            {
                found.Add(new($"quest “{quest.Id}”: the title is still the editor's placeholder; write your own.", quests));
            }
            foreach (var entry in quest.Entries.Where(e => StoryWays.IsPlaceholderQuestText(e.Text)))
            {
                found.Add(new($"quest “{quest.Id}”, journal entry “{entry.Name}”: the words are still the editor's placeholder; write your own.", quests));
            }
        }
        foreach (var (encounter, at) in (story["encounters"] as JsonArray ?? []).Select((e, i) => (e as JsonObject, i)))
        {
            if (encounter is not null && (encounter["terrain"] as JsonArray ?? []).Count == 0)
            {
                found.Add(new($"encounter {Num(at + 1)} (card {Num((int?)encounter["card"] ?? 0)}): no terrain is chosen yet; choose where on the map it is met.",
                    new ProblemPlace(ShellPart.RoadKey)));
            }
        }
        return found;
    }

    /// <summary>
    /// The pages whose title (their id, which a translation's keys are made from) holds a space or another sign a text key cannot,
    /// so their text cannot be translated (trip: a title typed as words). Each is told with the safe title the drawer offers.
    /// </summary>
    /// <param name="cards">The mod's cards as the editor holds them.</param>
    public static IReadOnlyList<PlaceholderFound> UnsafeTitles(IReadOnlyList<ModCard> cards)
    {
        var found = new List<PlaceholderFound>();
        foreach (var card in cards)
        {
            foreach (var page in card.Pages.Where(p => !CardEdits.ValidId(p.Id)))
            {
                found.Add(new($"card {Num(card.Number)}, page “{page.Id}”: its title has a space or a sign a translation cannot use, so its text cannot be translated; "
                    + $"open the page and press “Make it safe” (“{CardEdits.SafeId(card.Json, page.Id)}”).", PlaceOf(card, page)));
            }
        }
        return found;
    }

    /// <summary>
    /// Every "Give an item" and "Take an item" of the mod's cards that has no item chosen yet (the picker says "Choose an item…"): the
    /// editor never picks one for the modder (trip 7), so Check says each one and goes to its page.
    /// </summary>
    /// <param name="cards">The mod's cards as the editor holds them.</param>
    public static IReadOnlyList<PlaceholderFound> UnchosenItems(IReadOnlyList<ModCard> cards)
    {
        var found = new List<PlaceholderFound>();
        foreach (var card in cards)
        {
            foreach (var page in card.Pages)
            {
                foreach (var (verb, where) in Unchosen(page.Effects).Select(v => (v, "")).Concat(page.Options.SelectMany(o => Unchosen(o.Json["do"]).Select(v => (v, $", choice {Num(o.Index + 1)}")))))
                {
                    found.Add(new($"card {Num(card.Number)}, page “{page.Id}”{where}: “{verb} an item” has no item chosen yet; choose one.", PlaceOf(card, page)));
                }
            }
        }
        return found;
    }

    // "Give" or "Take" for each giveItem / takeItem of an effects value (one object or a list of them) whose item is empty
    private static IEnumerable<string> Unchosen(JsonNode? effects)
    {
        var objects = effects switch { JsonObject one => [one], JsonArray list => list.OfType<JsonObject>().ToList(), _ => new List<JsonObject>() };
        foreach (var effect in objects)
        {
            foreach (var (key, verb) in new[] { ("giveItem", "Give"), ("takeItem", "Take") })
            {
                if (effect.ContainsKey(key) && (CardPhrases.Str(effect[key]) ?? "").Length == 0)
                {
                    yield return verb;
                }
            }
        }
    }

    private static ProblemPlace PlaceOf(ModCard card, ModPage page) => new(ShellPart.CardsKey, card.Number, Field: page.Id);

    private static string Num(int n) => n.ToString(CultureInfo.InvariantCulture);
}
