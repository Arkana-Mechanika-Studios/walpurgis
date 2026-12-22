using System.Text.Json.Nodes;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.LogicalTree;
using Avalonia.VisualTree;
using Darklands.Content;
using Darklands.Simulation;
using Darklands.Workshop.CardEditor;
using Darklands.Workshop.Cards;
using Darklands.Workshop.CardsPage;
using Darklands.Workshop.RecordsPage;
using Darklands.Workshop.Shell;

namespace Darklands.Workshop.Tests;

/// <summary>
/// The fixes of the newcomer trips a writer found while writing the Workshop guide's first chapter (the list of 15): the New mod hint,
/// About's label, the story map of an empty mod, the road page, placeholder texts, the saved-game place of a new card, the item
/// picker, ids without apostrophes, the "↵ Enter" cue, the shop labels, "Carry it there" in the shop, the toolbar's Try, Pack's
/// dialogs, "choice" everywhere and the guide's links. With DARKLANDS_WORKSHOP_TRIPS_SHOTS set, the most visible states are saved
/// there as pictures.
/// </summary>
[Collection(WorkshopWindowTests.Collection)]
public sealed class NewcomerTripsTests
{
    // ---- trip 1, 2: the New mod hint, About's label ----

    [Fact]
    public void TheNewModFormSaysWhereAboutReallyIs()
    {
        var hint = typeof(NewModDialog).Assembly.GetType(typeof(NewModDialog).FullName!)!;
        var source = File.ReadAllText(Path.Combine(RepoRoot(), "src", "Darklands.Workshop", "Records", "NewModDialog.cs"));
        Assert.DoesNotContain("The toolbar's About", source, StringComparison.Ordinal);
        Assert.Contains("… menu › About this mod, or on the Overview", source, StringComparison.Ordinal);
        Assert.NotNull(hint);
    }

    [Fact]
    public async Task AboutSaysItIsSavedAtOnceAndWritesModJsonAtOnce()
    {
        if (GameFolder.Files is not { } files)
        {
            return;
        }
        await InTempFolder("dl-trip-about", async root =>
        {
            await Dispatch(() =>
            {
                var shell = Shell(files.Root, out var window);
                try
                {
                    shell.NewMod(Path.Combine(root, "mods", "about-mod"), "About mod");
                    var form = shell.Records.AboutForm()!;
                    var texts = Texts(form);
                    Assert.Contains(RecordsView.SavedAtOnceWords, texts.Concat(ToolTips(form)));
                    Assert.Contains("Saved at once, not with Ctrl+S.", texts);
                    Assert.Contains("Save these now", Buttons(form).Select(Words));
                    // it writes at once, without the mod's Save, and leaves the mod's own undo history alone
                    Assert.Null(shell.Records.SetAbout("About mod", "1.0.1", "A little mod.", "Someone", "MIT"));
                    Assert.Contains("1.0.1", File.ReadAllText(Path.Combine(root, "mods", "about-mod", "mod.json")), StringComparison.Ordinal);
                    Assert.Equal("", shell.UnsavedWords);
                }
                finally
                {
                    window.Close();
                }
            });
        });
    }

    // ---- trip 3: an empty mod has a story map ----

