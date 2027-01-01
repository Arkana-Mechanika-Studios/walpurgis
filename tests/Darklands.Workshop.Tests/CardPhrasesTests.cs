using System.Text.Json.Nodes;
using Darklands.Simulation.Mods;
using Darklands.Workshop.CardEditor;
using Darklands.Workshop.RecordsPage;

namespace Darklands.Workshop.Tests;

/// <summary>
/// The card editor's phrases (CARDS-1), its title (CARDS-2), the graph's layout beside the mod (CARDS-3) and the lines and encounters
/// changed from the card (step 4), without a window: every condition and effect of the example mods read as phrases and written back
/// as they were; phrases changed, added, moved and taken out, the cards still ones the game reads; a title the game ignores.
/// </summary>
public sealed class CardPhrasesTests
{
    // the example mods' cards, each with its folder's manifest
    private static IEnumerable<(string Folder, JsonObject Manifest, IReadOnlyList<JsonObject> Cards)> ExampleCards()
    {
        var root = ModCardCheckTests.ExampleModsFolder();
        foreach (var folder in Directory.EnumerateDirectories(root).Order(StringComparer.Ordinal))
        {
            var manifest = JsonNode.Parse(File.ReadAllText(Path.Combine(folder, "mod.json")), documentOptions: new System.Text.Json.JsonDocumentOptions { CommentHandling = System.Text.Json.JsonCommentHandling.Skip, AllowTrailingCommas = true })!.AsObject();
            yield return (folder, manifest, ModCards.Read(folder));
        }
    }

    // every "if" and "do" of a card's pages and options
    private static IEnumerable<(JsonObject Holder, string Key)> Parts(JsonObject card, string key)
    {
        foreach (var page in (card["pages"] as JsonArray ?? []).OfType<JsonObject>())
        {
            if (page.ContainsKey(key))
            {
                yield return (page, key);
            }
            foreach (var option in (page["options"] as JsonArray ?? []).OfType<JsonObject>().Where(o => o.ContainsKey(key)))
            {
                yield return (option, key);
            }
        }
    }

    private static readonly PhraseNames Names = new(
        [new("item:58", "a test candle"), new("wayside-shrine:pilgrim-badge", "the badge (this mod)")],
        [new("saint:0", "a test saint"), new("wayside-shrine:travellers-patron", "the patron (this mod)")],
        [new("formula:0", "a test formula")],
        [new("enemy:0", "a test enemy"), new("enemy:3", "another test enemy")],
        [new("0", "Test city"), new("1", "Other test city")],
        [new("visits", "counter", false), new("blessed", "flag", false), new("prayed", "flag", false)],
        [new("pilgrimage", "A test quest", ["asked", "one", "two", "done", "late"])],
        [new("mod:wayside-shrine/sound/bell.wav", "bell.wav")]);

    [Fact]
    public void EveryConditionOfTheExampleModsIsReadAsPhrasesAndWrittenBackAsItWas()
    {
        var count = 0;
        foreach (var (_, _, cards) in ExampleCards())
        {
            foreach (var card in cards)
            {
                foreach (var (holder, key) in Parts(card, "if"))
                {
                    var condition = holder[key];
                    var clauses = CardPhrases.Clauses(condition);
                    Assert.NotEmpty(clauses);
                    // each clause shown as a sentence
                    for (var i = 0; i < clauses.Count; i++)
                    {
                        Assert.NotEmpty(CardPhrases.ClausePieces(clauses[i], i == 0, Names));
                    }
                    var written = CardPhrases.WriteCondition(clauses);
                    Assert.Null(written.Refused);
                    Assert.True(JsonNode.DeepEquals(condition, written.Value), $"{condition!.ToJsonString()} became {written.Value?.ToJsonString()}");
                    count++;
                }
            }
        }
        Assert.True(count >= 20, $"only {count} conditions");
        // and the other forms a modder writes: each read and written back as it was
        foreach (var text in new[]
        {
            """{"florins":2}""", """{"has":"item:58","count":2,"who":"anyone"}""", """{"not":{"knows":"saint:0","who":"best:Religion"}}""",
            """{"knowsFormula":"formula:0","who":"chosen"}""", """{"state":"blessed","at":"here"}""", "\"fame >= 10\"", "\"night and inCity\"",
            "\"quest.pilgrimage.daysLeft < 5\"", "\"(state.visits >= 2 or festival) and money >= 120\"", "\"has(anyone, item:58) and not knows(leader, saint:0)\"",
            "\"skill(best(Religion), Religion) > 40\"", "\"at(city:12)\"", "\"not at(place:128) and night\"",
        })
        {
            var condition = JsonNode.Parse(text);
            var written = CardPhrases.WriteCondition(CardPhrases.Clauses(condition));
            Assert.Null(written.Refused);
            Assert.True(JsonNode.DeepEquals(condition, written.Value), $"{text} became {written.Value?.ToJsonString()}");
        }
    }

