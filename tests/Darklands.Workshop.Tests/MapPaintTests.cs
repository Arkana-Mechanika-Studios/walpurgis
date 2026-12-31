using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.LogicalTree;
using Darklands.Content.Maps;
using Darklands.Workshop.Maps;
using static Darklands.Workshop.Tests.MapEditsTests;

namespace Darklands.Workshop.Tests;

/// <summary>
/// Painting the land of a map: what each brush writes, that nothing else in the land's file changes, what it goes round and what it says, and
/// the page with its brushes, by mouse and by keys. The lands are made up for the tests.
/// </summary>
[Collection(WorkshopWindowTests.Collection)]
public sealed class MapPaintTests
{
    internal static LandBrush Brush(string key) => LandBrush.All.First(b => b.Key == key);

    internal static BrushInHand Hand(string key, int size = 1, bool natural = false) => new() { Brush = Brush(key), Size = size, Natural = natural };

    // a stroke over some squares, put in place
    internal static string Paint(RecordsPage.RecordsProject project, BrushInHand hand, params (int Column, int Row)[] way)
    {
        var map = MapOf(project);
        var stroke = new LandStroke(map, new LandKeep(map, project.MapStory), hand);
        foreach (var at in way)
        {
            stroke.To(at);
        }
        var done = stroke.Done(map);
        Assert.Null(done.Refused);
        if (done.Draft != map.Draft)
        {
            Done(project, _ => done);
        }
        return done.Said;
    }

    internal static char At(RecordsPage.RecordsProject project, int column, int row) => MapOf(project).Draft.Land![column, row];

    // ---- the letters and the shapes ----

    [Fact]
    public void EveryLetterHasItsBrush()
    {
        const string Letters = "_~=-m%gl.;,:sStTwWrRcCaA+fH*";
        Assert.Equal(Letters.Order(), LandBrush.All.SelectMany(b => b.Letters).Order());
        Assert.All(Letters, l => Assert.InRange(MapTerrain.CodeOf(l), 0, 29));
        Assert.Equal(-1, MapTerrain.CodeOf(' '));
        Assert.Equal(-1, MapTerrain.CodeOf('?'));
        Assert.Equal(-1, MapTerrain.CodeOf('é'));
        Assert.DoesNotContain(Letters, l => LandBrush.LetterWords(l).Length == 0);
    }

    [Theory]
    [InlineData("")]
    [InlineData("_______", 1)]
    [InlineData("________", 2)]
    [InlineData("_~_~", 4)]
    [InlineData("~~~~~~~~~~~~~~_", 3)]
    public void ARowsBytesAreTheGamesOwn(string letters, int bytes = 0) => Assert.Equal(bytes, MapTerrain.RowBytes(letters));

    [Fact]
    public void AWayHasNoGap()
    {
        for (var c = 0; c < 40; c += 3)
        {
            for (var r = 0; r < 60; r += 7)
            {
                var way = LandShapes.Way((20, 31), (c, r));
                Assert.Equal((20, 31), way[0]);
                Assert.Equal((c, r), way[^1]);
                Assert.All(way.Zip(way.Skip(1)), s => Assert.Contains(s.Second, LandShapes.Corners(s.First)));
            }
        }
    }

    [Theory]
    [InlineData(1, 1)]
    [InlineData(2, 11)]
    public void ABrushIsRoundOnTheScreen(int size, int squares) => Assert.Equal(squares, LandShapes.Round((20, 30), size, natural: false).Distinct().Count());

    [Fact]
    public void ANaturalEdgeIsTheSameEachTimeAndHasNoHole()
    {
        var round = LandShapes.Round((20, 31), 7, natural: false).ToHashSet();
        var natural = LandShapes.Round((20, 31), 7, natural: true).ToHashSet();
        Assert.Equal(natural, LandShapes.Round((20, 31), 7, natural: true).ToHashSet());
        Assert.NotEqual(round, natural);
        Assert.InRange(natural.Count, round.Count / 2, round.Count * 3 / 2);
        Assert.Superset(LandShapes.Round((20, 31), 4, natural: false).ToHashSet(), natural);
    }

    // ---- what a stroke writes ----

