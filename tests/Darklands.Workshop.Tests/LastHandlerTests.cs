using System.Text.Json.Nodes;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Interactivity;
using Avalonia.LogicalTree;
using Avalonia.Threading;
using Darklands.Content;
using Darklands.Content.Records;
using Darklands.Workshop.CardEditor;
using Darklands.Workshop.Maps;
using Darklands.Workshop.RecordsPage;
using Darklands.Workshop.Shell;
using Darklands.Workshop.Text;

namespace Darklands.Workshop.Tests;

/// <summary>
/// When something in the Workshop goes wrong that no page expected, the mod is put aside with the changes not saved, outside the mod, and the
/// modder is told; the next start offers it until it is taken or put away, and it comes back as a change that Undo takes away. A second fault
/// does not go round in a circle.
/// </summary>
[Collection(WorkshopWindowTests.Collection)]
public sealed class LastHandlerTests
{
    private static void Jobs() => Dispatcher.UIThread.RunJobs();

    private static Dictionary<string, string> FilesOf(string folder) => Directory.GetFiles(folder, "*", SearchOption.AllDirectories)
        .ToDictionary(f => Path.GetRelativePath(folder, f), f => Convert.ToHexString(File.ReadAllBytes(f)));

    // one change of each kind that is not saved: a field of a record, a new saint, a card, a place, a town on the map
    private static void ChangeAll(RecordsProject project)
    {
        var item = RecordCatalogue.Kind("item")!;
        Assert.Null(project.Set(item, 20, item.Field("weight")!, 7));
        Assert.Null(project.AddNewSaint("Saint Test", 3).Refused);
        Assert.Null(project.AddCard(CardEdits.NewCard(370, CardWords.TravelMap), "New card"));
        Assert.Null(project.EditStory(s =>
        {
            var story = (JsonObject)s.DeepClone();
            story["state"] = new JsonObject { ["plague"] = new JsonObject { ["type"] = "flag" } };
            return new StoryEdit(story, null, "State");
        }));
        MapEditsTests.Done(project, m => MapEdits.Move(m, 0, (24, 60)));
    }

    [Fact]
    public Task WhatIsHeldIsPutAsideAndComesBack() => MapEditsTests.OnMod("dl-aside", (project, folder) =>
    {
        ChangeAll(project);
        var before = FilesOf(project.Folder);
        var aside = Path.Combine(Path.GetDirectoryName(project.Folder)!, "..", "aside", project.Id);
        project.PutAside(aside);
        // the mod itself is as it was, and what is held is still not saved
        Assert.Equal(before, FilesOf(project.Folder));
        Assert.True(project.Dirty);

        // the Workshop started again: the mod opened, and with it what was put aside, as one step
        var again = RecordsProject.Open(project.Folder, project.Game);
        Assert.True(again.TakeBack(aside).Any);
        Assert.True(again.Dirty);
        Assert.Equal(before, FilesOf(project.Folder));
        Assert.Equal("What was put aside", again.UndoLabel);
        again.Undo();
        Assert.False(again.Dirty);
        Assert.Equal((20, 40), again.Maps[0].Spot(0)!.At);
        again.Redo();
        again.Save();
        project.Save();
        var saved = RecordsProject.Open(project.Folder, project.Game);
        Assert.Equal(7, saved.Value(RecordCatalogue.Kind("item")!, 20, RecordCatalogue.Kind("item")!.Field("weight")!));
        Assert.Equal("Saint Test", Assert.Single(saved.AddedSaints).Name);
        Assert.Equal([370], saved.ModCardList.Select(c => c.Number));
        Assert.True(saved.Story.ContainsKey("state"));
        Assert.Equal((24, 60), saved.Maps[0].Spot(0)!.At);
        Assert.Contains("// by the sea", File.ReadAllText(Path.Combine(folder, "world.json")), StringComparison.Ordinal);
        // all of it is in the mod now
        Assert.False(saved.TakeBack(aside).Any);
    });

