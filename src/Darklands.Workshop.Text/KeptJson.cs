using System.Globalization;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Darklands.Workshop.Text;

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
/// <item>an object keeps its text and has only its changed values replaced, its removed keys cut out and its new keys added after its
///   last one, in the object's own layout (one key a line, or all on one line);</item>
/// <item>an array is written the same way, each element matched to the original element it came from (the same value, else the same
///   <c>"id"</c> or <c>"number"</c>, else the same place among the elements left);</item>
/// <item>the comments directly above a member (a key or an element) and those on its own line are its own: they go where it goes, and are
///   taken out with it. Every other comment stays where it is (<see cref="Gap"/>);</item>
/// <item>a value that is new is written in the style of the example mods: on one line when it is short, else one key a line,
///   indented two spaces under its parent.</item>
/// </list>
/// <para>So a file saved with no change is the same file, byte for byte, and a file saved with a change differs only where the
/// change is.</para>
/// </remarks>
// Not in the original: the Workshop's card editor (WORKSHOP-1 step 2: save writes mod.json in its own format, untouched parts unchanged).
internal sealed partial class KeptJson
{
    /// <summary>How mod.json is read: comments and trailing commas allowed, as the game reads it.</summary>
    public static readonly JsonDocumentOptions Reading = new() { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true };

    /// <summary>How a new value's words are written: readable characters (accents, &lt; and &gt; as themselves); quotes still escaped.</summary>
    private static readonly JsonSerializerOptions Words = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    /// <summary>A new value is written on one line when the line stays within this many characters (indent included).</summary>
    private const int OneLineWidth = 120;

    /// <summary>The indent of one level of a new value (the example mods' two spaces).</summary>
    private const string Step = "  ";

    // the original text, the spans of its values, the value it held, and what was taken out of the file before
    private readonly string _text;
    private readonly Span _root;
    private readonly JsonNode? _original;
    private readonly string _newline;
    private readonly TakenOut? _taken;

    private KeptJson(string text, Span root, JsonNode? original, string newline, TakenOut? taken = null)
    {
        _text = text;
        _root = root;
        _original = original;
        _newline = newline;
        _taken = taken;
    }

    /// <summary>
    /// Reads <paramref name="text"/> (a JSON document, comments allowed) as a value. Throws <see cref="JsonException"/> when it is not JSON,
    /// with a message a modder can read that goes on from the file's name ("mod.json " + "has a mistake in line 4 …").
    /// </summary>
    public static JsonNode? Parse(string text)
    {
        try
        {
            return JsonNode.Parse(text, documentOptions: Reading);
        }
        catch (JsonException e)
        {
            throw new JsonException(MistakeIn(text, e), e.Path, e.LineNumber, e.BytePositionInLine, e);
        }
    }

    /// <summary>What is wrong with a text that is no JSON, in words: that it is empty, or the line where the reader stopped.</summary>
    public static string MistakeIn(string text, JsonException e) => string.IsNullOrWhiteSpace(text)
        ? "is empty"
        : string.Create(CultureInfo.InvariantCulture, $"has a mistake in line {(e.LineNumber ?? 0) + 1} or just above it: a comma, a quote or a bracket too many or too few");

    /// <summary>
    /// Writes <paramref name="updated"/> as text, keeping <paramref name="original"/>'s text wherever the value is the same (see the
    /// class). Throws <see cref="JsonException"/> when the original is not JSON.
    /// </summary>
    /// <param name="original">The text.</param>
    /// <param name="updated">The value to write.</param>
    /// <param name="meant">
    /// What the original text means, when some of its words stand for another value (a card's name for its number: the Workshop's CardNames):
    /// the same value as the text's but for those, so that a word still meaning the value written is kept. Null: the text's own value.
    /// </param>
    /// <param name="taken">What was taken out of this file before, with its comments: it is kept there, and what comes back (by an Undo)
    /// comes back as it was.</param>
    public static string Write(string original, JsonNode? updated, JsonNode? meant = null, TakenOut? taken = null)
    {
        var kept = Read(original, meant, taken);
        if (JsonNode.DeepEquals(kept._original, updated))
        {
            return original;
        }
        // the text before the value (a comment at the top of the file) and after it stay as they are
        var value = kept.Value(kept._root, kept._original, updated, "");
        return kept.Text(0, kept._root.Start) + value + kept.Text(kept._root.End, original.Length);
    }

    /// <summary>
    /// <paramref name="value"/> written as a new value would be (one line when short, else one key a line), at the indent
    /// <paramref name="indent"/>, with <c>\n</c> line ends: how the card editor shows a card's JSON.
    /// </summary>
    public static string Fresh(JsonNode? value, string indent = "") => new KeptJson("", new Span(), null, "\n").New(value, indent);

