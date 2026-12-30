using System.Text.Json.Nodes;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.LogicalTree;
using Avalonia.VisualTree;
using Darklands.Content;
using Darklands.Core.World;
using Darklands.Simulation;
using Darklands.Simulation.Mods;
using Darklands.Workshop.CardEditor;
using Darklands.Workshop.MapPicker;
using Darklands.Workshop.Maps;
using Darklands.Workshop.RecordsPage;
using Darklands.Workshop.Shell;
using Darklands.Workshop.Text;
using static Darklands.Workshop.Tests.MapsPageTests;
using Location = Darklands.Core.World.Location;

namespace Darklands.Workshop.Tests;

/// <summary>
/// The page of maps does an author's mod no harm: what is typed into mod.json by hand stays, the mod is right at every moment of bringing a map
/// in, also when a copy fails; and what is chosen can be seen and reached. The lands are made up for the tests.
/// </summary>
[Collection(WorkshopWindowTests.Collection)]
public sealed class MapsPageSafetyTests
{
    private static string Manifest(ModShell shell) => Path.Combine(shell.Project!.Folder, "mod.json");

    private static JsonObject ReadManifest(ModShell shell) => (JsonObject)KeptJson.Parse(File.ReadAllText(Manifest(shell)))!;

    // a change to mod.json made in a text editor, comments and all
    private static void ByHand(ModShell shell, string old, string now)
    {
        var text = File.ReadAllText(Manifest(shell));
        Assert.Contains(old, text, StringComparison.Ordinal);
        File.WriteAllText(Manifest(shell), text.Replace(old, now, StringComparison.Ordinal));
    }

    [Fact]
    public Task WhatIsTypedIntoModJsonByHandStays() => OnNewMod("dl-map-hand", async (shell, window, author) =>
    {
        var land = MadeUpLand.Of(120, 220, 6, 12);
        var file = land.Write(Path.Combine(author, "northland"), land.World(homeCity: Harbour));
        var page = await BringIn(shell, file);
        shell.Save();
        const string Typed = "\"northland\": {\n      // only in the first town\n      \"newGame\": \"TOWN\", \"gameQuests\": { \"dragons\": false }\n    }";
        var typed = Typed.Replace("TOWN", land.Towns[0].Id, StringComparison.Ordinal);
        ByHand(shell, "\"northland\": {}", typed);

        // seen on coming back, without a change to save
        page.Refresh();
        await Walked(page);
        Assert.Equal(land.Towns[0].Id, page.Project.MapEntry("northland")!["newGame"]!.GetValue<string>());
        Assert.False(page.Project.Dirty);
        Assert.Contains(page.GetLogicalDescendants().OfType<ComboBox>(), c => c.SelectedItem is string chosen && chosen == $"in {land.Towns[0].Name}");

        // a Save that writes something else keeps it, also when the page was not looked at before; the comment too
        ByHand(shell, "\"dragons\": false", "\"mines\": false");
        shell.Records.AddNewPlace("Old Mill", "village");
        shell.Save();
        Assert.Contains(typed.Replace("dragons", "mines", StringComparison.Ordinal), File.ReadAllText(Manifest(shell)), StringComparison.Ordinal);
        Assert.NotNull(ReadManifest(shell)["places"]);

        // an Undo does not take it away, neither one of another change nor that of the bringing in: the map holds words of another hand
        // now, so there is nothing left that Undo could take back, and the next Save keeps them
        shell.Undo();
        shell.Save();
        Assert.Contains("\"mines\": false", File.ReadAllText(Manifest(shell)), StringComparison.Ordinal);
        Assert.Null(page.Project.UndoLabel);
        shell.Undo();
        Assert.Equal(["northland"], page.Project.MapIds);
        Assert.False(page.Project.MapEntry("northland")!["gameQuests"]!["mines"]!.GetValue<bool>());

        // a map changed here and another word by hand: both stay
        ByHand(shell, "\"mines\"", "\"errands\"");
        Assert.Null(page.Project.NameMap("southland", "The Southland", JsonValue.Create(true)));
        shell.Save();
        var maps = (JsonObject)ReadManifest(shell)["maps"]!;
        Assert.Equal(["northland", "southland"], maps.Select(m => m.Key));
        Assert.False(maps["northland"]!["gameQuests"]!["errands"]!.GetValue<bool>());
    });

