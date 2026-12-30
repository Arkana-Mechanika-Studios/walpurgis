using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Darklands.Workshop.Text;

namespace Darklands.Workshop.CardEditor;

/// <summary>
/// Where the card editor draws each box of a card's graph once the modder has moved it (CARDS-3, the user's choice of 2026-12-19):
/// kept in an editor-only file beside mod.json, <see cref="FileName"/>, that the game never reads and Pack leaves out of the mod's
/// package (it only places boxes on the modder's screen). A box is named by its key in the graph (<c>page:shrine</c>,
/// <c>exit:card:12</c>); a box never moved is laid out by the editor as before.
/// </summary>
/// <remarks>
/// <code>
/// { "about": "…", "cards": { "367": { "page:start": [ 40, 20 ], "page:prayer": [ 260, 150 ] } }, "used": { "events": [ "card366" ] } }
/// </code>
/// <c>used</c>: the ids of parts taken out of the mod, which nothing new gets (<see cref="UsedIds"/>).
/// The layout is held as a JSON object that is never changed once held: a move makes a new one, so the mod's undo history keeps
/// the old (a move is a step of Ctrl+Z, like any edit), and Save writes it when it changed.
/// </remarks>
// Not in the original: the Workshop's card editor.
internal static class EditorLayout
{
    /// <summary>The file's name in the mod's folder.</summary>
    public const string FileName = "workshop-layout.json";

    /// <summary>
    /// The files the Workshop itself writes into a mod's folder, that the game does not read: the Check does not name them as unknown
    /// and Pack leaves them out (the box positions only matter on the modder's own screen; another modder who opens the mod gets the
    /// editor's own layout, which is the choice of 2026-12-19).
    /// </summary>
    public static readonly IReadOnlyList<string> OwnFiles = [FileName];

    /// <summary>What the file says of itself, for a modder who opens it.</summary>
    public const string About = "The Walpurgis Workshop's own file: where its card editor draws the boxes of each card's pages, "
        + "and the ids of parts taken out of the mod, which a saved game may still remember and nothing new gets. "
        + "The game never reads it, and Pack to share leaves it out of the mod's package.";

    /// <summary>The layout in <paramref name="folder"/> (empty when there is none, or it cannot be read: the editor lays the cards out itself).</summary>
    public static JsonObject Read(string folder)
    {
        var path = Path.Combine(folder, FileName);
        try
        {
            return File.Exists(path) ? Of(File.ReadAllText(path)) ?? [] : [];
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return [];
        }
    }

    /// <summary>The layout of the file's text, or null: it is none.</summary>
    public static JsonObject? Of(string text)
    {
        try
        {
            var layout = KeptJson.Parse(text) as JsonObject;
            // (a word written twice between the same braces is only found when it is looked at)
            _ = layout?.DeepClone().ToJsonString();
            return layout;
        }
        catch (Exception e) when (e is JsonException or ArgumentException)
        {
            return null;
        }
    }

    /// <summary>
    /// Writes the layout, and the ids given up, beside mod.json; with no box moved and none given up it writes nothing new (a file already
    /// there is emptied). Returns its text, or null: there is none.
    /// </summary>
    public static string? Write(string folder, JsonObject layout, UsedIds used)
    {
        var path = Path.Combine(folder, FileName);
        var moved = layout["cards"] is JsonObject cards && cards.Count > 0;
        var given = used.ToJson();
        if (!moved && given is null && !File.Exists(path))
        {
            return null;
        }
        // (what a later Workshop keeps in it stays)
        var file = new JsonObject { ["about"] = About, ["cards"] = (layout["cards"] as JsonObject)?.DeepClone() ?? new JsonObject() };
        if (given is not null)
        {
            file["used"] = given;
        }
        foreach (var (key, value) in layout.Where(p => p.Key != "used" && !file.ContainsKey(p.Key)))
        {
            file[key] = value?.DeepClone();
        }
        var text = file.ToJsonString(new JsonSerializerOptions { WriteIndented = true }) + "\n";
        File.WriteAllText(path, text, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
        return text;
    }

    /// <summary>The boxes of card <paramref name="card"/> the modder has placed, by their key.</summary>
    public static IReadOnlyDictionary<string, (double X, double Y)> Positions(JsonObject layout, int card)
    {
        var placed = new Dictionary<string, (double, double)>(StringComparer.Ordinal);
        if (layout["cards"]?[Key(card)] is JsonObject boxes)
        {
            foreach (var (key, value) in boxes)
            {
                if (value is JsonArray { Count: 2 } at && at[0] is JsonValue x && x.TryGetValue<double>(out var left) && at[1] is JsonValue y && y.TryGetValue<double>(out var top))
                {
                    placed[key] = (Math.Max(0, left), Math.Max(0, top));
                }
            }
        }
        return placed;
    }

    /// <summary>A new layout with box <paramref name="box"/> of card <paramref name="card"/> at (<paramref name="x"/>, <paramref name="y"/>).</summary>
    public static JsonObject Moved(JsonObject layout, int card, string box, double x, double y)
    {
        var copy = (JsonObject)layout.DeepClone();
        if (copy["cards"] is not JsonObject cards)
        {
            cards = [];
            copy["cards"] = cards;
        }
        if (cards[Key(card)] is not JsonObject boxes)
        {
            boxes = [];
            cards[Key(card)] = boxes;
        }
        boxes[box] = new JsonArray(Math.Round(Math.Max(0, x)), Math.Round(Math.Max(0, y)));
        return copy;
    }

    /// <summary>A new layout where box <paramref name="from"/> of card <paramref name="card"/> is called <paramref name="to"/> (a page renamed), or the same when it was never placed.</summary>
    public static JsonObject Renamed(JsonObject layout, int card, string from, string to)
    {
        if (layout["cards"]?[Key(card)] is not JsonObject boxes || boxes[from] is not { } at)
        {
            return layout;
        }
        var copy = (JsonObject)layout.DeepClone();
        var moved = (JsonObject)copy["cards"]![Key(card)]!;
        moved.Remove(from);
        moved[to] = at.DeepClone();
        return copy;
    }

    /// <summary>A new layout without the boxes of card <paramref name="card"/> (laid out by the editor again), or the same when none was placed.</summary>
    public static JsonObject Cleared(JsonObject layout, int card)
    {
        if (layout["cards"] is not JsonObject cards || !cards.ContainsKey(Key(card)))
        {
            return layout;
        }
        var copy = (JsonObject)layout.DeepClone();
        ((JsonObject)copy["cards"]!).Remove(Key(card));
        return copy;
    }

    private static string Key(int card) => card.ToString(CultureInfo.InvariantCulture);
}
