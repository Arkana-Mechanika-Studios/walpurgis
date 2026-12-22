using System.Text.Json.Nodes;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.VisualTree;
using Darklands.Workshop.CardEditor;
using Darklands.Workshop.Cards;
using Darklands.Workshop.CardsPage;
using Darklands.Workshop.Shell;

namespace Darklands.Workshop.Tests;

/// <summary>
/// The card editor in the shell (WORKSHOP-1 steps 1 and 2, WSUI-7): the example mod's cards listed and drawn as graphs, a page's
/// text changed, taken back with Ctrl+Z and saved into mod.json with the rest of the file as it was; a way's target picked; a new
/// card on a free number; a problem marked; and the game's cards' "Copy into my mod", which copies a card's shape and never its
/// words. The game's cards here are a hand-made database with this test's own words.
/// </summary>
[Collection(WorkshopWindowTests.Collection)]
public sealed class CardEditorViewTests
{
    [Fact]
    public async Task TheExampleModsCardsAreEditedUndoneAndSavedWithTheRestOfModJsonKept()
    {
        if (GameFolder.Files is not { } files)
        {
            return;
        }
        await InTempFolder("dl-card-editor-ui", async root =>
        {
            var folder = ModCardCheckTests.CopyExampleMod(Path.Combine(root, "mods", "wayside-shrine"));
            var path = Path.Combine(folder, "mod.json");
            var before = File.ReadAllText(path);
            await WorkshopWindowTests.Session.Value.Dispatch(() =>
            {
                var shell = Shell(files.Root, out var window);
                try
                {
                    shell.OpenMod(folder);
                    shell.Show(ShellPart.CardsKey);
                    var editor = Assert.IsType<CardEditorView>(shell.Page);
                    // the editor lands on the story map; a card shown leaves it
                    Assert.True(editor.MapShown);
                    editor.Show(366);
                    Assert.Equal(366, editor.CardShown);
                    // the board of the card, nothing open, the first-time guide above it
                    Assert.Null(editor.PageShown);
                    Assert.True(editor.GuideShown);
                    // the example's cards as the game reads them: no problem
                    Assert.Empty(editor.Problems);
                    // Card settings: where the player finds the card and what a saved game does (sentences in plain words)
                    editor.ShowSettings(true);
                    Assert.True(editor.SettingsShown);
                    Assert.Contains("on the menu at the city gate", editor.FoundSentence, StringComparison.Ordinal);
                    Assert.Equal("A game saved during this card reopens at the city gate by day, so it still loads without the mod.", editor.SavedGamesSentence);
                    Assert.Contains(editor.SavedGamesSentence, Texts(window));
                    Assert.Contains(Texts(window), t => t.StartsWith("▸ For experts: card number 366, inner name $Shrin00", StringComparison.Ordinal));
                    // its lines on the gate's menu, their words in boxes to change
                    editor.ShowWhere(true);
                    var texts = Texts(window);
                    Assert.Contains("...stop at the old pilgrim's shrine by the road.", texts);
                    Assert.Contains("A line on the menu of", texts);
                    editor.CloseDrawer();
                    Assert.Null(editor.PageShown);
                    Assert.False(editor.SettingsShown);

                    // a page's text changed: one step of the history, the graph and the list follow, the file untouched until Save
                    editor.ShowPage("shrine");
                    var shrine = shell.Project!.ModCardOf(366)!.Page("shrine")!;
                    Assert.Null(editor.Edit(c => CardEdits.SetText(c, shrine.Index, "A small shrine stands by the road to $PlaceName.\nWhat will you do?")));
                    Assert.Equal("1 change not saved", shell.UnsavedWords);
                    Assert.Equal("Text of page “shrine”", shell.Project.UndoLabel);
                    Assert.Equal(before, File.ReadAllText(path));
                    Assert.Equal("A small shrine stands by the road to $PlaceName.\nWhat will you do?", shell.Project.ModCardOf(366)!.Page("shrine")!.Text);
                    // Ctrl+Z takes it back, Ctrl+Y makes it again
                    Assert.Equal("Text of page “shrine”", shell.Undo());
                    Assert.Equal(shrine.Text, shell.Project.ModCardOf(366)!.Page("shrine")!.Text);
                    Assert.Equal("", shell.UnsavedWords);
                    shell.Redo();

                    // a way's target picked from the list: the first option of "shrine" back where the party came from
                    editor.Pick(shrine.Index, 0, "next");
                    Avalonia.Threading.Dispatcher.UIThread.RunJobs();
                    Assert.Contains("Where should it lead?", Texts(window));
                    Assert.Null(editor.Choose(PageTarget.Previous));
                    Assert.Null(editor.Picking);
                    Assert.Equal(PageTarget.Previous, shell.Project.ModCardOf(366)!.Page("shrine")!.Options[0].Exits.Single(e => e.Field == "next").Target);

                    // the ready-made way into the city: one step, the game reads it, and Ctrl+Z takes both page and way back
                    var pages = shell.Project.ModCardOf(366)!.Pages.Count;
                    editor.Pick(shrine.Index, 0, "next");
                    Avalonia.Threading.Dispatcher.UIThread.RunJobs();
                    Assert.Contains(CardEditorView.IntoTheCityWords, Texts(window));
                    Assert.Null(editor.LeadIntoTheCity());
                    Assert.Equal(pages + 1, shell.Project.ModCardOf(366)!.Pages.Count);
                    Assert.Empty(editor.Problems);
                    shell.Undo();
                    Assert.Equal(pages, shell.Project.ModCardOf(366)!.Pages.Count);
                    Assert.Equal(PageTarget.Previous, shell.Project.ModCardOf(366)!.Page("shrine")!.Options[0].Exits.Single(e => e.Field == "next").Target);

                    // saved: only the two lines changed, the comments and the rest as written
                    shell.Save();
                    var after = File.ReadAllText(path);
                    var changed = before.Split('\n').Zip(after.Split('\n')).Count(p => p.First != p.Second);
                    Assert.Equal(before.Split('\n').Length, after.Split('\n').Length);
                    Assert.Equal(2, changed);
                    Assert.Contains("\"text\": \"A small shrine stands by the road to $PlaceName.\\nWhat will you do?\"", after, StringComparison.Ordinal);
                    Assert.Equal("", shell.UnsavedWords);

                    // a new card on the first free number, recorded as the travel map, the game reads it
                    var number = editor.NewCard();
                    Assert.Equal(369, number);
                    Assert.Equal(number, editor.CardShown);
                    Assert.Empty(editor.Problems);
                    Assert.StartsWith("Nothing leads here yet", editor.FoundSentence, StringComparison.Ordinal);
                    Assert.Contains(Warning, Texts(window));
                    // a way to a page the card does not have is refused; one the game refuses is marked on the card and its page
                    Assert.NotNull(editor.Edit(c => CardEdits.SetTarget(c, 0, null, "next", new PageTarget(TargetKind.Page, "nowhere"))));
                    Assert.Null(editor.Edit(c =>
                    {
                        var broken = (JsonObject)c.DeepClone();
                        ((JsonObject)broken["pages"]![0]!)["next"] = "nowhere";
                        return new CardEdit(broken, null, "Broken on purpose");
                    }));
                    Assert.Contains(editor.Problems, p => p.Card == 369 && p.Text.Contains("\"nowhere\"", StringComparison.Ordinal));
                    shell.Undo();
                    Assert.Empty(editor.Problems);
                    // the card taken out again: the mod.json saved is the one before the new card
                    Assert.Null(editor.RemoveCard());
                    shell.Save();
                    Assert.Equal(after, File.ReadAllText(path));
                }
                finally
                {
                    window.Close();
                }
            }, CancellationToken.None);
        });
    }

