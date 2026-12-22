using System.Text.Json.Nodes;
using Avalonia.Controls;
using Avalonia.VisualTree;
using Darklands.Content;
using Darklands.Simulation;
using Darklands.Simulation.Mods;
using Darklands.Simulation.Overland;
using Darklands.Workshop.CardEditor;
using Darklands.Workshop.MapPicker;
using Darklands.Workshop.RecordsPage;
using Darklands.Workshop.Shell;

namespace Darklands.Workshop.Tests;

/// <summary>
/// A card's spots on the travel map in the Workshop (docs/MODS.md "Map events"): the edits of mod.json's <c>mapEvents</c>, the form with
/// its map in the card editor, where the other pages say them, and the Try beside the spot. With DARKLANDS_WORKSHOP_GUIDE_SHOTS set to
/// a folder the forms are saved there as pictures.
/// </summary>
[Collection(WorkshopWindowTests.Collection)]
public sealed class MapEventEditorTests
{
    [Fact]
    public void ASpotIsAddedChangedAndTakenOut()
    {
        var story = StoryWays.Of(null);
        JsonObject Do(StoryEdit edit)
        {
            Assert.Null(edit.Refused);
            return story = edit.Story!;
        }
        JsonObject Spot() => StoryWays.MapEvents(story, 366)[0].Event;
        Do(StoryWays.AddMapEvent(story, 366, 152, 410));
        Assert.Equal("""{"id":"card366","at":[152,410],"within":1,"card":366,"when":"any","repeat":"once"}""", Spot().ToJsonString());
        Do(StoryWays.AddMapEvent(story, 366, 10, 20));
        Assert.Equal(["card366", "card366-2"], StoryWays.MapEvents(story, 366).Select(e => (string)e.Event["id"]!));
        // each field; what is the default is left out of the file
        Do(StoryWays.SetMapEvent(story, 0, "at", new JsonArray(153, 411)));
        Do(StoryWays.SetMapEvent(story, 0, "within", 3));
        Do(StoryWays.SetMapEvent(story, 0, "when", "night"));
        Do(StoryWays.SetMapEvent(story, 0, "chance", 40));
        Do(StoryWays.SetMapEvent(story, 0, "repeat", "days"));
        Do(StoryWays.SetMapEvent(story, 0, "days", 7));
        Do(StoryWays.SetMapEvent(story, 0, "mark", true));
        Do(StoryWays.SetCondition(story, "mapEvents", 0, "at(city:12)"));
        Assert.Equal("""{"id":"card366","at":[153,411],"within":3,"card":366,"when":"night","repeat":{"days":7},"chance":40,"mark":true,"if":"at(city:12)"}""", Spot().ToJsonString());
        Do(StoryWays.SetMapEvent(story, 0, "chance", 100));
        Do(StoryWays.SetMapEvent(story, 0, "mark", false));
        Do(StoryWays.SetMapEvent(story, 0, "repeat", "once"));
        Do(StoryWays.SetCondition(story, "mapEvents", 0, null));
        Assert.Equal("""{"id":"card366","at":[153,411],"within":3,"card":366,"when":"night","repeat":"once"}""", Spot().ToJsonString());
        // what is refused, in words
        foreach (var refused in new[]
        {
            StoryWays.AddMapEvent(story, 40, 1, 2), StoryWays.SetMapEvent(story, 0, "within", 11), StoryWays.SetMapEvent(story, 0, "when", "dusk"), StoryWays.SetMapEvent(story, 0, "chance", 0),
            StoryWays.SetMapEvent(story, 0, "days", 366), StoryWays.SetMapEvent(story, 5, "within", 1), StoryWays.RemoveMapEvent(story, 5), StoryWays.SetCondition(story, "mapEvents", 5, null),
        })
        {
            Assert.NotNull(refused.Refused);
        }
        // the card is met on the map: a saved game reopens there; and every list of ways says it
        Assert.Equal(CardWords.TravelMap, StoryWays.SavesAsFollowing(story, 366, 2));
        var cards = new[] { ModCard.Of(new JsonObject { ["number"] = 366, ["pages"] = new JsonArray() }) };
        Assert.Contains("it comes up at 2 spots on the travel map", CardWords.FoundSentence(story, cards, 366), StringComparison.OrdinalIgnoreCase);
        Assert.Contains("at a spot on the map", ModCards.HowReached(story, cards, 366), StringComparison.Ordinal);
        Assert.Equal(2, ModCards.WhereShown(story, cards, 366).Count);
        var box = Assert.Single(StoryMap.Of(cards, story, _ => null).Boxes, b => b.Key == StoryMap.SpotsKey);
        Assert.Equal(2, box.Rows.Count);
        Assert.All(box.Rows, row => Assert.Equal(StoryMap.CardKey(366), row.LinkTo));
        Do(StoryWays.RemoveMapEvent(story, 0));
        Assert.Equal("card366-2", (string?)Spot()["id"]);
    }

