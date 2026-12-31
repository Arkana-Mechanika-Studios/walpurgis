using System.Text.Json.Nodes;
using Avalonia.Controls;
using Avalonia.VisualTree;
using Darklands.Cards;
using Darklands.Content;
using Darklands.Simulation;
using Darklands.Simulation.Mods;
using Darklands.Workshop.CardEditor;
using Darklands.Workshop.MediaPage;
using Darklands.Workshop.RecordsPage;
using Darklands.Workshop.Shell;

namespace Darklands.Workshop.Tests;

/// <summary>
/// The states of cities and villages in the Workshop (docs/MODS.md "City states"): the edits of mod.json's <c>cityStates</c>, the phrases that
/// begin, end and ask for a state, the City states page with its drawn menus, what the other pages say, and the Try. With
/// DARKLANDS_WORKSHOP_GUIDE_SHOTS set to a folder the forms are saved there as pictures.
/// </summary>
[Collection(WorkshopWindowTests.Collection)]
public sealed class CityStatesPageTests
{
    [Fact]
    public void AStateIsMadeChangedAndTakenOut()
    {
        var story = new JsonObject();
        void Do(StoryEdit edit)
        {
            Assert.Null(edit.Refused);
            story = edit.Story!;
        }
        string State(string id = "underSiege") => StoryWays.CityState(story, id)!.ToJsonString();
        Do(StoryWays.NewCityState(story, " Under siege "));
        Do(StoryWays.NewCityState(story, "Under siege!"));
        Assert.Equal(["underSiege", "underSiege2"], StoryWays.CityStates(story).Select(s => s.Id));
        Do(StoryWays.SetCityStateWord(story, "underSiege", "conditions", "siege", true));
        Do(StoryWays.SetCityStateWord(story, "underSiege", "closedShops", "merchant", true));
        Do(StoryWays.SetCityStatePrice(story, "underSiege", "buy", 200));
        Do(StoryWays.SetCityStatePrice(story, "underSiege", "sell", 90));
        Do(StoryWays.SetCityState(story, "underSiege", "arrival", 366));
        Assert.Equal("""{"title":"Under siege","conditions":["siege"],"closedShops":["merchant"],"prices":{"buy":200,"sell":90},"arrival":366}""", State());
        Assert.Equal("Under siege", Assert.Single(StoryWays.ArrivingAt(story, 366)).Title);
        // what the game takes without it leaves the file
        Do(StoryWays.SetCityStatePrice(story, "underSiege", "buy", 100));
        Do(StoryWays.SetCityStatePrice(story, "underSiege", "sell", 100));
        Do(StoryWays.SetCityStateWord(story, "underSiege", "closedShops", "merchant", false));
        Do(StoryWays.SetCityState(story, "underSiege", "arrival", null));
        Assert.Equal("""{"title":"Under siege","conditions":["siege"]}""", State());

        // a menu: its lines, words and picture; one with nothing changed any more goes
        Do(StoryWays.HideCityMenuLine(story, "underSiege", "citySquare", "any", "market", true));
        Do(StoryWays.HideCityMenuLine(story, "underSiege", "citySquare", "any", "church", true));
        Do(StoryWays.HideCityMenuLine(story, "underSiege", "citySquare", "night", "townHall", true));
        Do(StoryWays.SetCityMenuText(story, "underSiege", "citySquare", "any", "Quiet streets in $PlaceName."));
        Do(StoryWays.HideCityMenuLine(story, "underSiege", "citySquare", "any", "church", false));
        Assert.Contains("""{"at":"citySquare","hide":["market"],"text":"Quiet streets in $PlaceName."}""", State(), StringComparison.Ordinal);
        Assert.Contains("""{"at":"citySquare","when":"night","hide":["townHall"]}""", State(), StringComparison.Ordinal);
        Do(StoryWays.HideCityMenuLine(story, "underSiege", "citySquare", "night", "townHall", false));
        Do(StoryWays.SetCityMenuText(story, "underSiege", "citySquare", "any", ""));
        // a picture of the mod keeps what a card of the mod says of it, and the game's has nothing beside it
        var card = JsonNode.Parse("""{ "number": 366, "picture": "mod:m/pictures/a.png", "pictureFallback": 5, "lightText": true }""") as JsonObject;
        Do(StoryWays.SetCityMenuPicture(story, "underSiege", "citySquare", "any", "mod:m/pictures/a.png", [card!]));
        Assert.Contains("\"picture\":\"mod:m/pictures/a.png\",\"pictureFallback\":5,\"lightText\":true}", State(), StringComparison.Ordinal);
        Do(StoryWays.SetCityMenuLight(story, "mod:m/pictures/a.png", false));
        Assert.DoesNotContain("lightText", State(), StringComparison.Ordinal);
        Do(StoryWays.SetCityMenuPicture(story, "underSiege", "citySquare", "any", 12, []));
        Assert.Contains("""{"at":"citySquare","hide":["market"],"picture":12}""", State(), StringComparison.Ordinal);
        Do(StoryWays.SetCityMenuPicture(story, "underSiege", "citySquare", "any", null, []));
        Do(StoryWays.HideCityMenuLine(story, "underSiege", "citySquare", "any", "market", false));
        Assert.Equal("""{"title":"Under siege","conditions":["siege"]}""", State());

        // refused in the game's words: a line that is a way out, a price out of bounds, words the fonts lack
        Assert.Contains("can never be hidden", StoryWays.HideCityMenuLine(story, "underSiege", "citySquare", "any", "mainStreet", true).Refused, StringComparison.Ordinal);
        Assert.NotNull(StoryWays.SetCityStatePrice(story, "underSiege", "buy", 301).Refused);
        Assert.NotNull(StoryWays.SetCityStateWord(story, "underSiege", "closedShops", "bakery", true).Refused);
        Assert.NotNull(StoryWays.SetCityMenuText(story, "underSiege", "citySquare", "any", "\u4e2d").Refused);
        Assert.NotNull(StoryWays.NewCityState(story, " ").Refused);
        Assert.NotNull(StoryWays.NewStateValue(story, "undersiege", "flag", false).Refused);
        // not taken out while something names it, whoever asks: a card that begins it, a condition that asks for it
        var begins = ModCard.Of((JsonObject)JsonNode.Parse("""{ "number": 366, "pages": [ { "id": "start", "do": [ { "cityState": "underSiege", "at": "city:3", "days": 5 } ] } ] }""")!);
        Assert.Contains("card 366", StoryWays.RemoveCityState(story, [begins], "underSiege").Refused, StringComparison.Ordinal);
        var asked = (JsonObject)story.DeepClone();
        asked["events"] = new JsonArray(new JsonObject { ["id"] = "card366", ["if"] = "state.underSiege" });
        Assert.Contains("a card that comes on a date", StoryWays.RemoveCityState(asked, [], "underSiege").Refused, StringComparison.Ordinal);
        Assert.NotNull(StoryWays.RemoveCityState(story, [], "none").Refused);
        Do(StoryWays.RemoveCityState(story, [], "underSiege"));
        Do(StoryWays.RemoveCityState(story, [], "underSiege2"));
        Assert.Equal("{}", story.ToJsonString());
    }

