using System.Text.Json.Nodes;
using Avalonia.Controls;
using Avalonia.VisualTree;
using Darklands.Content;
using Darklands.Content.Records;
using Darklands.Rendering;
using Darklands.Simulation.Mods;
using Darklands.Simulation.Overland;
using Darklands.Workshop.CardEditor;
using Darklands.Workshop.RecordsPage;
using Darklands.Workshop.Shell;

namespace Darklands.Workshop.Tests;

/// <summary>
/// The sample storyline "The Grey Keep" (docs/mods/grey-keep), made from nothing with the Workshop's own forms as a modder makes it: two
/// quests, a card at a random spot, a place that comes and goes, a dungeon, a siege of two cities, dates. It is checked and packed with no
/// mistake. With DARKLANDS_STORY_SAMPLE set to a folder the mod, its zip and pictures of the forms are kept there.
/// </summary>
[Collection(WorkshopWindowTests.Collection)]
public sealed class StorySampleTests
{
    private const string Id = "grey-keep";

    /// <summary>The modder at the Workshop's window: each step is an edit a form makes, refused edits fail the test.</summary>
    private sealed class Modder(ModShell shell, Window window, string? shots)
    {
        private int _shot;

        public RecordsProject Project => shell.Project!;

        public CardEditorView Editor
        {
            get
            {
                shell.Show(ShellPart.CardsKey);
                return (CardEditorView)shell.Page!;
            }
        }

        /// <summary>A place's number by its name, as the lists show it.</summary>
        public string City(string name) => "city:" + Project.Game.World.CreateLocations().First(l => l.Name == name).Index;

        private static void Ok(string? refused) => Assert.Null(refused);

        public void Story(Func<JsonObject, StoryEdit> edit) => Ok(Project.EditStory(edit));

        /// <summary>A picture of the window as it stands, or with <paramref name="words"/> scrolled to the top.</summary>
        public void Shot(string name, string? words = null)
        {
            GuideShots.Settle();
            if (words is not null)
            {
                GuideShots.Reveal(window, words, top: true);
            }
            if (shots is null)
            {
                return;
            }
            window.UpdateLayout();
            _ = window.CaptureRenderedFrameForStory();
            GuideShots.Settle();
            Directory.CreateDirectory(shots);
            window.CaptureRenderedFrameForStory()?.Save(Path.Combine(shots, $"{++_shot:D2}-{name}.png"));
        }

        /// <summary>A new card with its title; its first page is the text and choices given.</summary>
        public int Card(string title, string text, params string[] choices)
        {
            var number = Editor.NewCard();
            Ok(Editor.Edit(c => CardEdits.SetTitle(c, title)));
            Fill(number, 0, text, choices);
            return number;
        }

        /// <summary>A page added to a card from the palette, named and written.</summary>
        public string Page(int card, string kind, string name, string text = "", params string[] choices)
        {
            Editor.Show(card);
            Ok(Editor.AddPageOfKind(kind, null, null));
            var at = Project.ModCardOf(card)!.Pages.Count - 1;
            Ok(Editor.Edit(c => CardEdits.RenamePage(c, at, name)));
            if (text.Length > 0)
            {
                Fill(card, at, text, choices);
            }
            return name;
        }

        private void Fill(int card, int page, string text, string[] choices)
        {
            Ok(Editor.Edit(c => CardEdits.SetText(c, page, text)));
            for (var i = 0; i < choices.Length; i++)
            {
                var at = i;
                if (Project.ModCardOf(card)!.Pages[page].Options.Count <= at)
                {
                    Ok(Editor.Edit(c => CardEdits.AddOption(c, page)));
                }
                Ok(Editor.Edit(c => CardEdits.SetOptionText(c, page, at, choices[at])));
            }
        }

        private int At(int card, string page) => Project.ModCardOf(card)!.Page(page)!.Index;

        public void Leads(int card, string page, int? choice, PageTarget to, string field = "next")
        {
            Editor.Show(card, page);
            Ok(Editor.Edit(c => CardEdits.SetTarget(c, At(card, page), choice, field, to)));
        }

