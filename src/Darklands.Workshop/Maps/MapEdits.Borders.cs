using System.Text.Json.Nodes;
using Darklands.Content.Maps;

namespace Darklands.Workshop.Maps;

/// <content>The edits of a map's borders with other lands (<see cref="OwnBorder"/>), each in the file of the map that has them.</content>
// Not in the original: the Workshop's page of maps.
internal static partial class MapEdits
{
    /// <summary>
    /// A new border from a square of the map to a square of another land, last in the list. <paramref name="from"/>: one that the other map's
    /// file had, whose mark and cards it takes over.
    /// </summary>
    public static MapEdit PutBorder(OwnMap map, (int Column, int Row) at, string beyond, (int Column, int Row) there, string beyondName, OwnBorder? from = null)
    {
        if ((map.Json?[OwnBorder.List] as JsonArray)?.Count >= ModMapReader.MostBorders)
        {
            return MapEdit.No($"A map has at most {N(ModMapReader.MostBorders)} borders.");
        }
        var json = new JsonObject { ["at"] = new JsonArray(at.Column, at.Row), ["to"] = OwnBorder.To(beyond, there) };
        if (from is not null)
        {
            Put(json, "mark", from.Json["mark"]);
            Put(json, "card", from.Json[from.CardWord]);
            Put(json, "cardBack", from.Json[from.OtherCardWord]);
        }
        return new MapEdit(map.Draft.WithWorld(WorldText.Add(map.Draft.World!, OwnBorder.List, json)), null, $"Put down a border with {beyondName}",
            $"The party can cross to {beyondName} here, and back.");
    }

    /// <summary>
    /// A border changed; <paramref name="border"/> is what the page knew of it, perhaps before the words typed last were kept. The change is
    /// made in what stands there now; when another border stands there, since the file was read again or a step was undone, nothing is done.
    /// </summary>
    public static MapEdit Border(OwnMap map, OwnBorder border, Action<JsonObject> change, string label, string said = "")
    {
        if (InFile(map, border) is not { } now)
        {
            return Gone;
        }
        var json = (JsonObject)now.DeepClone();
        change(json);
        return JsonNode.DeepEquals(json, now) ? new MapEdit(map.Draft, null, "")
            : new MapEdit(map.Draft.WithWorld(WorldText.Set(map.Draft.World!, OwnBorder.List, border.Index, json)), null, label, said);
    }

    /// <summary>A border taken out, on both its sides.</summary>
    public static MapEdit TakeOutBorder(OwnMap map, OwnBorder border, string beyondName)
    {
        if (InFile(map, border) is null)
        {
            return Gone;
        }
        var (world, comment) = WorldText.Remove(map.Draft.World!, OwnBorder.List, border.Index);
        var label = $"Took out the border with {beyondName}";
        return new MapEdit(map.Draft.WithWorld(world), null, label, label + "." + (comment ? " The comment above it went with it." : ""));
    }

    /// <summary>One word of the card at a border set, or taken out (null); a card of which nothing is left goes too.</summary>
    public static void PutCard(JsonObject border, string card, string word, JsonNode? value)
    {
        var json = (border[card] as JsonObject)?.DeepClone() as JsonObject ?? [];
        Put(json, word, value);
        Put(border, card, json.Count > 0 ? json : null);
    }

    /// <summary>
    /// The object of a border as the map's file has it now, or null: another one stands in its place, or none. Its two squares say which it
    /// is.
    /// </summary>
    public static JsonObject? InFile(OwnMap map, OwnBorder border) =>
        (map.Json?[OwnBorder.List] as JsonArray)?.ElementAtOrDefault(border.Index) is JsonObject now && JsonNode.DeepEquals(now["at"], border.Json["at"])
            && JsonNode.DeepEquals(now["to"], border.Json["to"]) ? now : null;

    private static MapEdit Gone => MapEdit.No("This border is no longer where it was in the map's file. Look at the map again, and make the change once more.");
}