    private static KeptJson Read(string text, JsonNode? meant, TakenOut? taken, string? newline = null)
    {
        var utf8 = Encoding.UTF8.GetBytes(text);
        var reader = new Utf8JsonReader(utf8, new JsonReaderOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true });
        if (!reader.Read())
        {
            throw new JsonException("the text holds no JSON value");
        }
        var root = SpanOf(ref reader, new Letters(utf8));
        return new KeptJson(text, root, meant ?? Parse(text), newline ?? (text.Contains("\r\n", StringComparison.Ordinal) ? "\r\n" : "\n"), taken);
    }

    // ---- where each value of the original text is ----

    // the reader counts bytes, the text letters: the letter at a byte, asked from the front of the text to its end
    private sealed class Letters(byte[] utf8)
    {
        private int _byte;
        private int _letter;

        public int At(long position)
        {
            _letter += Encoding.UTF8.GetCharCount(utf8, _byte, (int)position - _byte);
            _byte = (int)position;
            return _letter;
        }
    }

    /// <summary>Where a value is in the original text, and for an object or array where its members are.</summary>
    private sealed class Span
    {
        public int Start;
        public int End;
        public JsonValueKind Kind;

        /// <summary>An object's keys in the order written: the key's name, where its name starts, and its value.</summary>
        public readonly List<(string Name, int KeyStart, Span Value)> Properties = [];

        /// <summary>An array's elements in order.</summary>
        public readonly List<Span> Items = [];

        /// <summary>Where the members begin and end: a key with its value, or an element.</summary>
        public IReadOnlyList<(int Start, int End)> Members =>
            Kind == JsonValueKind.Object ? [.. Properties.Select(p => (p.KeyStart, p.Value.End))] : [.. Items.Select(i => (i.Start, i.End))];
    }

    // the span of the value the reader stands on (its first token), the reader left on its last token
    private static Span SpanOf(ref Utf8JsonReader reader, Letters letters)
    {
        var span = new Span { Start = letters.At(reader.TokenStartIndex) };
        switch (reader.TokenType)
        {
            case JsonTokenType.StartObject:
                span.Kind = JsonValueKind.Object;
                while (reader.Read() && reader.TokenType != JsonTokenType.EndObject)
                {
                    var keyStart = letters.At(reader.TokenStartIndex);
                    var name = reader.GetString()!;
                    reader.Read();
                    span.Properties.Add((name, keyStart, SpanOf(ref reader, letters)));
                }
                break;
            case JsonTokenType.StartArray:
                span.Kind = JsonValueKind.Array;
                while (reader.Read() && reader.TokenType != JsonTokenType.EndArray)
                {
                    span.Items.Add(SpanOf(ref reader, letters));
                }
                break;
            default:
                span.Kind = JsonValueKind.String;
                break;
        }
        // past the token just read: the closing bracket, or the value itself
        span.End = letters.At(reader.BytesConsumed);
        return span;
    }

    // ---- writing ----

    // a value: the original text when it is the same, else its object or array written member by member, else written new. The path names it
    //   in the file, for what is taken out of it
    private string Value(Span? span, JsonNode? before, JsonNode? now, string path)
    {
        if (span is null)
        {
            return New(now, "");
        }
        if (JsonNode.DeepEquals(before, now))
        {
            return Text(span.Start, span.End);
        }
        _taken?.Changed(path, before);
        // (an empty one with a comment in it is not written over, nor one that had members with comments)
        var filled = span.Members.Count > 0 || HasComment(Text(span.Start, span.End)) || _taken?.FromInside(path) == true;
        if (filled && span.Kind == JsonValueKind.Object && before is JsonObject beforeObject && now is JsonObject nowObject)
        {
            return Object(span, beforeObject, nowObject, path);
        }
        if (filled && span.Kind == JsonValueKind.Array && before is JsonArray beforeArray && now is JsonArray nowArray)
        {
            return Array(span, beforeArray, nowArray, path);
        }
        return New(now, IndentOf(span.Start));
    }

    // an object: its keys in the order they stand, those gone left out, each new one behind the one it follows in the value, as the order can
    //   mean something (the last city state that is on decides). A value set again to one that was taken out comes back as that one stood
    private string Object(Span span, JsonObject before, JsonObject now, string path)
    {
        var properties = span.Properties;
        var (members, gone) = (new List<Member>(), new List<Gone>());
        for (var i = 0; i < properties.Count; i++)
        {
            var (name, keyStart, value) = properties[i];
            if (now.ContainsKey(name) && !JsonNode.DeepEquals(before[name], now[name]) && !IsCommented(span, i) && Back(path + "/" + name, now[name], inList: false) is { } back)
            {
                members.Add(new Member(null, name, back.Text, back));
                gone.Add(new Gone(i, path + "/" + name, before[name]));
            }
            else if (now.ContainsKey(name))
            {
                members.Add(new Member(i, name, Text(keyStart, value.Start) + Value(value, before[name], now[name], path + "/" + name)));
            }
            else
            {
                gone.Add(new Gone(i, path + "/" + name, before[name]));
            }
        }
        var added = now.Where(p => !before.ContainsKey(p.Key)).Select(p => (Name: p.Key, p.Value, Back: Back(path + "/" + p.Key, p.Value, inList: false))).ToList();
        if (members.Count == 0 && added.All(a => a.Back is null) && !HasComment(Text(span.Start, span.End)) && _taken?.FromInside(path) != true)
        {
            // nothing of it is left, and nobody ever wrote anything into it: written new
            return New(now, IndentOf(span.Start));
        }
        // one a line in an object of several lines (at its keys' indent), else on the same line
        var indent = MemberIndent(span);
        foreach (var (name, value, back) in added)
        {
            var place = now.Take(now.IndexOf(name)).Reverse().Select(p => members.FindIndex(m => m.Name == p.Key)).FirstOrDefault(i => i >= 0, -1) + 1;
            members.Insert(place, back is not null ? new Member(null, name, back.Text, back) : new Member(null, name, Name(name) + ": " + New(value, indent)));
        }
        return Written(span, members, gone, indent);
    }

    // an array: its elements in their new order, each written as the one of the original it came from
    private string Array(Span span, JsonArray before, JsonArray now, string path)
    {
        string PathOf(JsonNode? element) => path + "/" + (Key(element, "id") ?? Key(element, "number") ?? "*");
        // (one that is there under its name, with a comment, is that one changed)
        bool IsThere(string name) => Enumerable.Range(0, before.Count).Any(i => PathOf(before[i]) == name && IsCommented(span, i));
        var back = now.Select(n => before.Any(b => JsonNode.DeepEquals(b, n)) ? null
            : _taken?.Find(PathOf(n), n) ?? (Key(n, "id") is null && Key(n, "number") is null || IsThere(PathOf(n)) ? null : Back(PathOf(n), n, inList: true))).ToList();
        var match = Match(span, before, now, back);
        var gone = Enumerable.Range(0, before.Count).Where(i => !match.Contains(i)).Select(i => new Gone(i, PathOf(before[i]), before[i])).ToList();
        var indent = MemberIndent(span);
        var members = new List<Member>();
        for (var p = 0; p < now.Count; p++)
        {
            members.Add(match[p] is int i ? new Member(i, null, Value(span.Items[i], before[i], now[p], PathOf(before[i])))
                : back[p] is { } was ? new Member(null, null, was.Text, was)
                : new Member(null, null, New(now[p], indent)));
        }
        return Written(span, members, gone, indent);
    }

    /// <summary>
    /// For each element of <paramref name="now"/>, the index of the element of <paramref name="before"/> it came from, or null for a
    /// new one: first the elements equal to one of the original, then the objects with the same <c>"id"</c> (a card's pages) or
    /// <c>"number"</c> (the cards), then the rest in order, an object with an object, an array with an array. One with a comment only
    /// becomes another that is much like it: a comment says something of what stands there, and not of what takes its place. One that comes
    /// back (<paramref name="back"/>) takes nobody's.
    /// </summary>
    private int?[] Match(Span span, JsonArray before, JsonArray now, IReadOnlyList<Taken?> back)
    {
        var match = new int?[now.Count];
        var used = new bool[before.Count];
        void Pass(Func<JsonNode?, JsonNode?, bool> same)
        {
            for (var p = 0; p < now.Count; p++)
            {
                if (match[p] is not null || back[p] is not null)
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
        bool Commented(int i) => HasComment(Text(i == 0 ? span.Start + 1 : span.Items[i - 1].End, i + 1 < before.Count ? span.Items[i + 1].Start : span.End - 1));
        Pass((a, b) => a is JsonObject && b is JsonObject && (Alike(a, b) || !Commented(before.IndexOf(a))) || a is JsonArray && b is JsonArray);
        return match;
    }

    // whether one object can be the other changed: at least half of what they say is the same; of two with an id or a number, all but that
    private static bool Alike(JsonNode a, JsonNode b)
    {
        var (one, other) = (a.AsObject(), b.AsObject());
        var same = one.Count(p => other.TryGetPropertyValue(p.Key, out var value) && JsonNode.DeepEquals(p.Value, value));
        var most = Math.Max(one.Count, other.Count);
        return (Key(a, "id") ?? Key(a, "number")) is not null && (Key(b, "id") ?? Key(b, "number")) is not null ? same >= most - 1 : 2 * same >= most;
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

    private string Text(int start, int end) => end <= start ? "" : _text[start..end];

    // the spaces and tabs a line starts with: the indent of the line <paramref name="at"/> is on
    private string IndentOf(int at)
    {
        var start = at == 0 ? 0 : _text.LastIndexOf('\n', at - 1) + 1;
        var end = start;
        while (end < _text.Length && _text[end] is ' ' or '\t')
        {
            end++;
        }
        return Text(start, end);
    }

    private static bool IsSpace(string text) => text.All(char.IsWhiteSpace);
}
