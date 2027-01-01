using System.Diagnostics;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.LogicalTree;
using Avalonia.VisualTree;
using Darklands.Content;
using Darklands.Content.Maps;
using Darklands.Simulation.Mods;
using Darklands.Workshop.Maps;
using Darklands.Workshop.MediaPage;
using Darklands.Workshop.Shell;
using Xunit.Abstractions;
using static Darklands.Workshop.Tests.MapPaintTests;
using static Darklands.Workshop.Tests.MapsPageTests;

namespace Darklands.Workshop.Tests;

/// <summary>
/// A map that begins empty (docs/workshop/14-maps.md): what the form asks then, that the page, Try, Check and Pack say the same one thing
/// that comes next, and that an unfinished map is saved, opened and taken back like any other.
/// </summary>
[Collection(WorkshopWindowTests.Collection)]
public sealed class EmptyMapTests(ITestOutputHelper output)
{
    private static MapsPage Maps(ModShell shell)
    {
        shell.Show(ShellPart.MapsKey);
        return shell.Maps!;
    }

    // makes a map of one beginning, as the button of the form does
    private static async Task<MapsPage> Make(ModShell shell, NewLandShape shape, (int, int)? own = null, string name = "The Salt Isles")
    {
        var page = Maps(shell);
        page.MakeNew();
        page.Making!.Answer(name: name, own: own, shape: shape);
        await page.Making.Ready;
        page.Making.Make();
        await Walked(page);
        Assert.Null(page.Making);
        return page;
    }

    private static List<string> Shown(Control of) => [.. of.GetVisualDescendants().OfType<TextBlock>().Where(t => t.IsEffectivelyVisible).Select(t => t.Text ?? "")];

    private static Button ButtonOf(Control of, string words) =>
        of.GetVisualDescendants().OfType<Button>().First(b => b.IsEffectivelyVisible && b.GetLogicalDescendants().OfType<TextBlock>().Any(t => t.Text == words));

    private static void Press(Control of, string words)
    {
        ButtonOf(of, words).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Settle();
    }

    // one stroke of the brush in hand from square to square, on the page itself
    private static void Stroke(MapsPage page, Window window, params (int Column, int Row)[] way)
    {
        window.MouseMove(On(page, window, way[0].Column, way[0].Row));
        window.MouseDown(On(page, window, way[0].Column, way[0].Row), MouseButton.Left);
        foreach (var (column, row) in way[1..])
        {
            window.MouseMove(On(page, window, column, row));
        }
        window.MouseUp(On(page, window, way[^1].Column, way[^1].Row), MouseButton.Left);
        Settle();
    }

    private static void Click(MapsPage page, Window window, int column, int row) => MapsPageTests.Click(window, On(page, window, column, row));

    // a land across the middle of a small map, painted in one stroke
    private static readonly (int, int)[] Island = [(20, 100), (40, 110), (60, 100), (60, 124), (40, 134), (20, 124), (40, 118)];

    // ---- the form ----

    /// <summary>The four beginnings stand in this order, and the empty sea is chosen when the form opens.</summary>
    [Fact]
    public Task TheFormOffersFourBeginnings() => OnNewMod("dl-empty-four", async (shell, _, _) =>
    {
        var page = Maps(shell);
        page.MakeNew();
        await page.Making!.Ready;
        var choices = page.Making.GetLogicalDescendants().OfType<RadioButton>().Where(b => b.GroupName == "land").ToList();
        Assert.Equal(["Empty sea", "Empty grassland", "An island, ready made", "Wide land, ready made"], choices.Select(c => AutomationProperties.GetName(c)));
        Assert.Equal([true, false, false, false], choices.Select(c => c.IsChecked == true));
        Assert.Equal(NewLandShape.Sea, page.Making.Chosen.Shape);
        Assert.Equal("", page.Making.Why);
    });

