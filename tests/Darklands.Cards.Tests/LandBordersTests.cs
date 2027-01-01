using System.Globalization;
using Darklands.Content;
using Darklands.Content.Maps;
using Darklands.Core;
using Darklands.Core.Lands;
using Darklands.Core.World;
using Darklands.Simulation;
using Darklands.Simulation.Maps;
using Darklands.Simulation.Mods;
using Darklands.Simulation.Overland;

namespace Darklands.Cards.Tests;

/// <summary>
/// The borders between the game's own lands and the made-up map (<see cref="MadeUpMap"/>), docs/MODS.md "Borders between the lands": how they
/// are written, what the check says of them, where the party comes out, when it is asked, and what it brings along.
/// </summary>
public sealed class LandBordersTests
{
    private static readonly OriginalBehaviour Fixed = OriginalBehaviour.Of(RulePreset.Fixed);

    private static readonly GameFiles? Files =
        Darklands.Platform.LocalPaths.Get("game", "DARKLANDS_DIR") is { } folder && GameFiles.IsGameFolder(folder) ? new GameFiles(folder) : null;

    /// <summary>The border's square on the made-up map, on open land.</summary>
    private const int Column = 5, Row = 30;

    // open country of the game's own lands, a few squares from a road
    private static readonly Lazy<(int Column, int Row)> HomeSquare = new(() =>
    {
        var squares = MapSquares.For(GameData.For(Files!));
        return squares.FitSquares(squares.MainLand).First(s => s is { Column: > 60, Row: > 200 } && squares.Map.TerrainAt(s.Column, s.Row) != Terrain.Road
            && MapSquares.Beside(s.Column, s.Row).Any(b => squares.KindOf(b.Column, b.Row) == SquareKind.Land && squares.Map.TerrainAt(b.Column, b.Row) == Terrain.Road
                && squares.CanStand(b.Column, b.Row + 1)));
    });

    private static string Square((int Column, int Row) s) => string.Create(CultureInfo.InvariantCulture, $"[{s.Column}, {s.Row}]");

    private static string Home => Square(HomeSquare.Value);

    // the made-up map with these borders in its file, in a mod of that name
    private static string Folder(string borders, string manifest = "{ }", string more = "", string mod = MadeUpMap.Mod, string crossings = "")
    {
        var world = MadeUpMap.World().Replace("\"places\": [", $"{crossings} \"borders\": [{borders}], \"places\": [", StringComparison.Ordinal);
        var written = MadeUpMap.Write(world, manifest: MadeUpMap.Manifest(manifest, more).Replace($"\"id\": \"{MadeUpMap.Mod}\"", $"\"id\": \"{mod}\"", StringComparison.Ordinal));
        if (mod == MadeUpMap.Mod)
        {
            return written;
        }
        var folder = Path.Combine(Path.GetDirectoryName(written)!, mod);
        Directory.Move(written, folder);
        return folder;
    }

    private static string OneBorder => $$"""{ "at": [{{Column}}, {{Row}}], "to": {{Home}} }""";

    private static (GameData Data, ModSet Set) Played(params string[] folders)
    {
        var set = ModSet.Load(folders.Select(f => ModFolders.Read(f)), game: GameData.For(Files!));
        Assert.True(set.Played.Count == folders.Length, string.Join("\n", set.Log));
        return (GameData.With(Files!, set.Records), set);
    }

    // a game at home on the road at that square
    private static GameState OnTheRoad((int Column, int Row) at, OriginalBehaviour? rules = null)
    {
        var state = NewGame.Quickstart(GameData.For(Files!).Original.World, 5);
        state.Data = GameData.For(Files!).Original.World;
        state.Behaviour = rules ?? Fixed;
        (state.CurrentLocation, state.PreviousCard, state.CurrentCard) = (GameState.Wilderness, CardDispatcher.OverlandMap, CardDispatcher.OverlandMap);
        state.MapPosition = new(at.Column, at.Row);
        state.City = state.Data.LoadCity(0);
        return state;
    }

    private static CardContext Context(GameState state) => new(state, (WorldData)state.Data, new ScriptedScreen(0)) { PersonalNames = CardHarness.PersonalNames };

