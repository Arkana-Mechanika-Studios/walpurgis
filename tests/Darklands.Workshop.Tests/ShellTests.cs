using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.VisualTree;
using Darklands.Content.Records;
using Darklands.Workshop.RecordsPage;
using Darklands.Workshop.Shell;

namespace Darklands.Workshop.Tests;

/// <summary>
/// The mod shell of release 1.3 (the review of the Workshop's pages, WSUI-1 to WSUI-6): its sidebar of the mod's parts with their
/// counts and change marks, its header (breadcrumb, unsaved pill), the problems panel and the status bar, the record page's tabs and
/// plain labels, the per-field "was X · undo", the undo history with Change many as one step, and Change many's preview.
/// </summary>
[Collection(WorkshopWindowTests.Collection)]
public sealed class ShellTests
{
    // ---- the parts and the header ----

    [Fact]
    public async Task TheSidebarListsTheModsPartsAndTheHeaderSaysWhereOneIs()
    {
        if (GameFolder.Files is not { } files)
        {
            return;
        }
        await InTempFolder("dl-shell-parts", async root =>
        {
            await WorkshopWindowTests.Session.Value.Dispatch(() =>
            {
                var shell = Shell(files.Root, root, out var window);
                try
                {
                    // no mod: the game's records and cards, read only
                    Assert.Null(shell.Project);
                    Assert.All(shell.Parts, p => Assert.Equal(ShellPart.GameGroup, p.Group));
                    Assert.Equal(ShellPart.KindKey("item"), shell.Current);
                    Assert.Equal("The game › Items › read only", shell.Breadcrumb);

                    // a new mod: the Overview, the story, the new things, the changes, pictures and sounds
                    shell.NewMod(Path.Combine(root, "mods", "my-mod"), "My mod");
                    Assert.Equal(ShellPart.OverviewKey, shell.Current);
                    Assert.Equal("Mods › My mod", shell.Breadcrumb);
                    Assert.Equal(
                        ["", ShellPart.StoryGroup, ShellPart.NewGroup, ShellPart.ChangesGroup, ShellPart.MediaGroup],
                        shell.Parts.Select(p => p.Group).Distinct());
                    Assert.Equal(["Places", "Items", "Saints", "Enemy types", "Potions"], shell.Parts.Where(p => p.Group == ShellPart.NewGroup).Select(p => p.Words));
                    Assert.All(shell.Parts, p => Assert.Equal("", p.Count));
                    Assert.Equal("", shell.UnsavedWords);

                    // a change: the part's "1 changed", the header's pill, the breadcrumb of the part
                    shell.Show(ShellPart.KindKey("enemy"));
                    Assert.Equal("Mods › My mod › Changes › Enemy types", shell.Breadcrumb);
                    shell.Records.ShowRecord(7);
                    Assert.Null(shell.Records.SetField("attributeStrength", "26"));
                    var enemies = shell.Parts.Single(p => p.Key == ShellPart.KindKey("enemy"));
                    Assert.Equal(("1 changed", true), (enemies.Count, enemies.Changed));
                    Assert.Equal("1 change not saved", shell.UnsavedWords);
                    shell.Save();
                    Assert.Equal("", shell.UnsavedWords);
                    Assert.StartsWith("Saved", shell.StatusText, StringComparison.Ordinal);

                    // a new item: its part counts it, its list shows it
                    shell.Show("new:item");
                    Assert.Null(shell.Records.AddNewItem("Shrine token", RecordsView.DefaultStandIn));
                    Assert.Equal("1", shell.Parts.Single(p => p.Key == "new:item").Count);
                    Assert.Equal(["my-mod:shrine-token"], shell.Records.ListedNew);
                    Assert.Equal("my-mod:shrine-token", shell.Records.ShownNew);

                    // the state and the road are pages of their own; pictures and sounds the media pages on the same mod
                    shell.Show(ShellPart.StateKey);
                    Assert.True(shell.Records.StateShown);
                    shell.Show(ShellPart.PicturesKey);
                    Assert.Same(shell.Pictures, shell.Page);
                    Assert.Same(shell.Project, shell.Pictures!.Project);
                }
                finally
                {
                    window.Close();
                }
            }, CancellationToken.None);
        });
    }

