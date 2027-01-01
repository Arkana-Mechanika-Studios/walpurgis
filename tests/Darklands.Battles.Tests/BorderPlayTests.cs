using System.Globalization;
using Darklands.Content;
using Darklands.Core;
using Darklands.Core.World;
using Darklands.Platform;
using Darklands.Presentation;
using Darklands.Simulation.Maps;
using Darklands.Simulation.Mods;
using Darklands.Simulation.Overland;

namespace Darklands.Battles.Tests;

/// <summary>
/// A border between the game's own lands and a mod's map (docs/MODS.md "Borders between the lands"), played through the whole game loop on a
/// host without a window: the question at the border, staying and crossing, there and back on foot, a game saved on the other side, home by
/// ship, by night, and with the party walking on by itself. The map is made up; the player's game folder is only read.
/// With DARKLANDS_BORDER_SHOTS set to a folder the pictures a step x:shot-name names are saved there.
/// </summary>
public sealed class BorderPlayTests
{
    /// <summary>The border's square on the map, at its west edge, where the game would put a party some squares further east.</summary>
    private const int Column = 3, Row = 30;

    private static readonly OriginalBehaviour Fixed = OriginalBehaviour.Of(RulePreset.Fixed);

    // a wide stretch of open country of the game's own lands, without a place or water
    private static readonly Lazy<(int Column, int Row)> HomeSquare = new(() =>
    {
        var squares = MapSquares.For(GameData.For(GameFolder.Files!));
        return squares.FitSquares(squares.MainLand).First(s => s is { Column: > 80, Row: > 300 }
            && squares.Circle(s.Column, s.Row, 4).All(c => squares.KindOf(c.Column, c.Row) == SquareKind.Land));
    });

    private static string Home => string.Create(CultureInfo.InvariantCulture, $"[{HomeSquare.Value.Column}, {HomeSquare.Value.Row}]");

    // a mod with a small map of two towns, a ship and one border
    private static ModSet Mod(GameFiles files, string border, string more = "", string kinds = "\"world\"", bool sea = false)
    {
        var folder = Path.Combine(Path.GetTempPath(), "rw-border-play-" + Guid.NewGuid().ToString("N")[..8], "far-lands");
        try
        {
            var map = Directory.CreateDirectory(Path.Combine(folder, "world", "north")).FullName;
            File.WriteAllText(Path.Combine(folder, "mod.json"), $$"""
                { "spec": 1, "id": "far-lands", "name": "Far Lands", "description": "Made up.", "version": "1.0.0", "authors": ["a tester"], "licence": "CC0-1.0",
                  "engine": ">=1.3", "kinds": [{{kinds}}], {{more}} "maps": { "north": { } } }
                """);
            var rows = Enumerable.Range(0, 60).Select(_ => new string('_', 24).ToCharArray()).ToArray();
            foreach (var (column, row) in new[] { (18, 20), (12, 40) })
            {
                for (var y = row - 1; y <= row + 1; y++)
                {
                    Array.Fill(rows[y], '*', column - 1, 3);
                }
            }
            for (var y = 12; sea && y <= 24; y++)
            {
                // a bay below the map's north-west corner
                Array.Fill(rows[y], '~', 0, 15);
            }
            File.WriteAllText(Path.Combine(map, "terrain.txt"), string.Join("\n", rows.Select(r => new string(r))));
            File.WriteAllText(Path.Combine(map, "world.json"), $$"""
                { "id": "north", "number": 1, "name": "The North", "map": "terrain.txt",
                  "cities": [ { "id": "east", "name": "Eastham", "like": 12, "x": 18, "y": 20, "exit": [18, 23] },
                              { "id": "west", "name": "Westham", "like": 50, "x": 12, "y": 40, "exit": [12, 43] } ],
                  "crossings": [ { "city": "east", "homeCity": 0 } ], "places": [],
                  "borders": [ {{border}} ] }
                """);
            var set = ModSet.Load([ModFolders.Read(folder)], game: GameData.For(files));
            Assert.True(set.Played.Count == 1, string.Join("\n", set.Log));
            return set;
        }
        finally
        {
            Directory.Delete(Path.GetDirectoryName(folder)!, recursive: true);
        }
    }

    private static string Border(string more = "", int column = Column, int row = Row) =>
        string.Create(CultureInfo.InvariantCulture, $$"""{ "at": [{{column}}, {{row}}], "to": {{Home}}{{more}} }""");

