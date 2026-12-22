using System.Text.Json.Nodes;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.VisualTree;
using Darklands.Workshop.CardEditor;
using Darklands.Workshop.CardsPage;
using Darklands.Workshop.RecordsPage;
using Darklands.Workshop.Shell;

namespace Darklands.Workshop.Tests;

/// <summary>
/// What the modder did is never lost and never half done: words typed are kept by Ctrl+S and by a click on the board, one click is one
/// step of the undo history (or changes nothing), and the story map draws and moves each card's own box and arrow.
/// </summary>
[Collection(WorkshopWindowTests.Collection)]
public sealed class TypedWordsAndStepsTests
{
    [Fact]
    public Task WordsBeingTypedAreSavedByCtrlSAndKeptByAClickOnTheBoard() => WithTheShrine((shell, editor, window) =>
    {
        editor.Show(366, "shrine");
        TypeInto(window, "What the party reads", " Typed one.");
        window.KeyPress(Key.S, RawInputModifiers.Control, PhysicalKey.S, null);
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        Assert.Contains("Typed one.", File.ReadAllText(Path.Combine(shell.Project!.Folder, "mod.json")), StringComparison.Ordinal);
        Assert.Equal("", shell.UnsavedWords);

        // the click that leaves the box also does what it was made for: the page clicked opens
        TypeInto(window, "What the party reads", " Typed two.");
        var box = window.GetVisualDescendants().OfType<Border>().First(b => b.Tag is "page:late");
        StoryBoardViewTests.Click(window, box.TranslatePoint(new Point(box.Bounds.Width / 2, 14), window)!.Value);
        Assert.Contains("Typed two.", shell.Project!.ModCardOf(366)!.Page("shrine")!.Text, StringComparison.Ordinal);
        Assert.Equal("late", editor.PageShown);
    });

    [Fact]
    public Task OneClickIsOneStepAndNothingStaysOfOneRefused() => WithTheShrine((shell, editor, window) =>
    {
        var project = shell.Project!;
        var key = "";
        Assert.Null(project.EditStory(s => PlaceEdits.Add(s, "Old Mill", "village", 100, 100, out key)));
        var steps = project.UndoSteps.Count;
        var cards = project.ModCardList.Count;

        // "Make a new card for it": the card and the place's arrival together
        var made = shell.Records.MakeArrivalCard(key);
        Assert.Equal((steps + 1, cards + 1), (project.UndoSteps.Count, project.ModCardList.Count));
        project.Undo();
        Assert.Equal((cards, null), (project.ModCardList.Count, project.AddedPlaces[0].Card));
        project.Redo();
        Assert.Equal(made, project.AddedPlaces[0].Card);
        // refused: no card is left behind
        shell.Records.MakeArrivalCard("no-such-place");
        Assert.Equal((steps + 1, cards + 1), (project.UndoSteps.Count, project.ModCardList.Count));

        // "Another card comes some days later": the event and the effect that asks for it together
        editor.Show(366, "shrine");
        var page = project.ModCardOf(366)!.Page("shrine")!;
        Assert.Null(editor.AddLater(page, null, made));
        Assert.Equal(steps + 2, project.UndoSteps.Count);
        Assert.Contains("later", project.ModCardOf(366)!.Page("shrine")!.Json.ToJsonString(), StringComparison.Ordinal);
        project.Undo();
        Assert.Empty(StoryWays.Events(project.Story, made));
        Assert.DoesNotContain("\"later\"", project.ModCardOf(366)!.Page("shrine")!.Json.ToJsonString(), StringComparison.Ordinal);
        // refused by the second change: the event does not stay
        Assert.NotNull(editor.AddLater(page with { Index = 99 }, null, made));
        Assert.Empty(StoryWays.Events(project.Story, made));
        Assert.Equal(steps + 1, project.UndoSteps.Count);

        // a choice clicked that is the one there already is no step
        Assert.Null(project.EditStory(s => PlaceEdits.Set(s, key, "card", JsonValue.Create(made))));
        Assert.Null(project.EditCard(366, c => CardEdits.SetText(c, page.Index, page.Text!)));
        Assert.Equal(steps + 1, project.UndoSteps.Count);
    });