    // ---- WSUI-1: the problems panel, the marks, the status bar ----

    [Fact]
    public void AFindingsPlaceIsItsPartItsRecordAndItsField()
    {
        Assert.Equal(new ProblemPlace(ShellPart.KindKey("city"), 3, Field: "shopBlacksmith"),
            ProblemPlace.Of(new RecordFinding("records/cities.json", "city:3 shopBlacksmith", "is 300; it must be from 0 to 127"), "m"));
        Assert.Equal(new ProblemPlace("new:item", NewId: "m:pilgrim-staff", Field: "value"),
            ProblemPlace.Of(new RecordFinding("records/items.json", "m:pilgrim-staff value", "too dear"), "m"));
        Assert.Equal(ShellPart.PicturesKey, ProblemPlace.Of(new RecordFinding("pictures/road.png", "", "too small"), "m").Part);
        Assert.Equal(ShellPart.SoundsKey, ProblemPlace.Of(new RecordFinding("sound/bell.ogg", "", "cannot be read"), "m").Part);
        Assert.Equal(ShellPart.CardsKey, ProblemPlace.Of(new RecordFinding("mod.json", "card 367, page \"fight\"", "no such page"), "m").Part);
        Assert.Equal(ShellPart.OverviewKey, ProblemPlace.Of(new RecordFinding("mod.json", "", "no version"), "m").Part);
    }

    [Fact]
    public void ALinesLevelFollowsItsColourAndAReportSplitsItsLines()
    {
        Assert.Equal(MessageLevel.Mistake, ShellMessage.LevelOf("Not saved: denied", WorkshopTheme.Bad));
        Assert.Equal(MessageLevel.Note, ShellMessage.LevelOf("Note: no description", WorkshopTheme.Warn));
        Assert.Equal(MessageLevel.Warning, ShellMessage.LevelOf("Also changed: 7 types", WorkshopTheme.Warn));
        Assert.Equal(MessageLevel.Done, ShellMessage.LevelOf("Packed: a.zip", WorkshopTheme.Ok));
        Assert.Equal(MessageLevel.Listing, ShellMessage.LevelOf("  card 367: …", WorkshopTheme.Muted));
        Assert.Equal(MessageLevel.Quiet, ShellMessage.LevelOf("Saved: 3 field(s)", WorkshopTheme.Muted));
        var report = new ShellReport(
        [
            new ShellMessage("The check found 1 mistake(s).", MessageLevel.Quiet),
            new ShellMessage("records/items.json: item:20 value: too dear", MessageLevel.Mistake, new ProblemPlace(ShellPart.KindKey("item"), 20)),
            new ShellMessage("  spec 1; kinds: records", MessageLevel.Listing),
        ], IsCheck: true);
        Assert.Equal("The check found 1 mistake(s).", report.Headline?.Text);
        Assert.Equal(MessageLevel.Mistake, Assert.Single(report.Problems).Level);
        Assert.Equal(["spec 1; kinds: records"], report.Listing);
    }

