using System.Globalization;
using Darklands.Content;
using Darklands.Content.Formats.Maps;
using Darklands.Content.Maps;
using Darklands.Core;
using Darklands.Core.Events;
using Darklands.Core.Randomness;
using Darklands.Core.World;
using Darklands.Persistence;
using Darklands.Simulation.Maps;
using Darklands.Simulation.Mods;
using Darklands.Simulation.Overland;
using Darklands.TestSupport;

namespace Darklands.Cards.Tests;

/// <summary>
/// A map of a mod's own (docs/MODS.md "A map of your own"), on a made-up one and without the game's files: what is read, every sentence of
/// the check, what the game is given of it, how a new game is put on it, and that such a game is never written to a saved game.
/// </summary>
public sealed class ModMapTests
{
    private static ModFolder ModOf(string folder) => ModFolder.From(ModFolders.Read(folder));

    // ---- reading -------------------------------------------------------------------------------------------------------------

    [Fact]
    public void AMapIsReadAsItsAuthorWroteIt()
    {
        var mod = ModOf(MadeUpMap.Write());
        Assert.Empty(mod.Problems);
        Assert.Empty(mod.Warnings);
        Assert.Equal(["world"], mod.Kinds);
        var map = Assert.Single(mod.Maps);
        Assert.Equal((MadeUpMap.FullName, 3, "The Northland"), (map.FullName, map.Number, map.Name));
        Assert.Equal((MadeUpMap.Columns, MadeUpMap.Rows), (map.Terrain.Columns, map.Terrain.Rows));
        Assert.Equal(["Harbour Town", "Hill Town", "Isle Town"], map.Cities.Select(c => c.Name));
        Assert.Equal(15, map.Places.Count);
        Assert.Equal(new ModMapStart(MadeUpMap.Harbour), map.NewGame);
        var harbour = map.Cities[0];
        Assert.Equal((20, 12, 20, 15, 6), (harbour.X, harbour.Y, harbour.ExitX, harbour.ExitY, harbour.Size));
        Assert.Equal([MadeUpMap.Isle], harbour.Docks);
        // what is left out: the long name is the name, the size is the size of the city it is like
        Assert.Equal(("Hill Town", null, ""), (map.Cities[1].FullName, map.Cities[1].Size, map.Cities[1].Description));
    }

    [Fact]
    public void EachLetterIsItsKindOfLandAndTheLandComesBackAsItWasDrawn()
    {
        var map = MadeUpMap.Read(MadeUpMap.Write());
        var read = WorldMapData.Decode(map.Terrain.ToMapFile());
        // the game always reads 131 rows: a low map has rows of sea to the south
        Assert.Equal((MadeUpMap.Columns, MapTerrain.RowsReadAtOnce), (read.Width, read.Height));
        const string Letters = "_~=-m%gl.;,:sStTwWrRcCaA+f H *";
        var land = MadeUpMap.Land();
        for (var row = 0; row < read.Height; row++)
        {
            for (var column = 0; column < read.Width; column++)
            {
                Assert.Equal(row < land.Length ? Letters.IndexOf(land[row][column], StringComparison.Ordinal) : Terrain.Ocean, read.ReadTile(column, row));
            }
        }
        Assert.Equal((Terrain.Road, Terrain.Ford, Terrain.Bridge, Terrain.City),
            (Letters.IndexOf('+', StringComparison.Ordinal), Letters.IndexOf('f', StringComparison.Ordinal), Letters.IndexOf('H', StringComparison.Ordinal),
                Letters.IndexOf('*', StringComparison.Ordinal)));
    }

    /// <summary>The two numbers the reader of a map file keeps to are the travel map's own.</summary>
    [Fact]
    public void ARowMayTakeWhatTheTravelMapHasRoomFor()
    {
        Assert.Equal((RowBuffer.SlotSize, RowBuffer.Slots), (MapTerrain.MostRowBytes, MapTerrain.RowsReadAtOnce));
        // a row that changes at every square takes a byte for each: 210 pass, 211 do not
        static string Mixed(int columns) => string.Join("\n", Enumerable.Repeat(string.Concat(Enumerable.Range(0, columns).Select(c => c % 2 == 0 ? '_' : '.')), 60));
        List<string> problems = [];
        Assert.NotNull(MapTerrain.Parse(Mixed(210), problems));
        Assert.Empty(problems);
        Assert.Null(MapTerrain.Parse(Mixed(211), problems));
        Assert.Equal("terrain row 0 changes too often from one kind of land to another for the game's map (211 of 210); make some stretches of the same land longer",
            Assert.Single(problems));
        // open sea as wide as a row has room for, and a square wider: that is told as it is, not as a land that changes
        static string Sea(int columns) => string.Join("\n", Enumerable.Repeat(new string('~', columns), 60));
        problems.Clear();
        Assert.NotNull(MapTerrain.Parse(Sea(MapTerrain.MostColumns), problems));
        Assert.Empty(problems);
        Assert.Null(MapTerrain.Parse(Sea(MapTerrain.MostColumns + 1), problems));
        Assert.Equal("the map is 1471 by 60 squares; it can have at most 1470 by 2000", Assert.Single(problems));
    }

