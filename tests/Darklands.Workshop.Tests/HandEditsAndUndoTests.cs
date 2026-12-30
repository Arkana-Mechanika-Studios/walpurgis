using System.Text.Json.Nodes;
using Darklands.Content.Records;
using Darklands.Workshop.CardEditor;
using Darklands.Workshop.RecordsPage;
using Darklands.Workshop.Text;
using static Darklands.Workshop.Tests.OutsideChangesTests;

namespace Darklands.Workshop.Tests;

/// <summary>
/// What is written into a mod's files by hand, and the steps of the Undo beside it: a thing without an id never stands there twice unseen,
/// the file has the order the Workshop shows, and a comment comes back with what it belongs to.
/// </summary>
public sealed class HandEditsAndUndoTests
{
    private static string FileOf(RecordsProject project, string name = "mod.json") => Path.Combine(project.Folder, name);

    private static JsonObject Read(RecordsProject project) => (JsonObject)KeptJson.Parse(File.ReadAllText(FileOf(project)))!;

    private static void Edit(RecordsProject project, Action<JsonObject> edit) => Assert.Null(project.EditStory(story =>
    {
        var changed = (JsonObject)story.DeepClone();
        edit(changed);
        return new StoryEdit(changed, null, "An edit");
    }));

    // the notes of a list's elements, and the keys of an object
    private static string Notes(JsonNode? list) => string.Join(" ", ((JsonArray)list!).Select(e => (string?)e!["note"]));

    private static string Keys(JsonNode? things) => string.Join(" ", ((JsonObject)things!).Select(p => p.Key));

    // the encounters and the menu lines have no ids
    [Theory]
    [InlineData("encounters")]
    [InlineData("attachments")]
    public void ARedoOverAChangeByHandDoesNotMakeTwoOfOne(string key) => OnMod(project =>
    {
        Fill(project);
        Edit(project, s => s[key]![0]!["note"] = "here");
        Rewrite(project, r => r[key]![0]!["note"] = "by-hand");
        Assert.Single(project.TakeFromDisk().Asked);
        project.Undo();
        Assert.Equal("by-hand first", Notes(project.Story[key]));
        project.Redo();
        Assert.Equal("here first", Notes(project.Story[key]));
        project.Save();
        Assert.Equal("here first", Notes(Read(project)[key]));
        // and back once more
        project.Undo();
        Assert.Equal("by-hand first", Notes(project.Story[key]));
    });

    [Fact]
    public void ARedoThatTakesOutAThingChangedByHandTakesItOut() => OnMod(project =>
    {
        Fill(project);
        Edit(project, s => ((JsonArray)s["encounters"]!).RemoveAt(0));
        Rewrite(project, r =>
        {
            r["encounters"]![0]!["note"] = "by-hand";
            // one more, which is nobody's other self
            ((JsonArray)r["encounters"]!).Add(new JsonObject { ["note"] = "new", ["other"] = "c" });
        });
        project.TakeFromDisk();
        project.Undo();
        Assert.Equal("by-hand first new", Notes(project.Story["encounters"]));
        project.Redo();
        Assert.Equal("first new", Notes(project.Story["encounters"]));
    });

    // the file's change of one line, and the two made here, one after the other
    [Theory]
    [InlineData(0, 1)]
    [InlineData(1, 0)]
    public void AnUndoAfterKeepMineDoesNotGoBehindWhatWasWrittenByHand(int first, int then) => OnMod(project =>
    {
        Fill(project);
        Edit(project, s => s["encounters"]![first]!["note"] = $"here-{first}");
        Edit(project, s => s["encounters"]![then]!["note"] = $"here-{then}");
        Rewrite(project, r => r["encounters"]![0]!["note"] = "by-hand");
        Assert.Single(project.TakeFromDisk().Asked);
        project.Settle(mine: true);
        Assert.Equal("here-0 here-1", Notes(project.Story["encounters"]));
        project.Undo();
        Assert.Equal(first == 0 ? "here-0 first" : "by-hand here-1", Notes(project.Story["encounters"]));
        project.Save();
        Assert.Equal(first == 0 ? "here-0 first" : "by-hand here-1", Notes(Read(project)["encounters"]));
        project.Undo();
        Assert.Equal("by-hand first", Notes(project.Story["encounters"]));
        project.Redo();
        project.Redo();
        Assert.Equal("here-0 here-1", Notes(project.Story["encounters"]));
    });

    [Fact]
    public void AnUndoThatMakesTwoOfOneSaysSo() => OnMod(project =>
    {
        Fill(project);
        Edit(project, s => ((JsonArray)s["encounters"]!).RemoveAt(0));
        project.Save();
        Rewrite(project, r => ((JsonArray)r["encounters"]!).Add(new JsonObject { ["note"] = "by-hand", ["other"] = "a" }));
        project.TakeFromDisk();
        project.Undo();
        Assert.Equal("first first by-hand", Notes(project.Story["encounters"]));
        Assert.Equal("the encounters on the road", Assert.Single(project.TwiceByStep));
        project.Redo();
        Assert.Empty(project.TwiceByStep);
        // one that is quite another thing is not spoken of
        Edit(project, s => ((JsonArray)s["encounters"]!).RemoveAt(0));
        project.Save();
        Rewrite(project, r => ((JsonArray)r["encounters"]!).Add(new JsonObject { ["note"] = "another", ["other"] = "z" }));
        project.TakeFromDisk();
        project.Undo();
        Assert.Empty(project.TwiceByStep);
    });

