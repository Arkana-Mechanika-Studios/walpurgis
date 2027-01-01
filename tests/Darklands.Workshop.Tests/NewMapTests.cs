using System.Text.Json;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.LogicalTree;
using Darklands.Content;
using Darklands.Content.Maps;
using Darklands.Simulation.Mods;
using Darklands.Workshop.Maps;
using Darklands.Workshop.Shell;
using Xunit.Abstractions;
using static Darklands.Workshop.Tests.MapsPageTests;

namespace Darklands.Workshop.Tests;

/// <summary>
/// "Make a new map…": the land made by a fixed rule, that the game's own check has nothing to say against any of them, what the form asks and
/// writes, and that a row's room for more is told before one paints.
/// </summary>
[Collection(WorkshopWindowTests.Collection)]
public sealed class NewMapTests(ITestOutputHelper output)
{
    // ---- the land ----

    /// <summary>
    /// Lands of every size and both shapes: sea at the edges, two towns about a day apart with an unbroken road from gate to gate, the
    /// harbour by the open sea, and at least half of each row's room left to paint in.
    /// </summary>
    [Theory]
    [InlineData(24, 60, 60)]
    [InlineData(24, 2000, 3)]
    [InlineData(40, 90, 40)]
    [InlineData(80, 240, 60)]
    [InlineData(160, 480, 20)]
    [InlineData(200, 60, 20)]
    [InlineData(320, 930, 6)]
    [InlineData(1200, 60, 10)]
    [InlineData(1200, 2000, 1)]
    public void ALandIsMadeOfEverySize(int columns, int rows, int seeds)
    {
        foreach (var shape in new[] { NewLandShape.Island, NewLandShape.Coast })
        {
            var (dry, least) = (new List<int>(), int.MaxValue);
            var clock = System.Diagnostics.Stopwatch.StartNew();
            for (uint seed = 1; seed <= seeds; seed++)
            {
                var land = NewLand.Of(columns, rows, shape, seed);
                var text = LandText.Of(land.Text);
                var problems = new List<string>();
                var terrain = MapTerrain.Parse(land.Text, problems)!;
                Assert.Empty(problems);
                Assert.Equal((columns, rows), (terrain.Columns, terrain.Rows));
                for (var row = 0; row < rows; row++)
                {
                    Assert.Equal((LandBrush.Sea, LandBrush.Sea), (text[0, row], text[columns - 1, row]));
                }
                Assert.Equal(new string('~', 2 * columns), text.Row(0)[..columns] + text.Row(rows - 1)[..columns]);
                least = Math.Min(least, Enumerable.Range(0, rows).Min(r => LandRoom.LeftOf(text.Row(r).AsSpan(0, columns))));
                dry.Add(100 * land.Text.Count(c => c is not ('~' or '\n')) / (columns * rows));
                RoadGoesFromGateToGate(land, text);
            }
            output.WriteLine($"{columns}x{rows} {shape}: {dry.Min()}-{dry.Max()}% land, room {least} of {LandRoom.Most(columns)}, {clock.ElapsedMilliseconds / seeds} ms each");
            Assert.True(LandRoom.IsFree(columns) || least >= LandRoom.Most(columns) / 2);
            Assert.True(dry.Min() >= 8, $"hardly any land: {dry.Min()}%");
        }
    }

    // from corner to corner over road squares alone
    private static void RoadGoesFromGateToGate(NewLand land, LandText text)
    {
        var (from, to) = (NewLand.GateOf(land.Harbour), NewLand.GateOf(land.Town));
        var seen = new HashSet<(int, int)> { from };
        var open = new Queue<(int Column, int Row)>([from]);
        while (open.TryDequeue(out var at))
        {
            Assert.Equal(LandBrush.Road, text[at.Column, at.Row]);
            foreach (var next in LandShapes.Corners(at).Where(s => text[s.Column, s.Row] == LandBrush.Road && seen.Add(s)))
            {
                open.Enqueue(next);
            }
        }
        Assert.Contains(to, seen);
    }

    [Fact]
    public void TheSameChoicesGiveTheSameLandAndAnotherSeedAnother()
    {
        var land = NewLand.Of(80, 240, NewLandShape.Island, 5).Text;
        Assert.Equal(land, NewLand.Of(80, 240, NewLandShape.Island, 5).Text);
        Assert.NotEqual(land, NewLand.Of(80, 240, NewLandShape.Island, 6).Text);
        Assert.NotEqual(land, NewLand.Of(80, 240, NewLandShape.Coast, 5).Text);
    }

