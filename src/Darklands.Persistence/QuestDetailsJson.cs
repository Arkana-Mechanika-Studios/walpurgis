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
/// as its number is another in a game with other mods.
/// </summary>
/// <remarks>
/// New code (no original). A quest without details has none of these keys. The destination is an object so that another kind of
/// destination can have a key of its own; a kind this program does not know is read as none.
/// </remarks>
internal static class QuestDetailsJson
{
    /// <summary>Writes the details into the quest's object.</summary>
    public static void Write(JsonObject quest, ModQuestDetails details, GameState state)
    {
        quest["from"] = NewPlaceSaves.PlaceToJson(state, details.From);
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
            case ModQuestTarget.Square square:
                quest["destination"] = new JsonObject { ["square"] = new JsonArray(square.Column, square.Row) };
                break;
        }
        if (details.Reward is { } reward)
        {
            quest["reward"] = new JsonObject { ["florins"] = reward.Florins, ["reputation"] = reward.Reputation };
            quest["paid"] = details.Paid;
        }
    }

    /// <summary>
    /// Reads the details of a saved quest, or null when it has none (a quest without details, or one saved before there were any: its
    /// words stay neutral, nothing is drawn now). A part that cannot be read is left out.
    /// </summary>
    public static ModQuestDetails? Read(JsonObject quest, GameState state)
    {
        if (Number(quest["from"]) is null && quest["from"]?.GetValueKind() != JsonValueKind.String)
        {
            return null;
        }
        var details = new ModQuestDetails
        {
            From = NewPlaceSaves.PlaceFromJson(state, quest["from"]) ?? -1,
            OnRoad = quest["onRoad"]?.GetValueKind() == JsonValueKind.True,
            Paid = quest["paid"]?.GetValueKind() == JsonValueKind.True,
        };
        if (quest["giver"] is JsonObject giver && giver["list"]?.GetValueKind() == JsonValueKind.String && giver["names"] is JsonArray names
            && names.Select(Number).ToList() is var read && read.All(n => n is >= 0))
        {
            details.Giver = new ModQuestGiver((string)giver["list"]!, [.. read.Select(n => n!.Value)]);
        }
        if (quest["destination"] is JsonObject destination)
        {
            if (NewPlaceSaves.PlaceFromJson(state, destination["place"]) is { } place)
            {
                details.Destination = new ModQuestTarget.Place(place);
            }
            else if (destination["square"] is JsonArray { Count: 2 } square && Number(square[0]) is >= 0 and var column && Number(square[1]) is >= 0 and var row)
            {
                details.Destination = new ModQuestTarget.Square(column, row);
            }
        }
        if (quest["reward"] is JsonObject reward)
        {
            details.Reward = new ModQuestReward(Math.Clamp(Number(reward["florins"]) ?? 0, 0, 1000), Math.Clamp(Number(reward["reputation"]) ?? 0, 0, 99));
        }
        return details;
    }

    private static int? Number(JsonNode? node) => node?.GetValueKind() == JsonValueKind.Number
        && int.TryParse(node.ToJsonString(), NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var number) ? number : null;
}
