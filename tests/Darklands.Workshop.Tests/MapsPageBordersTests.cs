using System.Text.Json.Nodes;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Headless;
using Avalonia.VisualTree;
using Darklands.Content;
using Darklands.Content.Maps;
using Darklands.Simulation;
using Darklands.Simulation.Maps;
using Darklands.Simulation.Mods;
using Darklands.Simulation.Overland;
using Darklands.Workshop.CardEditor;
using Darklands.Workshop.MapPicker;
using Darklands.Workshop.Maps;
using Darklands.Workshop.RecordsPage;
using Darklands.Workshop.Shell;
using static Darklands.Workshop.Tests.MapsPageStoryTests;
using static Darklands.Workshop.Tests.MapsPageTests;

namespace Darklands.Workshop.Tests;

/// <summary>
/// The borders with other lands on the page of maps: put down with the mouse and the other side picked on the other land's map, dragged, led
/// elsewhere, taken out; shown on both maps; what the check says at their squares; the card, the mark and the Try. With
/// DARKLANDS_WORKSHOP_GUIDE_SHOTS set to a folder the page is saved there as pictures (border-*).
/// </summary>
[Collection(WorkshopWindowTests.Collection)]
public sealed class MapsPageBordersTests
{
    private const string Here = "northland", South = "southland";

