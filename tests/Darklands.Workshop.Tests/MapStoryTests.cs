using System.Text.Json.Nodes;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using Darklands.Content;
using Darklands.Simulation;
using Darklands.Simulation.Mods;
using Darklands.Workshop.CardEditor;
using Darklands.Workshop.MediaPage;
using Darklands.Workshop.RecordsPage;
using Darklands.Workshop.Shell;
using static Darklands.Workshop.Tests.MapsPageTests;

namespace Darklands.Workshop.Tests;

/// <summary>
/// The mod's stories in a mod with a map of its own (docs/MODS.md "Naming a land and a place"): the phrases that name a land or a place on a
/// map, the voyages, the cards on coming to a place, the lands a way in counts in, the spots and the quests on a map. The lands are made up
/// for the tests. What the forms write is read again by the game's own reader. With DARKLANDS_WORKSHOP_GUIDE_SHOTS set to a folder the forms
/// are saved there as pictures (4c-b-*).
/// </summary>
[Collection(WorkshopWindowTests.Collection)]
public sealed class MapStoryTests
{
    private static readonly PlaceLand Northland = new("northland", "The Northland",
        [new("northland:isle", "Isleham (town)"), new("northland:mere", "Mereford (town)"), new("northland:#95", "Oldbarrow (village), gets a code when picked")],
        [new("isle", "Isleham"), new("mere", "Mereford")], ShipsCome: true) { Mod = "north-mod", TownCount = 2 };

    // an island no ships of its own sail to
    private static readonly PlaceLand Skerry = new("skerry", "Skerry", [new("skerry:haven", "Haven (town)")], [new("haven", "Haven")], ShipsCome: false) { Mod = "north-mod", TownCount = 1 };

    private static readonly PhraseNames Names = PhraseNames.None with
    {
        Cities = [new("city:0", "Aachen"), new("city:12", "Bremen")], State = [new("fame", "counter", PerPlace: true), new("seen", "flag", PerPlace: false)], Maps = [Northland, Skerry],
    };

    // the two widths the pages are looked at
    private static void Shoot(Window window, string name)
    {
        var shots = new GuideShots();
        shots.Save(window, $"4c-b-{name}");
        if (shots.On)
        {
            window.Width = 900;
            Settle();
            shots.Save(window, $"4c-b-{name}-900");
            window.Width = 1280;
            Settle();
        }
    }

    private static JsonNode Written(params JsonObject[] clauses)
    {
        var written = CardPhrases.WriteCondition(clauses);
        Assert.Null(written.Refused);
        return written.Value!;
    }

