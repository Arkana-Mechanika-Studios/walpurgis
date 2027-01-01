using System.Text.Json;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.LogicalTree;
using Avalonia.VisualTree;
using Darklands.Content;
using Darklands.Content.Maps;
using Darklands.Core.World;
using Darklands.Platform;
using Darklands.Presentation;
using Darklands.Presentation.Graphics;
using Darklands.Simulation;
using Darklands.Simulation.Maps;
using Darklands.Simulation.Mods;
using Darklands.Simulation.Overland;
using Darklands.Workshop.MapPicker;
using Darklands.Workshop.Maps;
using Darklands.Workshop.RecordsPage;
using Darklands.Workshop.Shell;
using Location = Darklands.Core.World.Location;

namespace Darklands.Workshop.Tests;

/// <summary>
/// The Workshop's page of maps (New in this mod › Maps): a map is brought in as its author wrote it, shown far and near, its towns and places
/// chosen with the mouse and the keys, what the check finds shown at its place, and the game started on it. The lands are made up for the tests.
/// </summary>
[Collection(WorkshopWindowTests.Collection)]
public sealed class MapsPageTests
{
    // a town of the game with docks and room for one more ship
    internal const int Harbour = 3;

    internal static void Settle() => Avalonia.Threading.Dispatcher.UIThread.RunJobs();

    /// <summary>
    /// Runs <paramref name="run"/> on a shell of a new mod, in a window of that size, with a folder beside the mods for the author's own
    /// files.
    /// </summary>
    internal static async Task OnNewMod(string name, Func<ModShell, Window, string, Task> run, double width = 1280, double height = 800)
    {
        if (GameFolder.Files is not { } files)
        {
            return;
        }
        await GuideShots.InTemp(name, async root =>
        {
            await WorkshopWindowTests.Session.Value.Dispatch(async () =>
            {
                var shell = GuideShots.Shell(files.Root, out var window, width, height);
                try
                {
                    shell.NewMod(Path.Combine(root, "mods", "my-mod"), "My mod");
                    await run(shell, window, Path.Combine(root, "author")).ConfigureAwait(true);
                }
                finally
                {
                    window.Close();
                }
                return true;
            }, CancellationToken.None);
        });
    }

    // mod.json without the list of the kinds of things in the mod
    private static string WithoutKinds(string json) => System.Text.RegularExpressions.Regex.Replace(json, "(\"kinds\"\\s*:\\s*)\\[[^\\]]*\\]", "$1");

    // brings the author's map in, and waits for the game's walk over it
    internal static async Task<MapsPage> BringIn(ModShell shell, string worldJson)
    {
        shell.Show(ShellPart.MapsKey);
        var page = shell.Maps!;
        page.BringIn(worldJson);
        Assert.Equal("", page.BringingIn!.Why);
        page.BringingIn.Bring();
        await Walked(page);
        return page;
    }

    internal static async Task Walked(MapsPage page)
    {
        await page.Project.MapFindingsNow();
        for (var i = 0; i < 5 || page.Map is not null && !page.IsChecked && i < 1000; i++)
        {
            Settle();
            await Task.Delay(i < 5 ? 0 : 10);
        }
    }

    internal static Point At(MapsPage page, Window window, OwnSpot spot) => page.View!.TranslatePoint(page.View!.PointOf(spot.At!.Value.Column, spot.At.Value.Row), window)!.Value;

    internal static void Click(Window window, Point at, MouseButton button = MouseButton.Left)
    {
        window.MouseMove(at);
        window.MouseDown(at, button);
        window.MouseUp(at, button);
        Settle();
    }