    /// <summary>
    /// Half of a letter in a text of the map's file is a line of the check, with where it stands; whole ones and a written backslash are
    /// none.
    /// </summary>
    [Theory]
    [InlineData("\"name\": \"Hill Town\"", "\"name\": \"Hill\\ud800\"", "\\ud800")]
    [InlineData("\"inn\": \"Blue Whale\"", "\"inn\": \"\\\\ud83d \\ud83d\\ude00 \\udc00\"", "\\udc00")]
    [InlineData("\"number\": 3", "\"number\": 3, \"\\ud83d\": 1", "\\ud83d")]
    public void HalfALetterIsToldInPlainWords(string good, string bad, string half)
    {
        var world = MadeUpMap.World();
        Assert.Contains(good, world, StringComparison.Ordinal);
        var line = world[..world.IndexOf(good, StringComparison.Ordinal)].Count(c => c == '\n') + 1;
        var mod = ModOf(MadeUpMap.Write(world.Replace(good, bad, StringComparison.Ordinal)));
        Assert.Empty(mod.Maps);
        Assert.Equal($"test-land: map \"northland\": world.json, line {line}: \"{half}\" is only half of a letter; write the letter itself, or both of its halves",
            Assert.Single(mod.Problems));
    }

    // a change to the good map file, and what the mod check then says
    [Theory]
    [InlineData("\"number\": 3", "\"number\": 0", "\"number\" must be a whole number from 1")]
    [InlineData("\"id\": \"northland\"", "\"id\": \"north\"", "the folder is \"northland\" but world.json says \"id\": \"north\"; make them the same")]
    [InlineData("\"map\": \"terrain.txt\"", "\"map\": \"../terrain.txt\"", "the terrain file \"../terrain.txt\" is not in the map's folder")]
    [InlineData("\"id\": \"hill\"", "\"id\": \"harbour\"", "the id \"harbour\" is used twice; cities and places share one list")]
    [InlineData("\"id\": \"hill\"", "\"id\": \"Hill Town\"", "city 2: the id \"Hill Town\" may have small letters, digits and \"-\"")]
    [InlineData("\"name\": \"Hill Town\"", "\"name\": \"A Hill Town with a long name\"", "city \"hill\": \"name\" has 28 letters, the game has room for 20")]
    [InlineData("\"name\": \"Hill Town\"", "\"name\": \"Hill\u0142\"", "city \"hill\": \"name\": the game cannot show \"\u0142\" in it")]
    [InlineData("\"name\": \"Hill Town\"", "\"name\": \"Hill\\u0000Town\"", "city \"hill\": \"name\": the game cannot show a line break, a tab or another control letter in it")]
    [InlineData("\"inn\": \"Blue Whale\"", "\"inn\": \"The Inn of the Very Blue and Large Whale\"", "city \"harbour\": \"inn\" has 40 letters, the game has room for 31")]
    [InlineData("\"like\": 50", "\"like\": 92", "city \"isle\": \"like\" must be a number from 0 to 91, a city of the game")]
    [InlineData("\"size\": 6", "\"size\": 9", "city \"harbour\": \"size\" must be a whole number from 3 to 8")]
    [InlineData("\"kind\": \"mine\"", "\"kind\": \"mill\"", "place \"The mine\": no kind \"mill\"; it can be castle, robber-castle, ")]
    [InlineData("\"docks\": [\"isle\"]", "\"docks\": [\"riga\"]", "city \"harbour\": \"docks\" names \"riga\", no city of this map")]
    [InlineData("\"docks\": [\"isle\"]", "\"docks\": [\"harbour\"]", "city \"harbour\": a city cannot be its own port")]
    [InlineData(", \"exit\": [12, 43]", "", "city \"hill\": \"exit\" must be the square outside its gate, as [column, row]")]
    [InlineData("\"places\": [", "\"crossings\": [{ \"city\": \"riga\", \"homeCity\": 3 }], \"places\": [", "a crossing names \"riga\", no city of this map")]
    [InlineData("\"x\": 12, \"y\": 40", "\"x\": \"12\", \"y\": 40", "city \"hill\": \"x\" must be a whole number")]
    public void AFaultInTheMapFileIsToldInPlainWords(string good, string bad, string says)
    {
        var world = MadeUpMap.World();
        Assert.Contains(good, world, StringComparison.Ordinal);
        var mod = ModOf(MadeUpMap.Write(world.Replace(good, bad, StringComparison.Ordinal)));
        Assert.Empty(mod.Maps);
        Assert.Contains(mod.Problems, p => p.StartsWith($"test-land: map \"northland\": {says}", StringComparison.Ordinal));
    }

