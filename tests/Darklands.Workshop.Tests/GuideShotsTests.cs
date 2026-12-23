using System.Text.Json.Nodes;
using Avalonia.Controls;
using Avalonia.VisualTree;
using Avalonia.Interactivity;
using Darklands.Content;
using Darklands.Content.Records;
using Darklands.Workshop.CardEditor;
using Darklands.Workshop.RecordsPage;
using Darklands.Workshop.Shell;

namespace Darklands.Workshop.Tests;

/// <summary>The scenarios of <see cref="GuideShots"/>: one per stretch of the guide.</summary>
[Collection(WorkshopWindowTests.Collection)]
public sealed class GuideShotsTests
{
    private readonly GuideShots _guide = new();

    [Fact]
    public async Task Chapter3_MyLittleShrine()
    {
        if (GameFolder.Files is not { } files)
        {
            return;
        }
        await GuideShots.InTemp("dl-guide3", async root =>
        {
            await WorkshopWindowTests.Session.Value.Dispatch(() =>
            {
                var shell = GuideShots.Shell(files.Root, out var window);
                try
                {
                    // the form, filled in (a dialog of its own)
                    var dialog = new NewModDialog(Path.Combine(root, "mods")) { };
                    dialog.Show();
                    dialog.TypeNameForTests("My little shrine");
                    Avalonia.Threading.Dispatcher.UIThread.RunJobs();
                    _guide.Save(dialog, "01-new-mod-form");
                    _guide.Save(dialog, "03-new-mod-form");
                    dialog.Close();

                    shell.NewMod(Path.Combine(root, "mods", "my-little-shrine"), "My little shrine");
                    _guide.Save(window, "03-overview");

                    shell.Show(ShellPart.CardsKey);
                    _guide.Save(window, "03-no-cards");
                    var editor = shell.CardEditor!;
                    var number = editor.NewCard();
                    _guide.Save(window, "03-first-card");

                    // part 3: the page, its choices, the gift page
                    Assert.Null(editor.Edit(c => CardEdits.SetText(c, 0, "A little shrine stands by the road before the gate of $PlaceName. An old pilgrim sits beside it, a wooden bowl at his feet.\nWhat will you do?")));
                    editor.ShowPage("start");
                    _guide.Save(window, "03-page-drawer");
                    Assert.Null(editor.Edit(c => CardEdits.AddOption(c, 0)));
                    Assert.Null(editor.Edit(c => CardEdits.SetOptionText(c, 0, 0, "...drop a groschen into the bowl.")));
                    Assert.Null(editor.Edit(c => CardEdits.AddOption(c, 0)));
                    Assert.Null(editor.Edit(c => CardEdits.SetOptionText(c, 0, 1, "...nod and walk on to the gate.")));
                    Assert.Null(editor.AddPage("text", 300, 300));
                    var gift = shell.Project!.ModCardOf(number)!.Pages.Last().Id;
                    Assert.Null(editor.Edit(c => CardEdits.RenamePage(c, 1, "gift")));
                    Assert.Null(editor.Edit(c => CardEdits.SetText(c, 1, "The coin rings in the bowl. The old man smiles and presses a gift into your hands. \"May the road be kind to you, friends.\"")));
                    Assert.Null(editor.Edit(c => CardEdits.SetTarget(c, 0, 0, "next", new PageTarget(TargetKind.Page, "gift"))));
                    editor.OpenChoice("start", 0);
                    GuideShots.Fit(window);
                    _guide.Save(window, "03-choices-linked");
                    Assert.Null(editor.Edit(c => CardEdits.SetPart(c, 0, 0, "if", JsonNode.Parse("""{"groschen":1}"""), "Condition")));
                    Assert.Null(editor.Edit(c => CardEdits.SetPart(c, 0, 0, "do", JsonNode.Parse("""{"groschen":-1}"""), "Effect")));
                    editor.OpenChoice("start", 0);
                    GuideShots.Fit(window);
                    GuideShots.Reveal(window, "Shown only if", top: true);
                    _guide.Save(window, "03-choice-effects");

                    // part 4: the card settings
                    Assert.Null(editor.Edit(c => CardEdits.SetTitle(c, "The shrine at the gate")));
                    editor.ShowSettings(true);
                    _guide.Save(window, "03-card-settings");
                    editor.ShowPicker(true);
                    _guide.Save(window, "03-picture-picker");
                    Assert.Null(editor.PickPicture(JsonValue.Create(145)));
                    Assert.Null(editor.AddLineForTests("cityGate"));
                    Assert.Null(shell.Project.EditStory(s => StoryWays.SetLine(s, 0, "text", "...stop at the little shrine by the road.")));
                    editor.ShowSettings(true);
                    editor.ShowWhere(true);
                    // the menu folded: a picture of the guide never holds the game's own words
                    editor.ShowMenuOf(0, false);
                    GuideShots.Reveal(window, "Where the player finds it", top: true);
                    _guide.Save(window, "03-way-in-line");

                    // part 5: the whole mod
                    editor.ShowMap();
                    GuideShots.Fit(window);
                    _guide.Save(window, "03-story-map");

                    // part 6: the item
                    shell.Show("new:item");
                    Assert.Null(shell.Records.AddNewItem("Pilgrim's staff", new ItemKind(ItemKinds.Weapon, "polearm")));
                    var staff = shell.Project.AddedItems[0].Id;
                    Assert.Null(shell.Records.SetNewItemField(staff, NewItems.ShortNameField, "Staff"));
                    Assert.Null(shell.Records.SetNewItemField(staff, NewWeapon.DamageField, "5"));
                    Assert.Null(shell.Records.SetNewItemField(staff, NewWeapon.BlowTimeField, "45"));
                    Assert.Null(shell.Records.SetNewItemField(staff, RecordsProject.ShopsStockField, "chance"));
                    shell.Records.ShowNewThing(staff);
                    shell.Records.Refresh();
                    window.Height = 1900;
                    _guide.Save(window, "03-new-item");
                    window.Height = 900;

                    // the gift page gives it
                    shell.Show(ShellPart.CardsKey);
                    editor.Show(number, "gift");
                    var change = CardPhrases.AddEffect(null, "giveItem", shell.Project.PhraseNames());
                    change = CardPhrases.ChangeEffect(change.Value, CardPhrases.Rows(change.Value)[0], "giveItem", staff, shell.Project.PhraseNames());
                    Assert.Null(change.Refused);
                    Assert.Null(editor.Edit(c => CardEdits.SetPart(c, 1, null, "do", change.Value, "Effect")));
                    Assert.Null(editor.Edit(c => CardEdits.SetText(c, 1, "The coin rings in the bowl. The old man smiles and presses a gift into your hands: $ItemName. \"May the road be kind to you, friends.\"")));
                    editor.ShowPage("gift");
                    _guide.Save(window, "03-give-item");

                    // part 7: write about the mod, check
                    Assert.Null(shell.Records.SetAbout("My little shrine", "1.0.0", "A little shrine on the road before a city's gate, with an old pilgrim and his gift.", "A modder", ""));
                    shell.Check();
                    shell.ProblemsPanel.Toggle();
                    _guide.Save(window, "03-check");
                    shell.ProblemsPanel.Toggle();

                    // part 8: the Try panel of the card's first page
                    editor.ShowPage("start");
                    editor.ShowTry(true);
                    GuideShots.ScrollDrawer(window, "Title (for you only)", null);
                    _guide.Save(window, "03-try-panel");
                    editor.ShowTry(false);

                    // part 9: pack
                    Assert.NotNull(shell.Pack(ask: true));
                    _guide.Save(window, "03-pack");

                    // the mod and a scenario at the city gate, for the in-game shot (the headless host plays them)
                    shell.Save();
                    _guide.KeepForGame(shell.Project.Folder, GameScenario("The city gate, by day, with the lines of the mod", card: 2));
                }
                finally
                {
                    window.Close();
                }
            }, CancellationToken.None);
        });
    }