    /// <summary>
    /// An empty beginning asks nothing about towns or ways and offers no other shape, and says what comes next. Going back and forth between
    /// the four loses no answer, and a name that no town could have stands in the way of a ready-made land only.
    /// </summary>
    [Fact]
    public Task AnEmptyBeginningAsksNothingAboutTowns() => OnNewMod("dl-empty-form", async (shell, _, _) =>
    {
        var page = Maps(shell);
        page.MakeNew();
        var form = page.Making!;
        string[] ofTowns = ["Its two towns, a day's walk apart, with a road between them", "How does the party come there?", "Another shape"];
        async Task Choose(string words)
        {
            form.GetLogicalDescendants().OfType<RadioButton>().Single(b => AutomationProperties.GetName(b) == words).IsChecked = true;
            await form.Ready;
            Settle();
        }
        form.Answer(harbour: "Gullwick", town: "Gullwick");
        for (var round = 0; round < 2; round++)
        {
            foreach (var (empty, says) in new[] { ("Empty sea", "nothing but sea"), ("Empty grassland", "open grassland") })
            {
                await Choose(empty);
                Assert.Empty(Shown(form).Intersect(ofTowns));
                Assert.Contains(Shown(form), t => t.Contains("put down two towns", StringComparison.Ordinal));
                Assert.Contains(says, form.Caption, StringComparison.Ordinal);
                Assert.Equal("", form.Why);
            }
            foreach (var ready in new[] { "An island, ready made", "Wide land, ready made" })
            {
                await Choose(ready);
                Assert.Equal(ofTowns.Length, Shown(form).Intersect(ofTowns).Count());
                Assert.DoesNotContain(Shown(form), t => t.Contains("put down two towns", StringComparison.Ordinal));
                Assert.Contains("two red marks", form.Caption, StringComparison.Ordinal);
                Assert.Contains("different names", form.Why, StringComparison.Ordinal);
                Assert.Equal(("Gullwick", "Gullwick"), (form.Chosen.Harbour, form.Chosen.Town));
            }
        }
    });

    /// <summary>
    /// The form asks for no town of the game to make the two towns of a ready-made land like: what each has is chosen in its panel.
    /// </summary>
    [Fact]
    public Task NoTownOfTheGameIsNeeded() => OnNewMod("dl-empty-takes", async (shell, _, _) =>
    {
        var page = Maps(shell);
        page.MakeNew();
        page.Making!.Answer(name: "Land", shape: NewLandShape.Island);
        await page.Making.Ready;
        Settle();
        Assert.Contains(Shown(page.Making), t => t.StartsWith("They begin small.", StringComparison.Ordinal));
        Assert.Equal("The harbour of the game's lands", AutomationProperties.GetName(Assert.Single(page.Making.GetVisualDescendants().OfType<CardEditor.SearchPick>())));
        page.Making.Make();
        await Walked(page);
        page.Choose(0, centre: true);
        Settle();
        Assert.Contains("How large it is", Shown(page));
        Assert.DoesNotContain("\"like\"", page.Map!.Draft.World, StringComparison.Ordinal);
    });

    // ---- the land ----

    /// <summary>
    /// An empty land of any size is one letter, but for the sea at the edges of the grassland: as wide as on every land made here.
    /// </summary>
    [Theory]
    [InlineData(24, 60)]
    [InlineData(80, 240)]
    [InlineData(320, 930)]
    [InlineData(1200, 2000)]
    public void AnEmptyLandIsEmpty(int columns, int rows)
    {
        var sea = LandText.Of(NewLand.Of(columns, rows, NewLandShape.Sea, 1).Text);
        var grass = LandText.Of(NewLand.Of(columns, rows, NewLandShape.Grass, 7).Text);
        for (var row = 0; row < rows; row++)
        {
            Assert.Equal(new string('~', columns), sea.Row(row).TrimEnd());
            Assert.Equal(row is < 8 || row >= rows - 8 ? new string('~', columns) : $"~~{new string('_', columns - 4)}~~", grass.Row(row).TrimEnd());
        }
        Assert.NotNull(MapTerrain.Parse(grass.Text, []));
    }

