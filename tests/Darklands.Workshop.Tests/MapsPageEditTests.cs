using System.Text.Json.Nodes;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.LogicalTree;
using Avalonia.VisualTree;
using Darklands.Workshop.CardEditor;
using Darklands.Workshop.Maps;
using Darklands.Workshop.Shell;
using Darklands.Workshop.Text;
using static Darklands.Workshop.Tests.MapsPageTests;
using Location = Darklands.Core.World.Location;

namespace Darklands.Workshop.Tests;

/// <summary>
/// Changing a map on the page of maps with the mouse, with the keys alone, and in the panel's fields; what cannot be is told and does
/// nothing, and Undo takes each step back. The lands are made up for the tests.
/// </summary>
[Collection(WorkshopWindowTests.Collection)]
public sealed class MapsPageEditTests
{
    private static void Press(Window window, Key key, RawInputModifiers with = RawInputModifiers.None, int times = 1)
    {
        for (var i = 0; i < times; i++)
        {
            window.KeyPress(key, with, PhysicalKey.None, null);
            window.KeyRelease(key, with, PhysicalKey.None, null);
        }
        Settle();
    }

    private static Point PointOf(MapsPage page, Window window, (int Column, int Row) at) =>
        page.View!.TranslatePoint(page.View!.PointOf(at.Column, at.Row), window)!.Value;

    private static void Drag(Window window, Point from, Point to)
    {
        window.MouseMove(from);
        window.MouseDown(from, MouseButton.Left);
        for (var i = 1; i <= 4; i++)
        {
            window.MouseMove(from + (to - from) * i / 4);
        }
        window.MouseUp(to, MouseButton.Left);
        Settle();
    }

    // moves the square looked at with the arrows alone
    private static void Walk(Window window, MapView view, (int Column, int Row) to)
    {
        for (var i = 0; i < 2000 && view.Looked != to; i++)
        {
            var (column, row) = view.Looked!.Value;
            Press(window, row != to.Row ? row < to.Row ? Key.Down : Key.Up : column < to.Column ? Key.Right : Key.Left);
        }
        Assert.Equal(to, view.Looked);
    }

    // squares where something new can stand, far from each other
    private static List<(int Column, int Row)> Free(MapsPage page, string kind)
    {
        var map = page.Map!;
        var stand = new MapStand(map, map.Draft.Land!, kind);
        var free = new List<(int Column, int Row)>();
        for (var row = 12; row < map.Land!.Rows - 12; row++)
        {
            for (var column = 6; column < map.Land.Columns - 6; column++)
            {
                if (free.All(f => Math.Abs(f.Column - column) > 8 || Math.Abs(f.Row - row) > 24) && stand.WhyNot((column, row)) is null)
                {
                    free.Add((column, row));
                }
            }
        }
        Assert.True(free.Count >= 2, "the made-up land is too full");
        return free;
    }

    private static T Named<T>(MapsPage page, string name) where T : Control =>
        page.GetVisualDescendants().OfType<T>().First(c => Avalonia.Automation.AutomationProperties.GetName(c) == name && c.IsEffectivelyVisible);

    private static IEnumerable<ComboBox> Choices(MapsPage page) => page.GetVisualDescendants().OfType<ComboBox>().Where(c => c.IsEffectivelyVisible);

    private static Button Button(MapsPage page, string words) => page.GetVisualDescendants().OfType<Button>()
        .First(b => b.IsEffectivelyVisible && b.GetVisualDescendants().OfType<TextBlock>().Any(t => t.Text == words));

    // text typed over a box's own, and Enter
    private static void Type(Window window, TextBox box, string text)
    {
        box.Focus();
        box.SelectAll();
        window.KeyTextInput(text);
        Press(window, Key.Enter);
        Settle();
    }

