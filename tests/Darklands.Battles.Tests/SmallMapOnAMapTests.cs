using System.Globalization;
using Darklands.Content;
using Darklands.Core;
using Darklands.Core.World;
using Darklands.Platform;
using Darklands.Presentation;
using Darklands.Presentation.Graphics;
using Darklands.Rendering;
using Darklands.Simulation;
using Darklands.Simulation.Maps;
using Darklands.Simulation.Mods;

namespace Darklands.Battles.Tests;

/// <summary>
/// The small map of the party information screen (F6) on a mod's map: the land drawn from its squares, or the author's own picture; the dots of
/// its cities, the pointer and Tab over them, and the party's marker. Three lands, all made up here: a small one, a wide one and one of the
/// largest kind. With DARKLANDS_SMALLMAP_SHOTS=&lt;folder&gt; each screen is saved for a person to look at.
/// </summary>
[Collection(nameof(SmallMapOnAMapTests))]
[CollectionDefinition(nameof(SmallMapOnAMapTests), DisableParallelization = true)]
public sealed class SmallMapOnAMapTests
{
    /// <summary>The lands: columns, rows and the cities' squares, a tenth of the land each way.</summary>
    public static TheoryData<string, int, int> Lands => new() { { "small", 40, 64 }, { "wide", 400, 90 }, { "largest", 700, 2000 } };

    // where the cities stand, in hundredths of the land
    private static readonly (int Across, int Down, int Size)[] Cities =
        [(22, 30, 8), (45, 22, 4), (60, 45, 5), (30, 62, 7), (52, 74, 4), (70, 66, 3)];

    private static (int X, int Y) Square(int city, int columns, int rows) => (Cities[city].Across * columns / 100, Cities[city].Down * rows / 100);

    /// <summary>A land with a coast, a great river, woods and a range of hills, all from two waves: nobody's map.</summary>
    private static string[] Land(int columns, int rows)
    {
        var land = new char[rows][];
        for (var y = 0; y < rows; y++)
        {
            land[y] = new char[columns];
            for (var x = 0; x < columns; x++)
            {
                var (u, v) = ((double)x / columns, (double)y / rows);
                var shore = 0.80 + 0.05 * Math.Sin(v * 11) + 0.03 * Math.Sin(v * 29);
                var ridge = 0.50 + 0.07 * Math.Sin(u * 8);
                var wood = Math.Sin(u * 13 + 1) * Math.Sin(v * 9 + u * 4);
                land[y][x] = u > shore || v < 0.08 + 0.02 * Math.Sin(u * 17) ? '~' : Math.Abs(v - ridge) < 0.035 && u is > 0.1 and < 0.6 ? 'A'
                    : wood > 0.72 ? 'T' : wood < -0.80 ? 'W' : '_';
            }
            // the river, as wide as two squares, from the hills to the northern sea
            var bed = (int)((0.36 + 0.05 * Math.Sin(y * 14.0 / rows)) * columns);
            if (y < 0.5 * rows)
            {
                land[y][bed] = land[y][bed + 1] = '=';
            }
        }
        for (var city = 0; city < Cities.Length; city++)
        {
            var (x, y) = Square(city, columns, rows);
            for (var i = 0; i < 9; i++)
            {
                land[y - 1 + i / 3][x - 1 + i % 3] = '*';
            }
            land[y + 3][x] = '+';
        }
        return [.. land.Select(r => new string(r))];
    }

