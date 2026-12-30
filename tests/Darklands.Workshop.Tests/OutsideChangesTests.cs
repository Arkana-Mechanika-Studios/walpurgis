using System.Text;
using System.Text.Json.Nodes;
using Avalonia.Controls;
using Avalonia.LogicalTree;
using Avalonia.Threading;
using Darklands.Content;
using Darklands.Content.Records;
using Darklands.Workshop.CardEditor;
using Darklands.Workshop.RecordsPage;
using Darklands.Workshop.Shell;
using Darklands.Workshop.Text;

namespace Darklands.Workshop.Tests;

/// <summary>
/// A mod's files changed in a text editor while the Workshop has the mod open: what was changed there is seen and stays at the next Save,
/// whatever was changed here beside it, and an Undo does not take it away; what was changed in both places is asked about, and until then
/// nothing is written.
/// </summary>
public sealed class OutsideChangesTests
{
    private static string FileOf(RecordsProject project, string name = "mod.json") => Path.Combine(project.Folder, name);

    private static JsonObject Read(RecordsProject project) => (JsonObject)KeptJson.Parse(File.ReadAllText(FileOf(project)))!;

    // runs on a new mod in a folder of its own
    internal static void OnMod(Action<RecordsProject> run)
    {
        if (GameFolder.Files is not { } files)
        {
            return;
        }
        var root = Directory.CreateTempSubdirectory("dl-outside").FullName;
        try
        {
            run(RecordsProject.Create(Path.Combine(root, "my-mod"), "My mod", GameData.For(files)));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    // a change made in a text editor
    private static void ByHand(RecordsProject project, string old, string now, string name = "mod.json")
    {
        var text = File.ReadAllText(FileOf(project, name));
        Assert.Contains(old, text, StringComparison.Ordinal);
        File.WriteAllText(FileOf(project, name), text.Replace(old, now, StringComparison.Ordinal));
    }

    // sets one word of a thing around the cards, as a page of the Workshop does
    private static void SetWord(RecordsProject project, string key, int at, string word, string value) => Assert.Null(project.EditStory(story =>
    {
        var changed = (JsonObject)story.DeepClone();
        var thing = changed[key] is JsonArray list ? (JsonObject)list[at]! : (JsonObject)((JsonObject)changed[key]!).ElementAt(at).Value!;
        thing[word] = value;
        return new StoryEdit(changed, null, $"{word} of {key}");
    }));

    // a mod whose mod.json has two things under each of the words that stand beside the cards, and two cards
    internal static void Fill(RecordsProject project)
    {
        Assert.Null(project.EditStory(_ =>
        {
            var story = new JsonObject();
            foreach (var key in StoryWays.Keys)
            {
                JsonObject Thing(string id) => new() { ["note"] = "first", ["other"] = id };
                story[key] = key switch
                {
                    // (told apart by their own text)
                    "attachments" or "encounters" => new JsonArray(Thing("a"), Thing("b")),
                    "mapEvents" or "events" => new JsonArray(With(Thing("a"), "one-a"), With(Thing("b"), "one-b")),
                    _ => new JsonObject { ["one-a"] = Thing("a"), ["one-b"] = Thing("b") },
                };
            }
            return new StoryEdit(story, null, "All of it");
        }));
        Assert.Null(project.AddCard(CardEdits.NewCard(370, CardWords.TravelMap), "New card"));
        Assert.Null(project.AddCard(CardEdits.NewCard(371, CardWords.TravelMap), "New card"));
        project.Save();

        static JsonObject With(JsonObject thing, string id)
        {
            thing["id"] = id;
            return thing;
        }
    }

    private static string? Word(JsonObject manifest, string key, int at, string word) =>
        (string?)(manifest[key] is JsonArray list ? list[at]! : ((JsonObject)manifest[key]!).ElementAt(at).Value!)[word];

    [Fact]
    public void WhatStandsBesideTheCardsInModJsonStaysAsItWasTyped() => OnMod(project =>
    {
        Fill(project);
        foreach (var key in StoryWays.Keys)
        {
            // the second thing by hand, the first one here, before the Workshop looked at the file
            var root = Read(project);
            var thing = root[key] is JsonArray list ? list[1]! : ((JsonObject)root[key]!)["one-b"]!;
            thing["note"] = "by hand";
            File.WriteAllText(FileOf(project), root.ToJsonString());
            SetWord(project, key, 0, "note", "here");
            project.Save();
            var saved = Read(project);
            Assert.True(("here", "by hand") == (Word(saved, key, 0, "note"), Word(saved, key, 1, "note")), key);
            // an Undo takes back what was done here alone
            Assert.Equal($"note of {key}", project.Undo());
            project.Save();
            saved = Read(project);
            Assert.True(("first", "by hand") == (Word(saved, key, 0, "note"), Word(saved, key, 1, "note")), key);
        }
        Assert.Empty(project.AskedAbout);
    });

    /// <summary>
    /// An encounter or a line has no name: changed here and saved, then changed by hand, it is one thing still for every step of the undo.
    /// </summary>
    [Theory]
    [InlineData("encounters")]
    [InlineData("attachments")]
    public void AThingWithoutANameStandsOnceAfterAnUndo(string key) => OnMod(project =>
    {
        Fill(project);
        SetWord(project, key, 0, "note", "second");
        SetWord(project, key, 0, "note", "third");
        project.Save();
        ByHand(project, "third", "by hand");
        Assert.Equal((1, 0), (project.TakeFromDisk().Taken.Count, project.AskedAbout.Count));
        while (project.Undo() is not null)
        {
            var things = (JsonArray?)project.Story[key] ?? [];
            // (before there was any here, there is the one written by hand)
            Assert.Equal((1, "by hand"), (things.Count(t => (string?)t!["other"] == "a"), Word(project.Story, key, 0, "note")));
        }
        while (project.Redo() is not null)
        {
        }
        Assert.Equal(("by hand", 2), (Word(project.Story, key, 0, "note"), ((JsonArray)project.Story[key]!).Count));

        // the other one is changed here, saved, and taken out by hand: gone for every step
        SetWord(project, key, 1, "note", "second");
        project.Save();
        Rewrite(project, r => ((JsonArray)r[key]!).RemoveAt(1));
        project.TakeFromDisk();
        Assert.Empty(project.AskedAbout);
        project.Undo();
        Assert.Equal("a", (string?)Assert.Single((JsonArray)project.Story[key]!)!["other"]);
    });

    [Fact]
    public void ALineOfACardStandsOnceAfterAnUndo() => OnMod(project =>
    {
        Fill(project);
        IEnumerable<string> Lines() => ((JsonArray)project.ModCardList.Single(c => c.Number == 370).Json["pages"]![0]!["lines"]!).Select(l => (string)l!["text"]!);
        CardEdit With(JsonObject card, params string[] texts)
        {
            var changed = (JsonObject)card.DeepClone();
            changed["pages"] = new JsonArray(new JsonObject { ["id"] = "one", ["lines"] = new JsonArray([.. texts.Select(t => (JsonNode)new JsonObject { ["text"] = t })]) });
            return new CardEdit(changed, null, "Lines");
        }
        Assert.Null(project.EditCard(370, c => With(c, "Go on.", "Go home.")));
        Assert.Null(project.EditCard(370, c => With(c, "Walk on.", "Go home.")));
        project.Save();
        ByHand(project, "Walk on.", "Ride on.");
        project.TakeFromDisk();
        Assert.Empty(project.AskedAbout);
        project.Undo();
        // (one step or none is left of the two: in neither the line stands there twice, nor as it was before it was changed by hand)
        Assert.Equal(["Ride on.", "Go home."], Lines());
    });

    [Fact]
    public void ACardChangedByHandStaysAsItWasTyped() => OnMod(project =>
    {
        Fill(project);
        var title = (string)((JsonObject)Read(project)["cards"]![1]!)["title"]!;
        var root = Read(project);
        root["cards"]![0]!["note"] = "typed";
        ((JsonArray)root["cards"]!).Add(CardEdits.NewCard(372, CardWords.TravelMap));
        File.WriteAllText(FileOf(project), root.ToJsonString());
        Assert.Null(project.EditCard(370, c => CardEdits.SetTitle(c, "The old mill")));
        var (taken, asked) = project.TakeFromDisk();
        Assert.Empty(asked);
        Assert.Equal(2, taken.Count);
        Assert.StartsWith("card 370", taken[0], StringComparison.Ordinal);
        Assert.Equal([370, 371, 372], project.ModCardList.Select(c => c.Number));
        project.Save();
        var cards = (JsonArray)Read(project)["cards"]!;
        Assert.Equal(("typed", "The old mill", title), ((string)cards[0]!["note"]!, (string)cards[0]!["title"]!, (string)cards[1]!["title"]!));
        Assert.Equal(3, cards.Count);

        // taken out by hand: gone here too, and its number is not given to another card
        ((JsonArray)(root = Read(project))["cards"]!).RemoveAt(2);
        File.WriteAllText(FileOf(project), root.ToJsonString());
        project.TakeFromDisk();
        Assert.Equal([370, 371], project.ModCardList.Select(c => c.Number));
        Assert.Contains("372", project.UsedBefore(UsedIds.Cards));
        Assert.False(project.Dirty);
    });

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void WhatWasChangedInBothPlacesIsAskedAbout(bool mine) => OnMod(project =>
    {
        Fill(project);
        SetWord(project, "quests", 0, "note", "here");
        SetWord(project, "quests", 1, "note", "here too");
        var root = Read(project);
        root["quests"]!["one-a"]!["note"] = "by hand";
        root["places"]!["one-a"]!["note"] = "by hand";
        File.WriteAllText(FileOf(project), root.ToJsonString());
        var before = File.ReadAllText(FileOf(project));
        Assert.Contains("Choose above the page", Assert.Throws<InvalidDataException>(project.Save).Message, StringComparison.Ordinal);
        Assert.Equal(before, File.ReadAllText(FileOf(project)));
        Assert.Equal(["the quest \"one-a\""], project.AskedAbout);
        project.Settle(mine);
        Assert.Empty(project.AskedAbout);
        project.Save();
        var saved = Read(project);
        Assert.Equal(mine ? "here" : "by hand", Word(saved, "quests", 0, "note"));
        Assert.Equal("here too", Word(saved, "quests", 1, "note"));
        Assert.Equal("by hand", Word(saved, "places", 0, "note"));
    });

    [Fact]
    public void AnUndoOfWhatWasChangedHereAnswersTheQuestion() => OnMod(project =>
    {
        Fill(project);
        SetWord(project, "quests", 0, "note", "here");
        var root = Read(project);
        root["quests"]!["one-a"]!["note"] = "by hand";
        File.WriteAllText(FileOf(project), root.ToJsonString());
        Assert.Single(project.TakeFromDisk().Asked);
        project.Undo();
        Assert.Empty(project.AskedAbout);
        Assert.Equal("by hand", Word(project.Story, "quests", 0, "note"));
        Assert.False(project.Dirty);
    });

    // a mod with nothing in it, and one thing of a part made in the Workshop
    private static void MakeHere(RecordsProject project, string key, string id, string note) => Assert.Null(project.EditStory(story =>
    {
        var changed = (JsonObject)story.DeepClone();
        PutThing(changed, key, id, note);
        return new StoryEdit(changed, null, $"New {id} of {key}");
    }));

    private static void PutThing(JsonObject root, string key, string id, string note)
    {
        if (key is "quests" or "places")
        {
            root[key] ??= new JsonObject();
            root[key]![id] = new JsonObject { ["note"] = note };
            return;
        }
        root[key] ??= new JsonArray();
        root[key]!.AsArray().Add(key == "mapEvents" ? new JsonObject { ["id"] = id, ["note"] = note } : new JsonObject { ["note"] = note });
    }

    private static void MakeByHand(RecordsProject project, string key, string id, string note)
    {
        var root = Read(project);
        PutThing(root, key, id, note);
        File.WriteAllText(FileOf(project), root.ToJsonString());
    }

    // what a later Save, of something else, leaves of a part
    private static string SavedPart(RecordsProject project, string key)
    {
        project.MoveBox(370, "page:one", 10, 20);
        Assert.Null(project.AddCard(CardEdits.NewCard(390, CardWords.TravelMap), "New card"));
        project.Save();
        return Read(project)[key]?.ToJsonString() ?? "";
    }

    [Theory]
    [InlineData("quests")]
    [InlineData("places")]
    [InlineData("mapEvents")]
    [InlineData("encounters")]
    public void AnUndoOfTheFirstThingOfAPartLeavesTheOneMadeByHand(string key) => OnMod(project =>
    {
        // the part was not in the mod before, neither here nor there
        MakeHere(project, key, "mine", "made here");
        MakeByHand(project, key, "theirs", "by hand");
        project.TakeFromDisk();
        Assert.Empty(project.AskedAbout);
        Assert.NotNull(project.Undo());
        Assert.Contains("by hand", project.Story.ToJsonString(), StringComparison.Ordinal);
        Assert.DoesNotContain("made here", project.Story.ToJsonString(), StringComparison.Ordinal);
        Assert.False(project.Dirty);
        Assert.Contains("by hand", SavedPart(project, key), StringComparison.Ordinal);
    });

    [Theory]
    [InlineData("quests")]
    [InlineData("mapEvents")]
    public void AnUndoOfAThingMadeInBothPlacesComesToTheOneMadeByHand(string key) => OnMod(project =>
    {
        MakeHere(project, key, "same", "made here");
        MakeByHand(project, key, "same", "by hand");
        project.TakeFromDisk();
        Assert.Single(project.AskedAbout);
        Assert.NotNull(project.Undo());
        Assert.Empty(project.AskedAbout);
        Assert.Single(project.TakenByStep);
        Assert.False(project.Dirty);
        Assert.Contains("by hand", SavedPart(project, key), StringComparison.Ordinal);
    });

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AnUndoOfACardMadeInBothPlacesComesToTheOneMadeByHand(bool settled) => OnMod(project =>
    {
        Assert.Null(project.AddCard(CardEdits.NewCard(370, CardWords.TravelMap), "New card"));
        Assert.Null(project.EditCard(370, c => CardEdits.SetTitle(c, "Made here")));
        var root = Read(project);
        var card = CardEdits.NewCard(370, CardWords.TravelMap);
        card["title"] = "By hand";
        root["cards"] = new JsonArray(card);
        File.WriteAllText(FileOf(project), root.ToJsonString());
        project.TakeFromDisk();
        Assert.Single(project.AskedAbout);
        if (settled)
        {
            project.Settle(mine: true);
        }
        while (project.Undo() is not null)
        {
        }
        Assert.Empty(project.AskedAbout);
        Assert.Equal("By hand", ModCard.Of(Assert.Single(project.CardJson)).Title);
        Assert.False(project.Dirty);
    });

    [Fact]
    public void ACardMadeHereAndChangedByHandDoesNotGoWithTheUndo() => OnMod(project =>
    {
        Assert.Null(project.AddCard(CardEdits.NewCard(370, CardWords.TravelMap), "New card"));
        project.Save();
        var root = Read(project);
        root["cards"]![0]!["title"] = "By hand";
        File.WriteAllText(FileOf(project), root.ToJsonString());
        project.TakeFromDisk();
        project.Undo();
        Assert.Equal("By hand", ModCard.Of(Assert.Single(project.CardJson)).Title);
    });

    [Fact]
    public void ACardTakenOutByHandAndKeptHereIsOneChange() => OnMod(project =>
    {
        Fill(project);
        for (var number = 372; number < 376; number++)
        {
            Assert.Null(project.AddCard(CardEdits.NewCard(number, CardWords.TravelMap), "New card"));
        }
        project.Save();
        Assert.Null(project.EditCard(370, c => CardEdits.SetTitle(c, "Made here")));
        var root = Read(project);
        root["cards"]!.AsArray().RemoveAt(0);
        File.WriteAllText(FileOf(project), root.ToJsonString());
        project.TakeFromDisk();
        Assert.Single(project.AskedAbout);
        project.Settle(mine: true);
        Assert.Equal(1, project.UnsavedChanges);
    });

    [Fact]
    public void AListReadAgainIsNamedWithoutTwoSides() => OnMod(project =>
    {
        Fill(project);
        // two of one number: the list can only be taken whole, and nothing was changed here
        var root = Read(project);
        root["cards"]!.AsArray().Add(CardEdits.NewCard(370, CardWords.TravelMap));
        File.WriteAllText(FileOf(project), root.ToJsonString());
        Assert.Equal("the list of the cards", Assert.Single(project.TakeFromDisk().Taken));
    });

    [Theory]
    [InlineData("0")]
    [InlineData("[]")]
    public void AModJsonThatHoldsNoModIsSaid(string text) => OnMod(project =>
    {
        Fill(project);
        Assert.Null(project.EditCard(370, c => CardEdits.SetTitle(c, "Made here")));
        File.WriteAllText(FileOf(project), text);
        var refused = Assert.Throws<InvalidDataException>(project.Save);
        Assert.Contains("holds no mod", refused.Message, StringComparison.Ordinal);
        Assert.Equal(text, File.ReadAllText(FileOf(project)));
    });

    [Fact]
    public void ACardMadeAlikeInBothPlacesStaysAfterAnUndo() => OnMod(project =>
    {
        Assert.Null(project.AddCard(CardEdits.NewCard(370, CardWords.TravelMap), "New card"));
        var root = Read(project);
        root["cards"] = new JsonArray(CardEdits.NewCard(370, CardWords.TravelMap));
        File.WriteAllText(FileOf(project), root.ToJsonString());
        project.TakeFromDisk();
        project.Undo();
        Assert.Single(project.CardJson);
        Assert.False(project.Dirty);
    });

    [Fact]
    public void TheFirstBoxPlacedByHandIsTaken() => OnMod(project =>
    {
        Assert.Null(project.AddCard(CardEdits.NewCard(370, CardWords.TravelMap), "New card"));
        Assert.Null(project.AddCard(CardEdits.NewCard(371, CardWords.TravelMap), "New card"));
        project.MoveBox(370, "page:one", 10, 20);
        File.WriteAllText(FileOf(project, EditorLayout.FileName), """{"cards":{"371":{"page:one":[30,40]}}}""");
        project.TakeFromDisk();
        project.Undo();
        Assert.Contains("[30,40]", project.Layout.ToJsonString(), StringComparison.Ordinal);
        Assert.DoesNotContain("[10,20]", project.Layout.ToJsonString(), StringComparison.Ordinal);
    });

    [Fact]
    public void AnUndoOverWordsWrittenByHandSaysSo()
    {
        OnMod(project =>
        {
            Fill(project);
            Assert.Null(project.EditCard(370, c => CardEdits.SetTitle(c, "Made here")));
            var root = Read(project);
            root["cards"]![0]!["title"] = "By hand";
            File.WriteAllText(FileOf(project), root.ToJsonString());
            project.TakeFromDisk();
            project.Undo();
            Assert.Equal("card 370", Assert.Single(project.TakenByStep));
            // an Undo with nothing of that says nothing of it
            project.Undo();
            Assert.Empty(project.TakenByStep);
        });
    }

    [Fact]
    public void ARecordFileChangedByHandStaysAsItWasTyped() => OnMod(project =>
    {
        const string Items = "records/items.json";
        var item = RecordCatalogue.Kind("item")!;
        long? Weight(int index) => project.Value(item, index, item.Field("weight")!);
        Assert.Null(project.Set(item, 20, item.Field("weight")!, 7));
        Assert.Null(project.Set(item, 21, item.Field("weight")!, 8));
        project.Save();
        Assert.Contains("7", File.ReadAllText(FileOf(project, Items)), StringComparison.Ordinal);

        // one by hand, another here
        ByHand(project, "\"weight\": 7", "\"weight\": 17", Items);
        Assert.Null(project.Set(item, 21, item.Field("weight")!, 18));
        project.Save();
        Assert.Equal((17, 18), (Weight(20), Weight(21)));
        var again = RecordsProject.Open(project.Folder, project.Game);
        Assert.Equal((17L, 18L), (again.Value(item, 20, item.Field("weight")!), again.Value(item, 21, item.Field("weight")!)));

        // the same one in both places
        ByHand(project, "\"weight\": 17", "\"weight\": 27", Items);
        Assert.Null(project.Set(item, 20, item.Field("weight")!, 37));
        Assert.Throws<InvalidDataException>(project.Save);
        Assert.Contains("weight", Assert.Single(project.AskedAbout), StringComparison.OrdinalIgnoreCase);
        project.Settle(mine: false);
        Assert.Equal(27, Weight(20));

        // with a mistake it is not read, and not written over in silence
        ByHand(project, "\"weight\": 27", "\"weight\": 2700", Items);
        Assert.Null(project.Set(item, 21, item.Field("weight")!, 28));
        Assert.Throws<InvalidDataException>(project.Save);
        Assert.Contains("2700", File.ReadAllText(FileOf(project, Items)), StringComparison.Ordinal);
        ByHand(project, "\"weight\": 2700", "\"weight\": 47", Items);
        project.Save();
        Assert.Equal((47, 28), (Weight(20), Weight(21)));

        // a Save with nothing of its kind changed here leaves the mistake to its author
        ByHand(project, "\"weight\": 47", "\"weight\": 4700", Items);
        project.Save();
        Assert.Contains("4700", File.ReadAllText(FileOf(project, Items)), StringComparison.Ordinal);

        // unless it is to go
        Assert.Null(project.Set(item, 21, item.Field("weight")!, 38));
        Assert.Contains("which has a mistake now", Assert.Single(project.AskedAbout), StringComparison.Ordinal);
        project.Settle(mine: true);
        project.Save();
        Assert.Equal((47, 38), (Weight(20), Weight(21)));
        Assert.DoesNotContain("4700", File.ReadAllText(FileOf(project, Items)), StringComparison.Ordinal);
    });

    internal static void Rewrite(RecordsProject project, Action<JsonObject> change)
    {
        var root = Read(project);
        change(root);
        File.WriteAllText(FileOf(project), root.ToJsonString());
    }

    private static string Other(JsonNode? thing) => (string)thing!["other"]!;

    // the encounters have no names: one changed here and by hand makes the whole list a question
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AQuestionAboutAWholeListStaysWhateverIsChangedByHandAfterIt(bool mine) => OnMod(project =>
    {
        Fill(project);
        SetWord(project, "encounters", 0, "note", "here");
        Rewrite(project, r => r["encounters"]![0]!["note"] = "by hand");
        Assert.StartsWith("the encounters on the road (yours: ", Assert.Single(project.TakeFromDisk().Asked), StringComparison.Ordinal);
        Rewrite(project, r => r["encounters"]![1]!["note"] = "by hand too");
        project.TakeFromDisk();
        Assert.StartsWith("the encounters on the road", Assert.Single(project.AskedAbout), StringComparison.Ordinal);
        Assert.Throws<InvalidDataException>(project.Save);
        Assert.Equal("by hand", Word(Read(project), "encounters", 0, "note"));
        project.Settle(mine);
        project.Save();
        Assert.Equal(mine ? ("here", "first") : ("by hand", "by hand too"), (Word(Read(project), "encounters", 0, "note"), Word(Read(project), "encounters", 1, "note")));
    });

    [Fact]
    public void AnotherBranchAndBackLeavesNothingToAskAndTheUndoWhole() => OnMod(project =>
    {
        Fill(project);
        SetWord(project, "quests", 0, "note", "here");
        var first = File.ReadAllText(FileOf(project));
        Rewrite(project, r => r["quests"]!["one-a"]!["note"] = "on the branch");
        Assert.Single(project.TakeFromDisk().Asked);
        File.WriteAllText(FileOf(project), first);
        project.TakeFromDisk();
        Assert.Empty(project.AskedAbout);
        // an Undo goes to what the file says, not to what the branch said
        project.Undo();
        Assert.Equal("first", Word(project.Story, "quests", 0, "note"));
        Assert.False(project.Dirty);
    });

    [Fact]
    public void TheCardsInAnotherOrderAreStillAskedAboutOneByOne() => OnMod(project =>
    {
        Fill(project);
        Assert.Null(project.AddCard(CardEdits.NewCard(372, CardWords.TravelMap), "New card"));
        project.Save();
        Assert.Null(project.EditCard(370, c => CardEdits.SetTitle(c, "Mine")));
        Assert.Null(project.EditCard(371, c => CardEdits.SetTitle(c, "Mine too")));
        Rewrite(project, r =>
        {
            var cards = (JsonArray)r["cards"]!;
            cards[1]!["title"] = "By hand";
            var last = cards[2];
            cards.RemoveAt(2);
            cards.Insert(0, last);
        });
        var (taken, asked) = project.TakeFromDisk();
        Assert.Equal(["the order of the cards"], taken);
        Assert.StartsWith("card 371", Assert.Single(asked), StringComparison.Ordinal);
        Assert.Equal([372, 370, 371], project.ModCardList.Select(c => c.Number));
        project.Settle(mine: false);
        Assert.Equal([null, "Mine", "By hand"], project.ModCardList.Select(c => c.Title));
        project.Save();
        Assert.True(project.SavedFilesMatch());
    });

    [Fact]
    public void AListThatCanOnlyBeTakenWholeNamesWhatGoes() => OnMod(project =>
    {
        Fill(project);
        Assert.Null(project.EditCard(371, c => CardEdits.SetTitle(c, "Mine")));
        // two cards of one number by hand: which is which cannot be told
        Rewrite(project, r => ((JsonArray)r["cards"]!).Add(CardEdits.NewCard(370, CardWords.TravelMap)));
        var words = Assert.Single(project.TakeFromDisk().Asked);
        Assert.StartsWith("the list of the cards (yours: card 371, \"Mine\"; the files': card 370", words, StringComparison.Ordinal);
    });

    [Fact]
    public void AnEmptyNameTypedByHandIsReadLikeAnother() => OnMod(project =>
    {
        Fill(project);
        foreach (var key in StoryWays.Keys)
        {
            Rewrite(project, r =>
            {
                if (r[key] is JsonObject things)
                {
                    things[""] = new JsonObject { ["note"] = "no name" };
                }
                else
                {
                    ((JsonArray)r[key]!).Add(new JsonObject { ["id"] = "", ["number"] = "", [""] = 1 });
                }
            });
            Assert.NotEmpty(project.TakeFromDisk().Taken);
        }
        Rewrite(project, r => r["cards"]![0]![""] = "x");
        Assert.NotEmpty(project.TakeFromDisk().Taken);
        SetWord(project, "quests", 0, "note", "here");
        project.Save();
        Assert.Equal("no name", (string?)Read(project)["places"]![""]!["note"]);
    });

    [Fact]
    public void ARecordFileKeepsItsAuthorsCommentsAndLayout() => OnMod(project =>
    {
        const string Items = "records/items.json";
        var item = RecordCatalogue.Kind("item")!;
        Directory.CreateDirectory(Path.Combine(project.Folder, "records"));
        File.WriteAllText(FileOf(project, Items), "// my items\n{\n    // the heavy one\n    \"item:20\": { \"weight\": 7 },\n\n    \"item:21\": { \"weight\": 8 } // light\n}\n");
        var mod = RecordsProject.Open(project.Folder, project.Game);
        Assert.Empty(mod.OpenFindings);
        Assert.Null(mod.Set(item, 21, item.Field("weight")!, 9));
        mod.Save();
        Assert.Equal("// my items\n{\n    // the heavy one\n    \"item:20\": { \"weight\": 7 },\n\n    \"item:21\": { \"weight\": 9 } // light\n}\n", File.ReadAllText(FileOf(project, Items)));
        // one more, and one taken out: the rest stays as it was
        Assert.Null(mod.Set(item, 22, item.Field("weight")!, 5));
        mod.Undo();
        mod.Undo();
        Assert.Null(mod.Set(item, 22, item.Field("weight")!, 5));
        mod.Save();
        var text = File.ReadAllText(FileOf(project, Items));
        Assert.Contains("    // the heavy one\n    \"item:20\": { \"weight\": 7 },", text, StringComparison.Ordinal);
        Assert.Contains("\"weight\": 8 }", text, StringComparison.Ordinal);
        Assert.True(mod.SavedFilesMatch());
    });

    /// <summary>
    /// A file the Workshop wrote is written by it again, in its own order; one its author laid out in his way keeps that, comments or not.
    /// </summary>
    [Fact]
    public void ARecordFileIsWrittenAsBeforeUnlessItsAuthorWroteInIt() => OnMod(project =>
    {
        const string Items = "records/items.json";
        var item = RecordCatalogue.Kind("item")!;
        string Said() => File.ReadAllText(FileOf(project, Items));
        // the same steps in a new file and in one written long before: letter for letter the same
        Assert.Null(project.Set(item, 24, item.Field("weight")!, 4));
        Assert.Null(project.Set(item, 20, item.Field("weight")!, 7));
        project.Save();
        var both = Said();
        var other = RecordsProject.Create(Path.Combine(Path.GetDirectoryName(project.Folder)!, "my-other"), "Other", project.Game);
        Assert.Null(other.Set(item, 24, item.Field("weight")!, 4));
        other.Save();
        Assert.Null(other.Set(item, 20, item.Field("weight")!, 7));
        other.Save();
        Assert.Equal(both, File.ReadAllText(FileOf(other, Items)));

        // a layout of the author's own
        File.WriteAllText(FileOf(project, Items), "{ \"item:24\": { \"weight\": 4 },\n  \"item:20\": { \"weight\": 7 } }\n");
        Assert.Null(project.Set(item, 24, item.Field("weight")!, 5));
        project.Save();
        Assert.Equal("{ \"item:24\": { \"weight\": 5 },\n  \"item:20\": { \"weight\": 7 } }\n", Said());
    });

    [Fact]
    public void ARecordTakenOutComesBackWithItsCommentsOnAnUndo() => OnMod(project =>
    {
        const string Items = "records/items.json";
        const string Whole = "{\n  // the light one\n  \"item:20\": { \"weight\": 7 }, // of straw\n\n  // how heavy things are\n\n"
            + "  // the heavy one\n  \"item:21\": { \"weight\": 9 } // of lead\n}\n";
        var item = RecordCatalogue.Kind("item")!;
        Directory.CreateDirectory(Path.Combine(project.Folder, "records"));
        File.WriteAllText(FileOf(project, Items), Whole);
        var mod = RecordsProject.Open(project.Folder, project.Game);
        Assert.Null(mod.Set(item, 21, item.Field("weight")!, null));
        mod.Save();
        Assert.Equal("{\n  // the light one\n  \"item:20\": { \"weight\": 7 } // of straw\n\n  // how heavy things are\n\n}\n", File.ReadAllText(FileOf(project, Items)));
        mod.Undo();
        mod.Save();
        // (behind the last record there is, as every new one: the comment that is nobody's stays where it is)
        Assert.Equal("{\n  // the light one\n  \"item:20\": { \"weight\": 7 }, // of straw\n  // the heavy one\n  \"item:21\": { \"weight\": 9 } // of lead\n\n"
            + "  // how heavy things are\n\n}\n", File.ReadAllText(FileOf(project, Items)));
    });

    /// <summary>A mod.json that cannot be read stops a Save with a sentence, not with what the JSON reader says.</summary>
    [Theory]
    [InlineData("", "mod.json is empty, so it cannot be written into")]
    [InlineData("{\n  \"a\": 1\n  \"b\": 2\n}", "mod.json has a mistake in line 3 or just above it")]
    [InlineData("[]", "mod.json holds no mod")]
    public void AModJsonThatCannotBeReadIsSaidInASentence(string text, string words) => OnMod(project =>
    {
        File.WriteAllText(FileOf(project), text);
        var mod = RecordsProject.Open(project.Folder, project.Game);
        Assert.Null(mod.EditStory(_ => new StoryEdit(new JsonObject { ["places"] = new JsonObject { ["a"] = new JsonObject() } }, null, "A place")));
        var why = Assert.Throws<InvalidDataException>(mod.Save).Message;
        Assert.StartsWith(words, why, StringComparison.Ordinal);
        Assert.DoesNotContain("BytePosition", why, StringComparison.Ordinal);
        Assert.Equal(text, File.ReadAllText(FileOf(project)));
    });

    [Fact]
    public void ARecordFileBrokenWhenTheModIsOpenedIsNotWrittenOver() => OnMod(project =>
    {
        const string Items = "records/items.json";
        var item = RecordCatalogue.Kind("item")!;
        Assert.Null(project.Set(item, 20, item.Field("weight")!, 7));
        project.Save();
        ByHand(project, "\"weight\": 7", "\"weight\": 7,,", Items);
        var broken = File.ReadAllText(FileOf(project, Items));
        var again = RecordsProject.Open(project.Folder, project.Game);
        Assert.NotEmpty(again.OpenFindings);
        Assert.Empty(again.AskedAbout);
        SetPlace(again);
        again.Save();
        Assert.Equal(broken, File.ReadAllText(FileOf(project, Items)));
        // something of its kind changed here: asked
        Assert.Null(again.Set(item, 21, item.Field("weight")!, 9));
        Assert.Contains("which has a mistake now", Assert.Single(again.AskedAbout), StringComparison.Ordinal);
        Assert.Throws<InvalidDataException>(again.Save);
        Assert.Equal(broken, File.ReadAllText(FileOf(project, Items)));
        again.Settle(mine: true);
        again.Save();
        Assert.True(again.SavedFilesMatch());

        static void SetPlace(RecordsProject mod) => Assert.Null(mod.EditStory(_ => new StoryEdit(new JsonObject { ["places"] = new JsonObject { ["a"] = new JsonObject() } }, null, "A place")));
    });

    [Fact]
    public void WhatIsNoCardAmongTheCardsStays() => OnMod(project =>
    {
        Fill(project);
        Rewrite(project, r =>
        {
            var cards = (JsonArray)r["cards"]!;
            cards.Insert(1, "a word of the author");
            cards.Insert(2, 7);
            cards.Add(null);
        });
        project.TakeFromDisk();
        Assert.Null(project.EditCard(370, c => CardEdits.SetTitle(c, "Mine")));
        Assert.Null(project.AddCard(CardEdits.NewCard(372, CardWords.TravelMap), "New card"));
        project.Save();
        var saved = (JsonArray)Read(project)["cards"]!;
        Assert.Equal(["370", "\"a word of the author\"", "7", "371", "", "372"], saved.Select(c => c is JsonObject o ? o["number"]!.ToJsonString() : c?.ToJsonString() ?? ""));

        // no list at all: left as it is while there is no card to write
        Rewrite(project, r => r["cards"] = new JsonObject());
        SetWord(project, "quests", 0, "note", "here");
        project.Save();
        Assert.IsType<JsonObject>(Read(project)["cards"]);
        // and one with words in it is not written over
        Rewrite(project, r => r["cards"] = new JsonObject { ["370"] = "words" });
        Assert.Null(project.AddCard(CardEdits.NewCard(373, CardWords.TravelMap), "New card"));
        Assert.Contains("is not a list", Assert.Throws<InvalidDataException>(project.Save).Message, StringComparison.Ordinal);
        Assert.Contains("words", File.ReadAllText(FileOf(project)), StringComparison.Ordinal);
    });

    [Fact]
    public void BoxesMovedInAnotherBranchStay() => OnMod(project =>
    {
        Fill(project);
        project.MoveBox(370, "page:one", 10, 20);
        project.Save();
        ByHand(project, "\"page:one\"", "\"page:two\": [ 7, 8 ], \"page:one\"", EditorLayout.FileName);
        project.MoveBox(370, "page:one", 30, 40);
        project.MoveBox(371, "page:one", 50, 60);
        project.Save();
        var boxes = EditorLayout.Positions(EditorLayout.Read(project.Folder), 370);
        Assert.Equal(((30, 40), (7, 8)), (boxes["page:one"], boxes["page:two"]));
        // the same box in both: what is here stays, and nothing is asked
        ByHand(project, "\"page:two\"", "\"page:three\": [ 1, 1 ], \"page:two\"", EditorLayout.FileName);
        project.MoveBox(370, "page:three", 2, 2);
        project.TakeFromDisk();
        Assert.Empty(project.AskedAbout);
        project.Save();
        Assert.Equal((2, 2), EditorLayout.Positions(EditorLayout.Read(project.Folder), 370)["page:three"]);
    });

    [Fact]
    public void WhereATownStandsIsNeverMadeOfTwo() => OnMod(project =>
    {
        Fill(project);
        void At(JsonObject story, int column, int row) => story["places"]!["one-a"]!["at"] = new JsonArray(column, row);
        Rewrite(project, r => At(r, 12, 40));
        project.TakeFromDisk();
        Assert.Null(project.EditStory(s =>
        {
            var changed = (JsonObject)s.DeepClone();
            At(changed, 13, 40);
            return new StoryEdit(changed, null, "Moved");
        }));
        Rewrite(project, r => At(r, 12, 41));
        Assert.Single(project.TakeFromDisk().Asked);
    });

    [Fact]
    public void AStepAlreadyWrittenStaysWhenTheSaveEndsAtModJson() => OnMod(project =>
    {
        var item = RecordCatalogue.Kind("item")!;
        Fill(project);
        Assert.Null(project.Set(item, 20, item.Field("weight")!, 7));
        SetWord(project, "quests", 0, "note", "here");
        using (new FileStream(FileOf(project), FileMode.Open, FileAccess.Read, FileShare.Read))
        {
            Assert.ThrowsAny<IOException>(project.Save);
        }
        Assert.Contains("7", File.ReadAllText(FileOf(project, "records/items.json")), StringComparison.Ordinal);
        Assert.Empty(project.TakeFromDisk().Taken);
        Assert.Equal("note of quests", project.Undo());
        Assert.StartsWith("Weight", project.Undo(), StringComparison.Ordinal);
        project.Save();
        Assert.DoesNotContain("\"weight\": 7", File.ReadAllText(FileOf(project, "records/items.json")), StringComparison.Ordinal);
    });

    [Fact]
    public void WhatIsWrittenRightAfterTheSaveIsSeenToo() => OnMod(project =>
    {
        const string Items = "records/items.json";
        var item = RecordCatalogue.Kind("item")!;
        Fill(project);
        Assert.Null(project.Set(item, 20, item.Field("weight")!, 7));
        SetWord(project, "quests", 0, "note", "here");
        project.FileWritten = file =>
        {
            if (file == Items)
            {
                ByHand(project, "\"weight\": 7", "\"weight\": 17", Items);
            }
            else if (file == "mod.json")
            {
                project.FileWritten = null;
                Rewrite(project, r => r["quests"]!["one-b"]!["note"] = "by hand");
            }
        };
        project.Save();
        Assert.True(project.FilesChanged);
        Assert.Equal(2, project.TakeFromDisk().Taken.Count);
        Assert.Equal(17, project.Value(item, 20, item.Field("weight")!));
        Assert.Equal("by hand", Word(project.Story, "quests", 1, "note"));
        Assert.False(project.Dirty);
    });

    [Fact]
    public void ANameTwiceInModJsonIsSaidAtTheSave() => OnMod(project =>
    {
        Fill(project);
        SetWord(project, "quests", 0, "note", "here");
        ByHand(project, "\"quests\"", "\"places\": {}, \"quests\"");
        var before = File.ReadAllText(FileOf(project));
        Assert.Contains("twice between the same braces", Assert.Throws<InvalidDataException>(project.Save).Message, StringComparison.Ordinal);
        Assert.Equal(before, File.ReadAllText(FileOf(project)));
        // with nothing to save, it is said when the mod is packed
        var opened = RecordsProject.Open(project.Folder, project.Game);
        Assert.Empty(opened.ModCardList);
        Assert.False(opened.Dirty);
        var (zip, findings) = opened.Pack(Path.Combine(project.Folder, "packed"));
        Assert.Null(zip);
        Assert.Contains(findings, f => f.ToString().Contains("mod.json", StringComparison.Ordinal));
    });

    // hundreds of steps of the undo, and a branch that changes every card
    [Fact]
    public void AReturnIsQuickAfterHundredsOfSteps() => OnMod(project =>
    {
        Fill(project);
        for (var number = 372; number < 410; number++)
        {
            Assert.Null(project.AddCard(CardEdits.NewCard(number, CardWords.TravelMap), "New card"));
        }
        project.Save();
        for (var i = 0; i < 400; i++)
        {
            Assert.Null(project.EditCard(370 + i % 40, c => CardEdits.SetTitle(c, $"Title {i}")));
            SetWord(project, "quests", 0, "note", $"note {i}");
        }
        project.Save();
        for (var round = 0; round < 2; round++)
        {
            Rewrite(project, r =>
            {
                foreach (var card in (JsonArray)r["cards"]!)
                {
                    card!["note"] = $"by hand {round}";
                }
                r["quests"]!["one-b"]!["note"] = $"by hand {round}";
            });
            Assert.Equal(41, project.TakeFromDisk().Taken.Count);
            // 800 steps with 40 cards each: every card and story is copied once as each step changed it, and not once more for every step.
            // (counted, not timed: another program may keep the machine busy just now)
            Assert.InRange(project.CopiesMade, 800, 1000);
        }
        Assert.True(project.UndoSteps.Count >= 800);
    });

    [Fact]
    public void AModJsonHalfWrittenIsReadLater() => OnMod(project =>
    {
        Fill(project);
        var good = File.ReadAllText(FileOf(project));
        File.WriteAllText(FileOf(project), good[..(good.Length / 2)]);
        Assert.Empty(project.TakeFromDisk().Taken);
        Assert.Equal(2, project.ModCardList.Count);
        var root = (JsonObject)KeptJson.Parse(good)!;
        root["places"]!["one-b"]!["note"] = "by hand";
        File.WriteAllText(FileOf(project), root.ToJsonString());
        Assert.Equal(["the new place \"one-b\""], project.TakeFromDisk().Taken);
    });

    [Fact]
    public void TheMarkAtTheStartOfModJsonStaysWhenItsKindsAreWritten() => OnMod(project =>
    {
        var text = File.ReadAllText(FileOf(project));
        File.WriteAllText(FileOf(project), text, new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));
        Directory.CreateDirectory(Path.Combine(project.Folder, "pictures"));
        File.WriteAllBytes(Path.Combine(project.Folder, "pictures", "a.png"), [1, 2, 3]);
        Assert.Equal(["pictures"], ModManifestKinds.Sync(project.Folder));
        Assert.True(File.ReadAllBytes(FileOf(project)).AsSpan().StartsWith(Encoding.UTF8.Preamble));
        Assert.False(File.ReadAllBytes(FileOf(project)).AsSpan(3).StartsWith(Encoding.UTF8.Preamble));
    });

    [Fact]
    public void TheModsOwnWordsTypedByHandAreNotWrittenOver()
    {
        var shown = new ModManifestAbout.About("My mod", "1.0.0", "Words", ["Anna"], "");
        // another value typed in the form, one changed in the file: both go in
        var (written, asked, _) = ModManifestAbout.Beside(shown, shown with { Version = "1.1.0" }, shown with { Authors = ["Anna", "Ben"] });
        Assert.Null(asked);
        Assert.Equal(("1.1.0", "Anna, Ben"), (written.Version, string.Join(", ", written.Authors)));
        // the same one in both: asked, and pressed again the form's is written
        (_, asked, var known) = ModManifestAbout.Beside(shown, shown with { Name = "Mine" }, shown with { Name = "Theirs" });
        Assert.Contains("the name (now \"Theirs\")", asked, StringComparison.Ordinal);
        (written, asked, _) = ModManifestAbout.Beside(known, shown with { Name = "Mine" }, shown with { Name = "Theirs" });
        Assert.Null(asked);
        Assert.Equal("Mine", written.Name);
    }
}

/// <summary>The same in the Workshop's window: seen on coming back to it, and asked in a bar above the page.</summary>
[Collection(WorkshopWindowTests.Collection)]
public sealed class OutsideChangesWindowTests
{
    [Fact]
    public Task ComingBackShowsWhatWasTypedAndAsksWhereItMust() => MapsPageTests.OnNewMod("dl-outside-window", (shell, _, _) =>
    {
        Assert.Null(shell.Records.AddNewPlace("Old Mill", "village"));
        Assert.Null(shell.Records.AddNewPlace("Far Farm", "village"));
        shell.Save();
        var file = Path.Combine(shell.Project!.Folder, "mod.json");
        void ByHand(string old, string now)
        {
            var text = File.ReadAllText(file);
            Assert.Contains(old, text, StringComparison.Ordinal);
            File.WriteAllText(file, text.Replace(old, now, StringComparison.Ordinal));
            shell.LookOutside();
            Dispatcher.UIThread.RunJobs();
        }

        ByHand("\"Old Mill\"", "\"New Mill\"");
        Assert.Contains("Read again: the new place", shell.StatusText, StringComparison.Ordinal);
        Assert.Equal("", shell.AskedWords);
        Assert.Contains(shell.Project.AddedPlaces, p => p.Name == "New Mill");
        Assert.False(shell.HasUnsavedChanges());

        // the same place in both: a bar with the choice, and Save writes nothing before it
        var id = shell.Project.AddedPlaces.First(p => p.Name == "Far Farm").Id;
        Assert.Null(shell.Project.EditStory(s =>
        {
            var changed = (JsonObject)s.DeepClone();
            ((JsonObject)changed["places"]!).Select(p => p.Value!).Single(p => (string)p["name"]! == "Far Farm")["name"] = "Near Farm";
            return new StoryEdit(changed, null, "Name");
        }));
        ByHand("\"Far Farm\"", "\"Small Farm\"");
        Assert.Contains("Nothing is saved until you choose", shell.AskedWords, StringComparison.Ordinal);
        shell.Save();
        Assert.Contains("\"Small Farm\"", File.ReadAllText(file), StringComparison.Ordinal);
        var keep = shell.GetLogicalDescendants().OfType<Button>().First(b => b.GetLogicalDescendants().OfType<TextBlock>().Any(t => t.Text == "Keep mine"));
        keep.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
        Dispatcher.UIThread.RunJobs();
        Assert.Equal("", shell.AskedWords);
        shell.Save();
        Assert.Contains("\"Near Farm\"", File.ReadAllText(file), StringComparison.Ordinal);
        Assert.Contains("\"New Mill\"", File.ReadAllText(file), StringComparison.Ordinal);
        Assert.Contains(shell.Project.AddedPlaces, p => p.Id == id && p.Name == "Near Farm");
        return Task.CompletedTask;
    });
}
