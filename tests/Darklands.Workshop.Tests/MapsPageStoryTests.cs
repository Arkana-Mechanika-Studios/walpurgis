using System.Text.Json.Nodes;
using Avalonia.Controls;
using Avalonia.VisualTree;
using Darklands.Content;
using Darklands.Content.Maps;
using Darklands.Core.Time;
using Darklands.Simulation;
using Darklands.Simulation.Mods;
using Darklands.Workshop.CardEditor;
using Darklands.Workshop.Maps;
using Darklands.Workshop.RecordsPage;
using Darklands.Workshop.Shell;
using static Darklands.Workshop.Tests.MapsPageTests;

namespace Darklands.Workshop.Tests;

/// <summary>
/// What the page of maps changes of the mod's story (the cards on coming to a place, when the ships sail, the game's quests on the map), the
/// author's small map, taking a whole map out, the Trys that start on a map, and what a saved game remembers of one. The lands are made up
/// for the tests. With DARKLANDS_WORKSHOP_GUIDE_SHOTS set to a folder the panels are saved there as pictures (4c-b2-*).
/// </summary>
[Collection(WorkshopWindowTests.Collection)]
public sealed class MapsPageStoryTests
{
    // the two widths the pages are looked at
    private static void Shoot(Window window, string words, string name)
    {
        var shots = new GuideShots();
        if (!shots.On)
        {
            return;
        }
        foreach (var width in new[] { 900, 1280 })
        {
            window.Width = width;
            Settle();
            if (!Texts(window).Contains(words))
            {
                // (on a narrow window the map's panel waits behind its button)
                Press(window, "About the map");
            }
            GuideShots.Reveal(window, words, top: true);
            shots.Save(window, $"4c-b2-{name}{(width == 900 ? "-900" : "")}");
        }
    }

    internal static IEnumerable<string> Texts(Window window) =>
        window.GetVisualDescendants().OfType<TextBlock>().Where(t => t.IsEffectivelyVisible).Select(t => t.Text ?? "");

    internal static void Press(Window window, string words)
    {
        GuideShots.ButtonOf(window, words).RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
        Settle();
    }

    // a mod with a map to which ships sail from a harbour at home
    internal static async Task<(MapsPage Page, OwnSpot Town, OwnSpot Nameless)> WithMap(ModShell shell, string author)
    {
        var land = MadeUpLand.Of(120, 220, 6, 12);
        var page = await BringIn(shell, land.Write(Path.Combine(author, "northland"), land.World(homeCity: Harbour)));
        var spots = page.Map!.Spots;
        return (page, spots.First(s => s is { IsTown: true, Id: not null }), spots.First(s => s.Id is null && !s.IsTown));
    }