    /// <summary>A file larger than any text file of a mod may be is not read, though the map in it would be a good one.</summary>
    [Fact]
    public void AMapFileThatIsTooLargeIsNotRead()
    {
        var tooMuch = new string('\n', (int)ModLimits.MaxTextFileBytes);
        Assert.Equal("test-land: map \"northland\": world.json is larger than 4 MB: it is not read",
            Assert.Single(ModOf(MadeUpMap.Write(MadeUpMap.World() + tooMuch)).Problems));
        Assert.Equal("test-land: map \"northland\": terrain.txt is larger than 4 MB: it is not read",
            Assert.Single(ModOf(MadeUpMap.Write(land: string.Join("\n", MadeUpMap.Land()) + tooMuch)).Problems));
        // the largest map there may be is below it, with the line ends of Windows too
        Assert.True((ClosedPlace.LargestMap + 2L) * ClosedPlace.LargestMap <= ModLimits.MaxTextFileBytes);
    }

    /// <summary>
    /// The files of a map behind a link are not the mod's (its content hash leaves them out), so they are refused, whichever folder on the
    /// way is the link: the map's own, or <c>world</c>.
    /// </summary>
    [Theory]
    [InlineData("world/northland")]
    [InlineData("world")]
    public void AMapBehindALinkedFolderIsRefused(string link)
    {
        var folder = MadeUpMap.Write();
        // the same files, now outside the mod, with a link in their place
        var (inside, outside) = (Path.Combine(folder, link), Path.Combine(TempCopies.Create("rw-map-away-"), "elsewhere"));
        Directory.Move(inside, outside);
        using var linked = TestLinks.Folder(inside, outside);
        Assert.True(File.Exists(Path.Combine(folder, "world", "northland", "world.json")));
        var mod = ModOf(folder);
        Assert.Empty(mod.Maps);
        Assert.Contains($"test-land: map \"northland\": {link} is a link, and the game never follows one: put the files themselves into the mod", mod.Problems);
    }

    /// <summary>A link to one file: the land, and the map's description.</summary>
    [FileLinkTheory]
    [InlineData("terrain.txt")]
    [InlineData("world.json")]
    public void ALinkedFileOfAMapIsRefused(string name)
    {
        var folder = MadeUpMap.Write();
        var (inside, outside) = (Path.Combine(folder, "world", "northland", name), Path.Combine(TempCopies.Create("rw-map-away-"), name));
        File.Move(inside, outside);
        File.CreateSymbolicLink(inside, outside);
        Assert.Equal($"test-land: map \"northland\": world/northland/{name} is a link, and the game never follows one: put the files themselves into the mod",
            Assert.Single(ModOf(folder).Problems));
    }

    [Fact]
    public void AFileThatIsNoJsonNamesItsLine()
    {
        var problem = Assert.Single(ModOf(MadeUpMap.Write("{\n  \"id\": \"northland\",\n  \"number\" 3\n}")).Problems);
        Assert.StartsWith("test-land: map \"northland\": world.json, line 3: this is not JSON the program can read (", problem, StringComparison.Ordinal);
        Assert.DoesNotContain("LineNumber", problem, StringComparison.Ordinal);
    }

    /// <summary>
    /// A mod whose map is not finished is left out, and says why in plain words; what else is wrong in its file is told too. Nothing is
    /// thrown, whatever "newGame" says, and the other mods play.
    /// </summary>
    [Theory]
    [InlineData("{ }")]
    [InlineData("{ \"newGame\": true }")]
    [InlineData("{ \"newGame\": \"harbour\" }")]
    public void AnUnfinishedMapKeepsOnlyItsOwnModFromBeingPlayed(string entry)
    {
        var land = string.Join("\n", Enumerable.Repeat(new string('~', 40), 60)) + "\n";
        const string World = """{ "id": "northland", "number": 1, "name": "N", "map": "terrain.txt", "cities": [], "places": [{ "name": "P", "kind": "nothing", "x": 5, "y": 9 }] }""";
        var unfinished = ModFolders.Read(MadeUpMap.Write(World.Replace("\"kind\": \"nothing\"", "\"kind\": \"cave\"", StringComparison.Ordinal), land, MadeUpMap.Manifest(entry)));
        const string Says = "test-land: map \"northland\": it is not finished: it has no town yet, and a map needs at least two";
        Assert.Equal(Says, Assert.Single(ModFolder.From(unfinished).Problems));
        Assert.Equal(2, ModOf(MadeUpMap.Write(World, land, MadeUpMap.Manifest(entry))).Problems.Count);

        var other = new ModManifest("x", "story", """{ "name": "Story", "version": "1", "cards": [{ "number": 366, "savesAs": 12, "pages": [{ "id": "a", "text": "A.", "next": 12 }] }] }""", null);
        Assert.Empty(ModFolder.From(other).Problems);
        foreach (var mods in new[] { new[] { unfinished, other }, [other, unfinished] })
        {
            var set = ModSet.Load(mods);
            Assert.Equal(["story"], set.Played.Select(m => m.Source.Id));
            Assert.Contains(set.Mods.Single(m => m.Source.Id == "test-land").Problems.Concat(set.Log), l => l.Contains(Says, StringComparison.Ordinal));
        }
    }

