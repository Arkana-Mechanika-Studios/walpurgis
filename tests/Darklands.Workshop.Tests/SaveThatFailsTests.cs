using System.Text.Json.Nodes;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.VisualTree;
using Darklands.Content;
using Darklands.Workshop.CardEditor;
using Darklands.Workshop.Maps;
using Darklands.Workshop.RecordsPage;
using Darklands.Workshop.Shell;
using static Darklands.Workshop.Tests.MapEditsTests;

namespace Darklands.Workshop.Tests;

/// <summary>
/// A Save that ends halfway, as one of the mod's files is open in another program: what is on the disk counts, also for an Undo; nothing is
/// written over unasked; and neither Pack nor Try nor Check goes on as if all were saved. The lands are made up for the tests.
/// </summary>
public sealed class SaveThatFailsTests
{
    private const string World = "world.json", TheLand = "land.txt";

    // a file that others may read and nobody may write
    private static FileStream Hold(string path) => File.Open(path, FileMode.Open, FileAccess.Read, FileShare.Read);

    private static string Manifest(RecordsProject project) => Path.Combine(project.Folder, "mod.json");

    // Seaham gets another code, which mod.json's "newGame" follows: the map's files and mod.json both change
    private static void AnotherCode(RecordsProject project)
    {
        Assert.Null(project.SetNewGame("northland", JsonValue.Create("seaham")));
        project.Save();
        Done(project, m => MapEdits.ChangeId(m, 0, "seaport", project.NamesOnMap(m.Id, "seaham"), project.Story));
        Assert.Equal("seaport", project.MapEntry("northland")!["newGame"]!.GetValue<string>());
    }

    [Fact]
    public Task AnUndoAfterASaveThatEndedAtModJsonHasSomethingToSave() => OnMod("dl-half-manifest", (project, folder) =>
    {
        AnotherCode(project);
        var before = File.ReadAllBytes(Manifest(project));
        using (Hold(Manifest(project)))
        {
            Assert.Throws<IOException>(project.Save);
        }
        // the map is on the disk already
        Assert.Contains("seaport", File.ReadAllText(Path.Combine(folder, World)), StringComparison.Ordinal);
        Assert.True(project.Dirty);
        project.Undo();
        Assert.True(project.Dirty);
        Assert.NotEqual(0, project.UnsavedChanges);
        project.Save();
        Assert.False(project.Dirty);
        Assert.DoesNotContain("seaport", File.ReadAllText(Path.Combine(folder, World)), StringComparison.Ordinal);
        Assert.Equal(before, File.ReadAllBytes(Manifest(project)));
        Assert.Empty(project.MapsChangedElsewhere);
    });

    [Fact]
    public Task AnUndoAfterASaveThatEndedAtTheLayoutWritesModJsonToo() => OnMod("dl-half-layout", (project, folder) =>
    {
        // (a code given up is written into the layout's file, which has to be there to be held)
        var layout = Path.Combine(project.Folder, EditorLayout.FileName);
        File.WriteAllText(layout, "{}");
        AnotherCode(project);
        using (Hold(layout))
        {
            Assert.Throws<IOException>(project.Save);
        }
        Assert.Contains("seaport", File.ReadAllText(Manifest(project)), StringComparison.Ordinal);
        Assert.True(project.Dirty);
        // the Workshop's own words in mod.json are not taken for another program's
        Assert.False(project.FilesChanged);
        project.Undo();
        project.Save();
        Assert.Empty(project.AskedAbout);
        Assert.False(project.Dirty);
        Assert.DoesNotContain("seaport", File.ReadAllText(Manifest(project)), StringComparison.Ordinal);
        Assert.DoesNotContain("seaport", File.ReadAllText(Path.Combine(folder, World)), StringComparison.Ordinal);
        Assert.Contains("seaham", File.ReadAllText(Manifest(project)), StringComparison.Ordinal);
    });