    // ---- from nothing to a map that can be tried ----

    /// <summary>
    /// The whole way, with the mouse: the brush is in the hand at once, the page says one thing at a time, and Try, T, Check and Pack say the
    /// same. In between the mod is saved and opened anew with nothing lost, and the game leaves it out calmly until it is finished.
    /// </summary>
    [Fact]
    public Task FromAnEmptySeaToAMapThatCanBeTried() => OnNewMod("dl-empty-way", async (shell, window, _) =>
    {
        var page = await Make(shell, NewLandShape.Sea);
        var folder = page.Project.Folder;
        Assert.Equal(["Made the map The Salt Isles"], page.Project.UndoSteps);
        Assert.True(page.Painting);
        Assert.Equal("plain", page.View!.Hand!.Brush.Key);
        SaysNext(MapSteps.Land);

        Stroke(page, window, Island);
        SaysNext(MapSteps.TwoTowns);

        Press(page, "Put down a town");
        Assert.False(page.Painting);
        Click(page, window, 24, 112);
        Assert.Contains("Put down a town", shell.StatusText, StringComparison.Ordinal);
        SaysNext(MapSteps.OneTown);

        Press(page, "Put down a town");
        Click(page, window, 52, 112);
        Assert.Null(page.NextStep);
        Assert.Contains("The map can be tried now.", shell.StatusText, StringComparison.Ordinal);
        Assert.DoesNotContain(Shown(page), t => t is MapSteps.Land or MapSteps.OneTown or MapSteps.TwoTowns or MapSteps.Way);
        await Walked(page);
        Assert.DoesNotContain(page.Findings, f => f.IsProblem);
        Assert.Null(page.TryWhyNot);
        Assert.NotNull(shell.TryContent);
        shell.Save();
        Assert.Empty(shell.Check());
        var mod = ModFolder.From(ModFolders.Read(folder));
        Assert.Empty(mod.Problems);
        Assert.Equal(new ModMapStart(null), Assert.Single(mod.Maps).NewGame);
        Assert.NotNull(shell.Pack());

        // what the page, the Try, the check and the pack say of an unfinished map, and what is in its files after a Save
        void SaysNext(string next)
        {
            Assert.Equal(next, page.NextStep);
            // (a town's own Try says it too)
            Assert.Contains(next, Shown(page));
            Assert.Equal(next, page.TryWhyNot);
            Assert.Null(shell.TryContent);
            Assert.Equal(next, page.TrySquare((40, 110)));

            var found = Assert.Single(shell.Check());
            Assert.Equal(next, found.Message);
            var told = Assert.Single(shell.ProblemsPanel.Problems, p => p.Level is MessageLevel.Warning or MessageLevel.Mistake);
            Assert.Equal(MessageLevel.Warning, told.Level);
            Assert.EndsWith(next, told.Text, StringComparison.Ordinal);
            Assert.StartsWith("To do: ", told.Text, StringComparison.Ordinal);
            Assert.Equal((ShellPart.MapsKey, page.Map!.Id), (told.Place!.Part, told.Place.Map));

            Assert.Null(shell.Pack());
            Assert.Equal($"Not packed. The map The Salt Isles is not finished. {next}", shell.StatusText);
            // (the game's own reading: a problem in plain words, and no map)
            var read = ModFolder.From(ModFolders.Read(folder));
            Assert.Contains("it is not finished", Assert.Single(read.Problems), StringComparison.Ordinal);
            Assert.Empty(read.Maps);
        }
    });

