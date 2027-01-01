using System.Diagnostics;
using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Darklands.Content;
using Darklands.Core.World;
using Darklands.Presentation;
using Darklands.Presentation.Graphics;
using Darklands.Simulation.Overland;
using Darklands.Workshop.MapPicker;
using Darklands.Workshop.Maps;

namespace Darklands.Workshop.Tests;

/// <summary>
/// Close up every map of the Workshop shows the land in the game's own tiles, and a square is the diamond its tile is: what is marked, shaded
/// and clicked has that shape (<see cref="WorldMapView"/>).
/// </summary>
[Collection(WorkshopWindowTests.Collection)]
public sealed class MapDiamondTests
{
    private static Task OnWindow(Action<GameFiles> run) => GameFolder.Files is not { } files ? Task.CompletedTask
        : WorkshopWindowTests.Session.Value.Dispatch(() => run(files), CancellationToken.None);

    private static void OnFiles(Action<GameFiles> run)
    {
        if (GameFolder.Files is { } files)
        {
            run(files);
        }
    }

    private static Task OnFiles(Func<GameFiles, Task> run) => GameFolder.Files is { } files ? run(files) : Task.CompletedTask;

    private static Window Shown(Control content, double width, double height)
    {
        var window = new Window { Width = width, Height = height, Background = WorkshopTheme.Brush(WorkshopTheme.Surface), Content = content };
        window.Show();
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        return window;
    }

    // whether a point of the land lies in a square's diamond, by its four sides
    private static bool In(int column, int row, double x, double y) =>
        Math.Abs(x - (column * 16 + (row & 1) * 8 + 8)) / 8 + Math.Abs(y - (row * 4 + 4.5)) / 4 < 1;

    /// <summary>
    /// Every point is in the diamond of the square found for it, and in no other: on even and odd rows, and past every edge.
    /// </summary>
    [Fact]
    public void EveryPointIsInOneDiamond()
    {
        for (var y = -12.3; y < 40; y += 0.5)
        {
            for (var x = -24.25; x < 80; x += 0.5)
            {
                var (column, row) = TileDiamond.SquareAt(x, y);
                Assert.True(In(column, row, x, y), $"{x}, {y} is not in [{column}, {row}]");
                Assert.DoesNotContain(
                    from r in Enumerable.Range(row - 3, 7) from c in Enumerable.Range(column - 2, 5) where (c, r) != (column, row) select (c, r), s => In(s.c, s.r, x, y));
            }
        }
    }

    /// <summary>
    /// The diamond is the ground of the game's own tiles: of a tile of the open sea, whose picture is its ground and nothing else, the pixels
    /// that are not clear are those in the diamond.
    /// </summary>
    [Fact]
    public void TheDiamondIsTheGroundOfATile() => OnFiles(files =>
    {
        var assets = new GameAssets(files);
        var tile = new OverlandTiles(assets.Picture("mapicons").Image, assets.Picture("mapicon2").Image, assets.Picture("charicon").Image).Tile(Terrain.Ocean, 15);
        for (var y = 0; y < tile.Height; y++)
        {
            for (var x = 0; x < tile.Width; x++)
            {
                // (the tile's picture begins a row above its square)
                Assert.True((tile.Pixels[y * tile.Width + x] != 0) == (TileDiamond.SquareAt(x + 0.5, y - 4 + 0.5) == (0, 0)), $"{x}, {y}");
            }
        }
    });