    [Fact]
    public void AMapHasTwoToNinetyTwoCitiesAndAtMost322Places()
    {
        static string Said(int cities, int places)
        {
            var world = $$"""
                { "id": "northland", "number": 1, "name": "N", "map": "terrain.txt",
                  "cities": [ {{string.Join(", ", Enumerable.Range(0, cities).Select(i => $$"""{ "id": "c{{i}}", "name": "C", "like": 0, "x": 5, "y": 9, "exit": [5, 12] }"""))}} ],
                  "places": [ {{string.Join(", ", Enumerable.Repeat("""{ "name": "P", "kind": "cave", "x": 5, "y": 9 }""", places))}} ] }
                """;
            return string.Join("|", ModOf(MadeUpMap.Write(world, manifest: MadeUpMap.Manifest("{ }"))).Problems);
        }
        Assert.Equal("test-land: map \"northland\": it is not finished: it has no town yet, and a map needs at least two", Said(0, 0));
        Assert.Equal("test-land: map \"northland\": it is not finished: it has only one town yet, and a map needs at least two", Said(1, 0));
        Assert.Equal("test-land: map \"northland\": a map has 2 to 92 cities; this one has 93", Said(93, 0));
        Assert.Equal("test-land: map \"northland\": a map has at most 322 places besides its cities; this one has 323", Said(2, 323));
        Assert.Equal("", Said(92, 322));
    }

    [Theory]
    [InlineData("short", "the map is 23 by 64 squares; it needs at least 24 by 60")]
    [InlineData("low", "the map is 40 by 59 squares; it needs at least 24 by 60")]
    [InlineData("uneven", "terrain row 41 has 39 letters, row 0 has 40; all rows must be the same length")]
    [InlineData("letter", "terrain row 41, column 17: \"x\" is no kind of land")]
    [InlineData("space", "terrain row 41, column 17: \" \" is no kind of land")]
    public void AFaultInTheLandIsToldInPlainWords(string fault, string says)
    {
        var land = MadeUpMap.Land();
        land = fault switch
        {
            "short" => [.. land.Select(r => r[..23])],
            "low" => land[..59],
            "uneven" => [.. land.Select((r, i) => i == 41 ? r[1..] : r)],
            _ => [.. land.Select((r, i) => i == 41 ? r[..17] + (fault == "letter" ? "x" : " ") + r[18..] : r)],
        };
        Assert.Equal($"test-land: map \"northland\": {says}", Assert.Single(ModOf(MadeUpMap.Write(land: string.Join("\r\n", land))).Problems));
    }

    [Theory]
    [InlineData("\"maps\": []", "test-land: \"maps\" in mod.json must be an object of maps by id")]
    [InlineData("\"maps\": { \"southland\": { } }", "test-land: map \"southland\": there is no world/southland/world.json")]
    [InlineData("\"maps\": { \"../northland\": { } }", "test-land: map \"../northland\": a map's id has small letters, digits and \"-\"")]
    [InlineData("\"maps\": { \"northland\": { \"newGame\": \"riga\" } }", "test-land: map \"northland\": \"newGame\" names \"riga\", no city of this map")]
    [InlineData("\"maps\": { \"northland\": { \"newGame\": 3 } }", "test-land: map \"northland\": \"newGame\" must be the id of one of the map's cities, or true for any of them")]
    [InlineData("\"maps\": { \"northland\": { \"gameQuests\": { \"dragon\": false } } }", "test-land: map \"northland\": \"gameQuests\" knows sabbat, robberKnights, ")]
    public void AFaultInModJsonIsToldInPlainWords(string maps, string says)
    {
        var manifest = MadeUpMap.Manifest("{ }").Replace("\"maps\": { \"northland\": { } }", maps, StringComparison.Ordinal);
        Assert.Contains(maps, manifest, StringComparison.Ordinal);
        Assert.Contains(ModOf(MadeUpMap.Write(manifest: manifest)).Problems, p => p.StartsWith(says, StringComparison.Ordinal));
    }

    [Fact]
    public void WhatIsReadButNotUsedAndWhatIsNotReadIsAWarning()
    {
        var folder = MadeUpMap.Write(MadeUpMap.World().Replace("\"places\": [",
            "\"weather\": \"mild\", \"crossings\": [{ \"city\": \"harbour\", \"homeCity\": 12 }], \"places\": [", StringComparison.Ordinal),
            manifest: MadeUpMap.Manifest("{ \"newGame\": true, \"gameQuests\": { \"dragons\": false }, \"music\": 1 }"));
        Directory.CreateDirectory(Path.Combine(folder, "world", "southland"));
        var mod = ModOf(folder);
        Assert.Empty(mod.Problems);
        Assert.Equal((new ModMapStart(null), GameQuests.Dragons), (mod.Maps[0].NewGame, mod.Maps[0].SwitchedOff));
        Assert.Equal(new ModMapCrossing(0, 12), Assert.Single(mod.Maps[0].Crossings));
        const string Map = "test-land: map \"northland\": ";
        Assert.Equal(
        [
            Map + "world.json has \"weather\", which this program does not read",
            Map + "\"maps\" in mod.json has \"music\" for it, which this program does not read",
            "test-land: world/southland is not in \"maps\" in mod.json: it is not read",
        ], mod.Warnings);
    }