    // the wayside-shrine example opened as a copy: the chapters 2, 4 to 11 use it
    private async Task WithExample(string name, Func<ModShell, Window, string, Task> use, Action<string>? beforeOpen = null, double width = 1500, double height = 900)
    {
        if (GameFolder.Files is not { } files)
        {
            return;
        }
        await GuideShots.InTemp(name, async root =>
        {
            var folder = ModCardCheckTests.CopyExampleMod(Path.Combine(root, "mods", "wayside-shrine"));
            beforeOpen?.Invoke(folder);
            Task? later = null;
            await WorkshopWindowTests.Session.Value.Dispatch(() =>
            {
                var shell = GuideShots.Shell(files.Root, out var window, width, height);
                try
                {
                    shell.OpenMod(folder);
                    later = use(shell, window, root);
                }
                finally
                {
                    window.Close();
                }
            }, CancellationToken.None);
            if (later is not null)
            {
                await later;
            }
        });
    }

    [Fact]
    public async Task Chapters4And5_StoryMapAndStoryboard() => await WithExample("dl-guide45", (shell, window, root) =>
    {
        shell.Show(ShellPart.CardsKey);
        var editor = shell.CardEditor!;
        editor.ShowMap();
        GuideShots.Fit(window);
        _guide.Save(window, "04-story-map");

        // a small card: the robbers on the road
        editor.Show(367);
        editor.DismissGuide();
        GuideShots.Fit(window);
        _guide.Save(window, "05-storyboard");
        var road = shell.Project!.ModCardOf(367)!.Pages.First(p => Darklands.Workshop.CardEditor.StoryBoard.TitleOf(p.Id) == "Road").Id;
        editor.ShowPage(road);
        _guide.Save(window, "05-linked-pages");
        _guide.Save(window, "05-page-drawer");

        // a title with a space: the warning and the button
        var box = window.GetVisualDescendants().OfType<TextBox>().First(b => b.Text == road);
        box.Text = "Road to the gate";
        GuideShots.ScrollDrawer(window, "Title (for you only)", 0);
        _guide.Save(window, "05-safe-title");
        box.Text = road;

        // a choice with its condition and effect written as sentences: the shrine's choices
        editor.Show(366);
        var card = shell.Project!.ModCardOf(366)!;
        var withDo = card.Pages.SelectMany(p => p.Options.Select(o => (Page: p, Option: o))).OrderByDescending(x => (x.Option.Json["do"] is not null ? 1 : 0) + (x.Option.Json["if"] is not null ? 1 : 0)).First();
        editor.OpenChoice(withDo.Page.Id, withDo.Option.Index);
        // (the card has too many pages to read when it is whole in view: the choice's own page is, with its neighbours)
        GuideShots.ShowBox(window, "page:" + withDo.Page.Id, 270);
        GuideShots.Reveal(window, "Shown only if", top: true);
        _guide.Save(window, "05-choice");

        editor.CloseDrawer();
        editor.ShowSettings(true);
        _guide.Save(window, "05-card-settings");
        editor.ShowPicker(true);
        _guide.Save(window, "05-picture-picker");
        editor.ShowPicker(false);
        return Task.CompletedTask;
    }, width: 1700);