    /// <summary>Every kind of spot has a start beside it: on free land, outside the circle, from which the party can walk into it.</summary>
    [Fact]
    public void ATryStartsBesideTheSpot()
    {
        if (GameFolder.Files is not { } files)
        {
            return;
        }
        var game = GameData.For(files);
        var squares = MapSquares.For(game);
        var fit = squares.FitSquares(squares.MainLand);
        var places = game.World.CreateLocations();
        // free land all over, a city's own square with a circle round it, and an island's
        var spots = Enumerable.Range(0, 60).Select(i => (Spot: fit[i * (fit.Count / 60)], Within: i % 4))
            .Append(((places[64].X, places[64].Y), 6)).Append((squares.OutsideCity(2), 1)).ToList();
        foreach (var ((column, row), within) in spots)
        {
            var scenario = RecordsTry.MapEvent(squares, column, row, within, night: false, 0, "m");
            var (startColumn, startRow) = (scenario.MapSquare![0], scenario.MapSquare[1]);
            Assert.False(MapSquares.Within(column, row, startColumn, startRow, within), $"{column},{row}");
            Assert.True(MapSquares.Within(column, row, startColumn, startRow, within + 4));
            Assert.Equal(SquareKind.Land, squares.KindOf(startColumn, startRow));
            Assert.Contains(squares.Circle(column, row, within), s => squares.CanWalkTo(s.Column, s.Row, (startColumn, startRow)));
        }
    }

