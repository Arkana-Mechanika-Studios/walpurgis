using System.Text.Json.Nodes;
using Avalonia.VisualTree;
using Darklands.Workshop.CardEditor;

namespace Darklands.Workshop.Tests;

/// <summary>
/// The card editor's additions of CARDS-10: the music row of the card settings (the card's <c>music</c> key, which the game reads as a
/// sound file of the mod), the empty "changed" list's words, the "Open" links beside picked records and files, and the story map.
/// </summary>
[Collection(WorkshopWindowTests.Collection)]
public sealed class CardsExtrasTests
{
    [Fact]
    public void AMusicIsSetAsAFileOfTheModAndTakenAwayAgain()
    {
        var card = ModCard.Of(CardEdits.NewCard(366, 12));
        var set = CardEdits.SetMusic(card.Json, "mod:test-mod/sound/walk.ogg");
        Assert.False(set.IsRefused);
        Assert.Equal("mod:test-mod/sound/walk.ogg", set.Card!["music"]!.GetValue<string>());
        var cleared = CardEdits.SetMusic(set.Card!, null);
        Assert.False(cleared.Card!.ContainsKey("music"));
        // the ten game cards that silence the music are known by number
        Assert.Equal(10, CardEditorView.SilentGameCards.Count);
        Assert.Contains(0x115, CardEditorView.SilentGameCards);
    }

    [Fact]
    public void AnEmptyChangedListSaysTheModChangesNoneAndWhereItsOwnRecordsAre()
    {
        Assert.Equal("The mod changes none of the game's items. It adds 2 new items of its own, listed under New in this mod.",
            RecordsPage.RecordsView.NoChangesWords("Items", 2, "items"));
        Assert.Equal("The mod changes none of the game's cities. All lists the game's, to change one.", RecordsPage.RecordsView.NoChangesWords("Cities", 0, ""));
    }

