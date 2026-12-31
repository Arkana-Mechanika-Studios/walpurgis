using System.Text.Json.Nodes;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.VisualTree;
using Darklands.Workshop.CardEditor;
using Darklands.Workshop.Maps;
using Darklands.Workshop.RecordsPage;
using Darklands.Workshop.Shell;

namespace Darklands.Workshop.Tests;

/// <summary>
/// An author's words are never lost and never land on the wrong thing: whatever is done to the mod while the keyboard is still in a box, the
/// words typed there are kept first, where they were typed (<see cref="OpenBoxes"/>). And the click that takes the keyboard out of a box does
/// what it was made for, a menu or a list it opens staying open (<see cref="ClickWatch"/>).
/// </summary>
[Collection(WorkshopWindowTests.Collection)]
public sealed class OpenBoxTests
{
    private const string Mill = """
        { "spec": 1, "id": "mill", "name": "The mill", "version": "1.0.0", "description": "A test.", "authors": ["Test"], "licence": "MIT",
          "engine": ">=1.3.0 <2.0.0", "kinds": ["cards"], "state": { "seen": false },
          "quests": {
            "bell": { "title": "The bell", "giver": { "name": "the reeve" }, "reward": { "florins": [20, 30] }, "journal": { "start": "Find it." } },
            "rope": { "title": "The rope", "journal": { "start": "Bring it." } } },
          "companions": { "anna": { "name": "Anna of Ulm", "woman": true } },
          "cards": [
            { "number": 366, "savesAs": 2, "name": "$Mill00", "picture": 4, "pages": [
              { "id": "meet", "text": "Old text.", "options": [
                { "text": "...one.", "next": 2 }, { "text": "...two.", "next": "after" }, { "text": "...three.", "next": 2 } ] },
              { "id": "after", "text": "After.", "do": [ { "florins": 5 }, { "florins": 6 } ], "next": 2 } ] },
            { "number": 367, "savesAs": 2, "name": "$Mill01", "picture": 4, "pages": [
              { "id": "sluice", "text": "The sluice.", "options": [
                { "text": "...come.", "do": { "joinParty": "Dora of Ulm", "shortName": "Dora" }, "ifNoRoom": 2, "next": 2 } ] } ] } ] }
        """;

    // ---- the card editor: every way to change the card while a box is open ----

    // what is done while the keyboard is still in the box, and the choices' order it leaves
    private static readonly IReadOnlyDictionary<string, (Action<ModShell, CardEditorView, Window> Do, string Order)> Ways =
        new Dictionary<string, (Action<ModShell, CardEditorView, Window>, string)>
        {
            ["the grip"] = (static (_, _, w) => DragGrip(w, 0, 1), "2 1 3"),
            ["the grip, to the end"] = (static (_, _, w) => DragGrip(w, 0, 2), "2 3 1"),
            ["the arrow down"] = (static (_, _, w) => Click(w, Named<Button>(w, "↓ Down")), "2 1 3"),
            ["a choice taken out"] = (static (_, e, _) => Assert.Null(e.Edit(c => CardEdits.RemoveOption(c, 0, 1))), "1 3"),
            ["a choice added"] = (static (_, _, w) => Click(w, Named<Button>(w, "+ Add a choice")), "1 2 3 +"),
            ["moved without a click"] = (static (_, e, _) => Assert.Null(e.Edit(c => CardEdits.MoveOption(c, 0, 0, 1))), "2 1 3"),
            ["a page dropped"] = (static (_, e, _) => Assert.Null(e.AddPage("text", 40, 400)), "1 2 3"),
            ["a box of the board moved"] = (static (_, e, _) => e.MoveBox("page:after", 500, 300), "1 2 3"),
            ["a way led elsewhere"] = (static (_, e, _) => Assert.Null(e.LeadToNewPage(0, 2, "next")), "1 2 3"),
            ["another page"] = (static (_, e, _) => e.ShowPage("after"), "1 2 3"),
            ["another card"] = (static (_, e, _) => e.Show(367), "1 2 3"),
            ["the card's settings"] = (static (_, e, _) => e.ShowSettings(true), "1 2 3"),
            ["the pictures"] = (static (_, e, _) => e.ShowPicker(true), "1 2 3"),
            ["the story map"] = (static (_, e, _) => e.ShowMap(), "1 2 3"),
            ["the drawer closed"] = (static (_, e, _) => e.CloseDrawer(), "1 2 3"),
            ["another part of the Workshop"] = (static (s, _, _) => s.Show(ShellPart.StateKey), "1 2 3"),
            ["the drawer drawn again"] = (static (_, e, _) => e.Refresh(), "1 2 3"),
            ["Save"] = (static (s, _, _) => s.Save(), "1 2 3"),
            ["a new card"] = (static (_, e, _) => e.NewCard(), "1 2 3"),
            ["this card's story"] = (static (_, e, _) => e.AddLineForTests("cityGate"), "1 2 3"),
            ["another page's change"] = (static (s, _, _) => Assert.Null(s.Project!.EditStory(x => StoryWays.SetQuestTitle(x, "bell", "Rung"))), "1 2 3"),
        };