    [Fact]
    public async Task Chapters2And11_WindowProblemsAndPacked() => await WithExample("dl-guide2", (shell, window, root) =>
    {
        // a warning: a new card still holding the editor's placeholders; a mistake: a city's blacksmith share written out of range by hand
        shell.Show(ShellPart.CardsKey);
        shell.CardEditor!.Show(367);
        shell.CardEditor.NewCard();
        shell.Save();
        shell.Show(ShellPart.KindKey("city"));
        shell.Records.ShowRecord(3);
        Assert.Null(shell.Records.SetField("shopBlacksmith", "30"));
        shell.Save();
        var cities = Path.Combine(shell.Project!.Folder, "records", "cities.json");
        File.WriteAllText(cities, File.ReadAllText(cities).Replace("\"shopBlacksmith\": 30", "\"shopBlacksmith\": 300", StringComparison.Ordinal));
        shell.Records.RunCheck();
        shell.Show(ShellPart.CardsKey);
        shell.CardEditor.Show(367);
        GuideShots.Fit(window);
        if (!shell.ProblemsPanel.IsOpen)
        {
            shell.ProblemsPanel.Toggle();
        }
        _guide.Save(window, "02-mod-window");
        _guide.Save(window, "02-problems");

        // the same mod with the mistake mended: the notes and warnings left
        File.WriteAllText(cities, File.ReadAllText(cities).Replace("\"shopBlacksmith\": 300", "\"shopBlacksmith\": 30", StringComparison.Ordinal));
        shell.Records.RunCheck();
        if (!shell.ProblemsPanel.IsOpen)
        {
            shell.ProblemsPanel.Toggle();
        }
        _guide.Save(window, "11-check");
        return Task.CompletedTask;
    }, width: 1700);