    [Fact]
    public Task ThePanelHasTheStoryOfAPlace() => OnNewMod("dl-map-panel-story", async (shell, window, author) =>
    {
        var (page, town, nameless) = await WithMap(shell, author);
        var project = page.Project;

        // a new card on coming to a place without a code: the code, the card and the arrival are one step
        page.Choose(nameless.Number, centre: true);
        var number = page.MakeArrivalCard(nameless);
        Assert.True(number > 0);
        Assert.Equal(ShellPart.CardsKey, shell.Current);
        shell.Show(ShellPart.MapsKey);
        await Walked(page);
        var code = page.Map!.Spot(nameless.Number)!.Id;
        Assert.NotNull(code);
        Assert.Equal($"northland:{code}", (string?)Assert.Single(StoryWays.Arrivals(project.Story, number)).Arrival["at"]);
        project.Undo();
        Assert.Empty(project.CardJson);
        Assert.Null(project.Maps.Single().Spot(nameless.Number)!.Id);
        project.Redo();
        page.Refresh();

        // a second one there, asked before the first
        shell.Show(ShellPart.CardsKey);
        var second = shell.CardEditor!.NewCard();
        shell.Show(ShellPart.MapsKey);
        await Walked(page);
        Assert.Null(page.AddArrival(page.Map!.Spot(nameless.Number)!, second));
        Assert.Null(page.EditStory(s => StoryWays.MoveArrival(s, 1, -1, project.Id)));
        Assert.Equal([second, number], StoryWays.ArrivalsAt(project.Story, $"northland:{code}", project.Id).Select(a => (int)a.Arrival["card"]!));
        Settle();
        Assert.Contains(Texts(window), t => t.StartsWith("A card without a condition is always shown. The party finds", StringComparison.Ordinal));
        Shoot(window, "On coming here", "arrivals");

        // the ships wait for a condition; the Try of the crossing makes it hold
        project.EditStory(s => StoryWays.NewStateValue(s, "invited", "flag", perPlace: false));
        page.Choose(null, centre: false);
        Assert.Null(page.EditStory(s => StoryWays.AddPassage(s, "northland", "state.invited")));
        Settle();
        Assert.Contains("The ships sail only once this holds:", Texts(window));
        var (crossing, cannot) = page.CrossingScenario(Harbour);
        Assert.Equal(("", Harbour, null), (cannot, crossing.Place, crossing.Map));
        Assert.Equal(("invited", 1), (Assert.Single(crossing.ModValues!).Name, crossing.ModValues![0].Value));
        Shoot(window, "Who can come here", "passages");

        // it begins on a day when the ship sails, and the panel names it: also when the ships wait for a month, and never when they never
        // sail
        await Walked(page);
        Assert.InRange(crossing.DayOfYear!.Value, RecordsTry.FirstDayOfYear, RecordsTry.FirstDayOfYear + 4);
        string Named(int day) => $"In {page.HomeName(Harbour)} it is {MapWords.Day(day)}, when the ship sails, unless you choose a day.";
        Assert.Contains(Named(crossing.DayOfYear.Value), Texts(window));
        Assert.Null(page.EditStory(s => StoryWays.SetPassage(s, 0, "month == 9")));
        await Walked(page);
        var inOctober = page.CrossingScenario(Harbour).Scenario.DayOfYear!.Value;
        Assert.InRange(inOctober, 274, 277);
        Assert.Contains(Named(inOctober), Texts(window));
        Assert.Null(page.EditStory(s => StoryWays.SetPassage(s, 0, "month == 12")));
        await Walked(page);
        Assert.Null(page.CrossingScenario(Harbour).Scenario.DayOfYear);
        Assert.DoesNotContain(Texts(window), t => t.Contains("when the ship sails", StringComparison.Ordinal));
        page.Time = new MapTryTime(DayOfYear: 200);
        Assert.Equal(200, page.CrossingScenario(Harbour).Scenario.DayOfYear);
        page.Time = new MapTryTime();
        Assert.Null(page.EditStory(s => StoryWays.SetPassage(s, 0, "state.invited")));

        // a quest of the game switched off, and on again: what runs is not written
        Assert.Null(page.EditStory(s => StoryWays.SwitchQuest(s, "northland", "dragons", on: false)));
        Assert.Equal("""{"dragons":false}""", project.MapEntry("northland")!["gameQuests"]!.ToJsonString());
        Shoot(window, "The game's quests here", "quests");
        Assert.Null(page.EditStory(s => StoryWays.SwitchQuest(s, "northland", "dragons", on: true)));
        Assert.Null(project.MapEntry("northland")!["gameQuests"]);

        project.Save();
        var mod = ModFolder.From(ModFolders.Read(project.Folder));
        Assert.Empty(mod.Problems);
        Assert.Equal(2, mod.Arrivals.Count);
        Assert.NotNull(town);
    });

