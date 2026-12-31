using System.Text.Json;
using Darklands.Content;
using Darklands.Content.Formats.Graphics;
using Darklands.Content.Formats.Maps;
using Darklands.Content.Maps;
using Darklands.Platform;
using Darklands.Presentation;
using Darklands.Presentation.Graphics;
using Darklands.Rendering;
using Darklands.Simulation.Overland;

namespace Darklands.Battles.Tests;

/// <summary>
/// A map's own tiles as they are drawn (docs/MODS.md "Tiles of your own"): what the author drew and only that, on that map only, at the
/// original's squares and a picture pack's, through the year, with a pack on and without. The land and every tile are made up here; the
/// game's own tiles come from the player's copy and are never written anywhere. With DARKLANDS_TILESET_SHOTS=&lt;folder&gt; some pictures of
/// the made-up land with made-up tiles are saved for a person to look at.
/// </summary>
[Collection(MapPixels.Alone)]
public sealed class MapTilesetTests
{
    private const string Map = "test-land:northland";

    private const int Columns = 40, Rows = 150;

    private const byte Background = 0x68;

    // the terrain codes in the order of the letters of a land (MapTerrain), the place's own letter left out
    private const string Kinds = "_~=-m%gl.;,:sStTwWrRcCaA+fH";

    private static TileGeometry Bigger => TileGeometry.Create(32, 24, null, null, null, out _)!;

    private sealed record Game(WorldMap Map, GameAssets Assets, uint[] Palette, uint[] Winter);

    /// <summary>
    /// A land with every kind of land in patches, their borders ragged, so that many of the sixteen pictures of each are seen.
    /// </summary>
    private static Game? Load()
    {
        if (GameFolder.Files is not { } files)
        {
            return null;
        }
        ModPictures.ReadImage = path => PngCodec.Read(path) is var i ? (i.Width, i.Height, i.Argb) : default;
        var rows = Enumerable.Range(0, Rows).Select(y => new string([.. Enumerable.Range(0, Columns).Select(x =>
        {
            var noise = (x * 73856093 ^ y * 19349663) >> 7 & 3;
            return noise == 0 ? '_' : Kinds[(y / 12 * 5 + x / 8) % Kinds.Length];
        })]));
        var problems = new List<string>();
        var land = MapTerrain.Parse(string.Join("\n", rows), problems);
        Assert.Empty(problems);
        var assets = new GameAssets(files);
        var canvas = new Canvas(new Screen());
        canvas.UsePalette(assets.Picture("mapicons"));
        var palette = (uint[])canvas.Screen.Palette.Clone();
        SeasonPalette.Apply(new OverlandScreen.CanvasPaletteBytes(canvas), 0, 20);
        return new Game(new WorldMap(WorldMapData.Decode(land!.ToMapFile()), []), assets, palette, (uint[])canvas.Screen.Palette.Clone());
    }

    private static OverlandTiles Tiles(GameAssets assets, TileGeometry geometry) =>
        new(assets.Picture("mapicons").Image, assets.Picture("mapicon2").Image, assets.Picture("charicon").Image, geometry);

    // ---- made-up tiles

    /// <summary>A tile of one colour per kind and picture, with a clear corner and a darker foot: nobody's.</summary>
    private static RgbaImage Made(int code, int mask, int scale = 2, int shade = 0)
    {
        var (width, height) = (16 * scale, 12 * scale);
        var argb = 0xFF000000u | (uint)((code * 37 + shade) % 256) << 16 | (uint)(mask * 16 + 8) << 8 | (uint)((code * 91 + mask * 7) % 256);
        return new RgbaImage(width, height, [.. Enumerable.Range(0, width * height).Select(i =>
            i % width < scale && i / width < scale ? 0u : i / width >= height - scale ? argb & 0xFF7F7F7F : argb)]);
    }

    private static string NameOf(int code, int mask, string step = "") =>
        $"PICS/{(code < 16 ? "MAPICONS" : "MAPICON2")}.PIC#r{code % 16}c{mask}{(step.Length > 0 ? "." : "")}{step}.png";

    /// <summary>A mod's folder with the map's own, in which the tiles are; the files are written by name.</summary>
    private static string Folder(params (string Name, RgbaImage Image)[] files)
    {
        var mod = TempCopies.Create("darklands-tiles-");
        foreach (var (name, image) in files)
        {
            var path = Path.Combine(mod, "world", "northland", "tiles", name);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            PngCodec.Write(image, path);
        }
        return mod;
    }

    private static MapTileFiles Read(string mod, out MapFindings found)
    {
        found = new MapFindings();
        using var name = JsonDocument.Parse("\"tiles\"");
        var files = MapTileReader.Read(mod, "world/northland", name.RootElement, found);
        Assert.True(files is not null, string.Join("\n", found.All.Select(f => f.Words)));
        return files;
    }

