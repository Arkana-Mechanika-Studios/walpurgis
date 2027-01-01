using System.Text.Json.Nodes;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.VisualTree;
using Darklands.Content;
using Darklands.Content.Maps;
using Darklands.Core.World;
using Darklands.Simulation.Mods;
using Darklands.Workshop.Maps;
using Darklands.Workshop.Shell;
using static Darklands.Workshop.Tests.MapsPageTests;
using Location = Darklands.Core.World.Location;

namespace Darklands.Workshop.Tests;

/// <summary>
/// What a town of a map has, chosen in its panel (docs/workshop/14-maps.md): a tick for each building and shop, its size, who rules it and
/// its fair; what it cannot do without; and that a town written with "like" is left as it is.
/// </summary>
[Collection(WorkshopWindowTests.Collection)]
public sealed class TownEditorTests
{
    // a ready-made island with its two towns, the inland one chosen
    private static async Task<MapsPage> Made(ModShell shell)
    {
        shell.Show(ShellPart.MapsKey);
        var page = shell.Maps!;
        page.MakeNew();
        page.Making!.Answer(name: "The Salt Isles", shape: NewLandShape.Island, harbour: "Gullwick", town: "Fernholt");
        await page.Making.Ready;
        page.Making.Make();
        await Walked(page);
        page.Choose(1, centre: true);
        Settle();
        return page;
    }

    private static T Of<T>(MapsPage page, string name) where T : Control =>
        page.GetVisualDescendants().OfType<T>().Single(c => c.IsEffectivelyVisible && AutomationProperties.GetName(c) == name);

    private static bool Has<T>(MapsPage page, string name) where T : Control =>
        page.GetVisualDescendants().OfType<T>().Any(c => c.IsEffectivelyVisible && AutomationProperties.GetName(c) == name);

    private static void Tick(MapsPage page, string name, bool on)
    {
        var tick = Of<CheckBox>(page, name);
        Assert.True(tick.IsEnabled, name);
        tick.IsChecked = on;
        Settle();
    }

    private static void Pick(MapsPage page, string name, string words)
    {
        var box = Of<ComboBox>(page, name);
        box.SelectedIndex = box.ItemsSource!.Cast<string>().ToList().IndexOf(words);
        Settle();
    }

    private static JsonObject Town(MapsPage page, int number = 1) => page.Map!.Spot(number)!.Json;

    private static string Written(JsonNode? node) => node?.ToJsonString() ?? "";

    // ---- what is ticked and chosen ----

    /// <summary>
    /// Each tick and choice is one change, written in the words of docs/MODS.md; the game takes it all, and Undo takes each back.
    /// </summary>
    [Fact]
    public Task EachTickIsWrittenAndTakenBack() => OnNewMod("dl-town-ticks", async (shell, window, _) =>
    {
        var page = await Made(shell);
        Assert.Equal("""["townHall","monastery"]""", Written(Town(page)["buildings"]));
        Assert.Equal("""{"blacksmith":25,"merchant":25,"artificer":25,"clothmaker":25}""", Written(Town(page)["shops"]));
        Assert.False(Town(page).ContainsKey("like"));
        var begun = page.Map!.Draft.World;
        var steps = page.Project.UndoSteps.Count;

        Pick(page, "How large it is", "one of the greatest cities");
        Pick(page, "Who rules it", "a lord's bailiff");
        Pick(page, "Its fair", "in June");
        Tick(page, "university", true);
        Tick(page, "poor quarter", true);
        Tick(page, "monastery", false);
        Tick(page, "bowyer", true);
        Tick(page, "blacksmith", false);
        Pick(page, "How good the bowyer is", "superb");
        Pick(page, "How good the clothmaker is", "poor");
        Assert.Equal(steps + 10, page.Project.UndoSteps.Count);
        Assert.Contains("Gave Fernholt a university", page.Project.UndoSteps);
        Assert.Contains("Took the blacksmith from Fernholt", page.Project.UndoSteps);

        Assert.Equal((8, "bailiff", 6), ((int)Town(page)["size"]!, (string)Town(page)["rule"]!, (int)Town(page)["fair"]!));
        Assert.Equal("""["townHall","university","slum"]""", Written(Town(page)["buildings"]));
        Assert.Equal("""{"bowyer":49,"merchant":25,"artificer":25,"clothmaker":17}""", Written(Town(page)["shops"]));
        await Walked(page);
        Assert.DoesNotContain(page.Findings, f => f.IsProblem);
        shell.Save();
        Assert.Empty(shell.Check());
        var mod = ModFolder.From(ModFolders.Read(page.Project.Folder));
        Assert.Empty(mod.Problems);
        var town = Assert.Single(mod.Maps).Cities[1];
        Assert.Equal((8, TownRule.Bailiff, 6, null), (town.Size, town.Own.Rule, town.Own.Fair, town.Like));
        Assert.Equal(CityContents.TownHall | CityContents.University | CityContents.Slums, town.Own.Buildings);

        for (var i = 0; i < 10; i++)
        {
            shell.Undo();
            Settle();
        }
        Assert.Equal(begun, page.Map!.Draft.World);
        Assert.Equal((true, false, false), (Of<CheckBox>(page, "monastery").IsChecked, Of<CheckBox>(page, "university").IsChecked, Of<CheckBox>(page, "bowyer").IsChecked));
    }, height: 1500);

