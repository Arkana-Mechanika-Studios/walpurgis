using System.Text;
using System.Text.Json.Nodes;
using Darklands.Content.Maps;
using Darklands.Content;
using Darklands.Core.World;
using Darklands.Simulation.Maps;
using Darklands.Workshop.CardEditor;
using Darklands.Workshop.Maps;
using Darklands.Workshop.RecordsPage;
using Darklands.Workshop.Text;

namespace Darklands.Workshop.Tests;

/// <summary>
/// The edits of a mod's own map: only what was changed is another in its author's files, everything can be undone to the byte, the codes
/// saved games know are never given twice, and no file another program wrote is written over unasked. The lands are made up for the tests.
/// </summary>
public sealed class MapEditsTests
{
    private const string Map = "northland";

    internal const int Mill = Location.CityCount;

    private static readonly byte[] Mark = [0xEF, 0xBB, 0xBF];

    /// <summary>
    /// A file written by hand: a mark at its start, Windows' line ends, comments, odd spaces, words nobody knows, no last line end.
    /// </summary>
    internal const string ByHand = """
        {
          // the land of the north
          "id" : "northland", "number":1,
          "name": "The Northland",   "map": "land.txt", "mood": { "colour" : [ 1,2 ,3 ] },
          "crossings": [ { "city": "seaham", "homeCity": 3 } /* the old way */ ],
          "cities": [
            // the first town
            { "id": "seaham", "name": "Seaham", "like": 3,  "x": 20, "y": 40,  "exit": [ 20,  42 ], "docks": [ "isle" ] },   // by the sea
            { "id": "isle",   "name": "Isle",   "like": 50, "x": 60, "y": 40,  "exit": [ 60,  42 ], "docks": [ "seaham" ] },

            /* a town
               of the hills */
            {
              "id": "hill", "name": "Hill", "tune": 1.50,
              "like": 12,
              "x": 40, "y": 90, "exit": [40, 92]
            },
          ],
          "places": [
            { "name": "Old Mill", "kind": "village", "x": 30, "y": 70 }, // it grinds
            // a mine without a code
            { "name": "The Pit", "kind": "mine", "x": 50, "y": 70 },
            { "id": "keep", "name": "The Keep", "kind": "castle", "x": 30, "y": 110 }
          ]
        }
        """;

    // a plain land with a sea at the left and towns' grounds; its last line has no end
    internal static string Land()
    {
        var rows = Enumerable.Range(0, 140).Select(_ => ("~~~~" + new string('_', 76)).ToCharArray()).ToArray();
        foreach (var (column, row) in new[] { (20, 40), (60, 40), (40, 90) })
        {
            foreach (var (c, r) in new[] { (column, row), (column + 1, row), (column - 1, row + 1), (column, row + 1) })
            {
                rows[r][c] = '*';
            }
        }
        // letters the program would write otherwise, were it to write the file anew
        rows[10][30] = 't';
        rows[10][31] = 'T';
        return string.Join("\r\n", rows.Select(r => new string(r)));
    }