    [Fact]
    public Task EachCardOnTheStoryMapHasItsOwnArrowAndABoxDraggedAndEscapedGoesBack() => WithTheShrine((shell, editor, window) =>
    {
        // two new cards whose first page leads to the same card: their rows on the map say the same
        var project = shell.Project!;
        var (one, two) = (editor.NewCard(), editor.NewCard());
        foreach (var card in new[] { one, two })
        {
            Assert.Null(project.EditCard(card, c => CardEdits.SetTarget(c, 0, null, "next", new PageTarget(TargetKind.Card, Card: 366))));
        }
        editor.ShowMap();
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        var board = window.GetVisualDescendants().OfType<StoryBoardView>().Single();
        board.Fit();
        Assert.Equal([StoryMap.CardKey(one), StoryMap.CardKey(two)],
            board.ArrowsFrom().Where(a => a.To == StoryMap.CardKey(366) && a.From.StartsWith("card:", StringComparison.Ordinal)).Select(a => a.From).Where(f => f == StoryMap.CardKey(one) || f == StoryMap.CardKey(two)).Order());

        var before = board.BoxesInFrame()[StoryMap.CardKey(two)];
        var at = board.TranslatePoint(new Point(before.X + before.Width / 2, before.Y + 6), window)!.Value;
        window.MouseMove(at);
        window.MouseDown(at, MouseButton.Left);
        window.MouseMove(at + new Point(60, 40), RawInputModifiers.LeftMouseButton);
        Assert.NotEqual(before.X, board.BoxesInFrame()[StoryMap.CardKey(two)].X);
        window.KeyPress(Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, null);
        window.MouseUp(at + new Point(60, 40), MouseButton.Left);
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        Assert.Equal(before.X, board.BoxesInFrame()[StoryMap.CardKey(two)].X, 3);
    });

    [Fact]
    public Task TheConditionOfAPlaceLeavesTheCardOpenInTheEditorAlone() => WithTheShrine((shell, editor, _) =>
    {
        var project = shell.Project!;
        Assert.Null(project.EditStory(s => PlaceEdits.Add(s, "Old Mill", "village", 100, 100, out var _)));
        // the card shown in the editor, saved at a place its first line does not give: only a change of its own ways moves it
        editor.Show(366);
        Assert.Null(editor.Edit(c => CardEdits.SetSavesAs(c, 12)));
        editor.SetPlaceCondition("old-mill", JsonValue.Create("hour < 12"));
        Assert.Equal(12, project.ModCardOf(366)!.SavesAs);
        Assert.Equal("hour < 12", (string?)project.AddedPlaces[0].Json["if"]);
    });

    // puts the keyboard in the box with this tip and types at its end
    private static void TypeInto(Window window, string tip, string words)
    {
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        var box = window.GetVisualDescendants().OfType<TextBox>().First(b => (ToolTip.GetTip(b) as string)?.StartsWith(tip, StringComparison.Ordinal) == true);
        box.Focus();
        box.CaretIndex = box.Text!.Length;
        window.KeyTextInput(words);
    }

    // the example mod of the wayside shrine open in the Workshop, its card editor shown
    private static async Task WithTheShrine(Action<ModShell, CardEditorView, Window> run)
    {
        if (GameFolder.Files is not { } files)
        {
            return;
        }
        await StoryBoardViewTests.InTempFolder("dl-typed-steps", async root =>
        {
            var folder = ModCardCheckTests.CopyExampleMod(Path.Combine(root, "mods", "wayside-shrine"));
            await WorkshopWindowTests.Session.Value.Dispatch(() =>
            {
                var shell = StoryBoardViewTests.Shell(files.Root, out var window);
                try
                {
                    shell.OpenMod(folder);
                    shell.Show(ShellPart.CardsKey);
                    run(shell, Assert.IsType<CardEditorView>(shell.Page), window);
                }
                finally
                {
                    window.Close();
                }
            }, CancellationToken.None);
        });
    }
}
