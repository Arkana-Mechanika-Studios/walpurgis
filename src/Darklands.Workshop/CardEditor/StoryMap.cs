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

    /// <summary>The key of the box of the spots on the travel map.</summary>
    public const string SpotsKey = "in:map";

    /// <summary>The key of the box of the cards that start by themselves on a date.</summary>
    public const string DatesKey = "in:date";

    /// <summary>The key of the box of the cards seen on arriving at a city that is in a state of the mod.</summary>
    public const string StatesKey = "in:state";

    /// <summary>The key of the box of the mod's new places that open a card of the mod.</summary>
    public const string PlacesKey = "in:places";

    /// <summary>The key of the box of the cards seen on coming to places of the mod's maps.</summary>
    public const string ArrivalsKey = "in:arrivals";

    /// <summary>The words a card box says of its kind: a new card, or the card of the game it replaces.</summary>
    public static string KindWords(ModCard card) => card.Overrides ? "Replaces" : "New card";

    /// <summary>The story map of <paramref name="cards"/>.</summary>
    /// <param name="cards">The mod's cards.</param>
    /// <param name="story">The mod's story parts: its menu lines and encounters (<see cref="StoryWays"/>).</param>
    /// <param name="titles">What the Workshop calls each of the mod's cards (its title, else its first words).</param>
    /// <param name="placed">Where the modder put boxes (the layout kept under <see cref="LayoutCard"/>), by key.</param>
    /// <param name="arrival">Where a card is reached from, for its "back" pills, or null.</param>
    /// <param name="picture">The card's small picture, or null when it has none the editor can draw.</param>
    /// <param name="spots">A spot of the travel map (an entry of "mapEvents") in words, by the city nearest to it.</param>
    /// <param name="dates">An event on a date (an entry of "events") in words, the quest and the saint by their names.</param>
    /// <param name="places">A place of a map by its word (<c>northland:isle</c>) in words.</param>
    /// <param name="lands">The map of the mod a spot is on, by its code and name; null: it is in the game's lands, or where a quest
    /// leads.</param>
    public static StoryBoardLayout Of(IReadOnlyList<ModCard> cards, JsonObject story, Func<int, string?> titles,
        IReadOnlyDictionary<string, (double X, double Y)>? placed = null, Func<ModCard, Arrival?>? arrival = null, Func<ModCard, object?>? picture = null,
        Func<JsonObject, string>? spots = null, Func<JsonObject, string>? dates = null, Func<string, string?>? places = null,
        Func<JsonObject, (string Id, string Name)?>? lands = null)
    {
        var own = cards.Select(c => c.Number).ToList();
        var drafts = new List<BoardBox>();
        var index = 1;
        foreach (var entrance in Entrances(story, own, titles, spots, dates, places, lands))
        {
            drafts.Add(entrance with { Page = index++ });
        }
        foreach (var card in cards)
        {
            drafts.Add(CardBox(card, index++, own, titles, arrival?.Invoke(card), picture?.Invoke(card), LaterRows(card, story, own, titles)));
        }
        return StoryBoard.Arrange(drafts, placed, "");
    }

    // ---- a card as a box ----

    // a row for each card this one asks for with a "later", the time with a clock's sign: its arrow is a way through time, not a page's
    private static List<BoardRow> LaterRows(ModCard card, JsonObject story, List<int> own, Func<int, string?> titles) =>
        [.. EventWords.Asked([card]).Select(a =>
        {
            var starts = StoryWays.AllEvents(story).Where(e => CardPhrases.Str(e.Event["id"]) == a.Id).Select(e => CardPhrases.Int(e.Event["card"])).FirstOrDefault();
            return EntranceRow(a.Page.Index, "later", $"◷ {a.In} later", null, starts, own, titles) with { Option = a.Option };
        })];

    private static BoardBox CardBox(ModCard card, int page, List<int> own, Func<int, string?> titles, Arrival? arrival, object? picture, List<BoardRow> later)
    {
        var kind = card.Overrides ? BoardKind.Replaces : BoardKind.NewCard;
        var rows = new List<BoardRow>();
        // one row for each place the card leads to out of itself (its pages are said in the row: "from “shrine”")
        var exits = card.Pages.SelectMany(p => p.AllExits.Select(e => (Page: p, Exit: e)))
            .Where(x => x.Exit.Target.Kind is TargetKind.Card or TargetKind.OtherModsCard or TargetKind.Previous or TargetKind.Original or TargetKind.Arrival)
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
        rows.AddRange(later);
        var question = $"{Count(card.Pages.Count, "page")}, {(ways == 0 ? "no way out to another card" : Count(ways, "way") + " out to other cards")}";
        var width = StoryBoard.BoxWidth;
        var height = StoryBoard.HeightOf(width, null, question, rows) + OpenRoom + (picture is null ? 0 : PictureRoom);
        return new BoardBox(CardKey(card.Number), card.Number.ToString(CultureInfo.InvariantCulture), page, kind, KindWords(card),
            $"{card.Number.ToString(CultureInfo.InvariantCulture)}  {title}", null, question, rows, 0, 0, width, height, false, picture);
    }

    private static string Count(int n, string word) => $"{n.ToString(CultureInfo.InvariantCulture)} {word}{(n == 1 ? "" : "s")}";

    // ---- the ways in as boxes ----

    // a box for each place of the game's menus that has a line of the mod, one for the road if any encounter starts a card, and one for the spots on the map
    private static IEnumerable<BoardBox> Entrances(JsonObject story, List<int> own, Func<int, string?> titles, Func<JsonObject, string>? spotWords, Func<JsonObject, string>? dateWords,
        Func<string, string?>? placeWords, Func<JsonObject, (string Id, string Name)?>? landOf)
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
        // the mod's new places that open one of its cards
        var places = (story["places"] as JsonObject ?? []).Select((p, i) => (Index: i, Place: p.Value as JsonObject)).Where(p => p.Place?["card"] is not null).ToList();
        if (places.Count > 0)
        {
            var rows = places.Select(p => EntranceRow(p.Index, "place", CardPhrases.Str(p.Place!["name"]) ?? "a new place", p.Place["if"] is null ? null : "with the story", CardPhrases.Int(p.Place["card"]), own, titles)).ToList();
            yield return Entrance(PlacesKey, "Arriving at a new place", "Travel map", rows);
        }
        var spots = (story["mapEvents"] as JsonArray ?? []).Select((e, i) => (Index: i, Spot: e as JsonObject)).Where(p => p.Spot is not null).ToList();
        foreach (var ofLand in spots.GroupBy(p => landOf?.Invoke(p.Spot!)))
        {
            var rows = ofLand.Select(p => EntranceRow(p.Index, "mapEvent", spotWords?.Invoke(p.Spot!) ?? "a spot on the map", CardPhrases.Str(p.Spot!["when"]) switch { "night" => "at night", "day" => "by day", _ => null },
                CardPhrases.Int(p.Spot["card"]), own, titles)).ToList();
            yield return ofLand.Key is var (id, name) ? Entrance($"{SpotsKey}:{id}", $"At spots in {name}", "Maps of this mod", rows)
                : Entrance(SpotsKey, "At spots on the map", "Travel map", rows);
        }
        var arrivals = (story["arrivals"] as JsonArray ?? []).Select((e, i) => (Index: i, Arrival: e as JsonObject)).Where(p => p.Arrival is not null).ToList();
        if (arrivals.Count > 0)
        {
            var rows = arrivals.Select(p =>
            {
                var at = CardPhrases.Str(p.Arrival!["at"]) ?? "";
                return EntranceRow(p.Index, "arrival", "coming to " + (placeWords?.Invoke(at) ?? at), p.Arrival["if"] is null ? null : "with a condition",
                    CardPhrases.Int(p.Arrival["card"]), own, titles);
            }).ToList();
            yield return Entrance(ArrivalsKey, "On coming to a place", "Maps of this mod", rows);
        }
        // the cards a date or a quest brings; one a card asks for has its arrow from that card
        var dates = StoryWays.AllEvents(story).Where(e => StoryWays.EventKind(e.Event) != "asked").ToList();
        if (dates.Count > 0)
        {
            var rows = dates.Select(e => EntranceRow(e.Index, "event", dateWords?.Invoke(e.Event) ?? EventWords.When(e.Event), null, CardPhrases.Int(e.Event["card"]), own, titles)).ToList();
            yield return Entrance(DatesKey, "On a date", "By itself", rows);
        }
        // the cards seen on arriving at a city in a state
        var states = StoryWays.CityStates(story).Select((s, i) => (Index: i, s.Title, Card: CardPhrases.Int(StoryWays.CityState(story, s.Id)?["arrival"]))).Where(s => s.Card is not null).ToList();
        if (states.Count > 0)
        {
            yield return Entrance(StatesKey, "Arriving at a city", "City states", [.. states.Select(s => EntranceRow(s.Index, "cityState", $"“{s.Title}”", null, s.Card, own, titles))]);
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
        // (a spot's words are long: "Open country, about 3 days north-east of Isleham")
        var width = Math.Clamp(rows.Max(r => r.Label.Length + (r.Condition?.Length ?? -2) + 2) * 6.6 + 40, StoryBoard.BoxWidth + 40, StoryBoard.BoxWidth + 180);
        return new BoardBox(key, key, 0, BoardKind.Entrance, tag, title, null, null, rows, 0, 0, width, StoryBoard.HeightOf(width, null, null, rows), false);
    }
}
