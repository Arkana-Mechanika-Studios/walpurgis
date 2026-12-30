using System.Text.Json.Nodes;
using Darklands.Core.World;
using Darklands.Workshop.CardEditor;

namespace Darklands.Workshop.RecordsPage;

/// <summary>
/// Where a Try starts: a town or place by its number in its land, <see cref="PlaceLand.Home"/> or a map of the mod by its code.
/// </summary>
// Not in the original: the Workshop's Try.
internal sealed record TryStart(string Land, int Place)
{
    /// <summary>A city or place of the game's own lands.</summary>
    public static TryStart AtHome(int place) => new(PlaceLand.Home, place);

    /// <summary>It is in the game's own lands.</summary>
    public bool IsHome => Land == PlaceLand.Home;
}

/// <content>Where the Trys of the mod's cards, lines, encounters, dates and quests start, in a mod with a map of its own.</content>
internal sealed partial class RecordsProject
{
    /// <summary>
    /// The start a list of places or a word of the mod's story names (<c>city:12</c>, <c>northland:isle</c>); null: no place that can be
    /// found.
    /// </summary>
    public TryStart? StartOf(string word)
    {
        if (PlaceLand.CodelessOf(word) is var (map, number))
        {
            return Maps.FirstOrDefault(m => m.Id == map)?.Spot(number)?.At is null ? null : new(map, number);
        }
        if (SpotNamed(word) is var (own, spot))
        {
            return spot.At is null ? null : new(own.Id, spot.Number);
        }
        return GroundOf(PlaceLand.Home) is { } home && NumberOf(word, home) is int place ? TryStart.AtHome(place) : null;
    }

    /// <summary>The name of a start: "Isleham (The Northland)", "Ulm".</summary>
    public string StartWords(TryStart start) =>
        start.IsHome ? RecordsTry.CityName(Game, start.Place)
        : Maps.FirstOrDefault(m => m.Id == start.Land) is { } map ? $"{map.Spot(start.Place)?.Name ?? "a place"} ({map.Name})" : start.Land;

    /// <summary>
    /// Where the Try of a line, an encounter or a date with the condition <paramref name="condition"/> starts, so that it shows: the place it
    /// asks for, else <paramref name="chosen"/> when it counts in that land, else in the first land it counts in.
    /// </summary>
    /// <param name="condition">The entry's condition, or null.</param>
    /// <param name="chosen">Where the modder wants the Trys to start.</param>
    /// <param name="city">The city taken at home when <paramref name="chosen"/> is on a map and the entry counts at home only.</param>
    /// <param name="menu">The menu the line is on: the nearest place that has it; null: none is needed.</param>
    public TryStart StartFor(JsonNode? condition, TryStart chosen, int city, MenuPlace? menu = null)
    {
        if (CardPhrases.PlaceAsked(condition) is int atHome)
        {
            return TryStart.AtHome(atHome);
        }
        if (CardPhrases.OwnPlaceAsked(condition) is { } word && SpotNamed(word) is not null && StartOf(word) is { } there)
        {
            return there;
        }
        // (none: the condition says it in a way of its own, and the modder's choice is as good as any)
        var lands = MapIds.Count == 0 ? [] : StoryWays.LandsOf(condition, Lands()).Lands;
        var start = lands.Count == 0 || lands.Contains(chosen.Land) ? chosen
            : lands.Contains(PlaceLand.Home) ? TryStart.AtHome(city) : FirstTown(lands[0]) ?? chosen;
        return menu is null ? start : start with { Place = MenuPlaces.WhereToTry(menu, start.Place, start.IsHome ? Game.World : MapWorld(start.Land) ?? Game.World) };
    }

    /// <summary>
    /// Where the Try of a card met on the road starts, by the conditions of its encounters: at a place one of them asks for, else as
    /// <paramref name="chosen"/> when one counts in that land, else where the first counts.
    /// </summary>
    public TryStart StartForOne(IReadOnlyList<JsonNode?> conditions, TryStart chosen, int city)
    {
        var starts = conditions.Select(c => (Condition: c, Start: StartFor(c, chosen, city))).ToList();
        return starts.Where(s => CardPhrases.PlaceAsked(s.Condition) is not null || CardPhrases.OwnPlaceAsked(s.Condition) is not null && s.Start != chosen)
            .Concat(starts.Where(s => s.Start == chosen)).Concat(starts).Select(s => s.Start).FirstOrDefault() ?? chosen;
    }

    /// <summary>Where the Try of the event on a date named <paramref name="id"/> starts (<see cref="StartFor"/>).</summary>
    public TryStart StartForEvent(string id, TryStart chosen, int city) => StartFor(ConditionOfEvent(id), chosen, city);

    /// <summary>The condition of the event on a date named <paramref name="id"/>, or null.</summary>
    public JsonNode? ConditionOfEvent(string id) => StoryWays.AllEvents(_story).Select(e => e.Event).FirstOrDefault(e => CardPhrases.Str(e["id"]) == id)?["if"];

    /// <summary>The condition of a line on one of the game's menus as mod.json has it, or null.</summary>
    public JsonNode? ConditionOfLine(Simulation.Mods.AttachmentEntry line) => (_story["attachments"] as JsonArray ?? []).OfType<JsonObject>()
        .FirstOrDefault(a => CardPhrases.Int(a["card"]) == line.Card && CardPhrases.Str(a["at"]) == line.At.Name
            && CardPhrases.Str(a["text"]) == Core.GameTextCodec.Decode(line.Text))?["if"];

    // the town of a map the Trys start in while none is chosen: the first its file has
    private TryStart? FirstTown(string land) =>
        Maps.FirstOrDefault(m => m.Id == land)?.Spots.FirstOrDefault(s => s.IsTown && s.At is not null) is { } town ? new(land, town.Number) : null;
}
