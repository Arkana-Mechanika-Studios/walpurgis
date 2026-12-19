using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.LogicalTree;
using Darklands.Content;
using Darklands.Content.Records;
using Darklands.Core.Rules;
using Darklands.Presentation;
using Darklands.Simulation;
using Darklands.Workshop.RecordsPage;
using Darklands.Workshop.Shell;

namespace Darklands.Workshop.Tests;

/// <summary>
/// The shop Try's "Sold in" line (ROUGH-4): the cities whose shops stock an item in the Try's own game, as the game's stock draws
/// them when the shop opens; the Try starts in the first of them when the chosen city's shops lack the item, and says so; and when
/// no city stocks the item, says why. Example mod: the wayside shrine (a copy in a temporary folder).
/// </summary>
[Collection(WorkshopWindowTests.Collection)]
public sealed class ShopTrySoldInTests
{
    // the masks the guild cards open their shops with (the arms outfitter's too), written out here, not read from the code under test
    private static long MaskOf(int shop) => shop switch { 5 => 0x083C0030, 6 => 0x800E, _ => 0x040000FF };

    // what a shop shows when the Try opens it: the scenario's own state in the city, the barter screen's listing
    private static IReadOnlyList<int> Shown(GameData game, int city, (int Shop, int Card, string Words) shop)
    {
        var state = StartAt.FromScenario(RecordsTry.Shop(city, shop, game, "test")).NewState(game.World);
        return new BarterSession(state, shop.Shop, null, MaskOf(shop.Shop), new int[4]).ListStock().Codes;
    }

    // for each wanted item, the cities whose shops show it, each with the first of the Try's shops that does, in city order
    private static Dictionary<int, List<(int City, int Shop)>> Expected(GameData game, IReadOnlyCollection<int> wanted)
    {
        var found = wanted.ToDictionary(c => c, _ => new List<(int City, int Shop)>());
        for (var city = 0; city < game.World.Cities.Cities.Count; city++)
        {
            for (var at = 0; at < RecordsTry.Shops.Count; at++)
            {
                if (RecordsTry.ShopQuality(game, city, RecordsTry.Shops[at].Shop) <= 0)
                {
                    continue;
                }
                foreach (var code in Shown(game, city, RecordsTry.Shops[at]).Where(wanted.Contains))
                {
                    if (found[code].Count == 0 || found[code][^1].City != city)
                    {
                        found[code].Add((city, at));
                    }
                }
            }
        }
        return found;
    }

    [Fact]
    public void TheCitiesListedAreTheOnesWhoseShopsShowTheItemWhenTheTryOpensThem()
    {
        if (GameFolder.Files is not { } files)
        {
            return;
        }
        var game = GameData.For(files);
        var codes = Enumerable.Range(0, 200).Where(c => c % 7 == 0 || c is 5 or 21 or 60).ToList();
        var shown = Expected(game, codes);
        foreach (var code in codes)
        {
            Assert.Equal(shown[code], RecordsTry.SoldIn(game, code));
        }
        // some item is on sale in some cities and not in others, or the line would say nothing
        Assert.Contains(codes, c => RecordsTry.SoldIn(game, c) is { Count: > 0 } sold && sold.Count < game.World.Cities.Cities.Count);
    }

