using System.Text.Json.Nodes;
using Darklands.Workshop.CardEditor;
using Darklands.Workshop.Text;

namespace Darklands.Workshop.Tests;

/// <summary>
/// The card editor's model (WORKSHOP-1 steps 1 and 2): mod.json written back with every untouched part as it was (byte for byte
/// with no change), a card read as pages with their ways out, its graph, and the edits of step 2 (texts, options, pages, where each
/// leads), each refused when it would leave a card the game refuses. The texts are this test's own.
/// </summary>
public sealed class CardEditorModelTests
{
    // a mod.json in the example mods' style: comments, a trailing comma, one-line pages and pages one key a line
    private const string Sample = """
        // a test mod, written by hand
        {
          "spec": 1,
          "id": "test-mod",
          "name": "Test mod",
          "version": "1.0.0",
          "engine": ">=1.3.0 <2.0.0",
          "kinds": ["cards"],
          "cards": [
            {
              // the first card: a well by the road
              "number": 370,
              "name": "$Well00",
              "savesAs": 12,
              "picture": 155,
              "pages": [
                // where the party has been before
                { "id": "start", "if": "state.seen", "next": "again", "otherwise": "well" },
                {
                  "id": "well",
                  "text": "A stone well stands by the road.\nWhat will you do?",
                  "options": [
                    { "text": "...drink from it.", "next": "drink" },
                    // only with money
                    { "text": "...throw in a coin.", "if": { "pfennigs": 1 }, "do": { "pfennigs": -1 }, "next": "coin" },
                    { "text": "...walk on.", "next": "previous" },
                  ]
                },
                { "id": "drink", "text": "The water is cold and clear.", "next": "previous" },
                { "id": "coin", "text": "The coin splashes far below.", "next": 12 },
                { "id": "again", "text": "The well again.", "next": "well" }
              ]
            },
            {
              "number": 371,
              "savesAs": 2,
              "pages": [ { "id": "only", "text": "Short.", "next": "previous" } ]
            }
          ]
        }
        """;

    [Fact]
    public void AWayIntoTheCityAsksTheHourOnOnePageForTheWholeCard()
    {
        var card = (JsonObject)KeptJson.Parse(Sample)!["cards"]![1]!.DeepClone();
        var once = CardEdits.LeadIntoTheCity(card, 0, null, "next").Card!;
        Assert.Equal("""{"id":"gate","if":"night","next":3,"otherwise":2}""", once["pages"]![1]!.ToJsonString());
        Assert.Equal("gate", once["pages"]![0]!["next"]!.ToString());
        // a second way uses the page there is; a page of that name with other work is left alone
        var two = CardEdits.LeadIntoTheCity(CardEdits.AddPageOf(once, "text").Card!, 2, null, "next").Card!;
        Assert.Equal(3, two["pages"]!.AsArray().Count);
        Assert.Equal("gate", two["pages"]![2]!["next"]!.ToString());
        once["pages"]![1]!["if"] = "state.seen";
        var other = CardEdits.LeadIntoTheCity(once, 0, null, "next").Card!;
        Assert.NotEqual("gate", other["pages"]![0]!["next"]!.ToString());
        Assert.Equal("night", other["pages"]![2]!["if"]!.ToString());
    }