    [Fact]
    public async Task AnEmptyModShowsTheStoryMapWithABigNewCardAndTheTryIsGreyedWithAReason()
    {
        if (GameFolder.Files is not { } files)
        {
            return;
        }
        await InTempFolder("dl-trip-empty-map", async root =>
        {
            await Dispatch(() =>
            {
                var shell = Shell(files.Root, out var window);
                try
                {
                    shell.NewMod(Path.Combine(root, "mods", "empty-map"), "Empty map");
                    shell.Show(ShellPart.CardsKey);
                    var editor = Assert.IsType<CardEditorView>(shell.Page);
                    Assert.True(editor.MapShown);
                    var texts = Texts(window);
                    Assert.Contains(CardEditorView.EmptyMapWords, texts);
                    Assert.Contains("Story map", texts);
                    Assert.DoesNotContain("The mod has no cards yet.", texts);
                    Shot(window, "empty-story-map");
                    // nothing to try yet: the toolbar's Try says why
                    Assert.False(editor.HasTry);
                    Assert.Contains("no card to try yet", editor.TryWhyNot, StringComparison.Ordinal);
                    // New card from the map opens the card as its storyboard
                    var number = editor.NewCard();
                    Assert.False(editor.MapShown);
                    Assert.Equal(number, editor.CardShown);
                    // with a card, the map is the same page and the toolbar's Try offers a card of the modder's choice
                    editor.ShowMap();
                    Assert.True(editor.MapShown);
                    Assert.True(editor.HasTry);
                    var tryPanel = Assert.IsAssignableFrom<Control>(shell.TryContent);
                    Assert.Contains("Try the card", Texts(tryPanel));
                    Assert.Single(tryPanel.GetLogicalDescendants().OfType<ComboBox>(), c => c.ItemsSource is IEnumerable<string> list && list.Any(s => s.Contains($"card {number}", StringComparison.Ordinal)));
                }
                finally
                {
                    window.Close();
                }
            });
        });
    }

    // ---- trip 4: the road page ----

    [Fact]
    public async Task TheRoadPageHasOneTitleHonestHelpAndAnAddALineButtonThatOpensTheCardsSettings()
    {
        if (GameFolder.Files is not { } files)
        {
            return;
        }
        await InTempFolder("dl-trip-road", async root =>
        {
            await Dispatch(() =>
            {
                var shell = Shell(files.Root, out var window);
                try
                {
                    shell.NewMod(Path.Combine(root, "mods", "road-mod"), "Road mod");
                    shell.Show(ShellPart.RoadKey);
                    var texts = Texts(window);
                    Assert.Contains(ShellPart.RoadTitle, texts);
                    Assert.DoesNotContain(texts, t => t.Contains("CARDS.md", StringComparison.Ordinal) || t.Contains("on the road and at gates", StringComparison.OrdinalIgnoreCase));
                    Assert.Contains(RecordsView.NoLinesWords, texts);
                    Assert.Contains(RecordsView.NoEncountersWords, texts);
                    Assert.Contains("Card settings › Where the player finds it", RecordsView.NoLinesWords, StringComparison.Ordinal);
                    // no card of its own yet: the button is greyed with its reason
                    var add = Buttons(window).Single(b => Words(b) == "Add a line…");
                    Assert.False(add.IsEnabled);
                    Assert.Contains("no card of its own", (string)ToolTip.GetTip(add)!, StringComparison.Ordinal);
                    // a card: the button lists it, and the choice opens that card's settings at where the player finds it
                    shell.Show(ShellPart.CardsKey);
                    var editor = shell.CardEditor!;
                    var number = editor.NewCard();
                    shell.Show(ShellPart.RoadKey);
                    Assert.True(Buttons(window).Single(b => Words(b) == "Add a line…").IsEnabled);
                    shell.Records.OpenWhereSettings(number);
                    Assert.Equal(ShellPart.CardsKey, shell.Current);
                    Assert.True(editor.SettingsShown);
                    Assert.Equal(number, editor.CardShown);
                    Assert.Contains("A line on a menu", Buttons(window).Select(Words));
                }
                finally
                {
                    window.Close();
                }
            });
        });
    }

    // ---- trip 5, 13: placeholders in Check, Pack's questions and result ----