    // each way with each of the drawer's boxes: a choice's words, the text, the title
    private static readonly IReadOnlyList<(string Old, string Words)> Typed = [("...one.", "...first."), ("Old text.", "New text."), ("meet", "quay")];

    public static TheoryData<string, string, string> WaysAndBoxes
    {
        get
        {
            var all = new TheoryData<string, string, string>();
            foreach (var way in Ways.Keys)
            {
                foreach (var (old, words) in Typed)
                {
                    all.Add(way, old, words);
                }
            }
            return all;
        }
    }

    [Theory]
    [MemberData(nameof(WaysAndBoxes))]
    public Task WordsStillInTheirBoxAreKeptWhereTheyWereTyped(string way, string old, string words) => With((shell, editor, window) =>
    {
        Write(window, Box(window, old), words);
        Ways[way].Do(shell, editor, window);
        Settle(window);
        var page = shell.Project!.ModCardOf(366)!.Pages[0];
        var one = old == "...one." ? words : "...one.";
        var order = Ways[way].Order.Split(' ').Select(o => o switch { "1" => one, "2" => "...two.", "3" => "...three.", _ => CardEdits.PlaceholderOption });
        Assert.Equal(order, page.Options.Select(o => o.Text));
        Assert.Equal((old == "Old text." ? words : "Old text.", old == "meet" ? words : "meet"), (page.Text, page.Id));
        // and going through the boxes afterwards changes nothing any more
        var steps = shell.Project.UndoSteps.Count;
        var json = shell.Project.ModCardOf(366)!.Json.ToJsonString();
        shell.Show(ShellPart.CardsKey);
        editor.Show(366, page.Id);
        Settle(window);
        foreach (var box in Boxes(window))
        {
            box.Focus();
            Settle(window);
        }
        window.FocusManager!.ClearFocus();
        Assert.Equal((json, steps), (shell.Project.ModCardOf(366)!.Json.ToJsonString(), shell.Project.UndoSteps.Count));
    });

    [Fact]
    public Task UndoTakesBackTheWordsStillInTheirBoxAndRedoBringsThemAgain() => With((shell, editor, window) =>
    {
        string Text() => shell.Project!.ModCardOf(366)!.Pages[0].Text!;
        Write(window, Box(window, "Old text."), "New text.");
        shell.Undo();
        Settle(window);
        Assert.Equal("Old text.", Text());
        Assert.Equal("Old text.", Boxes(window)[1].Text);
        shell.Redo();
        Settle(window);
        Assert.Equal("New text.", Text());
        // an older step undone with new words in the box: only the words go
        Write(window, Box(window, "New text."), "Newer text.");
        shell.Undo();
        Assert.Equal("New text.", Text());
        // and a title taken back leaves its page open, whose choice stays open too
        Write(window, Box(window, "meet"), "quay");
        window.KeyPress(Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, null);
        Settle(window);
        Assert.Equal(("quay", true), (editor.PageShown, editor.ChoiceOpen("quay", 0)));
        shell.Undo();
        Settle(window);
        Assert.Equal(("meet", true), (editor.PageShown, editor.ChoiceOpen("meet", 0)));
    });

    [Fact]
    public Task ATitleTypedAndAWordPutInBothStay() => With((shell, _, window) =>
    {
        Write(window, Box(window, "meet"), "quay");
        Click(window, Named<Button>(window, "$PlaceName"));
        // the text box has the keyboard now, and is left
        Click(window, Boxes(window)[1]);
        Click(window, Named<Button>(window, "+ Add a choice"));
        var page = shell.Project!.ModCardOf(366)!.Pages[0];
        Assert.Equal(("quay", "Old text.$PlaceName", 4), (page.Id, page.Text, page.Options.Count));
    });