    [Fact]
    public Task OnlyThePaintedLettersChangeInTheFile() => OnMod("dl-paint-bytes", (project, folder) =>
    {
        var (world, land) = Bytes(folder);
        var said = Paint(project, Hand("hills", 3), (30, 60), (34, 60));
        Assert.StartsWith("Painted ", said, StringComparison.Ordinal);
        Assert.Single(project.UndoSteps, s => s.Contains("Painted rock", StringComparison.Ordinal));
        project.Save();
        var (worldNow, landNow) = Bytes(folder);
        Assert.Equal(world, worldNow);
        Assert.Equal(land.Length, landNow.Length);
        var changed = Enumerable.Range(0, land.Length).Where(i => land[i] != landNow[i]).ToList();
        Assert.InRange(changed.Count, 20, 80);
        Assert.All(changed, i => Assert.Equal(('_', 'r'), ((char)land[i], (char)landNow[i])));
        // one step back, and the file is as its author wrote it
        project.Undo();
        project.Save();
        Assert.Equal(land, Bytes(folder).Land);
    });

    [Fact]
    public Task ABrushGoesOnWithTheKindThatIsThere() => OnMod("dl-paint-kinds", (project, _) =>
    {
        // t at 30 and T at 31 in row 10
        Paint(project, Hand("woods"), (31, 10), (33, 14));
        Assert.Equal('T', At(project, 33, 14));
        Assert.Equal('t', At(project, 30, 10));
        // a wide one leaves the woods of both kinds as they are
        Paint(project, Hand("woods", 5), (30, 10));
        Assert.Equal(('t', 'T'), (At(project, 30, 10), At(project, 31, 10)));
        // and one kept to a kind paints over them
        var hand = Hand("woods", 5);
        hand.Always["woods"] = 'W';
        Paint(project, hand, (30, 10));
        Assert.Equal(('W', 'W'), (At(project, 30, 10), At(project, 31, 10)));
        Paint(project, Hand("woods"), (60, 100));
        Assert.Equal('t', At(project, 60, 100));
    });

    [Fact]
    public Task ARoadOverARiverIsABridge() => OnMod("dl-paint-road", (project, _) =>
    {
        Paint(project, Hand("small-river"), (30, 60), (50, 60));
        Paint(project, Hand("road"), (40, 50), (40, 70));
        Assert.Equal('H', At(project, 40, 60));
        var land = MapOf(project).Draft.Land!;
        var bridges = Enumerable.Range(50, 21).SelectMany(r => Enumerable.Range(0, 80).Where(c => land[c, r] == 'H')).Count();
        Assert.InRange(bridges, 1, 2);
        // a river painted along the road again leaves the bridge, and makes one of the road
        Paint(project, Hand("small-river"), (30, 66), (50, 66));
        Assert.Contains('H', Enumerable.Range(38, 5).Select(c => MapOf(project).Draft.Land![c, 66]));
        // the sea stops a road
        Paint(project, Hand("road"), (2, 80), (10, 80));
        Assert.Equal('~', At(project, 2, 80));
        Assert.Equal('+', At(project, 10, 80));
        // a ford goes on a river only
        Assert.Contains("goes on a river", Paint(project, Hand("ford"), (60, 100)), StringComparison.Ordinal);
        Paint(project, Hand("ford"), (32, 60));
        Assert.Equal('f', At(project, 32, 60));
        // a wide brush goes round the ways when it is told to
        var hand = Hand("marsh", 5);
        hand.SparesWays = true;
        Paint(project, hand, (40, 60));
        Assert.Equal('H', At(project, 40, 60));
        hand.SparesWays = false;
        Paint(project, hand, (40, 60));
        Assert.Equal('%', At(project, 40, 60));
    });

    [Fact]
    public Task ATownsGroundAndGateStay() => OnMod("dl-paint-ground", (project, _) =>
    {
        var town = MapOf(project).Spots[0];
        var said = Paint(project, Hand("sea", 7), town.At!.Value);
        Assert.Contains($"went round the ground of {town.Name}", said, StringComparison.Ordinal);
        Assert.Equal('*', At(project, town.At.Value.Column, town.At.Value.Row));
        Assert.NotEqual('~', At(project, town.Exit!.Value.Column, town.Exit.Value.Row + 1));
        Assert.DoesNotContain(MapOf(project).Findings, f => f.IsProblem);
        // the town's square can only be painted with its own brush, and ground lies only beside a town
        Assert.Contains("must touch", Paint(project, Hand("ground"), (70, 120)), StringComparison.Ordinal);
    });