    [Fact]
    public async Task CheckReportsEachPlaceholderAndPackAsksThenTellsWhereTheZipIs()
    {
        if (GameFolder.Files is not { } files)
        {
            return;
        }
        await InTempFolder("dl-trip-pack", async root =>
        {
            await Dispatch(() =>
            {
                var shell = Shell(files.Root, out var window);
                try
                {
                    shell.NewMod(Path.Combine(root, "mods", "pack-mod"), "Pack mod");
                    shell.Show(ShellPart.CardsKey);
                    var editor = shell.CardEditor!;
                    var number = editor.NewCard();
                    // a choice and a line on the gate's menu, all still the editor's words
                    Assert.Null(editor.Edit(c => CardEdits.AddOption(c, 0)));
                    Assert.Null(shell.Project!.EditStory(s => StoryWays.AddLine(s, number, "cityGate"), number));
                    var left = shell.Project.PlaceholdersLeft();
                    Assert.Equal(3, left.Count);
                    shell.Check();
                    var warnings = shell.ProblemsPanel.Problems.Where(p => p.Level == MessageLevel.Warning && p.Text.Contains("placeholder", StringComparison.Ordinal)).ToList();
                    Assert.Equal(3, warnings.Count);
                    Assert.All(warnings, w => Assert.Equal(number, w.Place!.Record));
                    Assert.Contains(warnings, w => w.Place!.Field == "start");
                    Assert.Contains(warnings, w => w.Place!.Field == Placeholders.WhereField);
                    // a click on a page's goes to the page; a click on the line's goes to the card's settings
                    shell.GoToProblem(warnings.First(w => w.Place!.Field == "start"));
                    Assert.Equal("start", editor.PageShown);
                    shell.GoToProblem(warnings.First(w => w.Place!.Field == Placeholders.WhereField));
                    Assert.True(editor.SettingsShown);

                    // Pack to share… asks first, and packs nothing
                    Assert.Null(shell.Pack(ask: true));
                    Assert.True(shell.DialogShown);
                    Assert.Contains("Some texts are still placeholders", shell.DialogTexts);
                    Assert.Contains(shell.DialogButtons, b => Words(b) == "Pack anyway");
                    Shot(window, "pack-asks-about-placeholders");
                    Assert.Empty(Directory.EnumerateFiles(Path.Combine(root, "mods"), "*.zip"));
                    // "Pack anyway" packs and tells where the zip is
                    var zip = shell.PackAnyway();
                    Assert.NotNull(zip);
                    Assert.True(File.Exists(zip));
                    Assert.True(shell.DialogShown);
                    Assert.Contains("Packed", shell.DialogTexts);
                    Assert.Contains(zip, shell.DialogTexts);
                    Assert.Contains(shell.DialogButtons, b => Words(b) == "Show in folder");
                    Shot(window, "pack-result");
                    shell.CloseDialog();
                    Assert.False(shell.DialogShown);
                    // written words: nothing to ask, and the pack goes straight through
                    Assert.Null(editor.Edit(c => CardEdits.SetText(c, 0, "A little shrine.")));
                    Assert.Null(editor.Edit(c => CardEdits.SetOptionText(c, 0, 0, "...nod and walk on.")));
                    Assert.Null(shell.Project.EditStory(s => StoryWays.SetLine(s, 0, "text", "...stop at the shrine.")));
                    Assert.Empty(shell.Project.PlaceholdersLeft());
                    Assert.NotNull(shell.Pack(ask: true));
                    Assert.Contains("Packed", shell.DialogTexts);
                }
                finally
                {
                    window.Close();
                }
            });
        });
    }

    // ---- trip 6: the saved-game place follows the way in ----

