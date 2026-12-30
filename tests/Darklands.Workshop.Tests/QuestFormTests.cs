using System.Text.Json.Nodes;
using Avalonia;
using Avalonia.Controls;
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
/// A quest's details in the Workshop (docs/MODS.md "Quest details"): the form on Quests and state writes what the game reads and
/// refuses what it would refuse; the card editor's phrases and $-word buttons; the check's notes; the Try with a destination drawn or
/// chosen. With DARKLANDS_WORKSHOP_QUEST_SHOTS set to a folder, pictures of the form and the card editor are saved there.
/// </summary>
[Collection(WorkshopWindowTests.Collection)]
public sealed class QuestFormTests
{
    private static JsonObject Story() => JsonNode.Parse("""
        { "quests": { "delivery": { "title": "A parcel for $deliveryDestination", "journal": { "start": "$deliveryGiver asked us." } } } }
        """)!.AsObject();

    private static JsonObject Set(JsonObject story, string key, string value)
    {
        var edit = QuestEdits.Set(story, "delivery", key, JsonNode.Parse(value));
        Assert.Null(edit.Refused);
        return edit.Story!;
    }

    private static JsonObject Delivery(JsonObject story) => QuestEdits.Quest(story, "delivery")!;

    [Fact]
    public void TheFormWritesTheDetailsInOrderAndRefusesWhatTheGameWould()
    {
        var story = Set(Set(Set(Story(), "expires", """{ "days": 30 }"""), "destination", """{ "random": ["city"], "distance": "near" }"""), "giver", """{ "draw": "merchant" }""");
        story = QuestEdits.SetReward(story, "delivery", "florins", QuestEdits.RangeJson(5, 10)).Story!;
        story = QuestEdits.SetReward(story, "delivery", "item", "my-mod:staff").Story!;
        story = QuestEdits.SetReward(story, "delivery", "count", 2).Story!;
        Assert.Equal(["title", "giver", "destination", "reward", "expires", "journal"], Delivery(story).Select(p => p.Key));
        Assert.Equal("""{"florins":[5,10],"item":"my-mod:staff","count":2}""", Delivery(story)["reward"]!.ToJsonString());
        // the count goes with its item; the last part taken out takes the reward with it
        story = QuestEdits.SetReward(story, "delivery", "item", null).Story!;
        Assert.Equal("""{"florins":[5,10]}""", Delivery(story)["reward"]!.ToJsonString());
        story = QuestEdits.SetReward(story, "delivery", "florins", null).Story!;
        Assert.False(Delivery(story).ContainsKey("reward"));
        Assert.False(Delivery(QuestEdits.Set(story, "delivery", "giver", null).Story!).ContainsKey("giver"));
        // refused as the game refuses, the story left as it was
        var refused = QuestEdits.Set(story, "delivery", "giver", new JsonObject { ["name"] = "the $he" });
        Assert.Null(refused.Story);
        Assert.Contains("a name of at most 40 letters", refused.Refused, StringComparison.Ordinal);
    }

    [Fact]
    public void AQuestHasTheWordsOfItsDetailsAndTheListsShowItsTitleReadably()
    {
        var plain = Assert.Single(StoryWays.Quests(Story()));
        Assert.Equal(["$deliveryDays"], plain.Words.Select(w => w.Word));
        Assert.Equal((false, false, false, null), (plain.HasDestination, plain.HasReward, plain.HasDetails, plain.Deadline));
        var story = Set(Set(Set(Set(Story(), "expires", """{ "days": 12 }"""), "destination", """{ "place": "city:12" }"""), "giver", """{ "name": "Brother Anselm" }"""),
            "reward", """{ "florins": [5, 9], "item": "item:58" }""");
        var quest = Assert.Single(StoryWays.Quests(story, id => id switch { "city:12" => "Test city", "item:58" => "Test candle", _ => null }));
        Assert.Equal("A parcel for ‹destination›", quest.Title);
        Assert.Equal(["Brother Anselm", "Augsburg", "Test city", "7 florins and a test candle", "12"], quest.Words.Select(w => w.Example));
        Assert.Equal("12 days", quest.Deadline);
        Assert.Equal("Brother Anselm sent us to Test city ($other).", CardWords.WithExamples("$deliveryGiver sent us to $deliveryDestination ($other).", [quest]));
        Assert.Equal("who gives the quest", CardWords.Says("$deliveryGiver", [quest]));
        Assert.Null(CardWords.Says("$deliveryGiver"));
    }

