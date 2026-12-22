using System.Text.Json.Nodes;
using Avalonia.Controls;
using Darklands.Content;
using Darklands.Content.Records;
using Darklands.Simulation;
using Darklands.Simulation.Mods;
using Darklands.Workshop.CardEditor;
using Darklands.Workshop.CardsPage;
using Darklands.Workshop.RecordsPage;
using Darklands.Workshop.Shell;

namespace Darklands.Workshop.Tests;

/// <summary>
/// The rough spots of the 1.3 modding tutorial (video\videos\workshop-130-mods\script\ROUGH-SPOTS.md) left after the new layout and
/// the card editor, fixed for the final 1.3.0 (Workshop 1.3.0-beta.2). Each test names its spot: 7/A an item tried at a shop is
/// carried; 8 two enemy types of one kind given different values are warned of; 9 the E screen is said as it is; 11 Change many
/// opens on what it applied; 17 small words; D the READMEs name the launcher; S1 the card's line and encounter Trys carry the
/// mod's state; S3 a picture imported names "pictures" in kinds; S4 an encounter's or a line's "if" reads the state; S5 a take
/// the way in guarantees is not noted; S6 each kind of Try keeps its own scenario file; S7 a Try opens on a real date; S8 the Try
/// lists of cities go by name. And the card numbers a card may name are those the game accepts. Game names are read from the
/// player's files at run time; no game text is written here.
/// </summary>
[Collection(WorkshopWindowTests.Collection)]
public sealed class TutorialRoughSpotsTests
{
    // ---- the card numbers: the editor accepts only what the game does ----

    [Fact]
    public void TheCardEditorTakesTheCardNumbersTheGameTakes()
    {
        var card = CardEdits.NewCard(400, CardWords.TravelMap);
        // the map, the end of the game and the places are fine to lead to; the end of the game is no savesAs
        Assert.Null(CardEdits.SetSavesAs(card, CardWords.TravelMap).Refused);
        Assert.NotNull(CardEdits.SetSavesAs(card, CardWords.EndOfGame).Refused);
        Assert.Null(CardEdits.SetTarget(card, 0, null, "next", new PageTarget(TargetKind.Card, Card: CardWords.EndOfGame)).Refused);
        foreach (var way in WayIn.All)
        {
            Assert.Null(CardEdits.SetSavesAs(card, way.DayCard).Refused);
            Assert.True(CardWords.IsGameCardForSaves(way.NightCard ?? way.DayCard));
        }
        // the same rule as the game's registry, number by number (today every number but 12 and 98 is a card)
        var registry = new CardRegistry(typeof(Darklands.Cards.CardTable).Assembly);
        Assert.All(Enumerable.Range(0, CardWords.FirstNewCard), n =>
            Assert.Equal(n == CardWords.TravelMap || n != CardWords.EndOfGame && registry.Original.ContainsKey(n), CardWords.IsGameCardForSaves(n)));
    }

    // ---- S6, S7: Try's scenario files and date ----

    [Fact]
    public void EachKindOfTryKeepsItsOwnFileAndOpensOnARealDate()
    {
        var quest = RecordsTry.Quest(380, 3, "m", new ScenarioQuest { Mod = "m", Id = "q", Status = "active" }, []);
        var encounter = RecordsTry.Encounter(380, 3, night: false, "m");
        var wayIn = RecordsTry.WayIn(2, 3, night: false, "m");
        var card = RecordsTry.Card(380, 3, "m");
        var names = new[] { quest, encounter, wayIn, card }.Select(RecordsTry.FileName).ToList();
        Assert.Equal(names.Count, names.Distinct().Count());
        Assert.Equal("try-quest-17C-3.json", names[0]);
        Assert.Equal("try-encounter-17C-3.json", names[1]);

        var root = Directory.CreateTempSubdirectory("dl-try-files").FullName;
        var before = WorkshopSettings.Folder;
        try
        {
            WorkshopSettings.Folder = root;
            RecordsTry.StartProcessForTests = _ => true;
            Assert.StartsWith("The game starts", RecordsTry.Start(quest, root, null), StringComparison.Ordinal);
            Assert.StartsWith("The game starts", RecordsTry.Start(encounter, root, null), StringComparison.Ordinal);
            var written = GameScenario.FromJson(File.ReadAllText(Path.Combine(RecordsTry.Folder, names[0])), out _)!;
            Assert.Equal(RecordsTry.FirstDayOfYear, written.DayOfYear);
            Assert.True(File.Exists(Path.Combine(RecordsTry.Folder, names[1])));
            // a Try that sets its own day (the prayer on a feast day) keeps it
            RecordsTry.Start(RecordsTry.Prayer(5, 3, 40, "m"), root, null);
            var prayer = Directory.GetFiles(RecordsTry.Folder, "try-prayer-*.json").Single();
            Assert.Equal(40, GameScenario.FromJson(File.ReadAllText(prayer), out _)!.DayOfYear);
        }
        finally
        {
            RecordsTry.StartProcessForTests = null;
            WorkshopSettings.Folder = before;
            Directory.Delete(root, recursive: true);
        }
        // the date a saved game of such a Try shows: 24 May, the first day a new game may start on
        var date = new Darklands.Core.Time.GameDate(12, (short)Darklands.Core.Rules.Quests.DayOfMonth(RecordsTry.FirstDayOfYear),
            (short)Darklands.Core.Rules.Quests.MonthOf(RecordsTry.FirstDayOfYear), 1400);
        Assert.Equal("24 May 1400, 12:00", SavedModState.Words(date));
    }