    [Fact]
    public Task ThePanelHasTheSmallMap() => OnNewMod("dl-map-small", async (shell, window, author) =>
    {
        var (page, _, _) = await WithMap(shell, author);
        var land = page.Map!.Land!;
        Shoot(window, "The small map (F6)", "small-map");

        // the sheet has the good size, and is a picture the game takes
        var sheet = Path.Combine(author, "sheet.png");
        Assert.Null(page.SaveSheet(sheet));
        var (width, height) = SmallMapPreview.GoodSize(land);
        var read = Darklands.Rendering.PngCodec.Read(sheet);
        Assert.Equal((width, height), (read.Width, read.Height));
        Assert.True(read.Argb.Distinct().Count() is 2 or 3);
        Assert.Null(page.BringSmallMap(sheet));
        Assert.Equal("sheet.png", (string?)page.Map!.Json!["smallMap"]);
        Assert.NotNull(page.Map.Sound!.SmallMap);
        // what is no picture is refused with its name, and changes nothing
        var text = Path.Combine(author, "coast.png");
        File.WriteAllText(text, "no picture");
        Assert.StartsWith("coast.png cannot be used", page.BringSmallMap(text), StringComparison.Ordinal);
        Assert.Equal("sheet.png", (string?)page.Map!.Json!["smallMap"]);

        // an own picture covers the land and nothing round it
        var preview = page.SmallMaps!;
        var red = new Darklands.Rendering.RgbaImage(4, 4, [.. Enumerable.Repeat(0xFFFF0000u, 16)]);
        var (plain, own) = (preview.Draw(page.Map, null, page.SizeOf), preview.Draw(page.Map, red, page.SizeOf));
        Assert.Equal(plain.Pixels[0], own.Pixels[0]);
        Assert.DoesNotContain(0xFFFF0000u, plain.Pixels);
        Assert.Contains(0xFFFF0000u, own.Pixels);
    });

