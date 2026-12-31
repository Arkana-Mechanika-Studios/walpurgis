using Darklands.Content;
using Darklands.Content.Formats.Graphics;
using Darklands.Content.Formats.Maps;
using Darklands.Content.Maps;
using Darklands.Platform;
using Darklands.Presentation;
using Darklands.Presentation.Graphics;
using Darklands.Simulation.Overland;

namespace Darklands.Battles.Tests;

/// <summary>
/// The edge of a mod's map: the land is drawn as if it went on (<see cref="OverlandPage.LandGoesOn"/>), so that a sea does not end in a strip
/// of meadow. Only the drawing: what the steps and the camp read is the same with it and without. The land is made up here.
/// </summary>
[Collection(MapPixels.Alone)]
public sealed class MapEdgeTests
{
    private const int Columns = 40, Rows = 150;

    private const byte Background = 0x68;

    // a land of one letter, drawn by the player's own copy of the game; null without one
    private static (WorldMap Map, GameAssets Assets)? Land(char letter)
    {
        if (GameFolder.Files is not { } files)
        {
            return null;
        }
        var problems = new List<string>();
        var land = MapTerrain.Parse(string.Join("\n", Enumerable.Repeat(new string(letter, Columns), Rows)), problems);
        Assert.Empty(problems);
        return (new WorldMap(WorldMapData.Decode(land!.ToMapFile()), []), new GameAssets(files));
    }

    private static OverlandTiles Tiles(GameAssets assets, TileGeometry geometry) =>
        new(assets.Picture("mapicons").Image, assets.Picture("mapicon2").Image, assets.Picture("charicon").Image, geometry);

    // the views at the four edges as the map screen can have them: first column, buffer top, shown row
    private static readonly (int Column, int Top, int Shown)[] Views = [(0, 0, 0), (Columns - 0x11, 0, 1), (Columns - 0x11, Rows - 0x83, 0x53), (0, Rows - 0x83, 0x53)];

    // how many pixels of the map's area are the bare ground's
    private static int Bare(OverlandPage page) =>
        Enumerable.Range(16, 184).Sum(y => Enumerable.Range(60, 260).Count(x => page.Screen.Owners[y * Screen.Width + x] == ScreenOwners.IdOf(MapIcons.Background)));

    [Theory]
    [InlineData('~')]
    [InlineData('t')]
    public void TheLandGoesOnAtEveryEdge(char letter)
    {
        if (Land(letter) is not var (map, assets))
        {
            return;
        }
        var tiles = Tiles(assets, TileGeometry.Original);
        // the picture of a square with the same land on all its sides
        var middle = ScreenOwners.IdOf(tiles.Tile(map.Cell(5, 5), 15).AssetName, 16, 12);
        var strips = 0;
        foreach (var (column, top, shown) in Views)
        {
            map.Rows.Open(top);
            var (page, game) = (new OverlandPage { LandGoesOn = true }, new OverlandPage());
            page.DrawMap(map, tiles, column, top, shown, Background, null, null);
            var cells = Enumerable.Range(0, CellBuffer.Rows * CellBuffer.Columns + CellBuffer.After).Select(i => map.Buffer[i]).ToArray();
            game.DrawMap(map, tiles, column, top, shown, Background, null, null);
            // what the steps and the camp read is not touched by the drawing
            Assert.Equal(cells, Enumerable.Range(0, cells.Length).Select(i => map.Buffer[i]));

            page.DrawParty(tiles, top + shown, 0x82, 0x60, 0, 0, Background);
            game.DrawParty(tiles, top + shown, 0x82, 0x60, 0, 0, Background);
            var party = ScreenOwners.IdOf(MapIcons.Party(0, 0));
            Assert.All(page.Layer!.Items.Where(i => i.Owner != party), i => Assert.Equal(middle, i.Owner));
            strips += game.Layer!.Items.Count(i => i.Owner != party && i.Owner != middle);
        }
        // and without it there is the strip, as at home
        Assert.True(strips > 0);
    }

    [Fact]
    public void ThePartysRectangleIsTheLandsAtTheEdgeToo()
    {
        if (Land('~') is not var (map, assets))
        {
            return;
        }
        var tiles = Tiles(assets, TileGeometry.Original);
        var party = ScreenOwners.IdOf(MapIcons.Party(0, 0));
        foreach (var (column, top, shown) in Views)
        {
            map.Rows.Open(top);
            var page = new OverlandPage { LandGoesOn = true };
            page.DrawMap(map, tiles, column, top, shown, Background, null, null);
            var land = (byte[])page.Screen.Pixels.Clone();
            // all along the view's right side and its bottom, as near as the party can come
            foreach (var (x, y) in Enumerable.Range(0, 40).SelectMany(i => new[] { (0xF2, 0x14 + 4 * i), (0x0C + 5 * i, 0xB0) }))
            {
                page.DrawParty(tiles, top + shown, x, y, 0, 0, Background);
                for (var i = 0; i < land.Length; i++)
                {
                    // (the rectangle can reach above the area into the header, and past the screen's last line onto its first)
                    if (i / Screen.Width >= 16 && page.Screen.Owners[i] != party)
                    {
                        Assert.True(land[i] == page.Screen.Pixels[i], $"view {column},{top}, party {x},{y}: the pixel {i % Screen.Width},{i / Screen.Width} differs");
                    }
                }
                page.DrawCells(map, tiles, column, top, shown, Background, null, null);
            }
        }
    }

    [Theory]
    [InlineData(16, 12)]
    [InlineData(32, 24)]
    [InlineData(48, 36)]
    public void APacksBiggerSquaresLeaveNoBareGroundEither(int width, int height)
    {
        if (Land('~') is not var (map, assets))
        {
            return;
        }
        var geometry = TileGeometry.Create(width, height, null, null, null, out _)!;
        var tiles = Tiles(assets, geometry);
        foreach (var (column, row) in new[] { (1, 6), (Columns - 2, 6), (Columns - 2, Rows - 3), (1, Rows - 3) })
        {
            var (x, y) = WorldMap.PixelOf(column, row);
            var (page, game) = (new OverlandPage(geometry) { LandGoesOn = true }, new OverlandPage(geometry));
            page.DrawScaled(map, tiles, x, y, 0, 0, Background);
            game.DrawScaled(map, tiles, x, y, 0, 0, Background);
            Assert.Equal(0, Bare(page));
            Assert.True(Bare(game) > 0 || (column, row) == (1, 6), $"{width}x{height} at {column}, {row}");
        }
    }

    [Fact]
    public void ARoadAndAPlaceAtTheEdge()
    {
        if (GameFolder.Files is null)
        {
            return;
        }
        // past the edge lies the land of the nearest square, never a place's icon a second time
        var rows = Enumerable.Range(0, Rows).Select(r => new string('_', Columns - 1) + (r == 70 ? '+' : '~')).ToArray();
        var land = MapTerrain.Parse(string.Join("\n", rows), [])!;
        var map = new WorldMap(WorldMapData.Decode(land.ToMapFile()), []);
        Assert.Equal(24, map.CellGoingOn(Columns + 3, 70));
        Assert.Equal(1, map.CellGoingOn(Columns, Rows + 1));
        Assert.Equal(0, map.CellGoingOn(-1, -2));
        Assert.Equal(0, map.Cell(Columns, 71));
        Assert.Equal(map.Cell(Columns - 1, 71), map.CellGoingOn(Columns - 1, 71));
    }
}