    [Fact]
    public async Task ACardReachedFromTheGateIsSavedAsTheGateAndOneUndoTakesBothBack()
    {
        if (GameFolder.Files is not { } files)
        {
            return;
        }
        await InTempFolder("dl-trip-saves", async root =>
        {
            await Dispatch(() =>
            {
                var shell = Shell(files.Root, out var window);
                try
                {
                    shell.NewMod(Path.Combine(root, "mods", "saves-mod"), "Saves mod");
                    shell.Show(ShellPart.CardsKey);
                    var editor = shell.CardEditor!;
                    var number = editor.NewCard();
                    var project = shell.Project!;
                    Assert.Equal(12, project.ModCardOf(number)!.SavesAs);
                    // a line at the gate: the gate's card, in the same step as the line
                    Assert.Null(project.EditStory(s => StoryWays.AddLine(s, number, "cityGate"), number));
                    Assert.Equal(2, project.ModCardOf(number)!.SavesAs);
                    Assert.Contains("follows the card's way in", editor.SavesFollowWords, StringComparison.Ordinal);
                    // by night, the night card
                    Assert.Null(project.EditStory(s => StoryWays.SetLine(s, 0, "when", "night"), number));
                    Assert.Equal(3, project.ModCardOf(number)!.SavesAs);
                    // one Undo takes the time and the place back together
                    Assert.NotNull(shell.Undo());
                    Assert.Equal(2, project.ModCardOf(number)!.SavesAs);
                    Assert.NotNull(shell.Undo());
                    Assert.Equal(12, project.ModCardOf(number)!.SavesAs);
                    Assert.Empty(StoryWays.Lines(project.Story, number));
                    // an encounter on the road: the map
                    Assert.Null(project.EditStory(s => StoryWays.AddEncounter(s, number), number));
                    Assert.Equal(12, project.ModCardOf(number)!.SavesAs);
                    // a place picked by hand stays
                    Assert.Null(editor.Edit(c => CardEdits.SetSavesAs(c, 0x1D)));
                    Assert.Null(project.EditStory(s => StoryWays.AddLine(s, number, "cityGate"), number));
                    Assert.Equal(0x1D, project.ModCardOf(number)!.SavesAs);
                }
                finally
                {
                    window.Close();
                }
            });
        });
    }

    [Fact]
    public void ThePlaceFollowsOnlyWhenTheCardIsReachedOneWay()
    {
        var story = new JsonObject
        {
            ["attachments"] = new JsonArray(new JsonObject { ["at"] = "inn", ["when"] = "day", ["card"] = 366, ["text"] = "x" }),
            ["encounters"] = new JsonArray(new JsonObject { ["card"] = 367, ["terrain"] = new JsonArray("road"), ["when"] = "day", ["weight"] = 1 }),
        };
        Assert.Equal(0x1D, StoryWays.SavesAsFollowing(story, 366, 12));
        Assert.Null(StoryWays.SavesAsFollowing(story, 366, 0x1D));
        Assert.Equal(12, StoryWays.SavesAsFollowing(story, 367, 2));
        Assert.Null(StoryWays.SavesAsFollowing(story, 368, 12));
        // reached both ways, or pointed elsewhere by hand: left alone
        story["encounters"] = new JsonArray(new JsonObject { ["card"] = 366, ["terrain"] = new JsonArray("road"), ["when"] = "day", ["weight"] = 1 });
        Assert.Null(StoryWays.SavesAsFollowing(story, 366, 12));
        Assert.Null(StoryWays.SavesAsFollowing(new JsonObject { ["attachments"] = story["attachments"]!.DeepClone() }, 366, 40));
        // the card a city state shows on arriving: a game saved in it wakes before the city, not at the map's edge
        story = new JsonObject { ["cityStates"] = new JsonObject { ["siege"] = new JsonObject { ["arrival"] = 366 } } };
        Assert.Equal(4, StoryWays.SavesAsFollowing(story, 366, 12));
        Assert.Null(StoryWays.SavesAsFollowing(story, 366, 4));
        Assert.Null(StoryWays.SavesAsFollowing(story, 366, 40));
        Assert.Contains("before a city", StoryWays.SavesFollowWords(story, 366, 4), StringComparison.Ordinal);
    }

