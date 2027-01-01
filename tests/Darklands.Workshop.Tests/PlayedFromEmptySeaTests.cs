using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Darklands.Simulation;
using Darklands.Workshop.Maps;
using Darklands.Workshop.RecordsPage;
using Darklands.Workshop.Shell;
using static Darklands.Workshop.Tests.GamePlayer;
using static Darklands.Workshop.Tests.MapPaintTests;
using static Darklands.Workshop.Tests.MapsPageTests;

namespace Darklands.Workshop.Tests;

/// <summary>
/// A map made on the Workshop's page from an empty sea (an island painted, two new towns with the little they begin with, a road between
/// them, ships to a harbour at home), and then played in the game itself from the page's own Try (<see cref="GamePlayer"/>).
/// </summary>
[Collection(WorkshopWindowTests.Collection)]
public sealed class PlayedFromEmptySeaTests
{
    private const string HarbourTown = "Saltby", OtherTown = "Fenwick", Land = "my-mod:the-salt-isles";

    // ---- by land ----

    /// <summary>
    /// From the gate where Try begins into the town, to everything its main street leads to, a thing bought at the market, a night at the
    /// inn; over the road to the other town, the same there; saved, and loaded in a program started anew, which goes on from there.
    /// </summary>
    [Fact]
    public Task FromTownToTown() => OnTheMade("dl-play-land", page => page.TrySpot(page.Map!.Spots[0], docks: false), (mod, saves, start) =>
    {
        var before = "";
        var walk = Played("land", start, null, Way);
        foreach (var town in new[] { HarbourTown, OtherTown })
        {
            Assert.Contains((town, Market), walk.Menus);
            Assert.Contains((town, Market, "BarterScreen"), walk.Screens);
            Assert.Contains((town, Inn), walk.Menus);
        }

        var save = Assert.Single(new Darklands.Persistence.SaveFolder(saves).Names());
        var back = "";
        Played("land-loaded", null, save, GoOn);
        Assert.Equal(HarbourTown, back);

        GamePlayer Played(string name, GameScenario? from, string? saved, Func<GamePlayer, IEnumerable<IEnumerable<int>>> way) =>
            GamePlayer.Play(name, GameFolder.Files!, mod, saves, from, saved, way);

        IEnumerable<IEnumerable<int>> Way(GamePlayer p)
        {
            foreach (var step in LookAround(p).Concat(BuyAndSleep(p)).Concat(Leave(p)))
            {
                yield return step;
            }
            yield return p.WalkTo(OtherTown);
            foreach (var step in LookAround(p).Concat(BuyAndSleep(p)))
            {
                yield return step;
            }
            yield return p.Save();
            before = Standing(p);
        }

        IEnumerable<IEnumerable<int>> GoOn(GamePlayer p)
        {
            yield return p.ToAMenu();
            Assert.Equal(before, Standing(p));
            foreach (var step in Leave(p))
            {
                yield return step;
            }
            yield return p.WalkTo(HarbourTown);
            back = p.State.Here!.Name;
        }
    });

    // ---- by sea ----

    /// <summary>
    /// From the docks of the game's harbour, where the crossing's Try begins, by ship to the map; a look at the town, and by ship home.
    /// </summary>
    [Fact]
    public Task ByShipAndBack() => OnTheMade("dl-play-sea", page => page.TryCrossing(Harbour), (mod, saves, start) =>
    {
        var at = new List<string>();
        GamePlayer.Play("sea", GameFolder.Files!, mod, saves, start, null, Way);
        Assert.Equal(["home", Land, "home"], at);

        IEnumerable<IEnumerable<int>> Way(GamePlayer p)
        {
            yield return p.ToAMenu();
            at.Add(Where(p));
            // the ship, and the town's two streets
            Assert.Equal((Docks, 3), (p.State.CurrentCard, Lines));
            yield return p.Choose(0);
            yield return p.ToAMenu();
            at.Add(Where(p));
            Assert.Equal(HarbourTown, p.State.Here!.Name);
            foreach (var step in BuyAndSleep(p))
            {
                yield return step;
            }
            yield return p.GoTo(Docks);
            // no ship leaves today: another night, and to the docks again
            for (var night = 0; Lines < 3; night++)
            {
                Assert.True(night < 30, "a ship sails within a month");
                foreach (var step in BuyAndSleep(p))
                {
                    yield return step;
                }
                yield return p.GoTo(Docks);
            }
            yield return p.Choose(0);
            yield return p.ToAMenu();
            at.Add(Where(p));
            Assert.Equal(Harbour, p.State.Here!.Index);
        }
    });