    /// <summary>The mod <c>f-six</c> with the map <c>land</c>, in a folder of its own.</summary>
    /// <param name="places">The list of its other places in JSON, or null: it has none.</param>
    internal static string WriteMod(int columns, int rows, string? smallMap = null, Action<string>? intoTheMap = null, string? places = null)
    {
        var folder = Path.Combine(TempCopies.Create("darklands-small-map-"), "f-six");
        var world = Directory.CreateDirectory(Path.Combine(folder, "world", "land")).FullName;
        File.WriteAllText(Path.Combine(folder, "mod.json"), """{ "id": "f-six", "name": "F6", "version": "1.0.0", "maps": { "land": { "newGame": true } } }""");
        File.WriteAllLines(Path.Combine(world, "land.txt"), Land(columns, rows));
        var cities = Enumerable.Range(0, Cities.Length).Select(c =>
        {
            var (x, y) = Square(c, columns, rows);
            return string.Create(CultureInfo.InvariantCulture,
                $"{{ \"id\": \"town{c}\", \"name\": \"Town {(char)('A' + c)}\", \"like\": 12, \"x\": {x}, \"y\": {y}, \"exit\": [{x}, {y + 3}], \"size\": {Cities[c].Size} }}");
        });
        File.WriteAllText(Path.Combine(world, "world.json"), $"{{ \"id\": \"land\", \"number\": 1, \"name\": \"A Land\", \"map\": \"land.txt\", "
            + (smallMap is null ? "" : $"\"smallMap\": \"{smallMap}\", ") + $"\"cities\": [ {string.Join(", ", cities)} ]" + (places is null ? "" : $", \"places\": [ {places} ]") + " }");
        intoTheMap?.Invoke(world);
        return folder;
    }

    /// <summary>
    /// The screen opened in the first city, the hand on each dot in turn, then Tab from town to town: what the town box shows each time.
    /// </summary>
    private static (List<string> Log, byte[][] Hovered, byte[][] Tabbed, byte[] First, uint[] Palette)? Run(string folder, SmallMapArea area, Action<GameUi>? atFirst = null)
    {
        if (GameFolder.Files is not { } files)
        {
            return null;
        }
        ModPictures.ReadImage = path => { var image = PngCodec.Read(path); return (image.Width, image.Height, image.Argb); };
        var log = new List<string>();
        var set = ModSet.Load([ModFolders.Read(folder)], game: GameData.For(files));
        Assert.True(set.Played.Count == 1, string.Join("\n", set.Log));
        var home = WorldData.Load(files);
        var state = NewGame.Quickstart(home, 1, () => 1);
        state.Data = home;
        var world = GameData.With(files, set.Records).MapWorld("f-six:land")!;
        MapStart.Put(state, world, 0);
        var n = Cities.Length;
        var dots = Enumerable.Range(0, n).Select(c => { var (x, y) = Square(c, area.Columns, area.Rows); return area.DotOf(x, y); }).ToArray();
        var (hovered, tabbed) = (new byte[n][], new byte[n][]);
        const int Polls = 3;
        var host = new PartyInfoTownHoverTests.ScriptHost(poll => poll / Polls is var phase && phase == 0 ? (5, 5, 0)
            : phase <= n ? (dots[phase - 1].X - SmallMapDots.TipDx, dots[phase - 1].Y - SmallMapDots.TipDy, 0)
            : phase <= 2 * n ? (5, 5, poll % Polls == 0 ? Keys.Tab : 0) : (5, 5, Keys.Escape));
        var ui = new GameUi(host, new GameAssets(files)) { SmallMaps = new SmallMapPictures(set.SmallMaps, log.Add) };
        var screens = new GameScreens2(ui, new PartyPanel(ui.Assets), state, world, new PartyInfoTownHoverTests.NoScreens());
        byte[]? first = null;
        uint[]? palette = null;
        host.OnPoll = poll =>
        {
            // (the screen's own colours are gone again once it closes)
            if (first is null)
            {
                first = ui.Canvas.Screen.Pixels.ToArray();
                atFirst?.Invoke(ui);
            }
            palette ??= ui.Canvas.Screen.Palette.ToArray();
            var phase = poll / Polls;
            if (poll % Polls == Polls - 1 && phase >= 1 && phase <= 2 * n)
            {
                var box = new byte[0x78 * 0x32];
                for (var i = 0; i < box.Length; i++)
                {
                    box[i] = ui.Canvas[0xC8 + i % 0x78, 0x12 + i / 0x78];
                }
                (phase <= n ? hovered : tabbed)[(phase - 1) % n] = box;
            }
        };
        screens.PartyInfo();
        return (log, hovered, tabbed, first!, palette!);
    }

