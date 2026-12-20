using System.Text.Json.Nodes;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Input;
using Avalonia.LogicalTree;
using Avalonia.Headless;
using Avalonia.VisualTree;
using Darklands.Workshop.Cards;
using Darklands.Workshop.CardsPage;
using Darklands.Workshop.CardEditor;
using Darklands.Workshop.RecordsPage;
using Darklands.Workshop.Shell;

namespace Darklands.Workshop.Tests;

/// <summary>
/// The second round of newcomer trips: editing a quest's title and journal on the Quests and state page, Check and Pack asking about
/// the placeholders of quests and encounters, page titles a translation cannot use (and "Make it safe"), and the guide chapters the
/// card editor's "Show me how" opens.
/// </summary>
[Collection(WorkshopWindowTests.Collection)]
public sealed class NewcomerTripsMoreTests
{
    // ---- the quest's title and journal ----

    [Fact]
    public void AQuestsTitleAndJournalAreEditedOneStepEachAndRefuseEmptyWords()
    {
        var story = new JsonObject();
        var made = StoryWays.NewQuest(story, "pilgrimage");
        Assert.NotNull(made.Story);
        story = made.Story!;
        var quest = Assert.Single(StoryWays.QuestDetails(story));
        Assert.Equal(StoryWays.PlaceholderQuestTitle, quest.Title);
        Assert.Equal("start", Assert.Single(quest.Entries).Name);

        story = StoryWays.SetQuestTitle(story, "pilgrimage", "  The long road  ").Story!;
        story = StoryWays.SetJournalText(story, "pilgrimage", "start", "You set out.").Story!;
        story = StoryWays.AddJournalEntry(story, "pilgrimage").Story!;
        story = StoryWays.AddJournalEntry(story, "pilgrimage").Story!;
        var detail = Assert.Single(StoryWays.QuestDetails(story));
        Assert.Equal("The long road", detail.Title);
        Assert.Equal(["start", "step2", "step3"], detail.Entries.Select(e => e.Name));
        Assert.Equal("You set out.", detail.Entries[0].Text);
        Assert.Equal(StoryWays.PlaceholderJournal, detail.Entries[1].Text);

        Assert.NotNull(StoryWays.SetQuestTitle(story, "pilgrimage", "  ").Refused);
        Assert.NotNull(StoryWays.SetJournalText(story, "pilgrimage", "start", "").Refused);
        Assert.NotNull(StoryWays.SetJournalText(story, "pilgrimage", "nope", "x").Refused);
        Assert.NotNull(StoryWays.SetQuestTitle(story, "nobody", "x").Refused);
        // the phrases and the file's other keys are unchanged by the edit
        Assert.Equal(["start", "step2", "step3"], StoryWays.Quests(story).Single().Entries);
    }

    [Fact]
    public void QuestAndEncounterPlaceholdersAreFoundWithAPlaceToJumpTo()
    {
        var story = StoryWays.NewQuest(new JsonObject(), "pilgrimage").Story!;
        story["encounters"] = new JsonArray(new JsonObject { ["card"] = 366, ["terrain"] = new JsonArray(), ["when"] = "day", ["weight"] = 1 });
        var found = Placeholders.InStory(story);
        Assert.Equal(3, found.Count);
        Assert.Contains(found, f => f.Words.StartsWith("quest “pilgrimage”: the title is still", StringComparison.Ordinal) && f.Place.Part == ShellPart.StateKey);
        Assert.Contains(found, f => f.Words.Contains("journal entry “start”", StringComparison.Ordinal) && f.Place.Part == ShellPart.StateKey);
        Assert.Contains(found, f => f.Words.StartsWith("encounter 1 (card 366): no terrain is chosen", StringComparison.Ordinal) && f.Place.Part == ShellPart.RoadKey);
        story = StoryWays.SetQuestTitle(story, "pilgrimage", "Pilgrimage").Story!;
        story = StoryWays.SetJournalText(story, "pilgrimage", "start", "Go.").Story!;
        story["encounters"]![0]!["terrain"] = new JsonArray("road");
        Assert.Empty(Placeholders.InStory(story));
    }