    [Fact]
    public void AStateBeginsEndsAndIsAskedForInSentences()
    {
        var names = PhraseNames.None with
        {
            CityStates = [new("siege", "“Under siege”"), new("fair", "“A fair”")],
            Cities = [new("city:12", "Ulm"), new("city:40", "Bremen")],
            Villages = [new("place:200", "Dorf (village)")],
        };
        Assert.Contains("City states", CardPhrases.AddEffect(null, "cityState", PhraseNames.None).Refused, StringComparison.Ordinal);
        var effects = CardPhrases.AddEffect(null, "cityState", names).Value;
        Assert.Equal("""{"cityState":"siege","for":{"days":30}}""", effects!.ToJsonString());
        var row = Assert.Single(CardPhrases.Rows(effects));
        void Set(string field, JsonNode? value) => effects = CardPhrases.ChangeEffect(effects, row, field, value, names).Value;
        // one place, a second, one taken out again
        Set("~place:0", "city:12");
        Assert.Equal("""{"cityState":"siege","for":{"days":30},"at":"city:12"}""", effects.ToJsonString());
        Set("~place:1", "place:200");
        Set("~place:2", "city:12");
        Assert.Contains("\"at\":[\"city:12\",\"place:200\"]", effects.ToJsonString(), StringComparison.Ordinal);
        Assert.Equal("the state “siege” begins at city:12 and place:200, for 30 days", Assert.Single(CardWords.Effects(effects)));
        Set("~place:0", "~none");
        Assert.Contains("\"at\":\"place:200\"", effects.ToJsonString(), StringComparison.Ordinal);
        Set("~forUnit", "");
        Set("~place:0", "here");
        Assert.Equal("""{"cityState":"siege"}""", effects.ToJsonString());
        Assert.Equal("the state “siege” begins here", Assert.Single(CardWords.Effects(effects)));
        effects = CardPhrases.AddEffect(null, "endCityState", names).Value;
        row = Assert.Single(CardPhrases.Rows(effects));
        Set("~place:0", "city:12");
        Set("~place:1", "city:40");
        Set("~place:0", "everywhere");
        Assert.Equal("""{"endCityState":"siege","at":"everywhere"}""", effects!.ToJsonString());

        // a new place of the mod is offered first, and written by its id
        var withOwn = names with { OwnPlaces = [new("m:mill", "Old Mill (this mod)")] };
        Assert.Equal(["m:mill", "city:12", "city:40", "place:200"], withOwn.StatePlaces.Select(p => p.Value));
        effects = CardPhrases.AddEffect(null, "cityState", withOwn).Value;
        row = Assert.Single(CardPhrases.Rows(effects));
        effects = CardPhrases.ChangeEffect(effects, row, "~place:0", "m:mill", withOwn).Value;
        Assert.Equal("""{"cityState":"siege","for":{"days":30},"at":"m:mill"}""", effects!.ToJsonString());
        Assert.Equal("m:mill", CardPhrases.OwnPlaceAsked(JsonValue.Create("at(m:mill)")));
        Assert.Null(CardPhrases.OwnPlaceAsked(JsonValue.Create("at(city:12)")));

        // asked for in its own words, and written as a yes or no of the place
        var clause = CardPhrases.NewClause("cityState", names, out _)!;
        Assert.Contains(CardPhrases.ClausePieces(clause, true, names).OfType<Darklands.Workshop.RecordsPage.HelpWords>(), w => w.Text == "the state");
        clause = CardPhrases.ChangeClause([clause], 0, "at", "city:12")[0];
        clause = CardPhrases.ChangeClause([clause], 0, "~negate", "true")[0];
        var written = CardPhrases.WriteCondition([clause]).Value!;
        var again = Assert.Single(CardPhrases.Clauses(written));
        Assert.Equal(("siege", "city:12", true), ((string?)again["name"], (string?)again["at"], (bool?)again["negate"]));
        Assert.Null(CardPhrases.NewClause("cityState", PhraseNames.None, out var refused));
        Assert.NotNull(refused);
    }

