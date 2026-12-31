using System.Globalization;
using System.Text;
using System.Text.Json.Nodes;
using Darklands.Workshop.CardEditor;
using Darklands.Workshop.Text;

namespace Darklands.Workshop.Tests;

/// <summary>
/// The comments of a file changed by the Workshop (<see cref="KeptJson"/>): those directly above a record and on its own line go with it, all
/// others stay where they are, and what an Undo brings back has its own again.
/// </summary>
public sealed class KeptJsonCommentsTests
{
    private const string Shop = """
        // what the smith sells
        {
          // --- blades ---

          // a cheap one
          "item:1": { "value": 5 }, // for beginners
          "item:2": { "value": 7 }, // the smith's own
          // not to be had in winter
          "item:3": { "value": 9 } // rare
          // more to come
        }
        // the end
        """;

    private static JsonObject Of(string text) => (JsonObject)KeptJson.Parse(text)!;

    private static string Lines(string text) => text.ReplaceLineEndings("\n");

    private static string Without(string text, KeptJson.TakenOut? taken, params string[] keys)
    {
        var value = Of(text);
        foreach (var key in keys)
        {
            value.Remove(key);
        }
        return Lines(KeptJson.Write(text, value, taken: taken));
    }

    [Fact]
    public void ARecordTakenOutTakesItsOwnCommentsAndNoOther()
    {
        var shop = Lines(Shop);
        Assert.Equal(Lines("""
            // what the smith sells
            {
              // --- blades ---

              // a cheap one
              "item:1": { "value": 5 }, // for beginners
              // not to be had in winter
              "item:3": { "value": 9 } // rare
              // more to come
            }
            // the end
            """), Without(shop, null, "item:2"));
        Assert.Equal(Lines("""
            // what the smith sells
            {
              // --- blades ---

              "item:2": { "value": 7 }, // the smith's own
              // not to be had in winter
              "item:3": { "value": 9 } // rare
              // more to come
            }
            // the end
            """), Without(shop, null, "item:1"));
        Assert.Equal(Lines("""
            // what the smith sells
            {
              // --- blades ---

              // a cheap one
              "item:1": { "value": 5 }, // for beginners
              "item:2": { "value": 7 } // the smith's own
              // more to come
            }
            // the end
            """), Without(shop, null, "item:3"));
        Assert.Equal(Lines("""
            // what the smith sells
            {
              // --- blades ---

              // more to come
            }
            // the end
            """), Without(shop, null, "item:1", "item:2", "item:3"));
    }

    [Fact]
    public void ANewRecordLeavesTheLastOnesCommentToIt()
    {
        var value = Of(Shop);
        value["item:4"] = new JsonObject { ["value"] = 11 };
        Assert.Contains(Lines("""
              "item:3": { "value": 9 }, // rare
              "item:4": { "value": 11 }
              // more to come
            }
            """), Lines(KeptJson.Write(Lines(Shop), value)), StringComparison.Ordinal);
        // and into one that holds only a comment
        Assert.Equal("{\n  // nothing yet\n\n  \"a\": 1\n}", KeptJson.Write("{\n  // nothing yet\n}", new JsonObject { ["a"] = 1 }));
    }

    [Fact]
    public void WhatAnUndoBringsBackHasItsCommentsAgain()
    {
        var shop = Lines(Shop);
        foreach (var keys in new string[][] { ["item:1"], ["item:2"], ["item:3"], ["item:1", "item:2"], ["item:2", "item:3"] })
        {
            var taken = new KeptJson.TakenOut();
            var less = Without(shop, taken, keys);
            Assert.Equal(shop, Lines(KeptJson.Write(less, Of(shop), taken: taken)));
        }
        // another record of that name is another record
        var other = new KeptJson.TakenOut();
        var now = Of(Without(shop, other, "item:2"));
        now["item:2"] = new JsonObject { ["value"] = 70 };
        Assert.DoesNotContain("the smith's own", KeptJson.Write(Without(shop, null, "item:2"), now, taken: other), StringComparison.Ordinal);
    }

