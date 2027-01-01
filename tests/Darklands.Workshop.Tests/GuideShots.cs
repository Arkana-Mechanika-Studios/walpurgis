using System.Text.Json.Nodes;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.LogicalTree;
using Avalonia.VisualTree;
using Darklands.Content;
using Darklands.Workshop.CardEditor;
using Darklands.Workshop.Cards;
using Darklands.Workshop.CardsPage;
using Darklands.Workshop.RecordsPage;
using Darklands.Workshop.Shell;

namespace Darklands.Workshop.Tests;

/// <summary>
/// The harness behind the pictures of the Workshop guide (docs/workshop/images). With DARKLANDS_WORKSHOP_GUIDE_SHOTS set to a folder,
/// each scenario below builds the state its chapter describes (chapter 3 builds the small mod "My little shrine" step by step, the
/// others use the wayside-shrine example) and saves the window as a picture there; without it the scenarios only run. The
/// shots are drawn from the player's own game folder (pictures); no text of the game is written anywhere.
/// It changes the Workshop's shared folders, so it is used only from tests of [Collection(WorkshopWindowTests.Collection)].
/// </summary>
internal sealed class GuideShots
{
    private readonly string? _folder = Environment.GetEnvironmentVariable("DARKLANDS_WORKSHOP_GUIDE_SHOTS");

    /// <summary>Whether the pictures are being saved.</summary>
    public bool On => _folder is { Length: > 0 };

    /// <summary>A window of <paramref name="width"/> x <paramref name="height"/> holding a mod shell on <paramref name="game"/>.</summary>
    public static ModShell Shell(string game, out Window window, double width = 1500, double height = 900)
    {
        var settings = new WorkshopSettings { GameFolder = game };
        var shell = new ModShell(game, settings, () => new CardsOptions { GameFolder = game, LoadOnOpen = false });
        window = new Window { Width = width, Height = height, Content = shell };
        window.Show();
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        return shell;
    }

    /// <summary>Saves <paramref name="window"/> as <paramref name="name"/>.png once the layout has settled.</summary>
    public void Save(Window window, string name)
    {
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        window.UpdateLayout();
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        if (!On)
        {
            return;
        }
        Directory.CreateDirectory(_folder!);
        NeutralPaths(window);
        _ = window.CaptureRenderedFrame();
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        var frame = window.CaptureRenderedFrame();
        frame?.Save(Path.Combine(_folder!, name + ".png"));
        // held until it is written: collected before, its pixels go while they are read, and the whole test run with them
        GC.KeepAlive(frame);
    }

    // the picture shows a player's folders, never this machine's: only the words on screen change, right before the picture
    internal static void NeutralPaths(Visual window)
    {
        var game = Environment.GetEnvironmentVariable("DARKLANDS_DIR") ?? "";
        string Neutral(string text)
        {
            text = System.Text.RegularExpressions.Regex.Replace(text, System.Text.RegularExpressions.Regex.Escape(Path.GetTempPath()) + @"dl-(?:guide|shots-|samples-)[^\\/]*", @"C:\Games\Walpurgis");
            foreach (var path in new[] { game.Replace('/', '\\'), game.Replace('\\', '/') }.Where(p => p.Length > 0))
            {
                text = text.Replace(path, @"C:\Games\Walpurgis\DARKLAND", StringComparison.OrdinalIgnoreCase);
            }
            return text;
        }
        foreach (var block in window.GetVisualDescendants().OfType<TextBlock>().ToList())
        {
            if (block.Text is { } was && Neutral(was) is var now && now != was)
            {
                block.Text = now;
            }
            foreach (var run in (block.Inlines ?? []).OfType<Avalonia.Controls.Documents.Run>().ToList())
            {
                if (run.Text is { } words && Neutral(words) is var neutral && neutral != words)
                {
                    run.Text = neutral;
                }
            }
        }
        foreach (var box in window.GetVisualDescendants().OfType<TextBox>().ToList())
        {
            if (box.Text is { } was && Neutral(was) is var now && now != was)
            {
                box.Text = now;
            }
        }
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
    }

    /// <summary>Saves only the box of a form that <paramref name="title"/> heads, as <paramref name="name"/>.png.</summary>
    public void SavePart(Window window, string title, string name)
    {
        Reveal(window, title, top: true);
        Settle();
        if (!On)
        {
            return;
        }
        NeutralPaths(window);
        var box = window.GetVisualDescendants().OfType<TextBlock>().First(t => t.Text == title && t.IsEffectivelyVisible).GetVisualAncestors().OfType<Border>().First();
        var size = new PixelSize((int)Math.Ceiling(box.Bounds.Width), (int)Math.Ceiling(box.Bounds.Height));
        using var picture = new Avalonia.Media.Imaging.RenderTargetBitmap(size);
        picture.Render(box);
        Directory.CreateDirectory(_folder!);
        picture.Save(Path.Combine(_folder!, name + ".png"));
    }

