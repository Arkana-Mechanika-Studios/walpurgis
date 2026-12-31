using System.Text.Json.Nodes;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Darklands.Content.Maps;
using Darklands.Rendering;
using Darklands.Workshop.CardEditor;
using Darklands.Workshop.Maps;
using Darklands.Workshop.RecordsPage;
using static Darklands.Workshop.Tests.MapEditsTests;
using static Darklands.Workshop.Tests.MapPaintTests;
using static Darklands.Workshop.Tests.MapsPageTests;

namespace Darklands.Workshop.Tests;

/// <summary>
/// What the painting must take care of: what a stroke cuts off is what the game's check says, a quest's spot stays land, bridges are told of,
/// a stroke that is held is never lost in silence, and the undo takes little memory.
/// </summary>
[Collection(WorkshopWindowTests.Collection)]
public sealed class MapPaintCareTests
{
    private static IReadOnlyList<MapFinding> Check(RecordsProject project) => [.. project.MapFindingsNow().GetAwaiter().GetResult().Select(f => f.Finding)];

    private static IReadOnlyList<string> Letters(RecordsProject project, char letter)
    {
        var (land, size) = (MapOf(project).Draft.Land!, MapOf(project).Land!);
        return [.. Enumerable.Range(0, size.Rows).SelectMany(r => Enumerable.Range(0, size.Columns).Where(c => land[c, r] == letter).Select(c => $"{c},{r}"))];
    }

    // a quest whose spot is a square of the map
    private static void Quest(RecordsProject project, int column, int row) => Assert.Null(project.EditStory(story =>
    {
        var changed = (JsonObject)story.DeepClone();
        changed["quests"] = new JsonObject
        {
            ["far"] = new JsonObject
            {
                ["title"] = "Far away", ["journal"] = new JsonObject { ["start"] = "Go there." },
                ["destination"] = new JsonObject { ["world"] = "northland", ["square"] = new JsonArray(column, row) },
            },
        };
        return new StoryEdit(changed, null, "A quest");
    }));

    // ---- what is cut off ----

    /// <summary>
    /// Ships come to Seaham, and go on to Isle. A channel south of the two cuts off the larger part of the towns and places: those are named,
    /// and not the harbour; and a channel between the two towns cuts off nothing, as the ship goes on sailing.
    /// </summary>
    [Fact]
    public Task WhatIsCutOffIsWhatTheCheckSays() => OnMod("dl-care-cut", (project, _) =>
    {
        var before = Check(project);
        Paint(project, Hand("sea", 2), (3, 55), (79, 55));
        var cut = LandReach.New(before, Check(project));
        Assert.Equal(["Hill", "Old Mill", "The Keep", "The Pit"], cut.Select(f => MapOf(project).Spot(f.Place!.Value)!.Name).Order(StringComparer.Ordinal));
        project.Undo();
        Assert.Empty(LandReach.New(before, Check(project)));
        // all round Isle, whose own ground stays
        Paint(project, Hand("sea", 2), (52, 3), (52, 55), (79, 55));
        Assert.Empty(LandReach.New(before, Check(project)));
    });

    [Fact]
    public void AFindingThatOnlyCountsOtherwiseIsNotNew()
    {
        MapFinding Found(string words, int? place = null, bool problem = false) => new(words, problem, place);
        Assert.Empty(LandReach.New([Found("row 3 is idle (12 such squares)")], [Found("row 4 is idle (9 such squares)")]));
        Assert.Single(LandReach.New([Found("no way to \"Town 1\"")], [Found("no way to \"Town 1\""), Found("no way to \"Town 2\"")]));
        Assert.Equal(["worse", "bad"], LandReach.New([], [Found("bad", 1), Found("worse", 2, problem: true)]).Select(f => f.Words));
    }