    /// <summary>
    /// A record that was changed and saved, taken out and saved, and brought back by one Undo over both, has its comments again though it
    /// says something else than when it went, those of a value taken out of it before too. A new one of its name has not.
    /// </summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void WhatWasChangedAndThenTakenOutComesBackWithItsComments(bool list)
    {
        const string Records = """
              // the first
              { "id": "a", "n": 1 },
              // the smith's
              {
                "id": "b",
                "n": 2, // two of them
                // dear
                "value": 40
              } // no more than this
            """;
        var text = Lines(list ? "{ \"list\": [\n" + Records + "\n] }"
            : "{\n" + Records.Replace("{ \"id\": \"a\"", "\"a\": { \"id\": \"a\"", StringComparison.Ordinal).Replace("  {\r\n", "  \"b\": {\r\n", StringComparison.Ordinal)
                .Replace("  {\n", "  \"b\": {\n", StringComparison.Ordinal) + "\n}");
        var first = Of(text);
        JsonObject Second(JsonObject file) => (list ? file["list"]![1] : file["b"])!.AsObject();
        void TakeOut(JsonObject file)
        {
            if (list)
            {
                file["list"]!.AsArray().RemoveAt(1);
            }
            else
            {
                file.Remove("b");
            }
        }
        // step by step, each saved: a number changed, a value taken out, all of it taken out; or the last two in one Save
        foreach (var atOnce in new[] { false, true })
        {
            var (taken, now, file) = (new KeptJson.TakenOut(), Of(text), text);
            void Save() => file = Lines(KeptJson.Write(file, now.DeepClone(), taken: taken));
            Second(now)["n"] = 5;
            Save();
            Second(now).Remove("value");
            if (!atOnce)
            {
                Save();
            }
            TakeOut(now);
            Save();
            Assert.DoesNotContain("smith", file, StringComparison.Ordinal);
            var without = file;
            Assert.Equal(text, Lines(KeptJson.Write(file, first.DeepClone(), taken: taken)));
            // another of its name
            var other = Of(text);
            Second(other)["n"] = 77;
            Second(other)["value"] = 78;
            Assert.DoesNotContain("smith", KeptJson.Write(without, other, taken: taken), StringComparison.Ordinal);
        }
    }

    [Fact]
    public void ACommentAtTheEndOfALineOfSeveralStaysWhileOneOfThemDoes()
    {
        const string Text = "{ \"a\": [\n  1, 2, 3, // the small ones\n  10, /* the first of the big ones */ 11, 12 ] }";
        string With(params int[] numbers) => KeptJson.Write(Text, new JsonObject { ["a"] = new JsonArray([.. numbers.Select(n => (JsonNode)n)]) });
        Assert.Contains("1, 2, // the small ones\n", With(1, 2, 10, 11, 12), StringComparison.Ordinal);
        Assert.Contains("1, // the small ones\n", With(1, 10, 11, 12), StringComparison.Ordinal);
        Assert.DoesNotContain("small", With(10, 11, 12), StringComparison.Ordinal);
        Assert.Contains("10, 12 ]", With(1, 2, 3, 10, 12), StringComparison.Ordinal);
    }

    [Fact]
    public void WhatTakesAnothersPlaceDoesNotTakeItsComment()
    {
        const string Text = """
            { "encounters": [
              // the wolves
              { "card": 366, "weight": 2, "if": "season(winter)" },
              { "card": 367, "weight": 1 } // a beggar
            ] }
            """;
        var value = Of(Text);
        value["encounters"] = new JsonArray(value["encounters"]![1]!.DeepClone(), new JsonObject { ["card"] = 400, ["weight"] = 9, ["if"] = "season(summer)" });
        var written = KeptJson.Write(Text, value);
        Assert.DoesNotContain("wolves", written, StringComparison.Ordinal);
        Assert.Contains("\"weight\": 1 }, // a beggar", written, StringComparison.Ordinal);
        // but what is only changed keeps it
        value = Of(Text);
        value["encounters"]![0]!["weight"] = 5;
        Assert.Contains("the wolves", KeptJson.Write(Text, value), StringComparison.Ordinal);
    }

