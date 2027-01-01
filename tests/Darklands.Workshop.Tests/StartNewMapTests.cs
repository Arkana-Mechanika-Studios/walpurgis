using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Darklands.Workshop.Maps;
using Darklands.Workshop.RecordsPage;
using Darklands.Workshop.Shell;

namespace Darklands.Workshop.Tests;

/// <summary>
/// New map… on the start page: it asks for the new mod as New mod… does, then the page that makes a map is there. Who gives up in the first
/// has nothing made; who gives up on the second keeps the mod, empty. With DARKLANDS_WORKSHOP_GUIDE_SHOTS set, the start page is saved there
/// as pictures, wide and narrow.
/// </summary>
[Collection(WorkshopWindowTests.Collection)]
public sealed class StartNewMapTests
{
    /// <summary>
    /// The mod is made, and the form for a map stands open in it, its first beginning chosen: nothing of a map is in the mod yet.
    /// </summary>
    [Fact]
    public Task ItLandsOnTheFormForAMap() => AtTheStart(async (window, mods) =>
    {
        Press(window.StartPageForTests!.ToolButtons["New map"]);
        var form = Form(window);
        form.TypeNameForTests("The Salt Isles");
        Jobs();
        Press(ButtonOf(form, "Make the mod"));
        var maps = Assert.IsType<MapsPage>(window.ShellForTests!.Page);
        Assert.Equal(NewLandShape.Sea, maps.Making!.Chosen.Shape);
        Assert.True(File.Exists(Path.Combine(mods, "the-salt-isles", "mod.json")));
        Assert.Empty(window.ShellForTests.Project!.MapIds);

        // from here it goes on as from the Maps page: the map made, the brush in the hand
        await maps.Making.Ready;
        maps.Making.Make();
        Jobs();
        Assert.Single(window.ShellForTests.Project.MapIds);
        Assert.True(maps.Painting);
    });

    /// <summary>Cancel in the first form: no folder is made, and no mod is open.</summary>
    [Fact]
    public Task CancelInTheFirstFormMakesNothing() => AtTheStart((window, mods) =>
    {
        Press(window.StartPageForTests!.ToolButtons["New map"]);
        var form = Form(window);
        form.TypeNameForTests("The Salt Isles");
        Jobs();
        Press(ButtonOf(form, "Cancel"));
        Assert.Empty(window.OwnedWindows);
        Assert.Null(window.ShellForTests?.Project);
        Assert.False(Directory.Exists(mods) && Directory.EnumerateFileSystemEntries(mods).Any());
        return Task.CompletedTask;
    });

    /// <summary>Cancel on the second: the mod stays, as after New mod…, and the Maps page offers to make a map.</summary>
    [Fact]
    public Task CancelInTheSecondKeepsTheMod() => AtTheStart((window, mods) =>
    {
        Press(window.StartPageForTests!.ToolButtons["New map"]);
        var form = Form(window);
        form.TypeNameForTests("The Salt Isles");
        Jobs();
        Press(ButtonOf(form, "Make the mod"));
        var maps = Assert.IsType<MapsPage>(window.ShellForTests!.Page);
        Press(ButtonOf(maps, "Cancel"));
        Assert.Null(maps.Making);
        Assert.Equal("the-salt-isles", window.ShellForTests.Project!.Id);
        Assert.Empty(window.ShellForTests.Project.MapIds);
        Assert.NotNull(ButtonOf(maps, "Make a new map…"));
        Assert.Equal(["mod.json"], Directory.EnumerateFiles(Path.Combine(mods, "the-salt-isles"), "*", SearchOption.AllDirectories).Select(Path.GetFileName));
        return Task.CompletedTask;
    });

    /// <summary>Without the mouse: Tab comes to it between its neighbours, the space bar presses it. It has a tip, as they have.</summary>
    [Fact]
    public Task ItWorksByKeyboard() => AtTheStart((window, _) =>
    {
        var buttons = window.StartPageForTests!.ToolButtons;
        Assert.Equal(Tips.StartNewMap, ToolTip.GetTip(buttons["New map"]));
        buttons["New mod"].Focus(NavigationMethod.Tab);
        Key(window, Avalonia.Input.Key.Tab);
        Assert.True(buttons["New map"].IsFocused);
        Key(window, Avalonia.Input.Key.Tab);
        Assert.True(buttons["Open a mod"].IsFocused);
        buttons["New map"].Focus(NavigationMethod.Tab);
        Key(window, Avalonia.Input.Key.Space);
        Press(ButtonOf(Form(window), "Cancel"));
        return Task.CompletedTask;
    });

    /// <summary>The three buttons stay inside their door, down to the narrowest window the Workshop allows.</summary>
    [Theory]
    [InlineData(1500, 900)]
    [InlineData(820, 560)]
    [InlineData(640, 420)]
    public Task ItFits(int width, int height) => AtTheStart((window, _) =>
    {
        (window.Width, window.Height) = (width, height);
        Jobs();
        foreach (var name in new[] { "New mod", "New map", "Open a mod" })
        {
            var button = window.StartPageForTests!.ToolButtons[name];
            var door = button.GetVisualAncestors().OfType<Border>().First(b => b.Padding.Left > 20);
            var (left, right) = (button.TranslatePoint(default, door)!.Value.X, button.TranslatePoint(new Point(button.Bounds.Width, 0), door)!.Value.X);
            Assert.True(left >= 0 && right <= door.Bounds.Width, $"{name} from {left} to {right} in a door {door.Bounds.Width} wide");
        }
        new GuideShots().Save(window, $"7-start-page-{width}");
        return Task.CompletedTask;
    });

    // ---- the window ----

    // the Workshop as it starts, with a game and a mods folder of the test's own
    private static async Task AtTheStart(Func<WorkshopWindow, string, Task> test)
    {
        if (GameFolder.Files is not { } files)
        {
            return;
        }
        var root = Directory.CreateTempSubdirectory("dl-guide-start-map").FullName;
        var (programBefore, settingsBefore) = (WorkshopApp.GameProgramFolder, WorkshopSettings.Folder);
        try
        {
            WorkshopApp.GameProgramFolder = root;
            WorkshopSettings.Folder = Path.Combine(root, "workshop-settings");
            await WorkshopWindowTests.Session.Value.Dispatch(async () =>
            {
                var window = new WorkshopWindow(new WorkshopSettings { GameFolder = files.Root }, []) { Width = 1280, Height = 800 };
                window.Show();
                Jobs();
                try
                {
                    await test(window, Path.Combine(root, "mods"));
                }
                finally
                {
                    // (what the test changed is not asked about)
                    window.ShellForTests?.Project?.Save();
                    window.Close();
                }
                return true;
            }, CancellationToken.None);
        }
        finally
        {
            (WorkshopApp.GameProgramFolder, WorkshopSettings.Folder) = (programBefore, settingsBefore);
            Directory.Delete(root, recursive: true);
        }
    }

    private static void Jobs() => Dispatcher.UIThread.RunJobs();

    private static NewModDialog Form(WorkshopWindow window) => Assert.IsType<NewModDialog>(Assert.Single(window.OwnedWindows));

    private static Button ButtonOf(Visual page, string words) => page.GetVisualDescendants().OfType<Button>()
        .First(b => b.GetVisualDescendants().OfType<TextBlock>().Any(t => t.Text == words));

    private static void Press(Button button)
    {
        button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Jobs();
    }

    private static void Key(Window window, Key key)
    {
        window.KeyPress(key, RawInputModifiers.None, PhysicalKey.None, null);
        window.KeyRelease(key, RawInputModifiers.None, PhysicalKey.None, null);
        Jobs();
    }
}