    /// <summary>The line under the map says it as soon as the button is let go, in the check's own words; an Undo takes it away.</summary>
    [Fact]
    public Task ThePageSaysAtOnceWhatIsCutOff() => OnPage("dl-care-page", async (shell, window, page) =>
    {
        await Walked(page);
        var before = Check(page.Project);
        page.BrushBar!.Change(h => (h.Brush, h.Size, h.Tool) = (Brush("sea"), 7, PaintTool.Line));
        var view = page.View!;
        view.Focus();
        view.LookAt((1, 110));
        Press(window, Key.Enter);
        view.LookAt((118, 110));
        Press(window, Key.Enter);
        Settle();
        var cut = LandReach.New(before, Check(page.Project));
        Assert.NotEmpty(cut);
        // (the line goes on from there until Esc)
        Press(window, Key.Escape);
        await Walked(page);
        Assert.StartsWith(cut[0].Words[1..], page.LookedWords[1..], StringComparison.Ordinal);
        Assert.Contains("Ctrl+Z takes", page.LookedWords, StringComparison.Ordinal);
        shell.Undo();
        Settle();
        Assert.DoesNotContain("Ctrl+Z takes", page.LookedWords, StringComparison.Ordinal);
    });

    // ---- a quest's spot ----

    [Theory]
    [InlineData("small-river")]
    [InlineData("great-river")]
    [InlineData("sea")]
    public Task AQuestsSpotStaysLand(string brush) => OnMod($"dl-care-quest-{brush}", (project, _) =>
    {
        Quest(project, 40, 60);
        Assert.DoesNotContain(Check(project), f => f.IsProblem);
        Assert.Contains("the spot of the quest \"far\"", Paint(project, Hand(brush), (30, 60), (50, 60)), StringComparison.Ordinal);
        Assert.Equal('_', At(project, 40, 60));
        Assert.DoesNotContain(Check(project), f => f.IsProblem);
        // another land is as good
        Paint(project, Hand("woods"), (40, 60));
        Assert.Equal('t', At(project, 40, 60));
        // a road there stays a road: the river makes no bridge of it
        Paint(project, Hand("road"), (40, 60));
        Paint(project, Hand("small-river"), (40, 60));
        Assert.Equal('+', At(project, 40, 60));
    });

    [Fact]
    public Task NoTownGroundOnAQuestsSpot() => OnMod("dl-care-questground", (project, _) =>
    {
        Quest(project, 42, 90);
        Assert.Contains("the spot of the quest", Paint(project, Hand("ground", 5), (42, 90)), StringComparison.Ordinal);
        Assert.Equal('_', At(project, 42, 90));
        Assert.Equal('*', At(project, 42, 91));
    });

    // ---- the undo's memory ----

    /// <summary>The steps hold rows, not whole lands: nobody keeps the text of a land that was painted on, looked at as the page does.</summary>
    [Fact]
    public Task TheStepsOfTheUndoKeepNoWholeLand() => OnMod("dl-care-memory", (project, _) =>
    {
        var texts = Enumerable.Range(0, 20).Select(i => Step(i)).ToList();
        // (the last ones may still be held by the map that is shown and by its check)
        Check(project);
        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();
        Assert.InRange(texts.Count(t => t.IsAlive), 0, 3);
        // and each step has its land all the same
        for (var i = 19; i >= 0; i--)
        {
            Assert.Equal('t', At(project, 30 + i, 20 + i * 5));
            Assert.Equal('t', MapOf(project).Draft.Land!.Text.Split("\r\n")[20 + i * 5][30 + i]);
            project.Undo();
            Assert.Equal('_', At(project, 30 + i, 20 + i * 5));
        }

        // (in a method of its own, or the text would live as long as the test)
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        WeakReference Step(int i)
        {
            Paint(project, Hand("woods"), (30 + i, 20 + i * 5));
            return new WeakReference(MapOf(project).Draft.Land!.Text);
        }
    });

    // ---- town ground ----

    [Theory]
    [InlineData(-3)]
    [InlineData(4)]
    public Task AWideBrushPutsGroundOnAllSidesOfATownAlike(int rows) => OnMod($"dl-care-wide{rows}", (project, _) =>
    {
        // the brush over the town's edge, above it or below: all the ground it covers is put down, whichever row comes first
        var town = MapOf(project).Spots[2].At!.Value;
        Paint(project, Hand("ground", 3), (town.Column, town.Row + rows));
        var under = LandShapes.Round((town.Column, town.Row + rows), 3, natural: false).ToList();
        Assert.All(under.Where(s => MapOf(project).Spots[2].Exit is var (c, r) && s != (c, r + 1)), s =>
            Assert.True(At(project, s.Column, s.Row) == '*' || !Simulation.Overland.MapSquares.GroundLeads(town, s.Column, s.Row), $"{s}"));
        Assert.DoesNotContain(Check(project), f => f.Words.Contains("no city beside it", StringComparison.Ordinal));
    });

