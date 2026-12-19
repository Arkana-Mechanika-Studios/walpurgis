using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.LogicalTree;
using Avalonia.VisualTree;
using Darklands.Workshop.RecordsPage;
using Darklands.Workshop.Shell;

namespace Darklands.Workshop.Tests;

/// <summary>
/// Every button of the Workshop says what it does (the user's review of phase 1: "explicit human readable and understandable
/// tooltips"): the start page, the toolbar, the "…" menu, the sidebar, every part's page with its tabs and list, the problems panel
/// and the status bar. A greyed button shows its tip too, which says why it is greyed.
/// </summary>
[Collection(WorkshopWindowTests.Collection)]
public sealed class TooltipTests
{
    [Fact]
    public async Task EveryControlOfTheShellAndTheStartPageHasATip()
    {
        if (GameFolder.Files is not { } files)
        {
            return;
        }
        var root = Directory.CreateTempSubdirectory("dl-shell-tips").FullName;
        var (programBefore, settingsBefore) = (WorkshopApp.GameProgramFolder, WorkshopSettings.Folder);
        try
        {
            WorkshopApp.GameProgramFolder = root;
            WorkshopSettings.Folder = Path.Combine(root, "workshop-settings");
            await WorkshopWindowTests.Session.Value.Dispatch(() =>
            {
                var missing = new List<string>();

                // the start page
                var start = new WorkshopWindow(new WorkshopSettings { GameFolder = files.Root }, []) { Width = 1920, Height = 1080 };
                try
                {
                    start.Show();
                    Avalonia.Threading.Dispatcher.UIThread.RunJobs();
                    Missing(start, "start page", missing);
                }
                finally
                {
                    start.Close();
                }

                // the shell: without a mod (the game's records), then a mod with a change, a new item and a check
                var settings = new WorkshopSettings { GameFolder = files.Root };
                var shell = new ModShell(files.Root, settings, () => new CardsPage.CardsOptions { GameFolder = files.Root, LoadOnOpen = false });
                var window = new Window { Width = 1920, Height = 1080, Content = shell };
                try
                {
                    window.Show();
                    Avalonia.Threading.Dispatcher.UIThread.RunJobs();
                    EveryPart(shell, window, "no mod", missing);

                    shell.NewMod(Path.Combine(root, "mods", "tip-mod"), "Tip mod");
                    shell.Show(ShellPart.KindKey("enemy"));
                    shell.Records.ShowRecord(7);
                    Assert.Null(shell.Records.SetField("attributeStrength", "26"));
                    shell.Show("new:item");
                    Assert.Null(shell.Records.AddNewItem("Tip token", RecordsView.DefaultStandIn));
                    // a new saint with help of its own and a condition, so the help editor's forms and buttons are searched (its tabs
                    //   are all in the page, the hidden ones too)
                    shell.Show("new:saint");
                    Assert.Null(shell.Records.AddNewSaint("St. Tip", 81));
                    var saint = shell.Project!.AddedSaints[0].Id;
                    Assert.Null(shell.Records.SetNewSaintOwnHelp(saint, own: true));
                    Assert.Null(shell.Records.AddNewSaintBlock(saint, "if"));
                    Assert.Null(shell.Records.AddNewSaintBlock(saint, new HelpList(shell.Project.AddedSaints[0].Help!.Count - 1, HelpBranch.Else), "standing"));
                    // a card with an option whose target list is open, so the card editor's list, graph, form and picker are searched
                    shell.Show(ShellPart.CardsKey);
                    shell.CardEditor!.NewCard();
                    Assert.Null(shell.CardEditor.Edit(c => Darklands.Workshop.CardEditor.CardEdits.AddOption(c, 0)));
                    // the option with a condition, an effect and a test as phrases, a line and an encounter, the Try open (steps 3 and 4)
                    var cards = shell.CardEditor;
                    Assert.Null(cards.Edit(c => Darklands.Workshop.CardEditor.CardEdits.SetPart(c, 0, 0, "if", System.Text.Json.Nodes.JsonNode.Parse("""{"groschen":1}"""), "tip")));
                    Assert.Null(cards.Edit(c => Darklands.Workshop.CardEditor.CardEdits.SetPart(c, 0, 0, "do", System.Text.Json.Nodes.JsonNode.Parse("""{"hours":1}"""), "tip")));
                    Assert.Null(cards.Edit(c => Darklands.Workshop.CardEditor.CardEdits.SetOptionTest(c, 0, 0, true)));
                    Assert.Null(shell.Project.EditStory(s => Darklands.Workshop.CardEditor.StoryWays.AddLine(s, cards.CardShown!.Value, "inn")));
                    Assert.Null(shell.Project.EditStory(s => Darklands.Workshop.CardEditor.StoryWays.AddEncounter(s, cards.CardShown!.Value)));
                    cards.ShowTry(true);
                    shell.CardEditor.Pick(0, 0, "next");
                    shell.Check();
                    Avalonia.Threading.Dispatcher.UIThread.RunJobs();
                    EveryPart(shell, window, "mod", missing);

                    // the "…" menu, item by item
                    foreach (var item in shell.MoreMenu().Items.OfType<MenuItem>())
                    {
                        if (string.IsNullOrWhiteSpace(ToolTip.GetTip(item) as string))
                        {
                            missing.Add($"… menu: {item.Header}");
                        }
                    }
                }
                finally
                {
                    window.Close();
                }
                Assert.True(missing.Count == 0, "no tip:\n" + string.Join("\n", missing.Distinct()));
                // the search found the toolbar, the sidebars, the lists and the pages' buttons, not nothing
                Assert.True(_searched > 300, $"only {_searched} controls searched");
            }, CancellationToken.None);
        }
        finally
        {
            (WorkshopApp.GameProgramFolder, WorkshopSettings.Folder) = (programBefore, settingsBefore);
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void ATipIsPlainWordsWithTheShortcutAndNamesNoFileUnlessAsked()
    {
        var before = Tips.FileNames;
        try
        {
            Tips.FileNames = false;
            Assert.Contains("Ctrl+S", Tips.Save(true, true), StringComparison.Ordinal);
            Assert.Contains("Nothing in the game's own files changes", Tips.Save(true, true), StringComparison.Ordinal);
            Assert.Contains("Ctrl+Z", Tips.Undo(true, "a change"), StringComparison.Ordinal);
            Assert.Contains("Ctrl+Y", Tips.MenuRedo(null), StringComparison.Ordinal);
            Assert.Contains("F8", Tips.ProblemsHead, StringComparison.Ordinal);
            // greyed: the reason
            Assert.StartsWith("This page has nothing to try", Tips.Try(true, false), StringComparison.Ordinal);
            Assert.Contains("Open or make a mod first", Tips.Pack(false), StringComparison.Ordinal);
            Assert.Contains("Choose the game folder first", Tips.NeedsGame("x", false), StringComparison.Ordinal);
            // no file names until asked
            Assert.DoesNotContain(".zip", Tips.Pack(true), StringComparison.Ordinal);
            Assert.DoesNotContain(@"C:\mods", Tips.RecentMod("A", @"C:\mods\a", true), StringComparison.Ordinal);
            Tips.FileNames = true;
            Assert.Contains(".zip", Tips.Pack(true), StringComparison.Ordinal);
            Assert.Contains(@"C:\mods\a", Tips.RecentMod("A", @"C:\mods\a", true), StringComparison.Ordinal);
        }
        finally
        {
            Tips.FileNames = before;
        }
    }

    // ---- helpers ----

    // the controls searched (the test runs on the UI thread, one at a time)
    private static int _searched;

    // every part of the sidebar shown in turn, its page searched (the first record of a records page)
    private static void EveryPart(ModShell shell, Window window, string state, List<string> missing)
    {
        foreach (var part in shell.Parts.ToList())
        {
            shell.Show(part.Key);
            Avalonia.Threading.Dispatcher.UIThread.RunJobs();
            Missing(window, $"{state} › {part.Words}", missing);
        }
    }

    // the buttons, toggles, menu entries and list rows under <paramref name="root"/> (shown or in a hidden tab) with no tip, and
    //   the greyed ones whose tip would not show
    private static void Missing(Control root, string where, List<string> missing)
    {
        var controls = root.GetVisualDescendants().OfType<Control>()
            .Concat(root.GetLogicalDescendants().OfType<Control>())
            // not the parts of a control's own template (a scroll bar's arrows, a box's spinner), nor the choices of a drop-down list
            //   (their words are the choice)
            .Where(c => c is Button or ToggleButton or MenuItem or ListBoxItem && c is not ComboBoxItem && c.TemplatedParent is null)
            .Distinct();
        foreach (var control in controls)
        {
            _searched++;
            var tip = ToolTip.GetTip(control) as string;
            if (string.IsNullOrWhiteSpace(tip))
            {
                missing.Add($"{where}: {control.GetType().Name} '{Tips.WordsOf(control) ?? control.Name ?? "?"}'");
            }
            else if (!control.IsEnabled && !ToolTip.GetShowOnDisabled(control))
            {
                missing.Add($"{where}: greyed {control.GetType().Name} '{Tips.WordsOf(control)}' hides its tip");
            }
        }
    }
}