    [Fact]
    public Task AMapComesInAsItsAuthorWroteIt() => OnNewMod("dl-map-in", async (shell, window, author) =>
    {
        var land = MadeUpLand.Of(120, 220, 12, 30);
        var folder = Path.Combine(author, "northland");
        // Windows line ends, a mark at the file's start and a word the game does not know: all of it stays
        var world = "\uFEFF" + land.World(more: " \"painter\": \"me\",").Replace("\n", "\r\n", StringComparison.Ordinal);
        var file = land.Write(folder, world);
        File.WriteAllText(Path.Combine(folder, "notes.txt"), "my notes");
        var before = File.ReadAllBytes(Path.Combine(shell.Project!.Folder, "mod.json"));

        shell.Show(ShellPart.MapsKey);
        var page = shell.Maps!;
        // without a map: the two ways to have one, and what the land is drawn with
        Assert.Equal(["Make a new map…", "Bring in a map I have…"], page.GetLogicalDescendants().OfType<Button>().Where(b => b.Classes.Contains("accent") || b.Content is StackPanel)
            .Select(b => b.GetLogicalDescendants().OfType<TextBlock>().First().Text));
        Assert.Contains(page.GetLogicalDescendants().OfType<TextBlock>(), t => t.Text?.Contains("painted here with a brush",StringComparison.Ordinal) == true);

        page.BringIn(file);
        var form = page.BringingIn!;
        Assert.Equal(["world.json", "land.txt"], form.Source.Files);
        Assert.Equal(["notes.txt"], form.Source.Others);
        Assert.Equal("northland", form.Source.OwnCode);
        // nothing is written before the button
        Assert.False(Directory.Exists(Path.Combine(page.Project.Folder, "world")));
        form.Start.SelectedIndex = 2;
        form.Bring();
        await Walked(page);

        var here = Path.Combine(page.Project.Folder, "world", "northland");
        Assert.Equal(["land.txt", "world.json"], Directory.GetFiles(here).Select(f => Path.GetFileName(f)!).Order(StringComparer.Ordinal));
        Assert.Equal(File.ReadAllBytes(file), File.ReadAllBytes(Path.Combine(here, "world.json")));
        Assert.Equal(File.ReadAllBytes(Path.Combine(folder, "land.txt")), File.ReadAllBytes(Path.Combine(here, "land.txt")));
        Assert.Equal("1", shell.Parts.Single(p => p.Key == ShellPart.MapsKey).Count);

        // that the mod now holds a map is written at once, with its files; the rest by Save, as every change of the mod
        var now = File.ReadAllText(Path.Combine(page.Project.Folder, "mod.json"));
        Assert.Contains("\"world\"", now, StringComparison.Ordinal);
        Assert.Equal(WithoutKinds(System.Text.Encoding.UTF8.GetString(before)), WithoutKinds(now));
        Assert.True(page.Project.Dirty);
        shell.Save();
        using var saved = JsonDocument.Parse(File.ReadAllText(Path.Combine(page.Project.Folder, "mod.json")));
        Assert.Equal(land.Towns[0].Id, saved.RootElement.GetProperty("maps").GetProperty("northland").GetProperty("newGame").GetString());
        var mod = ModFolder.From(ModFolders.Read(page.Project.Folder));
        Assert.Empty(mod.Problems);
        Assert.Contains("world", mod.Info.DeclaredKinds!);
        Assert.Single(mod.Maps);
        Assert.Contains(page.Findings, f => f.Words.Contains("painter", StringComparison.Ordinal));

        // Undo takes it out of mod.json and leaves its files, which the page then offers
        shell.Undo();
        Assert.Null(page.Map);
        Assert.Equal(["northland"], page.Project.MapsNotNamed());
        page.BringIn(here);
        page.BringingIn!.Bring();
        Assert.Equal("northland", page.Map!.Id);
    });

    [Fact]
    public Task WhatCannotComeInIsRefusedBeforeAnythingIsWritten() => OnNewMod("dl-map-no", async (shell, window, author) =>
    {
        var land = MadeUpLand.Of(60, 120, 3, 6);
        await BringIn(shell, land.Write(Path.Combine(author, "northland"), land.World(homeCity: Harbour)));
        var project = shell.Project!;
        string Why(string world, string folder)
        {
            var file = land.Write(Path.Combine(author, folder), world);
            var source = MapSource.Of(project, file);
            var why = source.Bring(project, source.Proposed, null);
            Assert.Equal(["northland"], Directory.GetDirectories(Path.Combine(project.Folder, "world")).Select(d => Path.GetFileName(d)!));
            Assert.Equal(["northland"], project.MapIds);
            return why ?? "";
        }
        Assert.Contains("already", Why(land.World(), "again"), StringComparison.Ordinal);
        Assert.Contains("cannot be a map's code", Why(land.World(id: "home"), "home-map"), StringComparison.Ordinal);
        Assert.Contains("has the number 1 too", Why(land.World(id: "southland"), "southland"), StringComparison.Ordinal);
        Assert.Contains("no world.json", MapSource.Of(project, Directory.CreateDirectory(Path.Combine(author, "nothing")).FullName).Refused, StringComparison.Ordinal);
        File.WriteAllText(Path.Combine(author, "again", "other.json"), "{}");
        Assert.Contains("is no map", MapSource.Of(project, Path.Combine(author, "again", "other.json")).Refused, StringComparison.Ordinal);
        // a file larger than the game reads
        land.Write(Path.Combine(author, "large"), land.World(id: "large").Replace("\"number\": 1", "\"number\": 2", StringComparison.Ordinal));
        using (var big = File.Open(Path.Combine(author, "large", "land.txt"), FileMode.Open))
        {
            big.SetLength(ModLimits.MaxTextFileBytes + 1L);
        }
        Assert.Contains("larger than", MapSource.Of(project, Path.Combine(author, "large", "world.json")).Refused, StringComparison.Ordinal);
    });