    [Fact]
    public Task APageDraggedToByItsOldNameIsFoundByItsNewOne() => With((shell, editor, window) =>
    {
        editor.ShowPage("after");
        Settle(window);
        Write(window, Box(window, "after"), "later");
        // (the arrow was let go on a box the board had drawn with the old title)
        Assert.Null(editor.Link(new BoardRow(0, 0, "next", "", null, PageTarget.Previous, null, null, false, false, false), "after"));
        Assert.Equal("later", (string?)shell.Project!.ModCardOf(366)!.Pages[0].Options[0].Json["next"]);
        editor.Open("after");
        Assert.Equal("later", editor.PageShown);
    });

    [Fact]
    public Task ANumberTypedStaysWhenTheNextClickChangesTheSameList() => With((shell, editor, window) =>
    {
        string Do() => shell.Project!.ModCardOf(366)!.Page("after")!.Json["do"]!.ToJsonString();
        editor.ShowPage("after");
        Settle(window);
        // the second effect's ✕ is pressed with the first one's number still in its box
        Write(window, Box(window, "5"), "7");
        Click(window, Named<Button>(window, "✕", 2));
        Assert.Equal("""{"florins":7}""", Do().Trim('[', ']'));
        shell.Undo();
        Settle(window);
        Write(window, Box(window, "6"), "8");
        Click(window, Named<Button>(window, "↑", 1));
        Assert.Equal("""[{"florins":8},{"florins":7}]""", Do());
    });

    [Fact]
    public Task AnOpenChoiceMovedStaysOpenAndTheOthersStayAsTheyWere() => With((_, editor, window) =>
    {
        bool[] Open(string page = "meet") => [.. Enumerable.Range(0, 3).Select(o => editor.ChoiceOpen(page, o))];
        Assert.Equal([true, false, false], Open());
        Click(window, Named<Button>(window, "↓ Down"));
        Assert.Equal([false, true, false], Open());
        DragGrip(window, 1, 2);
        Assert.Equal([false, false, true], Open());
        DragGrip(window, 1, 0);
        Assert.Equal([false, false, true], Open());
        DragGrip(window, 2, 0);
        Assert.Equal([true, false, false], Open());
        Write(window, Box(window, "meet"), "quay");
        Click(window, Named<Button>(window, "Remove this choice"));
        Assert.Equal([false, false, false], Open("quay"));
    });