    [Theory]
    [MemberData(nameof(Lands))]
    public void TheLandStandsInTheFrameWithItsProportionsAndEveryTownIsFoundOnItsDot(string name, int columns, int rows)
    {
        var area = SmallMapArea.Of(columns, rows);
        Assert.InRange(area.Width, 1, SmallMapArea.MostWidth);
        Assert.InRange(area.Height, 1, SmallMapArea.MostHeight);
        Assert.True(area.Width == SmallMapArea.MostWidth || area.Height == SmallMapArea.MostHeight);
        // a square is as wide as about three rows are high, to the nearest dot
        Assert.Equal(3.1, (double)area.Width / columns / ((double)area.Height / rows), 0.3);
        if (Run(WriteMod(columns, rows), area) is not var (log, hovered, tabbed, first, palette))
        {
            return;
        }
        Assert.Empty(log);
        Save(name, first, palette);
        for (var city = 0; city < Cities.Length; city++)
        {
            Assert.True(hovered[city].AsSpan().SequenceEqual(tabbed[city]), $"town {city}");
        }
        Assert.Equal(Cities.Length, tabbed.Select(Convert.ToBase64String).Distinct().Count());
        // a dot for every city: a lone one, or a ring; the first city's lies under the party's marker
        for (var city = 1; city < Cities.Length; city++)
        {
            var (x, y) = Square(city, columns, rows);
            var (dotX, dotY) = area.DotOf(x, y);
            Assert.Equal(SmallMapDots.DotColor, first[dotY * Screen.Width + dotX - (Cities[city].Size >= 6 ? 1 : 0)]);
        }
        // the land has sea, river, woods, hills and open land in it, each in a colour of its own
        Assert.Equal(5, SmallMapPicture.Dots(area, TerrainOf(Land(columns, rows))).Distinct().Count());
    }

    /// <summary>The game's own land has the game's own size there, and the dots of its corners stay inside.</summary>
    [Fact]
    public void ALandOfTheGamesSizeIsDrawnAsLargeAsTheGames()
    {
        var area = SmallMapArea.Of(327, 931);
        Assert.Equal((SmallMapArea.MostWidth, SmallMapArea.MostHeight), (area.Width, area.Height));
        Assert.Equal((area.X, area.Y), area.DotOf(0, 0));
        Assert.Equal((area.X + area.Width - 1, area.Y + area.Height - 1), area.DotOf(326, 930));
        Assert.Equal((area.X, area.Y + area.Height - 1), area.DotOf(-5, 4000));
        foreach (var (columns, rows) in new[] { (24, 60), (2000, 60), (24, 2000), (2000, 2000), (41, 77) })
        {
            var other = SmallMapArea.Of(columns, rows);
            Assert.InRange(other.X, SmallMapArea.FrameX, SmallMapArea.FrameX + SmallMapArea.FrameSide - other.Width);
            Assert.InRange(other.Y, SmallMapArea.FrameY, SmallMapArea.FrameY + SmallMapArea.FrameSide - other.Height);
            var last = other.SquaresUnder(other.Width - 1, other.Height - 1);
            Assert.Equal((columns, rows), (last.ColumnEnd, last.RowEnd));
        }
    }