    /// <summary>With more cards than the row of tabs shows, the New card button stays in sight beside it, on the map and on a card.</summary>
    [Fact]
    public async Task TheNewCardButtonStaysInSightWithManyCards()
    {
        if (GameFolder.Files is not { } files)
        {
            return;
        }
        await InTempFolder("dl-many-cards", async root =>
        {
            var folder = ModCardCheckTests.CopyExampleMod(Path.Combine(root, "mods", "wayside-shrine"));
            await WorkshopWindowTests.Session.Value.Dispatch(() =>
            {
                var shell = Shell(files.Root, out var window);
                try
                {
                    shell.OpenMod(folder);
                    shell.Show(ShellPart.CardsKey);
                    var editor = Assert.IsType<CardEditorView>(shell.Page);
                    for (var k = 0; k < 20; k++)
                    {
                        editor.NewCard();
                    }
                    foreach (var show in new Action[] { editor.ShowMap, () => editor.Show(366) })
                    {
                        show();
                        StoryBoardViewTests.Sync(window);
                        var add = Assert.Single(editor.GetVisualDescendants().OfType<Button>(), b => b.IsEffectivelyVisible
                            && b.GetVisualDescendants().OfType<TextBlock>().Any(t => (t.Text ?? "").Contains("New card", StringComparison.Ordinal)));
                        var at = StoryBoardViewTests.CentreOf(window, add);
                        Assert.InRange(at.X, 0, window.Bounds.Width);
                        // nothing lies over it, and it is no part of the row that scrolls
                        Assert.Null(add.FindAncestorOfType<ScrollViewer>());
                        Assert.Contains(add, (window.InputHitTest(at) as Avalonia.Visual)!.GetSelfAndVisualAncestors());
                    }
                }
                finally
                {
                    window.Close();
                }
            }, CancellationToken.None);
        });
    }