    [Theory]
    [InlineData("world(northland)", "northland", false)]
    [InlineData("not world(home)", "home", true)]
    [InlineData("(world(home) or world(northland))", "home northland", false)]
    [InlineData("not (world(home) or world(northland))", "home northland", true)]
    public void ALandAskedForIsAPhrase(string text, string lands, bool negate)
    {
        var clause = Assert.Single(CardPhrases.Clauses(text));
        Assert.Equal((CardPhrases.LandClause, lands, negate), ((string?)clause["kind"], (string?)clause["lands"], (bool?)clause["negate"]));
        Assert.Equal(text, (string?)Written(clause));
        var shown = CardPhrases.ClausePieces(clause, first: true, Names).OfType<HelpChoice>().Last();
        Assert.Equal(lands, shown.Selected);
        Assert.Contains(shown.Options, o => o.Value == lands && !o.Words.Contains("northland", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("at(northland:isle)", "place")]
    [InlineData("not at(north-mod:northland:isle)", "place")]
    [InlineData("reputation(northland:isle) >= 10", "compare")]
    [InlineData("reputation(city:12) < 5", "compare")]
    [InlineData("state.fame(northland:isle) > 3", "compare")]
    [InlineData("state.fame(old-mill:mill) == 3", "compare")]
    public void APlaceOfAnyLandIsAPhraseWithItsButton(string text, string kind)
    {
        var clause = Assert.Single(CardPhrases.Clauses(text));
        Assert.Equal(kind, (string?)clause["kind"]);
        Assert.Equal(text, (string?)Written(clause));
        Assert.Single(CardPhrases.ClausePieces(clause, first: true, Names).OfType<PhraseSpot>());
        // a mod without a map keeps its plain list
        Assert.Empty(CardPhrases.ClausePieces(clause, first: true, Names with { Maps = [] }).OfType<PhraseSpot>());
    }

    [Fact]
    public void TheMoreThatIsAskedStaysOneCondition()
    {
        var clauses = CardPhrases.Clauses("(world(home) or world(northland)) and state.seen and reputation(northland:isle) >= 10");
        Assert.Equal([CardPhrases.LandClause, "flag", "compare"], clauses.Select(c => (string?)c["kind"]));
        Assert.Equal("(world(home) or world(northland)) and state.seen and reputation(northland:isle) >= 10", (string?)Written([.. clauses]));
        // the land is offered with a map only
        Assert.Contains(CardPhrases.KindsFor(Names), k => k.Kind == CardPhrases.LandClause);
        Assert.Equal(CardPhrases.ClauseKinds, CardPhrases.KindsFor(PhraseNames.None));
        // in words
        Assert.Equal("the party is in the game's lands and the standing at Isleham ≥ 3",
            CardWords.Expression("world(home) and reputation(northland:isle) >= 3", word => word == "northland:isle" ? "Isleham" : null));
    }

    [Fact]
    public void TheVoyageIsPickedInTwoListsAndEndsTheCard()
    {
        var added = CardPhrases.AddEffect(null, "sail", Names).Value;
        Assert.Equal("""{"sail":"northland"}""", added!.ToJsonString());
        PhraseChange Set(JsonNode? effects, string field, string value) => CardPhrases.ChangeEffect(effects, CardPhrases.Rows(effects)[0], field, JsonValue.Create(value), Names);
        var isle = Set(added, "to", "isle").Value;
        Assert.Equal("""{"sail":"northland","to":"isle"}""", isle!.ToJsonString());
        // another land has other towns: the town goes, or is one of the new land when no ships of its own sail there
        Assert.Equal("""{"sail":"home"}""", Set(isle, "sail", "home").Value!.ToJsonString());
        Assert.Equal("""{"sail":"skerry","to":"haven"}""", Set(isle, "sail", "skerry").Value!.ToJsonString());
        Assert.Equal("""{"sail":"northland"}""", Set(isle, "to", "").Value!.ToJsonString());
        // nothing comes after it: what is added stands before, and it is not moved up
        var two = CardPhrases.AddEffect(isle, "fame", Names).Value;
        Assert.Equal(["fame", "sail"], Assert.IsType<JsonArray>(two).Select(e => ((JsonObject)e!).First().Key));
        Assert.NotNull(CardPhrases.AddEffect(two, "sail", Names).Refused);
        Assert.NotNull(CardPhrases.MoveEffect(two, CardPhrases.Rows(two)[1], 0).Refused);
    }

    /// <summary>
    /// A town without a code stands in the list; none is taken for the modder where that would leave the voyage without a code.
    /// </summary>
    [Fact]
    public void AVoyageMayGoToATownThatHasNoCodeYet()
    {
        var nameless = PlaceLand.WithoutCode("skerry", 3);
        var bare = Skerry with { Towns = [new(nameless, "Nesting" + PlaceLand.CodeToCome)] };
        var names = Names with { Maps = [bare] };
        var added = CardPhrases.AddEffect(null, "sail", names).Value;
        Assert.Equal("{\"sail\":\"skerry\"}", added!.ToJsonString());
        var towns = CardPhrases.EffectPieces(added, CardPhrases.Rows(added)[0], names).OfType<HelpChoice>().Single(c => c.Field == "to");
        Assert.Equal(["(choose the town)", "Nesting" + PlaceLand.CodeToCome], towns.Options.Select(o => o.Words));
        // one with a code goes before it
        var both = Skerry with { Towns = [.. bare.Towns, .. Skerry.Towns] };
        Assert.Equal("{\"sail\":\"skerry\",\"to\":\"haven\"}", CardPhrases.AddEffect(null, "sail", Names with { Maps = [both] }).Value!.ToJsonString());
    }

    /// <summary>
    /// The member picked is written as the number the check wants, in what is given and in what is asked; the words stay words.
    /// </summary>
    [Theory]
    [InlineData("to", "2", "2")]
    [InlineData("to", "party", "\"party\"")]
    public void AMemberIsWrittenAsItsNumber(string field, string picked, string written)
    {
        var skill = CardPhrases.AddEffect(null, "addSkill", Names).Value;
        Assert.NotNull(skill);
        var changed = CardPhrases.ChangeEffect(skill, CardPhrases.Rows(skill)[0], field, JsonValue.Create(picked), Names).Value!;
        Assert.Equal(written, changed[field]!.ToJsonString());
    }

    /// <summary>A card asks for a place of a land it does not count in: it never comes up there, and the land is offered.</summary>
    [Theory]
    [InlineData("at(northland:isle)", "home", "northland")]
    [InlineData("at(northland:isle)", "home northland", "")]
    [InlineData("at(north-mod:northland:isle) and state.seen", "home", "northland")]
    [InlineData("at(city:12)", "northland", "home")]
    [InlineData("not at(northland:isle)", "home", "")]
    [InlineData("reputation(northland:isle) >= 10", "home", "")]
    [InlineData("at(other-mod:far:isle)", "home", "")]
    public void ALandMissingForAPlaceIsNamed(string condition, string lands, string missing) =>
        Assert.Equal(missing, string.Join(' ', StoryWays.LandsMissing(condition, lands.Split(' '), [Northland, Skerry]).Select(m => m.Land)));

    /// <summary>The spots of each land stand in a box of their own on the story map, wide enough for their words.</summary>
    [Fact]
    public void TheStoryMapNamesTheLandOfItsSpots()
    {
        var story = (JsonObject)JsonNode.Parse("""
            { "mapEvents": [ { "id": "a", "card": 366, "at": [10, 20] }, { "id": "b", "card": 366, "at": { "world": "northland", "square": [3, 4] } } ] }
            """)!;
        const string Words = "Open country, about half a day north-east of Isleham";
        var boxes = StoryMap.Of([ModCard.Of(Voyager())], story, _ => null, spots: _ => Words,
            lands: spot => StoryWays.LandOfSpot(spot, [Northland]) == "northland" ? ("northland", "The Northland") : null).Boxes;
        Assert.Equal("At spots on the map", boxes.Single(b => b.Key == StoryMap.SpotsKey).Title);
        var there = boxes.Single(b => b.Key == StoryMap.SpotsKey + ":northland");
        Assert.Equal(("At spots in The Northland", 1), (there.Title, Assert.Single(there.Rows).Page));
        Assert.True(there.Width > Words.Length * 6.4 + 34);
    }

    private static JsonObject Voyager() => (JsonObject)JsonNode.Parse("""
        { "number": 366, "pages": [
          { "id": "quay", "text": "The ship lies ready.", "options": [ { "text": "Go aboard.", "next": "rest" }, { "text": "Stay.", "next": "previous" } ] },
          { "id": "rest", "text": "The voyage is long.", "next": "previous" } ] }
        """)!;

    [Fact]
    public void AVoyageAsksWhereTheCardGoesWhenNoShipSails()
    {
        var sails = CardEdits.SetEffects(Voyager(), 0, 0, JsonNode.Parse("""{ "sail": "northland" }"""), [], "Voyage").Card!;
        var option = sails["pages"]![0]!["options"]![0]!;
        // the page it led to cannot follow in another land: it is for when no ship sails
        Assert.Equal((null, "rest"), ((string?)option["next"], (string?)option["otherwise"]));
        var rows = StoryBoard.Of(ModCard.Of(sails)).Boxes.SelectMany(b => b.Rows).Where(r => r.Page == 0 && r.Option == 0).ToList();
        Assert.Equal(["Go aboard.", "if no ship sails"], rows.Select(r => r.Label));
        Assert.DoesNotContain(rows, r => r.Broken);
        // the voyage taken out, the choice leads on as before
        var back = CardEdits.SetEffects(sails, 0, 0, null, [], "No voyage").Card!["pages"]![0]!["options"]![0]!;
        Assert.Equal(("rest", null), ((string?)back["next"], (string?)back["otherwise"]));
    }

    [Fact]
    public void AnEntryCountsInTheLandsChosen()
    {
        PlaceLand[] maps = [Northland, Skerry];
        var story = (JsonObject)JsonNode.Parse("""{ "encounters": [ { "card": 366, "terrain": ["road"], "if": { "state": "seen" } } ] }""")!;
        JsonNode? If() => story["encounters"]![0]!["if"];
        void Switch(string land, string? refused = null)
        {
            var edit = StoryWays.SwitchLand(story, "encounters", 0, land, maps);
            Assert.Equal(refused is null, edit.Refused is null);
            story = edit.Story ?? story;
        }
        Assert.Equal([PlaceLand.Home], StoryWays.LandsOf(If(), maps).Lands);
        Switch(PlaceLand.Home, refused: "in one land at least");
        Switch("northland");
        Assert.Equal("(world(home) or world(northland)) and state.seen", (string?)If());
        Assert.Equal([PlaceLand.Home, "northland"], StoryWays.LandsOf(If(), maps).Lands);
        Switch(PlaceLand.Home);
        Assert.Equal("world(northland) and state.seen", (string?)If());
        // at home only it asks for no land, as every entry before there were maps
        Switch(PlaceLand.Home);
        Switch("northland");
        Assert.Equal("state.seen", (string?)If());
        // what the chips cannot say they leave to the condition's own phrases
        foreach (var odd in new[] { "not world(home)", "world(other:land)", "state.seen or world(northland)", "world(home) and world(northland)" })
        {
            Assert.Empty(StoryWays.LandsOf(odd, maps).Lands);
        }
    }

    [Fact]
    public void ArrivalsKeepTheirOrderAtEachPlace()
    {
        var story = new JsonObject();
        void Do(StoryEdit edit)
        {
            Assert.Null(edit.Refused);
            story = edit.Story!;
        }
        foreach (var (card, at) in new[] { (366, "northland:isle"), (367, "skerry:haven"), (368, "north-mod:northland:isle"), (369, "northland:isle") })
        {
            Do(StoryWays.AddArrival(story, card, at));
        }
        int[] Cards(string at) => [.. StoryWays.ArrivalsAt(story, at, "north-mod").Select(a => (int)a.Arrival["card"]!)];
        Assert.Equal([366, 368, 369], Cards("northland:isle"));
        Do(StoryWays.MoveArrival(story, 3, -1, "north-mod"));
        Assert.Equal([366, 369, 368], Cards("northland:isle"));
        Do(StoryWays.MoveArrival(story, 0, 1, "north-mod"));
        Assert.Equal([369, 366, 368], Cards("northland:isle"));
        Assert.Equal([367], Cards("skerry:haven"));
        Assert.NotNull(StoryWays.MoveArrival(story, 1, 1, "north-mod").Refused);
        Do(StoryWays.SetCondition(story, "arrivals", 0, "state.seen"));
        Assert.Equal("""{"at":"northland:isle","card":369,"if":"state.seen"}""", StoryWays.Arrivals(story, 369)[0].Arrival.ToJsonString());
        // said wherever the ways to a card are said
        var cards = new[] { ModCard.Of(new JsonObject { ["number"] = 369, ["pages"] = new JsonArray() }) };
        Assert.Contains("on coming to Isleham", CardWords.FoundSentence(story, cards, 369, _ => "Isleham"), StringComparison.Ordinal);
        Assert.Contains("on coming to northland:isle", ModCards.HowReached(story, cards, 369), StringComparison.Ordinal);
        var box = Assert.Single(StoryMap.Of(cards, story, _ => null, places: _ => "Isleham").Boxes, b => b.Key == StoryMap.ArrivalsKey);
        Assert.Equal((4, "coming to Isleham"), (box.Rows.Count, box.Rows[0].Label));
        Assert.Equal(CardWords.TravelMap, StoryWays.SavesAsFollowing(story, 369, 2));
        for (var i = 0; i < 4; i++)
        {
            Do(StoryWays.RemoveArrival(story, 0));
        }
        Assert.False(story.ContainsKey("arrivals"));
    }

    /// <summary>
    /// The check reads the story as the game does: a value only an arrival or a ship asks for is read, and the tiles and the small map of a
    /// map are not pictures no card names.
    /// </summary>
    [Fact]
    public void TheCheckKnowsTheShipsTheArrivalsAndTheTiles()
    {
        var root = Directory.CreateTempSubdirectory("dl-map-check").FullName;
        try
        {
            var folder = Path.Combine(root, "isles");
            var map = Path.Combine(folder, "world", "northland");
            var land = MadeUpLand.Of(120, 220, 6, 12);
            land.Write(map, land.World(homeCity: Harbour, more: " \"tiles\": \"tiles\","));
            MapTilesPageTests.Tile(Path.Combine(map, "tiles", "PICS"), "MAPICONS.PIC#r9c0.png", 0x1E4A22);
            File.WriteAllText(Path.Combine(folder, ModFolders.ManifestName), $$"""
                {
                  "spec": 1, "id": "isles", "name": "The isles", "version": "1.0.0", "description": "A test.", "authors": ["Test"], "licence": "MIT",
                  "engine": ">=1.3.0 <2.0.0", "kinds": ["cards", "world"], "maps": { "northland": {} },
                  "state": { "heard": { "kind": "flag" }, "seen": { "kind": "flag" }, "idle": { "kind": "flag" } },
                  "arrivals": [ { "at": "northland:{{land.Towns[0].Id}}", "card": 366, "if": "not state.seen" } ],
                  "passages": [ { "to": "northland", "if": "state.heard" } ],
                  "cards": [ { "number": 366, "savesAs": 12, "pages": [ { "id": "a", "text": "Land.", "next": 12,
                    "do": [ { "set": "heard", "to": true }, { "set": "seen", "to": true }, { "set": "idle", "to": true } ] } ] } ]
                }
                """);
            var mod = ModFolder.From(ModFolders.Read(folder));
            Assert.Empty(mod.Problems);
            Assert.True(mod.Maps.Single().Tiles is not null, string.Join("\n", mod.Warnings));
            var unread = ModCardCheck.Notes(mod, "isles", folder).Where(n => n.ToString().Contains("no card reads it", StringComparison.Ordinal)).ToList();
            Assert.Contains("idle", Assert.Single(unread).ToString(), StringComparison.Ordinal);
            var media = ModMedia.Read(folder);
            Assert.Empty(media.Pictures);
            var (problems, notes) = media.Check();
            Assert.Empty(problems.Concat(notes));
            // a picture of the mod nobody names is noted as before
            MapTilesPageTests.Tile(Path.Combine(folder, "pictures"), "quay.png", 0x1E4A22);
            Assert.NotEmpty(ModMedia.Read(folder).Check().Notes);
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    /// <summary>The forms of a card with a map in the mod: what they write, the game reads without a word.</summary>
    [Fact]
    public Task ACardIsBoundToAMapInTheEditor() => OnNewMod("dl-map-story", async (shell, window, author) =>
    {
        var land = MadeUpLand.Of(120, 220, 6, 12);
        await BringIn(shell, land.Write(Path.Combine(author, "northland"), land.World(homeCity: Harbour)));
        var project = shell.Project!;
        shell.Show(ShellPart.CardsKey);
        var editor = Assert.IsType<CardEditorView>(shell.Page);
        var number = editor.NewCard();
        editor.ShowSettings(true);
        editor.ShowWhere(true);
        Settle();
        List<PlaceChoice> Choices() => [.. window.GetVisualDescendants().OfType<PlaceChoice>()];
        IEnumerable<string> Texts() => window.GetVisualDescendants().OfType<TextBlock>().Select(t => t.Text ?? "");

        // on coming to a place that has no code: it gets one as it is picked, and one Ctrl+Z takes back both
        var spots = project.Maps.Single().Spots;
        var nameless = spots.First(s => s.Id is null);
        Choices().Single(c => c.Shown.StartsWith("+ On coming", StringComparison.Ordinal)).Choose(PlaceLand.WithoutCode("northland", nameless.Number));
        Settle();
        var code = project.Maps.Single().Spots.First(s => s.Number == nameless.Number).Id;
        Assert.NotNull(code);
        var arrival = Assert.Single(StoryWays.Arrivals(project.Story, number)).Arrival;
        Assert.Equal($"northland:{code}", (string?)arrival["at"]);
        Assert.Contains(Choices(), c => c.Shown.StartsWith(nameless.Name, StringComparison.Ordinal) && c.Shown.EndsWith("The Northland", StringComparison.Ordinal));
        project.Undo();
        Assert.Null(project.Maps.Single().Spots.First(s => s.Number == nameless.Number).Id);
        Assert.Empty(StoryWays.Arrivals(project.Story, number));
        project.Redo();
        editor.ShowWhere(true);
        Settle();

        // its Try stands beside the place, on that map
        GameScenario? started = null;
        editor.Tryer = scenario => { started = scenario(); return "The game starts: test."; };
        editor.TryArrival(0);
        Assert.Equal(($"{project.Id}:northland", CardDispatcher.OverlandMap), (started!.Map, started.Card));
        Assert.InRange(Math.Abs(started.MapSquare![1] - nameless.At!.Value.Row), 0, 12);

        // a place picked on the land's own map, by a click
        var town = spots.First(s => s is { IsTown: true, Id: not null });
        GuideShots.Reveal(window, "On coming to", top: true);
        Shoot(window, "arrival");
        var choice = Choices().First(c => c.Shown.StartsWith(nameless.Name, StringComparison.Ordinal));
        choice.ShowMap();
        Assert.True(choice.Map!.Choose(town.At!.Value.Column, town.At.Value.Row));
        Settle();
        Assert.Equal($"northland:{town.Id}", (string?)StoryWays.Arrivals(project.Story, number)[0].Arrival["at"]);

        // met in both lands
        Assert.Null(project.EditStory(s => StoryWays.AddEncounter(s, number), number));
        Assert.Null(editor.SwitchLand("encounters", 0, "northland"));
        Settle();
        Assert.Equal("(world(home) or world(northland))", (string?)project.Story["encounters"]![0]!["if"]);
        Assert.Contains("Met in", Texts());

        // a question that may name a place of either land: its list has a chip for each, and "here" stands with both
        Assert.Null(project.EditStory(s => StoryWays.SetCondition(s, "encounters", 0, "(world(home) or world(northland)) and reputation(city:12) >= 10"), number));
        editor.ShowWhere(true);
        foreach (var width in new[] { 900, 1280 })
        {
            window.Width = width;
            Settle();
            GuideShots.Reveal(window, "Met on the travel map on", top: true);
            var standing = Choices().First(c => c.Lands.Count == 2);
            standing.ShowLand(PlaceLand.Home);
            Assert.Equal("Bremen", standing.Shown);
            standing.Flyout!.ShowAt(standing);
            Settle();
            standing.ShowLand("northland");
            Settle();
            Assert.True(standing.Map is null && standing.Names is not null);
            new GuideShots().Save(window, $"4c-b-place-list{(width == 900 ? "-900" : "")}");
            standing.ShowMap();
            Settle();
            Assert.StartsWith("Picked now: Bremen", standing.Map!.Said, StringComparison.Ordinal);
            new GuideShots().Save(window, $"4c-b-place-map{(width == 900 ? "-900" : "")}");
            // a name typed that lies in the other land: the list says so, and a click goes there with the name
            // (opened again, the panel starts with the names)
            standing.Flyout.Hide();
            Settle();
            standing.Flyout.ShowAt(standing);
            standing.ShowLand(PlaceLand.Home);
            Assert.Null(standing.Map);
            standing.Names!.Search(town.Name);
            Settle();
            Assert.Equal(["Nothing has that name here.", $"In The Northland: {town.Name} (town) ›"], standing.Names.Entries);
            new GuideShots().Save(window, $"4h-place-elsewhere{(width == 900 ? "-900" : "")}");
            var found = standing.Names.GetVisualDescendants().OfType<ListBox>().Single();
            found.SelectedIndex = 1;
            Settle();
            Assert.Equal("northland", standing.Land);
            Assert.Contains($"{town.Name} (town)", standing.Names.Entries);
            Assert.DoesNotContain(standing.Names.Entries, e => e.StartsWith("In ", StringComparison.Ordinal));
            // and one that lies in neither
            standing.Names.Search("Nowhere at all");
            Assert.Equal(["Nothing has that name."], standing.Names.Entries);
            standing.Flyout.Hide();
            Settle();
        }

        // a spot on the map: the land, then its square; then a town by its name
        Assert.Null(editor.AddMapEvent(number));
        Assert.Null(editor.SetSpotAt(0, "", "northland"));
        Settle();
        var id = (string)project.Story["mapEvents"]![0]!["id"]!;
        var picker = editor.SpotPicker(id)!;
        Assert.Equal("northland", picker.Land);
        var free = project.GroundOf("northland")!.Squares is var squares ? squares.FitSquares(squares.MainLand)[5] : default;
        Assert.True(picker.Choose(free.Column, free.Row));
        Settle();
        Assert.Equal($$"""{"world":"northland","square":[{{free.Column}},{{free.Row}}]}""", project.Story["mapEvents"]![0]!["at"]!.ToJsonString());
        editor.TryMapEvent(0);
        Assert.Equal($"{project.Id}:northland", started.Map);
        Assert.Contains(Texts(), t => t.Contains("The Northland", StringComparison.Ordinal));
        GuideShots.Reveal(window, "Met on the travel map on", top: true);
        Shoot(window, "ways-in");
        GuideShots.Reveal(window, "Comes up when the party is within", top: true);
        Shoot(window, "spot");

        // the page's effects and questions
        editor.ShowSettings(false);
        editor.Edit(c => CardEdits.SetEffects(c, 0, null, JsonNode.Parse($$"""[ { "reputation": [1, 3], "at": "here" }, { "sail": "northland", "to": "{{town.Id}}" } ]"""), [], "Voyage"));
        editor.ShowPage(ModCard.Of(project.CardJson.Single()).Pages[0].Id);
        Settle();
        GuideShots.Reveal(window, "The party sails to", top: false);
        Shoot(window, "voyage");
        editor.Edit(c => CardEdits.SetEffects(c, 0, null, null, [], "No voyage"));
        editor.ShowMap();
        Settle();
        Shoot(window, "story-map");

        project.Save();
        var mod = ModFolder.From(ModFolders.Read(project.Folder));
        Assert.Empty(mod.Problems);
        Assert.Single(mod.Arrivals);
        Assert.Equal(new MapSpot.Square(free.Column, free.Row) { Map = $"{project.Id}:northland" }, Assert.Single(mod.MapEvents).At);
        Assert.Empty(project.CheckCards());
    });

    /// <summary>
    /// A place without a code picked on two pages has one code: a card's page that was open before the place got it, on the quests' page,
    /// names the same, and the quest still leads there. A place of a land the entry does not count in offers that land.
    /// </summary>
    [Fact]
    public Task APlacePickedTwiceKeepsItsCode() => OnNewMod("dl-map-code", async (shell, window, author) =>
    {
        var land = MadeUpLand.Of(120, 220, 6, 12);
        await BringIn(shell, land.Write(Path.Combine(author, "northland"), land.World(homeCity: Harbour)));
        var project = shell.Project!;
        shell.Show(ShellPart.CardsKey);
        var editor = Assert.IsType<CardEditorView>(shell.Page);
        var number = editor.NewCard();
        Assert.Null(project.EditStory(s => StoryWays.AddEncounter(s, number), number));
        Assert.Null(project.EditStory(s => StoryWays.SetCondition(s, "encounters", 0, "at(city:12)"), number));
        editor.ShowSettings(true);
        editor.ShowWhere(true);
        Settle();
        PlaceChoice Asked() => window.GetVisualDescendants().OfType<PlaceChoice>().First(c => c.Lands.Count == 2);
        var before = Asked();
        var nameless = project.Maps.Single().Spots.First(s => s.Id is null);
        var picked = PlaceLand.WithoutCode("northland", nameless.Number);

        // the quests' page gives it its code
        Assert.Null(project.EditStory(s => StoryWays.NewQuest(s, "delivery")));
        shell.Show(ShellPart.StateKey);
        Assert.IsType<RecordsView>(shell.Page).OpenQuest("delivery");
        Settle();
        window.GetVisualDescendants().OfType<PlaceChoice>().First().Choose(picked);
        Settle();
        var code = project.Maps.Single().Spots.First(s => s.Number == nameless.Number).Id;
        Assert.NotNull(code);

        // back at the card its list has the code; and the list made before picks the same place
        shell.Show(ShellPart.CardsKey);
        Settle();
        Assert.NotSame(before, Asked());
        before.Choose(picked);
        Settle();
        Assert.Equal(code, project.Maps.Single().Spots.First(s => s.Number == nameless.Number).Id);
        Assert.Equal($"northland:{code}", (string?)project.Story["quests"]!["delivery"]!["destination"]!["place"]);
        Assert.Equal($"at(northland:{code})", (string?)project.Story["encounters"]![0]!["if"]);

        // it counts at home only: the land is offered, and added
        var add = window.GetVisualDescendants().OfType<Button>().Single(b => b.Content is "+ Count in The Northland too"
            || b.GetVisualDescendants().OfType<TextBlock>().Any(t => t.Text == "+ Count in The Northland too"));
        GuideShots.Reveal(window, "Met on the travel map on", top: true);
        Shoot(window, "land-missing");
        add.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
        Settle();
        Assert.Equal($"(world(home) or world(northland)) and at(northland:{code})", (string?)project.Story["encounters"]![0]!["if"]);
    });

    /// <summary>
    /// On a map no ships sail to, a voyage that names no town is refused by the check, and its list asks for one. A town that has no code yet
    /// (a mistake in the map, which the check says) stands in it too: it gets its code as it is picked, and the voyage names it.
    /// </summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public Task AVoyageNamesItsTown(bool coded) => OnNewMod("dl-map-voyage", async (shell, window, author) =>
    {
        var land = MadeUpLand.Of(120, 220, 6, 12);
        var last = land.Towns.MaxBy(t => t.Name)!;
        await BringIn(shell, land.Write(Path.Combine(author, "northland"), land.World()));
        var project = shell.Project!;
        var number = project.Maps.Single().Spots.First(s => s.Id == last.Id).Number;
        if (!coded)
        {
            // taken out by hand, in the map's own file
            var file = Path.Combine(project.Folder, "world", "northland", "world.json");
            project.Save();
            File.WriteAllText(file, File.ReadAllText(file).Replace($"\"id\": \"{last.Id}\", \"name\"", "\"name\"", StringComparison.Ordinal));
            project.TakeFromDisk();
            Assert.Null(project.Maps.Single().Spots.First(s => s.Number == number).Id);
        }
        shell.Show(ShellPart.CardsKey);
        var editor = Assert.IsType<CardEditorView>(shell.Page);
        editor.NewCard();
        editor.Edit(c => CardEdits.SetEffects(c, 0, null, JsonNode.Parse("""{ "sail": "northland" }"""), [], "Voyage"));
        project.Save();
        if (coded)
        {
            Assert.Contains(project.CheckCards(), m => m.Text.Contains("needs a \"to\"", StringComparison.Ordinal));
        }

        editor.ShowPage(ModCard.Of(project.CardJson.Single()).Pages[0].Id);
        Settle();
        var list = window.GetVisualDescendants().OfType<ComboBox>().Single(c => c.ItemsSource is IEnumerable<string> words && words.Contains("(choose the town)"));
        list.SelectedIndex = list.ItemCount - 1;
        Settle();
        var town = project.Maps.Single().Spots.First(s => s.Number == number);
        Assert.NotNull(town.Id);
        Assert.Contains($"\"to\":\"{town.Id}\"", project.CardJson.Single().ToJsonString(), StringComparison.Ordinal);
        project.Save();
        Assert.Empty(project.CheckCards());
        // one step of the undo takes both back
        project.Undo();
        Assert.Equal(coded, project.Maps.Single().Spots.First(s => s.Number == number).Id is not null);
        Assert.DoesNotContain("\"to\"", project.CardJson.Single().ToJsonString(), StringComparison.Ordinal);
    });

    /// <summary>A quest leads to a place or a spot on a map from its form.</summary>
    [Fact]
    public Task AQuestLeadsToAMap() => OnNewMod("dl-map-quest", async (shell, window, author) =>
    {
        var land = MadeUpLand.Of(120, 220, 6, 12);
        await BringIn(shell, land.Write(Path.Combine(author, "northland"), land.World(homeCity: Harbour)));
        var project = shell.Project!;
        Assert.Null(project.EditStory(s => StoryWays.NewQuest(s, "delivery")));
        shell.Show(ShellPart.StateKey);
        var view = Assert.IsType<RecordsView>(shell.Page);
        view.OpenQuest("delivery");
        Settle();
        var town = project.Maps.Single().Spots.First(s => s is { IsTown: true, Id: not null });
        window.GetVisualDescendants().OfType<PlaceChoice>().First().Choose($"northland:{town.Id}");
        Settle();
        JsonNode Destination() => project.Story["quests"]!["delivery"]!["destination"]!;
        Assert.Equal($$"""{"place":"northland:{{town.Id}}"}""", Destination().ToJsonString());
        var leads = project.StoryQuests().Single(q => q.Id == "delivery").Destination!;
        Assert.Equal((town.Id, $"{project.Id}:northland"), (leads.OnAMap!.Value.Id, leads.OnAMap.Value.Map));

        // a spot: its land is chosen, then the square on that land's map
        // (the list stands on the land the quest leads to now)
        ComboBox Lands() => window.GetVisualDescendants().OfType<ComboBox>().First(c => c.ItemsSource is IEnumerable<string> words && words.Contains("The Northland"));
        Assert.Equal(1, Lands().SelectedIndex);
        foreach (var (index, shown) in new[] { (0, PlaceLand.Home), (1, "northland") })
        {
            Lands().SelectedIndex = index;
            Settle();
            Assert.Equal(shown, view.QuestPicker!.Land);
        }
        // nothing changed until a square is picked
        Assert.Equal($$"""{"place":"northland:{{town.Id}}"}""", Destination().ToJsonString());
        var picker = view.QuestPicker!;
        var squares = project.GroundOf("northland")!.Squares;
        var free = squares.FitSquares(squares.MainLand).First(s => squares.ForSpot(s.Column, s.Row).Problem is null);
        GuideShots.Reveal(window, "Where to", top: true);
        Shoot(window, "quest");
        Assert.True(picker.Choose(free.Column, free.Row));
        Settle();
        Assert.Equal($$"""{"world":"northland","square":[{{free.Column}},{{free.Row}}]}""", Destination().ToJsonString());
        Assert.Equal($"{project.Id}:northland", project.StoryQuests().Single().Destination!.SquareMap);
        project.Save();
        Assert.Empty(ModFolder.From(ModFolders.Read(project.Folder)).Problems);
    });
}