    private static MapTilesets Sets(string mod, Action<string>? log = null) =>
        new(new Dictionary<string, MapTileFiles> { [Map] = Read(mod, out _) }, log ?? (line => Assert.Fail(line)));

    // ---- a drawing, and what of it can be compared

    private sealed record Drawn(byte[] Pixels, int[] Owners, IReadOnlyList<MapLayerItem> Items, OverlandPage Page)
    {
        /// <summary>The names of the pictures of the land that were drawn, without the party.</summary>
        public HashSet<string> Names => [.. Items.Select(i => ScreenOwners.NameOf(i.Owner)!).Where(n => !n.StartsWith(MapIcons.PartySheet, StringComparison.Ordinal))];
    }

    private static Drawn Draw(WorldMap map, OverlandTiles tiles, int column = 10, int row = 30)
    {
        var page = new OverlandPage(tiles.Geometry) { LandGoesOn = true };
        if (tiles.Geometry.IsOriginal)
        {
            map.Rows.Open(row);
            page.DrawMap(map, tiles, column, row, 1, Background, null, null);
            page.DrawParty(tiles, row + 1, 0x82, 0x60, 3, 2, Background);
        }
        else
        {
            var (x, y) = WorldMap.PixelOf(column + 6, row + 20);
            page.DrawScaled(map, tiles, x, y, 3, 2, Background);
        }
        return new Drawn((byte[])page.Screen.Pixels.Clone(), (int[])page.Screen.Owners.Clone(), [.. page.Layer!.Items], page);
    }

    private static void Same(Drawn expected, Drawn drawn, string what)
    {
        Assert.True(expected.Pixels.AsSpan().SequenceEqual(drawn.Pixels), $"{what}: the pixels differ");
        Assert.True(expected.Owners.AsSpan().SequenceEqual(drawn.Owners), $"{what}: what the pixels belong to differs");
        Assert.True(expected.Items.SequenceEqual(drawn.Items), $"{what}: the pictures in their order differ");
    }

    public static TheoryData<bool> Sizes => [false, true];

    /// <summary>Home and a map that brings none: the drawing is the same, whatever the season, and whatever was drawn before.</summary>
    [Theory]
    [MemberData(nameof(Sizes))]
    public void WithoutTilesNothingIsDifferent(bool bigger)
    {
        if (Load() is not { } game)
        {
            return;
        }
        var geometry = bigger ? Bigger : TileGeometry.Original;
        var sets = Sets(Folder([.. Enumerable.Range(0, 16).Select(m => (NameOf(14, m), Made(14, m))), (NameOf(0, 15), Made(0, 15))]));
        Assert.Null(sets.Of(null));
        Assert.Null(sets.Of("test-land:southland"));
        Assert.Null(MapTilesets.None.Of(Map));
        var plain = Draw(game.Map, Tiles(game.Assets, geometry));
        var tiles = Tiles(game.Assets, geometry);
        foreach (var step in new[] { null, "winter", "autumn3", "spring" })
        {
            Assert.False(tiles.UseMapTiles(sets.Of(null), step, game.Palette));
            Same(plain, Draw(game.Map, tiles), $"no tiles, {step}");
        }
        // and after a map with tiles: nothing of them is left
        Assert.True(tiles.UseMapTiles(sets.Of(Map), null, game.Palette));
        Assert.NotEqual(plain.Pixels, Draw(game.Map, tiles).Pixels);
        Assert.True(tiles.UseMapTiles(null, null, game.Palette));
        Same(plain, Draw(game.Map, tiles), "home again");
        Assert.Contains(@"PICS\MAPICONS.PIC#r14c0", new[] { tiles.Tile(14, 0).AssetName });
    }

    /// <summary>
    /// One kind drawn: its squares have the author's pictures, each by its neighbours, and every other square the game's own.
    /// </summary>
    [Theory]
    [MemberData(nameof(Sizes))]
    public void OneKindIsTheAuthorsAndTheRestTheGames(bool bigger)
    {
        if (Load() is not { } game)
        {
            return;
        }
        var geometry = bigger ? Bigger : TileGeometry.Original;
        var sets = Sets(Folder([.. Enumerable.Range(0, 16).Select(m => (NameOf(14, m), Made(14, m)))]));
        var (without, with) = (Tiles(game.Assets, geometry), Tiles(game.Assets, geometry));
        with.UseMapTiles(sets.Of(Map), null, game.Palette);
        var masks = new HashSet<string>();
        for (var row = 4; row < Rows - 60; row += 12)
        {
            var (before, after) = (Draw(game.Map, without, 8, row), Draw(game.Map, with, 8, row));
            Assert.Equal(before.Items.Count, after.Items.Count);
            foreach (var (was, now) in before.Items.Zip(after.Items))
            {
                Assert.Equal((was.X, was.Y, was.Width, was.Height), (now.X, now.Y, now.Width, now.Height));
                var name = ScreenOwners.NameOf(was.Owner)!;
                var own = name.StartsWith(@"PICS\MAPICONS.PIC#r14c", StringComparison.Ordinal);
                Assert.Equal(own ? $"map:tiles:{Map}/{name}" : name, ScreenOwners.NameOf(now.Owner));
                Assert.Equal(own, MapIcons.IsOfMap(now.Owner));
                Assert.True(!own || MapIcons.IsMapOwner(now.Owner) && !MapIcons.IsOwn(now.Owner));
                if (own)
                {
                    masks.Add(name);
                }
            }
        }
        Assert.True(masks.Count >= 12, $"only {masks.Count} of the 16 pictures are seen on the test's land");
    }