    /// <summary>T on the map, and a click on Try in the game, say what comes next instead of nothing.</summary>
    [Fact]
    public Task TryAndItsKeySayWhatComesNext() => OnNewMod("dl-empty-try", async (shell, window, _) =>
    {
        var page = await Make(shell, NewLandShape.Grass);
        page.Paint(false);
        page.View!.Focus();
        page.Say("");
        window.KeyPress(Key.T, RawInputModifiers.None, PhysicalKey.T, "t");
        Settle();
        Assert.Equal(MapSteps.TwoTowns, shell.StatusText);
        page.Say("");
        var tryIt = ButtonOf(window, "Try in the game");
        Assert.True(tryIt.IsEffectivelyEnabled);
        tryIt.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Settle();
        Assert.Equal(MapSteps.TwoTowns, shell.StatusText);
    });

    /// <summary>
    /// Every step undone to the very beginning and made again gives the same files, and the mod opened anew has the map as it was saved at
    /// each of them.
    /// </summary>
    [Fact]
    public Task AnUnfinishedMapIsSavedOpenedAndTakenBack() => OnNewMod("dl-empty-undo", async (shell, window, _) =>
    {
        var page = await Make(shell, NewLandShape.Sea);
        var folder = page.Project.Folder;
        Stroke(page, window, Island);
        page.Begin(OwnSpot.Town);
        Click(page, window, 24, 112);
        page.Begin(OwnSpot.Town);
        Click(page, window, 52, 112);
        await Walked(page);
        string[] steps = [MapSteps.Land, MapSteps.TwoTowns, MapSteps.OneTown];
        var texts = new List<(string World, string Land)> { Texts() };
        foreach (var step in steps.Reverse())
        {
            shell.Undo();
            Assert.Equal(step, page.NextStep);
            texts.Insert(0, Texts());
            shell.Save();
            Assert.Equal(texts[0], OnDisk());
        }
        shell.Undo();
        Assert.Null(page.Map);
        Assert.False(page.Painting);
        shell.Save();
        shell.Redo();
        for (var i = 0; i < texts.Count; i++)
        {
            Assert.Equal(texts[i], Texts());
            Assert.Equal(steps.ElementAtOrDefault(i), page.NextStep);
            shell.Save();
            Assert.Equal(texts[i], OnDisk());
            if (i < steps.Length)
            {
                shell.Redo();
            }
        }
        // closed and opened with one town
        shell.Undo();
        shell.Save();
        shell.OpenMod(folder);
        page = Maps(shell);
        await Walked(page);
        Assert.Equal((texts[2], MapSteps.OneTown), (Texts(), page.NextStep));
        Assert.Contains(MapSteps.OneTown, Shown(page));
        page.Begin(OwnSpot.Town);
        Click(page, window, 52, 112);
        Assert.Equal((2, null), (page.Map!.Spots.Count, page.NextStep));

        (string, string) Texts() => (page.Map!.Draft.World!, page.Map.Draft.Land!.Text);
        (string, string) OnDisk() => (File.ReadAllText(Path.Combine(folder, "world", "the-salt-isles", "world.json")),
            File.ReadAllText(Path.Combine(folder, "world", "the-salt-isles", "land.txt")));
    });