    [Fact]
    public Task TownsAndPlacesAreChosenWithTheMouseAndTheKeys() => OnNewMod("dl-map-choose", async (shell, window, author) =>
    {
        var land = MadeUpLand.Of(120, 220, 12, 30);
        var page = await BringIn(shell, land.Write(Path.Combine(author, "northland"), land.World(homeCity: Harbour)));
        var view = page.View!;
        Assert.False(page.IsNarrow);
        Assert.True(page.PanelShown);
        Assert.Null(page.Chosen);

        // a click on a mark chooses it, one on the bare land lets go
        var town = page.Map!.Spots[3];
        Click(window, At(page, window, town));
        Assert.Equal(town, page.Chosen);
        Click(window, view.TranslatePoint(view.PointOf(1, 1), window)!.Value);
        Assert.Null(page.Chosen);

        // the keys: Tab and Shift+Tab through the list, Esc lets go, Enter takes what stands on the square looked at
        view.Focus();
        window.KeyPress(Key.Tab, RawInputModifiers.None, PhysicalKey.Tab, null);
        Assert.Equal(0, page.Chosen!.Number);
        window.KeyPress(Key.Tab, RawInputModifiers.None, PhysicalKey.Tab, null);
        Assert.Equal(1, page.Chosen!.Number);
        window.KeyPress(Key.Tab, RawInputModifiers.Shift, PhysicalKey.Tab, null);
        Assert.Equal(0, page.Chosen!.Number);
        Assert.True(view.IsFocused);
        window.KeyPress(Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, null);
        Assert.Null(page.Chosen);
        var place = page.Map.Spots.First(s => !s.IsTown);
        window.MouseMove(view.TranslatePoint(view.PointOf(place.At!.Value.Column - 1, place.At.Value.Row), window)!.Value);
        window.KeyPress(Key.Right, RawInputModifiers.None, PhysicalKey.ArrowRight, null);
        Assert.Equal(place.At, view.Looked);
        Assert.Contains(place.Name, page.LookedWords, StringComparison.Ordinal);
        Assert.Contains(page.GetLogicalDescendants().OfType<TextBlock>(), t => t.Text == page.LookedWords);
        window.KeyPress(Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, null);
        Assert.Equal(place, page.Chosen);

        // found by name, it comes into the middle; Shift and an arrow move the map
        page.Find!.Choose("5");
        Settle();
        Assert.Equal(5, page.Chosen!.Number);
        var middle = view.PointOf(page.Chosen.At!.Value.Column, page.Chosen.At.Value.Row);
        Assert.InRange(middle.X, view.Bounds.Width / 2 - 260, view.Bounds.Width / 2 + 260);
        view.Centre(60, 110, 2);
        middle = view.PointOf(60, 110);
        view.Focus();
        window.KeyPress(Key.Right, RawInputModifiers.Shift, PhysicalKey.ArrowRight, null);
        Assert.True(view.PointOf(60, 110).X < middle.X);

        // the panel tells it in words, with the author's own text at hand
        var texts = page.GetLogicalDescendants().OfType<TextBlock>().Select(t => t.Text ?? "").ToList();
        Assert.Contains(texts, t => t.Contains(page.Chosen.Id!, StringComparison.Ordinal));
        Assert.Contains("\"like\": 35", page.Chosen.Text, StringComparison.Ordinal);
    });