    // over the border at that square, as the game takes the party there
    private static BorderWay Cross(GameState state, LandBorders borders, (int Column, int Row) at)
    {
        state.MapPosition = new(at.Column, at.Row);
        var way = borders.At(at.Column, at.Row);
        Assert.NotNull(way);
        var (column, row) = borders.ComesOutAt(way)!.Value;
        Assert.True(Context(state).WalkTo(borders.FilesOf(way)!, new MapPosition(column, row - 1)));
        return way;
    }

    // ---- the file ----

    [Theory]
    [InlineData("""{ "at": [5, 30], "to": [1, 2, 3] }""", "border 1: \"to\" must be a square of the game's own lands")]
    [InlineData("""{ "to": [152, 410] }""", "border 1: \"at\" must be the square of this map it is on")]
    [InlineData("""{ "at": [90, 30], "to": [152, 410] }""", "border 1: the square [90, 30] is off the map, which has 40 by 64 squares")]
    [InlineData("""{ "at": [5, 30], "to": { "world": "northland", "square": [8, 30] } }""", "border 1: it leads to this same map")]
    [InlineData("""{ "at": [5, 30], "to": { "world": "southland", "square": [8, 30] } }""", "the mod has no map \"southland\"")]
    [InlineData("""{ "at": [5, 30], "to": [152, 410], "mark": 3 }""", "\"mark\" is true")]
    [InlineData("""{ "at": [5, 30], "to": [152, 410], "mark": "mod:other/none.png" }""", "\"mark\": ")]
    [InlineData("""{ "at": [5, 30], "to": [152, 410], "card": "Go" }""", "\"card\" must be an object")]
    [InlineData("""{ "at": [5, 30], "to": [152, 410], "card": { "cross": "" } }""", "\"cross\" must be a text")]
    [InlineData("""{ "at": [5, 30], "to": [152, 410], "cardBack": { "text": "Grüß Gott" } }""", "\"cardBack\": \"text\": the text may hold printable ASCII")]
    [InlineData("""{ "at": [5, 30], "to": [152, 410], "card": { "picture": 900 } }""", "the game has no picture 900")]
    public void AWrongBorderIsSaid(string border, string problem)
    {
        var problems = ModFolder.From(ModFolders.Read(Folder(border))).Problems;
        Assert.Contains(problems, p => p.StartsWith($"{MadeUpMap.Mod}: map \"northland\": ", StringComparison.Ordinal) && p.Contains(problem, StringComparison.Ordinal));
    }

    /// <summary>What the format may say one day is not read now, and the author is told; a file without borders is read as before.</summary>
    [Fact]
    public void AWordOfTheFutureIsNotRead()
    {
        var mod = ModFolder.From(ModFolders.Read(Folder("""{ "at": [5, 30], "to": [152, 410], "ask": false }""")));
        Assert.Empty(mod.Problems);
        Assert.Contains(mod.Warnings, w => w.Contains("border 1 has \"ask\", which this program does not read", StringComparison.Ordinal));
        Assert.Empty(MadeUpMap.Read(MadeUpMap.Write()).Borders);
    }

    /// <summary>The author's words, each with its key for the translators, and the pictures.</summary>
    [Fact]
    public void TheAuthorsWordsHaveTheirKeys()
    {
        var mod = ModFolder.From(ModFolders.Read(Folder("""
            { "at": [5, 30], "to": [152, 410], "mark": false, "card": { "text": "To $land?", "stay": "No.", "picture": 140 }, "cardBack": { "cross": "Home!", "picture": "xmtrange" } }
            """)));
        Assert.Empty(mod.Problems);
        var border = Assert.Single(mod.Borders);
        Assert.Equal((false, "path", "xmtrange"), (border.Mark, border.Here.Card.Picture, border.There.Card.Picture));
        Assert.Equal([("mod:test-land/map-northland-border-5-30", "To $land?"), ("mod:test-land/map-northland-border-5-30-stay", "No."),
            ("mod:test-land/map-northland-border-5-30-back-cross", "Home!")], ModTextKeys.OfBorders(mod.Borders).Select(t => (t.Key, t.Words)));
    }

    // ---- the check ----

