using System.Text;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Darklands.Workshop.CardEditor;
using Darklands.Workshop.Maps;
using Darklands.Workshop.Text;

namespace Darklands.Workshop.Tests;

/// <summary>
/// The lists of a map's world.json are changed in the author's own text (<see cref="WorldText"/>): however the entries, their commas and
/// their comments share the lines, an entry added is in the list and one taken out is gone, and all the others are as they were.
/// </summary>
public sealed class WorldTextTests
{
    private static JsonObject Read(string text) => (JsonObject)JsonNode.Parse(text, documentOptions: KeptJson.Reading)!;

    private static List<string> Ids(string text) => [.. ((JsonArray)Read(text)["cities"]!).Select(e => (string)e!["id"]!)];

    private static JsonObject Entry(string id) => new() { ["id"] = id, ["x"] = 7 };

    private static List<string> Comments(string text) => [.. Regex.Matches(text, "c[0-9]+c").Select(m => m.Value).Order(StringComparer.Ordinal)];

    [Theory]
    // what the review of the page found: a comment that ends the line of the bracket or of several entries
    [InlineData("""{"id":"a"}, {"id":"b"} // two""", "a b")]
    [InlineData("""{"id":"a"}, // one""", "a")]
    [InlineData("""{"id":"a"} // one""", "a")]
    [InlineData("""// the list""", "")]
    public void AnEntryAddedIsNotInAComment(string inside, string ids)
    {
        var text = $$"""{ "cities": [ {{inside}}""" + "\n] }";
        Assert.Equal([.. ids.Split(' ', StringSplitOptions.RemoveEmptyEntries), "new"], Ids(WorldText.Add(text, "cities", Entry("new"))));
    }

    [Fact]
    public void AnEntryTakenOutLeavesTheNextOutsideTheComment()
    {
        Assert.Equal(["b"], Ids(WorldText.Remove("{ \"cities\": [ // the list\n {\"id\":\"a\"}, {\"id\":\"b\"} ] }", "cities", 0).Text));
        Assert.Equal(["a", "c"], Ids(WorldText.Remove("{ \"cities\": [ {\"id\":\"a\"}, // one\n {\"id\":\"b\"}, {\"id\":\"c\"} ] }", "cities", 1).Text));
        Assert.Equal(["a"], Ids(WorldText.Remove("{ \"cities\": [ {\"id\":\"a\"}, // one\n {\"id\":\"b\"} ] }", "cities", 1).Text));
    }

    [Fact]
    public void WhatIsNoListIsNotReplacedByOne()
    {
        const string Text = """{ "places": { "a": 1 } }""";
        Assert.Contains("is no list", Assert.Throws<WorldText.NotWritten>(() => WorldText.Add(Text, "places", Entry("new"))).Message, StringComparison.Ordinal);
    }

    [Fact]
    public void ThousandsOfListsMadeUpAreChangedRightly()
    {
        var random = new Random(4);
        for (var round = 0; round < 6000; round++)
        {
            var text = MadeUp(random);
            for (var step = 0; step < 3; step++)
            {
                var ids = Ids(text);
                var comments = Comments(text);
                var before = text;
                switch (random.Next(3))
                {
                    case 0:
                        text = WorldText.Add(text, "cities", Entry($"n{step}"));
                        ids.Add($"n{step}");
                        Assert.Equal(comments, Comments(text));
                        break;
                    case 1 when ids.Count > 0:
                        var gone = random.Next(ids.Count);
                        text = WorldText.Remove(text, "cities", gone).Text;
                        ids.RemoveAt(gone);
                        break;
                    case 2 when ids.Count > 0:
                        var at = random.Next(ids.Count);
                        ids[at] = $"r{step}";
                        text = random.Next(2) == 0 ? WorldText.Set(text, "cities", at, Entry(ids[at]))
                            : WorldText.Replace(text, "cities", at, $$"""{ "id": "{{ids[at]}}" } // by hand""");
                        break;
                }
                Assert.True(ids.SequenceEqual(Ids(text)), $"round {round}:\n{before}\n---\n{text}");
                Assert.Equal((1, "[ // ]"), ((int)Read(text)["number"]!, (string)Read(text)["after"]!));
            }
        }
    }

    // a file with a list of up to five entries, written as no program would: spaces, line ends and comments wherever they may be
    private static string MadeUp(Random random)
    {
        var line = random.Next(2) == 0 ? "\n" : "\r\n";
        var comment = 0;
        string Gap()
        {
            var gap = new StringBuilder();
            for (var i = random.Next(4); i > 0; i--)
            {
                gap.Append(random.Next(7) switch
                {
                    0 or 1 => " ", 2 => "\t", 3 => line, 4 => line + "    ", 5 => $"/* c{comment++}c, ] */", _ => $"// c{comment++}c \"[, {line}",
                });
            }
            return gap.ToString();
        }
        var text = new StringBuilder("{").Append(Gap()).Append("\"number\": 1,").Append(Gap()).Append("\"cities\"").Append(':').Append(Gap()).Append('[').Append(Gap());
        var count = random.Next(6);
        for (var i = 0; i < count; i++)
        {
            text.Append("{ \"id\": \"e").Append(i).Append("\",").Append(Gap()).Append("\"words\": \"// , ] \\\" \", \"in\": [1, 2]").Append(Gap()).Append('}').Append(Gap());
            if (i < count - 1 || random.Next(3) == 0)
            {
                text.Append(',').Append(Gap());
            }
        }
        return text.Append(']').Append(Gap()).Append(',').Append(Gap()).Append("\"after\": \"[ // ]\"").Append(Gap()).Append('}').ToString();
    }
}
