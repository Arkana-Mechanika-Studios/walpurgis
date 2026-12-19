using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Interactivity;
using Avalonia.VisualTree;

namespace Darklands.Workshop.Tests;

/// <summary>
/// The start page's two doors (release 1.3, the review's §4.4): "Make a mod" (New mod…, Open a mod…, the mods, the examples) and
/// "Translate the game" side by side, one Beta mark in the header, and "Look around the game": the game's records and cards, which
/// open in the mod shell (one window, WSUI-2), read only until a mod is opened. With DARKLANDS_WORKSHOP_RECORDS_SHOTS set, the start
/// page is saved there as a picture.
/// </summary>
[Collection(WorkshopWindowTests.Collection)]
public sealed class StartToolsTests
{
    [Fact]
    public async Task TheStartPageHasTwoDoorsAndTheGamesRecordsOpenInTheShell()
    {
        if (GameFolder.Files is not { } files)
        {
            return;
        }
        var shots = Environment.GetEnvironmentVariable("DARKLANDS_WORKSHOP_RECORDS_SHOTS");
        var root = Directory.CreateTempSubdirectory("dl-start-doors").FullName;
        var (programBefore, settingsBefore) = (WorkshopApp.GameProgramFolder, WorkshopSettings.Folder);
        try
        {
            WorkshopApp.GameProgramFolder = root;
            WorkshopSettings.Folder = Path.Combine(root, "workshop-settings");
            await WorkshopWindowTests.Session.Value.Dispatch(() =>
            {
                var window = new WorkshopWindow(new WorkshopSettings { GameFolder = files.Root }, []) { Width = 1920, Height = 1080 };
                window.Show();
                Avalonia.Threading.Dispatcher.UIThread.RunJobs();
                var start = window.StartPageForTests;
                Assert.NotNull(start);

                // the two doors, with the words that say what each makes, and the look-around row
                var words = window.GetVisualDescendants().OfType<TextBlock>().Select(t => t.Text ?? "").ToList();
                Assert.Contains("Make a mod", words);
                Assert.Contains("Translate the game", words);
                Assert.Contains("Look around the game", words);
                Assert.DoesNotContain("Tools", words);
                // one Beta mark (WSUI-8), not one per tool
                Assert.True(words.Count(w => w == "Beta") <= 1);
                Assert.Contains("New mod", start.ToolButtons.Keys);
                Assert.Contains("Open a mod", start.ToolButtons.Keys);
                Assert.Contains("Cards", start.ToolButtons.Keys);
                Assert.Contains("Records", start.ToolButtons.Keys);
                Assert.All(start.ToolButtons.Values, b => Assert.True(b.IsEnabled));
                if (shots is { Length: > 0 })
                {
                    Directory.CreateDirectory(shots);
                    window.CaptureRenderedFrame()?.Save(Path.Combine(shots, "start-page-doors.png"));
                }

                // the game's records: the shell, read only (no mod), the window's own bars hidden
                Assert.Null(window.RecordsForTests);
                start.ToolButtons["Records"].RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Avalonia.Threading.Dispatcher.UIThread.RunJobs();
                Assert.True(window.ShellShown);
                var shell = window.ShellForTests!;
                Assert.Null(shell.Project);
                Assert.NotNull(window.RecordsForTests);
                Assert.Same(shell.Records, shell.Page);
                Assert.StartsWith("The game", shell.Breadcrumb, StringComparison.Ordinal);
                Assert.Contains(shell.Parts, p => p.Key == Shell.ShellPart.CardsKey);
                Assert.DoesNotContain(shell.Parts, p => p.Key == Shell.ShellPart.OverviewKey);
                window.Close();
            }, CancellationToken.None);
        }
        finally
        {
            (WorkshopApp.GameProgramFolder, WorkshopSettings.Folder) = (programBefore, settingsBefore);
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public async Task AnExampleOpensAsACopyInTheGamesModsFolder()
    {
        if (GameFolder.Files is not { } files)
        {
            return;
        }
        var root = Directory.CreateTempSubdirectory("dl-start-example").FullName;
        var (programBefore, settingsBefore, examplesBefore) = (WorkshopApp.GameProgramFolder, WorkshopSettings.Folder, WorkshopApp.ExamplesFolder);
        try
        {
            // an example as the Workshop ships it: examples/example-mod-<name>, a folder of docs/mods
            var examples = Path.Combine(root, "examples");
            var example = Path.Combine(examples, "example-mod-tougher-band");
            CopyFolder(Path.Combine(Repository(), "docs", "mods", "tougher-band"), example);
            WorkshopApp.ExamplesFolder = examples;
            WorkshopApp.GameProgramFolder = Path.Combine(root, "game");
            WorkshopSettings.Folder = Path.Combine(root, "workshop-settings");
            var found = Shell.ModCatalog.Examples(examples);
            Assert.Equal(example, Assert.Single(found).Folder);

            await WorkshopWindowTests.Session.Value.Dispatch(() =>
            {
                var settings = new WorkshopSettings { GameFolder = files.Root };
                var window = new WorkshopWindow(settings, []) { Width = 1920, Height = 1080 };
                window.Show();
                Avalonia.Threading.Dispatcher.UIThread.RunJobs();
                window.StartPageForTests!.ToolButtons["example:" + example].RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Avalonia.Threading.Dispatcher.UIThread.RunJobs();
                // the copy in the game's mods folder is open, its Overview shown; the example itself is left as it was
                var copy = Path.Combine(WorkshopApp.GameProgramFolder, "mods", "tougher-band");
                var shell = window.ShellForTests!;
                Assert.Equal(copy, shell.Project?.Folder);
                Assert.Equal(Shell.ShellPart.OverviewKey, shell.Current);
                Assert.Equal(copy, settings.RecentMods.First());
                // the mod's parts: its changes to the enemy types counted
                Assert.Contains(shell.Parts, p => p.Key == Shell.ShellPart.KindKey("enemy") && p.Changed);
                window.Close();
            }, CancellationToken.None);
            // opened again, the copy as the modder left it (never copied over)
            File.WriteAllText(Path.Combine(WorkshopApp.GameProgramFolder, "mods", "tougher-band", "note.txt"), "mine");
            Assert.Equal(Path.Combine(WorkshopApp.GameProgramFolder, "mods", "tougher-band"), Shell.ModCatalog.CopyOfExample(example, Path.Combine(WorkshopApp.GameProgramFolder, "mods")));
            Assert.True(File.Exists(Path.Combine(WorkshopApp.GameProgramFolder, "mods", "tougher-band", "note.txt")));
            // the start page lists it with the recent mods
            Assert.Contains(Shell.ModCatalog.Find([], Path.Combine(WorkshopApp.GameProgramFolder, "mods")), m => m.Folder.EndsWith("tougher-band", StringComparison.Ordinal));
        }
        finally
        {
            (WorkshopApp.GameProgramFolder, WorkshopSettings.Folder, WorkshopApp.ExamplesFolder) = (programBefore, settingsBefore, examplesBefore);
            Directory.Delete(root, recursive: true);
        }
    }

    private static void CopyFolder(string from, string to)
    {
        foreach (var file in Directory.EnumerateFiles(from, "*", SearchOption.AllDirectories))
        {
            var target = Path.Combine(to, Path.GetRelativePath(from, file));
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            File.Copy(file, target);
        }
    }

    // the repository's root (it holds docs/mods), above the tests' folder
    private static string Repository()
    {
        var folder = new DirectoryInfo(AppContext.BaseDirectory);
        while (folder is not null && !Directory.Exists(Path.Combine(folder.FullName, "docs", "mods")))
        {
            folder = folder.Parent;
        }
        return folder?.FullName ?? throw new DirectoryNotFoundException("docs/mods");
    }
}