    [Fact]
    public Task TownGroundIsPutDownAndTakenAway() => OnMod("dl-paint-townground", (project, _) =>
    {
        var town = MapOf(project).Spots[0].At!.Value;
        Paint(project, Hand("woods"), (town.Column + 2, town.Row));
        var hand = Hand("ground");
        Paint(project, hand, (town.Column + 2, town.Row));
        Assert.Equal('*', At(project, town.Column + 2, town.Row));
        hand.TakesAway = true;
        // the land it was laid over comes back, and the town's own square stays
        Paint(project, hand, (town.Column + 2, town.Row));
        Assert.Equal('t', At(project, town.Column + 2, town.Row));
        Assert.Contains("went round", Paint(project, hand, town), StringComparison.Ordinal);
        Assert.Equal('*', At(project, town.Column, town.Row));
    });

    [Fact]
    public Task AFillStaysInItsStretch() => OnMod("dl-paint-fill", (project, _) =>
    {
        // a ring of a small river, filled inside
        Paint(project, Hand("small-river"), (25, 110), (35, 110), (35, 125), (25, 125), (25, 110));
        var map = MapOf(project);
        var fill = new LandStroke(map, new LandKeep(map, project.MapStory), Hand("fields"));
        Assert.Null(fill.Fill((30, 117)));
        Assert.All(fill.Squares, s => Assert.True(s.Column is >= 24 and <= 36 && s.Row is > 109 and < 126));
        Assert.InRange(fill.Squares.Count, 100, 200);
        Assert.Contains("only a stretch", new LandStroke(map, new LandKeep(map, project.MapStory), Hand("fields")).Fill((25, 110)), StringComparison.OrdinalIgnoreCase);
        Assert.Contains("already", new LandStroke(map, new LandKeep(map, project.MapStory), Hand("plain")).Fill((60, 117)), StringComparison.Ordinal);
    });

    [Fact]
    public Task ARowWithNoRoomStaysAsItIs() => OnMod("dl-paint-row", (project, folder) =>
    {
        // a map 300 wide, one row of which changes as often as there is room for: 195 single squares, and 15 stretches of seven
        var rows = File.ReadAllLines(Path.Combine(folder, "land.txt")).Select(r => r + new string('_', 300 - r.Length)).ToArray();
        rows[100] = string.Concat(Enumerable.Range(0, 195).Select(i => i % 2 == 0 ? '_' : 's')) + new string('g', 105);
        Assert.Equal(MapTerrain.MostRowBytes, MapTerrain.RowBytes(rows[100]));
        File.WriteAllText(Path.Combine(folder, "land.txt"), string.Join("\n", rows));
        Assert.Contains("Row 100 was left", Paint(project, Hand("woods"), (250, 100)), StringComparison.Ordinal);
        Assert.Contains("Row 100 was left", Paint(project, Hand("woods", 3), (250, 100)), StringComparison.Ordinal);
        Assert.Equal(('g', 't'), (At(project, 250, 100), At(project, 250, 101)));
    });

    [Fact]
    public Task AChangeInAnotherProgramMeanwhileIsNotPaintedOver() => OnMod("dl-paint-other", (project, folder) =>
    {
        var map = MapOf(project);
        var stroke = new LandStroke(map, new LandKeep(map, project.MapStory), Hand("woods", 3));
        stroke.To((40, 60));
        var text = File.ReadAllText(Path.Combine(folder, "land.txt"));
        File.WriteAllText(Path.Combine(folder, "land.txt"), text[..^3] + "gg_");
        Assert.Contains("another program", Refused(project, stroke.Done), StringComparison.Ordinal);
    });

    // ---- the page ----

    internal static Task OnPage(string name, Func<Shell.ModShell, Window, MapsPage, Task> run, double width = 1280) => MapsPageTests.OnNewMod(name, async (shell, window, author) =>
    {
        var land = MadeUpLand.Of(120, 220, 12, 30);
        var page = await MapsPageTests.BringIn(shell, land.Write(Path.Combine(author, "northland"), land.World(homeCity: MapsPageTests.Harbour)));
        shell.Save();
        page.Paint(true);
        MapsPageTests.Settle();
        page.View!.Centre(60, 110, 1);
        Frames(window);
        await run(shell, window, page);
    }, width);

    private static void Frames(Window window)
    {
        for (var i = 0; i < 6; i++)
        {
            MapsPageTests.Settle();
            window.CaptureRenderedFrame();
        }
    }

    internal static Point On(MapsPage page, Window window, int column, int row) => page.View!.TranslatePoint(page.View!.PointOf(column, row), window)!.Value;

    internal static void Press(Window window, Key key, RawInputModifiers with = RawInputModifiers.None, PhysicalKey physical = PhysicalKey.None) =>
        window.KeyPress(key, with, physical, null);