    [Fact]
    public async Task ACheckFillsTheProblemsPanelAndAClickGoesThere()
    {
        if (GameFolder.Files is not { } files)
        {
            return;
        }
        await InTempFolder("dl-shell-problems", async root =>
        {
            await WorkshopWindowTests.Session.Value.Dispatch(() =>
            {
                var shell = Shell(files.Root, root, out var window);
                try
                {
                    var folder = Path.Combine(root, "mods", "checked");
                    shell.NewMod(folder);

                    // a brand-new mod no longer warns about itself: its placeholders are on the Overview's to-do list, not problems
                    shell.Check();
                    Assert.Empty(shell.ProblemsPanel.Problems);
                    // ... and is never told that the game plays it: the game leaves an empty mod out
                    Assert.StartsWith("The mod holds nothing yet", shell.StatusText, StringComparison.Ordinal);
                    Assert.Equal("none: the last check found nothing", shell.ProblemsPanel.CountWords);
                    Assert.NotEmpty(shell.Project!.AboutNotes());
                    Assert.DoesNotContain(shell.Records.Status, l => l.Contains("still to be written", StringComparison.Ordinal));

                    // a mistake made in the file by hand: listed with its place, marked beside its record, the Check counted
                    shell.Show(ShellPart.KindKey("city"));
                    shell.Records.ShowRecord(3);
                    Assert.Null(shell.Records.SetField("shopBlacksmith", "30"));
                    shell.Save();
                    var cities = Path.Combine(folder, "records", "cities.json");
                    File.WriteAllText(cities, File.ReadAllText(cities).Replace("\"shopBlacksmith\": 30", "\"shopBlacksmith\": 300", StringComparison.Ordinal));
                    Assert.Single(shell.Records.RunCheck());
                    var problem = shell.ProblemsPanel.Problems.Single(p => p.Level == MessageLevel.Mistake);
                    Assert.Equal(new ProblemPlace(ShellPart.KindKey("city"), 3, Field: "shopBlacksmith"), problem.Place);
                    Assert.Equal("Cities › no. 3 · shopBlacksmith", ProblemsPanel.Where(problem));
                    Assert.True(shell.ProblemsPanel.IsOpen);
                    Assert.Contains(shell.Records.Problems, p => p.Place?.Record == 3);
                    Assert.Contains("1 mistake", shell.ProblemsPanel.CountWords, StringComparison.Ordinal);
                    // the status bar says the verdict, not the problem
                    Assert.StartsWith("The check of the files as saved found 1 mistake(s)", shell.StatusText, StringComparison.Ordinal);

                    // a click on it: the part, the record
                    shell.Show(ShellPart.OverviewKey);
                    Avalonia.LogicalTree.LogicalExtensions.GetLogicalDescendants(shell.ProblemsPanel).OfType<Button>().First(b => b.IsEnabled && b.Content is DockPanel)
                        .RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
                    Assert.Equal(ShellPart.KindKey("city"), shell.Current);
                    Assert.Equal(3, shell.Records.Shown?.Index);
                    // F8 folds the panel
                    shell.ProblemsPanel.Toggle();
                    Assert.False(shell.ProblemsPanel.IsOpen);
                }
                finally
                {
                    window.Close();
                }
            }, CancellationToken.None);
        });
    }