    [Fact]
    public Task GroundDrawnAwayFromATownEndsWhereItLeadsNowhere() => OnMod("dl-care-chain", (project, _) =>
    {
        var said = Paint(project, Hand("ground"), (40, 90), (60, 90));
        Assert.Contains("no more than four squares and four rows", said, StringComparison.Ordinal);
        Assert.Equal('_', At(project, 50, 90));
        Assert.DoesNotContain(Check(project), f => f.Words.Contains("no city beside it", StringComparison.Ordinal));
    });

    // ---- ways ----

    [Theory]
    [InlineData("road", "small-river")]
    [InlineData("small-river", "road")]
    public Task AWayAlongAnotherIsNoRowOfBridges(string first, string second) => OnMod($"dl-care-along-{first}", (project, _) =>
    {
        Paint(project, Hand(first), (30, 60), (50, 60));
        // a row lower it shares every other square with the first
        var said = Paint(project, Hand(second), (30, 61), (50, 61));
        Assert.InRange(Letters(project, 'H').Count, 1, 2);
        Assert.Contains($"with {(Letters(project, 'H').Count == 1 ? "1 bridge" : "2 bridges")}", said, StringComparison.Ordinal);
        // and it has no gap: each of its squares but the two ends has another at two corners
        var way = LandShapes.Beside(LandShapes.Way((30, 61), (50, 61)), _ => true, s => s.Row is 60 or 61);
        Assert.Equal(((30, 61), (50, 61)), (way[0], way[^1]));
        Assert.All(way.Zip(way.Skip(1)), pair => Assert.Contains(pair.Second, LandShapes.Corners(pair.First)));
        Assert.All(way, s => Assert.InRange(s.Row, 55, 67));
    });

    [Fact]
    public Task TheBridgesARoadMakesAreTold() => OnMod("dl-care-bridges", (project, _) =>
    {
        Paint(project, Hand("small-river"), (30, 60), (50, 60));
        Paint(project, Hand("ford"), (40, 60));
        Assert.DoesNotContain("bridge", Paint(project, Hand("road"), (60, 50), (60, 70)), StringComparison.Ordinal);
        var said = Paint(project, Hand("road"), (40, 60));
        Assert.Contains("with 1 bridge (one was a ford)", said, StringComparison.Ordinal);
        // a place's own square never becomes a bridge: the river goes round the road that ends there
        Paint(project, Hand("road"), (30, 70), (45, 70));
        Assert.Contains("went round Old Mill", Paint(project, Hand("small-river"), (30, 64), (30, 76)), StringComparison.Ordinal);
        Assert.Equal('+', At(project, 30, 70));
        // the sea has neither
        Assert.Contains("The sea has none", Paint(project, Hand("ford"), (1, 60)), StringComparison.Ordinal);
        Assert.Contains("The sea has none", Paint(project, Hand("bridge"), (1, 60)), StringComparison.Ordinal);
        Assert.Equal('~', At(project, 1, 60));
    });

    [Fact]
    public Task RoadsAndEveryRiverAreSpared() => OnMod("dl-care-spared", (project, _) =>
    {
        Paint(project, Hand("great-river", 2), (50, 50), (50, 80));
        Paint(project, Hand("road"), (45, 65), (60, 65));
        var (river, road, bridges) = (Letters(project, '='), Letters(project, '+'), Letters(project, 'H'));
        var hand = Hand("woods", 7);
        hand.SparesWays = true;
        Paint(project, hand, (45, 65), (60, 65));
        Assert.Equal(river, Letters(project, '='));
        Assert.Equal(road, Letters(project, '+'));
        Assert.Equal(bridges, Letters(project, 'H'));
        hand.SparesWays = false;
        Paint(project, hand, (45, 65), (60, 65));
        Assert.NotEqual(river, Letters(project, '='));
    });

    // ---- the keys and the mouse on the page ----