    [Fact]
    public void AnAuthorsPictureStandsInItsPlaceWithTheSameDotsAndMarker()
    {
        const int Columns = 400, Rows = 1000;
        var area = SmallMapArea.Of(Columns, Rows);
        var folder = WriteMod(Columns, Rows, "land.png", world => Picture(Path.Combine(world, "land.png"), 4 * area.Width, 4 * area.Height));
        Assert.DoesNotContain(Checked(folder).Warnings, w => w.Contains("small map", StringComparison.Ordinal));
        // the window, four times as large, with the picture as large as it was made
        RgbaImage? window = null;
        const int Larger = 4;
        void Look(GameUi ui) => window = FrameCompositor.Compose(new HdRenderer(HdPack.Empty.WithLayer([.. ui.FullModPictures]))
            .Render(ui.Canvas.Screen, new DisplayRectangle(0, 0, Larger * Screen.Width, Larger * Screen.Height)), Larger * Screen.Width, Larger * Screen.Height);
        if (Run(folder, area, Look) is not var (log, hovered, tabbed, own, palette))
        {
            return;
        }
        if (Environment.GetEnvironmentVariable("DARKLANDS_SMALLMAP_SHOTS") is { Length: > 0 } shots)
        {
            PngCodec.Write(window!, Path.Combine(shots, "3b-f6-authors-picture-in-a-large-window.png"));
        }
        // more colours stand in the place of one dot than the small picture has there, and the towns' dots and the marker are on top
        uint At(int x, int y) => window!.Argb[y * window.Width + x];
        Assert.Contains(Enumerable.Range(0, area.Width * area.Height), i => At(Larger * (area.X + i % area.Width), Larger * (area.Y + i / area.Width))
            != At(Larger * (area.X + i % area.Width) + Larger - 1, Larger * (area.Y + i / area.Width) + Larger - 1));
        for (var i = 0; i < own.Length; i++)
        {
            if (own[i] == SmallMapDots.DotColor && i % Screen.Width >= area.X && i / Screen.Width >= area.Y)
            {
                Assert.Equal(palette[SmallMapDots.DotColor] & 0xFFFFFF, At(Larger * (i % Screen.Width) + 1, Larger * (i / Screen.Width) + 1) & 0xFFFFFF);
            }
        }
        var drawn = Run(WriteMod(Columns, Rows), area)!.Value;
        Assert.Empty(log);
        Save("authors-picture", own, palette);
        Save("authors-land-drawn", drawn.First, drawn.Palette);
        Assert.NotEqual(own, drawn.First);
        // everything the program puts on it, and the rest of the screen, is the same
        Assert.Equal(drawn.Hovered, hovered);
        Assert.Equal(drawn.Tabbed, tabbed);
        for (var i = 0; i < own.Length; i++)
        {
            var (x, y) = (i % Screen.Width, i / Screen.Width);
            if (x < area.X || x >= area.X + area.Width || y < area.Y || y >= area.Y + area.Height || drawn.First[i] == SmallMapDots.DotColor)
            {
                Assert.True(own[i] == drawn.First[i], $"{x},{y}");
            }
        }
    }

    /// <summary>
    /// Whatever is wrong with the picture, the mod plays, its author is told in words, and the screen is the drawn one, dot for dot.
    /// </summary>
    [Fact]
    public void APictureThatCannotBeShownGivesTheDrawnLand()
    {
        const int Columns = 400, Rows = 1000;
        var area = SmallMapArea.Of(Columns, Rows);
        var drawn = Run(WriteMod(Columns, Rows), area);
        void Nothing(string world) { }
        (string Name, Action<string> Make, string Told)[] cases =
        [
            ("none.png", Nothing, "the picture for the small map, \"none.png\", cannot be shown: the file is not there; the program draws the small map itself"),
            ("../land.png", Nothing, "\"smallMap\" must be the name of a PNG picture in the map's folder"),
            ("words.png", w => File.WriteAllText(Path.Combine(w, "words.png"), new string('x', 200)), "the file is not a PNG picture"),
            ("vast.png", w => Picture(Path.Combine(w, "vast.png"), 1000, 700), "it is 1000x700; the most is 960x960"),
        ];
        foreach (var (name, make, told) in cases)
        {
            var folder = WriteMod(Columns, Rows, name, make);
            var mod = Checked(folder);
            Assert.Empty(mod.Problems);
            Assert.Contains(mod.Warnings, w => w.Contains(told, StringComparison.Ordinal));
            Assert.Equal(drawn?.First, Run(folder, area)?.First);
        }
        // one whose first bytes are right and whose rest is not: found by reading it, at the check or, where the check has no reader, on the screen.
        //   (the programs give the check its reader when they start; it is one for the whole process, so this test gives it too, whatever ran before)
        Simulation.Mods.ModFigures.ReadPng = PngCodec.ReadSizeAndIndices;
        var broken = WriteMod(Columns, Rows, "broken.png", world =>
        {
            var file = Path.Combine(world, "broken.png");
            Picture(file, 4 * area.Width, 4 * area.Height);
            File.WriteAllBytes(file, File.ReadAllBytes(file)[..200]);
        });
        Assert.Contains(Checked(broken).Warnings, w => w.Contains("\"broken.png\", cannot be read", StringComparison.Ordinal)
            && w.Contains("the program draws the small map itself", StringComparison.Ordinal));
        if (Run(broken, area) is var (log, _, _, first, _))
        {
            Assert.Empty(log);
            Assert.Equal(drawn!.Value.First, first);
        }
        // the screen given the broken file all the same: no picture, and it is told once, however often the screen is opened
        ModPictures.ReadImage = path => { var image = PngCodec.Read(path); return (image.Width, image.Height, image.Argb); };
        var onScreen = new List<string>();
        var pictures = new SmallMapPictures(new Dictionary<string, string> { ["f-six:land"] = Path.Combine(broken, "world", "land", "broken.png") }, onScreen.Add);
        Assert.Null(pictures.Find("f-six:land", area, new uint[256], []));
        Assert.Null(pictures.Find("f-six:land", area, new uint[256], []));
        Assert.Contains("the program draws the land itself", Assert.Single(onScreen), StringComparison.Ordinal);
    }