    /// <summary>
    /// WSUI-13: the problems panel and the Overview say when Check last ran; once the mod changes after it they add "changes since"
    /// with "Check again", which checks the mod again. Before any Check the panel says "not checked yet".
    /// </summary>
    [Fact]
    public async Task ThePanelAndTheOverviewSayWhenCheckRanAndOfferToCheckAgainAfterAChange()
    {
        if (GameFolder.Files is not { } files)
        {
            return;
        }
        await InTempFolder("dl-shell-check-time", async root =>
        {
            await WorkshopWindowTests.Session.Value.Dispatch(() =>
            {
                var shell = Shell(files.Root, root, out var window);
                try
                {
                    shell.NewMod(Path.Combine(root, "mods", "timed"));
                    Assert.Equal("not checked yet", shell.ProblemsPanel.CountWords);
                    Assert.Equal("", shell.ProblemsPanel.CheckTimeWords);
                    Assert.False(shell.ProblemsPanel.OffersCheckAgain);

                    var before = DateTime.Now;
                    shell.Check();
                    Assert.Matches(@"^Check ran at \d\d:\d\d$", shell.ProblemsPanel.CheckTimeWords);
                    Assert.InRange(shell.Project!.CheckedAt!.Value, before, DateTime.Now);
                    Assert.False(shell.ProblemsPanel.OffersCheckAgain);
                    Assert.Contains(Texts(shell), t => t.StartsWith("Check ran at ", StringComparison.Ordinal));

                    // a change after it: "changes since" and Check again, on the panel and on the Overview
                    shell.Show(ShellPart.KindKey("enemy"));
                    shell.Records.ShowRecord(7);
                    Assert.Null(shell.Records.SetField("attributeStrength", "26"));
                    Assert.Matches(@"^Check ran at \d\d:\d\d · changes since:$", shell.ProblemsPanel.CheckTimeWords);
                    Assert.True(shell.ProblemsPanel.OffersCheckAgain);
                    shell.Show(ShellPart.OverviewKey);
                    Assert.Contains(Texts(shell), t => t.Contains("the problems listed may be out of date", StringComparison.Ordinal));
                    var again = Avalonia.LogicalTree.LogicalExtensions.GetLogicalDescendants(shell.ProblemsPanel).OfType<Button>()
                        .Single(b => Tips.WordsOf(b) == "Check again");
                    Assert.Equal(Tips.CheckAgain, ToolTip.GetTip(again));

                    // Check again: the mod is saved and checked, nothing changed since
                    again.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
                    Assert.False(shell.Project.Dirty);
                    Assert.False(shell.Project.ChangedSinceCheck);
                    Assert.False(shell.ProblemsPanel.OffersCheckAgain);
                    Assert.Matches(@"^Check ran at \d\d:\d\d$", shell.ProblemsPanel.CheckTimeWords);
                }
                finally
                {
                    window.Close();
                }
            }, CancellationToken.None);
        });

        // the words of every text block shown in the shell
        static List<string> Texts(ModShell shell) =>
            [.. Avalonia.LogicalTree.LogicalExtensions.GetLogicalDescendants(shell).OfType<TextBlock>().Select(t => t.Text ?? "")];
    }

    // ---- WSUI-6: change marks and the undo history ----

    [Fact]
    public async Task EveryChangeIsAStepOfTheHistoryAndChangeManyIsOne()
    {
        if (GameFolder.Files is not { } files)
        {
            return;
        }
        await InTempFolder("dl-shell-undo", async root =>
        {
            await WorkshopWindowTests.Session.Value.Dispatch(() =>
            {
                var shell = Shell(files.Root, root, out var window);
                try
                {
                    shell.NewMod(Path.Combine(root, "mods", "undo"));
                    var project = shell.Project!;
                    var items = RecordCatalogue.Kind("item")!;
                    var value = items.Field("value")!;
                    var game = project.GameValue(items, 20, value);
                    shell.Show(ShellPart.KindKey("item"));
                    shell.Records.ShowRecord(20);

                    Assert.Null(shell.Records.SetField("value", (game + 10).ToString(System.Globalization.CultureInfo.InvariantCulture)));
                    var weight = project.GameValue(items, 20, items.Field("weight")!) + 1;
                    Assert.Null(shell.Records.SetField("weight", weight.ToString(System.Globalization.CultureInfo.InvariantCulture)));
                    Assert.Equal(2, project.UndoSteps.Count);
                    Assert.Equal(2, project.UnsavedChanges);
                    Assert.Equal(2, project.ChangedFields(items, 20));
                    Assert.StartsWith("Weight", project.UndoLabel, StringComparison.Ordinal);

                    // Ctrl+Z takes the weight back, Ctrl+Y makes it again
                    Assert.StartsWith("Weight", shell.Undo(), StringComparison.Ordinal);
                    Assert.Null(project.Value(items, 20, items.Field("weight")!));
                    Assert.Equal(game + 10, project.Value(items, 20, value));
                    Assert.StartsWith("Weight", shell.Redo(), StringComparison.Ordinal);
                    Assert.Equal(weight, project.Value(items, 20, items.Field("weight")!));

                    // the field's "undo": back to the game's value, one step more
                    Assert.Null(shell.Records.SetField("weight", ""));
                    Assert.Null(project.Value(items, 20, items.Field("weight")!));
                    Assert.Equal(3, project.UndoSteps.Count);

                    // Change many: one step for all the records it changed; undone at once
                    shell.Records.FindChild<TextBox>()!.Text = "sword";
                    Avalonia.Threading.Dispatcher.UIThread.RunJobs();
                    var swords = shell.Records.Listed.Count;
                    Assert.True(swords > 1);
                    Assert.True(shell.Records.ChangeMany("value", 25) > 1);
                    Assert.Equal(4, project.UndoSteps.Count);
                    Assert.StartsWith("Change many: Value +25% on", project.UndoLabel, StringComparison.Ordinal);
                    Assert.True(project.ChangedRecords(items) > 1);
                    shell.Undo();
                    Assert.Equal(1, project.ChangedRecords(items));
                    Assert.Equal(game + 10, project.Value(items, 20, value));

                    // saved: nothing unsaved; an undo after the save is a change not saved again
                    shell.Save();
                    Assert.False(project.Dirty);
                    shell.Undo();
                    Assert.True(project.Dirty);
                    Assert.Equal(1, project.UnsavedChanges);
                }
                finally
                {
                    window.Close();
                }
            }, CancellationToken.None);
        });
    }

