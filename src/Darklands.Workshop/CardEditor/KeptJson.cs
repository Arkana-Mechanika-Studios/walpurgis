using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Darklands.Workshop.CardEditor;

/// <summary>
/// Writes a changed JSON value back into the text it was read from, keeping that text wherever the value did not change: its
/// comments, its layout, the order of its keys and the way each value was written. A modder's mod.json is a file written by hand,
/// with comments that explain it (the example mods are full of them); saving one card must not rewrite the rest.
/// </summary>
/// <remarks>
/// <para>How it works: the original text is read once more with the reader that tells where every value starts and ends (its
/// "spans"). The new value is then written by walking it beside the original:</para>
/// <list type="bullet">
/// <item>a value equal to the original one is written as the original text, byte for byte;</item>
/// <item>an object keeps its text and has only its changed values replaced, its removed keys cut out (with the comments above
///   them) and its new keys added after its last one, in the object's own layout (one key a line, or all on one line);</item>
/// <item>an array is written again element by element, each element matched to the original element it came from (the same
///   value, else the same <c>"id"</c> or <c>"number"</c>, else the same place among the elements left), so an element moved or
///   edited keeps the comments above it and an untouched one its text;</item>
/// <item>a value that is new is written in the style of the example mods: on one line when it is short, else one key a line,
///   indented two spaces under its parent.</item>
/// </list>
/// <para>So a file saved with no change is the same file, byte for byte, and a file saved with a change differs only where the
/// change is.</para>
/// </remarks>
// Not in the original: the Workshop's card editor (WORKSHOP-1 step 2: save writes mod.json in its own format, untouched parts unchanged).
internal sealed class KeptJson
{
    /// <summary>How mod.json is read: comments and trailing commas allowed, as the game reads it.</summary>
    public static readonly JsonDocumentOptions Reading = new() { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true };

    /// <summary>How a new value's words are written: readable characters (accents, &lt; and &gt; as themselves); quotes still escaped.</summary>
    private static readonly JsonSerializerOptions Words = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    /// <summary>A new value is written on one line when the line stays within this many characters (indent included).</summary>
    private const int OneLineWidth = 120;

    /// <summary>The indent of one level of a new value (the example mods' two spaces).</summary>
    private const string Step = "  ";

    // the original text as UTF-8 (the reader counts bytes), the spans of its values, and the value it held
    private readonly byte[] _utf8;
    private readonly Span _root;
    private readonly JsonNode? _original;
    private readonly string _newline;

    private KeptJson(byte[] utf8, Span root, JsonNode? original, string newline)
    {
        _utf8 = utf8;
        _root = root;
        _original = original;
        _newline = newline;
    }

    /// <summary>Reads <paramref name="text"/> (a JSON document, comments allowed) as a value; throws <see cref="JsonException"/> when it is not JSON.</summary>
    public static JsonNode? Parse(string text) => JsonNode.Parse(text, documentOptions: Reading);

    /// <summary>
    /// Writes <paramref name="updated"/> as text, keeping <paramref name="original"/>'s text wherever the value is the same (see the
    /// class). Throws <see cref="JsonException"/> when the original is not JSON.
    /// </summary>
    /// <param name="original">The text.</param>
    /// <param name="updated">The value to write.</param>
    /// <param name="meant">
    /// What the original text means, when some of its words stand for another value (a card's name for its number: <see cref="CardNames"/>):
    /// the same value as the text's but for those, so that a word still meaning the value written is kept. Null: the text's own value.
    /// </param>
    public static string Write(string original, JsonNode? updated, JsonNode? meant = null)
    {
        var kept = Read(original, meant);
        if (JsonNode.DeepEquals(kept._original, updated))
        {
            return original;
        }
        // the text before the value (a comment at the top of the file) and after it stay as they are
        var value = kept.Value(kept._root, kept._original, updated);
        return kept.Text(0, kept._root.Start) + value + kept.Text(kept._root.End, kept._utf8.Length);
    }

    /// <summary>
    /// <paramref name="value"/> written as a new value would be (one line when short, else one key a line), at the indent
    /// <paramref name="indent"/>, with <c>\n</c> line ends: how the card editor shows a card's JSON.
    /// </summary>
    public static string Fresh(JsonNode? value, string indent = "") => new KeptJson([], new Span(), null, "\n").New(value, indent);

