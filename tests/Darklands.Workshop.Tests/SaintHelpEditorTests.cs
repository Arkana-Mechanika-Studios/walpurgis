using System.Text.Json.Nodes;
using Avalonia.Controls;
using Avalonia.LogicalTree;
using Darklands.Content.Records;
using Darklands.Core.Characters;
using Darklands.Core.Rules;
using Darklands.Workshop.RecordsPage;
using Darklands.Workshop.Shell;
using Attribute = Darklands.Core.Characters.Attribute;
using Block = Darklands.Core.Rules.SaintHelpBlock;

namespace Darklands.Workshop.Tests;

/// <summary>
/// The help editor of a new saint on the Workshop's layout (decisions SAINTS-1, SAINTS-Q6, SAINTS-Q7; WSUI-1, WSUI-4, WSUI-6; the
/// review's mock-up 04): the block forms say every block the game's saints use as a sentence and give back what the check reads; the
/// edits find, move, remove, add and wrap blocks in the saint's own list and in a condition's two; on the page a help is built from
/// blocks and a condition with its "otherwise", started from a game saint, given and taken a base, refused with the check's words beside
/// the block, its notes listed in the problems panel with a click going to the Help tab, and every change one step of the undo
/// history. No game text is written here.
/// </summary>
[Collection(WorkshopWindowTests.Collection)]
public sealed class SaintHelpEditorTests
{
    private const int Raphael = 81, Agnes = 2, Agatha = 0;

    // the names the form shows, without a game: numbered
    private static readonly HelpNames NoNames = new(
        [.. Enumerable.Range(0, 200).Select(i => $"item {i}")], [.. Enumerable.Range(0, 136).Select(i => $"saint {i}")],
        [.. Enumerable.Range(0, 90).Select(i => $"city {i}")], [("m:other", "St. Other")]);

    [Fact]
    public void APathIsWrittenAndReadAsTheCheckWritesIt()
    {
        Assert.Equal("help[2]", HelpPath.At(2).ToString());
        Assert.Equal("help[2].else[1]", HelpPath.Inside(2, HelpBranch.Else, 1).ToString());
        Assert.Equal("help[3].help[0]", HelpPath.Inside(3, HelpBranch.Then, 0).ToString());
        Assert.Equal(HelpPath.At(2), HelpPath.Parse("m:saint help[2]"));
        Assert.Equal(HelpPath.Inside(2, HelpBranch.Else, 1), HelpPath.Parse("m:saint help[2].else[1]"));
        Assert.Equal(HelpPath.Inside(3, HelpBranch.Then, 0), HelpPath.Parse("help[3].help[0]"));
        Assert.Null(HelpPath.Parse("m:saint help"));
        Assert.Null(HelpPath.Parse("m:saint name"));
        // the problems' places: a block, the help as a whole, nothing
        Assert.Equal("help[1].else[0]", ProblemPlace.HelpIn("m:saint help[1].else[0]"));
        Assert.Equal("help", ProblemPlace.HelpIn("m:saint help"));
        Assert.Null(ProblemPlace.HelpIn("m:saint feastDay"));
    }

    [Fact]
    public void TheEditsChangeOneListAndLeaveTheOthers()
    {
        var raise = new Block.RaiseAttribute(Attribute.Endurance, 4, 8);
        var heal = new Block.Heal(Attribute.Endurance, 30);
        var blessing = new Block.TravelBlessing();
        IReadOnlyList<Block> help = [raise, new Block.Condition(HelpCondition.Woman, [heal], [])];

        // added to the condition's "otherwise", then to its "help"; the saint's own list is as it was
        help = SaintHelpEdits.Add(help, new HelpList(1, HelpBranch.Else), blessing);
        help = SaintHelpEdits.Add(help, new HelpList(1, HelpBranch.Then), raise);
        var condition = Assert.IsType<Block.Condition>(help[1]);
        Assert.Equal([heal, raise], condition.Help);
        Assert.Equal([blessing], condition.Else);
        Assert.Same(raise, help[0]);

        // moved within its list (and not past its ends), read back by its path
        help = SaintHelpEdits.Move(help, HelpPath.Inside(1, HelpBranch.Then, 1), -1);
        Assert.Equal([raise, heal], ((Block.Condition)help[1]).Help);
        Assert.Equal(help, SaintHelpEdits.Move(help, HelpPath.At(1), 1));
        Assert.Same(heal, SaintHelpEdits.Get(help, HelpPath.Inside(1, HelpBranch.Then, 1)));

        // replaced, removed, the condition asked otherwise, the saint's own block wrapped (a condition is never wrapped)
        help = SaintHelpEdits.Set(help, HelpPath.Inside(1, HelpBranch.Else, 0), heal);
        Assert.Same(heal, ((Block.Condition)help[1]).Else[0]);
        help = SaintHelpEdits.Remove(help, HelpPath.Inside(1, HelpBranch.Then, 0));
        Assert.Equal([heal], ((Block.Condition)help[1]).Help);
        help = SaintHelpEdits.SetCondition(help, 1, HelpCondition.OpenCountry);
        Assert.Equal(HelpCondition.OpenCountry, ((Block.Condition)help[1]).If);
        help = SaintHelpEdits.Wrap(help, 0, HelpCondition.AbleWoman);
        var wrapped = Assert.IsType<Block.Condition>(help[0]);
        Assert.Equal((HelpCondition.AbleWoman, 1, 0), (wrapped.If, wrapped.Help.Count, wrapped.Else.Count));
        Assert.Same(help, SaintHelpEdits.Wrap(help, 0, HelpCondition.Woman));
    }