    [Fact]
    public async Task Chapter6_QuestsAndRoad() => await WithExample("dl-guide6", (shell, window, root) =>
    {
        shell.Show(ShellPart.StateKey);
        window.Height = 1500;
        _guide.Save(window, "06-quests-state");
        window.Height = 900;
        Assert.Null(shell.Project!.EditStory(s => StoryWays.NewQuest(s, "blessing")));
        // the new quest's form filled in, its journal entry still the editor's words (amber)
        void Set(string key, string json) =>
            Assert.Null(shell.Project!.EditStory(s => QuestEdits.Set(s, "blessing", key, System.Text.Json.Nodes.JsonNode.Parse(json))));
        Set("title", "\"A candle for $blessingDestination\"");
        Set("giver", """{ "draw": "woman" }""");
        Set("destination", """{ "random": ["city", "monastery"], "distance": "near" }""");
        Set("reward", """{ "florins": [2, 4], "fame": 1 }""");
        Set("expires", """{ "days": 30 }""");
        shell.Records.OpenQuest("blessing");
        shell.Show(ShellPart.CardsKey);
        shell.Show(ShellPart.StateKey);
        window.Height = 1300;
        GuideShots.Reveal(window, "Quest: A candle", top: true);
        _guide.Save(window, "06-quest-journal");
        window.Height = 900;
        shell.Show(ShellPart.RoadKey);
        _guide.Save(window, "06-road-gates");
        return Task.CompletedTask;
    }, width: 1700);

    [Fact]
    public async Task Chapters7And8_NewThingsAndChanges() => await WithExample("dl-guide78", (shell, window, root) =>
    {
        foreach (var (word, shot) in new[] { ("item", "07-new-item"), ("saint", "07-new-saint"), ("enemy", "07-new-enemy"), ("formula", "07-new-potion") })
        {
            // the potions' part is named by its kind of record, "formula"; a word that names no part would leave the page before it showing
            var part = ShellPart.NewKeyOf(word);
            Assert.NotNull(part);
            shell.Show(part);
            Assert.Equal(part, shell.Current);
            window.Height = 1500;
            _guide.Save(window, shot);
            window.Height = 900;
        }
        // a record under Changes to the game, with a change made
        shell.Show(ShellPart.KindKey("item"));
        shell.Records.ShowRecord(7);
        var items = RecordCatalogue.Kind("item")!;
        var game = shell.Project!.GameValue(items, 7, items.Field("value")!);
        Assert.Null(shell.Records.SetField("value", (game + 25).ToString(System.Globalization.CultureInfo.InvariantCulture)));
        _guide.Save(window, "08-record-page");
        shell.Records.FindChild<TextBox>()!.Text = "sword";
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        var dialog = new ChangeManyDialog(shell.Records) { Width = 760, Height = 700 };
        dialog.Show();
        dialog.Choose("value", 10);
        _guide.Save(dialog, "08-change-many");
        dialog.Close();
        return Task.CompletedTask;
    }, width: 1700);