    /// <summary>
    /// A whole sheet is the 256 single pictures cut from it; its clear places are the game's; a single picture comes before it.
    /// </summary>
    [Theory]
    [MemberData(nameof(Sizes))]
    public void AWholeSheetIsItsPicturesOneByOne(bool bigger)
    {
        if (Load() is not { } game)
        {
            return;
        }
        var geometry = bigger ? Bigger : TileGeometry.Original;
        const int Scale = 3;
        // clear: every fifth picture, and the whole kind 9
        static bool Left(int code, int mask) => (code + mask) % 5 == 0 || code == 9;
        var sheet = new RgbaImage(256 * Scale, 192 * Scale);
        List<(string, RgbaImage)> singles = [];
        for (var i = 0; i < 256; i++)
        {
            var (code, mask) = (i / 16, i % 16);
            if (Left(code, mask))
            {
                continue;
            }
            var tile = Made(code, mask, Scale);
            singles.Add((NameOf(code, mask), tile));
            for (var y = 0; y < tile.Height; y++)
            {
                Array.Copy(tile.Argb, y * tile.Width, sheet.Argb, (code * tile.Height + y) * sheet.Width + mask * tile.Width, tile.Width);
            }
        }
        var (one, many) = (Tiles(game.Assets, geometry), Tiles(game.Assets, geometry));
        one.UseMapTiles(Sets(Folder(("PICS/MAPICONS.PIC.png", sheet))).Of(Map), null, game.Palette);
        many.UseMapTiles(Sets(Folder([.. singles])).Of(Map), null, game.Palette);
        for (var row = 4; row < Rows - 60; row += 12)
        {
            Same(Draw(game.Map, many, 8, row), Draw(game.Map, one, 8, row), $"row {row}");
        }
        Assert.Equal(@"PICS\MAPICONS.PIC#r9c3", one.Tile(9, 3).AssetName);
        Assert.Equal(@"PICS\MAPICON2.PIC#r3c3", one.Tile(19, 3).AssetName);
        // a single picture beside the sheet
        var both = Tiles(game.Assets, geometry);
        both.UseMapTiles(Sets(Folder(("PICS/MAPICONS.PIC.png", sheet), (NameOf(6, 2), Made(6, 2, 4, shade: 120)))).Of(Map), null, game.Palette);
        Assert.NotEqual(one.Tile(6, 2).Pixels.ToArray(), both.Tile(6, 2).Pixels.ToArray());
        Assert.Equal(one.Tile(6, 3).Pixels.ToArray(), both.Tile(6, 3).Pixels.ToArray());
    }

    /// <summary>
    /// The plain has a picture when the author gives one, the right one or the one that stands for all; else the ground's colour.
    /// </summary>
    [Theory]
    [MemberData(nameof(Sizes))]
    public void ThePlainMayHaveAPicture(bool bigger)
    {
        if (Load() is not { } game)
        {
            return;
        }
        var geometry = bigger ? Bigger : TileGeometry.Original;
        var bare = Tiles(game.Assets, geometry);
        Assert.False(bare.Draws(0));
        var before = Draw(game.Map, bare);
        var ground = ScreenOwners.IdOf(MapIcons.Background);
        Assert.Contains(ground, before.Owners);
        var tiles = Tiles(game.Assets, geometry);
        tiles.UseMapTiles(Sets(Folder((NameOf(0, 15), Made(0, 15)), (NameOf(0, 3), Made(0, 3)))).Of(Map), null, game.Palette);
        Assert.True(tiles.Draws(0));
        var after = Draw(game.Map, tiles);
        Assert.Subset(after.Names, before.Names);
        Assert.Contains($@"map:tiles:{Map}/PICS\MAPICONS.PIC#r0c15", after.Names);
        Assert.Subset(new HashSet<string> { $@"map:tiles:{Map}/PICS\MAPICONS.PIC#r0c15", $@"map:tiles:{Map}/PICS\MAPICONS.PIC#r0c3" },
            after.Names.Except(before.Names).ToHashSet());
        // only the clear corners of the pictures still show the ground
        Assert.True(after.Owners.Count(o => o == ground) * 20 < before.Owners.Count(o => o == ground));
        // only one of its pictures, and not the one that stands for all: the others stay bare, and nothing is listed there
        tiles.UseMapTiles(Sets(Folder((NameOf(0, 3), Made(0, 3)))).Of(Map), null, game.Palette);
        var few = Draw(game.Map, tiles);
        Assert.DoesNotContain(few.Items, i => i.Owner == 0);
        Assert.Contains(ground, few.Owners);
    }