    [Fact]
    public Task AModWhoseFilesCannotBeReadIsPutAsideToo() => MapEditsTests.OnMod("dl-aside-broken", (project, _) =>
    {
        ChangeAll(project);
        File.WriteAllText(Path.Combine(project.Folder, "mod.json"), "{ \"cards\": [");
        var aside = Path.Combine(Path.GetDirectoryName(project.Folder)!, "..", "aside", project.Id);
        project.PutAside(aside);
        var copy = RecordsProject.Open(aside, project.Game);
        Assert.Equal([370], copy.ModCardList.Select(c => c.Number));
        Assert.Equal((24, 60), copy.Maps[0].Spot(0)!.At);
    });

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task AWordTwiceInModJsonDoesNotKeepTheWorkFromBeingPutAside(bool whenOpened) => MapEditsTests.OnMod("dl-aside-twice", (project, _) =>
    {
        var file = Path.Combine(project.Folder, "mod.json");
        void Twice()
        {
            var text = File.ReadAllText(file);
            File.WriteAllText(file, text[..text.LastIndexOf('}')] + ", \"places\": {}, \"places\": {} }");
        }
        if (whenOpened)
        {
            Twice();
            project = RecordsProject.Open(project.Folder, project.Game);
            var item = RecordCatalogue.Kind("item")!;
            Assert.Null(project.Set(item, 20, item.Field("weight")!, 7));
            Assert.Null(project.AddCard(CardEdits.NewCard(370, CardWords.TravelMap), "New card"));
        }
        else
        {
            ChangeAll(project);
            Twice();
        }
        var aside = Path.Combine(Path.GetDirectoryName(project.Folder)!, "..", "aside", project.Id);
        project.PutAside(aside, aside + "-read");
        var copy = RecordsProject.Open(aside, project.Game);
        Assert.Equal([370], copy.ModCardList.Select(c => c.Number));
        Assert.Equal(7, copy.Value(RecordCatalogue.Kind("item")!, 20, RecordCatalogue.Kind("item")!.Field("weight")!));
    });

    [Fact]
    public Task AReadOnlyModJsonDoesNotKeepTheWorkFromBeingPutAside() => MapEditsTests.OnMod("dl-aside-read-only", (project, _) =>
    {
        ChangeAll(project);
        var file = Path.Combine(project.Folder, "mod.json");
        File.SetAttributes(file, FileAttributes.ReadOnly);
        try
        {
            var aside = Path.Combine(Path.GetDirectoryName(project.Folder)!, "..", "aside", project.Id);
            project.PutAside(aside, aside + "-read");
            Assert.Equal([370], RecordsProject.Open(aside, project.Game).ModCardList.Select(c => c.Number));
            File.SetAttributes(Path.Combine(aside, "mod.json"), FileAttributes.ReadOnly);
            RecordsProject.Clear(aside);
            Assert.False(Directory.Exists(aside));
        }
        finally
        {
            File.SetAttributes(file, FileAttributes.Normal);
        }
    });

