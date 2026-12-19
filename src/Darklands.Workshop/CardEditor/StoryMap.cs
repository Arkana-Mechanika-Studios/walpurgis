using System.Globalization;
using System.Text.Json.Nodes;
using Darklands.Simulation.Mods;

namespace Darklands.Workshop.CardEditor;

/// <summary>
/// The story map of a mod (CARDS-10): the landing page of the Cards part, the whole mod's cards on one board. A card is a box (its
/// number and title, its picture, whether it is new or replaces a card of the game); the ways the player gets into the cards are
/// boxes at the left (a place on the game's menus, "On the road"), each with a row per line or encounter, and an arrow from the row to
/// its card; every way out of a card into another card of the mod is an arrow from a row of its box, every way out into the game
/// (back where the party came from, a card of the game) a pill in the row, like the storyboard's. It is laid out by the storyboard's
/// own columns and drawn by the same board, so a box is moved, panned and zoomed the same way.
/// </summary>
// Not in the original: the Workshop's card editor.
internal static class StoryMap
{
    /// <summary>The "card" under which the map's boxes are kept in workshop-layout.json (no card has number 0).</summary>
    public const int LayoutCard = 0;

    /// <summary>The picture a card box shows is this wide (its height follows at 8 to 5).</summary>
    public const int PictureWidth = 128;

    private const double PictureRoom = 94;

    // the room the box's Open button takes under its rows
    private const double OpenRoom = 36;

    /// <summary>The key of a card's box (the key its place is kept under in the layout file).</summary>
    public static string CardKey(int number) => "card:" + number.ToString(CultureInfo.InvariantCulture);

    /// <summary>The key of the box of a place on the game's menus ("in:cityGate") or, with null, of the road.</summary>
    public static string EntranceKey(string? way) => way is null ? "in:road" : "in:" + way;

    /// <summary>The words a card box says of its kind: a new card, or the card of the game it replaces.</summary>
    public static string KindWords(ModCard card) => card.Overrides ? "Replaces" : "New card";

    /// <summary>The story map of <paramref name="cards"/>.</summary>
    /// <param name="cards">The mod's cards.</param>
    /// <param name="story">The mod's story parts: its menu lines and encounters (<see cref="StoryWays"/>).</param>
    /// <param name="titles">What the Workshop calls each of the mod's cards (its title, else its first words).</param>
    /// <param name="placed">Where the modder put boxes (the layout kept under <see cref="LayoutCard"/>), by key.</param>
    /// <param name="arrival">Where a card is reached from, for its "back" pills, or null.</param>
    /// <param name="picture">The card's small picture, or null when it has none the editor can draw.</param>
    public static StoryBoardLayout Of(IReadOnlyList<ModCard> cards, JsonObject story, Func<int, string?> titles,
        IReadOnlyDictionary<string, (double X, double Y)>? placed = null, Func<ModCard, Arrival?>? arrival = null, Func<ModCard, object?>? picture = null)
    {
        var own = cards.Select(c => c.Number).ToList();
        var drafts = new List<BoardBox>();
        var index = 1;
        foreach (var entrance in Entrances(story, own, titles))
        {
            drafts.Add(entrance with { Page = index++ });
        }
        foreach (var card in cards)
        {
            drafts.Add(CardBox(card, index++, own, titles, arrival?.Invoke(card), picture?.Invoke(card)));
        }
        return StoryBoard.Arrange(drafts, placed, "");
    }

    // ---- a card as a box ----