    [Fact]
    public void AQuestsStartMovesFromAPageIntoEveryWayThatLeadsThere()
    {
        static JsonObject Card(string pages) => (JsonObject)JsonNode.Parse($$"""{ "number": 366, "savesAs": 2, "pages": [ {{pages}} ] }""")!;
        const string Told = """{ "id": "told", "text": "b", "do": [ { "groschen": 5, "startQuest": "q", "expires": { "days": 9 }, "entry": "e" }, { "journal": "q" } ], "next": 2 }""";
        var moved = CardEdits.StartQuestBefore(Card("""{ "id": "a", "text": "a", "options": [ { "text": "x", "next": "told" }, { "text": "y", "do": { "hours": 1 }, "next": "told" }, { "text": "z", "next": 2 } ] },"""
            + """{ "id": "mid", "text": "m", "do": [ { "startQuest": "q" } ], "next": "told" },""" + Told), 2, "q").Card!;
        const string Start = """{"startQuest":"q","expires":{"days":9},"entry":"e"}""";
        Assert.Equal(Start, moved["pages"]![0]!["options"]![0]!["do"]!.ToJsonString());
        Assert.Equal("""[{"hours":1},""" + Start + "]", moved["pages"]![0]!["options"]![1]!["do"]!.ToJsonString());
        Assert.Null(moved["pages"]![0]!["options"]![2]!["do"]);
        // a way that starts it already is left alone, and the page keeps its other effects
        Assert.Equal("""[{"startQuest":"q"}]""", moved["pages"]![1]!["do"]!.ToJsonString());
        Assert.Equal("""[{"groschen":5},{"journal":"q"}]""", moved["pages"]![2]!["do"]!.ToJsonString());
        // the page's only effect: its "do" goes
        const string Bare = """{ "id": "told", "text": "b", "do": { "startQuest": "q" }, "next": 2 }""";
        Assert.False(CardEdits.StartQuestBefore(Card("""{ "id": "a", "text": "a", "next": "told" },""" + Bare), 1, "q").Card!["pages"]![1]!.AsObject().ContainsKey("do"));

        // refused, with the reason, where the story would change
        string Why(string first) => CardEdits.StartQuestBefore(Card(first + "," + Bare), 1, "q").Refused!;
        Assert.Contains("only chooses where to go", Why("""{ "id": "a", "if": "night", "next": "told", "otherwise": 2 }"""), StringComparison.Ordinal);
        Assert.Contains("can also lead elsewhere", Why("""{ "id": "a", "text": "a", "options": [ { "text": "x", "test": { "skill": "Religion" }, "next": "told", "otherwise": 2 } ] }"""), StringComparison.Ordinal);
        Assert.Contains("Nothing in the card leads", Why("""{ "id": "a", "text": "a", "next": 2 }"""), StringComparison.Ordinal);
        Assert.Contains("no choice comes before it", CardEdits.StartQuestBefore(Card(Bare), 0, "q").Refused!, StringComparison.Ordinal);
        Assert.Contains("ends the quest", CardEdits.StartQuestBefore(Card("""{ "id": "a", "text": "a", "next": "told" }, { "id": "told", "text": "b", "do": [ { "endQuest": "q" }, { "startQuest": "q" } ], "next": 2 }"""), 1, "q").Refused!, StringComparison.Ordinal);
    }

    // ---- mod.json kept as written ----

    [Fact]
    public void AModJsonWrittenWithNoChangeIsTheSameFileByteForByte()
    {
        foreach (var text in ExampleManifests().Append(Sample).Append(Sample.ReplaceLineEndings("\r\n")))
        {
            Assert.Equal(text, KeptJson.Write(text, KeptJson.Parse(text)));
            // even with every card read and put back as a copy (what Save does)
            var root = (JsonObject)KeptJson.Parse(text)!;
            if (root["cards"] is JsonArray cards)
            {
                root["cards"] = new JsonArray([.. cards.Select(c => c!.DeepClone())]);
            }
            Assert.Equal(text, KeptJson.Write(text, root));
        }
    }

    [Fact]
    public void ModCardsSavedWithNoChangeLeaveTheFileAsItWas()
    {
        foreach (var example in ExampleFolders())
        {
            var folder = CopyOf(example);
            try
            {
                var path = Path.Combine(folder, "mod.json");
                var before = File.ReadAllBytes(path);
                var time = File.GetLastWriteTimeUtc(path);
                ModCards.Write(folder, ModCards.Read(folder));
                Assert.Equal(before, File.ReadAllBytes(path));
                Assert.Equal(time, File.GetLastWriteTimeUtc(path));
            }
            finally
            {
                Directory.Delete(folder, recursive: true);
            }
        }
    }