    /// <summary>
    /// The sheet to draw on has its outline round the ground of the game's own tiles: in every column it begins in the game's first pixel's
    /// row or less than a pixel of the game's above it, and ends so below; it touches the corners of those pixels and cuts none.
    /// </summary>
    [Fact]
    public void TheSheetToDrawOnHasTheGamesGround() => OnFiles(files =>
    {
        var assets = new GameAssets(files);
        var tile = new OverlandTiles(assets.Picture("mapicons").Image, assets.Picture("mapicon2").Image, assets.Picture("charicon").Image).Tile(Terrain.Ocean, 15);
        const int Scale = TileSheet.Scale, Wide = 16 * Scale, High = 12 * Scale;
        var sheet = TileSheet.Of(0);
        // (the sea that goes on at no corner: a tile with the two outlines and no dots)
        bool Line(int x, int y) => sheet.Argb[(High + y) * sheet.Width + x] == TileDrops.Guide;
        for (var column = 0; column < tile.Width; column++)
        {
            var rows = Enumerable.Range(0, tile.Height).Where(y => tile.Pixels[y * tile.Width + column] != 0).ToList();
            var touched = (Above: false, Below: false);
            // (the first and the last column are the tile's own edge)
            for (var x = Math.Max(column * Scale, 1); x < Math.Min((column + 1) * Scale, Wide - 1); x++)
            {
                // (the tile's lower edge is the outline's too where that is cut off)
                var lines = Enumerable.Range(1, High - 1).Where(y => Line(x, y)).ToList();
                var first = lines[0];
                var last = lines[^2] > first ? lines[^2] : lines[^1];
                var (above, below) = (rows[0] * Scale - first, last - ((rows[^1] + 1) * Scale - 1));
                Assert.True(above is >= 0 and < Scale && below is >= 0 and < Scale, $"column {x}: {first} to {last}, the game's {rows[0] * Scale} to {(rows[^1] + 1) * Scale - 1}");
                touched = (touched.Above || above == 0, touched.Below || below == 0);
            }
            // (each step of the game's ground is two pixels wide, with its corner on the outer one; the tips are four, and flat)
            var inward = Math.Min(column, tile.Width - 1 - column);
            Assert.Equal(inward % 2 == 0 || inward == tile.Width / 2 - 1, touched is (true, true));
        }
    });

    /// <summary>
    /// Close up a click picks the diamond seen under the pointer, near each of its four corners and sides, on even and odd rows, in the
    /// middle of the map and on its edges; far out, and without the game's files, the block of colour seen there.
    /// </summary>
    [Fact]
    public Task AClickPicksTheDiamondUnderThePointer() => OnWindow(files =>
    {
        var game = GameData.For(files);
        var clicked = new List<(int, int)>();
        var picker = new WorldMapPicker(game, new MapPick { Check = (_, _) => SquareCheck.Good, OnPicked = (c, r) => clicked.Add((c, r)), Height = 560 });
        var window = Shown(picker, 1000, 760);
        var view = picker.View;
        var (columns, rows) = (SpotWords.Squares(game).Width, SpotWords.Squares(game).Height);
        foreach (var zoom in new[] { WorldMapView.TilesFrom, 1, 1.7, 3 })
        {
            foreach (var (column, row) in new[] { (100, 300), (100, 301), (0, 0), (0, 1), (columns - 1, 0), (columns - 1, 1), (0, rows - 1), (0, rows - 2), (columns - 1, rows - 1), (columns - 1, rows - 2) })
            {
                view.ShowWhole();
                view.Centre(column, row, zoom);
                Assert.Equal(zoom, view.Zoom, 3);
                foreach (var (across, down) in new[] { (0.0, 0.0), (-0.85, 0), (0.85, 0), (0, -0.8), (0, 0.8), (-0.45, -0.45), (0.45, 0.45), (-0.45, 0.45), (0.45, -0.45) })
                {
                    var at = view.PointOf(column, row) + new Vector(across * 8 * zoom, down * 4 * zoom);
                    if (!new Rect(view.Bounds.Size).Deflate(1).Contains(at))
                    {
                        // (the tip of a diamond of the first and the last row is cut off by the map's edge)
                        continue;
                    }
                    clicked.Clear();
                    Click(window, view, at);
                    Assert.Equal([(column, row)], clicked);
                }
                // a little past the corner of what was its block: the square beside it
                var past = view.PointOf(column, row) + new Vector(0.9 * 8 * zoom, 0.45 * 4 * zoom);
                if (view.SquareAt(past) is var next && next.Row < rows && next.Column < columns)
                {
                    Assert.Equal((column + (row & 1), row + 1), next);
                }
            }
        }

        void Blocks()
        {
            var at = view.PointOf(100, 301) + new Vector(0.9 * 8 * view.Zoom, 0.4 * 4 * view.Zoom);
            Assert.Equal((100, 301), view.SquareAt(at));
        }
        view.ShowWhole();
        view.Centre(100, 301, 0.5);
        Blocks();
        view.UseTiles(null);
        view.Centre(100, 301, 2);
        Blocks();
        window.CaptureRenderedFrame();
        window.Close();
    });