    [Fact]
    public async Task TheShrineChangesNoExistingItemAndItsEmptyListLinksTheNewOnes()
    {
        if (GameFolder.Files is not { } files)
        {
            return;
        }
        await StoryBoardViewTests.InTempFolder("dl-no-changes", async root =>
        {
            var folder = ModCardCheckTests.CopyExampleMod(Path.Combine(root, "mods", "wayside-shrine"));
            await WorkshopWindowTests.Session.Value.Dispatch(() =>
            {
                var shell = StoryBoardViewTests.Shell(files.Root, out var window);
                try
                {
                    shell.OpenMod(folder);
                    // the sample adds records and patches none of the game's
                    Assert.Empty(shell.Project!.Patches);
                    shell.Show("kind:item");
                    Avalonia.Threading.Dispatcher.UIThread.RunJobs();
                    var buttons = Avalonia.VisualTree.VisualExtensions.GetVisualDescendants(window).OfType<Avalonia.Controls.Primitives.ToggleButton>().ToList();
                    var changed = buttons.Single(b => b.Content is Avalonia.Controls.TextBlock { Text: "Changed 0" });
                    changed.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Avalonia.Controls.Button.ClickEvent));
                    Avalonia.Threading.Dispatcher.UIThread.RunJobs();
                    var texts = Avalonia.VisualTree.VisualExtensions.GetVisualDescendants(window).OfType<Avalonia.Controls.TextBlock>().Select(t => t.Text ?? "").ToList();
                    var added = shell.Project.AddedItems.Count;
                    Assert.Contains(RecordsPage.RecordsView.NoChangesWords("Items", added, "items"), texts);
                    var link = Avalonia.VisualTree.VisualExtensions.GetVisualDescendants(window).OfType<Avalonia.Controls.Button>().Single(b => b.Content is Avalonia.Controls.TextBlock t && t.Text == $"See the {added} new items");
                    link.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Avalonia.Controls.Button.ClickEvent));
                    Assert.Equal("new:item", shell.Current);
                }
                finally
                {
                    window.Close();
                }
            }, CancellationToken.None);
        });
    }

    [Fact]
    public async Task AnOpenLinkLeadsToThePageOfWhatTheCardPicks()
    {
        if (GameFolder.Files is not { } files)
        {
            return;
        }
        await StoryBoardViewTests.InTempFolder("dl-open-links", async root =>
        {
            var folder = ModCardCheckTests.CopyExampleMod(Path.Combine(root, "mods", "wayside-shrine"));
            await WorkshopWindowTests.Session.Value.Dispatch(() =>
            {
                var shell = StoryBoardViewTests.Shell(files.Root, out var window);
                try
                {
                    shell.OpenMod(folder);
                    shell.Show(Shell.ShellPart.CardsKey);
                    var editor = Assert.IsType<CardEditor.CardEditorView>(shell.Page);
                    var badge = shell.Project!.AddedItems[0].Id;
                    // what is named, and the page it is on
                    Assert.Equal(new Shell.ProblemPlace("kind:item", 58), editor.PlaceOf("item:58"));
                    Assert.Equal(new Shell.ProblemPlace("kind:saint", 81), editor.PlaceOf("saint:81"));
                    Assert.Equal(new Shell.ProblemPlace("new:item", NewId: badge), editor.PlaceOf(badge));
                    Assert.Equal(new Shell.ProblemPlace(Shell.ShellPart.SoundsKey), editor.PlaceOf("mod:wayside-shrine/sound/bell.wav"));
                    Assert.Equal(new Shell.ProblemPlace(Shell.ShellPart.PicturesKey), editor.PlaceOf("mod:wayside-shrine/pictures/shrine.png"));
                    Assert.Null(editor.PlaceOf("here"));
                    Assert.Equal("this item's page", CardEditor.CardEditorView.PlaceWords(editor.PlaceOf("item:58")!));
                    // the card's settings: the mod's own picture has an Open link, and it leads to the Pictures page
                    editor.ShowSettings(true);
                    Avalonia.Threading.Dispatcher.UIThread.RunJobs();
                    var link = Avalonia.VisualTree.VisualExtensions.GetVisualDescendants(window).OfType<Avalonia.Controls.Button>().First(b => Equals(b.Tag, "open-link"));
                    link.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Avalonia.Controls.Button.ClickEvent));
                    Assert.Equal(Shell.ShellPart.PicturesKey, shell.Current);
                }
                finally
                {
                    window.Close();
                }
            }, CancellationToken.None);
        });
    }

    [Fact]
    public async Task TheSettingsOfTheShrineCardOfferTheModsOwnSoundFilesAndNoneOfTheGames()
    {
        if (GameFolder.Files is not { } files)
        {
            return;
        }
        await StoryBoardViewTests.InTempFolder("dl-music-row", async root =>
        {
            var folder = ModCardCheckTests.CopyExampleMod(Path.Combine(root, "mods", "wayside-shrine"));
            await WorkshopWindowTests.Session.Value.Dispatch(() =>
            {
                var shell = StoryBoardViewTests.Shell(files.Root, out var window);
                try
                {
                    shell.OpenMod(folder);
                    shell.Show(Shell.ShellPart.CardsKey);
                    var project = shell.Project!;
                    // the sample's sound folder holds files the game can play as music; the names are those mod.json writes
                    var music = project.MusicFiles();
                    Assert.All(music, m => Assert.StartsWith("mod:wayside-shrine/sound/", m.Value, StringComparison.Ordinal));
                    Assert.Equal(Directory.GetFiles(Path.Combine(folder, "sound")).Length, music.Count);
                    // the card settings have a Music row naming the mod's file, and no game music
                    var editor = Assert.IsType<CardEditor.CardEditorView>(shell.Page);
                    editor.ShowSettings(true);
                    Avalonia.Threading.Dispatcher.UIThread.RunJobs();
                    var texts = Avalonia.VisualTree.VisualExtensions.GetVisualDescendants(window).OfType<Avalonia.Controls.TextBlock>().Select(t => t.Text ?? "").ToList();
                    Assert.Contains("Music", texts);
                    Assert.Contains(texts, t => t.StartsWith("Only the mod's own files can be named", StringComparison.Ordinal));
                    // a card given one, through the editor's own edit, keeps it in mod.json
                    Assert.Null(project.EditCard(366, c => CardEdits.SetMusic(c, music[0].Value)));
                    Assert.Equal(music[0].Value, project.ModCardOf(366)!.Json["music"]!.GetValue<string>());
                }
                finally
                {
                    window.Close();
                }
            }, CancellationToken.None);
        });
    }

    [Fact]
    public async Task TheStoryMapHasABoxForEachCardAndForEachWayIn()
    {
        if (GameFolder.Files is not { } files)
        {
            return;
        }
        await StoryBoardViewTests.InTempFolder("dl-story-map", async root =>
        {
            var folder = ModCardCheckTests.CopyExampleMod(Path.Combine(root, "mods", "wayside-shrine"));
            var project = Darklands.Workshop.RecordsPage.RecordsProject.Open(folder, Darklands.Content.GameData.For(files));
            var cards = project.ModCardList;
            var map = StoryMap.Of(cards, project.Story, n => project.ModCardOf(n)?.Display(40));
            // a box for each card, new or replacing, with its number first
            Assert.All(cards, c => Assert.NotNull(map.Box(StoryMap.CardKey(c.Number))));
            Assert.All(cards, c => Assert.StartsWith(c.Number.ToString(System.Globalization.CultureInfo.InvariantCulture), map.Box(StoryMap.CardKey(c.Number))!.Title, StringComparison.Ordinal));
            Assert.Equal(StoryMap.KindWords(cards[0]), map.Box(StoryMap.CardKey(cards[0].Number))!.Tag);
            // the shrine's two lines on the city gate are rows of one way-in box, each with an arrow to card 366
            var gate = map.Box(StoryMap.EntranceKey("cityGate"))!;
            Assert.Equal(BoardKind.Entrance, gate.Kind);
            Assert.Equal(2, gate.Rows.Count);
            Assert.All(gate.Rows, r => Assert.Equal(StoryMap.CardKey(366), r.LinkTo));
            Assert.Contains(map.Links(), l => l.From.Key == gate.Key && l.To.Key == StoryMap.CardKey(366));
            // no box is the start of a card (the green Start marker is a storyboard's), and none shares a place with another
            Assert.DoesNotContain(map.Boxes, b => b.IsStart);
            Assert.Equal(map.Boxes.Count, map.Boxes.Select(b => (b.X, b.Y)).Distinct().Count());
            // every arrow ends at a card of the mod
            Assert.All(map.Links(), l => Assert.StartsWith("card:", l.To.Key, StringComparison.Ordinal));
            // a box the modder moved is where it was put (kept under card 0 of the layout file)
            var moved = StoryMap.Of(cards, project.Story, n => null, new Dictionary<string, (double X, double Y)> { [StoryMap.CardKey(367)] = (777, 55) });
            Assert.Equal((777, 55), (moved.Box(StoryMap.CardKey(367))!.X, moved.Box(StoryMap.CardKey(367))!.Y));
            await Task.CompletedTask;
        });
    }

    [Fact]
    public async Task TheCardsPartOpensOnTheMapAndACardOpensFromItsOpenButton()
    {
        if (GameFolder.Files is not { } files)
        {
            return;
        }
        await StoryBoardViewTests.InTempFolder("dl-story-map-open", async root =>
        {
            var folder = ModCardCheckTests.CopyExampleMod(Path.Combine(root, "mods", "wayside-shrine"));
            await WorkshopWindowTests.Session.Value.Dispatch(() =>
            {
                var shell = StoryBoardViewTests.Shell(files.Root, out var window);
                try
                {
                    shell.OpenMod(folder);
                    shell.Show(Shell.ShellPart.CardsKey);
                    var editor = Assert.IsType<CardEditorView>(shell.Page);
                    // the landing page is the map, with its own first-time guide
                    Assert.True(editor.MapShown);
                    Assert.True(editor.MapGuideShown);
                    StoryBoardViewTests.Sync(window);
                    var texts = window.GetVisualDescendants().OfType<Avalonia.Controls.TextBlock>().Select(t => t.Text ?? "").ToList();
                    Assert.Contains(texts, t => t.StartsWith("Story map", StringComparison.Ordinal));
                    Assert.Contains(texts, t => t.StartsWith("Open", StringComparison.Ordinal));
                    // the Open button of card 367 shows that card's storyboard
                    var open = window.GetVisualDescendants().OfType<Avalonia.Controls.Border>().First(b => b.Tag?.ToString() is { } t && t.StartsWith("OpenMark", StringComparison.Ordinal) && t.Contains("card:367", StringComparison.Ordinal));
                    StoryBoardViewTests.Click(window, StoryBoardViewTests.CentreOf(window, open));
                    Assert.False(editor.MapShown);
                    Assert.Equal(367, editor.CardShown);
                    // the Story map tab brings the map back
                    var tab = window.GetVisualDescendants().OfType<Avalonia.Controls.Button>().First(b => b.Content is Avalonia.Controls.StackPanel p && p.Children.OfType<Avalonia.Controls.TextBlock>().Any(t => t.Text == "Story map"));
                    tab.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Avalonia.Controls.Button.ClickEvent));
                    Assert.True(editor.MapShown);
                    // a box moved on the map is kept in the layout, and the map is drawn again with it there
                    shell.Project!.MoveBox(StoryMap.LayoutCard, StoryMap.CardKey(367), 640, 120);
                    var box = editor.MapOf().Box(StoryMap.CardKey(367))!;
                    Assert.Equal((640, 120), (box.X, box.Y));
                }
                finally
                {
                    window.Close();
                }
            }, CancellationToken.None);
        });
    }
}