    [Fact]
    public Task AStrokeIsOneStepOfTheUndo() => OnPage("dl-paint-page", async (shell, window, page) =>
    {
        Assert.NotNull(page.BrushBar);
        Assert.False(page.PanelShown);
        page.BrushBar!.Change(h => (h.Brush, h.Size) = (Brush("mountains"), 3));
        var (before, steps) = (page.Map!.Draft.Land!.Text, page.Project.UndoSteps.Count);
        window.MouseMove(On(page, window, 55, 110));
        window.MouseDown(On(page, window, 55, 110), MouseButton.Left);
        window.MouseMove(On(page, window, 60, 118));
        window.MouseMove(On(page, window, 66, 106));
        // seen while it is painted, and no change of the map yet
        Assert.NotEmpty(page.View!.Stroke!.Squares);
        Assert.Equal(before, page.Map.Draft.Land.Text);
        window.MouseUp(On(page, window, 66, 106), MouseButton.Left);
        MapsPageTests.Settle();
        Assert.Null(page.View.Stroke);
        Assert.NotEqual(before, page.Map.Draft.Land!.Text);
        Assert.Equal(steps + 1, page.Project.UndoSteps.Count);
        Assert.True(page.Painting);
        // the pictures of the land are the ones a page drawn anew would show
        Frames(window);
        shell.Undo();
        MapsPageTests.Settle();
        Assert.Equal(before, page.Map.Draft.Land.Text);
        Assert.True(page.Painting);
        await MapsPageTests.Walked(page);
    });

    [Fact]
    public Task TheKeysPaintToo() => OnPage("dl-paint-keys", (_, window, page) =>
    {
        var view = page.View!;
        view.Focus();
        view.LookAt((60, 110));
        var steps = page.Project.UndoSteps.Count;
        // the ninth brush, one square wide
        Press(window, Key.D9);
        Assert.Equal("woods", view.Hand!.Brush.Key);
        Press(window, Key.N);
        Press(window, Key.N);
        Assert.Equal(1, view.Hand.Size);
        Press(window, Key.Right, RawInputModifiers.Shift);
        Press(window, Key.Right, RawInputModifiers.Shift);
        Assert.Equal((62, 110), view.Looked);
        Assert.Equal(steps, page.Project.UndoSteps.Count);
        window.KeyRelease(Key.LeftShift, RawInputModifiers.None, PhysicalKey.ShiftLeft, null);
        MapsPageTests.Settle();
        Assert.Equal(steps + 1, page.Project.UndoSteps.Count);
        Assert.All(new[] { 60, 61, 62 }, c => Assert.Equal("woods", LandBrush.Of(page.Map!.Draft.Land![c, 110])!.Key));
        // the land there is taken up, and a line goes from key to key
        Press(window, Key.PageDown);
        Assert.Equal("hills", view.Hand.Brush.Key);
        Press(window, Key.I);
        Assert.Equal("woods", view.Hand.Brush.Key);
        Press(window, Key.L);
        Press(window, Key.Enter);
        Assert.True(view.InLine);
        for (var i = 0; i < 5; i++)
        {
            Press(window, Key.Down);
        }
        Press(window, Key.Enter);
        MapsPageTests.Settle();
        Assert.Equal(steps + 2, page.Project.UndoSteps.Count);
        Assert.True(view.InLine);
        Press(window, Key.Escape);
        Assert.False(view.InLine);
        Assert.True(page.Painting);
        Press(window, Key.Escape);
        MapsPageTests.Settle();
        Assert.False(page.Painting);
        Assert.Null(view.Hand);
        Assert.True(page.PanelShown);
        return Task.CompletedTask;
    });

    [Fact]
    public Task TheRightButtonTakesUpTheLandAndMovesTheMap() => OnPage("dl-paint-pick", (_, window, page) =>
    {
        var (view, land) = (page.View!, page.Map!.Draft.Land!);
        var road = Enumerable.Range(90, 40).SelectMany(r => Enumerable.Range(45, 30).Select(c => (Column: c, Row: r))).First(s => land[s.Column, s.Row] == '+');
        MapsPageTests.Click(window, On(page, window, road.Column, road.Row), MouseButton.Right);
        Assert.Equal("road", view.Hand!.Brush.Key);
        var steps = page.Project.UndoSteps.Count;
        var (from, was) = (On(page, window, 60, 110), view.PointOf(60, 110));
        window.MouseDown(from, MouseButton.Right);
        window.MouseMove(from + new Vector(-60, -20));
        window.MouseUp(from + new Vector(-60, -20), MouseButton.Right);
        Assert.Equal(was + new Vector(-60, -20), view.PointOf(60, 110));
        Assert.Equal(steps, page.Project.UndoSteps.Count);
        return Task.CompletedTask;
    });