        /// <summary>"Add an effect ▾" and the words of its sentence changed.</summary>
        public void Effect(int card, string page, int? choice, string kind, params (string Field, JsonNode? Value)[] words)
        {
            Editor.Show(card, page);
            var names = Editor.Names;
            JsonNode? Now() => choice is int o ? Project.ModCardOf(card)!.Page(page)!.Options[o].Json["do"] : Project.ModCardOf(card)!.Page(page)!.Json["do"];
            void Write(PhraseChange change)
            {
                Assert.Null(change.Refused);
                Ok(Editor.Edit(c => CardEdits.SetEffects(c, At(card, page), choice, change.Value, names.Quests, "Effect")));
            }
            Write(CardPhrases.AddEffect(Now(), kind, names));
            foreach (var (field, value) in words)
            {
                var row = CardPhrases.Rows(Now())[^1];
                Write(CardPhrases.ChangeEffect(Now(), row, field, value, names));
            }
        }

        /// <summary>A condition put together from "Add a condition ▾" and "And…".</summary>
        public JsonNode? Only(params (string Kind, (string Field, string Value)[] Words)[] asked)
        {
            var clauses = new List<JsonObject>();
            foreach (var (kind, words) in asked)
            {
                clauses.Add(CardPhrases.NewClause(kind, Project.PhraseNames(), out var refused) ?? throw new InvalidOperationException(refused));
                foreach (var (field, value) in words)
                {
                    clauses = CardPhrases.ChangeClause(clauses, clauses.Count - 1, field, value);
                }
            }
            var written = CardPhrases.WriteCondition(clauses);
            Assert.Null(written.Refused);
            return written.Value;
        }

        public void Quest(string id, string key, string json) => Story(s => QuestEdits.Set(s, id, key, JsonNode.Parse(json)));

        /// <summary>A line on a menu of the game that leads to a card, from the card's settings.</summary>
        public void Line(int card, string at, string text, JsonNode? only)
        {
            Editor.Show(card);
            Editor.ShowSettings(true);
            Editor.ShowWhere(true);
            Ok(Editor.AddLineForTests(at));
            var index = StoryWays.Lines(Project.Story, card)[^1].Index;
            Story(s => StoryWays.SetLine(s, index, "text", text));
            Story(s => StoryWays.SetCondition(s, "attachments", index, only));
            Editor.ShowWhere(true);
        }
    }

    private static void Ok(string? refused) => Assert.Null(refused);

    private static readonly PageTarget Back = new(TargetKind.Previous);
    private static readonly PageTarget Map = new(TargetKind.Card, Card: CardWords.TravelMap);

    private static PageTarget To(string page) => new(TargetKind.Page, page);