    [Fact]
    public void TwoMapsOfAModHaveTheirOwnNumbers()
    {
        var folder = MadeUpMap.Write(manifest: MadeUpMap.Manifest("{ }, \"southland\": { }"));
        var south = Directory.CreateDirectory(Path.Combine(folder, "world", "southland")).FullName;
        File.WriteAllText(Path.Combine(south, "terrain.txt"), string.Join("\n", MadeUpMap.Land()));
        File.WriteAllText(Path.Combine(south, "world.json"), MadeUpMap.World().Replace("\"id\": \"northland\"", "\"id\": \"southland\"", StringComparison.Ordinal));
        Assert.Equal("test-land: map \"southland\": the map \"northland\" has the number 3 too; give each map of the mod its own", Assert.Single(ModOf(folder).Problems));
        File.WriteAllText(Path.Combine(south, "world.json"), MadeUpMap.World().Replace("\"id\": \"northland\", \"number\": 3", "\"id\": \"southland\", \"number\": 4", StringComparison.Ordinal));
        Assert.Equal(["northland", "southland"], ModOf(folder).Maps.Select(m => m.Id));
    }

    // ---- the check of the finished map -----------------------------------------------------------------------------------------

    private static (IReadOnlyList<string> Problems, IReadOnlyList<string> Warnings) Check(string? world = null, Action<char[][]>? land = null, string? manifest = null)
    {
        var rows = MadeUpMap.Land().Select(r => r.ToCharArray()).ToArray();
        land?.Invoke(rows);
        var map = ModOf(MadeUpMap.Write(world, string.Join("\n", rows.Select(r => new string(r))), manifest)).Maps.Single();
        return ModMapCheck.Check(map, MadeUpMap.Finished(map), MadeUpMap.Home);
    }

    private static string With(string good, string changed)
    {
        Assert.Contains(good, MadeUpMap.World(), StringComparison.Ordinal);
        return MadeUpMap.World().Replace(good, changed, StringComparison.Ordinal);
    }

    [Fact]
    public void AGoodMapHasNoProblemAndItsHiddenKindsAreTold()
    {
        var (problems, warnings) = Check();
        Assert.Empty(problems);
        Assert.Equal(
        [
            "no ship leads here or away: only a new game is played on this map, and it never comes to the game's own lands",
            "a dragon-lair is not seen on the map until a dragon comes",
            "the game's main story does not run here: the map has no templar-fortress and no last-castle",
            "a sabbat-site stays hidden: it is of the game's main story, which does not run here",
            "a devils-stone stays hidden: it is of the game's main story, which does not run here",
        ], warnings);
    }

    [Theory]
    [InlineData("\"x\": 12, \"y\": 40", "\"x\": 40, \"y\": 40", "city \"hill\": the square [40, 40] is off the map, which has 40 by 64 squares, counted from 0")]
    [InlineData("\"x\": 12, \"y\": 40", "\"x\": 31, \"y\": 50", "city \"hill\": the square [31, 50] is in the sea")]
    [InlineData("\"exit\": [12, 43]", "\"exit\": [31, 43]", "city \"hill\": the exit [31, 43] lets the party out one row below it, in the sea; that square must be land")]
    [InlineData("\"exit\": [12, 43]", "\"exit\": [12, 63]", "city \"hill\": the exit [12, 63] lets the party out one row below it, off the map; that square must be land")]
    [InlineData("\"x\": 12, \"y\": 40", "\"x\": 18, \"y\": 50", "city \"hill\": there is no city ground (*) next to [18, 50], so the party could not enter")]
    [InlineData("\"x\": 12, \"y\": 40", "\"x\": 21, \"y\": 13", "city \"hill\": a step onto its ground leads into \"Harbour Town\", which stands too near")]
    public void ACityThatCannotBeEnteredOrLeftIsRefused(string good, string bad, string says) => Assert.Equal(says, Assert.Single(Check(With(good, bad)).Problems));

    [Fact]
    public void ANewGameThatCouldGoNowhereIsRefused()
    {
        // no ship leaves the island
        var world = With("\"exit\": [35, 33], \"docks\": [\"harbour\"]", "\"exit\": [35, 33]");
        Assert.Equal("\"newGame\" begins in \"isle\", from which the party comes to no other city, on foot or by ship",
            Assert.Single(Check(world, manifest: MadeUpMap.Manifest("{ \"newGame\": \"isle\" }")).Problems));
        var (problems, warnings) = Check(world, manifest: MadeUpMap.Manifest("{ \"newGame\": true }"));
        Assert.Empty(problems);
        Assert.Contains("\"newGame\" may begin in \"isle\", from which the party comes to no other city, on foot or by ship", warnings);
        Assert.Contains("ships sail from \"harbour\" to \"isle\" but not back", warnings);
    }