    [Fact]
    public async Task TheQuestsPageEditsTitleAndJournalUndoesThemAndCheckAndPackAskWhileTheyStayPlaceholders()
    {
        if (GameFolder.Files is not { } files)
        {
            return;
        }
        await InTempFolder("dl-trip-quests", async root =>
        {
            await WorkshopWindowTests.Session.Value.Dispatch(() =>
            {
                var shell = Shell(files.Root, out var window);
                try
                {
                    shell.NewMod(Path.Combine(root, "mods", "quest-mod"), "Quest mod");
                    Assert.Null(shell.Project!.EditStory(s => StoryWays.NewQuest(s, "pilgrimage")));
                    shell.Show(ShellPart.StateKey);
                    // Check: two warnings with a jump to the quests page
                    shell.Check();
                    var warnings = shell.ProblemsPanel.Problems.Where(p => p.Text.Contains("quest “pilgrimage”", StringComparison.Ordinal)).ToList();
                    Assert.Equal(2, warnings.Count);
                    Assert.All(warnings, w => Assert.Equal(ShellPart.StateKey, w.Place!.Part));
                    // Pack to share… asks about them
                    Assert.Null(shell.Pack(ask: true));
                    Assert.True(shell.DialogShown);
                    Assert.Contains(shell.DialogTexts, t => t.Contains("quest “pilgrimage”", StringComparison.Ordinal));
                    shell.CloseDialog();
                    Shot(window, "quests-placeholders");

                    // typing in the boxes keeps the words, one step each
                    var title = Boxes(window).Single(b => b.Text == StoryWays.PlaceholderQuestTitle);
                    Commit(title, "The long road");
                    Assert.Equal("The long road", StoryWays.QuestDetails(shell.Project.Story).Single().Title);
                    var journal = Boxes(window).Single(b => b.Text == StoryWays.PlaceholderJournal);
                    Commit(journal, "You set out.");
                    Assert.Equal("You set out.", StoryWays.QuestDetails(shell.Project.Story).Single().Entries[0].Text);
                    // a journal entry added from the page, with words still to write
                    Buttons(window).Single(b => Words(b) == "+ Add a journal entry").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    Assert.Equal(2, StoryWays.QuestDetails(shell.Project.Story).Single().Entries.Count);
                    Assert.Contains(Boxes(window), b => b.Text == StoryWays.PlaceholderJournal);
                    // Undo takes the entry back, and the page shows it
                    Assert.NotNull(shell.Undo());
                    Assert.Single(StoryWays.QuestDetails(shell.Project.Story).Single().Entries);
                    Assert.DoesNotContain(Boxes(window), b => b.Text == StoryWays.PlaceholderJournal);
                }
                finally
                {
                    window.Close();
                }
            }, CancellationToken.None);
        });
    }

    // ---- page titles a translation cannot use ----

    [Theory]
    [InlineData("No room", "no-room")]
    [InlineData("Pilgrim's rest!", "pilgrims-rest")]
    [InlineData("  --  ", "page")]
    [InlineData("A b  c", "a-b-c")]
    public void ASafeTitleKeepsLettersAndDigitsAndReplacesTheRestByOneDash(string typed, string safe)
    {
        var card = CardEdits.NewCard(366, 12);
        Assert.Equal(safe, CardEdits.SafeId(card, typed));
        Assert.True(CardEdits.ValidId(CardEdits.SafeId(card, typed)));
    }

    [Fact]
    public void ASafeTitleIsNeverOneTheCardAlreadyHasOrTheGameKeeps()
    {
        var card = CardEdits.NewCard(366, 12);
        Assert.Equal("start-2", CardEdits.SafeId(card, "Start"));
        Assert.Equal("previous-2", CardEdits.SafeId(card, "previous"));
        Assert.Equal(40, CardEdits.SafeId(card, new string('x', 60)).Length);
    }

    [Fact]
    public void CheckNamesAPageWhoseTitleCannotBeTranslatedAndOffersTheSafeOne()
    {
        var card = CardEdits.NewCard(366, 12);
        card["pages"]![0]!["id"] = "two words";
        var found = Placeholders.UnsafeTitles([ModCard.Of(card)]);
        var one = Assert.Single(found);
        Assert.Contains("“two words”", one.Words, StringComparison.Ordinal);
        Assert.Contains("“two-words”", one.Words, StringComparison.Ordinal);
        Assert.Equal(new ProblemPlace(ShellPart.CardsKey, 366, Field: "two words"), one.Place);
        Assert.Empty(Placeholders.UnsafeTitles([ModCard.Of(CardEdits.NewCard(367, 12))]));
    }