    private static void Shoot(Window window, string name, string? words = null)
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
            if (words is not null)
            {
                GuideShots.Reveal(window, words, top: true);
            }
            shots.Save(window, $"border-{name}{(width == 900 ? "-900" : "")}");
        }
    }

    private static Point On(MapsPage page, Window window, (int Column, int Row) at) => page.View!.TranslatePoint(page.View!.PointOf(at.Column, at.Row), window)!.Value;

    // the first square from a town's gate on, to the right or the left, where a border can be and a town is within reach
    private static (int Column, int Row) Good(RecordsProject project, string land, int town, int steps = 3)
    {
        var ground = project.GroundOf(land)!;
        var (column, row) = ground.Squares.OutsideCity(town);
        var others = OwnBorder.SquaresOn(project.Maps, land, project.Id);
        return ground.Squares.Circle(column, row, 12).Where(s => Math.Abs(s.Column - column) >= steps && BorderOtherSide.Check(ground, s.Column, s.Row, others) == SquareCheck.Good)
            .OrderBy(s => Math.Abs(s.Column - column) * 4 + Math.Abs(s.Row - row)).First();
    }

    // a mod whose one map no ship sails to
    private static async Task<MapsPage> WithMap(ModShell shell, string author)
    {
        var land = MadeUpLand.Of(120, 220, 6, 12);
        var page = await BringIn(shell, land.Write(Path.Combine(author, Here), land.World()));
        page.SetNewGame("");
        await Walked(page);
        return page;
    }

    private static async Task WithSecond(MapsPage page, string author)
    {
        var land = MadeUpLand.Of(100, 200, 5, 8, seed: 11);
        page.BringIn(land.Write(Path.Combine(author, South), land.World(South, "The Southland").Replace("\"number\": 1", "\"number\": 2", StringComparison.Ordinal)));
        Assert.Equal("", page.BringingIn!.Why);
        page.BringingIn.Bring();
        await Walked(page);
        page.SetNewGame("");
        await Walked(page);
    }

    /// <summary>
    /// A border put down with two clicks: one on this map, one on the game's own lands. It makes the map one that can be reached, is dragged
    /// like a town, and each of it is a step of the Undo.
    /// </summary>
    [Fact]
    public Task PutDownDraggedAndTakenOut() => OnNewMod("dl-border-put", async (shell, window, author) =>
    {
        var page = await WithMap(shell, author);
        var project = page.Project;
        Assert.Equal(MapSteps.Way, page.NextStep);

        // in hand: not in the sea, not in a town
        var (town, at) = (page.Map!.Spots[0], Good(project, Here, 0));
        Press(window, "Border");
        Assert.Equal(MapHoldKind.Border, page.View!.Held!.What);
        page.View.LookAt(town.At!.Value);
        Assert.Contains("cannot be here", page.LookedWords, StringComparison.Ordinal);
        Shoot(window, "in-hand");
        page.View.Centre(at.Column, at.Row, 1.2);
        Settle();
        Click(window, On(page, window, at));
        Assert.Null(page.View.Held);

        // and the other side
        var asked = page.AskingWhere!;
        Assert.Equal([PlaceLand.Home], asked.Lands.Select(l => l.Id));
        Assert.False(asked.Use.IsEnabled);
        var home = Good(project, PlaceLand.Home, 0);
        Assert.False(asked.Map!.Choose(0, 0));
        Assert.True(asked.Map.Choose(home.Column, home.Row));
        asked.Map.View.Centre(home.Column, home.Row, WorldMapView.Near);
        Shoot(window, "other-side");
        Press(window, "The border leads here");
        Assert.Null(page.AskingWhere);
        await Walked(page);

        var border = Assert.Single(page.BordersHere);
        Assert.Equal((Here, 0, at, PlaceLand.Home, home, false), (border.File, border.Index, border.At, border.Beyond, border.BeyondAt!.Value, border.Back));
        Assert.Equal(border, page.ChosenBorder);
        Assert.Equal($$"""{"at":[{{at.Column}},{{at.Row}}],"to":[{{home.Column}},{{home.Row}}]}""", border.Json.ToJsonString());
        Assert.Null(page.NextStep);
        Assert.DoesNotContain(page.Findings, f => f.IsProblem);
        Assert.Contains("Border with the game's lands", Texts(window));
        Shoot(window, "panel");
        // the guide's: from far off the land is drawn in plain colours, and the window ends above the piece of the travel map
        Press(window, "Whole map");
        window.Height = 725;
        Settle();
        new GuideShots().Save(window, "14-border");
        window.Height = 800;
        Settle();
        Shoot(window, "panel-card", "What the player is asked here");

        // dragged by its sign; on a town it stays where it was
        var there = Good(project, Here, 0, steps: 5);
        var view = page.View!;
        view.Centre(at.Column, at.Row, 1.2);
        Settle();
        Drag(window, On(page, window, at), On(page, window, there));
        Assert.Equal(there, Assert.Single(page.BordersHere).At);
        Assert.Equal(there, page.ChosenBorder!.At);
        Drag(window, On(page, window, there), On(page, window, town.At.Value));
        Assert.Equal(there, page.ChosenBorder!.At);
        Assert.Contains("A border cannot be there", shell.StatusText, StringComparison.Ordinal);
        project.Undo();
        page.Refresh();
        Assert.Equal(at, page.ChosenBorder!.At);

        // taken out with Delete, and back
        page.View!.Focus();
        window.KeyPress(Key.Delete, RawInputModifiers.None, PhysicalKey.Delete, null);
        Settle();
        Assert.Empty(page.BordersHere);
        Assert.Null(page.ChosenBorder);
        Assert.Equal(MapSteps.Way, page.NextStep);
        project.Undo();
        page.Refresh();
        Assert.Single(page.BordersHere);

        // the game reads what was saved
        project.Save();
        var mod = ModFolder.From(ModFolders.Read(project.Folder));
        Assert.Empty(mod.Problems);
        Assert.Equal((at.Column, at.Row), (Assert.Single(mod.Borders).Here.Column, mod.Borders[0].Here.Row));
        Assert.Empty(shell.Check());
    });

    private static void Drag(Window window, Point from, Point to)
    {
        window.MouseMove(from);
        window.MouseDown(from, MouseButton.Left);
        window.MouseMove(from + (to - from) / 2);
        window.MouseMove(to);
        window.MouseUp(to, MouseButton.Left);
        Settle();
    }

    /// <summary>
    /// A border between two maps of the mod is in the file of one and on the page of both; from either it is changed, led elsewhere and taken
    /// out.
    /// </summary>
    [Fact]
    public Task ABorderOfTwoMapsIsOnBoth() => OnNewMod("dl-border-two", async (shell, window, author) =>
    {
        var page = await WithMap(shell, author);
        await WithSecond(page, author);
        var project = page.Project;
        page.GoTo(Here, null, null);
        var (north, south, home) = (Good(project, Here, 0), Good(project, South, 0), Good(project, PlaceLand.Home, 0));

        page.AskWhere(north, null);
        Assert.Equal([PlaceLand.Home, South], page.AskingWhere!.Lands.Select(l => l.Id));
        page.AskingWhere.ShowLand(South);
        Assert.True(page.AskingWhere.Map!.Choose(south.Column, south.Row));
        Shoot(window, "two-lands");
        Press(window, "The border leads here");
        Assert.Equal((South, south), (page.ChosenBorder!.Beyond, page.ChosenBorder.BeyondAt!.Value));
        // two maps joined only to each other are out of reach
        Assert.Equal(MapSteps.Way, page.NextStep);

        Press(window, "Go there");
        Assert.Equal(South, page.Map!.Id);
        var back = page.ChosenBorder!;
        Assert.Equal((Here, south, Here, north, true), (back.File, back.At, back.Beyond, back.BeyondAt!.Value, back.Back));
        Assert.Contains("Border with The Northland", Texts(window));

        // what the player is asked on this side is the file's "cardBack"; moved here, it is the file's "to"
        Assert.Null(page.EditBorder(back, json => MapEdits.PutCard(json, back.CardWord, "text", "Snow lies on the pass to $land."), "The words"));
        Assert.Equal("Snow lies on the pass to $land.", (string?)page.ChosenBorder!.Json["cardBack"]!["text"]);
        var other = Good(project, South, 0, steps: 5);
        Assert.Null(page.MoveBorder(page.ChosenBorder, other));
        Assert.Equal(other, page.ChosenBorder!.At);
        Assert.Equal($$"""{"world":"southland","square":[{{other.Column}},{{other.Row}}]}""", page.ChosenBorder.Json["to"]!.ToJsonString());

        // led into the game's own lands from here, it is this map's: with its words, in one step
        Assert.Null(page.LeadTo(page.ChosenBorder, PlaceLand.Home, home));
        var led = Assert.Single(page.BordersHere);
        Assert.Equal((South, other, PlaceLand.Home, home, false), (led.File, led.At, led.Beyond, led.BeyondAt!.Value, led.Back));
        Assert.Equal("Snow lies on the pass to $land.", (string?)led.Json["card"]!["text"]);
        Assert.Empty(OwnBorder.On(project.Maps, Here, project.Id));
        project.Undo();
        page.Refresh();
        Assert.Equal(Here, Assert.Single(page.BordersHere).File);

        // from this map into the game's lands too: both can be reached now
        Assert.Null(page.PutBorder(Good(project, South, 1), PlaceLand.Home, home));
        await Walked(page);
        Assert.Null(page.NextStep);
        page.GoTo(Here, null, null);
        await Walked(page);
        Assert.Null(page.NextStep);
        Assert.DoesNotContain(page.Findings, f => f.IsProblem);

        // a whole map taken out is named by the other's border
        Assert.Contains("the borders of The Northland", project.NamesOfMap(South));
        Assert.Null(page.TakeOutBorder(page.BordersHere[0]));
        Assert.Empty(page.BordersHere);
        Assert.DoesNotContain("the borders of The Northland", project.NamesOfMap(South));
    });

    /// <summary>What the check says of a border stands at its square: of one that another map's file has, on both maps.</summary>
    [Fact]
    public Task TheCheckSpeaksAtTheSquare() => OnNewMod("dl-border-check", async (shell, window, author) =>
    {
        var page = await WithMap(shell, author);
        await WithSecond(page, author);
        var project = page.Project;
        page.GoTo(Here, null, null);
        var (north, south, home) = (Good(project, Here, 0), Good(project, South, 0), Good(project, PlaceLand.Home, 0));
        Assert.Null(page.PutBorder(Good(project, Here, 1), PlaceLand.Home, home));
        Assert.Null(page.PutBorder(north, South, south));
        // the land under its other square becomes sea: painted, or changed in another program
        Assert.Null(project.EditMap(South, m => new MapEdit(m.Draft.WithLand(m.Draft.Land!.With(new Dictionary<(int, int), char> { [south] = '~' }), m.Draft.Covered), null, "sea")).Refused);
        page.Refresh();
        await Walked(page);
        var said = Assert.Single(page.Findings, f => f.IsProblem);
        Assert.Equal(north, said.Square);
        Assert.Contains("in the sea", said.Words, StringComparison.Ordinal);
        page.ChooseBorder(page.BordersHere.First(b => b.At == north), centre: true);
        Settle();
        Assert.Contains(Texts(window), t => t.Contains("in the sea", StringComparison.Ordinal));
        Shoot(window, "finding");
        Assert.NotNull(page.TryWhyNot);

        page.GoTo(South, null, null);
        await Walked(page);
        Assert.Contains(page.Findings, f => f.IsProblem && f.Square == south && f.Words.StartsWith("in the file of The Northland, border 2:", StringComparison.Ordinal));
    });

    /// <summary>The words, the picture and the mark, each a field of the panel; emptied, the file says nothing of them.</summary>
    [Fact]
    public Task TheCardAndTheMark() => OnNewMod("dl-border-card", async (shell, window, author) =>
    {
        var page = await WithMap(shell, author);
        var project = page.Project;
        Assert.Null(page.PutBorder(Good(project, Here, 0), PlaceLand.Home, Good(project, PlaceLand.Home, 0)));
        await Walked(page);
        Settle();
        void Card(string word, string part, JsonNode? value) => Assert.Null(page.EditBorder(page.ChosenBorder!, json => MapEdits.PutCard(json, word, part, value), part));
        Card("card", "text", "The road climbs to a pass. Beyond it lies $land.");
        Card("card", "cross", "...over the pass.");
        Card("card", "picture", "xriver");
        Card("cardBack", "stay", "...not today.");
        // the tick in the panel: without it the square is not marked, and with it again the file says nothing of a mark
        CheckBox Marked() => window.GetVisualDescendants().OfType<CheckBox>().Single(c => Equals(c.Tag, "border-marked"));
        Assert.True(Marked().IsChecked);
        Marked().IsChecked = false;
        Settle();
        Assert.Equal("false", page.ChosenBorder!.Json["mark"]!.ToJsonString());
        Assert.False(Marked().IsChecked);
        Shoot(window, "unmarked", "On the travel map");
        Marked().IsChecked = true;
        Settle();
        Assert.False(page.ChosenBorder!.Json.ContainsKey("mark"));
        Marked().IsChecked = false;
        Settle();
        Assert.NotNull(page.CardPreview.DrawBorder(project.Folder, project.Id, (JsonObject)page.ChosenBorder!.Json["card"]!, page.LandAsRead(PlaceLand.Home), night: false));
        Shoot(window, "own-card", "What the player is asked here");
        // a letter the game cannot show is refused in the reader's words
        Assert.NotNull(page.EditBorder(page.ChosenBorder!, json => MapEdits.PutCard(json, "card", "stay", "\u4e2d"), "stay"));
        project.Save();
        var mod = ModFolder.From(ModFolders.Read(project.Folder));
        Assert.Empty(mod.Problems);
        var border = Assert.Single(mod.Borders);
        Assert.Equal(("The road climbs to a pass. Beyond it lies $land.", "...over the pass.", null, "xriver"),
            (border.Here.Card.Text, border.Here.Card.Cross, border.Here.Card.Stay, border.Here.Card.Picture));
        Assert.Equal(("...not today.", false), (border.There.Card.Stay, border.Mark));

        Card("cardBack", "stay", null);
        Assert.False(page.ChosenBorder!.Json.ContainsKey("cardBack"));
    });

    // ---- with the mouse and the keyboard, right after typing ----

    private static TextBox Field(Window window, string name) =>
        window.GetVisualDescendants().OfType<TextBox>().Single(b => Avalonia.Automation.AutomationProperties.GetName(b) == name && b.IsEffectivelyVisible);

    private static Point Middle(Control control, Window window) => control.TranslatePoint(new Point(Math.Min(20, control.Bounds.Width / 2), control.Bounds.Height / 2), window)!.Value;

    /// <summary>
    /// Words typed into the card and then, without Enter, a click on something of the panel: the words are kept and the click is done.
    /// </summary>
    [Theory]
    [InlineData("Take it out")]
    [InlineData("Another square…")]
    [InlineData("the tick")]
    public Task AClickRightAfterTypingIsDone(string what) => OnNewMod("dl-border-typed", async (shell, window, author) =>
    {
        var page = await WithMap(shell, author);
        var project = page.Project;
        Assert.Null(page.PutBorder(Good(project, Here, 0), PlaceLand.Home, Good(project, PlaceLand.Home, 0)));
        await Walked(page);
        Settle();
        Click(window, Middle(Field(window, "The words"), window));
        window.KeyTextInput("Snow on the pass.");
        Settle();
        Control pressed = what == "the tick" ? window.GetVisualDescendants().OfType<CheckBox>().Single(c => Equals(c.Tag, "border-marked")) : GuideShots.ButtonOf(window, what);
        Click(window, Middle(pressed, window));
        switch (what)
        {
            case "Take it out":
                Assert.Empty(page.BordersHere);
                project.Undo();
                page.Refresh();
                break;
            case "the tick":
                Assert.Equal("false", Assert.Single(page.BordersHere).Json["mark"]!.ToJsonString());
                break;
            default:
                var there = Good(project, PlaceLand.Home, 0, steps: 6);
                Assert.True(page.AskingWhere!.Map!.Choose(there.Column, there.Row));
                Press(window, "The border leads here");
                Assert.Equal(there, Assert.Single(page.BordersHere).BeyondAt);
                break;
        }
        Assert.Equal("Snow on the pass.", (string?)Assert.Single(page.BordersHere).Json["card"]!["text"]);
    }, height: 2400);

    /// <summary>
    /// The fields of the way back are its own: after Enter and after Tab the keyboard stays in that card, and no word lands in the other.
    /// </summary>
    [Fact]
    public Task TheWayBackHasFieldsOfItsOwn() => OnNewMod("dl-border-back", async (shell, window, author) =>
    {
        var page = await WithMap(shell, author);
        var project = page.Project;
        Assert.Null(page.PutBorder(Good(project, Here, 0), PlaceLand.Home, Good(project, PlaceLand.Home, 0)));
        await Walked(page);
        page.WayBackOpen = true;
        page.ShowAgain();
        Settle();
        Field(window, "The words, on the way back").Focus();
        window.KeyTextInput("Home lies below.");
        window.KeyPress(Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, null);
        Settle();
        Assert.True(Field(window, "The words, on the way back").IsFocused);
        window.KeyPress(Key.Tab, RawInputModifiers.None, PhysicalKey.Tab, null);
        Settle();
        Assert.True(Field(window, "The line that crosses, on the way back").IsFocused);
        window.KeyTextInput("...home.");
        window.KeyPress(Key.Tab, RawInputModifiers.None, PhysicalKey.Tab, null);
        Settle();
        Assert.True(Field(window, "The line that stays, on the way back").IsFocused);
        var json = Assert.Single(page.BordersHere).Json;
        Assert.Equal("""{"text":"Home lies below.","cross":"...home."}""", json["cardBack"]!.ToJsonString());
        Assert.False(json.ContainsKey("card"));
    }, height: 2400);

    /// <summary>A border that is gone from its place is not changed: another one may stand there.</summary>
    [Fact]
    public Task AnotherBorderInItsPlaceIsLeftAlone() => OnNewMod("dl-border-gone", async (shell, window, author) =>
    {
        var page = await WithMap(shell, author);
        var project = page.Project;
        var (one, two) = (Good(project, Here, 0), Good(project, Here, 1));
        Assert.Null(page.PutBorder(one, PlaceLand.Home, Good(project, PlaceLand.Home, 0)));
        Assert.Null(page.PutBorder(two, PlaceLand.Home, Good(project, PlaceLand.Home, 1)));
        var first = page.BordersHere.Single(b => b.At == one);
        Assert.Null(page.TakeOutBorder(first));
        Assert.Contains("no longer where it was", page.TakeOutBorder(first), StringComparison.Ordinal);
        Assert.Equal(two, Assert.Single(page.BordersHere).At);
    });

    /// <summary>Files with mistakes, written by hand: the page shows the border and what is wrong, and lets it be led somewhere.</summary>
    [Theory]
    [InlineData("""{ "square": [28, 222] }""")]
    [InlineData("""{ "world": "", "square": [28, 222] }""")]
    [InlineData("""{ "world": "nowhere", "square": [28, 222] }""")]
    [InlineData("""{ "world": "northland", "square": [44, 190] }""")]
    [InlineData("[2800, 222]")]
    [InlineData("7")]
    public Task ABorderWithAMistakeCanBeMended(string to) => OnNewMod("dl-border-mistake", async (shell, window, author) =>
    {
        var land = MadeUpLand.Of(120, 220, 6, 12);
        var page = await BringIn(shell, land.Write(Path.Combine(author, Here), land.World(more: $" \"borders\": [ {{ \"at\": [42, 195], \"to\": {to} }} ],")));
        page.View!.Centre(42, 195, 1.2);
        Settle();
        Click(window, On(page, window, (42, 195)));
        Assert.NotNull(page.ChosenBorder);
        Assert.NotEmpty(page.FindingsOf(page.ChosenBorder!));
        page.WayBackOpen = true;
        page.ShowAgain();
        Settle();
        page.AskWhere((42, 195), page.ChosenBorder);
        page.AskingWhere!.ShowLand(PlaceLand.Home);
        Assert.True(page.AskingWhere.Map!.Choose(28, 222));
        Press(window, "The border leads here");
        await Walked(page);
        Assert.Equal("[28,222]", Assert.Single(page.BordersHere).Json["to"]!.ToJsonString());
        Assert.DoesNotContain(page.Findings, f => f.IsProblem);
    });

    /// <summary>A map brought in whose file has a border is asked nothing of a new game, and its page has the border at once.</summary>
    [Fact]
    public Task AMapComesInWithItsBorder() => OnNewMod("dl-border-in", async (shell, window, author) =>
    {
        var land = MadeUpLand.Of(120, 220, 6, 12);
        var page = await BringIn(shell, land.Write(Path.Combine(author, Here), land.World(more: " \"borders\": [ { \"at\": [42, 195], \"to\": [28, 222] } ],")));
        Assert.Null(page.Project.MapEntry(Here)?["newGame"]);
        Assert.Null(page.NextStep);
        Assert.Equal((42, 195), Assert.Single(page.BordersHere).At);
        Assert.DoesNotContain(page.Findings, f => f.IsProblem);
        // the story may close it, and the panel says so in the words of a border
        Assert.Contains("The way over the border is open from the first day.", Texts(window));
        Shoot(window, "who-comes", "Who can come here");
    });

    /// <summary>
    /// The Try begins a few steps before the border on either side, with what the story asks for set; walking onto it, the game asks.
    /// </summary>
    [Fact]
    public Task TheTryBeginsBeforeIt() => OnNewMod("dl-border-try", async (shell, window, author) =>
    {
        var page = await WithMap(shell, author);
        var project = page.Project;
        var (at, home) = (Good(project, Here, 0), Good(project, PlaceLand.Home, 0));
        Assert.Null(page.PutBorder(at, PlaceLand.Home, home));
        project.EditStory(s => StoryWays.NewStateValue(s, "invited", "flag", perPlace: false));
        Assert.Null(page.EditStory(s => StoryWays.AddPassage(s, Here, "state.invited")));
        await Walked(page);
        page.ChooseBorder(page.BordersHere[0], centre: false);
        foreach (var beyond in new[] { false, true })
        {
            var (scenario, said) = page.BorderScenario(page.ChosenBorder!, beyond);
            Assert.Equal("", said);
            var (land, square) = beyond ? (PlaceLand.Home, home) : (Here, at);
            Assert.Equal(beyond ? null : $"{project.Id}:{Here}", scenario!.Map);
            var ground = project.GroundOf(land)!;
            var stands = (scenario.MapSquare![0], scenario.MapSquare[1]);
            Assert.NotEqual(square, stands);
            Assert.True(MapSquares.Within(square.Column, square.Row, stands.Item1, stands.Item2, 4) && ground.Squares.CanWalkTo(square.Column, square.Row, stands));
            // into the map the story must let it: that holds as the game starts
            Assert.Equal(beyond ? 1 : 0, scenario.ModValues?.Count ?? 0);
        }
    });
}