    /// <summary>
    /// What every town has is ticked and cannot be unticked, nor the last seat of its lord; each tells why. The harbour follows the ships.
    /// </summary>
    [Fact]
    public Task WhatATownCannotDoWithoutStays() => OnNewMod("dl-town-stays", async (shell, _, _) =>
    {
        var page = await Made(shell);
        foreach (var what in new[] { "marketplace", "main square", "church", "inn", "goods merchant", "artificer", "clothmaker" })
        {
            var tick = Of<CheckBox>(page, what);
            Assert.Equal((true, false), (tick.IsChecked, tick.IsEnabled));
            Assert.Contains("Every town", ToolTip.GetTip(tick)!.ToString(), StringComparison.Ordinal);
            Assert.True(ToolTip.GetShowOnDisabled(tick));
        }
        Assert.Contains("needs one of the two", ToolTip.GetTip(Of<CheckBox>(page, "town hall"))!.ToString(), StringComparison.Ordinal);
        Assert.False(Of<CheckBox>(page, "town hall").IsEnabled);
        Tick(page, "fortress", true);
        Tick(page, "town hall", false);
        Assert.False(Of<CheckBox>(page, "fortress").IsEnabled);
        var refused = MapEdits.Buildings(page.Map!, 1, CityContents.Fortress, CityContents.Fortress, on: false);
        Assert.Equal((null, "The fortress stays while the town has no town hall: its lord needs one of the two."), (refused.Draft, refused.Refused));

        Assert.Equal((false, false), (Of<CheckBox>(page, "harbour").IsChecked, Of<CheckBox>(page, "harbour").IsEnabled));
        page.Choose(0, centre: true);
        Settle();
        Assert.Equal((true, false), (Of<CheckBox>(page, "harbour").IsChecked, Of<CheckBox>(page, "harbour").IsEnabled));
    }, height: 1500);

    /// <summary>A name stands beside each building the town has, and is kept in the file while the building is not there.</summary>
    [Fact]
    public Task ABuildingHasItsNameBesideIt() => OnNewMod("dl-town-names", async (shell, _, _) =>
    {
        var page = await Made(shell);
        Assert.True(Has<TextBox>(page, "Name of the town hall"));
        Assert.False(Has<TextBox>(page, "Name of the cathedral"));
        Tick(page, "cathedral", true);
        Assert.Null(page.Edit(m => MapEdits.Building(m, 1, "cathedral", "Saint Anne's")));
        Settle();
        Assert.Equal("Saint Anne's", Of<TextBox>(page, "Name of the cathedral").Text);
        Tick(page, "cathedral", false);
        Assert.False(Has<TextBox>(page, "Name of the cathedral"));
        Tick(page, "cathedral", true);
        Assert.Equal("Saint Anne's", Of<TextBox>(page, "Name of the cathedral").Text);
        // the lord's name is asked for only where the texts call him by it
        Assert.False(Has<TextBox>(page, "Name of the lord"));
        Tick(page, "Another lord may take it in a story", true);
        Assert.True(Has<TextBox>(page, "Name of the lord") && Has<TextBox>(page, "Name of the other lord"));
        Assert.False(Of<ComboBox>(page, "Who rules it").IsEnabled);
    }, height: 1500);