    /// <summary>What is painted looks, before the button is let go, as the map does once it is read anew.</summary>
    [Fact]
    public Task APaintedLandJoinsAsItWillInTheGame() => OnPage("dl-paint-look", (_, window, page) =>
    {
        page.BrushBar!.Change(h => (h.Brush, h.Size) = (Brush("woods"), 5));
        var (from, to) = (On(page, window, 54, 104), On(page, window, 64, 116));
        window.MouseMove(from);
        window.MouseDown(from, MouseButton.Left);
        window.MouseMove(to);
        Frames(window);
        uint[] Land() => page.View!.Tiles!.PixelsOf(3, 1).Concat(page.View.Tiles.PixelsOf(4, 1)).Concat(page.View.Tiles.PixelsOf(3, 2)).ToArray();
        var live = Land();
        window.MouseUp(to, MouseButton.Left);
        Frames(window);
        Assert.Equal(live, Land());
        var anew = new MapView(page.Map!, page.Project.Game.Files);
        Assert.Equal(anew.Tiles!.PixelsOf(3, 1).Concat(anew.Tiles.PixelsOf(4, 1)).Concat(anew.Tiles.PixelsOf(3, 2)), live);
        return Task.CompletedTask;
    });

    /// <summary>The picture of the guide: made-up tiles on a made-up land, nothing of the game's; saved only when asked for.</summary>
    [Fact]
    public Task TheGuidesPicture() => MapsPageTests.OnNewMod("dl-guide-paint", async (shell, window, author) =>
    {
        var land = MadeUpLand.Of(120, 220, 12, 30);
        var page = await MapsPageTests.BringIn(shell, land.Write(Path.Combine(author, "northland"), land.World(homeCity: MapsPageTests.Harbour)));
        page.OpenTiles();
        Assert.Null(page.Tiles!.BringAll([MapTilesPageTests.GuideSheet(author, 0), MapTilesPageTests.GuideSheet(author, 1)]));
        page.CloseTiles();
        shell.Save();
        await MapsPageTests.Walked(page);
        page.Paint(true);
        MapsPageTests.Settle();
        // (the pictures of the brushes are the map's own)
        Assert.NotNull(page.Map!.Tiles);
        // a bay in the coast of the west
        page.View!.Centre(26, 108, 1);
        page.BrushBar!.Change(h => (h.Brush, h.Size) = (Brush("sea"), 6));
        window.MouseMove(On(page, window, 14, 92));
        window.MouseDown(On(page, window, 14, 92), MouseButton.Left);
        window.MouseMove(On(page, window, 21, 102));
        window.MouseMove(On(page, window, 23, 116));
        window.MouseMove(On(page, window, 15, 128));
        Frames(window);
        new GuideShots().Save(window, "14-paint");
        window.MouseUp(On(page, window, 15, 128), MouseButton.Left);
    });

    /// <summary>The page while it is painted on, to be looked at: saved only when asked for (<see cref="GuideShots"/>).</summary>
    [Theory]
    [InlineData(1280)]
    [InlineData(900)]
    public Task ThePagesPictures(int width) => OnPage("dl-paint-shots", async (_, window, page) =>
    {
        var shots = new GuideShots();
        void Save(string name)
        {
            Frames(window);
            shots.Save(window, $"4f-{width}-{name}");
        }
        Save("paint");
        page.BrushBar!.Change(h => (h.Brush, h.Size) = (Brush("sea"), 7));
        window.MouseMove(On(page, window, 52, 104));
        window.MouseDown(On(page, window, 52, 104), MouseButton.Left);
        window.MouseMove(On(page, window, 60, 112));
        window.MouseMove(On(page, window, 68, 110));
        Save("stroke");
        window.MouseUp(On(page, window, 68, 110), MouseButton.Left);
        Assert.Contains("cannot walk to", page.LookedWords, StringComparison.Ordinal);
        await MapsPageTests.Walked(page);
        Save("cut");
        page.BrushBar!.Change(h => (h.Brush, h.Tool) = (Brush("road"), PaintTool.Line));
        MapsPageTests.Click(window, On(page, window, 50, 120));
        window.MouseMove(On(page, window, 66, 126));
        Save("line");
        page.View!.ShowWhole();
        page.BrushBar!.Change(h => (h.Brush, h.Tool, h.Size) = (Brush("woods"), PaintTool.Brush, 7));
        window.MouseMove(On(page, window, 60, 60));
        Save("whole");
    }, width);
}
