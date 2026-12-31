using System.Text.Json.Nodes;
using Avalonia.Controls;
using Avalonia.VisualTree;
using Darklands.Content;
using Darklands.Core.Rules;
using Darklands.Workshop.CardEditor;
using Darklands.Workshop.RecordsPage;
using Darklands.Workshop.Shell;

namespace Darklands.Workshop.Tests;

/// <summary>
/// A new item, enemy type, potion or saint stays in the mod while anything there names it, and the Workshop says where: compared with the
/// game's own check, which leaves a mod out that names one it does not add.
/// </summary>
[Collection(WorkshopWindowTests.Collection)]
public sealed class RecordsStayWhileNamedTests
{
    // a mod with one card; the part of the story that names a new thing is put beside it, or in the card's place
    private const string Mill = """
        { "spec": 1, "id": "mill", "name": "The mill", "version": "1.0.0", "description": "A test.", "authors": ["Test"], "licence": "MIT",
          "engine": ">=1.3.0 <2.0.0", "kinds": ["cards", "items", "enemies", "saints", "formulae"],
          "cards": [ { "number": 367, "savesAs": 2, "name": "$Mill01", "picture": 4, "pages": [ { "id": "a", "text": "A.", "next": 2 } ] } ] }
        """;

    // the four new things of the mod, by the word the game's check has for the kind; the second saint is there to teach the first
    private static readonly IReadOnlyDictionary<string, (string Id, string Name)> Things = new Dictionary<string, (string, string)>
    {
        ["item"] = ("mill:token", "Token"), ["enemy"] = ("mill:keeper", "Keeper"), ["formula"] = ("mill:draught", "Draught"), ["saint"] = ("mill:patron", "Patron"),
    };

    private static string? Remove(RecordsProject project, string kind) => kind switch
    {
        "item" => project.RemoveNewItem(Things[kind].Id),
        "enemy" => project.RemoveNewEnemy(Things[kind].Id),
        "formula" => project.RemoveNewPotion(Things[kind].Id),
        _ => project.RemoveNewSaint(Things[kind].Id),
    };

    private static string Page(string words) => $$"""[{ "number": 366, "savesAs": 2, "name": "$Mill00", "picture": 4, "pages": [{ "id": "a", "text": "A.", {{words}} }] }]""";

    // what the game's check says of a thing the mod names and does not add
    private static List<string> Missed(RecordsProject project, string id) =>
        [.. project.Check().Where(f => f.Message.Contains("does not add", StringComparison.Ordinal) && (f.Where + f.Message).Contains(id, StringComparison.Ordinal)).Select(f => f.Message)];

    // a mod with the four things, saved, and its folder
    private static async Task With(Action<string, GameData> run)
    {
        if (GameFolder.Files is not { } files)
        {
            return;
        }
        await StoryBoardViewTests.InTempFolder("dl-stay-named", root =>
        {
            var folder = Directory.CreateDirectory(Path.Combine(root, "mill")).FullName;
            File.WriteAllText(Path.Combine(folder, "mod.json"), Mill);
            var game = GameData.For(files);
            var project = RecordsProject.Open(folder, game);
            Assert.Equal(Things["item"].Id, project.AddNewItem("Token", 60).Item?.Id);
            Assert.Equal(Things["enemy"].Id, project.AddNewEnemy("Keeper", 7).Enemy?.Id);
            Assert.Equal(Things["formula"].Id, project.AddNewPotion("Draught", 115).Potion?.Id);
            Assert.Equal(Things["saint"].Id, project.AddNewSaint("Patron", 41).Saint?.Id);
            Assert.Equal("mill:helper", project.AddNewSaint("Helper", 41).Saint?.Id);
            project.Save();
            run(folder, game);
            return Task.CompletedTask;
        });
    }