    /// <summary>
    /// Once another lord may take the town, the word on who rules it has no use: it goes in the same step, so that nothing is found that the
    /// panel could not mend; unticked, it is there again, and one Undo takes the whole step back.
    /// </summary>
    [Fact]
    public Task AnotherLordTakesTheWordOnWhoRulesAlong() => OnNewMod("dl-town-lords", async (shell, _, _) =>
    {
        const string Another = "Another lord may take it in a story";
        var page = await Made(shell);
        Pick(page, "Who rules it", "a lord's bailiff");
        var before = page.Map!.Draft.World;
        var steps = page.Project.UndoSteps.Count;
        Tick(page, Another, true);
        Assert.Equal((steps + 1, "true", false), (page.Project.UndoSteps.Count, Written(Town(page)["changesHands"]), Town(page).ContainsKey("rule")));
        await Walked(page);
        Assert.DoesNotContain(page.Findings, f => f.Words.Contains("has no use", StringComparison.Ordinal));
        Tick(page, Another, false);
        Assert.Equal(("bailiff", false), ((string?)Town(page)["rule"], Town(page).ContainsKey("changesHands")));
        Assert.Equal("a lord's bailiff", Of<ComboBox>(page, "Who rules it").SelectedItem);
        shell.Undo();
        shell.Undo();
        Settle();
        Assert.Equal(before, page.Map!.Draft.World);

        // made like a town of the game meanwhile, it is ruled as that one is
        Tick(page, Another, true);
        page.ForgetRule(page.Map!.Spot(1)!);
        Assert.Null(page.Edit(m => MapEdits.TakeOver(m, 1, 0, "that town")));
        Settle();
        Tick(page, Another, false);
        Assert.False(Town(page).ContainsKey("rule"));
        // a lord with a name is said by both words: his stays
        Pick(page, "Who rules it", "a lord you name");
        Tick(page, Another, true);
        Assert.Equal("named", (string?)Town(page)["rule"]);
        await Walked(page);
        Assert.DoesNotContain(page.Findings, f => f.Words.Contains("has no use", StringComparison.Ordinal));
    }, height: 1500);

    /// <summary>
    /// A tick changes the one word it is about: the comments in a list written by hand stay, and so does a word the game does not know, of
    /// which the check goes on telling.
    /// </summary>
    [Fact]
    public Task ATickLeavesTheRestOfAListAsItIsWritten() => OnNewMod("dl-town-comments", async (shell, _, _) =>
    {
        var page = await Made(shell);
        var (x, y) = ((int)Town(page)["x"]!, (int)Town(page)["y"]!);
        // (by hand, in the file: the page itself refuses a word nobody knows)
        shell.Save();
        var file = Path.Combine(page.Project.Folder, ModMapReader.Folder, page.Map!.Id, ModMapReader.FileName);
        File.WriteAllText(file, File.ReadAllText(file).Replace(page.Map.Spot(1)!.Text, $$"""
            {
              "id": "{{page.Map!.Spot(1)!.Id}}", "name": "Fernholt", "x": {{x}}, "y": {{y}}, "exit": {{Written(Town(page)["exit"])}},
              "buildings": [
                "monastery", // founded in the story's second part
                "univercity",
                // burnt down and built again
                "townHall"
              ],
              "shops": {
                "blacksmith": 31, // old Hans
                "baker": 20
              }
            }
            """, StringComparison.Ordinal));
        page.Refresh();
        await Walked(page);
        page.Choose(1, centre: true);
        Settle();
        Tick(page, "cathedral", true);
        Tick(page, "armourer", true);
        Assert.Contains("Gave Fernholt an armourer", page.Project.UndoSteps);
        Tick(page, "monastery", false);
        Pick(page, "How good the blacksmith is", "superb");
        Assert.Equal("""["cathedral","univercity","townHall"]""", Written(Town(page)["buildings"]));
        Assert.Equal("""{"blacksmith":49,"baker":20,"armourer":25}""", Written(Town(page)["shops"]));
        var text = page.Map!.Spot(1)!.Text;
        Assert.Contains("// burnt down and built again", text, StringComparison.Ordinal);
        Assert.Contains("// old Hans", text, StringComparison.Ordinal);
        // (a comment beside a word is about that word, and goes with it; Undo brings both back)
        Assert.DoesNotContain("founded in", text, StringComparison.Ordinal);
        await Walked(page);
        Assert.Contains(page.Findings, f => f.Words.Contains("no building is called \"univercity\"", StringComparison.Ordinal));
    }, height: 1500);

