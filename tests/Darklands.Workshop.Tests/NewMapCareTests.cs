using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.LogicalTree;
using Darklands.Content;
using Darklands.Content.Maps;
using Darklands.Simulation.Maps;
using Darklands.Simulation.Mods;
using Darklands.Workshop.CardEditor;
using Darklands.Workshop.Maps;
using Darklands.Workshop.RecordsPage;
using Darklands.Workshop.Shell;
using static Darklands.Workshop.Tests.MapPaintTests;
using static Darklands.Workshop.Tests.MapsPageTests;

namespace Darklands.Workshop.Tests;

/// <summary>
/// What a new map must take care of: a name the game can show, a code any computer can have as a folder, nothing left behind by a map that was
/// undone, a coast with bays, a road clear of the towns; and that what a stroke cuts off is told of the right one.
/// </summary>
[Collection(WorkshopWindowTests.Collection)]
public sealed class NewMapCareTests
{
    private static async Task Make(MapsPage page, string name, (int, int)? own = null, string? town = null)
    {
        page.MakeNew();
        page.Making!.Answer(name: name, own: own, town: town);
        await page.Making.Ready;
        page.Making.Make();
        await Walked(page);
        Assert.Null(page.Making);
    }

    private static string World(MapsPage page, string code = "") => Path.Combine(page.Project.Folder, "world", code);

    private static int Offers(MapsPage page) => page.GetLogicalDescendants().OfType<Button>().Count(b => b.Content is TextBlock { Text: "Use it" });

    private static int Number(MapsPage page) => page.Map!.Json!["number"]!.GetValue<int>();

    // ---- names and codes ----

    /// <summary>The longest name the form takes is one the game plays; a longer one is refused in words.</summary>
    [Fact]
    public Task TheLongestNameIsPlayed() => OnNewMod("dl-name-long", async (shell, _, _) =>
    {
        shell.Show(ShellPart.MapsKey);
        var page = shell.Maps!;
        page.MakeNew();
        var form = page.Making!;
        var box = form.GetLogicalDescendants().OfType<TextBox>().First(b => b.Text == "The New Land");
        Assert.Equal(ModMapBuilder.MostLongName, box.MaxLength);
        form.Answer(name: new string('a', ModMapBuilder.MostLongName + 1));
        Assert.Contains("31 is the most", form.Why, StringComparison.Ordinal);
        await Make(page, new string('a', ModMapBuilder.MostLongName));
        shell.Save();
        Assert.Empty(ModFolder.From(ModFolders.Read(page.Project.Folder)).Problems);
    });

    /// <summary>What is typed when the form opens takes the place of the name proposed.</summary>
    [Fact]
    public Task TheNameIsTypedAtOnce() => OnNewMod("dl-name-typed", async (shell, window, _) =>
    {
        shell.Show(ShellPart.MapsKey);
        var page = shell.Maps!;
        page.MakeNew();
        await page.Making!.Ready;
        Settle();
        window.KeyTextInput("My Isle");
        Assert.Equal("My Isle", page.Making.Chosen.Name);
    });

    [Theory]
    [InlineData("Köln", "koeln")]
    [InlineData("Straße nach Süden", "strasse-nach-sueden")]
    [InlineData("ä", "ae")]
    [InlineData("Ko\u0308ln", "koeln")]
    [InlineData("Élan d'Åland", "elan-daland")]
    [InlineData("Con", "map-con")]
    [InlineData("nul", "map-nul")]
    [InlineData("Com1", "map-com1")]
    [InlineData("Lpt9", "map-lpt9")]
    [InlineData("Convent", "convent")]
    [InlineData("Home", "map-home")]
    [InlineData("!!!", "map")]
    public Task ACodeIsAFolderAnyComputerCanHave(string name, string code) => OnNewMod("dl-name-code", (shell, _, _) =>
    {
        Assert.Equal(code, NewMap.CodeFor(shell.Project!, name));
        Assert.True(ModMapReader.IsValidId(code));
        return Task.CompletedTask;
    });