    /// <summary>A condition may be as long as the game reads it; one that is longer is refused with the game's own number.</summary>
    [Fact]
    public void AConditionMayBeAsLongAsTheGameReadsIt()
    {
        PhraseChange Towns(int letters)
        {
            // places of another mod's map, whose names alone are long; the last one fills up the length
            string At(string town) => $"at(another-mod:the-far-isles:{town})";
            var three = string.Join(" or ", At("long-wharf-by-the-sea"), At("upper-mill-on-the-hill"), At("the-old-salt-market"), "fame > 10", "");
            return CardPhrases.WriteCondition(CardPhrases.Clauses(JsonValue.Create(three + At(new string('a', letters - three.Length - At("").Length)))));
        }
        Assert.Equal(CardExpression.MaxLength, ((string?)Towns(CardExpression.MaxLength).Value)!.Length);
        Assert.Contains($"({CardExpression.MaxLength} characters as a formula)", Towns(CardExpression.MaxLength + 1).Refused, StringComparison.Ordinal);
    }

    [Fact]
    public void ALineIsShownInOneCityOnlyFromTheList()
    {
        var names = Names with { Cities = [new("city:0", "Test city"), new("city:12", "Other test city")], Villages = [new("place:128", "Test village (village)")] };
        var clause = CardPhrases.NewClause("place", names, out var refused)!;
        Assert.Null(refused);
        // the first city, then another picked from the list, which has the villages after the cities
        var choice = CardPhrases.ClausePieces(clause, true, names).OfType<HelpChoice>().Last();
        Assert.Equal(["city:0", "city:12", "place:128"], choice.Options.Select(o => o.Value));
        var picked = CardPhrases.ChangeClause([clause], 0, "at", JsonValue.Create("city:12"));
        var written = CardPhrases.WriteCondition(picked).Value;
        Assert.Equal("at(city:12)", (string?)written);
        // a Try of the line starts there; one that shows everywhere else names no place
        Assert.Equal(12, CardPhrases.PlaceAsked(written));
        Assert.Equal("not at(city:12)", (string?)CardPhrases.WriteCondition(CardPhrases.ChangeClause(picked, 0, "~negate", JsonValue.Create("true"))).Value);
        Assert.Null(CardPhrases.PlaceAsked(JsonValue.Create("not at(city:12)")));
        Assert.Null(CardPhrases.PlaceAsked(null));
    }

    [Fact]
    public void EveryEffectOfTheExampleModsIsShownAndPackedBackAsItWas()
    {
        var count = 0;
        foreach (var (_, _, cards) in ExampleCards())
        {
            foreach (var card in cards)
            {
                foreach (var (holder, key) in Parts(card, "do"))
                {
                    var effects = holder[key];
                    var rows = CardPhrases.Rows(effects);
                    Assert.NotEmpty(rows);
                    Assert.All(rows, row => Assert.NotEmpty(CardPhrases.EffectPieces(effects, row, Names)));
                    count += rows.Count;
                }
            }
        }
        Assert.True(count > 20, $"only {count} effects");
    }

