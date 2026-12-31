using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.VisualTree;
using Darklands.Content;
using Darklands.Content.Maps;
using Darklands.Platform;
using Darklands.Presentation;
using Darklands.Presentation.Graphics;
using Darklands.Rendering;
using Darklands.Simulation.Overland;
using Darklands.Workshop.Maps;
using Darklands.Workshop.RecordsPage;
using Darklands.Workshop.Shell;
using static Darklands.Workshop.Tests.MapsPageStoryTests;
using static Darklands.Workshop.Tests.MapsPageTests;
using PageCanvas = Darklands.Presentation.Graphics.Canvas;
using PageScreen = Darklands.Platform.Screen;

namespace Darklands.Workshop.Tests;

/// <summary>
/// The page of a map's tiles: the sample lands show every picture, and what is dropped in or taken out is held, undone, written and put aside
/// without a byte lost. The lands and every tile are made up for the tests.
/// </summary>
[Collection(WorkshopWindowTests.Collection)]
public sealed class MapTilesPageTests
{
    private const string Map = "northland";
    private const string Woods = "PICS/MAPICONS.PIC#r14c15.png";

    private static string TilesOf(RecordsProject project) => Path.Combine(project.Folder, "world", Map, "tiles");

    private static byte[] OnDisk(RecordsProject project, string name) => File.ReadAllBytes(Path.Combine(TilesOf(project), name));

    // a made-up tile: a diamond of one colour with some grain, see-through round it
    internal static string Tile(string folder, string name, uint colour, int scale = 4)
    {
        var (width, height) = (16 * scale, 12 * scale);
        var pixels = new uint[width * height];
        for (var i = 0; i < pixels.Length; i++)
        {
            pixels[i] = Painted((i % width + 0.5) / width, (i / width + 0.5) / height, colour, i);
        }
        Directory.CreateDirectory(folder);
        var file = Path.Combine(folder, name);
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        PngCodec.Write(new RgbaImage(width, height, pixels), file);
        return file;
    }

    private static uint Painted(double x, double y, uint colour, int seed) =>
        Math.Abs(x - 0.5) * 2 + Math.Abs(y - 0.5) * 3 <= 1.15 ? 0xFF000000u | colour + (uint)(seed * 48271 >> 4 & 0x0F0F0F) : 0;

    // a whole sheet, each row of another colour
    internal static string Sheet(string folder, string name, int scale = 1)
    {
        var (width, height) = (256 * scale, 192 * scale);
        var pixels = new uint[width * height];
        for (var i = 0; i < pixels.Length; i++)
        {
            var (x, y) = (i % width, i / width);
            pixels[i] = Painted((x % (16 * scale) + 0.5) / (16 * scale), (y % (12 * scale) + 0.5) / (12 * scale), 0x304010u + (uint)(y / (12 * scale)) * 0x080A06u, i);
        }
        Directory.CreateDirectory(folder);
        var file = Path.Combine(folder, name);
        PngCodec.Write(new RgbaImage(width, height, pixels), file);
        return file;
    }

    private static async Task<(MapsPage Page, TilesPanel Tiles)> Open(ModShell shell, string author)
    {
        var (page, _, _) = await WithMap(shell, author);
        shell.Save();
        page.OpenTiles();
        Settle();
        page.Tiles!.Choose(14);
        return (page, page.Tiles);
    }

    /// <summary>On the small land of every kind each of its sixteen pictures stands, and of the places every icon.</summary>
    [Fact]
    public void TheSampleLandsHaveEveryPicture()
    {
        foreach (var kind in TileKind.All)
        {
            var land = SampleLand.Of(kind.Code);
            var seen = Enumerable.Range(0, SampleLand.Columns * SampleLand.Rows).Select(i => land.Picture(i % SampleLand.Columns, i / SampleLand.Columns))
                .Where(p => p.Code == kind.Code).Select(p => p.Mask).Distinct().Order();
            Assert.Equal(kind.Masks, seen);
            Assert.Equal(kind.Masks.Count, kind.Masks.Select(kind.MaskWords).Distinct().Count());
        }
        Assert.Equal(TileKind.All.Count, TileKind.All.Select(k => k.Code).Distinct().Count());
    }

    /// <summary>The middle of each square's picture is that square.</summary>
    [Fact]
    public void APointOfTheSampleIsItsSquare()
    {
        for (var row = 0; row < SampleLand.Rows; row++)
        {
            for (var column = 0; column < SampleLand.Columns; column++)
            {
                var (x, y) = TileLook.At(column, row);
                Assert.Equal((column, row), TileLook.SquareAt(x + TileLook.Width / 2.0, y + TileLook.Height / 2.0));
            }
        }
        Assert.Null(TileLook.SquareAt(-10, -10));
    }

    /// <summary>
    /// A picture larger than the page shows it has the nearest of its points there, as in the game's window, not a mixture of several.
    /// </summary>
    [Fact]
    public Task ALargePictureIsScaledAsTheGameDoes() => OnNewMod("dl-tiles-large", async (shell, _, author) =>
    {
        var (page, tiles) = await Open(shell, author);
        var file = Tile(author, "large.png", 0x205020, scale: 8);
        Assert.Null(tiles.Bring(file, 15));
        var picture = PngCodec.Read(file);
        Assert.Equal((2 * TileLook.Width, 2 * TileLook.Height), (picture.Width, picture.Height));
        var shown = TileLook.Of(page.Project.Game.Files, $"{page.Project.Id}:{Map}", page.Map!.Tiles, "", small: false)!.Tile(MapTerrain.CodeOf('t'), 15);
        Assert.Equal(Enumerable.Range(0, shown.Length).Select(i => picture.Argb[i / TileLook.Width * 2 * picture.Width + i % TileLook.Width * 2]), shown);
    });