    [Fact]
    public async Task TheFormPicksTheSpotOnTheMapAndTriesIt()
    {
        if (GameFolder.Files is not { } files)
        {
            return;
        }
        var shots = new GuideShots();
        await GuideShots.InTemp("dl-map-event", async root =>
        {
            var folder = ModCardCheckTests.CopyExampleMod(Path.Combine(root, "mods", "wayside-shrine"));
            await WorkshopWindowTests.Session.Value.Dispatch(() =>
            {
                var shell = GuideShots.Shell(files.Root, out var window, 1500, 1200);
                try
                {
                    shell.OpenMod(folder);
                    shell.Show(ShellPart.CardsKey);
                    var editor = Assert.IsType<CardEditorView>(shell.Page);
                    var project = shell.Project!;
                    var number = editor.NewCard();
                    editor.ShowSettings(true);
                    editor.ShowWhere(true);
                    GuideShots.Settle();
                    List<string> Texts() => [.. window.GetVisualDescendants().OfType<TextBlock>().Select(t => t.Text ?? "")];
                    // the button puts a spot near the Try's city at once, one the party can walk to
                    GuideShots.ButtonOf(window, "+ At a spot on the map").RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
                    GuideShots.Settle();
                    var (index, spot) = Assert.Single(StoryWays.MapEvents(project.Story, number));
                    var id = (string)spot["id"]!;
                    var squares = MapSquares.For(project.Game);
                    (int Column, int Row) At() => ((int)StoryWays.MapEvents(project.Story, number)[0].Event["at"]![0]!, (int)StoryWays.MapEvents(project.Story, number)[0].Event["at"]![1]!);
                    Assert.True(squares.IsFit(At().Column, At().Row, squares.MainLand));
                    Assert.Equal(CardWords.TravelMap, project.ModCardOf(number)!.SavesAs);

                    // the map of the card's only spot is open; a click on it moves the spot, and the map stays where it was
                    var picker = editor.SpotPicker(id)!;
                    GuideShots.Reveal(window, "Comes up when the party is within", top: true);
                    picker.View.ZoomBy(1.4);
                    var looking = picker.View.Looking;
                    var other = squares.FitSquares(squares.MainLand).First(s => MapSquares.Within(At().Column, At().Row, s.Column, s.Row, 6) && !MapSquares.Within(At().Column, At().Row, s.Column, s.Row, 4));
                    Assert.True(picker.Choose(other.Column, other.Row));
                    GuideShots.Settle();
                    Assert.Equal(other, At());
                    var again = editor.SpotPicker(id)!;
                    Assert.NotSame(picker, again);
                    Assert.Equal(looking!.Value.Zoom, again.View.Looking!.Value.Zoom);
                    Assert.InRange(Math.Abs(looking.Value.Column - again.View.Looking.Value.Column), 0, 1);
                    // the sea is refused, with the reason under the map
                    Assert.False(again.Choose(2, 60));
                    Assert.Contains("Cannot be picked", again.Said, StringComparison.Ordinal);
                    Assert.Equal(other, At());

                    Assert.Null(project.EditStory(s => StoryWays.SetMapEvent(s, index, "within", 2), number));
                    Assert.Null(project.EditStory(s => StoryWays.SetMapEvent(s, index, "chance", 60), number));
                    Assert.Null(project.EditStory(s => StoryWays.SetMapEvent(s, index, "repeat", "days"), number));
                    Assert.Null(project.EditStory(s => StoryWays.SetMapEvent(s, index, "when", "night"), number));
                    editor.ShowWhere(true);
                    GuideShots.Settle();
                    Assert.Contains(Texts(), t => t.StartsWith("The dice are thrown once each time", StringComparison.Ordinal));
                    var mark = window.GetVisualDescendants().OfType<CheckBox>().Single(c => c.Content as string == "Show a mark on the player's travel map");
                    mark.IsChecked = true;
                    GuideShots.Settle();
                    Assert.True((bool?)StoryWays.MapEvents(project.Story, number)[0].Event["mark"]);
                    GuideShots.Reveal(window, "Comes up when the party is within", top: true);
                    shots.Save(window, "spot-on-the-map");

                    // the Try: the map by night, beside the spot
                    GameScenario? started = null;
                    editor.Tryer = scenario => { started = scenario(); return "The game starts: test."; };
                    editor.TryMapEvent(index);
                    Assert.Equal((CardDispatcher.OverlandMap, 22), (started!.Card, started.Hour));
                    Assert.False(MapSquares.Within(other.Column, other.Row, started.MapSquare![0], started.MapSquare[1], 2));

                    // folded, the spot is said in words
                    editor.ShowSpotMap(id, false);
                    GuideShots.Settle();
                    Assert.Null(editor.SpotPicker(id));
                    Assert.Contains(Texts(), t => t.StartsWith("The spot: ", StringComparison.Ordinal) && t.Contains(" of ", StringComparison.Ordinal));

                    // saved, the game's own check finds nothing wrong with it, and the road page lists it with its Try
                    project.Save();
                    var mod = ModFolder.From(ModFolders.Read(folder));
                    Assert.Empty(mod.Problems);
                    var entry = Assert.Single(mod.MapEvents);
                    Assert.Equal((2, 60, 30, EncounterTime.Night, true), (entry.Within, entry.Chance, entry.AgainDays, entry.When, entry.Mark));
                    shell.Show(ShellPart.RoadKey);
                    GuideShots.Settle();
                    Assert.Contains(Texts(), t => t.StartsWith($"card {number}: ", StringComparison.Ordinal) && t.EndsWith("within 2 squares, by night, 60 times in 100, again after 30 days, with a mark on the map", StringComparison.Ordinal));
                    GuideShots.Reveal(window, "At spots on the map", top: true);
                    shots.Save(window, "spots-on-the-road-page");
                    shell.Show(ShellPart.CardsKey);
                    (shell.Page as CardEditorView)!.ShowMap();
                    GuideShots.Settle();
                    shots.Save(window, "spots-on-the-story-map");
                }
                finally
                {
                    window.Close();
                }
            }, CancellationToken.None);
        });
    }