    /// <summary>
    /// "A formula of your own" is a box to write in, also when the card is read again: what it begins with is none of the other phrases, and
    /// holds.
    /// </summary>
    [Fact]
    public void AFormulaOfYourOwnStaysABoxToWriteIn()
    {
        var clause = CardPhrases.NewClause("expression", Names, out _)!;
        var written = CardPhrases.WriteCondition([clause]).Value;
        var again = Assert.Single(CardPhrases.Clauses(written));
        Assert.Equal("expression", (string?)again["kind"]);
        Assert.Equal(CardPhrases.FirstFormula, (string?)again["text"]);
        Assert.Contains(CardPhrases.ClausePieces(again, true, Names), p => p is not HelpChoice);
        Assert.NotNull(Darklands.Simulation.Mods.CardExpression.Parse(CardPhrases.FirstFormula, condition: true, out var problem));
        Assert.Null(problem);
        // beside another condition too
        var two = CardPhrases.Clauses(CardPhrases.WriteCondition([CardPhrases.NewClause("money", Names, out _)!, clause]).Value);
        Assert.Contains(two, c => (string?)c["kind"] == "expression");
    }

    /// <summary>The voyage stands with what takes the party elsewhere, not among the members.</summary>
    [Fact]
    public void TheVoyageStandsUnderTravel() => Assert.Equal("Travel", CardPhrases.EffectKinds.Single(e => e.Key == "sail").Group);

    [Fact]
    public void PhrasesChangedAddedMovedAndTakenOutKeepTheCardsOnesTheGameReads()
    {
        var (folder, manifest, cards) = ExampleCards().First(e => e.Folder.EndsWith("wayside-shrine", StringComparison.Ordinal));
        var card = (JsonObject)cards.First(c => ModCard.Of(c).Number == 366).DeepClone();
        var shrine = ModCard.Of(card).Page("shrine")!;

        // an option's "if": money, "at least 2 groschen"
        var option = shrine.Options[0];
        var clauses = CardPhrases.Clauses(option.Json["if"]);
        var money = Assert.Single(clauses);
        Assert.Equal("money", CardPhrases.Str(money["kind"]));
        var pieces = CardPhrases.ClausePieces(money, true, Names);
        var amount = pieces.OfType<HelpNumber>().First();
        var changed = CardPhrases.ChangeClause(clauses, 0, amount.Field, 2);
        var written = CardPhrases.WriteCondition(changed);
        Assert.Null(written.Refused);
        Assert.Equal("""{"groschen":2}""", written.Value!.ToJsonString());
        // and a second condition joined to it: written as an expression the game reads
        var flag = CardPhrases.NewClause("flag", Names, out var refused)!;
        Assert.Null(refused);
        var both = CardPhrases.WriteCondition([.. changed, flag]);
        Assert.Null(both.Refused);
        var edit = CardEdits.SetPart(card, shrine.Index, 0, "if", both.Value, "test");
        Assert.False(edit.IsRefused, edit.Refused);
        card = edit.Card!;

        // the page's own "do": an effect added of each kind the menu offers, then one moved up and one taken out
        var effects = ModCard.Of(card).Page("shrine")!.Json["do"];
        // (the example's quest promises no reward to pay: QuestFormTests pays one; no card of it waits to come later: EventEditorTests has them)
        // (nor does this page end the card, which a voyage does: below, on a choice)
        foreach (var (_, key, _) in CardPhrases.EffectKinds.Where(k => k.Key is not ("payReward" or "later" or "cancelLater" or "cityState" or "endCityState" or "sail")))
        {
            var added = CardPhrases.AddEffect(effects, key, Names);
            Assert.Null(added.Refused);
            if (key is "giveItem" or "takeItem")
            {
                // an item starts unchosen (the check says so, trip 7): the modder's choice, here the game's first item
                added = CardPhrases.ChangeEffect(added.Value, CardPhrases.Rows(added.Value)[^1], key, "item:1", Names);
                Assert.Null(added.Refused);
            }
            var rows = CardPhrases.Rows(added.Value);
            Assert.NotEmpty(CardPhrases.EffectPieces(added.Value, rows[^1], Names));
            var withOne = CardEdits.SetPart(card, shrine.Index, null, "do", added.Value, "test");
            Assert.False(withOne.IsRefused, withOne.Refused);
            Assert.DoesNotContain(ModCards.Check(folder, "wayside-shrine", manifest, [.. cards.Where(c => ModCard.Of(c).Number != 366), withOne.Card!]), p => p.Card == 366);
        }
        var voyage = CardPhrases.AddEffect(null, "sail", Names);
        Assert.Null(voyage.Refused);
        // (the card ends as the party sails: this choice led on to a page, which goes)
        var sails = CardEdits.SetPart(CardEdits.SetEffects(card, shrine.Index, 0, voyage.Value, [], "test").Card!, shrine.Index, 0, "next", null, "test");
        Assert.False(sails.IsRefused, sails.Refused);
        Assert.DoesNotContain(ModCards.Check(folder, "wayside-shrine", manifest, [.. cards.Where(c => ModCard.Of(c).Number != 366), sails.Card!]), p => p.Card == 366);
        var two = CardPhrases.AddEffect(effects, "groschen", Names);
        var twoRows = CardPhrases.Rows(two.Value);
        Assert.Equal(2, twoRows.Count);
        var moved = CardPhrases.MoveEffect(two.Value, twoRows[1], 0);
        Assert.Null(moved.Refused);
        var movedRows = CardPhrases.Rows(moved.Value);
        Assert.Equal(twoRows[1].Key, movedRows[0].Key);
        var removed = CardPhrases.RemoveEffect(moved.Value, movedRows[0]);
        Assert.True(JsonNode.DeepEquals(effects, removed.Value), removed.Value?.ToJsonString());

        // a test turned on for an option and its chance changed
        var test = CardEdits.SetOptionTest(card, shrine.Index, 0, true);
        Assert.False(test.IsRefused, test.Refused);
        var withTest = ModCard.Of(test.Card!).Page("shrine")!.Options[0].Json["test"];
        Assert.NotNull(withTest);
        Assert.NotEmpty(CardPhrases.TestPieces(withTest));
        Assert.DoesNotContain(ModCards.Check(folder, "wayside-shrine", manifest, [.. cards.Where(c => ModCard.Of(c).Number != 366), test.Card!]), p => p.Card == 366);
    }