    [Fact]
    public Task MapsTypedIntoAModThatHadNoneStay() => OnNewMod("dl-map-hand-new", (shell, _, _) =>
    {
        ByHand(shell, "\"kinds\"", "\"maps\": { \"northland\": { \"newGame\": true } },\n  \"kinds\"");
        shell.Records.AddNewPlace("Old Mill", "village");
        shell.Save();
        Assert.True(ReadManifest(shell)["maps"]!["northland"]!["newGame"]!.GetValue<bool>());
        shell.Show(ShellPart.MapsKey);
        Assert.Equal(["northland"], shell.Project!.MapIds);
        // and taken out by hand, they stay out
        ByHand(shell, "\"maps\": { \"northland\": { \"newGame\": true } },\n  ", "");
        shell.Undo();
        shell.Save();
        Assert.False(ReadManifest(shell).ContainsKey("maps"));
        return Task.CompletedTask;
    });

    [Fact]
    public Task TheGameTakesTheModAtEveryMomentOfBringingAMapIn() => OnNewMod("dl-map-moments", async (shell, _, author) =>
    {
        // the mod has something of its own, so that the game plays it without the map too
        shell.Records.AddNewPlace("Old Mill", "village");
        shell.Save();
        void Right() => Assert.Empty(ModFolder.From(ModFolders.Read(shell.Project!.Folder)).Problems);
        Right();
        var land = MadeUpLand.Of(120, 220, 6, 12);
        await BringIn(shell, land.Write(Path.Combine(author, "northland"), land.World(homeCity: Harbour)));
        Right();
        shell.Undo();
        Right();
        Assert.False(shell.Project!.Dirty);
        shell.Redo();
        shell.Save();
        Right();
        shell.Undo();
        Right();
        shell.Save();
        Right();
    });

    [Fact]
    public Task ACopyThatFailsLeavesNothingBehind() => OnNewMod("dl-map-fail", async (shell, _, author) =>
    {
        var land = MadeUpLand.Of(60, 120, 3, 6);
        var folder = Path.Combine(author, "northland");
        var file = land.Write(folder, land.World(homeCity: Harbour));
        // the first file copied can only be read, the second is held by another program
        File.SetAttributes(file, FileAttributes.ReadOnly);
        var manifest = File.ReadAllBytes(Manifest(shell));
        var project = shell.Project!;
        var source = MapSource.Of(project, file);
        using (File.Open(Path.Combine(folder, "land.txt"), FileMode.Open, FileAccess.Read, FileShare.None))
        {
            var why = source.Bring(project, "northland", null);
            Assert.StartsWith("The map was not brought in, and the mod is as it was: land.txt cannot be read or copied just now.", why, StringComparison.Ordinal);
        }
        Assert.False(Directory.Exists(Path.Combine(project.Folder, "world")));
        Assert.Equal(manifest, File.ReadAllBytes(Manifest(shell)));
        Assert.Empty(project.MapIds);

        // the same map comes in once the file is free, and the copy can be written to
        await BringIn(shell, file);
        var copy = Path.Combine(project.Folder, "world", "northland", "world.json");
        Assert.Equal(File.ReadAllBytes(file), File.ReadAllBytes(copy));
        Assert.False(File.GetAttributes(copy).HasFlag(FileAttributes.ReadOnly));
        Assert.Equal(["northland"], Directory.GetDirectories(Path.Combine(project.Folder, "world")).Select(d => Path.GetFileName(d)!));
        File.SetAttributes(file, FileAttributes.Normal);
    });

    [Fact]
    public Task AMapWhoseBringingInWasUndoneIsAlwaysOffered() => OnNewMod("dl-map-again", async (shell, _, author) =>
    {
        var land = MadeUpLand.Of(60, 120, 3, 6);
        await BringIn(shell, land.Write(Path.Combine(author, "northland"), land.World(homeCity: Harbour)));
        var south = land.Write(Path.Combine(author, "southland"), land.World(id: "southland", name: "The Southland").Replace("\"number\": 1", "\"number\": 2", StringComparison.Ordinal));
        var page = await BringIn(shell, south);
        shell.Undo();
        // (its author has worked on the copy)
        var copy = Path.Combine(shell.Project!.Folder, "world", "southland", "land.txt");
        File.AppendAllText(copy, "\n");
        var edited = File.ReadAllBytes(copy);
        Assert.Equal("northland", page.Map!.Id);
        Button Use() => page.GetLogicalDescendants().OfType<Button>().Single(b => b.Content is TextBlock { Text: "Use it" });
        Assert.NotNull(Use());

        // brought in again from its first place, it is refused with the way to go, and without a word of taking anything away
        page.BringIn(south);
        Assert.Contains("Use it", page.BringingIn!.Why, StringComparison.Ordinal);
        Assert.DoesNotContain("Take that away", page.BringingIn.Why, StringComparison.Ordinal);
        page.GoTo("northland", null, null);

        Use().RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
        page.BringingIn!.Bring();
        await Walked(page);
        Assert.Equal("southland", page.Map!.Id);
        Assert.Equal(edited, File.ReadAllBytes(copy));
        Assert.DoesNotContain(page.GetLogicalDescendants().OfType<Button>(), b => b.Content is TextBlock { Text: "Use it" });
    });