    /// <summary>
    /// A quest that leads to a spot, from the form to the Try: picked on the map or drawn, a warning while nothing waits there, the card
    /// put where the quest leads, and the game started beside the spot with the quest under way.
    /// </summary>
    [Fact]
    public async Task AQuestLeadsToASpotAndACardWaitsThere()
    {
        if (GameFolder.Files is not { } files)
        {
            return;
        }
        var shots = new GuideShots();
        await GuideShots.InTemp("dl-quest-spot", async root =>
        {
            var folder = ModCardCheckTests.CopyExampleMod(Path.Combine(root, "mods", "wayside-shrine"));
            await WorkshopWindowTests.Session.Value.Dispatch(() =>
            {
                var shell = GuideShots.Shell(files.Root, out var window, 1500, 1300);
                try
                {
                    shell.OpenMod(folder);
                    shell.Show(ShellPart.CardsKey);
                    var editor = Assert.IsType<CardEditorView>(shell.Page);
                    var project = shell.Project!;
                    var number = editor.NewCard();
                    Assert.Null(project.EditStory(s =>
                    {
                        var story = (JsonObject)s.DeepClone();
                        ((JsonObject)story["quests"]!)["delivery"] = JsonNode.Parse("""{ "title": "A parcel for $deliveryDestination", "giver": { "draw": "merchant" }, "journal": { "start": "$deliveryGiver sent us to $deliveryDestination." } }""");
                        return new StoryEdit(story, null, "a quest");
                    }));
                    List<string> Texts() => [.. window.GetVisualDescendants().OfType<TextBlock>().Select(t => t.Text ?? "")];
                    JsonObject? To() => QuestEdits.Quest(project.Story, "delivery")!["destination"] as JsonObject;
                    void Click(string words) => GuideShots.ButtonOf(window, words).RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
                    void Choose(string words) => window.GetVisualDescendants().OfType<RadioButton>().Single(b => (b.Content as TextBlock)?.Text == words)
                        .RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));

                    // a place, picked by a click beside it
                    shell.Show(ShellPart.StateKey);
                    shell.Records.ShowQuestMap("delivery", spot: false);
                    GuideShots.Settle();
                    var ulm = project.Game.World.CreateLocations().First(p => p.Name == "Ulm");
                    var places = shell.Records.QuestPicker!;
                    places.View.Centre(ulm.X, ulm.Y);
                    Assert.False(places.Choose(2, 60));
                    Assert.True(places.Choose(ulm.X + 1, ulm.Y + 2));
                    GuideShots.Settle();
                    Assert.Equal("{\"place\":\"city:" + ulm.Index + "\"}", To()!.ToJsonString());
                    GuideShots.Reveal(window, "Where to", top: true);
                    shots.Save(window, "quest-place-on-the-map");

                    // a spot of its own: land only
                    shell.Records.ShowQuestMap("delivery", spot: true);
                    GuideShots.Settle();
                    var squares = MapSquares.For(project.Game);
                    var spot = squares.FitSquares(squares.MainLand).First(s => MapSquares.Within(ulm.X, ulm.Y, s.Column, s.Row, 12) && !MapSquares.Within(ulm.X, ulm.Y, s.Column, s.Row, 9));
                    shell.Records.QuestPicker!.View.Centre(spot.Column, spot.Row);
                    Assert.False(shell.Records.QuestPicker!.Choose(ulm.X, ulm.Y));
                    Assert.True(shell.Records.QuestPicker!.Choose(spot.Column, spot.Row));
                    GuideShots.Settle();
                    Assert.Equal($"{{\"square\":[{spot.Column},{spot.Row}]}}", To()!.ToJsonString());
                    Assert.Contains(Texts(), t => t.StartsWith("Nothing waits there yet", StringComparison.Ordinal));
                    GuideShots.Reveal(window, "Where to", top: true);
                    shots.Save(window, "quest-spot-on-the-map");

                    // a random one
                    Choose("a random empty spot on the map");
                    GuideShots.Settle();
                    Assert.Equal("""{"random":"spot","distance":"near"}""", To()!.ToJsonString());
                    Click("Hide the map");
                    GuideShots.Settle();
                    Assert.Null(shell.Records.QuestPicker);
                    Assert.Contains(Texts(), t => t.Contains("a spot ", StringComparison.Ordinal) && t.StartsWith("To ", StringComparison.Ordinal));
                    GuideShots.Reveal(window, "Where to", top: true);
                    shots.Save(window, "quest-random-spot");

                    // the card at a spot, then where the quest leads
                    shell.Show(ShellPart.CardsKey);
                    editor = (CardEditorView)shell.Page!;
                    editor.Show(number, null);
                    editor.ShowSettings(true);
                    editor.ShowWhere(true);
                    Assert.Null(editor.AddMapEvent(number));
                    Assert.Null(editor.SetSpotAt(0, "delivery"));
                    GuideShots.Settle();
                    Assert.Equal("""{"quest":"delivery"}""", StoryWays.MapEvents(project.Story, number)[0].Event["at"]!.ToJsonString());
                    Assert.Null(project.EditStory(s => StoryWays.SetMapEvent(s, 0, "mark", true), number));
                    editor.ShowWhere(true);
                    GuideShots.Settle();
                    Assert.Contains(Texts(), t => t.StartsWith("The spot: where the quest “A parcel for ‹destination›” leads.", StringComparison.Ordinal));
                    GuideShots.Reveal(window, "Comes up when the party is within", top: true);
                    shots.Save(window, "card-where-the-quest-leads");

                    // its Try: the quest under way to a fit spot, the party beside it
                    void Beside(GameScenario started)
                    {
                        Assert.Equal(CardDispatcher.OverlandMap, started.Card);
                        var quest = Assert.Single(started.ModQuests!, q => q.Id == "delivery");
                        Assert.Equal("active", quest.Status);
                        var (column, row) = (quest.DestinationSquare![0], quest.DestinationSquare[1]);
                        Assert.True(squares.IsFit(column, row, squares.MainLand));
                        Assert.True(MapSquares.Within(column, row, started.MapSquare![0], started.MapSquare[1], 5));
                    }
                    GameScenario? started = null;
                    editor.Tryer = scenario => { started = scenario(); return "The game starts: test."; };
                    editor.TryMapEvent(0);
                    Beside(started!);
                    // a card's Try with the party right at the spot
                    editor.TryQuest("delivery", "active");
                    editor.TryQuestDestination("delivery", TryDestination.Here);
                    editor.TryAt(32, null, false);
                    var card = project.ModCardOf(number)!;
                    var arrival = editor.TryScenario(card, card.Pages[0]);
                    Assert.True(arrival.ModEncounter);
                    Assert.NotNull(arrival.ModQuests!.Single().DestinationSquare);
                    editor.ShowSettings(false);
                    editor.Show(number, card.Pages[0].Id);
                    editor.ShowTry(true);
                    GuideShots.Reveal(window, "The mod's quests", top: true);
                    shots.Save(window, "try-at-the-spot");

                    // saved: no problem, no warning of a spot where nothing waits; the road page lists it and tries it
                    project.Save();
                    var mod = ModFolder.From(ModFolders.Read(folder));
                    Assert.Empty(mod.Problems);
                    Assert.DoesNotContain(mod.Warnings, w => w.Contains("no map event", StringComparison.Ordinal));
                    Assert.Equal(new MapSpot.QuestDestination(mod.Source.Id, "delivery"), Assert.Single(mod.MapEvents).At);
                    shell.Show(ShellPart.RoadKey);
                    GuideShots.Settle();
                    Assert.Contains(Texts(), t => t.StartsWith($"card {number}: where the quest “delivery” leads", StringComparison.Ordinal));
                    shell.Show(ShellPart.StateKey);
                    GuideShots.Settle();
                    Assert.DoesNotContain(Texts(), t => t.StartsWith("Nothing waits there yet", StringComparison.Ordinal));
                }
                finally
                {
                    window.Close();
                }
            }, CancellationToken.None);
        });
    }
}
