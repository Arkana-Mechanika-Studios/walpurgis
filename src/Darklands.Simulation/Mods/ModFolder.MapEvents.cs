using System.Text.Json;
using Darklands.Cards;

namespace Darklands.Simulation.Mods;

/// <content>The reading of a mod's <c>mapEvents</c> (docs/MODS.md "Map events").</content>
public sealed partial class ModFolder
{
    /// <summary>The mod's events on the travel map, in the order written.</summary>
    public IReadOnlyList<MapEventEntry> MapEvents { get; private init; } = [];

    /// <summary>The most map events one mod may have.</summary>
    public const int MaxMapEvents = 64;

    /// <summary>
    /// The mod's <c>mapEvents</c>: a list of <c>{ "id": "hermit", "at": [152, 410], "within": 2, "card": 368, "when": "day", "chance": 100,
    /// "repeat": "once", "if": ..., "mark": true }</c>. A problem line for each one that cannot be used. Whether its square can be walked to is
    /// asked later, with the game's map (<see cref="ModMapEvents.Check"/>). A card that saves as anything but the map is a warning, as an
    /// encounter's.
    /// </summary>
    private static List<MapEventEntry> ReadMapEvents(JsonElement root, string id, string folder, IReadOnlyList<DataCardDefinition> cards,
        IReadOnlyDictionary<string, QuestDeclaration> quests, IReadOnlyList<ModPlaceEntry> places, CardReader conditions, List<string> problems, List<string> warnings)
    {
        var events = new List<MapEventEntry>();
        var none = !root.TryGetProperty("mapEvents", out var list);
        if (!none && list.ValueKind != JsonValueKind.Array)
        {
            problems.Add($"{id}: \"mapEvents\" in {ManifestName} must be a list, e.g. [{{ \"id\": \"hermit\", \"at\": [152, 410], \"card\": 366 }}]");
            return events;
        }
        var index = 0;
        foreach (var e in none ? [] : list.EnumerateArray().ToList())
        {
            var where = $"{id}: map event #{++index}";
            if (e.ValueKind != JsonValueKind.Object)
            {
                problems.Add($"{where} must be an object");
                continue;
            }
            if (Text(e, "id") is not { } name || !QuestDeclaration.IsEntryName(name))
            {
                problems.Add($"{where} needs an \"id\", the name a saved game remembers it by: a letter, then letters, digits, - and _, at most {QuestDeclaration.MaxNameLength}");
                continue;
            }
            where = $"{id}: map event \"{name}\"";
            if (e.EnumerateObject().Select(p => p.Name).FirstOrDefault(n => n is not ("id" or "at" or "within" or "card" or "when" or "chance" or "repeat" or "if" or "mark" or "//"))
                is { } unknown)
            {
                problems.Add($"{where} knows id, at, within, card, when, chance, repeat, if and mark, not \"{unknown}\"");
                continue;
            }
            if (events.Any(other => other.Id == name))
            {
                problems.Add($"{where} is written twice; every map event of a mod needs its own id");
                continue;
            }
            if (ReadSpot(e, where, id, quests, places, conditions.Shared.Lands ?? LandWords.None(id), problems) is not { } spot)
            {
                continue;
            }
            if (!e.TryGetProperty("card", out var c) || OwnCard(c, cards) is not { } card)
            {
                problems.Add($"{where} needs a \"card\": the number or the name of one of the mod's own cards");
                continue;
            }
            if (card.Number <= CardRegistry.LastOriginalCard)
            {
                problems.Add($"{where}: card {card.Number} is a game card; a map event starts one of the mod's new cards ({CardRegistry.LastOriginalCard + 1} and up)");
                continue;
            }
            var within = 1;
            if (e.TryGetProperty("within", out var w) && (!WholeNumber(w, out within) || within is < 0 or > MapEventEntry.MaxWithin))
            {
                problems.Add($"{where}: \"within\" is a whole number of squares from 0 (on the very square) to {MapEventEntry.MaxWithin}");
                continue;
            }
            EncounterTime? when = !e.TryGetProperty("when", out _) ? EncounterTime.Any : Text(e, "when") switch
            {
                "day" => EncounterTime.Day,
                "night" => EncounterTime.Night,
                "any" => EncounterTime.Any,
                _ => null,
            };
            if (when is null)
            {
                problems.Add($"{where}: \"when\" is \"day\", \"night\" or \"any\"");
                continue;
            }
            var chance = 100;
            if (e.TryGetProperty("chance", out var ch) && (!WholeNumber(ch, out chance) || chance is < 1 or > 100))
            {
                problems.Add($"{where}: \"chance\" is a whole number from 1 to 100 (certain)");
                continue;
            }
            if (!ReadRepeat(e, out var againDays))
            {
                problems.Add($"{where}: \"repeat\" is \"once\" or {{ \"days\": N }}, 1 to {MapEventEntry.MaxAgainDays} days before it may come up again");
                continue;
            }
            var mark = false;
            ModPicture? markPicture = null;
            if (e.TryGetProperty("mark", out var m))
            {
                if (m.ValueKind == JsonValueKind.String)
                {
                    markPicture = MapPictureOf(folder, id, m.GetString()!, out var wrong);
                    if (markPicture is null)
                    {
                        problems.Add($"{where}: \"mark\": {wrong}");
                        continue;
                    }
                }
                else if (m.ValueKind is not (JsonValueKind.True or JsonValueKind.False))
                {
                    problems.Add($"{where}: \"mark\" is true (the travel map shows a mark there), a picture of the mod's own for it (\"mod:{id}/pictures/flag.png\"), or false");
                    continue;
                }
                mark = m.ValueKind != JsonValueKind.False;
            }
            CardCondition? condition = null;
            if (e.TryGetProperty("if", out var asked))
            {
                var before = conditions.Problems.Count;
                condition = conditions.Condition(asked, $"{where}, \"if\"");
                problems.AddRange(conditions.Problems.Skip(before));
                if (condition is null)
                {
                    continue;
                }
            }
            if (events.Count == MaxMapEvents)
            {
                problems.Add($"{id}: a mod has at most {MaxMapEvents} map events");
                break;
            }
            if (card.SavedCard is { } savedAs && savedAs != CardDispatcher.OverlandMap)
            {
                warnings.Add($"{where}: card {card.Number} saves as card {savedAs}; a game saved in it and loaded without the mod wakes there, "
                    + $"away from the road: \"savesAs\": {CardDispatcher.OverlandMap} (the map) wakes it where the party stood");
            }
            events.Add(new MapEventEntry(id, name, spot, within, card.Number, when.Value, chance, againDays, condition, mark) { MarkPicture = markPicture });
        }
        // a spot where nothing comes up: the player would arrive and see nothing
        foreach (var quest in quests.Values.Where(q => q.Destination is { IsSpot: true } to && !events.Any(e => ComesUpAt(e, q.Id, to))))
        {
            warnings.Add($"{id}: quest \"{quest.Id}\" leads to a spot on the map, and no map event is there: nothing would happen when the party arrives. "
                + $"Add one to \"mapEvents\" with \"at\": {{ \"quest\": \"{quest.Id}\" }}");
        }
        return events;
    }