    [Fact]
    public async Task TheGreyKeepIsMadeInTheWorkshopCheckedAndPacked()
    {
        if (GameFolder.Files is not { } files)
        {
            return;
        }
        var changed = new List<string>();
        var kept = Environment.GetEnvironmentVariable("DARKLANDS_STORY_SAMPLE") is { Length: > 0 } k ? k : null;
        await GuideShots.InTemp("dl-story-sample", async root =>
        {
            var folder = Path.Combine(root, "mods", Id);
            // the other samples stand beside it, so its cards take numbers none of them has
            foreach (var sample in Directory.GetDirectories(Samples()).Where(s => Path.GetFileName(s) != Id))
            {
                PackNaming.Copy(sample, Path.Combine(root, "mods", Path.GetFileName(sample)));
            }
            await WorkshopWindowTests.Session.Value.Dispatch(() =>
            {
                var shell = GuideShots.Shell(files.Root, out var window, 1500, 1200);
                try
                {
                    shell.NewMod(folder, "The Grey Keep");
                    var me = new Modder(shell, window, kept is null ? null : Path.Combine(kept, "forms"));
                    Make(me, shell, root);
                    var found = shell.Check();
                    shell.ProblemsPanel.Toggle();
                    me.Shot("check");
                    if (kept is not null)
                    {
                        File.WriteAllLines(Path.Combine(kept, "check.txt"), found.Select(f => $"{f}"));
                    }
                    var mod = ModFolder.From(ModFolders.Read(folder));
                    Assert.Empty(mod.Problems);
                    Assert.Empty(mod.Warnings);
                    // the sample in docs/mods is the mod these forms make: after a change here, copy it from the kept folder
                    foreach (var file in Directory.GetFiles(Path.Combine(Samples(), Id), "*", SearchOption.AllDirectories))
                    {
                        var made = Path.Combine(folder, Path.GetRelativePath(Path.Combine(Samples(), Id), file));
                        changed.AddRange(File.Exists(made) && Same(file, made) ? [] : [Path.GetFileName(file)]);
                    }
                    var zip = shell.Pack(ask: true);
                    me.Shot("packed");
                    Assert.NotNull(zip);
                    // the pack as a player gets it: the zip alone in a mods folder that holds nothing else
                    var clean = Directory.CreateDirectory(Path.Combine(root, "player", "mods")).FullName;
                    File.Copy(zip, Path.Combine(clean, Path.GetFileName(zip)));
                    var installed = ModZips.Unpack(ModZips.Find(clean, Id)!, out var problem);
                    Assert.True(installed is not null, problem);
                    Assert.Null(ModZips.VerifyContents(installed));
                    var (results, _) = ModCheck.Run([ModFolders.Read(installed)], files);
                    var said = new StringWriter();
                    Assert.True(ModCheck.Print(results, said) == 0, said.ToString());
                    Assert.Empty(results.SelectMany(r => r.Problems));
                    if (kept is not null)
                    {
                        File.WriteAllText(Path.Combine(kept, "check-mod.txt"), said.ToString());
                        PackNaming.Copy(folder, Path.Combine(kept, "made", Id));
                        File.Copy(zip, Path.Combine(kept, "made", Path.GetFileName(zip)), overwrite: true);
                    }
                }
                finally
                {
                    window.Close();
                }
            }, CancellationToken.None);
        });
        Assert.True(changed.Count == 0, "docs/mods/" + Id + " is not what the forms make: " + string.Join(", ", changed));
    }

    // a text file may have other line ends in a checkout
    private static bool Same(string one, string other) => Path.GetExtension(one) == ".png"
        ? File.ReadAllBytes(one).AsSpan().SequenceEqual(File.ReadAllBytes(other))
        : File.ReadAllText(one).ReplaceLineEndings("\n") == File.ReadAllText(other).ReplaceLineEndings("\n");

    private static string Samples()
    {
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (!File.Exists(Path.Combine(root!.FullName, "Darklands.slnx")))
        {
            root = root.Parent;
        }
        return Path.Combine(root.FullName, "docs", "mods");
    }