    /// <summary>
    /// A picture dropped on one of the sixteen: held, seen, undone and made again, and written byte for byte only by the Save; an Undo after
    /// it writes back what was there.
    /// </summary>
    [Fact]
    public Task APictureIsBroughtInAndTakenOut() => OnNewMod("dl-tiles-one", async (shell, _, author) =>
    {
        var (page, tiles) = await Open(shell, author);
        var project = page.Project;
        var world = Path.Combine(project.Folder, "world", Map, "world.json");
        var without = File.ReadAllText(world);
        Assert.False(project.Dirty);
        var (first, second) = (Tile(author, "a wood.png", 0x205020), Tile(author, "another.png", 0x803010));
        var bytes = (First: File.ReadAllBytes(first), Second: File.ReadAllBytes(second));

        Assert.Null(tiles.Bring(first, 15));
        Assert.True(project.Dirty);
        Assert.False(Directory.Exists(TilesOf(project)));
        Assert.Single(page.Map!.Tiles!.Singles);
        Assert.Contains("\"tiles\": \"tiles\"", project.MapTexts()[$"world/{Map}/world.json"], StringComparison.Ordinal);
        // the file dropped may go: what is held is a copy
        File.Delete(first);
        shell.Save();
        Assert.Equal(bytes.First, OnDisk(project, Woods));
        Assert.False(project.Dirty);
        await Walked(page);
        Assert.NotNull(page.Tiles);

        // another in its place; the first one goes to the put-aside folder
        Assert.Null(tiles.Bring(second, 15));
        Assert.Equal(bytes.First, OnDisk(project, Woods));
        shell.Save();
        Assert.Equal(bytes.Second, OnDisk(project, Woods));
        Assert.Contains("no longer on the map", project.MapsOutWords.Count > 0 ? string.Join(' ', project.MapsOutWords) : "", StringComparison.Ordinal);

        shell.Undo();
        Assert.True(project.Dirty);
        shell.Save();
        Assert.Equal(bytes.First, OnDisk(project, Woods));
        shell.Undo();
        Assert.Null(page.Map!.Tiles);
        shell.Save();
        Assert.False(Directory.Exists(TilesOf(project)));
        Assert.Equal(without, File.ReadAllText(world));
        shell.Redo();
        shell.Redo();
        shell.Save();
        Assert.Equal(bytes.Second, OnDisk(project, Woods));

        // the last one taken out takes the folder and its name with it
        Assert.Null(page.Tiles!.TakeOut(15));
        shell.Save();
        Assert.False(Directory.Exists(TilesOf(project)));
        Assert.Equal(without, File.ReadAllText(world));
        Assert.False(project.Dirty);
    });

    /// <summary>
    /// A picture changed in another program is seen, and no Undo writes the one before it back; what was changed here stays.
    /// </summary>
    [Fact]
    public Task AFileChangedElsewhereIsTheOneHeld() => OnNewMod("dl-tiles-elsewhere", async (shell, _, author) =>
    {
        var (page, tiles) = await Open(shell, author);
        var project = page.Project;
        Assert.Null(tiles.Bring(Tile(author, "one.png", 0x205020), 15));
        shell.Save();
        var painted = Tile(author, "painted.png", 0x0040A0, scale: 5);
        File.Copy(painted, Path.Combine(TilesOf(project), Woods), overwrite: true);
        page.Refresh();
        Assert.False(project.Dirty);
        Assert.Null(page.Tiles!.Bring(Tile(author, "two.png", 0x909010), 7));
        shell.Undo();
        Assert.False(project.Dirty);
        shell.Save();
        Assert.Equal(File.ReadAllBytes(painted), OnDisk(project, Woods));

        // changed here and there: what is here is written, the other is put aside
        var here = Tile(author, "here.png", 0x707070);
        Assert.Null(page.Tiles!.Bring(here, 15));
        var there = Tile(author, "there.png", 0xA00000, scale: 6);
        File.Copy(there, Path.Combine(TilesOf(project), Woods), overwrite: true);
        page.Refresh();
        Assert.True(project.Dirty);
        shell.Save();
        Assert.Equal(File.ReadAllBytes(here), OnDisk(project, Woods));
        Assert.Contains(Directory.GetFiles(PutAsideCopy.Root, "*.png", SearchOption.AllDirectories), f => File.ReadAllBytes(f).AsSpan().SequenceEqual(File.ReadAllBytes(there)));
    });

    /// <summary>
    /// What a file is: by its name, by where it was dropped, or by its size; the season shown is meant unless the name says another; a
    /// picture with the lines of the sheet to draw on is refused.
    /// </summary>
    [Fact]
    public Task AFileIsKnownByItsNameItsPlaceOrItsSize() => OnNewMod("dl-tiles-names", async (shell, _, author) =>
    {
        var (page, tiles) = await Open(shell, author);
        IEnumerable<string> Held() => page.Map!.Tiles is not { } files ? [] : files.Singles.Values.Concat(files.Sheets.Values).Select(files.NameOf).Order(StringComparer.Ordinal);

        Assert.Contains("Drop it on the one of the sixteen", tiles.Bring(Tile(author, "some.png", 0x205020), null)!, StringComparison.Ordinal);
        Assert.Null(tiles.Bring(Tile(author, "mapicon2.pic#r8c3.winter.png", 0x808080), 15));
        Assert.Equal(["PICS/MAPICON2.PIC#r8c3.winter.png"], Held());
        tiles.ShowSeason("winter");
        Assert.Null(tiles.Bring(Tile(author, "some.png", 0xE0E0E0), 4));
        Assert.Contains("PICS/MAPICONS.PIC#r14c4.winter.png", Held());
        tiles.ShowSeason("");
        Assert.Null(tiles.Bring(Sheet(author, "all my land.png", scale: 2), null));
        Assert.Contains("PICS/MAPICONS.PIC.png", Held());
        tiles.Choose(24);
        Assert.Null(tiles.Bring(Sheet(author, "all my land.png"), null));
        Assert.Contains("PICS/MAPICON2.PIC.png", Held());
        Assert.Null(tiles.TakeOut(null));
        Assert.DoesNotContain("PICS/MAPICON2.PIC.png", Held());

        var before = Held().ToList();
        Assert.Null(tiles.SaveSheet(Path.Combine(author, "to draw on.png")));
        Assert.Contains("still has the lines", tiles.Bring(Path.Combine(author, "to draw on.png"), null)!, StringComparison.Ordinal);
        File.WriteAllText(Path.Combine(author, "broken.png"), "no picture");
        Assert.Contains("cannot be read", tiles.Bring(Path.Combine(author, "broken.png"), 3)!, StringComparison.Ordinal);
        Assert.Contains("is no PNG", tiles.Bring(Path.Combine(author, "northland", "world.json"), 3)!, StringComparison.Ordinal);
        Assert.Equal(before, Held());
    });

