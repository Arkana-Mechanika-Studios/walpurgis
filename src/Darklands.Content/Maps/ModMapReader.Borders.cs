using System.Text.Json;
using Darklands.Core.World;

namespace Darklands.Content.Maps;

/// <content>Reads the borders with other lands (<c>borders</c>, docs/MODS.md "Borders between the lands").</content>
public sealed partial class ModMapReader
{
    private static readonly string[] BorderKeys = ["at", "to", "mark", "card", "cardBack"];
    private static readonly string[] BorderToKeys = ["world", "square"];
    private static readonly string[] BorderCardKeys = ["text", "cross", "stay", "picture", "lightText"];

    /// <summary>
    /// The list <c>borders</c>: <c>{ "at": [40, 31], "to": [152, 410] }</c>, or <c>"to": { "world": "southland", "square": [3, 9] }</c>.
    /// Whether the other land is there is asked once the mod's maps are all read; whether the party can walk to the squares, with the
    /// finished maps.
    /// </summary>
    private List<ModMapBorder> ReadBorders(JsonElement root, string modId, string id, MapTerrain? terrain)
    {
        var borders = new List<ModMapBorder>();
        if (!root.TryGetProperty("borders", out _))
        {
            return borders;
        }
        var all = List(root, "borders");
        if (all.Count > MostBorders)
        {
            _found.Problem($"a map has at most {MostBorders} borders; this one has {all.Count}");
            return borders;
        }
        for (var i = 0; i < all.Count; i++)
        {
            if (ReadBorder(all[i], $"border {i + 1}", modId, id, terrain) is { } border)
            {
                borders.Add(border);
            }
        }
        return borders;
    }

    private ModMapBorder? ReadBorder(JsonElement e, string where, string modId, string id, MapTerrain? terrain)
    {
        if (!IsObject(e, where))
        {
            return null;
        }
        WarnOfUnknown(e, BorderKeys, where);
        if (!e.TryGetProperty("at", out var here) || SquareOf(here) is not var (x, y))
        {
            _found.Problem($"{where}: \"at\" must be the square of this map it is on, as [column, row]");
            return null;
        }
        if (terrain is not null && !terrain.Has(x, y))
        {
            _found.Problem($"{where}: the square [{x}, {y}] is off the map, which has {terrain.Columns} by {terrain.Rows} squares, counted from 0");
            return null;
        }
        if (!e.TryGetProperty("to", out var to) || ReadOtherSide(to, where, modId) is not var (land, toX, toY))
        {
            _found.Problem($"{where}: \"to\" must be a square of the game's own lands, as [column, row], or of another map, "
                + "as { \"world\": \"southland\", \"square\": [column, row] }", square: (x, y));
            return null;
        }
        if (land == $"{modId}:{id}")
        {
            _found.Problem($"{where}: it leads to this same map; a border is between two lands", square: (x, y));
            return null;
        }
        var (marked, mark) = ReadMark(e, where, (x, y));
        return new ModMapBorder(x, y, land, toX, toY)
        {
            HasMark = marked, Mark = mark, Card = ReadBorderCard(e, "card", where, (x, y)), CardBack = ReadBorderCard(e, "cardBack", where, (x, y)),
        };
    }

    // the other side: a bare square is one of the game's own lands, as in a map event's "at"
    private (string? Land, int X, int Y)? ReadOtherSide(JsonElement to, string where, string modId)
    {
        if (SquareOf(to) is var (x, y))
        {
            return (null, x, y);
        }
        if (to.ValueKind != JsonValueKind.Object || !to.TryGetProperty("square", out var square) || SquareOf(square) is not var (column, row)
            || !to.TryGetProperty("world", out var world) || world.ValueKind != JsonValueKind.String || world.GetString() is not { Length: > 0 } word)
        {
            return null;
        }
        WarnOfUnknown(to, BorderToKeys, $"{where}, \"to\"");
        return (word == "home" ? null : word.Contains(':', StringComparison.Ordinal) ? word : $"{modId}:{word}", column, row);
    }

    // "mark": true, false or a picture of the mod's own; without it the squares are marked
    private (bool Marked, string? Picture) ReadMark(JsonElement e, string where, (int, int) here)
    {
        if (!e.TryGetProperty("mark", out var mark))
        {
            return (true, null);
        }
        switch (mark.ValueKind)
        {
            case JsonValueKind.True:
                return (true, null);
            case JsonValueKind.False:
                return (false, null);
            case JsonValueKind.String when mark.GetString() is { Length: > 0 } picture:
                return (true, picture);
            default:
                _found.Problem($"{where}: \"mark\" is true (the travel map shows a pennant there), a picture of the mod's own for it "
                    + "(\"mod:my-mod/pictures/stone.png\"), or false", square: here);
                return (true, null);
        }
    }

    private ModMapBorderCard ReadBorderCard(JsonElement e, string key, string where, (int, int) here)
    {
        if (!e.TryGetProperty(key, out var card))
        {
            return ModMapBorderCard.Plain;
        }
        if (card.ValueKind != JsonValueKind.Object)
        {
            _found.Problem($"{where}: \"{key}\" must be an object, e.g. {{ \"text\": \"The road climbs to the pass.\" }}", square: here);
            return ModMapBorderCard.Plain;
        }
        WarnOfUnknown(card, BorderCardKeys, $"{where}, \"{key}\"");
        string? Words(string word)
        {
            if (!card.TryGetProperty(word, out var text))
            {
                return null;
            }
            if (text.ValueKind == JsonValueKind.String && !string.IsNullOrWhiteSpace(text.GetString()))
            {
                return text.GetString();
            }
            _found.Problem($"{where}, \"{key}\": \"{word}\" must be a text; leave it out for the game's own words", square: here);
            return null;
        }
        var number = card.TryGetProperty("picture", out var p) && Whole(p, out var named) ? named.ToString(System.Globalization.CultureInfo.InvariantCulture) : null;
        var light = card.TryGetProperty("lightText", out var l) && l.ValueKind == JsonValueKind.True;
        return new(Words("text"), Words("cross"), Words("stay"), number ?? Words("picture"), light);
    }

    // [column, row], within the numbers a map can have
    private static (int X, int Y)? SquareOf(JsonElement square) =>
        square.ValueKind == JsonValueKind.Array && square.GetArrayLength() == 2 && Whole(square[0], out var x) && Whole(square[1], out var y)
            && x is >= 0 and <= ClosedPlace.LargestMap && y is >= 0 and <= ClosedPlace.LargestMap ? (x, y) : null;
}