    [Fact]
    public Task OnANarrowWindowThePanelLiesOverTheMap() => OnNewMod("dl-map-narrow", async (shell, window, author) =>
    {
        var land = MadeUpLand.Of(120, 220, 12, 30);
        var page = await BringIn(shell, land.Write(Path.Combine(author, "northland"), land.World(homeCity: Harbour)));
        var view = page.View!;
        Assert.True(page.IsNarrow);
        Assert.False(page.PanelShown);
        var width = view.Bounds.Width;
        view.Focus();
        window.KeyPress(Key.Tab, RawInputModifiers.None, PhysicalKey.Tab, null);
        Settle();
        Assert.True(page.PanelShown);
        Assert.Equal(width, view.Bounds.Width);
        // what is chosen is not under the panel
        var (column, row) = page.Chosen!.At!.Value;
        Assert.InRange(view.PointOf(column, row).X, 0, width - 340);
        window.KeyPress(Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, null);
        Assert.False(page.PanelShown);
    }, width: 900);

    [Fact]
    public Task WhatTheCheckFindsIsShownAtItsPlace() => OnNewMod("dl-map-check", async (shell, window, author) =>
    {
        var land = MadeUpLand.Of(120, 220, 12, 30);
        // the third town put into the sea, at the map's corner
        var third = land.Towns[2];
        var file = land.Write(Path.Combine(author, "northland"),
            land.World(homeCity: Harbour).Replace($"\"x\": {third.Column}, \"y\": {third.Row},", "\"x\": 1, \"y\": 1,", StringComparison.Ordinal));
        var page = await BringIn(shell, file);
        Assert.True(page.View!.Troubled[2]);
        Assert.NotNull(page.TryWhyNot);
        Assert.Contains("mistakes", page.TrySpot(page.Map!.Spots[0], docks: false), StringComparison.Ordinal);

        // the same line of the game's check, once, with where it is
        shell.Check();
        var found = shell.ProblemsPanel.Problems.Where(p => p.Text.Contains("is in the sea", StringComparison.Ordinal)).ToList();
        var problem = Assert.Single(found);
        Assert.Equal(MessageLevel.Mistake, problem.Level);
        Assert.Equal(("northland", 2), (problem.Place!.Map, problem.Place.Record));
        shell.Show(ShellPart.OverviewKey);
        shell.GoToProblem(problem);
        Settle();
        Assert.Equal(ShellPart.MapsKey, shell.Current);
        Assert.Equal(third.Name, shell.Maps!.Chosen!.Name);

        // mended in a text editor meanwhile, the page reads it again
        File.WriteAllText(Path.Combine(shell.Project!.Folder, "world", "northland", "world.json"), land.World(homeCity: Harbour));
        shell.Show(ShellPart.MapsKey);
        await Walked(shell.Maps!);
        Assert.DoesNotContain(shell.Maps!.Findings, f => f.IsProblem);
        Assert.Null(shell.Maps.TryWhyNot);
        Assert.Equal(third.Name, shell.Maps.Chosen!.Name);
    });

    [Fact]
    public Task AFileThatIsNoJsonStillShowsTheLand() => OnNewMod("dl-map-broken", async (shell, window, author) =>
    {
        var land = MadeUpLand.Of(60, 120, 3, 6);
        var file = land.Write(Path.Combine(author, "northland"), land.World(homeCity: Harbour).Replace("\"cities\": [", "\"cities\": [[", StringComparison.Ordinal));
        shell.Show(ShellPart.MapsKey);
        var page = shell.Maps!;
        page.BringIn(file);
        page.BringingIn!.Bring();
        await Walked(page);
        Assert.NotNull(page.View);
        Assert.Empty(page.Map!.Spots);
        Assert.Contains(page.Findings, f => f.IsProblem && f.Words.Contains("world.json, line", StringComparison.Ordinal));
        shell.Check();
        Assert.Contains(shell.ProblemsPanel.Problems, p => p.Level == MessageLevel.Mistake && p.Place?.Map == "northland");
    });