    [Fact]
    public void ThePhrasesPayARewardAskWhereThePartyIsAndNameTheQuestsOwnDeadline()
    {
        var bare = PhraseNames.None with { Quests = StoryWays.Quests(Story()) };
        Assert.Contains("promises a reward", CardPhrases.AddEffect(null, "payReward", bare).Refused, StringComparison.Ordinal);
        Assert.Null(CardPhrases.NewClause("questPlace", bare, out var none));
        Assert.Contains("give it a destination", none, StringComparison.Ordinal);

        var names = PhraseNames.None with
        {
            Quests = StoryWays.Quests(Set(Set(Set(Story(), "expires", """{ "days": 30 }"""), "destination", """{ "random": ["city"] }"""), "reward", """{ "florins": 5 }""")),
        };
        var pay = CardPhrases.AddEffect(null, "payReward", names);
        Assert.Equal("""{"payReward":"delivery"}""", pay.Value!.ToJsonString());
        Assert.Contains(CardPhrases.EffectPieces(pay.Value, CardPhrases.Rows(pay.Value)[0], names), p => p is HelpChoice { Selected: "delivery" });
        Assert.Equal(["pays the reward of the quest “delivery”"], CardWords.Effects(pay.Value));
        // the effect says which deadline holds when it gives none
        var start = CardPhrases.AddEffect(null, "startQuest", names).Value;
        Assert.Contains(CardPhrases.EffectPieces(start, CardPhrases.Rows(start)[0], names).OfType<HelpChoice>().SelectMany(c => c.Options),
            o => o.Words == "with the quest's own deadline (30 days)");
        // the two places, read and written back
        var clause = CardPhrases.NewClause("questPlace", names, out _)!;
        Assert.Equal("quest.delivery.atDestination", CardPhrases.WriteCondition([clause]).Value!.ToString());
        foreach (var text in new[] { "quest.delivery.atDestination", "not quest.delivery.atGiver", "quest.delivery.active and quest.delivery.atGiver" })
        {
            var clauses = CardPhrases.Clauses(JsonValue.Create(text));
            Assert.Contains(clauses, c => CardPhrases.Str(c["kind"]) == "questPlace");
            Assert.All(clauses, c => Assert.NotEmpty(CardPhrases.ClausePieces(c, true, names)));
            Assert.Equal(text, CardPhrases.WriteCondition(clauses).Value!.ToString());
        }
        Assert.Equal("quest “delivery” at its destination", CardWords.Expression("quest.delivery.atDestination"));
    }

    // a mod folder with the delivery: the choice starts it, the next page tells it, another card pays it
    private static string Mod(string root, string pages, string more = "")
    {
        var folder = Directory.CreateDirectory(Path.Combine(root, "parcel")).FullName;
        File.WriteAllText(Path.Combine(folder, ModFolders.ManifestName), $$"""
            {
              "spec": 1, "id": "parcel", "name": "The parcel", "version": "1.0.0", "description": "A test.", "authors": ["Test"], "licence": "MIT",
              "engine": ">=1.3.0 <2.0.0", "kinds": ["cards"],
              "quests": {
                "delivery": {
                  "title": "A parcel for $deliveryDestination",
                  "giver": { "draw": "merchant" },
                  "destination": { "random": ["city"], "distance": "near" },
                  "reward": { "florins": [5, 10], "reputation": [1, 3] },
                  "expires": { "days": 30 },
                  "journal": { "start": "$deliveryGiver of $deliveryFrom asked us to take a parcel to $deliveryDestination.", "done": "The parcel is delivered. We were paid $deliveryReward." }
                }{{more}}
              },
              "cards": [ { "number": 366, "savesAs": 2, "name": "$Parce00", "picture": 4, "pages": [ {{pages}} ] } ]
            }
            """);
        return folder;
    }

    private const string Pages = """
        { "id": "offer", "text": "A merchant stops you.", "options": [ { "text": "Hear him out.", "do": { "startQuest": "delivery" }, "next": "told" } ] },
        { "id": "told", "text": "\"I am $deliveryGiver. Take this to $deliveryDestination within $deliveryDays days.\"", "options": [
            { "text": "Hand over the parcel.", "if": "quest.delivery.atDestination", "do": [ { "endQuest": "delivery", "outcome": "done", "entry": "done" }, { "payReward": "delivery" } ], "next": 2 },
            { "text": "Set out.", "next": 2 } ] }
        """;