    [Fact]
    public Task WhatWasTypedInTheFilesSinceStaysWhenTheCopyComesBack() => MapEditsTests.OnMod("dl-aside-since", (project, folder) =>
    {
        var item = RecordCatalogue.Kind("item")!;
        var weight = item.Field("weight")!;
        ChangeAll(project);
        project.Save();
        Assert.Null(project.Set(item, 20, weight, 8));
        Assert.Null(project.Set(item, 21, weight, 8));
        Assert.Null(project.EditCard(370, c => CardEdits.SetTitle(c, "Mine")));
        MapEditsTests.Done(project, m => MapEdits.Move(m, 0, (25, 60)));
        var aside = Path.Combine(Path.GetDirectoryName(project.Folder)!, "..", "aside", project.Id);
        project.PutAside(aside, aside + "-read");

        // by hand after the fault: another card, one of the two weights and another, and the map
        var file = Path.Combine(project.Folder, "mod.json");
        var root = (JsonObject)KeptJson.Parse(File.ReadAllText(file))!;
        ((JsonArray)root["cards"]!).Add(CardEdits.NewCard(371, CardWords.TravelMap));
        File.WriteAllText(file, root.ToJsonString());
        File.WriteAllText(Path.Combine(project.Folder, "records", "items.json"), "{ \"item:20\": { \"weight\": 9 }, \"item:22\": { \"weight\": 9 } }");
        var world = Path.Combine(folder, "world.json");
        File.WriteAllText(world, File.ReadAllText(world) + "\n// by hand\n");

        var again = RecordsProject.Open(project.Folder, project.Game);
        var (any, since) = again.TakeBack(aside, aside + "-read");
        Assert.True(any);
        Assert.Contains(since, w => w.StartsWith("card 371", StringComparison.Ordinal));
        Assert.Contains(since, w => w.StartsWith("the map", StringComparison.Ordinal));
        Assert.Equal([370, 371], again.ModCardList.Select(c => c.Number));
        Assert.Equal("Mine", again.ModCardOf(370)!.Title);
        Assert.Equal((8, 9), (again.Value(item, 21, weight), again.Value(item, 22, weight)));
        // both changed the first weight, and the map
        Assert.Contains("20", Assert.Single(again.AskedAbout), StringComparison.Ordinal);
        Assert.Single(again.MapsChangedElsewhere);
        Assert.ThrowsAny<InvalidDataException>(again.Save);
        again.Settle(mine: true);
        again.SettleMap(again.MapsChangedElsewhere.Single(), mine: true);
        again.Save();
        Assert.Equal(8, again.Value(item, 20, weight));
        Assert.True(again.SavedFilesMatch());
        // an Undo goes back to the mod with what was typed in it
        Assert.Equal("What was put aside", again.Undo());
        Assert.Equal(9, again.Value(item, 22, weight));
        Assert.Equal([370, 371], again.ModCardList.Select(c => c.Number));
    });

    // runs on the Workshop's window with a new mod that has a change not saved
    private static async Task OnWindow(string name, Action<WorkshopWindow, LastHandler> run)
    {
        if (GameFolder.Files is not { } files)
        {
            return;
        }
        await GuideShots.InTemp(name, async root => await WorkshopWindowTests.Session.Value.Dispatch(() =>
        {
            var window = new WorkshopWindow(new WorkshopSettings { GameFolder = files.Root }, [WorkshopWindow.RecordsFlag]);
            window.Show();
            Jobs();
            var handler = new LastHandler(window);
            try
            {
                window.ShellForTests!.NewMod(Path.Combine(root, "mods", "my-mod"), "My mod");
                window.ShellForTests.Records.AddNewPlace("Old Mill", "village");
                run(window, handler);
            }
            finally
            {
                handler.Leave();
                handler.Shown?.Close();
                window.ShellForTests!.Save();
                window.Close();
                Jobs();
            }
            return true;
        }, CancellationToken.None));
    }

    private static Button ButtonOf(Control root, string words) => root.GetLogicalDescendants().OfType<Button>().First(b => b.Content is TextBlock t && t.Text == words);

    private static void Click(Button button)
    {
        button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Jobs();
    }