    /// <summary>Every place of the story that can name each kind, with the words the Workshop has for it.</summary>
    public static TheoryData<string, string, string, string> Named => new()
    {
        { "item", "cards", Page(""" "do": { "giveItem": "mill:token" }, "ifNoRoom": 2, "next": 2 """), "card 366" },
        { "item", "cards", Page(""" "do": { "takeItem": "mill:token" }, "next": 2 """), "card 366" },
        { "item", "cards", Page(""" "options": [{ "text": "...go.", "if": { "has": "mill:token" }, "next": 2 }, { "text": "...stay.", "next": 2 }] """), "card 366" },
        { "item", "cards", Page(""" "next": 2 }, { "id": "keep", "dungeon": { "kind": "castle", "foes": [{ "enemy": "enemy:7", "count": 3 }], "loot": [{ "item": "mill:token", "count": 2 }] }, "won": 2, "beaten": 2 """), "card 366" },
        { "item", "cards", Page(""" "next": 2 }, { "id": "keep", "dungeon": { "kind": "castle", "foes": [{ "enemy": "enemy:7", "count": 3 }], "object": { "item": "mill:token" } }, "won": 2, "beaten": 2 """), "card 366" },
        { "item", "quests", """{ "bell": { "title": "The bell", "reward": { "item": "mill:token" }, "journal": { "start": "Find it." } } }""", "a quest (The bell)" },
        { "item", "attachments", """[{ "at": "inn", "text": "...ask.", "card": 367, "if": { "has": "mill:token" } }]""", "a line on a menu (card 367)" },
        { "item", "encounters", """[{ "card": 367, "terrain": ["road"], "weight": 10, "if": { "has": "mill:token" } }]""", "a meeting on the road (card 367)" },
        { "item", "mapEvents", """[{ "id": "e", "card": 367, "at": [152, 410], "if": { "has": "mill:token" } }]""", "a spot on the map (card 367)" },
        { "item", "places", """{ "old-mill": { "name": "Old Mill", "kind": "ruins", "at": [152, 410], "if": { "has": "mill:token" } } }""", "a new place (Old Mill)" },
        { "item", "arrivals", """[{ "at": "other:land:isle", "card": 367, "if": { "has": "mill:token" } }]""", "a card on coming to a place (card 367)" },
        { "item", "passages", """[{ "to": "other:land", "if": { "has": "mill:token" } }]""", "a passage of the ships" },
        { "enemy", "cards", Page(""" "next": 2 }, { "id": "fight", "battle": { "foes": [{ "enemy": "mill:keeper", "count": 3 }] }, "won": 2, "beaten": 2 """), "card 366" },
        { "enemy", "cards", Page(""" "next": 2 }, { "id": "keep", "dungeon": { "kind": "castle", "foes": [{ "enemy": "mill:keeper", "count": 3 }] }, "won": 2, "beaten": 2 """), "card 366" },
        { "enemy", "cards", Page(""" "next": 2 }, { "id": "keep", "dungeon": { "kind": "castle", "foes": [{ "enemy": "enemy:7", "count": 3 }], "leader": { "enemy": "mill:keeper" } }, "won": 2, "beaten": 2 """), "card 366" },
        { "formula", "cards", Page(""" "do": { "teachFormula": "mill:draught", "grade": 1 }, "next": 2 """), "card 366" },
        { "formula", "cards", Page(""" "do": { "giveItem": "mill:draught" }, "ifNoRoom": 2, "next": 2 """), "card 366" },
        { "formula", "attachments", """[{ "at": "inn", "text": "...ask.", "card": 367, "if": { "knowsFormula": "mill:draught", "grade": 2 } }]""", "a line on a menu (card 367)" },
        { "formula", "quests", """{ "bell": { "title": "The bell", "reward": { "item": "mill:draught" }, "journal": { "start": "Find it." } } }""", "a quest (The bell)" },
        { "saint", "cards", Page(""" "do": { "teachSaint": "mill:patron" }, "next": 2 """), "card 366" },
        { "saint", "cards", Page(""" "do": { "saintHelps": "mill:patron" }, "next": 2 """), "card 366" },
        { "saint", "cards", Page(""" "do": { "saintHelps": [{ "teach": "mill:patron" }] }, "next": 2 """), "card 366" },
        { "saint", "attachments", """[{ "at": "inn", "text": "...ask.", "card": 367, "if": { "knows": "mill:patron" } }]""", "a line on a menu (card 367)" },
        { "saint", "events", """[{ "id": "e", "card": 367, "on": { "feast": "mill:patron" } }]""", "a card that comes on a date (card 367)" },
    };

    [Theory]
    [MemberData(nameof(Named))]
    public Task AThingStaysWhileTheStoryNamesIt(string kind, string part, string json, string where) => With((folder, game) =>
    {
        var (id, name) = Things[kind];
        var manifest = Path.Combine(folder, "mod.json");
        var root = (JsonObject)JsonNode.Parse(Mill)!;
        root[part] = JsonNode.Parse(json);
        if (part == "cards")
        {
            ((JsonArray)root[part]!).Add(JsonNode.Parse(Mill)!["cards"]![0]!.DeepClone());
        }

        // named: the game's check misses nothing, and the thing stays, with no step for Undo
        File.WriteAllText(manifest, root.ToJsonString());
        var project = RecordsProject.Open(folder, game);
        Assert.Empty(Missed(project, id));
        Assert.Equal($"The mod still names {name}, in {where}. Change that first.", Remove(project, kind));
        Assert.Empty(project.UndoSteps);
        // the other three are not named there, and go
        foreach (var other in Things.Keys.Where(k => k != kind))
        {
            Assert.Null(Remove(project, other));
        }

        // not named: it goes. Were the story as before, the game's check would now miss it
        File.WriteAllText(manifest, Mill);
        project = RecordsProject.Open(folder, game);
        Assert.Null(Remove(project, kind));
        Assert.Single(project.UndoSteps);
        project.Save();
        File.WriteAllText(manifest, root.ToJsonString());
        Assert.NotEmpty(Missed(RecordsProject.Open(folder, game), id));
    });