    // what the check says of the made-up map with these borders: the problems, then the warnings
    private static (string Problems, string Warnings) Said(string borders, string manifest = "{ }")
    {
        var set = ModSet.Load([ModFolders.Read(Folder(borders, manifest))], game: GameData.For(Files!));
        // (a mod that is left out is so for what the log says)
        return (set.Played.Count == 0 ? string.Join("\n", set.Log) : "", string.Join("\n", Assert.Single(set.Mods).Warnings));
    }

    /// <summary>Water, the rim, a town's ground and a second border on a square are refused, here and on the other side.</summary>
    [Fact]
    public void WhereThereCanBeNoBorder()
    {
        if (Files is null)
        {
            return;
        }
        string At(int column, int row) => Said($$"""{ "at": [{{column}}, {{row}}], "to": {{Home}} }""").Problems;
        Assert.Contains("border 1: the square [31, 10] is in the sea", At(31, 10), StringComparison.Ordinal);
        Assert.Contains("border 1: the square [20, 12] is a city's or a place's own ground", At(20, 12), StringComparison.Ordinal);
        Assert.Contains("border 1: the square [5, 1] is at the map's rim", At(5, 1), StringComparison.Ordinal);
        string To(string square) => Said($$"""{ "at": [5, 30], "to": {{square}} }""").Problems;
        Assert.Contains("border 1: its other square, [0, 100] of the game's own lands, is ", To("[0, 100]"), StringComparison.Ordinal);
        Assert.Contains("border 1: its other square, [500, 100] of the game's own lands, is off the map, which has ", To("[500, 100]"), StringComparison.Ordinal);
        Assert.Contains($"border 2: another border of this mod is on [5, 30] of \"{MadeUpMap.FullName}\" already",
            Said($$"""{{OneBorder}}, { "at": [5, 30], "to": {{Square((HomeSquare.Value.Column + 8, HomeSquare.Value.Row))}} }""").Problems, StringComparison.Ordinal);
        Assert.Equal("", Said(OneBorder).Problems);
    }

    /// <summary>A border is a way in: nothing else is asked for, and the towns are reached from it. An island it leads to is said.</summary>
    [Fact]
    public void ABorderIsAWayIn()
    {
        if (Files is null)
        {
            return;
        }
        var (problems, warnings) = Said(OneBorder);
        Assert.Equal("", problems);
        Assert.DoesNotContain("nobody can come here", problems, StringComparison.Ordinal);
        Assert.DoesNotContain("the party can reach", warnings, StringComparison.Ordinal);
        Assert.DoesNotContain("border", warnings, StringComparison.Ordinal);
        // from the island's own side: a town is there, and the ships of its docks lead on
        Assert.DoesNotContain("the party can reach", Said($$"""{ "at": [34, 37], "to": {{Home}} }""").Warnings, StringComparison.Ordinal);
    }

    /// <summary>Two maps joined only to each other are out of the party's reach; a way into one of them is enough for both.</summary>
    [Fact]
    public void TwoMapsJoinedOnlyToEachOtherAreOutOfReach()
    {
        if (Files is null)
        {
            return;
        }
        var folder = TwoMaps(way: "");
        Assert.Equal(2, ModSet.Load([ModFolders.Read(folder)], game: GameData.For(Files)).Log.Count(p => p.Contains("nobody can come here", StringComparison.Ordinal)));
        var (data, set) = Played(TwoMaps(way: $$""", { "at": [5, 40], "to": {{Home}} }"""));
        Assert.Equal(2, data.ModMaps.Count);
        Assert.DoesNotContain(set.Mods[0].Warnings, w => w.Contains("border", StringComparison.Ordinal));
    }

    // a mod with the made-up map twice, a border between the two, and maybe another one
    private static string TwoMaps(string way)
    {
        var folder = Folder($$"""{ "at": [5, 30], "to": { "world": "southland", "square": [3, 30] } }{{way}}""");
        var south = Directory.CreateDirectory(Path.Combine(folder, "world", "southland")).FullName;
        File.WriteAllText(Path.Combine(south, "terrain.txt"), string.Join("\n", MadeUpMap.Land()) + "\n");
        File.WriteAllText(Path.Combine(south, "world.json"), MadeUpMap.World().Replace("\"northland\", \"number\": 3", "\"southland\", \"number\": 4", StringComparison.Ordinal)
            .Replace("The Northland", "The Southland", StringComparison.Ordinal));
        File.WriteAllText(Path.Combine(folder, "mod.json"), MadeUpMap.Manifest("{ }, \"southland\": { }"));
        return folder;
    }