    /// <summary>Scrolls the first control under <paramref name="root"/> whose text holds <paramref name="words"/> into view (a long drawer).</summary>
    public static void Reveal(Control root, string words, bool top = false)
    {
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        var found = root.GetVisualDescendants().OfType<TextBlock>().FirstOrDefault(t => (t.Text ?? "").Contains(words, StringComparison.Ordinal) && t.IsEffectivelyVisible);
        if (found is null)
        {
            return;
        }
        found.BringIntoView();
        if (top && found.GetVisualAncestors().OfType<ScrollViewer>().FirstOrDefault() is { } scroller)
        {
            var at = found.TranslatePoint(new Point(0, 0), (Visual)scroller.Content!);
            scroller.Offset = new Vector(0, Math.Max(0, (at?.Y ?? 0) - 10));
        }
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
    }

    /// <summary>
    /// Scrolls the drawer (the scroll viewer holding a text that starts with <paramref name="anchor"/>) to <paramref name="y"/> pixels
    /// from its top, or to its end when <paramref name="y"/> is null.
    /// </summary>
    public static void ScrollDrawer(Control root, string anchor, double? y)
    {
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        var scroller = root.GetVisualDescendants().OfType<ScrollViewer>()
            .FirstOrDefault(v => v.GetVisualDescendants().OfType<TextBlock>().Any(t => (t.Text ?? "").StartsWith(anchor, StringComparison.Ordinal)));
        if (scroller is null)
        {
            return;
        }
        scroller.Offset = new Vector(0, y ?? double.MaxValue);
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
    }

    /// <summary>
    /// Keeps a copy of the mod and its scenario file next to the pictures (in the folder named by DARKLANDS_WORKSHOP_GUIDE_GAME, outside the guide), for the headless host to play
    /// them: the in-game pictures are taken with the game itself.
    /// </summary>
    public void KeepForGame(string modFolder, string scenarioJson)
    {
        if (Environment.GetEnvironmentVariable("DARKLANDS_WORKSHOP_GUIDE_GAME") is not { Length: > 0 } kept)
        {
            return;
        }
        var folder = Path.Combine(kept, Path.GetFileName(modFolder));
        if (Directory.Exists(folder))
        {
            Directory.Delete(folder, recursive: true);
        }
        PackNaming.Copy(modFolder, folder);
        File.WriteAllText(Path.Combine(folder + "-scenario.json"), scenarioJson);
    }

    /// <summary>Saves the picture <paramref name="path"/> as <paramref name="name"/>.png, each pixel made <paramref name="factor"/> times larger.</summary>
    public void Enlarge(string path, string name, int factor)
    {
        var picture = Darklands.Rendering.PngCodec.Read(path);
        var (width, height) = (picture.Width * factor, picture.Height * factor);
        var argb = new uint[width * height];
        for (var y = 0; y < height; y++)
        {
            for (var x = 0; x < width; x++)
            {
                argb[(y * width) + x] = picture.Argb[((y / factor) * picture.Width) + (x / factor)];
            }
        }
        Directory.CreateDirectory(_folder!);
        Darklands.Rendering.PngCodec.Write(new Darklands.Rendering.RgbaImage(width, height, argb), Path.Combine(_folder!, name + ".png"));
    }

    /// <summary>Lets the pending layout and posted work run, as before a picture.</summary>
    public static void Settle()
    {
        for (var i = 0; i < 3; i++)
        {
            Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        }
    }

    /// <summary>Zooms every storyboard or map under <paramref name="root"/> to its whole card (the board's Fit button).</summary>
    public static void Fit(Control root)
    {
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        foreach (var board in root.GetVisualDescendants().OfType<StoryBoardView>())
        {
            board.Fit();
        }
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
    }

    /// <summary>
    /// Zooms the storyboard, from its whole card, about the top of the box <paramref name="key"/> until the box is
    /// <paramref name="width"/> pixels wide: a page of a large card, readable and whole in view. Ctrl and the wheel, as a hand does.
    /// </summary>
    public static void ShowBox(Window window, string key, double width)
    {
        Fit(window);
        for (var turn = 0; turn < 40; turn++)
        {
            window.UpdateLayout();
            var board = window.GetVisualDescendants().OfType<StoryBoardView>().Single();
            var box = board.BoxesInFrame()[key];
            if (box.Width >= width)
            {
                return;
            }
            window.MouseWheel(board.TranslatePoint(new Point(box.Center.X, box.Top), window)!.Value, new Vector(0, 1), Avalonia.Input.RawInputModifiers.Control);
            Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        }
    }

    /// <summary>Runs <paramref name="run"/> in a temporary folder holding a mods folder, with the program and settings folders kept apart.</summary>
    public static async Task InTemp(string name, Func<string, Task> run)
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
            // a page may have asked for more work as the run ended (the page of maps checks a map a moment after a change): the session does
            // it on its own thread after the run was told to be over. An empty run waits for that, else a file could be open as the folder
            // goes
            await WorkshopWindowTests.Session.Value.Dispatch(() => { }, CancellationToken.None);
            (WorkshopApp.GameProgramFolder, WorkshopSettings.Folder) = (programBefore, settingsBefore);
            Directory.Delete(root, recursive: true);
        }
    }

    /// <summary>The first button under <paramref name="root"/> whose first text is <paramref name="words"/>.</summary>
    public static Button ButtonOf(Control root, string words) =>
        root.GetLogicalDescendants().OfType<Button>().First(b => b.GetSelfAndLogicalDescendants().OfType<TextBlock>().FirstOrDefault()?.Text == words);
}
