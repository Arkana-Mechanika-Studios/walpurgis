using Darklands.Cards;
using Darklands.Content;
using Darklands.Content.Formats.Graphics;
using Darklands.Content.Formats.Maps;
using Darklands.Core.World;
using Darklands.Platform;
using Darklands.Presentation;
using Darklands.Presentation.Graphics;
using Darklands.Rendering;
using Darklands.Simulation;
using Darklands.Simulation.Mods;
using Darklands.Simulation.Overland;

namespace Darklands.Battles.Tests;

/// <summary>
/// The mods' own pictures on the travel map (docs/MODS.md "A picture of your own on the map"): their size and colours, that they stand whole
/// over the land in their own square and under the party before them, the same in every season, at the original's cells and at a picture
/// pack's; that no cell the steps read changes; and the game's icon where the file is missing. With DARKLANDS_PLACE_SHOTS set to a folder
/// the pictures are saved there.
/// </summary>
[Collection(MapPixels.Alone)]
public sealed class MapPictureTests
{
    private const string Name = "mod:old-mill/pictures/town.png";

    // a little walled town, drawn for this test: a blue tower with a gold flag between two houses with violet roofs
    private static readonly string[] Drawing =
    [
        "......gg........",
        "......ggg.......",
        "......k.........",
        ".....bbb........",
        "....bbbbb..vv...",
        ".vv..www..vvvv..",
        "vvvv.wkw.vvvvvv.",
        "vvvvvwww..wwww..",
        ".ww..wwwwwwkww..",
        ".wkwwwkwwwwwww..",
        "sssssskkssssssss",
        "sssssskkssssssss",
    ];

    private static uint Ink(char c) => c switch
    {
        'g' => 0xFFFFC020, 'k' => 0xFF202020, 'b' => 0xFF2040C0, 'v' => 0xFF9030A0, 'w' => 0xFFF0E8D8, 's' => 0xFF808080, _ => 0u,
    };

    // the drawing with every pixel `scale` times as large
    internal static RgbaImage Town(int scale)
    {
        var argb = new uint[16 * scale * 12 * scale];
        for (var i = 0; i < argb.Length; i++)
        {
            argb[i] = Ink(Drawing[i / (16 * scale) / scale][i % (16 * scale) / scale]);
        }
        return new RgbaImage(16 * scale, 12 * scale, argb);
    }

    private sealed class Files : IDisposable
    {
        public string Folder { get; } = Directory.CreateTempSubdirectory("dl-map-picture").FullName;

        public Files() => ModPictures.ReadImage = path => PngCodec.Read(path) is var i ? (i.Width, i.Height, i.Argb) : default;

        public string Png(RgbaImage image, string name = "town.png")
        {
            var path = Path.Combine(Folder, "pictures", name);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            PngCodec.Write(image, path);
            return path;
        }

        public void Dispose() => Directory.Delete(Folder, recursive: true);
    }

    private static TileGeometry Bigger => TileGeometry.Create(32, 24, null, null, null, out _)!;

    [Fact]
    public void APictureIsFittedIntoItsSquareAndAnAbsurdOneRefused()
    {
        var original = TileGeometry.Original;
        Assert.Equal((16, 12), MapPicture.SizeOn(original, 16, 12));
        Assert.Equal((16, 12), MapPicture.SizeOn(original, 64, 48));
        Assert.Equal((32, 24), MapPicture.SizeOn(Bigger, 64, 48));
        Assert.Equal((32, 24), MapPicture.SizeOn(Bigger, 16, 12));
        // its shape is kept, and a small one stays small
        Assert.Equal((12, 12), MapPicture.SizeOn(original, 100, 100));
        Assert.Equal((8, 6), MapPicture.SizeOn(original, 8, 6));
        Assert.Equal((16, 12), MapPicture.SizeOn(Bigger, 8, 6));

        using var files = new Files();
        Assert.Equal((512, 384), MapPicture.Check(files.Png(new RgbaImage(512, 384)), out _));
        foreach (var (width, height, why) in new[] { (513, 400, "at most 512x512"), (1280, 800, "at most 512x512"), (2, 2, "recognised"), (300, 20, "recognised") })
        {
            Assert.Null(MapPicture.Check(files.Png(new RgbaImage(width, height)), out var problem));
            Assert.Contains(why, problem, StringComparison.Ordinal);
        }
        Assert.Null(MapPicture.Check(Path.Combine(files.Folder, "none.png"), out var missing));
        Assert.Contains("not there", missing, StringComparison.Ordinal);
    }