    [Fact]
    public async Task TheDrawerWarnsAsYouTypeATitleWithASpaceAndMakeItSafeRenamesThePage()
    {
        if (GameFolder.Files is not { } files)
        {
            return;
        }
        await InTempFolder("dl-trip-title", async root =>
        {
            await WorkshopWindowTests.Session.Value.Dispatch(() =>
            {
                var shell = Shell(files.Root, out var window);
                try
                {
                    shell.NewMod(Path.Combine(root, "mods", "title-mod"), "Title mod");
                    shell.Show(ShellPart.CardsKey);
                    var editor = shell.CardEditor!;
                    editor.NewCard();
                    editor.ShowPage("start");
                    var box = Boxes(window).First(b => b.Text == "start");
                    Assert.DoesNotContain(Texts(window), t => t.StartsWith("A space or a sign like this one", StringComparison.Ordinal));
                    box.Text = "No room";
                    var hint = Texts(window).Single(t => t.StartsWith("A space or a sign like this one", StringComparison.Ordinal));
                    Assert.Contains("“no-room”", hint, StringComparison.Ordinal);
                    Shot(window, "page-title-make-it-safe");
                    Buttons(window).Single(b => Words(b) == "Make it safe: no-room").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    Assert.Equal("no-room", editor.PageShown);
                    Assert.Null(shell.Project!.ModCardOf(366)!.Page("start"));
                    Assert.NotNull(shell.Project.ModCardOf(366)!.Page("no-room"));
                }
                finally
                {
                    window.Close();
                }
            }, CancellationToken.None);
        });
    }

    // ---- Show me how ----

    [Fact]
    public async Task ShowMeHowOpensTheStoryMapChapterOnTheMapAndTheStoryboardChapterOnACard()
    {
        Assert.EndsWith("/docs/workshop/05-storyboard.md", WorkshopLinks.StoryboardGuide, StringComparison.Ordinal);
        Assert.EndsWith("/docs/workshop/04-story-map.md", WorkshopLinks.StoryMapGuide, StringComparison.Ordinal);
        Assert.EndsWith("/docs/workshop/README.md", WorkshopLinks.Guide, StringComparison.Ordinal);
        if (GameFolder.Files is not { } files)
        {
            return;
        }
        await InTempFolder("dl-trip-chapters", async root =>
        {
            await WorkshopWindowTests.Session.Value.Dispatch(() =>
            {
                var shell = Shell(files.Root, out var window);
                try
                {
                    shell.NewMod(Path.Combine(root, "mods", "chapter-mod"), "Chapter mod");
                    shell.Show(ShellPart.CardsKey);
                    var editor = shell.CardEditor!;
                    Assert.Equal(WorkshopLinks.StoryMapGuide, editor.GuideChapter);
                    editor.NewCard();
                    Assert.Equal(WorkshopLinks.StoryboardGuide, editor.GuideChapter);
                    editor.ShowMap();
                    Assert.Equal(WorkshopLinks.StoryMapGuide, editor.GuideChapter);
                }
                finally
                {
                    window.Close();
                }
            }, CancellationToken.None);
        });
    }

    // ---- helpers ----

    private static void Commit(TextBox box, string text)
    {
        box.Text = text;
        box.RaiseEvent(new RoutedEventArgs(InputElement.LostFocusEvent));
    }

    private static List<TextBox> Boxes(Control root)
    {
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        return [.. root.GetVisualDescendants().OfType<TextBox>()];
    }

    private static List<Button> Buttons(Control root)
    {
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        return [.. root.GetLogicalDescendants().OfType<Button>()];
    }

    private static string Words(Button button) => button.GetSelfAndLogicalDescendants().OfType<TextBlock>().FirstOrDefault()?.Text ?? "";

    private static List<string> Texts(Control root)
    {
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        return [.. root.GetVisualDescendants().OfType<TextBlock>().Select(t => t.Text ?? "")];
    }

    private static ModShell Shell(string game, out Window window)
    {
        var settings = new WorkshopSettings { GameFolder = game };
        var shell = new ModShell(game, settings, () => new CardsOptions { GameFolder = game, LoadOnOpen = false });
        window = new Window { Width = 1500, Height = 900, Content = shell };
        window.Show();
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        return shell;
    }

    private static void Shot(Window window, string name)
    {
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        window.UpdateLayout();
        if (Environment.GetEnvironmentVariable("DARKLANDS_WORKSHOP_TRIPS_SHOTS") is { Length: > 0 } folder)
        {
            Directory.CreateDirectory(folder);
            _ = window.CaptureRenderedFrame();
            Avalonia.Threading.Dispatcher.UIThread.RunJobs();
            window.CaptureRenderedFrame()?.Save(Path.Combine(folder, name + ".png"));
        }
    }

    private static async Task InTempFolder(string name, Func<string, Task> run)
    {
        var root = Directory.CreateTempSubdirectory(name).FullName;
        var (programBefore, settingsBefore) = (WorkshopApp.GameProgramFolder, WorkshopSettings.Folder);
        try
        {
            WorkshopApp.GameProgramFolder = root;
            WorkshopSettings.Folder = Path.Combine(root, "workshop-settings");
            Directory.CreateDirectory(Path.Combine(root, "mods"));
            await run(root);
        }
        finally
        {
            (WorkshopApp.GameProgramFolder, WorkshopSettings.Folder) = (programBefore, settingsBefore);
            Directory.Delete(root, recursive: true);
        }
    }
}