    /// <summary>
    /// The folder of a picture pack: the land's pictures are copied by the names the game reads, also those its pack.json names, and with
    /// them how they follow the seasons; the rest of the pack is not.
    /// </summary>
    [Fact]
    public Task APacksFolderIsTaken() => OnNewMod("dl-tiles-pack", async (shell, _, author) =>
    {
        var (page, tiles) = await Open(shell, author);
        var pack = Path.Combine(author, "my pack");
        Tile(pack, "PICS/MAPICONS.PIC#r9c0.png", 0x506020);
        Tile(pack, "PICS/CHARICON.PIC#r0c0.png", 0x506020);
        var named = Tile(pack, "drawn/woods.png", 0x104010);
        File.WriteAllText(Path.Combine(pack, "pack.json"), """{ "assets": { "PICS\\MAPICONS.PIC#r14c15": "drawn/woods.png" }, "map": { "seasons": "palette" } }""");
        Assert.Null(tiles.Bring(pack, null));
        Assert.True(page.Map!.Tiles!.FollowsPalette);
        shell.Save();
        var files = Directory.GetFiles(TilesOf(page.Project), "*", SearchOption.AllDirectories).Select(f => Path.GetRelativePath(TilesOf(page.Project), f).Replace('\\', '/'));
        Assert.Equal(["PICS/MAPICONS.PIC#r14c15.png", "PICS/MAPICONS.PIC#r9c0.png", "pack.json"], files.Order(StringComparer.Ordinal));
        Assert.Equal(File.ReadAllBytes(named), OnDisk(page.Project, Woods));
    });

    /// <summary>
    /// A map whose tiles were changed and not saved, taken out, saved, and brought back: its tiles are those it had when it went, and the
    /// Undo before that leads to those before. Brought into another mod, a map comes with its tiles.
    /// </summary>
    [Fact]
    public Task AMapTakenOutKeepsItsTiles() => OnNewMod("dl-tiles-out", async (shell, _, author) =>
    {
        var (page, tiles) = await Open(shell, author);
        var project = page.Project;
        var (one, two) = (Tile(author, "one.png", 0x205020), Tile(author, "two.png", 0x903030));
        Assert.Null(tiles.Bring(one, 15));
        shell.Save();
        Assert.Null(tiles.Bring(two, 15));
        page.CloseTiles();
        Assert.Null(project.TakeOutMap(Map));
        shell.Save();
        Assert.False(Directory.Exists(Path.Combine(project.Folder, "world", Map)));
        shell.Undo();
        shell.Save();
        Assert.Equal(File.ReadAllBytes(two), OnDisk(project, Woods));
        shell.Undo();
        shell.Save();
        Assert.Equal(File.ReadAllBytes(one), OnDisk(project, Woods));

        var source = MapSource.Of(project, Path.Combine(project.Folder, "world", Map, "world.json"));
        Assert.Equal("tiles", source.Tiles);
        Assert.DoesNotContain("tiles", source.Others);
    });

    /// <summary>
    /// What the last handler puts aside has the tiles not saved yet, and those taken out: taken back, they are held as they were.
    /// </summary>
    [Fact]
    public Task WhatIsPutAsideHasTheTiles() => OnNewMod("dl-tiles-aside", async (shell, _, author) =>
    {
        var (page, tiles) = await Open(shell, author);
        var project = page.Project;
        Assert.Null(tiles.Bring(Tile(author, "one.png", 0x205020), 15));
        Assert.Null(tiles.Bring(Tile(author, "two.png", 0x205020), 3));
        shell.Save();
        var here = Tile(author, "here.png", 0x707070);
        Assert.Null(tiles.Bring(here, 15));
        Assert.Null(tiles.TakeOut(3));
        var aside = Path.Combine(author, "aside", project.Id);
        project.PutAside(aside, aside + "-read");

        var again = RecordsProject.Open(project.Folder, project.Game);
        Assert.True(again.TakeBack(aside, aside + "-read").Any);
        Assert.Equal((14, 15, ""), Assert.Single(again.Maps.Single().Tiles!.Singles).Key);
        again.Save();
        Assert.Equal(File.ReadAllBytes(here), OnDisk(project, Woods));
        Assert.Single(Directory.GetFiles(TilesOf(project), "*", SearchOption.AllDirectories));
        again.Undo();
        Assert.Equal(2, again.Maps.Single().Tiles!.Singles.Count);
    });

    /// <summary>
    /// Several files dropped together are one step, each what its name says; when one of them is not to be used, none is taken. The tiles
    /// changed here are written again when the map's folder is gone, and they are in the mod packed to be shared.
    /// </summary>
    [Fact]
    public Task SeveralFilesAreOneStep() => OnNewMod("dl-tiles-many", async (shell, _, author) =>
    {
        var (page, tiles) = await Open(shell, author);
        var project = page.Project;
        var (one, two) = (Tile(author, "MAPICONS.PIC#r14c15.png", 0x205020), Tile(author, "MAPICONS.PIC#r14c3.png", 0x306020));
        Assert.StartsWith("None of the 3 files was taken.", tiles.BringAll([one, two, Tile(author, "some.png", 0x205020)]), StringComparison.Ordinal);
        Assert.Contains("two of them are the same picture", tiles.BringAll([one, Tile(Path.Combine(author, "b"), "MAPICONS.PIC#r14c15.png", 0x900000)])!,
            StringComparison.Ordinal);
        Assert.Null(page.Map!.Tiles);
        Assert.Null(tiles.BringAll([one, two]));
        Assert.Equal(2, page.Map!.Tiles!.Singles.Count);
        shell.Undo();
        Assert.Null(page.Map!.Tiles);
        shell.Redo();
        shell.Save();

        Directory.Delete(Path.Combine(project.Folder, "world", Map), recursive: true);
        shell.Save();
        Assert.True(File.Exists(Path.Combine(project.Folder, "world", Map, "world.json")));
        Assert.Equal(File.ReadAllBytes(one), OnDisk(project, Woods));
        Assert.Equal(File.ReadAllBytes(two), OnDisk(project, "PICS/MAPICONS.PIC#r14c3.png"));

        var (zip, findings) = project.Pack(Path.Combine(author, "packed"));
        Assert.Empty(findings);
        using var archive = System.IO.Compression.ZipFile.OpenRead(zip!);
        Assert.Contains(archive.Entries, e => e.FullName.EndsWith($"world/{Map}/tiles/{Woods}", StringComparison.Ordinal));
    });

    /// <summary>A map brought into another mod comes with the folder of its tiles, to the last byte.</summary>
    [Fact]
    public Task AMapComesWithItsTiles() => OnNewMod("dl-tiles-bring", async (shell, _, author) =>
    {
        var land = MadeUpLand.Of(120, 220, 6, 12);
        var file = land.Write(Path.Combine(author, "northland"), land.World(homeCity: Harbour)
            .Replace("\"map\":", "\"tiles\": \"my tiles\", \"map\":", StringComparison.Ordinal));
        var tile = Tile(Path.Combine(author, "northland", "my tiles"), Woods, 0x205020);
        File.WriteAllText(Path.Combine(author, "northland", "notes.txt"), "mine");
        var page = await BringIn(shell, file);
        Assert.Single(page.Map!.Tiles!.Singles);
        var here = Path.Combine(page.Project.Folder, "world", Map);
        Assert.Equal(File.ReadAllBytes(tile), File.ReadAllBytes(Path.Combine(here, "my tiles", Woods)));
        Assert.False(File.Exists(Path.Combine(here, "notes.txt")));
        // another tile goes into the same folder
        page.OpenTiles();
        Assert.Null(page.Tiles!.Bring(Tile(author, "MAPICONS.PIC#r9c0.png", 0x606020), null));
        shell.Save();
        Assert.True(File.Exists(Path.Combine(here, "my tiles", "PICS", "MAPICONS.PIC#r9c0.png")));
    });