    [Fact]
    public async Task PhrasesTheGraphsDragsTheTitleAndTryFromAPageWorkInTheShellWithUndo()
    {
        if (GameFolder.Files is not { } files)
        {
            return;
        }
        await InTempFolder("dl-card-editor-34", async root =>
        {
            var folder = ModCardCheckTests.CopyExampleMod(Path.Combine(root, "mods", "wayside-shrine"));
            var path = Path.Combine(folder, "mod.json");
            var layoutFile = Path.Combine(folder, EditorLayout.FileName);
            var before = File.ReadAllText(path);
            await WorkshopWindowTests.Session.Value.Dispatch(() =>
            {
                var shell = Shell(files.Root, out var window);
                try
                {
                    shell.OpenMod(folder);
                    shell.Show(ShellPart.CardsKey);
                    var editor = Assert.IsType<CardEditorView>(shell.Page);
                    var project = shell.Project!;
                    // saved untouched: mod.json byte for byte, and no layout file made
                    shell.Save();
                    Assert.Equal(before, File.ReadAllText(path));
                    Assert.False(File.Exists(layoutFile));

                    // CARDS-1: the shrine's options as phrases: lists and boxes, not words alone
                    editor.ShowPage("shrine");
                    var texts = Texts(window);
                    Assert.Contains(texts, t => t.StartsWith("Shown only", StringComparison.Ordinal));
                    Assert.Contains(texts, t => t.StartsWith("When chosen", StringComparison.Ordinal));
                    Assert.Contains(window.GetVisualDescendants().OfType<ComboBox>(), c => c.SelectedItem as string == "groschen");
                    Assert.Contains("the party has at least", texts);
                    // the names of the items and saints come from the player's files and the mod
                    Assert.Contains(editor.Names.Items, i => i.Value == "wayside-shrine:pilgrim-badge");
                    Assert.Contains(editor.Names.Quests, q => q.Id == "pilgrimage");
                    Assert.Contains(editor.Names.Sounds, s => s.Value == "mod:wayside-shrine/sound/bell.wav");

                    // CARDS-2: a title, shown in the list
                    Assert.Null(editor.Edit(c => CardEdits.SetTitle(c, "The shrine by the road")));
                    Assert.Contains("The shrine by the road", Texts(window));
                    shell.Undo();

                    // CARDS-3: a dot dragged to the map; a page from the palette dropped at a place, one step with its box
                    var card = project.ModCardOf(366)!;
                    var shrine = card.Page("shrine")!;
                    var row = StoryBoard.Of(card, [366, 367]).Box("page:shrine")!.Rows[0];
                    Assert.Null(editor.Link(row, new PageTarget(TargetKind.Card, Card: 12)));
                    Assert.Equal(new PageTarget(TargetKind.Card, Card: 12), project.ModCardOf(366)!.Page("shrine")!.Options[0].Exits.Single(e => e.Field == "next").Target);
                    Assert.Null(editor.AddPage("battle", 9000, 900));
                    var added = project.ModCardOf(366)!.Pages[^1];
                    Assert.Equal(added.Id, editor.PageShown);
                    Assert.Equal((9000.0, 900.0), EditorLayout.Positions(project.Layout, 366)[StoryBoard.PageKey(added.Id)]);
                    shell.Undo();
                    Assert.Equal(card.Pages.Count, project.ModCardOf(366)!.Pages.Count);
                    Assert.Empty(EditorLayout.Positions(project.Layout, 366));
                    // a dot dropped on empty space: a new page there, led to
                    Assert.Null(editor.LinkToNewPage(row with { Target = PageTarget.Previous }, 50, 1200));
                    var made = project.ModCardOf(366)!.Pages[^1];
                    Assert.Equal(new PageTarget(TargetKind.Page, made.Id), project.ModCardOf(366)!.Page("shrine")!.Options[0].Exits.Single(e => e.Field == "next").Target);
                    // a box moved is kept beside the mod by Save, not packed
                    editor.MoveBox("page:shrine", 120, 40);
                    Assert.Empty(editor.Problems);
                    shell.Save();
                    Assert.True(File.Exists(layoutFile));
                    Assert.Contains("page:shrine", File.ReadAllText(layoutFile), StringComparison.Ordinal);
                    var (zip, findings) = project.Pack(Path.Combine(root, "packed"));
                    Assert.Empty(findings);
                    using (var archive = System.IO.Compression.ZipFile.OpenRead(zip!))
                    {
                        Assert.DoesNotContain(archive.Entries, e => e.Name == EditorLayout.FileName);
                    }

                    // step 4: Try from this page, its scenario at the page with the state and quests chosen
                    editor.ShowPage("shrine");
                    editor.ShowTry(true);
                    Assert.True(editor.Trying);
                    Assert.Contains("Play from page “shrine”", Texts(window));
                    editor.TryAt(1, "inn", night: true);
                    editor.TryValue("visits", 2);
                    editor.TryQuest("pilgrimage", "active", 12, "asked");
                    editor.TryItems.Add("item:58");
                    var scenario = editor.TryScenario(project.ModCardOf(366)!, project.ModCardOf(366)!.Page("shrine")!);
                    Assert.Equal(366, scenario.Card);
                    Assert.Equal("shrine", scenario.CardPage);
                    Assert.Equal(1, scenario.Place);
                    Assert.Equal(22, scenario.Hour);
                    Assert.Equal(Darklands.Simulation.Mods.WayIn.All.Single(w => w.Name == "inn").NightCard ?? Darklands.Simulation.Mods.WayIn.All.Single(w => w.Name == "inn").DayCard, scenario.PreviousCard);
                    Assert.Equal(2, Assert.Single(scenario.ModValues!).Value);
                    var quest = Assert.Single(scenario.ModQuests!);
                    Assert.Equal(("active", 12, "asked"), (quest.Status, quest.DaysLeft!.Value, quest.Entries.Single()));
                    Assert.Equal(58, Assert.Single(scenario.Items!).Item);
                    // the toolbar's Try in the game ▾ has the page's Try
                    Assert.NotNull(shell.TryContent);

                    // every button of the editor says what it does
                    Avalonia.Threading.Dispatcher.UIThread.RunJobs();
                    Assert.All(window.GetVisualDescendants().OfType<Button>().Where(b => b.TemplatedParent is null),
                        b => Assert.False(string.IsNullOrWhiteSpace(ToolTip.GetTip(b) as string), Tips.WordsOf(b)));
                }
                finally
                {
                    window.Close();
                }
            }, CancellationToken.None);
        });
    }