    [Fact]
    public Task ADragMovesOnlyWhatIsChosen() => OnNewMod("dl-map-drag", async (shell, window, author) =>
    {
        var land = MadeUpLand.Of(120, 220, 6, 12);
        var page = await BringIn(shell, land.Write(Path.Combine(author, "northland"), land.World(homeCity: Harbour)));
        shell.Save();
        var view = page.View!;
        var world = Path.Combine(shell.Project!.Folder, "world", "northland", "world.json");
        var before = File.ReadAllText(world);
        var place = page.Map!.Spots.First(s => !s.IsTown);
        var free = Free(page, place.Kind)[0];

        // a mark not chosen moves the map under it, as anywhere
        Drag(window, PointOf(page, window, place.At!.Value), PointOf(page, window, free));
        Assert.Equal(place.At, page.Map.Spot(place.Number)!.At);
        Assert.False(shell.Project.Dirty);
        view.ShowWhole();

        // chosen, it goes along; the view is the same one and stays where it is
        Click(window, At(page, window, place));
        Assert.Equal(place.Number, page.Chosen!.Number);
        var corner = view.PointOf(0, 0);
        Drag(window, PointOf(page, window, place.At.Value), PointOf(page, window, free));
        var now = page.Map!.Spot(place.Number)!.At!.Value;
        Assert.InRange(Math.Abs(now.Column - free.Column) + Math.Abs(now.Row - free.Row), 0, 3);
        Assert.Same(view, page.View);
        Assert.Equal(corner, view.PointOf(0, 0));
        Assert.Equal(place.Number, page.Chosen!.Number);
        Assert.Null(view.Held);
        Assert.StartsWith($"Moved {place.Name}", shell.StatusText, StringComparison.Ordinal);
        Assert.True(shell.Project.Dirty);
        Assert.Equal(before, File.ReadAllText(world));

        // Esc in the middle of a drag ends it: the rest of the way moves nothing
        window.MouseMove(PointOf(page, window, now));
        window.MouseDown(PointOf(page, window, now), MouseButton.Left);
        window.MouseMove(PointOf(page, window, place.At.Value) + new Vector(20, 0));
        Assert.NotNull(view.Held);
        Press(window, Key.Escape);
        Assert.Null(view.Held);
        window.MouseMove(PointOf(page, window, place.At.Value));
        Assert.Null(view.Held);
        window.MouseUp(PointOf(page, window, place.At.Value), MouseButton.Left);
        Settle();
        Assert.Equal(now, page.Map.Spot(place.Number)!.At);
        page.Choose(place.Number, centre: false);
        view.ShowWhole();
        Settle();

        // into the sea it does not go: it stands where it stood, and the words say why
        Drag(window, PointOf(page, window, now), PointOf(page, window, (3, 100)));
        Assert.Equal(now, page.Map!.Spot(place.Number)!.At);
        Assert.Contains("the sea", shell.StatusText, StringComparison.Ordinal);
        Assert.Null(view.Held);

        // the bare land still moves the map
        Drag(window, PointOf(page, window, (3, 100)), PointOf(page, window, (3, 100)) + new Vector(60, 20));
        Assert.Equal(now, page.Map!.Spot(place.Number)!.At);

        // Undo, Redo and Save: only the two numbers are another in the file
        shell.Undo();
        Assert.Equal(place.At, page.Map!.Spot(place.Number)!.At);
        Assert.False(shell.Project.Dirty);
        shell.Redo();
        shell.Save();
        Assert.Equal(before.Replace($"\"x\": {place.At.Value.Column}, \"y\": {place.At.Value.Row} ", $"\"x\": {now.Column}, \"y\": {now.Row} ", StringComparison.Ordinal), File.ReadAllText(world));
        await Walked(page);
        Assert.Null(page.TryWhyNot);
    });

    [Fact]
    public Task AMoveDrawsOnlyTheBlocksItTouches() => OnNewMod("dl-map-move-blocks", async (shell, window, author) =>
    {
        var land = MadeUpLand.Of(120, 220, 6, 12);
        var page = await BringIn(shell, land.Write(Path.Combine(author, "northland"), land.World(homeCity: Harbour)));
        var view = page.View!;
        var town = page.Map!.Spots[0];
        view.Centre(town.At!.Value.Column, town.At.Value.Row, 1);
        void Frames()
        {
            for (var i = 0; i < 60; i++)
            {
                view.InvalidateVisual();
                Settle();
                window.CaptureRenderedFrame();
                // (the first frame may still be the one before the view was centred)
                if (i > 1 && view.Tiles is { Drawn: > 0, Unfinished: false })
                {
                    return;
                }
            }
        }
        Frames();
        var drawn = view.Tiles!.Drawn;
        var stand = new MapStand(page.Map, page.Map.Draft.Land!, town);
        var next = Enumerable.Range(1, 12).SelectMany(r => new[] { (town.At.Value.Column, town.At.Value.Row + r), (town.At.Value.Column, town.At.Value.Row - r) }).First(s => stand.WhyNot(s) is null);
        Assert.Null(page.Edit(m => MapEdits.Move(m, town.Number, next)));
        Frames();
        Assert.Equal(next, page.Map!.Spots[0].At);
        // its ground, its mark and what was under them: a few blocks, never the whole view
        Assert.InRange(view.Tiles.Drawn - drawn, 1, 8);
    });

