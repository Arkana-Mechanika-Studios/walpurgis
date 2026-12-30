using System.Text.Json.Nodes;
using Avalonia.VisualTree;
using Darklands.Rendering;
using Darklands.Simulation;
using Darklands.Workshop.CardEditor;
using Darklands.Workshop.Maps;
using Darklands.Workshop.RecordsPage;
using Darklands.Workshop.Shell;
using static Darklands.Workshop.Tests.MapsPageStoryTests;
using static Darklands.Workshop.Tests.MapsPageTests;

namespace Darklands.Workshop.Tests;

/// <summary>
/// A map taken out of the mod and brought back in every way there is: no change to it and no file of it is lost, whatever page is open, and
/// whatever another program does to the files meanwhile. Also what the page of maps says, and the pictures it refuses. The lands are made up
/// for the tests.
/// </summary>
[Collection(WorkshopWindowTests.Collection)]
public sealed class MapTakenOutTests
{
    private const string Map = "northland";

    private static string FolderOf(RecordsProject project) => Path.Combine(project.Folder, "world", Map);

    private static string WorldOf(RecordsProject project) => File.ReadAllText(Path.Combine(FolderOf(project), "world.json"));

    private static string HeldWorld(RecordsProject project) => project.MapTexts()[$"world/{Map}/world.json"];

    private static void Rename(RecordsProject project, string name) => Assert.Null(project.EditMap(Map, m => MapEdits.NameOfMap(m, name)).Refused);

    /// <summary>
    /// A map changed and not saved, taken out, saved, and all of it undone while another page than that of the maps is open.
    /// </summary>
    [Theory]
    [InlineData(ShellPart.OverviewKey)]
    [InlineData(ShellPart.CitiesKey)]
    [InlineData(ShellPart.PicturesKey)]
    [InlineData(ShellPart.SoundsKey)]
    [InlineData("new:item")]
    [InlineData(ShellPart.CardsKey)]
    [InlineData(ShellPart.MapsKey)]
    public Task AnUndoOnAnyPageBringsTheFirstVersionBack(string part) => OnNewMod("dl-out-undo", async (shell, _, author) =>
    {
        var (page, _, _) = await WithMap(shell, author);
        var project = page.Project;
        shell.Save();
        var (first, second) = (WorldOf(project), "");
        Rename(project, "The Far North");
        second = HeldWorld(project);
        Assert.Null(project.TakeOutMap(Map));
        shell.Save();
        Assert.False(Directory.Exists(FolderOf(project)));

        shell.Show(part);
        shell.Undo();
        shell.Undo();
        shell.Show(ShellPart.MapsKey);
        await Walked(shell.Maps!);
        Assert.Equal(first, HeldWorld(project));
        Assert.Equal("The Northland", shell.Maps!.Map!.Name);
        Assert.Empty(project.MapsChangedElsewhere);
        // the changed map lies in the mod's folder until the Save
        Assert.True(project.Dirty);
        shell.Save();
        Assert.Equal(first, WorldOf(project));
        Assert.False(project.Dirty);
        // and made again it is as it was changed
        shell.Redo();
        Assert.Equal(second, HeldWorld(project));
        shell.Save();
        Assert.Equal(second, WorldOf(project));
    });