    [Fact]
    public async Task Chapters9And10_MediaAndTry() => await WithExample("dl-guide910", (shell, window, root) =>
    {
        shell.Show(ShellPart.PicturesKey);
        _guide.Save(window, "09-pictures");
        shell.Show(ShellPart.SoundsKey);
        _guide.Save(window, "09-sounds");
        shell.Show(ShellPart.CardsKey);
        shell.CardEditor!.Show(366);
        shell.CardEditor.DismissGuide();
        shell.CardEditor.ShowPage("shrine");
        shell.CardEditor.ShowTry(true);
        GuideShots.ScrollDrawer(window, "Title (for you only)", null);
        _guide.Save(window, "10-try-panel");
        // the mod and a scenario on its first card, for the in-game shot
        _guide.KeepForGame(shell.Project!.Folder, GameScenario("Card 366 of the wayside shrine, as the Try starts it", card: 366, previous: 2));
        return Task.CompletedTask;
    }, width: 1700);

    [Fact]
    public async Task Chapter11_Packed() => await WithExample("dl-guide11", (shell, window, root) =>
    {
        shell.Show(ShellPart.CardsKey);
        shell.CardEditor!.DismissGuide();
        Assert.NotNull(shell.Pack(ask: true));
        _guide.Save(window, "11-packed");
        return Task.CompletedTask;
    }, width: 1700);

    [Fact]
    public async Task Chapters1And3And12_StartPages() 
    {
        if (GameFolder.Files is not { } files)
        {
            return;
        }
        await GuideShots.InTemp("dl-guide-start", async root =>
        {
            // the game folder known: the two doors
            await WorkshopWindowTests.Session.Value.Dispatch(() =>
            {
                var window = new WorkshopWindow(new WorkshopSettings { GameFolder = files.Root }, []) { Width = 1500, Height = 900 };
                window.Show();
                try
                {
                    _guide.Save(window, "01-start-page");
                    _guide.Save(window, "03-start-page");
                    _guide.Save(window, "12-translate-door");
                }
                finally
                {
                    window.Close();
                }
            }, CancellationToken.None);

            // the game folder not known: the window finds a game on this machine by itself, so the page is built alone
            // (StartPage with no game folder) and hosted in a plain window; only the window's top bar is missing
            await WorkshopWindowTests.Session.Value.Dispatch(() =>
            {
                var page = new StartPage([], 0, null, null)
                {
                    Open = _ => { },
                    NewPack = () => { },
                    OpenFolder = () => { },
                    ChooseGame = () => { },
                    Link = _ => { },
                };
                var window = new Window
                {
                    Width = 1500,
                    Height = 900,
                    Content = page.Build(),
                    FontFamily = WorkshopTheme.UiFont,
                    FontSize = 13,
                    Background = WorkshopTheme.Brush(WorkshopTheme.Bg),
                    Foreground = WorkshopTheme.Brush(WorkshopTheme.Text),
                };
                window.Show();
                try
                {
                    _guide.Save(window, "01-no-game");
                }
                finally
                {
                    window.Close();
                }
            }, CancellationToken.None);
        });
    }

    // a scenario file's text: a Quick Start party at the card, in the first city, at noon
    private static string GameScenario(string title, int card, int? previous = null) =>
        new Darklands.Simulation.GameScenario { Title = title, Card = card, PreviousCard = previous, Place = 0, Hour = 12 }.ToJson();