    [Fact]
    public Task EverythingCanBeDoneWithTheKeysAlone() => OnNewMod("dl-map-keys", async (shell, window, author) =>
    {
        var land = MadeUpLand.Of(120, 220, 6, 12);
        var page = await BringIn(shell, land.Write(Path.Combine(author, "northland"), land.World(homeCity: Harbour)));
        var view = page.View!;
        var free = Free(page, OwnSpot.Town);
        view.Focus();

        // a new town: its square with the arrows, Enter, and its name is asked for
        page.Begin(OwnSpot.Town);
        Assert.Contains("Esc lets go", page.LookedWords, StringComparison.Ordinal);
        Press(window, Key.Escape);
        Assert.Null(view.Held);
        page.Begin(OwnSpot.Town);
        view.Look((2, 2));
        Assert.NotNull(view.CannotStand);
        Assert.StartsWith("The new town cannot stand here: ", page.LookedWords, StringComparison.Ordinal);
        Press(window, Key.Enter);
        Assert.NotNull(view.Held);
        Assert.Equal(6, page.Map!.Spots.Count(s => s.IsTown));
        view.Look((free[0].Column, free[0].Row - 3));
        Walk(window, view, free[0]);
        Assert.Null(view.CannotStand);
        Press(window, Key.Enter);
        Assert.Null(view.Held);
        Assert.Equal(7, page.Map!.Spots.Count(s => s.IsTown));
        var town = page.Chosen!;
        Assert.Equal((6, free[0]), (town.Number, town.At!.Value));
        var name = Assert.IsType<TextBox>(TopLevel.GetTopLevel(page)!.FocusManager!.GetFocusedElement());
        window.KeyTextInput("Far Haven");
        Press(window, Key.Enter);
        Assert.Equal(("Far Haven", "far-haven"), (page.Chosen!.Name, page.Chosen.Id));

        // back on the map: moved with M, its gate with G, ships with S and Tab
        view.Focus();
        Press(window, Key.M);
        Assert.Equal(town.At, view.Looked);
        Press(window, Key.Escape);
        var stand = new MapStand(page.Map!, page.Map!.Draft.Land!, page.Chosen);
        var near = Enumerable.Range(1, 9).Select(r => (free[0].Column, Row: free[0].Row + r)).First(s => stand.WhyNot(s) is null);
        Press(window, Key.M);
        Press(window, Key.Down, times: near.Row - free[0].Row);
        Press(window, Key.Enter);
        Assert.Equal(near, page.Chosen!.At);
        var gate = page.Chosen.Exit!.Value;
        stand = new MapStand(page.Map!, page.Map!.Draft.Land!, page.Chosen);
        var other = new[] { (gate.Column + 1, gate.Row), (gate.Column - 1, gate.Row), (gate.Column + 1, gate.Row + 1), (gate.Column, gate.Row + 1), (gate.Column, gate.Row + 2) }.First(g => stand.WhyNoGate(g) is null);
        Press(window, Key.G);
        Assert.Equal(gate, view.Looked);
        Walk(window, view, other);
        Press(window, Key.Enter);
        Assert.Equal(other, page.Chosen!.Exit);
        Press(window, Key.S);
        Press(window, Key.Tab);
        Assert.StartsWith("Ships between Far Haven and ", page.LookedWords, StringComparison.Ordinal);
        Press(window, Key.Enter);
        Assert.Single(MapEdits.DocksOf(page.Chosen!));
        Assert.Equal((true, true), MapsPage.Sailing(page.Map!, 6, page.Map!.Spots.First(s => s.Id == MapEdits.DocksOf(page.Chosen!)[0]).Number));

        // Delete takes it out with its ships, and Undo brings all of it back
        Press(window, Key.Delete);
        Assert.Equal(6, page.Map!.Spots.Count(s => s.IsTown));
        Assert.Null(page.Chosen);
        Assert.Contains("Ctrl+Z", shell.StatusText, StringComparison.Ordinal);
        Assert.DoesNotContain(page.Map.Spots, s => MapEdits.DocksOf(s).Contains("far-haven"));
        shell.Undo();
        Assert.Equal("Far Haven", page.Map!.Spots[6].Name);
        await Walked(page);
        Assert.DoesNotContain(page.Findings, f => f.IsProblem);
    });