    private const string Warning ="Nothing leads to this card yet: the game never shows it. Give it a line on a menu, meet it on the road, or lead to it from another card.";

    [Fact]
    public void ACopyOfAGameCardTakesItsShapeAndNeverItsWords()
    {
        var db = TestDatabase();
        var (card, said) = GameCardCopy.Copy(db, db.Card(40)!, 370);
        var model = ModCard.Of(card);
        Assert.Equal(370, model.Number);
        Assert.Equal(40, model.SavesAs);
        Assert.Equal(["block0", "block1", "block2"], model.Pages.Select(p => p.Id));
        Assert.Equal(PageKind.Options, model.Pages[1].Kind);
        Assert.Equal(3, model.Pages[1].Options.Count);
        // the one menu's lines lead where the scripts say: line 0 to card 41, line 1 nowhere known, line 2 to two cards (not copied)
        Assert.Equal(new PageTarget(TargetKind.Card, Card: 41), model.Pages[1].Options[0].Exits.Single().Target);
        Assert.Equal(PageTarget.Previous, model.Pages[1].Options[1].Exits.Single().Target);
        Assert.Equal(PageTarget.Previous, model.Pages[1].Options[2].Exits.Single().Target);
        // its picture by number, the game's own name table
        Assert.Equal(Array.IndexOf(Darklands.Cards.PictureNames.All, "xchurch"), card["picture"]!.GetValue<int>());
        // none of the game card's words: neither its texts nor its option lines
        var json = card.ToJsonString();
        foreach (var block in db.Blocks)
        {
            Assert.DoesNotContain(block.Text, json, StringComparison.Ordinal);
            Assert.All(block.Options, o => Assert.DoesNotContain(o, json, StringComparison.Ordinal));
        }
        Assert.All(model.Pages, p => Assert.True(GameCardCopy.IsPlaceholder(p.Text)));
        Assert.Contains("the game's own words are not copied", said, StringComparison.Ordinal);
        Assert.Contains("1 choice leads where the game's does", said, StringComparison.Ordinal);
        // the copy is a card the game reads
        var folder = Directory.CreateTempSubdirectory("dl-copy").FullName;
        try
        {
            Assert.Empty(ModCards.Check(folder, "copy-mod", null, [card]));
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [Fact]
    public async Task TheGameCardsPlainViewCopiesIntoTheModAndShowsResearchOnlyInDeveloperMode()
    {
        var db = TestDatabase();
        await WorkshopWindowTests.Session.Value.Dispatch(() =>
        {
            foreach (var developer in new[] { false, true })
            {
                var copied = new List<int>();
                var page = new CopyFromPage(new CardsContext(db, null, null, ""), () => developer, card =>
                {
                    copied.Add(card.Number);
                    return (true, "Copied.");
                });
                var window = new Window { Width = 1600, Height = 900, Content = page.View };
                try
                {
                    window.Show();
                    page.Show(40);
                    Avalonia.Threading.Dispatcher.UIThread.RunJobs();
                    var texts = Texts(window);
                    Assert.Contains("Card 40 · Test chapel", texts);
                    Assert.Contains("From card 2, the city gate by day.", texts);
                    Assert.Contains("To card 41, test garden.", texts);
                    // the game's words shown from the player's files (here the test's own), never copied
                    Assert.Contains("A test chapel's words.", texts);
                    Assert.Equal(developer, texts.Contains("Research details (developer mode)"));
                    Assert.Equal(developer, texts.Any(t => t.StartsWith("0x28", StringComparison.Ordinal)));
                    Assert.Equal("Copied.", page.Copy());
                    Assert.Equal([40], copied);
                    // every button says what it does
                    Assert.All(window.GetVisualDescendants().OfType<Button>().Where(b => b.TemplatedParent is null),
                        b => Assert.False(string.IsNullOrWhiteSpace(ToolTip.GetTip(b) as string), Tips.WordsOf(b)));
                }
                finally
                {
                    window.Close();
                }
            }
            // without a mod, the copy says why
            var none = new CopyFromPage(new CardsContext(db, null, null, ""), () => false, null);
            Assert.StartsWith("Open or make a mod first", none.Copy(), StringComparison.Ordinal);
        }, CancellationToken.None);
    }

    // ---- helpers ----

    // a game card database of the test's own: card 40 with three blocks (the second a menu of three lines), exits by menu line
    internal static CardDatabase TestDatabase() => new()
    {
        Cards =
        [
            new CardRow { Number = 2, Class = "CityGateByDay", Summary = "The test's gate." },
            new CardRow { Number = 40, Class = "TestChapel", Summary = "A card of the test.", MsgName = "$TestC00", Files = ["testc00"], Pictures = ["xchurch"], At = new Spot("src/Test/TestChapel.cs", 12) },
            new CardRow { Number = 41, Class = "TestGarden", Summary = "Another." },
            new CardRow { Number = 42, Class = "TestCellar", Summary = "And another." },
        ],
        Blocks =
        [
            new BlockRow { File = "testc00", Index = 0, Text = "A test chapel's words." },
            new BlockRow { File = "testc00", Index = 1, Text = "The test asks.", Options = ["...first test line.", "...second test line.", "...third test line."] },
            new BlockRow { File = "testc00", Index = 2, Text = "The test ends." },
        ],
        Exits =
        [
            new ExitRow { From = 2, To = 40 },
            new ExitRow { From = 40, To = 41, MenuLine = 0 },
            new ExitRow { From = 40, To = 41, MenuLine = 2 },
            new ExitRow { From = 40, To = 42, MenuLine = 2 },
        ],
    };

    // the words of every text block and box under <paramref name="root"/>, once laid out
    private static List<string> Texts(Control root)
    {
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        return
        [
            .. root.GetVisualDescendants().OfType<TextBlock>().Select(t => t.Text ?? ""),
            .. root.GetVisualDescendants().OfType<TextBox>().Select(t => t.Text ?? ""),
        ];
    }

    private static ModShell Shell(string game, out Window window)
    {
        var settings = new WorkshopSettings { GameFolder = game };
        var shell = new ModShell(game, settings, () => new CardsOptions { GameFolder = game, LoadOnOpen = false });
        window = new Window { Width = 1920, Height = 1080, Content = shell };
        window.Show();
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        return shell;
    }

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