    /// <summary>
    /// The pictures of a map that is not finished: its small map is shown, a mistake in its tiles is told, and neither is offered as a
    /// card's picture.
    /// </summary>
    [Fact]
    public Task TheOwnPicturesOfAnUnfinishedMap() => OnNewMod("dl-empty-pictures", async (shell, _, author) =>
    {
        var page = await Make(shell, NewLandShape.Grass);
        var sheet = Path.Combine(Directory.CreateDirectory(author).FullName, "sheet.png");
        Assert.Null(page.SaveSheet(sheet));
        Assert.Null(page.BringSmallMap(sheet));
        Assert.Null(page.Map!.Sound);
        Assert.NotNull(page.Map.Pictures.SmallMap);
        page.Paint(false);
        await Walked(page);
        Assert.DoesNotContain(Shown(page), t => t.Contains("cannot be shown", StringComparison.Ordinal));
        Assert.Contains(Shown(page), t => t.StartsWith("sheet.png, ", StringComparison.Ordinal));
        shell.Save();

        // tiles put there by hand: a good one, and one that is no picture
        var folder = page.Project.Folder;
        var world = Path.Combine(folder, "world", "the-salt-isles", "world.json");
        var tiles = Path.Combine(folder, "world", "the-salt-isles", "tiles", "PICS");
        MapTilesPageTests.Tile(tiles, "MAPICONS.PIC#r9c0.png", 0x1E4A22);
        File.WriteAllText(Path.Combine(tiles, "MAPICONS.PIC#r8c0.png"), "no picture");
        File.WriteAllText(world, File.ReadAllText(world).Replace("\"smallMap\"", "\"tiles\": \"tiles\", \"smallMap\"", StringComparison.Ordinal));
        var mod = ModFolder.From(ModFolders.Read(folder));
        Assert.Empty(mod.Maps);
        Assert.NotNull(mod.PicturesOfMaps["the-salt-isles"].Tiles);
        Assert.Contains(mod.MapFindings, f => f.Finding is { IsProblem: false, Topic: MapTopic.Tiles } && f.Finding.Words.Contains("r8c0", StringComparison.Ordinal));
        Assert.Empty(ModMedia.Read(folder).Pictures);

        // the same map brought into another mod is a thing to do there, no mistake
        page.BringIn(world);
        Settle();
        var said = Shown(page).ToList();
        Assert.Contains("It is not finished yet. You can bring it in and go on with it here:", said);
        Assert.DoesNotContain(said, t => t.StartsWith("The game could not play it", StringComparison.Ordinal));
    });

    // ---- towns ----

    /// <summary>
    /// Without land no town is taken in hand or put down, and that is said plainly; a single square has no room for its gate.
    /// </summary>
    [Fact]
    public Task ATownNeedsLand() => OnNewMod("dl-empty-noland", async (shell, window, _) =>
    {
        var page = await Make(shell, NewLandShape.Sea);
        page.Begin(OwnSpot.Town);
        Assert.Null(page.View!.Held);
        Assert.Equal("There is no land to put it on yet: paint some first.", shell.StatusText);
        Assert.Equal("The town cannot stand there: that is the sea.", page.Edit(m => MapEdits.PutDown(m, OwnSpot.Town, (40, 120), new HashSet<string>(), out int _)));

        page.Paint(true);
        page.BrushBar!.Change(h => h.Size = 1);
        Stroke(page, window, (40, 120));
        Assert.Equal('_', page.Map!.Draft.Land![40, 120]);
        Assert.Equal(1, page.Map.Draft.Land.Text.Count(c => c == '_'));
        Assert.Equal(MapSteps.TwoTowns, page.NextStep);
        page.Begin(OwnSpot.Town);
        Click(page, window, 40, 120);
        Assert.Equal("The town cannot stand there: there is no free land beside it for its gate.", shell.StatusText);
        Assert.Empty(page.Map.Spots);
    });