    [Fact]
    public void ATownsCodeHasPlainLettersToo()
    {
        Assert.Equal("koeln", PlaceEdits.KeyOf("Köln", _ => false));
        Assert.Equal("gross-strasse-2", PlaceEdits.KeyOf("Groß Straße", key => key == "gross-strasse"));
    }

    // ---- undone ----

    /// <summary>
    /// A map tried and undone leaves nothing in the mod: its files are put aside, no word offers them, and the next has the same code and
    /// number. Redo brings it back with all that was painted.
    /// </summary>
    [Fact]
    public Task AMapUndoneLeavesNothingBehind() => OnNewMod("dl-undone", async (shell, window, _) =>
    {
        shell.Show(ShellPart.MapsKey);
        var page = shell.Maps!;
        for (var attempt = 1; attempt <= 3; attempt++)
        {
            await Make(page, "The Salt Isles", town: $"Fernholt {attempt}");
            Assert.Equal(("the-salt-isles", 1, 0), (page.Map!.Id, Number(page), Offers(page)));
            Assert.Equal("Made the map The Salt Isles", shell.Undo());
            Assert.Null(page.Map);
            Assert.False(Directory.Exists(World(page)));
            Assert.Equal(0, Offers(page));
            Assert.Equal(attempt, Directory.GetDirectories(Path.Combine(PutAsideCopy.Root, "maps taken out")).Length);
            Assert.Contains("maps taken out", page.Project.UnmadeByStep, StringComparison.Ordinal);
        }
        Assert.False(page.Project.Dirty);
        // the last one again, painted on, taken back to nothing, and again
        shell.Redo();
        await Walked(page);
        Assert.Contains(page.Map!.Spots, s => s.Name == "Fernholt 3");
        page.Paint(true);
        Dot(page, window, (40, 100));
        page.Paint(false);
        var painted = page.Map!.Draft.Land!.Text;
        shell.Undo();
        shell.Undo();
        Assert.False(Directory.Exists(World(page)));
        shell.Redo();
        shell.Redo();
        await Walked(page);
        Assert.Equal(painted, page.Map!.Draft.Land!.Text);
        shell.Save();
        Assert.Equal(painted, File.ReadAllText(Path.Combine(World(page, "the-salt-isles"), "land.txt")));
        Assert.Empty(ModFolder.From(ModFolders.Read(page.Project.Folder)).Problems);
    });

    /// <summary>
    /// Undone after a Save, its files go with the next one, as mod.json on the disk still names it; and Redo brings it back.
    /// </summary>
    [Fact]
    public Task AMapUndoneAfterASaveGoesWithTheNext() => OnNewMod("dl-undone-saved", async (shell, _, _) =>
    {
        shell.Show(ShellPart.MapsKey);
        var page = shell.Maps!;
        for (var attempt = 1; attempt <= 3; attempt++)
        {
            await Make(page, "The Salt Isles");
            Assert.Equal(("the-salt-isles", 1), (page.Map!.Id, Number(page)));
            shell.Save();
            shell.Undo();
            Assert.True(File.Exists(Path.Combine(World(page, "the-salt-isles"), "world.json")));
            Assert.Contains(page.GetLogicalDescendants().OfType<TextBlock>(), t => t.Text?.Contains("Redo (Ctrl+Y) brings it back", StringComparison.Ordinal) == true);
            Assert.Equal(0, Offers(page));
            shell.Save();
            Assert.False(Directory.Exists(World(page)));
            Assert.Single(page.Project.MapsOutWords);
        }
        shell.Redo();
        await Walked(page);
        Assert.Equal("the-salt-isles", page.Map!.Id);
        shell.Save();
        Assert.Empty(ModFolder.From(ModFolders.Read(page.Project.Folder)).Problems);
    });

