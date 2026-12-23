using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.VisualTree;
using Darklands.Cards;
using Darklands.Workshop.CardEditor;
using Darklands.Workshop.Cards;
using Darklands.Workshop.CardsPage;
using Darklands.Workshop.Shell;

namespace Darklands.Workshop.Tests;

/// <summary>
/// The storyboard of the card editor as the modder uses it: real pointer events on the board. A handle dragged onto a box leads
/// there; a handle let go on empty board makes a new linked page; Esc cancels; each is one step of the undo history. The first-time
/// guide is dismissed for good, and the card settings say their sentences. Example content: the wayside shrine mod (card 366).
/// </summary>
[Collection(WorkshopWindowTests.Collection)]
public sealed class StoryBoardViewTests
{
    [Fact]
    public async Task AHandleDraggedOntoABoxLeadsThereOntoEmptyBoardMakesANewPageAndEscCancelsEachOneUndoStep()
    {
        if (GameFolder.Files is not { } files)
        {
            return;
        }
        await InTempFolder("dl-storyboard-ui", async root =>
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
                    editor.Show(366);
                    var project = shell.Project!;
                    Sync(window);
                    BoardOf(window).Fit();
                    var shrine = project.ModCardOf(366)!.Page("shrine")!;
                    var before = project.ModCardOf(366)!.Page("late")!;
                    var row = StoryBoard.Of(project.ModCardOf(366)!, [366, 367, 368]).Box("page:shrine")!.Rows[0];
                    Assert.Equal(0, row.Option);

                    // drag the first choice's handle onto the box "late": the choice leads there, the box lit on the way
                    var handle = HandleOf(window, row);
                    var start = Begin(window, handle);
                    var drag = MoveTo(window, start, CentreOfBox(window, "page:late"));
                    Assert.Equal("page:late", BoardOf(window).Lit);
                    Assert.Contains(window.GetVisualDescendants().OfType<TextBlock>(), t => t.Text?.StartsWith("Let go on a page to lead there", StringComparison.Ordinal) == true);
                    Release(window, drag);
                    Assert.Equal(new PageTarget(TargetKind.Page, "late"), project.ModCardOf(366)!.Page("shrine")!.Options[0].Exits.Single(e => e.Field == "next").Target);
                    Assert.Equal(before.Id, project.ModCardOf(366)!.Page("late")!.Id);
                    Assert.Equal("1 change not saved", shell.UnsavedWords);
                    // (one step: a single Ctrl+Z takes it back)
                    shell.Undo();
                    Assert.Equal("", shell.UnsavedWords);
                    Assert.Equal(shrine.Options[0].Exits.Single(e => e.Field == "next").Target, project.ModCardOf(366)!.Page("shrine")!.Options[0].Exits.Single(e => e.Field == "next").Target);

                    // Esc while dragging: nothing changes
                    handle = HandleOf(window, row);
                    start = Begin(window, handle);
                    drag = MoveTo(window, start, CentreOfBox(window, "page:late"));
                    window.KeyPress(Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, null);
                    Release(window, drag);
                    Assert.Equal("", shell.UnsavedWords);
                    Assert.Null(BoardOf(window).Lit);

                    // let go on empty board: a new page there, led to from the choice, both in one step
                    var pages = project.ModCardOf(366)!.Pages.Count;
                    handle = HandleOf(window, row);
                    start = Begin(window, handle);
                    drag = MoveTo(window, start, EmptyBoard(window));
                    Release(window, drag);
                    var after = project.ModCardOf(366)!;
                    Assert.Equal(pages + 1, after.Pages.Count);
                    Assert.Equal(new PageTarget(TargetKind.Page, after.Pages[^1].Id), after.Page("shrine")!.Options[0].Exits.Single(e => e.Field == "next").Target);
                    Assert.Equal(after.Pages[^1].Id, editor.PageShown);
                    shell.Undo();
                    Assert.Equal(pages, project.ModCardOf(366)!.Pages.Count);
                    Assert.Equal("", shell.UnsavedWords);

                    // a click on a box opens its drawer, a click on empty board closes it
                    BoardOf(window).Fit();
                    var centre = CentreOfBox(window, "page:late");
                    Click(window, centre);
                    Assert.Equal("late", editor.PageShown);
                    Click(window, EmptyBoard(window));
                    Assert.Null(editor.PageShown);
                }
                finally
                {
                    window.Close();
                }
            }, CancellationToken.None);
        });
    }

    [Fact]
    public async Task TheFirstTimeGuideIsDismissedForGoodAndTheCardSettingsSaySaidThingsInPlainWords()
    {
        if (GameFolder.Files is not { } files)
        {
            return;
        }
        await InTempFolder("dl-storyboard-guide", async root =>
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
                    editor.Show(366);
                    Assert.True(editor.GuideShown);
                    Assert.Contains(Texts(window), t => t.Contains("A card is one story event.", StringComparison.Ordinal));
                    editor.DismissGuide();
                    Assert.False(editor.GuideShown);
                    Assert.DoesNotContain(Texts(window), t => t.Contains("A card is one story event.", StringComparison.Ordinal));
                    // remembered in the Workshop's own settings file: a settings object read again says so
                    Assert.True(WorkshopSettings.Load().CardGuideDismissed);

                    // the card settings drawer: the sections in plain words, nothing of the board's drawer
                    editor.ShowSettings(true);
                    var texts = Texts(window);
                    foreach (var heading in new[] { "Name in the list", "Picture", "Where the player finds it", "Saved games" })
                    {
                        Assert.Contains(heading, texts);
                    }
                    Assert.Equal("A game saved during this card reopens at the city gate by day, so it still loads without the mod.", editor.SavedGamesSentence);
                    Assert.Contains("on the menu at the city gate", editor.FoundSentence, StringComparison.Ordinal);
                    Assert.Contains(texts, t => t.StartsWith("▸ For experts: card number 366", StringComparison.Ordinal));
                    Assert.Null(editor.PageShown);
                    // opening a page takes the settings away, the settings take the page away
                    editor.ShowPage("shrine");
                    Assert.False(editor.SettingsShown);
                    editor.ShowSettings(true);
                    Assert.Null(editor.PageShown);
                }
                finally
                {
                    window.Close();
                }
            }, CancellationToken.None);
        });
    }

    [Fact]
    public async Task APagePickedFromTheBarIsAddedAndOpenAndTheBoardOfAnUntouchedModSavesByteForByte()
    {
        if (GameFolder.Files is not { } files)
        {
            return;
        }
        await InTempFolder("dl-storyboard-add", async root =>
        {
            var folder = ModCardCheckTests.CopyExampleMod(Path.Combine(root, "mods", "wayside-shrine"));
            var path = Path.Combine(folder, "mod.json");
            var written = File.ReadAllBytes(path);
            await WorkshopWindowTests.Session.Value.Dispatch(() =>
            {
                var shell = Shell(files.Root, out var window);
                try
                {
                    shell.OpenMod(folder);
                    shell.Show(ShellPart.CardsKey);
                    var editor = Assert.IsType<CardEditorView>(shell.Page);
                    editor.Show(366);
                    var project = shell.Project!;
                    // nothing changed by looking: a save writes the same bytes, and no layout file
                    shell.Save();
                    Assert.Equal(written, File.ReadAllBytes(path));
                    Assert.False(File.Exists(Path.Combine(folder, EditorLayout.FileName)));
                    // every handle and every chip of the bar says what it does
                    Sync(window);
                    var handles = window.GetVisualDescendants().OfType<Border>().Where(h => h.Tag is BoardRow || h.Tag?.GetType().Name == "PaletteKind").ToList();
                    Assert.True(handles.Count > 20);
                    Assert.All(handles, h => Assert.False(string.IsNullOrWhiteSpace(ToolTip.GetTip(h) as string), "a handle or chip without a tip"));
                    // a click on "Skill test" in the bar adds a page of that kind and opens it
                    var pages = project.ModCardOf(366)!.Pages.Count;
                    Sync(window);
                    var chip = window.GetVisualDescendants().OfType<Border>().First(b => b.Tag?.GetType().Name == "PaletteKind" && Texts(b).Contains("Skill test"));
                    Click(window, chip.TranslatePoint(new Point(chip.Bounds.Width / 2, chip.Bounds.Height / 2), window)!.Value);
                    var after = project.ModCardOf(366)!;
                    Assert.Equal(pages + 1, after.Pages.Count);
                    Assert.Equal(PageKind.Test, after.Pages[^1].Kind);
                    Assert.Equal(after.Pages[^1].Id, editor.PageShown);
                    shell.Undo();
                    Assert.Equal(pages, project.ModCardOf(366)!.Pages.Count);
                }
                finally
                {
                    window.Close();
                }
            }, CancellationToken.None);
        });
    }

    [Fact]
    public async Task ThePictureTileOnTheBoardOpensAPickerThatSetsTheCardsPictureOrItsFallbackEachOneUndoStep()
    {
        if (GameFolder.Files is not { } files)
        {
            return;
        }
        await InTempFolder("dl-storyboard-picture", async root =>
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
                    editor.Show(366);
                    var project = shell.Project!;
                    Sync(window);
                    // the tile is pinned on the board, draws the picture (the mod's own, from the game folder's palette), and says what a click does
                    var tile = window.GetVisualDescendants().OfType<Button>().Single(b => ToolTip.GetTip(b) as string == "Change the card's picture");
                    Assert.Contains(tile.GetVisualDescendants().OfType<Image>(), i => i.Source is not null && i.Width == CardEditorView.TileWidth);
                    // each card's tab carries a small thumbnail of its picture
                    Assert.True(window.GetVisualDescendants().OfType<Image>().Count(i => i.Width == 32) >= 3);

                    // a click opens the picker in the drawer: the mod's pictures, the game's pictures drawn from the game folder
                    Click(window, CentreOf(window, tile));
                    Assert.True(editor.PickerShown);
                    Assert.Null(editor.PageShown);
                    var texts = Texts(window);
                    Assert.Contains("This mod's pictures", texts);
                    Assert.Contains("shrine.png", texts);
                    Assert.Contains("The game's pictures", texts);
                    Assert.Contains("Use a picture of my own…", texts);
                    Assert.Contains("If the picture is missing, show", texts);
                    // each picture says which cards use it, quietly under its name: the mod's picture the card that has it, a game picture
                    //   every card of the game that shows it, and a mod picture no card has says so
                    Assert.Equal([366], CardEditorView.ModCardsUsing(project.ModCardList, "mod:wayside-shrine/pictures/shrine.png"));
                    Assert.Empty(CardEditorView.ModCardsUsing(project.ModCardList, "mod:wayside-shrine/pictures/other.png"));
                    Assert.Equal("not used yet", CardEditorView.UsedByWords([], "not used yet"));
                    Assert.Contains("used by card 366", texts);
                    foreach (var card in Darklands.Cards.CardTable.All.Where(c => c.Picture >= 0 && c.Picture < PictureNames.All.Length))
                    {
                        // every card of the game is in the list of the picture it shows, and of no other file's
                        Assert.Contains(card.Number, CardEditorView.GameCardsUsing(card.Picture));
                    }
                    // each file's list counted once (a file with two numbers is listed under either): together they hold every card's picture once
                    var firstNumbers = PictureNames.All.Select((file, n) => (file, n)).GroupBy(f => f.file, StringComparer.OrdinalIgnoreCase).Select(g => g.First().n);
                    Assert.Equal(Darklands.Cards.CardTable.All.Count(c => c.Picture >= 0 && c.Picture < PictureNames.All.Length),
                        firstNumbers.Sum(n => CardEditorView.GameCardsUsing(n).Count));
                    // the line: the first few, then "+N more"; the tooltip lists all
                    Assert.Equal("used by card 12", CardEditorView.UsedByWords([12], "-"));
                    Assert.Equal("used by cards 12, 40, 41", CardEditorView.UsedByWords([12, 40, 41], "-"));
                    Assert.Equal("used by cards 1, 2, 3, 4 +3 more", CardEditorView.UsedByWords([1, 2, 3, 4, 5, 6, 7], "-"));
                    Assert.Equal("Used by cards 1, 2, 3, 4, 5, 6, 7.", CardEditorView.UsedByTip([1, 2, 3, 4, 5, 6, 7], "-"));
                    Assert.Contains(texts, t => t.StartsWith("used by card", StringComparison.Ordinal) && t != "used by card 366");
                    // game pictures have names in words (our names for the cards that show them), not the game's text
                    Assert.Equal("City walls by night", CardEditorView.PictureLabel(0));
                    Assert.Equal("The city gate by day", CardEditorView.PictureLabel(4));

                    // a game picture picked: the card's picture, the picker closed, one undo step (the fallback goes with a mod picture)
                    Assert.Null(editor.PickPicture(System.Text.Json.Nodes.JsonValue.Create(9)));
                    Assert.False(editor.PickerShown);
                    Assert.Equal(9, project.ModCardOf(366)!.Json["picture"]!.GetValue<int>());
                    Assert.Null(project.ModCardOf(366)!.Json["pictureFallback"]);
                    Assert.Equal("1 change not saved", shell.UnsavedWords);
                    shell.Undo();
                    Assert.Equal("", shell.UnsavedWords);
                    Assert.Equal("mod:wayside-shrine/pictures/shrine.png", project.ModCardOf(366)!.Json["picture"]!.GetValue<string>());
                    Assert.Equal(4, project.ModCardOf(366)!.Json["pictureFallback"]!.GetValue<int>());

                    // the fallback picked in the same picker
                    editor.ShowPicker(true, fallback: true);
                    Assert.True(editor.PickingFallback);
                    Assert.Null(editor.PickPicture(System.Text.Json.Nodes.JsonValue.Create(10)));
                    Assert.Equal(10, project.ModCardOf(366)!.Json["pictureFallback"]!.GetValue<int>());
                    Assert.Equal("mod:wayside-shrine/pictures/shrine.png", project.ModCardOf(366)!.Json["picture"]!.GetValue<string>());
                    shell.Undo();
                    Assert.Equal(4, project.ModCardOf(366)!.Json["pictureFallback"]!.GetValue<int>());

                    // the card settings' "Choose a picture…" opens the same picker and returns to the settings when it is closed
                    editor.ShowSettings(true);
                    Sync(window);
                    var choose = window.GetVisualDescendants().OfType<Button>().First(b => Tips.WordsOf(b) == "Choose a picture…");
                    Click(window, CentreOf(window, choose));
                    Assert.True(editor.PickerShown);
                    Assert.False(editor.SettingsShown);
                    editor.PickPicture(null);
                    Assert.False(editor.PickerShown);
                    Assert.True(editor.SettingsShown);
                    Assert.Null(project.ModCardOf(366)!.Json["picture"]);
                    // the settings now say no picture; Ctrl+Z puts the picture and its fallback back
                    Assert.Contains("no picture (a blank card)", Texts(window));
                    shell.Undo();
                    Assert.Equal("", shell.UnsavedWords);

                    // "Use a picture of my own…": a PNG copied into the mod's pictures folder and used, in one step
                    var own = Path.Combine(root, "mine.png");
                    File.Copy(Path.Combine(folder, "pictures", "shrine.png"), own);
                    Assert.Null(editor.UseOwnPicture(own));
                    Assert.True(File.Exists(Path.Combine(folder, "pictures", "mine.png")));
                    Assert.Equal("mod:wayside-shrine/pictures/mine.png", project.ModCardOf(366)!.Json["picture"]!.GetValue<string>());
                    shell.Undo();
                    Assert.Equal("mod:wayside-shrine/pictures/shrine.png", project.ModCardOf(366)!.Json["picture"]!.GetValue<string>());
                    // not a picture the game can use: refused in words, nothing changes
                    File.WriteAllText(Path.Combine(root, "bad.png"), "not a picture");
                    Assert.NotNull(editor.UseOwnPicture(Path.Combine(root, "bad.png")));
                    Assert.False(File.Exists(Path.Combine(folder, "pictures", "bad.png")));
                    Assert.Equal("", shell.UnsavedWords);
                }
                finally
                {
                    window.Close();
                }
            }, CancellationToken.None);
        });
    }

    [Fact]
    public void APickerThumbnailHasTheColoursTheCardWindowGivesThePicture()
    {
        if (GameFolder.Files is not { } files)
        {
            return;
        }
        var renderer = new Darklands.Workshop.Cards.CardRenderer(new Darklands.Content.GameFiles(files.Root));
        const int width = 160;
        foreach (var name in new[] { PictureNames.All[0], PictureNames.All[1], PictureNames.All[4], PictureNames.All[9], PictureNames.All[10] })
        {
            // the picture as the old page form draws it (the card window: frame, palette and all), and as the grid's thumbnail
            var full = renderer.GameCard(name, null, null);
            var thumb = renderer.Picture320(name, width)!;
            Assert.Equal((width, width * 200 / 320), (thumb.Width, thumb.Height));
            // the same region of both (inside the window, clear of the frame): the picture's pixels 100..280 x 20..180 of the screen
            var a = Mean(full, 100 - Darklands.Presentation.CardScreen.WindowX, 20, 280 - Darklands.Presentation.CardScreen.WindowX, 180, 1.0);
            var b = Mean(thumb, 100, 20, 280, 180, width / 320.0);
            Assert.True(Math.Abs(a.R - b.R) < 6 && Math.Abs(a.G - b.G) < 6 && Math.Abs(a.B - b.B) < 6, $"{name}: full {a}, thumbnail {b}");
        }
    }

    // the mean colour of a region (given in the screen's 320x200 pixels) of an image drawn at a scale
    private static (double R, double G, double B) Mean(Darklands.Workshop.Cards.ArgbImage image, int x0, int y0, int x1, int y1, double scale)
    {
        double r = 0, g = 0, b = 0, n = 0;
        for (var y = (int)(y0 * scale); y < (int)(y1 * scale); y++)
        {
            for (var x = (int)(x0 * scale); x < (int)(x1 * scale); x++)
            {
                var p = image.Pixels[y * image.Width + x];
                r += (p >> 16) & 0xFF;
                g += (p >> 8) & 0xFF;
                b += p & 0xFF;
                n++;
            }
        }
        return (r / n, g / n, b / n);
    }

    [Fact]
    public void AFallbackPictureIsOnlyForAModPictureAndOnlyOneOfTheGamesNumbers()
    {
        var card = CardEdits.NewCard(380, 12);
        Assert.True(CardEdits.SetPictureFallback(card, 4).IsRefused);
        var own = CardEdits.SetPicture(card, System.Text.Json.Nodes.JsonValue.Create("mod:test/pictures/a.png")).Card!;
        var set = CardEdits.SetPictureFallback(own, 4);
        Assert.Equal(4, set.Card!["pictureFallback"]!.GetValue<int>());
        Assert.True(CardEdits.SetPictureFallback(own, 9999).IsRefused);
        Assert.False(CardEdits.SetPictureFallback(set.Card!, null).Card!.ContainsKey("pictureFallback"));
        // a game picture takes the fallback away with the mod's picture
        Assert.False(CardEdits.SetPicture(set.Card!, System.Text.Json.Nodes.JsonValue.Create(4)).Card!.ContainsKey("pictureFallback"));
    }

    /// <summary>The gold frame of the small map stays in the small map's box, however far out the board is zoomed or moved.</summary>
    [Fact]
    public async Task TheGoldFrameOfTheSmallMapStaysInsideItsBox()
    {
        if (GameFolder.Files is not { } files)
        {
            return;
        }
        await InTempFolder("dl-mini-map", async root =>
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
                    // a small card, whole in view: the view is larger than the card
                    editor.Show(367);
                    var board = BoardOf(window);
                    board.Fit();
                    AssertFrameInside(board);
                    // the board moved far off by the small map itself, to each of its corners, and zoomed out
                    var origin = board.MiniOrigin(window);
                    foreach (var corner in new[] { new Point(1, 1), new Point(StoryBoardView.MiniSize.Width - 1, StoryBoardView.MiniSize.Height - 1) })
                    {
                        window.MouseMove(origin + corner);
                        window.MouseDown(origin + corner, MouseButton.Left);
                        Release(window, origin + corner);
                        AssertFrameInside(BoardOf(window));
                        window.MouseWheel(origin - new Point(200, 200), new Vector(0, -3), RawInputModifiers.Control);
                        AssertFrameInside(BoardOf(window));
                    }
                }
                finally
                {
                    window.Close();
                }
            }, CancellationToken.None);
        });
    }

    private static void AssertFrameInside(StoryBoardView board)
    {
        var (frame, room) = (board.MiniFrame, StoryBoardView.MiniSize);
        Assert.True(frame.Width > 0 && frame.Height > 0, "no gold frame drawn");
        Assert.True(new Rect(room).Contains(frame), $"{frame} is outside {room}");
    }

    // ---- the pointer, as a hand uses it ----

    // the board as drawn now (an edit draws it again)
    private static StoryBoardView BoardOf(Window window)
    {
        Sync(window);
        return Assert.Single(window.GetVisualDescendants().OfType<StoryBoardView>());
    }

    // the handle of a row: the small circle on the box's right edge
    private static Border HandleOf(Window window, BoardRow row)
    {
        Sync(window);
        return window.GetVisualDescendants().OfType<Border>().First(b => b.Tag is BoardRow r && r.Page == row.Page && r.Option == row.Option && r.Field == row.Field);
    }

    internal static Point CentreOf(Window window, Control c) => c.TranslatePoint(new Point(c.Bounds.Width / 2, c.Bounds.Height / 2), window)!.Value;

    private static Point CentreOfBox(Window window, string key)
    {
        Sync(window);
        var box = window.GetVisualDescendants().OfType<Border>().First(b => b.Tag is string k && k == key);
        // (the middle of its title line: never a handle, never a row)
        return box.TranslatePoint(new Point(box.Bounds.Width / 2, 14), window)!.Value;
    }

    // a point on the board that is no box, no overlay and no drawer
    private static Point EmptyBoard(Window window)
    {
        Sync(window);
        var board = BoardOf(window);
        var frame = board.Bounds;
        var origin = board.TranslatePoint(new Point(0, 0), window)!.Value;
        for (var y = frame.Height - 40; y > 40; y -= 24)
        {
            for (var x = frame.Width - 40; x > 40; x -= 24)
            {
                var at = new Point(origin.X + x, origin.Y + y);
                var hit = window.InputHitTest(at) as Visual;
                var onBox = false;
                var onBoard = false;
                for (var v = hit; v is not null; v = v.GetVisualParent())
                {
                    onBox |= v is Border { Tag: string k } && k.StartsWith("page:", StringComparison.Ordinal);
                    onBoard |= v is Border { Child: Canvas { Width: > 50000 } };
                }
                if (!onBox && onBoard)
                {
                    return at;
                }
            }
        }
        throw new InvalidOperationException("no empty board in view");
    }

    // the render thread's copy of the visuals is brought up to date, as the next frame does for a real pointer
    internal static void Sync(Window window)
    {
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        window.CaptureRenderedFrame()?.Dispose();
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
    }

    // the button pressed on a handle; the point it was pressed at
    private static Point Begin(Window window, Control handle)
    {
        var at = CentreOf(window, handle);
        window.MouseMove(at);
        window.MouseDown(at, MouseButton.Left);
        return at;
    }

    // the pointer moved in steps, the button held
    private static Point MoveTo(Window window, Point from, Point to)
    {
        for (var i = 1; i <= 6; i++)
        {
            var step = new Point(from.X + (to.X - from.X) * i / 6, from.Y + (to.Y - from.Y) * i / 6);
            window.MouseMove(step, RawInputModifiers.LeftMouseButton);
        }
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        return to;
    }

    private static void Release(Window window, Point at)
    {
        window.MouseUp(at, MouseButton.Left);
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
    }

    internal static void Click(Window window, Point at)
    {
        Sync(window);
        window.MouseMove(at);
        window.MouseDown(at, MouseButton.Left);
        window.MouseUp(at, MouseButton.Left);
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
    }

    private static List<string> Texts(Control root)
    {
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        return
        [
            .. root.GetVisualDescendants().OfType<TextBlock>().Select(t => t.Text is { Length: > 0 } text ? text : string.Concat(t.Inlines?.OfType<Avalonia.Controls.Documents.Run>().Select(r => r.Text) ?? [])),
            .. root.GetVisualDescendants().OfType<TextBox>().Select(t => t.Text ?? ""),
        ];
    }

    internal static ModShell Shell(string game, out Window window)
    {
        var settings = new WorkshopSettings { GameFolder = game };
        var shell = new ModShell(game, settings, () => new CardsOptions { GameFolder = game, LoadOnOpen = false });
        window = new Window { Width = 1920, Height = 1080, Content = shell };
        window.Show();
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        return shell;
    }

    internal static async Task InTempFolder(string name, Func<string, Task> run)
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