    /// <summary>
    /// Every block of every game saint's help (all 136 written out) is shown as a form, and the form's object reads back as the very
    /// block: so every block a modder starts from can be changed on the page.
    /// </summary>
    [Fact]
    public void EveryBlockOfTheGameSaintsIsAFormThatReadsBackAsItself()
    {
        var blocks = Enumerable.Range(0, SaintTable.Count).SelectMany(s => GameSaintHelp.Of(s))
            .SelectMany(b => b is Block.Condition c ? c.Help.Concat(c.Else) : [b])
            .Concat(SaintHelpText.Keys.Where(k => k != "if").Select(SaintHelpText.Example)).ToList();
        foreach (var block in blocks)
        {
            var json = SaintHelpForm.Json(block);
            var pieces = SaintHelpForm.Pieces(json, NoNames);
            Assert.NotEmpty(pieces);
            Assert.IsType<HelpWords>(pieces[0]);
            // each field of the form is the file's, or one of the form's own for the standing
            foreach (var field in pieces.Select(FieldOf).OfType<string>())
            {
                Assert.True(json.ContainsKey(field) || field.StartsWith('~') || field == "hours", $"{SaintHelpText.Write(block)}: {field}");
            }
            // a choice shows the value the block has
            foreach (var choice in pieces.OfType<HelpChoice>())
            {
                Assert.Contains(choice.Options, o => o.Value == choice.Selected);
            }
            Assert.Equal(SaintHelpText.Write(block), SaintHelpText.Write(Assert.IsAssignableFrom<Block>(SaintHelpForm.Read(json, "m", out var problem))));
            Assert.Null(problem);
        }
    }

