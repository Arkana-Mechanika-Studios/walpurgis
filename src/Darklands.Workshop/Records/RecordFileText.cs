using System.Text.Json;
using System.Text.Json.Nodes;
using Darklands.Workshop.CardEditor;
using Darklands.Workshop.Text;

namespace Darklands.Workshop.RecordsPage;

/// <summary>
/// The text of a record file with a change made in the Workshop: its author's comments, the order and the way each value was written stay
/// where nothing was changed (<see cref="KeptJson"/>), as they do in mod.json.
/// </summary>
// Not in the original: the Workshop.
internal static class RecordFileText
{
    /// <summary>What was taken out of one file, so that an Undo brings it back as its author wrote it, with its comments.</summary>
    internal sealed class TakenOut
    {
        internal KeptJson.TakenOut Text { get; } = new();

        // a value as its author wrote it ("0x8"), by the way to it (the record, the field) and by what it says
        internal Dictionary<(string Way, string Says), JsonNode?> Own { get; } = [];
    }

    /// <summary>
    /// The file's <paramref name="text"/> with what was changed between <paramref name="was"/> and <paramref name="now"/>, both as the
    /// Workshop itself would write them (RecordPatchFiles.Text); or null: the text cannot be kept.
    /// </summary>
    public static string? Changed(string text, string was, string now, TakenOut taken)
    {
        try
        {
            if (KeptJson.Parse(text) is not JsonObject own || KeptJson.Parse(was) is not JsonObject before || KeptJson.Parse(now) is not JsonObject after)
            {
                return null;
            }
            return KeptJson.Write(text, Merged(own, before, after, "", taken), taken: taken.Text);
        }
        catch (Exception e) when (e is JsonException or ArgumentException or InvalidOperationException)
        {
            // (a word written twice between the same braces)
            return null;
        }
    }

    private static string Says(JsonNode? value) => value?.ToJsonString() ?? "null";

    // the author's value where its meaning did not change (0x14 may stand for 20, and a word that says only what goes without saying may be
    // there or not), else the new one, object by object. A value that says again what one said that was changed or taken out before comes
    // back as its author wrote that one
    private static JsonNode? Merged(JsonNode? own, JsonNode? before, JsonNode? after, string way, TakenOut taken)
    {
        if (JsonNode.DeepEquals(before, after))
        {
            return own?.DeepClone();
        }
        if (before is not null && own is not null)
        {
            taken.Own[(way, Says(before))] = own.DeepClone();
        }
        if (taken.Own.TryGetValue((way, Says(after)), out var asWritten))
        {
            return asWritten?.DeepClone();
        }
        if (own is not JsonObject mine || before is not JsonObject was || after is not JsonObject now)
        {
            return after?.DeepClone();
        }
        var merged = new JsonObject();
        foreach (var key in mine.Select(p => p.Key))
        {
            var (had, has) = (was.ContainsKey(key), now.ContainsKey(key));
            if (had && !has)
            {
                // a word taken out
                taken.Own[(way + "/" + key, Says(was[key]))] = mine[key]?.DeepClone();
                continue;
            }
            merged[key] = has ? Merged(mine[key], was[key], now[key], way + "/" + key, taken) : mine[key]?.DeepClone();
        }
        // (one that both leave unsaid here is left so. The others stand behind the one they follow: new things count in their order)
        foreach (var (key, value) in now.Where(p => !mine.ContainsKey(p.Key) && !(was.ContainsKey(p.Key) && JsonNode.DeepEquals(was[p.Key], p.Value))))
        {
            var place = now.Take(now.IndexOf(key)).Reverse().Select(p => merged.IndexOf(p.Key)).FirstOrDefault(i => i >= 0, -1) + 1;
            merged.Insert(place, key, taken.Own.TryGetValue((way + "/" + key, Says(value)), out var back) ? back?.DeepClone() : value?.DeepClone());
        }
        return merged;
    }
}