    /// <summary>A wide map has little room, a narrow one all there is; the words say it as a modder counts.</summary>
    [Fact]
    public void WhatAWidthCostsIsSaidInWords()
    {
        Assert.Equal((164, 38, 0), (LandRoom.Most(320), LandRoom.Most(1200), LandRoom.Most(MapTerrain.MostColumns)));
        Assert.Contains("never full", LandRoom.WordsFor(160), StringComparison.Ordinal);
        Assert.Contains("about 160 changes of land", LandRoom.WordsFor(320), StringComparison.Ordinal);
        Assert.Contains("about 30 changes of land", LandRoom.WordsFor(1200), StringComparison.Ordinal);
        Assert.Equal("", LandRoom.RowWords(LandRoom.Few + 1));
        Assert.Equal("This row can take about 5 more changes of land.", LandRoom.RowWords(5));
        Assert.Equal("This row can take no more changes of land.", LandRoom.RowWords(0));
        Assert.Equal((9, 13), NewMapSize.Days(80, 240));
    }

    /// <summary>The room is counted again only where a row is another, and comes to the same.</summary>
    [Fact]
    public void TheRoomFollowsTheRows()
    {
        var row = string.Concat(Enumerable.Repeat("_~", 100)) + new string('_', 100);
        var land = LandText.Of(string.Concat(Enumerable.Repeat(new string('_', 300) + "\n", 60)));
        var before = LandRoom.Of(land, 300, 60);
        Assert.Equal((0, 0, MapTerrain.MostRowBytes - 43), (before.Full, before.NearlyFull, before[9]));
        var after = LandRoom.Of(land.WithRows(new Dictionary<int, char[]> { [9] = (row + "\n").ToCharArray() }), 300, 60, before);
        Assert.Equal((1, 0, 0), (after.Full, after.NearlyFull, after[9]));
        Assert.StartsWith("1 row can take no more changes of land (red)", after.Words, StringComparison.Ordinal);
        Assert.Contains("about 160 more changes of land", before.Words, StringComparison.Ordinal);
    }

    // ---- the form ----

    [Fact]
    public Task AMapIsMadeFromNothing() => OnNewMod("dl-new-map", async (shell, window, _) =>
    {
        shell.Show(ShellPart.MapsKey);
        var page = shell.Maps!;
        page.GetLogicalDescendants().OfType<Button>().First(b => b.GetLogicalDescendants().OfType<TextBlock>().Any(t => t.Text == "Make a new map…"))
            .RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
        var form = page.Making!;
        await form.Ready;
        // every answer is there already, and nothing is written yet
        Assert.Equal("", form.Why);
        Assert.False(Directory.Exists(Path.Combine(page.Project.Folder, "world")));
        form.Answer(name: "The Salt Isles", shape: NewLandShape.Island, harbour: "Gullwick", town: "Fernholt");
        await form.Ready;
        form.Make();
        await Walked(page);

        Assert.Null(page.Making);
        Assert.Equal(("the-salt-isles", "The Salt Isles"), (page.Map!.Id, page.Map.Name));
        OnlyAdvice(page);
        Assert.Equal(["Made the map The Salt Isles"], page.Project.UndoSteps);
        shell.Save();
        var here = Path.Combine(page.Project.Folder, "world", "the-salt-isles");
        Assert.Equal(["land.txt", "world.json"], Directory.GetFiles(here).Select(f => Path.GetFileName(f)!).Order(StringComparer.Ordinal));
        var mod = ModFolder.From(ModFolders.Read(page.Project.Folder));
        Assert.Empty(mod.Problems);
        var map = Assert.Single(mod.Maps);
        Assert.Equal(["gullwick", "fernholt"], map.Cities.Select(c => c.Id));
        Assert.Single(map.Crossings);
        using var saved = JsonDocument.Parse(File.ReadAllText(Path.Combine(page.Project.Folder, "mod.json")));
        Assert.Equal("gullwick", saved.RootElement.GetProperty("maps").GetProperty("the-salt-isles").GetProperty("newGame").GetString());

        // it can be tried at once, and its land is painted like any other
        Assert.Null(page.TryWhyNot);
        page.Paint(true);
        Settle();
        Assert.True(page.Painting);
        Assert.Equal("", page.RoomWords);
        page.Paint(false);

        // one step back takes it out, and its files with the next Save: until then a second one of that name does not touch them
        shell.Undo();
        Assert.Null(page.Map);
        page.MakeNew();
        page.Making!.Answer(name: "The Salt Isles", shape: NewLandShape.Island);
        await page.Making.Ready;
        page.Making.Make();
        await Walked(page);
        Assert.Equal("the-salt-isles-2", page.Map!.Id);
    });