    private static List<string> Notes(string pages, string more = "")
    {
        var root = Directory.CreateTempSubdirectory("dl-quest-words").FullName;
        try
        {
            var folder = Mod(root, pages, more);
            var mod = ModFolder.From(ModFolders.Read(folder));
            Assert.Empty(mod.Problems);
            return [.. ModCardCheck.Notes(mod, "parcel", folder).Select(n => $"{n.Where}: {n.Message}")];
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void TheCheckNotesARewardNeverPaidAndWordsThatSayNothing()
    {
        Assert.Empty(Notes(Pages));
        var notes = Notes("""
            { "id": "p", "text": "I am $deliveryGiver.", "do": { "startQuest": "delivery" }, "options": [ { "text": "To $letterDestination.", "do": { "endQuest": "delivery", "outcome": "done", "entry": "done" }, "next": 2 },
              { "text": "$letterGiver", "next": 2 } ] }
            """, """, "letter": { "title": "x", "journal": { "a": "$letterReward" }, "giver": { "name": "Anselm" } } """);
        Assert.Contains(notes, n => n.StartsWith("quest \"delivery\": promises a reward but no card pays it", StringComparison.Ordinal));
        Assert.Contains(notes, n => n.StartsWith("card 366, page \"p\": $deliveryGiver is written before the page starts the quest", StringComparison.Ordinal));
        Assert.Contains(notes, n => n.StartsWith("card 366, page \"p\": $letterDestination is shown as written", StringComparison.Ordinal));
        Assert.Contains(notes, n => n.StartsWith("card 366, page \"p\": uses $letterGiver, but this card neither starts the quest", StringComparison.Ordinal));
        Assert.Contains(notes, n => n.StartsWith("quest \"letter\", journal entry \"a\": $letterReward is shown as written", StringComparison.Ordinal));
    }

    private static void Settle(Window window)
    {
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        window.UpdateLayout();
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
    }

    private static void Shot(Window window, string name)
    {
        Settle(window);
        if (Environment.GetEnvironmentVariable("DARKLANDS_WORKSHOP_QUEST_SHOTS") is { Length: > 0 } folder)
        {
            Directory.CreateDirectory(folder);
            _ = window.CaptureRenderedFrame();
            Avalonia.Threading.Dispatcher.UIThread.RunJobs();
            window.CaptureRenderedFrame()?.Save(Path.Combine(folder, name + ".png"));
        }
    }

    private static T Named<T>(Window window, string words) where T : ContentControl =>
        window.GetVisualDescendants().OfType<T>().First(c => c.IsEffectivelyVisible && c.GetVisualDescendants().OfType<TextBlock>().Any(t => t.Text == words));

    // a click where the eye sees the control, as the mouse makes it: it comes there first, and a tip lying over the control then closes
    //   (on a loaded machine one is open by the next click: the buttons' tips open after 0.4 s)
    private static void Click(Window window, Control control)
    {
        control.BringIntoView();
        Settle(window);
        var at = control.TranslatePoint(new Point(Math.Min(12, control.Bounds.Width / 2), control.Bounds.Height / 2), window)!.Value;
        window.MouseMove(at);
        window.MouseDown(at, MouseButton.Left);
        window.MouseUp(at, MouseButton.Left);
        Settle(window);
    }

    [Fact]
    public async Task TheFormIsClickedFilledAndTriedAndTheCardEditorOffersTheWords()
    {
        if (GameFolder.Files is not { } files)
        {
            return;
        }
        var root = Directory.CreateTempSubdirectory("dl-quest-form").FullName;
        var folder = Mod(root, Pages, """, "letter": { "title": "A letter", "journal": { "start": "Carry the letter." } } """);
        var started = new List<System.Diagnostics.ProcessStartInfo>();
        try
        {
            RecordsTry.StartProcessForTests = start => { started.Add(start); return true; };
            await WorkshopWindowTests.Session.Value.Dispatch(() =>
            {
                var shell = GuideShots.Shell(files.Root, out var window, 1500, 1500);
                shell.OpenMod(folder);
                shell.Show(ShellPart.StateKey);
                Shot(window, "form-parcel");
                var texts = window.GetVisualDescendants().OfType<TextBlock>().Select(t => t.Text ?? "").ToList();
                // the example names what the game drew: no $-word is left, and near cities are counted
                Assert.Contains(texts, t => t.Contains("places to choose from when the quest starts in", StringComparison.Ordinal));
                Assert.Contains(texts, t => t.StartsWith("Given by ", StringComparison.Ordinal));
                Assert.DoesNotContain(texts, t => t.Contains("$delivery", StringComparison.Ordinal));

                // the other quest, still bare: opened by its heading, then filled in by clicks
                JsonObject Letter() => QuestEdits.Quest(shell.Project!.Story, "letter")!;
                Click(window, Named<Button>(window, "Quest: A letter"));
                Click(window, Named<RadioButton>(window, "a name from the game's lists"));
                Assert.Equal("""{"draw":"merchant"}""", Letter()["giver"]!.ToJsonString());
                Click(window, Named<RadioButton>(window, "a random"));
                Click(window, Named<CheckBox>(window, "village"));
                Assert.Equal("""{"random":["city","village"],"distance":"near"}""", Letter()["destination"]!.ToJsonString());
                Click(window, Named<CheckBox>(window, "city"));
                Assert.Equal("""["village"]""", Letter()["destination"]!["random"]!.ToJsonString());
                // the last kind stays ticked, and the page says why
                Click(window, Named<CheckBox>(window, "village"));
                Assert.Equal("""["village"]""", Letter()["destination"]!["random"]!.ToJsonString());
                Assert.Contains(window.GetVisualDescendants().OfType<TextBlock>(), t => t.IsVisible && t.Text?.StartsWith("Keep one kind of place ticked", StringComparison.Ordinal) == true);
                Click(window, Named<CheckBox>(window, "money, from"));
                Assert.Equal("""{"florins":[5,10]}""", Letter()["reward"]!.ToJsonString());
                // a tick with nothing chosen yet opens the list and writes nothing
                Click(window, Named<CheckBox>(window, "an item"));
                Assert.Equal("""{"florins":[5,10]}""", Letter()["reward"]!.ToJsonString());
                window.KeyPressQwerty(PhysicalKey.Escape, RawInputModifiers.None);
                Settle(window);

                // a word button puts its word in the box clicked last, with the keyboard left there: Enter keeps it
                var title = window.GetVisualDescendants().OfType<TextBox>().First(b => b.Text == "A letter");
                Click(window, title);
                title.CaretIndex = title.Text!.Length;
                window.KeyTextInput(" for ");
                Click(window, Named<Button>(window, "destination"));
                Assert.Equal("A letter for $letterDestination", title.Text);
                Assert.True(title.IsFocused);
                window.KeyPressQwerty(PhysicalKey.Enter, RawInputModifiers.None);
                Settle(window);
                Assert.Equal("A letter for $letterDestination", CardPhrases.Str(Letter()["title"]));
                Shot(window, "form-letter");
                // one step of the history a change
                shell.Undo();
                Settle(window);
                Assert.Equal("A letter", CardPhrases.Str(Letter()["title"]));

                // Try: the quest under way, its destination the city the game starts in, then drawn
                shell.Save();
                var active = RecordsView.TryStatuses.ToList().FindIndex(s => s.Status == "active");
                Assert.StartsWith("The game starts", shell.Records.TryQuest(366, 12, "delivery", active, 9, "start", [], "city:12"), StringComparison.Ordinal);
                Assert.StartsWith("The game starts", shell.Records.TryQuest(366, 12, "delivery", active, 9, "start", []), StringComparison.Ordinal);
                int? Chosen(int at) => Darklands.Simulation.GameScenario.FromJson(File.ReadAllText(started[at].ArgumentList[started[at].ArgumentList.IndexOf("--scenario") + 1]), out _)!.ModQuests!.Single().Destination;

                // the card editor: the quest's words beside the text, the effect and the condition as sentences
                shell.Show(ShellPart.CardsKey);
                shell.CardEditor!.Show(366, "told");
                Settle(window);
                Assert.NotNull(Named<Button>(window, "where given"));
                Shot(window, "card-editor-words");
                shell.CardEditor!.TryQuest("delivery", "active");
                shell.CardEditor!.TryQuestDestination("delivery", TryDestination.Here);
                shell.CardEditor!.TryAt(5, null, false);
                var card = shell.Project!.ModCardList.Single();
                Assert.Equal(5, shell.CardEditor!.TryScenario(card, card.Pages[0]).ModQuests!.Single().Destination);
                shell.CardEditor!.TryQuestDestination("delivery", null);
                Assert.Null(shell.CardEditor!.TryScenario(card, card.Pages[0]).ModQuests!.Single().Destination);
                shell.CardEditor!.ShowTry(true);
                GuideShots.Reveal(window, "The mod's quests", top: true);
                Assert.Contains(window.GetVisualDescendants().OfType<TryDestination>(), t => t.IsEffectivelyVisible);
                Shot(window, "card-editor-try");
                Assert.Null(Chosen(started.Count - 1));
                window.Close();
            }, CancellationToken.None);
        }
        finally
        {
            RecordsTry.StartProcessForTests = null;
            Directory.Delete(root, recursive: true);
        }
    }

    /// <summary>
    /// Every box of words offers every quest's words: a page's text, a choice, a line on a menu, a quest's title. A word whose quest
    /// lacks the detail is not called unknown: the editor says what is missing.
    /// </summary>
    /// <summary>
    /// The unlucky order, made on purpose: the tip of "Quest words" is open over the words it unfolded as the mouse comes to click one. (It
    /// opened by itself on a loaded machine, and took the click.) The tip closes, and the word goes in.
    /// </summary>
    [Fact]
    public async Task AnOpenTipOverAWordButtonGivesWayAndTheWordGoesIn() => await WithTheTold((shell, window) =>
    {
        var opener = Named<Button>(window, CardEditorView.QuestWordsButton);
        Click(window, opener);
        ToolTip.SetIsOpen(opener, true);
        Settle(window);
        window.CaptureRenderedFrame()?.Dispose();
        var chip = window.GetVisualDescendants().OfType<Button>().Last(b => b.IsEffectivelyVisible && b.GetVisualDescendants().OfType<TextBlock>().Any(t => t.Text == "reward"));
        var at = chip.TranslatePoint(new Point(12, chip.Bounds.Height / 2), window)!.Value;
        Assert.NotNull((window.InputHitTest(at) as Visual)?.FindAncestorOfType<ToolTip>(includeSelf: true));   // the tip does lie over it
        Click(window, chip);
        Assert.False(ToolTip.GetIsOpen(opener));
        Assert.Equal("Ask for$deliveryReward", shell.Project!.ModCardOf(366)!.Page("told")!.Options[0].Text);
    });

    /// <summary>
    /// A text typed is kept as its box is left, and the page drawn again between the press and the release of the button pressed: the text is
    /// kept and the click still counts, on a card's tab, the sidebar, a phrase's menu and the quest's form.
    /// </summary>
    [Fact]
    public async Task AButtonPressedWithATextNotKeptYetKeepsTheTextAndGetsItsClick() => await WithTheTold((shell, window) =>
    {
        void Type(string old, string words)
        {
            var box = window.GetVisualDescendants().OfType<TextBox>().First(b => b.IsEffectivelyVisible && b.Text == old);
            Click(window, box);
            box.CaretIndex = box.Text!.Length;
            window.KeyTextInput(words);
        }
        string Line() => shell.Project!.ModCardOf(366)!.Page("told")!.Options[0].Text;

        // the story map's tab, drawn again with the board
        Type("Ask for", " it");
        Click(window, Named<Button>(window, "Story map"));
        Assert.Equal("Ask for it", Line());
        Assert.NotEqual("told", shell.CardEditor!.PageShown);

        // the sidebar, drawn again as the mod changes
        shell.CardEditor!.OpenChoice("told", 0);
        Settle(window);
        Type("Ask for it", " all");
        Click(window, Named<Button>(window, "Quests and state"));
        Assert.Equal("Ask for it all", Line());
        Assert.Equal(ShellPart.StateKey, shell.Current);

        // a quest's form: the title typed, then a round button of the form
        Click(window, Named<Button>(window, "Quest: A letter"));
        Type("A letter", " home");
        Click(window, Named<RadioButton>(window, "a name from the game's lists"));
        Assert.Equal("A letter home", CardPhrases.Str(QuestEdits.Quest(shell.Project!.Story, "letter")!["title"]));
        Assert.NotNull(QuestEdits.Quest(shell.Project!.Story, "letter")!["giver"]);
    });

    // the shell on a mod of one card with one choice, and two quests, one of them bare; the choice open
    private static async Task WithTheTold(Action<ModShell, Window> run)
    {
        if (GameFolder.Files is not { } files)
        {
            return;
        }
        var root = Directory.CreateTempSubdirectory("dl-quest-clicks").FullName;
        try
        {
            var folder = Mod(root, """
                { "id": "told", "text": "$letterGiver waits.", "options": [ { "text": "Ask for", "next": "previous" } ] }
                """, """, "letter": { "title": "A letter", "journal": { "start": "Carry the letter." } } """);
            await WorkshopWindowTests.Session.Value.Dispatch(() =>
            {
                var shell = GuideShots.Shell(files.Root, out var window, 1500, 2200);
                try
                {
                    shell.OpenMod(folder);
                    shell.Show(ShellPart.CardsKey);
                    shell.CardEditor!.OpenChoice("told", 0);
                    Settle(window);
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

    [Fact]
    public async Task EveryBoxOfWordsOffersEveryQuestsWordsAndSaysWhatAQuestLacks()
    {
        if (GameFolder.Files is not { } files)
        {
            return;
        }
        var root = Directory.CreateTempSubdirectory("dl-quest-words-ui").FullName;
        var folder = Mod(root, """
            { "id": "told", "text": "$letterGiver waits with $Nonsense.", "options": [ { "text": "Ask for", "next": "previous" } ] }
            """, """, "letter": { "title": "A letter", "journal": { "start": "Carry the letter." } } """);
        var manifest = Path.Combine(folder, ModFolders.ManifestName);
        File.WriteAllText(manifest, File.ReadAllText(manifest).Replace("\"cards\": [ {", "\"attachments\": [ { \"at\": \"cityGate\", \"card\": 366, \"text\": \"...go to\" } ], \"cards\": [ {", StringComparison.Ordinal));
        try
        {
            await WorkshopWindowTests.Session.Value.Dispatch(() =>
            {
                var shell = GuideShots.Shell(files.Root, out var window, 1500, 2200);
                shell.OpenMod(folder);
                shell.Show(ShellPart.CardsKey);
                var editor = shell.CardEditor!;
                List<string> Shown() => [.. window.GetVisualDescendants().OfType<TextBlock>().Where(t => t.IsEffectivelyVisible).Select(t => t.Text ?? "")];
                Button Last(string words) => window.GetVisualDescendants().OfType<Button>().Last(b => b.IsEffectivelyVisible && b.GetVisualDescendants().OfType<TextBlock>().Any(t => t.Text == words));
                editor.OpenChoice("told", 0);
                Settle(window);
                Assert.Contains(Shown(), t => t.StartsWith("$letterGiver: the quest “A letter” has no giver yet.", StringComparison.Ordinal));
                Assert.Single(Shown(), t => t.Contains("not a word the editor knows", StringComparison.Ordinal));   // $Nonsense alone
                Assert.Contains(Shown(), t => t == "Once the quest has them (Story › Quests and state), also: giver, where given, destination, reward.");

                // the choice's line: its buttons unfold under it, and a word goes in and is kept
                Click(window, Last(CardEditorView.QuestWordsButton));
                Click(window, Last("reward"));
                Assert.Equal("Ask for$deliveryReward", shell.Project!.ModCardOf(366)!.Page("told")!.Options[0].Text);
                Assert.Contains(Shown(), t => t.StartsWith("$deliveryReward: what the quest promises", StringComparison.Ordinal));
                Shot(window, "words-choice");

                // a line on a menu: kept when the box is left or with Enter
                editor.ShowSettings(true);
                editor.ShowWhere(true);
                Settle(window);
                var line = window.GetVisualDescendants().OfType<TextBox>().First(b => b.IsEffectivelyVisible && b.Text == "...go to");
                Click(window, line);
                line.CaretIndex = line.Text!.Length;
                Click(window, Last(CardEditorView.QuestWordsButton));
                Click(window, Last("destination"));
                Assert.Equal("...go to$deliveryDestination", line.Text);
                Assert.True(line.IsFocused);
                Shot(window, "words-line");
                window.KeyPressQwerty(PhysicalKey.Enter, RawInputModifiers.None);
                Settle(window);
                Assert.Equal("...go to$deliveryDestination", CardPhrases.Str(shell.Project!.Story["attachments"]![0]!["text"]));

                // a quest's title takes another quest's word, and the lists name it readably
                shell.Show(ShellPart.StateKey);
                Settle(window);
                Click(window, Named<Button>(window, "Quest: A letter"));
                Assert.Contains("From “A parcel for ‹destination›”:", Shown());
                var title = window.GetVisualDescendants().OfType<TextBox>().First(b => b.Text == "A letter");
                Click(window, title);
                Click(window, Last("destination"));
                window.KeyPressQwerty(PhysicalKey.Enter, RawInputModifiers.None);
                Settle(window);
                Assert.Contains("$deliveryDestination", CardPhrases.Str(shell.Project!.Story["quests"]!["letter"]!["title"]), StringComparison.Ordinal);
                Assert.Contains("‹destination›", StoryWays.Quests(shell.Project!.Story)[1].Title, StringComparison.Ordinal);
                Assert.Contains(Shown(), t => t.StartsWith("Quest: ", StringComparison.Ordinal) && t.Contains("letter", StringComparison.Ordinal) && t.Contains("‹destination›", StringComparison.Ordinal));
                Shot(window, "words-title");
                window.Close();
            }, CancellationToken.None);
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    /// <summary>A page that names the quest it starts itself: Check says so, and the drawer's button moves the start before, after which both are content.</summary>
    [Fact]
    public async Task AQuestStartedTooLateForItsOwnPageIsMovedIntoTheChoiceBefore()
    {
        if (GameFolder.Files is not { } files)
        {
            return;
        }
        var root = Directory.CreateTempSubdirectory("dl-quest-late").FullName;
        var folder = Mod(root, """
            { "id": "offer", "text": "A merchant stops you.", "options": [ { "text": "Hear him out.", "next": "told" } ] },
            { "id": "told", "text": "I am $deliveryGiver.", "do": { "startQuest": "delivery", "expires": { "days": 12 } }, "next": "previous" }
            """);
        try
        {
            bool Late() => ModCardCheck.Notes(ModFolder.From(ModFolders.Read(folder)), "parcel", folder).Any(n => n.ToString().Contains("before the page starts the quest", StringComparison.Ordinal));
            Assert.True(Late());
            await WorkshopWindowTests.Session.Value.Dispatch(() =>
            {
                var shell = GuideShots.Shell(files.Root, out var window, 1500, 1200);
                shell.OpenMod(folder);
                shell.Show(ShellPart.CardsKey);
                shell.CardEditor!.Show(366, "told");
                Shot(window, "quest-late");
                Click(window, Named<Button>(window, CardEditorView.StartBeforeWords));
                Assert.Null(shell.CardEditor!.Refused);
                var card = shell.Project!.ModCardOf(366)!;
                Assert.Equal("""{"startQuest":"delivery","expires":{"days":12}}""", card.Page("offer")!.Options[0].Json["do"]!.ToJsonString());
                Assert.Null(card.Page("told")!.Effects);
                Assert.DoesNotContain(window.GetVisualDescendants().OfType<TextBlock>(), t => t.IsEffectivelyVisible && t.Text == CardEditorView.StartBeforeWords);
                shell.Save();
                // one step of the history
                Assert.Equal("Start of quest “delivery” moved before page “told”", shell.Undo());
                window.Close();
            }, CancellationToken.None);
            Assert.False(Late());
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    private static readonly string[] ItemReward = ["\"florins\": [5, 10], ", "\"florins\": [5, 10], \"item\": \"item:58\", "];

    [Fact]
    public async Task APartyWithNoRoomGetsAPageOfItsOwnFromTheDrawerAndTheBoard()
    {
        if (GameFolder.Files is not { } files)
        {
            return;
        }
        var root = Directory.CreateTempSubdirectory("dl-no-room").FullName;
        // a page whose choices pay a reward with an item, give an item, and do neither
        var folder = Mod(root, """
            { "id": "start", "text": "A merchant waits.", "options": [
              { "text": "Take the parcel.", "do": { "startQuest": "delivery" }, "next": "previous" },
              { "text": "Hand it over.", "if": "quest.delivery.active", "do": { "payReward": "delivery" }, "next": "thanks" },
              { "text": "Ask for a candle.", "do": { "giveItem": "item:58" }, "next": "thanks" } ] },
            { "id": "thanks", "text": "He thanks you.", "do": { "endQuest": "delivery", "outcome": "done" }, "next": "previous" }
            """);
        var manifest = Path.Combine(folder, ModFolders.ManifestName);
        File.WriteAllText(manifest, File.ReadAllText(manifest).Replace(ItemReward[0], ItemReward[1], StringComparison.Ordinal));
        try
        {
            IEnumerable<string> Notes() => ModCardCheck.Notes(ModFolder.From(ModFolders.Read(folder)), "parcel", folder).Where(n => n.ToString().Contains("no room", StringComparison.Ordinal)).Select(n => n.Where);
            Assert.Empty(ModFolder.From(ModFolders.Read(folder)).Problems);
            // only the reward is warned about: a gift may do without, as before
            Assert.Equal(["card 366, page \"start\", choice 2"], Notes());
            await WorkshopWindowTests.Session.Value.Dispatch(() =>
            {
                var shell = GuideShots.Shell(files.Root, out var window, 1500, 1200);
                shell.OpenMod(folder);
                shell.Show(ShellPart.CardsKey);
                var editor = shell.CardEditor!;
                editor.Show(366, "start");
                Settle(window);
                JsonObject Option(int at) => shell.Project!.ModCardOf(366)!.Page("start")!.Options[at].Json;
                BoardRow Row(int at) => StoryBoard.Of(shell.Project!.ModCardOf(366)!, quests: editor.Names.Quests).Box("page:start")!.Rows.Single(r => r.Option == at && r.Field == "ifNoRoom");
                // both rows are offered on the board, saying what happens without a page; the first choice gives nothing and has none
                Assert.True(Row(1).Implied && Row(2).Implied && !Row(1).Broken);
                Assert.Equal("goes on as usual", Row(1).Pill);
                Assert.Throws<InvalidOperationException>(() => Row(0));

                // the drawer's button makes the page, leads there and opens it
                Click(window, window.GetVisualDescendants().OfType<TextBlock>().Last(t => t.IsEffectivelyVisible && t.Text == "Hand it over."));
                Click(window, Named<Button>(window, "+ Make a new page"));
                var made = CardPhrases.Str(Option(1)["ifNoRoom"])!;
                Assert.NotNull(shell.Project!.ModCardOf(366)!.Page(made));
                Assert.Equal("page:" + made, Row(1).LinkTo);
                shell.Undo();
                Settle(window);
                Assert.False(Option(1).ContainsKey("ifNoRoom"));
                Assert.Null(shell.Project!.ModCardOf(366)!.Page(made));

                // the list has a new page too, and a drag onto the empty board makes one, for a gift as for a reward
                editor.Show(366, "start");
                editor.Pick(0, 1, "ifNoRoom");
                Settle(window);
                Click(window, Named<Button>(window, "+ a new page"));
                Assert.Null(shell.Project!.EditCard(366, c => CardEdits.RenamePage(c, 2, "no-room")));
                Assert.Null(shell.Project!.EditCard(366, c => CardEdits.SetText(c, 2, "\"Your packs are full to the brim. Come back when you have room.\"")));
                Assert.Null(editor.LinkToNewPage(Row(2), 900, 500));
                Assert.Equal("page:" + CardPhrases.Str(Option(2)["ifNoRoom"]), Row(2).LinkTo);
                Assert.Null(shell.Project!.EditCard(366, c => CardEdits.SetTarget(c, 0, 2, "ifNoRoom", new PageTarget(TargetKind.Page, "no-room"))));
                Assert.Null(shell.Project!.EditCard(366, c => CardEdits.RemovePage(c, 3)));
                editor.Show(366, "start");
                Settle(window);
                Assert.Contains(window.GetVisualDescendants().OfType<TextBlock>(), t => t.Text == "If the party has no room: go to");
                GuideShots.Reveal(window, "When chosen", top: true);
                Shot(window, "card-editor-no-room");
                shell.Save();
                Assert.Empty(ModFolder.From(ModFolders.Read(folder)).Problems);
                Assert.Empty(Notes());

                // the gift taken out takes its way with it, in one step; so the game still reads the card
                var gift = CardPhrases.RemoveEffect(Option(2)["do"], CardPhrases.Rows(Option(2)["do"])[0]);
                Assert.Null(editor.Edit(c => CardEdits.SetEffects(c, 0, 2, gift.Value, editor.Names.Quests, "test")));
                Assert.False(Option(2).ContainsKey("ifNoRoom"));
                Assert.True(Option(1).ContainsKey("ifNoRoom"));
                window.Close();
            }, CancellationToken.None);
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void AnItemAPageGivesKeepsTheNoRoomWayOfItsChoices()
    {
        var card = JsonNode.Parse("""
            { "number": 366, "pages": [ { "id": "a", "text": "A.", "do": { "giveItem": "item:58" }, "ifNoRoom": "previous",
              "options": [ { "text": "B.", "do": { "groschen": 1 }, "next": "previous", "ifNoRoom": "previous" } ] } ] }
            """)!.AsObject();
        // the page gives: its choice's way stays when the choice does something else, and both go with the page's gift
        var changed = CardEdits.SetEffects(card, 0, 0, null, [], "test").Card!;
        Assert.True(((JsonObject)changed["pages"]![0]!["options"]![0]!).ContainsKey("ifNoRoom"));
        Assert.Contains(StoryBoard.Of(ModCard.Of(changed)).Boxes[0].Rows, r => r is { Option: null, Field: "ifNoRoom" });
        var bare = CardEdits.SetEffects(changed, 0, null, null, [], "test").Card!;
        Assert.DoesNotContain("ifNoRoom", bare.ToJsonString(), StringComparison.Ordinal);
    }
}