    /// <summary>
    /// The crossing's Try begins on a day when the ship to the map can be taken, in harbours that differ in the day their ships sail and have
    /// ships of their own, which come first on the docks' card.
    /// </summary>
    [Theory]
    [InlineData(4)]
    [InlineData(5)]
    public Task FromEveryHarbour(int harbour) => OnTheMade($"dl-play-harbour-{harbour}", page => page.TryCrossing(harbour), (mod, saves, start) =>
    {
        GamePlayer.Play($"harbour-{harbour}", GameFolder.Files!, mod, saves, start, null, Way);

        IEnumerable<IEnumerable<int>> Way(GamePlayer p)
        {
            yield return p.ToAMenu();
            Assert.Equal((Docks, harbour), (p.State.CurrentCard, p.State.Here!.Index));
            // the ship to the map is the last, before the town's two streets
            yield return p.Choose(Lines - 3);
            yield return p.ToAMenu();
            Assert.Equal((Land, HarbourTown), (Where(p), p.State.Here!.Name));
        }
    }, harbour);

    /// <summary>The Try at the docks of the map's town begins on a day when the ship can be taken, and it sails home.</summary>
    [Fact]
    public Task FromItsOwnDocks() => OnTheMade("dl-play-docks", page => page.TrySpot(page.Map!.Spots[0], docks: true), (mod, saves, start) =>
    {
        GamePlayer.Play("docks", GameFolder.Files!, mod, saves, start, null, Way);

        IEnumerable<IEnumerable<int>> Way(GamePlayer p)
        {
            yield return p.ToAMenu();
            Assert.Equal(Land, Where(p));
            // the ship, and the town's two streets
            Assert.Equal((Docks, 3), (p.State.CurrentCard, Lines));
            yield return p.Choose(0);
            yield return p.ToAMenu();
            Assert.Equal(("home", Harbour), (Where(p), p.State.Here!.Index));
        }
    });

    // ---- what the party does in a town ----

    // every line of the main street by day, but the last, the gate: in, and back
    private static IEnumerable<IEnumerable<int>> LookAround(GamePlayer p)
    {
        yield return p.GoTo(Street, StreetAtNight);
        for (var line = 0; line < Lines - 1; line++)
        {
            yield return p.Choose(line);
            yield return p.ToAMenu();
            yield return p.GoTo(Street, StreetAtNight);
        }
    }

    // a thing of the goods merchant at the market, by day, and eight hours of sleep at the inn
    private static IEnumerable<IEnumerable<int>> BuyAndSleep(GamePlayer p)
    {
        var purse = p.State.Party.Purse;
        do
        {
            yield return p.GoTo(Inn, InnAtNight);
            var date = p.State.Date;
            purse = p.State.Party.Purse;
            yield return p.Choose(1);
            yield return p.ToAMenu();
            Assert.True(p.State.Party.Purse < purse, "the inn is paid");
            Assert.Equal(date.AddHours(9), p.State.Date);
        }
        while (p.State.Date.Hour is < 7 or > 15);
        yield return p.GoTo(Market);
        var things = Things(p);
        purse = p.State.Party.Purse;
        yield return p.Buy(0);
        Assert.Equal(things + 1, Things(p));
        Assert.True(p.State.Party.Purse < purse, "the thing is paid");
    }

    // out by the gate, past the guards, to the travel map
    private static IEnumerable<IEnumerable<int>> Leave(GamePlayer p)
    {
        yield return p.GoTo(WayOut);
        yield return p.Choose(0);
        yield return p.ToAMenu(orMap: true);
        Assert.Null(p.State.Here);
    }