    // the check finds no mistake, and nothing at a town or a square; what a map with two towns and no castle has not yet, it may say
    private static void OnlyAdvice(MapsPage page) => Assert.All(page.Findings, f => Assert.True(f is { IsProblem: false, Place: null, Square: null }
        && (f.Topic == MapTopic.Quests || f.Words.Contains("can leave this map from", StringComparison.Ordinal)
            || f.Words.StartsWith("no ship leads here", StringComparison.Ordinal)), f.Words));

    /// <summary>Whatever is chosen, the check finds nothing wrong with the land or its towns; a second map gets its own number.</summary>
    [Fact]
    public Task TheCheckAcceptsWhateverIsChosen() => OnNewMod("dl-new-check", async (shell, _, _) =>
    {
        shell.Show(ShellPart.MapsKey);
        var page = shell.Maps!;
        (int, int)[] sizes = [(24, 60), (24, 60), (24, 60), (24, 90), (80, 240), (60, 200), (320, 930), (700, 300)];
        var ways = new[] { (true, true), (true, false), (false, true) };
        for (var i = 0; i < sizes.Length * 2; i++)
        {
            page.MakeNew();
            var way = ways[i % ways.Length];
            page.Making!.Answer(name: $"Land {i}", own: sizes[i / 2], shape: i % 2 == 0 ? NewLandShape.Island : NewLandShape.Coast, seed: (uint)(i + 3), way: way);
            await page.Making.Ready;
            Assert.Equal("", page.Making.Why);
            page.Making.Make();
            await Walked(page);
            Assert.Equal(sizes[i / 2], (page.Map!.Land!.Columns, page.Map.Land.Rows));
            OnlyAdvice(page);
        }
        var numbers = page.Project.Maps.Select(m => m.Json!["number"]!.GetValue<int>()).ToList();
        Assert.Equal(Enumerable.Range(1, numbers.Count), numbers);
        shell.Save();
        var mod = ModFolder.From(ModFolders.Read(page.Project.Folder));
        Assert.Empty(mod.Problems);
        Assert.Equal(sizes.Length * 2, mod.Maps.Count);
        // a town of the new land can be started at, and the brush sees its land as sound
        page.Choose(0, centre: true);
        Assert.Equal(0, page.Chosen!.Number);
    });

    [Fact]
    public Task WhatCannotBeMadeIsSaidAtOnce() => OnNewMod("dl-new-no", async (shell, _, _) =>
    {
        shell.Show(ShellPart.MapsKey);
        var page = shell.Maps!;
        page.MakeNew();
        var form = page.Making!;
        void Says(string words)
        {
            Assert.Contains(words, form.Why, StringComparison.Ordinal);
            form.Make();
            Assert.Same(form, page.Making);
        }
        form.Answer(name: " ", shape: NewLandShape.Island);
        Says("Give the map a name");
        form.Answer(name: "L\u0416", harbour: "Gullwick", town: "Gullwick");
        Says("cannot show");
        form.Answer(name: "Land");
        Says("different names");
        form.Answer(town: "");
        Says("Give each of the two towns a name");
        form.Answer(town: "Fernholt");
        Assert.Equal("", form.Why);
        form.Answer(own: (NewLand.MostColumns + 1, NewLand.LeastRows));
        await form.Ready;
        Says("24 to 1200 squares wide");
        Assert.False(Directory.Exists(Path.Combine(page.Project.Folder, "world")));
        page.GetLogicalDescendants().OfType<Button>().First(b => b.Content is TextBlock { Text: "Cancel" })
            .RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
        Assert.Null(page.Making);
        Assert.Contains(page.GetLogicalDescendants().OfType<TextBlock>(), t => t.Text == "Make a new map…");
    });

    /// <summary>
    /// Nothing of the game's own land comes into a new one: the maker is given a size, a shape and a number, and each town says itself what
    /// it has.
    /// </summary>
    [Fact]
    public void NoLandOfTheGamesIsRead()
    {
        var makers = typeof(NewLand).GetMethods(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static)
            .Where(m => m.ReturnType == typeof(NewLand)).ToList();
        Assert.Equal([typeof(int), typeof(int), typeof(NewLandShape), typeof(uint)], Assert.Single(makers).GetParameters().Select(p => p.ParameterType));
        var map = new NewMap("Land", 80, 240, NewLandShape.Island, 1, "Gullwick", "Fernholt", 3, true);
        var world = map.World(map.Land(), "land", 1);
        Assert.DoesNotContain("\"like\"", world, StringComparison.Ordinal);
        Assert.Equal(2, world.Split("\"buildings\": [\"townHall\", ").Length - 1);
        Assert.DoesNotContain("fullName", world, StringComparison.Ordinal);
    }