    // ---- where the party comes out ----

    /// <summary>
    /// From squares all over the game's own map: the party comes out on free land it can walk to from there, near, on a road where there is
    /// one as near, and never where it would come back at once.
    /// </summary>
    [Fact]
    public void ThePartyComesOutBesideTheBorder()
    {
        if (Files is null)
        {
            return;
        }
        var squares = MapSquares.For(GameData.For(Files));
        var (asked, onRoads) = (0, 0);
        for (var row = 8; row < squares.Height; row += 47)
        {
            for (var column = 1; column < squares.Width; column += 9)
            {
                IReadOnlySet<(int, int)> borders = new HashSet<(int, int)> { (column, row), (column + 1, row) };
                if (!squares.CanStand(column, row) || LandBorders.ComesOut(squares, (column, row), borders) is not var (outColumn, outRow))
                {
                    continue;
                }
                asked++;
                Assert.Equal(SquareKind.Land, squares.KindOf(outColumn, outRow));
                Assert.DoesNotContain((outColumn, outRow), borders);
                Assert.DoesNotContain((outColumn, outRow + 1), borders);
                Assert.True(squares.CanWalkTo(outColumn, outRow, (column, row)));
                onRoads += squares.Map.TerrainAt(outColumn, outRow) == Terrain.Road ? 1 : 0;
            }
        }
        Assert.True(asked > 100 && onRoads > 5, $"{asked} squares, {onRoads} on a road");
        var (homeColumn, homeRow) = LandBorders.ComesOut(squares, HomeSquare.Value, new HashSet<(int, int)> { HomeSquare.Value })!.Value;
        Assert.Equal(Terrain.Road, squares.Map.TerrainAt(homeColumn, homeRow));
    }

    // ---- when the party is asked ----

    private static LandBorders BordersOf(GameState state, (GameData Data, ModSet Set) mods, Func<string, bool>? open = null, Action<string, Exception>? failed = null) =>
        new(mods.Set.Borders, state, mods.Data, open, failed);

    /// <summary>
    /// Asked at the step onto the square; who stays may walk over it, and is asked again once he has left it, or has gone further away than
    /// the squares beside it. Who stands there as the map opens is not asked before he has left it.
    /// </summary>
    [Fact]
    public void WhoStaysIsNotAskedAgainBeforeTheSquareIsLeft()
    {
        if (Files is null)
        {
            return;
        }
        var mods = Played(Folder(OneBorder));
        var (column, row) = HomeSquare.Value;
        var borders = BordersOf(OnTheRoad((column, row)), mods);
        var beside = MapSquares.Beside(column, row).First();
        var further = MapSquares.Beside(beside.Column, beside.Row).First(s => s != (column, row) && !MapSquares.Beside(column, row).Contains(s));
        bool Asks((int Column, int Row) at) => borders.At(at.Column, at.Row) is not null;

        borders.Begin(beside.Column, beside.Row);
        Assert.False(Asks(beside));
        Assert.True(Asks((column, row)));
        borders.Stay(borders.At(column, row)!);
        // beside it, onto it, pixel by pixel, and off it again
        Assert.Equal([false, false, false, false], new[] { beside, (column, row), (column, row), beside }.Select(Asks));
        Assert.True(Asks((column, row)));
        borders.Stay(borders.At(column, row)!);
        // away from it, not over it
        Assert.Equal([false, false, false, true], new[] { beside, further, beside, (column, row) }.Select(Asks));

        borders.Begin(column, row);
        Assert.Equal([false, false, true], new[] { (column, row), beside, (column, row) }.Select(Asks));
    }