    private static int Things(GamePlayer p) => p.State.Party.Occupied.Sum(m => m.Pack.Sum(s => s.Count));

    private static string Where(GamePlayer p) => p.State.Data.Map?.FullName ?? "home";

    // what a saved game has to bring back
    private static string Standing(GamePlayer p) =>
        $"{Where(p)}, {p.Now}, card {p.State.CurrentCard:X}, {Things(p)} things, {string.Join(", ", p.State.Party.Occupied.Select(m => m.ShortName))}";

    // ---- the map, made with the mouse ----

    // makes the map, saves it and starts a Try: its mod's folder, one for saved games, and what the Try begins with are played with
    private static Task OnTheMade(string name, Func<MapsPage, string> tried, Action<string, string, GameScenario> play, int harbour = Harbour) => OnNewMod(name, async (shell, window, _) =>
    {
        var page = await Make(shell, window, harbour);
        shell.Save();
        Assert.Empty(shell.Check());
        var (mod, start) = (page.Project.Folder, Try(() => tried(page)));
        // (beside the window's own work: a game takes its time)
        await Task.Run(() => play(mod, Path.Combine(Path.GetDirectoryName(Path.GetDirectoryName(mod))!, "saves"), start));
    });

    private static async Task<MapsPage> Make(ModShell shell, Window window, int harbour)
    {
        shell.Show(ShellPart.MapsKey);
        var page = shell.Maps!;
        page.MakeNew();
        page.Making!.Answer(name: "The Salt Isles", shape: NewLandShape.Sea);
        await page.Making.Ready;
        page.Making.Make();
        await Walked(page);

        // an island in one stroke of the brush that is in the hand
        (int Column, int Row)[] island = [(20, 100), (40, 110), (60, 100), (60, 124), (40, 134), (20, 124), (20, 104), (40, 118), (56, 114)];
        window.MouseMove(Square(island[0]));
        window.MouseDown(Square(island[0]), MouseButton.Left);
        foreach (var square in island)
        {
            window.MouseMove(Square(square));
        }
        window.MouseUp(Square(island[^1]), MouseButton.Left);
        Settle();

        foreach (var (square, town) in new[] { ((18, 112), HarbourTown), ((52, 112), OtherTown) })
        {
            page.Begin(OwnSpot.Town);
            MapsPageTests.Click(window, Square(square));
            Assert.Contains("Put down a town", shell.StatusText, StringComparison.Ordinal);
            var number = page.Map!.Spots.Count - 1;
            Assert.Null(page.Edit(m => MapEdits.Rename(m, number, town, _ => false, page.Project.UsedOnMap(m.Id), _ => false, [])));
        }

        // the road, with the line, from gate to gate
        page.Paint(true);
        Settle();
        page.BrushBar!.Change(h => (h.Brush, h.Tool) = (Brush("road"), PaintTool.Line));
        foreach (var town in page.Map!.Spots)
        {
            MapsPageTests.Click(window, Square(town.Exit!.Value));
        }
        page.Paint(false);
        Assert.Contains("++++++++", page.Map.Draft.Land!.Text, StringComparison.Ordinal);

        Assert.Null(page.Edit(m => MapEdits.HomeShips(m, 0, harbour, "the harbour", sail: true)));
        await Walked(page);
        Assert.DoesNotContain(page.Findings, f => f.IsProblem);
        return page;

        Avalonia.Point Square((int Column, int Row) at) => On(page, window, at.Column, at.Row);
    }

    // the scenario a Try of the page hands the game, as it stands in the file the game is started with
    private static GameScenario Try(Func<string> start)
    {
        GameScenario? given = null;
        var stand = RecordsTry.StartProcessForTests;
        RecordsTry.StartProcessForTests = process =>
        {
            given = GameScenario.FromJson(File.ReadAllText(process.ArgumentList[1]), out _);
            return true;
        };
        try
        {
            Assert.StartsWith("The game starts", start(), StringComparison.Ordinal);
        }
        finally
        {
            RecordsTry.StartProcessForTests = stand;
        }
        return given!;
    }
}