    // ---- S4, S5: the check's notes ----

    [Fact]
    public void AnEncounterOrALinesIfReadsTheStateAndATakeTheWayInGuaranteesIsNotNoted()
    {
        var root = Directory.CreateTempSubdirectory("dl-rough-notes").FullName;
        try
        {
            var folder = Path.Combine(root, "notes-mod");
            Directory.CreateDirectory(folder);
            File.WriteAllText(Path.Combine(folder, ModFolders.ManifestName), """
                { "state": { "robbed": { "kind": "flag" }, "warned": { "kind": "flag" } },
                  "encounters": [ { "card": 380, "terrain": ["road"], "when": "day", "weight": 1, "if": "not state.robbed" } ],
                  "attachments": [ { "at": "church", "when": "day", "card": 381, "text": "...lay the candle on the altar.",
                                     "if": { "has": "item:58", "who": "anyone" } },
                                   { "at": "cityGate", "when": "day", "card": 382, "text": "...heed the warning.", "if": "state.warned" } ],
                  "cards": [
                    { "number": 380, "savesAs": 12, "name": "$Rob00", "pages": [
                      { "id": "rob", "text": "Robbed.", "do": { "set": "robbed", "to": true }, "next": 12 } ] },
                    { "number": 381, "savesAs": 52, "name": "$Alt00", "pages": [
                      { "id": "altar", "text": "The altar.", "do": { "takeItem": "item:58", "from": "anyone" }, "next": "previous" } ] },
                    { "number": 382, "savesAs": 2, "name": "$War00", "pages": [
                      { "id": "warn", "text": "Warned.", "do": { "set": "warned", "to": true }, "next": "previous" },
                      { "id": "take", "text": "Taken.", "do": { "takeItem": "item:58" }, "next": "previous" } ] } ] }
                """);
            var mod = ModFolder.From(ModFolders.Read(folder));
            Assert.Empty(mod.Problems);
            var notes = ModCardCheck.Notes(mod, "notes-mod", folder).Select(n => n.ToString()).ToList();
            // S4: both values are read, by the encounter's and the line's "if"
            Assert.DoesNotContain(notes, n => n.Contains("no card reads it", StringComparison.Ordinal));
            // S5: the altar is reached only by the line that asks for the candle: no note; card 382's line asks for no item: a note
            Assert.DoesNotContain(notes, n => n.Contains("card 381", StringComparison.Ordinal));
            Assert.Contains(notes, n => n.Contains("card 382, page \"take\": takes item:58 whenever the page shows", StringComparison.Ordinal));
            // a card of the mod that leads to the altar makes the note come back
            var cards = mod.Cards.ToList();
            Assert.True(ModCardCheck.ArrivesCarrying(mod, cards.Single(c => c.Number == 381), 58));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    // ---- 17 and D: small words ----

    [Fact]
    public void SmallWordsAreRight()
    {
        // "A branch of 1 choice" in the game's notice of a Try
        Assert.Contains("A branch of 1 choice plays", new GameScenario { Card = 2, Steps = [0], Watch = true }.ShortNotice, StringComparison.Ordinal);
        Assert.Contains("A branch of 2 choices plays", new GameScenario { Card = 2, Steps = [0, 1], Watch = true }.ShortNotice, StringComparison.Ordinal);
        // the skills' labels in plain English
        var enemy = RecordCatalogue.Kind("enemy")!;
        Assert.Equal("Speak Latin", FieldLabels.Of(enemy, enemy.Field("skillSpeakLatin")!).Label);
        Assert.Equal("Read and write", FieldLabels.Of(enemy, enemy.Field("skillReadWrite")!).Label);
        // the E screen said as it is: armour and weapons, not the strength and skills
        if (GameFolder.Files is { } files)
        {
            var said = RecordsView.EScreenWords(Darklands.Content.Formats.Exe.DarklandsExecutable.Load(files));
            Assert.Contains("armour and weapons", said, StringComparison.Ordinal);
            Assert.Contains("edged-weapons skill", said, StringComparison.Ordinal);
            Assert.Contains("0-19 ", said, StringComparison.Ordinal);
            Assert.Contains("Change the enemy's edged or bows skill", said, StringComparison.Ordinal);
        }
        Assert.DoesNotContain("sheet", RecordsTry.Battle(7, 1, 3, "m").Notes[0], StringComparison.Ordinal);
        // the mods folder's README names the launcher's Mods tab
        var folder = new DirectoryInfo(AppContext.BaseDirectory);
        while (folder is not null && !File.Exists(Path.Combine(folder.FullName, "Darklands.slnx")))
        {
            folder = folder.Parent;
        }
        var readme = File.ReadAllText(Path.Combine(folder!.FullName, "docs", "mods-README.txt"));
        Assert.Contains("launcher's Mods tab", readme, StringComparison.Ordinal);
    }

    [Fact]
    public void ThePackedReadmeNamesTheLauncher()
    {
        if (GameFolder.Files is not { } files)
        {
            return;
        }
        var root = Directory.CreateTempSubdirectory("dl-rough-readme").FullName;
        try
        {
            var project = RecordsProject.Create(Path.Combine(root, "readme-mod"), "Readme mod", GameData.For(files));
            Assert.Null(project.Set(RecordCatalogue.Kind("item")!, 5, RecordCatalogue.Kind("item")!.Field("value")!, 300));
            project.Save();
            var (zip, findings) = project.Pack(root);
            Assert.Empty(findings);
            using var archive = System.IO.Compression.ZipFile.OpenRead(zip!);
            using var reader = new StreamReader(archive.GetEntry("readme-mod/README.txt")!.Open());
            var text = reader.ReadToEnd();
            Assert.Contains("drop this zip on the launcher's window", text, StringComparison.Ordinal);
            Assert.Contains("launcher's Mods tab", text, StringComparison.Ordinal);
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    // ---- S8: the cities by name ----

    [Fact]
    public async Task TheCityListsGoByNameAndGiveTheCityByNumber() =>
        await WorkshopWindowTests.Session.Value.Dispatch(() =>
        {
            var box = new CityBox([(0, "Groningen"), (1, "Augsburg"), (2, ""), (3, "Koeln")], 3);
            Assert.Equal(["Augsburg", "city 2", "Groningen", "Koeln"], box.Names);
            Assert.Equal(3, box.City);
            box.SelectedIndex = 0;
            Assert.Equal(1, box.City);
            box.City = 0;
            Assert.Equal("Groningen", box.SelectedItem);
            // a number not in the list: the first by name
            box.City = 99;
            Assert.Equal(1, box.City);
        }, CancellationToken.None);

    // ---- 7/A, 8, 11: the Records page ----

    [Fact]
    public async Task AnItemIsCarriedAtTheShopClashingKindsAreWarnedAndChangeManyKeepsItsChoice()
    {
        if (GameFolder.Files is not { } files)
        {
            return;
        }
        var root = Directory.CreateTempSubdirectory("dl-rough-130").FullName;
        var started = new List<System.Diagnostics.ProcessStartInfo>();
        var before = WorkshopSettings.Folder;
        try
        {
            WorkshopSettings.Folder = Path.Combine(root, "workshop-settings");
            RecordsTry.StartProcessForTests = start => { started.Add(start); return true; };
            await WorkshopWindowTests.Session.Value.Dispatch(() =>
            {
                var window = new RecordsView(files.Root) { Width = 1500, Height = 1000 };
                window.Show();
                try
                {
                    var game = GameData.For(files);
                    window.NewMod(Path.Combine(root, "rough-130"));

                    // 7/A: on an item's page the shop's Try carries the item, and the page says why
                    var items = RecordCatalogue.Kind("item")!;
                    window.ShowKind(items);
                    window.ShowRecord(5);
                    // (a mod that changes nothing is not played: the item's price changed, as the tutorial does)
                    Assert.Null(window.SetField("value", (items.Read(game, 5, items.Field("value")!) + 10).ToString(System.Globalization.CultureInfo.InvariantCulture)));
                    window.Save();
                    var layered = window.Project!.Layered;
                    var city = RecordsTry.ShopCity(layered);
                    var merchant = RecordsTry.Shops.ToList().FindIndex(s => s.Shop == 1);
                    Assert.StartsWith("The game starts", window.TryShop(city, merchant), StringComparison.Ordinal);
                    var scenario = Scenario(started[^1]);
                    Assert.Equal(5, Assert.Single(scenario.Items!).Item);
                    // (the panel is the toolbar's Try in the game ▾)
                    Assert.Contains(Avalonia.LogicalTree.LogicalExtensions.GetSelfAndLogicalDescendants(window.TryContent()!).OfType<TextBlock>(),
                        t => (t.Text ?? "").Contains("In the Try the first member carries one", StringComparison.Ordinal));

                    // 8: two types of one kind with different values for one field: a warning naming both
                    var enemies = RecordCatalogue.Kind("enemy")!;
                    var enm = game.Original.FileBytes("DARKLAND.ENM");
                    var type = Enumerable.Range(0, game.Original.Enemies.Types.Count).First(t => EnemySheets.Sharing(enm, t).Count > 0);
                    var other = EnemySheets.Sharing(enm, type)[0];
                    window.ShowKind(enemies);
                    window.ShowRecord(type);
                    Assert.Null(window.SetField("attributeStrength", "22"));
                    window.ShowRecord(other);
                    Assert.Null(window.SetField("attributeStrength", "30"));
                    var clash = Assert.Single(window.Project.SharedKindClashes());
                    Assert.Contains($"({type}) 22", clash.Message, StringComparison.Ordinal);
                    Assert.Contains($"({other}) 30", clash.Message, StringComparison.Ordinal);
                    // one value for both: no warning
                    Assert.Null(window.SetField("attributeStrength", "22"));
                    Assert.Empty(window.Project.SharedKindClashes());

                    // 11: Change many opens again on the field and percentage it applied
                    window.ChangeMany("attributeEndurance", 15);
                    Assert.Equal(("attributeEndurance", 15.0), window.LastMany);
                    var dialog = new ChangeManyDialog(window);
                    // (a percentage of the game's values: the same choice again changes nothing more)
                    Assert.NotEmpty(dialog.Rows);
                    Assert.All(dialog.Rows, r => Assert.Equal(r.Now, r.New));
                    var chosen = Avalonia.LogicalTree.LogicalExtensions.GetLogicalDescendants(dialog).OfType<NumericUpDown>().Single().Value;
                    Assert.Equal(15m, chosen);
                    dialog.Close();
                }
                finally
                {
                    window.Close();
                }
            }, CancellationToken.None);
        }
        finally
        {
            WorkshopSettings.Folder = before;
            RecordsTry.StartProcessForTests = null;
            Directory.Delete(root, recursive: true);
        }
    }

    // ---- S1: the Trys of a card's line and encounter carry the mod's state ----

    [Fact]
    public async Task ALinesTryCarriesTheValuesQuestsAndItemsPicked()
    {
        if (GameFolder.Files is not { } files)
        {
            return;
        }
        var root = Directory.CreateTempSubdirectory("dl-rough-line-try").FullName;
        var (programBefore, settingsBefore) = (WorkshopApp.GameProgramFolder, WorkshopSettings.Folder);
        try
        {
            WorkshopApp.GameProgramFolder = root;
            WorkshopSettings.Folder = Path.Combine(root, "workshop-settings");
            var folder = ModCardCheckTests.CopyExampleMod(Path.Combine(root, "mods", "wayside-shrine"));
            await WorkshopWindowTests.Session.Value.Dispatch(() =>
            {
                var settings = new WorkshopSettings { GameFolder = files.Root };
                var shell = new ModShell(files.Root, settings, () => new CardsOptions { GameFolder = files.Root, LoadOnOpen = false });
                var window = new Window { Width = 1920, Height = 1080, Content = shell };
                window.Show();
                try
                {
                    shell.OpenMod(folder);
                    shell.Show(ShellPart.CardsKey);
                    var editor = Assert.IsType<CardEditorView>(shell.Page);
                    var scenarios = new List<GameScenario>();
                    editor.Tryer = make => { scenarios.Add(make()); return "The game starts: a test."; };
                    editor.Show(366);
                    editor.ShowSettings(true);
                    editor.ShowWhere(true);
                    // nothing picked: the sentence says the line may not show
                    Assert.Contains(Words(window), w => w.Contains("with none of the mod's values, quests or items", StringComparison.Ordinal));
                    editor.TryAt(3, null, night: false);
                    editor.TryValue("visits", 2);
                    editor.TryQuest("pilgrimage", "expired");
                    editor.TryItems.Add("item:58");
                    editor.TryLine("cityGate", night: false);
                    var line = Assert.Single(scenarios);
                    Assert.Equal(2, line.Card);
                    Assert.Equal(3, line.Place);
                    Assert.Equal(2, Assert.Single(line.ModValues!).Value);
                    Assert.Equal("expired", Assert.Single(line.ModQuests!).Status);
                    Assert.Equal(58, Assert.Single(line.Items!).Item);
                    editor.TryEncounter(368, night: false);
                    Assert.Equal(58, Assert.Single(scenarios[1].Items!).Item);
                    Assert.True(scenarios[1].ModEncounter);
                    // the list of places has the 92 cities, then the game's villages; a line only one of them shows is tried there
                    var names = shell.Project!.PhraseNames();
                    Assert.Equal(92, names.Cities.Count);
                    Assert.Contains(names.Villages, v => v.Value == "place:128");
                    Assert.True(names.Villages.Count > 20, $"{names.Villages.Count} villages");
                    foreach (var (_, ownLine) in StoryWays.Lines(shell.Project!.Story, 366))
                    {
                        ownLine["if"] = "at(city:12)";
                    }
                    editor.TryLine("cityGate", night: false);
                    Assert.Equal(12, scenarios[2].Place);
                }
                finally
                {
                    window.Close();
                }
            }, CancellationToken.None);
        }
        finally
        {
            (WorkshopApp.GameProgramFolder, WorkshopSettings.Folder) = (programBefore, settingsBefore);
            Directory.Delete(root, recursive: true);
        }
    }

    // ---- S3: a picture imported names "pictures" in a hand-written kinds list ----

    [Fact]
    public void APictureAddedToAModWhoseKindsLackPicturesIsNamedThere()
    {
        var root = Directory.CreateTempSubdirectory("dl-rough-kinds").FullName;
        try
        {
            // the tutorial's mod.json, written by hand with records and cards, then a picture put in pictures/ (as Import does)
            var folder = Path.Combine(root, "story-mod");
            Directory.CreateDirectory(Path.Combine(folder, "pictures"));
            File.WriteAllText(Path.Combine(folder, ModFolders.ManifestName), """
                { "spec": 1, "id": "story-mod", "name": "Story", "version": "1.0.0", "engine": "*", "kinds": ["cards"],
                  "cards": [ { "number": 380, "savesAs": 12, "name": "$Sto00", "picture": "mod:story-mod/pictures/altar.png",
                               "pages": [ { "id": "a", "text": "x", "next": 12 } ] } ] }
                """);
            Darklands.Rendering.PngCodec.Write(new Darklands.Rendering.RgbaImage(64, 40, Enumerable.Repeat(0xFF406080u, 64 * 40).ToArray()),
                Path.Combine(folder, "pictures", "altar.png"));
            Assert.Contains(ModFolder.From(ModFolders.Read(folder)).Problems, p => p.Contains("do not name \"pictures\"", StringComparison.Ordinal));
            // what the Pictures page's Import and every Save of the Workshop do afterwards (MediaView, RecordsProject, ModCards)
            Assert.Equal(["pictures"], ModManifestKinds.Sync(folder));
            Assert.Empty(ModFolder.From(ModFolders.Read(folder)).Problems);
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    // ---- helpers ----

    private static GameScenario Scenario(System.Diagnostics.ProcessStartInfo start)
    {
        var file = start.ArgumentList[start.ArgumentList.IndexOf("--scenario") + 1];
        return GameScenario.FromJson(File.ReadAllText(file), out _)!;
    }

    private static List<string> Words(Control root)
    {
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        return [.. Avalonia.VisualTree.VisualExtensions.GetVisualDescendants(root).OfType<TextBlock>().Select(t => t.Text ?? "")];
    }
}