    [Fact]
    public void AChangedFieldPutsRightTheFieldsThatHangOnIt()
    {
        // a skill's raise for two days made an attribute's: no hours, the range within the attribute's limits
        var skill = SaintHelpForm.Json(new Block.RaiseSkill(Skill.Woodwise, 70, 120, 48));
        var attribute = SaintHelpForm.Change(skill, "raise", JsonValue.Create("Charisma"));
        Assert.Equal(new Block.RaiseAttribute(Attribute.Charisma, 59, 60), SaintHelpForm.Read(attribute, "m", out _));
        Assert.True(skill.ContainsKey("hours"), "the block given is left as it is");
        // the weapon skills take one exact number
        var exact = SaintHelpForm.Change(SaintHelpForm.Json(new Block.RaiseWeaponSkillsBy(20)), "by", JsonValue.Create(25));
        Assert.Equal(new Block.RaiseWeaponSkillsBy(25), SaintHelpForm.Read(exact, "m", out _));

        // a protection's numbers follow its kind
        var fire = SaintHelpForm.Json(new Block.FireProtection(90, 50));
        Assert.Equal(new Block.Firewall(20), SaintHelpForm.Read(SaintHelpForm.Change(fire, "protect", JsonValue.Create("firewall")), "m", out _));
        Assert.Equal(new Block.TravelWeek(true), SaintHelpForm.Read(SaintHelpForm.Change(fire, "protect", JsonValue.Create("woods-travel")), "m", out _));

        // a standing's way and range give the game's pair; where it counts is one field of the file or none
        var standing = SaintHelpForm.Json(new Block.Standing(10, 20));
        var falls = SaintHelpForm.Change(standing, SaintHelpForm.StandingWay, JsonValue.Create("falls"));
        Assert.Equal(SaintHelpText.Write(new Block.Standing(-10, -20)), SaintHelpText.Write(SaintHelpForm.Read(falls, "m", out _)!));
        var range = SaintHelpForm.Change(falls, SaintHelpForm.StandingRange, new JsonArray(2, 5));
        Assert.Equal(SaintHelpText.Write(new Block.Standing(-2, -6)), SaintHelpText.Write(SaintHelpForm.Read(range, "m", out _)!));
        var inCity = SaintHelpForm.Change(standing, SaintHelpForm.StandingWhere, JsonValue.Create("onlyIn"));
        Assert.Equal(new Block.StandingOnlyIn(0, 10, 20), SaintHelpForm.Read(inCity, "m", out _));
        var cities = SaintHelpForm.Change(SaintHelpForm.Change(standing, SaintHelpForm.StandingWhere, JsonValue.Create("onlyAt")), "onlyAt", new JsonArray("city:3", "city:12"));
        Assert.Equal(SaintHelpText.Write(new Block.Standing(10, 20, [3, 12])), SaintHelpText.Write(SaintHelpForm.Read(cities, "m", out _)!));
        Assert.Equal(SaintHelpText.Write(new Block.Standing(10, 20)), SaintHelpText.Write(SaintHelpForm.Read(SaintHelpForm.Change(inCity, SaintHelpForm.StandingWhere, JsonValue.Create("")), "m", out _)!));

        // a gift for anyone: the kind it tests taken out
        var gift = SaintHelpForm.Change(SaintHelpForm.Json(new Block.Give(3, 0x1)), "ifNoneOf", JsonValue.Create(""));
        Assert.Equal(new Block.Give(3, 0), SaintHelpForm.Read(gift, "m", out _));

        // what the check would refuse is refused with its words
        var wrong = SaintHelpForm.Change(SaintHelpForm.Json(new Block.RaiseAttribute(Attribute.Endurance, 4, 8)), "by", new JsonArray(8, 8));
        Assert.Null(SaintHelpForm.Read(wrong, "m", out var problem));
        Assert.Contains("most above least", problem, StringComparison.Ordinal);
    }