    private static (GameAssets Assets, WorldMapData Terrain, uint[] Palette)? Game()
    {
        if (GameFolder.Files is not { } files)
        {
            return null;
        }
        var assets = new GameAssets(files);
        var canvas = new Canvas(new Screen());
        canvas.UsePalette(assets.Picture("mapicons"));
        return (assets, WorldMapData.Decode(files.Read("DARKLAND.MAP")), canvas.Screen.Palette);
    }

    /// <summary>Its colours are the map's own that no day of the year changes, near the ones drawn; its clear pixels stay clear.</summary>
    [Fact]
    public void ItKeepsItsColoursThroughTheYear()
    {
        if (Game() is not var (_, _, palette))
        {
            return;
        }
        var steady = MapPicture.SteadyColours(palette);
        Assert.InRange(steady.Count, 100, 254);
        using var files = new Files();
        var pictures = new MapPictures(new Dictionary<string, string> { [Name] = files.Png(Town(4)) });
        var small = pictures.Find(Name, TileGeometry.Original, palette)!;
        Assert.Equal((16, 12), (small.Width, small.Height));
        for (var i = 0; i < small.Pixels.Length; i++)
        {
            var drawn = Ink(Drawing[i / 16][i % 16]);
            Assert.Equal(drawn == 0, small.Pixels[i] == 0);
            if (drawn != 0)
            {
                Assert.Contains(small.Pixels[i], steady);
                int Off(int shift) => Math.Abs((int)(drawn >> shift & 0xFF) - (int)(palette[small.Pixels[i]] >> shift & 0xFF));
                Assert.True(Off(16) + Off(8) + Off(0) < 120, $"pixel {i}: {drawn:X8} became {palette[small.Pixels[i]]:X8}");
            }
        }
        // the same picture drawn at its own size gives the same pixels, and a picture larger than the map shows it is offered whole to the window
        var same = new MapPictures(new Dictionary<string, string> { [Name] = files.Png(Town(1), "small.png") });
        Assert.Equal(small.Pixels.ToArray(), same.Find(Name, TileGeometry.Original, palette)!.Pixels.ToArray());
        Assert.Empty(same.Full);
        Assert.Equal([MapIcons.Own(Name, false), MapIcons.Own(Name, true)], pictures.Full.Select(f => f.Asset));
        foreach (var month in Enumerable.Range(0, 12))
        {
            var canvas = new Canvas(new Screen());
            palette.CopyTo(canvas.Screen.Palette, 0);
            SeasonPalette.Apply(new OverlandScreen.CanvasPaletteBytes(canvas), month, 20);
            Assert.All(small.Pixels.ToArray().Where(p => p != 0), p => Assert.Equal(palette[p], canvas.Screen.Palette[p]));
        }
    }

    /// <summary>A file that is missing or cannot be used is told once; the map then has the game's own icon.</summary>
    [Fact]
    public void WithoutItsFileThePlaceHasTheGamesIcon()
    {
        if (Game() is not var (_, terrain, palette))
        {
            return;
        }
        var told = new List<string>();
        var pictures = new MapPictures(new Dictionary<string, string> { [Name] = "Z:/nowhere/town.png" }, told.Add);
        IndexedImage? Find(string name) => pictures.Find(name, TileGeometry.Original, palette);
        List<Location> places = [.. Enumerable.Range(0, Location.GameCount).Select(i => new Location { Index = i, ArrivalCard = NewPlace.Closed }),
            Place(Spot, "town")];
        var map = new WorldMap(terrain, places);
        Assert.Empty(OverlandMarks.Of(map, places, null, Find));
        Assert.Empty(OverlandMarks.Of(map, places, null, Find));
        Assert.Single(told);
        Assert.Contains("the game's own icon", told[0], StringComparison.Ordinal);
        Assert.Equal(Terrain.PlaceIconCode(22), map.Cell(Spot.Column, Spot.Row));
        // a closed place has no picture at all
        places[^1].ArrivalCard = NewPlace.Closed;
        Assert.Empty(OverlandMarks.Of(map, places, null, _ => throw new InvalidOperationException()));
    }

    private static readonly (int Column, int Row) Spot = (150, 621);

    private static Location Place((int Column, int Row) at, string kind) => new()
    {
        Index = Location.GameCount, X = at.Column, Y = at.Row, Icon = NewPlaceKind.Of(kind)!.Icon, ArrivalCard = 366, Size = 1,
        ModPlace = new NewPlace("old-mill:mill", kind, "Old Mill", NewPlaceKind.Of(kind)!.Icon, at.Column, at.Row, 3, 366) { Picture = Name },
    };