    /// <summary>
    /// Two borders side by side: who stays at the one is asked at the other, and as he has not left his square he has then stayed at both.
    /// Once he has stepped off one of them, that one asks again.
    /// </summary>
    [Fact]
    public void BordersSideBySideRestEachForItself()
    {
        if (Files is null)
        {
            return;
        }
        var one = HomeSquare.Value;
        // a square that touches both
        var (other, between) = MapSquares.Beside(one.Column, one.Row).SelectMany(o => MapSquares.Beside(o.Column, o.Row).Select(b => (o, b)))
            .First(p => p.b != one && MapSquares.Beside(one.Column, one.Row).Contains(p.b));
        var mods = Played(Folder($$"""{{OneBorder}}, { "at": [12, 50], "to": {{Square(other)}} }"""));
        var borders = BordersOf(OnTheRoad(one), mods);
        bool Asks((int Column, int Row) at) => borders.At(at.Column, at.Row) is not null;
        void Stays((int Column, int Row) at)
        {
            var way = borders.At(at.Column, at.Row);
            Assert.NotNull(way);
            borders.Stay(way);
        }
        borders.Begin(between.Column, between.Row);
        Stays(one);
        Stays(other);
        Assert.Equal([false, false], new[] { one, other }.Select(Asks));
        // he went from the one over to the other: the one is left, the other stood on
        Assert.Equal([false, true], new[] { other, one }.Select(Asks));
        Stays(one);
        Assert.Equal([false, false, true], new[] { one, between, one }.Select(Asks));
    }

    /// <summary>With the Original rules there is no border and no mark: that game knows one world.</summary>
    [Fact]
    public void WithTheOriginalRulesThereIsNoBorder()
    {
        if (Files is null)
        {
            return;
        }
        var mods = Played(Folder(OneBorder));
        var (column, row) = HomeSquare.Value;
        var (original, fixedRules) = (BordersOf(OnTheRoad((column, row), OriginalBehaviour.Original), mods), BordersOf(OnTheRoad((column, row)), mods));
        Assert.Null(original.At(column, row));
        Assert.Empty(original.Marked());
        Assert.NotNull(fixedRules.At(column, row));
        Assert.Equal((column, row, null), Assert.Single(fixedRules.Marked()));
    }

    /// <summary>A passage the story has closed is plain land; one the party has used stays open, and the way home is never closed.</summary>
    [Fact]
    public void TheStoryMayCloseABorder()
    {
        if (Files is null)
        {
            return;
        }
        var mods = Played(Folder(OneBorder));
        var state = OnTheRoad(HomeSquare.Value);
        var open = false;
        var borders = BordersOf(state, mods, _ => open);
        Assert.Null(borders.At(HomeSquare.Value.Column, HomeSquare.Value.Row));
        Assert.Empty(borders.Marked());
        open = true;
        borders = BordersOf(state, mods, _ => open);
        Cross(state, borders, HomeSquare.Value);
        open = false;
        borders = BordersOf(state, mods, _ => open);
        Assert.Single(borders.Marked());
        Cross(state, borders, (Column, Row));
        Assert.NotNull(BordersOf(state, mods, _ => open).At(HomeSquare.Value.Column, HomeSquare.Value.Row));
    }

    /// <summary>A map that cannot be made has no border, and the log hears of it once.</summary>
    [Fact]
    public void AMapThatCannotBeMadeHasNoBorder()
    {
        if (Files is null)
        {
            return;
        }
        var mods = Played(Folder(OneBorder));
        var failed = new List<string>();
        // the played mods' borders in a game whose data has lost the map
        var borders = new LandBorders(mods.Set.Borders, OnTheRoad(HomeSquare.Value), GameData.For(Files), failed: (land, _) => failed.Add(land));
        Assert.Null(borders.At(HomeSquare.Value.Column, HomeSquare.Value.Row));
        var way = mods.Set.Borders[0].Ways.Last();
        borders = BordersOf(OnTheRoad(HomeSquare.Value), mods, failed: (land, _) => failed.Add(land));
        borders.Shut(way, new InvalidOperationException("broken"));
        borders.Shut(way, new InvalidOperationException("broken"));
        Assert.Null(borders.At(HomeSquare.Value.Column, HomeSquare.Value.Row));
        Assert.Empty(borders.Marked());
        Assert.Equal([MadeUpMap.FullName], failed);
    }