    [Fact]
    public void AChangedTextChangesOnlyItsOwnLine()
    {
        var root = (JsonObject)KeptJson.Parse(Sample)!;
        var card = ModCard.Of((JsonObject)root["cards"]![0]!);
        var edit = CardEdits.SetText(card.Json, card.Page("drink")!.Index, "The water tastes of iron.");
        Assert.Null(edit.Refused);
        root["cards"]![0] = edit.Card;
        var written = KeptJson.Write(Sample, root);
        var before = Sample.Split('\n');
        var after = written.Split('\n');
        Assert.Equal(before.Length, after.Length);
        var changed = before.Zip(after).Where(p => p.First != p.Second).ToList();
        Assert.Single(changed);
        Assert.Equal("""        { "id": "drink", "text": "The water tastes of iron.", "next": "previous" },""", changed[0].Second);
        Assert.True(JsonNode.DeepEquals(root, KeptJson.Parse(written)));
    }

    [Fact]
    public void PagesMovedAddedAndRemovedKeepTheirCommentsAndTheRestItsText()
    {
        var root = (JsonObject)KeptJson.Parse(Sample)!;
        var json = (JsonObject)root["cards"]![0]!;
        // the option with a comment above it moved to the top, a page added after "well", the page "coin" left with nothing
        //   leading to it, then removed
        json = CardEdits.MoveOption(json, 1, 1, -1).Card!;
        json = CardEdits.AddPage(json, 1, withOptions: false).Card!;
        var coin = ModCard.Of(json).Page("coin")!.Index;
        Assert.True(CardEdits.RemovePage(json, coin).IsRefused);
        json = CardEdits.SetTarget(json, 1, 0, "next", new PageTarget(TargetKind.Page, "drink")).Card!;
        json = CardEdits.RemovePage(json, ModCard.Of(json).Page("coin")!.Index).Card!;
        root["cards"]![0] = json;
        var written = KeptJson.Write(Sample, root);
        Assert.True(JsonNode.DeepEquals(root, KeptJson.Parse(written)));
        // every comment of the file is still there, the moved option's above it
        foreach (var comment in Sample.Split('\n').Where(l => l.TrimStart().StartsWith("//", StringComparison.Ordinal)))
        {
            Assert.Contains(comment, written, StringComparison.Ordinal);
        }
        Assert.Contains("// only with money\n          { \"text\": \"...throw in a coin.\"", written.Replace("            ", "          "), StringComparison.Ordinal);
        // the second card untouched, as written
        Assert.Contains("\"pages\": [ { \"id\": \"only\", \"text\": \"Short.\", \"next\": \"previous\" } ]", written, StringComparison.Ordinal);
        // the new page on one line in the pages' own indent
        Assert.Contains("\n        { \"id\": \"page6\", \"text\": \"" + CardEdits.PlaceholderText + "\", \"next\": \"previous\" }", written, StringComparison.Ordinal);
    }

    [Fact]
    public void AKeyAddedOrRemovedFollowsTheObjectsOwnLayout()
    {
        var root = (JsonObject)KeptJson.Parse(Sample)!;
        var card = (JsonObject)root["cards"]![1]!;
        card["name"] = "$Brook00";
        card.Remove("savesAs");
        var written = KeptJson.Write(Sample, root);
        Assert.Contains("\"number\": 371,\n      \"pages\"", written, StringComparison.Ordinal);
        Assert.Contains("],\n      \"name\": \"$Brook00\"\n    }", written, StringComparison.Ordinal);
        Assert.True(JsonNode.DeepEquals(root, KeptJson.Parse(written)));
    }

    // ---- a card read, and its graph ----