    /// <summary>
    /// The files of the seasons come with the days of the year, the step's before the season's before the one for all the year.
    /// </summary>
    [Fact]
    public void TheFilesOfTheSeasonsFollowTheDays()
    {
        if (Load() is not { } game)
        {
            return;
        }
        var set = Sets(Folder((NameOf(14, 5), Made(14, 5)), (NameOf(14, 5, "winter"), Made(14, 5, shade: 60)), (NameOf(14, 5, "autumn"), Made(14, 5, shade: 90)),
            (NameOf(14, 5, "autumn3"), Made(14, 5, shade: 150)), (NameOf(20, 1, "winter"), Made(20, 1)))).Of(Map)!;
        var tiles = Tiles(game.Assets, TileGeometry.Original);
        var steps = new HashSet<string?>();
        for (var month = 0; month < 12; month++)
        {
            for (var day = 1; day <= 28; day++)
            {
                var step = MapSeasons.StepOf(month, day);
                steps.Add(step);
                tiles.UseMapTiles(set, step, game.Palette);
                var suffix = step switch
                {
                    "winter" => ".winter",
                    "autumn3" => ".autumn3",
                    _ => step?.StartsWith("autumn", StringComparison.Ordinal) == true ? ".autumn" : "",
                };
                Assert.Equal($@"map:tiles:{Map}/PICS\MAPICONS.PIC#r14c5{suffix}", tiles.Tile(14, 5).AssetName);
                Assert.Equal(step == "winter" ? $@"map:tiles:{Map}/PICS\MAPICON2.PIC#r4c1.winter" : @"PICS\MAPICON2.PIC#r4c1", tiles.Tile(20, 1).AssetName);
            }
        }
        Assert.Contains("winter", steps);
        Assert.Contains("autumn3", steps);
        Assert.Contains(null, steps);
        // every step a file can have is one the year has, and the other way round
        Assert.Equal(MapTileFiles.Steps.Order(StringComparer.Ordinal), steps.OfType<string>().Append("autumn").Distinct().Order(StringComparer.Ordinal));
        // the colours of the season's own files are ones no season touches
        Assert.All(tiles.Tile(14, 5).Pixels.ToArray().Where(p => p != 0), p => Assert.Equal(game.Palette[p], game.Winter[p]));
    }

    // the window's picture of a page: the map's area, at three times the size, with what the host lays over
    private static RgbaImage Window(Drawn drawn, uint[] palette, HdPack pack, IEnumerable<LayerPicture> full, string? season = null, uint[]? own = null, uint[]? tilesOwn = null)
    {
        var screen = new Screen();
        palette.CopyTo(screen.Palette, 0);
        drawn.Page.CopyTo(new Canvas(screen));
        screen.MapLayer = new MapLayer(Background, drawn.Items, season, own) { TilesPalette = tilesOwn };
        const int Larger = 2;
        return FrameCompositor.Compose(new HdRenderer(pack.WithLayer([.. full])).Render(screen, new DisplayRectangle(0, 0, Larger * Screen.Width, Larger * Screen.Height)),
            Larger * Screen.Width, Larger * Screen.Height);
    }

    private static void Save(RgbaImage picture, string name)
    {
        if (Environment.GetEnvironmentVariable("DARKLANDS_TILESET_SHOTS") is { Length: > 0 } shots)
        {
            PngCodec.Write(picture, Path.Combine(shots, name + ".png"));
        }
    }

    // a sheet of the made-up tiles, at twice the game's size, with those left clear that are not wanted
    private static RgbaImage SheetOf(int sheet, Func<int, bool> kinds, int shade = 0)
    {
        var picture = new RgbaImage(2 * 256, 2 * 192);
        foreach (var i in Enumerable.Range(0, 256).Where(i => kinds(sheet * 16 + i / 16)))
        {
            var tile = Made(sheet * 16 + i / 16, i % 16, shade: shade);
            for (var y = 0; y < tile.Height; y++)
            {
                Array.Copy(tile.Argb, y * tile.Width, picture.Argb, (i / 16 * tile.Height + y) * picture.Width + i % 16 * tile.Width, tile.Width);
            }
        }
        return picture;
    }