    /// <summary>
    /// mod.json and the folder brought back by a version control tool, then a version without the map whose folder stays: that is the
    /// author's doing, and no Save moves the folder.
    /// </summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public Task AMapNamedAgainElsewhereIsTakenOutNoMore(bool mapsSeen) => OnNewMod("dl-out-git", async (shell, _, author) =>
    {
        var (page, _, _) = await WithMap(shell, author);
        var project = page.Project;
        shell.Save();
        var manifest = Path.Combine(project.Folder, "mod.json");
        var (with, copy) = (File.ReadAllText(manifest), Path.Combine(author, "kept"));
        Directory.CreateDirectory(copy);
        foreach (var file in Directory.GetFiles(FolderOf(project)))
        {
            File.Copy(file, Path.Combine(copy, Path.GetFileName(file)));
        }
        shell.Show(ShellPart.OverviewKey);
        Assert.Null(project.TakeOutMap(Map));
        shell.Save();
        var without = File.ReadAllText(manifest);

        // back with the tool
        Directory.CreateDirectory(FolderOf(project));
        foreach (var file in Directory.GetFiles(copy))
        {
            File.Copy(file, Path.Combine(FolderOf(project), Path.GetFileName(file)));
        }
        File.WriteAllText(manifest, with);
        project.TakeFromDisk();
        Assert.Equal([Map], project.MapIds);
        if (mapsSeen)
        {
            Assert.Single(project.Maps);
        }
        // the other version, and something saved in it
        File.WriteAllText(manifest, without);
        project.TakeFromDisk();
        Assert.Empty(project.MapIds);
        Assert.Empty(project.MapsTakenOut);
        shell.Show(ShellPart.CardsKey);
        shell.CardEditor!.NewCard();
        shell.Save();
        Assert.True(File.Exists(Path.Combine(FolderOf(project), "world.json")));
        Assert.Equal([Map], project.MapsNotNamed());
    });

    /// <summary>The files deleted by hand, where they were put aside or before that: Save writes what the Workshop still holds.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public Task ASaveWritesTheMapWhoseFilesWereDeleted(bool aside) => OnNewMod("dl-out-gone", async (shell, _, author) =>
    {
        var (page, _, _) = await WithMap(shell, author);
        var project = page.Project;
        shell.Save();
        var files = Directory.GetFiles(FolderOf(project)).ToDictionary(f => Path.GetFileName(f)!, File.ReadAllBytes);
        Assert.Null(project.TakeOutMap(Map));
        if (aside)
        {
            shell.Save();
            var put = Assert.Single(Directory.GetDirectories(Path.Combine(PutAsideCopy.Root, "maps taken out")));
            Directory.Delete(put, recursive: true);
        }
        else
        {
            Directory.Delete(FolderOf(project), recursive: true);
            shell.Save();
        }
        shell.Undo();
        shell.Save();
        Assert.Equal(files, Directory.GetFiles(FolderOf(project)).ToDictionary(f => Path.GetFileName(f)!, File.ReadAllBytes));
        Assert.Contains("written again", Assert.Single(project.MapsOutWords), StringComparison.Ordinal);
        Assert.False(project.Dirty);
        Assert.Empty(project.MapsNotRead);
        Assert.Empty(project.Check());
        // said once only
        shell.Save();
        Assert.Empty(project.MapsOutWords);
    });

    [Fact]
    public Task AMapChangedHereAndByHandIsKeptTwiceAndBothAreNamed() => OnNewMod("dl-out-both", async (shell, _, author) =>
    {
        var (page, _, _) = await WithMap(shell, author);
        var project = page.Project;
        shell.Save();
        Rename(project, "The Far North");
        Assert.Null(project.TakeOutMap(Map));
        File.WriteAllText(Path.Combine(FolderOf(project), "world.json"), WorldOf(project).Replace("The Northland", "The Cold Land", StringComparison.Ordinal));
        shell.Save();
        var said = Assert.Single(project.MapsOutWords);
        var folders = Directory.GetFiles(Path.Combine(PutAsideCopy.Root, "maps taken out"), "world.json", SearchOption.AllDirectories);
        Assert.Equal(2, folders.Length);
        Assert.All(folders, f => Assert.Contains(Path.GetDirectoryName(f)!, said, StringComparison.Ordinal));
        // brought back it is asked about, as every map changed in both places
        project.Undo();
        Assert.Single(project.Maps);
        Assert.Equal([Map], project.MapsChangedElsewhere);
        project.SettleMap(Map, mine: true);
        shell.Save();
        Assert.Contains("The Far North", WorldOf(project), StringComparison.Ordinal);
    });

    [Fact]
    public Task CheckNamesTheMapThatWasTakenOut() => OnNewMod("dl-out-check", async (shell, _, author) =>
    {
        var (page, town, _) = await WithMap(shell, author);
        var project = page.Project;
        shell.Show(ShellPart.CardsKey);
        var card = shell.CardEditor!.NewCard();
        Assert.Null(project.EditStory(s => StoryWays.AddArrival(s, card, $"{Map}:{town.Id}"), card));
        Assert.Null(project.TakeOutMap(Map));
        shell.Save();
        Assert.Equal($"arrival #1: \"at\": \"{Map}:{town.Id}\" names a city or place on the map \"{Map}\", and the mod has no such map", Assert.Single(project.Check()).Message);
        // in a condition it might be another mod's new place, but not when the map is known here
        Assert.Null(project.EditStory(s => StoryWays.RemoveArrival(s, 0)));
        Assert.Null(project.EditStory(s => StoryWays.AddEncounter(s, card), card));
        Assert.Null(project.EditStory(s => StoryWays.SetCondition(s, "encounters", 0, JsonValue.Create($"at({Map}:{town.Id})"))));
        shell.Save();
        var found = Assert.Single(project.Check());
        Assert.Contains($"on the map \"{Map}\", which is not in the mod", found.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("new place", found.Message, StringComparison.Ordinal);
    });

    /// <summary>The list of a card's ways in stands open while the mod's only map is taken out on the page of maps.</summary>
    [Fact]
    public Task ACardsWaysInStandOpenWhileTheMapGoes() => OnNewMod("dl-out-open", async (shell, window, author) =>
    {
        var (page, town, _) = await WithMap(shell, author);
        page.Choose(town.Number, centre: true);
        Assert.True(page.MakeArrivalCard(town) > 0);
        Settle();
        // ("Change…" at the head of the ways in)
        shell.Show(ShellPart.CardsKey);
        shell.CardEditor!.ShowSettings(true);
        shell.CardEditor.ShowWhere(true);
        Settle();
        Assert.Contains(window.GetVisualDescendants().OfType<PlaceChoice>(), c => c.Shown.Contains(town.Name, StringComparison.Ordinal));
        shell.Show(ShellPart.MapsKey);
        page.Choose(null, centre: false);
        await Walked(page);
        Press(window, "Take this map out…");
        Press(window, "Take it out");
        Assert.Empty(page.Project.MapIds);
        shell.Show(ShellPart.CardsKey);
        Settle();
        Assert.Contains(window.GetVisualDescendants().OfType<PlaceChoice>(), c => c.Shown.EndsWith("(its map is not in the mod)", StringComparison.Ordinal));
        shell.Undo();
        Settle();
        Assert.Contains(window.GetVisualDescendants().OfType<PlaceChoice>(), c => c.Shown.Contains(town.Name, StringComparison.Ordinal));
    });

    /// <summary>
    /// The Try of an arrival sets what is kept per place at the place the party comes to, and each Try writes a file of its own.
    /// </summary>
    [Fact]
    public Task TheTryOfAnArrivalSetsTheValuesOfThatPlace() => OnNewMod("dl-try-place", async (shell, _, author) =>
    {
        var (page, _, nameless) = await WithMap(shell, author);
        var project = page.Project;
        Assert.Null(project.EditStory(s => StoryWays.NewStateValue(s, "fame", "counter", perPlace: true)));
        var card = page.MakeArrivalCard(nameless);
        var editor = shell.CardEditor!;
        Assert.Null(project.EditStory(s => StoryWays.SetCondition(s, "arrivals", 0, JsonValue.Create("state.fame >= 2"))));
        shell.Refresh();
        editor.TryValue("fame", 3);
        GameScenario? started = null;
        editor.Tryer = scenario => { started = scenario(); return "The game starts: test."; };
        editor.TryArrival(0);
        var value = Assert.Single(started!.ModValues!);
        Assert.Equal((3, nameless.Number), (value.Value, value.Place));
        Assert.NotEqual(nameless.Number, started.Place);

        // the same square and the same town, tried otherwise
        var names = new List<string> { RecordsTry.FileName(started) };
        names.Add(RecordsTry.FileName(started with { ModValues = null, Hour = 12 }));
        names.Add(RecordsTry.FileName(started with { ModValues = null, Hour = 22 }));
        names.Add(RecordsTry.FileName(started with { ModValues = null, ModEncounter = true }));
        names.Add(RecordsTry.FileName(started with { MapSquare = null, ModValues = null, Card = card }));
        names.Add(RecordsTry.FileName(started with { MapSquare = null, ModValues = null, Card = card, ModEncounter = true }));
        names.Add(RecordsTry.FileName(started with { MapSquare = null, ModValues = null, Card = card, CityStates = [new("my-mod", "plague", 1, null)] }));
        names.Add(RecordsTry.FileName(started with { MapSquare = null, ModValues = null, Card = card, ModEvents = [new("my-mod", "fair")] }));
        Assert.Equal(names.Count, names.Distinct(StringComparer.OrdinalIgnoreCase).Count());
        Assert.All(names, n => Assert.StartsWith($"try-map-{Map}-", n, StringComparison.Ordinal));
    });

    /// <summary>A picture cut off in the middle, or with a spoilt byte, takes no good one's place, on any page.</summary>
    [Fact]
    public Task ADamagedPictureIsRefused() => OnNewMod("dl-png-damaged", async (shell, _, author) =>
    {
        var (page, _, _) = await WithMap(shell, author);
        var project = page.Project;
        var good = Path.Combine(author, "good.png");
        Assert.Null(page.SaveSheet(good));
        Assert.Null(PngCodec.WhyNot(good));
        Assert.Null(page.BringSmallMap(good));
        var bytes = File.ReadAllBytes(good);
        var damaged = new Dictionary<string, byte[]>
        {
            ["cut.png"] = bytes[..(bytes.Length / 2)],
            ["no-end.png"] = bytes[..^12],
            ["spoilt.png"] = [.. bytes.Select((b, i) => i == bytes.Length / 2 ? (byte)(b ^ 0x55) : b)],
            ["spoilt-sum.png"] = [.. bytes.Select((b, i) => i == bytes.Length - 14 ? (byte)(b ^ 1) : b)],
        };
        foreach (var (name, content) in damaged)
        {
            var file = Path.Combine(author, name);
            File.WriteAllBytes(file, content);
            Assert.StartsWith($"{name} cannot be used: it is damaged", page.BringSmallMap(file), StringComparison.Ordinal);
            Assert.False(File.Exists(Path.Combine(FolderOf(project), name)));
            var (brought, refused) = OwnPictures.Bring(project.Folder, project.Id, file);
            Assert.Null(brought);
            Assert.Contains("damaged", refused, StringComparison.Ordinal);
        }
        Assert.Equal("good.png", (string?)page.Map!.Json!["smallMap"]);
        Assert.False(Directory.Exists(Path.Combine(project.Folder, "pictures")));
    });

    /// <summary>What the panel says of cards nobody will see, of quests that wait for a place, and of the last change.</summary>
    [Fact]
    public Task ThePanelSaysWhatIsSo() => OnNewMod("dl-panel-words", async (shell, window, author) =>
    {
        var (page, town, _) = await WithMap(shell, author);
        Assert.StartsWith("Brought in the map", shell.StatusText, StringComparison.Ordinal);
        shell.Show(ShellPart.CardsKey);
        var (one, two) = (shell.CardEditor!.NewCard(), shell.CardEditor.NewCard());
        Assert.DoesNotContain("Brought in the map", shell.StatusText, StringComparison.Ordinal);
        shell.Show(ShellPart.MapsKey);
        page.Choose(town.Number, centre: true);
        Assert.Null(page.AddArrival(town, one));
        await Walked(page);
        Assert.DoesNotContain(Texts(window), t => t.StartsWith("Never shown", StringComparison.Ordinal));
        Assert.Null(page.AddArrival(town, two));
        await Walked(page);
        Assert.Single(Texts(window), t => t.StartsWith("Never shown", StringComparison.Ordinal));
        // with a condition on the first the second has its turn
        Assert.Null(page.EditStory(s => StoryWays.SetCondition(s, "arrivals", 0, JsonValue.Create($"world({Map})"))));
        await Walked(page);
        Assert.DoesNotContain(Texts(window), t => t.StartsWith("Never shown", StringComparison.Ordinal));
        page.Choose(null, centre: false);
        Settle();
        var kinds = page.Map!.Sound!.Places.Select(p => p.Kind.Word).ToHashSet();
        foreach (var (kind, words) in new[] { ("dragon-lair", "dragon's lair"), ("robber-castle", "robber knight's castle"), ("mine", "mine") })
        {
            Assert.Equal(!kinds.Contains(kind), Texts(window).Contains($"not yet: the map has no {words}"));
        }
    });
}
