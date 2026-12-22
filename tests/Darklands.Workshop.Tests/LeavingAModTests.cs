using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using Darklands.Content.Records;
using Darklands.Workshop.CardEditor;
using Darklands.Workshop.RecordsPage;
using Darklands.Workshop.Shell;
using Darklands.Workshop.Text;

namespace Darklands.Workshop.Tests;

/// <summary>
/// No way out of a mod loses its changes in silence: each asks "Save the changes to …?" first, and goes on after Save or Don't save, stays
/// after Cancel (Esc), and stays when the files cannot be written, saying why.
/// </summary>
[Collection(WorkshopWindowTests.Collection)]
public sealed class LeavingAModTests
{
    /// <summary>The ways out of a mod.</summary>
    public enum Way { Close, Shutdown, AnotherMod, NewMod, StartPage, GameFolder, Translation }

    /// <summary>What the modder answers.</summary>
    public enum Answer { Save, DontSave, Cancel, Escape }

    public static TheoryData<Way, Answer> EveryWayAndAnswer()
    {
        var all = new TheoryData<Way, Answer>();
        foreach (var way in Enum.GetValues<Way>())
        {
            foreach (var answer in Enum.GetValues<Answer>())
            {
                all.Add(way, answer);
            }
        }
        return all;
    }

    [Theory]
    [MemberData(nameof(EveryWayAndAnswer))]
    public Task EveryWayOutAsksFirst(Way way, Answer answer) => WithAMod(async (at, window, shell) =>
    {
        // words still in their box: they count as a change
        TypeWords(shell, window);
        await Take(at, window, shell, way);
        Assert.True(shell.DialogShown, "no question");
        Assert.Contains("Save the changes to The wayside shrine?", shell.DialogTexts);
        Assert.Equal(["Save", "Don't save", "Cancel"], shell.DialogButtons.Select(b => ((TextBlock)b.Content!).Text));
        Assert.False(Left(window, shell, way), "left before the answer");
        Assert.DoesNotContain(Typed, at.Saved, StringComparison.Ordinal);

        switch (answer)
        {
            case Answer.Save:
                // the button the keyboard is on
                window.KeyPress(Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, null);
                break;
            case Answer.Escape:
                window.KeyPress(Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, null);
                break;
            default:
                Press(shell, answer == Answer.DontSave ? "Don't save" : "Cancel");
                break;
        }
        Jobs();
        Assert.Equal(answer == Answer.Save, at.Saved.Contains(Typed, StringComparison.Ordinal));
        Assert.False(shell.DialogShown);
        if (answer is Answer.Save or Answer.DontSave)
        {
            Assert.True(Left(window, shell, way), "did not go on");
            // nothing of the changes stays behind in the window
            Assert.False(window.IsVisible && window.ShellForTests?.Project is { Dirty: true });
        }
        else
        {
            Assert.False(Left(window, shell, way), "went on");
            Assert.Contains(Typed, shell.Project!.ModCardOf(366)!.Page("shrine")!.Text, StringComparison.Ordinal);
            Assert.NotEqual("", shell.UnsavedWords);
        }
    });

    [Theory]
    [InlineData(Way.Close)]
    [InlineData(Way.AnotherMod)]
    public Task ASaveThatFailsStaysAndSaysWhy(Way way) => WithAMod(async (at, window, shell) =>
    {
        TypeWords(shell, window);
        await Take(at, window, shell, way);
        var manifest = Path.Combine(at.Mod, "mod.json");
        using (new FileStream(manifest, FileMode.Open, FileAccess.Read, FileShare.Read))
        {
            Press(shell, "Save");
            Jobs();
            Assert.False(Left(window, shell, way));
            Assert.Contains(shell.DialogTexts, t => t.StartsWith("Not saved: ", StringComparison.Ordinal) && t.Length > 15);
            Assert.True(shell.Project!.Dirty);
        }
        // the file is free again: the same button saves and goes on
        Press(shell, "Save");
        Jobs();
        Assert.True(Left(window, shell, way));
        Assert.Contains(Typed, at.Saved, StringComparison.Ordinal);
    });

    [Theory]
    [InlineData(Way.Close)]
    [InlineData(Way.AnotherMod)]
    [InlineData(Way.StartPage)]
    public Task WithNothingUnsavedNothingIsAsked(Way way) => WithAMod(async (at, window, shell) =>
    {
        await Take(at, window, shell, way);
        Assert.False(shell.DialogShown);
        Assert.True(Left(window, shell, way));
    });

    [Fact]
    public Task ThePagesKeysWaitWhileTheQuestionIsOpen() => WithAMod(async (at, window, shell) =>
    {
        TypeWords(shell, window);
        await Take(at, window, shell, Way.StartPage);
        if (Environment.GetEnvironmentVariable("DARKLANDS_WORKSHOP_SHOT") is { Length: > 0 } shot)
        {
            window.CaptureRenderedFrame()?.Save(shot);
        }
        window.KeyPress(Key.Z, RawInputModifiers.Control, PhysicalKey.Z, null);
        window.KeyPress(Key.S, RawInputModifiers.Control, PhysicalKey.S, null);
        Jobs();
        Assert.True(shell.DialogShown);
        Assert.True(shell.Project!.Dirty);
        Assert.DoesNotContain(Typed, at.Saved, StringComparison.Ordinal);
    });