    // runs on a mod that has the map above, beside a story of its own. (No window: the folders all the Workshop's windows share stay as they
    // are, for these tests run beside those of the windows)
    internal static Task OnMod(string name, Action<RecordsProject, string> run)
    {
        if (GameFolder.Files is not { } files)
        {
            return Task.CompletedTask;
        }
        var root = Directory.CreateTempSubdirectory(name).FullName;
        try
        {
            OnMod(root, files, run);
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
        return Task.CompletedTask;
    }

    private static void OnMod(string root, GameFiles files, Action<RecordsProject, string> run)
    {
        var project = RecordsProject.Create(Path.Combine(root, "mods", "my-mod"), "My mod", GameData.For(files));
        var folder = Path.Combine(project.Folder, "world", Map);
        Directory.CreateDirectory(folder);
        File.WriteAllBytes(Path.Combine(folder, "world.json"), [.. Mark, .. Encoding.UTF8.GetBytes(ByHand.ReplaceLineEndings("\r\n"))]);
        File.WriteAllText(Path.Combine(folder, "land.txt"), Land());
        Assert.Null(project.NameMap(Map, "The Northland", null));
        project.Save();
        run(project, folder);
    }

    internal static (byte[] World, byte[] Land) Bytes(string folder) => (File.ReadAllBytes(Path.Combine(folder, "world.json")), File.ReadAllBytes(Path.Combine(folder, "land.txt")));

    internal static string Text(byte[] bytes) => Encoding.UTF8.GetString(bytes);

    internal static OwnMap MapOf(RecordsProject project) => project.Maps.Single();

    internal static string Done(RecordsProject project, Func<OwnMap, MapEdit> edit)
    {
        var (refused, said) = project.EditMap(Map, edit);
        Assert.Null(refused);
        return said;
    }

    internal static string Refused(RecordsProject project, Func<OwnMap, MapEdit> edit)
    {
        var (steps, before) = (project.UndoSteps.Count, MapOf(project));
        var (refused, _) = project.EditMap(Map, edit);
        Assert.Equal(steps, project.UndoSteps.Count);
        Assert.Same(before, MapOf(project));
        return Assert.IsType<string>(refused);
    }

    // the lines of a file that are not as they were, "- old" and "+ new"
    private static List<string> Changes(byte[] before, byte[] after)
    {
        var (old, now) = (Text(before).Split("\r\n"), Text(after).Split("\r\n"));
        return [.. old.Except(now).Select(l => "- " + l.Trim()), .. now.Except(old).Select(l => "+ " + l.Trim())];
    }

    [Fact]
    public Task OnlyTheNumbersOfWhatMovedAreOthersInTheFile() => OnMod("dl-edit-move", (project, folder) =>
    {
        var (world, land) = Bytes(folder);
        Assert.DoesNotContain(MapOf(project).Findings, f => f.IsProblem);
        // nothing changed: nothing written
        project.Save();
        Assert.Equal((Text(world), Text(land)), (Text(Bytes(folder).World), Text(Bytes(folder).Land)));

        Assert.Equal("Moved The Keep.", Done(project, m => MapEdits.Move(m, Mill + 2, (33, 101))));
        Assert.True(project.Dirty);
        Assert.Equal(Text(world), Text(Bytes(folder).World));
        project.Save();
        Assert.False(project.Dirty);
        var (now, landNow) = Bytes(folder);
        Assert.Equal(land, landNow);
        Assert.Equal(Mark, now[..3]);
        Assert.Equal(["- { \"id\": \"keep\", \"name\": \"The Keep\", \"kind\": \"castle\", \"x\": 30, \"y\": 110 }",
            "+ { \"id\": \"keep\", \"name\": \"The Keep\", \"kind\": \"castle\", \"x\": 33, \"y\": 101 }"], Changes(world, now));

        // a town: its square, its gate and its ground go together, and the comment beside it stays
        var said = Done(project, m => MapEdits.Move(m, 0, (22, 61)));
        Assert.StartsWith("Moved Seaham. 8 squares of land.txt changed with it.", said, StringComparison.Ordinal);
        project.Save();
        var (last, lastLand) = Bytes(folder);
        Assert.Contains("\"x\": 22, \"y\": 61,  \"exit\": [ 22,  63 ], \"docks\": [ \"isle\" ] },   // by the sea", Text(last), StringComparison.Ordinal);
        Assert.Equal(2, Changes(now, last).Count);
        Assert.Equal(8, Text(land).Zip(Text(lastLand)).Count(p => p.First != p.Second));
        Assert.Equal(Text(land).Length, Text(lastLand).Length);

        // a place without a code is known by where it stands: that is said
        Assert.Contains("saved games know it by where it stands", Done(project, m => MapEdits.Move(m, Mill + 1, (52, 72))), StringComparison.Ordinal);
    });

    [Fact]
    public Task CommentsStayWithTheirsWhenSomeGoAndOthersCome() => OnMod("dl-edit-comments", (project, folder) =>
    {
        var before = Bytes(folder);
        Assert.Equal("Took out Old Mill.", Done(project, m => MapEdits.TakeOut(m, Mill, [], project.Story)));
        Assert.Null(project.EditMap(Map, m => MapEdits.PutDown(m, "monastery", (60, 100), project.UsedOnMap(Map), out _)).Refused);
        Done(project, m => MapEdits.Move(m, Mill, (51, 75)));
        project.Save();
        var now = Text(Bytes(folder).World);
        Assert.DoesNotContain("grinds", now, StringComparison.Ordinal);
        Assert.Contains("    // a mine without a code\r\n    { \"name\": \"The Pit\", \"kind\": \"mine\", \"x\": 51, \"y\": 75 },\r\n    { \"id\": \"keep\"", now, StringComparison.Ordinal);
        Assert.Contains("\"y\": 110 },\r\n    { \"id\": \"new-monastery\", \"name\": \"New monastery\", \"kind\": \"monastery\", \"x\": 60, \"y\": 100 }\r\n  ]", now, StringComparison.Ordinal);
        Assert.DoesNotContain('\n', now.Replace("\r\n", "", StringComparison.Ordinal));
        Assert.Equal(before.Land, Bytes(folder).Land);
        Assert.DoesNotContain(MapOf(project).Findings, f => f.IsProblem);

        // a town goes with the ships to it, and leaves the land around it
        Assert.StartsWith("Took out Seaham and 2 ship lines. 4 squares of land.txt changed with it. The comment above it went with it.",
            Done(project, m => MapEdits.TakeOut(m, 0, [], project.Story)), StringComparison.Ordinal);
        project.Save();
        now = Text(Bytes(folder).World);
        Assert.DoesNotContain("seaham", now, StringComparison.Ordinal);
        Assert.Contains("of the hills */", now, StringComparison.Ordinal);
        Assert.DoesNotContain('*', Text(Bytes(folder).Land).Split("\r\n")[40][..30]);
        Assert.DoesNotContain(MapOf(project).Findings, f => f.IsProblem);
        // the last but one goes too: the map is unfinished then, and says what comes next
        Done(project, m => MapEdits.TakeOut(m, 0, [], project.Story));
        Assert.Equal(MapSteps.OneTown, MapSteps.NextTown(MapOf(project)));
        Done(project, m => MapEdits.TakeOut(m, 0, [], project.Story));
        Assert.Equal(MapSteps.TwoTowns, MapSteps.NextTown(MapOf(project)));
        project.Undo();
        project.Undo();
        Assert.Null(MapSteps.NextTown(MapOf(project)));
    });

    [Fact]
    public Task AfterAHundredEditsUndoingAllGivesTheSameBytes() => OnMod("dl-edit-undo", (project, folder) =>
    {
        var before = Bytes(folder);
        var random = new Random(20);
        var steps = project.UndoSteps.Count;
        var texts = new List<string>();
        for (var tries = 0; texts.Count < 100 && tries < 2000; tries++)
        {
            var map = MapOf(project);
            var spot = map.Spots[random.Next(map.Spots.Count)];
            var at = (random.Next(4, 78), random.Next(6, 136));
            var kinds = MapPlaceKind.All;
            var refused = project.EditMap(Map, m => random.Next(10) switch
            {
                < 3 => MapEdits.Move(m, spot.Number, at),
                3 => MapEdits.PutDown(m, OwnSpot.Town, at, project.UsedOnMap(Map), out _),
                4 => MapEdits.PutDown(m, kinds[random.Next(kinds.Count)].Word, at, project.UsedOnMap(Map), out _),
                5 when random.Next(3) == 0 => MapEdits.TakeOut(m, spot.Number, [], project.Story),
                5 or 6 => MapEdits.Rename(m, spot.Number, "Name " + tries, id => project.IsSavedOnMap(Map, id), project.UsedOnMap(Map), _ => false, project.Story),
                7 => MapEdits.Ships(m, spot.Number, random.Next(3), random.Next(2) == 0, random.Next(2) == 0),
                8 => MapEdits.HomeShips(m, spot.Number, 3, "Home", random.Next(2) == 0),
                _ => MapEdits.Set(m, spot.Number, "size", JsonValue.Create(random.Next(1, 9)), "Size"),
            }).Refused;
            if (project.UndoSteps.Count > steps + texts.Count)
            {
                Assert.Null(refused);
                texts.Add(MapOf(project).Draft.World + MapOf(project).Draft.Land!.Text);
                Assert.DoesNotContain(MapOf(project).Findings, f => f.IsProblem);
            }
        }
        Assert.Equal(100, texts.Count);
        project.Save();
        var last = Bytes(folder);
        for (var i = 98; i >= 0; i--)
        {
            Assert.NotNull(project.Undo());
            Assert.Equal(texts[i], MapOf(project).Draft.World + MapOf(project).Draft.Land!.Text);
        }
        project.Undo();
        project.Save();
        Assert.Equal((Text(before.World), Text(before.Land)), (Text(Bytes(folder).World), Text(Bytes(folder).Land)));
        for (var i = 0; i < 100; i++)
        {
            Assert.NotNull(project.Redo());
        }
        project.Save();
        Assert.Equal((Text(last.World), Text(last.Land)), (Text(Bytes(folder).World), Text(Bytes(folder).Land)));
        // read afresh, it is the same map, without a mistake
        var again = RecordsProject.Open(project.Folder, project.Game);
        Assert.False(again.Dirty);
        Assert.Equal(texts[^1], MapOf(again).Draft.World + MapOf(again).Draft.Land!.Text);
    });

    [Fact]
    public Task ATownKeepsItsShapeAndCanBeEnteredWhereverItIsPut() => OnMod("dl-edit-shape", (project, _) =>
    {
        // the squares of its ground seen from the town, in half squares: every other row stands half a square further right
        static string Shape(OwnMap map, OwnSpot town) => string.Join(' ', new MapStand(map, map.Draft.Land!, town).GroundOf(town)
            .Select(s => (Row: s.Row - town.At!.Value.Row, Half: 2 * s.Column + s.Row % 2 - 2 * town.At.Value.Column - town.At.Value.Row % 2)).Order().Select(s => $"{s.Row}:{s.Half}"));
        var shape = Shape(MapOf(project), MapOf(project).Spot(2)!);
        var grounds = MapOf(project).Draft.Land!.Text.Count(c => c == '*');
        foreach (var at in new[] { (40, 91), (41, 88), (30, 57), (62, 45), (62, 100), (70, 7), (10, 133), (40, 90) })
        {
            var (refused, _) = project.EditMap(Map, m => MapEdits.Move(m, 2, at));
            Assert.True(refused is null, $"{at}: {refused}");
            var map = MapOf(project);
            Assert.Equal(shape, Shape(map, map.Spot(2)!));
            Assert.Equal(grounds, map.Draft.Land!.Text.Count(c => c == '*'));
            var world = project.MapWorld(Map)!;
            Assert.DoesNotContain(ModMapCheck.Find(map.Sound!, world, project.Game.World).All, f => f.Place == 2);
        }
    });

    /// <summary>
    /// A town and every kind of place there is can be put down, the main story's among them: the name each has until its author gives it one
    /// is one the game reads.
    /// </summary>
    [Fact]
    public Task EveryKindCanBePutDown() => OnMod("dl-edit-every-kind", (project, _) =>
    {
        var at = (Column: 12, Row: 14);
        List<string> kinds = [OwnSpot.Town, .. MapPlaceKind.All.Select(k => k.Word)];
        // the menu "+ Place..." has them all
        Assert.Equal(kinds.Order(), MapWords.Groups.SelectMany(g => g.Kinds).Select(k => k.Kind).Order());
        foreach (var kind in kinds)
        {
            var number = -1;
            Assert.Null(project.EditMap(Map, m => MapEdits.PutDown(m, kind, at, project.UsedOnMap(Map), out number)).Refused);
            var put = MapOf(project).Spot(number)!;
            Assert.Equal((kind, at), (put.Kind, put.At));
            Assert.InRange(put.Name.Length, 5, ModMapBuilder.MostName);
            Assert.StartsWith("New ", put.Name, StringComparison.Ordinal);
            at = at.Column > 60 ? (12, at.Row + 8) : (at.Column + 10, at.Row);
        }
        project.Save();
        var mod = Darklands.Simulation.Mods.ModFolder.From(Darklands.Content.ModFolders.Read(project.Folder));
        Assert.Empty(mod.Problems);
        Assert.Equal(kinds.Count + 6, mod.Maps.Single().Cities.Count + mod.Maps.Single().Places.Count);
    });

    [Fact]
    public Task CodesSavedGamesKnowAreNeverGivenAgain() => OnMod("dl-edit-codes", (project, folder) =>
    {
        int number = 0;
        MapEdit New(OwnMap m) => MapEdits.PutDown(m, "village", (60, 100), project.UsedOnMap(Map), out number);
        MapEdit Named(OwnMap m, string name) =>
            MapEdits.Rename(m, number, name, id => project.IsSavedOnMap(Map, id), project.UsedOnMap(Map), id => project.NamesOnMap(Map, id).Count > 0, project.Story);
        string Code() => MapOf(project).Spot(number)!.Id!;
        Done(project, New);
        Assert.Equal("new-village", Code());
        // the code follows the name until a version with it is saved
        Done(project, m => Named(m, "Old Farm"));
        Assert.Equal("old-farm", Code());
        Done(project, m => Named(m, "Isle"));
        Assert.Equal("isle-2", Code());
        Done(project, m => Named(m, "Farm"));
        project.Save();
        Done(project, m => Named(m, "Great Farm"));
        Assert.Equal("farm", Code());
        project.Save();

        // taken out and saved: a new one of that name gets another
        Done(project, m => MapEdits.TakeOut(m, number, [], project.Story));
        project.Save();
        Done(project, New);
        Done(project, m => Named(m, "Farm"));
        Assert.Equal("farm-2", Code());
        Assert.Contains("northland:farm", project.UsedBefore(UsedIds.OnMaps));
        Assert.Contains("northland:farm", RecordsProject.Open(project.Folder, project.Game).UsedBefore(UsedIds.OnMaps));

        // a code changed by its author goes wherever the map names it, and into the new game; no two are the same
        Assert.Null(project.SetNewGame(Map, JsonValue.Create("seaham")));
        Assert.Contains("has this code", Refused(project, m => MapEdits.ChangeId(m, 0, "isle", [], project.Story)), StringComparison.Ordinal);
        Assert.Contains("small letters", Refused(project, m => MapEdits.ChangeId(m, 0, "Sea Ham", [], project.Story)), StringComparison.Ordinal);
        Done(project, m => MapEdits.ChangeId(m, 0, "port", [], project.Story));
        project.Save();
        var world = Text(Bytes(folder).World);
        Assert.DoesNotContain("seaham", world, StringComparison.Ordinal);
        Assert.Contains("\"city\": \"port\", \"homeCity\": 3 } /* the old way */", world, StringComparison.Ordinal);
        Assert.Equal("port", project.MapEntry(Map)!["newGame"]!.GetValue<string>());
        Assert.DoesNotContain(MapOf(project).Findings, f => f.IsProblem);
    });

    [Fact]
    public Task WhatAStoryNamesIsNotTakenOut() => OnMod("dl-edit-named", (project, _) =>
    {
        const string Card = """
            { "number": 900, "savesAs": 12, "picture": "xms107", "pages": [ { "id": "start", "text": "A ship.",
              "options": [ { "text": "Go.", "do": { "sail": "northland", "to": "hill" }, "otherwise": 12 }, { "text": "Stay.", "if": "at(northland:keep)", "next": 12 } ] } ] }
            """;
        Assert.Null(project.AddCard((JsonObject)KeptJson.Parse(Card)!, "A voyage"));
        Assert.Equal(["card 900"], project.NamesOnMap(Map, "hill"));
        Assert.Equal(["card 900"], project.NamesOnMap(Map, "keep"));
        Assert.Empty(project.NamesOnMap(Map, "isle"));
        Assert.Empty(project.NamesOnMap(Map, "kee"));
        Assert.Equal("The mod still names Hill, in card 900. Change that first.", Refused(project, m => MapEdits.TakeOut(m, 2, project.NamesOnMap(Map, "hill"), project.Story)));
        Assert.Equal("The mod still names Hill by its code, in card 900. Change that first.",
            Refused(project, m => MapEdits.ChangeId(m, 2, "mount", project.NamesOnMap(Map, "hill"), project.Story)));
    });

    [Fact]
    public Task WhatTheGameWouldRefuseIsRefusedInItsWords() => OnMod("dl-edit-refused", (project, _) =>
    {
        MapEdit Name(OwnMap m, string name) => MapEdits.Rename(m, 0, name, _ => true, project.UsedOnMap(Map), _ => false, project.Story);
        Assert.Contains("has 27 letters, the game has room for 20", Refused(project, m => Name(m, "Seaham of the Northern Isle")), StringComparison.Ordinal);
        Assert.Contains("cannot show", Refused(project, m => Name(m, "Ho\u0142m")), StringComparison.Ordinal);
        Assert.Contains("\"size\" must be a whole number from 3 to 8", Refused(project, m => MapEdits.Set(m, 0, "size", JsonValue.Create(9), "Size")), StringComparison.Ordinal);
        Assert.Contains("that is the sea", Refused(project, m => MapEdits.Move(m, 0, (2, 40))), StringComparison.Ordinal);
        Assert.Contains("Isle stands there", Refused(project, m => MapEdits.Move(m, 0, (60, 40))), StringComparison.Ordinal);
        Assert.Contains("too near", Refused(project, m => MapEdits.Move(m, Mill, (61, 41))), StringComparison.Ordinal);
        Assert.Contains("off the map", Refused(project, m => MapEdits.Move(m, 0, (95, 40))), StringComparison.Ordinal);
        Assert.Contains("a town's ground", Refused(project, m => MapEdits.Gate(m, 0, (20, 40))), StringComparison.Ordinal);
        Assert.Contains("begins with {", Refused(project, m => MapEdits.Text(m, 0, "{ \"id\": \"seaham\" ")), StringComparison.Ordinal);
        Assert.Contains("Change the code", Refused(project, m => MapEdits.Text(m, 0, MapOf(project).Spot(0)!.Text.Replace("\"seaham\"", "\"port\"", StringComparison.Ordinal))), StringComparison.Ordinal);
        Assert.Contains("must be a whole number", Refused(project, m => MapEdits.Text(m, 0, MapOf(project).Spot(0)!.Text.Replace("\"y\": 40", "\"y\": \"40\"", StringComparison.Ordinal))), StringComparison.Ordinal);

        // a harbour has room for four, the game's lands counted
        foreach (var column in new[] { 30, 50 })
        {
            Done(project, m => MapEdits.PutDown(m, OwnSpot.Town, (column, 20), project.UsedOnMap(Map), out int _));
        }
        Assert.Equal("Ships sail between Seaham and Hill.", Done(project, m => MapEdits.Ships(m, 0, 2, there: true, back: true)));
        Assert.Equal("Ships sail from Seaham to New town, and none back.", Done(project, m => MapEdits.Ships(m, 0, 3, there: true, back: false)));
        Assert.Contains("four others at most, and those of", Refused(project, m => MapEdits.Ships(m, 0, 4, there: true, back: false)), StringComparison.Ordinal);
        Assert.Contains("four others at most, and those of", Refused(project, m => MapEdits.HomeShips(m, 0, 5, "Lands", sail: true)), StringComparison.Ordinal);
        Done(project, m => MapEdits.HomeShips(m, 0, 3, "Lands", sail: false));
        Done(project, m => MapEdits.Ships(m, 0, 4, there: true, back: true));
        Assert.DoesNotContain(MapOf(project).Findings, f => f.IsProblem);
    });

    [Fact]
    public Task AFileChangedInAnotherProgramIsNeverWrittenOverUnasked() => OnMod("dl-edit-outside", (project, folder) =>
    {
        var file = Path.Combine(folder, "land.txt");
        void Painted(char letter)
        {
            var text = File.ReadAllText(file);
            File.WriteAllText(file, letter + text[1..]);
            File.SetLastWriteTimeUtc(file, DateTime.UtcNow.AddSeconds(letter));
        }
        // nothing changed here: it is read again, and an Undo of what was done before does not bring the old land back
        Done(project, m => MapEdits.Move(m, 0, (22, 60)));
        Done(project, m => MapEdits.Set(m, 0, "size", JsonValue.Create(5), "Size"));
        project.Save();
        Painted('=');
        Assert.Equal('=', MapOf(project).Draft.Land![0, 0]);
        Assert.False(project.Dirty);
        Assert.Equal(["Brought in the map The Northland"], project.UndoSteps);

        // changed here and there: nothing is written until the modder has chosen
        Done(project, m => MapEdits.Move(m, 0, (24, 60)));
        Painted('-');
        Assert.Contains("changed in another program", Assert.Throws<InvalidDataException>(project.Save).Message, StringComparison.Ordinal);
        Assert.Equal([Map], project.MapsChangedElsewhere);
        Assert.Equal('-', File.ReadAllText(file)[0]);
        Assert.Contains("choose first", project.EditMap(Map, m => MapEdits.Move(m, 0, (26, 60))).Refused, StringComparison.Ordinal);
        project.SettleMap(Map, mine: false);
        Assert.Equal(('-', (22, 60)), (MapOf(project).Draft.Land![0, 0], MapOf(project).Spot(0)!.At!.Value));
        Assert.False(project.Dirty);

        Done(project, m => MapEdits.Move(m, 0, (24, 60)));
        Painted('.');
        _ = project.Maps;
        project.SettleMap(Map, mine: true);
        Assert.True(project.Dirty);
        project.Save();
        Assert.Equal('-', File.ReadAllText(file)[0]);
        Assert.Contains("\"x\": 24, \"y\": 60", Text(Bytes(folder).World), StringComparison.Ordinal);
        Assert.Equal(["land.txt", "world.json"], Directory.GetFiles(folder).Select(f => Path.GetFileName(f)!).Order(StringComparer.Ordinal));
    });

    [Fact]
    public Task AFileThePageCannotWriteBackExactlyIsNotChanged() => OnMod("dl-edit-fixed", (project, folder) =>
    {
        // a word written twice, and a file that is not UTF-8
        File.WriteAllText(Path.Combine(folder, "world.json"), ByHand.Replace("\"number\":1", "\"number\":1, \"number\": 2", StringComparison.Ordinal));
        Assert.Contains("twice between the same braces", project.EditMap(Map, m => MapEdits.Set(m, 0, "size", null, "Size")).Refused, StringComparison.Ordinal);
        var bytes = Encoding.Latin1.GetBytes(ByHand.Replace("by the sea", "an der S\u00FCdsee", StringComparison.Ordinal));
        File.WriteAllBytes(Path.Combine(folder, "world.json"), bytes);
        Assert.Contains("not written as UTF-8", project.EditMap(Map, m => MapEdits.Set(m, 0, "size", JsonValue.Create(5), "Size")).Refused, StringComparison.Ordinal);
        Assert.Equal(3, MapOf(project).Spots.Count(s => s.IsTown));
        project.Save();
        Assert.Equal(bytes, File.ReadAllBytes(Path.Combine(folder, "world.json")));
    });
}