    [Fact]
    public Task ATryBeginsOnTheMap() => OnNewMod("dl-map-try", async (shell, window, author) =>
    {
        var land = MadeUpLand.Of(120, 220, 12, 30);
        var page = await BringIn(shell, land.Write(Path.Combine(author, "northland"), land.World(homeCity: Harbour)));
        shell.Save();
        var mod = ModFolder.From(ModFolders.Read(shell.Project!.Folder));
        var world = page.Project.MapWorld("northland")!;
        var stand = RecordsTry.StartProcessForTests;
        var started = new List<GameScenario>();
        RecordsTry.StartProcessForTests = start =>
        {
            started.Add(GameScenario.FromJson(File.ReadAllText(start.ArgumentList[1]), out _)!);
            return true;
        };
        try
        {
            var town = page.Map!.Spots[1];
            Assert.StartsWith("The game starts", page.TrySpot(town, docks: false));
            Assert.StartsWith("The game starts", page.TrySpot(town, docks: true));
            // the docks on the first day a ship sails, which the panel names; at the gate any day will do
            Assert.Equal(RecordsTry.FirstDayOfYear, started[0].DayOfYear);
            Assert.InRange(started[1].DayOfYear!.Value, RecordsTry.FirstDayOfYear, RecordsTry.FirstDayOfYear + 4);
            page.Choose(town.Number, centre: false);
            Settle();
            var day = $"At the docks it is {started[1].DayOfYear - 120} May, when a ship sails, unless you choose a day.";
            Assert.Contains(day, MapsPageStoryTests.Texts(window));
            // a day the author chooses stays, whether a ship sails or not
            foreach (var chosen in new[] { 200, 201, 202 })
            {
                page.Time = new MapTryTime(DayOfYear: chosen);
                Assert.Equal(chosen, page.ScenarioOf(town, docks: true).DayOfYear);
            }
            page.Time = new MapTryTime(Night: true, DayOfYear: 40);
            var place = page.Map.Spots.First(s => s.Kind == "castle");
            Assert.StartsWith("The game starts", page.TrySpot(place, docks: false));
            var squares = MapSquares.OfMap(world);
            var sea = Enumerable.Range(0, squares.Width * squares.Height).Select(i => (Column: i % squares.Width, Row: i / squares.Width))
                .First(s => squares.KindOf(s.Column, s.Row) == SquareKind.Sea);
            Assert.Contains("in the sea", page.TrySquare(sea), StringComparison.Ordinal);

            Assert.Equal([0x02, 0x1F, CardDispatcher.OverlandMap], started.Select(s => s.Card));
            Assert.All(started, s => Assert.Equal("my-mod:northland", s.Map));
            Assert.Equal([1, 1], started.Take(2).Select(s => s.Place));
            Assert.Equal((22, 40), (started[2].Hour, started[2].DayOfYear));
            // the square is free land from which the party can walk to the place
            var square = started[2].MapSquare!;
            Assert.Equal(SquareKind.Land, squares.KindOf(square[0], square[1]));
            Assert.InRange(Math.Abs(square[0] - place.At!.Value.Column), 0, 7);
            // the game finds the map under that name
            Assert.Equal("northland", MapStartPlace.Of(started[0].Map!, mod.Maps, out _)!.Map.Id);
        }
        finally
        {
            RecordsTry.StartProcessForTests = stand;
        }
    });

    [Fact]
    public Task AChangedSquareDrawsOnlyItsOwnBlocksAgain() => OnNewMod("dl-map-blocks", async (shell, window, author) =>
    {
        var land = MadeUpLand.Of(120, 220, 12, 30);
        var page = await BringIn(shell, land.Write(Path.Combine(author, "northland"), land.World(homeCity: Harbour)));
        var view = page.View!;
        view.Centre(60, 110, 1);
        void Frames()
        {
            var before = view.Tiles!.Frames;
            for (var i = 0; i < 400; i++)
            {
                view.InvalidateVisual();
                Settle();
                window.CaptureRenderedFrame();
                // (a busy machine may bring no frame at first: nothing is unfinished then, and nothing drawn)
                if (view.Tiles.Frames > before && !view.Tiles.Unfinished)
                {
                    return;
                }
            }
        }
        Frames();
        var drawn = view.Tiles!.Drawn;
        Assert.InRange(drawn, 4, 60);
        Frames();
        Assert.Equal(drawn, view.Tiles.Drawn);
        // in the middle of a block, one is drawn again; at a corner the four that meet there
        view.LandChanged(56, 96);
        Frames();
        Assert.Equal(drawn + 1, view.Tiles.Drawn);
        view.LandChanged(64, 128);
        Frames();
        Assert.Equal(drawn + 5, view.Tiles.Drawn);
    });