    [Fact]
    public void ACardReadsAsPagesWithTheirWaysOutInPlainWords()
    {
        var card = SampleCard();
        Assert.Equal(370, card.Number);
        Assert.Equal(12, card.SavesAs);
        Assert.Equal(["start", "well", "drink", "coin", "again"], card.Pages.Select(p => p.Id));
        Assert.Equal(PageKind.Condition, card.Pages[0].Kind);
        Assert.Equal(PageKind.Options, card.Pages[1].Kind);
        Assert.Equal(3, card.Pages[1].Options.Count);
        Assert.Equal(new PageTarget(TargetKind.Card, Card: 12), card.Page("coin")!.Exits.Single().Target);
        Assert.Equal("needs 1 pfennigs", CardWords.Condition(card.Pages[1].Options[1].Json["if"]));
        Assert.Equal(["pays 1 pfennigs"], CardWords.Effects(card.Pages[1].Options[1].Json["do"]));
        Assert.Equal("if “seen”", CardWords.Condition(card.Pages[0].Json["if"]));
        Assert.Equal("the travel map (card 12)", CardWords.Target(new PageTarget(TargetKind.Card, Card: 12)));
        Assert.Contains("recorded as card 12, the travel map", CardWords.SavesAsSentence(12), StringComparison.Ordinal);
        Assert.Contains("the city gate by day", CardWords.SavesAsSentence(2), StringComparison.Ordinal);
        Assert.Equal("the end of the game", CardWords.GameCard(98));
        Assert.Empty(card.Unreached());
    }

    [Fact]
    public void TheBoardHasABoxPerPageAndARowPerWayOutAndOnlyPagesOfTheCardAreLinks()
    {
        var board = StoryBoard.Of(SampleCard(), [370, 371]);
        Assert.Equal(["page:start", "page:well", "page:drink", "page:coin", "page:again"], board.Boxes.Select(b => b.Key));
        // the kinds and their tags
        Assert.Equal([BoardKind.If, BoardKind.Choices, BoardKind.Text, BoardKind.Text, BoardKind.Text], board.Boxes.Select(b => b.Kind));
        Assert.Equal("Choices", board.Box("page:well")!.Tag);
        // an "If" has its Yes and No rows; a text page its "Then"; the choices one row each
        Assert.Equal(["Yes", "No"], board.Box("page:start")!.Rows.Select(r => r.Label));
        Assert.Equal(["Then"], board.Box("page:again")!.Rows.Select(r => r.Label));
        var well = board.Box("page:well")!;
        Assert.Equal(["...drink from it.", "...throw in a coin.", "...walk on."], well.Rows.Select(r => r.Label));
        // the whole text, and a choice's condition in short grey words
        Assert.Equal("A stone well stands by the road.\nWhat will you do?", well.Text);
        Assert.Equal("has 1 pfennigs", well.Rows[1].Condition);
        Assert.Null(well.Rows[0].Condition);
        // links go between boxes of the card: from the row, to the box
        var links = board.Links().Select(l => (l.From.Key, l.Row.Label, l.To.Key)).ToList();
        Assert.Contains(("page:start", "Yes", "page:again"), links);
        Assert.Contains(("page:start", "No", "page:well"), links);
        Assert.Contains(("page:well", "...drink from it.", "page:drink"), links);
        Assert.Contains(("page:again", "Then", "page:well"), links);
        // the ways out of the card are not links: each is a pill in its row
        Assert.Equal(5, links.Count);
        Assert.Equal("⟲ back where the party came from", well.Rows[2].Pill);
        Assert.Null(well.Rows[2].LinkTo);
        Assert.Equal("→ the travel map", board.Box("page:coin")!.Rows.Single().Pill);
        var arriving = StoryBoard.Of(SampleCard(), [370, 371], null, null, null, new Arrival("the city gate", "the city gate"));
        Assert.Equal("⟲ back to the city gate", arriving.Box("page:drink")!.Rows.Single().Pill);
        // the first page is where the card starts
        Assert.True(board.Boxes[0].IsStart);
        Assert.False(board.Boxes[1].IsStart);
    }

    [Fact]
    public void ABoardPutsEachPageInAColumnRightOfThePagesThatLeadToItAndNoBoxesOverlap()
    {
        var board = StoryBoard.Of(SampleCard(), [370, 371]);
        var start = board.Box("page:start")!;
        var well = board.Box("page:well")!;
        var drink = board.Box("page:drink")!;
        Assert.True(start.X < well.X && well.X < drink.X);
        foreach (var a in board.Boxes)
        {
            Assert.DoesNotContain(board.Boxes, b => b != a && a.X < b.X + b.Width && b.X < a.X + a.Width && a.Y < b.Y + b.Height && b.Y < a.Y + a.Height);
        }
        // a box the modder moved stays where it was put
        var placed = StoryBoard.Of(SampleCard(), [370], null, new Dictionary<string, (double X, double Y)> { ["page:well"] = (900, 300) });
        Assert.Equal((900.0, 300.0), (placed.Box("page:well")!.X, placed.Box("page:well")!.Y));
        Assert.True(placed.Box("page:well")!.Placed);
        Assert.False(placed.Box("page:start")!.Placed);
    }