    [Fact]
    public async Task ALineAddedFromTheCardSettingsSavesTheCardAsTheGateAndTheCheckHasNoNoteAboutIt()
    {
        if (GameFolder.Files is not { } files)
        {
            return;
        }
        await InTempFolder("dl-trip-gate-ui", async root =>
        {
            await Dispatch(() =>
            {
                var shell = Shell(files.Root, out var window);
                try
                {
                    shell.NewMod(Path.Combine(root, "mods", "gate-mod"), "Gate mod");
                    shell.Show(ShellPart.CardsKey);
                    var editor = shell.CardEditor!;
                    var number = editor.NewCard();
                    // the card settings' own "add a line" button, the editor's path (not the project's edit alone)
                    shell.Records.OpenWhereSettings(number);
                    Assert.Null(editor.AddLineForTests("cityGate"));
                    Assert.Equal(2, shell.Project!.ModCardOf(number)!.SavesAs);
                    shell.Check();
                    Assert.DoesNotContain(shell.ProblemsPanel.Problems, p => p.Text.Contains("saves the game as", StringComparison.Ordinal));
                }
                finally
                {
                    window.Close();
                }
            });
        });
    }

    [Fact]
    public void TheGamesNotesAboutSavedGamesAndKindsAreToldInPlainWords()
    {
        var elsewhere = PlainNotes.Of("attachment #1: card 366 saves as card 12; a game saved in it and loaded without the mod wakes there, away from the cityGate: \"savesAs\": 2 wakes it where the party was");
        Assert.StartsWith("Card 366 is reached from the city gate but saves the game as card 12", elsewhere, StringComparison.Ordinal);
        Assert.DoesNotContain("savesAs", elsewhere, StringComparison.Ordinal);
        Assert.DoesNotContain("attachment", elsewhere, StringComparison.Ordinal);
        // with the mod's id in front, as the road page's list has it, and for an encounter
        Assert.StartsWith("Card 5 is reached from the road", PlainNotes.Of("m: encounter #1: card 5 saves as card 2; a game saved in it and loaded without the mod wakes there, away from the road: \"savesAs\": 12 (the map) wakes it where the party stood"), StringComparison.Ordinal);
        Assert.StartsWith("Card 7 is reached from a menu but has no place", PlainNotes.Of("attachment #2: card 7 names no \"savesAs\"; a game saved in it cannot be loaded without the mod: \"savesAs\": 2 wakes it where the party was"), StringComparison.Ordinal);
        var kinds = PlainNotes.Of("\"kinds\" names \"records\" but the mod holds none (record changes (records/))");
        Assert.StartsWith("The mod's list of what it holds names record changes, but it has none", kinds, StringComparison.Ordinal);
        Assert.DoesNotContain("\"kinds\"", kinds, StringComparison.Ordinal);
        // any other note is left as the game said it
        Assert.Equal("something else", PlainNotes.Of("something else"));
    }

    // ---- trip 7: the item picker ----

    [Fact]
    public async Task TheItemPickerListsTheModsOwnFirstFindsByNameAndChoosesNothingForTheModder() => await Dispatch(() =>
    {
        var names = new HelpOption[]
        {
            new("item:1", "Aaa dagger"), new("item:2", "Bread"), new("mod:staff", "Pilgrim's staff (this mod)"), new("item:3", "Candle"),
        };
        string? picked = null;
        var pick = new SearchPick(names, "", "Choose an item…", v => picked = v);
        Assert.Equal("Choose an item…", pick.Shown);
        Assert.Equal(["This mod", "Pilgrim's staff", "The game's", "Aaa dagger", "Bread", "Candle"], pick.Entries);
        pick.Search("bre");
        Assert.Equal(["The game's", "Bread"], pick.Entries);
        pick.Search("zzz");
        Assert.Equal(["Nothing has that name."], pick.Entries);
        pick.Search("");
        pick.Choose("mod:staff");
        Assert.Equal("mod:staff", picked);
        Assert.Equal("mod:staff", pick.Selected);
        // a value already written is shown by its name
        Assert.Equal("Bread", new SearchPick(names, "item:2", "Choose an item…", _ => { }).Shown);
    });