    // a comment of a made-up file, and the record it belongs to (null: to none)
    private sealed record Note(string Words, string? Owner, bool Above);

    // a file of records, each on lines of its own, with comments anywhere between them
    private static (string Text, List<Note> Notes) Made(Random random, bool list, string newLine)
    {
        var notes = new List<Note>();
        var text = new StringBuilder(list ? "{ \"list\": [" : "{");
        string Comment(string? owner, bool above)
        {
            var words = $"note {notes.Count}; \"x\": [1, {{ // that's";
            notes.Add(new Note(words, owner, above));
            return random.Next(3) switch
            {
                0 => $"/* {words} */",
                1 when above || owner is null => $"/* {words},{newLine}     of two lines */",
                _ => "// " + words,
            };
        }
        if (random.Next(3) == 0)
        {
            text.Append(' ').Append(Comment(null, false));
        }
        void Line(string line) => text.Append(newLine).Append(line.Length == 0 ? "" : "  " + line);
        void NobodysLines(bool atEnd)
        {
            for (var i = random.Next(3); i > 0; i--)
            {
                Line(Comment(null, false));
                if (random.Next(2) == 0)
                {
                    Line("");
                }
            }
            if (!atEnd && notes is [.., { Owner: null }])
            {
                Line("");
            }
        }
        var count = random.Next(1, 7);
        for (var i = 0; i < count; i++)
        {
            NobodysLines(atEnd: false);
            var name = "r" + i.ToString(CultureInfo.InvariantCulture);
            for (var above = random.Next(4) - 1; above > 0; above--)
            {
                Line(Comment(name, true));
            }
            var value = random.Next(3) switch
            {
                0 => $"{{ \"id\": \"{name}\", \"n\": {i} }}",
                1 => $"{{{newLine}    // inside {name}{newLine}    \"id\": \"{name}\",{newLine}    \"n\": {i} // inside, too{newLine}  }}",
                _ => $"{{ \"id\": \"{name}\", /* inside {name} */ \"n\": {i}, \"url\": \"http://x\" }}",
            };
            Line((list ? "" : $"\"{name}\": ") + value);
            var comma = i + 1 < count || random.Next(3) == 0;
            var (before, behind) = (random.Next(6) == 0, random.Next(2) == 0);
            text.Append(before && comma ? " /* " + Own(name) + " */" : "").Append(comma ? "," : "").Append(behind ? " " + Comment(name, false) : "");
        }
        NobodysLines(atEnd: true);
        text.Append(newLine).Append(list ? "] }" : "}");
        return (text.ToString(), notes);

        string Own(string owner)
        {
            notes.Add(new Note($"note {notes.Count}, before the comma", owner, false));
            return notes[^1].Words;
        }
    }