    /// <summary>
    /// A season's sheet that leaves a kind clear gives way to the author's picture for all the year, in the small picture and in the window's
    /// large one alike: the same land as with the season's tiles in files of their own.
    /// </summary>
    [Theory]
    [InlineData("winter", false)]
    [InlineData("winter", true)]
    [InlineData("autumn", false)]
    [InlineData("autumn", true)]
    public void AClearTileInASeasonIsTheYears(string season, bool bigger)
    {
        if (Load() is not { } game)
        {
            return;
        }
        var geometry = bigger ? Bigger : TileGeometry.Original;
        // the season has only the fields' second kind
        var year = SheetOf(0, _ => true);
        var sheets = Sets(Folder(("PICS/MAPICONS.PIC.png", year), ($"PICS/MAPICONS.PIC.{season}.png", SheetOf(0, code => code == 9, shade: 90))));
        var files = Sets(Folder([("PICS/MAPICONS.PIC.png", year), .. Enumerable.Range(0, 16).Select(mask => (NameOf(9, mask, season), Made(9, mask, shade: 90)))]));
        foreach (var (month, day) in new[] { (0, 5), (8, 7), (9, 9), (10, 4), (6, 1) })
        {
            var step = MapSeasons.StepOf(month, day);
            var (one, many) = (Tiles(game.Assets, geometry), Tiles(game.Assets, geometry));
            one.UseMapTiles(sheets.Of(Map), step, game.Palette);
            many.UseMapTiles(files.Of(Map), step, game.Palette);
            for (var row = 4; row < Rows - 60; row += 24)
            {
                var (expected, drawn) = (Draw(game.Map, many, 8, row), Draw(game.Map, one, 8, row));
                Same(expected, drawn, $"{step}, row {row}");
                var window = Window(drawn, game.Palette, HdPack.Empty, sheets.Full, step).Argb;
                Assert.True(Window(expected, game.Palette, HdPack.Empty, files.Full, step).Argb.AsSpan().SequenceEqual(window), $"{step}, row {row}: the windows differ");
                // and the large pictures are there: a window without them is another
                Assert.False(Window(drawn, game.Palette, HdPack.Empty, [], step).Argb.AsSpan().SequenceEqual(window), $"{step}, row {row}: nothing is laid over");
            }
        }
    }

    /// <summary>
    /// The window holds the large pictures of one season of one land, as much as the check reckons: no whole sheet beside the tiles cut from
    /// it, and nothing of the season gone by or of a land the party has left.
    /// </summary>
    [Fact]
    public void OneSeasonsPicturesAreHeld()
    {
        if (Load() is not { } game)
        {
            return;
        }
        MapTileCheck.ReadPng = ModPictures.ReadImage;
        var mod = Folder(("PICS/MAPICONS.PIC.png", SheetOf(0, code => code != 3)), ("PICS/MAPICON2.PIC.png", SheetOf(1, _ => true)),
            ("PICS/MAPICONS.PIC.winter.png", SheetOf(0, code => code is 9 or 14, shade: 90)), ("PICS/MAPICON2.PIC.autumn.png", SheetOf(1, _ => true, shade: 60)),
            (NameOf(14, 5), Made(14, 5, scale: 8)), (NameOf(14, 5, "winter"), Made(14, 5, scale: 4)));
        var read = Read(mod, out _);
        var sets = Sets(mod);
        var pack = HdPack.Empty.WithLayer([.. sets.Full]);
        var renderer = new HdRenderer(pack);
        Assert.Equal(0, pack.MapTileBytes);
        foreach (var step in new[] { null, "winter", "autumn2", null, "winter" })
        {
            Show(sets.Of(Map), step);
            Assert.Equal(MapTileCheck.Bytes(read, step), pack.MapTileBytes);
            Assert.InRange(pack.MapTileBytes, 1, 4L * 2 * 512 * 384 + 4L * (128 * 96 + 64 * 48));
        }
        // home again, then back
        Show(null, "winter");
        Assert.Equal(0, pack.MapTileBytes);
        Show(sets.Of(Map), "winter");
        Assert.Equal(MapTileCheck.Bytes(read, "winter"), pack.MapTileBytes);

        // every tile there is, one beside the other, as one view of the map
        void Show(MapTileset? set, string? step)
        {
            var tiles = Tiles(game.Assets, TileGeometry.Original);
            tiles.UseMapTiles(set, step, game.Palette);
            var screen = new Screen();
            game.Palette.CopyTo(screen.Palette, 0);
            var items = Enumerable.Range(16, 31 * 16).Concat(Enumerable.Range(0, 16)).Select(i => (Picture: tiles.Tile(i / 16, i % 16), At: i))
                .Where(t => t.At >= 16 || tiles.Draws(0))
                .Select(t => new MapLayerItem(ScreenOwners.IdOf(t.Picture.AssetName, 16, 12), 30 + t.At % 16 * 16, 10 + t.At / 16 % 14 * 12, 16, 12)).ToList();
            screen.MapLayer = new MapLayer(Background, items, step, null) { Tiles = tiles.OfMapNow };
            renderer.Render(screen, new DisplayRectangle(0, 0, 640, 400));
        }
    }