    // ---- the room in the rows, before one paints ----

    [Fact]
    public Task FullRowsAreToldBeforeOnePaints() => OnNewMod("dl-new-room", async (shell, window, author) =>
    {
        // a land 300 wide whose rows 10 to 13 change at nearly every square, the first two as often as a row can
        var land = NewLand.Of(300, 200, NewLandShape.Island, 2);
        var rows = land.Text.Split('\n');
        for (var row = 10; row < 14; row++)
        {
            rows[row] = string.Concat(Enumerable.Repeat("~_", row < 12 ? 97 : 93)).PadRight(300, '~');
        }
        var map = new NewMap("Land", 300, 200, NewLandShape.Island, 2, "Gullwick", "Fernholt", Harbour, true);
        Directory.CreateDirectory(author);
        File.WriteAllText(Path.Combine(author, NewMap.LandFile), string.Join('\n', rows));
        File.WriteAllText(Path.Combine(author, ModMapReader.FileName), map.World(land, "land", 1));
        var page = await BringIn(shell, Path.Combine(author, ModMapReader.FileName));
        Assert.Equal("", page.RoomWords);
        page.Paint(true);
        Settle();
        output.WriteLine(page.RoomWords);
        Assert.Contains("only a few more (yellow)", page.RoomWords, StringComparison.Ordinal);
        Assert.Contains("(red)", page.RoomWords, StringComparison.Ordinal);
        page.View!.Centre(150, 20, 1);
        page.View.LookAt((150, 10));
        Assert.Contains("This row can take no more changes of land", page.LookedWords, StringComparison.Ordinal);
        page.View.LookAt((150, 13));
        Assert.Contains("This row can take about", page.LookedWords, StringComparison.Ordinal);
        page.View.LookAt((150, 60));
        Assert.DoesNotContain("This row", page.LookedWords, StringComparison.Ordinal);
        new GuideShots().Save(window, "4f-room");
    });

    // ---- pictures ----

    /// <summary>
    /// The pictures of the guide: the form as it opens, and the questions about the towns of a ready-made land; no picture of the game's is
    /// in them. Saved only when asked for.
    /// </summary>
    [Fact]
    public Task TheGuidesPicture() => OnNewMod("dl-guide-new", async (shell, window, _) =>
    {
        shell.Show(ShellPart.MapsKey);
        shell.Save();
        var page = shell.Maps!;
        page.MakeNew();
        page.Making!.Answer(name: "The Salt Isles");
        await page.Making.Ready;
        new GuideShots().Save(window, "14-new");
        page.Making.Answer(shape: NewLandShape.Island, harbour: "Gullwick", town: "Fernholt");
        await page.Making.Ready;
        GuideShots.Reveal(page, "In a new game that begins here only");
        new GuideShots().Save(window, "14-new-towns");
    });

    /// <summary>The form and what comes of it, to be looked at: saved only when asked for (<see cref="GuideShots"/>).</summary>
    [Theory]
    [InlineData(1280)]
    [InlineData(900)]
    public Task ThePagesPictures(int width) => OnNewMod("dl-new-shots", async (shell, window, _) =>
    {
        var shots = new GuideShots();
        shell.Show(ShellPart.MapsKey);
        var page = shell.Maps!;
        Settle();
        shots.Save(window, $"4f-{width}-empty");
        page.MakeNew();
        await page.Making!.Ready;
        shots.Save(window, $"4f-{width}-new");
        page.Making.Answer(shape: NewLandShape.Coast);
        foreach (var (size, name) in new[] { (0, "wide-small"), (2, "wide-large") })
        {
            foreach (var seed in new uint[] { 1, 2, 5 })
            {
                page.Making.Answer(size: size, seed: seed);
                await page.Making.Ready;
                shots.Save(window, $"4f-{width}-{name}-{seed}");
            }
        }
        page.Making.Answer(size: 0, shape: NewLandShape.Island, seed: 1);
        await page.Making.Ready;
        page.Making.Make();
        await Walked(page);
        shots.Save(window, $"4f-{width}-made");
        page.View!.Centre(page.Map!.Spots[0].At!.Value.Column, page.Map.Spots[0].At!.Value.Row, 1);
        shots.Save(window, $"4f-{width}-made-near");
    }, width);
}
