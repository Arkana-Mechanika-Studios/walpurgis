using System.Text.Json.Nodes;
using Darklands.Workshop.CardEditor;
using Darklands.Workshop.Maps;
using Darklands.Workshop.RecordsPage;
using Darklands.Workshop.Text;
using static Darklands.Workshop.Tests.MapEditsTests;

namespace Darklands.Workshop.Tests;

/// <summary>
/// A map's two files beside other programs, and the mistakes made in them by hand: a Save writes both or neither, a file that cannot be read
/// for a moment costs nothing, two towns with one code can be told apart, and a town set down for a moment leaves the land as it was. The
/// lands are made up for the tests.
/// </summary>
public sealed class MapFilesTests
{
    private const string World = "world.json", TheLand = "land.txt";

    private static void Later(string file) => File.SetLastWriteTimeUtc(file, File.GetLastWriteTimeUtc(file).AddSeconds(2));

    private static void ByHand(string folder, string old, string now)
    {
        var file = Path.Combine(folder, World);
        var text = File.ReadAllText(file);
        Assert.Contains(old, text, StringComparison.Ordinal);
        File.WriteAllText(file, text.Replace(old, now, StringComparison.Ordinal));
        Later(file);
    }

    private static char At(RecordsProject project, int column, int row) => MapOf(project).Draft.Land![column, row];

    [Fact]
    public Task ASaveWritesBothFilesOrNeither() => OnMod("dl-files-both", (project, folder) =>
    {
        var (world, land) = Bytes(folder);
        var manifest = File.ReadAllBytes(Path.Combine(project.Folder, "mod.json"));
        // a town moved changes both files; the land may be read by all, and written by nobody
        Done(project, m => MapEdits.Move(m, 0, (24, 60)));
        using (File.Open(Path.Combine(folder, TheLand), FileMode.Open, FileAccess.Read, FileShare.Read))
        {
            Assert.Contains("land.txt of the map \"northland\" cannot be written", Assert.Throws<IOException>(project.Save).Message, StringComparison.Ordinal);
        }
        File.SetAttributes(Path.Combine(folder, TheLand), FileAttributes.ReadOnly);
        Assert.Contains("its files are as they were", Assert.Throws<IOException>(project.Save).Message, StringComparison.Ordinal);
        File.SetAttributes(Path.Combine(folder, TheLand), FileAttributes.Normal);
        Assert.Equal(world, Bytes(folder).World);
        Assert.Equal(land, Bytes(folder).Land);
        Assert.Equal(manifest, File.ReadAllBytes(Path.Combine(project.Folder, "mod.json")));
        Assert.Equal([TheLand, World], Directory.GetFiles(folder).Select(f => Path.GetFileName(f)!).Order(StringComparer.Ordinal));
        // nothing is asked, and nothing is lost: once it can be written, it is
        Assert.Empty(project.MapsChangedElsewhere);
        Assert.True(project.Dirty);
        project.Save();
        Assert.Equal(["world/northland/world.json", "world/northland/land.txt"], project.MapFilesSaved);
        Assert.Contains("\"x\": 24, \"y\": 60", MapEditsTests.Text(Bytes(folder).World), StringComparison.Ordinal);
        Assert.NotEqual(land, Bytes(folder).Land);
    });