    [Fact]
    public Task OnANarrowWindowEveryMarkChosenIsBesideThePanel() => OnNewMod("dl-map-beside", async (shell, window, author) =>
    {
        var land = MadeUpLand.Of(160, 460, 26, 74, seed: 11);
        var page = await BringIn(shell, land.Write(Path.Combine(author, "northland"), land.World(homeCity: Harbour)));
        var view = page.View!;
        Assert.True(page.IsNarrow);
        foreach (var whole in new[] { true, false })
        {
            foreach (var spot in page.Map!.Spots)
            {
                page.ClosePanel();
                view.ShowWhole();
                if (!whole)
                {
                    view.Centre(80, 230, 1);
                }
                page.Choose(spot.Number, centre: false);
                var at = view.PointOf(spot.At!.Value.Column, spot.At.Value.Row);
                Assert.True(at.X >= 0 && at.X <= view.Bounds.Width - 340 && at.Y >= 0 && at.Y <= view.Bounds.Height, $"{spot.Name} is at {at}");
            }
        }
        // without the panel the whole map stands in the middle again
        page.ClosePanel();
        view.ShowWhole();
        var (left, right) = (view.PointOf(0, 230).X, view.Bounds.Width - view.PointOf(159, 230).X);
        Assert.InRange(left - right, -12, 12);
    }, width: 900);

    [Fact]
    public Task AProblemClickedClosesTheFormAndShowsItsPlace() => OnNewMod("dl-map-goto", async (shell, _, author) =>
    {
        var land = MadeUpLand.Of(120, 220, 12, 30);
        var third = land.Towns[2];
        var file = land.Write(Path.Combine(author, "northland"),
            land.World(homeCity: Harbour).Replace($"\"x\": {third.Column}, \"y\": {third.Row},", "\"x\": 1, \"y\": 1,", StringComparison.Ordinal));
        var page = await BringIn(shell, file);
        shell.Check();
        page.BringIn(file);
        Assert.Same(page.BringingIn, page.Content);
        shell.GoToProblem(shell.ProblemsPanel.Problems.First(p => p.Place?.Record == 2));
        Settle();
        Assert.Null(page.BringingIn);
        Assert.Contains(page.View!, page.GetVisualDescendants());
        Assert.Equal(third.Name, page.Chosen!.Name);
    });

    [Fact]
    public Task TheKeyboardReachesThePanelAndTIsOnlyTheMaps() => OnNewMod("dl-map-keys", async (shell, window, author) =>
    {
        var land = MadeUpLand.Of(120, 220, 12, 30);
        var page = await BringIn(shell, land.Write(Path.Combine(author, "northland"), land.World(homeCity: Harbour)));
        var stand = RecordsTry.StartProcessForTests;
        var started = 0;
        RecordsTry.StartProcessForTests = _ => ++started > 0;
        try
        {
            void Press(Key key, PhysicalKey physical)
            {
                window.KeyPress(key, RawInputModifiers.None, physical, null);
                Settle();
            }
            page.View!.Focus();
            Press(Key.Tab, PhysicalKey.Tab);
            Assert.Equal(0, page.Chosen!.Number);
            Press(Key.Enter, PhysicalKey.Enter);
            var focused = Assert.IsAssignableFrom<Visual>(window.FocusManager!.GetFocusedElement());
            Assert.True(page.FindDescendantOfType<ScrollViewer>() is not null && !page.View.IsFocused && focused.FindAncestorOfType<ScrollViewer>() is not null);
            Assert.Equal(0, page.Chosen!.Number);
            // it stays there when the panel is drawn again, and T in it starts nothing
            Press(Key.T, PhysicalKey.T);
            Assert.Equal(0, started);
            Press(Key.Escape, PhysicalKey.Escape);
            Assert.Null(page.Chosen);
            Assert.True(page.View.IsFocused);

            Press(Key.Tab, PhysicalKey.Tab);
            page.Find!.Focus();
            Press(Key.T, PhysicalKey.T);
            Assert.Equal(0, started);
            page.View.Focus();
            Press(Key.T, PhysicalKey.T);
            Assert.Equal(1, started);
        }
        finally
        {
            RecordsTry.StartProcessForTests = stand;
        }
    });

