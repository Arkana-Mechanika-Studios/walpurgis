using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Interactivity;
using Avalonia.LogicalTree;
using Avalonia.VisualTree;
using Darklands.Simulation;
using Darklands.Workshop.CardEditor;
using Darklands.Workshop.Shell;

namespace Darklands.Workshop.Tests;

/// <summary>
/// The rough spots found while the mods' video was filmed, on the example storyline The Grey Keep (eight cards, three quests): the
/// card tabs under their scroll bar, a place named after another on its square, "1 quest(s)", what a Try proposes for a quest under
/// way, the giver's name in a preview, and what "A new quest of the mod…" does and does not do (the guide's chapter 6 says it).
/// </summary>
[Collection(WorkshopWindowTests.Collection)]
public sealed class FilmedSpotsTests
{
    [Fact]
    public async Task WithManyCardsTheScrollBarLeavesTheTabsFreeAndAClickOnTheirMiddleOrFootShowsTheCard() => await WithExample("grey-keep", (shell, window) =>
    {
        shell.Show(ShellPart.CardsKey);
        var editor = shell.CardEditor!;
        editor.Show(366);
        StoryBoardViewTests.Sync(window);
        StoryBoardViewTests.Sync(window);
        var bar = TabsOf(window).GetVisualDescendants().OfType<ScrollBar>().Single(b => b.Orientation == Avalonia.Layout.Orientation.Horizontal && b.IsVisible);
        var barTop = bar.TranslatePoint(default, window)!.Value.Y;
        Assert.All(Tabs(window), tab => Assert.True(tab.TranslatePoint(new Point(0, tab.Bounds.Height), window)!.Value.Y <= barTop, "a tab is under the scroll bar"));
        // the middle, and the foot, where the scroll bar was
        foreach (var (card, height) in new[] { (367, 0.5), (368, 0.9) })
        {
            var tab = Tabs(window).First(t => t.Tag is int n && n == card);
            StoryBoardViewTests.Click(window, tab.TranslatePoint(new Point(tab.Bounds.Width / 2, tab.Bounds.Height * height), window)!.Value);
            StoryBoardViewTests.Sync(window);
            Assert.Equal(card, editor.CardShown);
        }
        // the last card: its tab, out of sight at the right, comes into view
        editor.Show(373);
        StoryBoardViewTests.Sync(window);
        StoryBoardViewTests.Sync(window);
        var last = Tabs(window).First(t => t.Tag is 373);
        var right = last.TranslatePoint(new Point(last.Bounds.Width, 0), TabsOf(window))!.Value.X;
        Assert.InRange(right, last.Bounds.Width, TabsOf(window).Bounds.Width + 1);
    });

    [Fact]
    public async Task TheSquareOfAPlaceIsNamedAfterThePlaceEditedNotAfterAnotherOnIt() => await WithExample("grey-keep", (shell, _) =>
    {
        shell.Show("new:place");
        foreach (var place in shell.Project!.AddedPlaces.ToList())
        {
            shell.Records.ShowNewThing(place.Id);
            GuideShots.Settle();
            Assert.StartsWith($"Picked: {place.Name}, ", shell.Records.NewPlacePicker!.Said, StringComparison.Ordinal);
        }
    });

    [Theory]
    [InlineData("grey-keep", "3 quests")]
    [InlineData("wayside-shrine", "1 quest")]
    public async Task TheNumberOfQuestsIsWrittenAsAPersonWritesIt(string example, string words) => await WithExample(example, (shell, window) =>
    {
        shell.Show(ShellPart.StateKey);
        StoryBoardViewTests.Sync(window);
        Assert.Contains(window.GetVisualDescendants().OfType<TextBlock>(), t => t.Text == words);
    });

    /// <summary>No sentence of the Workshop counts with "(s)": <see cref="Counted"/> writes the word as the number asks.</summary>
    [Fact]
    public void NoSentenceOfTheWorkshopCountsWithAnSInBrackets()
    {
        Assert.Equal(("1 quest", "0 quests", "2 batches"), (Counted.Of(1, "quest"), Counted.Of(0, "quest"), Counted.Of(2, "batch", "batches")));
        var source = Path.Combine(ModCardCheckTests.ExampleModsFolder(), "..", "..", "src", "Darklands.Workshop");
        var counted = new Regex(@"(\} [\w' ]*\w|"" ?[\w' ]*\w)\(e?s\)[ "".,:;)]");
        var found = Directory.EnumerateFiles(source, "*.cs", SearchOption.AllDirectories)
            .Where(f => !f.Split(Path.DirectorySeparatorChar).Any(p => p is "obj" or "bin"))
            .SelectMany(f => File.ReadLines(f).Where(l => !l.TrimStart().StartsWith("//", StringComparison.Ordinal) && counted.IsMatch(l)).Select(l => Path.GetFileName(f) + ": " + l.Trim()))
            .Where(l => !l.Contains("Counted\"", StringComparison.Ordinal));
        Assert.Empty(found);
    }