    private static BoardBox CardBox(ModCard card, int page, List<int> own, Func<int, string?> titles, Arrival? arrival, object? picture)
    {
        var kind = card.Overrides ? BoardKind.Replaces : BoardKind.NewCard;
        var rows = new List<BoardRow>();
        // one row for each place the card leads to out of itself (its pages are said in the row: "from “shrine”")
        var exits = card.Pages.SelectMany(p => p.AllExits.Select(e => (Page: p, Exit: e)))
            .Where(x => x.Exit.Target.Kind is TargetKind.Card or TargetKind.Previous or TargetKind.Original)
            .Where(x => x.Exit.Target.Kind != TargetKind.Card || x.Exit.Target.Card != card.Number)
            .GroupBy(x => x.Exit.Target);
        foreach (var way in exits)
        {
            var from = way.Select(x => x.Page.Id).Distinct().ToList();
            var label = "from " + string.Join(", ", from.Select(id => "“" + id + "”"));
            var linked = way.Key.Kind == TargetKind.Card && own.Contains(way.Key.Card);
            rows.Add(new BoardRow(way.First().Page.Index, way.First().Exit.Option, way.First().Exit.Field, label, null, way.Key,
                linked ? CardKey(way.Key.Card) : null, linked ? null : StoryBoard.PillOf(way.Key, own, titles, arrival), false, false, false));
        }
        var title = card.Display(40);
        var ways = rows.Count;
        var question = $"{Count(card.Pages.Count, "page")}, {(ways == 0 ? "no way out to another card" : Count(ways, "way") + " out to other cards")}";
        var width = StoryBoard.BoxWidth;
        var height = StoryBoard.HeightOf(width, null, question, rows) + OpenRoom + (picture is null ? 0 : PictureRoom);
        return new BoardBox(CardKey(card.Number), card.Number.ToString(CultureInfo.InvariantCulture), page, kind, KindWords(card),
            $"{card.Number.ToString(CultureInfo.InvariantCulture)}  {title}", null, question, rows, 0, 0, width, height, false, picture);
    }

    private static string Count(int n, string word) => $"{n.ToString(CultureInfo.InvariantCulture)} {word}{(n == 1 ? "" : "s")}";

    // ---- the ways in as boxes ----

    // a box for each place of the game's menus that has a line of the mod, and one for the road if any encounter starts a card
    private static IEnumerable<BoardBox> Entrances(JsonObject story, List<int> own, Func<int, string?> titles)
    {
        var lines = (story["attachments"] as JsonArray ?? []).Select((l, i) => (Index: i, Line: l as JsonObject)).Where(p => p.Line is not null).ToList();
        foreach (var way in WayIn.All)
        {
            var here = lines.Where(p => CardPhrases.Str(p.Line!["at"]) == way.Name).ToList();
            if (here.Count == 0)
            {
                continue;
            }
            var rows = here.Select(p =>
            {
                var text = CardPhrases.Str(p.Line!["text"]) is { Length: > 0 } t ? t : "(no words yet)";
                var when = CardPhrases.Str(p.Line["when"]);
                var condition = when switch { "night" => "at night", "any" => "any time", _ => null };
                return EntranceRow(p.Index, "line", text, condition, CardPhrases.Int(p.Line["card"]), own, titles);
            }).ToList();
            yield return Entrance(EntranceKey(way.Name), "At " + CardWords.WayWords(way.Name), "On the game's menu", rows);
        }
        var encounters = (story["encounters"] as JsonArray ?? []).Select((e, i) => (Index: i, Encounter: e as JsonObject)).Where(p => p.Encounter is not null).ToList();
        if (encounters.Count > 0)
        {
            var rows = encounters.Select(p =>
            {
                var terrains = (p.Encounter!["terrain"] as JsonArray ?? []).Select(CardPhrases.Str).Select(w => StoryWays.Terrains.FirstOrDefault(t => t.Word == w).Words ?? w).ToList();
                var when = CardPhrases.Str(p.Encounter["when"]);
                var condition = when switch { "night" => "at night", "any" => "any time", _ => null };
                return EntranceRow(p.Index, "encounter", "met on " + (terrains.Count == 0 ? "the road" : string.Join(", ", terrains)), condition, CardPhrases.Int(p.Encounter["card"]), own, titles);
            }).ToList();
            yield return Entrance(EntranceKey(null), "On the road", "Encounter", rows);
        }
    }

    private static BoardRow EntranceRow(int index, string field, string label, string? condition, int? card, List<int> own, Func<int, string?> titles)
    {
        var target = card is int n ? new PageTarget(TargetKind.Card, Card: n) : new PageTarget(TargetKind.Missing);
        var linked = card is int c && own.Contains(c);
        return new BoardRow(index, null, field, label, condition, target, linked ? CardKey(card!.Value) : null,
            linked ? null : StoryBoard.PillOf(target, own, titles), card is null, false, false);
    }

    private static BoardBox Entrance(string key, string title, string tag, List<BoardRow> rows)
    {
        var width = StoryBoard.BoxWidth + 40;
        return new BoardBox(key, key, 0, BoardKind.Entrance, tag, title, null, null, rows, 0, 0, width, StoryBoard.HeightOf(width, null, null, rows), false);
    }
}