    [Fact]
    public Task WhatIsWrongWithAMapIsAlwaysSaid() => OnNewMod("dl-map-words", async (shell, _, author) =>
    {
        var land = MadeUpLand.Of(120, 220, 12, 30);
        var page = await BringIn(shell, land.Write(Path.Combine(author, "northland"), land.World(homeCity: Harbour)));
        shell.Save();
        Assert.StartsWith("Saved: mod.json in ", shell.StatusText, StringComparison.Ordinal);

        // a map that is no object in mod.json: its line is on the page that will not try it
        ByHand(shell, "\"northland\": {}", "\"northland\": true");
        page.Refresh();
        await Walked(page);
        Assert.Contains("mistakes", page.TryWhyNot, StringComparison.Ordinal);
        Assert.Contains(page.Findings, f => f.IsProblem && f.Words.Contains("must be an object", StringComparison.Ordinal));
        ByHand(shell, "\"northland\": true", "\"northland\": {}");

        // one place in the sea leaves the warnings about the others where they were
        var world = Path.Combine(shell.Project!.Folder, "world", "northland", "world.json");
        var place = land.Places[3];
        var (first, second) = (land.Places[0], land.Places[1]);
        var crowded = land.World(homeCity: Harbour).Replace($"\"x\": {second.Column}, \"y\": {second.Row} ", $"\"x\": {first.Column}, \"y\": {first.Row} ", StringComparison.Ordinal);
        File.WriteAllText(world, crowded);
        page.Refresh();
        await Walked(page);
        var warned = page.Findings.Where(f => !f.IsProblem && f.Place is not null && !f.Words.Contains(place.Name, StringComparison.Ordinal)).ToList();
        Assert.NotEmpty(warned);
        File.WriteAllText(world, crowded.Replace($"\"x\": {place.Column}, \"y\": {place.Row} ", "\"x\": 1, \"y\": 9 ", StringComparison.Ordinal));
        page.Refresh();
        await Walked(page);
        Assert.Contains(page.Findings, f => f.IsProblem && f.Place == Location.CityCount + 3);
        Assert.Equal(warned, page.Findings.Where(f => !f.IsProblem && f.Place is not null));

        // half a letter: its line, and the land is shown all the same
        File.WriteAllText(world, land.World(homeCity: Harbour).Replace($"\"name\": \"{land.Towns[1].Name}\"", "\"name\": \"Sea\\ud83dham\"", StringComparison.Ordinal));
        page.Refresh();
        await Walked(page);
        Assert.NotNull(page.View);
        Assert.Contains(page.Findings, f => f.IsProblem && f.Words.Contains("\"\\ud83d\" is only half of a letter", StringComparison.Ordinal));

        // a word written twice, in the file itself or in one of its towns: said, and the land is shown all the same
        foreach (var (once, twice) in new[] { ("\"map\": ", "\"map\": \"sea.txt\", \"map\": "), ($"\"name\": \"{land.Towns[1].Name}\"", $"\"name\": \"Seaham\", \"name\": \"{land.Towns[1].Name}\"") })
        {
            var written = land.World(homeCity: Harbour);
            Assert.Contains(once, written, StringComparison.Ordinal);
            File.WriteAllText(world, written.Replace(once, twice, StringComparison.Ordinal));
            page.Refresh();
            await Walked(page);
            Assert.NotNull(page.View);
            Assert.Contains(page.Findings, f => f.Words.StartsWith($"world.json has {once[..once.IndexOf(':', StringComparison.Ordinal)]} twice in \"", StringComparison.Ordinal));
        }

        // no town that can be read: a square is told by its ground alone
        Assert.DoesNotContain("days", SpotWords.Of(page.Map!.Ground!, page.Map.Places, 30, 60), StringComparison.Ordinal);
    });

    [Fact]
    public Task AnUnsavedCardMaySailToTheMap() => OnNewMod("dl-map-sail", async (shell, _, author) =>
    {
        var land = MadeUpLand.Of(120, 220, 12, 30);
        var page = await BringIn(shell, land.Write(Path.Combine(author, "northland"), land.World()));
        var project = shell.Project!;
        shell.Undo();
        Assert.Null(project.NameMap("northland", "The Northland", null));
        page.Refresh();
        await Walked(page);
        Assert.Contains(page.Findings, f => f.IsProblem && f.Words.Contains("nobody can come here", StringComparison.Ordinal));
        const string Voyage = """
            { "number": 900, "savesAs": 12, "picture": "xms107", "pages": [ { "id": "start", "text": "A ship lies here.",
              "options": [ { "text": "Go aboard.", "do": { "sail": "northland", "to": "TOWN" }, "otherwise": 12 } ] } ] }
            """;
        Assert.Null(project.AddCard((JsonObject)KeptJson.Parse(Voyage.Replace("TOWN", land.Towns[0].Id, StringComparison.Ordinal))!, "A voyage"));
        Assert.NotEmpty(project.MapStory.Cards);
        page.Refresh();
        await Walked(page);
        Assert.DoesNotContain(page.Findings, f => f.Words.Contains("nobody can come here", StringComparison.Ordinal));
    });
}