    /// <summary>Beside the story, one new thing can name another in one way only: a saint's help that teaches a new saint.</summary>
    [Fact]
    public Task ASaintStaysWhileAnotherSaintsHelpTeachesIt() => With((folder, game) =>
    {
        var patron = Things["saint"].Id;
        var project = RecordsProject.Open(folder, game);
        // teaching itself keeps nobody
        Assert.Null(project.SetNewSaintHelp(patron, [new SaintHelpBlock.Teach(patron)]));
        Assert.Null(project.RemoveNewSaint(patron));
        project.Undo();
        Assert.Null(project.SetNewSaintHelp("mill:helper", [new SaintHelpBlock.Teach(patron)]));
        Assert.Equal("The mod still names Patron, in a new saint's help (Helper). Change that first.", project.RemoveNewSaint(patron));
        project.Save();
        Assert.Empty(Missed(project, patron));

        // the file with the helper alone: the game's check misses the patron
        var saints = Path.Combine(folder, "records", "saints.json");
        var file = (JsonObject)JsonNode.Parse(File.ReadAllText(saints), documentOptions: new() { CommentHandling = System.Text.Json.JsonCommentHandling.Skip })!;
        Assert.True(file.Remove(patron) || file.Any(p => p.Value is JsonObject inner && inner.Remove(patron)));
        File.WriteAllText(saints, file.ToJsonString());
        Assert.NotEmpty(Missed(RecordsProject.Open(folder, game), patron));

        // both named: every place in one sentence
        Assert.Null(project.EditCard(367, card =>
        {
            var taught = (JsonObject)card.DeepClone();
            taught["pages"]![0]!["do"] = new JsonObject { ["teachSaint"] = patron };
            return new CardEdit(taught, null, "");
        }));
        Assert.Equal("The mod still names Patron, in card 367 and a new saint's help (Helper). Change that first.", project.RemoveNewSaint(patron));
    });

    /// <summary>A place and an item of the same id are told apart by the words they stand under.</summary>
    [Fact]
    public void AnItemIsNotTakenForAPlaceOfTheSameName()
    {
        var card = (JsonObject)JsonNode.Parse("""{ "number": 366, "pages": [{ "id": "a", "do": { "reputation": [1, 3], "at": "mill:token" } }] }""")!;
        Assert.Empty(StoryNames.OfRecord("item", "mill:token", [], [card], []));
        card = (JsonObject)JsonNode.Parse("""{ "number": 366, "pages": [{ "id": "a", "do": { "giveItem": "mill:token" } }] }""")!;
        Assert.Equal(["card 366"], StoryNames.OfRecord("item", "mill:token", [], [card], []));
    }

    /// <summary>
    /// The other way round: a new place, or a place of a map called like the mod itself, goes while a card only gives, takes or asks for the
    /// item of the same id, teaches the saint or fights the enemy of that id. What names the place itself keeps it, also inside a formula.
    /// </summary>
    [Theory]
    [InlineData(""" "do": { "giveItem": "mill:token" }, "ifNoRoom": 2 """, false)]
    [InlineData(""" "do": { "takeItem": "mill:token" } """, false)]
    [InlineData(""" "options": [{ "text": "...go.", "if": { "has": "mill:token" }, "next": 2 }] """, false)]
    [InlineData(""" "do": { "teachSaint": "mill:token" } """, false)]
    [InlineData(""" "battle": { "foes": [{ "enemy": "mill:token", "count": 3 }] } """, false)]
    [InlineData(""" "do": { "reputation": [1, 3], "at": "mill:token" } """, true)]
    [InlineData(""" "options": [{ "text": "...go.", "if": "at(mill:token) and florins > 5", "next": 2 }] """, true)]
    [InlineData(""" "do": [{ "giveItem": "mill:token" }, { "reputation": [1, 3], "at": "mill:token" }] """, true)]
    public void APlaceIsNotKeptByAnItemOfTheSameId(string words, bool named)
    {
        var card = (JsonObject)JsonNode.Parse($$"""{ "number": 366, "pages": [{ "id": "a", {{words}} }] }""")!;
        string[] where = named ? ["card 366"] : [];
        Assert.Equal(where, PlaceEdits.Named([], [card], "mill:token"));
        // the same for the place "token" on the map "mill" of the mod "mill", and for the whole map
        var manifest = new JsonObject { ["cards"] = new JsonArray(card.DeepClone()) };
        Assert.Equal(where, Maps.MapEdits.Named(manifest, "mill", "mill", "token"));
        Assert.Equal(where, Maps.MapEdits.Named(manifest, "mill", "mill", null));
    }