    private static void Click(Window window, Control view, Point at)
    {
        var there = view.TranslatePoint(at, window)!.Value;
        window.MouseMove(there);
        window.MouseDown(there, MouseButton.Left);
        window.MouseUp(there, MouseButton.Left);
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
    }

    /// <summary>The picker draws the game's tiles close up and none far out; it opens on a picked square near enough to see them.</summary>
    [Fact]
    public Task ThePickerShowsTheGamesTilesCloseUp() => OnWindow(files =>
    {
        var game = GameData.For(files);
        var squares = SpotWords.Squares(game);
        var picker = new WorldMapPicker(game, new MapPick { Check = (c, r) => squares.ForSpot(c, r), OnPicked = (_, _) => { }, Height = 560 });
        var window = Shown(picker, 1000, 760);
        window.CaptureRenderedFrame();
        Assert.Equal(0, picker.View.Tiles!.Drawn);
        picker.View.Centre(100, 300);
        window.CaptureRenderedFrame();
        Assert.True(picker.View.Tiles!.Drawn > 0);
        window.Close();

        var again = new WorldMapPicker(game, new MapPick { Picked = (100, 300), Check = (c, r) => squares.ForSpot(c, r) });
        window = Shown(again, 800, 700);
        window.CaptureRenderedFrame();
        Assert.True(again.View.Zoom >= WorldMapView.TilesFrom && again.View.Tiles!.Drawn > 0);
        window.Close();
    });

    /// <summary>
    /// A square that cannot be picked is dark over its diamond alone, pixel by pixel; so is what is seen past the land's edge.
    /// </summary>
    [Fact]
    public void TheShadeHasTheShapeOfTheTiles() => OnFiles(files =>
    {
        var map = SpotWords.Squares(GameData.For(files)).Map;
        var tiles = MapTiles.Of(map, files)!;
        foreach (var (column, row) in new[] { (21, 75), (21, 76), (0, 1), (3, 0) })
        {
            tiles.Shade(null);
            var (blockColumn, blockRow) = (column / MapTiles.BlockColumns, row / MapTiles.BlockRows);
            var clear = tiles.PixelsOf(blockColumn, blockRow);
            tiles.Shade((c, r) => (c, r) == (column, row) || c < 0);
            var dark = tiles.PixelsOf(blockColumn, blockRow);
            for (var i = 0; i < clear.Length; i++)
            {
                var (x, y) = (blockColumn * MapTiles.BlockSide + i % MapTiles.BlockSide + 0.5, blockRow * MapTiles.BlockSide + i / MapTiles.BlockSide + 0.5);
                Assert.Equal(In(column, row, x, y) || TileDiamond.SquareAt(x, y).Column < 0, clear[i] != dark[i]);
            }
        }
    });

    /// <summary>
    /// A place the mod adds stands on its square with the picture the mod gives it, on the land there; without the file, with the game's
    /// icon. Nothing else on the map changes.
    /// </summary>
    [Fact]
    public Task AModsPlaceIsShownWithItsOwnPicture() => OnFiles(files => GuideShots.InTemp("dl-map-own-picture", root =>
    {
        var file = Path.Combine(root, "tower.png");
        var red = new uint[16 * 12];
        Array.Fill(red, 0xFFFF0000u, 3 * 16, 9 * 16);
        Rendering.PngCodec.Write(new Rendering.RgbaImage(16, 12, red), file);
        var map = SpotWords.Squares(GameData.For(files)).Map;
        uint[] Block(Action<MapTiles> with)
        {
            var tiles = MapTiles.Of(map, files)!;
            with(tiles);
            return tiles.PixelsOf(6, 4);
        }
        // a square of the block's middle with no place on it
        var (column, row) = (from r in Enumerable.Range(280, 20) from c in Enumerable.Range(100, 8) where !map.HasIcon(c, r) select (c, r)).First();
        var (left, top) = ((column - 96) * 16 + (row & 1) * 8, (row - 256) * 4 - 4);
        var before = Block(_ => { });
        var own = Block(t => t.Stand(column, row, 8, file));
        var icon = Block(t => t.Stand(column, row, 1, Path.Combine(root, "none.png")));
        Assert.Equal(16 * 9, Enumerable.Range(0, before.Length).Count(i => own[i] != before[i] && i % 256 - left is >= 0 and < 16 && i / 256 - top is >= 3 and < 12));
        Assert.All(Enumerable.Range(0, before.Length).Where(i => i % 256 - left is < 0 or >= 16 || i / 256 - top is < 0 or >= 12), i => Assert.Equal(before[i], own[i]));
        Assert.NotEqual(before, icon);
        Assert.NotEqual(own, icon);
        var shown = MapTiles.Of(map, files)!;
        Assert.False(shown.Shows(column, row));
        shown.Stand(column, row, 8, null);
        Assert.True(shown.Shows(column, row));
        return Task.CompletedTask;
    }));