    private static void Make(Modder me, ModShell shell, string root)
    {
        var (ulm, second) = (me.City("Ulm"), me.City("Augsburg"));

        // the seal to find, an item of the mod's own
        shell.Show("new:item");
        Assert.Null(shell.Records.AddNewItem("Town seal", new ItemKind(ItemKinds.Trinket)));
        var seal = me.Project.AddedItems[0].Id;
        me.Shot("item");

        // the first card: a line in one city, and the errand it starts
        var clerk = me.Card("The clerk's errand", "A young clerk waits at the corner of the lane, turning a sealed letter in her hands.",
            "...ask what troubles her.", "...walk on.");
        me.Shot("first-card");
        me.Page(clerk, "options", "told", "\"I am $letterGiver,\" she says. \"This letter must reach my cousin in $letterDestination within $letterDays days. He will give you $letterReward.\"",
            "...take the letter and go.");
        me.Story(s => StoryWays.NewQuest(s, "letter"));
        me.Shot("told-with-no-details-yet");
        me.Quest("letter", "title", "\"A letter for $letterDestination\"");
        me.Quest("letter", "giver", """{ "draw": "merchantWoman" }""");
        me.Quest("letter", "destination", """{ "random": ["city"], "distance": "near" }""");
        me.Quest("letter", "expires", """{ "days": 20 }""");
        var lantern = me.Project.PhraseNames().Items.First(i => i.Words.Contains("lantern", StringComparison.OrdinalIgnoreCase)).Value;
        me.Story(s => QuestEdits.SetReward(s, "letter", "florins", QuestEdits.RangeJson(3, 6)));
        me.Story(s => QuestEdits.SetReward(s, "letter", "item", lantern));
        me.Story(s => QuestEdits.SetReward(s, "letter", "reputation", QuestEdits.RangeJson(2, 4)));
        me.Story(s => StoryWays.SetJournalText(s, "letter", "start", "$letterGiver of $letterFrom gave us a letter for her cousin in $letterDestination."));
        me.Story(s => StoryWays.AddJournalEntry(s, "letter"));
        me.Story(s => StoryWays.SetJournalText(s, "letter", "step2", "The letter is delivered. We were given $letterReward."));
        me.Story(s => StoryWays.AddJournalEntry(s, "letter"));
        me.Story(s => StoryWays.SetJournalText(s, "letter", "step3", "We were too slow. The letter is worth nothing now."));
        shell.Show(ShellPart.StateKey);
        shell.Records.OpenQuest("letter");
        me.Shot("quest-letter", "Quest: A letter");
        me.Effect(clerk, "start", 0, "startQuest", ("startQuest", "letter"));
        me.Leads(clerk, "start", 0, To("told"));
        me.Editor.OpenChoice("start", 0);
        me.Shot("choice-starts-quest", "Title (for you only)");
        me.Line(clerk, "craftsQuarter", "...speak to the clerk at the corner.", me.Only(("place", [("at", ulm)]), ("quest", [("quest", "letter"), ("status", "!started")])));
        me.Shot("line-in-one-city", "Where the player finds it");

        // the letter delivered, paid, or no room; and the second quest
        var cousin = me.Card("The letter delivered", "The cousin is a grey-haired notary. He breaks the seal and reads, and his face grows dark.",
            "...hold out a hand for the reward.", "...come back later.");
        me.Page(cousin, "text", "full", "\"Your packs are full to the brim,\" says the notary. \"Make some room, then come back to me.\"");
        me.Page(cousin, "options", "paid", "He gives you $letterReward. \"One thing more,\" he says. \"A forester keeps watch for us in the wild. He has not sent word for weeks.\"",
            "...offer to look for him.", "...wish him luck and leave.");
        me.Page(cousin, "text", "where", "\"Look for the smoke of his fire,\" says the notary. \"It should be $watchDestination.\"");
        me.Story(s => StoryWays.NewQuest(s, "watch"));
        me.Quest("watch", "title", "\"The silent forester\"");
        me.Quest("watch", "destination", """{ "random": "spot", "distance": "near" }""");
        me.Quest("watch", "giver", """{ "name": "the notary" }""");
        me.Story(s => StoryWays.SetJournalText(s, "watch", "start", "A forester has sent no word for weeks. We should look for his fire: $watchDestination."));
        me.Story(s => StoryWays.AddJournalEntry(s, "watch"));
        me.Story(s => StoryWays.SetJournalText(s, "watch", "step2", "We found the forester wounded, and heard of the Red Captain."));
        shell.Show(ShellPart.StateKey);
        shell.Records.OpenQuest("watch");
        me.Shot("quest-spot", "Quest: The silent forester");
        me.Effect(cousin, "start", 0, "payReward", ("payReward", "letter"));
        me.Leads(cousin, "start", 0, To("paid"));
        me.Leads(cousin, "start", 0, To("full"), "ifNoRoom");
        me.Editor.OpenChoice("start", 0);
        me.Shot("reward-no-room", "When chosen");
        me.Effect(cousin, "paid", null, "endQuest", ("endQuest", "letter"), ("~outcome", "done"), ("entry", "step2"));
        me.Effect(cousin, "paid", 0, "startQuest", ("startQuest", "watch"));
        me.Leads(cousin, "paid", 0, To("where"));
        me.Line(cousin, "mainStreet", "...bring the letter to the clerk's cousin.",
            me.Only(("quest", [("quest", "letter"), ("status", "active")]), ("questPlace", [("quest", "letter"), ("where", "atDestination")])));
        me.Shot("line-at-destination", "Where the player finds it");

        // the siege of two cities
        shell.Show(ShellPart.CitiesKey);
        me.Shot("city-states-empty");
        GuideShots.ButtonOf(shell, "Under siege").RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
        var siege = StoryWays.CityStates(me.Project.Story)[0].Id;

        // the forester at the spot
        var forester = me.Card("The forester's fire", "A thin fire burns under the trees. The forester lies beside it with an arrow in his leg.",
            "...bind his wound and hear him out.", "...leave him to his fire.");
        me.Page(forester, "text", "told", "\"The Red Captain did this,\" he says. \"His men lie before Ulm and Augsburg, and he sits in Grey Keep with the seal of Ulm. Take it from him, and they will scatter.\"");
        me.Story(s => StoryWays.NewQuest(s, "keep"));
        me.Quest("keep", "title", "\"The Red Captain\"");
        me.Quest("keep", "giver", """{ "name": "the forester" }""");
        me.Story(s => StoryWays.SetJournalText(s, "keep", "start", "The Red Captain sits in $keepDestination with the seal of Ulm. His men besiege Ulm and Augsburg."));
        me.Story(s => StoryWays.AddJournalEntry(s, "keep"));
        me.Story(s => StoryWays.SetJournalText(s, "keep", "step2", "The captain is beaten and the seal is ours. The siege is broken."));
        me.Effect(forester, "start", 0, "endQuest", ("endQuest", "watch"), ("~outcome", "done"), ("entry", "step2"));
        me.Effect(forester, "start", 0, "startQuest", ("startQuest", "keep"));
        me.Effect(forester, "start", 0, "cityState", ("cityState", siege), ("~place:0", ulm), ("~place:1", second), ("~for", 60));
        me.Leads(forester, "start", 0, To("told"));
        me.Leads(forester, "start", 1, Map);
        me.Leads(forester, "told", null, Map);
        me.Editor.OpenChoice("start", 0);
        me.Shot("choice-of-many-effects", "When chosen");
        me.Editor.ShowSettings(true);
        me.Editor.ShowWhere(true);
        Assert.Null(me.Editor.AddMapEvent(forester));
        Assert.Null(me.Editor.SetSpotAt(0, "watch"));
        me.Story(s => StoryWays.SetMapEvent(s, 0, "within", 2));
        // a party that leaves him may come back
        me.Story(s => StoryWays.SetMapEvent(s, 0, "repeat", "days"));
        me.Story(s => StoryWays.SetMapEvent(s, 0, "days", 1));
        Assert.Null(me.Editor.UseOwnMark(0, StorySamplePictures.Smoke(root)));
        me.Editor.ShowWhere(true);
        me.Shot("card-at-the-spot", "Where the player finds it");

        // the keep and its ruin on one square
        me.Story(s => StoryWays.NewStateValue(s, "keepFallen", "flag", false));
        shell.Show("new:place");
        Assert.Null(shell.Records.AddNewPlace("Grey Keep", "castle"));
        var keep = me.Project.AddedPlaces[0].Key;
        var squares = MapSquares.For(me.Project.Game);
        var home = me.Project.Game.World.CreateLocations().First(l => l.Name == "Ulm");
        var (column, row) = squares.Circle(home.X, home.Y, 9).First(s => !MapSquares.Within(home.X, home.Y, s.Column, s.Row, 6) && ModNewPlaces.Square(squares, s.Column, s.Row).Problem is null);
        Assert.True(shell.Records.NewPlacePicker!.Choose(column, row));
        Assert.Null(shell.Records.UseOwnPlacePicture(keep, StorySamplePictures.Keep(root)));
        Assert.Null(shell.Records.SetNewPlace(keep, "if", me.Only(("quest", [("quest", "keep"), ("status", "started")]), ("flag", [("name", "keepFallen"), ("~negate", "true")]))));
        me.Shot("place-keep");
        me.Shot("place-keep-condition", "When it is there");
        Assert.Null(shell.Records.AddNewPlace("Ruin of Grey Keep", "ruinedCastle"));
        var ruin = me.Project.AddedPlaces[1].Key;
        Assert.Null(shell.Records.SetNewPlace(ruin, "if", me.Only(("flag", [("name", "keepFallen")]))));
        Assert.True(shell.Records.NewPlacePicker!.Choose(column, row));
        Assert.Null(shell.Records.UseOwnPlacePicture(ruin, StorySamplePictures.Ruin(root)));
        me.Shot("place-ruin");
        me.Quest("keep", "destination", $$"""{ "place": "{{Id}}:{{keep}}" }""");

        // the keep's own card: the dungeon and its four ways out
        var gate = shell.Records.MakeArrivalCard(keep);
        me.Editor.Show(gate, "start");
        me.Shot("arrival-card-made");
        Assert.Null(me.Editor.Edit(c => CardEdits.SetTitle(c, "Before Grey Keep")));
        Assert.Null(me.Editor.Edit(c => CardEdits.SetText(c, 0, "Grey Keep stands on its rock. Smoke rises from one tower, and a red flag hangs over the gate.")));
        Assert.Null(me.Editor.Edit(c => CardEdits.AddOption(c, 0)));
        Assert.Null(me.Editor.Edit(c => CardEdits.SetOptionText(c, 0, 0, "...climb the path and force the gate.")));
        Assert.Null(me.Editor.Edit(c => CardEdits.AddOption(c, 0)));
        Assert.Null(me.Editor.Edit(c => CardEdits.SetOptionText(c, 0, 1, "...turn back.")));
        me.Page(gate, "dungeon", "inside");
        me.Page(gate, "text", "won", "The captain is down and the seal of Ulm is yours. His men throw down their arms and set fire to the hall as they run.");
        me.Page(gate, "text", "fled", "You slip out by the gate and down the rock. The captain still holds the keep.");
        me.Page(gate, "text", "beaten", "You wake in a ditch below the rock, bruised and lighter of purse. They did not think you worth a grave.");
        me.Page(gate, "text", "yielded", "The captain laughs, takes a ransom and has you thrown out of the gate.");
        me.Leads(gate, "start", 0, To("inside"));
        me.Leads(gate, "start", 1, Map);
        void Dungeon(string key, JsonNode? value)
        {
            me.Editor.Show(gate, "inside");
            var page = me.Project.ModCardOf(gate)!.Page("inside")!;
            Assert.Null(me.Editor.Edit(c => CardEdits.SetPart(c, page.Index, null, "dungeon", DungeonForm.With((JsonObject)page.Json["dungeon"]!, key, value), key)));
        }
        var names = me.Project.PhraseNames();
        string Enemy(string words) => names.Enemies.First(e => e.Words.Contains(words, StringComparison.OrdinalIgnoreCase)).Value;
        Dungeon("foes", new JsonArray(new JsonObject { ["enemy"] = Enemy("bandit"), ["count"] = new JsonObject { ["from"] = 1, ["to"] = 3 }, ["quality"] = 2 }));
        Dungeon("guard", "few");
        Dungeon("leader", new JsonObject { ["enemy"] = Enemy("knight"), ["quality"] = 4 });
        Dungeon("object", new JsonObject { ["item"] = seal });
        Dungeon("loot", new JsonArray(new JsonObject { ["item"] = lantern, ["count"] = 1 }));
        me.Leads(gate, "inside", null, To("won"), "won");
        me.Leads(gate, "inside", null, To("fled"), "fled");
        me.Leads(gate, "inside", null, To("beaten"), "beaten");
        me.Leads(gate, "inside", null, To("yielded"), "surrendered");
        me.Shot("dungeon", "Title (for you only)");
        me.Shot("dungeon-example", "Something to find");
        me.Effect(gate, "won", null, "set", ("set", "keepFallen"));
        me.Effect(gate, "won", null, "endQuest", ("endQuest", "keep"), ("~outcome", "done"), ("entry", "step2"));
        me.Effect(gate, "won", null, "endCityState", ("~place:0", "everywhere"));
        me.Effect(gate, "beaten", null, "groschen", ("~way:groschen", "pays"), ("~amount:groschen", 40));
        me.Effect(gate, "yielded", null, "groschen", ("~way:groschen", "pays"), ("~amount:groschen", 80));
        foreach (var page in new[] { "won", "fled", "beaten", "yielded" })
        {
            me.Leads(gate, page, null, Map);
        }

        // the ruin
        var stones = shell.Records.MakeArrivalCard(ruin);
        Assert.Null(me.Editor.Edit(c => CardEdits.SetTitle(c, "The ruin")));
        Assert.Null(me.Editor.Edit(c => CardEdits.SetText(c, 0, "Only black walls are left of Grey Keep. Crows sit where the red flag hung.")));
        me.Leads(stones, "start", null, Map);

        // what the siege looks like: the card on arriving, prices, a shut shop, the square
        var lines = me.Card("Before the besieged city", "Tents and fires ring the walls of $PlaceName. A guard of the besiegers bars the road, then shrugs and holds out his palm.",
            "...pay him two groschen and go to the gate.", "...turn away.");
        me.Page(lines, "if", "hour");
        me.Effect(lines, "start", 0, "groschen", ("~way:groschen", "pays"), ("~amount:groschen", 2));
        me.Leads(lines, "start", 0, To("hour"));
        me.Leads(lines, "start", 1, Map);
        me.Leads(lines, "hour", null, new PageTarget(TargetKind.Card, Card: 3));
        me.Leads(lines, "hour", null, new PageTarget(TargetKind.Card, Card: 2), "otherwise");
        Ok(me.Project.EditStory(s => StoryWays.SetCityState(s, siege, "arrival", lines), lines));
        me.Story(s => StoryWays.SetCityStatePrice(s, siege, "buy", 180));
        me.Story(s => StoryWays.SetCityStateWord(s, siege, "closedShops", "foreign-trader", true));
        me.Story(s => StoryWays.HideCityMenuLine(s, siege, "marketplace", "day", "foreignTraders", true));
        me.Story(s => StoryWays.SetCityMenuText(s, siege, "marketplace", "day", "Half the stalls of $PlaceName are bare, and what is left costs dear."));
        shell.Show(ShellPart.CitiesKey);
        Assert.Null(shell.Records.UseMenuPicture(siege, "marketplace", "day", StorySamplePictures.Camp(root)));
        shell.Records.ShowCityMenu("marketplace", "day");
        me.Shot("siege-form");
        me.Shot("siege-menu", "The menu of");

        // the deadline and midsummer
        var late = me.Card("Too late", "A rider passes and calls out: \"The notary has left. Nobody waits for that letter any more.\"");
        me.Effect(late, "start", null, "journal", ("journal", "letter"), ("entry", "step3"));
        me.Leads(late, "start", null, Back);
        me.Story(s => StoryWays.SetDeadlineCard(s, "letter", late));
        shell.Show(ShellPart.StateKey);
        shell.Records.OpenQuest("letter");
        me.Shot("quest-deadline", "Deadline");
        var fires = me.Card("Midsummer fires", "It is Saint John's day. Fires burn in every square, and nobody sleeps tonight.");
        me.Leads(fires, "start", null, Back);
        me.Editor.ShowSettings(true);
        me.Editor.ShowWhere(true);
        Assert.Null(me.Editor.AddEvent(fires));
        var dated = StoryWays.Events(me.Project.Story, fires)[0].Index;
        me.Story(s => StoryWays.SetEvent(s, dated, "where", "city"));
        me.Editor.ShowWhere(true);
        me.Shot("dated-card", "Where the player finds it");
        me.Editor.ShowMap();
        GuideShots.Fit(shell);
        me.Shot("story-map");

        Assert.Null(shell.Records.SetAbout("The Grey Keep", "1.0.0", "A letter, a silent forester and a robber captain in his keep: a small storyline from the first card to the last.", "Walpurgis contributors", "MIT"));
    }
}

