using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Darklands.Content.Maps;
using Darklands.Workshop.CardEditor;
using Darklands.Workshop.Text;

namespace Darklands.Workshop.Maps;

/// <summary>
/// Changes one entry of a list of a map's world.json (<c>cities</c>, <c>places</c>, <c>crossings</c>) in the file's own text. The entry is
/// told by its place in the list, so nothing has to be guessed; all the rest of the text stays as it is. An entry's comments are its own:
/// those on the lines above it, and the one behind it on its last line.
/// </summary>
/// <remarks>
/// A <c>//</c> comment takes the rest of its line with it, so what is written behind one begins a line of its own. And every text made here
/// is read back before it is given out: its lists must hold exactly the entries they are to hold, else <see cref="NotWritten"/> is thrown and
/// the text stays as it was.
/// </remarks>
// Not in the original: the Workshop's page of maps.
internal static class WorldText
{
    /// <summary>A change could not be written into the text without harm to the rest; its message says so to the modder.</summary>
    public sealed class NotWritten(string why) : Exception(why);

    /// <summary>Where a list and its entries are in the text, counted in letters.</summary>
    /// <param name="Open">Just after its opening bracket.</param>
    /// <param name="Close">Its closing bracket.</param>
    private sealed record Entries(int Open, int Close, IReadOnlyList<(int Start, int End)> Items);

    /// <summary>Each entry of a list as it is written; empty without the list.</summary>
    public static IReadOnlyList<string> Of(string text, string list) => Find(text, list) is { } found ? [.. found.Items.Select(i => text[i.Start..i.End])] : [];

    /// <summary>
    /// The text with entry <paramref name="index"/> of a list holding <paramref name="value"/>, its unchanged parts as they were.
    /// </summary>
    public static string Set(string text, string list, int index, JsonObject value)
    {
        var (start, end) = Find(text, list)!.Items[index];
        // (with the spaces its line begins with, from which a new line inside it takes its own)
        var (indent, written) = (Indent(text, start), SetSquare(text[start..end], value));
        var changed = KeptJson.Write(indent + written, value)[indent.Length..];
        // an entry on one line does not show how the file's lines end
        return ReadBack(text, text[..start] + (written.Contains('\n', StringComparison.Ordinal) ? changed : changed.Replace("\n", NewLine(text), StringComparison.Ordinal)) + text[end..],
            list, entries => entries[index] = value.DeepClone());
    }

    // the text made, when it says what it is to say: what the one before said, with the list changed so
    private static string ReadBack(string before, string made, string list, Action<JsonArray> change)
    {
        var meant = MapDraft.ObjectOf(before)!;
        if (meant[list] is not JsonArray entries)
        {
            meant[list] = entries = [];
        }
        change(entries);
        // (read again as a text, as numbers made here and numbers read are not told apart in every case)
        return MapDraft.ObjectOf(made) is { } says && JsonNode.DeepEquals(says, MapDraft.ObjectOf(meant.ToJsonString())) ? made
            : throw new NotWritten($"The page cannot write this between what stands under \"{list}\" in {ModMapReader.FileName} without spoiling it. Make this change in a text editor.");
    }