    /// <summary>
    /// Close up, the page shows the land pixel for pixel as the game's own map screen draws it (a piece of that screen: <see cref="PlacePreview"/>),
    /// on both kinds of rows, round towns, places and roads.
    /// </summary>
    [Fact]
    public Task TheLandCloseUpIsDrawnAsTheGameDrawsIt() => OnNewMod("dl-map-same", async (shell, window, author) =>
    {
        var land = MadeUpLand.Of(120, 220, 12, 30);
        var page = await BringIn(shell, land.Write(Path.Combine(author, "northland"), land.World(homeCity: Harbour)));
        var map = page.Map!;
        var game = PlacePreview.From(GameFolder.Files!)!;
        var terrain = Darklands.Content.Formats.Maps.WorldMapData.Decode(map.Land!.ToMapFile());
        var placed = map.Places.Where(p => p.Icon != ClosedPlace.Icon).ToList();
        var tiles = page.View!.Tiles!;
        var blocks = new Dictionary<(int, int), uint[]>();
        uint At(int x, int y)
        {
            var key = (x / MapTiles.BlockSide, y / MapTiles.BlockSide);
            if (!blocks.TryGetValue(key, out var pixels))
            {
                blocks[key] = pixels = tiles.PixelsOf(key.Item1, key.Item2);
            }
            return pixels[y % MapTiles.BlockSide * MapTiles.BlockSide + x % MapTiles.BlockSide];
        }
        var rows = new HashSet<int>();
        foreach (var spot in map.Spots)
        {
            var (column, row) = spot.At!.Value;
            var piece = game.Draw(terrain, placed, column, row);
            // the square's tile is in the piece's middle, and begins one row of the map above the square; the party stands left or right of
            // these pixels
            var (left, top) = WorldMap.PixelOf(column, row);
            (left, top) = (left + 8 - PlacePreview.Width / 2, top - WorldMap.RowHeight + 6 - PlacePreview.Height / 2);
            for (var y = 0; y < PlacePreview.Height; y++)
            {
                for (var x = 36; x < 76; x++)
                {
                    Assert.True(piece.Pixels[y * PlacePreview.Width + x] == At(left + x, top + y), $"{spot.Name} [{column}, {row}]: the pixel {x}, {y} differs");
                }
            }
            rows.Add(row % 2);
        }
        Assert.Equal(2, rows.Count);
    });