    [Fact]
    public void GiveAndTakeStartWithNoItemChosen()
    {
        var names = new PhraseNames([new("item:1", "Aaa dagger")], [], [], [], [], [], [], []);
        foreach (var key in new[] { "giveItem", "takeItem" })
        {
            var added = CardPhrases.AddEffect(null, key, names);
            Assert.Null(added.Refused);
            Assert.Equal("", (string?)added.Value!.AsObject()[key]!.GetValue<string>());
        }
    }

    [Fact]
    public async Task CheckNamesAGiveWithNoItemChosenAndGoesToItsPage()
    {
        if (GameFolder.Files is not { } files)
        {
            return;
        }
        await InTempFolder("dl-trip-unchosen", async root =>
        {
            await Dispatch(() =>
            {
                var shell = Shell(files.Root, out var window);
                try
                {
                    shell.NewMod(Path.Combine(root, "mods", "unchosen-mod"), "Unchosen mod");
                    shell.Show(ShellPart.CardsKey);
                    var editor = shell.CardEditor!;
                    var number = editor.NewCard();
                    var change = CardPhrases.AddEffect(null, "giveItem", shell.Project!.PhraseNames());
                    Assert.Null(editor.Edit(c => CardEdits.SetPart(c, 0, null, "do", change.Value, "Effect added")));
                    var unchosen = Assert.Single(shell.Project.UnchosenItems());
                    Assert.Contains("“Give an item” has no item chosen yet", unchosen.Words, StringComparison.Ordinal);
                    Assert.Equal(number, unchosen.Place.Record);
                    editor.ShowPage("start");
                    Assert.Contains("Choose an item…", Texts(window));
                    shell.Check();
                    Assert.Contains(shell.ProblemsPanel.Problems, p => p.Text.Contains("has no item chosen yet", StringComparison.Ordinal));
                    Shot(window, "check-unchosen-item");
                }
                finally
                {
                    window.Close();
                }
            });
        });
    }

    // ---- trip 8: ids without apostrophes ----

    [Theory]
    [InlineData("Pilgrim's staff", "pilgrims-staff")]
    [InlineData("Old Bone Sword", "old-bone-sword")]
    public async Task AnItemIdDropsApostrophes(string name, string id)
    {
        if (GameFolder.Files is not { } files)
        {
            return;
        }
        await InTempFolder("dl-trip-id", async root =>
        {
            await Dispatch(() =>
            {
                var shell = Shell(files.Root, out var window);
                try
                {
                    shell.NewMod(Path.Combine(root, "mods", "id-mod"), "Id mod");
                    Assert.Null(shell.Records.AddNewItem(name, RecordsView.DefaultStandIn));
                    Assert.Equal("id-mod:" + id, shell.Project!.AddedItems[0].Id);
                    Assert.Equal("pilgrims-mod", NewModDialog.IdFrom("Pilgrim's mod"));
                }
                finally
                {
                    window.Close();
                }
            });
        });
    }

    // ---- trip 9: the Enter cue ----

    [Fact]
    public void ANumberBoxShowsAnEnterCueWhileWhatIsTypedIsNotKeptYet()
    {
        var kept = "5";
        var box = new TextBox { Text = "5" };
        var draw = EnterCue.Attach(box, () => kept);
        Assert.False(EnterCue.IsShown(box));
        box.Text = "15";
        Assert.True(EnterCue.IsShown(box));
        kept = "15";
        draw();
        Assert.False(EnterCue.IsShown(box));
        box.Text = "5";
        Assert.True(EnterCue.IsShown(box));
    }

    // ---- trip 10, 11, 12: shops, the chips, Carry it there, the toolbar's Try ----

    [Fact]
    public void ShopKindsHavePlainLabelsNotIds()
    {
        Assert.Equal("Artificers' guild", RecordsView.ShopLabel("artificer"));
        Assert.Equal("Arms outfitter", RecordsView.ShopLabel("arms-outfitter"));
        Assert.All(Darklands.Core.Rules.ShopKinds.Kinds, k => Assert.NotEqual(k, RecordsView.ShopLabel(k)));
    }