    /// <summary>Every line of the audit table is on the drawn menu of its place, by day and at night, so each can be clicked.</summary>
    [Fact]
    public void EveryNamedLineIsOnTheDrawnMenu()
    {
        if (GameFolder.Files is not { } files)
        {
            return;
        }
        var preview = new CardPreview(files.Root);
        var unknown = new SortedSet<string>(StringComparer.Ordinal);
        foreach (var place in MenuPlaces.All)
        {
            var way = WayIn.Named(place.Way)!;
            foreach (var (card, face) in new[] { (way.DayCard, place.Day), (way.NightCard ?? way.DayCard, place.Night) })
            {
                var lines = CityMenuLines.OfCard[card];
                // (no $-word of the game's text is left as written)
                var block = new GameAssets(files).Messages(face.File).Blocks[face.Block];
                unknown.UnionWith(CardWords.UsedVariables(CardPreview.MenuWords(string.Concat(block.Text.Select(c => (char)c)))));
                foreach (var menu in new[] { null, new JsonObject { ["text"] = "Nobody is about in $PlaceName." } })
                {
                    var (drawing, why) = preview.DrawCityMenu("", face, menu, lines);
                    Assert.True(drawing is not null, $"{place.Way}: {why}");
                    Assert.Equal(lines.SelectMany(l => l.Lines).Order(), drawing.Lines.Select(l => l.Line).Order());
                    Assert.All(drawing.Lines, l => Assert.InRange(l.Y + l.Height, 5, 200));
                }
            }
        }
        Assert.True(unknown.Count == 0, string.Join(" ", unknown));
    }