    private sealed record Run(List<string> Seen, List<string> Log, string Saves)
    {
        public GameState? State { get; set; }
    }

    // plays the script: x:where writes down the land and the party's square, x:party the party, x:shift and x:no-shift hold and let go of
    // Shift, x:shot-<name> keeps the picture
    private static Run Play(GameFiles files, ModSet? mods, IEnumerable<string> script, StartAt? begin = null, string? saves = null, OriginalBehaviour? rules = null,
        bool comfort = false, Action<GameState>? first = null)
    {
        saves ??= Path.Combine(Path.GetTempPath(), "rw-border-saves-" + Guid.NewGuid().ToString("N")[..8]);
        var host = new RcPlayTests.RcHost(script);
        var game = new DarklandsGame(host, files)
        {
            Seed = () => 27, PartyTicks = () => 27, PlayOpening = false, ShowStartUp = false, SaveDirectory = saves, Behaviour = rules ?? Fixed,
            RecordedRules = true, StartAt = begin,
        };
        var run = new Run([], [], saves);
        game.Log = run.Log.Add;
        game.Ui.KeyboardCardMenus = true;
        game.Ui.ComfortInterface = comfort;
        if (mods is not null)
        {
            game.Mods = mods;
        }
        host.Reached = what =>
        {
            run.State = game.Playing ?? run.State;
            switch (what)
            {
                case "where":
                    run.Seen.Add(Where(game.Playing!));
                    break;
                case "party":
                    run.Seen.Add(string.Join(", ", game.Playing!.Party.Slots.Select(m => m.ShortName)) + " " + game.Playing.Party.Purse);
                    break;
                case "town":
                    run.Seen.Add(game.Playing!.Here?.Name ?? "");
                    break;
                case "screen":
                    run.Seen.Add(Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(host.Shown!.Value.Pixels)));
                    break;
                case "shift" or "no-shift":
                    host.ShiftHeld = what == "shift";
                    break;
                case "first":
                    first!(game.Playing!);
                    break;
                default:
                    Save(what, host.Shown!.Value);
                    break;
            }
        };
        game.Run();
        return run;
    }

    private static string Where(GameState state) =>
        string.Create(CultureInfo.InvariantCulture, $"{state.Data.Map?.FullName ?? "home"} {state.MapPosition.X},{state.MapPosition.Y}");

    private static void Save(string name, (byte[] Pixels, uint[] Palette) shown)
    {
        if (Environment.GetEnvironmentVariable("DARKLANDS_BORDER_SHOTS") is not { Length: > 0 } folder)
        {
            return;
        }
        const int Factor = 3;
        Directory.CreateDirectory(folder);
        var argb = new uint[Screen.Width * Factor * Screen.Height * Factor];
        for (var i = 0; i < argb.Length; i++)
        {
            var (x, y) = (i % (Screen.Width * Factor) / Factor, i / (Screen.Width * Factor) / Factor);
            argb[i] = shown.Palette[shown.Pixels[y * Screen.Width + x]] | 0xFF000000u;
        }
        Darklands.Rendering.PngCodec.Write(new Darklands.Rendering.RgbaImage(Screen.Width * Factor, Screen.Height * Factor, argb), Path.Combine(folder, name + ".png"));
    }

    // on the travel map, so many squares east of the border at home, or on the map
    private static StartAt OnTheRoad(int east, int hour = 9, bool onTheMap = false) => StartAt.FromScenario(new Simulation.GameScenario
    {
        Card = Simulation.CardDispatcher.OverlandMap, PreviousCard = Simulation.CardDispatcher.OverlandMap, Hour = hour, DayOfYear = 130, Title = "the road",
        Map = onTheMap ? "far-lands:north" : null,
        MapSquare = onTheMap ? [Column + east, Row] : [HomeSquare.Value.Column + east, HomeSquare.Value.Row],
    });

    private const string Left = "c:4B00", Right = "c:4D00";

    private static IEnumerable<string> Steps(string key, int count) => Enumerable.Range(0, count).SelectMany(_ => new[] { key, "w:4" });

    // where the party comes out on each side
    private static (string There, string Back) Out(GameFiles files, ModSet mods, int atColumn = Column, int atRow = Row)
    {
        var data = GameData.With(files, mods.Records);
        string Of(MapSquares squares, string land, int column, int row)
        {
            var (x, y) = LandBorders.ComesOut(squares, (column, row), new HashSet<(int, int)> { (column, row) })!.Value;
            return string.Create(CultureInfo.InvariantCulture, $"{land} {x},{y}");
        }
        return (Of(MapSquares.OfMap(data.MapWorld("far-lands:north")!), "far-lands:north", atColumn, atRow), Of(MapSquares.For(data), "home", HomeSquare.Value.Column, HomeSquare.Value.Row));
    }

    private static readonly string[] Begin = ["w:60", "k:space", "w:60"];

    /// <summary>
    /// The whole way: the question at the border; "stay" leaves the party beside the square, which it then walks over without being asked;
    /// asked anew once it comes back, it crosses and stands beside the other square, near the map's edge; saved there, loaded, and home on
    /// foot.
    /// </summary>
    [Fact]
    public void ThereAndBackOnFootSavedAndLoadedBetween()
    {
        if (GameFolder.Files is not { } files)
        {
            return;
        }
        var mods = Mod(files, Border());
        var (there, back) = Out(files, mods);
        var (column, row) = HomeSquare.Value;
        string At(int east) => string.Create(CultureInfo.InvariantCulture, $"home {column + east},{row}");
        var run = Play(files, mods, [.. Begin, "x:where", "x:shot-map", .. Steps(Left, 4), "w:60", "x:shot-text", "k:space", "w:60", "x:shot-card", "x:where",
            // stay, then over the square and on to the west
            "k:2", "w:60", "x:where", "x:shot-stayed", .. Steps(Left, 4), "x:where", .. Steps(Left, 16), "x:where",
            // and back onto it: asked again
            .. Steps(Right, 4), "w:60", "x:where", "k:space", "w:60", "k:1", "w:100", "x:where", "x:shot-there", "x:party",
            "c:1F00", "w:30", "k:enter", "w:100", "x:where"], OnTheRoad(1));
        Assert.Equal([At(1), At(1), At(1), At(0), At(-1), At(-1), there, run.Seen[7], there], run.Seen);
        Assert.Contains(run.Log, l => l.StartsWith("the party comes to [", StringComparison.Ordinal) && l.EndsWith(", The North", StringComparison.Ordinal));

        string[] load = ["k:t", "w:40", "k:l", "w:80"];
        // (a loaded party stands a row lower, as in the original game; the border is west of it)
        var home = Play(files, mods, [.. load, "x:party", "x:where"], saves: run.Saves);
        Assert.Equal(run.Seen[7], home.Seen[0]);
        Assert.StartsWith("far-lands:north ", home.Seen[1], StringComparison.Ordinal);
        // without the mod the game goes on at home, in the town nearest to the border
        var without = Play(files, null, [.. load, "k:space", "w:60", "x:town", "x:party"], saves: run.Saves);
        var state = new GameState(new Core.Randomness.MscRandom(1));
        state.Locations.AddRange(GameData.For(files).World.CreateLocations());
        Assert.Equal([state.Locations[Core.Rules.LocationRules.NearestCity(state, column + 1, row)].Name, run.Seen[7]], without.Seen);

        // from the map back home, where the party does not bounce: it may stand, and walk on
        var again = Play(files, mods, [.. Begin, "x:where", .. Steps(Left, 14), "w:60", "k:space", "w:60", "x:shot-card-back", "k:1", "w:100", "x:where", "w:100", "x:where"], OnTheRoad(1, onTheMap: true));
        Assert.Equal([string.Create(CultureInfo.InvariantCulture, $"far-lands:north {Column + 1},{Row}"), back, back], again.Seen);
    }

    /// <summary>
    /// To the map on foot and home by a ship a card sends: it lands in the town nearest to the border, from where the party counts as having
    /// left. There the way on foot is open as before.
    /// </summary>
    [Fact]
    public void ByABorderAndHomeByShip()
    {
        if (GameFolder.Files is not { } files)
        {
            return;
        }
        const string Ship = """
            "mapEvents": [ { "id": "boat", "at": { "world": "north", "square": [5, 29] }, "within": 0, "card": 366 } ],
            "cards": [ { "number": 366, "savesAs": 12, "pages": [ { "id": "a", "text": "A boat.", "do": { "sail": "home" }, "otherwise": 12 } ] } ],
            """;
        var mods = Mod(files, Border(), Ship, "\"world\", \"cards\"");
        var run = Play(files, mods, [.. Begin, .. Steps(Left, 4), "w:60", "k:space", "w:60", "k:1", "w:100", "x:where", .. Steps(Right, 60), "w:60", "k:space", "w:1500", "x:shot-boat-after", "x:where", "x:town"],
            OnTheRoad(1));
        var state = new GameState(new Core.Randomness.MscRandom(1));
        state.Locations.AddRange(GameData.For(files).World.CreateLocations());
        var nearest = Core.Rules.LocationRules.NearestCity(state, HomeSquare.Value.Column + 1, HomeSquare.Value.Row);
        Assert.Equal(Out(files, mods).There, run.Seen[0]);
        Assert.True(run.Seen[1].StartsWith("home ", StringComparison.Ordinal), string.Join("\n", run.Log));
        Assert.Equal(state.Locations[nearest].Name, run.Seen[2]);
    }

    /// <summary>A card of the story on the border's own square comes first; the border asks at the next step onto it.</summary>
    [Fact]
    public void ACardOnTheSquareComesFirst()
    {
        if (GameFolder.Files is not { } files)
        {
            return;
        }
        var story = $$"""
            "mapEvents": [ { "id": "stone", "at": {{Home}}, "within": 0, "card": 366 } ],
            "cards": [ { "number": 366, "savesAs": 12, "pages": [ { "id": "a", "text": "An old stone.", "next": 12 } ] } ],
            """;
        var mods = Mod(files, Border(), story, "\"world\", \"cards\"");
        // (after a card the original puts the party a row lower: the border is right above it)
        var run = Play(files, mods, [.. Begin, .. Steps(Left, 4), "w:60", "x:shot-stone", "k:space", "w:100", "x:where", .. Steps("c:4800", 12), "w:60", "x:shot-after-stone", "k:space", "w:60", "k:1",
            "w:100", "x:where"], OnTheRoad(1));
        var (column, row) = HomeSquare.Value;
        Assert.Equal([string.Create(CultureInfo.InvariantCulture, $"home {column},{row + 1}"), Out(files, mods).There], run.Seen);
    }

    /// <summary>
    /// A party stands exactly where it comes out: for every square of a small map that can be a border by the check's own rule, and for every
    /// square a party can stand on, on maps of several sizes, at every edge. The game's own way of putting a party down stays as it was.
    /// </summary>
    [Fact]
    public void EverySquareOfAMapIsStoodOnExactly()
    {
        static (int Column, int Row) Stands(int width, int height, int column, int row, bool exactly)
        {
            // (a party is given the square above the one it stands on)
            var (viewColumn, top, rows, x, y) = OverlandScreen.Placing(width, height, column, row - 1, exactly);
            Assert.InRange(rows, exactly ? 1 : 0, 0x53);
            return WorldMap.CellAt(x + viewColumn * WorldMap.TileWidth, y + (top + rows) * WorldMap.RowHeight);
        }
        foreach (var (width, height) in new[] { (24, 60), (40, 131), (120, 220), (320, 952) })
        {
            for (var row = 6; row <= height - 2; row++)
            {
                for (var column = 1; column <= width - 2; column++)
                {
                    Assert.Equal((column, row), Stands(width, height, column, row, exactly: true));
                    // the original's: right but for the first columns, and never above row 17
                    var (x, y) = Stands(width, height, column, row, exactly: false);
                    Assert.Equal(Math.Max(row, 17), y);
                    Assert.True(column >= 8 ? x == column : x is 8 or 9, $"{width} by {height}: [{column}, {row}] is [{x}, {y}]");
                }
            }
        }
        if (GameFolder.Files is not { } files)
        {
            return;
        }
        // in the game's own lands one city's exit lies so high, Vordingborg's: who leaves it stands where the original puts him
        var (exitColumn, exitRow) = Enumerable.Range(0, 92).Select(city => MapSquares.ExitOf(WorldData.Load(files), city)).Single(exit => exit.Y < 16);
        Assert.Equal((163, 13), (exitColumn, exitRow));
        Assert.Equal((163, 17), Stands(320, 952, exitColumn, exitRow + 1, exactly: false));
        var mods = Mod(files, Border(), sea: true);
        var squares = MapSquares.OfMap(GameData.With(files, mods.Records).MapWorld("far-lands:north")!);
        var asked = 0;
        for (var row = 0; row < squares.Height; row++)
        {
            for (var column = 0; column < squares.Width; column++)
            {
                var only = new HashSet<(int, int)> { (column, row) };
                if (BorderSquare.WhyNot(squares, column, row, only) is null)
                {
                    asked++;
                    var (x, y) = LandBorders.ComesOut(squares, (column, row), only)!.Value;
                    Assert.Equal((x, y), Stands(squares.Width, squares.Height, x, y, exactly: true));
                    Assert.Equal(SquareKind.Land, squares.KindOf(x, y));
                }
            }
        }
        Assert.True(asked > 500, $"{asked} squares");
    }

    /// <summary>The same in the game itself, over borders along all four edges, and for a Try that begins that high on the map.</summary>
    [Theory]
    [InlineData(10, 7)]
    [InlineData(10, 10)]
    [InlineData(10, 14)]
    [InlineData(10, 16)]
    [InlineData(10, 17)]
    [InlineData(2, 7)]
    [InlineData(3, 8)]
    [InlineData(21, 9)]
    [InlineData(2, 30)]
    [InlineData(21, 30)]
    [InlineData(2, 56)]
    [InlineData(10, 56)]
    [InlineData(21, 56)]
    public void AtEveryEdgeThePartyStandsWhereItComesOut(int column, int row)
    {
        if (GameFolder.Files is not { } files)
        {
            return;
        }
        var mods = Mod(files, Border(column: column, row: row));
        var there = Out(files, mods, column, row).There;
        // (after a while of standing it is still there)
        var run = Play(files, mods, [.. Begin, .. Steps(Left, 4), "w:60", "k:space", "w:60", "k:1", "w:100", "x:where", $"x:shot-edge-{column}-{row}", "w:100", "x:where"], OnTheRoad(1));
        Assert.Equal([there, there], run.Seen);
        var begun = Play(files, mods, [.. Begin, "x:where"], StartAt.FromScenario(new Simulation.GameScenario
        {
            Card = Simulation.CardDispatcher.OverlandMap, PreviousCard = Simulation.CardDispatcher.OverlandMap, Hour = 9, DayOfYear = 130, Title = "the Try",
            Map = "far-lands:north", MapSquare = [column, row],
        }));
        Assert.Equal([string.Create(CultureInfo.InvariantCulture, $"far-lands:north {column},{row}")], begun.Seen);
    }

    /// <summary>
    /// A border on a strip of land above a bay: the party comes out on the strip, not in the water below, and can walk there.
    /// </summary>
    [Fact]
    public void AboveABayThePartyComesOutOnLand()
    {
        if (GameFolder.Files is not { } files)
        {
            return;
        }
        var mods = Mod(files, Border(column: 6, row: 9), sea: true);
        var there = Out(files, mods, 6, 9).There;
        var run = Play(files, mods, [.. Begin, .. Steps(Left, 4), "w:60", "k:space", "w:60", "k:1", "w:100", "x:where", "x:shot-bay", .. Steps("c:5000", 40), "x:where", .. Steps(Right, 40), "x:where"],
            OnTheRoad(1));
        Assert.Equal(there, run.Seen[0]);
        var (below, east) = (Square(run.Seen[1]), Square(run.Seen[2]));
        Assert.InRange(below.Row, Square(there).Row + 1, 11);
        Assert.True(east.Column > below.Column, run.Seen[2]);
    }

    private static (int Column, int Row) Square(string seen)
    {
        var at = seen[(seen.LastIndexOf(' ') + 1)..].Split(',');
        return (int.Parse(at[0], CultureInfo.InvariantCulture), int.Parse(at[1], CultureInfo.InvariantCulture));
    }

    /// <summary>
    /// A click on a portrait beside the question opens the character sheet, as the function key does; then the question stands as before.
    /// </summary>
    [Fact]
    public void APortraitOpensTheSheetAtTheQuestion()
    {
        if (GameFolder.Files is not { } files)
        {
            return;
        }
        var mods = Mod(files, Border());
        var run = Play(files, mods, [.. Begin, .. Steps(Left, 4), "w:60", "k:space", "w:60", "m:30,20", "w:4", "l:", "w:60", "x:screen", "x:shot-sheet", "k:esc", "w:60", "x:screen", "x:shot-after-sheet",
            "c:3B00", "w:60", "x:screen", "x:shot-sheet-key", "k:esc", "w:60", "x:screen", "k:1", "w:100", "x:where"], OnTheRoad(1));
        Assert.Equal(run.Seen[2], run.Seen[0]);
        Assert.Equal(run.Seen[3], run.Seen[1]);
        Assert.NotEqual(run.Seen[0], run.Seen[1]);
        Assert.Equal(Out(files, mods).There, run.Seen[4]);
    }

    /// <summary>
    /// By night the same is asked, with the author's words and picture; Esc and a click beside the lines do not take the party over.
    /// </summary>
    [Fact]
    public void ByNightWithTheAuthorsWords()
    {
        if (GameFolder.Files is not { } files)
        {
            return;
        }
        var mods = Mod(files, Border(""", "cardBack": { "text": "The road climbs to a pass. Beyond it lies $land.", "cross": "...over the pass.", "stay": "...not today.", "picture": "xmtrange" }"""));
        var run = Play(files, mods, [.. Begin, .. Steps(Left, 4), "w:60", "x:shot-night-text", "k:space", "w:60", "x:shot-night", "k:esc", "w:30", "x:where", "k:1", "w:100", "x:where", "x:shot-night-there"], OnTheRoad(1, hour: 23));
        Assert.StartsWith("home ", run.Seen[0], StringComparison.Ordinal);
        Assert.Equal(Out(files, mods).There, run.Seen[1]);
    }

    /// <summary>The party that walks on by itself (the Comfort interface) stops at the question, and stands still after "stay".</summary>
    [Fact]
    public void WalkingOnStopsAtTheBorder()
    {
        if (GameFolder.Files is not { } files)
        {
            return;
        }
        var mods = Mod(files, Border());
        var (column, row) = HomeSquare.Value;
        var run = Play(files, mods, [.. Begin, "x:shift", Left, "w:10", "x:no-shift", "w:400", "x:where", "k:space", "w:60", "k:2", "w:200", "x:where", "x:shift", Left, "w:10", "x:no-shift", "w:400", "x:where"],
            OnTheRoad(2), comfort: true);
        var beside = string.Create(CultureInfo.InvariantCulture, $"home {column + 1},{row}");
        Assert.Equal((beside, beside), (run.Seen[0], run.Seen[1]));
        // and the next time it is told to walk on it goes over the square and away
        Assert.True(int.Parse(run.Seen[2].Split(' ', ',')[1], CultureInfo.InvariantCulture) < column, run.Seen[2]);
    }

    /// <summary>
    /// With the Original rules, and in a game without the mod, the square is the land it always was, to the last byte of the picture.
    /// </summary>
    [Fact]
    public void WithTheOriginalRulesNobodyAsks()
    {
        if (GameFolder.Files is not { } files)
        {
            return;
        }
        string[] script = [.. Begin, "x:screen", .. Steps(Left, 30), "x:where", "x:screen"];
        var original = OriginalBehaviour.Original;
        var plain = Play(files, null, script, OnTheRoad(1), rules: original).Seen;
        Assert.Equal(plain, Play(files, Mod(files, Border()), script, OnTheRoad(1), rules: original).Seen);
        // with the Fixed rules a mark of the border's is all that is new, and it may be left out
        Assert.NotEqual(Play(files, null, script, OnTheRoad(1)).Seen[0], Play(files, Mod(files, Border()), script, OnTheRoad(1)).Seen[0]);
        Assert.Equal(Play(files, null, script, OnTheRoad(1)).Seen[0], Play(files, Mod(files, Border(", \"mark\": false")), script, OnTheRoad(1)).Seen[0]);
    }

    /// <summary>A party that is hunted and has much going on crosses with what is its own, as by ship.</summary>
    [Fact]
    public void AHuntedPartyCrossesAsByShip()
    {
        if (GameFolder.Files is not { } files)
        {
            return;
        }
        var mods = Mod(files, Border());
        List<string>? before = null;
        static List<string> Own(GameState s) => [.. s.Events.All().Where(e => Core.Events.TravellingEvents.Travels(e.Event)).Select(e => $"{e.Event.Kind:X} {e.Event.Value} {e.Event.End}").Order()];
        var run = Play(files, mods, [.. Begin, "x:first", .. Steps(Left, 4), "w:60", "k:space", "w:60", "k:1", "w:100", "x:where"], OnTheRoad(1), first: s =>
        {
            s.Party.Fame = -500;
            before = Own(s);
        });
        Assert.Equal(Out(files, mods).There, run.Seen[0]);
        Assert.Equal(-500, run.State!.Party.Fame);
        Assert.Equal(before, Own(run.State));
    }
}