    /// <summary>
    /// At every edge of a land that ends in the sea the page shows the water to the last pixel, as the game does, also with a pack's bigger
    /// squares, where the whole edge is seen.
    /// </summary>
    [Fact]
    public Task TheLandGoesOnAtItsEdgeCloseUp() => OnNewMod("dl-map-edge", async (shell, window, author) =>
    {
        const int Columns = 60, Rows = 200;
        var folder = Path.Combine(author, "northland");
        var land = MadeUpLand.Of(Columns, Rows, 2, 2);
        var world = land.Write(folder, land.World(homeCity: Harbour));
        // three squares of water all round, twelve rows of it above and below; the towns lie further in
        var file = Path.Combine(folder, "land.txt");
        var lines = File.ReadAllLines(file).Where(l => l.Length > 0).ToArray();
        File.WriteAllLines(file, lines.Select((l, r) => r < 12 || r >= Rows - 12 ? new string('~', Columns) : "~~~" + l[3..^3] + "~~~"));
        var page = await BringIn(shell, world);
        var map = new WorldMap(Darklands.Content.Formats.Maps.WorldMapData.Decode(page.Map!.Land!.ToMapFile()), []);

        // the game's own page with the same colours
        var assets = new GameAssets(GameFolder.Files!);
        var colours = assets.Picture("mapicons");
        var canvas = new Darklands.Presentation.Graphics.Canvas(new Screen());
        canvas.UsePalette(colours);
        var ground = SeasonPalette.Apply(new OverlandScreen.CanvasPaletteBytes(canvas), 5, 1).Background;
        var tiles = new OverlandTiles(colours.Image, assets.Picture("mapicon2").Image, assets.Picture("charicon").Image);
        var party = ScreenOwners.IdOf(MapIcons.Party(0, 0));
        var blocks = new Dictionary<(int, int), uint[]>();
        foreach (var (column, row) in new[] { (1, 6), (Columns - 2, 6), (Columns - 2, Rows - 4), (1, Rows - 4), (Columns - 2, 100), (1, 100) })
        {
            var game = new OverlandPage { LandGoesOn = true };
            var (x, y) = WorldMap.PixelOf(column, row);
            game.DrawScaled(map, tiles, x, y, 0, 0, (byte)ground);
            var seen = 0;
            for (var line = 0; line < TileGeometry.AreaHeight; line++)
            {
                for (var dot = 0; dot < TileGeometry.AreaWidth; dot++)
                {
                    // (a tile begins a row of the map above its square: MapTiles)
                    var (left, top) = (game.Camera.Column * WorldMap.TileWidth + game.Geometry.CropX + dot,
                        (game.Camera.Row - 1) * WorldMap.RowHeight + game.Geometry.CropY + line);
                    var at = (TileGeometry.AreaY + line) * Screen.Width + TileGeometry.AreaX + dot;
                    if (left < 0 || top < 0 || left >= Columns * WorldMap.TileWidth || top >= Rows * WorldMap.RowHeight || game.Screen.Owners[at] == party)
                    {
                        continue;
                    }
                    var key = (left / MapTiles.BlockSide, top / MapTiles.BlockSide);
                    if (!blocks.TryGetValue(key, out var block))
                    {
                        blocks[key] = block = page.View!.Tiles!.PixelsOf(key.Item1, key.Item2);
                    }
                    var shown = block[top % MapTiles.BlockSide * MapTiles.BlockSide + left % MapTiles.BlockSide];
                    Assert.True((canvas.Screen.Palette[game.Screen.Pixels[at]] | 0xFF000000u) == shown, $"at [{column}, {row}] the pixel {left}, {top} of the land differs");
                    seen++;
                }
            }
            Assert.True(seen > 10000);
        }

        var shots = new GuideShots();
        if (shots.On)
        {
            foreach (var (name, column, row) in new[] { ("south-east", Columns - 6, Rows - 14), ("north-west", 5, 14) })
            {
                page.View!.Centre(column, row, 4);
                for (var i = 0; i < 40; i++)
                {
                    Settle();
                    window.CaptureRenderedFrame();
                }
                shots.Save(window, $"4d-edge-page-{name}");
            }
        }
    });

    [Theory]
    [InlineData(327, 931, Location.CityCount, Location.GameCount - Location.CityCount)]
    [InlineData(1100, 2000, 40, 60)]
    public Task ALargeMapOpens(int columns, int rows, int towns, int places) => OnNewMod("dl-map-large", async (shell, window, author) =>
    {
        var land = MadeUpLand.Of(columns, rows, towns, places);
        var page = await BringIn(shell, land.Write(Path.Combine(author, "northland"), land.World(homeCity: Harbour)));
        Assert.Equal(land.Towns.Count + land.Places.Count, page.Map!.Spots.Count);
        Assert.NotNull(page.View);
        window.CaptureRenderedFrame();
        page.Choose(page.Map.Spots[^1].Number, centre: true);
        Settle();
        window.CaptureRenderedFrame();
        Assert.True(page.View!.Tiles!.Drawn > 0);
    });