    /// <summary>What the check says of a tile stands on the page and among the problems, once each; and the tiles close with Esc.</summary>
    [Fact]
    public Task TheChecksWordsStandAtTheTiles() => OnNewMod("dl-tiles-check", async (shell, window, author) =>
    {
        var (page, tiles) = await Open(shell, author);
        // a sheet with nothing clear on it, which only the picture itself tells
        var full = Path.Combine(author, "MAPICONS.PIC.png");
        PngCodec.Write(new RgbaImage(256, 192, [.. Enumerable.Repeat(0xFF336633u, 256 * 192)]), full);
        Assert.Null(tiles.Bring(full, null));
        await Walked(page);
        const string words = "no place on the sheet is clear";
        Assert.Single(page.Findings, f => f.Topic == MapTopic.Tiles && f.Words.Contains(words, StringComparison.Ordinal));
        Assert.Single(page.Tiles!.GetVisualDescendants().OfType<TextBlock>(), t => t.Text?.Contains(words, StringComparison.Ordinal) == true);
        shell.Save();
        Assert.DoesNotContain(shell.Check(), f => f.Message.Contains(words, StringComparison.Ordinal));
        Assert.Single(page.Project.MapWarnings(), f => f.Message.Contains(words, StringComparison.Ordinal));
        shell.Show(ShellPart.MapsKey);
        Settle();
        page = shell.Maps!;
        page.OpenTiles();
        Settle();
        page.Tiles!.Pictures[3].Focus();
        window.KeyPressQwerty(Avalonia.Input.PhysicalKey.Escape, Avalonia.Input.RawInputModifiers.None);
        Settle();
        Assert.Null(page.Tiles);
    });

    /// <summary>The land close up is drawn with the map's own tiles, and as before once they are taken out.</summary>
    [Fact]
    public Task TheLandIsDrawnWithThem() => OnNewMod("dl-tiles-land", async (shell, _, author) =>
    {
        var (page, tiles) = await Open(shell, author);
        page.CloseTiles();
        uint[] Pixels() => [.. Enumerable.Range(0, 6).SelectMany(row => page.View!.Tiles!.PixelsOf(1, row))];
        var plain = Pixels();
        page.OpenTiles();
        Assert.Null(page.Tiles!.Bring(Sheet(author, "MAPICONS.PIC.png"), null));
        Assert.NotEqual(plain, Pixels());
        shell.Undo();
        Assert.Equal(plain, Pixels());
        Assert.NotNull(page.Tiles);
    });