    [Fact]
    public async Task ATryOfTheCardAQuestLeadsToStartsAtItsDestinationUntilAnotherIsChosen() => await WithExample("grey-keep", (shell, _) =>
    {
        shell.Show(ShellPart.CardsKey);
        var editor = shell.CardEditor!;
        GameScenario Try(int card) => editor.TryScenario(shell.Project!.ModCardOf(card)!, shell.Project.ModCardOf(card)!.Pages[0]);
        editor.TryAt(5, null, night: false);
        editor.TryQuest("letter", "active");
        // the cousin's card: its line asks for the destination; the clerk's card, where the letter is given: drawn as in the game
        Assert.Equal(5, Try(367).ModQuests!.Single().Destination);
        Assert.Null(Try(366).ModQuests!.Single().Destination);
        // the line's own Try, from the game's menu, starts there too
        GameScenario? started = null;
        editor.Tryer = scenario => { started = scenario(); return "The game starts: a test."; };
        editor.Show(367);
        editor.TryLine("mainStreet", night: false);
        Assert.Equal(started!.Place, started.ModQuests!.Single().Destination);
        // drawn, once the modder chooses so
        editor.TryQuestDestination("letter", null);
        Assert.Null(Try(367).ModQuests!.Single().Destination);

        // a card that waits at a quest's spot: the party stands at the spot
        editor.TryQuest("letter", null);
        editor.TryQuest("watch", "active");
        Assert.NotNull(Try(368).ModQuests!.Single().DestinationSquare);
        Assert.Null(Try(366).ModQuests!.Single().DestinationSquare);
    });

    [Fact]
    public async Task ATryStartsWithTheQuestsOwnDeadline()
    {
        await WithExample("grey-keep", (shell, window) =>
        {
            shell.Show(ShellPart.CardsKey);
            var editor = shell.CardEditor!;
            int? Left(string quest)
            {
                var card = shell.Project!.ModCardOf(366)!;
                return editor.TryScenario(card, card.Pages[0]).ModQuests!.Single(q => q.Id == quest).DaysLeft;
            }
            editor.TryQuest("letter", "active");
            editor.TryQuest("keep", "active");
            Assert.Equal(20, Left("letter"));
            Assert.Null(Left("keep"));
            // the days typed, and none at all
            editor.TryQuest("letter", "active", 5);
            Assert.Equal(5, Left("letter"));
            editor.TryQuest("letter", "active", 0);
            Assert.Null(Left("letter"));
            // Quests and state proposes the same
            shell.Show(ShellPart.StateKey);
            StoryBoardViewTests.Sync(window);
            Assert.Contains(window.GetVisualDescendants().OfType<TextBox>(), b => b.Watermark == "none" && b.Text == "20");
        });
        // a deadline only the card's effect gives (the pilgrimage's forty days)
        await WithExample("wayside-shrine", (shell, _) =>
            Assert.Equal(40, QuestEdits.DeadlineDays(shell.Project!.Story, shell.Project.ModCardList, "pilgrimage")));
        var hours = new JsonObject { ["quests"] = new JsonObject { ["q"] = new JsonObject { ["expires"] = new JsonObject { ["hours"] = 30 } } } };
        Assert.Equal(2, QuestEdits.DeadlineDays(hours, [], "q"));
        Assert.Null(QuestEdits.DeadlineDays(hours, [], "other"));
    }

    [Theory]
    [InlineData("man", "Konrad Weber")]
    [InlineData("merchantWoman", "Klara Weber")]
    [InlineData("manFirstName", "Konrad")]
    [InlineData("womanFirstName", "Klara")]
    public void ThePreviewsGiverHasANameOfTheKindChosen(string kind, string name)
    {
        var quest = new JsonObject { ["giver"] = new JsonObject { ["draw"] = kind } };
        Assert.Equal(name, QuestEdits.Words("letter", quest).Single(w => w.Word == "$letterGiver").Example);
    }

    /// <summary>Making a quest from "Add an effect" declares it and starts nothing, as the guide's chapter 6 says.</summary>
    [Fact]
    public async Task ANewQuestMadeUnderAddAnEffectAddsNoEffect() => await WithExample("wayside-shrine", (shell, window) =>
    {
        shell.Show(ShellPart.CardsKey);
        var editor = shell.CardEditor!;
        editor.Show(366, "late");
        GuideShots.Settle();
        var before = shell.Project!.ModCardOf(366)!.Json.ToJsonString();
        var menu = (MenuFlyout)GuideShots.ButtonOf(window, "Add an effect").Flyout!;
        menu.Items.OfType<MenuItem>().SelectMany(i => i.Items.OfType<MenuItem>()).Single(i => (string?)i.Header == "A new quest of the mod…").RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
        GuideShots.Settle();
        window.GetLogicalDescendants().OfType<TextBox>().Single(b => b.Watermark == "pilgrimage").Text = "delivery";
        GuideShots.ButtonOf(window, "Make the quest").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        GuideShots.Settle();
        Assert.Contains(shell.Project!.StoryQuests(), q => q.Id == "delivery");
        Assert.Equal(before, shell.Project.ModCardOf(366)!.Json.ToJsonString());
    });

    // ---- helpers ----

    // the strip of the cards' tabs, and its tabs
    private static ScrollViewer TabsOf(Window window) => window.GetVisualDescendants().OfType<Button>().First(b => b.Tag is int).FindAncestorOfType<ScrollViewer>()!;

    private static List<Button> Tabs(Window window) => [.. TabsOf(window).GetVisualDescendants().OfType<Button>().Where(b => b.Tag is int)];

    // the shell on a copy of the example mod, in a window of 1500x900
    private static async Task WithExample(string example, Action<ModShell, Window> run)
    {
        if (GameFolder.Files is not { } files)
        {
            return;
        }
        await StoryBoardViewTests.InTempFolder("dl-filmed", async root =>
        {
            var folder = Path.Combine(root, "mods", example);
            PackNaming.Copy(Path.Combine(ModCardCheckTests.ExampleModsFolder(), example), folder);
            await WorkshopWindowTests.Session.Value.Dispatch(() =>
            {
                var shell = GuideShots.Shell(files.Root, out var window);
                try
                {
                    shell.OpenMod(folder);
                    run(shell, window);
                }
                finally
                {
                    window.Close();
                }
            }, CancellationToken.None);
        });
    }
}