    /// <summary>
    /// Through the nine steps of the year only the files a step shows are read, and only when it comes: a step without a file of its own is
    /// no change. A screenshot's own renderer shares the window's pictures, and holds none once it rests.
    /// </summary>
    [Fact]
    public void OnlyAStepWithFilesIsAChange()
    {
        if (Load() is not { } game)
        {
            return;
        }
        var mod = Folder(("PICS/MAPICONS.PIC.png", SheetOf(0, _ => true)), ("PICS/MAPICON2.PIC.png", SheetOf(1, _ => true)),
            ("PICS/MAPICONS.PIC.winter.png", SheetOf(0, _ => true, shade: 90)));
        var sets = Sets(mod);
        var pack = HdPack.Empty.WithLayer([.. sets.Full]);
        var tiles = Tiles(game.Assets, TileGeometry.Original);
        Assert.True(tiles.UseMapTiles(sets.Of(Map), null, game.Palette));
        var summer = tiles.OfMapNow!;
        RgbaImage Large(int code, string step) => pack.Find(MapIcons.OfMap(Map, code, 5, step))!;
        pack.KeepMapTiles(summer.Names);
        var (woods, road) = (Large(14, ""), Large(24, ""));
        foreach (var step in MapTileFiles.Steps.Where(s => s != "winter"))
        {
            Assert.False(tiles.UseMapTiles(sets.Of(Map), step, game.Palette));
            Assert.Same(summer, tiles.OfMapNow);
        }
        // the winter has the first sheet: the second one's pictures stay, and are not read again
        Assert.True(tiles.UseMapTiles(sets.Of(Map), "winter", game.Palette));
        var bytes = pack.MapTileBytes;
        pack.KeepMapTiles(tiles.OfMapNow!.Names);
        Assert.Same(road, Large(24, ""));
        Assert.NotSame(woods, Large(14, "winter"));
        Assert.Equal(bytes, pack.MapTileBytes);

        // the window and a screenshot, each with a renderer of its own over the same pack
        var screen = new Screen();
        game.Palette.CopyTo(screen.Palette, 0);
        var picture = tiles.Tile(14, 5);
        screen.MapLayer = new MapLayer(Background, [new MapLayerItem(ScreenOwners.IdOf(picture.AssetName, 16, 12), 40, 40, 16, 12)], "winter", null) { Tiles = tiles.OfMapNow };
        var (window, shot) = (new HdRenderer(pack), new HdRenderer(pack));
        window.Render(screen, new DisplayRectangle(0, 0, 640, 400));
        var shown = Large(14, "winter");
        shot.Render(screen, new DisplayRectangle(0, 0, 1280, 800));
        Assert.Same(shown, Large(14, "winter"));
        Assert.Equal(bytes, pack.MapTileBytes);
        shot.Rest();
        Assert.Same(shown, Large(14, "winter"));
    }

    /// <summary>
    /// A picture pack's folder put into the map as it is gives the land the pack gives, in the window, in summer and in winter.
    /// </summary>
    [Theory]
    [MemberData(nameof(Sizes))]
    public void APacksFolderGivesTheSameLand(bool bigger)
    {
        if (Load() is not { } game)
        {
            return;
        }
        var geometry = bigger ? Bigger : TileGeometry.Original;
        var made = Enumerable.Range(1, 28).SelectMany(code => Enumerable.Range(0, 16).Where(mask => (code + mask) % 3 != 0)
                .Select(mask => (NameOf(code, mask), Made(code, mask, 3))))
            .Concat(Enumerable.Range(0, 16).Select(mask => (NameOf(14, mask, "winter"), Made(14, mask, 3, shade: 100)))).ToArray();
        var mod = Folder(made);
        var folder = Path.Combine(mod, "world", "northland", "tiles");
        File.WriteAllText(Path.Combine(folder, "pack.json"), """{ "name": "Drawn by a tester", "map": { "seasons": "files" } }""");
        var pack = HdPack.Load(folder);
        Assert.Empty(pack.Problems);
        var sets = Sets(mod);
        foreach (var (step, palette) in new[] { (null, game.Palette), ("winter", game.Winter) })
        {
            var asPack = Draw(game.Map, Tiles(game.Assets, geometry));
            var tiles = Tiles(game.Assets, geometry);
            tiles.UseMapTiles(sets.Of(Map), step, game.Palette);
            var asTiles = Draw(game.Map, tiles);
            var (expected, seen) = (Window(asPack, palette, pack, [], step), Window(asTiles, palette, HdPack.Empty, sets.Full));
            Assert.True(expected.Argb.AsSpan().SequenceEqual(seen.Argb), $"{geometry}, {step ?? "summer"}");
            Save(seen, $"tileset-{(bigger ? "32x24" : "16x12")}-{step ?? "summer"}");
        }
    }