    [Fact]
    public async Task ATryStartsWhereTheItemIsSoldSaysSoAndAChipSetsTheCity()
    {
        if (GameFolder.Files is not { } files)
        {
            return;
        }
        var root = Directory.CreateTempSubdirectory("dl-sold-in").FullName;
        var folder = Path.Combine(root, "wayside-shrine");
        CopyFolder(SampleMod(), folder);
        try
        {
            await WorkshopWindowTests.Session.Value.Dispatch(() =>
            {
                var window = new RecordsView(files.Root) { Width = 1500, Height = 1300 };
                window.Show();
                try
                {
                    window.OpenMod(folder);
                    var game = window.Project!.Layered;
                    var proposed = RecordsTry.ShopCity(game);
                    // an item some cities sell and the proposed one does not
                    var code = Enumerable.Range(0, 200).First(c => RecordsTry.SoldIn(game, c) is { Count: > 0 } sold && sold.All(s => s.City != proposed));
                    var sold = RecordsTry.SoldIn(game, code);
                    window.ShowKind(RecordCatalogue.Kind("item")!);
                    window.ShowRecord(code);
                    var panel = window.TryContent()!;

                    // with DARKLANDS_WORKSHOP_SOLDIN_SHOT set, the panel is saved as a picture there
                    if (Environment.GetEnvironmentVariable("DARKLANDS_WORKSHOP_SOLDIN_SHOT") is { Length: > 0 } shot)
                    {
                        var host = new Window { Width = 1180, Height = 300, Content = new Border { Padding = new Avalonia.Thickness(12), Background = new Avalonia.Media.SolidColorBrush(Avalonia.Media.Color.Parse("#14161a")), Child = window.TryContent() } };
                        host.Show();
                        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
                        host.CaptureRenderedFrame()?.Save(shot);
                        host.Close();
                    }

                    // the Try starts in the first city that sells it, and says why in a sentence
                    var first = RecordsTry.CityName(game, sold[0].City);
                    var sentence = $"{RecordsTry.CityName(game, proposed)}'s shops don't have it in this game; starting in {first}, where {RecordsTry.ShopName(sold[0].Shop)} sells it.";
                    Assert.Contains(sentence, Texts(panel));
                    var cities = panel.GetLogicalDescendants().OfType<CityBox>().ToList();
                    Assert.Equal(sold[0].City, Assert.Single(cities).City);
                    Assert.Contains("Sold in:", Texts(panel));
                    // one clickable chip for each city, each with a tooltip
                    var chips = panel.GetLogicalDescendants().OfType<Button>().Where(b => b.Content is TextBlock t && sold.Any(s => t.Text == RecordsTry.CityName(game, s.City))).ToList();
                    Assert.Equal(sold.Count, chips.Count);
                    Assert.All(chips, c => Assert.NotNull(ToolTip.GetTip(c)));
                    // a chip sets the Try's city (and the shop that sells it there)
                    if (sold.Count > 1)
                    {
                        var last = sold[^1];
                        chips.Single(c => ((TextBlock)c.Content!).Text == RecordsTry.CityName(game, last.City)).RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
                        Assert.Equal(last.City, cities[0].City);
                    }

                    // a city that does sell it is kept: no sentence
                    Assert.DoesNotContain(Texts(window.TryContent()!), t => t.Contains("don't have it in this game", StringComparison.Ordinal));
                }
                finally
                {
                    window.Close();
                }
            }, CancellationToken.None);
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public async Task ANewItemTheShopsStockIsListedLikeAGameItemAndOneNoCityStocksSaysWhy()
    {
        if (GameFolder.Files is not { } files)
        {
            return;
        }
        var root = Directory.CreateTempSubdirectory("dl-sold-in-new").FullName;
        var folder = Path.Combine(root, "wayside-shrine");
        CopyFolder(SampleMod(), folder);
        try
        {
            await WorkshopWindowTests.Session.Value.Dispatch(() =>
            {
                var window = new RecordsView(files.Root) { Width = 1500, Height = 1300 };
                window.Show();
                try
                {
                    window.OpenMod(folder);
                    var project = window.Project!;
                    // a new polearm sold at the artificers' by chance, in every city
                    Assert.Null(window.AddNewItem("Shrine staff", new ItemKind(ItemKinds.Weapon, "polearm")));
                    var staff = project.AddedItems[^1];
                    Assert.Null(window.SetNewItemField(staff.Id, RecordsProject.ShopsStockField, NewShops.Chance));
                    Assert.Null(window.SetNewItemField(staff.Id, RecordsProject.ShopsAtField, "artificer"));
                    var game = project.Layered;
                    var code = game.NewItemCode(staff.Id)!.Value;
                    var sold = RecordsTry.SoldIn(game, code);
                    // the fixed answer of the party seed, the city, the shop kind and the item, as the shop shows it
                    var expected = Enumerable.Range(0, game.World.Cities.Cities.Count)
                        .Where(c => RecordsTry.ShopQuality(game, c, 6) > 0 && Shown(game, c, RecordsTry.Shops.Single(s => s.Shop == 6)).Contains(code)).ToList();
                    Assert.Equal(expected, sold.Select(s => s.City).ToList());
                    Assert.All(sold, s => Assert.Equal(6, RecordsTry.Shops[s.Shop].Shop));
                    Assert.NotEmpty(expected);

                    // named for one city only, it is sold there or nowhere
                    Assert.Null(window.SetNewItemField(staff.Id, RecordsProject.ShopsCitiesField, "3"));
                    Assert.All(RecordsTry.SoldIn(project.Layered, code), s => Assert.Equal(3, s.City));
                    // and when it is sold nowhere the words point to the fields to change
                    var nowhere = RecordsTry.NoCityWords(project.Layered, code, true);
                    Assert.Contains("Rarity field", nowhere, StringComparison.Ordinal);
                    Assert.Contains("shop kinds and cities above", nowhere, StringComparison.Ordinal);
                }
                finally
                {
                    window.Close();
                }
            }, CancellationToken.None);
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void WhenNoCityStocksAGameItemTheLineSaysWhyAndPointsToTheRarityField()
    {
        if (GameFolder.Files is not { } files)
        {
            return;
        }
        var game = GameData.For(files);
        // a traded item a Try shop deals in that no city stocks (too rare), if the game has one; else the two other reasons
        var none = Enumerable.Range(0, 200).Where(c => RecordsTry.SoldIn(game, c).Count == 0).ToList();
        Assert.NotEmpty(none);
        foreach (var code in none)
        {
            var words = RecordsTry.NoCityWords(game, code, false);
            Assert.StartsWith("No city's shops have it", words, StringComparison.Ordinal);
            if (words.Contains("rarity", StringComparison.Ordinal))
            {
                Assert.Contains("Rarity field", words, StringComparison.Ordinal);
            }
        }
        // the game has items too rare for every city, and the line says so
        Assert.Contains(none, c => RecordsTry.NoCityWords(game, c, false).Contains("too high for every city size", StringComparison.Ordinal));
        // a city that stocks it keeps the Try where it is
        var some = Enumerable.Range(0, 200).First(c => RecordsTry.SoldIn(game, c).Count > 0);
        var sold = RecordsTry.SoldIn(game, some);
        var kept = RecordsTry.Suggest(game, sold, sold[0].City, 1);
        Assert.Equal((sold[0].City, null), (kept.City, kept.Said));
        Assert.Null(RecordsTry.Suggest(game, [], 3, 1).Said);
    }

    private static List<string> Texts(Avalonia.LogicalTree.ILogical root) => [.. root.GetLogicalDescendants().OfType<TextBlock>().Select(t => t.Text ?? "")];

    private static string SampleMod()
    {
        var folder = new DirectoryInfo(AppContext.BaseDirectory);
        while (folder is not null && !File.Exists(Path.Combine(folder.FullName, "Darklands.slnx")))
        {
            folder = folder.Parent;
        }
        return Path.Combine(folder!.FullName, "docs", "mods", "wayside-shrine");
    }

    private static void CopyFolder(string from, string to)
    {
        Directory.CreateDirectory(to);
        foreach (var file in Directory.EnumerateFiles(from, "*", SearchOption.AllDirectories))
        {
            var target = Path.Combine(to, Path.GetRelativePath(from, file));
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            File.Copy(file, target);
        }
    }
}