    /// <summary>
    /// The picture stands whole over the land, whatever the rows below it hold, and changes nothing outside its square; the party before it is
    /// seen whole over it, the party behind it is covered; what a walk past it leaves on the screen is the map as it was. The cells are the
    /// game's in every case.
    /// </summary>
    [Theory]
    [InlineData(false, 0)]
    [InlineData(false, 1)]
    [InlineData(true, 0)]
    [InlineData(true, 1)]
    public void ItStandsWholeInItsSquareUnderThePartyBeforeIt(bool bigger, int odd)
    {
        if (Game() is not var (assets, terrain, palette))
        {
            return;
        }
        var geometry = bigger ? Bigger : TileGeometry.Original;
        var tiles = new OverlandTiles(assets.Picture("mapicons").Image, assets.Picture("mapicon2").Image, assets.Picture("charicon").Image, geometry);
        using var files = new Files();
        var pictures = new MapPictures(new Dictionary<string, string> { [Name] = files.Png(Town(4)) });
        var own = pictures.Find(Name, geometry, palette)!;
        var spot = (Spot.Column, Row: Spot.Row / 2 * 2 + odd);
        // every kind of land there is, one after the other, under it and in front of it
        foreach (var at in new[] { spot, (spot.Column + 7, spot.Row + 30), (spot.Column - 9, spot.Row - 52), (spot.Column + 21, spot.Row + 74) })
        {
            List<Location> places = [Place(at, "village")];
            var with = new WorldMap(terrain, places);
            var bare = new WorldMap(terrain, []);
            var marks = new[] { new OverlandMark(at.Item1, at.Item2, own, with.TerrainCell(at.Item1, at.Item2)) };

            // the party at a map pixel of the square's own, walking `steps` to the right; the screen after it
            (Screen Screen, (int X, int Y) Corner) Draw(WorldMap map, bool shown, int dx, int dy, int steps = 0)
            {
                var page = new OverlandPage(geometry);
                Assert.Equal(shown, page.Mark(shown ? marks : []));
                var (squareX, squareY) = WorldMap.PixelOf(at.Item1, at.Item2);
                var (column, top) = (at.Item1 - 8, at.Item2 - 24);
                if (geometry.IsOriginal)
                {
                    map.Rows.Open(top);
                    page.DrawMap(map, tiles, column, top, 1, 0x68, null, null);
                    for (var step = 0; step <= steps; step++)
                    {
                        page.DrawParty(tiles, top + 1, squareX + dx + step - column * 16, squareY - 7 + dy - (top + 1) * 4, 3, step % 8, 0x68);
                    }
                }
                else
                {
                    page.PlaceCamera(at.Item1 - 4, at.Item2 - 11);
                    page.DrawScaled(map, tiles, squareX + dx + steps, squareY - 7 + dy, 3, steps % 8, 0x68);
                }
                var (firstColumn, firstRow) = geometry.IsOriginal ? (column, top + 1) : page.Camera;
                return (page.Screen, (TileGeometry.AreaX - geometry.CropX + (at.Item1 - firstColumn) * geometry.CellWidth + (at.Item2 & 1) * geometry.OddShift,
                    TileGeometry.AreaY - geometry.CropY + (at.Item2 - firstRow) * geometry.RowStep));
            }

            // far away: every pixel of it is on the screen, and the land where it is clear
            var (screen, corner) = Draw(with, true, -52, 0);
            var land = Draw(bare, false, -52, 0).Screen;
            for (var i = 0; i < Screen.Width * Screen.Height; i++)
            {
                var (x, y) = (i % Screen.Width - corner.X, i / Screen.Width - corner.Y);
                var drawn = x >= 0 && y >= 0 && x < own.Width && y < own.Height ? own.Pixels[y * own.Width + x] : (byte)0;
                Assert.True(screen.Pixels[i] == (drawn != 0 ? drawn : land.Pixels[i]), $"{geometry} {at}: pixel {x},{y}");
            }

            // before it (a row below, as after leaving the place): the party whole over it; behind it (three rows up): the picture whole
            bool IsParty(Screen s, int i) => ScreenOwners.NameOf(s.Owners[i])?.StartsWith(MapIcons.PartySheet, StringComparison.Ordinal) == true;
            int Party(Screen s) => Enumerable.Range(0, s.Owners.Length).Count(i => IsParty(s, i));
            int Own(Screen s) => s.Owners.Count(o => MapIcons.IsOwn(o));
            var front = Draw(with, true, 0, 4).Screen;
            Assert.True(Own(front) < own.Pixels.ToArray().Count(p => p != 0));
            Assert.True(Party(front) >= Party(Draw(bare, false, 0, 4).Screen));
            Assert.Equal(own.Pixels.ToArray().Count(p => p != 0), Own(Draw(with, true, 0, -12).Screen));

            // walked past, before it and behind it: only the party's own new place differs from a map drawn afresh
            foreach (var dy in new[] { 4, 0, -4, -8, 12 })
            {
                var walked = Draw(with, true, -30, dy, steps: 64).Screen;
                var fresh = Draw(with, true, 34, dy).Screen;
                Assert.All(Enumerable.Range(0, walked.Pixels.Length).Where(i => walked.Pixels[i] != fresh.Pixels[i]),
                    i => Assert.True(IsParty(walked, i) || IsParty(fresh, i), $"{geometry} {at}, {dy}: pixel {i % Screen.Width - corner.X},{i / Screen.Width - corner.Y}"));
            }

            // the cells the steps, the camp and the arrival read hold the game's icon all the while
            Assert.Equal(Terrain.PlaceIconCode(8), with.Cell(at.Item1, at.Item2));
        }
    }