    /// <summary>Ctrl+S takes the words out of their box and leaves the keyboard nowhere: Ctrl+Z and the next Ctrl+S work without a click.</summary>
    [Fact]
    public Task TheShellsKeysWorkRightAfterCtrlS() => WithAMod((at, window, shell) =>
    {
        TypeWords(shell, window);
        window.KeyPress(Key.S, RawInputModifiers.Control, PhysicalKey.S, null);
        Jobs();
        Assert.Contains(Typed, at.Saved, StringComparison.Ordinal);
        window.KeyPress(Key.Z, RawInputModifiers.Control, PhysicalKey.Z, null);
        Jobs();
        Assert.DoesNotContain(Typed, shell.Project!.ModCardOf(366)!.Page("shrine")!.Text!, StringComparison.Ordinal);
        window.KeyPress(Key.S, RawInputModifiers.Control, PhysicalKey.S, null);
        Jobs();
        Assert.DoesNotContain(Typed, at.Saved, StringComparison.Ordinal);
        return Task.CompletedTask;
    });

    // ---- the ways out ----

    private const string Typed = " Words of the last minute.";

    private sealed record Places(string Root, string Mod, string Game)
    {
        /// <summary>The mod's mod.json as it is on the disk.</summary>
        public string Saved => File.ReadAllText(Path.Combine(Mod, "mod.json"));
    }

    // takes a way out as the modder does, up to the question
    private static async Task Take(Places at, WorkshopWindow window, ModShell shell, Way way)
    {
        switch (way)
        {
            case Way.Close:
                window.Close();
                break;
            case Way.Shutdown:
                // as Avalonia closes each window when the system shuts down (its own method: a real shutdown would end the tests' application):
                //   a window that stays calls the shutdown off
                var close = typeof(Window).GetMethod("CloseCore", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!;
                Assert.Equal(["reason", "isProgrammatic", "ignoreCancel"], close.GetParameters().Select(p => p.Name));
                close.Invoke(window, [WindowCloseReason.OSShutdown, false, false]);
                break;
            case Way.AnotherMod:
                shell.LeaveFor(() => shell.OpenMod(Path.Combine(at.Root, "mods", "another")));
                break;
            case Way.NewMod:
                var asked = shell.AskNewMod();
                Jobs();
                var form = Assert.IsType<NewModDialog>(Assert.Single(window.OwnedWindows));
                form.ChooseParentForTests(Path.Combine(at.Root, "mods"));
                form.TypeNameForTests("My new mod");
                Jobs();
                Click(form.GetVisualDescendants().OfType<Button>().First(b => b.Content is TextBlock { Text: "Make the mod" }));
                Jobs();
                await asked;
                break;
            case Way.StartPage:
                shell.MoreMenu().Items.OfType<MenuItem>().First(i => i.Header is "Back to the start page").RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
                break;
            case Way.GameFolder:
                window.UseGameFolder(Path.Combine(at.Root, "other-game"));
                break;
            case Way.Translation:
                window.OpenForTests(Path.Combine(at.Root, "pack"));
                break;
        }
        Jobs();
    }

    // the way was taken to its end
    private static bool Left(WorkshopWindow window, ModShell shell, Way way) => way switch
    {
        Way.Close or Way.Shutdown => !window.IsVisible,
        Way.AnotherMod => shell.Project!.Id == "another",
        Way.NewMod => shell.Project!.Id == "my-new-mod",
        Way.Translation => !window.ShellShown && window.Editor is not null,
        _ => !window.ShellShown,
    };

    // ---- the window ----

    private static void TypeWords(ModShell shell, Window window)
    {
        shell.Show(ShellPart.CardsKey);
        Assert.IsType<CardEditorView>(shell.Page).Show(366, "shrine");
        Jobs();
        var box = window.GetVisualDescendants().OfType<TextBox>().First(b => (ToolTip.GetTip(b) as string)?.StartsWith("What the party reads", StringComparison.Ordinal) == true);
        box.Focus();
        box.CaretIndex = box.Text!.Length;
        window.KeyTextInput(Typed);
    }

    private static void Press(ModShell shell, string words) => Click(shell.DialogButtons.First(b => ((TextBlock)b.Content!).Text == words));

    private static void Click(Button button) => button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));

    private static void Jobs() => Avalonia.Threading.Dispatcher.UIThread.RunJobs();

    // the wayside shrine open in the Workshop's window, beside another mod, a translation pack and a second game folder
    private static async Task WithAMod(Func<Places, WorkshopWindow, ModShell, Task> run)
    {
        if (GameFolder.Files is not { } files)
        {
            return;
        }
        await StoryBoardViewTests.InTempFolder("dl-leaving", async root =>
        {
            var at = new Places(root, ModCardCheckTests.CopyExampleMod(Path.Combine(root, "mods", "wayside-shrine")), files.Root);
            RecordsProject.Create(Path.Combine(root, "mods", "another"), "Another", Darklands.Content.GameData.For(files));
            TextProject.Create(Path.Combine(root, "pack"), "de", "Test", null, files.Root).Save();
            Directory.CreateDirectory(Path.Combine(root, "other-game"));
            File.WriteAllText(Path.Combine(root, "other-game", "DARKLAND.EXE"), "");
            await WorkshopWindowTests.Session.Value.Dispatch(async () =>
            {
                var window = new WorkshopWindow(new WorkshopSettings { GameFolder = files.Root }, [WorkshopWindow.RecordsFlag]);
                window.Show();
                Jobs();
                var shell = window.ShellForTests!;
                try
                {
                    shell.OpenMod(at.Mod);
                    Jobs();
                    await run(at, window, shell);
                }
                finally
                {
                    if (window.IsVisible)
                    {
                        // whatever the test left unsaved is not wanted
                        window.Close();
                        Jobs();
                        if (shell.DialogShown)
                        {
                            Press(shell, "Don't save");
                        }
                    }
                }
                return true;
            }, CancellationToken.None);
        });
    }
}