    /// <summary>
    /// With a picture pack on, the map's own tiles are seen where there are some, and the pack's where there are none; the pack may name one
    /// of them.
    /// </summary>
    [Theory]
    [MemberData(nameof(Sizes))]
    public void TheMapsTilesComeBeforeAPacks(bool bigger)
    {
        if (Load() is not { } game)
        {
            return;
        }
        var geometry = bigger ? Bigger : TileGeometry.Original;
        const uint OfPack = 0xFF11EE22, ByName = 0xFFEE11CC;
        static RgbaImage Solid(uint argb) => new(32, 24, [.. Enumerable.Repeat(argb, 32 * 24)]);
        var packFolder = TempCopies.Create("darklands-tiles-pack-");
        // the pack without the kinds the map has: what the land must look like, since a pack's picture of those must not matter
        var withoutThem = TempCopies.Create("darklands-tiles-pack-");
        void Pack(string file, uint argb, string? into = null)
        {
            var path = Path.Combine(into ?? packFolder, file);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            PngCodec.Write(Solid(argb), path);
        }
        for (var i = 16; i < 512; i++)
        {
            Pack(NameOf(i / 16, i % 16), OfPack);
            if (i >= 256)
            {
                Pack(NameOf(i / 16, i % 16), OfPack, withoutThem);
            }
        }
        // the map draws the kinds up to 15; the pack all of them
        var sets = Sets(Folder([.. Enumerable.Range(16, 240).Select(i => (NameOf(i / 16, i % 16), Made(i / 16, i % 16)))]));
        var tiles = Tiles(game.Assets, geometry);
        tiles.UseMapTiles(sets.Of(Map), null, game.Palette);
        foreach (var full in new[] { false, true })
        {
            // "Matched": the map's own in the 320x200 picture's colours; "Full": as they were drawn
            HashSet<uint> matched = [.. game.Palette.Select(c => c | 0xFF000000)];
            var (seen, asDrawn) = (false, false);
            for (var row = 4; row < Rows - 60; row += 24)
            {
                var drawn = Draw(game.Map, tiles, 8, row);
                var window = Window(drawn, game.Palette, HdPack.Load(packFolder), full ? sets.Full : []);
                seen |= drawn.Owners.Any(MapIcons.IsOfMap);
                Assert.Equal(Window(drawn, game.Palette, HdPack.Load(withoutThem), full ? sets.Full : []).Argb, window.Argb);
                Assert.Contains(OfPack, window.Argb);
                asDrawn |= drawn.Items.Where(i => MapIcons.IsOfMap(i.Owner)).Select(i => i.Owner).Distinct()
                    .Any(o => !matched.Contains(Made(CodeOf(o), MaskOf(o)).Argb[40]) && window.Argb.Contains(Made(CodeOf(o), MaskOf(o)).Argb[40]));
                if (row == 4)
                {
                    Save(window, $"tileset-with-a-pack-{(full ? "full" : "matched")}-{(bigger ? "32x24" : "16x12")}");
                }
            }
            Assert.True(seen);
            Assert.Equal(full, asDrawn);
        }
        // by its whole name the pack can replace even the map's
        var view = Enumerable.Range(0, 4).Select(i => Draw(game.Map, tiles, 8, 4 + 24 * i)).First(d => d.Owners.Any(MapIcons.IsOfMap));
        var some = view.Names.Where(n => n.StartsWith("map:tiles:", StringComparison.Ordinal)).Order(StringComparer.Ordinal).ToList();
        foreach (var name in some)
        {
            Pack(HdPack.Key(name).Replace(':', '_') + ".png", ByName);
        }
        Assert.Contains(ByName, Window(view, game.Palette, HdPack.Load(packFolder), sets.Full).Argb);

        static int CodeOf(int owner) => Number(owner, '#', 'c') + (ScreenOwners.NameOf(owner)!.Contains("MAPICON2", StringComparison.Ordinal) ? 16 : 0);
        static int MaskOf(int owner) => Number(owner, 'c', '\0');
        static int Number(int owner, char after, char until)
        {
            var name = ScreenOwners.NameOf(owner)!;
            name = name[(name.LastIndexOf('#') + 1)..];
            var from = after == '#' ? 1 : name.IndexOf(after, StringComparison.Ordinal) + 1;
            return int.Parse(until == '\0' ? name[from..] : name[from..name.IndexOf(until, StringComparison.Ordinal)], System.Globalization.CultureInfo.InvariantCulture);
        }
    }