    [Fact]
    public async Task AChangedFieldSaysWasAndOffersUndo()
    {
        if (GameFolder.Files is not { } files)
        {
            return;
        }
        await InTempFolder("dl-shell-was", async root =>
        {
            await WorkshopWindowTests.Session.Value.Dispatch(() =>
            {
                var shell = Shell(files.Root, root, out var window);
                try
                {
                    shell.NewMod(Path.Combine(root, "mods", "was"));
                    var enemies = RecordCatalogue.Kind("enemy")!;
                    var strength = enemies.Field("attributeStrength")!;
                    var game = shell.Project!.GameValue(enemies, 7, strength);
                    shell.Show(ShellPart.KindKey("enemy"));
                    shell.Records.ShowRecord(7);
                    Assert.Null(shell.Records.SetField("attributeStrength", (game + 11).ToString(System.Globalization.CultureInfo.InvariantCulture)));
                    Avalonia.Threading.Dispatcher.UIThread.RunJobs();
                    var words = shell.Records.GetVisualDescendants().OfType<TextBlock>().Select(t => t.Text ?? "").ToList();
                    Assert.Contains($"was {strength.Spot!.Show(game)}", words);
                    Assert.Contains("undo", words);
                    Assert.Contains("changed: 1 field", words);
                    Assert.Contains("● 1 field", words);
                    // the field's undo link puts the game's value back
                    shell.Records.GetVisualDescendants().OfType<Button>().First(b => b.Content is TextBlock { Text: "undo" })
                        .RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
                    Assert.Null(shell.Project.Value(enemies, 7, strength));
                }
                finally
                {
                    window.Close();
                }
            }, CancellationToken.None);
        });
    }

    // ---- WSUI-5: Change many with a preview ----

    [Fact]
    public async Task ChangeManyShowsAPreviewAndAppliesWhatItShowed()
    {
        if (GameFolder.Files is not { } files)
        {
            return;
        }
        await InTempFolder("dl-shell-many", async root =>
        {
            await WorkshopWindowTests.Session.Value.Dispatch(() =>
            {
                var shell = Shell(files.Root, root, out var window);
                try
                {
                    shell.NewMod(Path.Combine(root, "mods", "many"));
                    var items = RecordCatalogue.Kind("item")!;
                    shell.Show(ShellPart.KindKey("item"));
                    shell.Records.FindChild<TextBox>()!.Text = "sword";
                    Avalonia.Threading.Dispatcher.UIThread.RunJobs();
                    Assert.DoesNotContain(shell.Records.ManyFields, f => f.Spot!.Bits || f.Spot.IsItem);

                    var dialog = new ChangeManyDialog(shell.Records);
                    dialog.Choose("value", 10);
                    Assert.Equal(shell.Records.Listed.Count, dialog.Rows.Count);
                    Assert.All(dialog.Rows, r => Assert.Equal(Math.Min(items.Field("value")!.Spot!.Max, (long)Math.Round(shell.Project!.GameValue(items, r.Index, items.Field("value")!) * 1.1, MidpointRounding.AwayFromZero)), r.New));
                    // nothing changed until Apply
                    Assert.Equal(0, shell.Project!.ChangedRecords(items));
                    dialog.Apply();
                    Assert.Equal(("value", 10.0), dialog.Choice);
                    shell.Records.ChangeMany(dialog.Choice!.Value.Field, dialog.Choice.Value.Percent);
                    Assert.All(dialog.Rows.Where(r => r.Now != r.New), r => Assert.Equal(r.New, shell.Project.Value(items, r.Index, items.Field("value")!)));

                    // enemy types: the types not listed that change too are said before Apply
                    shell.Show(ShellPart.KindKey("enemy"));
                    shell.Records.FindChild<TextBox>()!.Text = "Bandit";
                    Avalonia.Threading.Dispatcher.UIThread.RunJobs();
                    Assert.NotEmpty(shell.Records.ManyAlsoChanged());
                }
                finally
                {
                    window.Close();
                }
            }, CancellationToken.None);
        });
    }