    [Fact]
    public Task TheMouseDrawsShipsAndPutsPlacesDown() => OnNewMod("dl-map-mouse", async (shell, window, author) =>
    {
        var land = MadeUpLand.Of(120, 220, 6, 12);
        var page = await BringIn(shell, land.Write(Path.Combine(author, "northland"), land.World(homeCity: Harbour)));
        var view = page.View!;
        var (from, to) = (page.Map!.Spots[3], page.Map.Spots[4]);
        var before = MapsPage.Sailing(page.Map, 3, 4);
        if (before is not (false, false))
        {
            Assert.Null(page.Edit(m => MapEdits.Ships(m, 3, 4, there: false, back: false)));
        }
        Click(window, At(page, window, from));
        // from the anchor beside the town chosen to the other's mark
        Drag(window, At(page, window, from) + new Vector(-24, 14), At(page, window, to));
        Assert.Equal((true, true), MapsPage.Sailing(page.Map!, 3, 4));
        Assert.Equal(from.At, page.Map!.Spots[3].At);
        // let go on the land it does nothing
        var towns = page.Map;
        Drag(window, At(page, window, from) + new Vector(-24, 14), PointOf(page, window, (3, 60)));
        Assert.Same(towns, page.Map);
        Assert.Contains("another town", shell.StatusText, StringComparison.Ordinal);

        // a new mine goes along with the pointer, and is put down with a click; the right button lets go of it
        var free = Free(page, "mine")[1];
        page.Begin("mine");
        window.MouseMove(PointOf(page, window, free));
        Assert.Null(view.CannotStand);
        window.MouseDown(PointOf(page, window, free), MouseButton.Right);
        window.MouseUp(PointOf(page, window, free), MouseButton.Right);
        Assert.Null(view.Held);
        page.Begin("mine");
        Click(window, PointOf(page, window, free));
        Assert.Equal(13, page.Map!.Spots.Count(s => !s.IsTown));
        Assert.Equal(("mine", Location.CityCount + 12), (page.Chosen!.Kind, page.Chosen.Number));
        await Walked(page);
        Assert.DoesNotContain(page.Findings, f => f.IsProblem);
    });

    [Fact]
    public Task ThePanelsFieldsChangeTheFile() => OnNewMod("dl-map-fields", async (shell, window, author) =>
    {
        var land = MadeUpLand.Of(120, 220, 6, 12);
        var page = await BringIn(shell, land.Write(Path.Combine(author, "northland"), land.World(homeCity: Harbour)));
        shell.Save();
        page.Choose(1, centre: false);
        Settle();
        JsonObject Town() => page.Map!.Spots[1].Json;

        // a name the game cannot write is refused in its words; the code of a town saved before stays when the name is another
        var code = page.Chosen!.Id;
        Type(window, Named<TextBox>(page, "Name"), "\u0416");
        Assert.Contains("\u0416", shell.StatusText, StringComparison.Ordinal);
        Assert.Equal(land.Towns[1].Name, page.Chosen.Name);
        Assert.Equal(land.Towns[1].Name, Named<TextBox>(page, "Name").Text);
        Type(window, Named<TextBox>(page, "Name"), "Upper Mill");
        Assert.Equal(("Upper Mill", code), (page.Chosen.Name, page.Chosen.Id));

        Type(window, Named<TextBox>(page, "Read at its gate"), "Smoke hangs over the roofs.");
        Assert.Equal("Smoke hangs over the roofs.", (string?)Town()["description"]);

        // its size from a list, and back to its model's
        var size = Choices(page).First(c => c.Items.OfType<string>().Contains("a large city"));
        size.SelectedItem = "a large city";
        Settle();
        Assert.Equal(7, (int?)Town()["size"]);
        size = Choices(page).First(c => c.Items.OfType<string>().Contains("a large city"));
        size.SelectedIndex = 0;
        Settle();
        Assert.Null(Town()["size"]);

        // the names of its buildings stay unfolded while they are typed one after the other
        page.GetVisualDescendants().OfType<Expander>().First(e => e.Header is TextBlock { Text: var t } && t!.StartsWith("Names of", StringComparison.Ordinal)).IsExpanded = true;
        Settle();
        var building = Darklands.Content.Maps.CityNames.All.First(n => n.Word is not null);
        var called = MapWords.Building(building.Word!);
        Type(window, Named<TextBox>(page, called), "The Old House");
        Assert.Equal("The Old House", (string?)Town()["names"]![building.Word!]);
        Assert.Equal("The Old House", Named<TextBox>(page, called).Text);
        Assert.True(Named<TextBox>(page, called).IsFocused);

        // a new game begins in a town, chosen on the map's own panel
        page.Choose(null, centre: false);
        Settle();
        var start = Choices(page).First(c => c.Items.OfType<string>().Contains("in any of its towns"));
        start.SelectedItem = "in Upper Mill";
        Settle();
        Assert.Equal(code, (string?)page.Project.MapEntry("northland")!["newGame"]);

        shell.Save();
        await Walked(page);
        Assert.Null(page.TryWhyNot);
        var saved = File.ReadAllText(Path.Combine(shell.Project!.Folder, "world", "northland", "world.json"));
        Assert.Contains("\"description\": \"Smoke hangs over the roofs.\"", saved, StringComparison.Ordinal);
        Assert.DoesNotContain("\"size\"", KeptJson.Parse(saved)!["cities"]![1]!.ToJsonString(), StringComparison.Ordinal);
    });