    // the event is where the quest leads: placed at its destination, or by hand with the very square within its circle
    private static bool ComesUpAt(MapEventEntry e, string quest, QuestDestination to) => e.At switch
    {
        MapSpot.QuestDestination at => at.Quest == quest,
        MapSpot.Square at => at.Map == to.SquareMap && to.Square is var (column, row) && Overland.MapSquares.Within(at.Column, at.Row, column, row, e.Within),
        _ => false,
    };

    // "at": a square [column, row], or { "quest": "delivery" }: the spot where that quest of the mod leads, or { "place": "old-mill:mill" }:
    // the square of one of the mod's new places; on a map "northland:isle", a city or place there, or { "world": "northland", "square":
    // [column, row] }. The one place that reads where an event is
    private static MapSpot? ReadSpot(JsonElement e, string where, string id, IReadOnlyDictionary<string, QuestDeclaration> quests, IReadOnlyList<ModPlaceEntry> places,
        LandWords lands, List<string> problems)
    {
        var found = e.TryGetProperty("at", out var at);
        if (found && (at.ValueKind == JsonValueKind.String ? at.GetString() : at.ValueKind == JsonValueKind.Object && at.EnumerateObject().Count() == 1 ? Text(at, "place") : null)
            is { } onAMap)
        {
            if (lands.PlaceNamed(onAMap, out var wrong) is { } named)
            {
                return new MapSpot.OnAMap(named.InItsLand);
            }
            wrong ??= at.ValueKind == JsonValueKind.String ? lands.NoSuchMap(onAMap) : null;
            if (wrong is not null)
            {
                problems.Add($"{where}: \"at\": {wrong}");
                return null;
            }
        }
        if (found && at.ValueKind == JsonValueKind.Object && at.TryGetProperty("world", out _))
        {
            if (Text(at, "world") is { } word && at.EnumerateObject().Count() == 2 && at.TryGetProperty("square", out var there) && ReadSquare(there) is var (x, y))
            {
                var map = lands.MapNamed(word, out var wrong);
                if (wrong is null)
                {
                    return new MapSpot.Square(x, y) { Map = map };
                }
                problems.Add($"{where}: \"at\": {wrong}");
                return null;
            }
            problems.Add($"{where}: \"at\" on a map is {{ \"world\": \"northland\", \"square\": [column, row] }}, or a city or place there, \"northland:isle\"");
            return null;
        }
        if (found && ReadSquare(at) is var (column, row))
        {
            return new MapSpot.Square(column, row);
        }
        if (found && at.ValueKind == JsonValueKind.Object && at.EnumerateObject().Count() == 1 && Text(at, "place") is { } near)
        {
            if (places.FirstOrDefault(p => p.Id == near) is { } place)
            {
                return new MapSpot.Square(place.X, place.Y);
            }
            problems.Add($"{where}: \"at\" names the place \"{near}\", which is not in the mod's \"places\" (a map event stands at one of the mod's own, by its id \"{id}:mill\")");
            return null;
        }
        if (found && at.ValueKind == JsonValueKind.Object && at.EnumerateObject().Count() == 1 && Text(at, "quest") is { } name)
        {
            if (!quests.TryGetValue(name, out var quest))
            {
                problems.Add($"{where}: \"at\" names the quest \"{name}\", which is not in the mod's \"quests\"");
                return null;
            }
            if (quest.Destination is not { IsSpot: true })
            {
                problems.Add($"{where}: the quest \"{name}\" does not lead to a spot on the map; give it the destination {{ \"random\": \"spot\" }} or "
                    + "{ \"square\": [column, row] }. At a place, a line of its menu leads to a card (\"attach\")");
                return null;
            }
            return new MapSpot.QuestDestination(id, name);
        }
        problems.Add($"{where} needs an \"at\": the square of the travel map as [column, row], e.g. [152, 410], {{ \"quest\": \"delivery\" }}, the spot where a quest leads, "
            + $"{{ \"place\": \"{id}:mill\" }}, one of the mod's new places, or on a map \"northland:isle\" or {{ \"world\": \"northland\", \"square\": [30, 41] }}");
        return null;
    }

    // a square of the travel map as [column, row], or null
    private static (int Column, int Row)? ReadSquare(JsonElement value) =>
        value.ValueKind == JsonValueKind.Array && value.GetArrayLength() == 2 && WholeNumber(value[0], out var column) && WholeNumber(value[1], out var row)
            ? (column, row) : null;

    // "repeat": "once" (null days) or { "days": N }; false when it is neither
    private static bool ReadRepeat(JsonElement e, out int? days)
    {
        days = null;
        if (!e.TryGetProperty("repeat", out var repeat) || repeat.ValueKind == JsonValueKind.String && repeat.GetString() == "once")
        {
            return true;
        }
        if (repeat.ValueKind != JsonValueKind.Object || repeat.EnumerateObject().Count() != 1 || !repeat.TryGetProperty("days", out var d)
            || !WholeNumber(d, out var n) || n is < 1 or > MapEventEntry.MaxAgainDays)
        {
            return false;
        }
        days = n;
        return true;
    }
}