    [Fact]
    public Task EveryTryStartsWhereItCounts() => OnNewMod("dl-map-try", async (shell, window, author) =>
    {
        var (page, town, nameless) = await WithMap(shell, author);
        var project = page.Project;
        var full = $"{project.Id}:northland";
        shell.Show(ShellPart.CardsKey);
        var editor = shell.CardEditor!;
        var number = editor.NewCard();
        ModCard Card() => project.ModCardList.Single(c => c.Number == number);
        GameScenario Scenario() => editor.TryScenario(Card(), Card().Pages[0]);
        GameScenario? started = null;
        editor.Tryer = scenario => { started = scenario(); return "The game starts: test."; };

        // at home as before
        editor.TryAt(5, null, night: false);
        Assert.Equal((null, 5), (Scenario().Map, Scenario().Place));
        // a town of the map, then a place without a code, which gets none from a Try
        editor.TryIn($"northland:{town.Id}");
        Assert.Equal((full, town.Number), (Scenario().Map, Scenario().Place));
        editor.TryIn(PlaceLand.WithoutCode("northland", nameless.Number));
        Assert.Equal((full, nameless.Number), (Scenario().Map, Scenario().Place));
        Assert.Null(project.Maps.Single().Spot(nameless.Number)!.Id);

        // a value kept per place is set where the Try starts, and a quest leads to a place of either land
        Assert.Null(project.EditStory(s => StoryWays.NewQuest(s, "delivery")));
        Assert.Null(project.EditStory(s => StoryWays.NewStateValue(s, "seen", "flag", perPlace: true)));
        Assert.Null(project.EditStory(s =>
        {
            var changed = (JsonObject)s.DeepClone();
            changed["quests"]!["delivery"]!["destination"] = new JsonObject { ["random"] = new JsonArray("city"), ["distance"] = "near" };
            return new StoryEdit(changed, null, "Leads to a city");
        }));
        editor.Show(number, Card().Pages[0].Id);
        editor.TryQuest("delivery", "active");
        ScenarioQuest Quest() => Assert.Single(Scenario().ModQuests!);
        editor.TryQuestDestination("delivery", TryDestination.Here);
        Assert.Equal(nameless.Number, Quest().Destination);
        editor.TryQuestDestination("delivery", $"northland:{town.Id}");
        Assert.Equal((null, $"{full}:{town.Id}"), (Quest().Destination, Quest().DestinationAt));
        editor.TryQuestDestination("delivery", "city:12");
        Assert.Equal((12, "home"), (Quest().Destination, Quest().DestinationMap));
        editor.TryAt(5, null, night: false);
        Assert.Equal((12, null), (Quest().Destination, Quest().DestinationMap));
        editor.TryQuestDestination("delivery", $"northland:{town.Id}");
        editor.TryIn(PlaceLand.WithoutCode("northland", nameless.Number));
        editor.ShowTry(true);
        Settle();
        Assert.Contains(window.GetVisualDescendants().OfType<PlaceChoice>(), c => c.IsEffectivelyVisible && c.Shown.StartsWith(nameless.Name, StringComparison.Ordinal));
        Assert.DoesNotContain(window.GetVisualDescendants().OfType<PlaceChoice>(), c => c.Shown.Contains(PlaceLand.CodeToCome, StringComparison.Ordinal));
        Shoot(window, "Where", "try");
        editor.ShowTry(false);
        editor.TryAt(5, null, night: false);
        editor.TryQuestDestination("delivery", null);

        // an encounter that counts on the map only is tried there, although the Try stands at home; one at home, although it stands there
        Assert.Null(project.EditStory(s => StoryWays.AddEncounter(s, number), number));
        Assert.Null(project.EditStory(s => StoryWays.SetCondition(s, "encounters", 0, "world(northland)"), number));
        Assert.Equal(full, project.StartForOne(["world(northland)"], TryStart.AtHome(5), 5) is var there ? $"{project.Id}:{there.Land}" : "");
        editor.TryEncounter(number, night: false);
        Assert.Equal(full, started!.Map);
        Assert.InRange(started.Place!.Value, 0, Darklands.Core.World.Location.CityCount - 1);
        editor.TryIn($"northland:{town.Id}");
        Assert.Null(project.EditStory(s => StoryWays.SetCondition(s, "encounters", 0, null), number));
        editor.TryEncounter(number, night: false);
        Assert.Equal((null, 5), (started.Map, started.Place));
        Assert.Null(project.EditStory(s => StoryWays.SetCondition(s, "encounters", 0, "(world(home) or world(northland))"), number));
        editor.TryEncounter(number, night: false);
        Assert.Equal((full, town.Number), (started.Map, started.Place));

        // a line on a menu, from the card and from the list of all lines, and a card on a date
        Assert.Null(project.EditStory(s => StoryWays.AddLine(s, number, "citySquare"), number));
        Assert.Null(project.EditStory(s => StoryWays.SetCondition(s, "attachments", 0, "world(northland)"), number));
        editor.TryAt(5, null, night: false);
        editor.TryLine("citySquare", night: false);
        Assert.Equal(full, started.Map);
        Assert.InRange(started.Place!.Value, 0, Darklands.Core.World.Location.CityCount - 1);
        Assert.Null(project.EditStory(s => StoryWays.AddEvent(s, number), number));
        project.Save();
        var date = Assert.Single(project.Events().Events);
        GameScenario Dated(string? condition, TryStart at)
        {
            Assert.Null(project.EditStory(s => StoryWays.SetCondition(s, "events", 0, condition), number));
            return RecordsTry.EventIn(project, date, project.StartForEvent(date.Id, at, 5));
        }
        Assert.Equal((null, 5), (Dated(null, new("northland", town.Number)).Map, Dated(null, TryStart.AtHome(5)).Place));
        var due = Dated("world(northland)", new("northland", town.Number));
        Assert.Equal((full, date.Id), (due.Map, Assert.Single(due.ModEvents!).Id));
        Assert.InRange(due.Place!.Value, 0, Darklands.Core.World.Location.CityCount - 1);

        // a town of the map asked for goes before the choice; a place no map has any more is none
        Assert.Equal(new TryStart("northland", town.Number), project.StartFor($"at(northland:{town.Id})", TryStart.AtHome(5), 5));
        Assert.Null(project.StartOf("northland:nobody"));
        Assert.Contains("(The Northland)", project.StartWords(new("northland", town.Number)), StringComparison.Ordinal);

        // what the scenario names the game finds: the quest leads there
        project.Save();
        Assert.Empty(ModFolder.From(ModFolders.Read(project.Folder)).Problems);
    });