    /// <summary>A picture never shows this machine's folders: the temporary folder and the game's folder read as a player's.</summary>
    [Fact]
    public async Task ThePicturesShowAPlayersFoldersNeverThisMachines()
    {
        await WorkshopWindowTests.Session.Value.Dispatch(() =>
        {
            var mod = Path.Combine(Path.GetTempPath(), "dl-guide3xYz", "mods", "my-little-shrine");
            var line = new TextBlock { Text = $"Made the mod my-little-shrine in {mod}." };
            var runs = new TextBlock { Inlines = [new Avalonia.Controls.Documents.Run($"Opened {mod}")] };
            var box = new TextBox { Text = mod };
            var game = new TextBlock { Text = "Game " + Environment.GetEnvironmentVariable("DARKLANDS_DIR") };
            var window = new Window { Content = new StackPanel { Children = { line, runs, box, game } } };
            window.Show();
            try
            {
                GuideShots.NeutralPaths(window);
                var shown = Path.Combine(@"C:\Games\Walpurgis", "mods", "my-little-shrine");
                Assert.Equal($"Made the mod my-little-shrine in {shown}.", line.Text);
                Assert.Equal($"Opened {shown}", ((Avalonia.Controls.Documents.Run)runs.Inlines![0]).Text);
                Assert.Equal(shown, box.Text);
                Assert.Equal(Environment.GetEnvironmentVariable("DARKLANDS_DIR") is { Length: > 0 } ? @"Game C:\Games\Walpurgis\DARKLAND" : "Game ", game.Text);
            }
            finally
            {
                window.Close();
            }
        }, CancellationToken.None);
    }

    // the pictures the guide shows twice or more on purpose: one state of the window that several chapters, or two passages of a
    // chapter, speak of, each with its own caption
    private static readonly IReadOnlyList<string[]> RepeatedOnPurpose =
    [
        ["01-new-mod-form", "03-new-mod-form"],
        ["01-start-page", "03-start-page", "12-translate-door"],
        ["02-mod-window", "02-problems"],
        ["05-linked-pages", "05-page-drawer"],
    ];

    /// <summary>
    /// The guide's pictures that are the same file are only those repeated on purpose. Any other pair means that a scenario above saved
    /// the page before it a second time (once so for the new potion, which showed the enemy types).
    /// </summary>
    [Fact]
    public void ThePicturesOfTheGuide_AreTheSameFileOnlyOnPurpose()
    {
        var images = Path.Combine(ModCardCheckTests.ExampleModsFolder(), "..", "workshop", "images");
        var same = Directory.GetFiles(images, "*.png")
            .GroupBy(f => Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(File.ReadAllBytes(f))), f => Path.GetFileNameWithoutExtension(f))
            .Select(g => g.Order(StringComparer.Ordinal).ToArray())
            .Where(names => names.Length > 1)
            .Where(names => !RepeatedOnPurpose.Any(pair => names.All(pair.Contains)))
            .Select(names => string.Join(" = ", names))
            .ToList();
        Assert.Empty(same);
    }

    /// <summary>
    /// The two in-game pictures: the headless host's 320x200 frames (<c>out/gate.png</c>, <c>out/try.png</c> in the folder of
    /// DARKLANDS_WORKSHOP_GUIDE_GAME) made four times larger, pixel by pixel, as the pictures of the guide.
    /// </summary>
    [Fact]
    public void InGamePictures_AreEnlarged()
    {
        if (!_guide.On || Environment.GetEnvironmentVariable("DARKLANDS_WORKSHOP_GUIDE_GAME") is not { Length: > 0 } kept)
        {
            return;
        }
        foreach (var (from, name) in new[] { ("gate.png", "03-in-game"), ("try.png", "10-in-game") })
        {
            var path = Path.Combine(kept, "out", from);
            if (File.Exists(path))
            {
                _guide.Enlarge(path, name, 4);
            }
        }
    }

}