    /// <summary>
    /// Hundreds of edits in any order, words typed among them that are never left by hand, against a plain list of what must be there.
    /// </summary>
    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    [InlineData(6)]
    [InlineData(7)]
    [InlineData(8)]
    public Task AnyOrderOfEditsKeepsEveryWordInItsPlace(int seed) => With((shell, editor, window) =>
    {
        var random = new Random(seed);
        var project = shell.Project!;
        // the card as it must be, at every step of the history; what is typed and not a step yet
        List<Plain> steps = [Plain.Of(project)];
        var at = 0;
        Plain? typed = null;
        void Step(Plain next)
        {
            // (two choices that say the same, changing places, are no step)
            if (next.ToString() == steps[at].ToString())
            {
                return;
            }
            steps.RemoveRange(at + 1, steps.Count - at - 1);
            steps.Add(next);
            at++;
        }
        void Keep()
        {
            if (typed is { } words && words.ToString() != steps[at].ToString())
            {
                Step(words);
            }
            typed = null;
        }
        var made = 0;
        var trace = new List<string>();
        for (var turn = 0; turn < 160; turn++)
        {
            var now = typed ?? steps[at];
            var page = now.Pages.FindIndex(p => p.Id == editor.PageShown);
            if (page < 0)
            {
                // (typed words are in no box when no page is open)
                Keep();
                page = random.Next(steps[at].Pages.Count);
                editor.ShowPage(steps[at].Pages[page].Id);
                now = steps[at];
            }
            var options = now.Pages[page].Options;
            var o = options.Count == 0 ? -1 : random.Next(options.Count);
            var to = options.Count == 0 ? -1 : random.Next(options.Count);
            Plain Changed(Action<Plain> change)
            {
                Keep();
                var copy = steps[at].Copy();
                change(copy);
                return copy;
            }
            string did;
            switch (random.Next(13))
            {
                case 0 or 1 or 2:
                    // words into a box, which keeps the keyboard; another box had it before, perhaps
                    var which = random.Next(o < 0 ? 2 : 3);
                    if (which == 2 && !editor.ChoiceOpen(now.Pages[page].Id, o))
                    {
                        Keep();
                        editor.OpenChoice(steps[at].Pages[page].Id, o);
                    }
                    Settle(window);
                    var word = "w" + (++made);
                    var before = typed ?? steps[at];
                    var box = Drawer(window)[which == 2 ? 2 + o : which];
                    if (!box.IsFocused)
                    {
                        Keep();
                        before = steps[at];
                        box.Focus();
                        Settle(window);
                        box = Drawer(window)[which == 2 ? 2 + o : which];
                        Assert.True(box.IsFocused, $"turn {turn}: the box clicked has the keyboard");
                    }
                    box.SelectAll();
                    window.KeyTextInput(word);
                    typed = before.Copy();
                    typed.Set(page, which == 2 ? o : -1 - which, word);
                    did = $"typed {word} in {which} of {page}:{o}";
                    Settle(window);
                    trace.Add(did);
                    continue;
                case 3 when o != to:
                    Step(Changed(p => p.Move(page, o, to)));
                    DragGrip(window, o, to);
                    did = $"dragged {o} to {to}";
                    break;
                case 4 when o >= 0 && o < options.Count - 1:
                    Step(Changed(p => p.Move(page, o, o + 1)));
                    Assert.Null(editor.Edit(c => CardEdits.MoveOption(c, page, o, 1)));
                    did = $"moved {o} down";
                    break;
                case 5 when options.Count > 1:
                    Step(Changed(p => p.Pages[page].Options.RemoveAt(o)));
                    Assert.Null(editor.Edit(c => CardEdits.RemoveOption(c, page, o)));
                    did = $"took {o} out";
                    break;
                case 6 when options.Count is > 0 and < 6:
                    Step(Changed(p => p.Pages[page].Options.Add(CardEdits.PlaceholderOption)));
                    Assert.Null(editor.Edit(c => CardEdits.AddOption(c, page)));
                    did = "added a choice";
                    break;
                case 7 when now.Pages.Count < 5:
                    var next = Changed(_ => { });
                    Assert.Null(editor.AddPageOfKind("text", null, null));
                    var added = project.ModCardOf(366)!.Pages[^1];
                    next.Pages.Add(new PlainPage { Id = added.Id, Text = added.Text! });
                    Step(next);
                    did = "added a page";
                    break;
                case 8:
                    Keep();
                    at = Math.Max(0, at - 1);
                    shell.Undo();
                    did = "undo";
                    break;
                case 9:
                    Keep();
                    at = Math.Min(steps.Count - 1, at + 1);
                    shell.Redo();
                    did = "redo";
                    break;
                case 10:
                    Keep();
                    editor.ShowPage(now.Pages[random.Next(now.Pages.Count)].Id);
                    did = "another page";
                    break;
                case 11:
                    Keep();
                    editor.Show(367);
                    did = "another card";
                    Same(did);
                    editor.Show(366, steps[at].Pages[0].Id);
                    break;
                case 12:
                    Keep();
                    shell.Save();
                    did = "saved";
                    break;
                default:
                    continue;
            }
            Settle(window);
            trace.Add(did);
            Same(did);

            void Same(string what) => Assert.True(steps[at].ToString() == Plain.Of(project).ToString(),
                $"turn {turn}, {what}, after: {string.Join("; ", trace.TakeLast(8))}\nmust be:\n{steps[at]}\nis:\n{Plain.Of(project)}");
        }
        while (at > 0)
        {
            Keep();
            shell.Undo();
            Assert.Equal(steps[--at].ToString(), Plain.Of(project).ToString());
        }
    });

    // a card as plain lists of words
    private sealed class Plain
    {
        public List<PlainPage> Pages { get; private init; } = [];

        public static Plain Of(RecordsProject project) => new()
        {
            Pages = [.. project.ModCardOf(366)!.Pages.Select(p => new PlainPage { Id = p.Id, Text = p.Text!, Options = [.. p.Options.Select(o => o.Text)] })],
        };

        public Plain Copy() => new() { Pages = [.. Pages.Select(p => new PlainPage { Id = p.Id, Text = p.Text, Options = [.. p.Options] })] };

        public void Move(int page, int from, int to)
        {
            var words = Pages[page].Options[from];
            Pages[page].Options.RemoveAt(from);
            Pages[page].Options.Insert(to, words);
        }

        // -1: the title, -2: the text, else a choice
        public void Set(int page, int what, string words)
        {
            switch (what)
            {
                case -1:
                    Pages[page].Id = words;
                    break;
                case -2:
                    Pages[page].Text = words;
                    break;
                default:
                    Pages[page].Options[what] = words;
                    break;
            }
        }

        public override string ToString() => string.Join("\n", Pages.Select(p => $"{p.Id} | {p.Text} | {string.Join(" / ", p.Options)}"));
    }