    /// <summary>The number beside the word takes an exact value, and what it cannot be is not taken.</summary>
    [Fact]
    public Task TheExactNumberOfAShop() => OnNewMod("dl-town-number", async (shell, window, _) =>
    {
        var page = await Made(shell);
        foreach (var (typed, kept) in new[] { ("37", "37"), ("0", "37"), ("x", "37"), ("99", "99") })
        {
            var box = Of<TextBox>(page, "How good the artificer is, as a number");
            box.Focus();
            box.Text = typed;
            window.KeyPress(Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, null);
            Settle();
            Assert.Equal(kept, Of<TextBox>(page, "How good the artificer is, as a number").Text);
            Assert.Equal(kept, Written(Town(page)["shops"]!["artificer"] ?? Town(page)["shops"]));
        }
        Assert.Equal("superb", Of<ComboBox>(page, "How good the artificer is").SelectedItem);
    }, height: 1500);

    /// <summary>
    /// With the keyboard alone: the space bar ticks, and the keyboard stays on the same tick though names come into the panel before it.
    /// </summary>
    [Fact]
    public Task TheKeyboardStaysOnTheTick() => OnNewMod("dl-town-keys", async (shell, window, _) =>
    {
        var page = await Made(shell);
        Of<CheckBox>(page, "university").Focus();
        for (var i = 1; i <= 3; i++)
        {
            window.KeyPress(Key.Space, RawInputModifiers.None, PhysicalKey.Space, null);
            window.KeyRelease(Key.Space, RawInputModifiers.None, PhysicalKey.Space, null);
            Settle();
            Assert.True(Of<CheckBox>(page, "university").IsFocused);
            Assert.Equal(i % 2 == 1, Of<CheckBox>(page, "university").IsChecked);
        }
    });

    // ---- a town that is like one of the game's ----

    /// <summary>
    /// "Take over from a town of the game": the ticks are that town's, the file holds its number alone, and what is changed after is written.
    /// </summary>
    [Fact]
    public Task TakenOverFromATownOfTheGame() => OnNewMod("dl-town-over", async (shell, _, _) =>
    {
        var page = await Made(shell);
        var game = page.Project.Game.World;
        // one with a university, and no smith of some kind
        var model = Enumerable.Range(0, Location.CityCount).First(c => TownLook.Of(game.LoadCity(c)) is var l && l.Buildings.HasFlag(CityContents.University) && l.Shops.Count < 7);
        Assert.Null(page.Edit(m => MapEdits.TakeOver(m, 1, model, "that town")));
        Settle();
        Assert.Equal(["id", "name", "x", "y", "exit", "like"], Town(page).Select(p => p.Key));
        var look = TownLook.Of(game.LoadCity(model));
        foreach (var (word, building) in TownSet.BuildingWords)
        {
            Assert.Equal(look.Buildings.HasFlag(building), Of<CheckBox>(page, MapWords.Building(word)).IsChecked);
        }
        foreach (var (word, shop, _) in TownSet.ShopWords)
        {
            Assert.Equal(look.Shops.ContainsKey(shop), Of<CheckBox>(page, MapWords.Shop(word)).IsChecked);
        }
        Tick(page, "university", false);
        Assert.Equal(model, (int)Town(page)["like"]!);
        Assert.Equal(TownLook.Written(look.Buildings & ~CityContents.University).ToJsonString(), Written(Town(page)["buildings"]));
        Assert.False(Town(page).ContainsKey("shops"));
        Assert.Contains(page.GetVisualDescendants().OfType<TextBlock>(), t => t.Text?.EndsWith(", and changed since.", StringComparison.Ordinal) == true);
        // what the list says of it
        var words = HomeTowns.Words(page.Project, model, "X");
        Assert.StartsWith($"X: {MapWords.Size(look.Size)}, ", words, StringComparison.Ordinal);
        Assert.Contains("university", words, StringComparison.Ordinal);
        Assert.Contains("; no ", words, StringComparison.Ordinal);
    }, height: 1500);

    /// <summary>
    /// A map written by hand with "like" as until now: opened, looked at and saved it is the same file, letter for letter; the panel shows
    /// what the town has; and one change writes that one field.
    /// </summary>
    [Fact]
    public Task AFileWithLikeStaysAsItIs() => OnNewMod("dl-town-like", async (shell, _, author) =>
    {
        var land = MadeUpLand.Of(120, 220, 6, 12);
        var page = await BringIn(shell, land.Write(Path.Combine(author, "northland"), land.World(homeCity: Harbour)));
        var file = Path.Combine(page.Project.Folder, ModMapReader.Folder, page.Map!.Id, ModMapReader.FileName);
        shell.Save();
        var written = File.ReadAllBytes(file);
        var town = page.Map.Spots.First(s => s.IsTown && s.Json["like"] is not null && s.Json["size"] is null);
        var like = (int)town.Json["like"]!;
        page.Choose(town.Number, centre: true);
        Settle();
        Assert.Equal(MapWords.Size(page.Project.Game.World.LoadCity(like).CitySize), Of<ComboBox>(page, "How large it is").SelectedItem);
        Assert.Equal(written, File.ReadAllBytes(file));
        Assert.Null(shell.Project!.UndoSteps.Except(page.Project.UndoSteps).FirstOrDefault());

        var before = town.Json.ToDictionary(p => p.Key, p => Written(p.Value));
        Pick(page, "Its fair", "in May");
        var after = Town(page, town.Number).ToDictionary(p => p.Key, p => Written(p.Value));
        Assert.Equal("5", after["fair"]);
        after.Remove("fair");
        before.Remove("fair");
        Assert.Equal(before, after);
    }, height: 1500);