    /// <summary>
    /// A value per place may be called like one of a formula's own questions: the place in its brackets is a place all the same. A new
    /// place at home stays for it, a map's place by either of its names, and the whole map.
    /// </summary>
    [Theory]
    [InlineData("count")]
    [InlineData("has")]
    [InlineData("knows")]
    [InlineData("x2count")]
    public void APlaceNamedThroughAValuePerPlaceStays(string value)
    {
        JsonObject Card(string id) => (JsonObject)JsonNode.Parse(
            $$"""{ "number": 366, "pages": [{ "id": "a", "options": [{ "text": "...go.", "if": "state.{{value}}({{id}}) > 1", "next": 2 }] }] }""")!;
        Assert.Equal(["card 366"], PlaceEdits.Named([], [Card("mill:token")], "mill:token"));
        foreach (var id in new[] { "northland:isle", "mill:northland:isle" })
        {
            var manifest = new JsonObject { ["cards"] = new JsonArray(Card(id)) };
            Assert.Equal(["card 366"], Maps.MapEdits.Named(manifest, "mill", "northland", "isle"));
            Assert.Equal(["card 366"], Maps.MapEdits.Named(manifest, "mill", "northland", null));
        }
    }

    /// <summary>The place's own button: it goes while a card gives the item, and stays while a quest leads to it.</summary>
    [Fact]
    public Task ThePlacesButtonTellsItFromTheItem() => With((folder, game) =>
    {
        var root = (JsonObject)JsonNode.Parse(Mill)!;
        root["places"] = JsonNode.Parse("""{ "token": { "name": "Token Hill", "kind": "ruins", "at": [152, 410] } }""");
        root["cards"] = JsonNode.Parse(Page(""" "do": { "giveItem": "mill:token" }, "ifNoRoom": 2, "next": 2 """));
        var manifest = Path.Combine(folder, "mod.json");
        File.WriteAllText(manifest, root.ToJsonString());
        var project = RecordsProject.Open(folder, game);
        Assert.Null(project.EditStory(s => PlaceEdits.Remove(s, "token", project.NamesPlace("mill:token"))));

        root["quests"] = JsonNode.Parse("""{ "bell": { "title": "The bell", "destination": { "place": "mill:token" }, "journal": { "start": "Go." } } }""");
        File.WriteAllText(manifest, root.ToJsonString());
        project = RecordsProject.Open(folder, game);
        Assert.Equal("The story still names this place, in a quest (The bell). Change that first.",
            project.EditStory(s => PlaceEdits.Remove(s, "token", project.NamesPlace("mill:token"))));
    });

    /// <summary>
    /// Every way to name a map or a place, with the id of an item: the game's reader takes it for a map or a place, and so does the search.
    /// </summary>
    [Theory]
    [InlineData("map", "passages", """[{ "to": "isles:token", "if": "florins > 5" }]""")]
    [InlineData("map", "cards", """[{ "number": 366, "savesAs": 2, "pages": [{ "id": "a", "text": "A.", "do": { "sail": "isles:token" }, "otherwise": 2 }] }]""")]
    [InlineData("map", "mapEvents", """[{ "id": "e", "card": 367, "at": { "world": "isles:token", "square": [52, 41] } }]""")]
    [InlineData("map", "quests", """{ "bell": { "title": "The bell", "destination": { "world": "isles:token", "square": [52, 41] }, "journal": { "start": "Go." } } }""")]
    [InlineData("place", "quests", """{ "bell": { "title": "The bell", "destination": { "place": "isles:token" }, "journal": { "start": "Go." } } }""")]
    [InlineData("place", "cityStates", """{ "risen": { "title": "Risen", "in": ["isles:token"], "dates": [{ "from": { "day": 1, "month": 5 }, "until": { "day": 2, "month": 5 } }] } }""")]
    [InlineData("place", "cards", """[{ "number": 366, "savesAs": 2, "pages": [{ "id": "a", "text": "A.", "do": { "reputation": [1, 3], "at": "isles:token" }, "next": 2 }] }]""")]
    public void AnItemIsNotTakenForAMapOrPlaceOfTheSameId(string kind, string part, string json)
    {
        const string Id = "isles:token";
        var root = (JsonObject)JsonNode.Parse(Mill)!;
        root[part] = JsonNode.Parse(json);
        var named = Darklands.Simulation.Mods.ModFolder.Parse("", "mill", root.ToJsonString()).NewRecordsNamed.Where(n => n.Id == Id).Select(n => n.Kind).Distinct();
        Assert.Equal(kind, Assert.Single(named));
        var (story, cards) = (StoryWays.Of(root), ((JsonArray)root["cards"]!).OfType<JsonObject>().ToList());
        foreach (var other in Things.Keys)
        {
            Assert.Empty(StoryNames.OfRecord(other, Id, story, cards, []));
        }
    }

