using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.LogicalTree;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Darklands.Localization;
using Darklands.Workshop.Text;

namespace Darklands.Workshop.Tests;

/// <summary>
/// A language pack's files changed in a text editor while the Workshop has the pack open: what was changed there stays at the next Save, what
/// was changed in both places is asked about, and a file that cannot be written is said and nothing lost.
/// </summary>
[Collection(WorkshopWindowTests.Collection)]
public sealed class PackOutsideChangesTests
{
    private const string Leave = "exe:DS:2FF2", Trade = "exe:DS:2F71", Batches = "exe:290E:0112";

    // runs on a new pack with two texts translated, a variable, a note and a place
    private static void OnPack(Action<TextProject, string> run)
    {
        if (GameFolder.Files is null || Darklands.Platform.LocalPaths.Get("game", "DARKLANDS_DIR") is not { } game)
        {
            return;
        }
        var folder = Path.Combine(Path.GetTempPath(), "dl-pack-outside-" + Guid.NewGuid().ToString("N"));
        try
        {
            var project = TextProject.Create(folder, "de", "Test", null, game);
            project.Set(Text(project, Leave), "Gehen");
            project.Set(Text(project, Trade), "{ $arg0 } handelt: { $arg1 }.");
            project.SetVariable("his1", "ihr", "sein");
            project.Style = "Plain words.";
            project.SetLayout(Text(project, Leave), new SlotLayout(Width: 100));
            project.Save();
            Assert.False(project.Dirty);
            run(project, game);
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    private static TextEntry Text(TextProject project, string key) => project.Entries.First(e => e.Key == key);

    // the pack's file that has a word, changed as a text editor does
    private static void ByHand(TextProject project, string old, string now)
    {
        var file = Directory.EnumerateFiles(project.Folder, "*", SearchOption.AllDirectories).First(f => File.ReadAllText(f).Contains(old, StringComparison.Ordinal));
        File.WriteAllText(file, File.ReadAllText(file).Replace(old, now, StringComparison.Ordinal));
        File.SetLastWriteTimeUtc(file, File.GetLastWriteTimeUtc(file).AddSeconds(2));
    }

    [Fact]
    public void WhatWasTypedInTheFilesStaysBesideWhatIsChangedHere() => OnPack((project, game) =>
    {
        ByHand(project, "Gehen", "Fort");
        ByHand(project, "ihr", "ihre");
        ByHand(project, "Plain words.", "Short words.");
        ByHand(project, "100", "110");
        project.Set(Text(project, Batches), "<c12> M</c>ehr");
        project.Save();
        Assert.False(project.Dirty);
        Assert.Empty(project.AskedAbout);
        foreach (var pack in new[] { project, TextProject.Open(project.Folder, game) })
        {
            Assert.Equal(("Fort", "<c12> M</c>ehr"), (Text(pack, Leave).Translation, Text(pack, Batches).Translation));
            Assert.Equal("ihre", Assert.Single(pack.Variables).Female);
            Assert.Equal("Short words.", pack.Style);
            Assert.Equal(110, pack.LayoutOf(Text(pack, Leave))!.Width);
        }
        // a text taken out there is gone here too
        ByHand(project, FtlSource.Write(Text(project, Leave).Id, "Fort"), "");
        Assert.Equal(1, project.TakeFromDisk());
        Assert.Null(Text(project, Leave).Translation);
        Assert.Equal(0, project.TakeFromDisk());
    });

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ATextChangedInBothIsAskedAboutAndTheRestIsSaved(bool mine) => OnPack((project, game) =>
    {
        project.Set(Text(project, Leave), "Hinaus");
        project.Set(Text(project, Batches), "<c12> M</c>ehr");
        project.Style = "Mine.";
        ByHand(project, "Gehen", "Fort");
        ByHand(project, "Plain words.", "Theirs.");
        project.Save();
        Assert.True(project.Dirty);
        Assert.Equal(2, project.AskedAbout.Count);
        Assert.Contains(project.AskedAbout, a => a.Entry?.Key == Leave);
        Assert.Contains(project.AskedAbout, a => a.Words == "the notes for translators");
        var saved = TextProject.Open(project.Folder, game);
        Assert.Equal(("Fort", "<c12> M</c>ehr", "Theirs."), (Text(saved, Leave).Translation, Text(saved, Batches).Translation, saved.Style));
        project.Settle(mine);
        project.Save();
        Assert.False(project.Dirty);
        saved = TextProject.Open(project.Folder, game);
        Assert.Equal(mine ? ("Hinaus", "Mine.") : ("Fort", "Theirs."), (Text(saved, Leave).Translation, saved.Style));
    });

    [Fact]
    public void AFileThatSaysTheSameKeepsItsAuthorsComments() => OnPack((project, _) =>
    {
        var file = Directory.EnumerateFiles(project.TextFolder, "*.ftl").First(f => File.ReadAllText(f).Contains("ihr", StringComparison.Ordinal));
        File.WriteAllText(file, "# my own words\n" + File.ReadAllText(file));
        project.Set(Text(project, Leave), "Hinaus");
        project.Save();
        Assert.StartsWith("# my own words", File.ReadAllText(file), StringComparison.Ordinal);
    });

    [Fact]
    public void AFileThatIsBeingWrittenJustNowLosesNoText() => OnPack((project, game) =>
    {
        var file = Directory.EnumerateFiles(project.TextFolder, "*.ftl").First(f => File.ReadAllText(f).Contains("Gehen", StringComparison.Ordinal));
        var text = File.ReadAllText(file);
        File.WriteAllText(file, "");
        Assert.Equal(0, project.TakeFromDisk());
        Assert.Equal("Gehen", Text(project, Leave).Translation);
        // the other program done: what it wrote is read
        File.WriteAllText(file, text.Replace("Gehen", "Fort", StringComparison.Ordinal));
        Assert.Equal(1, project.TakeFromDisk());
        Assert.Equal("Fort", Text(project, Leave).Translation);
        // one that stays empty is written anew at the Save
        File.WriteAllText(file, "");
        project.Set(Text(project, Batches), "<c12> M</c>ehr");
        project.Save();
        Assert.Equal("Fort", Text(TextProject.Open(project.Folder, game), Leave).Translation);
    });

    [Fact]
    public void ALayoutBrokenByHandIsNotWrittenOverInSilence() => OnPack((project, _) =>
    {
        var file = Path.Combine(project.Folder, SlotLayouts.FileName);
        project.SetLayout(Text(project, Leave), new SlotLayout(Width: 120));
        File.WriteAllText(file, "{ \"screens\": {");
        project.Save();
        Assert.Equal("{ \"screens\": {", File.ReadAllText(file));
        Assert.Contains("the places of the texts", Assert.Single(project.AskedAbout).Words, StringComparison.Ordinal);
        project.Settle(mine: true);
        project.Save();
        Assert.False(project.Dirty);
        Assert.Contains("120", File.ReadAllText(file), StringComparison.Ordinal);
    });

    private static string FileWith(TextProject project, string words) =>
        Directory.EnumerateFiles(project.TextFolder, "*.ftl", SearchOption.AllDirectories).First(f => File.ReadAllText(f).Contains(words, StringComparison.Ordinal));

    /// <summary>
    /// A forgotten "=", or a second line that is not indented: the file is left as it is, and nothing in it counts as taken out.
    /// </summary>
    [Theory]
    [InlineData("= Gehen", "Gehen", true)]
    [InlineData("= Gehen", "Gehen", false)]
    [InlineData("= Gehen", "= Gehen\nund fort", true)]
    [InlineData("= Gehen", "= Gehen\nund fort", false)]
    public void ATextFileWithAMistakeIsNotWrittenOver(string old, string now, bool mine) => OnPack((project, game) =>
    {
        var file = FileWith(project, "Gehen");
        var whole = File.ReadAllText(file);
        ByHand(project, old, now);
        var broken = File.ReadAllText(file);
        Assert.Equal(0, project.TakeFromDisk());
        Assert.Equal("Gehen", Text(project, Leave).Translation);
        Assert.Contains("which has a line that belongs to no text (line ", Assert.Single(project.LeftAlone), StringComparison.Ordinal);
        Assert.Empty(project.AskedAbout);
        // what belongs into another file is saved
        project.SetVariable("his1", "ihre", "seine");
        project.Save();
        Assert.False(project.Dirty);
        Assert.Contains("seine", File.ReadAllText(FileWith(project, "ihre")), StringComparison.Ordinal);
        Assert.Equal(broken, File.ReadAllText(file));
        // what belongs into this one is asked about, and is not lost meanwhile
        project.Set(Text(project, Leave), "Hinaus");
        project.Save();
        Assert.True(project.Dirty);
        Assert.StartsWith("text/de/", Assert.Single(project.AskedAbout).Words, StringComparison.Ordinal);
        Assert.Equal(broken, File.ReadAllText(file));
        project.Settle(mine);
        Assert.Empty(project.AskedAbout);
        project.Save();
        Assert.False(project.Dirty);
        if (mine)
        {
            Assert.Equal("Hinaus", Text(TextProject.Open(project.Folder, game), Leave).Translation);
            Assert.DoesNotContain("und fort", File.ReadAllText(file), StringComparison.Ordinal);
            Assert.Empty(project.LeftAlone);
        }
        else
        {
            Assert.Equal(broken, File.ReadAllText(file));
            Assert.NotEqual("Hinaus", Text(project, Leave).Translation);
            // mended by hand: read again
            File.WriteAllText(file, whole);
            project.TakeFromDisk();
            Assert.Equal("Gehen", Text(project, Leave).Translation);
            Assert.Empty(project.LeftAlone);
        }
    });

    /// <summary>Terms, and a choice whose closing brace begins a line, are Fluent as good as any: such a file can be saved.</summary>
    [Fact]
    public void ATermAndAChoiceOverSeveralLinesAreNoMistakes() => OnPack((project, game) =>
    {
        const string Terms = "-stadt = Köln\n    .artikel = das\n-land = Reich { -stadt }\n\n";
        const string Choice = "= { $arg0 ->\n[one] ein \"Mann\n*[other] { $arg0 } Leute\n} von { -land }";
        var file = FileWith(project, "Gehen");
        ByHand(project, "= Gehen", "= " + "Gehen nach { -stadt }");
        ByHand(project, "= { $arg0 } handelt: { $arg1 }.", Choice);
        File.WriteAllText(file, Terms + File.ReadAllText(file));
        project.TakeFromDisk();
        Assert.Empty(project.LeftAlone);
        Assert.EndsWith("} von { -land }", Text(project, Trade).Translation, StringComparison.Ordinal);
        // something else of the file is changed here: all that stands
        project.Set(Text(project, Batches), "Los");
        project.Save();
        Assert.False(project.Dirty);
        var text = File.ReadAllText(file).ReplaceLineEndings("\n");
        Assert.Contains("-stadt = Köln\n    .artikel = das", text, StringComparison.Ordinal);
        Assert.Contains("-land = Reich { -stadt }", text, StringComparison.Ordinal);
        Assert.Contains(Choice, text, StringComparison.Ordinal);
        // opened anew the same, and the terms are no texts of the game's
        var again = TextProject.Open(project.Folder, game);
        Assert.Equal(["-land", "-stadt"], again.Others.Select(o => o.Message.Id).Where(id => id.StartsWith('-')).Order(StringComparer.Ordinal));
        again.Set(Text(again, Batches), "Weiter");
        again.Save();
        Assert.Contains("-stadt = Köln", File.ReadAllText(file), StringComparison.Ordinal);
    });

    /// <summary>
    /// A term that a text kept here names is never lost: not with the file written over because of a mistake in it, nor when it was taken out
    /// by hand.
    /// </summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void KeepMineLosesNoTermThatATextNames(bool broken) => OnPack((project, game) =>
    {
        var file = FileWith(project, "Gehen");
        File.WriteAllText(file, "-stadt = Köln\n-land = Reich { -stadt }\n\n" + File.ReadAllText(file));
        project.TakeFromDisk();
        project.Set(Text(project, Leave), "Fort aus { -land }");
        if (broken)
        {
            // a line that is no Fluent, and one more term
            File.WriteAllText(file, File.ReadAllText(file).Replace("-stadt = Köln", "-stadt = Mainz\n-fluss = Rhein\nund fort", StringComparison.Ordinal));
        }
        else
        {
            ByHand(project, "-stadt = Köln\n-land = Reich { -stadt }\n", "");
            ByHand(project, "= Gehen", "= Hinaus");
        }
        project.TakeFromDisk();
        Assert.Single(project.AskedAbout);
        project.Settle(mine: true);
        project.Save();
        Assert.False(project.Dirty);
        var text = File.ReadAllText(file);
        Assert.Contains("Fort aus { -land }", text, StringComparison.Ordinal);
        Assert.Contains("-land = Reich { -stadt }", text, StringComparison.Ordinal);
        Assert.Contains(broken ? "-stadt = Mainz" : "-stadt = Köln", text, StringComparison.Ordinal);
        Assert.Equal(broken, text.Contains("-fluss = Rhein", StringComparison.Ordinal));
        Assert.Null(Darklands.Localization.FtlSource.Unread(text));
    });

    [Fact]
    public void ATextFileMendedByHandGetsWhatWasChangedHereMeanwhile() => OnPack((project, game) =>
    {
        ByHand(project, "= Gehen", "Gehen");
        project.Set(Text(project, Leave), "Hinaus");
        project.Save();
        Assert.Single(project.AskedAbout);
        ByHand(project, Text(project, Leave).Id + " Gehen", Text(project, Leave).Id + " = Gehen");
        project.TakeFromDisk();
        Assert.Empty(project.AskedAbout);
        Assert.Equal("Hinaus", Text(project, Leave).Translation);
        project.Save();
        Assert.False(project.Dirty);
        Assert.Equal("Hinaus", Text(TextProject.Open(project.Folder, game), Leave).Translation);
    });

    [Fact]
    public void APackOpenedWithAMistakeInAFileKeepsThatFile() => OnPack((project, game) =>
    {
        ByHand(project, "= Gehen", "Gehen");
        var file = FileWith(project, "Gehen");
        var broken = File.ReadAllText(file);
        var again = TextProject.Open(project.Folder, game);
        Assert.Single(again.LeftAlone);
        again.SetVariable("his1", "ihre", "seine");
        again.Save();
        Assert.False(again.Dirty);
        Assert.Equal(broken, File.ReadAllText(file));
    });

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void TheTextFolderTakenAwayTakesNoTextWithItUnasked(bool mine) => OnPack((project, game) =>
    {
        Directory.Delete(project.TextFolder, recursive: true);
        Assert.Equal(0, project.TakeFromDisk());
        Assert.Equal("Gehen", Text(project, Leave).Translation);
        Assert.All(project.AskedAbout, a => Assert.EndsWith("which is not there any more", a.Words, StringComparison.Ordinal));
        Assert.NotEmpty(project.AskedAbout);
        project.Save();
        Assert.True(project.Dirty);
        Assert.False(Directory.Exists(project.TextFolder));
        project.Settle(mine);
        Assert.Empty(project.AskedAbout);
        project.Save();
        Assert.False(project.Dirty);
        Assert.Equal(mine ? "Gehen" : null, Text(project, Leave).Translation);
        Assert.Equal(mine ? "Gehen" : null, Text(TextProject.Open(project.Folder, game), Leave).Translation);
        Assert.Equal(mine ? 1 : 0, project.Variables.Count);
    });

    [Fact]
    public void ATextFileGivenAnotherNameLosesNothing() => OnPack((project, _) =>
    {
        var file = FileWith(project, "Gehen");
        File.Move(file, Path.Combine(project.TextFolder, "mine.ftl"));
        Assert.Equal(0, project.TakeFromDisk());
        Assert.Equal("Gehen", Text(project, Leave).Translation);
        Assert.Empty(project.AskedAbout);
    });

    [Fact]
    public void PackJsonKeepsItsAuthorsCommentsAndLayout() => OnPack((project, game) =>
    {
        var file = Path.Combine(project.Folder, LanguagePack.ManifestName);
        File.WriteAllText(file, "// my pack\n{ \"language\": \"de\", // German\n  \"name\": \"Test\",\n  /* how it is told */\n  \"style\": \"Plain words.\" }\n");
        project.Style = "Long words.";
        project.Save();
        // (a style changed there and here is asked about; here only the Workshop's changed)
        Assert.Empty(project.AskedAbout);
        var text = File.ReadAllText(file);
        Assert.StartsWith("// my pack\n{ \"language\": \"de\", // German\n  \"name\": \"Test\",\n  /* how it is told */\n  \"style\": \"Long words.\"", text, StringComparison.Ordinal);
        Assert.Equal("Long words.", TextProject.Open(project.Folder, game).Style);
    });

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void APackJsonWithAMistakeIsNotWrittenOver(bool mine) => OnPack((project, game) =>
    {
        ByHand(project, "\"style\":", "\"style\"");
        var file = Path.Combine(project.Folder, LanguagePack.ManifestName);
        var broken = File.ReadAllText(file);
        Assert.Equal(0, project.TakeFromDisk());
        Assert.Equal("Plain words.", project.Style);
        // all else is saved
        project.Set(Text(project, Leave), "Hinaus");
        project.Save();
        Assert.False(project.Dirty);
        Assert.Contains("Hinaus", string.Concat(Directory.EnumerateFiles(project.TextFolder, "*.ftl").Select(File.ReadAllText)), StringComparison.Ordinal);
        project.Style = "Long words.";
        project.Save();
        Assert.Matches("^pack.json, which has a mistake in line [0-9]+ or just above it: ", Assert.Single(project.AskedAbout).Words);
        Assert.Equal(broken, File.ReadAllText(file));
        project.Settle(mine);
        project.Save();
        Assert.False(project.Dirty);
        Assert.Equal(mine ? "Long words." : "Plain words.", project.Style);
        if (mine)
        {
            Assert.Equal("Long words.", TextProject.Open(project.Folder, game).Style);
        }
        else
        {
            Assert.Equal(broken, File.ReadAllText(file));
            var why = Assert.Throws<InvalidDataException>(() => TextProject.Open(project.Folder, game)).Message;
            Assert.StartsWith("pack.json has a mistake in line ", why, StringComparison.Ordinal);
            Assert.DoesNotContain("BytePosition", why, StringComparison.Ordinal);
        }
    });

    [Fact]
    public void TheGlossaryFollowsItsFile() => OnPack((project, _) =>
    {
        var glossary = Glossary.Load(project.Folder);
        glossary.Set(new GlossaryTerm("guild", "Zunft", ""));
        glossary.Set(new GlossaryTerm("abbey", "Abtei", ""));
        glossary.Save(project.Folder);
        ByHand(project, "Zunft", "Gilde");
        glossary.Set(new GlossaryTerm("abbey", "Stift", ""));
        glossary.Save(project.Folder);
        string Said() => string.Join(", ", Glossary.Load(project.Folder).Terms.Select(t => t.Translation).Order(StringComparer.Ordinal));
        Assert.Equal("Gilde, Stift", Said());
        ByHand(project, "Gilde", "Amt");
        glossary.Set(new GlossaryTerm("guild", "Innung", ""));
        glossary.Save(project.Folder);
        Assert.Equal("the glossary's guild", Assert.Single(glossary.AskedAbout));
        Assert.Equal("Amt, Stift", Said());
        glossary.Settle(mine: true);
        glossary.Save(project.Folder);
        Assert.Equal("Innung, Stift", Said());
    });

    // the Workshop's window on the pack
    private static Task OnWindow(Action<WorkshopWindow, TextProject> run)
    {
        var done = Task.CompletedTask;
        OnPack((project, game) => WorkshopWindowTests.Session.Value.Dispatch(() =>
        {
            var window = new WorkshopWindow(new WorkshopSettings { GameFolder = game }, [project.Folder]) { Width = 1280, Height = 800 };
            window.Show();
            Dispatcher.UIThread.RunJobs();
            run(window, project);
            window.Close();
            Dispatcher.UIThread.RunJobs();
            return true;
        }, CancellationToken.None).GetAwaiter().GetResult());
        return done;
    }

    // types the translation of the text shown
    private static void Type(WorkshopWindow window, string words)
    {
        Dispatcher.UIThread.RunJobs();
        window.GetVisualDescendants().OfType<TranslationBox>().First(b => b.IsEffectivelyVisible).Text = words;
        Dispatcher.UIThread.RunJobs();
    }

    private static Button? ButtonOf(Control root, string words) =>
        root.GetLogicalDescendants().OfType<Button>().FirstOrDefault(b => b.GetLogicalDescendants().OfType<TextBlock>().Any(t => t.Text == words));

    [Fact]
    public Task TheWindowShowsWhatWasTypedAndAsksWhereItMust() => OnWindow((window, pack) =>
    {
        var editor = window.Editor!;
        editor.Select(Leave);
        ByHand(pack, "Gehen", "Fort");
        Assert.Contains("Read again: 1 change", editor.LookOutside(), StringComparison.Ordinal);
        Dispatcher.UIThread.RunJobs();
        Assert.Equal("Fort", editor.Current!.Translation);
        Assert.Null(ButtonOf(window, "Keep mine"));

        Type(window, "Hinaus");
        Assert.Equal("Hinaus", editor.Current.Translation);
        ByHand(pack, "Fort", "Weg");
        Assert.Contains("Choose above which to keep", editor.Save(), StringComparison.Ordinal);
        Dispatcher.UIThread.RunJobs();
        var keep = ButtonOf(window, "Keep mine");
        Assert.NotNull(keep);
        keep.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Dispatcher.UIThread.RunJobs();
        Assert.Null(ButtonOf(window, "Keep mine"));
        Assert.Null(editor.Save());
        Assert.Contains("Hinaus", string.Concat(Directory.EnumerateFiles(pack.TextFolder, "*.ftl").Select(File.ReadAllText)), StringComparison.Ordinal);
    });

    [Fact]
    public Task AFileOpenElsewhereIsSaidAndNothingIsLost() => OnWindow((window, pack) =>
    {
        var editor = window.Editor!;
        editor.Select(Leave);
        Type(window, "Hinaus");
        var file = Directory.EnumerateFiles(pack.TextFolder, "*.ftl").First(f => File.ReadAllText(f).Contains("Gehen", StringComparison.Ordinal));
        using (new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.Read))
        {
            Assert.StartsWith("Not saved: ", editor.Save(), StringComparison.Ordinal);
            Assert.Equal("Hinaus", editor.Current!.Translation);
        }
        Assert.Null(editor.Save());
        Assert.Contains("Hinaus", File.ReadAllText(file), StringComparison.Ordinal);
    });
}