    /// <summary>
    /// On the plain, which the game draws nothing for: the author's picture with the ground's colour round it, and nothing of the game's icon
    /// beneath; with a picture of the map's own for the plain, that one beneath.
    /// </summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void OnThePlainNothingOfTheGamesIconIsBeneathIt(bool bigger)
    {
        if (Game() is not var (assets, _, palette))
        {
            return;
        }
        var problems = new List<string>();
        var land = Content.Maps.MapTerrain.Parse(string.Join("\n", Enumerable.Repeat(new string('_', 40), 150)), problems)!;
        var geometry = bigger ? Bigger : TileGeometry.Original;
        using var files = new Files();
        var own = new MapPictures(new Dictionary<string, string> { [Name] = files.Png(Town(4)) }).Find(Name, geometry, palette)!;
        var map = new WorldMap(WorldMapData.Decode(land.ToMapFile()), [Place((18, 40), "cave")]);
        var tiles = new OverlandTiles(assets.Picture("mapicons").Image, assets.Picture("mapicon2").Image, assets.Picture("charicon").Image, geometry);
        var plain = new Content.Maps.MapTileFiles(files.Folder, false)
        {
            Singles = new Dictionary<(int, int, string), string> { [(0, 15, "")] = files.Png(new RgbaImage(16, 12, [.. Enumerable.Repeat(0xFF7F6F3Fu, 192)]), "plain.png") },
        };
        foreach (var withPlain in new[] { false, true })
        {
            tiles.UseMapTiles(withPlain ? new MapTilesets(new Dictionary<string, Content.Maps.MapTileFiles> { ["a:b"] = plain }).Of("a:b") : null, null, palette);
            var page = new OverlandPage(geometry) { LandGoesOn = true };
            page.Mark([new OverlandMark(18, 40, own, map.TerrainCell(18, 40))]);
            var (x, y) = WorldMap.PixelOf(18, 46);
            if (bigger)
            {
                page.DrawScaled(map, tiles, x, y, 0, 0, 0x68);
            }
            else
            {
                map.Rows.Open(20);
                page.DrawMap(map, tiles, 10, 20, 1, 0x68, null, null);
                // (the party just below, so that its rectangle covers the place's square too)
                page.DrawParty(tiles, 21, x - 160, WorldMap.PixelOf(18, 41).Y - 21 * 4, 0, 0, 0x68);
            }
            var names = page.Screen.Owners.Distinct().Select(ScreenOwners.NameOf).OfType<string>().ToList();
            Assert.Contains(names, n => n.Contains(Name, StringComparison.Ordinal));
            Assert.DoesNotContain(names, n => n.StartsWith(@"PICS\MAPICON", StringComparison.Ordinal));
            Assert.Equal(withPlain, names.Any(n => n.StartsWith("map:tiles:a:b/", StringComparison.Ordinal)));
        }
    }