    /// <summary>The pictures of the page for the guide and for looking at it: saved only when asked for (<see cref="GuideShots"/>).</summary>
    [Theory]
    [InlineData(1280)]
    [InlineData(900)]
    public Task ThePagesPictures(int width) => OnNewMod("dl-guide-map", async (shell, window, author) =>
    {
        var shots = new GuideShots();
        void Save(string name)
        {
            for (var i = 0; i < 40; i++)
            {
                Settle();
                window.CaptureRenderedFrame();
                if (shell.Maps?.View?.Tiles is not { Unfinished: true })
                {
                    break;
                }
                shell.Maps.View.InvalidateVisual();
            }
            shots.Save(window, $"4b-{width}-{name}");
        }
        var land = MadeUpLand.Of(160, 460, 26, 74, seed: 11);
        shell.Show(ShellPart.MapsKey);
        Save("no-map");
        var file = land.Write(Path.Combine(author, "northland"), land.World(homeCity: Harbour));
        shell.Maps!.BringIn(file);
        Save("bring-in");
        var page = await BringIn(shell, file);
        shell.Save();
        Settle();
        Save("whole");
        page.Choose(1, centre: false);
        Save("whole-town");
        page.Choose(null, centre: false);
        page.View!.Centre(page.Map!.Spots[1].At!.Value.Column, page.Map.Spots[1].At!.Value.Row, 1.2);
        Save("close");
        page.Choose(1, centre: true);
        Save("close-town");
        page.Choose(page.Map.Spots.First(s => s.Kind == "castle").Number, centre: true);
        Save("close-place");

        // what is changed by hand: held where it can stand and where it cannot, ships drawn, something new, the panel's fields further down
        page.View!.ShowWhole();
        var moved = page.Map.Spots[1];
        page.Choose(moved.Number, centre: false);
        page.Hold(MapHoldKind.Spot);
        var stand = new MapStand(page.Map, page.Map.Draft.Land!, moved);
        page.View.Look(Enumerable.Range(4, 40).Select(r => (moved.At!.Value.Column + 3, moved.At.Value.Row + r)).First(s => stand.WhyNot(s) is null));
        Save("move");
        page.View.Look((3, 200));
        Save("move-no");
        page.View.Held = null;
        page.Hold(MapHoldKind.Ships);
        page.View.Look(page.Map.Spots[5].At);
        Save("ships");
        page.View.Held = null;
        page.Edit(m => MapEdits.Ships(m, 1, 5, there: true, back: true));
        page.Edit(m => MapEdits.Ships(m, 1, 8, there: true, back: false));
        page.Edit(m => MapEdits.HomeShips(m, 1, Harbour, page.HomeName(Harbour), sail: true));
        Settle();
        Save("ships-drawn");
        page.View.Centre(moved.At!.Value.Column, moved.At.Value.Row, 1.2);
        Save("close-gate");
        page.View.ShowWhole();
        page.Begin("monastery");
        page.View.Look((60, 200));
        Save("new-place");
        page.View.Held = null;
        page.Choose(1, centre: false);
        Settle();
        var fields = page.GetVisualDescendants().OfType<ScrollViewer>().First(s => s.IsEffectivelyVisible && s.GetVisualDescendants().OfType<CheckBox>().Any(c => Avalonia.Automation.AutomationProperties.GetName(c) == "university"));
        fields.Offset = new Vector(0, 420);
        Save("fields");
        fields.Offset = new Vector(0, 100000);
        Save("fields-end");
        for (var i = 0; i < 3; i++)
        {
            shell.Undo();
        }

        // what the check marks: a town without its ground, a castle in the sea
        var (town, castle) = (land.Towns[4], land.Places.First(p => p.Kind == "castle"));
        File.WriteAllText(Path.Combine(shell.Project!.Folder, "world", "northland", "world.json"), land.World(homeCity: Harbour)
            .Replace($"\"x\": {town.Column}, \"y\": {town.Row},", $"\"x\": {town.Column + 3}, \"y\": {town.Row},", StringComparison.Ordinal)
            .Replace($"\"x\": {castle.Column}, \"y\": {castle.Row} ", "\"x\": 6, \"y\": 30 ", StringComparison.Ordinal));
        page.Choose(null, centre: false);
        shell.Check();
        shell.Show(ShellPart.MapsKey);
        await Walked(page);
        page.View!.ShowWhole();
        Save("check");
        shell.GoToProblem(shell.ProblemsPanel.Problems.First(p => p.Place?.Map is not null));
        Save("check-place");
    }, width);

    [Fact]
    public Task AModWithoutAMapIsWrittenAsBefore() => OnNewMod("dl-map-none", (shell, _, _) =>
    {
        var file = Path.Combine(shell.Project!.Folder, "mod.json");
        var before = File.ReadAllBytes(file);
        shell.Show(ShellPart.MapsKey);
        Assert.Null(shell.Maps!.Map);
        shell.Save();
        Assert.Equal(before, File.ReadAllBytes(file));
        Assert.False(Directory.Exists(Path.Combine(shell.Project.Folder, "world")));
        return Task.CompletedTask;
    });
}