    /// <summary>
    /// On the page: a new saint is given help of its own; a block added and changed through its form's fields, a condition with its
    /// "otherwise" built, a number out of its limits refused with the check's words under the block; started from St. Agnes's help;
    /// its base taken away (the five numbers written in) and given back; every change one step of the undo history; saved and read back
    /// as the game reads it. Then Check: the note on its help is listed in the problems panel, marked on the Help tab, and a click on it
    /// goes there.
    /// </summary>
    [Fact]
    public async Task AHelpIsBuiltOnThePageCheckedAndUndone()
    {
        if (GameFolder.Files is not { } files)
        {
            return;
        }
        var root = Directory.CreateTempSubdirectory("dl-saint-help-editor").FullName;
        var (programBefore, settingsBefore) = (WorkshopApp.GameProgramFolder, WorkshopSettings.Folder);
        try
        {
            WorkshopApp.GameProgramFolder = root;
            WorkshopSettings.Folder = Path.Combine(root, "workshop-settings");
            await WorkshopWindowTests.Session.Value.Dispatch(() =>
            {
                var settings = new WorkshopSettings { GameFolder = files.Root };
                var shell = new ModShell(files.Root, settings, () => new CardsPage.CardsOptions { GameFolder = files.Root, LoadOnOpen = false });
                var window = new Window { Width = 1920, Height = 1080, Content = shell };
                try
                {
                    window.Show();
                    Avalonia.Threading.Dispatcher.UIThread.RunJobs();
                    var folder = Path.Combine(root, "mods", "shrine");
                    shell.NewMod(folder, "Shrine");
                    shell.Show("new:saint");
                    var page = shell.Records;
                    var project = page.Project!;
                    Assert.Null(page.AddNewSaint("St. Pilgrim", Raphael));
                    var id = project.AddedSaints[0].Id;
                    page.ShowTab("help");
                    Assert.Equal(["The saint", "Help", "Who can reach it", "All fields"], page.Tabs);
                    Assert.Null(Saint().Help);
                    var steps = project.UndoSteps.Count;

                    // help of its own: the base's written out, one step
                    Assert.Null(page.SetNewSaintOwnHelp(id, own: true));
                    Assert.Equal(SaintHelpText.Write(GameSaintHelp.Of(Raphael)), SaintHelpText.Write(Saint().Help!));
                    Assert.Equal(steps + 1, project.UndoSteps.Count);

                    // a fresh list: a block added and changed through its form (a skill for two days), then a condition with its "otherwise"
                    Assert.Null(page.StartNewSaintHelpFrom(id, 74));
                    Assert.Empty(Saint().Help!);
                    Assert.Null(page.AddNewSaintBlock(id, HelpList.Top, "raise"));
                    Assert.Null(page.SetNewSaintBlockField(id, HelpPath.At(0), "raise", JsonValue.Create("Endurance")));
                    Assert.Null(page.SetNewSaintBlockField(id, HelpPath.At(0), "by", new JsonArray(4, 8)));
                    Assert.Null(page.AddNewSaintBlock(id, HelpList.Top, "if"));
                    Assert.Null(page.SetNewSaintCondition(id, 1, HelpCondition.OpenCountry));
                    // (the condition added holds a raise of Charisma, and otherwise one of Endurance: the typical one)
                    Assert.Null(page.AddNewSaintBlock(id, new HelpList(1, HelpBranch.Then), "sparedFromAmbush"));
                    Assert.Null(page.MoveNewSaintBlock(id, HelpPath.Inside(1, HelpBranch.Then, 1), -1));
                    Assert.Null(page.RemoveNewSaintBlock(id, HelpPath.Inside(1, HelpBranch.Then, 1)));
                    Assert.Null(page.RemoveNewSaintBlock(id, HelpPath.Inside(1, HelpBranch.Else, 0)));
                    Assert.Null(page.AddNewSaintBlock(id, new HelpList(1, HelpBranch.Else), "travelBlessing"));
                    var help = Saint().Help!;
                    Assert.Equal(new Block.RaiseAttribute(Attribute.Endurance, 4, 8), help[0]);
                    var condition = Assert.IsType<Block.Condition>(help[1]);
                    Assert.Equal(HelpCondition.OpenCountry, condition.If);
                    Assert.Equal([new Block.SparedFromAmbush(168)], condition.Help);
                    Assert.Equal([new Block.TravelBlessing()], condition.Else);

                    // the page shows the condition's frame with "Otherwise" and an Add for each of its lists, and the blocks in words
                    Avalonia.Threading.Dispatcher.UIThread.RunJobs();
                    var texts = page.GetLogicalDescendants().OfType<TextBlock>().Select(t => t.Text).ToList();
                    Assert.Contains("If", texts);
                    Assert.Contains("Otherwise", texts);
                    Assert.Contains("Add to if", texts);
                    Assert.Contains("Add to otherwise", texts);
                    Assert.Contains("Read as a player would", texts);
                    Assert.Contains("4 of 24 blocks", texts);
                    // no raw JSON on the page but the read-only All fields tab
                    Assert.DoesNotContain(page.GetLogicalDescendants().OfType<TextBlock>().Where(t => t is not SelectableTextBlock),
                        t => t.Text is { } s && s.Contains("\"raise\"", StringComparison.Ordinal));
                    Assert.Contains(page.GetLogicalDescendants().OfType<SelectableTextBlock>(), t => t.Text is { } s && s.Contains("\"raise\": \"Endurance\"", StringComparison.Ordinal));

                    // a number out of its limits: refused with the check's words, said under its block; the help as it was
                    var before = SaintHelpText.Write(Saint().Help!);
                    var refused = page.SetNewSaintBlockField(id, HelpPath.At(0), "by", new JsonArray(4, 99));
                    Assert.Contains("from 1 to 60", refused, StringComparison.Ordinal);
                    Assert.Equal(before, SaintHelpText.Write(Saint().Help!));
                    var box = page.GetLogicalDescendants().OfType<TextBox>().First(b => b.Text == "8");
                    box.Text = "99";
                    box.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Avalonia.Input.InputElement.LostFocusEvent));
                    Assert.Contains(page.GetLogicalDescendants().OfType<TextBlock>(), t => t.IsVisible && t.Text is { } s && s.Contains("from 1 to 60", StringComparison.Ordinal));

                    // undo: each change one step, taken back and made again
                    var withHelp = project.UndoSteps.Count;
                    Assert.Equal("St. Pilgrim: added a day's travel blessing for the party", project.UndoLabel);
                    Assert.NotNull(page.Undo());
                    Assert.Empty(((Block.Condition)Saint().Help![1]).Else);
                    Assert.NotNull(page.Redo());
                    Assert.Equal(before, SaintHelpText.Write(Saint().Help!));
                    Assert.Equal(withHelp, project.UndoSteps.Count);

                    // no base: the five numbers written in from the base it had; given back; refused to pray as its base without one
                    Assert.Null(page.SetNewSaintNoBase(id, noBase: true, Raphael));
                    Assert.False(Saint().HasBase);
                    Assert.Equal(NewSaints.NumberFields.Count, Saint().Numbers.Count);
                    Assert.Equal(project.Game.Saints[Raphael].MinVirtue, Saint().Numbers[NewSaints.MinVirtueField]);
                    Assert.NotNull(page.SetNewSaintOwnHelp(id, own: false));
                    page.ShowTab("reach");
                    Avalonia.Threading.Dispatcher.UIThread.RunJobs();
                    var noBase = page.GetLogicalDescendants().OfType<CheckBox>().Single(c => c.Content is string s && s.StartsWith("No base", StringComparison.Ordinal));
                    Assert.True(noBase.IsChecked);
                    noBase.IsChecked = false;
                    Assert.True(Saint().HasBase);
                    Assert.NotNull(page.Undo());
                    Assert.False(Saint().HasBase);

                    // started from St. Agnes's help: her condition around it
                    Assert.Null(page.StartNewSaintHelpFrom(id, Agnes));
                    Assert.Equal(HelpCondition.AbleWoman, Assert.IsType<Block.Condition>(Assert.Single(Saint().Help!)).If);
                    Assert.NotNull(page.Undo());
                    Assert.Equal(before, SaintHelpText.Write(Saint().Help!));

                    // a protection the Original rules do not give: the page notes it, saved and read back as the game reads it
                    Assert.Null(page.AddNewSaintBlock(id, HelpList.Top, "protect"));
                    Assert.Null(page.SetNewSaintBlockField(id, HelpPath.At(2), "protect", JsonValue.Create("animals")));
                    shell.Save();
                    Assert.True(project.SavedFilesMatch());
                    var text = File.ReadAllText(Path.Combine(folder, "records", "saints.json"));
                    Assert.Contains("{ \"if\": \"open-country\", \"help\": [", text, StringComparison.Ordinal);
                    Assert.Contains("\"else\": [", text, StringComparison.Ordinal);
                    Assert.DoesNotContain("\"base\"", text, StringComparison.Ordinal);

                    // Check: its notes in the problems panel, at its Help; marked there; a click goes to the saint's Help tab
                    Assert.Empty(page.RunCheck());
                    var note = Assert.Single(shell.ProblemsPanel.Problems, p => p.Place?.NewId == id && p.Text.Contains("Fixed rules", StringComparison.Ordinal));
                    Assert.Equal((MessageLevel.Note, "new:saint", "help"), (note.Level, note.Place!.Part, note.Place.Field));
                    shell.Show(ShellPart.OverviewKey);
                    shell.ProblemsPanel.GetLogicalDescendants().OfType<Button>()
                        .First(b => b.IsEnabled && b.Content is DockPanel && b.GetLogicalDescendants().OfType<TextBlock>().Any(t => t.Text is { } s && s.Contains("Fixed rules", StringComparison.Ordinal)))
                        .RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
                    Avalonia.Threading.Dispatcher.UIThread.RunJobs();
                    Assert.Equal(("new:saint", id, "help"), (shell.Current, page.ShownNew, ChosenTab(page)));
                    Assert.Contains(page.GetLogicalDescendants().OfType<TextBlock>(), t => t.Text is { } s && s.Contains("Fixed rules", StringComparison.Ordinal));
                }
                finally
                {
                    window.Close();
                }

                NewSaint Saint() => shell.Project!.AddedSaints[0];
            }, CancellationToken.None);
        }
        finally
        {
            (WorkshopApp.GameProgramFolder, WorkshopSettings.Folder) = (programBefore, settingsBefore);
            Directory.Delete(root, recursive: true);
        }
    }

    // the field a piece of a block's form sets, or null for words
    private static string? FieldOf(HelpPiece piece) => piece switch
    {
        HelpChoice c => c.Field,
        HelpNumber n => n.Field,
        HelpRange r => r.Field,
        HelpCities c => c.Field,
        _ => null,
    };

    // the tab the saint's page shows
    private static string ChosenTab(RecordsView page) =>
        page.GetLogicalDescendants().OfType<PageTabs>().First().Chosen;
}