    private sealed class PlainPage
    {
        public required string Id { get; set; }

        public required string Text { get; set; }

        public List<string> Options { get; init; } = [];
    }

    // ---- the first click ----

    [Theory]
    [InlineData("meet", "quay")]
    [InlineData("Old text.", "One.")]
    [InlineData("...one.", "...first.")]
    public Task AMenuOpensOnTheFirstClickAfterWordsWereTyped(string old, string words) => With((shell, _, window) =>
    {
        Write(window, Box(window, old), words);
        var menu = Named<Button>(window, "Add an effect");
        Click(window, menu);
        Assert.True(menu.Flyout!.IsOpen);
        // what is chosen in it is done to the card as it is now
        var florins = ((MenuFlyout)menu.Flyout).Items.OfType<MenuItem>().SelectMany(i => i.Items.OfType<MenuItem>().Prepend(i))
            .First(i => (i.Header as string)?.Contains("money", StringComparison.OrdinalIgnoreCase) == true && i.Items.Count == 0);
        florins.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(MenuItem.ClickEvent));
        menu.Flyout.Hide();
        Settle(window);
        var page = shell.Project!.ModCardOf(366)!.Pages[0];
        Assert.Contains("do", page.Json.ToJsonString(), StringComparison.Ordinal);
        Assert.Contains(words, page.Json.ToJsonString(), StringComparison.Ordinal);
        Assert.Contains(Boxes(window), b => b.Text == words);
    });

    [Fact]
    public Task AMenuAndAListOpenOnTheFirstClickAfterANumberWasTyped() => With((shell, editor, window) =>
    {
        editor.ShowPage("after");
        Settle(window);
        Write(window, Box(window, "5"), "7");
        var menu = Named<Button>(window, "Add an effect");
        Click(window, menu);
        Assert.True(menu.Flyout!.IsOpen);
        menu.Flyout.Hide();
        Settle(window);
        // closed with nothing chosen: the page is drawn with what was typed
        Assert.Contains(Boxes(window), b => b.Text == "7");
        Assert.NotSame(menu, Named<Button>(window, "Add an effect"));
        Write(window, Box(window, "after"), "later");
        var list = window.GetVisualDescendants().OfType<ComboBox>().First(c => c.IsEffectivelyVisible && c.IsEffectivelyEnabled && c.FindAncestorOfType<CardEditorView>() is not null);
        Click(window, list);
        Assert.True(list.IsDropDownOpen);
        list.IsDropDownOpen = false;
        Settle(window);
        Assert.Equal("later", editor.PageShown);
        Assert.Equal("later", shell.Project!.ModCardOf(366)!.Pages[1].Id);
    });

    [Fact]
    public Task ABoxClickedHasTheKeyboardAtOnceThoughTheOneBeforeDrewThePageAgain() => With((shell, _, window) =>
    {
        Write(window, Box(window, "meet"), "quay");
        Click(window, Box(window, "Old text."));
        window.KeyTextInput("X");
        Settle(window);
        window.FocusManager!.ClearFocus();
        var page = shell.Project!.ModCardOf(366)!.Pages[0];
        Assert.Equal("quay", page.Id);
        Assert.Contains("X", page.Text, StringComparison.Ordinal);
    });

    /// <summary>The button beside a companion's name, pressed with the name still in its box: the new name is the companion's.</summary>
    [Fact]
    public Task TheCompanionIsMadeWithTheNameStillInItsBox() => With((shell, editor, window) =>
    {
        var before = shell.Project!.ModCardOf(367)!.Json.ToJsonString();
        editor.Show(367);
        editor.OpenChoice("sluice", 0);
        Settle(window);
        Write(window, Box(window, "Dora of Ulm"), "Greta of Mainz");
        Click(window, Named<Button>(window, "Say more: woman or man, age, looks, skills…"));
        Assert.Equal(ShellPart.StateKey, shell.Current);
        var made = Assert.Single(shell.Project.Story["companions"]!.AsObject(), c => c.Key != "anna");
        Assert.Equal("Greta of Mainz", (string?)made.Value!["name"]);
        Assert.Equal(made.Key, (string?)shell.Project.ModCardOf(367)!.Pages[0].Options[0].Json["do"]!["joinParty"]);
        // the form that opened is that companion's; and Undo leads back to the card as it was
        Assert.Contains(Boxes(window), b => b.Text == "Greta of Mainz");
        while (shell.Project.UndoSteps.Count > 0)
        {
            shell.Undo();
            Settle(window);
        }
        Assert.Equal(before, shell.Project.ModCardOf(367)!.Json.ToJsonString());
        Assert.Single(shell.Project.Story["companions"]!.AsObject());
    });

    // ---- the story's conditions on the page of maps ----

    // what is done while a condition's box of the map's panel still has the keyboard
    private static readonly IReadOnlyDictionary<string, Action<ModShell, MapsPage, int>> MapWays = new Dictionary<string, Action<ModShell, MapsPage, int>>
    {
        ["another place"] = static (_, page, town) => page.Choose(town, centre: false),
        ["the map itself"] = static (_, page, _) => page.Choose(null, centre: false),
        ["the page drawn again, and the box left"] = static (shell, page, _) =>
        {
            page.Refresh();
            TopLevel.GetTopLevel(page)!.FocusManager!.ClearFocus();
        },
        ["another part of the Workshop"] = static (shell, _, _) => shell.Show(ShellPart.StateKey),
        ["Save"] = static (shell, _, _) => shell.Save(),
        ["the story changed"] = static (_, page, _) => Assert.Null(page.EditStory(s => StoryWays.NewStateValue(s, "visits", "counter", perPlace: false))),
        ["the other card first"] = static (shell, page, _) => Assert.Null(page.EditStory(s => StoryWays.MoveArrival(s, 1, -1, shell.Project!.Id))),
    };

    public static TheoryData<string> MapWaysNames => [.. MapWays.Keys];

    /// <summary>
    /// The number in "only if… carries 3" of a card shown on coming to a place, and in a passage's condition, is kept where it was typed.
    /// </summary>
    [Theory]
    [MemberData(nameof(MapWaysNames))]
    public Task WordsTypedInAMapsConditionStayWithIt(string way) => MapsPageTests.OnNewMod("dl-open-boxes-map", async (shell, window, author) =>
    {
        var (page, town, _) = await MapsPageStoryTests.WithMap(shell, author);
        var project = shell.Project!;
        var at = $"northland:{town.Id}";
        shell.Show(ShellPart.CardsKey);
        var (first, second) = (shell.CardEditor!.NewCard(), shell.CardEditor!.NewCard());
        shell.Show(ShellPart.MapsKey);
        static JsonObject Carries(int count) => new() { ["has"] = "item:58", ["count"] = count };
        int Count(string part, Func<JsonObject, bool> which) => (int)((JsonArray)project.Story[part]!).OfType<JsonObject>().Single(which)["if"]!["count"]!;
        int Arrival(int card) => Count("arrivals", a => (int)a["card"]! == card);
        foreach (var card in new[] { first, second })
        {
            Assert.Null(page.AddArrival(town, card));
        }
        Assert.Null(page.EditStory(s => StoryWays.SetCondition(s, "arrivals", 0, Carries(31))));
        Assert.Null(page.EditStory(s => StoryWays.SetCondition(s, "arrivals", 1, Carries(32))));
        Assert.Null(page.EditStory(s => StoryWays.AddPassage(s, "northland", Carries(33))));

        // a card's condition
        page.Choose(town.Number, centre: false);
        Settle(window);
        Write(window, Box(window, "32"), "42");
        MapWays[way](shell, page, 1);
        Settle(window);
        Assert.Equal((31, 42, 33), (Arrival(first), Arrival(second), Count("passages", _ => true)));

        // the ships' condition, on the panel of the map as a whole
        if (way == "the other card first")
        {
            return;
        }
        shell.Show(ShellPart.MapsKey);
        page.Choose(null, centre: false);
        Settle(window);
        Write(window, Box(window, "33"), "43");
        if (way == "the story changed")
        {
            Assert.Null(page.EditStory(s => StoryWays.NewStateValue(s, "knocks", "counter", perPlace: false)));
        }
        else
        {
            MapWays[way](shell, page, 1);
        }
        Settle(window);
        Assert.Equal((31, 42, 43), (Arrival(first), Arrival(second), Count("passages", _ => true)));

        // and Undo takes the words still in their box back, and nothing else
        shell.Show(ShellPart.MapsKey);
        page.Choose(null, centre: false);
        Settle(window);
        Write(window, Box(window, "43"), "44");
        shell.Undo();
        Settle(window);
        Assert.Equal((42, 43), (Arrival(second), Count("passages", _ => true)));
        Assert.Contains(Boxes(window), b => b.Text == "43");
    });

    // ---- Quests and state ----

    [Fact]
    public Task TheQuestsPageKeepsWordsAndOpensItsMenusOnTheFirstClick() => With((shell, _, window) =>
    {
        shell.Show(ShellPart.StateKey);
        Settle(window);
        string Quest(string id) => shell.Project!.Story["quests"]![id]!.ToJsonString();
        Write(window, Box(window, "The bell"), "The great bell");
        var pick = window.GetVisualDescendants().OfType<Button>().First(b => b.IsEffectivelyVisible && b.Flyout is not null && Says(b).Contains("Choose a place", StringComparison.Ordinal));
        Click(window, pick);
        Assert.True(pick.Flyout!.IsOpen);
        pick.Flyout.Hide();
        Settle(window);
        Assert.Contains("The great bell", Quest("bell"), StringComparison.Ordinal);
        Write(window, Box(window, "The great bell"), "The small bell");
        var list = window.GetVisualDescendants().OfType<ComboBox>().First(c => c.IsEffectivelyVisible && c.IsEffectivelyEnabled);
        Click(window, list);
        Assert.True(list.IsDropDownOpen);
        list.IsDropDownOpen = false;
        Settle(window);
        // both ends of an amount
        Write(window, Box(window, "20"), "22");
        Write(window, Box(window, "30"), "33");
        window.FocusManager!.ClearFocus();
        Settle(window);
        Assert.Contains("[22,33]", Quest("bell"), StringComparison.Ordinal);
        // a word put in the journal with the title still open
        Write(window, Box(window, "The small bell"), "The bell of Ulm");
        // another quest's form opened with the keyboard still in the box; Undo; Save
        shell.Records.OpenQuest("rope");
        Settle(window);
        Assert.Contains("The bell of Ulm", Quest("bell"), StringComparison.Ordinal);
        Write(window, Box(window, "The rope"), "The long rope");
        shell.Undo();
        Settle(window);
        Assert.Contains("The rope", Quest("rope"), StringComparison.Ordinal);
        Assert.Contains("The bell of Ulm", Quest("bell"), StringComparison.Ordinal);
        Write(window, Box(window, "Bring it."), "Bring it back.");
        shell.Show(ShellPart.CardsKey);
        Settle(window);
        Assert.Contains("Bring it back.", Quest("rope"), StringComparison.Ordinal);
        shell.Show(ShellPart.StateKey);
        shell.Records.OpenCompanion("anna");
        Settle(window);
        Write(window, Box(window, "Anna of Ulm"), "Anna of Worms");
        shell.Records.OpenCompanion("");
        Assert.Equal("Anna of Worms", (string?)shell.Project!.Story["companions"]!["anna"]!["name"]);
    });

    // ---- the mod's new things ----

    [Fact]
    public Task ANewThingsNameIsKeptAndItsListsOpenOnTheFirstClick() => With((shell, _, window) =>
    {
        var project = shell.Project!;
        var (wolf, bear) = (project.AddNewEnemy("Grey wolf", 0).Enemy!, project.AddNewEnemy("Old bear", 0).Enemy!);
        shell.Show("new:enemy");
        shell.Records.ShowNewThing(wolf.Id);
        Settle(window);
        string Name(string id) => project.AddedEnemies.First(e => e.Id == id).Name;
        Write(window, Box(window, "Grey wolf"), "Black wolf");
        var list = window.GetVisualDescendants().OfType<ComboBox>().First(c => c.IsEffectivelyVisible && c.IsEffectivelyEnabled && c.FindAncestorOfType<RecordsView>() is not null);
        Click(window, list);
        Assert.True(list.IsDropDownOpen);
        list.IsDropDownOpen = false;
        Settle(window);
        Assert.Equal("Black wolf", Name(wolf.Id));
        Write(window, Box(window, "Black wolf"), "White wolf");
        shell.Records.ShowNewThing(bear.Id);
        Settle(window);
        Assert.Equal(("White wolf", "Old bear"), (Name(wolf.Id), Name(bear.Id)));
        Write(window, Box(window, "Old bear"), "Brown bear");
        shell.Undo();
        Settle(window);
        Assert.Equal(("White wolf", "Old bear"), (Name(wolf.Id), Name(bear.Id)));
    });

    // ---- the Workshop started with a folder ----

    [Fact]
    public async Task TheWorkshopStartedWithAModsFolderOpensTheMod()
    {
        if (GameFolder.Files is not { } files)
        {
            return;
        }
        await StoryBoardViewTests.InTempFolder("dl-started-with", async root =>
        {
            var folder = Path.Combine(root, "mill");
            Directory.CreateDirectory(folder);
            await File.WriteAllTextAsync(Path.Combine(folder, "mod.json"), Mill);
            await WorkshopWindowTests.Session.Value.Dispatch(() =>
            {
                var window = new WorkshopWindow(new WorkshopSettings { GameFolder = files.Root }, [folder]);
                try
                {
                    window.Show();
                    Settle(window);
                    var shell = window.GetVisualDescendants().OfType<ModShell>().Single();
                    Assert.Equal(folder, shell.Project!.Folder);
                }
                finally
                {
                    window.Close();
                }
            }, CancellationToken.None);
        });
    }

    // ---- pieces ----

    private static void Settle(Window window)
    {
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        window.UpdateLayout();
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
    }

    private static Point At(Window window, Control control, double x = 12)
    {
        control.BringIntoView();
        Settle(window);
        return control.TranslatePoint(new Point(Math.Min(x, control.Bounds.Width / 2), control.Bounds.Height / 2), window)!.Value;
    }

    private static void Click(Window window, Control control)
    {
        var at = At(window, control);
        window.MouseMove(at);
        window.MouseDown(at, MouseButton.Left);
        Settle(window);
        window.MouseUp(at, MouseButton.Left);
        Settle(window);
    }

    // drags a choice by its grip onto another's header; the keyboard stays where it is
    private static void DragGrip(Window window, int from, int to)
    {
        Settle(window);
        List<Border> grips = [.. window.GetVisualDescendants().OfType<Border>().Where(b => b.IsEffectivelyVisible && b.Child is TextBlock { Text: "⠿" })];
        // (both in view at once: the higher one is brought there last)
        var (a, b) = (grips[from], grips[to]);
        At(window, from > to ? a : b);
        At(window, from > to ? b : a);
        Point Middle(Control c) => c.TranslatePoint(new Point(6, c.Bounds.Height / 2), window)!.Value;
        var (start, end) = (Middle(a), Middle(b));
        window.MouseMove(start);
        window.MouseDown(start, MouseButton.Left);
        for (var k = 1; k <= 6; k++)
        {
            window.MouseMove(start + (end - start) * (k / 6.0), RawInputModifiers.LeftMouseButton);
        }
        window.MouseUp(end, MouseButton.Left);
        Settle(window);
    }

    private static string Says(Control control) => string.Join(" ", control.GetVisualDescendants().OfType<TextBlock>().Select(t => t.Text));

    private static T Named<T>(Window window, string words, int turn = 0) where T : Control =>
        window.GetVisualDescendants().OfType<T>().Where(c => c.IsEffectivelyVisible && Says(c).Trim() == words).ElementAt(turn);

    private static List<TextBox> Boxes(Window window) => [.. window.GetVisualDescendants().OfType<TextBox>().Where(b => b.IsEffectivelyVisible)];

    // the drawer's boxes in their order, those of folded choices too: the title, the text, each choice
    private static List<TextBox> Drawer(Window window) =>
        [.. Avalonia.LogicalTree.LogicalExtensions.GetLogicalDescendants(window.GetVisualDescendants().OfType<CardEditorView>().Single()).OfType<TextBox>()];

    private static TextBox Box(Window window, string text) => Boxes(window).First(b => b.Text == text);

    // clicks a box and writes over what it holds; the keyboard stays in it
    private static void Write(Window window, TextBox box, string words)
    {
        Click(window, box);
        // (the page may have been drawn again as the box before was left)
        box = Assert.IsType<TextBox>(window.FocusManager!.GetFocusedElement());
        box.SelectAll();
        window.KeyTextInput(words);
        Settle(window);
    }

    // the mill open in the Workshop, the first page of its first card in the editor's drawer
    private static async Task With(Action<ModShell, CardEditorView, Window> run)
    {
        if (GameFolder.Files is not { } files)
        {
            return;
        }
        await StoryBoardViewTests.InTempFolder("dl-open-boxes", async root =>
        {
            var folder = Path.Combine(root, "mill");
            Directory.CreateDirectory(folder);
            await File.WriteAllTextAsync(Path.Combine(folder, "mod.json"), Mill);
            await WorkshopWindowTests.Session.Value.Dispatch(() =>
            {
                var shell = GuideShots.Shell(files.Root, out var window, 1280, 1400);
                try
                {
                    shell.OpenMod(folder);
                    shell.Show(ShellPart.CardsKey);
                    var editor = Assert.IsType<CardEditorView>(shell.Page);
                    editor.DismissGuide();
                    editor.Show(366, "meet");
                    Settle(window);
                    run(shell, editor, window);
                }
                finally
                {
                    window.Close();
                }
            }, CancellationToken.None);
        });
    }
}