    /// <summary>
    /// A town is taken out also when only two are left: the map is unfinished then, and another can be put down. With the ready-made harbour
    /// its ships and the new game go; once there are two towns again the page asks how the party comes, and one answer is enough.
    /// </summary>
    [Fact]
    public Task TheLastTownsCanBeTakenOut() => OnNewMod("dl-empty-out", async (shell, _, _) =>
    {
        var page = await Make(shell, NewLandShape.Island);
        Assert.Null(page.NextStep);
        var harbour = page.Map!.Spots[0];
        Assert.Null(page.TakeOut(harbour));
        Assert.Equal(MapSteps.OneTown, page.NextStep);
        Assert.Null(page.TakeOut(page.Map.Spots[0]));
        Assert.Equal(MapSteps.TwoTowns, page.NextStep);
        shell.Undo();
        Assert.Null(page.Edit(m => MapEdits.PutDown(m, OwnSpot.Town, harbour.At!.Value, page.Project.UsedOnMap(m.Id), out int _)));
        Assert.Equal((MapSteps.Way, MapSteps.Way), (page.NextStep, page.TryWhyNot));
        await Walked(page);
        Assert.Equal(MapSteps.Way, page.TryWhyNot);
        Assert.Equal(MapSteps.Way, Assert.Single(shell.Check()).Message);

        // the map's panel asks it: ships to the town by the sea, or a new game
        Press(page, "Show me where");
        Assert.Contains(Shown(page), t => t.StartsWith("Ships sail to New town, and back", StringComparison.Ordinal));
        var town = page.Map.Spots.Single(s => s.Name == "New town");
        Assert.Null(page.Edit(m => MapEdits.HomeShips(m, town.Number, Harbour, "Hamburg", sail: true)));
        Assert.Null(page.NextStep);
        shell.Undo();
        page.SetNewGame("*");
        Assert.Null(page.NextStep);
        await Walked(page);
        Assert.Null(page.TryWhyNot);
    });

    /// <summary>A Try from another page of the mod says which map is not finished, and starts nothing.</summary>
    [Fact]
    public Task AnotherPagesTryNamesTheMap() => OnNewMod("dl-empty-other", async (shell, _, _) =>
    {
        await Make(shell, NewLandShape.Grass);
        Assert.Equal($"Not started. The map The Salt Isles is not finished. {MapSteps.TwoTowns}",
            shell.Records.StartTry(() => throw new InvalidOperationException("the game must not be started")));
        shell.Show(ShellPart.OverviewKey);
        Settle();
        Assert.Contains(shell.GetVisualDescendants().OfType<TextBlock>(), t => t.Text == $"The map The Salt Isles is not finished. {MapSteps.TwoTowns}");
    });

    // ---- painting on nothing ----

    /// <summary>
    /// The whole sea filled with land and filled with sea again is the land it was; the page says each time what comes next.
    /// </summary>
    [Fact]
    public Task TheWholeSeaIsPaintedOverAndBack() => OnNewMod("dl-empty-fill", async (shell, window, _) =>
    {
        var page = await Make(shell, NewLandShape.Sea);
        var before = page.Map!.Draft.Land!.Text;
        page.BrushBar!.Change(h => h.Tool = PaintTool.Fill);
        Click(page, window, 40, 120);
        Assert.DoesNotContain('~', page.Map.Draft.Land!.Text);
        Assert.Equal(MapSteps.TwoTowns, page.NextStep);
        page.BrushBar!.Change(h => h.Brush = Brush("sea"));
        Click(page, window, 30, 90);
        Assert.Equal((before, MapSteps.Land), (page.Map.Draft.Land!.Text, page.NextStep));
        shell.Undo();
        shell.Undo();
        Assert.Equal(before, page.Map.Draft.Land!.Text);
        await Walked(page);
    });

    /// <summary>
    /// Two strokes right after each other on a land just begun are two steps, and neither is told as having cut something off.
    /// </summary>
    [Fact]
    public Task TwoQuickStrokesAreTwoSteps() => OnNewMod("dl-empty-quick", async (shell, window, _) =>
    {
        var page = await Make(shell, NewLandShape.Sea);
        Stroke(page, window, (20, 100), (40, 110));
        Stroke(page, window, (40, 130), (60, 120));
        Assert.Equal(3, page.Project.UndoSteps.Count);
        await Walked(page);
        Assert.DoesNotContain("Ctrl+Z takes", shell.StatusText, StringComparison.Ordinal);
        shell.Undo();
        Assert.Equal(MapSteps.TwoTowns, page.NextStep);
        shell.Undo();
        Assert.Equal(MapSteps.Land, page.NextStep);
    });