    [Fact]
    public Task OnANarrowPageTheWholeMapIsFreeWhileSomethingIsHeld() => OnNewMod("dl-map-narrow-hold", async (shell, window, author) =>
    {
        var land = MadeUpLand.Of(120, 220, 6, 12);
        var page = await BringIn(shell, land.Write(Path.Combine(author, "northland"), land.World(homeCity: Harbour)));
        var view = page.View!;
        Assert.True(page.IsNarrow);
        var place = page.Map!.Spots.First(s => !s.IsTown);
        page.Choose(place.Number, centre: false);
        Settle();
        Assert.True(page.PanelShown);
        page.Hold(MapHoldKind.Spot);
        Assert.False(page.PanelShown);
        // with the arrows to a square far away: it stays in sight
        var free = Free(page, place.Kind)[^1];
        Walk(window, view, free);
        Assert.True(new Rect(view.Bounds.Size).Contains(view.PointOf(free.Column, free.Row)));
        Press(window, Key.Enter);
        Assert.Equal(free, page.Chosen!.At);
        Assert.True(page.PanelShown);
    }, width: 900);

    [Fact]
    public Task AWordHalfTypedOutlivesTheCheck() => OnNewMod("dl-map-typing", async (shell, window, author) =>
    {
        var land = MadeUpLand.Of(120, 220, 6, 12);
        var page = await BringIn(shell, land.Write(Path.Combine(author, "northland"), land.World(homeCity: Harbour)));
        page.Choose(1, centre: false);
        Settle();
        Type(window, Named<TextBox>(page, "Name"), "Upper Mill");
        Assert.False(page.IsChecked);
        var box = Named<TextBox>(page, "Read at its gate");
        box.Focus();
        window.KeyTextInput("Smoke hangs");
        await Walked(page);
        Assert.True(page.IsChecked);
        Assert.Equal("Smoke hangs", box.Text);
        Assert.True(box.IsFocused);
        // left with Tab it is kept, and the keyboard is on the next field, not lost
        Press(window, Key.Tab);
        Assert.Equal("Smoke hangs", (string?)page.Map!.Spots[1].Json["description"]);
        Assert.NotNull(TopLevel.GetTopLevel(page)!.FocusManager!.GetFocusedElement() as Control);
    });

    [Fact]
    public Task FilesChangedOnBothSidesAskWhichToKeep() => OnNewMod("dl-map-both", async (shell, window, author) =>
    {
        var land = MadeUpLand.Of(120, 220, 6, 12);
        var page = await BringIn(shell, land.Write(Path.Combine(author, "northland"), land.World(homeCity: Harbour)));
        shell.Save();
        var world = Path.Combine(shell.Project!.Folder, "world", "northland", "world.json");
        void Both(string mine, string theirs)
        {
            Assert.Null(page.Edit(m => MapEdits.Set(m, 0, "description", JsonValue.Create(mine), "Words")));
            File.WriteAllText(world, land.World(homeCity: Harbour).Replace($"\"name\": \"{land.Towns[1].Name}\"", $"\"name\": \"{theirs}\"", StringComparison.Ordinal));
            page.Refresh();
            Settle();
        }

        Both("Mine.", "Theirs");
        Assert.NotNull(page.WhyNoChange);
        Assert.False(page.View!.CanChange);
        shell.Save();
        Assert.Contains("Theirs", File.ReadAllText(world), StringComparison.Ordinal);
        Button(page, "Read the files again").RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Avalonia.Controls.Button.ClickEvent));
        Settle();
        Assert.Null(page.WhyNoChange);
        Assert.Equal("Theirs", page.Map!.Spots[1].Name);
        Assert.Null(page.Map.Spots[0].Json["description"]);