    [Fact]
    public void ABattleShowsAllFourWaysAndTheOnesNotWrittenAreMarkedAsTheGameTakingBeaten()
    {
        // every battle of the example mods
        foreach (var folder in ExampleFolders())
        {
            foreach (var cardJson in ModCards.Read(folder))
            {
                var example = ModCard.Of(cardJson);
                foreach (var box in StoryBoard.Of(example).Boxes.Where(b => b.Kind == BoardKind.Battle))
                {
                    Assert.Equal(["Won", "Fled", "Beaten", "Gave up"], box.Rows.Select(r => r.Label));
                    Assert.All(box.Rows.Where(r => r.Implied), r => Assert.Equal("same as Beaten", r.Pill));
                }
            }
        }
    }

    [Fact]
    public void ARowThatLeadsToAPageTheCardLacksOrNowhereIsMarkedBroken()
    {
        var card = SampleCard();
        // (written by hand: the editor itself never writes a way that leads nowhere)
        var json = (System.Text.Json.Nodes.JsonObject)card.Json.DeepClone();
        ((System.Text.Json.Nodes.JsonObject)json["pages"]![card.Page("drink")!.Index]!).Remove("next");
        var broken = ModCard.Of(json);
        var row = StoryBoard.Of(broken, [370]).Box("page:drink")!.Rows.Single();
        Assert.True(row.Broken);
        Assert.Equal("nowhere yet", row.Pill);
        Assert.Null(row.LinkTo);
    }

    [Fact]
    public void TheBoardOfEveryExampleCardHasEveryPageAndEveryLinkLeadsToABox()
    {
        foreach (var folder in ExampleFolders())
        {
            foreach (var json in ModCards.Read(folder))
            {
                var card = ModCard.Of(json);
                var board = StoryBoard.Of(card);
                Assert.All(card.Pages, p => Assert.NotNull(board.Box(StoryBoard.PageKey(p.Id))));
                Assert.All(board.Boxes.SelectMany(b => b.Rows).Where(r => r.LinkTo is not null), r => Assert.NotNull(board.Box(r.LinkTo!)));
                Assert.All(board.Boxes.SelectMany(b => b.Rows), r => Assert.True(r.LinkTo is not null || r.Pill is not null, "a row neither links nor says where it goes"));
            }
        }
    }

    [Fact]
    public void APageTitleIsItsIdInWordsAndTheWordsOfAnExitAreShortAndPlain()
    {
        Assert.Equal("No room", StoryBoard.TitleOf("no-room"));
        Assert.Equal("Badge seen", StoryBoard.TitleOf("badge_seen"));
        Assert.Equal("Leads to", CardWords.Leads(new PageExit("next", 0, new PageTarget(TargetKind.Page, "x")), PageKind.Options));
        Assert.Equal("Then goes to", CardWords.Leads(new PageExit("next", null, new PageTarget(TargetKind.Page, "x")), PageKind.Text));
        Assert.Equal("has 1 groschen", CardWords.ConditionShort(JsonNode.Parse("""{ "groschen": 1 }""")));
    }

    [Fact]
    public void ThePageTheCardStartsAtCanBeMadeTheFirstOneAndNothingElseChanges()
    {
        var card = SampleCard();
        var made = CardEdits.MakeFirst(card.Json, card.Page("well")!.Index);
        Assert.Null(made.Refused);
        var after = ModCard.Of(made.Card!);
        Assert.Equal(["well", "start", "drink", "coin", "again"], after.Pages.Select(p => p.Id));
        Assert.True(CardEdits.MakeFirst(card.Json, 0).IsRefused);
        Assert.True(CardEdits.MakeFirst(card.Json, 99).IsRefused);
    }