    /// <summary>
    /// Files with comments anywhere, records taken out, put in, changed and (in a list) moved: each comment of a record that stays is still
    /// at it, those of one gone are gone with it, all others are there in their order; and what comes back has its own again.
    /// </summary>
    [Fact]
    public void CommentsAnywhereStayWhereTheyBelong()
    {
        for (var seed = 0; seed < 1500; seed++)
        {
            var random = new Random(seed);
            var list = seed % 2 == 0;
            var newLine = seed % 5 == 0 ? "\r\n" : "\n";
            var (text, notes) = Made(random, list, newLine);
            var first = Of(text);
            var names = Records(first).Select(r => r.Key).ToList();
            var gone = names.Where(_ => random.Next(3) == 0).ToHashSet();
            var kept = names.Where(n => !gone.Contains(n)).ToList();
            var moved = list && random.Next(3) == 0 && kept.Count > 1;
            var records = Records(first).Where(r => kept.Contains(r.Key)).ToList();
            if (moved)
            {
                var one = records[random.Next(records.Count)];
                records.Remove(one);
                records.Insert(random.Next(records.Count + 1), one);
            }
            for (var i = 0; i < records.Count; i++)
            {
                if (random.Next(3) == 0)
                {
                    records[i].Value["n"] = 100 + i;
                }
            }
            for (var i = random.Next(3); i > 0; i--)
            {
                var name = "new" + i.ToString(CultureInfo.InvariantCulture);
                records.Insert(list ? random.Next(records.Count + 1) : records.Count, new(name, new JsonObject { ["id"] = name, ["n"] = -i }));
            }
            var meant = Value(records, list);
            var taken = new KeptJson.TakenOut();
            var made = KeptJson.Write(text, meant, taken: taken);
            string Told() => $"seed {seed}, without {string.Join(", ", gone)}{(moved ? ", one moved" : "")}\n--- from ---\n{text}\n--- to ---\n{made}";
            Assert.True(JsonNode.DeepEquals(Of(made), Of(meant.ToJsonString())), Told());
            Assert.True(newLine == "\n" || !made.Replace("\r\n", "", StringComparison.Ordinal).Contains('\n', StringComparison.Ordinal), Told());
            Belongs(made, notes, gone, Told);
            Assert.True(!moved && notes.Where(n => n.Owner is null).Select(n => made.IndexOf(n.Words, StringComparison.Ordinal)) is var order && order.SequenceEqual(order.Order()) || moved, Told());

            // back to what it was
            var again = KeptJson.Write(made, first, taken: taken);
            string ToldBack() => Told() + "\n--- and back ---\n" + again;
            Assert.True(JsonNode.DeepEquals(Of(again), Of(text)), ToldBack());
            Belongs(again, notes, [], ToldBack);
        }
    }

    private static List<KeyValuePair<string, JsonNode>> Records(JsonObject file) =>
        file["list"] is JsonArray list ? [.. list.Select(r => KeyValuePair.Create((string)r!["id"]!, r.DeepClone()))]
            : [.. file.Select(r => KeyValuePair.Create(r.Key, r.Value!.DeepClone()))];

    private static JsonObject Value(IEnumerable<KeyValuePair<string, JsonNode>> records, bool list) =>
        list ? new JsonObject { ["list"] = new JsonArray([.. records.Select(r => r.Value)]) } : new JsonObject(records.Select(r => KeyValuePair.Create(r.Key, (JsonNode?)r.Value)));

    // each comment is there once, at its record; those of the records gone are not
    private static void Belongs(string made, IReadOnlyList<Note> notes, HashSet<string> gone, Func<string> told)
    {
        foreach (var name in gone)
        {
            Assert.False(made.Contains("inside " + name, StringComparison.Ordinal), told());
        }
        foreach (var note in notes)
        {
            var at = made.IndexOf(note.Words, StringComparison.Ordinal);
            Assert.True(at >= 0 == !(note.Owner is { } o && gone.Contains(o)), $"\"{note.Words}\" of {note.Owner ?? "nobody"}\n{told()}");
            if (at < 0)
            {
                continue;
            }
            Assert.True(made.IndexOf(note.Words, at + 1, StringComparison.Ordinal) < 0, $"twice: {note.Words}\n{told()}");
            if (note.Owner is not { } owner)
            {
                continue;
            }
            // the record begins with the line its "id" is on, or two lines above it (made so, or written anew on one line)
            var id = made.IndexOf($"\"id\": \"{owner}\"", StringComparison.Ordinal);
            var close = made.IndexOf('}', id);
            Assert.True(note.Above ? at < id && made[at..id].Count(c => c == '}') == 0 && !made[at..id].Contains("\n\n", StringComparison.Ordinal)
                : at > close && !made[close..at].Contains('\n', StringComparison.Ordinal), $"\"{note.Words}\" is not at {owner}\n{told()}");
        }
    }
}