    [Fact]
    public Task ALandMadeTooLargeElsewhereIsAskedAbout() => OnMod("dl-half-large", (project, folder) =>
    {
        var file = Path.Combine(folder, TheLand);
        var large = File.ReadAllText(file) + new string('\n', (int)ModLimits.MaxTextFileBytes);
        Done(project, m => MapEdits.Move(m, 0, (24, 60)));
        File.WriteAllText(file, large);
        Assert.Contains("choose which to keep", Assert.Throws<InvalidDataException>(project.Save).Message, StringComparison.Ordinal);
        Assert.Equal(large.Length, new FileInfo(file).Length);
        Assert.Equal(["northland"], project.MapsChangedElsewhere);
        Assert.Empty(project.MapsNotRead);
        Assert.Contains("land.txt is larger than", project.NeverReadElsewhere("northland"), StringComparison.Ordinal);
        project.SettleMap("northland", mine: true);
        project.Save();
        Assert.True(new FileInfo(file).Length < large.Length);

        // nothing changed here: it is shown as it is, and once it was mended nothing is left of it
        var whole = File.ReadAllText(file);
        File.WriteAllText(file, large);
        Assert.Null(MapOf(project).Land);
        File.WriteAllText(file, whole);
        File.SetLastWriteTimeUtc(file, DateTime.UtcNow.AddSeconds(5));
        Assert.NotNull(MapOf(project).Land);
        Assert.False(project.Dirty);
    });