    /// <summary>
    /// How long a picture of the game's whole map takes while it is dragged and zoomed, in milliseconds: written to the file
    /// DARKLANDS_WORKSHOP_SPEED names, and measured only then.
    /// </summary>
    [Fact]
    public Task HowFastTheMapMoves() => OnWindow(files =>
    {
        if (Environment.GetEnvironmentVariable("DARKLANDS_WORKSHOP_SPEED") is not { Length: > 0 } report)
        {
            return;
        }
        var game = GameData.For(files);
        var squares = SpotWords.Squares(game);
        var picker = new WorldMapPicker(game, new MapPick { Check = (c, r) => squares.ForSpot(c, r), OnPicked = (_, _) => { }, Height = 560 });
        var window = Shown(picker, 1000, 760);
        var view = picker.View;
        var town = game.World.CreateLocations()[64];
        var corner = view.TranslatePoint(default, window)!.Value;
        var said = new List<string>();
        void Measure(string what, int times, Action<int> step)
        {
            var each = new List<double>();
            for (var i = 0; i < times; i++)
            {
                var clock = Stopwatch.StartNew();
                step(i);
                Avalonia.Threading.Dispatcher.UIThread.RunJobs();
                window.CaptureRenderedFrame();
                each.Add(clock.Elapsed.TotalMilliseconds);
            }
            each.Sort();
            said.Add(string.Create(CultureInfo.InvariantCulture, $"{what}: middle {each[each.Count / 2]:0.0} ms, slowest {each[^1]:0.0} ms"));
        }
        foreach (var zoom in new[] { 0.1, 0.8, 1, 2 })
        {
            view.ShowWhole();
            view.Centre(town.X, town.Y, zoom);
            window.CaptureRenderedFrame();
            var from = corner + new Vector(view.Bounds.Width / 2, view.Bounds.Height / 2);
            window.MouseDown(from, MouseButton.Left);
            Measure(string.Create(CultureInfo.InvariantCulture, $"dragged at {view.Zoom:0.00}"), 60, i => window.MouseMove(from + new Vector(-i * 12, -i * 6)));
            window.MouseUp(from, MouseButton.Left);
        }
        view.ShowWhole();
        var at = corner + view.PointOf(town.X, town.Y);
        Measure("the wheel, from the whole map to the nearest and back", 40, i => window.MouseWheel(at, new Vector(0, i < 20 ? 1 : -1)));
        window.Close();

        // a form makes its map anew after each change: until all of it is seen in tiles, and how much of that the tiles are
        var bare = Stopwatch.StartNew();
        _ = new WorldMapPicker(MapGround.Of(game) with { Files = null }, new MapPick { Check = (c, r) => squares.ForSpot(c, r), OnPicked = (_, _) => { } });
        said.Add(string.Create(CultureInfo.InvariantCulture, $"a form's map without tiles: made in {bare.Elapsed.TotalMilliseconds:0.0} ms"));
        for (var i = 0; i < 4; i++)
        {
            var clock = Stopwatch.StartNew();
            var again = new WorldMapPicker(game, new MapPick { Picked = (town.X + 4, town.Y), Check = (c, r) => squares.ForSpot(c, r), OnPicked = (_, _) => { }, Height = 340 });
            var made = clock.Elapsed.TotalMilliseconds;
            window = Shown(again, 760, 600);
            var frames = 0;
            do
            {
                window.CaptureRenderedFrame();
                Avalonia.Threading.Dispatcher.UIThread.RunJobs();
                frames++;
            }
            while (again.View.Tiles!.Unfinished && frames < 50);
            said.Add(string.Create(CultureInfo.InvariantCulture, $"a form's map: made in {made:0.0} ms, all in tiles after {clock.Elapsed.TotalMilliseconds:0.0} ms and {frames} pictures, {again.View.Tiles.Drawn} pieces"));
            window.Close();
        }
        File.AppendAllLines(report, said);
    });
}