    // the good map with these crossings, without the docks its harbour and its island have
    private static string Crossing(string crossings, bool docks = true)
    {
        var world = With("\"places\": [", $"\"crossings\": [{crossings}], \"places\": [");
        return docks ? world : world.Replace("\"docks\": [\"isle\"], ", "", StringComparison.Ordinal).Replace(", \"docks\": [\"harbour\"]", "", StringComparison.Ordinal);
    }

    /// <summary>A map nobody could come to is refused, and so is a ship to a city of the game without docks (in the made-up home: every odd one).</summary>
    [Fact]
    public void AMapNeedsAWayInAndItsShipsAHarbour()
    {
        Assert.Equal("nobody can come here: give the map a crossing in \"crossings\", a border in \"borders\", a card that leads here with \"sail\", or a \"newGame\" in mod.json",
            Assert.Single(Check(manifest: MadeUpMap.Manifest("{ }")).Problems));
        Assert.Empty(Check(Crossing("{ \"city\": \"harbour\", \"homeCity\": 12 }"), manifest: MadeUpMap.Manifest("{ }")).Problems);
        Assert.Equal("a crossing leads to the game's city 13, Home13, which has no docks; choose a city with a harbour",
            Assert.Single(Check(Crossing("{ \"city\": \"harbour\", \"homeCity\": 13 }")).Problems));
    }

    /// <summary>What an author should know of his ships: the one harbour, and the towns a ship by way of home reaches.</summary>
    [Fact]
    public void TheAdviceAboutTheShips()
    {
        const string OneHarbour = "the party can leave this map from \"harbour\" only, and no ship of the map sails there; "
            + "a second crossing, or docks in another city, help a party that is not welcome there";
        const string NoWayToTheIsle = "the party can reach \"Isle Town\" neither on foot nor by ship";
        var alone = Check(Crossing("{ \"city\": \"harbour\", \"homeCity\": 12 }", docks: false)).Warnings;
        Assert.Contains(OneHarbour, alone);
        Assert.Contains(NoWayToTheIsle, alone);
        // the island's docks lead to the harbour
        Assert.DoesNotContain(OneHarbour, Check(Crossing("{ \"city\": \"harbour\", \"homeCity\": 12 }")).Warnings);
        // each has its own ship from home, so the party comes from one to the other by way of it
        var both = Check(Crossing("{ \"city\": \"harbour\", \"homeCity\": 12 }, { \"city\": \"isle\", \"homeCity\": 40 }", docks: false),
            manifest: MadeUpMap.Manifest("{ \"newGame\": \"isle\" }"));
        Assert.Empty(both.Problems);
        Assert.DoesNotContain(OneHarbour, both.Warnings);
        Assert.DoesNotContain(NoWayToTheIsle, both.Warnings);
    }

    [Theory]
    [InlineData("\"docks\": [\"isle\"], ", "", "the party can reach \"Isle Town\" neither on foot nor by ship")]
    [InlineData("\"kind\": \"cave\", \"x\": 29, \"y\": 20", "\"kind\": \"cave\", \"x\": 37, \"y\": 50", "the party cannot walk to \"The cave\"")]
    [InlineData("\"kind\": \"dragon-lair\", \"x\": 24, \"y\": 26", "\"kind\": \"dragon-lair\", \"x\": 37, \"y\": 50", "the party cannot walk to \"The dragon-lair\"")]
    [InlineData("\"kind\": \"mine\", \"x\": 9, \"y\": 26", "\"kind\": \"mine\", \"x\": 9, \"y\": 20", "the party can never enter \"The mine\": \"The castle\" stands too near and is entered first")]
    [InlineData("\"kind\": \"mine\", \"x\": 9, \"y\": 26", "\"kind\": \"mine\", \"x\": 20, \"y\": 12", "the party can never enter \"The mine\": \"Harbour Town\" stands too near and is entered first")]
    [InlineData("\"kind\": \"dragon-lair\", \"x\": 24, \"y\": 26", "\"kind\": \"dragon-lair\", \"x\": 20, \"y\": 13",
        "the party can never enter \"The dragon-lair\": \"Harbour Town\" stands too near and is entered first")]
    [InlineData("\"kind\": \"dragon-lair\", \"x\": 24, \"y\": 26", "\"kind\": \"dragon-lair\", \"x\": 14, \"y\": 20",
        "the party can never enter \"The dragon-lair\": \"The robber-castle\" stands too near and is entered first")]
    [InlineData("\"kind\": \"devils-stone\", \"x\": 24, \"y\": 20", "\"kind\": \"devils-stone\", \"x\": 14, \"y\": 20",
        "the party can never enter \"The devils-stone\": \"The robber-castle\" stands too near and is entered first")]
    [InlineData("\"kind\": \"spring\", \"x\": 29, \"y\": 26", "\"kind\": \"spring\", \"x\": 24, \"y\": 27",
        "once a dragon has come, the party can no longer enter \"The spring\": \"The dragon-lair\" stands too near and is entered first")]
    [InlineData("\"kind\": \"mine\", \"x\": 9, \"y\": 26", "\"kind\": \"mine\", \"x\": 27, \"y\": 60", "place \"The mine\" stands on a ford")]
    [InlineData("\"kind\": \"mine\", \"x\": 9, \"y\": 26", "\"kind\": \"mine\", \"x\": 28, \"y\": 60", "place \"The mine\" stands on a bridge")]
    [InlineData("\"kind\": \"mine\", \"x\": 9, \"y\": 26", "\"kind\": \"mine\", \"x\": 4, \"y\": 50",
        "place \"The mine\" stands in the first 8 columns: a party that leaves it stands a few squares further east, as in the original game")]
    public void WhatTheAuthorMayHaveMeantOtherwiseIsAWarning(string good, string changed, string says)
    {
        // (a ford and a bridge for the two that ask, and land for those in the sea to stand on)
        var (problems, warnings) = Check(With(good, changed), land =>
        {
            (land[60][27], land[60][28]) = ('f', 'H');
            land[50][37] = '_';
        });
        Assert.Empty(problems);
        Assert.Contains(says, warnings);
    }