    [Fact]
    public async Task CarryItThereSaysWhatItWillDoStartsInTheShopAndTheToolbarsTryHasIt()
    {
        if (GameFolder.Files is not { } files)
        {
            return;
        }
        await InTempFolder("dl-trip-carry", async root =>
        {
            var started = new List<System.Diagnostics.ProcessStartInfo>();
            RecordsTry.StartProcessForTests = start =>
            {
                started.Add(start);
                return true;
            };
            try
            {
                await Dispatch(() =>
                {
                    var shell = Shell(files.Root, out var window);
                    try
                    {
                        shell.NewMod(Path.Combine(root, "mods", "carry-mod"), "Carry mod");
                        shell.Show("new:item");
                        // a plain trinket the artificers deal in, sold by chance, ticked in every kind of shop that deals in it
                        Assert.Null(shell.Records.AddNewItem("Shop thing", RecordsView.DefaultStandIn));
                        var id = shell.Project!.AddedItems[0].Id;
                        Assert.Null(shell.Records.SetNewItemField(id, RecordsProject.ShopsStockField, "always"));
                        var item = shell.Project.AddedItems[0];
                        Assert.NotNull(item.Shops);
                        shell.Records.ShowNewThing(id);
                        shell.Records.Refresh();
                        var texts = Texts(window);
                        Assert.True(texts.Contains(RecordsView.AllTickedWords), string.Join(" | ", texts.Where(t => t.Contains("hop", StringComparison.Ordinal))) + " / dealing: " + string.Join(",", shell.Project.Dealing(item)) + " / at: " + string.Join(",", item.Shops!.At));
                        Assert.DoesNotContain(texts, t => t == "artificer" || t == "arms-outfitter");
                        Assert.Contains(texts, t => t == RecordsView.ShopLabel(Darklands.Core.Rules.ShopKinds.Kinds.First(k => shell.Project.Dealing(item).Contains(k))));
                        // the toolbar's Try has the page's own "Carry it …" button, with the chips of the cities that sell it
                        var toolbar = Assert.IsAssignableFrom<Control>(shell.TryContent);
                        var carry = toolbar.GetLogicalDescendants().OfType<Button>().Select(b => b.GetLogicalDescendants().OfType<TextBlock>().FirstOrDefault()).First(t => t?.Text?.StartsWith("Carry it to", StringComparison.Ordinal) == true);
                        var game = shell.Project.Layered;
                        var sold = RecordsTry.SoldIn(game, game.NewItemCode(id)!.Value);
                        if (sold.Count > 0)
                        {
                            // it will start in the shop: said on the button
                            Assert.Contains(RecordsTry.ShopName(sold[0].Shop), carry!.Text, StringComparison.Ordinal);
                            Assert.Contains("A city only chooses where the Try starts", Texts(toolbar));
                            // the scenario of that start: the shop of the city, the first member carrying the item
                            var said = shell.Records.TryNewItemInShop(id, sold[0].City, sold[0].Shop);
                            Assert.StartsWith("The game starts", said, StringComparison.Ordinal);
                            var scenario = File.ReadAllText(started[^1].ArgumentList[1]);
                            Assert.Contains(id, scenario, StringComparison.Ordinal);
                            Assert.Contains(RecordsTry.Shops.First(s => s.Shop == sold[0].Shop).Words, scenario, StringComparison.Ordinal);
                        }
                    }
                    finally
                    {
                        window.Close();
                    }
                });
            }
            finally
            {
                RecordsTry.StartProcessForTests = null;
            }
        });
    }

    [Fact]
    public async Task AMissingGameProgramIsSaidWithTheWhereItWasLookedFor()
    {
        await InTempFolder("dl-trip-noprogram", root =>
        {
            RecordsTry.StartProcessForTests = null;
            var said = RecordsTry.Start(new GameScenario { Title = "x", Card = 2 }, root, null);
            Assert.Contains("was looked for at", said, StringComparison.Ordinal);
            Assert.Contains(WorkshopApp.GameProgramFolder, said, StringComparison.Ordinal);
            return Task.CompletedTask;
        });
    }