    /// <summary>
    /// On a wide empty map a row takes only so many changes of land: what has no room is left out, and the map stays one the game reads.
    /// </summary>
    [Fact]
    public Task AFullRowTakesNoMore() => OnNewMod("dl-empty-full", async (shell, _, _) =>
    {
        var page = await Make(shell, NewLandShape.Sea, own: (1200, 60));
        var map = page.Map!;
        var stroke = new LandStroke(map, new LandKeep(map, page.Project.MapStory), Hand("woods"));
        for (var column = 10; column < 1190 && stroke.LeftOut.Count == 0; column += 4)
        {
            // (each put down by itself: a stroke goes on from square to square)
            stroke = new LandStroke(map, new LandKeep(map, page.Project.MapStory), Hand("woods"));
            stroke.To((column, 30));
            if (stroke.Squares.Count > 0)
            {
                Assert.Null(page.Edit(stroke.Done));
                map = page.Map!;
            }
        }
        Assert.NotEmpty(stroke.LeftOut);
        Assert.NotNull(MapTerrain.Parse(map.Draft.Land!.Text, []));
        await Walked(page);
    });

    /// <summary>The smallest and the largest map: made, painted, two towns, checked. How long each takes is written out.</summary>
    [Theory]
    [InlineData(24, 60)]
    [InlineData(1200, 2000)]
    public Task TheSmallestAndTheLargest(int columns, int rows) => OnNewMod("dl-empty-size", async (shell, _, _) =>
    {
        foreach (var shape in new[] { NewLandShape.Sea, NewLandShape.Grass })
        {
            var clock = Stopwatch.StartNew();
            void Took(string what)
            {
                output.WriteLine($"{columns} by {rows}, {shape}: {what} {clock.ElapsedMilliseconds} ms");
                clock.Restart();
            }
            var page = await Make(shell, shape, own: (columns, rows), name: shape.ToString());
            Took("made and shown");
            Assert.Equal((columns, rows), (page.Map!.Land!.Columns, page.Map.Land.Rows));
            var hand = Hand("plain", 7);
            var stroke = new LandStroke(page.Map, new LandKeep(page.Map, page.Project.MapStory), hand);
            stroke.To((5, 20));
            stroke.To((columns - 6, 40));
            if (shape == NewLandShape.Sea)
            {
                Assert.Null(page.Edit(stroke.Done));
            }
            Took("a stroke right across");
            foreach (var at in new[] { (6, 20), (columns - 8, 40) })
            {
                Assert.Null(page.Edit(m => MapEdits.PutDown(m, OwnSpot.Town, at, page.Project.UsedOnMap(m.Id), out int _)));
            }
            Took("two towns");
            Assert.Null(page.NextStep);
            await Walked(page);
            Took("checked");
            Assert.Null(page.TryWhyNot);
            Assert.DoesNotContain(page.Findings, f => f.IsProblem);
        }
        var saved = Stopwatch.StartNew();
        shell.Save();
        output.WriteLine($"{columns} by {rows}: both saved {saved.ElapsedMilliseconds} ms");
    });

    // ---- the keyboard alone ----