    [Fact]
    public void ACardsTitleIsTheWorkshopsOnlyAndTheGameReadsTheCardWithIt()
    {
        var (folder, manifest, cards) = ExampleCards().First(e => e.Folder.EndsWith("wayside-shrine", StringComparison.Ordinal));
        var card = cards.First(c => ModCard.Of(c).Number == 366);
        // the example's card has a title for the tabs; a card without one shows the first words of its text
        Assert.Equal("The shrine at the gate", ModCard.Of(card).Title);
        var untitled = ModCard.Of(cards.First(c => ModCard.Of(c).Number == 367));
        Assert.Equal("Robbers on the road", untitled.Title);
        var bare = ModCard.Of(CardEdits.NewCard(380, 12));
        Assert.Null(bare.Title);
        Assert.Equal(bare.FirstWords(30), bare.Display(30));
        var titled = CardEdits.SetTitle(card, "  The shrine by the road  ");
        Assert.False(titled.IsRefused);
        Assert.Equal("The shrine by the road", ModCard.Of(titled.Card!).Title);
        Assert.Equal("The shrine by the road", ModCard.Of(titled.Card!).Display(30));
        // the game's loader and check read the card with it
        Assert.Empty(ModCards.Check(folder, "wayside-shrine", manifest, [.. cards.Where(c => c != card), titled.Card!]));
        // too long is refused; empty takes it out, the card as it was
        Assert.True(CardEdits.SetTitle(card, new string('a', CardEdits.LongestTitle + 1)).IsRefused);
        Assert.Null(ModCard.Of(CardEdits.SetTitle(titled.Card!, "").Card!).Title);
    }