    // ---- a new town ----

    /// <summary>
    /// A town put down on the map begins with what nearly every town has, whatever town stands near; the fairs are in different months.
    /// </summary>
    [Fact]
    public void ANewTownIsSmallAndWhole()
    {
        var looks = Enumerable.Range(0, 12).Select(n => TownLook.New(n, harbour: false)).ToList();
        Assert.Equal(Enumerable.Range(1, 12), looks.Select(l => l.Fair).Order());
        foreach (var look in looks.Append(TownLook.New(0, harbour: true)))
        {
            Assert.Null(TownSet.WhyNot(look.Buildings));
            var json = new JsonObject();
            look.WriteInto(json);
            var read = TownLook.Of(json, _ => null);
            Assert.Equal((look.Size, look.Rule, look.Fair, look.Buildings), (read.Size, read.Rule, read.Fair, read.Buildings));
            Assert.Equal(look.Shops.OrderBy(s => s.Key), read.Shops.OrderBy(s => s.Key));
        }
    }

    /// <summary>
    /// Everything that can be ticked has a word and a tip, and the words of how good a shop is come back from their numbers.
    /// </summary>
    [Fact]
    public void EveryTickHasItsWords()
    {
        Assert.All(TownSet.Everywhere.Concat(TownSet.BuildingWords.Select(b => b.Word)).Concat(TownSet.ShopWords.Select(s => s.Word)),
            word => Assert.NotEmpty(MapWords.WhatFor(word)));
        Assert.All(TownSet.BuildingWords, b => Assert.Contains(CityNames.All, n => n.Word == b.Word));
        for (var i = 0; i < MapWords.Qualities.Count; i++)
        {
            Assert.Equal(i, MapWords.QualityOf(MapWords.Qualities[i].Quality));
        }
    }

    // ---- pictures ----

    /// <summary>
    /// The panel in a wide and a narrow window, as the town begins and with much ticked: to be looked at (<see cref="GuideShots"/>). The
    /// guide's is the one with the whole map, in its plain colours.
    /// </summary>
    [Theory]
    [InlineData(1280, 1500)]
    [InlineData(1280, 1120)]
    [InlineData(1280, 800)]
    [InlineData(820, 700)]
    public Task ThePictures(int width, int height) => OnNewMod("dl-guide-town", async (shell, window, _) =>
    {
        var shots = new GuideShots();
        var page = await Made(shell);
        shots.Save(window, $"6-{width}x{height}-new");
        Pick(page, "How large it is", "a large city");
        Pick(page, "Who rules it", "a lord you name");
        foreach (var what in new[] { "fortress", "cathedral", "university", "pawnshop", "poor quarter", "armourer", "bowyer" })
        {
            Tick(page, what, true);
        }
        Tick(page, "blacksmith", false);
        Pick(page, "How good the armourer is", "superb");
        Pick(page, "How good the goods merchant is", "modest");
        shots.Save(window, $"6-{width}x{height}-rich");
        if (height == 1120)
        {
            shell.Save();
            // (until the map is checked Try is greyed)
            await MapsPageTests.Walked(page);
            Assert.Null(page.TryWhyNot);
            page.View!.ShowWhole();
            Assert.True(page.View.Zoom < MapView.TilesFrom);
            page.GetVisualDescendants().OfType<ScrollViewer>().First(v => v.Extent.Height > v.Viewport.Height && v.IsVisualAncestorOf(Of<CheckBox>(page, "university"))).Offset = new(0, 330);
            shots.Save(window, "14-town");
        }
        GuideShots.Reveal(page, "Buildings");
        shots.Save(window, $"6-{width}x{height}-rich-buildings");
        GuideShots.Reveal(page, "Shops");
        shots.Save(window, $"6-{width}x{height}-rich-shops");
    }, width, height);
}