        Both("Mine again.", "Others");
        Button(page, "Keep mine").RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Avalonia.Controls.Button.ClickEvent));
        Settle();
        Assert.True(page.View!.CanChange);
        shell.Save();
        Assert.Contains("Mine again.", File.ReadAllText(world), StringComparison.Ordinal);
        Assert.DoesNotContain("Others", File.ReadAllText(world), StringComparison.Ordinal);
    });

    /// <summary>What is held is known by its number alone: an Undo, or a file changed outside, lets go of it.</summary>
    [Fact]
    public Task AnUndoOrAChangedFileLetsGoOfWhatIsHeld() => OnNewMod("dl-map-let-go", async (shell, window, author) =>
    {
        var land = MadeUpLand.Of(120, 220, 6, 12);
        var page = await BringIn(shell, land.Write(Path.Combine(author, "northland"), land.World(homeCity: Harbour)));
        var view = page.View!;
        var free = Free(page, "mine");
        view.Focus();
        // a mine put down, taken in hand, and undone
        page.Begin("mine");
        view.Look(free[0]);
        Press(window, Key.Enter);
        view.Focus();
        Press(window, Key.M);
        Assert.NotNull(view.Held);
        shell.Undo();
        Settle();
        Assert.Null(page.View!.Held);
        page.View.Focus();
        Press(window, Key.Down);
        Press(window, Key.Enter);
        Assert.Equal(12, page.Map!.Spots.Count(s => !s.IsTown));

        // the first place goes out of the file while the second is held: the third does not move in its stead
        shell.Save();
        var places = page.Map.Spots.Where(s => !s.IsTown).ToList();
        page.Choose(places[1].Number, centre: false);
        page.Hold(MapHoldKind.Spot);
        var world = Path.Combine(shell.Project!.Folder, "world", "northland", "world.json");
        File.WriteAllText(world, WorldText.Remove(File.ReadAllText(world), "places", 0).Text);
        page.Refresh();
        Settle();
        Assert.Null(page.View!.Held);
        // nor when the file changes in the moment of putting it down
        places = [.. page.Map!.Spots.Where(s => !s.IsTown)];
        page.Choose(places[1].Number, centre: false);
        page.Hold(MapHoldKind.Spot);
        File.WriteAllText(world, WorldText.Remove(File.ReadAllText(world), "places", 0).Text);
        page.View.Look(free.First(f => page.View.CannotStand is null || f != page.View.Looked));
        Press(window, Key.Enter);
        Assert.Contains("changed in another program", shell.StatusText, StringComparison.Ordinal);
        Assert.Equal(places.Skip(1).Select(p => (p.Name, p.At)), page.Map!.Spots.Where(s => !s.IsTown).Select(s => (s.Name, s.At)));
    });

    /// <summary>A word still being typed is in the file after Ctrl+S, and is asked about before the window closes.</summary>
    [Fact]
    public Task ASaveKeepsTheWordBeingTyped() => OnNewMod("dl-map-typed-save", async (shell, window, author) =>
    {
        var land = MadeUpLand.Of(120, 220, 6, 12);
        var page = await BringIn(shell, land.Write(Path.Combine(author, "northland"), land.World(homeCity: Harbour)));
        shell.Save();
        Assert.False(shell.HasUnsavedChanges());
        var world = Path.Combine(shell.Project!.Folder, "world", "northland", "world.json");
        void Typed(string name)
        {
            page.Choose(1, centre: false);
            Settle();
            var box = Named<TextBox>(page, "Name");
            box.Focus();
            box.SelectAll();
            window.KeyTextInput(name);
        }

        Typed("Upper Mill");
        shell.Save();
        Assert.Contains("\"Upper Mill\"", File.ReadAllText(world), StringComparison.Ordinal);
        Assert.Contains("world/northland/world.json", shell.StatusText, StringComparison.Ordinal);
        Typed("Lower Mill");
        Assert.True(shell.HasUnsavedChanges());
        Typed("Middle Mill");
        shell.Check();
        Assert.Contains("\"Middle Mill\"", File.ReadAllText(world), StringComparison.Ordinal);
    });

    /// <summary>Whatever is done while a name is still being typed, the name is kept first, of the town it was typed for.</summary>
    [Fact]
    public Task AWordBeingTypedStaysWithItsTown() => OnNewMod("dl-map-typed-stays", async (shell, window, author) =>
    {
        var land = MadeUpLand.Of(120, 220, 6, 12);
        var page = await BringIn(shell, land.Write(Path.Combine(author, "northland"), land.World(homeCity: Harbour)));
        shell.Save();
        string NameOf(int town) => page.Map!.Spot(town)!.Name;
        var (first, second) = (NameOf(0), NameOf(1));
        void Typed(string name)
        {
            page.Choose(1, centre: false);
            Settle();
            var box = Named<TextBox>(page, "Name");
            box.Focus();
            box.SelectAll();
            window.KeyTextInput(name);
        }

        // another town chosen, on the map's own panel, and by a problem clicked
        Typed("Upper Mill");
        page.Choose(0, centre: false);
        Settle();
        Assert.Equal((first, "Upper Mill"), (NameOf(0), NameOf(1)));
        Typed("Lower Mill");
        page.GoTo(page.Map!.Id, 0, null);
        Settle();
        Assert.Equal((first, "Lower Mill"), (NameOf(0), NameOf(1)));
        // Undo takes back the words, and the panel shows the name before; Redo brings them again
        Typed("Middle Mill");
        shell.Undo();
        Settle();
        Assert.Equal(("Lower Mill", "Lower Mill"), (NameOf(1), Named<TextBox>(page, "Name").Text));
        shell.Redo();
        Settle();
        Assert.Equal("Middle Mill", NameOf(1));
        // a change of the same town, of the story, another page of the Workshop
        Typed("Old Mill");
        Assert.Null(page.Edit(m => MapEdits.Set(m, 1, "size", JsonValue.Create(7), "Size")));
        Settle();
        Assert.Equal("Old Mill", NameOf(1));
        Typed("New Mill");
        Assert.Null(shell.Project!.EditStory(s => StoryWays.NewStateValue(s, "visits", "counter", false)));
        Settle();
        Assert.Equal("New Mill", NameOf(1));
        Typed("Last Mill");
        shell.Show(ShellPart.StateKey);
        Settle();
        Assert.Equal("Last Mill", shell.Project.Maps[0].Spot(1)!.Name);
        // every name goes back in turn, the towns first of all as the map came
        while (shell.Project.Maps[0].Spot(1)!.Name != second)
        {
            Assert.NotNull(shell.Project.UndoLabel);
            shell.Undo();
        }
        Assert.Equal(first, shell.Project.Maps[0].Spot(0)!.Name);
        Assert.Equal(second, shell.Project.Maps[0].Spot(1)!.Name);
    });

    [Fact]
    public Task OfTwoTownsWithOneCodeThePanelAsksWhichIsMeant() => OnNewMod("dl-map-twins", async (shell, window, author) =>
    {
        var land = MadeUpLand.Of(120, 220, 6, 12);
        var page = await BringIn(shell, land.Write(Path.Combine(author, "northland"), land.World(homeCity: Harbour)));
        var (one, two) = Enumerable.Range(0, 6).SelectMany(a => Enumerable.Range(0, 6).Select(b => (a, b))).First(p => p.a != p.b && MapsPage.Sailing(page.Map!, p.a, p.b) == (false, false));
        Assert.Null(page.Edit(m => MapEdits.Ships(m, one, two, there: true, back: true)));
        shell.Save();
        var third = Enumerable.Range(0, 6).First(n => n != one && n != two);
        var world = Path.Combine(shell.Project!.Folder, "world", "northland", "world.json");
        File.WriteAllText(world, File.ReadAllText(world).Replace($"\"id\": \"{land.Towns[third].Id}\"", $"\"id\": \"{land.Towns[two].Id}\"", StringComparison.Ordinal));
        page.Refresh();
        page.Choose(third, centre: false);
        Settle();
        var form = (StackPanel)((Flyout)Button(page, "Change the code…").Flyout!).Content!;
        var which = form.GetLogicalDescendants().OfType<ComboBox>().Single();
        Assert.Equal(2, which.ItemCount);
        which.SelectedIndex = 1;
        form.GetLogicalDescendants().OfType<TextBox>().Single().Text = "quite-new";
        form.Children.OfType<Button>().Single().RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Avalonia.Controls.Button.ClickEvent));
        Settle();
        Assert.Equal(("quite-new", land.Towns[two].Id), (page.Map!.Spots[third].Id, page.Map.Spots[two].Id));
        Assert.Contains(land.Towns[two].Id, MapEdits.DocksOf(page.Map.Spots[one]));
    });

    /// <summary>The line under the map is as wide as the page and shows all its words, and names the square of a problem clicked.</summary>
    [Theory]
    [InlineData(1280)]
    [InlineData(900)]
    public Task TheLineUnderTheMapSaysAllAndNamesWhatWasClicked(int width) => OnNewMod($"dl-map-line-{width}", async (shell, window, author) =>
    {
        var land = MadeUpLand.Of(120, 220, 12, 30);
        var page = await BringIn(shell, land.Write(Path.Combine(author, "northland"), land.World(homeCity: Harbour)));
        page.View!.Look((3, 3));
        shell.Records.Focus();
        page.GoTo("northland", 2, null);
        Settle();
        Assert.Equal(page.Map!.Spots[2].At, page.View!.Looked);
        Assert.Contains(land.Towns[2].Name, page.LookedWords, StringComparison.Ordinal);
        page.GoTo("northland", null, (50, 60));
        Settle();
        Assert.Contains(MapWords.Square((50, 60)), page.LookedWords, StringComparison.Ordinal);

        // the longest words there are: something held that cannot stand where it is
        page.Choose(2, centre: false);
        page.Hold(MapHoldKind.Gate);
        page.View.Look((3, 3));
        Settle();
        var line = page.GetVisualDescendants().OfType<TextBlock>().First(t => t.Text == page.LookedWords && t.IsEffectivelyVisible);
        Assert.Equal(Avalonia.Media.TextTrimming.None, line.TextTrimming);
        Assert.True(line.TextLayout.Height <= line.Bounds.Height + 1 && line.TextLayout.WidthIncludingTrailingWhitespace <= line.Bounds.Width + 1, page.LookedWords);
        Assert.True(line.TranslatePoint(new Point(0, line.Bounds.Height), window)!.Value.Y <= window.ClientSize.Height);
        Assert.InRange(line.TextLayout.TextLines.Count, 1, 2);
    }, width: width);

    [Fact]
    public Task TheGateIsTakenByItsSign() => OnNewMod("dl-map-gate-sign", async (shell, window, author) =>
    {
        var land = MadeUpLand.Of(120, 220, 6, 12);
        var page = await BringIn(shell, land.Write(Path.Combine(author, "northland"), land.World(homeCity: Harbour)));
        page.Choose(1, centre: true);
        Settle();
        var town = page.Chosen!;
        var sign = page.View!.GateSign!.Value;
        // clear of the town's ring
        Assert.True(((Vector)(sign - page.View.PointOf(town.At!.Value.Column, town.At.Value.Row))).Length >= 28);
        var at = page.View.TranslatePoint(sign, window)!.Value;
        window.MouseMove(at);
        window.MouseDown(at, MouseButton.Left);
        window.MouseMove(at + new Vector(12, 12));
        Assert.Equal(MapHoldKind.Gate, page.View.Held?.What);
        Press(window, Key.Escape);
        window.MouseUp(at, MouseButton.Left);
        Settle();
        Assert.Equal(town.Exit, page.Chosen!.Exit);
        page.View.Look((3, 3));
        Button(page, "Show the gate").RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Avalonia.Controls.Button.ClickEvent));
        Assert.Equal(town.Exit, page.View.Looked);
    });

    /// <summary>On a map as large and as full as the game's own, a change is done before the hand has noticed it.</summary>
    [Fact]
    public Task AFullMapIsChangedAtOnce() => OnNewMod("dl-map-fast", async (shell, window, author) =>
    {
        var land = MadeUpLand.Of(327, 931, Location.CityCount, Location.GameCount - Location.CityCount);
        var page = await BringIn(shell, land.Write(Path.Combine(author, "northland"), land.World(homeCity: Harbour)));
        var place = page.Map!.Spots.Last();
        page.Choose(place.Number, centre: true);
        Settle();
        page.Hold(MapHoldKind.Spot);
        var free = Free(page, place.Kind);
        var clock = System.Diagnostics.Stopwatch.StartNew();
        foreach (var square in free.Take(50))
        {
            page.View!.Look(square);
        }
        var looks = clock.ElapsedMilliseconds;
        clock.Restart();
        foreach (var square in free.Take(4))
        {
            Assert.Null(page.Edit(m => MapEdits.Move(m, place.Number, square)));
            Settle();
        }
        var moves = clock.ElapsedMilliseconds / 4;
        // (generous: a busy machine must not fail it; measured alone it is a small part of this)
        Assert.True(looks < 3000 && moves < 1500, $"50 squares looked at: {looks} ms; one move: {moves} ms");
    });
}