    [Fact]
    public void ASavedGameSaysWhatItKnowsOfTheMaps()
    {
        var file = (JsonObject)JsonNode.Parse("""
            {
              "maps": {
                "on": { "map": "my-mod:northland", "name": "The Northland", "place": "Isleham" },
                "lands": {
                  "my-mod:northland": { "party": { "at": "isle", "square": [30, 41] }, "values": { "my-mod": { "places": { "old-mill": { "seen": 1 } } } } },
                  "other:land": { "values": { "other": { "places": { "x": { "seen": 1 } } } } }
                }
              },
              "state": { "my-mod": { "ahead": { "my-mod:skerry": { "places": { "haven": { "seen": 2 } } } } } }
            }
            """)!;
        var read = SavedMaps.Of(file, "my-mod");
        Assert.Equal(new SavedOnMap("my-mod:northland", "The Northland", "Isleham", "isle", (30, 41)), read.On);
        Assert.Equal([new("my-mod:northland", "old-mill", "seen", 1, false), new("my-mod:skerry", "haven", "seen", 2, true)], read.Values);
        Assert.Equal(["isle", "old-mill"], read.Codes["my-mod:northland"]);
        Assert.True(read.Knows("my-mod"));
        Assert.False(read.Knows("my"));
        // whatever a file holds instead, nothing breaks
        foreach (var odd in new[] { "{}", """{"maps":[]}""", """{"maps":{"on":3,"lands":{"a:b":1}},"state":[]}""", """{"maps":{"on":{"map":"a:b"},"lands":{"a:b":{"party":[1],"values":[2],"places":7}}}}""" })
        {
            Assert.Empty(SavedMaps.Of((JsonObject)JsonNode.Parse(odd)!, "a").Values);
        }
    }

    [Fact]
    public Task TheSavedGamesOfTheTrySayWhereThePartyIs() => OnNewMod("dl-map-saves", async (shell, window, author) =>
    {
        var (page, town, nameless) = await WithMap(shell, author);
        var project = page.Project;
        var full = $"{project.Id}:northland";
        SavedMaps Saved(string? at, (int, int)? square, params string[] codes) =>
            new(new(full, "The Northland", town.Name, at, square), [], new Dictionary<string, IReadOnlyList<string>> { [full] = codes });
        var inTown = Saved(town.Id, null, town.Id!, $"{nameless.Kind}@{nameless.At!.Value.Column},{nameless.At.Value.Row}");
        Assert.Equal($"in {town.Name} (The Northland)", RecordsView.WhereSaved(project, inTown.On!));
        Assert.Empty(RecordsView.NotFitting(project, inTown));
        Assert.StartsWith("in The Northland, on the road", RecordsView.WhereSaved(project, Saved(null, nameless.At).On!), StringComparison.Ordinal);
        Assert.Contains("“old-mill”", Assert.Single(RecordsView.NotFitting(project, Saved(null, null, "old-mill"))), StringComparison.Ordinal);
        Assert.Contains("mine without a code", Assert.Single(RecordsView.NotFitting(project, Saved(null, null, "mine@61,80"))), StringComparison.Ordinal);

        // on the page: a mod that keeps nothing of its own is there with its map alone, and "Show it" goes to the place
        var saves = Directory.CreateDirectory(Path.Combine(author, "saves")).FullName;
        QuestPageTests.FakeSave(saves, "DKSAVE0.SAV", "beyond the sea", new GameDate(14, 22, 3, 1488));
        File.WriteAllText(Path.Combine(saves, Darklands.Persistence.ModdedSaves.CompanionOf("DKSAVE0.SAV")), $$"""
            { "format": 1, "maps": { "on": { "map": "{{full}}", "name": "The Northland", "place": "{{town.Name}}" }, "lands": { "{{full}}": {
              "party": { "at": "{{town.Id}}" }, "values": { "{{project.Id}}": { "places": { "{{town.Id}}": { "crowned": 1 }, "old-mill": { "crowned": 1 } } } } } } } }
            """);
        shell.Records.SavesFolder = saves;
        shell.Show(ShellPart.StateKey);
        Settle();
        Assert.Contains($"saved in {town.Name} (The Northland)", Texts(window));
        Assert.Contains($"On The Northland: crowned at {town.Name} = 1, crowned at “old-mill” = 1", Texts(window));
        Assert.Contains(Texts(window), t => t.Contains("no place of The Northland has this code", StringComparison.Ordinal));
        if (new GuideShots().On)
        {
            GuideShots.Reveal(window, $"saved in {town.Name} (The Northland)", top: true);
            new GuideShots().Save(window, "4c-b2-saved");
        }
        Press(window, "Show it");
        Assert.Equal((ShellPart.MapsKey, town.Number), (shell.Current, shell.Maps!.Chosen?.Number));

        // the whole map gone
        Assert.Null(project.TakeOutMap("northland"));
        Assert.Contains("no map “northland”", Assert.Single(RecordsView.NotFitting(project, inTown)), StringComparison.Ordinal);
    });

