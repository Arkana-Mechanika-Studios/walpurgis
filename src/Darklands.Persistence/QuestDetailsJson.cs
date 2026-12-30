using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using Darklands.Core;

namespace Darklands.Persistence;

/// <summary>
/// The details of a mod's started quest in the companion file (docs/MODS.md "Quest details"), beside its status:
/// <c>"from": 3, "onRoad": false, "giver": { "list": "merchant", "names": [17, 4] }, "destination": { "place": 41 },
/// "reward": { "florins": 7, "reputation": 2 }, "paid": false</c>; a spot on the map is <c>"destination": { "square": [152, 410] }</c>.
/// Numbers only, so a game shows them in any language; a mod's new place alone is written by its id (<c>"place": "old-mill:mill"</c>),
/// as its number is another in a game with other mods. A quest given on a mod's map has <c>"map": "my-mod:northland"</c>, and is from a place
/// of that map, by its name (<c>"from": "my-mod:northland:harbour"</c>). One that leads to a map, wherever it was given, names the place so
/// too, and a square with its land: <c>"destination": { "square": [30, 41], "map": "my-mod:northland" }</c>.
/// </summary>
/// <remarks>
/// New code (no original). A quest without details has none of these keys. The destination is an object so that another kind of
/// destination can have a key of its own; a kind this program does not know is read as none.
/// </remarks>
internal static class QuestDetailsJson
{
    /// <summary>Writes the details into the quest's object.</summary>
    public static void Write(JsonObject quest, ModQuestDetails details, GameState state, MapPlaces names)
    {
        JsonNode PlaceToJson(int place) => details.Map is { } map ? names.FullToJson(map, place) : NewPlaceSaves.PlaceToJson(state, place);
        if (details.Map is not null)
        {
            quest["map"] = details.Map;
        }
        quest["from"] = PlaceToJson(details.From);
        quest["onRoad"] = details.OnRoad;
        if (details.Giver is { } giver)
        {
            quest["giver"] = new JsonObject
            {
                ["list"] = giver.List,
                ["names"] = new JsonArray([.. giver.Names.Select(n => (JsonNode)JsonValue.Create(n))]),
            };
        }
        switch (details.Destination)
        {
            case ModQuestTarget.Place place:
                quest["destination"] = new JsonObject { ["place"] = NewPlaceSaves.PlaceToJson(state, place.Index) };
                break;
            case ModQuestTarget.OnAMap at:
                quest["destination"] = new JsonObject { ["place"] = $"{at.Map}:{at.Id}" };
                break;
            case ModQuestTarget.Square square:
                var spot = new JsonObject { ["square"] = new JsonArray(square.Column, square.Row) };
                if (square.Map is not null)
                {
                    spot["map"] = square.Map;
                }
                quest["destination"] = spot;
                break;
        }
        if (details.Reward is { } reward)
        {
            quest["reward"] = new JsonObject { ["florins"] = reward.Florins, ["reputation"] = reward.Reputation };
            quest["paid"] = details.Paid;
        }
        MapPlaces.WriteKept(details, quest);
    }

    /// <summary>
    /// Reads the details of a saved quest, or null when it has none (a quest without details, or one saved before there were any: its
    /// words stay neutral, nothing is drawn now). A part that cannot be read is left out.
    /// </summary>
    public static ModQuestDetails? Read(JsonObject quest, GameState state, MapPlaces names)
    {
        if (Number(quest["from"]) is null && quest["from"]?.GetValueKind() != JsonValueKind.String)
        {
            return null;
        }
        var map = quest["map"]?.GetValueKind() == JsonValueKind.String ? (string?)quest["map"] : null;
        // what is said of a place of a map that is not there now is written again by every save
        var said = new JsonObject();
        int? PlaceFromJson(string part, JsonNode? saved)
        {
            if (map is null)
            {
                return NewPlaceSaves.PlaceFromJson(state, saved);
            }
            var place = names.FromFull(map, saved);
            if (place is null && saved?.GetValueKind() == JsonValueKind.String)
            {
                said[part] = quest[part]!.DeepClone();
            }
            return place;
        }
        var details = new ModQuestDetails
        {
            Map = map,
            From = PlaceFromJson("from", quest["from"]) ?? -1,
            OnRoad = quest["onRoad"]?.GetValueKind() == JsonValueKind.True,
            Paid = quest["paid"]?.GetValueKind() == JsonValueKind.True,
        };
        if (quest["giver"] is JsonObject giver && giver["list"]?.GetValueKind() == JsonValueKind.String && giver["names"] is JsonArray drawn
            && drawn.Select(Number).ToList() is var read && read.All(n => n is >= 0))
        {
            details.Giver = new ModQuestGiver((string)giver["list"]!, [.. read.Select(n => n!.Value)]);
        }
        if (quest["destination"] is JsonObject destination)
        {
            // "my-mod:northland:isle", a place of a map: known by its name, whether the map is there now or not
            if (destination["place"]?.GetValueKind() == JsonValueKind.String && ((string)destination["place"]!).Split(':') is [var mod, var land, var id])
            {
                if (names.HasLost($"{mod}:{land}", id))
                {
                    said["destination"] = destination.DeepClone();
                }
                else
                {
                    details.Destination = new ModQuestTarget.OnAMap($"{mod}:{land}", id);
                }
            }
            else if (NewPlaceSaves.PlaceFromJson(state, destination["place"]) is { } place)
            {
                details.Destination = new ModQuestTarget.Place(place);
            }
            else if (destination["square"] is JsonArray { Count: 2 } square && Number(square[0]) is >= 0 and var column && Number(square[1]) is >= 0 and var row)
            {
                details.Destination = new ModQuestTarget.Square(column, row) { Map = destination["map"]?.GetValueKind() == JsonValueKind.String ? (string?)destination["map"] : null };
            }
        }
        if (quest["reward"] is JsonObject reward)
        {
            details.Reward = new ModQuestReward(Math.Clamp(Number(reward["florins"]) ?? 0, 0, 1000), Math.Clamp(Number(reward["reputation"]) ?? 0, 0, 99));
        }
        if (said.Count > 0)
        {
            MapPlaces.Keep(details, said);
        }
        return details;
    }

    private static int? Number(JsonNode? node) => node?.GetValueKind() == JsonValueKind.Number
        && int.TryParse(node.ToJsonString(), NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var number) ? number : null;
}