    [Fact]
    public void TheGraphsLayoutIsKeptBesideTheModRenamedWithItsPageAndClearedAgain()
    {
        var layout = new JsonObject();
        var moved = EditorLayout.Moved(layout, 366, "page:shrine", 300, 120);
        Assert.Equal((300.0, 120.0), EditorLayout.Positions(moved, 366)["page:shrine"]);
        Assert.Empty(EditorLayout.Positions(moved, 367));
        var renamed = EditorLayout.Renamed(moved, 366, "page:shrine", "page:altar");
        Assert.True(EditorLayout.Positions(renamed, 366).ContainsKey("page:altar"));
        Assert.False(EditorLayout.Positions(renamed, 366).ContainsKey("page:shrine"));
        Assert.Empty(EditorLayout.Positions(EditorLayout.Cleared(renamed, 366), 366));
        // the board puts the box where it was put
        var (_, _, cards) = ExampleCards().First(e => e.Folder.EndsWith("wayside-shrine", StringComparison.Ordinal));
        var card = ModCard.Of(cards.First(c => ModCard.Of(c).Number == 366));
        var graph = StoryBoard.Of(card, [366, 367], null, new Dictionary<string, (double X, double Y)> { ["page:shrine"] = (5, 0) });
        var box = graph.Box("page:shrine")!;
        Assert.True(box.Placed);
        Assert.Equal((5.0, 0.0), (box.X, box.Y));
        Assert.NotEmpty(box.Rows);
    }

    [Fact]
    public void LinesAndEncountersAreChangedFromTheCardAndRefusedWhenTheGameWouldNotReadThem()
    {
        var (_, manifest, _) = ExampleCards().First(e => e.Folder.EndsWith("wayside-shrine", StringComparison.Ordinal));
        var story = StoryWays.Of(manifest);
        var lines = StoryWays.Lines(story, 366);
        Assert.NotEmpty(lines);
        var (index, _) = lines[0];
        var moved = StoryWays.SetLine(story, index, "at", "inn");
        Assert.Null(moved.Refused);
        Assert.Equal("inn", ((JsonArray)moved.Story!["attachments"]!)[index]!["at"]!.GetValue<string>());
        Assert.NotNull(StoryWays.SetLine(story, index, "at", "tavern").Refused);
        Assert.NotNull(StoryWays.SetLine(StoryWays.SetLine(story, index, "at", "villageSquare").Story!, index, "when", "night").Refused);
        Assert.NotNull(StoryWays.SetLine(story, index, "text", "").Refused);
        // an encounter added: on roads by day; a terrain put in and the last taken out is refused
        var added = StoryWays.AddEncounter(story, 366);
        Assert.Null(added.Refused);
        var at = StoryWays.Encounters(added.Story!, 366)[^1].Index;
        Assert.NotNull(StoryWays.SetEncounter(added.Story!, at, "~terrain", JsonValue.Create("road")).Refused);
        Assert.NotNull(StoryWays.SetEncounter(added.Story!, at, "weight", JsonValue.Create(31)).Refused);
        var forest = StoryWays.SetEncounter(added.Story!, at, "~terrain", JsonValue.Create(StoryWays.Terrains[1].Word));
        Assert.Null(forest.Refused);
        Assert.Equal(2, ((JsonArray)((JsonArray)forest.Story!["encounters"]!)[at]!["terrain"]!).Count);
        // a game card cannot have a line or an encounter of the mod
        Assert.NotNull(StoryWays.AddLine(story, 40, "inn").Refused);
        Assert.NotNull(StoryWays.AddEncounter(story, 40).Refused);
        // a value and a quest declared, then offered by the names
        var value = StoryWays.NewStateValue(story, "torches", "counter", false);
        Assert.Null(value.Refused);
        Assert.Contains(StoryWays.State(value.Story!), s => s.Name == "torches" && s.Kind == "counter");
        Assert.NotNull(StoryWays.NewStateValue(value.Story!, "torches", "flag", false).Refused);
        var quest = StoryWays.NewQuest(story, "errand");
        Assert.Null(quest.Refused);
        Assert.Contains(StoryWays.Quests(quest.Story!), q => q.Id == "errand");
    }