    [Fact]
    public Task AFaultPutsTheWorkAsideAndTellsAndTheNextStartOffersIt() => OnWindow("dl-fault", (window, handler) =>
    {
        var project = window.ShellForTests!.Project!;
        var before = FilesOf(project.Folder);
        handler.Listen();
        Dispatcher.UIThread.Post(() => throw new InvalidOperationException("made up for the test"));
        Jobs();
        Assert.NotNull(handler.Shown);
        Assert.Contains("Your changes to My mod that were not saved were put aside first", handler.Shown.Said, StringComparison.Ordinal);
        Assert.Equal(before, FilesOf(project.Folder));
        var copy = handler.Copy!;
        Assert.StartsWith(Path.Combine(WorkshopSettings.Folder, "put-aside"), copy.Folder, StringComparison.Ordinal);
        Assert.Contains("made up for the test", File.ReadAllText(Path.Combine(copy.Folder, PutAsideCopy.ReportFile)), StringComparison.Ordinal);
        if (Environment.GetEnvironmentVariable("DARKLANDS_WORKSHOP_GUIDE_SHOTS") is { Length: > 0 } shots)
        {
            handler.Shown.CaptureRenderedFrame()?.Save(Path.Combine(shots, "4c-fault.png"));
        }
        Click(ButtonOf(handler.Shown, "Go on"));
        Assert.Null(handler.Shown);
        Assert.True(project.Dirty);

        // the next start: offered, until it is taken
        var settings = new WorkshopSettings { GameFolder = GameFolder.Files!.Root };
        var next = new WorkshopWindow(settings, []) { Width = 1280, Height = 800 };
        next.Show();
        Jobs();
        Assert.Equal(copy.Folder, next.StartPageForTests!.PutAside?.Folder);
        if (Environment.GetEnvironmentVariable("DARKLANDS_WORKSHOP_GUIDE_SHOTS") is { Length: > 0 } folder)
        {
            next.CaptureRenderedFrame()?.Save(Path.Combine(folder, "4c-fault-offer.png"));
        }
        Assert.Equal(copy.Folder, PutAsideCopy.Offer()?.Folder);
        Click(ButtonOf(next, "Open My mod with it"));
        Assert.Null(PutAsideCopy.Offer());
        var shell = next.ShellForTests!;
        Assert.Contains(shell.Project!.AddedPlaces, p => p.Name == "Old Mill");
        Assert.True(shell.HasUnsavedChanges());
        Assert.Contains("what was put aside", shell.StatusText, StringComparison.Ordinal);
        Assert.Equal(before, FilesOf(project.Folder));
        shell.Undo();
        Assert.False(shell.HasUnsavedChanges());
        next.Close();
    });

    [Fact]
    public Task NotNowPutsTheOfferAway() => OnWindow("dl-fault-not-now", (_, handler) =>
    {
        Assert.True(handler.Met(new InvalidOperationException("one")));
        handler.Shown!.Close();
        var next = new WorkshopWindow(new WorkshopSettings { GameFolder = GameFolder.Files!.Root }, []) { Width = 1280, Height = 800 };
        next.Show();
        Jobs();
        Assert.NotNull(next.StartPageForTests!.PutAside);
        Click(ButtonOf(next, "Not now"));
        Assert.Null(next.StartPageForTests!.PutAside);
        next.Close();
        Assert.Null(PutAsideCopy.Offer());
        // the copy itself stays
        Assert.True(File.Exists(Path.Combine(Assert.Single(PutAsideCopy.All()).ModFolder, "mod.json")));
    });

    [Fact]
    public Task AfterASaveTheCopyIsNotOffered() => OnWindow("dl-fault-saved", (window, handler) =>
    {
        Assert.True(handler.Met(new InvalidOperationException("one")));
        handler.Shown!.Close();
        window.ShellForTests!.Save();
        Assert.Null(PutAsideCopy.Offer());
        Assert.Single(PutAsideCopy.All());
        // with all saved there is nothing to put aside
        Assert.True(handler.Met(new InvalidOperationException("two")));
        Assert.Contains("nothing is lost", handler.Shown!.Said, StringComparison.Ordinal);
        Assert.Single(PutAsideCopy.All());
    });