/// <summary>The sample's pictures, drawn here in a few plain shapes: two icons of places, the mark of the fire, the camp of the siege.</summary>
internal static class StorySamplePictures
{
    // a small picture from rows of letters, each a colour of the palette, a dot see-through
    private static string Icon(string folder, string name, params string[] rows)
    {
        var argb = string.Concat(rows).Select(ch => ch switch { 'k' => 0xFF101018u, 'g' => 0xFF8C8C98u, 'l' => 0xFFC8C8D0u, 'r' => 0xFFD02020u, 'o' => 0xFFF08020u, 'y' => 0xFFF8E060u, 'b' => 0xFF604020u, _ => 0u }).ToArray();
        return Write(folder, name, rows[0].Length, rows.Length, argb);
    }

    private static string Write(string folder, string name, int width, int height, uint[] argb)
    {
        var path = Path.Combine(folder, name);
        PngCodec.Write(new RgbaImage(width, height, argb), path);
        return path;
    }

    public static string Keep(string folder) => Icon(folder, "keep.png",
        ".......krr......", ".......krrr.....", ".......k........", ".k.k..kkkkk.....", ".kkkk.klglk.kkk.", ".klgkkklgkkkklgk", ".klglllgggglllgk", ".klgggggkkggggk.", ".klggggkbbkgggk.", ".klggggkbbkgggk.", ".kkkkkkkbbkkkkk.", "................");