    [Fact]
    public void APaletteAddsEachKindOfPageTheGameReads()
    {
        var (folder, manifest, cards) = ExampleCards().First(e => e.Folder.EndsWith("wayside-shrine", StringComparison.Ordinal));
        var card = cards.First(c => ModCard.Of(c).Number == 366);
        foreach (var (kind, _, _) in CardEdits.PageKinds)
        {
            var added = CardEdits.AddPageOf(card, kind, "enemy:0");
            Assert.False(added.IsRefused, added.Refused);
            Assert.Equal(ModCard.Of(card).Pages.Count + 1, ModCard.Of(added.Card!).Pages.Count);
            Assert.Empty(ModCards.Check(folder, "wayside-shrine", manifest, [.. cards.Where(c => c != card), added.Card!]));
        }
        // an option dragged from first to last
        var shrine = ModCard.Of(card).Page("shrine")!;
        var last = shrine.Options.Count - 1;
        var dragged = CardEdits.MoveOptionTo(card, shrine.Index, 0, last);
        Assert.False(dragged.IsRefused);
        Assert.Equal(shrine.Options[0].Text, ModCard.Of(dragged.Card!).Page("shrine")!.Options[last].Text);
    }

    [Fact]
    public void APageDroppedOnAnotherIsNudgedToFreeSpaceAndAFreePlaceIsKept()
    {
        var (_, _, cards) = ExampleCards().First(e => e.Folder.EndsWith("wayside-shrine", StringComparison.Ordinal));
        var graph = StoryBoard.Of(ModCard.Of(cards.First(c => ModCard.Of(c).Number == 366)), [366, 367]);
        var shrine = graph.Box("page:shrine")!;
        // dropped on the shrine's box: moved off every box
        var (x, y) = StoryBoard.FreeSpot(graph, "page:new", shrine.X + 10, shrine.Y + 10);
        Assert.All(graph.Boxes, b => Assert.True(x + StoryBoard.BoxWidth <= b.X || b.X + b.Width <= x || y + StoryBoard.NewPageHeight <= b.Y || b.Y + b.Height <= y, $"covers {b.Key}"));
        // far from every box: where it was dropped; the page itself is not counted
        var far = graph.Extent.Width + 500;
        Assert.Equal((far, 0.0), StoryBoard.FreeSpot(graph, "page:new", far, 0));
        Assert.Equal((shrine.X, shrine.Y), StoryBoard.FreeSpot(graph with { Boxes = [shrine] }, "page:shrine", shrine.X, shrine.Y));
    }

    [Fact]
    public void ALinesAndAnEncountersOwnConditionIsWrittenByThePhrasesAndTakenOut()
    {
        var (folder, manifest, cards) = ExampleCards().First(e => e.Folder.EndsWith("wayside-shrine", StringComparison.Ordinal));
        var story = StoryWays.Of(manifest);
        var (index, line) = StoryWays.Lines(story, 366)[0];
        Assert.NotNull(line["if"]);
        // the line's formula read as phrases and written back as it was
        var written = CardPhrases.WriteCondition(CardPhrases.Clauses(line["if"]));
        Assert.True(JsonNode.DeepEquals(line["if"], written.Value));
        // a clause added, taken out again; the whole condition taken out
        var night = CardPhrases.NewClause("is", Names, out _)!;
        var more = CardPhrases.WriteCondition([.. CardPhrases.Clauses(line["if"]), night]);
        var changed = StoryWays.SetCondition(story, "attachments", index, more.Value);
        Assert.Null(changed.Refused);
        Assert.EndsWith("and night", ((JsonArray)changed.Story!["attachments"]!)[index]!["if"]!.GetValue<string>(), StringComparison.Ordinal);
        var none = StoryWays.SetCondition(changed.Story!, "attachments", index, null);
        Assert.False(((JsonObject)((JsonArray)none.Story!["attachments"]!)[index]!).ContainsKey("if"));
        // an encounter given one the simple way; the game reads the mod with it
        var at = StoryWays.Encounters(story, 368)[0].Index;
        var badge = StoryWays.SetCondition(story, "encounters", at, JsonNode.Parse("""{"has":"item:58","who":"anyone"}"""));
        Assert.Null(badge.Refused);
        var withIt = (JsonObject)manifest.DeepClone();
        withIt["encounters"] = badge.Story!["encounters"]!.DeepClone();
        Assert.Empty(ModCards.Check(folder, "wayside-shrine", withIt, cards));
        Assert.NotNull(StoryWays.SetCondition(story, "encounters", 99, null).Refused);
    }
}