    /// <summary>
    /// Files somebody worked on stay in the mod and are offered, also when another map was made since: that one has another number.
    /// </summary>
    [Fact]
    public Task AMapSomebodyWorkedOnStaysAndCanBeUsed() => OnNewMod("dl-undone-worked", async (shell, _, _) =>
    {
        shell.Show(ShellPart.MapsKey);
        var page = shell.Maps!;
        await Make(page, "The Salt Isles");
        File.WriteAllText(Path.Combine(World(page, "the-salt-isles"), "notes.txt"), "mine");
        shell.Undo();
        Assert.True(File.Exists(Path.Combine(World(page, "the-salt-isles"), "notes.txt")));
        Assert.Equal(1, Offers(page));
        await Make(page, "The Salt Isles");
        Assert.Equal(("the-salt-isles-2", 2), (page.Map!.Id, Number(page)));
        page.BringIn(World(page, "the-salt-isles"));
        Assert.Equal("", page.BringingIn!.Why);
        page.BringingIn.Bring();
        await Walked(page);
        Assert.Equal(("the-salt-isles", 1), (page.Map!.Id, Number(page)));
    });

    /// <summary>A map taken out, which Undo can bring back, keeps its code and its number.</summary>
    [Fact]
    public Task AMapTakenOutKeepsItsCodeAndNumber() => OnNewMod("dl-undone-out", async (shell, _, _) =>
    {
        shell.Show(ShellPart.MapsKey);
        var page = shell.Maps!;
        await Make(page, "The Salt Isles", town: "Fernholt");
        shell.Save();
        Assert.Null(page.Project.TakeOutMap("the-salt-isles"));
        shell.Save();
        page.Refresh();
        await Make(page, "The Salt Isles", town: "Oakstead");
        Assert.Equal(("the-salt-isles-2", 2), (page.Map!.Id, Number(page)));
        shell.Undo();
        shell.Undo();
        await Walked(page);
        Assert.Equal("the-salt-isles", page.Map!.Id);
        Assert.Contains(page.Map.Spots, s => s.Name == "Fernholt");
    });

    /// <summary>Left with "Don't save", the mod has nothing of the map either; should it stay open after all, the map is there.</summary>
    [Fact]
    public Task AMapNotSavedLeavesNothingBehind() => OnNewMod("dl-undone-left", async (shell, _, _) =>
    {
        shell.Show(ShellPart.MapsKey);
        var page = shell.Maps!;
        await Make(page, "The Salt Isles");
        var left = false;
        shell.Leaving(() => left = !Directory.Exists(World(page)));
        shell.DialogButtons.First(b => b.Content is TextBlock { Text: "Don't save" }).RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
        Assert.True(left);
        Assert.NotNull(page.Project.Maps.Single().Land);
        Assert.True(File.Exists(Path.Combine(World(page, "the-salt-isles"), "world.json")));
    });

    /// <summary>The button pressed before a large land is there: the page says so and stays alive, and the map comes by itself.</summary>
    [Fact]
    public Task AMapAskedForTooSoonComesByItself() => OnNewMod("dl-too-soon", async (shell, _, _) =>
    {
        shell.Show(ShellPart.MapsKey);
        var page = shell.Maps!;
        page.MakeNew();
        var form = page.Making!;
        form.Answer(name: "The Wide", own: (900, 1200));
        form.Make();
        Assert.Contains("a moment", form.Why, StringComparison.Ordinal);
        Assert.False(Directory.Exists(World(page)));
        // another choice meanwhile: it waits for the button again
        form.Answer(seed: 4);
        await form.Ready;
        Assert.Equal(("", form), (form.Why, page.Making));
        form.Answer(seed: 5);
        form.Make();
        await form.Ready;
        Assert.Null(page.Making);
        Assert.Equal((900, 1200), (page.Map!.Land!.Columns, page.Map.Land.Rows));
    });

    // ---- the land ----