    /// <summary>
    /// Two mods with a border on one square of home: the first played has it, and the later mod's author and player are told.
    /// </summary>
    [Fact]
    public void TheModPlayedFirstHasTheSquare()
    {
        if (Files is null)
        {
            return;
        }
        var mods = Played(Folder(OneBorder, mod: "first-land"), Folder(OneBorder, mod: "later-land"));
        Assert.Equal("first-land:northland", BordersOf(OnTheRoad(HomeSquare.Value), mods).At(HomeSquare.Value.Column, HomeSquare.Value.Row)!.To.Land);
        var said = $"later-land: map \"northland\": the border at [5, 30]: the mod \"first-land\" has a border on {Home} of the game's own lands too, and the party crosses that one while it is open";
        Assert.Contains(said, mods.Set.Log);
        Assert.Contains(said, mods.Set.Played[1].Warnings);
        // while the story keeps the first one's closed, the square is the other's, with its mark
        var (column, row) = HomeSquare.Value;
        var closed = BordersOf(OnTheRoad(HomeSquare.Value), mods, land => land != "first-land:northland");
        Assert.Equal((column, row, null), Assert.Single(closed.Marked()));
        Assert.Equal("later-land:northland", closed.At(column, row)!.To.Land);
        Assert.Empty(BordersOf(OnTheRoad(HomeSquare.Value), mods, _ => false).Marked());
    }

    /// <summary>
    /// Maps on which a new game begins and whose borders lead only to each other: nobody comes home from there, and that is said, as it is of
    /// a map without a ship. A ship or a border home on either of them is enough.
    /// </summary>
    [Theory]
    [InlineData("", "", true)]
    [InlineData(", { \"at\": [12, 50], \"to\": HOME }", "", false)]
    [InlineData("", "\"crossings\": [ { \"city\": \"CITY\", \"homeCity\": 0 } ], ", false)]
    public void AWayHomeIsMissed(string border, string ship, bool missed)
    {
        if (Files is null)
        {
            return;
        }
        var folder = TwoMaps(border.Replace("HOME", Home, StringComparison.Ordinal));
        File.WriteAllText(Path.Combine(folder, "mod.json"), MadeUpMap.Manifest("{ \"newGame\": true }, \"southland\": { \"newGame\": true }"));
        var south = Path.Combine(folder, "world", "southland", "world.json");
        var world = File.ReadAllText(south);
        var city = System.Text.RegularExpressions.Regex.Match(world[world.IndexOf("\"cities\"", StringComparison.Ordinal)..], "\"id\": *\"([^\"]+)\"").Groups[1].Value;
        File.WriteAllText(south, ship.Length == 0 ? world : world.Replace("\"cities\"", ship.Replace("CITY", city, StringComparison.Ordinal) + "\"cities\"", StringComparison.Ordinal));
        var mods = Played(folder);
        Assert.Equal(missed, mods.Set.Log.Any(l => l.Contains("the party never comes home", StringComparison.Ordinal)));
    }

    // ---- over it and back ----

    /// <summary>
    /// There and back: no time passes, the party stands beside the other square, its own things go with it, and at home it counts as having
    /// left from the nearest city.
    /// </summary>
    [Fact]
    public void ThereAndBackOnFoot()
    {
        if (Files is null)
        {
            return;
        }
        var mods = Played(Folder(OneBorder));
        var state = OnTheRoad(HomeSquare.Value);
        var (date, purse, nearest) = (state.Date, state.Party.Purse, Core.Rules.LocationRules.NearestCity(state, HomeSquare.Value.Column, HomeSquare.Value.Row));
        Cross(state, BordersOf(state, mods), HomeSquare.Value);
        Assert.Equal((MadeUpMap.FullName, GameState.Wilderness, date, purse), (state.Data.Map!.FullName, state.CurrentLocation, state.Date, state.Party.Purse));
        Assert.Equal(nearest, state.Lands.Home!.Place);
        var borders = BordersOf(state, mods);
        // (the map puts the party one row below the square it is given)
        var at = (state.MapPosition.X, state.MapPosition.Y + 1);
        borders.Begin(at.X, at.Item2);
        Assert.Null(borders.At(at.X, at.Item2));
        Assert.True(MapSquares.OfMap(mods.Data.MapWorld(MadeUpMap.FullName)!).CanWalkTo(at.X, at.Item2, (Column, Row)));

        Cross(state, borders, (Column, Row));
        Assert.Null(state.Data.Map);
        Assert.Equal((GameState.Wilderness, date, purse), (state.CurrentLocation, state.Date, state.Party.Purse));
        Assert.Null(BordersOf(state, mods).At(state.MapPosition.X, state.MapPosition.Y + 1));
        // the map keeps where the party left it
        Assert.Equal((GameState.Wilderness, new MapPosition(Column, Row)), (state.Lands.Of(MadeUpMap.FullName)!.Place, state.Lands.Of(MadeUpMap.FullName)!.Square));
    }