    /// <summary>After a click on a brush the map has the keyboard: the arrows go over it, and B paints.</summary>
    [Fact]
    public Task AfterAClickOnABrushTheKeysAreTheMaps() => OnPage("dl-care-focus", (_, window, page) =>
    {
        var view = page.View!;
        Click(window, page.BrushBar!.ButtonOf("mountains").TranslatePoint(new Point(20, 20), window)!.Value);
        Assert.True(view.IsFocused);
        view.LookAt((60, 110));
        Press(window, Key.Right);
        Assert.Equal((61, 110), view.Looked);
        Press(window, Key.B);
        Settle();
        Assert.Equal('a', page.Map!.Draft.Land![61, 110]);
        // with a line chosen B takes the brush again, as its tip says
        Press(window, Key.L);
        Press(window, Key.Enter);
        Assert.True(view.InLine);
        Press(window, Key.B);
        Assert.Equal((PaintTool.Brush, false), (view.Hand!.Tool, view.InLine));
        Press(window, Key.R);
        Assert.Equal("road", view.Hand.Brush.Key);
        return Task.CompletedTask;
    });

    /// <summary>The width of the brush by letters every keyboard has, and by the brackets wherever they are typed.</summary>
    [Fact]
    public Task TheBrushsWidthWorksOnEveryKeyboard() => OnPage("dl-care-width", (_, window, page) =>
    {
        var hand = page.View!.Hand!;
        page.BrushBar!.Change(h => (h.Brush, h.Size) = (Brush("woods"), 3));
        page.View.Focus();
        Press(window, Key.W);
        Assert.Equal(4, hand.Size);
        Press(window, Key.N);
        Press(window, Key.N);
        Assert.Equal(2, hand.Size);
        // a French and a German keyboard type them with AltGr on a key of the numbers; an English one has a key for each
        const RawInputModifiers AltGr = RawInputModifiers.Control | RawInputModifiers.Alt;
        window.KeyPress(Key.OemOpenBrackets, AltGr, PhysicalKey.Minus, "]");
        Assert.Equal((3, "woods"), (hand.Size, hand.Brush.Key));
        window.KeyPress(Key.D5, AltGr, PhysicalKey.Digit5, "[");
        window.KeyPress(Key.D8, AltGr, PhysicalKey.Digit8, "[");
        Assert.Equal((1, "woods"), (hand.Size, hand.Brush.Key));
        window.KeyPress(Key.OemCloseBrackets, RawInputModifiers.None, PhysicalKey.BracketRight, "]");
        Assert.Equal(2, hand.Size);
        // what stands on that key of a French keyboard is no bracket
        window.KeyPress(Key.OemOpenBrackets, RawInputModifiers.None, PhysicalKey.Minus, ")");
        Assert.Equal(2, hand.Size);
        return Task.CompletedTask;
    });

    /// <summary>The right button takes the very letter: a second kind of woods is painted on where no woods are near.</summary>
    [Fact]
    public Task TheRightButtonTakesUpTheVeryKind() => OnPage("dl-care-pick", (_, window, page) =>
    {
        page.BrushBar!.Change(h => (h.Brush, h.Size) = (Brush("woods"), 1));
        page.View!.Hand!.Always["woods"] = 'W';
        Click(window, On(page, window, 60, 110));
        page.View.Hand.Always.Clear();
        page.BrushBar.Change(h => h.Brush = Brush("plain"));
        Click(window, On(page, window, 60, 110), MouseButton.Right);
        Assert.Equal("woods", page.View.Hand.Brush.Key);
        Click(window, On(page, window, 66, 118));
        Assert.Equal('W', page.Map!.Draft.Land![66, 118]);
        return Task.CompletedTask;
    });

    // ---- a stroke that is held ----

    // the button goes down on the land and a stroke is drawn, not let go
    private static void Hold(Window window, MapsPage page, int row)
    {
        page.BrushBar!.Change(h => (h.Brush, h.Size) = (Brush("mountains"), 2));
        window.MouseMove(On(page, window, 56, row));
        window.MouseDown(On(page, window, 56, row), MouseButton.Left);
        window.MouseMove(On(page, window, 62, row + 2));
        Assert.NotEmpty(page.View!.Stroke!.Squares);
    }

    [Fact]
    public Task CtrlZWithTheButtonHeldTakesOneStrokeBack() => OnPage("dl-care-heldundo", (_, window, page) =>
    {
        Hold(window, page, 100);
        window.MouseUp(On(page, window, 62, 102), MouseButton.Left);
        Settle();
        var (land, steps) = (page.Map!.Draft.Land, page.Project.UndoSteps.Count);
        Hold(window, page, 114);
        Press(window, Key.Z, RawInputModifiers.Control);
        Settle();
        Assert.Null(page.View!.Stroke);
        window.MouseMove(On(page, window, 66, 118));
        window.MouseUp(On(page, window, 66, 118), MouseButton.Left);
        Settle();
        Assert.Equal(steps, page.Project.UndoSteps.Count);
        Assert.Same(land, page.Map.Draft.Land);
        Press(window, Key.Z, RawInputModifiers.Control);
        Settle();
        Assert.Equal(steps - 1, page.Project.UndoSteps.Count);
        return Task.CompletedTask;
    });