    [Fact]
    public void GroundWithoutACityAndMissingKindsAreWarnings()
    {
        Assert.Contains("terrain row 55, column 15 is city ground (*) with no city beside it: nothing happens there (2 such squares in all)",
            Check(land: rows => (rows[55][15], rows[55][16]) = ('*', '*')).Warnings);
        var warnings = Check(MadeUpMap.World("robber-castle", "dragon-lair", "mine")).Warnings;
        Assert.Contains("without a robber-castle, no robber knights give trouble here", warnings);
        Assert.Contains("without a dragon-lair, no dragon comes here", warnings);
        Assert.Contains("without a mine, there is never trouble in one here", warnings);
    }

    // ---- what the game is given ------------------------------------------------------------------------------------------------

    [Fact]
    public void ACityHasTheShopsOfTheOneItIsLikeAndNoneOfItsNames()
    {
        var map = MadeUpMap.Read(MadeUpMap.Write());
        var world = MadeUpMap.Finished(map);
        for (var city = 0; city < map.Cities.Count; city++)
        {
            var bytes = world.LoadCity(city).ToArray();
            Assert.DoesNotContain("Home", System.Text.Encoding.ASCII.GetString(bytes), StringComparison.Ordinal);
            Assert.Equal(city, BitConverter.ToInt16(bytes, 0x56));
        }
        var (harbour, hill, isle) = (world.LoadCity(0).ToArray(), world.LoadCity(1).ToArray(), world.LoadCity(2).ToArray());
        static string Name(byte[] city, int field) => System.Text.Encoding.ASCII.GetString(city, 0x6E + 0x20 * field, 0x20).TrimEnd('\0');
        Assert.Equal(("Fish Market", "Blue Whale", "council house"), (Name(harbour, 8), Name(harbour, 14), Name(harbour, 4)));
        Assert.Equal(("market place", "hostelry"), (Name(hill, 8), Name(hill, 14)));
        // the ports, and the docks where there are ports: Hill Town is like a harbour city and has none
        Assert.Equal([2, -1, -1, -1, -1], Enumerable.Range(0, 5).Select(i => (int)BitConverter.ToInt16(harbour, 0x4A + 2 * i)));
        Assert.Equal([-1, -1, -1, -1, -1], Enumerable.Range(0, 5).Select(i => (int)BitConverter.ToInt16(hill, 0x4A + 2 * i)));
        Assert.Equal((true, false, true), (HasDocks(harbour), HasDocks(hill), HasDocks(isle)));
        static bool HasDocks(byte[] city) => (BitConverter.ToInt16(city, 0x5E) & (int)CityContents.Docks) != 0;
        // (a number the map has no city for reads as an empty record)
        Assert.All(world.LoadCity(3).ToArray(), b => Assert.Equal(0, b));
    }

    [Fact]
    public void APlaceIsAsMostOfTheGamesPlacesOfItsKind()
    {
        var places = MadeUpMap.FinishedWithout().CreateLocations();
        Assert.Equal(Location.GameCount, places.Count);
        foreach (var (kind, i) in MadeUpMap.Places.Select((p, i) => (p.Kind, i)))
        {
            var place = places[Location.CityCount + i];
            Assert.Equal((kind.Icon, $"The {kind.Word}", 3, 1), (place.Icon, place.Name, place.Danger, place.Size));
            Assert.Equal(kind.Word is "dragon-lair" or "devils-stone" or "sabbat-site" ? NewPlace.Closed : 100 + kind.Icon, place.ArrivalCard);
        }
        Assert.Equal(("Harbour Town", 20, 12, 6), (places[0].Name, places[0].X, places[0].Y, places[0].Size));
        // like city 12, whose size is 3
        Assert.Equal(("Hill Town", 3), (places[1].Name, places[1].Size));
    }