    [Fact]
    public Task AFaultAfterAFaultDoesNotGoRoundInACircle() => OnWindow("dl-fault-again", (_, handler) =>
    {
        // while the window stands: let pass for a while, with no second window or copy, then the program ends
        var fault = new InvalidOperationException("a page that cannot be drawn");
        Assert.True(handler.Met(fault));
        var shown = handler.Shown;
        for (var i = 0; i < LastHandler.MostWhileShown; i++)
        {
            Assert.True(handler.Met(fault));
        }
        Assert.False(handler.Met(fault));
        Assert.Same(shown, handler.Shown);
        Assert.Single(PutAsideCopy.All());
        shown!.Close();

        // telling of it goes wrong too: the program ends, and does not try again
        handler.Tell = _ => throw new InvalidOperationException("no window either");
        Assert.False(handler.Met(fault));
        Assert.False(handler.Met(fault));
        Assert.Equal(2, PutAsideCopy.All().Count);
        Assert.NotNull(PutAsideCopy.Offer());
    });

    [Fact]
    public Task WhatIsDoneWhileTheWindowStandsIsPutAsideAtTheNextFault() => OnWindow("dl-fault-second", (window, handler) =>
    {
        var now = new DateTime(2026, 12, 30, 12, 0, 0, DateTimeKind.Local);
        handler.Now = () => now;
        var fault = new InvalidOperationException("again");
        var project = window.ShellForTests!.Project!;
        List<string> Offered() => [.. RecordsProject.Open(PutAsideCopy.Offer()!.ModFolder, project.Game).AddedPlaces.Select(p => p.Name)];
        Assert.True(handler.Met(fault));
        var first = handler.Copy!;
        window.ShellForTests.Records.AddNewPlace("Far Farm", "village");
        // at once: not again so soon; and later, but with nothing done since the copy: none either
        Assert.True(handler.Met(fault));
        Assert.Single(PutAsideCopy.All());
        now = now.AddSeconds(6);
        Assert.True(handler.Met(fault));
        Assert.Equal(2, PutAsideCopy.All().Count);
        Assert.Equal(["Far Farm", "Old Mill"], Offered().Order());
        now = now.AddSeconds(6);
        Assert.True(handler.Met(fault));
        Assert.Equal(2, PutAsideCopy.All().Count);
        // a third takes the place of the second, and the first, which the window names, stays; only the newest is offered
        window.ShellForTests.Records.AddNewPlace("Long Barn", "village");
        Assert.True(handler.Met(fault));
        Assert.Equal(["Far Farm", "Long Barn", "Old Mill"], Offered().Order());
        Assert.Equal(2, PutAsideCopy.All().Count);
        Assert.True(Directory.Exists(first.Folder));
        PutAsideCopy.Offer()!.Settle();
        Assert.Null(PutAsideCopy.Offer());
        // the last one before the program ends, however soon
        window.ShellForTests.Records.AddNewPlace("Last House", "village");
        for (var i = 4; i < LastHandler.MostWhileShown; i++)
        {
            Assert.True(handler.Met(fault));
        }
        Assert.False(handler.Met(fault));
        Assert.Contains("Last House", Offered());
    });

    [Fact]
    public void TheUsersNameIsNotInAReport()
    {
        var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        var word = OperatingSystem.IsWindows() ? "%USERPROFILE%" : "~";
        string Path(string rest) => home + rest.Replace('/', System.IO.Path.DirectorySeparatorChar);
        Assert.Equal($"at X in {word}{System.IO.Path.DirectorySeparatorChar}mods, '{word}'", PutAsideCopy.WithoutUser($"at X in {Path("/mods")}, '{home}'"));
        Assert.DoesNotContain(home, PutAsideCopy.WithoutUser(home.ToUpperInvariant() + "/a " + home.Replace('\\', '/') + "/b"), StringComparison.OrdinalIgnoreCase);
        // another user's folder is not his with a letter more
        Assert.Equal(home + "2", PutAsideCopy.WithoutUser(home + "2"));
    }