    /// <summary>
    /// The coast of the wide land has bays and capes on its sides: along each it comes and goes, by a good part of the map on most of them.
    /// </summary>
    [Theory]
    [InlineData(80, 240)]
    [InlineData(320, 930)]
    [InlineData(1200, 60)]
    public void TheWideLandHasBaysAndCapes(int columns, int rows)
    {
        var sides = new List<double>();
        for (uint seed = 1; seed <= 6; seed++)
        {
            var land = LandText.Of(NewLand.Of(columns, rows, NewLandShape.Coast, seed).Text);
            // how far the sea reaches in from a side, as a part of the way across, along the middle of the side
            double Coming(int along, int across, Func<int, int, char> at)
            {
                var far = Enumerable.Range(along / 5, along * 3 / 5).Select(a => (double)Enumerable.Range(0, across).TakeWhile(b => at(a, b) == LandBrush.Sea).Count() / across).ToList();
                return far.Max() - far.Min();
            }
            sides.AddRange([Coming(rows, columns, (r, c) => land[c, r]), Coming(rows, columns, (r, c) => land[columns - 1 - c, r]),
                Coming(columns, rows, (c, r) => land[c, r]), Coming(columns, rows, (c, r) => land[c, rows - 1 - r])]);
        }
        Assert.True(sides.Min() > 0.03, $"a side is nearly straight: {sides.Min():0.00}");
        Assert.True(sides.Count(s => s > 0.1) >= sides.Count * 2 / 3, string.Join(' ', sides.Select(s => s.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture))));
    }

    /// <summary>
    /// The road comes to each gate from below and is clear of the towns' ground elsewhere: a party that strays by a square is not before the
    /// gate again. And no town stands so far west that the game puts the party out beside its gate.
    /// </summary>
    [Theory]
    [InlineData(24, 60, 60)]
    [InlineData(80, 240, 40)]
    [InlineData(320, 930, 4)]
    public void TheRoadIsClearOfTheTowns(int columns, int rows, int seeds)
    {
        for (uint seed = 1; seed <= seeds; seed++)
        {
            foreach (var shape in Enum.GetValues<NewLandShape>())
            {
                var land = NewLand.Of(columns, rows, shape, seed);
                var text = LandText.Of(land.Text);
                foreach (var town in new[] { land.Harbour, land.Town })
                {
                    Assert.True(town.Column >= ModMapCheck.WestEdge);
                    var (gate, half) = (NewLand.GateOf(town), LandShapes.Half(town));
                    for (var row = Math.Max(0, town.Row - 4); row <= town.Row + 2; row++)
                    {
                        for (var column = Math.Max(0, town.Column - 3); column <= Math.Min(columns - 1, town.Column + 3); column++)
                        {
                            Assert.False(text[column, row] == LandBrush.Road && (column, row) != gate && LandShapes.Half((column, row)) - half is >= -4 and <= 5,
                                $"{columns} {shape} {seed}: a road at {column}, {row} beside the town at {town}");
                        }
                    }
                }
            }
        }
    }

    // ---- what a stroke cuts off, told of the right one ----

    // a ring of sea about a town, one stroke of the brush; the other town, a day off, is outside it
    private static void Ring(MapsPage page, Window window, (int Column, int Row) town)
    {
        page.BrushBar!.Change(h => (h.Brush, h.Size, h.Tool, h.Natural) = (Brush("sea"), 3, PaintTool.Brush, false));
        page.View!.Centre(town.Column, town.Row, 1);
        Settle();
        Point P(int column, int row) => On(page, window, town.Column + column, town.Row + row);
        window.MouseMove(P(-4, -7));
        window.MouseDown(P(-4, -7), MouseButton.Left);
        foreach (var (column, row) in new[] { (4, -7), (4, 9), (-4, 9), (-4, -7) })
        {
            window.MouseMove(P(column, row));
        }
        window.MouseUp(P(-4, -7), MouseButton.Left);
        Settle();
    }

    private static void Dot(MapsPage page, Window window, (int Column, int Row) at)
    {
        page.BrushBar!.Change(h => (h.Brush, h.Size) = (Brush("mountains"), 1));
        page.View!.Centre(at.Column, at.Row, 1);
        Settle();
        Click(window, On(page, window, at.Column, at.Row));
    }

    /// <summary>After an Undo nothing is known of the map any more: the same cut is told again.</summary>
    [Theory]
    [InlineData(80, 240)]
    [InlineData(700, 640)]
    public Task ACutIsToldAgainAfterAnUndo(int columns, int rows) => OnNewMod("dl-cut-again", async (shell, window, _) =>
    {
        shell.Show(ShellPart.MapsKey);
        var page = shell.Maps!;
        await Make(page, "Land", (columns, rows));
        var town = page.Map!.Spots[1].At!.Value;
        page.Paint(true);
        for (var time = 0; time < 2; time++)
        {
            Ring(page, window, town);
            await Walked(page);
            Settle();
            Assert.Contains("Ctrl+Z takes the brush's stroke back", page.LookedWords, StringComparison.Ordinal);
            // (at once, before the check of the map as it was is done)
            shell.Undo();
            Settle();
            Assert.DoesNotContain("Ctrl+Z takes", page.LookedWords, StringComparison.Ordinal);
        }
    });

    /// <summary>On a large land the check comes later: the second of two quick strokes is not blamed for what the first cut off.</summary>
    [Fact]
    public Task TheSecondOfTwoQuickStrokesIsNotBlamed() => OnNewMod("dl-cut-quick", async (shell, window, _) =>
    {
        shell.Show(ShellPart.MapsKey);
        var page = shell.Maps!;
        await Make(page, "Land", (700, 640));
        var town = page.Map!.Spots[1].At!.Value;
        page.Paint(true);
        Ring(page, window, town);
        Dot(page, window, (town.Column, town.Row + 24));
        Assert.Equal(3, page.Project.UndoSteps.Count);
        await Walked(page);
        Settle();
        Assert.Contains("That was a stroke before the last one", page.LookedWords, StringComparison.Ordinal);
        Assert.DoesNotContain("takes the brush's stroke back", page.LookedWords, StringComparison.Ordinal);
    });

    // ---- keys ----

    /// <summary>+ and - are the characters typed: on a French keyboard - is the key of the 6, and the digits come with Shift.</summary>
    [Fact]
    public Task MinusOnAFrenchKeyboardShowsMoreOfTheMap() => OnPage("dl-keys-french", (_, window, page) =>
    {
        var (view, brush) = (page.View!, page.BrushBar!);
        BrushInHand hand = null!;
        brush.Change(h => (hand = h).Brush = Brush("woods"));
        view.Focus();
        var zoom = view.Zoom;
        window.KeyPress(Key.D6, RawInputModifiers.None, PhysicalKey.Digit6, "-");
        Assert.Equal((true, "woods"), (view.Zoom < zoom, hand.Brush.Key));
        window.KeyPress(Key.OemPlus, RawInputModifiers.Shift, PhysicalKey.Equal, "+");
        Assert.Equal(zoom, view.Zoom, 3);
        window.KeyPress(Key.D6, RawInputModifiers.Shift, PhysicalKey.Digit6, "6");
        Assert.Equal(LandBrush.All[5], hand.Brush);
        // the other keys of that row are brushes without Shift too
        window.KeyPress(Key.D2, RawInputModifiers.None, PhysicalKey.Digit2, "é");
        Assert.Equal(LandBrush.All[1], hand.Brush);
        // with a button of the brushes in the keyboard's hands as well
        brush.GetLogicalDescendants().OfType<Button>().First(b => b.Focusable && b.IsEffectivelyVisible).Focus();
        window.KeyPress(Key.D6, RawInputModifiers.None, PhysicalKey.Digit6, "-");
        Assert.Equal((true, LandBrush.All[1]), (view.Zoom < zoom, hand.Brush));
        return Task.CompletedTask;
    });
}