    /// <summary>
    /// What a Save takes away when a map goes out of the mod before its changed tiles were saved: the picture that was replaced, the one that
    /// was taken out, and the one another program wrote after the map was taken out are all in the put-aside folder.
    /// </summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task AMapTakenOutLosesNoSavedTile(bool elsewhere) => OnNewMod("dl-tiles-out-unsaved", async (shell, _, author) =>
    {
        var (page, tiles) = await Open(shell, author);
        var project = page.Project;
        var seed = elsewhere ? 0x11u : 0u;
        var (one, three, two) = (Tile(author, "one.png", 0x215020 + seed), Tile(author, "three.png", 0x3130A0 + seed), Tile(author, "two.png", 0x913030 + seed));
        var (first, taken, held) = (File.ReadAllBytes(one), File.ReadAllBytes(three), File.ReadAllBytes(two));
        Assert.Null(tiles.Bring(one, 15));
        Assert.Null(page.Tiles!.Bring(three, 3));
        shell.Save();
        Assert.Null(page.Tiles!.Bring(two, 15));
        Assert.Null(page.Tiles!.TakeOut(3));
        page.CloseTiles();
        Assert.Null(project.TakeOutMap(Map));
        if (elsewhere)
        {
            first = File.ReadAllBytes(Tile(author, "theirs.png", 0x112233, 5));
            File.WriteAllBytes(Path.Combine(TilesOf(project), Woods), first);
        }
        shell.Save();
        Assert.False(Directory.Exists(Path.Combine(project.Folder, "world", Map)));
        Assert.All([first, taken, held], picture => Assert.True(IsPutAside(picture)));
        Assert.Contains("no longer on the map", string.Join(' ', project.MapsOutWords), StringComparison.Ordinal);
        // back in the mod, the map has what was held
        shell.Undo();
        shell.Save();
        Assert.Equal(held, OnDisk(project, Woods));
        Assert.False(File.Exists(Path.Combine(TilesOf(project), "PICS/MAPICONS.PIC#r14c3.png")));
    });

    private static bool IsPutAside(byte[] picture) =>
        Directory.GetFiles(PutAsideCopy.Root, "*.png", SearchOption.AllDirectories).Any(f => File.ReadAllBytes(f).AsSpan().SequenceEqual(picture));

    /// <summary>The same picture on several of the sixteen is a file for each, before the Save as after it.</summary>
    [Fact]
    public Task OnePictureMayStandInTwoPlaces() => OnNewMod("dl-tiles-same", async (shell, _, author) =>
    {
        var (page, tiles) = await Open(shell, author);
        var (wood, other) = (Tile(author, "wood.png", 0x205020), Tile(author, "other.png", 0x905020));
        Assert.All([0, 1, 2], mask => Assert.Null(page.Tiles!.Bring(wood, mask)));
        Assert.Null(page.Tiles!.Bring(other, 1));
        Assert.Null(page.Tiles!.TakeOut(2));
        Assert.Null(page.Tiles!.Bring(wood, 3));
        var files = page.Map!.Tiles!;
        Assert.Equal([(14, 0, ""), (14, 1, ""), (14, 3, "")], files.Singles.Keys.Order());
        Assert.All(files.Singles, s => Assert.Equal($"PICS/MAPICONS.PIC#r14c{s.Key.Mask}.png", files.NameOf(s.Value)));
        shell.Save();
        Assert.Equal(File.ReadAllBytes(wood), OnDisk(page.Project, "PICS/MAPICONS.PIC#r14c3.png"));
        Assert.Equal(File.ReadAllBytes(other), OnDisk(page.Project, "PICS/MAPICONS.PIC#r14c1.png"));
        Assert.Null(page.Tiles!.Bring(wood, 1));
        Assert.Null(page.Tiles!.TakeOutKind());
        Assert.Null(page.Map!.Tiles);
    });

    /// <summary>
    /// A file whose name says which tile it is, but no season, is for the season shown, a whole sheet as well, and the words say so; the
    /// folder of a pack keeps its own.
    /// </summary>
    [Fact]
    public Task ANamedFileIsForTheSeasonShown() => OnNewMod("dl-tiles-season", async (shell, _, author) =>
    {
        var (page, tiles) = await Open(shell, author);
        IEnumerable<string> Held() => page.Map!.Tiles is not { } files ? [] : files.Singles.Values.Concat(files.Sheets.Values).Select(files.NameOf).Order(StringComparer.Ordinal);
        tiles.ShowSeason("winter");
        var pack = Path.Combine(author, "pack");
        var one = Tile(pack, "PICS/MAPICONS.PIC#r14c15.png", 0xE0E0E0);
        Assert.Null(tiles.Bring(one, 15));
        Assert.EndsWith("in winter.", page.Tiles!.Said, StringComparison.Ordinal);
        Assert.Equal(["PICS/MAPICONS.PIC#r14c15.winter.png"], Held());
        Assert.Null(page.Tiles.Bring(Tile(author, "MAPICONS.PIC#r14c15.spring.png", 0x80C080), 3));
        Assert.Contains("PICS/MAPICONS.PIC#r14c15.spring.png", Held());
        Assert.Null(page.Tiles.Bring(Sheet(author, "MAPICONS.PIC.png"), null));
        Assert.EndsWith("the first sheet in winter.", page.Tiles.Said, StringComparison.Ordinal);
        Assert.Contains("PICS/MAPICONS.PIC.winter.png", Held());
        Assert.Contains("choose Summer", page.Tiles.BringAll([one, Tile(author, "MAPICONS.PIC#r14c15.winter.png", 0xF0F0F0)])!, StringComparison.Ordinal);
        Assert.Null(page.Tiles.BringAll([one, Tile(author, "MAPICONS.PIC#r14c3.png", 0xF0F0F0)]));
        Assert.EndsWith("are for the one shown: in winter.", page.Tiles.Said, StringComparison.Ordinal);
        Assert.Null(page.Tiles.Bring(pack, null));
        Assert.Contains(Woods, Held());
    });

    /// <summary>The castle has an icon as well, which the game finds by another way than the others.</summary>
    [Fact]
    public void EveryKindOfPlaceHasItsIcon()
    {
        Assert.Contains("castle", TileKind.Icons.Single(i => i.Column == 0).Words, StringComparison.OrdinalIgnoreCase);
        var words = string.Join(", ", TileKind.Icons.Select(i => i.Words));
        // (a village is drawn as a city's ground is, which is a kind of its own)
        Assert.All(MapPlaceKind.All.Where(k => k.Word != "village"), k => Assert.Contains(MapWords.Kind(k.Word), words, StringComparison.Ordinal));
        Assert.Equal((TileKind.Places, 0), Enumerable.Range(0, SampleLand.Columns * SampleLand.Rows)
            .Select(i => SampleLand.Of(TileKind.Places).Picture(i % SampleLand.Columns, i / SampleLand.Columns)).First(p => p.Code == TileKind.Places));
    }

    /// <summary>
    /// What the words of the sheet to draw on ask for is what is taken: drawn on a layer of its own, the lines hidden. With the lines, whole,
    /// half see-through or drawn into the picture, it is refused.
    /// </summary>
    [Fact]
    public Task TheSheetIsDrawnOnUnderItsLines() => OnNewMod("dl-tiles-lines", async (shell, _, author) =>
    {
        var (page, tiles) = await Open(shell, author);
        var file = Path.Combine(author, "to draw on.png");
        Assert.Null(tiles.SaveSheet(file));
        Assert.Contains("under the lines, hide the lines", tiles.Said, StringComparison.Ordinal);
        var lines = PngCodec.Read(file);
        var mine = PngCodec.Read(Sheet(author, "mine.png", 4));
        string? Drop(Func<uint, uint, uint> pixel)
        {
            var drawn = Path.Combine(author, "drawn.png");
            PngCodec.Write(new RgbaImage(lines.Width, lines.Height, [.. lines.Argb.Zip(mine.Argb, pixel)]), drawn);
            return page.Tiles!.Bring(drawn, null);
        }
        // (a line half see-through over a colour, as a drawing program flattens it)
        static uint Half(uint line, uint under) => under >> 24 == 0 ? line & 0x00FFFFFF | 0x80000000 : 0xFF000000 | (line >> 1 & 0x7F7F7F) + (under >> 1 & 0x7F7F7F);
        Assert.Contains("still has the lines", Drop((line, under) => line != 0 ? line : under)!, StringComparison.Ordinal);
        Assert.Contains("still has the lines", Drop((line, under) => line != 0 ? Half(line, under) : under)!, StringComparison.Ordinal);
        Assert.Contains("still has the lines", Drop((line, under) => line != 0 ? Half(line, 0xFF406020) : 0xFF406020)!, StringComparison.Ordinal);
        Assert.Null(Drop((_, under) => under));
        Assert.Single(page.Map!.Tiles!.Sheets);
        // a tile whose ground is pink has no lines
        Assert.Null(page.Tiles!.Bring(Tile(author, "pink.png", 0xE040E0), 3));
    });

    /// <summary>A folder of tiles that is a link to one elsewhere: nothing is dropped there, and no Save writes through it.</summary>
    [Fact]
    public Task NothingIsWrittenThroughALink() => OnNewMod("dl-tiles-link", async (shell, _, author) =>
    {
        var (page, tiles) = await Open(shell, author);
        var project = page.Project;
        var shared = Path.Combine(author, "shared");
        var outside = Tile(shared, Woods, 0x445566);
        var was = File.ReadAllBytes(outside);
        Link(TilesOf(project), shared);
        try
        {
            Assert.Contains("is a link", tiles.Bring(Tile(author, "one.png", 0x205020), 15)!, StringComparison.Ordinal);
            Assert.False(project.Dirty);
            // one that came after the drop
            Directory.Delete(TilesOf(project));
            Assert.Null(page.Tiles!.Bring(Tile(author, "one.png", 0x205020), 15));
            Link(TilesOf(project), shared);
            shell.Save();
            Assert.True(project.Dirty);
            Assert.Equal(was, File.ReadAllBytes(outside));
        }
        finally
        {
            Directory.Delete(TilesOf(project));
        }
        shell.Save();
        Assert.False(project.Dirty);
        Assert.Equal(was, File.ReadAllBytes(outside));
        Assert.True(File.Exists(Path.Combine(TilesOf(project), Woods)));
    });

    // a link to a folder, as Windows lets anyone make one
    private static void Link(string at, string to)
    {
        if (!OperatingSystem.IsWindows())
        {
            Directory.CreateSymbolicLink(at, to);
            return;
        }
        using var made = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("cmd.exe", $"/c mklink /J \"{at}\" \"{to}\"")
        {
            UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true,
        })!;
        made.WaitForExit();
        Assert.True(Directory.Exists(at));
    }

    /// <summary>
    /// "tiles" in world.json that names no folder is mended by the first tile dropped, and an Undo brings the author's word back.
    /// </summary>
    [Theory]
    [InlineData("5")]
    [InlineData("null")]
    [InlineData("\"a/b\"")]
    [InlineData("\"tiles.\"")]
    public Task AWordThatNamesNoFolderIsMended(string word) => OnNewMod("dl-tiles-word", async (shell, _, author) =>
    {
        var (page, _) = await Open(shell, author);
        var world = Path.Combine(page.Project.Folder, "world", Map, "world.json");
        File.WriteAllText(world, File.ReadAllText(world).Replace("\"map\":", $"\"tiles\": {word}, \"map\":", StringComparison.Ordinal));
        page.Refresh();
        await Walked(page);
        page.OpenTiles();
        page.Tiles!.Choose(14);
        Assert.Null(page.Tiles.Bring(Tile(author, "one.png", 0x205020), 15));
        Assert.Equal((14, 15, ""), Assert.Single(page.Map!.Tiles!.Singles).Key);
        shell.Save();
        Assert.Contains("\"tiles\": \"tiles\"", File.ReadAllText(world), StringComparison.Ordinal);
        Assert.True(File.Exists(Path.Combine(TilesOf(page.Project), Woods)));
        shell.Undo();
        shell.Save();
        Assert.Contains($"\"tiles\": {word}", File.ReadAllText(world), StringComparison.Ordinal);
    });

    /// <summary>
    /// The large pictures of a pack that turns with the game's colours are shown in every season as the game's window draws them, point by
    /// point.
    /// </summary>
    [Fact]
    public Task APackThatTurnsIsShownLargeInEverySeason() => OnNewMod("dl-tiles-turned", async (shell, _, author) =>
    {
        var (page, tiles) = await Open(shell, author);
        var pack = Path.Combine(author, "my pack");
        // greens and browns that change from point to point, with a clear corner
        var picture = new RgbaImage(64, 48);
        for (var i = 0; i < picture.Argb.Length; i++)
        {
            var (x, y) = (i % 64, i / 64);
            picture.Argb[i] = x + y < 12 ? 0 : 0xFF000000u | (uint)(40 + x) << 16 | (uint)(70 + y * 2) << 8 | (uint)(20 + (x ^ y) / 2);
        }
        Directory.CreateDirectory(Path.Combine(pack, "PICS"));
        PngCodec.Write(picture, Path.Combine(pack, "PICS", "MAPICONS.PIC#r14c15.png"));
        File.WriteAllText(Path.Combine(pack, "pack.json"), """{ "map": { "seasons": "palette" } }""");
        Assert.Null(tiles.Bring(pack, null));
        var (game, map, files) = (page.Project.Game.Files, $"{page.Project.Id}:{Map}", page.Map!.Tiles!);
        var turned = 0;
        foreach (var (step, _, month) in TileLook.Seasons)
        {
            var shown = TileLook.Of(game, map, files, step, small: false)!.Tile(14, 15);
            // the same tile in the game's window, four times as large as in 1992
            var assets = new GameAssets(game);
            var land = new OverlandTiles(assets.Picture("mapicons").Image, assets.Picture("mapicon2").Image, assets.Picture("charicon").Image);
            var screen = new PageScreen();
            var canvas = new PageCanvas(screen);
            canvas.UsePalette(assets.Picture("mapicons"));
            var unseasoned = (uint[])screen.Palette.Clone();
            var background = SeasonPalette.Apply(new OverlandScreen.CanvasPaletteBytes(canvas), month, 1).Background;
            Array.Fill(screen.Pixels, (byte)background);
            Array.Fill(screen.Owners, ScreenOwners.IdOf(MapIcons.Background));
            var sets = new MapTilesets(new Dictionary<string, MapTileFiles> { [map] = files });
            land.UseMapTiles(sets.Of(map), MapSeasons.StepOf(month, 1), unseasoned);
            var tile = land.Tile(14, 15);
            var owner = ScreenOwners.IdOf(tile.AssetName, tile.Width, tile.Height);
            ScreenOwners.ReplacePixels(owner, tile.Width, tile.Height, tile.Pixels);
            screen.MapLayer = new MapLayer((byte)background, [new MapLayerItem(owner, 80, 40, 16, 12)], null, null) { TilesPalette = unseasoned, Tiles = land.OfMapNow };
            const int Scale = TileLook.Scale;
            var window = FrameCompositor.Compose(new HdRenderer(HdPack.Empty.WithLayer(sets.Full))
                .Render(screen, new DisplayRectangle(0, 0, Scale * PageScreen.Width, Scale * PageScreen.Height)), Scale * PageScreen.Width, Scale * PageScreen.Height);
            for (var i = 0; i < shown.Length; i++)
            {
                var (x, y) = (i % TileLook.Width, i / TileLook.Width);
                var there = window.Argb[(40 * Scale + y) * window.Width + 80 * Scale + x];
                Assert.Equal(shown[i] >> 24 == 0 ? screen.Palette[background] | 0xFF000000u : shown[i], there | 0xFF000000u);
            }
            turned += shown.SequenceEqual(picture.Argb) ? 0 : 1;
        }
        // (these greens turn in winter)
        Assert.InRange(turned, 1, 3);
    });

    /// <summary>
    /// With the last picture of a pack that turns with the game's colours goes the pack.json that says so, and an Undo brings both back.
    /// </summary>
    [Fact]
    public Task ThePacksWordOnTheSeasonsGoesWithItsPictures() => OnNewMod("dl-tiles-turning", async (shell, _, author) =>
    {
        var (page, tiles) = await Open(shell, author);
        var pack = Path.Combine(author, "my pack");
        Tile(pack, "PICS/MAPICONS.PIC#r14c0.png", 0x506020);
        File.WriteAllText(Path.Combine(pack, "pack.json"), """{ "map": { "seasons": "palette" } }""");
        Assert.Null(tiles.Bring(pack, null));
        shell.Save();
        page.Tiles!.ShowSeason("winter");
        Assert.Contains("They turn with the game's colours", string.Join(' ', page.Tiles.GetVisualDescendants().OfType<TextBlock>().Select(t => t.Text)), StringComparison.Ordinal);
        page.Tiles.ShowSeason("");
        Assert.Null(page.Tiles!.TakeOut(0));
        shell.Save();
        Assert.False(Directory.Exists(TilesOf(page.Project)));
        page.Tiles!.ShowSeason("winter");
        Assert.Null(page.Tiles.Bring(Tile(author, "w.png", 0xEEEEEE), 15));
        Assert.False(page.Map!.Tiles!.FollowsPalette);
        shell.Undo();
        shell.Undo();
        Assert.True(page.Map!.Tiles!.FollowsPalette);

        // two such packs at once
        var second = Path.Combine(author, "second");
        Tile(second, "PICS/MAPICONS.PIC#r14c1.png", 0x506020);
        File.Copy(Path.Combine(pack, "pack.json"), Path.Combine(second, "pack.json"));
        Assert.Null(page.Tiles!.TakeOutKind());
        Assert.Null(page.Tiles!.BringAll([pack, second]));
        Assert.Equal(2, page.Map!.Tiles!.Singles.Count);
        Assert.True(page.Map.Tiles.FollowsPalette);
    });

    /// <summary>
    /// What cannot be taken says why: the party's figure, a picture that another program has open. A whole sheet let go over one of the
    /// sixteen is a sheet; one large tile is that one.
    /// </summary>
    [Fact]
    public Task WhatIsNotTakenSaysWhy() => OnNewMod("dl-tiles-why", async (shell, _, author) =>
    {
        var (page, tiles) = await Open(shell, author);
        Assert.Contains("the party's figure", tiles.Bring(Sheet(author, "CHARICON.PIC.png"), null)!, StringComparison.Ordinal);
        var pack = Path.Combine(author, "open");
        using (new FileStream(Tile(pack, Woods, 0x205020), FileMode.Open, FileAccess.ReadWrite, FileShare.None))
        {
            var why = tiles.Bring(pack, null)!;
            Assert.Contains("#r14c15.png is not used", why, StringComparison.Ordinal);
            Assert.DoesNotContain("has no picture", why, StringComparison.Ordinal);
            Tile(pack, "PICS/MAPICONS.PIC#r14c3.png", 0x205020);
            Assert.Null(tiles.Bring(pack, null));
            Assert.Contains("Not all of it", page.Tiles!.Said, StringComparison.Ordinal);
        }
        Assert.Null(page.Tiles!.Bring(Sheet(author, "land.png"), 5));
        Assert.Single(page.Map!.Tiles!.Sheets);
        Assert.Null(page.Tiles!.Bring(Tile(author, "large.png", 0x205020, 16), 5));
        Assert.Contains((14, 5, ""), page.Map!.Tiles!.Singles.Keys);
    });

    /// <summary>
    /// The first tile and its folder's name in world.json are written together: while another program holds world.json, neither is; and the
    /// author who takes that program's world.json has no tiles without their name.
    /// </summary>
    [Fact]
    public Task ATileAndItsFoldersNameGoTogether() => OnNewMod("dl-tiles-together", async (shell, _, author) =>
    {
        var (page, tiles) = await Open(shell, author);
        var project = page.Project;
        var world = Path.Combine(project.Folder, "world", Map, "world.json");
        Assert.Null(tiles.Bring(Tile(author, "one.png", 0x205020), 15));
        using (new FileStream(world, FileMode.Open, FileAccess.Read, FileShare.Read))
        {
            shell.Save();
            Assert.True(project.Dirty);
            Assert.False(Directory.Exists(TilesOf(project)));
        }
        shell.Save();
        Assert.False(project.Dirty);
        Assert.True(File.Exists(Path.Combine(TilesOf(project), Woods)));

        shell.Undo();
        shell.Save();
        var mine = Tile(author, "mine.png", 0x225522);
        Assert.Null(page.Tiles!.Bring(mine, 15));
        File.WriteAllText(world, File.ReadAllText(world) + "\n");
        page.Refresh();
        Assert.Contains(Map, project.MapsChangedElsewhere);
        Assert.Contains("not saved", project.SettleMap(Map, mine: false), StringComparison.Ordinal);
        page.Refresh();
        Assert.False(project.Dirty);
        Assert.True(IsPutAside(File.ReadAllBytes(mine)));
        shell.Save();
        Assert.False(Directory.Exists(TilesOf(project)));
    });

    // a whole sheet in plain colours for each kind of land, for the guide's picture, which shows no tile of the game's. Where the land does
    // not go on at a corner it ends in an edge there, so that one sees why there are sixteen. Only one place is clear, or the check would ask
    // whether that is meant: the first of the great river, or one that no land uses. Neither is in the picture
    internal static string GuideSheet(string folder, int sheet)
    {
        // (the ground, and what stands on it: 0 nothing, 1 trees, 2 hills, 3 a house, 4 a band to the corners where it goes on; 5: the ground
        // ends nowhere)
        (uint Ground, uint On, int Shape)[] kinds = sheet == 0
            ? [(0xB9A66B, 0, 5), (0x3F6E8C, 0, 0), (0x3F6E8C, 0, 0), (0xB9A66B, 0x4F86A6, 4), (0x7A8A62, 0x55704A, 1), (0x6E7D55, 0x4C6642, 1), (0xA08A78, 0x8A5F78, 1),
               (0xAD9A80, 0x8A5F78, 1), (0xD2B45A, 0, 0), (0xC7A54A, 0, 0), (0xC2AC5C, 0x5F7A3C, 1), (0xBAA04E, 0x5F7A3C, 1), (0xA3A35E, 0x5F7A3C, 1),
               (0x9A9A56, 0x5F7A3C, 1), (0x6F8248, 0x35572C, 1), (0x68794A, 0x2C4C28, 1)]
            : [(0x6F8248, 0x35572C, 1), (0x68794A, 0x2C4C28, 1), (0xA8977A, 0x7D6E62, 2), (0xA8977A, 0x857468, 2), (0xA8977A, 0x75675C, 2), (0xA8977A, 0x7D6E62, 2),
               (0x9A8D80, 0xE6E2DA, 2), (0x9A8D80, 0xD8D4CE, 2), (0xB9A66B, 0x8B6B45, 4), (0x7C9AA0, 0, 0), (0xB9A66B, 0, 5), (0x8A7A66, 0, 0), (0xB9A66B, 0x8C3B2E, 3),
               (0xB09A72, 0x9C4A34, 3), (0xB9A66B, 0, 5), (0xB9A66B, 0, 5)];
        const uint Plain = 0xB9A66B;
        const int Scale = 4, Width = 16 * Scale, Height = 12 * Scale;
        var pixels = new uint[Width * 16 * Height * 16];
        for (var i = 0; i < pixels.Length; i++)
        {
            var (column, row) = (i % (Width * 16), i / (Width * 16));
            var (x, y) = ((column % Width + 0.5) / Width, (row % Height + 0.5) / Height);
            var (ground, on, shape) = kinds[row / Height];
            if (column < Width && row / Height == (sheet == 0 ? 2 : 14))
            {
                continue;
            }
            // the corner this point is at, and whether the same land goes on there; how far it is from that side of the diamond, ragged a
            // little
            var (side, mask) = ((x < 0.5 ? 0 : 1) + (y < 0.5 ? 0 : 2), column / Width);
            var goesOn = shape is 3 or 4 or 5 || (mask & 1 << side) != 0;
            var inside = 1 - Math.Abs(x - 0.5) * 2 - Math.Abs(y - 0.5) * 3 + 0.05 * Math.Sin(x * 40) + 0.05 * Math.Sin(y * 31);
            var ends = !goesOn && inside < 0.34;
            bool Near(double toX, double toY, double wide)
            {
                // how far from the line that leads from the middle to this corner's side
                var (dx, dy) = (toX - 0.5, toY - 0.5);
                var along = Math.Clamp(((x - 0.5) * dx + (y - 0.5) * dy) / (dx * dx + dy * dy), 0, 1);
                return Math.Pow((x - 0.5 - along * dx) * 4 / 3, 2) + Math.Pow(y - 0.5 - along * dy, 2) < wide * wide;
            }
            var stands = !ends && shape switch
            {
                // a round tree in the middle and one towards each corner where the wood goes on, two hills one before the other, a house with
                // its roof
                1 => new[] { (0.5, 0.48, true), (0.31, 0.37, (mask & 1) != 0), (0.69, 0.37, (mask & 2) != 0), (0.31, 0.62, (mask & 4) != 0), (0.69, 0.62, (mask & 8) != 0) }
                    .Any(t => t.Item3 && Math.Pow((x - t.Item1) * 4 / 3, 2) + Math.Pow(y - t.Item2, 2) < 0.016),
                2 => y < 0.72 && (Math.Abs(x - 0.42) < (y - 0.08) * 0.55 || Math.Abs(x - 0.66) < (y - 0.3) * 0.5),
                3 => y is > 0.25 and < 0.7 && Math.Abs(x - 0.5) < Math.Min(0.2, (y - 0.25) * 0.9),
                4 => Enumerable.Range(0, 4).Any(s => (mask & 1 << s) != 0 && Near(s % 2 == 0 ? 0.2 : 0.8, s < 2 ? 0.3 : 0.7, 0.075)) || Near(0.5, 0.501, 0.075),
                _ => false,
            };
            pixels[i] = stands ? 0xFF000000u | on + (x + y * 0.5 > 0.8 ? 0u : 0x0A0A0Au)
                // (a dark line where the land ends)
                : Painted(x, y, !ends ? ground : inside > 0.26 ? ground >> 1 & 0x7F7F7F : Plain, i);
        }
        var file = Path.Combine(folder, sheet == 0 ? "MAPICONS.PIC.png" : "MAPICON2.PIC.png");
        PngCodec.Write(new RgbaImage(Width * 16, Height * 16, pixels), file);
        return file;
    }

    /// <summary>The guide's picture of the page: every tile on it is made up here.</summary>
    [Fact]
    public Task TheGuidesPicture() => OnNewMod("dl-guide-tiles", async (shell, window, author) =>
    {
        var (page, tiles) = await Open(shell, author);
        Assert.Null(tiles.BringAll([GuideSheet(author, 0), GuideSheet(author, 1)]));
        shell.Save();
        await Walked(page);
        Assert.DoesNotContain(page.Findings, f => f.Topic == MapTopic.Tiles);
        // (one is chosen, so that one sees it marked among the sixteen and wherever it stands on the land)
        page.Tiles!.Choose(14, 12);
        for (var i = 0; i < 4; i++)
        {
            Settle();
            window.CaptureRenderedFrame();
        }
        new GuideShots().Save(window, "14-tiles");
    });

    /// <summary>The pictures of the page, for the guide and to be looked at: saved only when asked for (<see cref="GuideShots"/>).</summary>
    [Theory]
    [InlineData(1280)]
    [InlineData(900)]
    public Task ThePagesPictures(int width) => OnNewMod("dl-guide-tiles", async (shell, window, author) =>
    {
        var shots = new GuideShots();
        void Save(string name)
        {
            for (var i = 0; i < 4; i++)
            {
                Settle();
                window.CaptureRenderedFrame();
            }
            shots.Save(window, $"4e-{width}-{name}");
        }
        var (page, tiles) = await Open(shell, author);
        Save("tiles-game");
        foreach (var mask in Enumerable.Range(0, 16).Where(m => m % 4 != 1))
        {
            Assert.Null(tiles.Bring(Tile(author, "wood.png", 0x1E4A22, 6), mask));
        }
        Assert.Null(tiles.Bring(Tile(author, "square.png", 0x1E4A22), 1));
        Assert.Null(tiles.Bring(Tile(author, "MAPICONS.PIC#r14c15.winter.png", 0xB8C4CC), 1));
        await Walked(page);
        Save("tiles-woods");
        tiles.Pictures[6].BringIntoView();
        Settle();
        var at = tiles.Pictures[6].TranslatePoint(new Point(40, 20), window)!.Value;
        window.MouseMove(at);
        Click(window, at);
        Save("tiles-chosen");
        tiles.ShowSeason("winter");
        Save("tiles-winter");
        tiles.ShowSeason("");
        Assert.Null(tiles.Bring(Sheet(author, "MAPICON2.PIC.png", 2), null));
        await Walked(page);
        tiles.Choose(24);
        Save("tiles-road");
        tiles.Choose(TileKind.Places);
        Settle();
        // each icon says under its picture what it is, without being pointed at
        foreach (var (column, words) in TileKind.Icons)
        {
            Assert.Contains(tiles.Pictures[column].GetVisualDescendants().OfType<TextBlock>(),
                t => t.IsEffectivelyVisible && string.Equals(t.Text, words, StringComparison.OrdinalIgnoreCase));
        }
        Save("tiles-places");
        page.CloseTiles();
        page.View!.Centre(20, 200, 1.6);
        Save("tiles-map");
    }, width);
}