    /// <summary>An event's own mark stands where the pennant does; without its file the pennant is back.</summary>
    [Fact]
    public void AnEventMayHaveItsOwnMark()
    {
        if (Game() is not var (_, terrain, palette))
        {
            return;
        }
        using var files = new Files();
        files.Png(Town(1));
        ModFolder Read(string mark) => ModFolder.From(new ModManifest(files.Folder, Path.GetFileName(files.Folder), $$"""
            { "version": "1", "mapEvents": [ { "id": "a", "at": [150, 621], "card": 366, "mark": {{mark}} } ],
              "cards": [ { "number": 366, "savesAs": 12, "name": "$Test00", "pages": [ { "id": "p", "text": "x", "next": 12 } ] } ] }
            """, null));
        var id = Path.GetFileName(files.Folder);
        var own = Read($"\"mod:{id}/pictures/town.png\"");
        Assert.Empty(own.Problems);
        var entry = Assert.Single(own.MapEvents);
        Assert.True(entry.Mark);
        Assert.Equal($"mod:{id}/pictures/town.png", entry.MarkPicture!.Name);
        Assert.Equal(entry.MarkPicture, Assert.Single(own.MapPictures));
        Assert.Contains(Read("\"mod:other/town.png\"").Problems, p => p.Contains("\"mark\"", StringComparison.Ordinal));
        Assert.Contains(Read("3").Problems, p => p.Contains("\"mark\" is true", StringComparison.Ordinal));
        Assert.Null(Assert.Single(Read("true").MapEvents).MarkPicture);

        var state = new Darklands.Core.GameState(new Darklands.Core.Randomness.MscRandom(1));
        var events = new ModMapEvents(own.MapEvents, new CardContext(state, WorldData.Load(GameFolder.Files!), null!));
        var pictures = new MapPictures(new Dictionary<string, string> { [entry.MarkPicture.Name] = entry.MarkPicture.Path });
        var map = new WorldMap(terrain, []);
        var shown = Assert.Single(OverlandMarks.Of(map, [], events, n => pictures.Find(n, TileGeometry.Original, palette)));
        Assert.Equal((16, 12), (shown.Picture!.Width, shown.Picture.Height));
        Assert.Equal(new OverlandMark(150, 621), Assert.Single(OverlandMarks.Of(map, [], events, _ => null)));

    }

    /// <summary>The window lays the full picture over the small one, leaving the rest of the map as it is; with a pack's map tiles it is one of the layer's pictures.</summary>
    [Fact]
    public void TheWindowShowsTheFullPicture()
    {
        if (Game() is not var (assets, terrain, palette))
        {
            return;
        }
        using var files = new Files();
        var full = new RgbaImage(64, 48, [.. Enumerable.Range(0, 64 * 48).Select(i => i / 64 < 24 ? 0u : i % 64 % 2 == 0 ? 0xFF123456u : 0xFF654321u)]);
        var pictures = new MapPictures(new Dictionary<string, string> { [Name] = files.Png(full) });
        List<Location> places = [Place(Spot, "town")];
        var map = new WorldMap(terrain, places);
        foreach (var tiled in new[] { false, true })
        {
            var geometry = tiled ? Bigger : TileGeometry.Original;
            var tiles = new OverlandTiles(assets.Picture("mapicons").Image, assets.Picture("mapicon2").Image, assets.Picture("charicon").Image, geometry);
            var page = new OverlandPage(geometry);
            page.Mark([new OverlandMark(Spot.Column, Spot.Row, pictures.Find(Name, geometry, palette), map.TerrainCell(Spot.Column, Spot.Row))]);
            var (x, y) = WorldMap.PixelOf(Spot.Column - 3, Spot.Row);
            page.DrawScaled(map, tiles, x, y - 7, 0, 0, 0x68);
            var screen = new Screen();
            var canvas = new Canvas(screen);
            palette.CopyTo(screen.Palette, 0);
            page.CopyTo(canvas);
            screen.MapLayer = page.Layer;
            var layer = pictures.Full.ToList();
            if (tiled)
            {
                // a pack that replaces one tile of the map: its layer draws them all
                layer.Add((MapIcons.Tile(map.TerrainCell(Spot.Column - 1, Spot.Row), map.NeighbourMask(Spot.Column - 1, Spot.Row)), files.Png(new RgbaImage(2, 2, [.. Enumerable.Repeat(0xFF00FF00u, 4)]), "tile.png")));
            }
            var frame = new HdRenderer(HdPack.Empty.WithLayer(layer)).Render(screen, new DisplayRectangle(0, 0, 1280, 800));
            Assert.Contains(frame.Items, i => i.Texture.Argb.Contains(0xFF123456u) && i.Texture.Argb.Contains(0xFF654321u));
            if (!tiled)
            {
                // one drawing more, of its own square; the base of the frame is the game's, not a layer of the whole map
                Assert.DoesNotContain(frame.Items, i => i.Area == new FrameArea(TileGeometry.AreaX, TileGeometry.AreaY, TileGeometry.AreaWidth, TileGeometry.AreaHeight));
                Assert.Contains(frame.Items, i => i.Area.Width == 16 && i.Area.Height == 12);
            }
        }
    }
}