    // ---- WSUI-4: plain labels, tabs, file names ----

    [Fact]
    public void EveryFieldHasAPlainLabelAGroupAndHelp()
    {
        foreach (var kind in RecordCatalogue.Kinds)
        {
            foreach (var field in kind.Fields)
            {
                var placed = FieldLabels.Of(kind, field);
                Assert.False(string.IsNullOrWhiteSpace(placed.Label));
                Assert.False(string.IsNullOrWhiteSpace(placed.Group));
                var (help, details) = FieldLabels.Help(kind, field);
                Assert.EndsWith(".", help, StringComparison.Ordinal);
                Assert.StartsWith(field.Name + " · ", details, StringComparison.Ordinal);
            }
            // every field shown is in a group of its tab, once
            var shown = new[] { FieldLabels.MainTab, FieldLabels.WeaponsTab }.SelectMany(t => FieldLabels.Groups(kind, t)).SelectMany(g => g.Fields).ToList();
            Assert.Equal(shown.Count, shown.Distinct().Count());
            Assert.Equal(kind.Fields.Count(f => !FieldLabels.Of(kind, f).Hidden), shown.Count);
        }
        var items = RecordCatalogue.Kind("item")!;
        Assert.Equal("Price (pfennigs)", FieldLabels.Of(items, items.Field("value")!).Label);
        Assert.True(FieldLabels.Of(items, items.Field("unnamed1")!).Hidden);
        var enemies = RecordCatalogue.Kind("enemy")!;
        Assert.Equal(("Strength", "Body"), (FieldLabels.Of(enemies, enemies.Field("attributeStrength")!).Label, FieldLabels.Of(enemies, enemies.Field("attributeStrength")!).Group));
        Assert.Equal(FieldLabels.WeaponsTab, FieldLabels.Of(enemies, enemies.Field("weapon1")!).Tab);
        Assert.Equal("from the next battle", FieldLabels.When(FieldEffect.NextBattle));
        Assert.Equal("", FieldLabels.When(FieldEffect.RunningGame));
    }