    /// <summary>A picture that can be shown but does not suit the land: its author reads its size, what is odd and a size that suits.</summary>
    [Theory]
    [InlineData(400, 400, "is 400x400; the land is shown")]
    [InlineData(60, 12, "smaller than it is shown")]
    public void APictureThatDoesNotSuitTheLandIsTold(int width, int height, string told)
    {
        var folder = WriteMod(400, 260, "land.png", world => Picture(Path.Combine(world, "land.png"), width, height));
        Assert.Contains(Checked(folder).Warnings, w => w.Contains(told, StringComparison.Ordinal) && w.Contains("is a good size", StringComparison.Ordinal));
    }

    // ---- help ----

    private static ModFolder Checked(string folder) => ModFolder.From(ModFolders.Read(folder));

    private static Func<int, int, int> TerrainOf(string[] land)
    {
        var terrain = Content.Maps.MapTerrain.Parse(string.Join('\n', land), [])!;
        return (column, row) => terrain[column, row];
    }

    /// <summary>An author's picture: a green land under a dawn sky with a grid, so that nobody takes it for the drawn one.</summary>
    private static void Picture(string file, int width, int height)
    {
        var argb = new uint[width * height];
        for (var i = 0; i < argb.Length; i++)
        {
            var (x, y) = (i % width, i / width);
            var sea = x > width * (0.80 + 0.05 * Math.Sin(y * 11.0 / height)) || y < height * 0.08;
            var (r, g, b) = sea ? (30 + 40 * y / height, 60 + 60 * y / height, 170) : (110 + 90 * x / width, 90 + 70 * y / height, 60);
            if (x % 40 == 0 || y % 40 == 0)
            {
                (r, g, b) = (r * 3 / 4, g * 3 / 4, b * 3 / 4);
            }
            argb[i] = 0xFF000000u | (uint)(r << 16 | g << 8 | b);
        }
        PngCodec.Write(new RgbaImage(width, height, argb), file);
    }

    private static void Save(string name, byte[] pixels, uint[] palette)
    {
        if (Environment.GetEnvironmentVariable("DARKLANDS_SMALLMAP_SHOTS") is { Length: > 0 } folder)
        {
            Save(folder, "3b-f6-" + name, pixels, palette);
        }
    }

    /// <summary>A screen saved three times as large, for a person to look at.</summary>
    internal static void Save(string folder, string name, byte[] pixels, uint[] palette)
    {
        const int Factor = 3;
        Directory.CreateDirectory(folder);
        var argb = new uint[Screen.Width * Factor * Screen.Height * Factor];
        for (var i = 0; i < argb.Length; i++)
        {
            argb[i] = palette[pixels[i / (Screen.Width * Factor) / Factor * Screen.Width + i % (Screen.Width * Factor) / Factor]] | 0xFF000000u;
        }
        PngCodec.Write(new RgbaImage(Screen.Width * Factor, Screen.Height * Factor, argb), Path.Combine(folder, name + ".png"));
    }
}