    /// <summary>
    /// From the form to a map that can be tried without the mouse: Tab and the space bar choose a beginning, Enter makes the map, keys do the
    /// rest.
    /// </summary>
    [Fact]
    public Task TheKeyboardIsEnough() => OnNewMod("dl-empty-keys", async (shell, window, _) =>
    {
        var page = Maps(shell);
        page.MakeNew();
        await page.Making!.Ready;
        Settle();
        void Key(Key key)
        {
            window.KeyPress(key, RawInputModifiers.None, PhysicalKey.None, null);
            window.KeyRelease(key, RawInputModifiers.None, PhysicalKey.None, null);
            Settle();
        }
        string? Focused() => TopLevel.GetTopLevel(page)!.FocusManager!.GetFocusedElement() is Control c ? AutomationProperties.GetName(c) ?? (c as Button)?.GetLogicalDescendants()
            .OfType<TextBlock>().FirstOrDefault()?.Text : null;
        void TabTo(string name)
        {
            // (a town's panel has many fields to go through)
            for (var i = 0; i < 150 && Focused() != name; i++)
            {
                Key(Avalonia.Input.Key.Tab);
            }
            Assert.Equal(name, Focused());
        }
        TabTo("Empty grassland");
        Key(Avalonia.Input.Key.Space);
        Assert.Equal(NewLandShape.Grass, page.Making.Chosen.Shape);
        await page.Making.Ready;
        TabTo("Make the map");
        Key(Avalonia.Input.Key.Enter);
        await Walked(page);
        Assert.True(page.Painting);
        Key(Avalonia.Input.Key.Escape);
        Assert.False(page.Painting);
        for (var town = 0; town < 2; town++)
        {
            TabTo("Put down a town");
            Key(Avalonia.Input.Key.Enter);
            Assert.NotNull(page.View!.Held);
            page.View.LookAt((20 + town * 30, 100));
            Key(Avalonia.Input.Key.Enter);
            page.View.Focus();
        }
        Assert.Equal(2, page.Map!.Spots.Count);
        Assert.Null(page.NextStep);
    });

    // ---- pictures ----

    /// <summary>
    /// The form with each beginning, also in a low and a narrow window, and the map just begun, with one town and with two: to be looked at,
    /// saved only when asked for (<see cref="GuideShots"/>). The form's button is in sight in all of them.
    /// </summary>
    [Theory]
    [InlineData(1280, 800)]
    [InlineData(820, 560)]
    public Task ThePictures(int width, int height) => OnNewMod("dl-guide-empty", async (shell, window, _) =>
    {
        var shots = new GuideShots();
        var page = Maps(shell);
        shell.Save();
        page.MakeNew();
        foreach (var shape in Enum.GetValues<NewLandShape>())
        {
            var name = shape.ToString().ToLowerInvariant();
            page.Making!.Answer(name: "The Salt Isles", shape: shape, harbour: "Gullwick", town: "Fernholt");
            await page.Making.Ready;
            shots.Save(window, $"5-{width}-form-{name}");
            var make = ButtonOf(page, "Make the map");
            Assert.True(make.TranslatePoint(new Point(make.Bounds.Width, make.Bounds.Height), window) is { } end && end.X <= width && end.Y <= height);
            if (!NewLand.IsEmpty(shape))
            {
                GuideShots.Reveal(page, "In a new game that begins here only");
                shots.Save(window, $"5-{width}-form-{name}-towns");
            }
        }
        page.Making!.Answer(shape: NewLandShape.Sea);
        await page.Making.Ready;
        page.Making.Make();
        await Walked(page);
        if (height < 700)
        {
            // (the brushes leave a strip of the map there)
            shots.Save(window, $"5-{width}-low-made");
            window.Height = 800;
            Settle();
            page.View!.Centre(40, 116, 0.5);
            Settle();
        }
        shots.Save(window, $"5-{width}-made");
        Stroke(page, window, Island);
        shots.Save(window, $"5-{width}-painted");
        Press(page, "Put down a town");
        Click(page, window, 24, 112);
        await Walked(page);
        shots.Save(window, $"5-{width}-one-town");
        // (the guide's)
        Assert.Null(page.Edit(m => MapEdits.Rename(m, 0, "Gullwick", _ => false, page.Project.UsedOnMap(m.Id), _ => false, page.Project.Story)));
        shell.Save();
        await Walked(page);
        shots.Save(window, width == 1280 ? "14-empty" : $"5-{width}-named");
        Press(page, "Put down a town");
        Click(page, window, 52, 112);
        await Walked(page);
        shots.Save(window, $"5-{width}-two-towns");
        page.Choose(null, centre: false);
        Settle();
        shots.Save(window, $"5-{width}-about");
    }, width, height);
}