    [Fact]
    public void ATranslationOfTheGamesPlacesDoesNotTouchTheMapsNames()
    {
        var world = MadeUpMap.FinishedWithout();
        Assert.Equal("", world.FileLocationName(0));
        Assert.Equal("Home0", MadeUpMap.Home.FileLocationName(0));
        Assert.Equal("Ships lie here.", world.CityDescription(0));
    }

    // ---- a new game on it ------------------------------------------------------------------------------------------------------

    [Fact]
    public void ANewGameIsPutOnTheMapWithWhatBelongsToTheParty()
    {
        var world = MadeUpMap.FinishedWithout();
        var state = MadeUpMap.Game(MadeUpMap.Home, 60);
        state.Events.CreateHere(EventKinds.TravelBlessing, 24);
        state.Events.CreateHere(EventKinds.Unrest, 24);
        _ = state.City;
        var drawn = ((MscRandom)state.Random).State;
        MapStart.Put(state, world, MadeUpMap.Hill);
        Assert.Equal((MadeUpMap.FullName, MadeUpMap.Hill, "Hill Town"), (state.Data.Map?.FullName, state.CurrentLocation, state.Here?.Name));
        Assert.Equal(MadeUpMap.Hill, state.City.City);
        Assert.Equal([EventKinds.TravelBlessing], state.Events.All().Select(e => e.Event.Kind));
        Assert.Equal(drawn, ((MscRandom)state.Random).State);
        // any city of the map: every one of them comes up, no other number does
        Assert.Equal([0, 1, 2], Enumerable.Range(1, 40).Select(seed =>
        {
            var game = MadeUpMap.Game(MadeUpMap.Home, 60, (uint)seed);
            MapStart.Put(game, world, null);
            return game.CurrentLocation;
        }).Distinct().Order());
        Assert.Throws<ArgumentOutOfRangeException>(() => MapStart.Put(state, world, 3));
        Assert.Throws<ArgumentException>(() => MapStart.Put(state, MadeUpMap.Home, 0));
    }

    /// <summary>The Original rules are the game of 1992, which knows one world: never on a mod's map, nor with single fixes turned on.</summary>
    [Fact]
    public void AGameWithTheOriginalRulesIsNeverOnAMap()
    {
        Assert.False(MapStart.AllowedWith(OriginalBehaviour.Original));
        Assert.False(MapStart.AllowedWith(OriginalBehaviour.Faithful));
        Assert.True(MapStart.AllowedWith(OriginalBehaviour.Of(RulePreset.Fixed)));
        Assert.True(MapStart.AllowedWith(OriginalBehaviour.Of(RulePreset.Restored)));
    }

    [Fact]
    public void ATesterNamesTheMapAndTheCity()
    {
        var map = ModOf(MadeUpMap.Write()).Maps[0];
        Assert.Equal(new MapStartPlace(map, MadeUpMap.Harbour), MapStartPlace.Of(MadeUpMap.FullName, [map], out _));
        Assert.Equal(new MapStartPlace(map, MadeUpMap.Isle), MapStartPlace.Of(MadeUpMap.FullName + ":isle", [map], out _));
        foreach (var (named, says) in new[]
        {
            ("northland", "\"northland\" is no map; write <mod>:<map> or <mod>:<map>:<city>"),
            ("test-land:south", "no played mod has the map \"test-land:south\"; there is test-land:northland"),
            ("test-land:northland:riga", "the map \"test-land:northland\" has no city \"riga\""),
        })
        {
            Assert.Null(MapStartPlace.Of(named, [map], out var problem));
            Assert.Equal(says, problem);
        }
        Assert.Null(MapStartPlace.Of(MadeUpMap.FullName, [], out var none));
        Assert.Equal("no played mod has the map \"test-land:northland\"", none);
    }

    // ---- a saved game never holds a map ----------------------------------------------------------------------------------------

    [Fact]
    public void APlaceOfAMapIsNeverWrittenIntoASav()
    {
        var state = MadeUpMap.Game(MadeUpMap.FinishedWithout());
        Assert.Equal("the places of a mod's map (test-land:northland) cannot be in a .SAV", Assert.Throws<InvalidOperationException>(() => OriginalSaves.Write(state)).Message);
        // the quest screen's copy in memory is read back at once
        var (sav, bsv) = OriginalSaves.Write(state, staysInMemory: true);
        Assert.Equal("Harbour Town", OriginalSaves.Read(sav, bsv, "COPY.SAV", state.Data).State.Here?.Name);
    }

    /// <summary>A scenario file without a map is written as before; with one it names it.</summary>
    [Fact]
    public void AScenarioMayNameAMap()
    {
        Assert.DoesNotContain("\"map\"", new Simulation.GameScenario { Card = 1 }.ToJson(), StringComparison.Ordinal);
        var json = new Simulation.GameScenario { Card = 1, Map = MadeUpMap.FullName }.ToJson();
        Assert.Contains(string.Create(CultureInfo.InvariantCulture, $"\"map\": \"{MadeUpMap.FullName}\""), json, StringComparison.Ordinal);
        Assert.Equal(MadeUpMap.FullName, Simulation.GameScenario.FromJson(json, out _)?.Map);
    }
}