    [Fact]
    public Task AHeldStrokeCountsAsAChangeWhenTheModIsLeft() => OnPage("dl-care-heldclose", (shell, window, page) =>
    {
        shell.Save();
        Assert.False(shell.HasUnsavedChanges());
        Hold(window, page, 110);
        Assert.True(shell.HasUnsavedChanges());
        Assert.Equal('a', page.Map!.Draft.Land![56, 110]);
        window.MouseUp(On(page, window, 62, 112), MouseButton.Left);
        Settle();
        return Task.CompletedTask;
    });

    [Fact]
    public Task AHeldStrokeOnALandChangedElsewhereIsToldOf() => OnPage("dl-care-heldother", (shell, window, page) =>
    {
        shell.Save();
        Hold(window, page, 110);
        var file = page.Map!.LandFile!;
        var land = File.ReadAllText(file).ToCharArray();
        land[Array.LastIndexOf(land, '_')] = 'a';
        File.WriteAllText(file, new string(land));
        File.SetLastWriteTimeUtc(file, DateTime.UtcNow.AddSeconds(20));
        page.Refresh();
        Assert.Null(page.View!.Stroke);
        Assert.Contains("this was not painted", shell.StatusText, StringComparison.Ordinal);
        window.MouseUp(On(page, window, 62, 112), MouseButton.Left);
        Settle();
        Assert.False(page.Project.Dirty);
        return Task.CompletedTask;
    });

    /// <summary>The squares left out for want of room in their row are marked until the next stroke.</summary>
    [Fact]
    public Task WhatAFullRowLeftOutIsMarked() => OnMod("dl-care-leftout", (project, folder) =>
    {
        var rows = File.ReadAllLines(Path.Combine(folder, "land.txt")).Select(r => r + new string('_', 300 - r.Length)).ToArray();
        rows[100] = string.Concat(Enumerable.Range(0, 195).Select(i => i % 2 == 0 ? '_' : 's')) + new string('g', 105);
        File.WriteAllText(Path.Combine(folder, "land.txt"), string.Join("\n", rows));
        var map = MapOf(project);
        var stroke = new LandStroke(map, new LandKeep(map, project.MapStory), Hand("woods", 3));
        stroke.To((250, 100));
        Assert.Equal(LandShapes.Round((250, 100), 3, natural: false).Where(s => s.Row == 100).Order(), stroke.LeftOut.Order());
        Assert.Contains("Row 100 was left as before, marked red", stroke.Done(map).Said, StringComparison.Ordinal);
    });

    // ---- pictures that have no lines ----

    /// <summary>A green picture with a black or a clear edge has no lines of the sheet; one with the lines drawn over it, though faintly, has.</summary>
    [Theory]
    [InlineData(0xFF208020, 0xFF000000)]
    [InlineData(0xFF208020, 0x00000000)]
    [InlineData(0xFF008000, 0xFF000000)]
    [InlineData(0xFFC0C020, 0xFF000000)]
    [InlineData(0xFF208020, 0xFFFFFFFF)]
    public void AnEdgeOfAnotherColourIsNoLineOfTheSheet(uint inside, uint edge)
    {
        static RgbaImage Picture(uint inside, uint edge) => new(64, 48, [.. Enumerable.Range(0, 64 * 48).Select(i => i % 64 is 0 or 63 || i / 64 is 0 or 47 ? edge : inside)]);
        Assert.False(TileDrops.HasLines(Picture(inside, edge), 1));
        foreach (var part in new[] { 0.3, 0.6, 1 })
        {
            uint Mixed(int shift) => (uint)Math.Round((inside >> shift & 255) * (1 - part) + (TileDrops.Guide >> shift & 255) * part) << shift;
            Assert.True(TileDrops.HasLines(Picture(inside, 0xFF000000 | Mixed(16) | Mixed(8) | Mixed(0)), 1), $"{part}");
        }
    }
}