    // a town's gate, "exit": [35, 33], with its two numbers put where the old ones stand (KeptJson would write a changed list with its own
    // spaces)
    private static string SetSquare(string entry, JsonObject value)
    {
        const string Key = "exit";
        if (value[Key] is not JsonArray { Count: 2 } square)
        {
            return entry;
        }
        var bytes = Encoding.UTF8.GetBytes(entry);
        var reader = new Utf8JsonReader(bytes, new JsonReaderOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true });
        var numbers = new List<(int Start, int End)>();
        while (reader.Read())
        {
            if (reader.TokenType != JsonTokenType.PropertyName || reader.CurrentDepth != 1)
            {
                continue;
            }
            var here = reader.ValueTextEquals(Key);
            reader.Read();
            if (!here || reader.TokenType != JsonTokenType.StartArray)
            {
                reader.Skip();
                continue;
            }
            while (reader.Read() && reader.TokenType == JsonTokenType.Number)
            {
                numbers.Add(((int)reader.TokenStartIndex, (int)reader.BytesConsumed));
            }
            break;
        }
        if (numbers is not [var column, var row])
        {
            return entry;
        }
        string Kept(int from, int to) => Encoding.UTF8.GetString(bytes, from, to - from);
        return Kept(0, column.Start) + square[0]!.ToJsonString() + Kept(column.End, row.Start) + square[1]!.ToJsonString() + Kept(row.End, bytes.Length);
    }

    /// <summary>The text with entry <paramref name="index"/> written as <paramref name="entry"/>, word for word.</summary>
    public static string Replace(string text, string list, int index, string entry)
    {
        var (start, end) = Find(text, list)!.Items[index];
        // (a comment after its last bracket would take the comma behind it along)
        var apart = EndsInLineComment(entry, 0, entry.Length) ? NewLine(text) + Indent(text, start) : "";
        return ReadBack(text, text[..start] + entry + apart + text[end..], list, entries => entries[index] = MapDraft.ObjectOf(entry));
    }

    /// <summary>The text with <paramref name="value"/> added at the end of a list, which is made when it is not there.</summary>
    public static string Add(string text, string list, JsonObject value) => ReadBack(text, Added(text, list, value), list, entries => entries.Add(value.DeepClone()));

    private static string Added(string text, string list, JsonObject value)
    {
        var newLine = NewLine(text);
        string Fresh(string indent) => KeptJson.Fresh(value, indent).Replace("\n", newLine, StringComparison.Ordinal);
        if (Find(text, list) is not { } found)
        {
            var root = (JsonObject)KeptJson.Parse(text)!;
            if (root.ContainsKey(list))
            {
                throw new NotWritten($"What stands under \"{list}\" in {ModMapReader.FileName} is no list: it must begin with [ and end with ]. Mend it in a text editor first.");
            }
            root[list] = new JsonArray();
            text = KeptJson.Write(text, root);
            found = Find(text, list)!;
        }
        if (found.Items.Count == 0)
        {
            // on a line of its own, whatever comment there was above it
            var outer = Indent(text, found.Open);
            return text[..found.Open] + text[found.Open..found.Close].TrimEnd() + newLine + outer + "  " + Fresh(outer + "  ") + newLine + outer + text[found.Close..];
        }
        var (start, end) = found.Items[^1];
        var (comma, tail) = Tail(text, end, found.Close);
        // a line for each, or all on one line, as the list has it
        var apart = Indent(text, start) is var indent && OnlySpaces(text, LineStart(text, start), start) || EndsInLineComment(text, end, tail);
        return text[..end] + (comma < 0 ? "," : "") + text[end..tail] + (apart ? newLine + indent : " ") + Fresh(indent) + (comma < 0 ? "" : ",") + text[tail..];
    }

    /// <summary>The text without entry <paramref name="index"/> of a list, and whether a comment above it went with it.</summary>
    public static (string Text, bool Comment) Remove(string text, string list, int index)
    {
        var found = Find(text, list)!;
        var (start, end) = found.Items[index];
        var (comma, tail) = Tail(text, end, found.Close);
        var before = index == 0 ? (Comma: -1, End: AfterComment(text, found.Open, start)) : Tail(text, found.Items[index - 1].End, start);
        // (the spaces at its line's end too)
        var blank = tail;
        while (text[blank] is ' ' or '\t')
        {
            blank++;
        }
        tail = text[blank] is '\r' or '\n' ? blank : tail;
        var above = text[before.End..start].Trim().Length > 0;
        var left = text[..before.End];
        if (comma < 0 && index > 0)
        {
            // it was the last and had no comma behind it: the one before it is the last now
            left = left.Remove(before.Comma, 1);
        }
        // what follows on the same line must not come behind a comment that takes the rest of the line
        var apart = text[tail] is not ('\r' or '\n') && EndsInLineComment(left, index == 0 ? found.Open : found.Items[index - 1].End, left.Length);
        var made = left + (apart ? NewLine(text) + Indent(text, start) + text[tail..].TrimStart(' ', '\t') : text[tail..]);
        return (ReadBack(text, made, list, entries => entries.RemoveAt(index)), above);
    }

    // ---- where things are ----

    private static Entries? Find(string text, string list)
    {
        var bytes = Encoding.UTF8.GetBytes(text);
        var reader = new Utf8JsonReader(bytes, new JsonReaderOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true });
        // letters and bytes are counted alike until the first letter that takes more than one; from there on the letters are counted
        var (atByte, atLetter) = (0, 0);
        int Letter(long position)
        {
            atLetter += Encoding.UTF8.GetCharCount(bytes, atByte, (int)position - atByte);
            atByte = (int)position;
            return atLetter;
        }
        while (reader.Read())
        {
            if (reader.TokenType != JsonTokenType.PropertyName || reader.CurrentDepth != 1)
            {
                continue;
            }
            var here = reader.ValueTextEquals(list);
            reader.Read();
            if (!here || reader.TokenType != JsonTokenType.StartArray)
            {
                reader.Skip();
                continue;
            }
            var open = Letter(reader.BytesConsumed);
            var items = new List<(int, int)>();
            while (reader.Read() && reader.TokenType != JsonTokenType.EndArray)
            {
                var start = Letter(reader.TokenStartIndex);
                reader.Skip();
                items.Add((start, Letter(reader.BytesConsumed)));
            }
            return new Entries(open, Letter(reader.TokenStartIndex), items);
        }
        return null;
    }

    // what follows an entry that ends at end: its comma (-1: none), and where the comment behind it on the same line ends
    private static (int Comma, int End) Tail(string text, int end, int limit)
    {
        var comma = -1;
        for (var at = end; at < limit; at = Next(text, at, limit))
        {
            if (text[at] == ',')
            {
                comma = at;
                break;
            }
        }
        return (comma, AfterComment(text, comma < 0 ? end : comma + 1, limit));
    }

    // the end of a comment that has the rest of its line for itself; where it was asked from when something else stands there too
    private static int AfterComment(string text, int from, int limit)
    {
        var last = from;
        for (var at = from; at < limit; at = Next(text, at, limit))
        {
            if (text[at] is '\r' or '\n')
            {
                return last;
            }
            if (text[at] is not (' ' or '\t'))
            {
                if (text[at] != '/')
                {
                    return from;
                }
                last = Next(text, at, limit);
                if (text[at..last].Contains('\n', StringComparison.Ordinal))
                {
                    return from;
                }
            }
        }
        return last;
    }

    // whether the last thing in a part of the text is a comment that goes on to the end of its line. (The part begins outside of one, and
    // holds no word but in comments, or is an entry, whose words are stepped over)
    private static bool EndsInLineComment(string text, int from, int to)
    {
        var last = false;
        for (var at = from; at < to; at = text[at] == '"' ? AfterWord(text, at, to) : Next(text, at, to))
        {
            last = text[at] == '/' && at + 1 < to && text[at + 1] == '/' || last && text[at] is ' ' or '\t';
        }
        return last;
    }

    // the letter after the word in quotation marks that begins here
    private static int AfterWord(string text, int at, int limit)
    {
        for (at++; at < limit && text[at] != '"'; at++)
        {
            if (text[at] == '\\')
            {
                at++;
            }
        }
        return Math.Min(at + 1, limit);
    }

    // the letter after this one, or after the comment that begins here
    private static int Next(string text, int at, int limit)
    {
        if (text[at] == '/' && at + 1 < limit)
        {
            var end = text[at + 1] == '*' ? text.IndexOf("*/", at + 2, StringComparison.Ordinal) + 2 : text.IndexOfAny(['\r', '\n'], at);
            return end < at + 2 || end > limit ? limit : end;
        }
        return at + 1;
    }

    private static string NewLine(string text) => text.Contains("\r\n", StringComparison.Ordinal) ? "\r\n" : "\n";

    private static int LineStart(string text, int at) => at == 0 ? 0 : text.LastIndexOf('\n', at - 1) + 1;

    private static string Indent(string text, int at)
    {
        var start = LineStart(text, at);
        var end = start;
        while (end < text.Length && text[end] is ' ' or '\t')
        {
            end++;
        }
        return text[start..end];
    }

    private static bool OnlySpaces(string text, int start, int end) => text.AsSpan(start, end - start).Trim(" \t").Length == 0;
}