    [Fact]
    public Task ACopySaysNothingOfTheUserAndIsFoundAllTheSame() => OnWindow("dl-fault-user", (window, handler) =>
    {
        var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        Assert.True(handler.Met(new InvalidOperationException("in " + Path.Combine(home, "somewhere"))));
        var copy = PutAsideCopy.Offer()!;
        Assert.Equal(window.ShellForTests!.Project!.Folder, copy.Mod);
        foreach (var file in new[] { PutAsideCopy.ReportFile, "copy.json" })
        {
            Assert.DoesNotContain(home, File.ReadAllText(Path.Combine(copy.Folder, file)).Replace(@"\\", @"\", StringComparison.Ordinal), StringComparison.OrdinalIgnoreCase);
        }
    });

    [Fact]
    public Task WhatWasBegunAndCameNoFurtherIsCleared() => OnWindow("dl-fault-begun", (_, handler) =>
    {
        string Begun(string name, string? more = null)
        {
            var folder = Directory.CreateDirectory(Path.Combine(PutAsideCopy.Root, name)).FullName;
            File.WriteAllText(Path.Combine(folder, PutAsideCopy.ReportFile), "what");
            if (more is not null)
            {
                File.WriteAllText(Path.Combine(folder, more), "more");
            }
            return folder;
        }
        var (begun, again, more, own) = (Begun("2026-12-01 10-00-00"), Begun("2026-12-01 10-00-00 (2)"), Begun("2026-12-01 11-00-00", "mod.json"), Begun("notes"));
        Assert.True(handler.Met(new InvalidOperationException("one")));
        Assert.Equal((false, false, true, true), (Directory.Exists(begun), Directory.Exists(again), Directory.Exists(more), Directory.Exists(own)));
        Assert.True(File.Exists(Path.Combine(handler.Copy!.ModFolder, "mod.json")));
    });

    [Fact]
    public Task WhereNothingCanBePutAsideItSaysSo() => OnWindow("dl-fault-no-folder", (_, handler) =>
    {
        Directory.CreateDirectory(WorkshopSettings.Folder);
        File.WriteAllText(PutAsideCopy.Root, "a file where the folder is to be");
        Assert.True(handler.Met(new InvalidOperationException("one")));
        Assert.Contains("could not be put aside", handler.Shown!.Said, StringComparison.Ordinal);
        Assert.Null(handler.Copy);
        File.Delete(PutAsideCopy.Root);
    });

    [Fact]
    public Task ASaveSettlesEveryCopyOfTheModMadeSinceTheStart() => OnWindow("dl-fault-two", (window, _) =>
    {
        var project = window.ShellForTests!.Project!;
        var at = new DateTime(2026, 12, 30, 12, 0, 0, DateTimeKind.Local);
        PutAsideCopy.Make(project, "My mod", "what", at);
        PutAsideCopy.Make(project, "My mod", "what", at.AddMinutes(1));
        Assert.NotNull(PutAsideCopy.Offer());
        PutAsideCopy.Saved(project.Folder);
        Assert.Null(PutAsideCopy.Offer());
        Assert.Equal(2, PutAsideCopy.All().Count);
    });

    [Fact]
    public Task TheNewestTenAreKept() => OnWindow("dl-fault-ten", (window, _) =>
    {
        var other = Directory.CreateDirectory(Path.Combine(PutAsideCopy.Root, "my own notes")).FullName;
        var at = new DateTime(2026, 12, 30, 12, 0, 0, DateTimeKind.Local);
        for (var i = 0; i < 12; i++)
        {
            // (two in one second)
            PutAsideCopy.Make(window.ShellForTests!.Project!, "My mod", "what", at.AddSeconds(i / 2));
        }
        var all = PutAsideCopy.All();
        Assert.Equal(PutAsideCopy.Kept, all.Count);
        Assert.Equal(at.AddSeconds(5), all[0].At);
        Assert.Equal(at.AddSeconds(1), all[^1].At);
        Assert.True(Directory.Exists(other));
        Assert.Equal(PutAsideCopy.Kept + 1, Directory.GetDirectories(PutAsideCopy.Root).Length);
    });
}
