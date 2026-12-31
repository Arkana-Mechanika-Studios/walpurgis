using System.Diagnostics;
using System.Text.Json;
using Darklands.Content;
using Darklands.Content.Maps;
using Darklands.Rendering;
using Darklands.Simulation.Mods;
using Darklands.TestSupport;

namespace Darklands.Battles.Tests;

/// <summary>
/// What is read of a map's own tiles, and what the author is told (docs/MODS.md "Tiles of your own"): every fault is a warning, and the mod
/// is played whatever is in the folder. All pictures are plain colours made here.
/// </summary>
public sealed class MapTileReaderTests
{
    private const string Sheet1 = "PICS/MAPICONS.PIC.png", Woods = "PICS/MAPICONS.PIC#r14c5.png";

    private static RgbaImage Plain(int width, int height, uint argb = 0xFF336633) => new(width, height, [.. Enumerable.Repeat(argb, width * height)]);

    private static string At(string mod, string name = "") => Path.Combine(mod, "world", "northland", "tiles", name);

    private static string Folder(params (string Name, RgbaImage Image)[] files)
    {
        var mod = TempCopies.Create("darklands-tiles-");
        Directory.CreateDirectory(At(mod));
        foreach (var (name, image) in files)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(At(mod, name))!);
            PngCodec.Write(image, At(mod, name));
        }
        return mod;
    }

    private static (MapTileFiles? Files, IReadOnlyList<string> Told) Read(string mod, string json = "\"tiles\"")
    {
        var found = new MapFindings();
        using var name = JsonDocument.Parse(json);
        var files = MapTileReader.Read(mod, "world/northland", name.RootElement, found);
        Assert.Equal(0, found.Problems);
        return (files, [.. found.All.Select(f => f.Words)]);
    }

    // one sentence with these words, or (told: false) none at all; and whether the tiles are used
    private static void Told(string mod, string words, bool used = true, bool told = true)
    {
        var (files, all) = Read(mod);
        Assert.Equal(used, files is not null);
        if (told)
        {
            Assert.Contains(words, Assert.Single(all), StringComparison.Ordinal);
        }
        else
        {
            Assert.Empty(all);
        }
    }

    [Fact]
    public void AFolderOfAPackIsReadByItsNames()
    {
        var mod = Folder((Woods, Plain(32, 24)), ("pics/mapicons.pic#R14C5.WINTER.png", Plain(32, 24)), ("PICS/MAPICON2.PIC#r12c9.png", Plain(64, 48)),
            (Sheet1, Plain(512, 384)), ("PICS/MAPICON2.PIC.autumn3.png", Plain(256, 192)), ("PICS/MAPICON2.PIC.png", Plain(256, 192)), ("forest.png", Plain(32, 24)));
        File.WriteAllText(At(mod, "pack.json"), """{ "name": "x", "assets": { "PICS\\MAPICONS.PIC#r13c0": "forest.png" }, "map": { "seasons": "files" } }""");
        var (files, told) = Read(mod);
        Assert.Contains("forest.png: not a picture of the land", Assert.Single(told), StringComparison.Ordinal);
        Assert.Equal([(13, 0, ""), (14, 5, ""), (14, 5, "winter"), (28, 9, "")], files!.Singles.Keys.Order());
        Assert.Equal([(0, ""), (1, ""), (1, "autumn3")], files.Sheets.Keys.Order());
        Assert.False(files.FollowsPalette);
        Assert.True(files.HasPlain);
        // the best first: the step, the season, all the year; a single picture before a sheet's
        Assert.Equal([("winter", false), ("", false), ("", true)], files.For(14, 5, "winter").Select(p => (p.Step, p.OfSheet)));
        Assert.Equal([("autumn3", true), ("", false), ("", true)], files.For(28, 9, "autumn3").Select(p => (p.Step, p.OfSheet)));
        Assert.Equal([("", false), ("", true)], files.For(28, 9, "autumn4").Select(p => (p.Step, p.OfSheet)));
        // the plain's own, then the one that stands for all
        Assert.Equal([3, 15], files.For(0, 3, null).Select(p => p.Mask));
    }

    /// <summary>Each fault beside a good tile: one sentence, and the good tile is used.</summary>
    [Fact]
    public void TheAuthorIsToldWhatIsWrong()
    {
        var good = (Woods, Plain(32, 24));
        Told(Folder(good, ("PICS/MAPICONS.PIC#r3c1.png", Plain(600, 450))), "PICS/MAPICONS.PIC#r3c1.png is not used: it is 600x450; the most for one tile is 512x512");
        Told(Folder(good, ("PICS/MAPICON2.PIC.png", Plain(300, 200))),
            "PICS/MAPICON2.PIC.png is not used: it is 300x200; a whole sheet is 256x192, or 2, 3 and up to 16 times as large");
        Told(Folder(good, ("PICS/MAPICONS.PIC#r3c1.png", Plain(24, 24))), "a tile is 4 wide to 3 high, as 64x48: another shape is stretched to it");
        Told(Folder(good, ("PICS/MAPICONS.PIC#r3c1.png", Plain(8, 6))), "smaller than a square of the map (16x12)");
        Told(Folder(good, ("PICS/MAPICONS.PIC#r3c1.spring.png", Plain(16, 12))), "there is no picture for the rest of the year");
        Told(Folder(good, ("PICS/MAPICONS.PIC#r0c1.png", Plain(16, 12))), "the plain has no picture PICS/MAPICONS.PIC#r0c15.png");
        Told(Folder(good, ("PICS/MAPICONS.PIC#r3c16.png", Plain(16, 12))), "PICS/MAPICONS.PIC#r3c16.png: no tile has this name");
        Told(Folder(good, ("PICS/MAPICONS.PIC#r3c1.summer.png", Plain(16, 12))), "no tile has this name");
        Told(Folder(good, ("PICS/MAPICONS.PIC#r03c1.png", Plain(16, 12))), "no tile has this name");
        Told(Folder(good, ("PICS/CHARICON.PIC#r1c1.png", Plain(16, 12))), "the party's figure is the same in every land");
        Told(Folder(good, ("mapback.png", Plain(16, 12)), ("a.png", Plain(1, 1)), ("b.png", Plain(1, 1)), ("c/d.png", Plain(1, 1)), ("e.png", Plain(1, 1))),
            "a.png, b.png, c/d.png and 2 more: not a picture of the land");

        void With(string name, string text, string words)
        {
            var mod = Folder(good);
            File.WriteAllText(At(mod, name), text);
            Told(mod, words);
        }
        With("travel-art.json", "{}", "travel-art.json is a picture pack's");
        With("PICS/MAPICON2.PIC#r1c1.png", "", "is not used");
        With("PICS/MAPICON2.PIC#r1c1.png", new string('x', 300), "is not used");
        With("pack.json", "{ no", "pack.json cannot be read");
        With("pack.json", "[]", "pack.json must be an object");
        With("pack.json", """{ "assets": { "PICS\\MAPICONS.PIC#r3c1": "../../world.json" } }""", "must name a file in the folder");
        With("pack.json", """{ "assets": { "PICS\\MAPICONS.PIC#r3c1": "none.png" } }""", "the file \"none.png\" is not there");
        foreach (var file in new[] { "a*.png", "a\\u0000.png", "\\ud800.png", "a?/b.png", ".." })
        {
            With("pack.json", $$"""{ "assets": { "PICS\\MAPICONS.PIC#r3c1": "{{file}}" } }""", "must name a file in the folder");
        }
        With("pack.json", """{ "assets": { "\ud800": "PICS/MAPICONS.PIC#r14c5.png" } }""", "pack.json cannot be read");
        With("pack.json", """{ "map": { "\ud800": 1 } }""", "pack.json cannot be read");
        With("pack.json", """{ "map": { "seasons": "\ud800" } }""", "it is taken as \"files\"");
        With("pack.json", """{ "map": { "seasons": "always" } }""", "it is taken as \"files\"");
        With("pack.json", """{ "map": { "tile": [32, 24], "rowStep": 8, "party": [1, 2] } }""", "\"tile\", \"rowStep\", \"party\" are passed over");

        // tiles that turn with the colours have no use for the files of a season
        var turning = Folder(good, ("PICS/MAPICONS.PIC#r14c5.winter.png", Plain(16, 12)));
        File.WriteAllText(At(turning, "pack.json"), """{ "map": { "seasons": "palette" } }""");
        Told(turning, "the files for a season are never shown");
        Assert.True(Read(turning).Files!.FollowsPalette);
    }

    /// <summary>Nothing that can be used: the land is the game's, and the author reads why.</summary>
    [Fact]
    public void WithoutAnyTileTheLandIsTheGames()
    {
        Told(Folder(), "it has no picture of a kind of land", used: false);
        foreach (var name in new[] { "\"tiles.\"", "\"tiles \"", $"\"{new string('a', 300)}\"",
            "3", "\"\"", "\"../tiles\"", "\"a/tiles\"", "\"..\"", "null", "\"*\"", "\"tiles?\"", "\"tiles\\u0000\"", "\"\\ud800\"", "\"C:\"" })
        {
            var (files, told) = Read(Folder((Woods, Plain(16, 12))), name);
            Assert.Null(files);
            Assert.Contains("\"tiles\" must be the name of a folder in the map's folder", Assert.Single(told), StringComparison.Ordinal);
        }
        var (none, why) = Read(Folder((Woods, Plain(16, 12))), "\"others\"");
        Assert.Null(none);
        Assert.Contains("the folder of the tiles, \"others\", is not in the map's folder", Assert.Single(why), StringComparison.Ordinal);
    }

    /// <summary>A link to a tile is never followed.</summary>
    [FileLinkFact]
    public void ALinkedFileIsNotFollowed()
    {
        var elsewhere = Folder(("PICS/MAPICONS.PIC#r3c1.png", Plain(16, 12)));
        var mod = Folder((Woods, Plain(16, 12)));
        File.CreateSymbolicLink(At(mod, "PICS/MAPICONS.PIC#r4c1.png"), At(elsewhere, "PICS/MAPICONS.PIC#r3c1.png"));
        var (files, told) = Read(mod);
        Assert.Equal([(14, 5, "")], files!.Singles.Keys);
        Assert.Contains(told, w => w.Contains("PICS/MAPICONS.PIC#r4c1.png: a link, which the game never follows", StringComparison.Ordinal));
    }

    /// <summary>A linked folder is never followed: neither one among the tiles, nor the tiles' folder itself.</summary>
    [Fact]
    public void ALinkedFolderIsNotFollowed()
    {
        var elsewhere = Folder(("PICS/MAPICONS.PIC#r3c1.png", Plain(16, 12)));
        // (there is nothing wrong with the folder the links lead to: read where it stands, its tile is used)
        Assert.Equal([(3, 1, "")], Read(elsewhere).Files!.Singles.Keys);
        var mod = Folder((Woods, Plain(16, 12)));
        using var more = TestLinks.Folder(At(mod, "more"), At(elsewhere));
        Assert.True(File.Exists(At(mod, "more/PICS/MAPICONS.PIC#r3c1.png")));
        File.WriteAllText(At(mod, "pack.json"), """{ "assets": { "PICS\\MAPICONS.PIC#r3c1": "more/PICS/MAPICONS.PIC#r3c1.png" } }""");
        var (files, told) = Read(mod);
        Assert.Equal([(14, 5, "")], files!.Singles.Keys);
        Assert.Contains(told, w => w.Contains("must name a file in the folder", StringComparison.Ordinal));
        Assert.Contains(told, w => w.Contains("more: a link, which the game never follows", StringComparison.Ordinal));
        var whole = TempCopies.Create("darklands-tiles-");
        Directory.CreateDirectory(Path.Combine(whole, "world", "northland"));
        using var tiles = TestLinks.Folder(At(whole), At(elsewhere));
        Assert.True(File.Exists(At(whole, "PICS/MAPICONS.PIC#r3c1.png")));
        var (none, why) = Read(whole);
        Assert.Null(none);
        Assert.Contains("world/northland/tiles is a link, and the game never follows one", Assert.Single(why), StringComparison.Ordinal);
    }

    /// <summary>Ten thousand files take a moment, not minutes, and the second reading less: the Workshop reads at every change.</summary>
    [Fact]
    public void ManyFilesAreReadInAMoment()
    {
        var mod = Folder((Woods, Plain(16, 12)));
        var one = File.ReadAllBytes(At(mod, Woods));
        for (var i = 0; i < 10_000; i++)
        {
            File.WriteAllBytes(At(mod, $"PICS/{i:00000}.png"), one);
        }
        var clock = Stopwatch.StartNew();
        var (files, told) = Read(mod);
        Assert.Single(files!.Singles);
        Assert.Contains("and 9997 more", Assert.Single(told), StringComparison.Ordinal);
        Assert.True(clock.Elapsed.TotalSeconds < 20, $"{clock.Elapsed}");
    }

    /// <summary>
    /// As many files of other kinds as there may be: only the pictures count, and when those are too many the author is told that the last
    /// are not looked at.
    /// </summary>
    [Fact]
    public void OnlyThePicturesCount()
    {
        var mod = Folder((Woods, Plain(16, 12)));
        for (var i = 0; i < 200; i++)
        {
            File.WriteAllBytes(At(mod, $"A{i:00000}.txt"), []);
        }
        for (var i = 1; i < MapTileReader.MostFiles; i++)
        {
            File.WriteAllBytes(At(mod, $"b{i:00000}.png"), []);
        }
        var (files, told) = Read(mod);
        Assert.Single(files!.Singles);
        Assert.Contains("not a picture of the land", Assert.Single(told), StringComparison.Ordinal);
        File.WriteAllBytes(At(mod, "c.png"), []);
        (files, told) = Read(mod);
        Assert.Single(files!.Singles);
        Assert.Contains(told, w => w.Contains("there are 20001 pictures in it, and only the first 20000 by their names are looked at", StringComparison.Ordinal));
    }

    /// <summary>Capitals: Windows does not mind them, Linux does, so the author is told on either.</summary>
    [Fact]
    public void AnotherCaseIsTold()
    {
        var mod = Folder((Woods, Plain(16, 12)), ("Forest.png", Plain(16, 12)));
        var (files, told) = Read(mod, "\"Tiles\"");
        Assert.Equal(OperatingSystem.IsWindows(), files is not null);
        Assert.Contains(told, w => w.StartsWith("the folder of the tiles is called \"tiles\", and \"tiles\" says \"Tiles\"", StringComparison.Ordinal));
        File.WriteAllText(At(mod, "Pack.json"), "{}");
        Assert.Contains(Read(mod).Told, w => w.Contains("Pack.json must be called pack.json", StringComparison.Ordinal));
        File.Delete(At(mod, "Pack.json"));
        File.WriteAllText(At(mod, "pack.json"), """{ "assets": { "PICS\\MAPICONS.PIC#r3c1": "./forest.png" } }""");
        if (OperatingSystem.IsWindows())
        {
            (files, told) = Read(mod);
            Assert.Contains(told, w => w.Contains("the file is called \"Forest.png\", not \"./forest.png\"", StringComparison.Ordinal));
            Assert.Equal(2, files!.Singles.Count);
        }
    }

    /// <summary>
    /// More memory than is wise is told with the number that is so: of a sheet only what is drawn counts, and under a season's sheet the
    /// tiles of the year that are seen through it.
    /// </summary>
    [Fact]
    public void TheMemoryIsReckonedByWhatIsSeen()
    {
        MapTileCheck.ReadPng = path => PngCodec.Read(path) is var i ? (i.Width, i.Height, i.Argb) : default;
        const int Sheet = 48 * 1024 * 1024, Tile = Sheet / 256;
        // a sheet at sixteen times whose first rows are drawn
        static RgbaImage Rows(int rows) => new(4096, 3072, [.. Enumerable.Range(0, 4096 * 3072).Select(i => i / 4096 < rows * 192 ? 0xFF336633u : 0u)]);
        const string Second = "PICS/MAPICON2.PIC.png", Winter = "PICS/MAPICONS.PIC.winter.png";
        long Of(string mod, string? step, string? told)
        {
            var files = Read(mod).Files!;
            var all = MapTileCheck.Find(files).Select(f => f.Words).Where(w => w.Contains("MB of memory", StringComparison.Ordinal)).ToList();
            Assert.True(told is null ? all.Count == 0 : all.Count == 1 && all[0].Contains(told, StringComparison.Ordinal), string.Join("\n", all));
            return MapTileCheck.Bytes(files, step);
        }
        var mod = Folder((Sheet1, Rows(15)), (Second, Rows(4)));
        Assert.Equal(19 * 16 * Tile, Of(mod, null, null));
        // the winter's sheet has the same rows but five: those five of the year's are seen beside it, and the ten others are not held
        PngCodec.Write(Rows(10), At(mod, Winter));
        Assert.Equal(19 * 16 * Tile, Of(mod, "winter", null));
        PngCodec.Write(Rows(8), At(mod, Second));
        Assert.Equal(23 * 16 * Tile, Of(mod, null, "take 69 MB of memory, more than 64"));
        Assert.Equal(23 * 16 * Tile, Of(mod, "winter", "take 69 MB of memory"));
        // and a single picture beside its place on the sheet is there once
        PngCodec.Write(Plain(256, 192), At(mod, Woods));
        Assert.Equal(23 * 16 * Tile, Of(mod, null, "take 69 MB of memory"));
    }

    /// <summary>What only the pictures tell: asked by the check and the Workshop.</summary>
    [Fact]
    public void TheCheckOpensThePictures()
    {
        MapTileCheck.ReadPng = path => PngCodec.Read(path) is var i ? (i.Width, i.Height, i.Argb) : default;
        var half = Plain(256, 192);
        Array.Clear(half.Argb, 0, 16);
        for (var y = 0; y < 12; y++)
        {
            Array.Clear(half.Argb, y * 256, 16);
        }
        var mod = Folder((Woods, Plain(16, 12)), ("PICS/MAPICONS.PIC#r3c1.png", Plain(16, 12, 0)), ("PICS/MAPICONS.PIC#r3c2.png", Plain(16, 12)),
            (Sheet1, half), ("PICS/MAPICON2.PIC.png", Plain(256, 192)));
        var broken = At(mod, "PICS/MAPICONS.PIC#r3c2.png");
        File.WriteAllBytes(broken, File.ReadAllBytes(broken)[..40]);
        var (files, told) = Read(mod);
        Assert.Empty(told);
        var found = MapTileCheck.Find(files!);
        Assert.All(found, f => Assert.True(!f.IsProblem && f.Topic == MapTopic.Tiles));
        Assert.Equal(3, found.Count);
        Assert.Contains("PICS/MAPICONS.PIC#r3c2.png cannot be read", found[0].Words, StringComparison.Ordinal);
        Assert.Contains("PICS/MAPICONS.PIC#r3c1.png: nothing is in the picture", found[1].Words, StringComparison.Ordinal);
        Assert.Contains("PICS/MAPICON2.PIC.png: no place on the sheet is clear", found[2].Words, StringComparison.Ordinal);
    }

    /// <summary>The whole mod: its map is played with its tiles, whatever is wrong with them, and the check says all of it.</summary>
    [Fact]
    public void AModIsPlayedWhateverItsTilesAre()
    {
        MapTileCheck.ReadPng = path => PngCodec.Read(path) is var i ? (i.Width, i.Height, i.Argb) : default;
        var folder = SmallMapOnAMapTests.WriteMod(40, 64, intoTheMap: world =>
        {
            var json = Path.Combine(world, "world.json");
            File.WriteAllText(json, File.ReadAllText(json).Replace("\"map\": \"land.txt\"", "\"map\": \"land.txt\", \"tiles\": \"land\"", StringComparison.Ordinal));
            foreach (var (name, image) in new[] { (Woods, Plain(16, 12, 0)), ("PICS/MAPICONS.PIC#r3c1.png", Plain(900, 900)) })
            {
                Directory.CreateDirectory(Path.Combine(world, "land", "PICS"));
                PngCodec.Write(image, Path.Combine(world, "land", name));
            }
        });
        var mod = ModFolders.Read(folder);
        var (results, _) = ModCheck.Run([mod], null);
        var result = Assert.Single(results);
        Assert.True(result.Played, string.Join("\n", result.Problems));
        Assert.Contains(result.Mod.Warnings, w => w.Contains("map \"land\": the tiles in \"land\": PICS/MAPICONS.PIC#r3c1.png is not used", StringComparison.Ordinal));
        Assert.Contains(result.Mod.Warnings, w =>
            w.Contains("map \"land\": the tiles in \"land\": PICS/MAPICONS.PIC#r14c5.png: nothing is in the picture", StringComparison.Ordinal));
        Assert.Equal(["f-six:land"], ModSet.Load([mod]).MapTiles.Keys);
    }

    /// <summary>
    /// A name no file can have, or half a letter for one, in world.json or in the folder's pack.json: asking the system for it is an error,
    /// and still the mod is played and the author told where it is.
    /// </summary>
    [Theory]
    [InlineData("tiles", "*", null, "\"tiles\" must be the name of a folder")]
    [InlineData("tiles", "tiles\\u0000", null, "\"tiles\" must be the name of a folder")]
    [InlineData("tiles", "\\ud800", null, "\"tiles\" must be the name of a folder")]
    [InlineData("tiles", "land", "a\\u0000.png", "pack.json: \"PICS\\MAPICONS.PIC#r3c1\" must name a file in the folder")]
    [InlineData("tiles", "land", "\\ud800.png", "pack.json: \"PICS\\MAPICONS.PIC#r3c1\" must name a file in the folder")]
    [InlineData("tiles", "(300 letters)", null, "\"tiles\" must be the name of a folder")]
    [InlineData("tiles", "land.", null, "without a dot or a space at its end")]
    [InlineData("smallMap", "(300 letters).png", null, "\"smallMap\" must be the name of a PNG picture")]
    [InlineData("smallMap", "*", null, "\"smallMap\" must be the name of a PNG picture")]
    [InlineData("smallMap", "a\\u0000.png", null, "\"smallMap\" must be the name of a PNG picture")]
    [InlineData("smallMap", "\\ud800", null, "\"smallMap\" must be the name of a PNG picture")]
    public void AModIsPlayedWhateverTheNames(string field, string named, string? packed, string words)
    {
        named = named.Replace("(300 letters)", new string('a', 300), StringComparison.Ordinal);
        var folder = SmallMapOnAMapTests.WriteMod(40, 64, intoTheMap: world =>
        {
            var json = Path.Combine(world, "world.json");
            File.WriteAllText(json, File.ReadAllText(json).Replace("\"map\": \"land.txt\"", $"\"map\": \"land.txt\", \"{field}\": \"{named}\"", StringComparison.Ordinal));
            Directory.CreateDirectory(Path.Combine(world, "land", "PICS"));
            PngCodec.Write(Plain(16, 12), Path.Combine(world, "land", Woods));
            if (packed is not null)
            {
                File.WriteAllText(Path.Combine(world, "land", "pack.json"), $$"""{ "assets": { "PICS\\MAPICONS.PIC#r3c1": "{{packed}}" } }""");
            }
        });
        var mod = Assert.Single(ModSet.Load([ModFolders.Read(folder)]).Played);
        Assert.Contains(mod.Warnings, w => w.Contains("map \"land\": ", StringComparison.Ordinal) && w.Contains(words, StringComparison.Ordinal));
    }
}