    [Fact]
    public async Task ThePageChangesAMenuByClicksAndTriesIt()
    {
        if (GameFolder.Files is not { } files)
        {
            return;
        }
        var shots = new GuideShots();
        await GuideShots.InTemp("dl-city", async root =>
        {
            var folder = ModCardCheckTests.CopyExampleMod(Path.Combine(root, "mods", "wayside-shrine"));
            await WorkshopWindowTests.Session.Value.Dispatch(() =>
            {
                var shell = GuideShots.Shell(files.Root, out var window, 1500, 1300);
                try
                {
                    shell.OpenMod(folder);
                    shell.Show(ShellPart.CitiesKey);
                    GuideShots.Settle();
                    var project = shell.Project!;
                    var records = shell.Records;
                    List<string> Texts() => [.. window.GetVisualDescendants().OfType<TextBlock>().Select(t => t.Text ?? "")];
                    void Click(string words)
                    {
                        GuideShots.ButtonOf(window, words).RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
                        GuideShots.Settle();
                    }
                    void ClickLine(string name)
                    {
                        window.GetVisualDescendants().OfType<Button>().First(b => b.Tag as string == name).RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
                        GuideShots.Settle();
                    }
                    JsonObject State() => StoryWays.CityState(project.Story, "underSiege")!;
                    shots.Save(window, "city-states-none-yet");
                    Click("Under siege");
                    Assert.Equal("""{"title":"Under siege","conditions":["siege"]}""", State().ToJsonString());

                    // a click on a line leaves it out, a second brings it back; the way out stays, and the page says why
                    ClickLine("market");
                    ClickLine("church");
                    ClickLine("church");
                    Assert.Equal("""["market"]""", StoryWays.CityMenu(State(), "citySquare", "any")!["hide"]!.ToJsonString());
                    ClickLine("mainStreet");
                    Assert.Contains(Texts(), t => t.StartsWith("“The main street” always stays: ", StringComparison.Ordinal));
                    Assert.Equal("""["market"]""", StoryWays.CityMenu(State(), "citySquare", "any")!["hide"]!.ToJsonString());

                    // a picture of the modder's own, as dropped on the menu; words; prices; a closed shop
                    var picture = Directory.GetFiles(Path.Combine(folder, "pictures"), "*.png")[0];
                    var mine = Path.Combine(root, "quiet-square.png");
                    File.Copy(picture, mine);
                    Assert.Null(records.UseMenuPicture("underSiege", "citySquare", "any", mine));
                    Assert.True(File.Exists(Path.Combine(folder, "pictures", "quiet-square.png")));
                    Assert.NotNull(records.UseMenuPicture("underSiege", "citySquare", "any", Path.Combine(folder, "mod.json")));
                    Assert.Null(project.EditStory(s => StoryWays.SetCityMenuText(s, "underSiege", "citySquare", "any", "The gates are shut and the market of $PlaceName is empty.")));
                    Assert.Null(project.EditStory(s => StoryWays.SetCityStatePrice(s, "underSiege", "buy", 200)));
                    Assert.Null(project.EditStory(s => StoryWays.SetCityStateWord(s, "underSiege", "closedShops", "merchant", true)));
                    var card = project.ModCardList[0].Number;
                    Assert.Null(project.EditStory(s => StoryWays.SetCityState(s, "underSiege", "arrival", card)));
                    records.ShowCityMenu("citySquare", "any");
                    GuideShots.Settle();
                    shots.Save(window, "city-state-form");
                    GuideShots.Reveal(window, "The menu of", top: true);
                    shots.Save(window, "city-state-menu-own-picture");
                    records.ShowCityMenu("marketplace", "day");
                    ClickLine("pawnshop");
                    GuideShots.Reveal(window, "The menu of", top: true);
                    shots.Save(window, "city-state-menu-market");
                    Assert.Contains(Texts(), t => t == "closed");
                    Click("Choose a picture…");
                    GuideShots.Reveal(window, "The menu of", top: true);
                    shots.Save(window, "city-state-pictures");
                    Click("Hide the pictures");

                    // no card begins it yet; one begun is named, and the state cannot be taken out from under it
                    Assert.Contains(Texts(), t => t.StartsWith("No card begins this state yet", StringComparison.Ordinal));
                    var names = project.PhraseNames();
                    var page = project.ModCardOf(card)!.Pages.First(p => p.ShowsText);
                    Assert.Null(project.EditCard(card, c => CardEdits.SetEffects(c, page.Index, null, CardPhrases.AddEffect(page.Json["do"], "cityState", names).Value, names.Quests, "test")));
                    records.ShowCityStates();
                    GuideShots.Settle();
                    Assert.Contains($"Begun by card {card}.", Texts());
                    Click("Take this state out");
                    Assert.Contains(Texts(), t => t.StartsWith("“Under siege” is still named by card", StringComparison.Ordinal));
                    Assert.NotNull(StoryWays.CityState(project.Story, "underSiege"));
                    Assert.Contains("Under siege", project.RemoveCard(card), StringComparison.Ordinal);
                    Assert.Contains(StoryMap.Of(project.ModCardList, project.Story, _ => null).Boxes, b => b.Key == StoryMap.StatesKey);

                    // saved: the game's own check has nothing against it, the state is not among the values, its picture is used, its words can be translated
                    project.Save();
                    var mod = ModFolder.From(ModFolders.Read(folder));
                    Assert.Empty(mod.Problems);
                    Assert.Single(mod.CityStates);
                    Assert.DoesNotContain(project.Declared().State, v => v.Name == "underSiege");
                    Assert.DoesNotContain(project.CardNotes(), n => n.Where.Contains("underSiege", StringComparison.Ordinal));
                    Assert.Contains(project.CardUses(), u => u.Contains("begins the city state \"underSiege\" at here", StringComparison.Ordinal));
                    Assert.Contains("the words before a menu's lines", project.TextKeyTemplate(), StringComparison.Ordinal);
                    Assert.Equal("Under siege", Assert.Single(ModMedia.Read(folder).Pictures.Single(p => p.Name.EndsWith("quiet-square.png", StringComparison.Ordinal)).States).State);

                    // Try: the menu shown with the state on; beside the city for its arrival card; in the nearest place that has the menu
                    GameScenario? started = null;
                    var stand = RecordsTry.StartProcessForTests;
                    RecordsTry.StartProcessForTests = start =>
                    {
                        started = GameScenario.FromJson(File.ReadAllText(start.ArgumentList[1]), out _);
                        return true;
                    };
                    try
                    {
                        Assert.StartsWith("The game starts", records.TryCityState("underSiege", "citySquare", night: true), StringComparison.Ordinal);
                        Assert.Equal((0x19, 32, 22), (started!.Card, started.Place, started.Hour));
                        Assert.Equal(new ScenarioCityState(project.Id, "underSiege", 32), Assert.Single(started.CityStates!));
                        records.TryCityState("underSiege", "villageSquare", night: false);
                        Assert.Equal(0x85, started.Card);
                        Assert.Equal(started.Place, Assert.Single(started.CityStates!).Place);
                        records.TryCityStateArrival("underSiege");
                        Assert.Equal(CardDispatcher.OverlandMap, started.Card);
                        Assert.NotNull(started.MapSquare);
                    }
                    finally
                    {
                        RecordsTry.StartProcessForTests = stand;
                    }

                    // the phrases in the card editor
                    shell.Show(ShellPart.CardsKey);
                    var editor = Assert.IsType<CardEditorView>(shell.Page);
                    editor.Show(card, page.Id);
                    GuideShots.Settle();
                    Assert.Contains("The state", Texts());
                    GuideShots.Reveal(window, "The state", top: true);
                    shots.Save(window, "a-city-state-begins");
                }
                finally
                {
                    window.Close();
                }
            }, CancellationToken.None);
        });
    }
}