    /// <summary>
    /// The mod's only map is gone and its stories name it still: every page opens, says so and lets the modder take the name out.
    /// </summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public Task EveryPageOpensWithoutTheMapItsStoriesName(bool byHand) => OnNewMod("dl-map-gone", async (shell, window, author) =>
    {
        var (page, town, _) = await WithMap(shell, author);
        var project = page.Project;
        var isle = $"northland:{town.Id}";
        shell.Show(ShellPart.CardsKey);
        var card = shell.CardEditor!.NewCard();
        const string If = "world(northland) and at(ISLE) and reputation(ISLE) >= 3 and state.fame(ISLE) > 1";
        Assert.Null(project.EditStory(_ => new StoryEdit((JsonObject)JsonNode.Parse($$"""
            {
              "maps": {{project.Story["maps"]!.ToJsonString()}},
              "state": { "fame": { "kind": "counter", "scope": "place" } },
              "attachments": [ { "at": "citySquare", "card": {{card}}, "text": "Look", "if": "{{If}}" } ],
              "encounters": [ { "terrain": ["road"], "card": {{card}}, "weight": 1, "if": "{{If}}" } ],
              "events": [ { "id": "day", "card": {{card}}, "on": { "day": 24, "month": 6 }, "where": "city", "if": "{{If}}" } ],
              "mapEvents": [ { "id": "near", "at": "ISLE", "within": 1, "card": {{card}}, "when": "any", "repeat": "once" },
                { "id": "spot", "at": { "world": "northland", "square": [30, 41] }, "within": 1, "card": {{card}}, "mark": true },
                { "id": "led", "at": { "quest": "far" }, "within": 1, "card": {{card}} } ],
              "quests": { "far": { "title": "Far", "destination": { "place": "ISLE" }, "journal": { "start": "Go" } },
                "wide": { "title": "Wide", "destination": { "world": "northland", "square": [30, 41] }, "journal": { "start": "Go" } } },
              "cityStates": { "plague": { "title": "Plague", "arrival": {{card}}, "in": ["ISLE"],
                "dates": [ { "from": { "day": 1, "month": 5 }, "until": { "day": 24, "month": 9 } } ] } },
              "arrivals": [ { "at": "ISLE", "card": {{card}} } ],
              "passages": [ { "to": "northland", "if": "world(home)" } ]
            }
            """.Replace("ISLE", isle, StringComparison.Ordinal))!, null, "Stories")));
        Assert.Null(project.EditCard(card, c =>
        {
            var changed = (JsonObject)c.DeepClone();
            changed["pages"]![0]!["choices"] = new JsonArray(new JsonObject
            {
                ["text"] = "Aboard", ["if"] = $"at({isle})",
                ["do"] = new JsonArray(new JsonObject { ["fame"] = 1, ["at"] = isle }, new JsonObject { ["sail"] = "northland", ["to"] = town.Id }),
            });
            return new CardEdit(changed, null, "A voyage");
        }));
        shell.Save();
        if (byHand)
        {
            var file = Path.Combine(project.Folder, "mod.json");
            var root = JsonNode.Parse(File.ReadAllText(file))!.AsObject();
            root.Remove("maps");
            File.WriteAllText(file, root.ToJsonString());
            project.TakeFromDisk();
        }
        else
        {
            Assert.Null(project.TakeOutMap("northland"));
        }
        Assert.Empty(project.MapIds);
        shell.Refresh();
        foreach (var part in new[] { ShellPart.OverviewKey, ShellPart.CardsKey, ShellPart.StateKey, ShellPart.RoadKey, ShellPart.CitiesKey, ShellPart.MapsKey, "new:place" })
        {
            shell.Show(part);
            Settle();
            if (part == ShellPart.CardsKey)
            {
                var editor = Assert.IsType<CardEditorView>(shell.Page);
                editor.Show(card);
                editor.ShowSettings(true);
                editor.ShowWhere(true);
                editor.ShowSpotMap("spot", true);
                Settle();
                editor.ShowTry(true);
                Settle();
            }
            // every list of places opens too, and its button for the map
            foreach (var choice in window.GetVisualDescendants().OfType<PlaceChoice>().ToList())
            {
                choice.Flyout!.ShowAt(choice);
                Settle();
                choice.ShowMap();
                Settle();
                choice.Flyout.Hide();
            }
            if (part == ShellPart.CardsKey)
            {
                Assert.Contains(window.GetVisualDescendants().OfType<PlaceChoice>(), c => c.Lands.Count == 0 && c.Shown == $"{isle} (its map is not in the mod)");
                ((CardEditorView)shell.Page!).ShowMap();
                Settle();
            }
        }
        shell.Check();
        Settle();
        // each thing that names the map is told, by the map's name
        var told = project.Check().Select(f => f.Message).ToList();
        Assert.All(["arrival #1", "map event \"near\"", "map event \"spot\"", "quest \"wide\"", "passage #1", "this town or place"],
            what => Assert.Contains(told, t => t.Contains(what, StringComparison.Ordinal) && t.Contains("\"northland\"", StringComparison.Ordinal)));
        // the map is back with one Undo, and the button says the place's name again
        if (!byHand)
        {
            project.Undo();
            shell.Refresh();
            Assert.Equal(["northland"], project.MapIds);
        }
    });

    [Fact]
    public Task AMapTakenOutIsPutAsideAndComesBack() => OnNewMod("dl-map-out", async (shell, window, author) =>
    {
        var (page, town, _) = await WithMap(shell, author);
        var project = page.Project;
        var folder = Path.Combine(project.Folder, "world", "northland");
        File.WriteAllText(Path.Combine(folder, "notes.txt"), "my notes");
        shell.Show(ShellPart.CardsKey);
        var card = shell.CardEditor!.NewCard();
        Assert.Null(project.EditStory(s => StoryWays.AddArrival(s, card, $"northland:{town.Id}"), card));
        Assert.Null(project.EditStory(s => StoryWays.AddPassage(s, "northland", "world(home)")));
        shell.Save();
        shell.Show(ShellPart.MapsKey);
        await Walked(page);
        // changed here and not saved: it goes along
        Assert.Null(project.EditMap("northland", m => MapEdits.NameOfMap(m, "The Far North")).Refused);
        page.Refresh();
        var world = project.MapTexts().Single(t => t.Key.EndsWith("world.json", StringComparison.Ordinal)).Value;
        var named = project.NamesOfMap("northland");
        Assert.Equal([$"a card on coming to a place (card {card})", "a passage of the ships"], named);

        // it asks first, and says what names it
        page.Choose(null, centre: false);
        Settle();
        Press(window, "Take this map out…");
        Assert.Contains("northland", project.MapIds);
        Assert.Contains(Texts(window), t => t.Contains("a passage of the ships", StringComparison.Ordinal));
        Assert.Contains(Texts(window), t => t.Contains("asleep", StringComparison.Ordinal));
        Shoot(window, "Take The Far North out of the mod?", "take-out");
        Press(window, "Leave it");
        Press(window, "Take this map out…");
        Press(window, "Take it out");
        Assert.Empty(project.MapIds);
        // until the Save the files are where they were, and are not offered as a map nobody uses
        Assert.True(File.Exists(Path.Combine(folder, "world.json")));
        Assert.Equal(["northland"], project.MapsTakenOut);
        Assert.Empty(project.MapsNotNamed());
        Assert.Contains(Texts(window), t => t.Contains("was taken out of the mod", StringComparison.Ordinal));
        project.Undo();
        Assert.Empty(project.MapsTakenOut);
        project.Redo();

        // open in another program: the mod is saved without the map, and the files wait
        using (File.Open(Path.Combine(folder, "land.txt"), FileMode.Open, FileAccess.Read, FileShare.Read))
        {
            shell.Save();
            Assert.True(File.Exists(Path.Combine(folder, "notes.txt")));
            Assert.Contains("the next Save tries again", Assert.Single(project.MapsOutWords), StringComparison.Ordinal);
            Assert.Null(StoryWays.Of(JsonNode.Parse(File.ReadAllText(Path.Combine(project.Folder, "mod.json")))!.AsObject())["maps"]);
        }
        shell.Save();
        Assert.False(Directory.Exists(Path.Combine(project.Folder, "world")));
        var aside = Assert.Single(Directory.GetDirectories(Path.Combine(PutAsideCopy.Root, "maps taken out")));
        Assert.Equal(["land.txt", "notes.txt", "world.json"], Directory.GetFiles(Path.Combine(aside, "northland")).Select(f => Path.GetFileName(f)!).Order(StringComparer.Ordinal));
        Assert.Contains("The Far North", File.ReadAllText(Path.Combine(aside, "northland", "world.json")), StringComparison.Ordinal);
        // it is no copy of a mod: nothing offers it at the start, and nothing clears it
        Assert.Empty(PutAsideCopy.All());
        // what still names the map, Check says
        Assert.Contains(project.Check(), f => f.Message.Contains("northland", StringComparison.Ordinal));

        // Undo after the Save: the files are back with all that was in the folder, and what was put aside stays
        project.Undo();
        page.Refresh();
        await Walked(page);
        Assert.Equal("The Far North", page.Map!.Name);
        Assert.Equal("my notes", File.ReadAllText(Path.Combine(folder, "notes.txt")));
        Assert.Equal(world, project.MapTexts().Single(t => t.Key.EndsWith("world.json", StringComparison.Ordinal)).Value);
        Assert.True(Directory.Exists(aside));
        shell.Save();
        Assert.False(project.Dirty);
        Assert.Empty(project.Check());

        // out and saved once more; brought in from where it was put, it has its codes again, which nothing calls given up
        Assert.Null(project.TakeOutMap("northland"));
        shell.Save();
        Assert.False(Directory.Exists(folder));
        await BringIn(shell, Path.Combine(aside, "northland", "world.json"));
        Assert.Contains(town.Id, shell.Maps!.Map!.Draft.Ids());
        shell.Save();
        Assert.True(File.Exists(Path.Combine(folder, "world.json")));
        Assert.Empty(project.Check());
        // taken back to the moment it was out: its files go aside again, into a folder of their own
        project.Undo();
        Assert.Equal(["northland"], project.MapsTakenOut);
        shell.Save();
        Assert.False(Directory.Exists(folder));
        Assert.Equal(3, Directory.GetDirectories(Path.Combine(PutAsideCopy.Root, "maps taken out")).Length);
    });
}