    // ---- trip 14, 15: choice everywhere, the guide's links ----

    [Fact]
    public void TheEditorSaysChoiceWhereItSaidOption()
    {
        var card = CardEdits.NewCard(366, 12);
        var added = CardEdits.AddOption(card, 0);
        Assert.Equal("Added a choice to page “start”", added.Label);
        Assert.Equal("Choices", CardEdits.PageKinds.Single(k => k.Kind == "options").Words);
        Assert.Equal("choices", CardWords.KindShort(PageKind.Options));
        Assert.Contains("choice", CardEdits.RemoveOption(added.Card!, 0, 5).Refused ?? "", StringComparison.Ordinal);
        // the file's key stays "options"
        Assert.NotNull(added.Card!["pages"]![0]!["options"]);
        // placeholders written before the change are still told as placeholders
        Assert.True(Placeholders.Is("...write the option here."));
        Assert.True(Placeholders.Is(CardEdits.PlaceholderOption));
        Assert.Contains("choice", CardEdits.PlaceholderOption, StringComparison.Ordinal);
    }

    [Fact]
    public void TheGuideLinksPointAtTheWorkshopGuide()
    {
        Assert.EndsWith("/blob/master/docs/workshop/README.md", WorkshopLinks.Guide, StringComparison.Ordinal);
        Assert.StartsWith("https://github.com/Arkana-Mechanika-Studios/walpurgis/", WorkshopLinks.Guide, StringComparison.Ordinal);
        Assert.EndsWith("/docs/workshop/05-storyboard.md", WorkshopLinks.StoryboardGuide, StringComparison.Ordinal);
        Assert.EndsWith("MODS.md#encounters", WorkshopLinks.EncountersReference, StringComparison.Ordinal);
        Assert.EndsWith("MODS.md#attachments", WorkshopLinks.LinesReference, StringComparison.Ordinal);
    }

    // ---- helpers ----

    private static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "Darklands.slnx")))
        {
            dir = dir.Parent;
        }
        return dir!.FullName;
    }

    private static List<string> Texts(Control root)
    {
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        return
        [
            .. root.GetVisualDescendants().OfType<TextBlock>().Select(t => t.Text ?? ""),
            .. root.GetVisualDescendants().OfType<TextBox>().Select(t => t.Text ?? ""),
        ];
    }

    private static List<string> ToolTips(Control root) =>
        [.. root.GetVisualDescendants().OfType<Control>().Select(c => ToolTip.GetTip(c) as string).OfType<string>()];

    private static List<Button> Buttons(Control root)
    {
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        return [.. root.GetLogicalDescendants().OfType<Button>()];
    }

    // the words on a button: its first text
    private static string Words(Button button) => button.GetSelfAndLogicalDescendants().OfType<TextBlock>().FirstOrDefault()?.Text ?? "";

    private static Task Dispatch(Action action) => WorkshopWindowTests.Session.Value.Dispatch(action, CancellationToken.None);

    private static ModShell Shell(string game, out Window window)
    {
        var settings = new WorkshopSettings { GameFolder = game };
        var shell = new ModShell(game, settings, () => new CardsOptions { GameFolder = game, LoadOnOpen = false });
        window = new Window { Width = 1500, Height = 900, Content = shell };
        window.Show();
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        return shell;
    }

    // a picture of the window in the folder DARKLANDS_WORKSHOP_TRIPS_SHOTS names, when it is set
    private static void Shot(Window window, string name)
    {
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        if (Environment.GetEnvironmentVariable("DARKLANDS_WORKSHOP_TRIPS_SHOTS") is { Length: > 0 } folder)
        {
            Directory.CreateDirectory(folder);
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