    [Fact]
    public Task AFileThatCannotBeReadJustNowIsNotWrittenOver() => OnMod("dl-half-open", (project, folder) =>
    {
        var file = Path.Combine(folder, TheLand);
        Done(project, m => MapEdits.Move(m, 0, (24, 60)));
        File.SetLastWriteTimeUtc(file, DateTime.UtcNow.AddSeconds(5));
        using (File.Open(file, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
        {
            Assert.Contains("nothing is written over it", Assert.Throws<IOException>(project.Save).Message, StringComparison.Ordinal);
        }
        project.Save();
        Assert.False(project.Dirty);
    });

    [Fact]
    public Task AFirstFileThatCannotBePutBackIsNoChangeOfAnotherProgram() => OnMod("dl-half-stuck", (project, folder) =>
    {
        var (world, land) = Bytes(folder);
        Done(project, m => MapEdits.Move(m, 0, (24, 60)));
        FileStream? reader = null;
        // another program opens world.json as soon as it was written, and has land.txt open already
        project.MapFileWritten = path => reader ??= Hold(path);
        using (Hold(Path.Combine(folder, TheLand)))
        {
            Assert.Contains("save again", Assert.Throws<IOException>(project.Save).Message, StringComparison.Ordinal);
        }
        reader!.Dispose();
        project.MapFileWritten = null;
        Assert.NotEqual(world, Bytes(folder).World);
        Assert.Equal(land, Bytes(folder).Land);
        Assert.True(project.Dirty);
        // an Undo writes the old world.json again, a Redo and a Save the new land
        project.Undo();
        project.Save();
        Assert.Equal(world, Bytes(folder).World);
        Assert.Equal(land, Bytes(folder).Land);
        project.Redo();
        project.Save();
        Assert.Empty(project.MapsChangedElsewhere);
        Assert.NotEqual(land, Bytes(folder).Land);
    });

    [Fact]
    public Task EachChangeOnAMapIsCounted() => OnMod("dl-half-count", (project, _) =>
    {
        Done(project, m => MapEdits.Move(m, 0, (24, 60)));
        Assert.Equal(1, project.UnsavedChanges);
        Done(project, m => MapEdits.Ships(m, 0, 2, there: true, back: true));
        Assert.Equal(3, project.UnsavedChanges);
        Done(project, m => MapEdits.HomeShips(m, 1, 5, "Lands", sail: true));
        Assert.Equal(4, project.UnsavedChanges);
        project.Save();
        Assert.Equal(0, project.UnsavedChanges);
    });

    [Fact]
    public Task WhatALaterWorkshopKeepsBesideTheModStays() => OnMod("dl-half-later", (project, _) =>
    {
        var layout = Path.Combine(project.Folder, EditorLayout.FileName);
        File.WriteAllText(layout, "{ \"cards\": {}, \"maps\": { \"northland\": { \"zoom\": 3 } } }");
        var again = RecordsProject.Open(project.Folder, project.Game);
        again.MoveBox(366, "page:start", 10, 20);
        again.Save();
        var file = (JsonObject)JsonNode.Parse(File.ReadAllText(layout))!;
        Assert.Equal(3, (int)file["maps"]!["northland"]!["zoom"]!);
        Assert.NotNull(file["cards"]!["366"]);
        // and beside the ids given up when a town goes
        Done(again, m => MapEdits.TakeOut(m, 1, [], again.Story));
        again.Save();
        file = (JsonObject)JsonNode.Parse(File.ReadAllText(layout))!;
        Assert.Equal(3, (int)file["maps"]!["northland"]!["zoom"]!);
        Assert.NotNull(file["used"]);
    });
}

/// <summary>The same in the window: what goes on after a Save that failed, and the click that ends the typing.</summary>
[Collection(WorkshopWindowTests.Collection)]
public sealed class SaveThatFailsWindowTests
{
    [Fact]
    public Task NothingGoesOnWhenTheSaveFailed() => MapsPageTests.OnNewMod("dl-half-window", (shell, _, _) =>
    {
        shell.Records.AddNewPlace("Old Mill", "village");
        shell.Save();
        shell.Records.AddNewPlace("New Mill", "village");
        var manifest = Path.Combine(shell.Project!.Folder, "mod.json");
        var zips = Path.GetDirectoryName(shell.Project.Folder)!;
        using (File.Open(manifest, FileMode.Open, FileAccess.Read, FileShare.Read))
        {
            Assert.Null(shell.Pack(ask: true));
            Assert.Contains("Not saved: ", shell.StatusText, StringComparison.Ordinal);
            Assert.Null(shell.PackAnyway());
            Assert.Contains("Not saved: ", shell.StatusText, StringComparison.Ordinal);
            Assert.Empty(Directory.GetFiles(zips, "*.zip"));
            Assert.Empty(shell.Check());
            Assert.Contains("Not saved: ", shell.StatusText, StringComparison.Ordinal);
            var begun = false;
            Assert.StartsWith("Not started, as the mod could not be saved", shell.Records.StartTry(() =>
            {
                begun = true;
                throw new InvalidOperationException("the game would start");
            }), StringComparison.Ordinal);
            Assert.False(begun);
        }
        // saved, but a file cannot be read into the zip
        shell.Save();
        var note = Path.Combine(shell.Project.Folder, "notes.txt");
        File.WriteAllText(note, "mine");
        using (File.Open(note, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
        {
            Assert.Null(shell.PackAnyway());
            Assert.Contains("Not packed: ", shell.StatusText, StringComparison.Ordinal);
        }
        return Task.CompletedTask;
    });

    [Theory]
    [InlineData("notes.txt")]
    [InlineData("mod.json")]
    [InlineData("records/items.json")]
    [InlineData(EditorLayout.FileName)]
    public Task AFileThatCannotBeReadIsSaidByCheckAndTry(string name) => MapsPageTests.OnNewMod("dl-half-read", (shell, _, _) =>
    {
        var project = shell.Project!;
        shell.Records.AddNewPlace("Old Mill", "village");
        var item = Darklands.Content.Records.RecordCatalogue.Kind("item")!;
        Assert.Null(project.Set(item, 20, item.Field("weight")!, 57));
        project.MoveBox(370, "page:one", 10, 20);
        File.WriteAllText(Path.Combine(project.Folder, "notes.txt"), "mine");
        shell.Save();
        // nothing is to be saved: the Save has no reason to open the file, and the Check has
        using (File.Open(Path.Combine(project.Folder, name), FileMode.Open, FileAccess.ReadWrite, FileShare.None))
        {
            shell.Check();
            var started = shell.Records.StartTry(() => throw new InvalidOperationException("the game would start"));
            Assert.StartsWith("Not started", started, StringComparison.Ordinal);
            shell.Show(ShellPart.OverviewKey);
            shell.Show(ShellPart.CardsKey);
        }
        Assert.False(project.Dirty);
        return Task.CompletedTask;
    });

    [Fact]
    public Task APackIsMadeAfterTheOldZipWasOpen() => MapsPageTests.OnNewMod("dl-half-zip", (shell, _, _) =>
    {
        shell.Records.AddNewPlace("Old Mill", "village");
        shell.Save();
        var zip = shell.PackAnyway()!;
        using (File.Open(zip, FileMode.Open, FileAccess.Read, FileShare.Read))
        {
            Assert.Null(shell.PackAnyway());
            Assert.Contains("Not packed: ", shell.StatusText, StringComparison.Ordinal);
        }
        Assert.False(File.Exists(zip + ".tmp"));
        // one left behind by a Workshop that was ended meanwhile
        File.WriteAllText(zip + ".tmp", "half");
        Assert.Equal(zip, shell.PackAnyway());
        Assert.False(File.Exists(zip + ".tmp"));
        return Task.CompletedTask;
    });

    [Fact]
    public Task ATryClickedRightAfterTypingStartsWhenTheMapIsChecked() => MapsPageTests.OnNewMod("dl-half-try", async (shell, window, author) =>
    {
        var land = MadeUpLand.Of(120, 220, 6, 12);
        var page = await MapsPageTests.BringIn(shell, land.Write(Path.Combine(author, "northland"), land.World(homeCity: MapsPageTests.Harbour)));
        var spot = page.Map!.Spots.First(s => s.IsTown);
        page.View!.ChosenSpot = spot.Number;
        page.GoTo(null, spot.Number, null);
        MapsPageTests.Settle();
        var started = new List<string>();
        RecordsTry.StartProcessForTests = start =>
        {
            started.Add(string.Join(" ", start.ArgumentList));
            return true;
        };
        try
        {
            var name = page.GetVisualDescendants().OfType<TextBox>().First(b => b.IsEffectivelyVisible && b.Text == spot.Name);
            name.Focus();
            name.SelectAll();
            window.KeyTextInput("Newport");
            MapsPageTests.Settle();
            var button = page.GetVisualDescendants().OfType<Button>().First(b => b is { IsEffectivelyVisible: true, IsEffectivelyEnabled: true }
                && b.GetVisualDescendants().OfType<TextBlock>().Any(t => t.Text == "Try at its gate"));
            button.BringIntoView();
            MapsPageTests.Settle();
            var at = button.TranslatePoint(new Point(button.Bounds.Width / 2, button.Bounds.Height / 2), window)!.Value;
            window.MouseMove(at);
            window.MouseDown(at, MouseButton.Left);
            window.MouseUp(at, MouseButton.Left);
            MapsPageTests.Settle();
            for (var i = 0; i < 200 && started.Count == 0; i++)
            {
                await Task.Delay(50);
                MapsPageTests.Settle();
            }
            Assert.Single(started);
            Assert.Contains("The game starts", shell.StatusText, StringComparison.Ordinal);
            Assert.Contains("Newport", File.ReadAllText(Directory.GetFiles(shell.Project!.Folder, "world.json", SearchOption.AllDirectories).Single()), StringComparison.Ordinal);
        }
        finally
        {
            RecordsTry.StartProcessForTests = null;
        }
    });

    [Fact]
    public Task TheFirstClickAfterTypingIsNotLost() => MapsPageTests.OnNewMod("dl-half-click", async (shell, window, author) =>
    {
        var land = MadeUpLand.Of(120, 220, 6, 12);
        var page = await MapsPageTests.BringIn(shell, land.Write(Path.Combine(author, "northland"), land.World(homeCity: MapsPageTests.Harbour)));
        var spot = page.Map!.Spots.First(s => s.IsTown);
        page.View!.ChosenSpot = spot.Number;
        page.GoTo(null, spot.Number, null);
        MapsPageTests.Settle();

        TextBox Name() => page.GetVisualDescendants().OfType<TextBox>().First(b => b.IsEffectivelyVisible && b.Text == page.Chosen!.Name);
        void Type(string words)
        {
            Name().Focus();
            Name().SelectAll();
            window.KeyTextInput(words);
            MapsPageTests.Settle();
        }
        Point Middle(Visual of) => of.TranslatePoint(new Point(of.Bounds.Width / 2, of.Bounds.Height / 2), window)!.Value;

        // a button that does something at once: the ships of the town begin to be drawn
        Type("Newport");
        var clicked = 0;
        var button = page.GetVisualDescendants().OfType<Button>().First(b => b is { IsEffectivelyVisible: true, IsEffectivelyEnabled: true, Flyout: null }
            && b.FindAncestorOfType<ScrollViewer>() is not null && b.GetVisualDescendants().OfType<TextBlock>().Any(t => t.Text == "Move it"));
        button.Click += (_, _) => clicked++;
        var at = Middle(button);
        window.MouseMove(at);
        window.MouseDown(at, MouseButton.Left);
        // (the window's own work between the press and the release)
        MapsPageTests.Settle();
        Assert.Equal("Newport", page.Chosen!.Name);
        window.MouseUp(at, MouseButton.Left);
        MapsPageTests.Settle();
        Assert.Equal(1, clicked);
        Assert.Equal("Newport", Name().Text);

        // a drop-down list stays open until it is closed, and the panel is made again then
        Type("Oldport");
        var list = page.GetVisualDescendants().OfType<ComboBox>().First(c => c is { IsEffectivelyVisible: true, IsEffectivelyEnabled: true });
        list.BringIntoView();
        MapsPageTests.Settle();
        at = Middle(list);
        window.MouseMove(at);
        window.MouseDown(at, MouseButton.Left);
        MapsPageTests.Settle();
        window.MouseUp(at, MouseButton.Left);
        MapsPageTests.Settle();
        Assert.Equal("Oldport", page.Chosen!.Name);
        Assert.True(list.IsDropDownOpen);
        Assert.NotNull(TopLevel.GetTopLevel(list));
        list.IsDropDownOpen = false;
        MapsPageTests.Settle();
        Assert.Null(TopLevel.GetTopLevel(list));
        Assert.Equal("Oldport", Name().Text);
    });
}
