using System.Text.Json.Nodes;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.VisualTree;
using Darklands.Content;
using Darklands.Simulation.Mods;
using Darklands.Workshop.CardEditor;
using Darklands.Workshop.RecordsPage;
using Darklands.Workshop.Shell;

namespace Darklands.Workshop.Tests;

/// <summary>
/// A companion made by clicks (docs/MODS.md "Companions"): from the name typed in a card's effect to the form on Quests and state, and the clicks
/// and keys a whole mod was made with that went astray: the page title closed with Enter, the first click after a text was written. With
/// DARKLANDS_WORKSHOP_COMPANION_SHOTS set to a folder, pictures are saved there.
/// </summary>
[Collection(WorkshopWindowTests.Collection)]
public sealed class CompanionFormTests
{
    private static void Settle(Window window)
    {
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        window.UpdateLayout();
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
    }

    private static void Shot(Window window, string name)
    {
        Settle(window);
        if (Environment.GetEnvironmentVariable("DARKLANDS_WORKSHOP_COMPANION_SHOTS") is { Length: > 0 } folder)
        {
            Directory.CreateDirectory(folder);
            _ = window.CaptureRenderedFrame();
            Avalonia.Threading.Dispatcher.UIThread.RunJobs();
            window.CaptureRenderedFrame()?.Save(Path.Combine(folder, name + ".png"));
        }
    }

    private static T Named<T>(Window window, string words) where T : ContentControl =>
        window.GetVisualDescendants().OfType<T>().First(c => c.IsEffectivelyVisible && c.GetVisualDescendants().OfType<TextBlock>().Any(t => t.Text == words));

    private static TextBox Box(Window window, string name) =>
        window.GetVisualDescendants().OfType<TextBox>().First(b => b.IsEffectivelyVisible && AutomationProperties.GetName(b) == name);

    private static Point At(Window window, Control control)
    {
        control.BringIntoView();
        Settle(window);
        return control.TranslatePoint(new Point(Math.Min(12, control.Bounds.Width / 2), control.Bounds.Height / 2), window)!.Value;
    }

    // a click as the mouse makes it: a moment passes between the press and the release, in which the page may draw itself again
    private static void Click(Window window, Control control)
    {
        var at = At(window, control);
        window.MouseMove(at);
        window.MouseDown(at, MouseButton.Left);
        Settle(window);
        window.MouseUp(at, MouseButton.Left);
        Settle(window);
    }

    private static void Type(Window window, TextBox box, string words, bool enter = true)
    {
        Click(window, box);
        box.SelectAll();
        window.KeyPressQwerty(PhysicalKey.Delete, RawInputModifiers.None);
        window.KeyTextInput(words);
        if (enter)
        {
            window.KeyPressQwerty(PhysicalKey.Enter, RawInputModifiers.None);
        }
        Settle(window);
    }

    private const string Mod = """
        {
          "spec": 1, "id": "mill", "name": "The mill", "version": "1.0.0", "description": "A test.", "authors": ["Test"], "licence": "MIT",
          "engine": ">=1.3.0 <2.0.0", "kinds": ["cards"],
          "cards": [ { "number": 366, "savesAs": 2, "name": "$Mill00", "picture": 4, "pages": [
            { "id": "meet", "text": "A traveller greets you.",
              "options": [ { "text": "\"Come with us.\"", "do": { "joinParty": "Dora of Ulm", "shortName": "Dora" }, "ifNoRoom": 2, "next": 2 },
                           { "text": "\"Farewell.\"", "do": { "leaveParty": "Dora of Ulm" }, "next": 2 } ] } ] } ]
        }
        """;