    /// <summary>
    /// The seasons of a pack and of the map are each their own: the map's files keep their colours when the pack's pictures turn with the
    /// game's, and tiles that turn do so whatever the pack does.
    /// </summary>
    [Fact]
    public void ThePacksSeasonsAndTheMapsAreEachTheirOwn()
    {
        if (Load() is not { } game)
        {
            return;
        }
        // the colour of the game's that winter changes most, and tiles all of it
        var turning = Enumerable.Range(1, 255).MaxBy(i => Far(game.Palette[i], game.Winter[i]));
        Assert.True(Far(game.Palette[turning], game.Winter[turning]) > 60);
        var color = game.Palette[turning] | 0xFF000000;
        var solid = new RgbaImage(32, 24, [.. Enumerable.Repeat(color, 32 * 24)]);
        (string, RgbaImage)[] files = [.. Enumerable.Range(16, 432).Select(i => (NameOf(i / 16, i % 16), solid))];
        var (byFiles, byPalette) = (Folder(files), Folder(files));
        File.WriteAllText(Path.Combine(byPalette, "world", "northland", "tiles", "pack.json"), """{ "map": { "seasons": "palette" } }""");
        foreach (var (mod, turns) in new[] { (byFiles, false), (byPalette, true) })
        {
            var sets = Sets(mod);
            var set = sets.Of(Map)!;
            Assert.Equal(turns, set.FollowsPalette);
            var tiles = Tiles(game.Assets, TileGeometry.Original);
            tiles.UseMapTiles(set, "winter", game.Palette);
            // (neither has files for a season: a step of the year is no other picture)
            Assert.False(tiles.UseMapTiles(set, "spring", game.Palette));
            var drawn = Draw(game.Map, tiles);
            foreach (var own in new[] { null, game.Palette })
            {
                foreach (var full in new[] { false, true })
                {
                    var window = Window(drawn, game.Winter, HdPack.Empty, full ? sets.Full : [], "winter", own, turns ? game.Palette : null);
                    var at = Array.FindIndex(drawn.Owners, o => MapIcons.IsOfMap(o));
                    var seen = window.Argb[2 * (at / 320) * window.Width + 2 * (at % 320)];
                    Assert.True(turns == Far(seen, game.Winter[turning]) < Far(seen, color), $"turns {turns}, pack turns {own is not null}, full {full}: {seen:X8}");
                }
            }
        }

        static int Far(uint a, uint b) => new[] { 0, 8, 16 }.Sum(s => Math.Abs((int)(a >> s & 0xFF) - (int)(b >> s & 0xFF)));
    }

    /// <summary>
    /// The party's rectangle is drawn from the same tiles as the land: as it walks, only its figure differs from the land drawn whole.
    /// </summary>
    [Fact]
    public void ThePartyWalksOnTheSameLand()
    {
        if (Load() is not { } game)
        {
            return;
        }
        var tiles = Tiles(game.Assets, TileGeometry.Original);
        tiles.UseMapTiles(Sets(Folder([.. Enumerable.Range(0, 448).Select(i => (NameOf(i / 16, i % 16), Made(i / 16, i % 16)))])).Of(Map), null, game.Palette);
        var page = new OverlandPage { LandGoesOn = true };
        game.Map.Rows.Open(30);
        page.DrawMap(game.Map, tiles, 10, 30, 1, Background, null, null);
        var land = (byte[])page.Screen.Pixels.Clone();
        for (var step = 0; step < 60; step++)
        {
            page.DrawParty(tiles, 31, 0x30 + 3 * step, 0x20 + 2 * step, step % 9, step % 8, Background);
            for (var i = 0; i < land.Length; i++)
            {
                if (i / Screen.Width >= 16 && ScreenOwners.NameOf(page.Screen.Owners[i])?.StartsWith(MapIcons.PartySheet, StringComparison.Ordinal) != true)
                {
                    Assert.True(land[i] == page.Screen.Pixels[i], $"step {step}: the pixel {i % Screen.Width},{i / Screen.Width} differs");
                }
            }
            page.DrawCells(game.Map, tiles, 10, 30, 1, Background, null, null);
        }
    }

    /// <summary>A file that is there but cannot be read is told once, and the game's own tile is drawn.</summary>
    [Fact]
    public void ABrokenFileGivesTheGamesTile()
    {
        if (Load() is not { } game)
        {
            return;
        }
        var mod = Folder((NameOf(14, 5), Made(14, 5)), (NameOf(14, 6), Made(14, 6)));
        var file = Path.Combine(mod, "world", "northland", "tiles", NameOf(14, 5));
        File.WriteAllBytes(file, File.ReadAllBytes(file)[..40]);
        var told = new List<string>();
        var sets = Sets(mod, told.Add);
        foreach (var geometry in new[] { TileGeometry.Original, Bigger })
        {
            var tiles = Tiles(game.Assets, geometry);
            tiles.UseMapTiles(sets.Of(Map), null, game.Palette);
            Assert.Equal(@"PICS\MAPICONS.PIC#r14c5", tiles.Tile(14, 5).AssetName);
            Assert.True(MapIcons.IsOfMap(ScreenOwners.IdOf(tiles.Tile(14, 6).AssetName)));
        }
        Assert.Contains("the game's own is drawn", Assert.Single(told), StringComparison.Ordinal);
    }
}