    [Fact]
    public Task AFileThatCannotBeReadForAMomentCostsNothing() => OnMod("dl-files-locked", (project, folder) =>
    {
        var file = Path.Combine(folder, TheLand);
        Done(project, m => MapEdits.Move(m, 0, (24, 60)));
        project.Save();
        var steps = project.UndoSteps;
        // written by another program, which has it open still
        File.WriteAllText(file, "_" + File.ReadAllText(file)[1..]);
        Later(file);
        using (File.Open(file, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
        {
            Assert.NotNull(MapOf(project).Land);
            Assert.Equal(TheLand, project.MapsNotRead["northland"]);
        }
        // its length and time are the same as while it could not be read
        Assert.Equal('_', At(project, 0, 0));
        Assert.Empty(project.MapsNotRead);

        // gone for a moment, with a change here that is not saved
        Done(project, m => MapEdits.Set(m, 0, "size", JsonValue.Create(5), "Size"));
        foreach (var name in new[] { TheLand, World })
        {
            var path = Path.Combine(folder, name);
            File.Move(path, path + ".away");
            Assert.NotNull(MapOf(project).Land);
            Assert.Equal(name, project.MapsNotRead["northland"]);
            File.Move(path + ".away", path);
            Assert.NotNull(MapOf(project).Land);
            Assert.Empty(project.MapsNotRead);
        }
        Assert.Empty(project.MapsChangedElsewhere);
        Assert.Equal(["Size of Seaham", .. steps.Where(s => s != "Moved Seaham")], project.UndoSteps);
        project.Save();

        // a map whose land was missing from the first is read once it is there
        File.Move(file, file + ".away");
        var again = RecordsProject.Open(project.Folder, project.Game);
        Assert.Null(again.Maps.Single().Land);
        File.Move(file + ".away", file);
        Assert.NotNull(again.Maps.Single().Land);
    });

    [Fact]
    public Task OfTwoWithOneCodeOnlyTheChosenGetsAnother() => OnMod("dl-files-twins", (project, folder) =>
    {
        // the hill was copied from the isle, and its code left as it was: Seaham's ships sail to "isle"
        ByHand(folder, "\"id\": \"hill\"", "\"id\": \"isle\"");
        Assert.Equal(["seaham", "isle", "isle"], MapOf(project).Spots.Where(s => s.IsTown).Select(s => s.Id));
        MapEdit Change(OwnMap m, string to, bool? meant) => MapEdits.ChangeId(m, 2, to, project.NamesOnMap(m.Id, "isle"), project.Story, meant);
        Assert.Equal("Hill and Isle have the same code, and a line of ships names it. Say first which of the two is meant.", Refused(project, m => Change(m, "hill", null)));
        Done(project, m => Change(m, "hill", meant: false));
        Assert.Equal(["seaham", "isle", "hill"], MapOf(project).Spots.Where(s => s.IsTown).Select(s => s.Id));
        Assert.Equal(["isle"], MapEdits.DocksOf(MapOf(project).Spot(0)!));
        project.Undo();
        Done(project, m => Change(m, "hill", meant: true));
        Assert.Equal(["seaham", "isle", "hill"], MapOf(project).Spots.Where(s => s.IsTown).Select(s => s.Id));
        Assert.Equal(["hill"], MapEdits.DocksOf(MapOf(project).Spot(0)!));
        project.Undo();
        // its name does not take the code along either; taken out, it leaves the ships to the other
        Done(project, m => MapEdits.Rename(m, 2, "Isle Hill", _ => false, new HashSet<string>(), _ => false, project.Story));
        Assert.Equal(["seaham", "isle", "isle"], MapOf(project).Spots.Where(s => s.IsTown).Select(s => s.Id));
        Done(project, m => MapEdits.TakeOut(m, 2, project.NamesOnMap(m.Id, "isle"), project.Story));
        Assert.Equal(["isle"], MapEdits.DocksOf(MapOf(project).Spot(0)!));

        // a place with a town's code: ships sail to towns alone, so nothing need be asked
        ByHand(folder, "\"id\": \"keep\"", "\"id\": \"seaham\"");
        Assert.Equal("isle", MapOf(project).Spot(1)!.Id);
        project.SettleMap("northland", mine: false);
        Done(project, m => MapEdits.ChangeId(m, Mill + 2, "keep", [], project.Story));
        Assert.Equal("seaham", MapOf(project).Spot(0)!.Id);
        Assert.Equal(["seaham"], MapEdits.DocksOf(MapOf(project).Spot(1)!));
    });

    [Fact]
    public Task ATownSetDownForAMomentLeavesTheLandAsItWas() => OnMod("dl-files-covered", (project, folder) =>
    {
        // a road and a small river, one beside the other
        var file = Path.Combine(folder, TheLand);
        var rows = File.ReadAllText(file).Split("\r\n").Select(r => r.ToCharArray()).ToArray();
        for (var column = 10; column < 40; column++)
        {
            (rows[70][column], rows[71][column]) = ('+', '-');
        }
        File.WriteAllText(file, string.Join("\r\n", rows.Select(r => new string(r))));
        Later(file);
        string Rows(int from, int to) => string.Join('\n', Enumerable.Range(from, to - from).Select(r => new string([.. Enumerable.Range(0, 80).Select(c => At(project, c, r))])));
        var before = Rows(60, 80);

        Assert.Contains("It lies on a road and a small river now", Done(project, m => MapEdits.Move(m, 0, (22, 70))), StringComparison.Ordinal);
        Assert.NotEqual(before, Rows(60, 80));
        // a step aside, over its own ground, then away, with a Save between
        Done(project, m => MapEdits.Move(m, 0, (23, 70)));
        project.Save();
        ByHand(folder, "the land of the north", "my land");
        Assert.DoesNotContain("It lies on", Done(project, m => MapEdits.Move(m, 0, (22, 40))), StringComparison.Ordinal);
        Assert.Equal(before, Rows(60, 80));
        // an Undo knows it too; and a town taken out gives the road back
        project.Undo();
        Done(project, m => MapEdits.TakeOut(m, 0, [], project.Story));
        Assert.Equal(before, Rows(60, 80));
    });

    [Fact]
    public Task TwoTownsSideBySideShareAllTheirGround() => OnMod("dl-files-close", (project, folder) =>
    {
        // two towns in one row with a square of ground as far from the one as from the other
        var file = Path.Combine(folder, TheLand);
        var rows = File.ReadAllText(file).Split("\r\n").Select(r => r.ToCharArray()).ToArray();
        foreach (var (column, row) in new[] { (20, 40), (21, 40), (22, 40), (23, 40), (24, 40), (19, 41), (20, 41), (21, 41), (22, 41), (23, 41), (24, 41) })
        {
            rows[row][column] = '*';
        }
        File.WriteAllText(file, string.Join("\r\n", rows.Select(r => new string(r))));
        Later(file);
        ByHand(folder, "\"x\": 60, \"y\": 40", "\"x\": 24, \"y\": 40");
        var map = MapOf(project);
        var stand = new MapStand(map, map.Draft.Land!, map.Spot(0)!);
        var (one, other) = (stand.GroundOf(map.Spot(0)!), stand.GroundOf(map.Spot(1)!));
        Assert.Empty(one.Intersect(other));
        Assert.Equal(11, one.Count + other.Count);
        Done(project, m => MapEdits.TakeOut(m, 1, [], project.Story));
        Done(project, m => MapEdits.Move(m, 0, (22, 60)));
        Assert.DoesNotContain('*', Enumerable.Range(36, 10).SelectMany(r => Enumerable.Range(0, 40).Select(c => At(project, c, r))));
    });

    [Fact]
    public Task ACodeTakenOutByHandIsNotGivenAgain() => OnMod("dl-files-given-up", (project, folder) =>
    {
        ByHand(folder, "{ \"id\": \"keep\", \"name\": \"The Keep\", \"kind\": \"castle\", \"x\": 30, \"y\": 110 }", "");
        Assert.DoesNotContain(MapOf(project).Spots, s => s.Id == "keep");
        Assert.Contains("keep", project.UsedOnMap("northland"));
        Assert.False(project.Dirty);
        // nothing was saved, and the next time the Workshop opens the mod it is known still
        Assert.Contains("keep", RecordsProject.Open(project.Folder, project.Game).UsedOnMap("northland"));

        // one put down and saved here, then taken out by hand by way of a mistake
        Done(project, m => MapEdits.PutDown(m, "mine", (50, 30), new HashSet<string>(), out _));
        Done(project, m => MapEdits.Rename(m, m.Spots[^1].Number, "Deep Pit", _ => false, new HashSet<string>(), _ => false, project.Story));
        project.Save();
        var file = Path.Combine(folder, World);
        var json = (JsonObject)KeptJson.Parse(File.ReadAllText(file))!;
        ByHand(folder, "\"places\"", "\"places");
        Assert.NotNull(MapOf(project).Draft.Fixed);
        ((JsonArray)json["places"]!).RemoveAt(((JsonArray)json["places"]!).Count - 1);
        File.WriteAllText(file, json.ToJsonString());
        Later(file);
        Assert.Null(MapOf(project).Draft.Fixed);
        Assert.Contains("deep-pit", project.UsedOnMap("northland"));
    });

    [Fact]
    public Task WhatIsNoListIsNotReplacedByOne() => OnMod("dl-files-no-list", (project, folder) =>
    {
        var file = Path.Combine(folder, World);
        var json = (JsonObject)KeptJson.Parse(File.ReadAllText(file))!;
        json["crossings"] = new JsonObject { ["mine"] = 1 };
        File.WriteAllText(file, json.ToJsonString());
        Later(file);
        Assert.Contains("\"crossings\" in world.json is no list", Refused(project, m => MapEdits.HomeShips(m, 0, 5, "Lands", sail: true)), StringComparison.Ordinal);
        Assert.Equal(1, (int)MapOf(project).Json!["crossings"]!["mine"]!);
    });

    [Fact]
    public Task AFolderOfTheAuthorsIsNotTouchedWhenAMapComesIn() => OnMod("dl-files-part", (project, folder) =>
    {
        var other = Directory.CreateDirectory(Path.Combine(project.Folder, "..", "southland")).FullName;
        File.WriteAllText(Path.Combine(other, World), MapEditsTests.ByHand.Replace("northland", "southland", StringComparison.Ordinal).Replace("\"number\":1", "\"number\":2", StringComparison.Ordinal));
        File.WriteAllText(Path.Combine(other, TheLand), Land());
        var mine = Directory.CreateDirectory(Path.Combine(folder, "..", "southland-1.part")).FullName;
        File.WriteAllText(Path.Combine(mine, "notes.txt"), "mine");
        Directory.CreateDirectory(Path.Combine(folder, "..", "southland.part"));
        Assert.Null(MapSource.Of(project, other).Bring(project, "southland", null));
        Assert.Equal("mine", File.ReadAllText(Path.Combine(mine, "notes.txt")));
        Assert.Equal(["northland", "southland", "southland-1.part", "southland.part"],
            Directory.GetDirectories(Path.Combine(folder, "..")).Select(d => Path.GetFileName(d)!).Order(StringComparer.Ordinal));
    });
}