    // ---- the edits ----

    [Fact]
    public void ARenamedPageTakesTheWaysThatLedToIt()
    {
        var card = SampleCard();
        var renamed = CardEdits.RenamePage(card.Json, card.Page("well")!.Index, "stone-well");
        Assert.Null(renamed.Refused);
        var after = ModCard.Of(renamed.Card!);
        Assert.Null(after.Page("well"));
        Assert.Equal("stone-well", after.Pages[0].Exits.Single(e => e.Field == "otherwise").Target.Page);
        Assert.Equal("stone-well", after.Page("again")!.Exits.Single().Target.Page);
        // the old card is never changed
        Assert.NotNull(card.Page("well"));
        Assert.True(CardEdits.RenamePage(card.Json, 1, "has space").IsRefused);
        Assert.True(CardEdits.RenamePage(card.Json, 1, "drink").IsRefused);
        Assert.True(CardEdits.RenamePage(card.Json, 1, "previous").IsRefused);
    }

    [Fact]
    public void OptionsAddedToATextPageAndAllRemovedTurnItIntoAndBackFromAPageWithOptions()
    {
        var card = SampleCard();
        var drink = card.Page("drink")!.Index;
        var added = ModCard.Of(CardEdits.AddOption(card.Json, drink).Card!);
        Assert.Equal(PageKind.Options, added.Pages[drink].Kind);
        Assert.False(added.Pages[drink].Json.ContainsKey("next"));
        Assert.Equal(PageTarget.Previous, added.Pages[drink].Options.Single().Exits.Single().Target);
        var removed = ModCard.Of(CardEdits.RemoveOption(added.Json, drink, 0).Card!);
        Assert.Equal(PageKind.Text, removed.Pages[drink].Kind);
        Assert.Equal(PageTarget.Previous, removed.Pages[drink].Exits.Single().Target);
        // never only options with an "if" left
        var well = card.Page("well")!.Index;
        var two = CardEdits.RemoveOption(card.Json, well, 0).Card!;
        Assert.True(CardEdits.RemoveOption(two, well, 1).IsRefused);
        // a page that only asks has no options or text
        Assert.True(CardEdits.AddOption(card.Json, 0).IsRefused);
        Assert.True(CardEdits.SetText(card.Json, 0, "words").IsRefused);
    }

    [Fact]
    public void EditsRefuseWhatTheGameWouldRefuse()
    {
        var card = SampleCard();
        Assert.True(CardEdits.SetText(card.Json, 2, "Grüße").IsRefused);
        Assert.Null(CardEdits.SetText(card.Json, 2, "Two lines\nof text, $PlaceName.").Refused);
        Assert.True(CardEdits.SetOptionText(card.Json, 1, 0, "two\nlines").IsRefused);
        Assert.True(CardEdits.SetName(card.Json, "$CityG01").IsRefused);
        Assert.True(CardEdits.SetName(card.Json, "far too long a name").IsRefused);
        Assert.True(CardEdits.SetSavesAs(card.Json, 98).IsRefused);
        Assert.True(CardEdits.SetSavesAs(card.Json, 400).IsRefused);
        Assert.True(CardEdits.SetTarget(card.Json, 2, null, "next", new PageTarget(TargetKind.Page, "nowhere")).IsRefused);
        Assert.True(CardEdits.SetTarget(card.Json, 2, null, "next", new PageTarget(TargetKind.Original)).IsRefused);
        Assert.True(CardEdits.MovePage(card.Json, 0, -1).IsRefused);
        Assert.True(CardEdits.RemovePage(ModCard.Of(CardEdits.NewCard(380, 12)).Json, 0).IsRefused);
        // a picture of the game takes away what goes only with a mod's picture
        var own = CardEdits.SetPicture(card.Json, JsonValue.Create("mod:test-mod/pictures/well.png")).Card!;
        own["lightText"] = true;
        Assert.False(CardEdits.SetPicture(own, JsonValue.Create(4)).Card!.ContainsKey("lightText"));
    }