    // for the city states the last one that is on decides, a quest starts at its journal's first entry, and new places are numbered in order
    [Theory]
    [InlineData("cityStates")]
    [InlineData("places")]
    [InlineData("quests")]
    [InlineData("state")]
    [InlineData("companions")]
    public void AThingThatComesBackStandsWhereItStood(string key) => OnMod(project =>
    {
        Fill(project);
        Edit(project, s => s[key]!["one-c"] = new JsonObject { ["note"] = "third" });
        project.Save();
        foreach (var id in new[] { "one-a", "one-b", "one-c" })
        {
            Edit(project, s => ((JsonObject)s[key]!).Remove(id));
            project.Save();
            project.Undo();
            project.Save();
            Assert.Equal("one-a one-b one-c", Keys(project.Story[key]));
            Assert.Equal("one-a one-b one-c", Keys(Read(project)[key]));
        }
        // one put in between by hand is shown there, and so is an order made by hand; an Undo keeps it
        Edit(project, s => s[key]!["one-a"]!["note"] = "changed");
        Rewrite(project, r => ((JsonObject)r[key]!).Insert(1, "one-n", new JsonObject { ["note"] = "new" }));
        project.TakeFromDisk();
        Assert.Equal("one-a one-n one-b one-c", Keys(project.Story[key]));
        Rewrite(project, r =>
        {
            var things = (JsonObject)r[key]!;
            var last = things["one-c"]!.DeepClone();
            things.Remove("one-c");
            things.Insert(0, "one-c", last);
        });
        Assert.NotEmpty(project.TakeFromDisk().Taken);
        Assert.Empty(project.AskedAbout);
        Assert.Equal("one-c one-a one-n one-b", Keys(project.Story[key]));
        project.Undo();
        Assert.Equal("one-c one-a one-n one-b", Keys(project.Story[key]));
        project.Redo();
        project.Save();
        Assert.Equal("one-c one-a one-n one-b", Keys(Read(project)[key]));
    });

    [Fact]
    public void TheJournalsFirstEntryStaysTheFirst() => OnMod(project =>
    {
        Fill(project);
        Edit(project, s => s["quests"]!["one-a"]!["journal"] = new JsonObject { ["start"] = "Go", ["found"] = "Seen", ["home"] = "Back" });
        project.Save();
        Edit(project, s => s["quests"]!["one-a"]!["journal"]!["start"] = "Go north");
        Rewrite(project, r => ((JsonObject)r["quests"]!["one-a"]!["journal"]!).Remove("start"));
        Assert.Single(project.TakeFromDisk().Asked);
        project.Settle(mine: true);
        project.Save();
        Assert.Equal("start found home", Keys(Read(project)["quests"]!["one-a"]!["journal"]));
    });

    private const string Items = "records/items.json";

    // a mod opened with a file of items that its author wrote
    private static void OnItems(string text, Action<RecordsProject, RecordKind, RecordField, Func<string>> run) => OnMod(project =>
    {
        Directory.CreateDirectory(Path.Combine(project.Folder, "records"));
        File.WriteAllText(FileOf(project, Items), text);
        var mod = RecordsProject.Open(project.Folder, project.Game);
        Assert.Empty(mod.OpenFindings);
        var item = RecordCatalogue.Kind("item")!;
        run(mod, item, item.Field("weight")!, () => File.ReadAllText(FileOf(project, Items)));
    });

    [Theory]
    [InlineData("{\n  \"item:20\": { \"weight\": 7 }, // of straw\n  // the heavy one\n  \"item:21\": { \"weight\": 9 } // of lead\n}\n")]
    [InlineData("{\n  \"item:20\": { \"weight\": 7 }, // of straw\n  // the heavy one\n  \"item:21\": { \"weight\": \"0x9\" } // of lead\n}\n")]
    [InlineData("{\n  \"item:20\": { \"weight\": 7 },\n  \"item:21\": {\n    // the heavy one\n    \"weight\": \"0x9\", // of lead\n    \"value\": 5\n  }\n}\n")]
    public void ACommentComesBackThoughTheValueWasSetAnewMeanwhile(string whole) => OnItems(whole, (mod, item, weight, said) =>
    {
        Assert.Null(mod.Set(item, 21, weight, null));
        mod.Save();
        Assert.DoesNotContain("heavy", said(), StringComparison.Ordinal);
        Assert.Null(mod.Set(item, 21, weight, 30));
        mod.Save();
        Assert.Contains("30", said(), StringComparison.Ordinal);
        mod.Undo();
        mod.Undo();
        mod.Save();
        Assert.Equal(whole, said());
        // a value only changed and undone is written as its author wrote it, too
        Assert.Null(mod.Set(item, 21, weight, 30));
        mod.Save();
        mod.Undo();
        mod.Save();
        Assert.Equal(whole, said());
    });

    [Theory]
    [InlineData("{ \"item:20\": { \"weight\": 7 }, \"item:21\": { \"weight\": 9 } /* both light */ }")]
    [InlineData("{ \"item:20\": { \"weight\": 7 }, \"item:21\": { \"weight\": 9 } // both light\n}")]
    [InlineData("{ \"item:20\": { \"weight\": 7 }, \"item:21\": { \"weight\": 9 }, /* both light */ }")]
    public void ACommentAfterTheLastRecordOfALineStays(string whole) => OnItems(whole, (mod, item, weight, said) =>
    {
        Assert.Null(mod.Set(item, 22, weight, 5));
        mod.Save();
        Assert.Contains("both light", said(), StringComparison.Ordinal);
        Assert.True(mod.SavedFilesMatch());
        mod.Undo();
        mod.Save();
        Assert.Contains("both light", said(), StringComparison.Ordinal);
        Assert.True(mod.SavedFilesMatch());
    });
}