    /// <summary>
    /// On foot to the map and home by the ships of its docks: they land in their own harbour, and the border at home is open as before.
    /// </summary>
    [Fact]
    public void OnFootThereAndByShipHome()
    {
        if (Files is null)
        {
            return;
        }
        var mods = Played(Folder(OneBorder, crossings: "\"crossings\": [{ \"city\": \"harbour\", \"homeCity\": 0 }],"));
        var state = OnTheRoad(HomeSquare.Value);
        Cross(state, BordersOf(state, mods), HomeSquare.Value);
        (state.CurrentLocation, state.City) = (MadeUpMap.Harbour, state.Data.LoadCity(MadeUpMap.Harbour));
        Assert.True(Context(state).SailTo(Assert.Single(Crossings.At(state, mods.Data))));
        Assert.Equal((null, 0), (state.Data.Map?.FullName, state.CurrentLocation));
        state.CurrentLocation = GameState.Wilderness;
        Cross(state, BordersOf(state, mods), HomeSquare.Value);
        Assert.Equal(MadeUpMap.FullName, state.Data.Map!.FullName);
    }

    /// <summary>From one map over a border to another, and home from there: home is as far as before.</summary>
    [Fact]
    public void FromOneMapToAnother()
    {
        if (Files is null)
        {
            return;
        }
        var mods = Played(TwoMaps(way: $$""", { "at": [5, 40], "to": {{Home}} }"""));
        var state = OnTheRoad(HomeSquare.Value);
        Cross(state, BordersOf(state, mods), HomeSquare.Value);
        var place = state.Lands.Home!.Place;
        Cross(state, BordersOf(state, mods), (5, 30));
        Assert.Equal((MadeUpMap.Mod + ":southland", place), (state.Data.Map!.FullName, state.Lands.Home!.Place));
        Cross(state, BordersOf(state, mods), (3, 30));
        Cross(state, BordersOf(state, mods), (5, 40));
        Assert.Null(state.Data.Map);
    }

    /// <summary>
    /// A mod that needs another mod's map may have a border onto it; where the land there allows none, it is closed and said.
    /// </summary>
    [Fact]
    public void ToTheMapOfAModItNeeds()
    {
        if (Files is null)
        {
            return;
        }
        string To(string square) => $$"""{ "at": [5, 30], "to": { "world": "first-land:northland", "square": {{square}} } }""";
        const string Needs = """ "requires": { "first-land": "*" }, """;
        var mods = Played(Folder(OneBorder, mod: "first-land"), Folder(To("[8, 44]"), more: Needs));
        var state = OnTheRoad(HomeSquare.Value);
        Cross(state, BordersOf(state, mods), HomeSquare.Value);
        Cross(state, BordersOf(state, mods), (8, 44));
        Assert.Equal(MadeUpMap.FullName, state.Data.Map!.FullName);

        var sea = Played(Folder(OneBorder, mod: "first-land"), Folder(To("[35, 10]"), more: Needs));
        Assert.Contains(sea.Set.Played[1].Warnings, w => w.Contains("its other square, [35, 10] of \"first-land:northland\", is in the sea; the border is closed", StringComparison.Ordinal));
        state = OnTheRoad(HomeSquare.Value);
        Cross(state, BordersOf(state, sea), HomeSquare.Value);
        LandChange.Sail(state, MapStart.FilesOf(sea.Data.MapWorld(MadeUpMap.FullName)!), MadeUpMap.Hill);
        var failed = new List<string>();
        Assert.Null(BordersOf(state, sea, failed: (land, _) => failed.Add(land)).At(5, 30));
        Assert.Equal(["first-land:northland"], failed);
    }
}