    [Fact]
    public async Task ARecordsPageHasTabsAndTheFileNamesOnlyWhenAsked()
    {
        if (GameFolder.Files is not { } files)
        {
            return;
        }
        await InTempFolder("dl-shell-tabs", async root =>
        {
            await WorkshopWindowTests.Session.Value.Dispatch(() =>
            {
                var shell = Shell(files.Root, root, out var window);
                try
                {
                    shell.NewMod(Path.Combine(root, "mods", "tabs"));
                    shell.Show(ShellPart.KindKey("enemy"));
                    shell.Records.ShowRecord(7);
                    Assert.Equal(["Fighting numbers", "Weapons and armour", "The sheet in battle", "Battle figures", "All fields"], shell.Records.Tabs.Where(t => !t.StartsWith("In the mod", StringComparison.Ordinal)));
                    Avalonia.Threading.Dispatcher.UIThread.RunJobs();
                    bool Visible(string text) => shell.Records.GetVisualDescendants().OfType<TextBlock>().Any(t => t.Text == text && t.IsEffectivelyVisible);
                    Assert.True(Visible("Strength"));
                    Assert.False(Visible("attributeStrength"));
                    // All fields: the file names
                    shell.Records.ShowTab("all");
                    Avalonia.Threading.Dispatcher.UIThread.RunJobs();
                    Assert.True(Visible("attributeStrength"));
                    // the setting: under every label
                    shell.Records.ShowTab(FieldLabels.MainTab);
                    shell.ShowFileNames(true);
                    Avalonia.Threading.Dispatcher.UIThread.RunJobs();
                    Assert.True(Visible("attributeStrength"));
                    shell.ShowFileNames(false);
                    // the other kinds' second tabs
                    shell.Show(ShellPart.KindKey("formula"));
                    Assert.Contains("On the alchemy screen", shell.Records.Tabs);
                    shell.Show(ShellPart.KindKey("saint"));
                    Assert.Contains("Feast day and chance", shell.Records.Tabs);
                }
                finally
                {
                    window.Close();
                }
            }, CancellationToken.None);
        });
    }

    // ---- WSUI-3: contrast and sizes ----

    [Fact]
    public async Task HelpTextReadsAtFourAndAHalfToOneAndWordsAreNotTiny()
    {
        // the colours and the sizes: words of a hint are made by the controls' thread
        var (size, colour) = await WorkshopWindowTests.Session.Value.Dispatch(() =>
        {
            var tiny = CardsPage.CardsUi.Words("words", 10.5, WorkshopTheme.Faint);
            return (tiny.FontSize, ((Avalonia.Media.ISolidColorBrush)tiny.Foreground!).Color);
        }, CancellationToken.None);
        Assert.Equal(WorkshopTheme.SmallestText, size);
        Assert.Equal(WorkshopTheme.Helper, colour);
        foreach (var background in new[] { WorkshopTheme.Bg, WorkshopTheme.Side, WorkshopTheme.Surface, WorkshopTheme.Raised })
        {
            Assert.True(WorkshopTheme.Contrast(WorkshopTheme.Helper, background) >= 4.5, $"Helper on {background}");
            Assert.True(WorkshopTheme.Contrast(WorkshopTheme.Muted, background) >= 4.5, $"Muted on {background}");
            Assert.True(WorkshopTheme.Contrast(WorkshopTheme.Text, background) >= 4.5, $"Text on {background}");
        }
        // the faint colour is for disabled things only: asked for words, they get the helper colour
        Assert.True(WorkshopTheme.Contrast(WorkshopTheme.Faint, WorkshopTheme.Bg) < 4.5);
        Assert.Equal(WorkshopTheme.Helper, CardsPage.CardsUi.Readable(WorkshopTheme.Faint));
    }

    // ---- helpers ----

    // the shell alone in a window of 1920x1080, its settings in the test's folder
    private static ModShell Shell(string game, string root, out Window window)
    {
        var settings = new WorkshopSettings { GameFolder = game };
        var shell = new ModShell(game, settings, () => new CardsPage.CardsOptions { GameFolder = game, LoadOnOpen = false });
        window = new Window { Width = 1920, Height = 1080, Content = shell };
        window.Show();
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        return shell;
    }

    // a temporary folder for the test's mods and settings (the Workshop's own folders put back after)
    private static async Task InTempFolder(string name, Func<string, Task> run)
    {
        var root = Directory.CreateTempSubdirectory(name).FullName;
        var (programBefore, settingsBefore) = (WorkshopApp.GameProgramFolder, WorkshopSettings.Folder);
        try
        {
            WorkshopApp.GameProgramFolder = root;
            WorkshopSettings.Folder = Path.Combine(root, "workshop-settings");
            await run(root);
        }
        finally
        {
            (WorkshopApp.GameProgramFolder, WorkshopSettings.Folder) = (programBefore, settingsBefore);
            Directory.Delete(root, recursive: true);
        }
    }
}