    public static string Ruin(string folder) => Icon(folder, "ruin.png",
        "................", "................", "................", "..k.......k.....", ".klk.....klk....", ".klk.....klgk...", ".klgk....klgk.k.", ".klggk..klggkklk", ".klggkkkkggggggk", ".kgkggkkggkgggkk", ".kkkkkkkkkkkkkk.", "................");

    public static string Smoke(string folder) => Icon(folder, "smoke.png",
        "......ll........", ".....lll........", ".....lgl........", "......lll.......", ".......lgl......", ".......ll.......", "......ll........", ".......r........", "......roo.......", ".....royyo......", "....kbbkbbk.....", "....kbkbkbk.....");

    /// <summary>Tents and fires before a city wall at dusk.</summary>
    public static string Camp(string folder)
    {
        const int Width = 1280, Height = 800;
        var argb = new uint[Width * Height];
        for (var y = 0; y < Height; y++)
        {
            for (var x = 0; x < Width; x++)
            {
                // the sky pale above, where the words are; the ground; the wall with its teeth; towers
                var sky = 0xFF000000u | (uint)(236 - y / 8) << 16 | (uint)(214 - y / 6) << 8 | (uint)(176 - y / 8);
                var wall = y > 380 - (x / 32 % 2) * 20 && y < 560 || x % 420 is > 330 and < 410 && y > 300 - (x / 16 % 2) * 18 && y < 560;
                var tent = -1;
                for (var t = 0; t < 5; t++)
                {
                    var (cx, top) = (330 + t * 220, 540 + t % 2 * 60);
                    if (y > top && y < top + 130 && Math.Abs(x - cx) < (y - top) * 7 / 10)
                    {
                        tent = x < cx ? 0 : 1;
                    }
                }
                argb[y * Width + x] = tent >= 0 ? tent == 0 ? 0xFFB04030u : 0xFF802820u : wall ? 0xFF8A8078u : y >= 560 ? 0xFF6A7040u : sky;
            }
        }
        return Write(folder, "camp.png", Width, Height, argb);
    }
}

/// <summary>The window drawn as a picture.</summary>
internal static class StorySampleWindow
{
    public static Avalonia.Media.Imaging.WriteableBitmap? CaptureRenderedFrameForStory(this Window window) => Avalonia.Headless.HeadlessWindowExtensions.CaptureRenderedFrame(window);
}