    /// <summary>
    /// Cards a modder named by their names (docs/MODS.md "A card by its name"): read as numbers, and still names in the file after a change
    /// elsewhere; a card renamed is written by its number where its old name stood, so that nothing leads nowhere.
    /// </summary>
    [Fact]
    public void ACardNamedByItsNameKeepsItInTheFile()
    {
        const string text = """
            {
              // by hand
              "cards": [
                { "number": 366, "name": "$Shrin00", "pages": [ { "id": "a", "text": "One.", "next": "$chapel" }, { "id": "$Chapel", "text": "Two.", "next": "$Chapel" } ] },
                { "number": 367, "name": "$Chapel", "pages": [ { "id": "b", "ifPreviousCard": [2, "$Shrin00"], "next": "other:$Shrin00", "otherwise": "$Shrin00" } ] }
              ],
              "encounters": [ { "card": "$Shrin00", "terrain": ["road"] } ],
              "places": { "mill": { "card": "$Chapel" } },
              "cityStates": { "fair": { "arrival": "$Shrin00" } }
            }
            """;
        var folder = Directory.CreateTempSubdirectory("workshop-names-").FullName;
        try
        {
            var path = Path.Combine(folder, "mod.json");
            File.WriteAllText(path, text);
            var cards = ModCards.Read(folder).ToList();
            var (shrine, chapel) = (ModCard.Of(cards[0]), ModCard.Of(cards[1]));
            Assert.Equal(new PageTarget(TargetKind.Card, Card: 367), shrine.Page("a")!.Exits.Single().Target);
            // the page of that very title is meant first
            Assert.Equal(new PageTarget(TargetKind.Page, Page: "$Chapel"), shrine.Page("$Chapel")!.Exits.Single().Target);
            Assert.Equal([new PageTarget(TargetKind.OtherModsCard, Page: "other:$Shrin00"), new PageTarget(TargetKind.Card, Card: 366)], chapel.Pages[0].Exits.Select(e => e.Target));
            Assert.Equal("[2,366]", chapel.Pages[0].Json["ifPreviousCard"]!.ToJsonString());
            Assert.Equal(12, shrine.SavesAs);
            var root = (JsonObject)KeptJson.Parse(text)!;
            var story = StoryWays.Of(CardNames.InNumbers(root, CardNames.Of(cards)));
            Assert.Single(StoryWays.Encounters(story, 366));

            // nothing changed, then one text: every name stays as written
            ModCards.Write(folder, cards, story);
            Assert.Equal(text, File.ReadAllText(path));
            cards[0]["pages"]![0]!["text"] = "Three.";
            ModCards.Write(folder, cards, story);
            Assert.Equal(text.Replace("One.", "Three.", StringComparison.Ordinal), File.ReadAllText(path));

            // the shrine renamed: its number where its name stood, the other names kept
            cards[0]["name"] = "$Cross";
            ModCards.Write(folder, cards, story);
            Assert.Equal(text.Replace("One.", "Three.", StringComparison.Ordinal).Replace("\"name\": \"$Shrin00\"", "\"name\": \"$Cross\"", StringComparison.Ordinal)
                .Replace("\"$Shrin00\"", "366", StringComparison.Ordinal), File.ReadAllText(path));
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    /// <summary>A way to another mod's card, "other-mod:366", is kept as written and told as what it is.</summary>
    [Fact]
    public void AWayToAnotherModsCardIsKept()
    {
        var target = PageTarget.Of(JsonValue.Create("fen-watch:366"));
        Assert.Equal(new PageTarget(TargetKind.OtherModsCard, Page: "fen-watch:366"), target);
        Assert.Equal("\"fen-watch:366\"", target.ToJson()!.ToJsonString());
        Assert.Equal("another mod's card, fen-watch:366", CardWords.Target(target, []));
        // by its name too
        Assert.Equal(new PageTarget(TargetKind.OtherModsCard, Page: "fen-watch:$Gate"), PageTarget.Of(JsonValue.Create("fen-watch:$Gate")));
        // a page's name (one that reads as another mod's card is the page when the card has it), and a card no mod can have
        Assert.Equal(TargetKind.Page, PageTarget.Of(JsonValue.Create("fen-watch:gate"), new HashSet<string> { "fen-watch:gate" }).Kind);
        Assert.All(new[] { "gate", "fen-watch:12" }, word => Assert.Equal(TargetKind.Page, PageTarget.Of(JsonValue.Create(word)).Kind));
    }

    [Fact]
    public void ANewCardIsOneTheGameReads()
    {
        var folder = Directory.CreateTempSubdirectory("dl-new-card").FullName;
        try
        {
            File.WriteAllText(Path.Combine(folder, "mod.json"), Sample);
            var card = CardEdits.NewCard(ModCards.FreeNumber([370, 371]), CardWords.TravelMap);
            // the first number from 366 up that the mod does not use (370 and 371 are further up)
            Assert.Equal(366, ModCard.Of(card).Number);
            Assert.Equal(372, ModCards.FreeNumber([366, 367, 368, 369, 370, 371]));
            var problems = ModCards.Check(folder, "test-mod", (JsonObject)KeptJson.Parse(Sample)!, [card]);
            Assert.Empty(problems);
            // a broken one: its problem names the card and the page
            var broken = CardEdits.AddPage(card, 0, withOptions: false).Card!;
            ((JsonObject)broken["pages"]![1]!)["next"] = "gone";
            var found = ModCards.Check(folder, "test-mod", null, [broken]);
            Assert.Contains(found, p => p.Card == 366 && p.Text.Contains("\"gone\"", StringComparison.Ordinal));
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [Fact]
    public void WhereTheGameShowsACardIsSaidInWords()
    {
        var folder = ExampleFolders().First(f => f.EndsWith("wayside-shrine", StringComparison.Ordinal));
        var manifest = (JsonObject)KeptJson.Parse(File.ReadAllText(Path.Combine(folder, "mod.json")))!;
        var cards = ModCards.Read(folder).Select(ModCard.Of).ToList();
        var shrine = ModCards.WhereShown(manifest, cards, 366);
        Assert.Contains(shrine, s => s.StartsWith("A line on the menu of the city gate by day", StringComparison.Ordinal));
        Assert.Contains(ModCards.WhereShown(manifest, cards, 367), s => s.StartsWith("Card 366 of this mod leads here, from its page “road”", StringComparison.Ordinal));
        Assert.Contains(ModCards.WhereShown(manifest, cards, 368), s => s.StartsWith("The party meets it on the travel map, on road by day", StringComparison.Ordinal));
    }

    // ---- helpers ----

    private static ModCard SampleCard() => ModCard.Of((JsonObject)((JsonObject)KeptJson.Parse(Sample)!)["cards"]![0]!.DeepClone());

    /// <summary>The example mods' folders (docs/mods).</summary>
    internal static IEnumerable<string> ExampleFolders()
    {
        var at = new DirectoryInfo(AppContext.BaseDirectory);
        while (at is not null && !Directory.Exists(Path.Combine(at.FullName, "docs", "mods", "wayside-shrine")))
        {
            at = at.Parent;
        }
        return Directory.GetDirectories(Path.Combine(at!.FullName, "docs", "mods")).Where(d => File.Exists(Path.Combine(d, "mod.json"))).Order(StringComparer.Ordinal);
    }

    private static IEnumerable<string> ExampleManifests() => ExampleFolders().Select(f => File.ReadAllText(Path.Combine(f, "mod.json")));

    // a copy of a folder under the temporary folder, with the same name (a mod's folder is its id)
    internal static string CopyOf(string folder)
    {
        var to = Path.Combine(Directory.CreateTempSubdirectory("dl-card-editor").FullName, Path.GetFileName(folder));
        foreach (var file in Directory.GetFiles(folder, "*", SearchOption.AllDirectories))
        {
            var target = Path.Combine(to, Path.GetRelativePath(folder, file));
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            File.Copy(file, target);
        }
        return to;
    }
}