    /// <summary>An item that has the full id of the mod's own map goes, whatever ship or card sails to that map.</summary>
    [Theory]
    [InlineData("passage")]
    [InlineData("card")]
    public Task AnItemWithTheIdOfTheModsMapCanBeTakenOut(string by) => MapsPageTests.OnNewMod("dl-item-like-map", async (shell, _, author) =>
    {
        const string Id = "my-mod:northland";
        await MapsPageStoryTests.WithMap(shell, author);
        var project = shell.Project!;
        Assert.Equal(Id, project.AddNewItem("Northland", 60).Item?.Id);
        if (by == "passage")
        {
            Assert.Null(project.EditStory(s => StoryWays.AddPassage(s, Id, new JsonObject { ["has"] = "item:58" })));
        }
        else
        {
            shell.Show(ShellPart.CardsKey);
            var number = shell.CardEditor!.NewCard();
            Assert.Null(project.EditCard(number, card =>
            {
                var sails = (JsonObject)card.DeepClone();
                sails["pages"]![0]!["do"] = new JsonObject { ["sail"] = Id };
                return new CardEdit(sails, null, "");
            }));
        }
        Assert.Null(project.RemoveNewItem(Id));
        project.Save();
        Assert.Contains($"\"{Id}\"", File.ReadAllText(Path.Combine(project.Folder, "mod.json")), StringComparison.Ordinal);
        Assert.Empty(Missed(project, Id));
    });

    /// <summary>The form's own button: it says why the thing stays, and once nothing names it, takes it out.</summary>
    [Theory]
    [InlineData("item", """ "do": { "takeItem": "mill:token" }, "next": 2 """)]
    [InlineData("enemy", """ "next": 2 }, { "id": "fight", "battle": { "foes": [{ "enemy": "mill:keeper", "count": 3 }] }, "won": 2, "beaten": 2 """)]
    [InlineData("formula", """ "do": { "teachFormula": "mill:draught", "grade": 1 }, "next": 2 """)]
    [InlineData("saint", """ "do": { "teachSaint": "mill:patron" }, "next": 2 """)]
    public Task TheButtonSaysWhereAThingIsNamed(string kind, string words) => With((folder, game) =>
    {
        var root = (JsonObject)JsonNode.Parse(Mill)!;
        root["cards"] = JsonNode.Parse(Page(words));
        File.WriteAllText(Path.Combine(folder, "mod.json"), root.ToJsonString());
        WorkshopWindowTests.Session.Value.Dispatch(() =>
        {
            var window = new RecordsView(GameFolder.Files!.Root) { Width = 1280, Height = 1000 };
            window.Show();
            try
            {
                window.OpenMod(folder);
                window.ShowNew(kind switch { "item" => NewThing.Items, "enemy" => NewThing.EnemyTypes, "formula" => NewThing.Potions, _ => NewThing.Saints });
                void Press()
                {
                    Avalonia.Threading.Dispatcher.UIThread.RunJobs();
                    window.UpdateLayout();
                    var button = window.GetVisualDescendants().OfType<Button>().First(b => b.IsEffectivelyVisible && b.Content is TextBlock { Text: "Remove" });
                    button.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
                }
                Press();
                Assert.Contains($"The mod still names {Things[kind].Name}, in card 366. Change that first.", window.Status);
                Assert.Null(window.Project!.RemoveCard(366));
                Press();
                Assert.Contains(window.Status, s => s.StartsWith("Removed the new ", StringComparison.Ordinal) && s.Contains(Things[kind].Id, StringComparison.Ordinal));
            }
            finally
            {
                window.Close();
            }
        }, CancellationToken.None).GetAwaiter().GetResult();
    });
}