    private static KeptJson Read(string text, JsonNode? meant)
    {
        var utf8 = Encoding.UTF8.GetBytes(text);
        var reader = new Utf8JsonReader(utf8, new JsonReaderOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true });
        if (!reader.Read())
        {
            throw new JsonException("the text holds no JSON value");
        }
        var root = SpanOf(ref reader);
        return new KeptJson(utf8, root, meant ?? Parse(text), text.Contains("\r\n", StringComparison.Ordinal) ? "\r\n" : "\n");
    }

    // ---- where each value of the original text is ----

    /// <summary>Where a value is in the original text (bytes), and for an object or array where its members are.</summary>
    private sealed class Span
    {
        public int Start;
        public int End;
        public JsonValueKind Kind;

        /// <summary>An object's keys in the order written: the key's name, where its name starts, and its value.</summary>
        public readonly List<(string Name, int KeyStart, Span Value)> Properties = [];

        /// <summary>An array's elements in order.</summary>
        public readonly List<Span> Items = [];
    }

    // the span of the value the reader stands on (its first token), the reader left on its last token
    private static Span SpanOf(ref Utf8JsonReader reader)
    {
        var span = new Span { Start = (int)reader.TokenStartIndex };
        switch (reader.TokenType)
        {
            case JsonTokenType.StartObject:
                span.Kind = JsonValueKind.Object;
                while (reader.Read() && reader.TokenType != JsonTokenType.EndObject)
                {
                    var keyStart = (int)reader.TokenStartIndex;
                    var name = reader.GetString()!;
                    reader.Read();
                    span.Properties.Add((name, keyStart, SpanOf(ref reader)));
                }
                break;
            case JsonTokenType.StartArray:
                span.Kind = JsonValueKind.Array;
                while (reader.Read() && reader.TokenType != JsonTokenType.EndArray)
                {
                    span.Items.Add(SpanOf(ref reader));
                }
                break;
            default:
                span.Kind = JsonValueKind.String;
                break;
        }
        // past the token just read: the closing bracket, or the value itself
        span.End = (int)reader.BytesConsumed;
        return span;
    }

    // ---- writing ----

    // a value: the original text when it is the same, else its object or array spliced, else written new
    private string Value(Span? span, JsonNode? before, JsonNode? now)
    {
        if (span is null)
        {
            return New(now, "");
        }
        if (JsonNode.DeepEquals(before, now))
        {
            return Text(span.Start, span.End);
        }
        if (span.Kind == JsonValueKind.Object && before is JsonObject beforeObject && now is JsonObject nowObject && span.Properties.Count > 0)
        {
            return Object(span, beforeObject, nowObject);
        }
        if (span.Kind == JsonValueKind.Array && before is JsonArray beforeArray && now is JsonArray nowArray && span.Items.Count > 0)
        {
            return Array(span, beforeArray, nowArray);
        }
        return New(now, IndentOf(span.Start));
    }

    // an object: its text with the changed values replaced, the keys gone cut out, the new keys added after the last one kept
    private string Object(Span span, JsonObject before, JsonObject now)
    {
        var properties = span.Properties;
        var kept = properties.Select(p => now.ContainsKey(p.Name)).ToList();
        if (!kept.Contains(true))
        {
            // nothing of it is left: written new
            return New(now, IndentOf(span.Start));
        }
        var edits = new List<(int Start, int End, string Text)>();
        // the keys gone, a run at a time: after a key kept, from that key's value to the run's last value (the comma and the comments
        //   above the keys go with them); a run at the start, from its first key to just after the comma that follows it
        for (var i = 0; i < properties.Count; i++)
        {
            if (kept[i])
            {
                continue;
            }
            var last = i;
            while (last + 1 < properties.Count && !kept[last + 1])
            {
                last++;
            }
            edits.Add(i > 0 ? (properties[i - 1].Value.End, properties[last].Value.End, "") : LeadingRunCut(properties[0].KeyStart, properties[last].Value.End));
            i = last;
        }
        // the values changed: each written again where it stands, the same way down
        foreach (var (name, _, value) in properties.Where(p => now.ContainsKey(p.Name)))
        {
            if (!JsonNode.DeepEquals(before[name], now[name]))
            {
                edits.Add((value.Start, value.End, Value(value, before[name], now[name])));
            }
        }
        // the new keys: after the last key kept, one a line in a multi-line object (at its keys' indent), else on the same line
        var added = now.Where(p => !before.ContainsKey(p.Key)).ToList();
        if (added.Count > 0)
        {
            var lastKept = properties[kept.LastIndexOf(true)];
            var multiline = Contains(span.Start, properties[0].KeyStart, (byte)'\n');
            var indent = multiline ? IndentOf(properties[0].KeyStart) : IndentOf(span.Start);
            var text = new StringBuilder();
            foreach (var (key, value) in added)
            {
                text.Append(multiline ? "," + _newline + indent : ", ").Append(Name(key)).Append(": ").Append(New(value, indent));
            }
            edits.Add((lastKept.Value.End, lastKept.Value.End, text.ToString()));
        }
        return Spliced(span, edits);
    }

    // the cut of a run of keys gone at an object's start: from the first key to past the comma after the run (and, when the run
    //   stood on lines of its own, the whole of those lines)
    private (int Start, int End, string Text) LeadingRunCut(int firstKey, int lastValueEnd)
    {
        var comma = CommaAfter(lastValueEnd, _utf8.Length);
        var end = comma < 0 ? lastValueEnd : comma + 1;
        while (end < _utf8.Length && _utf8[end] is (byte)' ' or (byte)'\t')
        {
            end++;
        }
        var start = firstKey;
        var lineStart = LineStart(firstKey);
        if (OnlySpaces(lineStart, firstKey) && end < _utf8.Length && _utf8[end] is (byte)'\r' or (byte)'\n')
        {
            start = lineStart;
            end += _utf8[end] == '\r' && end + 1 < _utf8.Length && _utf8[end + 1] == '\n' ? 2 : 1;
        }
        return (start, end, "");
    }

    // the span's text with the edits (disjoint ranges of the original) applied
    private string Spliced(Span span, List<(int Start, int End, string Text)> edits)
    {
        var text = new StringBuilder();
        var at = span.Start;
        foreach (var (start, end, replacement) in edits.OrderBy(e => e.Start).ThenBy(e => e.End))
        {
            text.Append(Text(at, start)).Append(replacement);
            at = end;
        }
        return text.Append(Text(at, span.End)).ToString();
    }

    // an array: each element matched to the one of the original it came from, written with the comments and spacing that were
    //   before and after it there; new elements in the array's own spacing
    private string Array(Span span, JsonArray before, JsonArray now)
    {
        var items = span.Items;
        // the text around each original element: before it (after the comma of the one before), after it (up to its comma)
        var leads = new string[items.Count];
        var trails = new string[items.Count];
        leads[0] = Text(span.Start + 1, items[0].Start);
        for (var i = 0; i + 1 < items.Count; i++)
        {
            var comma = CommaAfter(items[i].End, items[i + 1].Start);
            trails[i] = comma < 0 ? "" : Text(items[i].End, comma);
            leads[i + 1] = Text(comma < 0 ? items[i].End : comma + 1, items[i + 1].Start);
        }
        trails[^1] = "";
        var tail = Text(items[^1].End, span.End - 1);
        if (now.Count == 0)
        {
            return "[]";
        }
        var match = Match(before, now);
        // the spacing a new element takes: the second element's (the usual separator), else the first's; one line: a space
        var usual = items.Count > 1 ? leads[1] : leads[0];
        var spacing = usual.Contains('\n', StringComparison.Ordinal) ? _newline + IndentOf(items[0].Start) : " ";
        var firstSpacing = IsSpace(leads[0]) ? leads[0] : spacing;
        var text = new StringBuilder("[");
        for (var p = 0; p < now.Count; p++)
        {
            if (match[p] is int i)
            {
                // an element kept where it stood keeps its spacing; one moved to the front or away from it takes the place's
                var lead = leads[i];
                if (p == 0 && i != 0 && IsSpace(lead))
                {
                    lead = firstSpacing;
                }
                else if (p > 0 && i == 0 && IsSpace(lead))
                {
                    lead = spacing;
                }
                text.Append(lead).Append(Value(items[i], before[i], now[p])).Append(trails[i]);
            }
            else
            {
                var lead = p == 0 ? firstSpacing : spacing;
                text.Append(lead).Append(New(now[p], IndentOf(items[0].Start)));
            }
            if (p + 1 < now.Count)
            {
                text.Append(',');
            }
        }
        return text.Append(tail).Append(']').ToString();
    }

    /// <summary>
    /// For each element of <paramref name="now"/>, the index of the element of <paramref name="before"/> it came from, or null for a
    /// new one: first the elements equal to one of the original, then the objects with the same <c>"id"</c> (a card's pages) or
    /// <c>"number"</c> (the cards), then the rest in order, an object with an object, an array with an array.
    /// </summary>
    private static int?[] Match(JsonArray before, JsonArray now)
    {
        var match = new int?[now.Count];
        var used = new bool[before.Count];
        void Pass(Func<JsonNode?, JsonNode?, bool> same)
        {
            for (var p = 0; p < now.Count; p++)
            {
                if (match[p] is not null)
                {
                    continue;
                }
                for (var i = 0; i < before.Count; i++)
                {
                    if (!used[i] && same(before[i], now[p]))
                    {
                        match[p] = i;
                        used[i] = true;
                        break;
                    }
                }
            }
        }
        Pass(JsonNode.DeepEquals);
        Pass((a, b) => Key(a, "id") is { } x && x == Key(b, "id"));
        Pass((a, b) => Key(a, "number") is { } x && x == Key(b, "number"));
        Pass((a, b) => a is JsonObject && b is JsonObject || a is JsonArray && b is JsonArray);
        return match;
    }

    // an object's key's value as text ("shrine", "366"), or null
    private static string? Key(JsonNode? node, string key) => node is JsonObject o && o[key] is JsonValue v ? v.ToJsonString() : null;

    // ---- new values, in the example mods' style ----

    // a value written new at <paramref name="indent"/>: on one line when it fits, else an object one key a line and an array one
    //   element a line, each two spaces in
    private string New(JsonNode? value, string indent)
    {
        var line = OneLine(value);
        if (indent.Length + line.Length <= OneLineWidth || value is not (JsonObject or JsonArray))
        {
            return line;
        }
        var inner = indent + Step;
        var text = new StringBuilder();
        if (value is JsonObject o)
        {
            text.Append('{');
            var first = true;
            foreach (var (key, member) in o)
            {
                text.Append(first ? "" : ",").Append(_newline).Append(inner).Append(Name(key)).Append(": ").Append(New(member, inner));
                first = false;
            }
            return text.Append(_newline).Append(indent).Append('}').ToString();
        }
        var array = (JsonArray)value;
        text.Append('[');
        for (var i = 0; i < array.Count; i++)
        {
            text.Append(i == 0 ? "" : ",").Append(_newline).Append(inner).Append(New(array[i], inner));
        }
        return text.Append(_newline).Append(indent).Append(']').ToString();
    }

    // a value on one line: { "id": "x", "next": "y" }, [1, 2], [ { ... }, { ... } ]
    private static string OneLine(JsonNode? value) => value switch
    {
        JsonObject { Count: 0 } => "{}",
        JsonObject o => "{ " + string.Join(", ", o.Select(p => Name(p.Key) + ": " + OneLine(p.Value))) + " }",
        JsonArray { Count: 0 } => "[]",
        JsonArray a when a.Any(e => e is JsonObject or JsonArray) => "[ " + string.Join(", ", a.Select(OneLine)) + " ]",
        JsonArray a => "[" + string.Join(", ", a.Select(OneLine)) + "]",
        null => "null",
        _ => value.ToJsonString(Words),
    };

    private static string Name(string key) => JsonSerializer.Serialize(key, Words);

    // ---- the original text ----

    private string Text(int start, int end) => end <= start ? "" : Encoding.UTF8.GetString(_utf8, start, end - start);

    // where the line of <paramref name="at"/> starts
    private int LineStart(int at)
    {
        while (at > 0 && _utf8[at - 1] != '\n')
        {
            at--;
        }
        return at;
    }

    // the spaces and tabs a line starts with: the indent of the line <paramref name="at"/> is on
    private string IndentOf(int at)
    {
        if (_utf8.Length == 0)
        {
            return "";
        }
        var start = LineStart(at);
        var end = start;
        while (end < _utf8.Length && _utf8[end] is (byte)' ' or (byte)'\t')
        {
            end++;
        }
        return Text(start, end);
    }

    private bool OnlySpaces(int start, int end)
    {
        for (var i = start; i < end; i++)
        {
            if (_utf8[i] is not ((byte)' ' or (byte)'\t'))
            {
                return false;
            }
        }
        return true;
    }

    private bool Contains(int start, int end, byte b) => System.Array.IndexOf(_utf8, b, start, end - start) >= 0;

    private static bool IsSpace(string text) => text.All(char.IsWhiteSpace);

    // the comma between two values (from <paramref name="start"/> to <paramref name="end"/>), past any comment; -1 when there is none
    private int CommaAfter(int start, int end)
    {
        for (var i = start; i < end; i++)
        {
            switch (_utf8[i])
            {
                case (byte)',':
                    return i;
                case (byte)'/' when i + 1 < end && _utf8[i + 1] == '/':
                    while (i < end && _utf8[i] != '\n')
                    {
                        i++;
                    }
                    break;
                case (byte)'/' when i + 1 < end && _utf8[i + 1] == '*':
                    i += 2;
                    while (i + 1 < end && !(_utf8[i] == '*' && _utf8[i + 1] == '/'))
                    {
                        i++;
                    }
                    i++;
                    break;
            }
        }
        return -1;
    }
}