    private static async Task With(Action<ModShell, Window> run, int width = 1280, int height = 800)
    {
        if (GameFolder.Files is not { } files)
        {
            return;
        }
        var root = Directory.CreateTempSubdirectory("dl-companion-form").FullName;
        try
        {
            var folder = Directory.CreateDirectory(Path.Combine(root, "mill")).FullName;
            File.WriteAllText(Path.Combine(folder, ModFolders.ManifestName), Mod);
            await WorkshopWindowTests.Session.Value.Dispatch(() =>
            {
                var shell = GuideShots.Shell(files.Root, out var window, width, height);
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
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Theory]
    [InlineData(1280)]
    [InlineData(900)]
    public Task ACompanionIsMadeByClicks(int width) => With((shell, window) =>
    {
        JsonObject Dora() => (JsonObject)shell.Project!.Story["companions"]!["dora"]!;
        IEnumerable<string> Texts() => window.GetVisualDescendants().OfType<TextBlock>().Where(t => t.IsEffectivelyVisible).Select(t => t.Text ?? "");

        // in the card he is a name alone: the button under the phrase makes him a companion of the mod, in one step, and opens the form
        shell.Show(ShellPart.CardsKey);
        shell.CardEditor!.OpenChoice("meet", 0);
        Settle(window);
        Shot(window, $"card-{width}");
        var steps = shell.Project!.UndoSteps.Count;
        Click(window, Named<Button>(window, "Say more: woman or man, age, looks, skills…"));
        Assert.Equal(steps + 1, shell.Project!.UndoSteps.Count);
        Assert.Equal(ShellPart.StateKey, shell.Current);
        Assert.Equal("""{"name":"Dora of Ulm","shortName":"Dora"}""", Dora().ToJsonString());
        var options = shell.Project.ModCardOf(366)!.Page("meet")!.Options;
        Assert.Equal("""{"joinParty":"dora"}""", options[0].Json["do"]!.ToJsonString());
        Assert.Equal("""{"leaveParty":"dora"}""", options[1].Json["do"]!.ToJsonString());

        // the form: a woman, a scholar's looks, her age, an attribute and two skills one after the other with Tab
        Click(window, Named<RadioButton>(window, "a woman"));
        Click(window, Named<ToggleButton>(window, "a scholar"));
        Shot(window, $"form-top-{width}");
        Assert.Equal(("true", "A00"), (Dora()["woman"]!.ToString(), Dora()["figure"]!.ToString()));
        Click(window, window.GetVisualDescendants().OfType<ToggleButton>().Single(b => b.Tag as string == "F60"));
        Assert.False(Dora().ContainsKey("figure"));
        Type(window, Box(window, "Strength"), "40");
        Assert.True(Box(window, "Strength").IsFocused);
        Type(window, Box(window, "Healing"), "60", enter: false);
        window.KeyPressQwerty(PhysicalKey.Tab, RawInputModifiers.None);
        Settle(window);
        Assert.Equal("""{"name":"Dora of Ulm","shortName":"Dora","woman":true,"attributes":{"Strength":40},"skills":{"Healing":60}}""", Dora().ToJsonString());
        Assert.IsType<TextBox>(TopLevel.GetTopLevel(window)!.FocusManager!.GetFocusedElement());
        Shot(window, $"form-{width}");
        // too much is refused beside the form, and the number stays as it was
        Type(window, Box(window, "Strength"), "44");
        Assert.Contains(Texts(), t => t.StartsWith("The game would not read this", StringComparison.Ordinal));
        Assert.Equal("40", Box(window, "Strength").Text);
        Type(window, Box(window, "Healing"), "");
        Assert.False(Dora().ContainsKey("skills"));
        Assert.Empty(ModFolder.Parse("x", "mill", shell.Project.Story.ToJsonString()).Problems);

        // another one by the form alone; the first is folded, and can be taken out only when no card names her
        Type(window, Box(window, "The new companion's name"), "Kunz the Carter");
        Assert.Equal(["dora", "kunz"], CompanionEdits.All(shell.Project.Story).Select(c => c.Id));
        Assert.Equal("Kunz the Carter", Box(window, "Full name").Text);
        shell.Records.OpenCompanion("dora");
        Settle(window);
        Click(window, Named<Button>(window, "✕ Take this companion out"));
        Assert.Contains(Texts(), t => t.Contains("still names Dora of Ulm, in card 366", StringComparison.Ordinal));

        // from the card, "Open" beside the name leads to the form
        shell.Show(ShellPart.CardsKey);
        shell.CardEditor!.OpenChoice("meet", 0);
        Settle(window);
        Assert.Equal(new ProblemPlace(ShellPart.StateKey, Field: "companion:kunz"), shell.CardEditor.PlaceOf("companion:kunz"));
        shell.GoToProblem(new ShellMessage("Kunz", MessageLevel.Note, shell.CardEditor.PlaceOf("companion:kunz")));
        Settle(window);
        Assert.Equal((ShellPart.StateKey, "Kunz the Carter"), (shell.Current, Box(window, "Full name").Text));
    }, width);

    /// <summary>
    /// A page's title closed with Enter is kept once: the drawer, drawn again, takes the keyboard from the box, which must not ask for the same
    /// title again ("The page already has that id.").
    /// </summary>
    [Fact]
    public Task APageTitleClosedWithEnterIsKeptOnce() => With((shell, window) =>
    {
        shell.Show(ShellPart.CardsKey);
        shell.CardEditor!.Show(366, "meet");
        Settle(window);
        Type(window, window.GetVisualDescendants().OfType<TextBox>().First(b => b.IsEffectivelyVisible && b.Text == "meet"), "road");
        Assert.NotNull(shell.Project!.ModCardOf(366)!.Page("road"));
        Assert.DoesNotContain(window.GetVisualDescendants().OfType<TextBlock>(), t => t.IsEffectivelyVisible && t.Text?.Contains("already has that id", StringComparison.Ordinal) == true);
    }, height: 1500);

    /// <summary>
    /// A text written, then the first click on "+ Add a choice". The text is kept as its box is left, at the press, and with it goes the red line of an
    /// earlier refusal over the board: all the drawer would move up under the mouse. It waits until the button is let go, and the click counts.
    /// </summary>
    [Fact]
    public Task TheFirstClickAfterWritingAddsTheChoice() => With((shell, window) =>
    {
        shell.Show(ShellPart.CardsKey);
        shell.CardEditor!.Show(366, "meet");
        Settle(window);
        bool Refused() => window.GetVisualDescendants().OfType<TextBlock>().Any(t => t.IsEffectivelyVisible && t.Text?.StartsWith("A page's id is letters", StringComparison.Ordinal) == true);
        Assert.NotNull(shell.CardEditor!.Edit(c => CardEdits.RenamePage(c, 0, "a b")));
        Settle(window);
        Assert.True(Refused());
        var box = window.GetVisualDescendants().OfType<TextBox>().First(b => b.IsEffectivelyVisible && b.Text == "A traveller greets you.");
        Click(window, box);
        box.CaretIndex = box.Text!.Length;
        window.KeyTextInput(" The road is long.");
        Settle(window);
        Click(window, Named<Button>(window, "+ Add a choice"));
        var page = shell.Project!.ModCardOf(366)!.Page("meet")!;
        Assert.Equal("A traveller greets you. The road is long.", CardPhrases.Str(page.Json["text"]));
        Assert.Equal(3, page.Options.Count);
        // what waited is drawn now: the line is gone
        Assert.False(Refused());
    }, height: 1500);
}
